#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Documents;
using Strand.Runtime;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// Owns the Strand Host while playing: ticks it every frame, keeps an index of Triggers by type
    /// for modules that poll them, routes log nodes to the Console and draws on-screen messages.
    /// Created automatically.
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-1000)]
    public sealed class StrandRunner : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static StrandRunner? instance;

        readonly Dictionary<StrandEvent, EventInstance> events = new Dictionary<StrandEvent, EventInstance>();
        readonly Dictionary<string, List<TriggerSlot>> triggersByType = new Dictionary<string, List<TriggerSlot>>();
        readonly Stack<List<TriggerSlot>> triggerBuffers = new Stack<List<TriggerSlot>>();
        readonly List<Message> messages = new List<Message>();
        Host host = null!;
        GUIStyle? messageStyle;

        struct Message
        {
            public string Text;
            public float Until;
        }

        public static Host? Host => instance != null ? instance.host : null;

        /// <summary>The Host, created on first use while playing.</summary>
        public static Host EnsureHost() => Instance.host;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static System.Action? ticked;

        /// <summary>
        /// Raised every frame right after the Host's tick. Modules poll their Triggers here (input,
        /// timers…), so the runs they start resume from the next frame on. Cleared when Play mode starts.
        /// </summary>
        public static event System.Action Ticked
        {
            add => ticked += value;
            remove => ticked -= value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            ticked = null;
#if UNITY_EDITOR
            // Runners left by earlier Play sessions (0.6.0 and older made them with HideFlags.DontSave, which
            // survives leaving Play mode): their Hosts kept ticking old runs, which showed old messages.
            foreach (var old in Resources.FindObjectsOfTypeAll<StrandRunner>())
                if (old != null && !UnityEditor.EditorUtility.IsPersistent(old)) DestroyImmediate(old.gameObject);
#endif
        }

        /// <summary>A Trigger of a loaded Event.</summary>
        public readonly struct TriggerSlot
        {
            public TriggerSlot(StrandEvent component, EventInstance ev, CompiledNode node)
            {
                Component = component;
                Event = ev;
                Node = node;
            }

            public StrandEvent Component { get; }
            public EventInstance Event { get; }
            public CompiledNode Node { get; }

            /// <summary>Fires this Trigger only (not the Event's other Triggers of the same type).</summary>
            public void Fire(RunArgs args)
            {
                var node = Node;
                Event.Fire(node.Descriptor.Id, args, t => ReferenceEquals(t, node));
            }
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<TriggerSlot> NoTriggers = new List<TriggerSlot>();

        /// <summary>
        /// The enabled Triggers of a type in every loaded Event. Copy the list before firing, since a
        /// run can load or unload Events.
        /// </summary>
        public static IReadOnlyList<TriggerSlot> TriggersOfType(string id) =>
            instance != null && instance.triggersByType.TryGetValue(id, out var list) ? list : NoTriggers;

        /// <summary>Fires every loaded Trigger of a type whose literal params pass the filter.</summary>
        public static void FireAll(string id, System.Func<TriggerSlot, bool> filter, System.Func<TriggerSlot, RunArgs> args)
        {
            if (instance == null || !instance.triggersByType.TryGetValue(id, out var list) || list.Count == 0) return;
            // A fired run can call FireAll again (a Trigger that fires another one), so each call takes
            // its own buffer from a small pool.
            var pool = instance.triggerBuffers;
            var buffer = pool.Count > 0 ? pool.Pop() : new List<TriggerSlot>();
            buffer.AddRange(list);
            try
            {
                foreach (var slot in buffer)
                    if (slot.Event.IsEnabled && !slot.Event.IsDestroyed && filter(slot)) slot.Fire(args(slot));
            }
            finally
            {
                buffer.Clear();
                pool.Push(buffer);
            }
        }

        static StrandRunner Instance
        {
            get
            {
                if (instance == null)
                {
                    // Not HideFlags.DontSave: in the Editor that keeps the object (and its Host) alive after Play mode.
                    var go = new GameObject("[Strand Runner]") { hideFlags = HideFlags.NotEditable };
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<StrandRunner>();
                }
                return instance;
            }
        }

        void Awake()
        {
            host = new Host(StrandCatalog.Current)
            {
                LogHandler = OnLog,
                ObjectResolver = Targets.Resolve,
                ObjectNamer = o => o is Object uo ? (uo != null ? uo.name : "(destroyed)") : o.ToString() ?? "?",
                ObjectAlive = o => !(o is Object uo) || uo != null,
            };
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += OnSceneUnloaded;
            host.NodeException += (run, e) => Debug.LogException(e, run.Event.Owner as Object);
            host.RunFailed += OnRunFailed;
#if UNITY_EDITOR
            StrandDebugger.Attach(host);
#endif
            // Global Variables assets in a Resources folder give globals their first values.
            foreach (var globals in Resources.LoadAll<StrandGlobalVariables>(""))
                globals.ApplyTo(host);
            StrandCatalog.SetUp(host);
        }

        internal static EventInstance Load(StrandEvent owner, EventDocument document)
        {
            var runner = Instance;
            // Local variables belong to the GameObject, so every Event on it shares them.
            var ev = runner.host.Load(document, owner, owner.gameObject);
            runner.events[owner] = ev;
#if UNITY_EDITOR
            StrandDebugger.OnLoaded(ev);
#endif
            foreach (var trigger in ev.Compiled.Triggers)
            {
                if (!trigger.Enabled) continue;
                string id = trigger.Descriptor.Id;
                if (!runner.triggersByType.TryGetValue(id, out var list)) runner.triggersByType[id] = list = new List<TriggerSlot>();
                list.Add(new TriggerSlot(owner, ev, trigger));
            }
            return ev;
        }

        internal static void Unload(StrandEvent owner)
        {
            if (instance == null || !instance.events.TryGetValue(owner, out var ev)) return;
            instance.events.Remove(owner);
            foreach (var list in instance.triggersByType.Values) list.RemoveAll(slot => slot.Event == ev);
            instance.host.Unload(ev);
        }

        /// <summary>The loaded Events, by component.</summary>
        public static IReadOnlyDictionary<StrandEvent, EventInstance> LoadedEvents =>
            instance != null ? instance.events : (IReadOnlyDictionary<StrandEvent, EventInstance>)new Dictionary<StrandEvent, EventInstance>();

        /// <summary>Shows a message at the bottom of the screen for a number of seconds.</summary>
        public static void ShowMessage(string text, float seconds)
        {
            var runner = Instance;
            runner.messages.RemoveAll(m => m.Text == text);
            runner.messages.Add(new Message { Text = text, Until = Time.unscaledTime + Mathf.Max(0.1f, seconds) });
            if (runner.messages.Count > 4) runner.messages.RemoveAt(0);
        }

        void Update()
        {
            host.Tick(Time.deltaTime, Time.unscaledDeltaTime);

            // Polled Triggers fire after the tick, so their runs resume from the next frame on.
            FireAll(UnityNodes.OnKeyDown,
                slot => slot.Node.TryGetLiteral("key", out var key) && key.Kind == Values.ValueKind.Text && StrandInput.WasPressedThisFrame(key.AsText),
                _ => RunArgs.Empty);
            try { ticked?.Invoke(); }
            catch (System.Exception e) { Debug.LogException(e); }

            if (messages.Count > 0) messages.RemoveAll(m => m.Until <= Time.unscaledTime);
        }

        /// <summary>
        /// A run that ends with an error is reported in the Console with where it failed. Exceptions
        /// are already logged with their stack trace.
        /// </summary>
        static void OnRunFailed(Run run)
        {
            if (run.Reason == ErrorCodes.Exception) return;
            var owner = run.Event.Owner as Object;
            string where = run.ErrorAt != null ? $" at {run.ErrorAt}" : "";
            Debug.LogError($"[Strand] {(owner != null ? owner.name : "?")} › {run.Event.Document.Name}: run {run.Id} stopped{where}. {StrandDebugger.Describe(run)}", owner);
        }

        void OnLog(Run run, string text, string level)
        {
            var context = run.Event.Owner as Object;
            string message = $"[Strand] {text}";
            switch (level)
            {
                case "warning": Debug.LogWarning(message, context); break;
                case "error": Debug.LogError(message, context); break;
                default: Debug.Log(message, context); break;
            }
        }

        void OnGUI()
        {
            if (messages.Count == 0) return;
            messageStyle ??= new GUIStyle(GUI.skin.box)
            {
                fontSize = Mathf.Max(16, Screen.height / 36),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                padding = new RectOffset(16, 16, 10, 10),
            };
            float width = Mathf.Min(Screen.width - 40, 900);
            float y = Screen.height - 30;
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                var content = new GUIContent(messages[i].Text);
                float height = messageStyle.CalcHeight(content, width);
                y -= height + 8;
                GUI.Box(new Rect((Screen.width - width) / 2, y, width, height), content, messageStyle);
            }
        }

        // Objects kept in variables and lists that went with the scene are let go.
        void OnSceneUnloaded(UnityEngine.SceneManagement.Scene _) => host.ForgetObjects();

        void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= OnSceneUnloaded;
            if (instance == this) instance = null;
        }
    }
}

#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Documents;
using Strand.Runtime;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// Owns the Strand Host while playing: ticks it every frame, polls the keys used by key Triggers,
    /// routes log nodes to the Console and draws on-screen messages. Created automatically.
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
        readonly List<KeyValuePair<EventInstance, CompiledNode>> keyTriggers = new List<KeyValuePair<EventInstance, CompiledNode>>();
        readonly List<KeyValuePair<EventInstance, CompiledNode>> keyBuffer = new List<KeyValuePair<EventInstance, CompiledNode>>();
        readonly List<Message> messages = new List<Message>();
        Host host = null!;
        GUIStyle? messageStyle;

        struct Message
        {
            public string Text;
            public float Until;
        }

        public static Host? Host => instance != null ? instance.host : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static StrandRunner Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[Strand Runner]") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<StrandRunner>();
                }
                return instance;
            }
        }

        void Awake()
        {
            host = new Host(StrandCatalog.Current) { LogHandler = OnLog };
            host.NodeException += (run, e) => Debug.LogException(e, run.Event.Owner as Object);
        }

        internal static EventInstance Load(StrandEvent owner, EventDocument document)
        {
            var runner = Instance;
            var ev = runner.host.Load(document, owner);
            runner.events[owner] = ev;
            foreach (var trigger in ev.Compiled.Triggers)
                if (trigger.Descriptor.Id == UnityNodes.OnKeyDown) runner.keyTriggers.Add(new KeyValuePair<EventInstance, CompiledNode>(ev, trigger));
            return ev;
        }

        internal static void Unload(StrandEvent owner)
        {
            if (instance == null || !instance.events.TryGetValue(owner, out var ev)) return;
            instance.events.Remove(owner);
            instance.keyTriggers.RemoveAll(p => p.Key == ev);
            instance.host.Unload(ev);
        }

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

            // Key Triggers fire after the tick, so their runs resume from the next frame on.
            keyBuffer.Clear();
            keyBuffer.AddRange(keyTriggers);
            foreach (var pair in keyBuffer)
            {
                var trigger = pair.Value;
                if (!trigger.TryGetLiteral("key", out var key) || key.Kind != Values.ValueKind.Text) continue;
                if (StrandInput.WasPressedThisFrame(key.AsText))
                    pair.Key.Fire(UnityNodes.OnKeyDown, RunArgs.Empty, t => ReferenceEquals(t, trigger));
            }
            keyBuffer.Clear();

            if (messages.Count > 0) messages.RemoveAll(m => m.Until <= Time.unscaledTime);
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

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}

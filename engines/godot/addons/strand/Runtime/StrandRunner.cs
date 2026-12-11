#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;
using Strand.Documents;
using Strand.Runtime;

namespace Strand.GodotEngine
{
    /// <summary>
    /// Owns the Strand Host while the game runs: ticks it every frame, keeps an index of Triggers by
    /// type for modules that poll them, routes log nodes to the Output panel and draws on-screen
    /// messages. Created automatically under the tree's root the first time an Event loads, so it
    /// survives scene changes. Its process mode is Always: while the tree is paused game time stops
    /// but real time goes on.
    /// </summary>
    public partial class StrandRunner : Node
    {
        static StrandRunner? instance;
        static Action? ticked;

        readonly Dictionary<StrandEvent, EventInstance> events = new Dictionary<StrandEvent, EventInstance>();
        readonly Dictionary<string, List<TriggerSlot>> triggersByType = new Dictionary<string, List<TriggerSlot>>();
        readonly Stack<List<TriggerSlot>> triggerBuffers = new Stack<List<TriggerSlot>>();
        Host host = null!;
        StrandMessages? messages;
        ulong lastTicks;

        /// <summary>The Host, or null before the first Event loads.</summary>
        public static Host? Host => IsInstanceValid(instance) ? instance!.host : null;

        /// <summary>The Host, created on first use.</summary>
        public static Host EnsureHost() => Instance.host;

        /// <summary>The runner, or null before the first Event loads.</summary>
        public static StrandRunner? Current => IsInstanceValid(instance) ? instance : null;

        /// <summary>
        /// Raised every frame right after the Host's tick. Modules poll their Triggers here (input,
        /// timers…), so the runs they start resume from the next frame on. Cleared when a new runner
        /// starts.
        /// </summary>
        public static event Action Ticked
        {
            add => ticked += value;
            remove => ticked -= value;
        }

        /// <summary>Game time of the last frame, in seconds (0 while the tree is paused).</summary>
        public static double DeltaTime { get; private set; }

        /// <summary>Real time of the last frame, in seconds.</summary>
        public static double RealDeltaTime { get; private set; }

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

        static readonly List<TriggerSlot> NoTriggers = new List<TriggerSlot>();

        /// <summary>
        /// The enabled Triggers of a type in every loaded Event. Copy the list before firing, since a
        /// run can load or unload Events.
        /// </summary>
        public static IReadOnlyList<TriggerSlot> TriggersOfType(string id) =>
            Current != null && instance!.triggersByType.TryGetValue(id, out var list) ? list : NoTriggers;

        /// <summary>Fires every loaded Trigger of a type whose literal params pass the filter.</summary>
        public static void FireAll(string id, Func<TriggerSlot, bool> filter, Func<TriggerSlot, RunArgs> args)
        {
            var runner = Current;
            if (runner == null || !runner.triggersByType.TryGetValue(id, out var list) || list.Count == 0) return;
            // A fired run can call FireAll again (a Trigger that fires another one), so each call takes
            // its own buffer from a small pool.
            var pool = runner.triggerBuffers;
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
                if (IsInstanceValid(instance)) return instance!;
                var tree = Godot.Engine.GetMainLoop() as SceneTree
                    ?? throw new InvalidOperationException("Strand needs a SceneTree main loop.");
                ticked = null;
                instance = new StrandRunner { Name = "StrandRunner", ProcessMode = ProcessModeEnum.Always, ProcessPriority = -1000 };
                instance.messages = new StrandMessages();
                instance.AddChild(instance.messages);
                instance.CreateHost();
                // The root may be busy adding the scene that asked for the runner, so join it deferred.
                tree.Root.CallDeferred(Node.MethodName.AddChild, instance);
                return instance;
            }
        }

        void CreateHost()
        {
            host = new Host(StrandCatalog.Current)
            {
                LogHandler = OnLog,
                ObjectResolver = Targets.Resolve,
                ObjectNamer = Targets.NameOf,
            };
            host.NodeException += (run, e) => GD.PushError($"[Strand] {Describe(run)}: {e}");
            host.RunFailed += OnRunFailed;
            StrandCatalog.SetUp(host);
        }

        public override void _Ready() => lastTicks = Time.GetTicksUsec();

        internal static EventInstance Load(StrandEvent owner, EventDocument document)
        {
            var runner = Instance;
            // Local variables belong to the Event's object (its parent), so every Event on it shares them.
            var ev = runner.host.Load(document, owner, owner.Subject);
            runner.events[owner] = ev;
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
            var runner = Current;
            if (runner == null || !runner.events.TryGetValue(owner, out var ev)) return;
            runner.events.Remove(owner);
            foreach (var list in runner.triggersByType.Values) list.RemoveAll(slot => slot.Event == ev);
            runner.host.Unload(ev);
        }

        /// <summary>The loaded Events, by node.</summary>
        public static IReadOnlyDictionary<StrandEvent, EventInstance> LoadedEvents =>
            Current != null ? instance!.events : (IReadOnlyDictionary<StrandEvent, EventInstance>)new Dictionary<StrandEvent, EventInstance>();

        /// <summary>Shows a message at the bottom of the screen for a number of seconds.</summary>
        public static void ShowMessage(string text, double seconds) => Instance.messages?.Show(text, seconds);

        /// <summary>The messages on screen now, newest last.</summary>
        public static IReadOnlyList<string> Messages => Current?.messages?.Texts ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>Advances the Host. Called every frame; tests can call it to step by hand.</summary>
        public void Step(double delta, double realDelta)
        {
            DeltaTime = delta;
            RealDeltaTime = realDelta;
            host.Tick(delta, realDelta);
            try { ticked?.Invoke(); }
            catch (Exception e) { GD.PushError($"[Strand] {e}"); }
            messages?.Step(realDelta);
        }

        public override void _Process(double delta)
        {
            ulong now = Time.GetTicksUsec();
            double real = (now - lastTicks) / 1_000_000.0;
            lastTicks = now;
            if (ManualTicks) return;
            // delta is already scaled by Engine.TimeScale; a paused tree stops game time.
            Step(GetTree().Paused ? 0 : delta, real);
        }

        /// <summary>
        /// When true, the runner stops ticking on its own and waits for <see cref="Step"/>: tests use it
        /// for exact frame deltas.
        /// </summary>
        public static bool ManualTicks { get; set; }

        static string Describe(Run run)
        {
            string owner = Targets.NameOf(run.Event.Owner is StrandEvent e ? e.Subject : run.Event.Owner);
            return $"{owner} › {run.Event.Document.Name}";
        }

        /// <summary>A run that ends with an error is reported with where it failed. Exceptions are already reported.</summary>
        static void OnRunFailed(Run run)
        {
            if (run.Reason == ErrorCodes.Exception) return;
            string where = run.ErrorAt != null ? $" at {run.ErrorAt}" : "";
            string why = run.ErrorMessage != null ? " " + run.ErrorMessage : "";
            GD.PushError($"[Strand] {Describe(run)}: run {run.Id} stopped{where} ({run.Reason}).{why}");
        }

        void OnLog(Run run, string text, string level)
        {
            string message = $"[Strand] {text}";
            switch (level)
            {
                case "warning": GD.PushWarning(message); break;
                case "error": GD.PushError(message); break;
                default: GD.Print(message); break;
            }
        }

        public override void _ExitTree()
        {
            if (instance == this && IsQueuedForDeletion()) instance = null;
        }

        public override void _Notification(int what)
        {
            if (what == NotificationPredelete && instance == this) instance = null;
        }
    }
}

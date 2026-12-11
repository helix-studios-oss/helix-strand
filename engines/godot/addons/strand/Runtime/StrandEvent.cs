#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;
using Strand.Documents;
using Strand.Runtime;
using Strand.Values;

namespace Strand.GodotEngine
{
    /// <summary>
    /// A Strand Event: Triggers plus an ordered list of Instructions, stored as a Strand Event
    /// document (JSON). Add it as a child of the node it acts on, its <see cref="Subject"/>: object
    /// parameters left empty mean that node. Object and asset parameters can point at
    /// <see cref="References"/> entries, written in the document as <c>{ "object": "#index" }</c>.
    /// The Event runs while it is in the tree and its processing is enabled.
    /// </summary>
    [GlobalClass, Icon("res://addons/strand/icons/strand-event.svg")]
    public partial class StrandEvent : Node
    {
        public const string EmptyDocument =
            "{\n  \"format\": \"strand.event/0\",\n  \"id\": \"\",\n  \"name\": \"Event\",\n  \"triggers\": [],\n  \"instructions\": []\n}\n";

        string document = EmptyDocument;
        Node? connected;

        /// <summary>The Event document as JSON. Changing it while the game runs reloads the Event.</summary>
        [Export(PropertyHint.MultilineText)]
        public string Document
        {
            get => document;
            set
            {
                document = value ?? "";
                if (Instance == null) return;
                Disconnect();
                StrandRunner.Unload(this);
                Instance = null;
                if (IsInsideTree() && isReady)
                {
                    Load();
                    if (IsRunning()) Instance?.Enable();
                }
            }
        }

        /// <summary>
        /// Objects and assets the document points at with <c>"#index"</c>: a NodePath (relative to this
        /// Event) for scene nodes, or a Resource such as an AudioStream or a PackedScene.
        /// </summary>
        [Export]
        public Godot.Collections.Array References { get; set; } = new Godot.Collections.Array();

        /// <summary>The running Event, or null in the editor or if the document is invalid.</summary>
        public EventInstance? Instance { get; private set; }

        /// <summary>The node this Event belongs to: its parent. Object parameters left empty mean it.</summary>
        public Node? Subject => GetParent();

        bool isReady;

        public override void _Ready()
        {
            isReady = true;
            if (Godot.Engine.IsEditorHint()) return;
            Load();
            if (IsRunning()) Instance?.Enable();
        }

        public override void _EnterTree()
        {
            if (isReady && Instance != null)
            {
                Connect();
                if (IsRunning()) Instance.Enable();
            }
        }

        public override void _ExitTree()
        {
            Disconnect();
            Instance?.Disable();
        }

        public override void _Notification(int what)
        {
            switch ((long)what)
            {
                case NotificationDisabled:
                    Instance?.Disable();
                    break;
                case NotificationEnabled:
                    if (IsInsideTree() && IsRunning()) Instance?.Enable();
                    break;
                case NotificationPredelete:
                    Disconnect();
                    if (Instance != null) StrandRunner.Unload(this);
                    Instance = null;
                    break;
            }
        }

        /// <summary>True when this node's processing is on (process mode Disabled stops the Event; pause does not).</summary>
        public bool IsRunning()
        {
            if (!IsInsideTree()) return false;
            for (Node? n = this; n != null; n = n.GetParent())
            {
                var mode = n.ProcessMode;
                if (mode == ProcessModeEnum.Disabled) return false;
                if (mode != ProcessModeEnum.Inherit) return true;
            }
            return true;
        }

        void Load()
        {
            if (Instance != null) return;
            try
            {
                var doc = EventDocument.Parse(document);
                doc.Enabled = false; // the node's processing drives the Event
                Instance = StrandRunner.Load(this, doc);
                Connect();
            }
            catch (ValidationException e)
            {
                GD.PushError($"[Strand] {PathForErrors()}: the Event is invalid and will not run.\n{e.Message}");
            }
            catch (FormatException e)
            {
                GD.PushError($"[Strand] {PathForErrors()}: the Event document is not valid JSON. {e.Message}");
            }
        }

        string PathForErrors() => IsInsideTree() ? GetPath().ToString() : Name.ToString();

        /// <summary>Delivers a command to this Event's "On command" Triggers.</summary>
        public void SendCommand(string command) => Instance?.SendCommand(command);

        /// <summary>Delivers a command with a Target object (the sender, for Send command).</summary>
        public void SendCommand(string command, Node? target) => Instance?.SendCommand(command, target);

        /// <summary>Adds an object to the reference table and returns its index (reusing an existing entry).</summary>
        public int AddReference(Variant reference)
        {
            for (int i = 0; i < References.Count; i++)
                if (References[i].Equals(reference)) return i;
            References.Add(reference);
            return References.Count - 1;
        }

        /// <summary>The object or resource at an index of <see cref="References"/>, or null.</summary>
        public GodotObject? GetReference(int index)
        {
            if (index < 0 || index >= References.Count) return null;
            var item = References[index];
            switch (item.VariantType)
            {
                case Variant.Type.NodePath:
                    var path = item.AsNodePath();
                    return path.IsEmpty ? null : GetNodeOrNull(path);
                case Variant.Type.String:
                case Variant.Type.StringName:
                    string text = item.AsString();
                    if (text.StartsWith("res://", StringComparison.Ordinal) || text.StartsWith("uid://", StringComparison.Ordinal))
                        return ResourceLoader.Exists(text) ? GD.Load(text) : null;
                    return text.Length == 0 ? null : GetNodeOrNull(text);
                case Variant.Type.Object:
                    var obj = item.AsGodotObject();
                    return IsInstanceValid(obj) ? obj : null;
                default:
                    return null;
            }
        }

        // ---- engine Triggers: collisions, buttons and Godot signals of the subject

        void Connect()
        {
            var subject = Subject;
            if (Instance == null || subject == null || connected == subject) return;
            Disconnect();
            connected = subject;
            if (subject is Area3D || subject is Area2D)
            {
                if (Instance.Listens(GodotNodes.OnEnter))
                {
                    subject.Connect(Area3D.SignalName.BodyEntered, new Callable(this, MethodName.OnEntered));
                    subject.Connect(Area3D.SignalName.AreaEntered, new Callable(this, MethodName.OnEntered));
                }
                if (Instance.Listens(GodotNodes.OnExit))
                {
                    subject.Connect(Area3D.SignalName.BodyExited, new Callable(this, MethodName.OnExited));
                    subject.Connect(Area3D.SignalName.AreaExited, new Callable(this, MethodName.OnExited));
                }
            }
            if ((subject is RigidBody3D || subject is RigidBody2D) && Instance.Listens(GodotNodes.OnCollision))
            {
                // Rigid bodies only report contacts when asked to.
                if (subject is RigidBody3D r3) { r3.ContactMonitor = true; r3.MaxContactsReported = Math.Max(r3.MaxContactsReported, 8); }
                if (subject is RigidBody2D r2) { r2.ContactMonitor = true; r2.MaxContactsReported = Math.Max(r2.MaxContactsReported, 8); }
                subject.Connect(RigidBody3D.SignalName.BodyEntered, new Callable(this, MethodName.OnCollided));
            }
            if (subject is BaseButton && Instance.Listens(GodotNodes.OnPressed))
                subject.Connect(BaseButton.SignalName.Pressed, new Callable(this, MethodName.OnPressed));
            if (Instance.Listens(GodotNodes.OnSignal))
            {
                foreach (var trigger in Instance.Compiled.Triggers)
                {
                    if (trigger.Descriptor.Id != GodotNodes.OnSignal || !trigger.TryGetLiteral("signal", out var name) || name.Kind != ValueKind.Text) continue;
                    ConnectSignal(subject, name.AsText);
                }
            }
        }

        readonly List<(string signal, Callable callable)> signalConnections = new List<(string, Callable)>();

        void ConnectSignal(Node subject, string signal)
        {
            if (signal.Length == 0) return;
            int args = -1;
            foreach (var info in subject.GetSignalList())
                if (info["name"].AsString() == signal) args = info["args"].AsGodotArray().Count;
            if (args < 0)
            {
                GD.PushWarning($"[Strand] {PathForErrors()}: {subject.Name} has no signal '{signal}'.");
                return;
            }
            if (args > 4)
            {
                GD.PushWarning($"[Strand] {PathForErrors()}: On signal supports signals with up to 4 arguments; '{signal}' has {args}.");
                return;
            }
            var callable = args switch
            {
                0 => Callable.From(() => FireSignal(signal)),
                1 => Callable.From((Variant a) => FireSignal(signal, a)),
                2 => Callable.From((Variant a, Variant b) => FireSignal(signal, a, b)),
                3 => Callable.From((Variant a, Variant b, Variant c) => FireSignal(signal, a, b, c)),
                _ => Callable.From((Variant a, Variant b, Variant c, Variant d) => FireSignal(signal, a, b, c, d)),
            };
            subject.Connect(signal, callable);
            signalConnections.Add((signal, callable));
        }

        void Disconnect()
        {
            var subject = connected;
            connected = null;
            if (!IsInstanceValid(subject)) { signalConnections.Clear(); return; }
            void Off(StringName signal, StringName method)
            {
                var callable = new Callable(this, method);
                if (subject!.HasSignal(signal) && subject.IsConnected(signal, callable)) subject.Disconnect(signal, callable);
            }
            Off(Area3D.SignalName.BodyEntered, MethodName.OnEntered);
            Off(Area3D.SignalName.AreaEntered, MethodName.OnEntered);
            Off(Area3D.SignalName.BodyExited, MethodName.OnExited);
            Off(Area3D.SignalName.AreaExited, MethodName.OnExited);
            Off(RigidBody3D.SignalName.BodyEntered, MethodName.OnCollided);
            Off(BaseButton.SignalName.Pressed, MethodName.OnPressed);
            foreach (var (signal, callable) in signalConnections)
                if (subject!.IsConnected(signal, callable)) subject.Disconnect(signal, callable);
            signalConnections.Clear();
        }

        void OnEntered(Node other) => FireContact(GodotNodes.OnEnter, other);
        void OnExited(Node other) => FireContact(GodotNodes.OnExit, other);
        void OnCollided(Node other) => FireContact(GodotNodes.OnCollision, other);
        void OnPressed() => Instance?.Fire(GodotNodes.OnPressed, new RunArgs(this, null, null), _ => true);

        void FireContact(string trigger, Node other)
        {
            if (!IsRunning()) return;
            Instance?.Fire(trigger, new RunArgs(this, other, null), t =>
            {
                if (!t.TryGetLiteral("group", out var group) || group.Kind != ValueKind.Text) return false;
                return group.AsText.Length == 0 || other.IsInGroup(group.AsText);
            });
        }

        void FireSignal(string signal, params Variant[] args)
        {
            if (Instance == null || !IsRunning()) return;
            // Arguments become params arg1, arg2…; the first node among them becomes the Target.
            var parameters = new Dictionary<string, Value>();
            Node? target = null;
            for (int i = 0; i < args.Length; i++)
            {
                parameters["arg" + (i + 1)] = StrandVariants.ToValue(args[i]);
                if (target == null && args[i].VariantType == Variant.Type.Object && args[i].AsGodotObject() is Node n) target = n;
            }
            Instance.Fire(GodotNodes.OnSignal, new RunArgs(this, target, parameters), t =>
                t.TryGetLiteral("signal", out var name) && name.Kind == ValueKind.Text && name.AsText == signal);
        }
    }
}

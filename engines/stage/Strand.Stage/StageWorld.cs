using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Strand.Catalog;
using Strand.Documents;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Stage
{
    /// <summary>A message of Show message, on screen for a while.</summary>
    public sealed class StageMessage
    {
        internal StageMessage(string text, double seconds) { Text = text; Left = seconds; }
        public string Text { get; }
        /// <summary>Seconds left on screen (real time).</summary>
        public double Left { get; internal set; }
    }

    /// <summary>
    /// A running scene: its objects, a Strand Host for their Events, and the devices of the host
    /// program (input and sound). Call <see cref="Step"/> once per frame. Engine-free: MonoGame,
    /// tests, servers and other hosts draw <see cref="DrawList"/> however they like.
    /// <para>Frame order: the Host's tick (runs resume, on-change, on-tick, then modules: input
    /// Triggers, tweens, sound fades), clicks, messages, overlaps (on-enter and on-exit), then objects
    /// destroyed this frame are removed and a requested scene is loaded.</para>
    /// </summary>
    public sealed class StageWorld
    {
        public const int MaxMessages = 4;

        readonly List<StageObject> roots = new List<StageObject>();
        readonly List<StageObject> destroyQueue = new List<StageObject>();
        readonly List<KeyValuePair<StageObject, double>> delayedDestroys = new List<KeyValuePair<StageObject, double>>();
        readonly Dictionary<StageObject, HashSet<StageObject>> contacts = new Dictionary<StageObject, HashSet<StageObject>>();
        readonly List<StageMessage> messages = new List<StageMessage>();
        readonly Dictionary<string, JsonValue> fileCache = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
        readonly IReadOnlyList<IStageModule> modules;
        string? pendingScene;
        bool pendingReload;
        bool pointerWasDown;
        StageObject? pressed;

        /// <summary>A world with the built-in modules (tween, input, audio, save) and any extra ones.</summary>
        public StageWorld(IEnumerable<IStageModule>? extraModules = null, IStageInput? input = null, IStageAudio? audio = null)
        {
            var all = new List<IStageModule>(StageCatalog.BuiltInModules());
            if (extraModules != null) all.AddRange(extraModules);
            modules = all;
            Catalog = StageCatalog.Create(all);
            Input = input ?? NoInput.Instance;
            Audio = audio ?? new NoAudio();
            Host = new Host(Catalog)
            {
                ObjectResolver = Resolve,
                ObjectNamer = NameOf,
                LogHandler = (run, text, level) => Log(level, text),
            };
            Host.NodeException += (run, e) => Log("error", $"{Describe(run)}: {e.Message}");
            Host.RunFailed += OnRunFailed;
            Host.Service(_ => this);
            foreach (var module in modules) module.SetUp(this);
        }

        public Host Host { get; }
        public NodeCatalog Catalog { get; }
        public IStageInput Input { get; set; }
        public IStageAudio Audio { get; set; }

        /// <summary>Bindings held down by code, such as <c>&lt;Keyboard&gt;/space</c>: tests, tutorials and replays.</summary>
        public HashSet<string> Simulated { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Random numbers of the random nodes. Give it a seed for repeatable runs.</summary>
        public Random Random { get; set; } = new Random();

        /// <summary>Where Save game writes its files.</summary>
        public string SaveFolder { get; set; } =
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Strand", "saves");

        /// <summary>Receives log lines: level (<c>info</c>, <c>warning</c>, <c>error</c>) and text. Defaults to the console.</summary>
        public Action<string, string>? Logger { get; set; } = DefaultLogger;

        /// <summary>Raised after a scene is loaded and its Events are on.</summary>
        public event Action<StageWorld>? SceneLoaded;

        public SceneDocument? Scene { get; private set; }
        /// <summary>The scene file, or null for a scene loaded from memory.</summary>
        public string? ScenePath { get; private set; }
        /// <summary>The folder that asset paths and scene paths are relative to.</summary>
        public string Folder { get; private set; } = Directory.GetCurrentDirectory();

        public IReadOnlyList<StageObject> Roots => roots;
        public IReadOnlyList<StageMessage> Messages => messages;

        /// <summary>Game time of the last frame, in seconds.</summary>
        public double DeltaTime { get; private set; }
        /// <summary>Real time of the last frame, in seconds.</summary>
        public double RealDeltaTime { get; private set; }
        public long Frame { get; private set; }

        /// <summary>The world of a Host, or null when the Host does not belong to one.</summary>
        public static StageWorld? Of(Host host) => host.TryGetService<StageWorld>(out var world) ? world : null;

        /// <summary>The world of a running node.</summary>
        public static StageWorld Of(NodeContext ctx) =>
            Of(ctx.Event.Host) ?? throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: this Host has no Stage world");

        // ---------------------------------------------------------------- scenes

        /// <summary>Reads and loads a scene file. Asset and scene paths are relative to its folder.</summary>
        public void LoadSceneFile(string path)
        {
            string full = System.IO.Path.GetFullPath(path);
            var scene = SceneDocument.Parse(File.ReadAllText(full));
            LoadScene(scene, full);
        }

        /// <summary>
        /// Replaces the objects with those of a scene. Global variables keep their values; the scene's
        /// own globals are defined when they are not defined yet. Events start after every object exists.
        /// </summary>
        public void LoadScene(SceneDocument scene, string? path = null)
        {
            Clear();
            fileCache.Clear();
            Scene = scene;
            ScenePath = path == null ? null : System.IO.Path.GetFullPath(path);
            Folder = ScenePath != null ? System.IO.Path.GetDirectoryName(ScenePath) ?? Folder : Folder;
            foreach (var pair in scene.Variables)
                if (!Host.Variables.TryGet(VariableScope.Global, pair.Key, out _) && Value.TryFromJson(pair.Value, out var value))
                    Host.Variables.Set(VariableScope.Global, pair.Key, value);
            var created = new List<StageObject>();
            foreach (var data in scene.Objects) Create(data, null, created);
            StartEvents(created);
            SceneLoaded?.Invoke(this);
        }

        /// <summary>Loads another scene file at the end of this frame. Relative paths start at the current scene's folder.</summary>
        public void RequestScene(string path) => pendingScene = AssetPath(path);

        /// <summary>Loads the current scene again at the end of this frame.</summary>
        public void RequestReload() => pendingReload = true;

        void Clear()
        {
            foreach (var root in roots.ToArray()) DestroyNow(root);
            roots.Clear();
            destroyQueue.Clear();
            delayedDestroys.Clear();
            contacts.Clear();
            pressed = null;
        }

        // ---------------------------------------------------------------- objects

        /// <summary>Every object, parents first, in scene order.</summary>
        public IEnumerable<StageObject> AllObjects()
        {
            foreach (var root in roots.ToArray())
                foreach (var o in root.SelfAndDescendants())
                    yield return o;
        }

        /// <summary>The objects to draw, back to front: active and visible, by layer, then scene order.</summary>
        public List<StageObject> DrawList()
        {
            var list = new List<StageObject>();
            foreach (var o in AllObjects())
                if (!o.IsDestroyed && o.ActiveInHierarchy && o.VisibleInHierarchy) list.Add(o);
            StableSortByLayer(list);
            return list;
        }

        static void StableSortByLayer(List<StageObject> list)
        {
            var order = new Dictionary<StageObject, int>();
            for (int i = 0; i < list.Count; i++) order[list[i]] = i;
            list.Sort((a, b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : order[a].CompareTo(order[b]));
        }

        /// <summary>
        /// An object by path or name: relative to <paramref name="from"/> ("Light", "../Door"), from the
        /// scene root ("Game/Door", or "/Game/Door"), or else the first object with that name.
        /// </summary>
        public StageObject? Find(string path, StageObject? from = null)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (path[0] == '/') return FindFromRoot(path.Substring(1));
            if (from != null && !from.IsDestroyed)
            {
                var found = from.Find(path);
                if (found != null) return found;
            }
            var absolute = FindFromRoot(path);
            if (absolute != null || path.IndexOf('/') >= 0) return absolute;
            foreach (var o in AllObjects())
                if (!o.IsDestroyed && o.Name == path) return o;
            return null;
        }

        StageObject? FindFromRoot(string path)
        {
            int slash = path.IndexOf('/');
            string first = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in roots)
            {
                if (root.IsDestroyed || root.Name != first) continue;
                if (slash < 0) return root;
                var found = root.Find(path.Substring(slash + 1));
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Adds an object (and its children) to the scene and starts its Events.</summary>
        public StageObject Add(SceneObjectData data, StageObject? parent = null)
        {
            var created = new List<StageObject>();
            var obj = Create(data, parent, created);
            StartEvents(created);
            return obj;
        }

        /// <summary>
        /// Adds a copy of an object, as it is now, at a position and rotation on screen. The copy is
        /// active, starts with the template's local variables and runs the template's Events.
        /// </summary>
        public StageObject Spawn(StageObject template, Vector2 position, float rotation)
        {
            var data = Snapshot(template, root: true);
            data.Position = position;
            data.Rotation = rotation;
            data.Active = true;
            return Add(data);
        }

        static SceneObjectData Snapshot(StageObject o, bool root)
        {
            var data = new SceneObjectData
            {
                Name = o.Name,
                Position = root ? o.WorldPosition : o.Position,
                Size = o.Size,
                Rotation = root ? o.WorldRotation : o.Rotation,
                Scale = root ? o.WorldScale : o.Scale,
                Shape = o.Shape,
                Sprite = o.Sprite,
                Color = o.Color,
                Text = o.Text,
                TextColor = o.TextColor,
                TextSize = o.TextSize,
                Layer = o.Layer,
                Active = o.ActiveSelf,
                Visible = o.Visible,
                Collider = o.Collider,
                Locals = o.Data.Locals,
            };
            data.Tags.AddRange(o.Tags);
            data.Events.AddRange(o.Data.Events);
            foreach (var child in o.Children)
                if (!child.IsDestroyed) data.Children.Add(Snapshot(child, root: false));
            return data;
        }

        StageObject Create(SceneObjectData data, StageObject? parent, List<StageObject> created)
        {
            var obj = new StageObject(this, data, parent);
            if (parent == null) roots.Add(obj); else parent.AddChild(obj);
            created.Add(obj);
            foreach (var pair in data.Locals)
                if (Value.TryFromJson(pair.Value, out var value)) Host.Variables.Set(VariableScope.Local, pair.Key, value, obj);
            for (int i = 0; i < data.Events.Count; i++) LoadEvent(obj, data.Events[i], i);
            foreach (var child in data.Children) Create(child, obj, created);
            return obj;
        }

        void LoadEvent(StageObject obj, SceneEventData data, int index)
        {
            string where = $"{obj.Path} › Event {index + 1}";
            EventDocument document;
            try
            {
                var json = data.Document ?? ReadFile(data.File!);
                document = EventDocument.FromJson(json);
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
            {
                Log("error", $"{where}: {e.Message}");
                return;
            }
            bool enabled = document.Enabled;
            // Events load off and start together once every object of the scene exists.
            document.Enabled = false;
            var ev = new StageEvent(obj, document, enabled, data.References, data);
            obj.AddEvent(ev);
            try
            {
                ev.Instance = Host.Load(document, ev, obj);
            }
            catch (ValidationException e)
            {
                Log("error", $"{where} ({document.Name ?? document.Id}): {e.Message}");
            }
        }

        JsonValue ReadFile(string file)
        {
            string full = AssetPath(file);
            if (!fileCache.TryGetValue(full, out var json)) fileCache[full] = json = JsonValue.Parse(File.ReadAllText(full));
            return json;
        }

        void StartEvents(List<StageObject> objects)
        {
            foreach (var o in objects)
            {
                if (o.IsDestroyed || !o.ActiveInHierarchy) continue;
                foreach (var ev in o.Events)
                    if (ev.DocumentEnabled) ev.Instance?.Enable();
            }
        }

        internal void ActivityChanged(StageObject obj)
        {
            foreach (var o in obj.SelfAndDescendants())
            {
                bool on = o.ActiveInHierarchy;
                foreach (var ev in o.Events)
                {
                    if (ev.Instance == null) continue;
                    if (on && ev.DocumentEnabled) ev.Instance.Enable();
                    else ev.Instance.Disable();
                }
            }
        }

        /// <summary>Removes an object and its children at the end of the frame, or after a delay in game seconds.</summary>
        public void Destroy(StageObject obj, double delay = 0)
        {
            if (obj.IsDestroyed) return;
            if (delay > 0) delayedDestroys.Add(new KeyValuePair<StageObject, double>(obj, Host.Time + delay));
            else if (!destroyQueue.Contains(obj)) destroyQueue.Add(obj);
        }

        void DestroyNow(StageObject obj)
        {
            if (obj.IsDestroyed) return;
            var all = new List<StageObject>(obj.SelfAndDescendants());
            foreach (var o in all)
            {
                o.IsDestroyed = true;
                foreach (var ev in o.Events)
                    if (ev.Instance != null) Host.Unload(ev.Instance);
                Host.Variables.ForgetOwner(o);
                contacts.Remove(o);
                if (pressed == o) pressed = null;
            }
            if (obj.Parent != null) obj.Parent.RemoveChild(obj); else roots.Remove(obj);
        }

        // ---------------------------------------------------------------- frames

        /// <summary>
        /// Advances the world by a frame. <paramref name="deltaTime"/> is game time (0 while paused),
        /// <paramref name="realDeltaTime"/> real time (defaults to game time).
        /// </summary>
        public void Step(double deltaTime, double? realDeltaTime = null)
        {
            DeltaTime = deltaTime;
            RealDeltaTime = realDeltaTime ?? deltaTime;
            Frame++;
            Host.Tick(deltaTime, RealDeltaTime);
            Clicks();
            StepMessages(RealDeltaTime);
            for (int i = delayedDestroys.Count - 1; i >= 0; i--)
                if (delayedDestroys[i].Value <= Host.Time)
                {
                    Destroy(delayedDestroys[i].Key);
                    delayedDestroys.RemoveAt(i);
                }
            UpdateContacts();
            foreach (var obj in destroyQueue.ToArray()) DestroyNow(obj);
            destroyQueue.Clear();
            if (pendingReload || pendingScene != null)
            {
                string? next = pendingScene ?? ScenePath;
                pendingScene = null;
                pendingReload = false;
                try
                {
                    if (next != null) LoadSceneFile(next);
                    else if (Scene != null) LoadScene(Scene);
                }
                catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
                {
                    Log("error", $"Load scene: {next}: {e.Message}");
                }
            }
        }

        // ---------------------------------------------------------------- clicks

        void Clicks()
        {
            bool down = Input.IsMouseDown("leftButton") || Simulated.Contains("<Mouse>/leftButton");
            if (down && !pointerWasDown) pressed = Clickable(Input.Pointer);
            else if (!down && pointerWasDown)
            {
                var over = Clickable(Input.Pointer);
                if (over != null && over == pressed) Fire(over, StageNodes.OnClick, null, null);
                pressed = null;
            }
            pointerWasDown = down;
        }

        /// <summary>The front-most object under a point that has an On click Trigger.</summary>
        public StageObject? Clickable(Vector2 point)
        {
            var list = DrawList();
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i].Contains(point) && Listens(list[i], StageNodes.OnClick)) return list[i];
            return null;
        }

        // ---------------------------------------------------------------- overlaps

        static bool Listens(StageObject o, string trigger)
        {
            foreach (var ev in o.Events)
                if (ev.Instance != null && ev.Instance.IsEnabled && ev.Instance.Listens(trigger)) return true;
            return false;
        }

        /// <summary>The objects whose colliders overlap this one's now (active objects with a collider).</summary>
        public List<StageObject> Overlapping(StageObject obj, float slack = 0)
        {
            var list = new List<StageObject>();
            if (obj.IsDestroyed || obj.Collider == "none" || !obj.ActiveInHierarchy) return list;
            foreach (var other in AllObjects())
            {
                if (other == obj || other.Collider == "none" || other.IsDestroyed || !other.ActiveInHierarchy) continue;
                if (other.IsSelfOrChildOf(obj) || obj.IsSelfOrChildOf(other)) continue;
                if (obj.Overlaps(other, slack)) list.Add(other);
            }
            return list;
        }

        void UpdateContacts()
        {
            var listeners = new List<StageObject>();
            foreach (var o in AllObjects())
                if (!o.IsDestroyed && o.Collider != "none" && o.ActiveInHierarchy && (Listens(o, StageNodes.OnEnter) || Listens(o, StageNodes.OnExit)))
                    listeners.Add(o);
            var gone = new List<StageObject>();
            foreach (var key in contacts.Keys)
                if (!listeners.Contains(key)) gone.Add(key);
            foreach (var key in gone) contacts.Remove(key);

            foreach (var obj in listeners)
            {
                if (obj.IsDestroyed) continue;
                contacts.TryGetValue(obj, out var before);
                var touching = Overlapping(obj);
                var now = new HashSet<StageObject>(touching);
                contacts[obj] = now;
                foreach (var other in touching)
                    if (before == null || !before.Contains(other)) Fire(obj, StageNodes.OnEnter, other, "tag");
                if (before != null)
                    foreach (var other in before)
                        if (!now.Contains(other)) Fire(obj, StageNodes.OnExit, other, "tag");
            }
        }

        /// <summary>Fires a Trigger type on an object's Events, with another object as the run's Target, filtered by a tag param.</summary>
        public int Fire(StageObject obj, string trigger, StageObject? other, string? tagParam)
        {
            int fired = 0;
            foreach (var ev in new List<StageEvent>(obj.Events))
            {
                if (ev.Instance == null || !ev.Instance.IsEnabled) continue;
                fired += ev.Instance.Fire(trigger, new RunArgs(null, other, null), t =>
                {
                    if (tagParam == null || other == null) return true;
                    string tag = t.TryGetLiteral(tagParam, out var v) && v.Kind == ValueKind.Text ? v.AsText : "";
                    return tag.Length == 0 || other.HasTag(tag);
                });
            }
            return fired;
        }

        /// <summary>
        /// Moves an object by an offset on screen. A solid object stops at other solid objects (each
        /// axis on its own, so it slides along walls). Returns the offset it actually moved.
        /// </summary>
        public Vector2 Move(StageObject obj, Vector2 offset)
        {
            if (offset == Vector2.Zero) return offset;
            if (obj.Collider != "solid" || !obj.ActiveInHierarchy)
            {
                obj.WorldPosition += offset;
                return offset;
            }
            var start = obj.WorldPosition;
            obj.WorldPosition = start + new Vector2(offset.X, 0);
            float x = Block(obj, offset.X, axis: 0);
            obj.WorldPosition = start + new Vector2(x, offset.Y);
            float y = Block(obj, offset.Y, axis: 1);
            obj.WorldPosition = start + new Vector2(x, y);
            return new Vector2(x, y);
        }

        float Block(StageObject obj, float moved, int axis)
        {
            if (moved == 0) return 0;
            foreach (var other in Overlapping(obj))
            {
                if (other.Collider != "solid") continue;
                var (a0, a1) = obj.Bounds;
                var (b0, b1) = other.Bounds;
                float push = axis == 0
                    ? (moved > 0 ? b0.X - a1.X : b1.X - a0.X)
                    : (moved > 0 ? b0.Y - a1.Y : b1.Y - a0.Y);
                // Only push back as far as this frame's move: deeper overlaps were there before.
                if (Math.Abs(push) > Math.Abs(moved) + 0.01f) continue;
                moved += push;
                var p = obj.WorldPosition;
                obj.WorldPosition = axis == 0 ? new Vector2(p.X + push, p.Y) : new Vector2(p.X, p.Y + push);
            }
            return moved;
        }

        // ---------------------------------------------------------------- messages

        /// <summary>Shows a message at the bottom of the screen. The same text again restarts its timer.</summary>
        public void ShowMessage(string text, double seconds)
        {
            seconds = Math.Max(0.1, seconds);
            foreach (var m in messages)
                if (m.Text == text) { m.Left = seconds; return; }
            messages.Add(new StageMessage(text, seconds));
            while (messages.Count > MaxMessages) messages.RemoveAt(0);
        }

        void StepMessages(double real)
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                messages[i].Left -= real;
                if (messages[i].Left <= 0) messages.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- params

        /// <summary>A path relative to the scene's folder, made absolute.</summary>
        public string AssetPath(string path) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Folder, path));

        /// <summary>The Host's object resolver: self, target, <c>#index</c> (the Event's References) or a path.</summary>
        object? Resolve(EventInstance ev, RunArgs args, Reference? reference)
        {
            var owner = ev.Owner as StageEvent;
            string path = reference?.Path ?? "self";
            if (path.Length == 0 || path == "self") return owner != null && !owner.Object.IsDestroyed ? owner.Object : null;
            if (path == "target") return args.Target is StageObject t && !t.IsDestroyed ? t : null;
            if (path[0] == '#' && int.TryParse(path.Substring(1), out int index))
            {
                string? at = owner?.Reference(index);
                return at == null ? null : Find(at, owner!.Object);
            }
            return Find(path, owner?.Object);
        }

        /// <summary>The object an object parameter names, or an error that ends the run.</summary>
        public StageObject Object(NodeContext ctx, string param)
        {
            var reference = ctx.Reference(param);
            if (Resolve(ctx.Event, ctx.Args, reference) is StageObject found) return found;
            string path = reference?.Path ?? "self";
            string what = path == "target" ? "this run has no Target object" : $"object '{path}' was not found";
            throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {what}");
        }

        /// <summary>
        /// The file an asset parameter names, made absolute, or null when it is empty: <c>"#index"</c>
        /// (the Event's References) or a path relative to the scene file. A missing file ends the run.
        /// </summary>
        public string? Asset(NodeContext ctx, string param)
        {
            var reference = ctx.Reference(param);
            if (reference == null || reference.Path.Length == 0) return null;
            string path = reference.Path;
            if (path[0] == '#' && int.TryParse(path.Substring(1), out int index))
                path = (ctx.Event.Owner as StageEvent)?.Reference(index)
                    ?? throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: the Event has no reference {reference.Path}");
            string full = AssetPath(path);
            if (!File.Exists(full)) throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: there is no file at '{path}'");
            return full;
        }

        static string NameOf(object obj) => obj switch
        {
            StageObject o => o.IsDestroyed ? o.Name + " (destroyed)" : o.Name,
            StageEvent e => e.Object.Name,
            _ => obj.ToString() ?? "?",
        };

        // ---------------------------------------------------------------- logs

        public void Log(string level, string text) => Logger?.Invoke(level, text);

        static void DefaultLogger(string level, string text)
        {
            if (level == "info") Console.WriteLine("[Strand] " + text);
            else Console.Error.WriteLine($"[Strand] {level}: {text}");
        }

        static string Describe(Run run) => run.Event.Owner is StageEvent e ? e.ToString() : run.Event.Document.Name ?? "Event";

        void OnRunFailed(Run run)
        {
            if (run.Reason == ErrorCodes.Exception) return;
            string where = run.ErrorAt != null ? $" at {run.ErrorAt}" : "";
            string why = run.ErrorMessage != null ? " " + run.ErrorMessage : "";
            Log("error", $"{Describe(run)}: run {run.Id} stopped{where} ({run.Reason}).{why}");
        }
    }
}

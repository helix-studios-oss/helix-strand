#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Unity
{
    /// <summary>
    /// More of the <c>unity</c> catalog: finding objects as lists, geometry, transforms, physics (3D and 2D),
    /// pooling and the application. Objects come back as object values (<see cref="Host.ObjectValue"/>),
    /// so variables and lists can keep them.
    /// </summary>
    public static class UnityMoreNodes
    {
        public const string OnEnabled = "unity.lifecycle.on-enable@1";
        public const string OnVisible = "unity.lifecycle.on-visible@1";
        public const string OnInvisible = "unity.lifecycle.on-invisible@1";
        public const string OnFocus = "unity.app.on-focus@1";
        public const string OnCollisionExit = "unity.physics.on-collision-exit@1";

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] Platforms = { "editor", "windows", "mac", "linux", "android", "ios", "web", "console", "mobile", "desktop" };

        public static void AddTo(NodeCatalog catalog)
        {
            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(OnEnabled, "When enabled")
                .WithDescription("Fires every time this object is turned on, the first time too. Pooled objects use it to start over when they are reused.")
                .WithIcon("power").WithSummary("When this object is enabled"));
            catalog.Add(NodeDescriptor.Trigger(OnVisible, "When seen by a camera")
                .WithDescription("Fires when a camera starts to show this object's Renderer (the Scene view counts in the Editor).")
                .WithIcon("eye").WithSummary("When a camera starts to see this object"));
            catalog.Add(NodeDescriptor.Trigger(OnInvisible, "When no camera sees it")
                .WithDescription("Fires when no camera shows this object's Renderer any more: pause far away effects or despawn what fell off screen.")
                .WithIcon("eye-off").WithSummary("When no camera sees this object"));
            catalog.Add(NodeDescriptor.Trigger(OnFocus, "When the game gains or loses focus",
                    Enum("focus", "lost", "lost", "gained").WithOptionLabel("lost", "loses focus").WithOptionLabel("gained", "gains focus"))
                .WithDescription("Fires when the player switches to another window or app and back: open the pause menu when it loses focus.")
                .WithIcon("monitor-play").WithSummary("When the game {focus}"));
            catalog.Add(NodeDescriptor.Trigger(OnCollisionExit, "On collision end", String("tag").WithHint("tag"))
                .WithDescription("Fires when this object's collider stops touching another one. The other object becomes the run's Target.")
                .WithIcon("boxes").WithSummary("When a collision ends[ with tag {tag}]"));

            // ---- finding objects
            catalog.Add(NodeDescriptor.ForSignal("unity.find.tagged@1", "Objects with tag", ParamType.Values,
                    c => Objects(c, Tagged(c.Text("tag"))), String("tag", "Enemy").WithHint("tag"))
                .WithDescription("Every active object with a tag, as a list.")
                .WithIcon("tag").WithSummary("Objects with tag {tag}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.find.with-component@1", "Objects with component", ParamType.Values,
                    c => Objects(c, WithComponent(c.Text("component"))),
                    String("component", "Character").WithDescription("The component's name, such as Character, Agent, Light or Rigidbody (Strand's own are found without the word Strand)."))
                .WithDescription("Every active object that has a kind of component, as a list: all the characters, all the lights.")
                .WithIcon("blocks").WithSummary("Objects with {component}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.find.children@1", "Children of", ParamType.Values, Children,
                    Object("target"), Bool("all").WithDescription("Also their children, and so on."))
                .WithDescription("The active objects inside an object, as a list: the markers of a route, the slots of a shelf.")
                .WithIcon("layers").WithSummary("Children of {target}[, all levels: {all}]"));
            catalog.Add(NodeDescriptor.ForSignal("unity.find.nearest@1", "Nearest", ParamType.Object, Nearest,
                    ParamDescriptor.Values("list"), Object("to"), Number("within", 0).WithDescription("Only closer than this (0: any distance)."))
                .WithDescription("The object of a list that is nearest to another, or nothing when the list has none.")
                .WithIcon("locate-fixed").WithSummary("Nearest of {list} to {to}[ within {within} m]"));
            catalog.Add(NodeDescriptor.ForSignal("unity.find.by-distance@1", "Sorted by distance", ParamType.Values, ByDistance,
                    ParamDescriptor.Values("list"), Object("to"),
                    Enum("order", "nearest", "nearest", "farthest").WithOptionLabel("nearest", "nearest first").WithOptionLabel("farthest", "farthest first"))
                .WithDescription("The objects of a list in order of distance to another object.")
                .WithIcon("arrow-up-down").WithSummary("{list} by distance to {to}[, {order}]"));
            catalog.Add(NodeDescriptor.ForSignal("unity.gameobject.parent@1", "Parent of", ParamType.Object,
                    c => c.Host.ObjectValue(Targets.GameObject(c, "target").transform.parent is Transform p ? p.gameObject : null), Object("target"))
                .WithDescription("The object that holds this one, or nothing at the top of the scene.")
                .WithIcon("arrow-up-from-line").WithSummary("Parent of {target}"));

            // ---- geometry
            catalog.Add(NodeDescriptor.ForSignal("unity.math.distance@1", "Distance", ParamType.Number,
                    c => Value.FromNumber(UnityEngine.Vector3.Distance(Pos(c, "a"), Pos(c, "b"))), Object("a"), Object("b"))
                .WithDescription("Meters between two objects.").WithIcon("ruler").WithSummary("Distance from {a} to {b}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.point-distance@1", "Distance between points", ParamType.Number,
                    c => Value.FromNumber(UnityEngine.Vector3.Distance(V(c, "a"), V(c, "b"))), Vector3("a"), Vector3("b"))
                .WithDescription("Meters between two positions.").WithIcon("ruler").WithSummary("Distance from {a} to {b}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.direction@1", "Direction", ParamType.Vector3, Direction,
                    Object("from"), Object("to"), Bool("flat", true).WithDescription("Ignore height: the direction along the ground."))
                .WithDescription("The direction from one object to another, 1 m long.").WithIcon("move-right").WithSummary("Direction from {from} to {to}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.angle@1", "Angle to", ParamType.Number, AngleTo, Object("from"), Object("to"))
                .WithDescription("Degrees between where an object faces and another object, along the ground: 0 straight ahead, 90 to its right, -90 to its left, 180 behind.")
                .WithIcon("compass").WithSummary("Angle from {from} to {to}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.point-near@1", "Point near", ParamType.Vector3,
                    c => Vec(Targets.GameObject(c, "target").transform.TransformPoint(V(c, "offset"))), Object("target"), Vector3("offset", 0, 0, 2))
                .WithDescription("A position next to an object, in its own directions: (0, 0, 2) is 2 m in front of it.")
                .WithIcon("map-pin").WithSummary("{offset} from {target}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.vector-part@1", "Part of vector", ParamType.Number, VectorPart,
                    Vector3("vector"), Enum("part", "x", "x", "y", "z", "length"))
                .WithDescription("One number of a vector (x, y or z), or its length.").WithIcon("move-3d").WithSummary("{part} of {vector}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.add-vectors@1", "Add vectors", ParamType.Vector3,
                    c => Vec(V(c, "a") + V(c, "b")), Vector3("a"), Vector3("b"))
                .WithDescription("The sum of two vectors: a position moved by an offset.").WithIcon("plus").WithSummary("{a} + {b}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.scale-vector@1", "Scale vector", ParamType.Vector3,
                    c => Vec(V(c, "vector") * (float)c.Number("by")), Vector3("vector"), Number("by", 2))
                .WithDescription("A vector multiplied by a number: a direction made longer or shorter.").WithIcon("scaling").WithSummary("{vector} × {by}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.transform.direction@1", "Facing direction", ParamType.Vector3, Facing,
                    Object("target"), Enum("axis", "forward", "forward", "right", "up"))
                .WithDescription("Where an object faces (or its right or up), 1 m long.").WithIcon("move-right").WithSummary("{axis} of {target}"));

            // ---- transforms
            catalog.Add(NodeDescriptor.Instruction("unity.transform.set-position@1", "Set position", () => SetPosition.Shared,
                    Object("target"), Vector3("position"))
                .WithDescription("Puts an object at a position at once (a teleport). For characters prefer the Character module's Teleport.")
                .WithIcon("map-pin").WithSummary("Put {target} at {position}"));
            catalog.Add(NodeDescriptor.Instruction("unity.transform.look-at@1", "Look at", () => LookAt.Shared,
                    Object("target"), Object("at"), Bool("flat", true).WithDescription("Only turn around the vertical axis."))
                .WithDescription("Turns an object at once to face another.").WithIcon("scan-eye").WithSummary("Turn {target} to face {at}"));
            catalog.Add(NodeDescriptor.Instruction("unity.transform.set-parent@1", "Set parent", () => SetParent.Shared,
                    Object("target"), Object("parent").WithDescription("Leave empty to move it to the top of the scene."),
                    Bool("keep-place", true).WithDescription("Stay where it is in the world; otherwise it jumps to the parent's position."))
                .WithDescription("Puts an object inside another, so it moves with it: a torch in a hand, a box on a platform.")
                .WithIcon("layers").WithSummary("Put {target} inside {parent}"));

            // ---- physics
            catalog.Add(NodeDescriptor.Instruction("unity.physics.add-force@1", "Push", () => AddForce.Shared,
                    Object("target"), Vector3("force", 0, 5, 0),
                    Enum("mode", "push", "push", "velocity", "force").WithOptionLabel("push", "a push (mass counts)").WithOptionLabel("velocity", "a speed change (mass ignored)").WithOptionLabel("force", "a force for this frame"),
                    Enum("space", "world", "world", "self"))
                .WithDescription("Pushes an object that has a Rigidbody or a Rigidbody 2D. 2D bodies use x and y.")
                .WithIcon("move-right").WithSummary("Push {target} by {force}[ as {mode}][ ({space} space)]"));
            catalog.Add(NodeDescriptor.Instruction("unity.physics.set-velocity@1", "Set velocity", () => SetVelocity.Shared,
                    Object("target"), Vector3("velocity"))
                .WithDescription("Sets the speed and direction of a Rigidbody or Rigidbody 2D: (0, 0, 0) stops it.")
                .WithIcon("gauge").WithSummary("Set velocity of {target} to {velocity}"));
            catalog.Add(NodeDescriptor.Instruction("unity.physics.explode@1", "Explosion", () => Explode.Shared,
                    Object("at"), Vector3("offset"), Number("radius", 5), Number("force", 10), Number("lift", 1).WithDescription("Extra push upward, so things fly."))
                .WithDescription("Pushes every Rigidbody and Rigidbody 2D in a radius away from a point, harder the closer it is.")
                .WithIcon("zap").WithSummary("Explosion at {at}[ + {offset}], {radius} m, force {force}"));
            catalog.Add(NodeDescriptor.ForSignal("unity.physics.overlap@1", "Objects in area", ParamType.Values, Overlap,
                    Object("at"), Vector3("offset"), Enum("shape", "sphere", "sphere", "box", "circle-2d", "box-2d"),
                    Vector3("size", 3, 3, 3).WithDescription("A sphere or circle uses x as its radius; a box uses the whole size."),
                    String("tag").WithHint("tag").WithDescription("Only objects with this tag (empty: any)."))
                .WithDescription("Every object whose collider is inside an area, nearest first: who is in the blast, which crates are on the plate.")
                .WithIcon("scan").WithSummary("Objects in {shape} {size} at {at}[ with tag {tag}]"));
            catalog.Add(NodeDescriptor.ForCondition("unity.physics.ray-hits@1", "Ray hits",
                    c => Ray(c, out _, out _), RayParams())
                .WithDescription("True when a straight line from an object hits something within a distance (the object's own colliders are skipped). With a tag, the first thing hit must have it: a line of sight.")
                .WithIcon("crosshair").WithSummary("Ray from {from} toward {direction} hits[ {tag}] within {distance} m"));
            catalog.Add(NodeDescriptor.ForSignal("unity.physics.ray-object@1", "Object hit by ray", ParamType.Object,
                    c => c.Host.ObjectValue(Ray(c, out var go, out _) ? go : null), RayParams())
                .WithDescription("What a straight line from an object hits first, or nothing.")
                .WithIcon("crosshair").WithSummary("What a ray from {from} toward {direction} hits"));
            catalog.Add(NodeDescriptor.ForSignal("unity.physics.ray-point@1", "Point hit by ray", ParamType.Vector3,
                    c => Vec(Ray(c, out _, out var point) ? point : Origin(c) + RayDirection(c) * (float)c.Number("distance")), RayParams())
                .WithDescription("Where a straight line from an object hits, or its far end when it hits nothing: for lasers and aim points.")
                .WithIcon("crosshair").WithSummary("Where a ray from {from} toward {direction} hits"));

            // ---- application
            catalog.Add(NodeDescriptor.ForCondition("unity.app.platform@1", "Platform is", IsPlatform, Enum("platform", "mobile", Platforms))
                .WithDescription("True when the game runs on a platform: show touch controls on mobile, other texts on consoles.")
                .WithIcon("monitor-play").WithSummary("Running on {platform}"));
            catalog.Add(NodeDescriptor.Instruction("unity.app.quit@1", "Quit game", () => Quit.Shared)
                .WithDescription("Closes the game (in the Editor it stops Play mode).").WithIcon("power").WithSummary("Quit the game"));
            catalog.Add(NodeDescriptor.Instruction("unity.app.time-scale@1", "Set time scale", () => new TimeScale(),
                    Number("scale", 1).WithDescription("1 normal, 0.5 slow motion, 0 paused."), Number("seconds", 0).WithDescription("Ease to it over this many real seconds."))
                .WithDescription("Slows down, speeds up or pauses game time: slow motion, pause menus. Waits that use real time keep going.")
                .WithIcon("timer").WithSummary("Set time scale to {scale}[ over {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction("unity.app.cursor@1", "Set cursor", () => SetCursor.Shared,
                    Bool("visible", true), Enum("lock", "none", "none", "locked", "confined").WithOptionLabel("locked", "locked in the middle").WithOptionLabel("confined", "kept in the window"))
                .WithDescription("Shows or hides the mouse cursor and locks it: free it for menus, lock it for aiming.")
                .WithIcon("mouse-pointer-click").WithSummary("Cursor visible: {visible}[, {lock}]"));
            catalog.Add(NodeDescriptor.Instruction("unity.pool.prepare@1", "Prepare copies", () => PreparePool.Shared,
                    Asset("prefab").WithHint("prefab"), Integer("count", 10))
                .WithDescription("Makes copies of a prefab ahead of time, off, so Spawn with Reuse gets them without a hitch: bullets, coins, effects.")
                .WithIcon("boxes").WithSummary("Prepare {count} copies of {prefab}"));
        }

        // ---- helpers

        static Vector3 V(NodeContext c, string name)
        {
            var v = c.Vector(name);
            return new Vector3((float)v[0], (float)v[1], v.Count > 2 ? (float)v[2] : 0f);
        }

        static Value Vec(Vector3 v) => Value.FromVector(v.x, v.y, v.z);

        static Vector3 Pos(NodeContext c, string name) => Targets.GameObject(c, name).transform.position;

        /// <summary>Objects as a list of object values.</summary>
        public static Value Objects(NodeContext c, IEnumerable<GameObject> objects)
        {
            var items = new List<Value>();
            foreach (var go in objects) if (go != null) items.Add(c.Host.ObjectValue(go));
            return Value.FromList(items.ToArray());
        }

        /// <summary>The GameObjects of a list parameter (items that are not objects, or are gone, are skipped).</summary>
        public static List<GameObject> ObjectsOf(NodeContext c, string listParam)
        {
            var result = new List<GameObject>();
            foreach (var item in c.Values(listParam))
            {
                if (item.Kind != ValueKind.Reference || item.AsReference.Kind != "object") continue;
                var go = Targets.AsGameObject(c.Host.ResolveObject(c.Event, c.Args, item.AsReference));
                if (go != null) result.Add(go);
            }
            return result;
        }

        static IEnumerable<GameObject> Tagged(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return Array.Empty<GameObject>();
            try { return GameObject.FindGameObjectsWithTag(tag); }
            catch (UnityException) { return Array.Empty<GameObject>(); } // the tag is not defined in this project
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Type?> ComponentTypes = new Dictionary<string, Type?>(StringComparer.OrdinalIgnoreCase);

        /// <summary>A component type by name: Strand's own first (Character finds StrandCharacter), then Unity's, then any.</summary>
        public static Type? ComponentType(string name)
        {
            name = name.Trim();
            if (name.Length == 0) return null;
            if (ComponentTypes.TryGetValue(name, out var cached)) return cached;
            Type? strand = null, unity = null, any = null;
#if UNITY_6000_7_OR_NEWER
            foreach (var assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
#else
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
#endif
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null)!; }
                foreach (var t in types)
                {
                    if (!typeof(Component).IsAssignableFrom(t)) continue;
                    if (string.Equals(t.Name, "Strand" + name, StringComparison.OrdinalIgnoreCase) && (t.Namespace ?? "").StartsWith("Strand")) strand ??= t;
                    else if (string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        if ((t.Namespace ?? "").StartsWith("Strand")) strand ??= t;
                        else if ((t.Namespace ?? "").StartsWith("UnityEngine")) unity ??= t;
                        else any ??= t;
                    }
                }
            }
            return ComponentTypes[name] = strand ?? unity ?? any;
        }

        static IEnumerable<GameObject> WithComponent(string name)
        {
            var type = ComponentType(name);
            if (type == null) yield break;
#if UNITY_6000_7_OR_NEWER
            var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Exclude);
#else
            var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.None);
#endif
            var seen = new HashSet<GameObject>();
            foreach (var o in found)
                if (o is Component c && c != null && seen.Add(c.gameObject)) yield return c.gameObject;
        }

        static Value Children(NodeContext c)
        {
            var root = Targets.GameObject(c, "target").transform;
            var list = new List<GameObject>();
            if (c.Bool("all"))
            {
                foreach (var t in root.GetComponentsInChildren<Transform>()) if (t != root) list.Add(t.gameObject);
            }
            else
            {
                foreach (Transform t in root) if (t.gameObject.activeInHierarchy) list.Add(t.gameObject);
            }
            return Objects(c, list);
        }

        static Value Nearest(NodeContext c)
        {
            var to = Pos(c, "to");
            double within = c.Number("within");
            GameObject? best = null;
            float bestD = float.MaxValue;
            foreach (var go in ObjectsOf(c, "list"))
            {
                float d = UnityEngine.Vector3.Distance(go.transform.position, to);
                if (within > 0 && d > within) continue;
                if (d < bestD) { bestD = d; best = go; }
            }
            return c.Host.ObjectValue(best);
        }

        static Value ByDistance(NodeContext c)
        {
            var to = Pos(c, "to");
            var list = ObjectsOf(c, "list");
            int sign = c.Enum("order") == "farthest" ? -1 : 1;
            list.Sort((a, b) => sign * (a.transform.position - to).sqrMagnitude.CompareTo((b.transform.position - to).sqrMagnitude));
            return Objects(c, list);
        }

        static Value Direction(NodeContext c)
        {
            var d = Pos(c, "to") - Pos(c, "from");
            if (c.Bool("flat")) d.y = 0;
            return Vec(d.sqrMagnitude > 1e-8f ? d.normalized : UnityEngine.Vector3.zero);
        }

        static Value AngleTo(NodeContext c)
        {
            var from = Targets.GameObject(c, "from").transform;
            var d = Pos(c, "to") - from.position;
            d.y = 0;
            var forward = from.forward;
            forward.y = 0;
            if (d.sqrMagnitude < 1e-8f || forward.sqrMagnitude < 1e-8f) return Value.FromNumber(0);
            return Value.FromNumber(Math.Round(UnityEngine.Vector3.SignedAngle(forward, d, UnityEngine.Vector3.up), 2));
        }

        static Value VectorPart(NodeContext c)
        {
            var v = V(c, "vector");
            return Value.FromNumber(c.Enum("part") switch { "x" => v.x, "y" => v.y, "z" => v.z, _ => v.magnitude });
        }

        static Value Facing(NodeContext c)
        {
            var t = Targets.GameObject(c, "target").transform;
            return Vec(c.Enum("axis") switch { "right" => t.right, "up" => t.up, _ => t.forward });
        }

        static bool IsPlatform(NodeContext c)
        {
            var p = Application.platform;
            bool mobile = Application.isMobilePlatform;
            bool console = Application.isConsolePlatform;
            return c.Enum("platform") switch
            {
                "editor" => Application.isEditor,
                "windows" => p == RuntimePlatform.WindowsPlayer || p == RuntimePlatform.WindowsEditor,
                "mac" => p == RuntimePlatform.OSXPlayer || p == RuntimePlatform.OSXEditor,
                "linux" => p == RuntimePlatform.LinuxPlayer || p == RuntimePlatform.LinuxEditor,
                "android" => p == RuntimePlatform.Android,
                "ios" => p == RuntimePlatform.IPhonePlayer,
                "web" => p == RuntimePlatform.WebGLPlayer,
                "console" => console,
                "mobile" => mobile,
                _ => !mobile && !console,
            };
        }

        // ---- rays and overlaps

        static ParamDescriptor[] RayParams() => new[]
        {
            Object("from"), Vector3("offset").WithDescription("Where the ray starts, from the object, in its own directions: (0, 1, 0) is 1 m up."),
            Vector3("direction", 0, 0, 1).WithDescription("In the object's own directions: (0, 0, 1) is straight ahead."),
            Number("distance", 10), String("tag").WithHint("tag"), Bool("2d").WithDescription("Use 2D colliders."),
        };

        static Vector3 Origin(NodeContext c) => Targets.GameObject(c, "from").transform.TransformPoint(V(c, "offset"));

        static Vector3 RayDirection(NodeContext c)
        {
            var d = Targets.GameObject(c, "from").transform.TransformDirection(V(c, "direction"));
            return d.sqrMagnitude > 1e-8f ? d.normalized : UnityEngine.Vector3.forward;
        }

        static bool Ray(NodeContext c, out GameObject? hitObject, out Vector3 point)
        {
            var from = Targets.GameObject(c, "from").transform;
            var origin = Origin(c);
            var dir = RayDirection(c);
            float distance = Mathf.Max(0f, (float)c.Number("distance"));
            string tag = c.Text("tag");
            hitObject = null;
            point = origin + dir * distance;
            if (c.Bool("2d"))
            {
                foreach (var h in Physics2D.RaycastAll(origin, dir, distance))
                {
                    if (h.collider == null || h.collider.isTrigger || h.collider.transform.IsChildOf(from)) continue;
                    hitObject = Owner(h.collider.attachedRigidbody, h.collider.gameObject);
                    point = h.point;
                    return tag.Length == 0 || hitObject.CompareTag(tag);
                }
                return false;
            }
            var hits = Physics.RaycastAll(origin, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(from)) continue;
                hitObject = Owner(h.rigidbody, h.collider.gameObject);
                point = h.point;
                return tag.Length == 0 || hitObject.CompareTag(tag);
            }
            return false;
        }

        // The object a collider stands for: its Rigidbody's, so a hit on an arm finds the character.
        static GameObject Owner(Component? body, GameObject collider) => body != null ? body.gameObject : collider;

        static Value Overlap(NodeContext c)
        {
            var at = Targets.GameObject(c, "at").transform;
            var center = at.TransformPoint(V(c, "offset"));
            var size = V(c, "size");
            string tag = c.Text("tag");
            var found = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            void Add(GameObject go)
            {
                if ((tag.Length == 0 || go.CompareTag(tag)) && seen.Add(go)) found.Add(go);
            }
            switch (c.Enum("shape"))
            {
                case "box":
                    foreach (var col in Physics.OverlapBox(center, size * 0.5f, at.rotation, ~0, QueryTriggerInteraction.Collide)) Add(Owner(col.attachedRigidbody, col.gameObject));
                    break;
                case "circle-2d":
                    foreach (var col in Physics2D.OverlapCircleAll(center, size.x)) Add(Owner(col.attachedRigidbody, col.gameObject));
                    break;
                case "box-2d":
                    foreach (var col in Physics2D.OverlapBoxAll(center, new Vector2(size.x, size.y), at.eulerAngles.z)) Add(Owner(col.attachedRigidbody, col.gameObject));
                    break;
                default:
                    foreach (var col in Physics.OverlapSphere(center, size.x, ~0, QueryTriggerInteraction.Collide)) Add(Owner(col.attachedRigidbody, col.gameObject));
                    break;
            }
            found.Sort((a, b) => (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));
            return Objects(c, found);
        }

        // ---- instructions

        sealed class SetPosition : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly SetPosition Shared = new SetPosition();

            protected override Step Enter(InstructionContext ctx)
            {
                var go = Targets.GameObject(ctx, "target");
                var position = V(ctx, "position");
                // A Character Controller would put it back where it was: move it with the controller off.
                var controller = go.GetComponent<CharacterController>();
                bool was = controller != null && controller.enabled;
                if (was) controller!.enabled = false;
                if (go.TryGetComponent<Rigidbody>(out var body)) body.position = position;
                go.transform.position = position;
                if (was) controller!.enabled = true;
                Physics.SyncTransforms();
                return Step.Next;
            }
        }

        sealed class LookAt : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly LookAt Shared = new LookAt();

            protected override Step Enter(InstructionContext ctx)
            {
                var t = Targets.GameObject(ctx, "target").transform;
                var d = Pos(ctx, "at") - t.position;
                if (ctx.Bool("flat")) d.y = 0;
                if (d.sqrMagnitude > 1e-8f) t.rotation = Quaternion.LookRotation(d.normalized, UnityEngine.Vector3.up);
                return Step.Next;
            }
        }

        sealed class SetParent : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly SetParent Shared = new SetParent();

            protected override Step Enter(InstructionContext ctx)
            {
                var t = Targets.GameObject(ctx, "target").transform;
                var parent = ctx.Reference("parent") == null ? null : Targets.GameObject(ctx, "parent").transform;
                t.SetParent(parent, ctx.Bool("keep-place"));
                return Step.Next;
            }
        }

        static void Bodies(GameObject go, out Rigidbody? body, out Rigidbody2D? body2D)
        {
            body = go.GetComponentInParent<Rigidbody>();
            body2D = body == null ? go.GetComponentInParent<Rigidbody2D>() : null;
            if (body == null && body2D == null)
                throw new StrandException(ErrorCodes.InvalidValue, go.name + " has no Rigidbody or Rigidbody 2D");
        }

        static Vector3 GetVelocity(Rigidbody body) =>
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity;
#else
            body.velocity;
#endif

        sealed class AddForce : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly AddForce Shared = new AddForce();

            protected override Step Enter(InstructionContext ctx)
            {
                var go = Targets.GameObject(ctx, "target");
                Bodies(go, out var body, out var body2D);
                var force = V(ctx, "force");
                if (ctx.Enum("space") == "self") force = go.transform.TransformDirection(force);
                string mode = ctx.Enum("mode");
                if (body != null)
                    body.AddForce(force, mode == "velocity" ? ForceMode.VelocityChange : mode == "force" ? ForceMode.Force : ForceMode.Impulse);
                else if (mode == "velocity")
                    body2D!.linearVelocity += new Vector2(force.x, force.y);
                else
                    body2D!.AddForce(new Vector2(force.x, force.y), mode == "force" ? ForceMode2D.Force : ForceMode2D.Impulse);
                return Step.Next;
            }
        }

        sealed class SetVelocity : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly SetVelocity Shared = new SetVelocity();

            protected override Step Enter(InstructionContext ctx)
            {
                Bodies(Targets.GameObject(ctx, "target"), out var body, out var body2D);
                var v = V(ctx, "velocity");
#if UNITY_6000_0_OR_NEWER
                if (body != null) body.linearVelocity = v;
#else
                if (body != null) body.velocity = v;
#endif
                else body2D!.linearVelocity = new Vector2(v.x, v.y);
                return Step.Next;
            }
        }

        sealed class Explode : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly Explode Shared = new Explode();

            protected override Step Enter(InstructionContext ctx)
            {
                var center = Targets.GameObject(ctx, "at").transform.TransformPoint(V(ctx, "offset"));
                float radius = Mathf.Max(0.01f, (float)ctx.Number("radius"));
                float force = (float)ctx.Number("force");
                float lift = (float)ctx.Number("lift");
                var pushed = new HashSet<UnityEngine.Object>();
                foreach (var col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    var body = col.attachedRigidbody;
                    if (body == null || body.isKinematic || !pushed.Add(body)) continue;
                    body.AddExplosionForce(force, center, radius, lift, ForceMode.Impulse);
                }
                foreach (var col in Physics2D.OverlapCircleAll(center, radius))
                {
                    var body = col.attachedRigidbody;
                    if (body == null || body.bodyType != RigidbodyType2D.Dynamic || !pushed.Add(body)) continue;
                    Vector2 d = body.worldCenterOfMass - (Vector2)center;
                    float k = 1f - Mathf.Clamp01(d.magnitude / radius);
                    var dir = d.sqrMagnitude > 1e-6f ? d.normalized : UnityEngine.Vector2.up;
                    body.AddForce((dir + UnityEngine.Vector2.up * lift * 0.2f).normalized * force * k, ForceMode2D.Impulse);
                }
                return Step.Next;
            }
        }

        sealed class Quit : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly Quit Shared = new Quit();

            protected override Step Enter(InstructionContext ctx)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return Step.Next;
            }
        }

        sealed class TimeScale : Instruction
        {
            float from, to, start, seconds;

            protected override Step Enter(InstructionContext ctx)
            {
                from = Time.timeScale;
                to = Mathf.Max(0f, (float)ctx.Number("scale"));
                seconds = Mathf.Max(0f, (float)ctx.Number("seconds"));
                start = Time.unscaledTime;
                if (seconds <= 0f)
                {
                    Time.timeScale = to;
                    return Step.Next;
                }
                return Step.Running;
            }

            protected override Step Tick(InstructionContext ctx)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - start) / seconds);
                Time.timeScale = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
                return k >= 1f ? Step.Next : Step.Running;
            }
        }

        sealed class SetCursor : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly SetCursor Shared = new SetCursor();

            protected override Step Enter(InstructionContext ctx)
            {
                Cursor.visible = ctx.Bool("visible");
                Cursor.lockState = ctx.Enum("lock") switch { "locked" => CursorLockMode.Locked, "confined" => CursorLockMode.Confined, _ => CursorLockMode.None };
                return Step.Next;
            }
        }

        sealed class PreparePool : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly PreparePool Shared = new PreparePool();

            protected override Step Enter(InstructionContext ctx)
            {
                var prefab = Targets.Asset<GameObject>(ctx, "prefab") ?? throw new StrandException(ErrorCodes.InvalidValue, "Prepare copies: choose a prefab");
                StrandPool.Prepare(prefab, (int)Math.Max(0, Math.Min(1000, ctx.Integer("count"))));
                return Step.Next;
            }
        }
    }
}

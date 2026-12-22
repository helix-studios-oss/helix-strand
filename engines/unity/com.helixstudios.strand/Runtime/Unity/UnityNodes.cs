#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Unity
{
    /// <summary>
    /// The <c>unity</c> catalog: Triggers, Instructions, Conditions and Signals that use Unity.
    /// Object parameters left empty mean the Event's own GameObject ("Self").
    /// </summary>
    public static class UnityNodes
    {
        public const string OnKeyDown = "unity.input.on-key-down@1";
        public const string OnTriggerEnter = "unity.physics.on-trigger-enter@1";
        public const string OnTriggerExit = "unity.physics.on-trigger-exit@1";
        public const string OnCollisionEnter = "unity.physics.on-collision-enter@1";
        public const string OnClick = "unity.ui.on-click@1";
        public const string KeepMovingId = "unity.transform.keep-moving@1";

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Triggers
            catalog.Add(NodeDescriptor.Trigger(OnKeyDown, "On key down", Enum("key", "space", StrandInput.KeyNames))
                .WithDescription("Fires when a key is pressed."));
            catalog.Add(NodeDescriptor.Trigger(OnTriggerEnter, "On trigger enter", String("tag"))
                .WithDescription("Fires when a collider enters this object's trigger collider. Leave the tag empty to accept any object. The other object becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnTriggerExit, "On trigger exit", String("tag"))
                .WithDescription("Fires when a collider leaves this object's trigger collider. The other object becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnCollisionEnter, "On collision", String("tag"))
                .WithDescription("Fires when this object's (non-trigger) collider hits another one. Needs a Rigidbody on one of them. The other object becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnClick, "On click")
                .WithDescription("Fires when the UI Button on this object is clicked (uGUI)."));

            // Instructions
            catalog.Add(NodeDescriptor.Instruction("unity.transform.move-by@1", "Move by", () => new MoveBy(),
                    Object("target"), Vector3("offset", 0, 1, 0), Number("duration", 1), Enum("ease", "smooth", "smooth", "linear"), Enum("space", "world", "world", "self"))
                .WithDescription("Moves an object by an offset over a duration, then continues."));
            catalog.Add(NodeDescriptor.Instruction("unity.transform.rotate-by@1", "Rotate by", () => new RotateBy(),
                    Object("target"), Vector3("angles", 0, 90, 0), Number("duration", 1), Enum("ease", "smooth", "smooth", "linear"), Enum("space", "self", "self", "world"))
                .WithDescription("Rotates an object by Euler angles over a duration, then continues."));
            catalog.Add(NodeDescriptor.Instruction("unity.gameobject.set-active@1", "Set active", () => SetActive.Shared,
                    Object("target"), Bool("active"))
                .WithDescription("Activates or deactivates an object."));
            catalog.Add(NodeDescriptor.Instruction("unity.renderer.set-color@1", "Set color", () => SetColor.Shared,
                    Object("target"), Color("color", "#FFFFFF"))
                .WithDescription("Changes the color of an object's Renderer, SpriteRenderer or UI Graphic (Image, Text)."));
            catalog.Add(NodeDescriptor.Instruction("unity.ui.show-message@1", "Show message", () => ShowMessage.Shared,
                    Any("text", Json.JsonValue.FromString("")), Number("seconds", 3))
                .WithDescription("Shows a message at the bottom of the screen."));
            catalog.Add(NodeDescriptor.Instruction("unity.ui.set-text@1", "Set text", () => SetText.Shared,
                    Object("target"), Any("text", Json.JsonValue.FromString("")))
                .WithDescription("Changes the text of a UI Text, TextMeshPro or Text Mesh on the target. Use it for scores, timers and labels."));
            catalog.Add(NodeDescriptor.Instruction("unity.event.send-command@1", "Send command", () => SendCommand.Shared,
                    Object("target"), String("command", null).WithHint("command-name"),
                    Bool("children").WithDescription("Also send it to the target's active children, for example to every answer button of a panel."))
                .WithDescription("Runs the On command Triggers with this name on every Strand Event of the target. This Event's object becomes their Target."));
            catalog.Add(NodeDescriptor.Instruction("unity.gameobject.destroy@1", "Destroy", () => Destroy.Shared,
                    Object("target"), Number("delay", 0))
                .WithDescription("Destroys an object, after an optional delay in seconds. A copy made by Spawn with Reuse is turned off and kept for the next Spawn instead."));
            catalog.Add(NodeDescriptor.Instruction("unity.gameobject.spawn@1", "Spawn", () => Spawn.Shared,
                    Asset("prefab"), Object("at"), Vector3("offset"),
                    Bool("reuse").WithDescription("Take a copy that was destroyed (or prepared) instead of making a new one: many bullets, coins or effects without hitches."),
                    Enum("scope", "local", "global", "local"),
                    String("save-as").WithHint("variable-name").WithDescription("A variable that keeps the new copy, to move, change or destroy it later."))
                .WithDescription("Creates a copy of a prefab at an object's position, plus an offset."));
            catalog.Add(NodeDescriptor.Instruction("unity.scene.load@1", "Load scene", () => LoadScene.Shared,
                    String("scene", null))
                .WithDescription("Loads a scene by name. The scene must be in the Build Profile's scene list."));
            catalog.Add(NodeDescriptor.Instruction("unity.scene.reload@1", "Reload scene", () => ReloadScene.Shared)
                .WithDescription("Loads the current scene again, for a Play again button. Variables keep their values: reset them in an On start Event."));
            catalog.Add(NodeDescriptor.Instruction(KeepMovingId, "Keep moving", () => new KeepMoving(),
                    Object("target"), Vector3("velocity", 0, 1, 0), Enum("space", "world", "world", "self"))
                .WithDescription("Moves an object every frame at a velocity in units per second, until the run ends. Bullets, falling enemies, conveyor belts. The velocity is read every frame, so it can come from a Signal."));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition("unity.input.is-key-held@1", "Is key held",
                c => StrandInput.IsHeld(c.Enum("key")), Enum("key", "space", StrandInput.KeyNames)));
            catalog.Add(NodeDescriptor.ForCondition("unity.gameobject.is-active@1", "Is active",
                c => Targets.GameObject(c, "target").activeInHierarchy, Object("target")));
            catalog.Add(NodeDescriptor.ForCondition("unity.gameobject.has-tag@1", "Has tag",
                c => Targets.GameObject(c, "target").tag == c.Text("tag"), Object("target"), String("tag", "Player")));
            catalog.Add(NodeDescriptor.ForCondition("unity.random.chance@1", "Chance",
                    c => UnityEngine.Random.value * 100f < c.Number("percent"), Number("percent", 50))
                .WithDescription("True this percent of the times it is checked: drops, critical hits, random events."));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal("unity.transform.position@1", "Position", ParamType.Vector3, c =>
            {
                var p = Targets.GameObject(c, "target").transform.position;
                return Value.FromVector(p.x, p.y, p.z);
            }, Object("target")));
            catalog.Add(NodeDescriptor.ForSignal("unity.gameobject.name@1", "Name", ParamType.String,
                c => Value.FromText(Targets.GameObject(c, "target").name), Object("target")));
            catalog.Add(NodeDescriptor.ForSignal("unity.random.number@1", "Random number", ParamType.Number, c =>
                {
                    double min = c.Number("min"), max = c.Number("max");
                    if (max < min) (min, max) = (max, min);
                    if (c.Bool("whole")) return Value.FromNumber(UnityEngine.Random.Range((int)System.Math.Ceiling(min), (int)System.Math.Floor(max) + 1));
                    return Value.FromNumber(min + (max - min) * UnityEngine.Random.value);
                }, Number("min", 0), Number("max", 1), Bool("whole").WithDescription("Only whole numbers, both ends included (1 to 6 rolls a die)."))
                .WithDescription("A new random number each time it is read."));
            catalog.Add(NodeDescriptor.ForSignal("unity.math.vector@1", "Vector", ParamType.Vector3,
                    c => Value.FromVector(c.Number("x"), c.Number("y"), c.Number("z")), Number("x"), Number("y"), Number("z"))
                .WithDescription("Builds a position or direction from three numbers, so each one can come from a Signal (a random x, a variable…)."));
            UnityMoreNodes.AddTo(catalog);
            Present(catalog);
            return catalog;
        }

        static void Present(NodeCatalog catalog)
        {
            void P(string id, string icon, string summary, string? deprecated = null)
            {
                if (!catalog.TryGet(id, out var d)) return;
                d.WithIcon(icon).WithSummary(summary);
                if (deprecated != null) d.WithDeprecated(deprecated);
            }
            P(OnKeyDown, "keyboard", "On key {key} down", "Use input.button.on-press@1 (Input module).");
            P(OnTriggerEnter, "log-in", "On trigger enter[ with tag {tag}]");
            P(OnTriggerExit, "log-out", "On trigger exit[ with tag {tag}]");
            P(OnCollisionEnter, "boxes", "On collision[ with tag {tag}]");
            P("unity.transform.move-by@1", "move", "Move {target} by {offset} in {duration} s", "Use tween.transform.move-by@1 (Tween module).");
            P("unity.transform.rotate-by@1", "rotate-3d", "Rotate {target} by {angles} in {duration} s", "Use tween.transform.rotate-by@1 (Tween module).");
            P("unity.gameobject.set-active@1", "power", "Set {target} active: {active}");
            P("unity.renderer.set-color@1", "palette", "Set color of {target} to {color}");
            P("unity.ui.show-message@1", "message-square", "Show message {text}[ for {seconds} s]");
            P("unity.ui.set-text@1", "text-cursor-input", "Set text of {target} to {text}");
            P("unity.event.send-command@1", "send", "Send {command} to {target}[ and children: {children}]");
            P("unity.gameobject.destroy@1", "trash-2", "Destroy {target}[ after {delay} s]");
            P("unity.gameobject.spawn@1", "copy-plus", "Spawn {prefab} at {at}[ + {offset}][, reuse: {reuse}][ as {save-as}]");
            P("unity.scene.load@1", "clapperboard", "Load scene {scene}");
            P("unity.scene.reload@1", "refresh-cw", "Reload this scene");
            P(KeepMovingId, "move-right", "Keep moving {target} at {velocity} per second[ ({space} space)]");
            P(OnClick, "mouse-pointer-click", "On click");
            P("unity.random.chance@1", "dices", "{percent}% chance");
            P("unity.random.number@1", "dices", "Random {min} to {max}[ whole: {whole}]");
            P("unity.math.vector@1", "move-3d", "({x}, {y}, {z})");
            P("unity.input.is-key-held@1", "keyboard", "Key {key} is held", "Use input.button.is-held@1 (Input module).");
            P("unity.gameobject.is-active@1", "eye", "{target} is active");
            P("unity.gameobject.has-tag@1", "tag", "{target} has tag {tag}");
            P("unity.transform.position@1", "map-pin", "Position of {target}");
            P("unity.gameobject.name@1", "type", "Name of {target}");
            if (catalog.TryGet("unity.gameobject.spawn@1", out var spawn)) spawn.Param("prefab")!.WithHint("prefab");
            if (catalog.TryGet("unity.scene.load@1", out var load)) load.Param("scene")!.WithHint("scene");
            foreach (var id in new[] { OnTriggerEnter, OnTriggerExit, OnCollisionEnter, "unity.gameobject.has-tag@1" })
                if (catalog.TryGet(id, out var d)) d.Param("tag")!.WithHint("tag");
        }

        static Vector3 ToVector3(IReadOnlyList<double> v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);

        static float Ease(string ease, float k) => ease == "linear" ? k : k * k * (3f - 2f * k);

        sealed class MoveBy : Instruction
        {
            Transform? transform;
            Vector3 from, to;
            double start, duration;
            string ease = "smooth";

            protected override Step Enter(InstructionContext ctx)
            {
                transform = Targets.GameObject(ctx, "target").transform;
                var offset = ToVector3(ctx.Vector("offset"));
                if (ctx.Enum("space") == "self") offset = transform.rotation * offset;
                from = transform.position;
                to = from + offset;
                duration = ctx.Number("duration");
                ease = ctx.Enum("ease");
                start = ctx.Now("game");
                if (duration <= 0)
                {
                    transform.position = to;
                    return Step.Next;
                }
                return Step.Running;
            }

            protected override Step Tick(InstructionContext ctx)
            {
                if (transform == null) return Step.Next; // destroyed meanwhile
                float k = Mathf.Clamp01((float)((ctx.Now("game") - start) / duration));
                transform.position = UnityEngine.Vector3.LerpUnclamped(from, to, Ease(ease, k));
                return k >= 1f ? Step.Next : Step.Running;
            }
        }

        sealed class RotateBy : Instruction
        {
            Transform? transform;
            Vector3 angles;
            Space space;
            double start, duration;
            float applied;
            string ease = "smooth";

            protected override Step Enter(InstructionContext ctx)
            {
                transform = Targets.GameObject(ctx, "target").transform;
                angles = ToVector3(ctx.Vector("angles"));
                space = ctx.Enum("space") == "world" ? Space.World : Space.Self;
                duration = ctx.Number("duration");
                ease = ctx.Enum("ease");
                start = ctx.Now("game");
                applied = 0;
                if (duration <= 0)
                {
                    transform.Rotate(angles, space);
                    return Step.Next;
                }
                return Step.Running;
            }

            protected override Step Tick(InstructionContext ctx)
            {
                if (transform == null) return Step.Next;
                float k = Mathf.Clamp01((float)((ctx.Now("game") - start) / duration));
                float eased = Ease(ease, k);
                transform.Rotate(angles * (eased - applied), space); // incremental, so full turns work
                applied = eased;
                return k >= 1f ? Step.Next : Step.Running;
            }
        }

        sealed class SetActive : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly SetActive Shared = new SetActive();

            protected override Step Enter(InstructionContext ctx)
            {
                Targets.GameObject(ctx, "target").SetActive(ctx.Bool("active"));
                return Step.Next;
            }
        }

        sealed class SetColor : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly SetColor Shared = new SetColor();

            protected override Step Enter(InstructionContext ctx)
            {
                var go = Targets.GameObject(ctx, "target");
                ColorText.TryParse(ctx.Color("color"), out var r, out var g, out var b, out var a);
                var color = new UnityEngine.Color((float)r, (float)g, (float)b, (float)a);
                if (go.TryGetComponent<SpriteRenderer>(out var sprite)) sprite.color = color;
#if STRAND_UGUI
                else if (go.TryGetComponent<UnityEngine.UI.Graphic>(out var graphic)) graphic.color = color;
#endif
                else if (go.TryGetComponent<Renderer>(out var renderer))
                {
                    var material = renderer.material;
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                }
                else throw new StrandException(ErrorCodes.InvalidValue, $"Set color: {go.name} has no Renderer, SpriteRenderer or UI Graphic");
                return Step.Next;
            }
        }

        sealed class ShowMessage : Instruction
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            public static readonly ShowMessage Shared = new ShowMessage();

            protected override Step Enter(InstructionContext ctx)
            {
                StrandRunner.ShowMessage(ctx.Any("text").ToText(), (float)ctx.Number("seconds"));
                return Step.Next;
            }
        }
    }

    sealed class SetText : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly SetText Shared = new SetText();

        protected override Step Enter(InstructionContext ctx)
        {
            var go = Targets.GameObject(ctx, "target");
            string text = ctx.Any("text").ToText();
            // UI Text, TextMeshPro and TextMesh all have a writable string "text" property; reflection
            // keeps Strand free of package dependencies.
            foreach (var component in go.GetComponents<Component>())
            {
                if (component == null) continue;
                var property = component.GetType().GetProperty("text", typeof(string));
                if (property == null || !property.CanWrite) continue;
                property.SetValue(component, text);
                return Step.Next;
            }
            throw new StrandException(ErrorCodes.InvalidValue, $"Set text: {go.name} has no text component (UI Text, TextMeshPro or Text Mesh)");
        }
    }

    sealed class SendCommand : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly SendCommand Shared = new SendCommand();

        protected override Step Enter(InstructionContext ctx)
        {
            var go = Targets.GameObject(ctx, "target");
            string command = ctx.Text("command");
            var sender = ctx.Event.Owner is StrandEvent owner ? owner.gameObject : null;
            var events = ctx.Bool("children") ? go.GetComponentsInChildren<StrandEvent>() : go.GetComponents<StrandEvent>();
            foreach (var ev in events) ev.SendCommand(command, sender);
            return Step.Next;
        }
    }

    sealed class Destroy : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly Destroy Shared = new Destroy();

        protected override Step Enter(InstructionContext ctx)
        {
            var go = Targets.GameObject(ctx, "target");
            float delay = Mathf.Max(0f, (float)ctx.Number("delay"));
            if (go.TryGetComponent<StrandPooled>(out var pooled))
            {
                if (delay <= 0f) StrandPool.Return(go);
                else pooled.StartCoroutine(ReturnLater(go, delay));
            }
            else UnityEngine.Object.Destroy(go, delay);
            return Step.Next;
        }

        static System.Collections.IEnumerator ReturnLater(GameObject go, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (go != null && go.activeSelf) StrandPool.Return(go);
        }
    }

    sealed class Spawn : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly Spawn Shared = new Spawn();

        protected override Step Enter(InstructionContext ctx)
        {
            var prefab = Targets.Asset<GameObject>(ctx, "prefab")
                ?? throw new StrandException(ErrorCodes.InvalidValue, "Spawn: choose a prefab");
            var at = Targets.GameObject(ctx, "at").transform;
            var v = ctx.Vector("offset");
            var position = at.position + new Vector3((float)v[0], (float)v[1], (float)v[2]);
            var copy = ctx.Bool("reuse") ? StrandPool.Take(prefab, position, at.rotation) : UnityEngine.Object.Instantiate(prefab, position, at.rotation);
            string saveAs = ctx.Text("save-as");
            if (saveAs.Length > 0)
            {
                var vars = ctx.Host.Variables;
                var scope = Variables.ParseScope(ctx.Enum("scope"));
                var value = ctx.Host.ObjectValue(copy);
                if (vars.TryGet(scope, saveAs, out var old, ctx.Event.LocalScope) && !old.IsNull && old.TypeName != value.TypeName) vars.Remove(scope, saveAs, ctx.Event.LocalScope);
                vars.Set(scope, saveAs, value, ctx.Event.LocalScope);
            }
            return Step.Next;
        }
    }

    sealed class LoadScene : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly LoadScene Shared = new LoadScene();

        protected override Step Enter(InstructionContext ctx)
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(ctx.Text("scene"));
            return Step.Next;
        }
    }

    sealed class ReloadScene : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly ReloadScene Shared = new ReloadScene();

        protected override Step Enter(InstructionContext ctx)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#if UNITY_EDITOR
            // In the Editor a scene that is not in the build list can still be reloaded.
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                    new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
                return Step.Next;
            }
#endif
            if (scene.buildIndex < 0) throw new StrandException(ErrorCodes.InvalidValue, "Reload scene: add this scene to the Build Profile's scene list");
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
            return Step.Next;
        }
    }

    sealed class KeepMoving : Instruction
    {
        Transform? transform;
        double last;

        protected override Step Enter(InstructionContext ctx)
        {
            transform = Targets.GameObject(ctx, "target").transform;
            last = ctx.Now("game");
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (transform == null) return Step.Next; // destroyed meanwhile
            double now = ctx.Now("game");
            float dt = (float)(now - last);
            last = now;
            var v = ctx.Vector("velocity");
            var step = new Vector3((float)v[0], (float)v[1], (float)v[2]) * dt;
            if (ctx.Enum("space") == "self") transform.Translate(step, Space.Self);
            else transform.position += step;
            return Step.Running;
        }
    }

    /// <summary>Resolves object parameters: empty or "self", "target", "#index" (reference table) or a scene path.</summary>
    public static class Targets
    {
        public const string Self = "self";
        public const string Target = "target";

        /// <summary>
        /// The GameObject a reference names for an Event and run Args, or null: Self (also null), Target,
        /// <c>#index</c> into the Event's object list, or a name for GameObject.Find. It is the Host's
        /// <see cref="Runtime.Host.ObjectResolver"/> in Unity.
        /// </summary>
        public static object? Resolve(EventInstance ev, RunArgs args, Values.Reference? reference)
        {
            var owner = ev.Owner as StrandEvent;
            string path = reference?.Path ?? Self;
            return path switch
            {
                Self => owner != null ? owner.gameObject : null,
                Target => AsGameObject(args.Target),
                _ when path.StartsWith("#") && int.TryParse(path.Substring(1), out int index) => owner != null ? AsGameObject(owner.GetReference(index)) : null,
                _ => UnityEngine.GameObject.Find(path),
            };
        }

        public static GameObject GameObject(NodeContext ctx, string param)
        {
            var reference = ctx.Reference(param);
            string path = reference?.Path ?? Self;
            var result = AsGameObject(ctx.Host.ResolveObject(ctx.Event, ctx.Args, reference));
            if (result == null)
            {
                string what = path == Target ? "this run has no Target object" : $"object '{path}' was not found";
                throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {what}");
            }
            return result;
        }

        /// <summary>Resolves an asset parameter (<c>{ "asset": "#index" }</c>) to an object of type T, or null when empty.</summary>
        public static T? Asset<T>(NodeContext ctx, string param) where T : UnityEngine.Object
        {
            var reference = ctx.Reference(param);
            if (reference == null) return null;
            var owner = ctx.Event.Owner as StrandEvent;
            string path = reference.Path;
            if (owner == null || !path.StartsWith("#") || !int.TryParse(path.Substring(1), out int index)) return null;
            var asset = owner.GetReference(index);
            if (asset is T t) return t;
            if (asset is GameObject go && typeof(Component).IsAssignableFrom(typeof(T)) && go.TryGetComponent(typeof(T), out var c)) return (T)(object)c;
            if (asset != null)
                throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {asset.name} is not a {typeof(T).Name}");
            return null;
        }

        public static GameObject? AsGameObject(object? value) => value switch
        {
            GameObject go when go != null => go,
            Component c when c != null => c.gameObject,
            _ => null,
        };
    }
}

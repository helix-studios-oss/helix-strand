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
                .WithDescription("Changes the color of an object's Renderer or SpriteRenderer."));
            catalog.Add(NodeDescriptor.Instruction("unity.ui.show-message@1", "Show message", () => ShowMessage.Shared,
                    Any("text", Json.JsonValue.FromString("")), Number("seconds", 3))
                .WithDescription("Shows a message at the bottom of the screen."));
            catalog.Add(NodeDescriptor.Instruction("unity.ui.set-text@1", "Set text", () => SetText.Shared,
                    Object("target"), Any("text", Json.JsonValue.FromString("")))
                .WithDescription("Changes the text of a UI Text, TextMeshPro or Text Mesh on the target. Use it for scores, timers and labels."));
            catalog.Add(NodeDescriptor.Instruction("unity.event.send-command@1", "Send command", () => SendCommand.Shared,
                    Object("target"), String("command", null).WithHint("command-name"))
                .WithDescription("Runs the On command Triggers with this name on every Strand Event of the target. This Event's object becomes their Target."));
            catalog.Add(NodeDescriptor.Instruction("unity.gameobject.destroy@1", "Destroy", () => Destroy.Shared,
                    Object("target"), Number("delay", 0))
                .WithDescription("Destroys an object, after an optional delay in seconds."));
            catalog.Add(NodeDescriptor.Instruction("unity.gameobject.spawn@1", "Spawn", () => Spawn.Shared,
                    Asset("prefab"), Object("at"), Vector3("offset"))
                .WithDescription("Creates a copy of a prefab at an object's position, plus an offset."));
            catalog.Add(NodeDescriptor.Instruction("unity.scene.load@1", "Load scene", () => LoadScene.Shared,
                    String("scene", null))
                .WithDescription("Loads a scene by name. The scene must be in the Build Profile's scene list."));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition("unity.input.is-key-held@1", "Is key held",
                c => StrandInput.IsHeld(c.Enum("key")), Enum("key", "space", StrandInput.KeyNames)));
            catalog.Add(NodeDescriptor.ForCondition("unity.gameobject.is-active@1", "Is active",
                c => Targets.GameObject(c, "target").activeInHierarchy, Object("target")));
            catalog.Add(NodeDescriptor.ForCondition("unity.gameobject.has-tag@1", "Has tag",
                c => Targets.GameObject(c, "target").tag == c.Text("tag"), Object("target"), String("tag", "Player")));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal("unity.transform.position@1", "Position", ParamType.Vector3, c =>
            {
                var p = Targets.GameObject(c, "target").transform.position;
                return Value.FromVector(p.x, p.y, p.z);
            }, Object("target")));
            catalog.Add(NodeDescriptor.ForSignal("unity.gameobject.name@1", "Name", ParamType.String,
                c => Value.FromText(Targets.GameObject(c, "target").name), Object("target")));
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
            P("unity.event.send-command@1", "send", "Send {command} to {target}");
            P("unity.gameobject.destroy@1", "trash-2", "Destroy {target}[ after {delay} s]");
            P("unity.gameobject.spawn@1", "copy-plus", "Spawn {prefab} at {at}[ + {offset}]");
            P("unity.scene.load@1", "clapperboard", "Load scene {scene}");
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
                else if (go.TryGetComponent<Renderer>(out var renderer))
                {
                    var material = renderer.material;
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                }
                else throw new StrandException(ErrorCodes.InvalidValue, $"{go.name} has no Renderer");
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
            foreach (var ev in go.GetComponents<StrandEvent>()) ev.SendCommand(command, sender);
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
            UnityEngine.Object.Destroy(Targets.GameObject(ctx, "target"), Mathf.Max(0f, (float)ctx.Number("delay")));
            return Step.Next;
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
            UnityEngine.Object.Instantiate(prefab, at.position + new Vector3((float)v[0], (float)v[1], (float)v[2]), at.rotation);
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

    /// <summary>Resolves object parameters: empty or "self", "target", "#index" (reference table) or a scene path.</summary>
    public static class Targets
    {
        public const string Self = "self";
        public const string Target = "target";

        public static GameObject GameObject(NodeContext ctx, string param)
        {
            var reference = ctx.Reference(param);
            var owner = ctx.Event.Owner as StrandEvent;
            string path = reference?.Path ?? Self;
            GameObject? result = path switch
            {
                Self => owner != null ? owner.gameObject : null,
                Target => AsGameObject(ctx.Args.Target),
                _ when path.StartsWith("#") && int.TryParse(path.Substring(1), out int index) => owner != null ? AsGameObject(owner.GetReference(index)) : null,
                _ => UnityEngine.GameObject.Find(path),
            };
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

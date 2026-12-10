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

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Triggers
            catalog.Add(NodeDescriptor.Trigger(OnKeyDown, "On key down", Enum("key", "space", StrandInput.KeyNames))
                .WithDescription("Fires when a key is pressed."));
            catalog.Add(NodeDescriptor.Trigger(OnTriggerEnter, "On trigger enter", String("tag"))
                .WithDescription("Fires when a collider enters this object's trigger collider. Leave the tag empty to accept any object. The other object becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnTriggerExit, "On trigger exit", String("tag"))
                .WithDescription("Fires when a collider leaves this object's trigger collider. The other object becomes the run's Target."));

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
            return catalog;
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

        public static GameObject? AsGameObject(object? value) => value switch
        {
            GameObject go when go != null => go,
            Component c when c != null => c.gameObject,
            _ => null,
        };
    }
}

#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using Strand.Values;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Input
{
    /// <summary>The <c>input</c> module: one binding field for keyboard, mouse, gamepad or Input Actions.</summary>
    public sealed class InputModule : IStrandNodeProvider
    {
        public const string OnPress = "input.button.on-press@1";
        public const string OnRelease = "input.button.on-release@1";

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Trigger(OnPress, "On press", Binding("<Keyboard>/space"))
                .WithDescription("Fires when a key or button goes down.")
                .WithIcon("arrow-down-to-line").WithSummary("On press {binding}"));
            catalog.Add(NodeDescriptor.Trigger(OnRelease, "On release", Binding("<Keyboard>/space"))
                .WithDescription("Fires when a key or button goes up.")
                .WithIcon("arrow-up-from-line").WithSummary("On release {binding}"));
            catalog.Add(NodeDescriptor.ForCondition("input.button.is-held@1", "Is held",
                    c => InputBinding.IsHeld(c.Text("binding")), Binding("<Keyboard>/space"))
                .WithDescription("True while a key or button is held down.")
                .WithIcon("keyboard").WithSummary("{binding} is held"));
            catalog.Add(NodeDescriptor.ForSignal("input.axis.vector@1", "Direction", ParamType.Vector2, c =>
                {
                    var v = InputBinding.Vector(c.Text("binding"));
                    return Value.FromVector(v.x, v.y);
                }, Binding("wasd"))
                .WithDescription("A direction from WASD, arrow keys, a stick or a Vector2 action, each axis from -1 to 1.")
                .WithIcon("gamepad-2").WithSummary("Direction from {binding}"));
            catalog.Add(NodeDescriptor.ForSignal("input.pointer.position@1", "Pointer position", ParamType.Vector2, _ =>
                {
                    var p = InputBinding.PointerPosition();
                    return Value.FromVector(p.x, p.y);
                })
                .WithDescription("The mouse or touch position in screen pixels.")
                .WithIcon("mouse-pointer-click").WithSummary("Pointer position"));
        }

        static ParamDescriptor Binding(string defaultValue) => String("binding", defaultValue).WithHint("input")
            .WithDescription("A key, button or action: <Keyboard>/space, <Mouse>/leftButton, <Gamepad>/buttonSouth or action:Player/Jump.");
    }

    /// <summary>Fires press and release Triggers by sampling their bindings once per frame.</summary>
    static class InputTriggers
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, bool> Held = new Dictionary<string, bool>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<string> Pressed = new HashSet<string>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<string> Released = new HashSet<string>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<string> Bindings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Held.Clear();
            StrandRunner.Ticked += Step;
        }

        static string BindingOf(StrandRunner.TriggerSlot slot) =>
            slot.Node.TryGetLiteral("binding", out var b) && b.Kind == ValueKind.Text ? b.AsText : "";

        static void Step()
        {
            var presses = StrandRunner.TriggersOfType(InputModule.OnPress);
            var releases = StrandRunner.TriggersOfType(InputModule.OnRelease);
            if (presses.Count == 0 && releases.Count == 0) return;

            Bindings.Clear();
            foreach (var slot in presses) Bindings.Add(BindingOf(slot));
            foreach (var slot in releases) Bindings.Add(BindingOf(slot));
            Pressed.Clear();
            Released.Clear();
            foreach (var binding in Bindings)
            {
                if (Pressed.Contains(binding) || Released.Contains(binding)) continue;
                bool now = InputBinding.IsHeld(binding);
                bool before = Held.TryGetValue(binding, out var b) && b;
                Held[binding] = now;
                if (now && !before) Pressed.Add(binding);
                if (!now && before) Released.Add(binding);
            }
            if (Pressed.Count > 0) StrandRunner.FireAll(InputModule.OnPress, slot => Pressed.Contains(BindingOf(slot)), _ => RunArgs.Empty);
            if (Released.Count > 0) StrandRunner.FireAll(InputModule.OnRelease, slot => Released.Contains(BindingOf(slot)), _ => RunArgs.Empty);
        }
    }
}

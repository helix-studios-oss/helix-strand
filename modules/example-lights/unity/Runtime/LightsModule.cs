#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using Strand.Values;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Example.Strand.Lights
{
    /// <summary>
    /// The <c>lights</c> module. Strand finds this class on its own because it implements
    /// <see cref="IStrandNodeProvider"/> and has a public parameterless constructor.
    /// </summary>
    public sealed class LightsModule : IStrandNodeProvider
    {
        public const string OnSwitched = "lights.light.on-switch@1";

        public void AddNodes(NodeCatalog catalog)
        {
            // An Instruction that finishes at once. Stateless, so one shared instance is enough.
            catalog.Add(NodeDescriptor.Instruction("lights.light.switch@1", "Switch light", () => SwitchLight.Shared,
                    Object("target"), State())
                .WithDescription("Turns the Light on the target (or its children) on or off, and fires On light switched.")
                .WithIcon("lightbulb").WithSummary("Turn {target} {state}"));

            // An Instruction that can wait. It keeps state (the end time), so it gets a new instance per run.
            catalog.Add(NodeDescriptor.Instruction("lights.light.flicker@1", "Flicker", () => new Flicker(),
                    Object("target"),
                    Number("seconds", 1).WithLabel("Duration"),
                    Number("rate", 12).WithHint("flicker-rate").WithDescription("Changes per second."),
                    Enum("mode", "wait", "wait", "continue")
                        .WithOptionLabel("wait", "and wait").WithOptionLabel("continue", "without waiting"))
                .WithDescription("Turns the light on and off at random for a while, then leaves it on. For broken lamps and power cuts.")
                .WithIcon("zap").WithSummary("Flicker {target} for {seconds} s[ {mode}]"));

            // A Condition: a yes/no question, evaluated synchronously.
            catalog.Add(NodeDescriptor.ForCondition("lights.light.is-on@1", "Light is on",
                    c => FindLight(c, "target").enabled, Object("target"))
                .WithDescription("True when the target's Light is enabled.")
                .WithIcon("lamp").WithSummary("{target} light is on"));

            // A Signal: computes a value while the Event runs.
            catalog.Add(NodeDescriptor.ForSignal("lights.light.intensity@1", "Light intensity", ParamType.Number,
                    c => Value.FromNumber(FindLight(c, "target").intensity), Object("target"))
                .WithDescription("The intensity of the target's Light.")
                .WithIcon("sun-dim").WithSummary("Intensity of {target}"));

            // A Trigger. Its params are filters: this one fires only for the chosen state.
            catalog.Add(NodeDescriptor.Trigger(OnSwitched, "On light switched", State())
                .WithDescription("Fires on every Event when a Switch light Instruction turns a light on (or off). The light is the run's Target.")
                .WithIcon("lightbulb").WithSummary("When a light turns {state}"));
        }

        static ParamDescriptor State() => Enum("state", "on", "on", "off");

        internal static Light FindLight(NodeContext ctx, string param)
        {
            var light = Targets.GameObject(ctx, param).GetComponentInChildren<Light>();
            if (light == null) throw new StrandException(ErrorCodes.InvalidValue, ctx.Node.Descriptor.Title + ": the object has no Light");
            return light;
        }
    }

    sealed class SwitchLight : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly SwitchLight Shared = new SwitchLight();

        protected override Step Enter(InstructionContext ctx)
        {
            var light = LightsModule.FindLight(ctx, "target");
            string state = ctx.Enum("state");
            light.enabled = state == "on";
            // Fire the module's Trigger on every loaded Event whose "state" filter matches.
            // The light's GameObject becomes the run's Target.
            StrandRunner.FireAll(LightsModule.OnSwitched,
                slot => !slot.Node.TryGetLiteral("state", out var filter) || filter.Kind != ValueKind.Text || filter.AsText == state,
                _ => new RunArgs(ctx.Event.Owner, light.gameObject, null));
            return Step.Next;
        }
    }

    sealed class Flicker : Instruction
    {
        Light? light;
        double end, nextChange, rate;
        bool wait;

        protected override Step Enter(InstructionContext ctx)
        {
            light = LightsModule.FindLight(ctx, "target");
            double now = ctx.Now("game");
            end = now + ctx.Number("seconds");
            rate = System.Math.Max(1, ctx.Number("rate"));
            nextChange = now;
            wait = ctx.Enum("mode") == "wait";
            if (!wait)
            {
                // "Without waiting": hand the work to a component and continue at once.
                var runner = light.gameObject.GetComponent<FlickerRunner>() ?? light.gameObject.AddComponent<FlickerRunner>();
                runner.Begin(light, (float)ctx.Number("seconds"), (float)rate);
                return Step.Next;
            }
            return Tick(ctx);
        }

        // Called every tick while the Instruction is Running.
        protected override Step Tick(InstructionContext ctx)
        {
            if (light == null) return Step.Fail;
            double now = ctx.Now("game");
            if (now >= end)
            {
                light.enabled = true;
                return Step.Next;
            }
            if (now >= nextChange)
            {
                light.enabled = Random.value > 0.4f;
                nextChange = now + 1.0 / rate;
            }
            return Step.Running;
        }

        // Called if the run is canceled (Stop, Restart reentry, the object destroyed) while waiting.
        protected override void Cancel(InstructionContext ctx)
        {
            if (light != null) light.enabled = true;
        }
    }

    /// <summary>Plays a flicker on its own, for the "without waiting" mode.</summary>
    [AddComponentMenu("")]
    sealed class FlickerRunner : MonoBehaviour
    {
        Light? target;
        float end, next, rate;

        public void Begin(Light light, float seconds, float changesPerSecond)
        {
            target = light;
            end = Time.time + seconds;
            rate = changesPerSecond;
            next = 0;
            enabled = true;
        }

        void Update()
        {
            if (target == null) { enabled = false; return; }
            if (Time.time >= end) { target.enabled = true; enabled = false; return; }
            if (Time.time < next) return;
            target.enabled = Random.value > 0.4f;
            next = Time.time + 1f / rate;
        }
    }
}

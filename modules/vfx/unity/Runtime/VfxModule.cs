#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Vfx
{
    /// <summary>The <c>vfx</c> module: the Strand Death Effect's Instructions, Condition and Triggers.</summary>
    public sealed class VfxModule : IStrandNodeProvider
    {
        public const string Play = "vfx.death.play@1";
        public const string Restore = "vfx.death.restore@1";
        public const string IsPlaying = "vfx.death.is-playing@1";
        public const string OnStart = "vfx.death.on-start@1";
        public const string OnEnd = "vfx.death.on-end@1";

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(Play, "Play death effect", () => new PlayDeathEffectStep(), Character(),
                    Bool("wait", true).WithLabel("Wait until it ends").WithDescription("On: goes on when the effect has ended. Off: goes on at once."))
                .WithDescription("Plays a character's Strand Death Effect now, made from its body as it is posed at this moment, and hides the body. For deaths that Events decide (a cutscene, a trap, the end of a death animation) and for characters without Strand Stats. Finishes with ok = false when it has no Strand Death Effect or its body is already hidden.")
                .WithIcon("sparkles").WithSummary("play {character}'s death effect"));
            catalog.Add(NodeDescriptor.Instruction(Restore, "Restore body", () => RestoreBodyStep.Shared, Character())
                .WithDescription("Brings back the body a Strand Death Effect hid: stops the effect if it is still playing, shows the body, turns its colliders on again and reactivates the object if the effect deactivated it. For respawns and revives. Finishes with ok = false when it has no Strand Death Effect.")
                .WithIcon("rotate-ccw").WithSummary("restore {character}'s body"));
            catalog.Add(NodeDescriptor.ForCondition(IsPlaying, "Death effect is playing", c => Find(c) is StrandDeathEffect e && e.IsPlaying, Character())
                .WithDescription("True while a character's Strand Death Effect plays.")
                .WithIcon("sparkles").WithSummary("{character}'s death effect is playing"));
            catalog.Add(NodeDescriptor.Trigger(OnStart, "When its death effect starts")
                .WithDescription("Fires on a character's own Events when its Strand Death Effect starts (after the delay of its When section): the moment for a sound.")
                .WithIcon("sparkles").WithSummary("When its death effect starts"));
            catalog.Add(NodeDescriptor.Trigger(OnEnd, "When its death effect ends")
                .WithDescription("Fires on a character's own Events when the last piece of its Strand Death Effect is gone, before the object is deactivated or destroyed: drop loot, count the kill, start a respawn.")
                .WithIcon("sparkles").WithSummary("When its death effect ends"));
        }

        static ParamDescriptor Character() => Object("character").WithDescription("The character, with a Strand Death Effect. Self by default.");

        /// <summary>The Strand Death Effect of the object a node names: on it, on a parent, or under it. Null when it has none.</summary>
        internal static StrandDeathEffect? Find(NodeContext ctx)
        {
            var go = Targets.GameObject(ctx, "character");
            var found = go.GetComponentInParent<StrandDeathEffect>(true);
            return found != null ? found : go.GetComponentInChildren<StrandDeathEffect>(true);
        }
    }

    sealed class PlayDeathEffectStep : Instruction
    {
        StrandDeathEffect? effect;

        protected override Step Enter(InstructionContext ctx)
        {
            effect = VfxModule.Find(ctx);
            if (effect == null) return Step.Fail;
            if (!effect.IsPlaying && !effect.Play()) return Step.Fail;
            return ctx.Bool("wait") ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) => effect == null || !effect.IsPlaying ? Step.Next : Step.Running;
    }

    sealed class RestoreBodyStep : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly RestoreBodyStep Shared = new RestoreBodyStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var effect = VfxModule.Find(ctx);
            if (effect == null) return Step.Fail;
            effect.Restore();
            return Step.Next;
        }
    }
}

#nullable enable
using System;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// A Freeflow action of a Character Action Set: the Character module checks when it may start and the Freeflow
    /// module does it with the character's Strand Freeflow Fighter. Pressed while a blow is still playing, it is
    /// kept and done as soon as the fighter can (the Freeflow set: Strike, Counter, Evade, Stun, Takedown).
    /// </summary>
    [Serializable]
    public abstract class FreeflowActionType : CharacterActionType
    {
        [Tooltip("Seconds before it can be done again.")]
        [Min(0f)] public float cooldown = 0f;

        public override ActionKind Kind => ActionKind.Module;

        /// <summary>The Freeflow command it runs (see <see cref="FreeflowService.Commands"/>).</summary>
        protected abstract string Command { get; }

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Handler = FreeflowService.Handler;
            spec.Command = Command;
            spec.Cooldown = cooldown;
            spec.NeedsGround = false;
            spec.Buffer = 0;
        }
    }

    [Serializable]
    [StrandType("Strike", Icon = "hand-fist", Order = 30,
        Description = "Freeflow: glides to the enemy the player points at (the nearest one without a direction) and lands a blow on its impact frame. Chained strikes build the combo.")]
    public sealed class ActionFreeflowStrike : FreeflowActionType
    {
        public ActionFreeflowStrike()
        {
            id = "strike";
            input = "<Mouse>/leftButton|<Gamepad>/buttonWest";
        }

        protected override string Command => FreeflowService.Commands.Strike;
    }

    [Serializable]
    [StrandType("Counter", Icon = "shield", Order = 31,
        Description = "Freeflow: answers an attack whose warning is on, before it lands: the enemy is knocked down and the fighter takes no damage.")]
    public sealed class ActionFreeflowCounter : FreeflowActionType
    {
        public ActionFreeflowCounter()
        {
            id = "counter";
            input = "<Mouse>/rightButton|<Gamepad>/buttonNorth";
        }

        protected override string Command => FreeflowService.Commands.Counter;
    }

    [Serializable]
    [StrandType("Evade", Icon = "wind", Order = 32,
        Description = "Freeflow: hops away in the direction held, or vaults over an enemy in the way. Just before a blow lands it is a perfect dodge: the enemies slow down and the next strike is a dodge counter.")]
    public sealed class ActionFreeflowEvade : FreeflowActionType
    {
        public ActionFreeflowEvade()
        {
            id = "evade";
            input = "<Keyboard>/leftAlt|<Gamepad>/buttonSouth";
        }

        protected override string Command => FreeflowService.Commands.Evade;
    }

    [Serializable]
    [StrandType("Stun", Icon = "zap", Order = 33,
        Description = "Freeflow: dazes the enemy in front and the ones around it. Strikes on a stunned enemy are a fast beatdown.")]
    public sealed class ActionFreeflowStun : FreeflowActionType
    {
        public ActionFreeflowStun()
        {
            id = "stun";
            input = "<Mouse>/middleButton|<Gamepad>/buttonEast";
        }

        protected override string Command => FreeflowService.Commands.Stun;
    }

    [Serializable]
    [StrandType("Takedown", Icon = "skull", Order = 34,
        Description = "Freeflow: finishes an enemy in one move once the combo is high enough (or one lying on the ground, at any combo).")]
    public sealed class ActionFreeflowTakedown : FreeflowActionType
    {
        public ActionFreeflowTakedown()
        {
            id = "takedown";
            input = "<Keyboard>/e|<Gamepad>/rightShoulder";
        }

        protected override string Command => FreeflowService.Commands.Takedown;
    }
}

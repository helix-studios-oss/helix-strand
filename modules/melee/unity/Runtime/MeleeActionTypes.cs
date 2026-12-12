#nullable enable
using System;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// A Melee action of a Character Action Set: the Character module checks when it may start and the Melee module
    /// does it with the character's Strand Melee. The Defense set holds Block, Parry and Counter (with a Character
    /// Dodge for perfect dodges); the Weapon set holds Draw, Put Away and Switch Weapon.
    /// </summary>
    [Serializable]
    public abstract class MeleeActionType : CharacterActionType
    {
        [Tooltip("Seconds before it can be done again.")]
        [Min(0f)] public float cooldown = 0f;

        [Tooltip("Only on the ground.")]
        public bool needsGround = false;

        public override ActionKind Kind => ActionKind.Module;

        /// <summary>The Melee command it runs (see <see cref="MeleeService.Commands"/>).</summary>
        protected abstract string Command { get; }

        protected virtual string Argument => "";
        protected virtual bool Hold => false;
        protected virtual bool Toggle => false;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Handler = MeleeService.Handler;
            spec.Command = Command;
            spec.Argument = Argument;
            spec.Hold = Hold;
            spec.Toggle = Toggle;
            spec.Cooldown = cooldown;
            spec.NeedsGround = needsGround;
            spec.Buffer = 0;
        }
    }

    [Serializable]
    [StrandType("Block", Icon = "shield", Order = 20,
        Description = "Melee: raises the guard while the button is held. Hits from the front do less damage, and a hit right after raising it is parried.")]
    public sealed class ActionMeleeBlock : MeleeActionType
    {
        public ActionMeleeBlock()
        {
            id = "block";
            input = "<Mouse>/rightButton|<Gamepad>/leftShoulder";
        }

        protected override string Command => MeleeService.Commands.Block;
        protected override bool Hold => true;
    }

    [Serializable]
    [StrandType("Parry", Icon = "shield-check", Order = 21,
        Description = "Melee: raises the guard for the parry window only. A hit in it does nothing, staggers the attacker and readies a counter; too early leaves the fighter open for a moment.")]
    public sealed class ActionMeleeParry : MeleeActionType
    {
        public ActionMeleeParry()
        {
            id = "parry";
            input = "<Keyboard>/f|<Gamepad>/leftTrigger";
        }

        protected override string Command => MeleeService.Commands.Parry;
    }

    [Serializable]
    [StrandType("Counter", Icon = "swords", Order = 22,
        Description = "Melee: attacks only when a counter is ready (after a parry or a perfect dodge): more damage, and it cannot be blocked.")]
    public sealed class ActionMeleeCounter : MeleeActionType
    {
        public ActionMeleeCounter()
        {
            id = "counter";
            input = "<Keyboard>/v|<Gamepad>/buttonNorth";
        }

        protected override string Command => MeleeService.Commands.Counter;
    }

    [Serializable]
    [StrandType("Attack", Icon = "sword", Order = 23,
        Description = "Melee: one attack by name (a heavy attack on its own button), or the next of the combo.")]
    public sealed class ActionMeleeAttack : MeleeActionType
    {
        [Tooltip("The attack's name in the weapon in use. Empty: the next attack of the combo.")]
        public string attack = "";

        public ActionMeleeAttack() => id = "heavy attack";

        protected override string Command => MeleeService.Commands.Attack;
        protected override string Argument => attack;
    }

    [Serializable]
    [StrandType("Draw Weapon", Icon = "sword", Order = 24,
        Description = "Melee: takes the weapon out (a named one: switching to it). With Toggle, pressing it while the weapon is out puts it away.")]
    public sealed class ActionMeleeDraw : MeleeActionType
    {
        [Tooltip("The weapon's name. Empty: the one in use.")]
        public string weapon = "";

        [Tooltip("Pressed while the weapon is out, it puts it away.")]
        public bool toggle = true;

        public ActionMeleeDraw()
        {
            id = "draw";
            input = "<Keyboard>/x|<Gamepad>/dpad/up";
        }

        protected override string Command => MeleeService.Commands.Draw;
        protected override string Argument => weapon;
        protected override bool Toggle => toggle;
    }

    [Serializable]
    [StrandType("Put Weapon Away", Icon = "sword", Order = 25,
        Description = "Melee: puts the weapon back in its holster.")]
    public sealed class ActionMeleeSheathe : MeleeActionType
    {
        public ActionMeleeSheathe() => id = "sheathe";

        protected override string Command => MeleeService.Commands.Sheathe;
    }

    [Serializable]
    [StrandType("Switch Weapon", Icon = "repeat", Order = 26,
        Description = "Melee: changes to a weapon (empty: the next one). The one in hand goes away first, then the new one comes out.")]
    public sealed class ActionMeleeSwitch : MeleeActionType
    {
        [Tooltip("The weapon's name. Empty: the next one.")]
        public string weapon = "";

        public ActionMeleeSwitch()
        {
            id = "switch weapon";
            input = "<Keyboard>/q|<Gamepad>/dpad/right";
            cooldown = 0.3f;
        }

        protected override string Command => MeleeService.Commands.Switch;
        protected override string Argument => weapon;
    }
}

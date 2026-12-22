#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// One action of an Action Set: a dodge, a roll, a gesture… Pick its type in the Inspector; add your own
    /// by deriving from it and marking it [Serializable] and [StrandType]. Instructions start it by its Id
    /// ("Do action"), the player by its Input.
    /// </summary>
    [Serializable]
    public abstract class CharacterActionType
    {
        [Tooltip("The name Instructions and Triggers use (Do action, When an action starts).")]
        public string id = "";

        [Tooltip("The button that does it when the player controls the character. Empty: only Instructions.")]
        [StrandInput] public string input = "";

        public CharacterActionAnimation animation = new CharacterActionAnimation();

        /// <summary>What it does. Another module's types (Melee's Block, Draw) are <see cref="ActionKind.Module"/>.</summary>
        public abstract ActionKind Kind { get; }

        /// <summary>Its numbers, for the Character module.</summary>
        public virtual ActionSpec Build(StrandCharacter? character)
        {
            var spec = new ActionSpec
            {
                Id = id,
                Kind = Kind,
                Animation = animation.state,
                Fade = animation.fade,
            };
            Fill(spec, character);
            return spec;
        }

        protected abstract void Fill(ActionSpec spec, StrandCharacter? character);
    }

    /// <summary>The animation an action plays when it starts.</summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard", Title = "Animation")]
    public sealed class CharacterActionAnimation
    {
        [Tooltip("An Animator state to cross-fade to, or a Trigger parameter to set. Empty: none (react with When an action starts).")]
        public string state = "";

        [Tooltip("Seconds the cross-fade takes.")]
        [Min(0f)] public float fade = 0.1f;
    }

    /// <summary>The hits-miss window of a dodge or a roll.</summary>
    [Serializable]
    [StrandSection(Icon = "shield", Title = "Invulnerable")]
    public sealed class ActionInvulnerability
    {
        [Tooltip("Hits miss (Is invulnerable) between these seconds of the action. Equal: never.")]
        [Min(0f)] public float from = 0.05f;

        [Min(0f)] public float to = 0.35f;
    }

    [Serializable]
    [StrandType("Dodge", Icon = "wind", Order = 0,
        Description = "A quick step where the player points, or back when nothing is held, keeping its facing. Hits miss in the middle of it.")]
    public sealed class ActionDodge : CharacterActionType
    {
        [Tooltip("Meters it travels.")]
        [Min(0f)] public float distance = 3f;

        [Tooltip("Seconds it takes.")]
        [Min(0.05f)] public float duration = 0.5f;

        [Tooltip("Seconds after it ends before it can dodge again.")]
        [Min(0f)] public float cooldown = 0.3f;

        [Tooltip("A press it cannot do yet (in the air, still dodging) is remembered this many seconds.")]
        [Min(0f)] public float buffer = 0.15f;

        [Tooltip("With nothing held it steps back instead of forward. Either way it keeps its facing.")]
        public bool backWithoutInput = true;

        public ActionInvulnerability invulnerable = new ActionInvulnerability();

        public ActionDodge()
        {
            id = "dodge";
            input = "<Keyboard>/leftAlt|<Gamepad>/rightShoulder";
        }

        public override ActionKind Kind => ActionKind.Dodge;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Distance = distance;
            spec.Duration = duration;
            spec.Cooldown = cooldown;
            spec.Buffer = buffer;
            spec.BackWithoutInput = backWithoutInput;
            spec.InvulnerableFrom = invulnerable.from;
            spec.InvulnerableTo = invulnerable.to;
        }
    }

    [Serializable]
    [StrandType("Roll", Icon = "rotate-cw", Order = 1,
        Description = "A roll where the player points (forward when nothing is held), low to the ground and turning that way. Hits miss in the middle of it.")]
    public sealed class ActionRoll : CharacterActionType
    {
        [Min(0f)] public float distance = 4f;
        [Min(0.05f)] public float duration = 0.8f;
        [Min(0f)] public float cooldown = 0.2f;
        [Min(0f)] public float buffer = 0.15f;

        [Tooltip("With nothing held it rolls back instead of forward.")]
        public bool backWithoutInput = false;

        public ActionInvulnerability invulnerable = new ActionInvulnerability { from = 0.1f, to = 0.5f };

        public ActionRoll() => id = "roll";

        public override ActionKind Kind => ActionKind.Roll;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Distance = distance;
            spec.Duration = duration;
            spec.Cooldown = cooldown;
            spec.Buffer = buffer;
            spec.BackWithoutInput = backWithoutInput;
            spec.InvulnerableFrom = invulnerable.from;
            spec.InvulnerableTo = invulnerable.to;
        }
    }

    [Serializable]
    [StrandType("Slide", Icon = "move-right", Order = 2,
        Description = "Slides along the ground while running, slowing down, then ends crouched (it stands up when the crouch input is let go and there is room).")]
    public sealed class ActionSlide : CharacterActionType
    {
        [Tooltip("Seconds the slide lasts.")]
        [Min(0.05f)] public float duration = 0.8f;

        [Tooltip("It starts at this speed at least, in meters per second.")]
        [Min(0f)] public float speed = 8f;

        [Tooltip("It only starts this fast or faster (meters per second): a run.")]
        [Min(0f)] public float minSpeed = 5f;

        [Min(0f)] public float cooldown = 0.3f;

        [Tooltip("Pressing the Player's crouch input while running slides, besides this action's own input.")]
        public bool onCrouchWhileRunning = true;

        public ActionSlide() => id = "slide";

        public override ActionKind Kind => ActionKind.Slide;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Duration = duration;
            spec.Speed = speed;
            spec.MinSpeed = minSpeed;
            spec.Cooldown = cooldown;
            spec.Buffer = 0;
            spec.SlideOnCrouch = onCrouchWhileRunning;
        }
    }

    [Serializable]
    [StrandType("Gesture", Icon = "hand", Order = 3,
        Description = "Plays an animation (wave, open a lid, pick up, sit idle) with named moments, When an action reaches a moment. It may hold the character still.")]
    public sealed class ActionGesture : CharacterActionType
    {
        [Tooltip("Seconds it lasts. 0: the length of the Animation's clip (a clip named like the state).")]
        [Min(0f)] public float duration = 1f;

        [Tooltip("The character stands still while it plays. Off: it can walk (an upper-body gesture on its own layer).")]
        public bool standStill = true;

        [Tooltip("Moving or jumping stops it (good for idle gestures).")]
        public bool interruptible = false;

        [Tooltip("Named instants: When an action reaches a moment fires at each (the hand reaches the lid at 0.6 s).")]
        public List<ActionMoment> moments = new List<ActionMoment>();

        public ActionGesture() => id = "wave";

        public override ActionKind Kind => ActionKind.Gesture;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Duration = duration > 0 ? duration : ClipLength(character, animation.state);
            spec.LockMovement = standStill;
            spec.Interruptible = interruptible;
            spec.NeedsGround = false;
            spec.Buffer = 0;
            spec.Moments = new List<ActionMoment>();
            foreach (var m in moments) if (m != null) spec.Moments.Add(new ActionMoment(m.At, m.Name));
        }

        /// <summary>The length of the clip named like the state in the character's Animator Controller, or 1 s.</summary>
        static double ClipLength(StrandCharacter? character, string name)
        {
            var animator = character != null ? character.Animation.FindAnimator(character) : null;
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            if (controller == null || string.IsNullOrEmpty(name)) return 1;
            foreach (var clip in controller.animationClips)
                if (clip != null && (clip.name == name || clip.name.EndsWith("|" + name) || clip.name.EndsWith("@" + name))) return clip.length;
            return 1;
        }
    }

    [Serializable]
    [StrandType("Stance", Icon = "person-standing", Order = 4,
        Description = "Crouches or lies prone until pressed again (a toggle), or while the button is held. Prone is low and slow; jump gets up to a crouch.")]
    public sealed class ActionStance : CharacterActionType
    {
        public Stance stance = Stance.Prone;

        [Tooltip("Pressing again in that stance stands up.")]
        public bool toggle = true;

        [Tooltip("Only while the button is held: letting go stands up. Off: it stays until pressed again (Toggle) or told to stand.")]
        public bool hold = false;

        public ActionStance()
        {
            id = "prone";
            input = "<Keyboard>/z|<Gamepad>/dpad/down";
        }

        public override ActionKind Kind => ActionKind.Stance;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.Stance = stance;
            spec.Toggle = toggle && !hold;
            spec.Hold = hold;
            spec.NeedsGround = stance == Stance.Prone;
            spec.Buffer = 0;
        }
    }

    [Serializable]
    [StrandType("Walk Toggle", Icon = "footprints", Order = 5,
        Description = "Strolls at a share of the walk speed until pressed again. Running still runs.")]
    public sealed class ActionWalkToggle : CharacterActionType
    {
        [Tooltip("The share of the walk speed it strolls at.")]
        [Range(0.1f, 1f)] public float speedScale = 0.5f;

        public ActionWalkToggle()
        {
            id = "walk";
            input = "<Keyboard>/capsLock";
        }

        public override ActionKind Kind => ActionKind.WalkToggle;

        protected override void Fill(ActionSpec spec, StrandCharacter? character)
        {
            spec.SpeedScale = speedScale;
            spec.NeedsGround = false;
            spec.Buffer = 0;
        }
    }

    /// <summary>Idle gestures of an Action Set: after standing still a while the character plays one.</summary>
    [Serializable]
    [StrandSection(Icon = "hourglass", Title = "Idle Gestures")]
    public sealed class CharacterIdles
    {
        public bool enabled = false;

        [Tooltip("Seconds standing still before the first, and between one and the next.")]
        [Min(0.5f)] public float after = 8f;

        [Tooltip("Ids of Gesture actions (of any set of the character) to pick from. Make them Interruptible.")]
        public List<string> gestures = new List<string>();

        [Tooltip("At random; off plays them in order.")]
        public bool random = true;
    }

    /// <summary>The Actions section of a Strand Character: its Action Sets, its own actions and the presses that start them.</summary>
    [Serializable]
    [StrandSection(Icon = "zap", Title = "Actions")]
    public sealed class CharacterActions
    {
        [Tooltip("Reusable sets of actions (Assets > Create > Strand > Character Action Set).")]
        public List<StrandActionSet> sets = new List<StrandActionSet>();

        [Tooltip("Actions of this character only.")]
        [SerializeReference] public List<CharacterActionType> own = new List<CharacterActionType>();

        public CharacterIdles idle = new CharacterIdles();

        readonly Dictionary<string, bool> held = new Dictionary<string, bool>();

        /// <summary>Every action, sets first. A later action with the same id replaces an earlier one.</summary>
        public IEnumerable<CharacterActionType> All()
        {
            foreach (var set in sets)
                if (set != null)
                    foreach (var a in set.actions)
                        if (a != null) yield return a;
            foreach (var a in own)
                if (a != null) yield return a;
        }

        /// <summary>Writes the actions and the idle rule into the module's settings.</summary>
        public void Build(CharacterSettings settings, StrandCharacter character)
        {
            settings.Actions = new List<ActionSpec>();
            foreach (var a in All())
            {
                if (string.IsNullOrEmpty(a.id)) continue;
                settings.Actions.RemoveAll(s => s.Id == a.id);
                settings.Actions.Add(a.Build(character));
            }
            IdleRule? rule = null;
            foreach (var set in sets)
                if (set != null && set.idle.enabled) rule = Rule(set.idle);
            if (idle.enabled) rule = Rule(idle);
            settings.Idle = rule;
        }

        static IdleRule Rule(CharacterIdles idles)
        {
            var rule = new IdleRule { After = idles.after, Random = idles.random };
            foreach (var g in idles.gestures) if (!string.IsNullOrEmpty(g)) rule.Gestures.Add(g);
            return rule;
        }

        /// <summary>Starts the actions whose buttons were pressed this frame (the player controls the character).</summary>
        internal void ReadPresses(StrandCharacter character, CharacterService service)
        {
            foreach (var a in All())
            {
                if (string.IsNullOrEmpty(a.input) || string.IsNullOrEmpty(a.id)) continue;
                bool now = InputBinding.IsHeld(a.input);
                held.TryGetValue(a.input + "\n" + a.id, out bool before);
                held[a.input + "\n" + a.id] = now;
                if (now && !before) service.Press(character.gameObject, a.id);
                else if (!now && before) service.Release(character.gameObject, a.id);
            }

        }
    }
}

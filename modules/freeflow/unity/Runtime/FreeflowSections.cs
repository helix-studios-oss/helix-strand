#nullable enable
using System;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>One move in the Inspector: the Animator state and its timing in seconds of the clip.</summary>
    [Serializable]
    public sealed class StrandFreeflowMove
    {
        [Tooltip("The Animator state that plays it (on any layer).")]
        public string state = "";

        [Tooltip("Second of the clip it starts from.")]
        [Min(0f)] public float start;

        [Tooltip("Second of the clip the blow lands (its impact frame).")]
        [Min(0f)] public float impact = 0.3f;

        [Tooltip("Second of the clip the move ends and the fighter is free again.")]
        [Min(0f)] public float end = 0.7f;

        [Tooltip("Speed it plays at (fed to the Animator's speed parameter).")]
        [Min(0.05f)] public float speed = 1.3f;

        [Tooltip("A second impact (two-beat moves: the first blow does no harm, the second finishes). 0: none.")]
        [Min(0f)] public float impact2;

        public StrandFreeflowMove() { }

        public StrandFreeflowMove(string state, float start, float impact, float end, float speed = 1.3f, float impact2 = 0f)
        {
            this.state = state;
            this.start = start;
            this.impact = impact;
            this.end = end;
            this.speed = speed;
            this.impact2 = impact2;
        }

        public FreeflowMove Build() => new FreeflowMove(state, start, impact, end, speed, impact2);

        public static StrandFreeflowMove From(FreeflowMove m) =>
            new StrandFreeflowMove(m.State, (float)m.Start, (float)m.Impact, (float)m.End, (float)m.Speed, (float)m.Impact2);

        internal static List<StrandFreeflowMove> From(List<FreeflowMove> moves)
        {
            var list = new List<StrandFreeflowMove>();
            foreach (var m in moves) list.Add(From(m));
            return list;
        }

        internal static List<FreeflowMove> Build(List<StrandFreeflowMove> moves)
        {
            var list = new List<FreeflowMove>();
            foreach (var m in moves)
                if (m != null && !string.IsNullOrEmpty(m.state)) list.Add(m.Build());
            return list;
        }
    }

    /// <summary>How much a kind of blow dazes an enemy (it breaks at the enemy's Daze threshold) and how hard it shakes it.</summary>
    [Serializable]
    public sealed class StrandFreeflowWeight
    {
        [Min(0f)] public float daze;
        [Min(0f)] public float force;

        public StrandFreeflowWeight() { }

        public StrandFreeflowWeight(float daze, float force)
        {
            this.daze = daze;
            this.force = force;
        }
    }

    // ---------------------------------------------------------------- fighter

    /// <summary>How far strikes reach and how the fighter glides to the enemy.</summary>
    [Serializable]
    [StrandSection(Icon = "move-horizontal", Title = "Reach & Glide")]
    public sealed class FreeflowReachSection
    {
        [Tooltip("Meters within which a strike glides to an enemy. Farther: a strike in the air.")]
        [Min(0f)] public float maxStrikeRange = 5.5f;

        [Tooltip("Enemies nearer than this get close blows; farther ones a far blow (a flying kick).")]
        [Min(0f)] public float closeRange = 2.3f;

        [Tooltip("Meters from the enemy the glide stops at.")]
        [Min(0f)] public float stopDistance = 1f;

        [Tooltip("Seconds the shortest and the longest glides take.")]
        [Min(0f)] public float minTravel = 0.13f;
        [Min(0f)] public float maxTravel = 0.25f;

        [Tooltip("Seconds of the move that always play before the impact, however short the glide.")]
        [Min(0f)] public float minLead = 0.1f;

        [Tooltip("Seconds after an impact before the next strike may glide.")]
        [Min(0f)] public float chainDelay = 0.1f;

        [Tooltip("Seconds a press is kept when the fighter is busy (pressed during a blow, done after it).")]
        [Min(0f)] public float bufferTime = 0.35f;
    }

    /// <summary>The combo meter: heavy blows, takedowns and the freeflow boost.</summary>
    [Serializable]
    [StrandSection(Icon = "flame", Title = "Combo")]
    public sealed class FreeflowComboSection
    {
        [Tooltip("Every this many blows, a heavy finisher. 0: never.")]
        [Min(0)] public int heavyEvery = 5;

        [Tooltip("Seconds without landing a blow before the combo breaks. A miss or a hit taken breaks it at once.")]
        [Min(0.1f)] public float comboWindow = 1.6f;

        [Tooltip("Combo that readies a takedown (spent by it). 0: takedowns are always ready.")]
        [Min(0)] public int takedownCombo = 6;

        [Tooltip("Combo where the fighter enters freeflow: moves play faster.")]
        [Min(0)] public int freeflowCombo = 8;

        [Tooltip("How much faster moves play in freeflow.")]
        [Min(1f)] public float freeflowBoost = 1.18f;
    }

    /// <summary>Counters, stuns and blows on the ground.</summary>
    [Serializable]
    [StrandSection(Icon = "shield", Title = "Counter & Stun")]
    public sealed class FreeflowCounterSection
    {
        [Tooltip("Meters within which an attack with its warning on can be countered.")]
        [Min(0f)] public float counterRange = 3.2f;

        [Tooltip("Meters a stun reaches, and the radius of the enemies it stuns around the first one.")]
        [Min(0f)] public float stunRange = 3.5f;
        [Min(0f)] public float stunRadius = 2.6f;

        [Tooltip("Blows on a stunned enemy (a beatdown) play this much faster.")]
        [Min(1f)] public float beatdownSpeed = 1.7f;

        [Tooltip("Meters within which a strike goes for an enemy lying on the ground.")]
        [Min(0f)] public float groundRange = 3.2f;

        [Tooltip("Meters from a lying enemy a ground blow stops at.")]
        [Min(0f)] public float groundStopDistance = 0.45f;
    }

    /// <summary>The evade: a quick hop away, or a vault over an enemy in the way.</summary>
    [Serializable]
    [StrandSection(Icon = "wind", Title = "Evade")]
    public sealed class FreeflowEvadeSection
    {
        [Tooltip("Meters an evade covers, and seconds it takes.")]
        [Min(0f)] public float distance = 3.6f;
        [Min(0.05f)] public float duration = 0.34f;

        [Tooltip("An evade toward an enemy vaults over it and lands this far behind it.")]
        [Min(0f)] public float vaultLanding = 1.5f;

        [Tooltip("Meters high the vault goes.")]
        [Min(0f)] public float vaultHeight = 1.1f;
    }

    /// <summary>An evade just before a blow lands: slow motion and a dodge counter.</summary>
    [Serializable]
    [StrandSection(Icon = "hourglass", Title = "Perfect Dodge")]
    public sealed class FreeflowPerfectDodgeSection
    {
        public bool enabled = true;

        [Tooltip("An evade this many seconds before an attack lands (or this many after) is perfect.")]
        [Min(0f)] public float before = 0.25f;
        [Min(0f)] public float after = 0.05f;

        [Tooltip("Meters the attacker may be from the fighter.")]
        [Min(0f)] public float distance = 3.5f;

        [Tooltip("Seconds before another perfect dodge.")]
        [Min(0f)] public float cooldown = 0.6f;

        [Tooltip("The enemies play this much slower, for this many seconds.")]
        [Range(0.01f, 1f)] public float slowScale = 0.15f;
        [Min(0f)] public float slowSeconds = 1.1f;

        [Tooltip("Seconds the dodge counter (the next strike on the attacker) stays ready.")]
        [Min(0f)] public float counterWindow = 1.1f;
    }

    /// <summary>Damage, daze and force of each kind of blow.</summary>
    [Serializable]
    [StrandSection(Icon = "heart-crack", Title = "Damage")]
    public sealed class FreeflowDamageSection
    {
        [Tooltip("Health one blow takes from an enemy (through Strand Stats, or its own Health). A takedown always finishes it.")]
        [Min(0f)] public float blowDamage = 34f;

        [Tooltip("The damage kind for Strand Stats (When it is damaged can filter by it).")]
        public string kind = "melee";

        public StrandFreeflowWeight strike = new StrandFreeflowWeight(14, 8);
        public StrandFreeflowWeight heavy = new StrandFreeflowWeight(30, 26);
        public StrandFreeflowWeight counter = new StrandFreeflowWeight(35, 26);
        public StrandFreeflowWeight stun = new StrandFreeflowWeight(40, 6);
        public StrandFreeflowWeight takedown = new StrandFreeflowWeight(0, 40);

        [Tooltip("The dodge counter: how many blows' damage it does, its daze and its force.")]
        [Min(0f)] public float dodgeCounterBlows = 2f;
        [Min(0f)] public float dodgeCounterDaze = 45f;
        [Min(0f)] public float dodgeCounterForce = 32f;
    }

    /// <summary>The moves: Animator states with the timing of their clips.</summary>
    [Serializable]
    [StrandSection(Icon = "list-ordered", Title = "Moves")]
    public sealed class FreeflowMovesSection
    {
        [Tooltip("Blows on a near enemy, in turn.")]
        public List<StrandFreeflowMove> close = StrandFreeflowMove.From(new FreeflowSettings().Close);

        [Tooltip("Blows that end a long glide.")]
        public List<StrandFreeflowMove> far = StrandFreeflowMove.From(new FreeflowSettings().Far);

        [Tooltip("Heavy blows: every Heavy Every-th one and the last blow of a fight.")]
        public List<StrandFreeflowMove> finishers = StrandFreeflowMove.From(new FreeflowSettings().Finishers);

        [Tooltip("Blows on an enemy lying on the ground.")]
        public List<StrandFreeflowMove> groundHits = StrandFreeflowMove.From(new FreeflowSettings().GroundHits);

        [Tooltip("A counter answered with a duck (the enemy swings over the fighter).")]
        public StrandFreeflowMove duck = StrandFreeflowMove.From(new FreeflowSettings().Duck);
        public StrandFreeflowMove counter = StrandFreeflowMove.From(new FreeflowSettings().Counter);
        public StrandFreeflowMove stun = StrandFreeflowMove.From(new FreeflowSettings().Stun);
        public StrandFreeflowMove takedown = StrandFreeflowMove.From(new FreeflowSettings().Takedown);
        public StrandFreeflowMove groundTakedown = StrandFreeflowMove.From(new FreeflowSettings().GroundTakedown);
        public StrandFreeflowMove dodgeCounter = StrandFreeflowMove.From(new FreeflowSettings().DodgeCounter);
    }

    /// <summary>The Animator: other states the fighter plays, and the parameter that sets their speed.</summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard", Title = "Animation")]
    public sealed class FreeflowFighterAnimation
    {
        [Tooltip("The Animator. Empty: the Strand Character's.")]
        public Animator? animator;

        [Tooltip("A Float parameter set to each move's speed (use it as the Speed Multiplier of the move states). Empty: moves play at their states' speed.")]
        public string speedParameter = "ActionSpeed";

        [Tooltip("The state a long glide starts with (a short run). Empty: none.")]
        public string dashState = "Dash";

        public string evadeForward = "Evade Forward";
        public string evadeBack = "Evade Back";
        public string evadeLeft = "Evade Left";
        public string evadeRight = "Evade Right";

        [Tooltip("Played when an enemy's blow lands on the fighter.")]
        public string hitState = "Hit";

        [Tooltip("The state a layer goes back to when a move ends (an empty state of an override layer). Missing: the move's own exit.")]
        public string endState = "Empty";
    }

    /// <summary>The player's buttons (or leave them empty and use the Freeflow actions of a Character Action Set).</summary>
    [Serializable]
    [StrandSection(Icon = "gamepad-2", Title = "Player")]
    public sealed class FreeflowPlayerSection
    {
        [Tooltip("Reads the buttons below for the player's character.")]
        public bool enabled = true;

        [Tooltip("Only while a fight is on: out of fights the buttons do nothing (and other modules may use them).")]
        public bool onlyInFights = true;

        [Strand.Modules.Input.StrandInput] public string strike = "<Mouse>/leftButton|<Gamepad>/buttonWest";
        [Strand.Modules.Input.StrandInput] public string counter = "<Mouse>/rightButton|<Gamepad>/buttonNorth";
        [Strand.Modules.Input.StrandInput] public string evade = "<Keyboard>/leftAlt|<Gamepad>/buttonSouth";
        [Strand.Modules.Input.StrandInput] public string stun = "<Mouse>/middleButton|<Gamepad>/buttonEast";
        [Strand.Modules.Input.StrandInput] public string takedown = "<Keyboard>/e|<Gamepad>/rightShoulder";
    }

    /// <summary>What a landed blow looks like: an effect at the point and the camera's shake.</summary>
    [Serializable]
    [StrandSection(Icon = "sparkles", Title = "Effects")]
    public sealed class FreeflowEffectsSection
    {
        [Tooltip("A prefab spawned where each blow lands (sparks, dust). Empty: none.")]
        public GameObject? hitEffect;

        [Tooltip("Seconds before the spawned effect is removed.")]
        [Min(0.1f)] public float effectSeconds = 2f;

        [Tooltip("The camera shakes on each blow (needs the Strand Camera module): trauma of a strike, and of a heavy blow, counter or takedown.")]
        public bool shakeCamera = true;
        [Range(0f, 1f)] public float strikeShake = 0.12f;
        [Range(0f, 1f)] public float heavyShake = 0.35f;

        [Tooltip("Degrees the camera's field of view opens on heavy blows and takedowns.")]
        [Min(0f)] public float heavyFovKick = 3f;
    }

    // ---------------------------------------------------------------- enemy

    /// <summary>Health and the damage the enemy's blows do.</summary>
    [Serializable]
    [StrandSection(Icon = "heart", Title = "Health & Damage")]
    public sealed class FreeflowEnemyHealth
    {
        [Tooltip("Health when the enemy has no Strand Stats (with Stats, its health attribute is used).")]
        [Min(1f)] public float health = 100f;

        [Tooltip("Damage of each of its blows to the fighter.")]
        [Min(0f)] public float damage = 10f;

        [Tooltip("The damage kind for Strand Stats.")]
        public string kind = "melee";
    }

    /// <summary>How the enemy moves around the fighter.</summary>
    [Serializable]
    [StrandSection(Icon = "footprints", Title = "Movement")]
    public sealed class FreeflowEnemyMovement
    {
        [Tooltip("Meters per second walking around the fighter, and running in to attack.")]
        [Min(0f)] public float walkSpeed = 1.5f;
        [Min(0f)] public float runSpeed = 5.2f;

        [Tooltip("The ring the enemy keeps around the fighter while waiting for its turn, in meters.")]
        [Min(0f)] public float ringMin = 3.2f;
        [Min(0f)] public float ringMax = 5.5f;

        [Tooltip("Meters from the fighter it attacks from.")]
        [Min(0f)] public float attackReach = 1.6f;

        [Tooltip("Seconds running in before it gives up its turn.")]
        [Min(0f)] public float approachTimeout = 3f;

        [Tooltip("Seconds it holds still while the fighter counters another enemy.")]
        [Min(0f)] public float holdWhileCountered = 0.7f;

        [Tooltip("How fast it turns to face the fighter.")]
        [Min(0f)] public float turnSpeed = 8f;

        [Tooltip("Gravity on its Character Controller, m/s².")]
        public float gravity = -9.81f;
    }

    /// <summary>Its attacks and how long it stays stunned or down.</summary>
    [Serializable]
    [StrandSection(Icon = "swords", Title = "Attacks")]
    public sealed class FreeflowEnemyAttacks
    {
        [Tooltip("Its attacks, one picked at random each turn. Impact: when it lands (counter before it).")]
        public List<StrandFreeflowMove> attacks = StrandFreeflowMove.From(new FreeflowEnemySettings().Attacks);

        [Tooltip("Seconds a stun lasts, a knock-down lies, and the get-up takes.")]
        [Min(0f)] public float stunSeconds = 3f;
        [Min(0f)] public float downSeconds = 2.3f;
        [Min(0f)] public float getUpSeconds = 1.1f;
    }

    /// <summary>The daze meter: heavy blows fill it, and when it breaks the enemy is dazed.</summary>
    [Serializable]
    [StrandSection(Icon = "activity", Title = "Daze")]
    public sealed class FreeflowEnemyDaze
    {
        [Tooltip("Daze that breaks it. 0: never dazed.")]
        [Min(0f)] public float threshold = 80f;

        [Tooltip("0 to 1: share of every daze it shrugs off.")]
        [Range(0f, 1f)] public float resistance;

        [Tooltip("Seconds without blows before the meter drains, and how fast it drains per second.")]
        [Min(0f)] public float decayDelay = 2.5f;
        [Min(0f)] public float decayRate = 12f;

        [Tooltip("Seconds a daze lasts; each daze soon after another lasts Repeat Factor as long.")]
        [Min(0f)] public float dazeSeconds = 4f;
        [Range(0f, 1f)] public float repeatFactor = 0.7f;

        [Tooltip("Seconds after a daze it resists more, and how much more (0 to 1).")]
        [Min(0f)] public float recoverySeconds = 6f;
        [Range(0f, 1f)] public float recoveryGain = 0.4f;

        [Tooltip("Force that makes a light stagger, and a heavy one.")]
        [Min(0f)] public float lightStagger = 5f;
        [Min(0f)] public float heavyStagger = 20f;
    }

    /// <summary>The Animator states and parameters the enemy plays; missing states are skipped.</summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard", Title = "Animation")]
    public sealed class FreeflowEnemyAnimation
    {
        [Tooltip("The Animator. Empty: the first one on this object or its children.")]
        public Animator? animator;

        [Tooltip("Float parameters of its walk blend: sideways and forward speed (1 = walk, 2.5 = run).")]
        public string moveX = "MoveX";
        public string moveY = "MoveY";

        [Tooltip("A Float parameter set to each attack's speed. Empty: attacks play at their states' speed.")]
        public string speedParameter = "ActionSpeed";

        public string locomotion = "Locomotion";
        public string hitForward = "Hit Forward";
        public string hitLeft = "Hit Left";
        public string hitRight = "Hit Right";
        public string headHit = "Head Hit";
        public string stunBegin = "Stun Begin";
        public string stunLoop = "Stun Loop";
        public string stunEnd = "Stun End";
        public string knockDown = "Knock Down";
        public string lying = "Lying";
        public string getUp = "Get Up";
        public string deathForward = "Death Forward";
        public string deathBack = "Death Back";
        public string flyBack = "Fly Back";
    }

    /// <summary>The warning shown over the enemy's head while its attack can be countered.</summary>
    [Serializable]
    [StrandSection(Icon = "triangle-alert", Title = "Warning")]
    public sealed class FreeflowEnemyWarning
    {
        [Tooltip("An object shown while it attacks (its own warning). Empty: a simple marker over the head.")]
        public GameObject? indicator;

        [Tooltip("Shows a simple marker over the head when there is no indicator.")]
        public bool simpleMarker = true;

        [Tooltip("Marker color when the fighter is close enough to counter, and when not.")]
        public Color counterable = new Color(0.3f, 0.75f, 1f);
        public Color tooFar = new Color(1f, 0.55f, 0.2f);

        [Tooltip("Meters above the enemy's feet.")]
        [Min(0f)] public float height = 2.15f;
    }

    // ---------------------------------------------------------------- director

    /// <summary>Who fights: the fighter and the enemies.</summary>
    [Serializable]
    [StrandSection(Icon = "users", Title = "Fight")]
    public sealed class FreeflowFightSection
    {
        [Tooltip("The fighter. Empty: the player's Strand Freeflow Fighter.")]
        public StrandFreeflowFighter? fighter;

        [Tooltip("The enemies. Empty: every Strand Freeflow Enemy under this object.")]
        public List<StrandFreeflowEnemy> enemies = new List<StrandFreeflowEnemy>();

        [Tooltip("The fight starts when the fighter comes this close to an enemy. 0: at once (or with the Begin fight Instruction).")]
        [Min(0f)] public float startRadius = 8f;
    }

    /// <summary>How the enemies take turns to attack.</summary>
    [Serializable]
    [StrandSection(Icon = "timer", Title = "Turns")]
    public sealed class FreeflowTurnsSection
    {
        [Tooltip("Seconds before the first attack.")]
        [Min(0f)] public float firstDelay = 1.2f;

        [Tooltip("Seconds between attacks, picked at random between these.")]
        [Min(0f)] public float minDelay = 0.55f;
        [Min(0f)] public float maxDelay = 1.45f;

        [Tooltip("Chance (0 to 1) that two enemies attack together, with three or more standing.")]
        [Range(0f, 1f)] public float doubleChance = 0.4f;

        [Tooltip("Most enemies attacking at once.")]
        [Min(1)] public int maxAttackers = 2;
    }

    /// <summary>The camera during the fight (needs the Strand Camera module).</summary>
    [Serializable]
    [StrandSection(Icon = "camera", Title = "Camera")]
    public sealed class FreeflowCameraSection
    {
        [Tooltip("A Strand Shot Camera shown while the fight is on (usually a Fight shot). Empty: the camera does not change.")]
        public GameObject? fightShot;

        [Tooltip("Seconds of the blend to the fight shot, and back.")]
        [Min(0f)] public float blendIn = 0.6f;
        [Min(0f)] public float blendOut = 0.8f;

        [Tooltip("Seconds the fight shot stays after the fight ends.")]
        [Min(0f)] public float linger = 2.5f;
    }
}

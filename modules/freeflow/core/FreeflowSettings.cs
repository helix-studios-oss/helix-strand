using System.Collections.Generic;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// One move: the Animator state that plays it and its timing in seconds of the clip (start, impact frame,
    /// end, an optional second impact) and the speed it plays at.
    /// </summary>
    public sealed class FreeflowMove
    {
        public FreeflowMove() { }

        public FreeflowMove(string state, double start, double impact, double end, double speed = 1.3, double impact2 = 0)
        {
            State = state;
            Start = start;
            Impact = impact;
            End = end;
            Speed = speed;
            Impact2 = impact2;
        }

        /// <summary>The Animator state that plays it.</summary>
        public string State { get; set; } = "";

        public double Start { get; set; }
        public double Impact { get; set; } = 0.3;
        public double End { get; set; } = 0.7;

        /// <summary>A second impact (a two-beat move: the first blow does no harm, the second finishes). 0: none.</summary>
        public double Impact2 { get; set; }

        public double Speed { get; set; } = 1.3;

        public StrikeWindow Window => new StrikeWindow(Start, Impact, End, Impact2, Speed);

        public FreeflowMove Clone() => (FreeflowMove)MemberwiseClone();
    }

    /// <summary>How much a kind of blow dazes an enemy and how hard it shakes it.</summary>
    public sealed class HitWeight
    {
        public HitWeight(double daze, double force)
        {
            Daze = daze;
            Force = force;
        }

        public double Daze { get; set; }
        public double Force { get; set; }
    }

    /// <summary>A freeflow fighter: reach and glide, combo, counter, stun, evade, perfect dodge, damage and its moves.</summary>
    public sealed class FreeflowSettings
    {
        // ---- reach and glide

        /// <summary>Meters within which a strike glides to an enemy.</summary>
        public double MaxStrikeRange { get; set; } = 5.5;

        /// <summary>Meters under which the close moves play (beyond: the far moves).</summary>
        public double CloseRange { get; set; } = 2.3;

        /// <summary>Meters from the enemy where a glide stops.</summary>
        public double StopDistance { get; set; } = 1;

        /// <summary>Seconds of the shortest and longest glide.</summary>
        public double MinTravel { get; set; } = 0.13;
        public double MaxTravel { get; set; } = 0.25;

        /// <summary>Least seconds from a press to the impact.</summary>
        public double MinLead { get; set; } = 0.1;

        /// <summary>Seconds after an impact before the next press is taken.</summary>
        public double ChainDelay { get; set; } = 0.1;

        /// <summary>Seconds a press is kept while the fighter cannot act yet.</summary>
        public double BufferTime { get; set; } = 0.35;

        // ---- combo

        /// <summary>Every this many blows, a finisher (0: never).</summary>
        public int HeavyEvery { get; set; } = 5;

        /// <summary>Seconds without landing a blow before the combo breaks.</summary>
        public double ComboWindow { get; set; } = 1.6;

        /// <summary>Blows that charge the special takedown.</summary>
        public int TakedownCombo { get; set; } = 6;

        /// <summary>From this combo on, blows are faster (Freeflow Boost).</summary>
        public int FreeflowCombo { get; set; } = 8;

        public double FreeflowBoost { get; set; } = 1.18;

        // ---- counter, stun, beatdown, ground

        /// <summary>Meters within which a telegraphed attack can be countered.</summary>
        public double CounterRange { get; set; } = 3.2;

        /// <summary>Meters within which the stun glides to an enemy.</summary>
        public double StunRange { get; set; } = 3.5;

        /// <summary>The stun also reaches the enemies this close in front.</summary>
        public double StunRadius { get; set; } = 2.6;

        /// <summary>Blows on a stunned enemy play this much faster (a beatdown).</summary>
        public double BeatdownSpeed { get; set; } = 1.7;

        /// <summary>Meters within which lying enemies can be hit and finished.</summary>
        public double GroundRange { get; set; } = 3.2;

        /// <summary>Meters from a lying enemy's chest where the fighter stands to hit it.</summary>
        public double GroundStopDistance { get; set; } = 0.45;

        // ---- evade

        public double EvadeDistance { get; set; } = 3.6;
        public double EvadeDuration { get; set; } = 0.34;

        /// <summary>Meters behind a vaulted enemy where the fighter lands.</summary>
        public double VaultLanding { get; set; } = 1.5;

        public double VaultHeight { get; set; } = 1.1;

        // ---- perfect dodge

        /// <summary>An evade that starts this close before a committed enemy blow lands is perfect.</summary>
        public bool PerfectDodge { get; set; } = true;

        public double PerfectDodgeBefore { get; set; } = 0.25;
        public double PerfectDodgeAfter { get; set; } = 0.05;

        /// <summary>Only blows from this close count.</summary>
        public double PerfectDodgeDistance { get; set; } = 3.5;

        public double PerfectDodgeCooldown { get; set; } = 0.6;

        /// <summary>The enemies slow down to this pace for Slow Seconds (the fighter does not).</summary>
        public double SlowScale { get; set; } = 0.15;

        public double SlowSeconds { get; set; } = 1.1;

        /// <summary>Seconds after a perfect dodge in which a strike becomes the dodge counter on the attacker.</summary>
        public double DodgeCounterWindow { get; set; } = 1.1;

        // ---- damage

        /// <summary>Health one blow takes from an enemy (a takedown takes all of it; a stun none).</summary>
        public double BlowDamage { get; set; } = 34;

        /// <summary>The damage kind for Stats (When it is damaged filters by it).</summary>
        public string Kind { get; set; } = "melee";

        /// <summary>Daze and force of each kind of blow (Strike, Heavy, Counter, Stun, Takedown).</summary>
        public Dictionary<HitKind, HitWeight> Weights { get; set; } = new Dictionary<HitKind, HitWeight>
        {
            [HitKind.Strike] = new HitWeight(14, 8),
            [HitKind.Heavy] = new HitWeight(30, 26),
            [HitKind.Counter] = new HitWeight(35, 26),
            [HitKind.Stun] = new HitWeight(40, 6),
            [HitKind.Takedown] = new HitWeight(0, 40),
        };

        /// <summary>The dodge counter: blows, daze and force.</summary>
        public double DodgeCounterBlows { get; set; } = 2;
        public double DodgeCounterDaze { get; set; } = 45;
        public double DodgeCounterForce { get; set; } = 32;

        // ---- moves

        /// <summary>Blows on a near enemy, in turn.</summary>
        public List<FreeflowMove> Close { get; set; } = new List<FreeflowMove>
        {
            new FreeflowMove("Jab", 0, 0.25, 0.5), new FreeflowMove("Cross", 0, 0.25, 0.5), new FreeflowMove("Kick", 0, 0.3, 0.6),
        };

        /// <summary>Blows that end a long glide.</summary>
        public List<FreeflowMove> Far { get; set; } = new List<FreeflowMove> { new FreeflowMove("Flying Kick", 0, 0.25, 0.8, 1.25) };

        /// <summary>Heavy blows (every Heavy Every-th, and the last blow of a fight).</summary>
        public List<FreeflowMove> Finishers { get; set; } = new List<FreeflowMove> { new FreeflowMove("Heavy Kick", 0, 0.45, 0.9, 1.1) };

        /// <summary>Blows on a lying enemy.</summary>
        public List<FreeflowMove> GroundHits { get; set; } = new List<FreeflowMove> { new FreeflowMove("Ground Punch", 0, 0.3, 0.6, 1.3) };

        public FreeflowMove Duck { get; set; } = new FreeflowMove("Duck", 0, 0.25, 0.4, 1.8);
        public FreeflowMove Counter { get; set; } = new FreeflowMove("Counter", 0, 0.25, 0.7, 1.35);
        public FreeflowMove Stun { get; set; } = new FreeflowMove("Stun", 0, 0.3, 0.8, 1.6);
        public FreeflowMove Takedown { get; set; } = new FreeflowMove("Takedown", 0, 0.75, 1, 1.2);
        public FreeflowMove GroundTakedown { get; set; } = new FreeflowMove("Ground Takedown", 0, 0.5, 1.3, 1.35, 1);
        public FreeflowMove DodgeCounter { get; set; } = new FreeflowMove("Dodge Counter", 0, 0.45, 0.9, 1.1);

        // ---- other states

        /// <summary>The state that a long glide starts with (a short run). Empty: none.</summary>
        public string DashState { get; set; } = "Dash";

        public string EvadeForward { get; set; } = "Evade Forward";
        public string EvadeBack { get; set; } = "Evade Back";
        public string EvadeLeft { get; set; } = "Evade Left";
        public string EvadeRight { get; set; } = "Evade Right";

        /// <summary>Played when an enemy blow lands on the fighter.</summary>
        public string HitState { get; set; } = "Hit";

        /// <summary>The state that ends a move (the move layer goes back to it). Empty: the engine's default.</summary>
        public string FreeState { get; set; } = "";

        public FreeflowSettings Clone()
        {
            var c = (FreeflowSettings)MemberwiseClone();
            c.Weights = new Dictionary<HitKind, HitWeight>();
            foreach (var kv in Weights) c.Weights[kv.Key] = new HitWeight(kv.Value.Daze, kv.Value.Force);
            c.Close = CloneList(Close);
            c.Far = CloneList(Far);
            c.Finishers = CloneList(Finishers);
            c.GroundHits = CloneList(GroundHits);
            c.Duck = Duck.Clone();
            c.Counter = Counter.Clone();
            c.Stun = Stun.Clone();
            c.Takedown = Takedown.Clone();
            c.GroundTakedown = GroundTakedown.Clone();
            c.DodgeCounter = DodgeCounter.Clone();
            return c;
        }

        internal static List<FreeflowMove> CloneList(List<FreeflowMove> moves)
        {
            var list = new List<FreeflowMove>();
            foreach (var m in moves)
                if (m != null) list.Add(m.Clone());
            return list;
        }

        internal HitWeight Weigh(HitKind kind) => Weights.TryGetValue(kind, out var w) ? w : new HitWeight(0, 0);
    }

    /// <summary>An enemy of a freeflow fight: health, damage, movement, attacks, daze and its reaction states.</summary>
    public sealed class FreeflowEnemySettings
    {
        /// <summary>Health when the enemy has no Strand Stats.</summary>
        public double Health { get; set; } = 100;

        /// <summary>Damage its blow does to the fighter.</summary>
        public double Damage { get; set; } = 10;

        public string Kind { get; set; } = "melee";

        // ---- movement

        public double WalkSpeed { get; set; } = 1.5;
        public double RunSpeed { get; set; } = 5.2;

        /// <summary>It circles the fighter between these distances.</summary>
        public double RingMin { get; set; } = 3.2;
        public double RingMax { get; set; } = 5.5;

        /// <summary>Meters from which its blow lands.</summary>
        public double AttackReach { get; set; } = 1.6;

        /// <summary>Seconds it runs in to attack before it gives up.</summary>
        public double ApproachTimeout { get; set; } = 3;

        /// <summary>While the fighter counters someone else, its blow waits this many seconds (several counters in a row).</summary>
        public double HoldWhileCountered { get; set; } = 0.7;

        /// <summary>How fast it turns to the fighter.</summary>
        public double TurnSpeed { get; set; } = 8;

        // ---- attacks and reactions

        public List<FreeflowMove> Attacks { get; set; } = new List<FreeflowMove>
        {
            new FreeflowMove("Punch", 0, 0.45, 0.9, 0.9), new FreeflowMove("Kick", 0, 0.5, 1, 0.95),
        };

        /// <summary>Seconds it stays stunned by a stun.</summary>
        public double StunSeconds { get; set; } = 3;

        /// <summary>Seconds it lies down before it gets up, and seconds getting up.</summary>
        public double DownSeconds { get; set; } = 2.3;
        public double GetUpSeconds { get; set; } = 1.1;

        // ---- daze

        /// <summary>Daze that breaks it (0: never dazed).</summary>
        public double DazeThreshold { get; set; } = 80;

        /// <summary>0..1: share of every daze it shrugs off.</summary>
        public double DazeResistance { get; set; }

        public double DazeDecayDelay { get; set; } = 2.5;
        public double DazeDecayRate { get; set; } = 12;

        /// <summary>Seconds a daze lasts.</summary>
        public double DazeSeconds { get; set; } = 4;

        /// <summary>Each daze soon after another lasts this much less.</summary>
        public double RepeatFactor { get; set; } = 0.7;

        public double RecoverySeconds { get; set; } = 6;
        public double RecoveryGain { get; set; } = 0.4;

        /// <summary>Force of a blow from which it flinches, and from which it reels back.</summary>
        public double LightStagger { get; set; } = 5;
        public double HeavyStagger { get; set; } = 20;

        // ---- states

        public string Locomotion { get; set; } = "Locomotion";
        public string HitForward { get; set; } = "Hit Forward";
        public string HitLeft { get; set; } = "Hit Left";
        public string HitRight { get; set; } = "Hit Right";
        public string HeadHit { get; set; } = "Head Hit";
        public string StunBegin { get; set; } = "Stun Begin";
        public string StunLoop { get; set; } = "Stun Loop";
        public string StunEnd { get; set; } = "Stun End";
        public string KnockDownBegin { get; set; } = "Knock Down";
        public string KnockDownLoop { get; set; } = "Lying";
        public string KnockDownEnd { get; set; } = "Get Up";
        public string DeathForward { get; set; } = "Death Forward";
        public string DeathBack { get; set; } = "Death Back";
        public string FlyBack { get; set; } = "Fly Back";

        public FreeflowEnemySettings Clone()
        {
            var c = (FreeflowEnemySettings)MemberwiseClone();
            c.Attacks = FreeflowSettings.CloneList(Attacks);
            return c;
        }
    }

    /// <summary>A freeflow fight: when it starts and how the enemies take turns.</summary>
    public sealed class FreeflowFightSettings
    {
        /// <summary>The fight starts when the fighter comes this close to an enemy (0: at once).</summary>
        public double StartRadius { get; set; } = 8;

        public double MinDelay { get; set; } = 0.55;
        public double MaxDelay { get; set; } = 1.45;

        /// <summary>Chance that two enemies attack together (with three or more standing).</summary>
        public double DoubleChance { get; set; } = 0.4;

        /// <summary>Seconds before the first attack.</summary>
        public double FirstDelay { get; set; } = 1.2;

        /// <summary>Most enemies attacking at once.</summary>
        public int MaxAttackers { get; set; } = 2;

        public FreeflowFightSettings Clone() => (FreeflowFightSettings)MemberwiseClone();
    }
}

using System;
using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Freeflow
{
    /// <summary>What the player asks the fighter to do.</summary>
    public enum FreeflowAction { None, Strike, Counter, Evade, Stun, Takedown }

    /// <summary>What a freeflow fighter is doing.</summary>
    public enum FighterPhase { Free, Striking, Countering, Evading, Stunning, Takedown, HitReact, Dead }

    /// <summary>The kind of a blow.</summary>
    public enum HitKind { Strike, Heavy, Counter, Stun, Takedown }

    /// <summary>What an enemy of a freeflow fight is doing.</summary>
    public enum EnemyPhase { Circling, Approach, Attacking, HitStun, Stunned, KnockedDown, GettingUp, Dead }

    /// <summary>How a fight goes.</summary>
    public enum FightPhase { Waiting, Fighting, Won, Lost }

    /// <summary>How an enemy reacts to a blow.</summary>
    public enum EnemyReaction { Flinch, KnockDown, Stun, Beatdown, GroundHit, Death, FlyBack, GroundDeath }

    /// <summary>How hard a blow shakes its victim.</summary>
    public enum StaggerLevel { None, Light, Heavy, Daze }

    /// <summary>Combo milestones a blow reached.</summary>
    [Flags]
    public enum ComboEvents { None = 0, FreeflowStarted = 1, TakedownReady = 2, Milestone = 4 }

    /// <summary>
    /// The timing of a blow, in seconds of its clip: where the move starts, the frame of the impact, where it ends,
    /// an optional second impact (a two-beat takedown) and the speed it plays at.
    /// </summary>
    public readonly struct StrikeWindow
    {
        public StrikeWindow(double start, double impact, double end, double impact2 = 0, double speed = 1.3)
        {
            Start = start;
            Impact = impact;
            End = end;
            Impact2 = impact2;
            Speed = speed;
        }

        public double Start { get; }
        public double Impact { get; }
        public double End { get; }
        public double Impact2 { get; }
        public double Speed { get; }

        public bool HasSecondImpact => Impact2 > Impact;
        public double LastImpact => HasSecondImpact ? Impact2 : Impact;

        /// <summary>Real seconds from the start to the impact.</summary>
        public double Windup => Math.Max(0, Impact - Start) / Math.Max(0.01, Speed);

        /// <summary>Real seconds from the impact to the end.</summary>
        public double Recovery => Math.Max(0, End - Impact) / Math.Max(0.01, Speed);
    }

    /// <summary>How a blow plays out: when it lands and from where its clip starts.</summary>
    public readonly struct StrikePlan
    {
        public StrikePlan(double speed, double travel, double lead, double delay, double clipStart, double second, double recovery, double actionableAfter, double endsAfter)
        {
            Speed = speed;
            Travel = travel;
            Lead = lead;
            Delay = delay;
            ClipStart = clipStart;
            Second = second;
            Recovery = recovery;
            ActionableAfter = actionableAfter;
            EndsAfter = endsAfter;
        }

        /// <summary>Speed the clip plays at.</summary>
        public double Speed { get; }

        /// <summary>Seconds of the glide.</summary>
        public double Travel { get; }

        /// <summary>Seconds from now to the impact.</summary>
        public double Lead { get; }

        /// <summary>Seconds before the clip starts (a run is seen first when the glide is longer than the windup).</summary>
        public double Delay { get; }

        /// <summary>Second of the clip it starts at (part of the windup is skipped when the enemy is near).</summary>
        public double ClipStart { get; }

        /// <summary>Seconds between the two impacts of a two-beat move (0: one impact).</summary>
        public double Second { get; }

        public double Recovery { get; }

        /// <summary>Seconds from now until the next press is taken.</summary>
        public double ActionableAfter { get; }

        /// <summary>Seconds from now until the move ends.</summary>
        public double EndsAfter { get; }
    }

    /// <summary>The rules of a freeflow fight that need no world: priorities, when a press is taken, invulnerability.</summary>
    public static class FreeflowRules
    {
        /// <summary>Several actions pressed at once: takedown, then counter, evade, stun and strike.</summary>
        public static FreeflowAction Pick(bool strike, bool counter, bool evade, bool stun, bool takedown)
        {
            if (takedown) return FreeflowAction.Takedown;
            if (counter) return FreeflowAction.Counter;
            if (evade) return FreeflowAction.Evade;
            if (stun) return FreeflowAction.Stun;
            return strike ? FreeflowAction.Strike : FreeflowAction.None;
        }

        /// <summary>
        /// Whether a press is taken now. Free: always (outside a fight only strikes at the air and evades). A glide
        /// and a takedown take nothing; a counter cuts into a strike or a stun; anything else waits for the move's
        /// actionable time.
        /// </summary>
        public static bool CanAct(FighterPhase state, FreeflowAction action, double now, double actionableAt, bool gliding, bool fighting)
        {
            if (action == FreeflowAction.None || state == FighterPhase.Dead) return false;
            if (!fighting && action != FreeflowAction.Evade) return state == FighterPhase.Free && action == FreeflowAction.Strike;
            if (state == FighterPhase.Free) return true;
            if (gliding) return false;
            if (state == FighterPhase.Takedown) return false;
            if (action == FreeflowAction.Counter &&
                (state == FighterPhase.Striking || state == FighterPhase.Stunning || state == FighterPhase.Countering))
                return state != FighterPhase.Countering || now >= actionableAt;
            return now >= actionableAt;
        }

        /// <summary>A glide, a counter, an evade and a takedown cannot be hit.</summary>
        public static bool Invulnerable(FighterPhase state, bool gliding) =>
            gliding || state == FighterPhase.Countering || state == FighterPhase.Evading || state == FighterPhase.Takedown || state == FighterPhase.Dead;

        /// <summary>How an enemy reacts to a blow, from what it was doing, the blow and whether it survives it.</summary>
        public static EnemyReaction Decide(EnemyPhase state, HitKind kind, bool survives)
        {
            bool downed = state == EnemyPhase.KnockedDown;
            if (!survives) return downed ? EnemyReaction.GroundDeath : kind == HitKind.Strike ? EnemyReaction.Death : EnemyReaction.FlyBack;
            if (downed) return EnemyReaction.GroundHit;
            if (state == EnemyPhase.Stunned && kind == HitKind.Strike) return EnemyReaction.Beatdown;
            switch (kind)
            {
                case HitKind.Stun: return EnemyReaction.Stun;
                case HitKind.Counter:
                case HitKind.Heavy:
                case HitKind.Takedown: return EnemyReaction.KnockDown;
                default: return EnemyReaction.Flinch;
            }
        }

        /// <summary>How far (meters) and for how long (seconds) a reaction pushes the enemy back.</summary>
        public static void Push(EnemyReaction reaction, HitKind kind, out double meters, out double seconds)
        {
            switch (reaction)
            {
                case EnemyReaction.Stun: meters = 0.4; seconds = 0.2; break;
                case EnemyReaction.KnockDown: meters = kind == HitKind.Counter ? 1.6 : 2.2; seconds = 0.45; break;
                case EnemyReaction.Beatdown: meters = 0.15; seconds = 0.1; break;
                case EnemyReaction.Death: meters = 0.9; seconds = 0.4; break;
                case EnemyReaction.FlyBack: meters = 3.4; seconds = 0.75; break;
                case EnemyReaction.Flinch: meters = 0.45; seconds = 0.2; break;
                default: meters = 0; seconds = 0; break;
            }
        }

        public static double OutCubic(double t)
        {
            t = Clamp01(t);
            double u = 1 - t;
            return 1 - u * u * u;
        }

        public static double InOutSine(double t) => -(Math.Cos(Math.PI * Clamp01(t)) - 1) / 2;

        /// <summary>A jump arc: 0 at both ends, <paramref name="height"/> in the middle.</summary>
        public static double Arc(double t, double height) => 4 * height * Clamp01(t) * (1 - Clamp01(t));

        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;
    }

    /// <summary>
    /// Keeps the last press for a moment, so a press made during a blow is done as soon as the blow lets it
    /// (blows chain in rhythm).
    /// </summary>
    public sealed class ActionBuffer
    {
        double at;

        public ActionBuffer(double window = 0.35) => Window = window;

        public double Window { get; set; }
        public FreeflowAction Pending { get; private set; }

        public void Press(FreeflowAction action, double now)
        {
            if (action == FreeflowAction.None) return;
            Pending = action;
            at = now;
        }

        public void Clear() => Pending = FreeflowAction.None;

        public void Expire(double now)
        {
            if (Pending != FreeflowAction.None && now - at > Window) Pending = FreeflowAction.None;
        }

        public bool TryTake(Func<FreeflowAction, bool> canAct, out FreeflowAction action)
        {
            action = Pending;
            if (action == FreeflowAction.None || !canAct(action)) return false;
            Pending = FreeflowAction.None;
            return true;
        }
    }

    /// <summary>
    /// Plans a blow so its impact frame meets the arrival at the enemy: when the glide is longer than the windup
    /// a short run is seen first; when it is shorter part of the windup is skipped.
    /// </summary>
    public static class StrikePlanner
    {
        public static StrikePlan Plan(in StrikeWindow move, double travel, double boost, double speedMultiplier, bool fullWindup, FreeflowSettings s)
        {
            boost = boost > 0 ? boost : 1;
            speedMultiplier = speedMultiplier > 0 ? speedMultiplier : 1;
            double speed = Math.Max(0.01, move.Speed * boost * speedMultiplier);
            travel /= boost;
            double windup = Math.Max(0, move.Impact - move.Start) / speed;
            double recovery = Math.Max(0, move.End - move.LastImpact) / speed;
            double second = move.HasSecondImpact ? (move.Impact2 - move.Impact) / speed : 0;
            double lead = fullWindup ? Math.Max(travel, windup) : Math.Max(travel, s.MinLead);
            double delay = Math.Max(0, lead - windup);
            double clipStart = delay > 0 ? move.Start : move.Impact - lead * speed;
            double actionable = lead + second + s.ChainDelay / speedMultiplier;
            double ends = lead + second + recovery;
            return new StrikePlan(speed, travel, lead, delay, Math.Max(0, clipStart), second, recovery, actionable, ends);
        }

        /// <summary>Seconds of the glide to an enemy <paramref name="distance"/> meters away.</summary>
        public static double TravelTime(double distance, FreeflowSettings s) => TravelGap(distance - s.StopDistance, s);

        /// <summary>Seconds of a glide over a gap: none under a quarter meter, then from Min Travel to Max Travel.</summary>
        public static double TravelGap(double gap, FreeflowSettings s)
        {
            if (gap < 0.25) return 0;
            double span = s.MaxStrikeRange - s.StopDistance - 0.25;
            double t = span > 1e-4 ? FreeflowRules.Clamp01((gap - 0.25) / span) : 1;
            return FreeflowRules.Lerp(s.MinTravel, s.MaxTravel, t);
        }

        /// <summary>A counter: ducks under the blow (gliding to the attacker), then the answering hook lands.</summary>
        public static void Counter(in StrikeWindow duck, in StrikeWindow hook, double travel, out double duckSeconds, out double glideSeconds,
            out double hookLead, out double hookClipStart)
        {
            duckSeconds = Math.Max(travel, duck.Recovery + duck.Windup);
            glideSeconds = Math.Max(travel, 0.12);
            hookLead = Math.Min(hook.Windup, 0.16);
            hookClipStart = Math.Max(0, hook.Impact - hookLead * hook.Speed);
        }
    }

    /// <summary>Something a fighter can aim at.</summary>
    public interface IFreeflowTarget
    {
        Vec3 Position { get; }

        /// <summary>The chest of a lying enemy.</summary>
        Vec3 GroundPoint { get; }

        bool CanBeTargeted { get; }
        bool CanBeGroundHit { get; }
    }

    /// <summary>Picks the enemy a blow goes to: the one in the held direction, or the one in front.</summary>
    public static class FreeflowTargeting
    {
        public const double InputDeadZone = 0.2;

        /// <summary>
        /// The enemy a blow goes to. With a direction held: the one most in that direction (near ones a little
        /// first). Without: the current target while in reach, else the one in front and near. Lying enemies count
        /// only within <paramref name="downedRange"/>, after the standing ones.
        /// </summary>
        public static T? Pick<T>(Vec3 from, Vec3 forward, Vec3 input, IReadOnlyList<T> enemies, double range, T? current, double downedRange = 0)
            where T : class, IFreeflowTarget
        {
            bool hasInput = input.Flat.Length > InputDeadZone;
            var fwd = FlatDirection(forward, Vec3.Forward);
            if (!hasInput && current != null && current.CanBeTargeted && Vec3.FlatDistance(from, current.Position) <= range) return current;
            T? best = null;
            double bestScore = double.MinValue;
            var aim = hasInput ? input.Flat.Normalized : fwd;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                bool downed = downedRange > 0 && e.CanBeGroundHit;
                if (!downed && !e.CanBeTargeted) continue;
                var d = ((downed ? e.GroundPoint : e.Position) - from).Flat;
                double dist = d.Length;
                if (dist > (downed ? downedRange : range)) continue;
                var n = dist > 0.01 ? d * (1 / dist) : fwd;
                double score;
                if (hasInput)
                {
                    double dot = Vec3.Dot(aim, n);
                    if (dot < 0.35 && dist > 1.6) continue;
                    score = dot * 2 - dist / range;
                }
                else score = Vec3.Dot(fwd, n) * 0.6 - dist / range * 1.5;
                if (downed) score -= 0.25;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        /// <summary>The lying enemy nearest (and most in the held direction) within reach of a ground takedown.</summary>
        public static T? PickDowned<T>(Vec3 from, Vec3 input, IReadOnlyList<T> enemies, double range) where T : class, IFreeflowTarget
        {
            T? best = null;
            double bestScore = double.MinValue;
            bool hasInput = input.Flat.Length > InputDeadZone;
            var aim = hasInput ? input.Flat.Normalized : Vec3.Zero;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || !e.CanBeGroundHit) continue;
                var d = (e.GroundPoint - from).Flat;
                double dist = d.Length;
                if (dist > range) continue;
                double score = -dist / range + (hasInput && dist > 0.01 ? Vec3.Dot(aim, d * (1 / dist)) * 0.5 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        /// <summary>The standing enemy right in the way of an evade (it is vaulted over), or null.</summary>
        public static T? PickVault<T>(Vec3 start, Vec3 direction, IReadOnlyList<T> enemies, double evadeDistance) where T : class, IFreeflowTarget
        {
            var dir = FlatDirection(direction, Vec3.Forward);
            T? over = null;
            double bestAlong = double.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || !e.CanBeTargeted) continue;
                var d = (e.Position - start).Flat;
                double along = Vec3.Dot(d, dir);
                if (along < 0.3 || along > evadeDistance + 0.6) continue;
                if ((d - dir * along).Length > 0.9) continue;
                if (along < bestAlong)
                {
                    bestAlong = along;
                    over = e;
                }
            }
            return over;
        }

        /// <summary>Where the fighter stops to hit an enemy: on the line between them, at the stop distance.</summary>
        public static Vec3 StopPoint(Vec3 fighter, Vec3 enemy, Vec3 enemyForward, double stopDistance)
        {
            var d = (fighter - enemy).Flat;
            if (d.Length < 0.01) d = enemyForward.Flat;
            return enemy + FlatDirection(d, Vec3.Forward) * stopDistance;
        }

        /// <summary>The side of a lying enemy the fighter is on (1: its right).</summary>
        public static double GroundSide(Vec3 fighter, Vec3 groundPoint, Vec3 enemyRight) =>
            Vec3.Dot((fighter - groundPoint).Flat, enemyRight.Flat) >= 0 ? 1 : -1;

        /// <summary>Where the fighter stands to hit a lying enemy: beside its chest.</summary>
        public static Vec3 GroundStop(Vec3 groundPoint, Vec3 enemyRight, double side, double distance, double height)
        {
            var g = groundPoint + FlatDirection(enemyRight, new Vec3(1, 0, 0)) * (side * distance);
            return new Vec3(g.X, height, g.Z);
        }

        internal static Vec3 FlatDirection(Vec3 v, Vec3 fallback)
        {
            var f = v.Flat;
            return f.Length > 1e-4 ? f.Normalized : fallback;
        }
    }

    /// <summary>
    /// The combo: every blow that lands adds one and charges the takedown; a miss or a pause breaks it. From the
    /// Freeflow Combo on, blows are faster; every Heavy Every-th blow is a finisher.
    /// </summary>
    public sealed class ComboMeter
    {
        readonly FreeflowSettings settings;
        double lastHit = double.NegativeInfinity;
        int charge;

        public ComboMeter(FreeflowSettings settings) => this.settings = settings;

        public int Combo { get; private set; }
        public int Best { get; private set; }
        public int Charge => Math.Min(charge, settings.TakedownCombo);
        public bool TakedownReady => settings.TakedownCombo > 0 && charge >= settings.TakedownCombo;
        public bool Freeflow => settings.FreeflowCombo > 0 && Combo >= settings.FreeflowCombo;
        public double Boost => Freeflow ? Math.Max(1, settings.FreeflowBoost) : 1;
        public bool HeavyNext => settings.HeavyEvery > 0 && (Combo + 1) % settings.HeavyEvery == 0;

        /// <summary>0..1 of the combo window left.</summary>
        public double TimeLeft(double now) => Combo == 0 ? 0 : FreeflowRules.Clamp01(1 - (now - lastHit) / Math.Max(0.01, settings.ComboWindow));

        public void Tick(double now)
        {
            if (Combo > 0 && now - lastHit > settings.ComboWindow) Break(false);
        }

        public ComboEvents Register(HitKind kind, double now)
        {
            bool wasReady = TakedownReady, wasFreeflow = Freeflow;
            Combo++;
            if (Combo > Best) Best = Combo;
            lastHit = now;
            if (kind != HitKind.Takedown) charge++;
            var events = ComboEvents.None;
            if (!wasFreeflow && Freeflow) events |= ComboEvents.FreeflowStarted;
            if (!wasReady && TakedownReady) events |= ComboEvents.TakedownReady;
            if (Combo % 10 == 0) events |= ComboEvents.Milestone;
            return events;
        }

        /// <summary>Ends the combo. A soft break (a miss) keeps a ready takedown; a hard one (taking a hit) loses it.</summary>
        public void Break(bool hard)
        {
            Combo = 0;
            if (hard || !TakedownReady) charge = 0;
        }

        public void SpendTakedown() => charge = 0;
    }

    /// <summary>Hands out the turns to attack, so the enemies do not all strike at once (now and then two together).</summary>
    public sealed class AttackTurns
    {
        double next;

        public double MinDelay { get; set; } = 0.55;
        public double MaxDelay { get; set; } = 1.45;
        public double DoubleChance { get; set; } = 0.4;
        public double FirstDelay { get; set; } = 1.2;
        public int MaxAttackers { get; set; } = 2;
        public double NextAt => next;

        public void Reset(double now) => next = now + FirstDelay;

        public void Hold(double now, double seconds)
        {
            if (next < now + seconds) next = now + seconds;
        }

        /// <summary>How many enemies start an attack now (0, 1 or 2).</summary>
        public int Decide(double now, int telegraphing, int candidates, int standing, Func<double> random)
        {
            if (now < next) return 0;
            if (telegraphing > 0)
            {
                next = now + 0.2;
                return 0;
            }
            if (candidates <= 0)
            {
                next = now + 0.3;
                return 0;
            }
            int count = 1;
            if (candidates > 1 && standing > 2 && random() < DoubleChance) count = 2;
            next = now + MinDelay + (MaxDelay - MinDelay) * random();
            return Math.Min(count, Math.Max(1, MaxAttackers));
        }
    }

    /// <summary>How enemies circle the fighter: they keep between the ring's radii, strafe and keep apart.</summary>
    public static class RingSteering
    {
        public static Vec3 Circle(Vec3 toFighter, double distance, double ringMin, double ringMax, double strafe, Vec3 separation)
        {
            double radial = distance < ringMin ? -1 : distance > ringMax ? 1 : 0;
            var tangent = new Vec3(toFighter.Z, 0, -toFighter.X) * strafe;
            var move = toFighter * radial + tangent * 0.8 + separation * 1.4;
            return move.Length > 1 ? move.Normalized : move;
        }

        public static double PickStrafe(double random) => random < 0.4 ? -1 : random < 0.8 ? 1 : 0;
    }

    /// <summary>What one blow did to a daze meter.</summary>
    public readonly struct DazeHit
    {
        public DazeHit(StaggerLevel level, double gained, bool broke)
        {
            Level = level;
            Gained = gained;
            Broke = broke;
        }

        public StaggerLevel Level { get; }
        public double Gained { get; }
        public bool Broke { get; }
    }

    /// <summary>
    /// The daze of an enemy, apart from its health: blows fill it, it empties by itself after a while, and when it
    /// fills the enemy is dazed for some seconds. A daze soon after another lasts less and the meter fills slower
    /// just after one, so nobody is kept down for good. Each blow also staggers by its force.
    /// </summary>
    public sealed class DazeMeter
    {
        readonly FreeflowEnemySettings s;
        double lastGain = double.NegativeInfinity, dazedUntil, recoveringUntil, lastDazeEnd = double.NegativeInfinity;
        int repeats;
        bool recovering;

        public DazeMeter(FreeflowEnemySettings settings) => s = settings;

        public double Value { get; private set; }
        public double Normalized => s.DazeThreshold > 0 ? FreeflowRules.Clamp01(Value / s.DazeThreshold) : 0;
        public bool IsDazed { get; private set; }

        public double DazedLeft(double now) => IsDazed ? Math.Max(0, dazedUntil - now) : 0;

        public DazeHit Apply(double daze, double force, double now)
        {
            if (IsDazed) return new DazeHit(force >= s.HeavyStagger ? StaggerLevel.Heavy : StaggerLevel.None, 0, false);
            double gain = Math.Max(0, daze) * (1 - FreeflowRules.Clamp01(s.DazeResistance));
            if (recovering) gain *= FreeflowRules.Clamp01(s.RecoveryGain);
            if (gain > 0)
            {
                Value += gain;
                lastGain = now;
            }
            if (s.DazeThreshold > 0 && Value >= s.DazeThreshold)
            {
                Break(now);
                return new DazeHit(StaggerLevel.Daze, gain, true);
            }
            var level = force >= s.HeavyStagger ? StaggerLevel.Heavy : force >= s.LightStagger ? StaggerLevel.Light : StaggerLevel.None;
            return new DazeHit(level, gain, false);
        }

        /// <summary>Dazes it now, whatever the meter. Returns the daze's seconds.</summary>
        public double Break(double now)
        {
            repeats = now - lastDazeEnd < s.RecoverySeconds * 2 ? repeats + 1 : 0;
            double seconds = s.DazeSeconds * Math.Pow(FreeflowRules.Clamp01(s.RepeatFactor), repeats);
            IsDazed = true;
            recovering = false;
            dazedUntil = now + seconds;
            Value = s.DazeThreshold;
            return seconds;
        }

        /// <summary>Ends the daze early (knocked down, or dead).</summary>
        public void EndDaze(double now)
        {
            if (!IsDazed) return;
            dazedUntil = now;
            Tick(now, 0);
        }

        public void Tick(double now, double dt)
        {
            if (IsDazed)
            {
                if (now < dazedUntil) return;
                IsDazed = false;
                recovering = true;
                Value = 0;
                lastDazeEnd = now;
                recoveringUntil = now + s.RecoverySeconds;
                return;
            }
            if (recovering && now >= recoveringUntil) recovering = false;
            if (Value > 0 && now - lastGain >= s.DazeDecayDelay) Value = Math.Max(0, Value - s.DazeDecayRate * Math.Max(0, dt));
        }
    }
}

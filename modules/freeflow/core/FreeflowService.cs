using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Modules.Stats;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Freeflow
{
    /// <summary>The state of a freeflow fighter.</summary>
    public sealed class FreeflowFighter
    {
        internal FreeflowFighter(object obj, FreeflowSettings settings)
        {
            Object = obj;
            Settings = settings;
            Meter = new ComboMeter(settings);
            buffer = new ActionBuffer(settings.BufferTime);
        }

        public object Object { get; }
        public FreeflowSettings Settings { get; }
        public FighterPhase Phase { get; internal set; }

        /// <summary>The enemy of its last blow.</summary>
        public FreeflowEnemy? Target { get; internal set; }

        /// <summary>The fight it is in (null: none).</summary>
        public FreeflowFight? Fight { get; internal set; }

        public ComboMeter Meter { get; }
        public int Combo => Meter.Combo;
        public int BestCombo => Meter.Best;
        public bool TakedownReady => Meter.TakedownReady;

        /// <summary>From the Freeflow Combo on: faster blows.</summary>
        public bool InFreeflow => Meter.Freeflow;

        /// <summary>Gliding to an enemy (or evading) right now.</summary>
        public bool Gliding => gliding;

        /// <summary>A glide, a counter, an evade and a takedown cannot be hit.</summary>
        public bool Invulnerable => FreeflowRules.Invulnerable(Phase, gliding);

        /// <summary>The lying enemy a takedown would finish now.</summary>
        public FreeflowEnemy? GroundCandidate { get; internal set; }

        /// <summary>A perfect dodge just happened: a strike now is the dodge counter.</summary>
        public bool DodgeCounterReady(double now) => dodgeAttacker != null && now < dodgeCounterUntil;

        public int Strikes { get; internal set; }
        public int Counters { get; internal set; }
        public int Evades { get; internal set; }
        public int PerfectDodges { get; internal set; }
        public int Stuns { get; internal set; }
        public int Takedowns { get; internal set; }
        public int HitsTaken { get; internal set; }
        public int Whiffs { get; internal set; }

        internal readonly ActionBuffer buffer;
        internal FreeflowAction pending;
        internal double actionableAt, stateEndsAt;
        internal bool gliding, faceGround, controlled;
        internal FreeflowEnemy? faceEnemy;
        internal int closeIndex, farIndex, finisherIndex, groundIndex;
        internal FreeflowService.Routine? routine;
        internal double perfectReadyAt, dodgeCounterUntil;
        internal FreeflowEnemy? dodgeAttacker;
    }

    /// <summary>The state of an enemy of a freeflow fight.</summary>
    public sealed class FreeflowEnemy : IFreeflowTarget
    {
        readonly IFreeflowWorld world;

        internal FreeflowEnemy(object obj, FreeflowEnemySettings settings, IFreeflowWorld world, FreeflowFight fight)
        {
            Object = obj;
            Settings = settings;
            this.world = world;
            Fight = fight;
            Daze = new DazeMeter(settings);
            health = settings.Health;
        }

        public object Object { get; }
        public FreeflowEnemySettings Settings { get; }
        public FreeflowFight Fight { get; }
        public EnemyPhase Phase { get; internal set; }
        public DazeMeter Daze { get; }

        /// <summary>The attack it throws (or threw last).</summary>
        public FreeflowMove? Attack { get; internal set; }

        /// <summary>Its attack warning is on: it runs in or swings.</summary>
        public bool IsTelegraphing { get; internal set; }

        public bool IsAlive => Phase != EnemyPhase.Dead;
        public bool IsDazed => Daze.IsDazed && Phase == EnemyPhase.Stunned;

        public Vec3 Position => world.TryGetPose(Object, out var p, out _) ? p : Vec3.Zero;
        public Vec3 Forward => world.TryGetPose(Object, out _, out var f) ? f : Vec3.Forward;

        /// <summary>Its chest when it lies on its back (behind the root).</summary>
        public Vec3 GroundPoint => Position - Forward.Flat.Normalized * 0.35 + Vec3.Up * 0.25;

        /// <summary>Its own health, used when it has no Strand Stats.</summary>
        public double OwnHealth => health;

        /// <summary>Enemy-clock seconds until its swing lands (negative: no swing on the way).</summary>
        public double TimeToImpact => Phase == EnemyPhase.Attacking && !impactDone ? attackStart + attackImpact - Fight.EnemyNow : -1;

        public bool CanBeTargeted => IsAlive && Phase != EnemyPhase.KnockedDown && Phase != EnemyPhase.GettingUp && world.IsPresent(Object);
        public bool CanBeGroundHit => Phase == EnemyPhase.KnockedDown && world.IsPresent(Object);

        internal double health;
        internal double timer, frozenUntil, turnLockUntil, stunReturnAt, attackStart, attackImpact, attackLength, strafe = 1, strafeSwap;
        internal bool impactDone, ghost;
        internal double animSpeed = 1, shownScale = 1;
        internal double moveX, moveY;
        internal Vec3 pushDelta;
        internal double pushSeconds, pushElapsed, pushDone;
        internal bool telegraphShown, counterableShown;
    }

    /// <summary>A freeflow fight: its fighter, its enemies, whose turn it is to attack and the enemies' own clock.</summary>
    public sealed class FreeflowFight
    {
        internal FreeflowFight(object obj, FreeflowFightSettings settings)
        {
            Object = obj;
            Settings = settings;
            Turns = new AttackTurns
            {
                MinDelay = settings.MinDelay,
                MaxDelay = settings.MaxDelay,
                DoubleChance = settings.DoubleChance,
                FirstDelay = settings.FirstDelay,
                MaxAttackers = settings.MaxAttackers,
            };
        }

        public object Object { get; }
        public FreeflowFightSettings Settings { get; }
        public FightPhase Phase { get; internal set; }
        public FreeflowFighter? Fighter { get; internal set; }
        public List<FreeflowEnemy> Enemies { get; } = new List<FreeflowEnemy>();
        public AttackTurns Turns { get; }

        /// <summary>The enemies' clock: it runs slower while they are slowed (the fighter's does not).</summary>
        public double EnemyNow { get; internal set; }

        /// <summary>The enemies' pace now (1: normal).</summary>
        public double EnemyScale { get; internal set; } = 1;

        public int AliveCount
        {
            get
            {
                int n = 0;
                foreach (var e in Enemies)
                    if (e.IsAlive) n++;
                return n;
            }
        }

        public bool IsLastEnemy(FreeflowEnemy e) => e.IsAlive && AliveCount == 1;

        internal readonly List<FreeflowEnemy> attackers = new List<FreeflowEnemy>();
        internal double slowScale = 1, slowUntil, slowEase;
    }

    /// <summary>
    /// The freeflow fights of one Host: a strike glides to the enemy picked by direction and lands on the impact
    /// frame, counters duck under telegraphed blows, evades vault over enemies, stuns sweep a fan, lying enemies
    /// are hit and finished, the combo meter charges a takedown, enemies circle the fighter and take turns to
    /// attack, blows daze them, and a perfect dodge slows them down. Get it with <see cref="Of"/>. It also runs the
    /// Freeflow actions of Character Action Sets (handler "freeflow").
    /// </summary>
    public sealed class FreeflowService : ICharacterActionHandler
    {
        /// <summary>The name Freeflow's Character actions use as their handler.</summary>
        public const string Handler = "freeflow";

        /// <summary>The Freeflow commands Character actions can name.</summary>
        public static class Commands
        {
            public const string Strike = "strike";
            public const string Counter = "counter";
            public const string Evade = "evade";
            public const string Stun = "stun";
            public const string Takedown = "takedown";
        }

        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, FreeflowFighter> fighters = new Dictionary<object, FreeflowFighter>();
        readonly List<FreeflowFighter> fighterOrder = new List<FreeflowFighter>();
        readonly Dictionary<object, FreeflowFight> fights = new Dictionary<object, FreeflowFight>();
        readonly List<FreeflowFight> fightOrder = new List<FreeflowFight>();
        readonly Dictionary<object, FreeflowEnemy> enemies = new Dictionary<object, FreeflowEnemy>();
        readonly List<object> scratch = new List<object>();
        readonly List<FreeflowEnemy> candidates = new List<FreeflowEnemy>();
        static readonly List<FreeflowEnemy> NoEnemies = new List<FreeflowEnemy>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();

        FreeflowService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            characters.AddHandler(Handler, this);
            host.Ticked += OnTicked;
        }

        public static FreeflowService Of(Host host) => host.Service(h => new FreeflowService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleFreeflowWorld"/>.</summary>
        public IFreeflowWorld World { get; set; } = new SimpleFreeflowWorld();

        /// <summary>The random numbers enemies use to pick attacks, strafes and turns (set a seeded one in tests).</summary>
        public Random Random { get; set; } = new Random();

        public IReadOnlyList<FreeflowFighter> Fighters => fighterOrder;
        public IReadOnlyList<FreeflowFight> Fights => fightOrder;

        /// <summary>A fight started (engines switch to the fight camera).</summary>
        public event Action<FreeflowFight>? FightStarted;

        /// <summary>A fight ended: won (every enemy down for good) or lost (the fighter fell).</summary>
        public event Action<FreeflowFight, bool>? FightEnded;

        /// <summary>A blow landed: attacker, target, point, kind and the attacker's combo after it (engines shake the camera).</summary>
        public event Action<object, object, Vec3, HitKind, int>? BlowLanded;

        void ShowHit(object attacker, object target, Vec3 point, HitKind kind, int combo)
        {
            World.ShowHit(attacker, target, point, kind, combo);
            BlowLanded?.Invoke(attacker, target, point, kind, combo);
        }

        /// <summary>The state of a fighter. Fails with a clear error when the object is not one.</summary>
        public FreeflowFighter Fighter(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (fighters.TryGetValue(obj, out var f)) return f;
            if (!World.IsFighter(obj)) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} is not a freeflow fighter. Add a Strand Freeflow Fighter to it.");
            f = new FreeflowFighter(obj, World.SettingsOf(obj).Clone());
            fighters.Add(obj, f);
            fighterOrder.Add(f);
            return f;
        }

        public bool TryGetFighter(object obj, out FreeflowFighter fighter) => fighters.TryGetValue(obj, out fighter!);

        /// <summary>The state of a fight. Fails with a clear error when the object is not one.</summary>
        public FreeflowFight Fight(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (fights.TryGetValue(obj, out var fight)) return fight;
            if (!World.IsFight(obj)) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} is not a freeflow fight. Add a Strand Freeflow Director to it.");
            fight = new FreeflowFight(obj, World.FightSettingsOf(obj).Clone());
            fights.Add(obj, fight);
            fightOrder.Add(fight);
            Refresh(fight);
            return fight;
        }

        /// <summary>The state of an enemy (null when it is not one, or belongs to no fight yet).</summary>
        public FreeflowEnemy? Enemy(object obj)
        {
            if (obj == null) return null;
            if (!enemies.TryGetValue(obj, out var e) && World.IsEnemy(obj)) RefreshAll();
            return enemies.TryGetValue(obj, out e) ? e : null;
        }

        /// <summary>The object an Event belongs to (its Self).</summary>
        public object? OwnerOf(EventInstance ev)
        {
            if (!ownerOf.TryGetValue(ev, out var box))
            {
                box = new[] { host.ResolveObject(ev, RunArgs.Empty, null) };
                ownerOf.Add(ev, box);
            }
            return box[0];
        }

        // ---- commands

        /// <summary>Presses a freeflow button for a fighter: it is done now or as soon as the fighter can (buffered).</summary>
        public void Press(object fighter, FreeflowAction action)
        {
            if (action == FreeflowAction.None) return;
            Fighter(fighter).pending = action;
        }

        /// <summary>Starts a fight now, whatever the distance.</summary>
        public bool Begin(object fightObj)
        {
            var fight = Fight(fightObj);
            if (fight.Phase != FightPhase.Waiting) return false;
            Refresh(fight);
            if (fight.Fighter == null || fight.AliveCount == 0) return false;
            Start(fight);
            return true;
        }

        /// <summary>Slows a fight's enemies (their animations, movement and timers) for some real seconds; the slowest request wins.</summary>
        public void SlowEnemies(object fightObj, double scale, double seconds, double easeOut = 0.15) => Slow(Fight(fightObj), scale, seconds, easeOut);

        /// <summary>Gives an enemy its turn to attack now (it runs in, with its warning on). False when it cannot.</summary>
        public bool ForceAttack(object enemyObj)
        {
            var e = Enemy(enemyObj);
            if (e == null || e.Phase != EnemyPhase.Circling || e.Fight.Phase != FightPhase.Fighting) return false;
            BeginAttack(e);
            e.Fight.attackers.Add(e);
            return true;
        }

        void Slow(FreeflowFight fight, double scale, double seconds, double easeOut)
        {
            double now = host.Time;
            scale = Math.Max(0.02, Math.Min(1, scale));
            if (now < fight.slowUntil && fight.slowScale < scale) return;
            fight.slowScale = scale;
            fight.slowUntil = now + Math.Max(0, seconds);
            fight.slowEase = Math.Max(0, easeOut);
        }

        // ---- every tick

        void OnTicked(double dt)
        {
            if (dt <= 0) return;
            dt = Math.Min(dt, 0.1);
            RefreshAll();

            foreach (var fight in fightOrder)
            {
                if (!World.IsPresent(fight.Object)) continue;
                AdvanceClock(fight, dt);
                if (fight.Phase == FightPhase.Waiting && ShouldStart(fight)) Start(fight);
            }

            foreach (var f in fighterOrder)
                if (World.IsPresent(f.Object)) TickFighter(f, dt);

            foreach (var fight in fightOrder)
            {
                if (!World.IsPresent(fight.Object)) continue;
                double edt = dt * fight.EnemyScale;
                foreach (var e in fight.Enemies)
                    if (World.IsPresent(e.Object)) TickEnemy(e, fight, edt);
                Direct(fight);
            }
        }

        void RefreshAll()
        {
            scratch.Clear();
            World.Fights(scratch);
            foreach (var obj in scratch)
                if (!fights.ContainsKey(obj) && World.IsFight(obj))
                {
                    var fight = new FreeflowFight(obj, World.FightSettingsOf(obj).Clone());
                    fights.Add(obj, fight);
                    fightOrder.Add(fight);
                }
            foreach (var fight in fightOrder) Refresh(fight);
        }

        void Refresh(FreeflowFight fight)
        {
            scratch.Clear();
            World.EnemiesOf(fight.Object, scratch);
            foreach (var obj in scratch)
            {
                if (obj == null || enemies.ContainsKey(obj) || !World.IsEnemy(obj)) continue;
                var e = new FreeflowEnemy(obj, World.EnemySettingsOf(obj).Clone(), World, fight) { strafe = Random.NextDouble() < 0.5 ? -1 : 1 };
                e.strafeSwap = fight.EnemyNow + 0.5 + Random.NextDouble() * 1.5;
                enemies.Add(obj, e);
                fight.Enemies.Add(e);
            }
            var fighterObj = World.FighterOf(fight.Object);
            if (fighterObj != null && World.IsFighter(fighterObj)) fight.Fighter = Fighter(fighterObj);
        }

        void AdvanceClock(FreeflowFight fight, double dt)
        {
            double now = host.Time, scale = 1;
            if (now < fight.slowUntil) scale = fight.slowScale;
            else if (fight.slowEase > 0 && now < fight.slowUntil + fight.slowEase)
                scale = FreeflowRules.Lerp(fight.slowScale, 1, (now - fight.slowUntil) / fight.slowEase);
            fight.EnemyScale = scale;
            fight.EnemyNow += dt * scale;
        }

        bool ShouldStart(FreeflowFight fight)
        {
            var f = fight.Fighter;
            if (f == null || f.Phase == FighterPhase.Dead || fight.AliveCount == 0) return false;
            if (fight.Settings.StartRadius <= 0) return true;
            if (!World.TryGetPose(f.Object, out var at, out _)) return false;
            foreach (var e in fight.Enemies)
                if (e.IsAlive && World.IsPresent(e.Object) && Vec3.FlatDistance(at, e.Position) <= fight.Settings.StartRadius) return true;
            return false;
        }

        void Start(FreeflowFight fight)
        {
            fight.Phase = FightPhase.Fighting;
            fight.Turns.Reset(fight.EnemyNow);
            FightStarted?.Invoke(fight);
            FireOwn(fight.Object, FreeflowIds.OnFightStart, _ => true, fight.Fighter?.Object, Args());
        }

        void End(FreeflowFight fight, bool won)
        {
            if (fight.Phase != FightPhase.Fighting) return;
            fight.Phase = won ? FightPhase.Won : FightPhase.Lost;
            foreach (var e in fight.Enemies) SetTelegraph(e, false);
            fight.attackers.Clear();
            fight.slowUntil = 0;
            FightEnded?.Invoke(fight, won);
            FireOwn(fight.Object, FreeflowIds.OnFightEnd, _ => true, fight.Fighter?.Object, Args(("won", Value.FromBool(won))));
        }

        // ---- the fighter

        FreeflowFight? ActiveFight(FreeflowFighter f)
        {
            FreeflowFight? waiting = null;
            foreach (var fight in fightOrder)
            {
                if (fight.Fighter != f || !World.IsPresent(fight.Object)) continue;
                if (fight.Phase == FightPhase.Fighting) return fight;
                if (fight.Phase == FightPhase.Waiting && waiting == null) waiting = fight;
            }
            return waiting;
        }

        static bool InFight(FreeflowFighter f) => f.Fight != null && f.Fight.Phase == FightPhase.Fighting;

        IReadOnlyList<FreeflowEnemy> EnemiesOf(FreeflowFighter f) => f.Fight != null ? f.Fight.Enemies : NoEnemies;

        Vec3 Held(FreeflowFighter f) => characters.TryGetCharacter(f.Object, out _) ? characters.PlayerInput(f.Object).Move : Vec3.Zero;

        void TickFighter(FreeflowFighter f, double dt)
        {
            if (f.Phase == FighterPhase.Dead) return;
            double now = host.Time;
            f.Fight = ActiveFight(f);
            f.Meter.Tick(now);
            if (!World.TryGetPose(f.Object, out var at, out var forward)) return;

            bool busyTakedown = f.Phase == FighterPhase.Takedown;
            f.GroundCandidate = busyTakedown ? null : FreeflowTargeting.PickDowned(at, Held(f), EnemiesOf(f), f.Settings.GroundRange);

            var pressed = World.TryReadInput(f.Object, out var input) ? input.Action : FreeflowAction.None;
            if (pressed == FreeflowAction.None) pressed = f.pending;
            f.pending = FreeflowAction.None;
            if (busyTakedown)
            {
                // During a takedown every press is ignored (nothing is queued for when it ends).
                pressed = FreeflowAction.None;
                f.buffer.Clear();
            }
            f.buffer.Window = f.Settings.BufferTime;
            f.buffer.Press(pressed, now);
            f.buffer.Expire(now);

            if (f.routine != null && !f.routine.Tick(this, f, now, dt)) f.routine = null;
            if (f.Phase != FighterPhase.Free && f.routine == null && now >= f.stateEndsAt) SetFree(f);

            if (f.buffer.TryTake(a => CanAct(f, a, now), out var action)) Execute(f, action, now);

            if (f.faceEnemy != null && f.Phase != FighterPhase.Free && f.Phase != FighterPhase.Evading && World.TryGetPose(f.Object, out at, out forward))
            {
                var d = ((f.faceGround ? f.faceEnemy.GroundPoint : f.faceEnemy.Position) - at).Flat;
                if (d.Length > 0.1) World.Face(f.Object, Turn(forward, d, 24, dt));
            }
        }

        /// <summary>Turns a facing toward a direction, exponentially (rate per second).</summary>
        static Vec3 Turn(Vec3 forward, Vec3 to, double rate, double dt)
        {
            double angle = Vec3.Angle(forward.Flat, to.Flat);
            return Vec3.RotateTowards(forward.Flat, to.Flat, angle * (1 - Math.Exp(-rate * dt)));
        }

        bool CanAct(FreeflowFighter f, FreeflowAction action, double now)
        {
            if (FreeflowRules.CanAct(f.Phase, action, now, f.actionableAt, f.gliding, InFight(f))) return true;
            // An evade may cut into a strike while an enemy blow is inside the perfect dodge window.
            return action == FreeflowAction.Evade && !f.gliding && f.Phase == FighterPhase.Striking && InFight(f) && PerfectAttacker(f, now) != null;
        }

        void Execute(FreeflowFighter f, FreeflowAction action, double now)
        {
            f.faceGround = false;
            if (action == FreeflowAction.Evade && InFight(f) && PerfectAttacker(f, now) is FreeflowEnemy attacker)
            {
                PerfectDodge(f, attacker, now);
                return;
            }
            if (action == FreeflowAction.Strike && f.DodgeCounterReady(now) && f.dodgeAttacker!.IsAlive && f.dodgeAttacker.CanBeTargeted)
            {
                var target = f.dodgeAttacker;
                f.dodgeCounterUntil = 0;
                FireOwn(f.Object, FreeflowIds.OnCounter, _ => true, target.Object, Args(("dodge", Value.FromBool(true))));
                f.Target = target;
                var travel = Travel(f, Vec3.FlatDistance(Pos(f), target.Position));
                Run(f, new AttackRoutine(target, f.Settings.DodgeCounter, HitKind.Heavy, f.Settings.DodgeCounterBlows, travel, FighterPhase.Striking, null)
                {
                    Daze = f.Settings.DodgeCounterDaze,
                    Force = f.Settings.DodgeCounterForce,
                }, now);
                return;
            }
            switch (action)
            {
                case FreeflowAction.Strike: DoStrike(f, now); break;
                case FreeflowAction.Counter: DoCounter(f, now); break;
                case FreeflowAction.Evade: PlayEvade(f, EvadeDirection(f), false, now); break;
                case FreeflowAction.Stun: DoStun(f, now); break;
                case FreeflowAction.Takedown: DoTakedown(f, now); break;
            }
        }

        Vec3 Pos(FreeflowFighter f) => World.TryGetPose(f.Object, out var p, out _) ? p : Vec3.Zero;
        Vec3 Fwd(FreeflowFighter f) => World.TryGetPose(f.Object, out _, out var d) ? d : Vec3.Forward;

        static double Travel(FreeflowFighter f, double distance) => StrikePlanner.TravelTime(distance, f.Settings);
        static double Gap(FreeflowFighter f, double gap) => StrikePlanner.TravelGap(gap, f.Settings);

        static FreeflowMove? Next(List<FreeflowMove> list, ref int index)
        {
            if (list == null || list.Count == 0) return null;
            var m = list[index % list.Count];
            index++;
            return m;
        }

        void DoStrike(FreeflowFighter f, double now)
        {
            var s = f.Settings;
            var at = Pos(f);
            var t = FreeflowTargeting.Pick(at, Fwd(f), Held(f), EnemiesOf(f), s.MaxStrikeRange, f.Target, s.GroundRange);
            if (t == null)
            {
                // A blow at the air breaks the combo.
                f.Whiffs++;
                f.Meter.Break(false);
                var air = Next(s.Close, ref f.closeIndex);
                if (air != null) Run(f, new AttackRoutine(null, air, HitKind.Strike, 0, 0, FighterPhase.Striking, null), now);
                return;
            }
            f.Target = t;
            if (t.CanBeGroundHit)
            {
                // A blow on a lying enemy, from beside its chest.
                var stop = GroundStop(f, t);
                var ground = Next(s.GroundHits, ref f.groundIndex) ?? s.GroundTakedown;
                Run(f, new AttackRoutine(t, ground, HitKind.Strike, 1, Gap(f, Vec3.FlatDistance(at, stop())), FighterPhase.Striking, stop) { Ground = true }, now);
                return;
            }
            double distance = Vec3.FlatDistance(at, t.Position);
            if (t.Phase == EnemyPhase.Stunned && distance <= s.CloseRange)
            {
                // A beatdown: short, very fast blows while the daze lasts.
                var quick = Next(s.Close, ref f.closeIndex);
                if (quick != null)
                    Run(f, new AttackRoutine(t, quick, HitKind.Strike, 1, Travel(f, distance), FighterPhase.Striking, null) { SpeedMultiplier = s.BeatdownSpeed }, now);
                return;
            }
            bool heavy = f.Meter.HeavyNext || (t.Fight.IsLastEnemy(t) && WouldDie(f, t, 1));
            var move = heavy ? Next(s.Finishers, ref f.finisherIndex) : null;
            if (move == null) heavy = false;
            move ??= distance <= s.CloseRange ? Next(s.Close, ref f.closeIndex) : Next(s.Far, ref f.farIndex) ?? Next(s.Close, ref f.closeIndex);
            if (move == null) return;
            Run(f, new AttackRoutine(t, move, heavy ? HitKind.Heavy : HitKind.Strike, 1, Travel(f, distance), FighterPhase.Striking, null), now);
        }

        void DoCounter(FreeflowFighter f, double now)
        {
            var t = NearestTelegraphing(f, f.Settings.CounterRange);
            if (t == null) return; // nothing to counter: nothing happens (no spamming)
            f.Counters++;
            Countered(t);
            f.Target = t;
            FireOwn(f.Object, FreeflowIds.OnCounter, _ => true, t.Object, Args(("dodge", Value.FromBool(false))));
            Run(f, new CounterRoutine(t, Travel(f, Vec3.FlatDistance(Pos(f), t.Position))), now);
        }

        void DoStun(FreeflowFighter f, double now)
        {
            var at = Pos(f);
            var t = FreeflowTargeting.Pick(at, Fwd(f), Held(f), EnemiesOf(f), f.Settings.StunRange, f.Target);
            if (t != null) f.Target = t;
            f.Stuns++;
            double travel = t != null ? Travel(f, Vec3.FlatDistance(at, t.Position)) : 0;
            Run(f, new AttackRoutine(t, f.Settings.Stun, HitKind.Stun, 0, travel, FighterPhase.Stunning, null), now);
        }

        void DoTakedown(FreeflowFighter f, double now)
        {
            var at = Pos(f);
            if (f.GroundCandidate is FreeflowEnemy g)
            {
                // Ground takedown: slow and exposed, but it does not spend the meter.
                f.Target = g;
                f.Takedowns++;
                KeepDown(g, 4);
                var stop = GroundStop(f, g);
                Run(f, new AttackRoutine(g, f.Settings.GroundTakedown, HitKind.Takedown, 99, Gap(f, Vec3.FlatDistance(at, stop())), FighterPhase.Takedown, stop)
                {
                    Ground = true,
                    FullWindup = true,
                }, now);
                return;
            }
            if (!f.TakedownReady) return;
            var t = FreeflowTargeting.Pick(at, Fwd(f), Held(f), EnemiesOf(f), f.Settings.MaxStrikeRange, f.Target);
            if (t == null) return;
            f.Target = t;
            f.Meter.SpendTakedown();
            f.Takedowns++;
            Run(f, new AttackRoutine(t, f.Settings.Takedown, HitKind.Takedown, 99, Math.Max(Travel(f, Vec3.FlatDistance(at, t.Position)), 0.2), FighterPhase.Takedown, null), now);
        }

        /// <summary>Where an evade pressed now goes: the held direction, else back.</summary>
        Vec3 EvadeDirection(FreeflowFighter f)
        {
            var held = Held(f);
            return held.Flat.Length > FreeflowTargeting.InputDeadZone ? held.Flat.Normalized : -Fwd(f).Flat.Normalized;
        }

        void PlayEvade(FreeflowFighter f, Vec3 direction, bool perfect, double now)
        {
            var forward = Fwd(f).Flat.Normalized;
            var right = new Vec3(forward.Z, 0, -forward.X);
            double z = Vec3.Dot(direction, forward), x = Vec3.Dot(direction, right);
            var s = f.Settings;
            string state = Math.Abs(z) >= Math.Abs(x) ? (z >= 0 ? s.EvadeForward : s.EvadeBack) : (x >= 0 ? s.EvadeRight : s.EvadeLeft);
            f.Evades++;
            var over = FreeflowTargeting.PickVault(Pos(f), direction, EnemiesOf(f), s.EvadeDistance);
            Run(f, new EvadeRoutine(direction, state, over), now);
            FireOwn(f.Object, FreeflowIds.OnEvade, _ => true, over?.Object, Args(("perfect", Value.FromBool(perfect)), ("vault", Value.FromBool(over != null))));
        }

        /// <summary>The enemy whose committed blow is inside the perfect dodge window now (the nearest in time), or null.</summary>
        FreeflowEnemy? PerfectAttacker(FreeflowFighter f, double now)
        {
            var s = f.Settings;
            if (!s.PerfectDodge || now < f.perfectReadyAt || f.Fight == null) return null;
            var at = Pos(f);
            FreeflowEnemy? best = null;
            double bestTime = double.MaxValue;
            foreach (var e in f.Fight.Enemies)
            {
                if (e.Phase != EnemyPhase.Attacking || e.impactDone || !World.IsPresent(e.Object)) continue;
                if (Vec3.FlatDistance(at, e.Position) > s.PerfectDodgeDistance) continue;
                double seconds = (e.attackStart + e.attackImpact - f.Fight.EnemyNow) / Math.Max(0.02, f.Fight.EnemyScale);
                if (seconds > s.PerfectDodgeBefore + 1e-9 || seconds < -s.PerfectDodgeAfter - 1e-9) continue;
                if (Math.Abs(seconds) < bestTime)
                {
                    bestTime = Math.Abs(seconds);
                    best = e;
                }
            }
            return best;
        }

        void PerfectDodge(FreeflowFighter f, FreeflowEnemy attacker, double now)
        {
            var s = f.Settings;
            f.PerfectDodges++;
            f.perfectReadyAt = now + s.PerfectDodgeCooldown;
            f.dodgeCounterUntil = now + s.DodgeCounterWindow;
            f.dodgeAttacker = attacker;
            PlayEvade(f, EvadeDirection(f), true, now);
            if (f.Fight != null && s.SlowSeconds > 0 && s.SlowScale < 1) Slow(f.Fight, s.SlowScale, s.SlowSeconds, 0.25);
        }

        FreeflowEnemy? NearestTelegraphing(FreeflowFighter f, double range)
        {
            FreeflowEnemy? best = null;
            double bestDistance = range;
            var at = Pos(f);
            foreach (var e in EnemiesOf(f))
            {
                if (!e.IsTelegraphing || !World.IsPresent(e.Object)) continue;
                double d = Vec3.FlatDistance(at, e.Position);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = e;
                }
            }
            return best;
        }

        /// <summary>A point beside the chest of a lying enemy (the side nearer the fighter, fixed when the move starts).</summary>
        Func<Vec3> GroundStop(FreeflowFighter f, FreeflowEnemy t)
        {
            var at = Pos(f);
            var right = new Vec3(t.Forward.Z, 0, -t.Forward.X);
            double side = FreeflowTargeting.GroundSide(at, t.GroundPoint, right);
            return () =>
            {
                var r = new Vec3(t.Forward.Z, 0, -t.Forward.X);
                return FreeflowTargeting.GroundStop(t.GroundPoint, r, side, f.Settings.GroundStopDistance, Pos(f).Y);
            };
        }

        internal Vec3 StopPoint(FreeflowFighter f, FreeflowEnemy t) =>
            FreeflowTargeting.StopPoint(Pos(f), World.BodyOf(t.Object), t.Forward, f.Settings.StopDistance);

        void Run(FreeflowFighter f, Routine routine, double now)
        {
            f.gliding = false;
            if (!f.controlled && characters.TryGetCharacter(f.Object, out _)) f.controlled = characters.TakeControl(f.Object, this);
            f.routine = routine;
            if (!routine.Begin(this, f, now)) f.routine = null;
        }

        void SetFree(FreeflowFighter f)
        {
            var previous = f.Phase;
            f.Phase = FighterPhase.Free;
            f.faceEnemy = null;
            f.faceGround = false;
            f.gliding = false;
            if (previous == FighterPhase.Dead) return;
            World.Play(f.Object, f.Settings.FreeState, 0, 1, 0.22);
            ReleaseBody(f);
        }

        void ReleaseBody(FreeflowFighter f)
        {
            if (!f.controlled) return;
            f.controlled = false;
            characters.ReleaseControl(f.Object, this, Vec3.Zero, true);
        }

        internal void PlayMove(FreeflowFighter f, FreeflowMove move, double clipTime, double speed) =>
            World.Play(f.Object, move.State, Math.Max(0, clipTime), speed, 0.05);

        internal void PlaceFighter(FreeflowFighter f, Vec3 position) => World.Place(f.Object, position);

        bool WouldDie(FreeflowFighter f, FreeflowEnemy t, double blows) => HealthOf(t) <= blows * f.Settings.BlowDamage + 1e-9;

        double HealthOf(FreeflowEnemy e)
        {
            var stats = StatsService.Of(host);
            if (stats.TryGetBlock(e.Object, out var block) && block.TryGetAttribute(block.Health, out var a)) return a.Current;
            return e.health;
        }

        /// <summary>A blow lands. Returns nothing: misses and blocks are counted on the fighter.</summary>
        internal void Land(FreeflowFighter f, FreeflowEnemy? t, FreeflowMove move, HitKind kind, double blows, bool ground, double daze = -1, double force = -1)
        {
            if (t == null || !t.IsAlive) return;
            var s = f.Settings;
            double now = host.Time;
            bool forced = kind == HitKind.Takedown;
            if (!forced && ground && !t.CanBeGroundHit) return; // it got up before the blow
            var at = Pos(f);
            var aim = ground && t.CanBeGroundHit ? t.GroundPoint : World.BodyOf(t.Object);
            if (!forced && Vec3.FlatDistance(at, aim) > (ground ? 1.6 : s.StopDistance + 1.4))
            {
                f.Whiffs++;
                f.Meter.Break(false);
                return;
            }
            bool stunned = t.Phase == EnemyPhase.Stunned;
            var point = ground && t.CanBeGroundHit ? t.GroundPoint : t.Position + Vec3.Up * 1.25;
            var events = f.Meter.Register(kind, now);
            if (kind != HitKind.Stun) f.Strikes++;
            var weight = s.Weigh(kind);
            double damage = blows >= 99 ? double.PositiveInfinity : Math.Max(0, blows) * s.BlowDamage;
            ReceiveHit(t, f, kind, damage, at, kind == HitKind.Counter, daze >= 0 ? daze : weight.Daze, force >= 0 ? force : weight.Force);

            // The stun sweeps a fan: it also reaches the ones close in front.
            if (kind == HitKind.Stun && f.Fight != null)
            {
                var forward = Fwd(f).Flat.Normalized;
                var stunWeight = s.Weigh(HitKind.Stun);
                foreach (var other in f.Fight.Enemies)
                {
                    if (other == t || !other.CanBeTargeted || other.Phase == EnemyPhase.Stunned) continue;
                    var d = (other.Position - at).Flat;
                    if (d.Length > s.StunRadius || Vec3.Dot(forward, d.Normalized) < 0.1) continue;
                    ReceiveHit(other, f, HitKind.Stun, 0, at, false, stunWeight.Daze, stunWeight.Force);
                    ShowHit(f.Object, other.Object, other.Position + Vec3.Up * 1.25, HitKind.Stun, f.Combo);
                }
            }

            ShowHit(f.Object, t.Object, point, kind, f.Combo);
            FireOwn(f.Object, FreeflowIds.OnHit, KindFilter(kind), t.Object, Args(("kind", Value.FromText(KindName(kind))), ("combo", Value.FromNumber(f.Combo)),
                ("beatdown", Value.FromBool(stunned && kind == HitKind.Strike))));
            if ((events & ComboEvents.FreeflowStarted) != 0) FireCombo(f, "freeflow");
            if ((events & ComboEvents.TakedownReady) != 0) FireCombo(f, "takedown-ready");
            if ((events & ComboEvents.Milestone) != 0) FireCombo(f, "milestone");
        }

        void FireCombo(FreeflowFighter f, string what) =>
            FireOwn(f.Object, FreeflowIds.OnCombo, TextFilter("event", what), null, Args(("event", Value.FromText(what)), ("combo", Value.FromNumber(f.Combo))));

        /// <summary>An enemy blow lands on the fighter. False when the fighter avoided it.</summary>
        bool TakeHit(FreeflowFighter f, FreeflowEnemy from)
        {
            if (f.Invulnerable || f.Phase == FighterPhase.Dead) return false;
            double now = host.Time;
            f.routine = null;
            f.gliding = false;
            f.faceGround = false;
            f.faceEnemy = null;
            f.HitsTaken++;
            f.Meter.Break(true);
            var stats = StatsService.Of(host);
            double dealt = stats.Damage(f.Object, from.Settings.Damage, from.Settings.Kind, from.Object);
            FireOwn(f.Object, FreeflowIds.OnHurt, _ => true, from.Object, Args(("kind", Value.FromText("enemy")), ("damage", Value.FromNumber(dealt))));
            var at = Pos(f);
            var away = (at - from.Position).Flat;
            away = away.Length > 1e-4 ? away.Normalized : -Fwd(f).Flat.Normalized;
            ShowHit(from.Object, f.Object, at + Vec3.Up * 1.4, HitKind.Strike, 0);
            if (stats.IsDead(f.Object))
            {
                f.Phase = FighterPhase.Dead;
                ReleaseBody(f);
                if (f.Fight != null) End(f.Fight, false);
                return true;
            }
            if (!f.controlled && characters.TryGetCharacter(f.Object, out _)) f.controlled = characters.TakeControl(f.Object, this);
            World.Face(f.Object, -away);
            f.Phase = FighterPhase.HitReact;
            f.actionableAt = now + 0.4;
            f.stateEndsAt = now + 0.55;
            World.Play(f.Object, f.Settings.HitState, 0, 1, 0.06);
            f.routine = new PushRoutine(away * 0.8, 0.25);
            return true;
        }

        // ---- the enemies

        double EnemyNow(FreeflowEnemy e) => e.Fight.EnemyNow;

        void TickEnemy(FreeflowEnemy e, FreeflowFight fight, double dt)
        {
            double now = fight.EnemyNow;
            if (e.Phase != EnemyPhase.Dead) e.Daze.Tick(now, dt);
            ShowScale(e, fight);
            TickPush(e, dt);
            var f = fight.Fighter;
            if (e.Phase == EnemyPhase.Dead || f == null || !World.TryGetPose(e.Object, out var at, out var forward))
            {
                World.Move(e.Object, Vec3.Zero, dt);
                return;
            }
            UpdateGhost(e, f);
            var toFighter = (Pos(f) - at).Flat;
            double distance = toFighter.Length;
            var direction = distance > 0.01 ? toFighter * (1 / distance) : forward.Flat.Normalized;
            bool frozen = now < e.frozenUntil;
            bool fighting = fight.Phase == FightPhase.Fighting;
            var move = Vec3.Zero;
            var s = e.Settings;

            switch (e.Phase)
            {
                case EnemyPhase.Circling:
                    if (now >= e.turnLockUntil) Face(e, direction, s.TurnSpeed, dt);
                    if (frozen || !fighting) break;
                    if (now > e.strafeSwap)
                    {
                        e.strafe = RingSteering.PickStrafe(Random.NextDouble());
                        e.strafeSwap = now + 1.2 + Random.NextDouble() * 1.6;
                    }
                    move = RingSteering.Circle(direction, distance, s.RingMin, s.RingMax, e.strafe, Separation(e, at)) * s.WalkSpeed;
                    break;

                case EnemyPhase.Approach:
                    Face(e, direction, 12, dt);
                    if (!frozen) move = direction * s.RunSpeed;
                    if (distance <= s.AttackReach + 0.3) StartAttack(e);
                    else if (now > e.timer) CancelAttack(e);
                    break;

                case EnemyPhase.Attacking:
                    double t = now - e.attackStart;
                    if (!e.impactDone)
                    {
                        Face(e, direction, 10, dt);
                        if (distance > 1.15 && !frozen) move = direction * 2.2; // a short lunge
                        if (t >= e.attackImpact)
                        {
                            // Waits while the fighter counters someone else (several counters) or finishes someone (never interrupted).
                            bool hold = (f.Phase == FighterPhase.Countering && t < e.attackImpact + s.HoldWhileCountered) ||
                                        (f.Phase == FighterPhase.Takedown && t < e.attackImpact + 2);
                            e.animSpeed = hold ? 0.12 : 1;
                            if (!hold)
                            {
                                if (distance <= s.AttackReach + 0.5) TakeHit(f, e);
                                e.impactDone = true;
                                SetTelegraph(e, false);
                                fight.attackers.Remove(e);
                            }
                        }
                    }
                    else if (t >= e.attackLength) SetCircling(e);
                    break;

                case EnemyPhase.HitStun:
                    if (now > e.timer) SetCircling(e);
                    break;

                case EnemyPhase.Stunned:
                    if (e.stunReturnAt > 0 && now > e.stunReturnAt)
                    {
                        e.stunReturnAt = 0;
                        World.Play(e.Object, s.StunLoop, 0, 1, 0.12);
                    }
                    if (now > e.timer)
                    {
                        World.Play(e.Object, s.StunEnd, 0, 1, 0.12);
                        e.Phase = EnemyPhase.HitStun;
                        e.timer = now + 0.6;
                    }
                    break;

                case EnemyPhase.KnockedDown:
                    if (now > e.timer)
                    {
                        World.Play(e.Object, s.KnockDownEnd, 0, 1, 0.12);
                        e.Phase = EnemyPhase.GettingUp;
                        e.timer = now + s.GetUpSeconds;
                    }
                    break;

                case EnemyPhase.GettingUp:
                    if (now > e.timer) SetCircling(e);
                    break;
            }

            World.Move(e.Object, move * dt, dt);

            // Walking animation: local speeds in walking units (1 walk, 2.5 run).
            var fwd = World.TryGetPose(e.Object, out _, out var nf) ? nf.Flat.Normalized : forward.Flat.Normalized;
            var right = new Vec3(fwd.Z, 0, -fwd.X);
            double lz = Vec3.Dot(move, fwd), lx = Vec3.Dot(move, right);
            double walk = Math.Max(0.1, s.WalkSpeed);
            double y = lz <= walk ? lz / walk : 1 + (lz - walk) / Math.Max(0.1, s.RunSpeed - walk) * 1.5;
            double step = 6 * dt;
            e.moveX = Toward(e.moveX, lx / walk, step);
            e.moveY = Toward(e.moveY, y, step);
            World.ShowMove(e.Object, e.moveX, e.moveY);

            if (e.IsTelegraphing)
            {
                bool counterable = distance <= f.Settings.CounterRange;
                if (!e.telegraphShown || counterable != e.counterableShown)
                {
                    e.telegraphShown = true;
                    e.counterableShown = counterable;
                    World.ShowTelegraph(e.Object, true, counterable);
                }
            }
        }

        static double Toward(double from, double to, double step) => Math.Abs(to - from) <= step ? to : from + Math.Sign(to - from) * step;

        void Face(FreeflowEnemy e, Vec3 direction, double rate, double dt)
        {
            if (direction.Length < 1e-3) return;
            World.Face(e.Object, Turn(e.Forward, direction, rate, dt));
        }

        void ShowScale(FreeflowEnemy e, FreeflowFight fight)
        {
            double scale = e.animSpeed * fight.EnemyScale;
            if (Math.Abs(scale - e.shownScale) < 1e-4) return;
            e.shownScale = scale;
            World.ShowTimeScale(e.Object, scale);
        }

        /// <summary>A gentle push so the enemies do not bunch up while they circle.</summary>
        Vec3 Separation(FreeflowEnemy self, Vec3 at)
        {
            var sum = Vec3.Zero;
            foreach (var other in self.Fight.Enemies)
            {
                if (other == self || !other.IsAlive || !World.IsPresent(other.Object)) continue;
                var d = (at - other.Position).Flat;
                double m = d.Length;
                if (m < 1.8 && m > 0.001) sum += d * (1 / m) * ((1.8 - m) / 1.8);
            }
            return sum;
        }

        /// <summary>
        /// The fighter goes through an enemy while the fight moves its body (a glide, a takedown) and while the
        /// enemy lies on the ground or gets up.
        /// </summary>
        void UpdateGhost(FreeflowEnemy e, FreeflowFighter f)
        {
            bool ghost = e.Phase == EnemyPhase.KnockedDown || e.Phase == EnemyPhase.GettingUp || f.controlled;
            if (ghost == e.ghost) return;
            e.ghost = ghost;
            World.Ghost(e.Object, f.Object, ghost);
        }

        void SetCircling(FreeflowEnemy e)
        {
            e.Phase = EnemyPhase.Circling;
            e.animSpeed = 1;
            World.Play(e.Object, e.Settings.Locomotion, 0, 1, 0.25);
        }

        void SetTelegraph(FreeflowEnemy e, bool on)
        {
            if (e.IsTelegraphing == on) return;
            e.IsTelegraphing = on;
            e.telegraphShown = false;
            if (!on) World.ShowTelegraph(e.Object, false, false);
        }

        FreeflowMove PickAttack(FreeflowEnemy e)
        {
            var pool = e.Settings.Attacks;
            if (pool == null || pool.Count == 0) return new FreeflowMove("Attack", 0, 0.45, 0.9, 1);
            return pool[Random.Next(pool.Count)];
        }

        void BeginAttack(FreeflowEnemy e)
        {
            if (e.Phase != EnemyPhase.Circling) return;
            e.Phase = EnemyPhase.Approach;
            e.timer = EnemyNow(e) + e.Settings.ApproachTimeout;
            e.impactDone = false;
            e.Attack = PickAttack(e);
            SetTelegraph(e, true);
            FireOwn(e.Object, FreeflowIds.OnTelegraph, _ => true, e.Fight.Fighter?.Object, Args(("attack", Value.FromText(e.Attack.State))));
        }

        void StartAttack(FreeflowEnemy e)
        {
            double now = EnemyNow(e);
            e.Phase = EnemyPhase.Attacking;
            e.attackStart = now;
            e.impactDone = false;
            e.Attack ??= PickAttack(e);
            var w = e.Attack.Window;
            e.attackImpact = w.Windup;
            e.attackLength = w.Windup + Math.Max(0.2, w.Recovery) / 1.35;
            World.Play(e.Object, e.Attack.State, e.Attack.Start, e.Attack.Speed, 0.08);
        }

        void CancelAttack(FreeflowEnemy e)
        {
            e.animSpeed = 1;
            SetTelegraph(e, false);
            if (e.Phase == EnemyPhase.Attacking) SetCircling(e);
            else if (e.Phase == EnemyPhase.Approach) e.Phase = EnemyPhase.Circling;
            e.Fight.attackers.Remove(e);
        }

        /// <summary>The fighter countered: this blow can no longer land (it plays on and misses).</summary>
        void Countered(FreeflowEnemy e)
        {
            double now = EnemyNow(e);
            e.impactDone = true;
            e.animSpeed = 1;
            SetTelegraph(e, false);
            e.Fight.attackers.Remove(e);
            e.frozenUntil = now + 0.7;
            if (e.Phase == EnemyPhase.Approach)
            {
                StartAttack(e); // throws the blow so the fighter ducks under it
                e.impactDone = true;
            }
            if (e.Phase == EnemyPhase.Attacking) e.attackLength = Math.Max(e.attackLength, now - e.attackStart + 0.9);
        }

        /// <summary>The fighter is coming at this one: it stands still until the blow lands.</summary>
        internal void OnIncoming(FreeflowEnemy e, double freeze)
        {
            e.frozenUntil = EnemyNow(e) + freeze;
            if (e.Phase == EnemyPhase.Approach) CancelAttack(e);
        }

        /// <summary>The fighter vaulted over it: it is lost for a moment, facing away.</summary>
        internal void OnVaulted(FreeflowEnemy e)
        {
            double now = EnemyNow(e);
            e.turnLockUntil = now + 1.3;
            e.frozenUntil = Math.Max(e.frozenUntil, now + 0.8);
            if (e.Phase == EnemyPhase.Approach) CancelAttack(e);
        }

        void KeepDown(FreeflowEnemy e, double seconds)
        {
            if (e.Phase == EnemyPhase.KnockedDown) e.timer = Math.Max(e.timer, EnemyNow(e) + seconds);
        }

        void Push(FreeflowEnemy e, Vec3 delta, double seconds)
        {
            e.pushDelta = delta;
            e.pushSeconds = Math.Max(0.01, seconds);
            e.pushElapsed = 0;
            e.pushDone = 0;
        }

        void TickPush(FreeflowEnemy e, double dt)
        {
            if (e.pushElapsed >= e.pushSeconds) return;
            e.pushElapsed += dt;
            double k = FreeflowRules.OutCubic(e.pushElapsed / e.pushSeconds);
            World.Move(e.Object, e.pushDelta * (k - e.pushDone), dt);
            e.pushDone = k;
        }

        void ReceiveHit(FreeflowEnemy e, FreeflowFighter f, HitKind kind, double damage, Vec3 from, bool high, double daze, double force)
        {
            if (e.Phase == EnemyPhase.Dead) return;
            double now = EnemyNow(e);
            var s = e.Settings;
            bool downed = e.Phase == EnemyPhase.KnockedDown;
            var toAttacker = (from - e.Position).Flat;
            var away = toAttacker.Length > 1e-4 ? -toAttacker.Normalized : -e.Forward.Flat.Normalized;
            var before = e.Phase;
            bool attacking = before == EnemyPhase.Attacking || before == EnemyPhase.Approach;

            double dealt = Hurt(e, f, damage, kind);
            bool survives = !IsDead(e);
            FireOwn(e.Object, FreeflowIds.OnHurt, _ => true, f.Object, Args(("kind", Value.FromText(KindName(kind))), ("damage", Value.FromNumber(dealt))));

            var reaction = FreeflowRules.Decide(before, kind, survives);
            bool lethal = reaction == EnemyReaction.Death || reaction == EnemyReaction.FlyBack || reaction == EnemyReaction.GroundDeath;
            bool dazeApplied = !lethal && reaction != EnemyReaction.GroundHit;
            var hit = dazeApplied ? e.Daze.Apply(daze, force, now) : default;

            e.animSpeed = 1;
            if (e.IsTelegraphing || attacking)
            {
                SetTelegraph(e, false);
                e.impactDone = true;
                e.Fight.attackers.Remove(e);
            }
            if (!downed && toAttacker.Length > 0.03) World.Face(e.Object, toAttacker);

            bool heavyStagger = false;
            if (!dazeApplied) e.Daze.EndDaze(now);
            else
            {
                if (hit.Broke)
                {
                    // The daze breaks: dazed, whatever the blow would have done (a knock down included).
                    EnterDaze(e, away);
                    return;
                }
                heavyStagger = reaction == EnemyReaction.Flinch && hit.Level == StaggerLevel.Heavy;
                if (reaction == EnemyReaction.KnockDown) e.Daze.EndDaze(now);
            }
            FreeflowRules.Push(reaction, kind, out double meters, out double seconds);
            switch (reaction)
            {
                case EnemyReaction.GroundDeath:
                    Die(e, reaction);
                    return;
                case EnemyReaction.Death:
                case EnemyReaction.FlyBack:
                    Push(e, away * meters, seconds);
                    Die(e, reaction);
                    return;
                case EnemyReaction.GroundHit:
                    // Hit on the ground: it writhes and takes longer to get up.
                    e.timer = Math.Min(Math.Max(e.timer, now + 0.9), now + 2.4);
                    World.Play(e.Object, s.KnockDownLoop, 0, 1, 0.04);
                    return;
                case EnemyReaction.Beatdown:
                    World.Play(e.Object, high ? s.HeadHit : (Random.NextDouble() < 0.5 ? s.HitLeft : s.HitRight), 0, 1, 0.03);
                    e.stunReturnAt = now + 0.3;
                    e.timer = Math.Max(e.timer, now + 0.9);
                    Push(e, away * meters, seconds);
                    return;
                case EnemyReaction.Stun:
                    e.Phase = EnemyPhase.Stunned;
                    e.timer = now + s.StunSeconds;
                    e.stunReturnAt = 0;
                    World.Play(e.Object, s.StunBegin, 0, 1, 0.06);
                    Push(e, away * meters, seconds);
                    return;
                case EnemyReaction.KnockDown:
                    e.Phase = EnemyPhase.KnockedDown;
                    e.timer = now + s.DownSeconds;
                    World.Play(e.Object, s.KnockDownBegin, 0, 1, 0.05);
                    Push(e, away * meters, seconds);
                    FireOwn(e.Object, FreeflowIds.OnKnockedDown, _ => true, f.Object, Args());
                    return;
                default:
                    e.Phase = EnemyPhase.HitStun;
                    e.timer = now + (heavyStagger ? 0.95 : 0.55);
                    if (heavyStagger)
                    {
                        // A heavy stagger: it reels back, open for a moment.
                        World.Play(e.Object, high ? s.HeadHit : s.HitForward, 0, 1, 0.04);
                        Push(e, away * 0.95, 0.3);
                        return;
                    }
                    string react = high ? s.HeadHit : Random.Next(3) switch { 0 => s.HitForward, 1 => s.HitLeft, _ => s.HitRight };
                    World.Play(e.Object, react, 0, 1, 0.04);
                    Push(e, away * meters, seconds);
                    return;
            }
        }

        /// <summary>The daze meter broke: dazed (staggering on the spot) for the meter's time.</summary>
        void EnterDaze(FreeflowEnemy e, Vec3 away)
        {
            double now = EnemyNow(e);
            double seconds = Math.Max(0.5, e.Daze.DazedLeft(now));
            SetTelegraph(e, false);
            e.Fight.attackers.Remove(e);
            e.Phase = EnemyPhase.Stunned;
            e.timer = now + seconds;
            e.stunReturnAt = 0;
            e.impactDone = true;
            World.Play(e.Object, e.Settings.StunBegin, 0, 1, 0.05);
            Push(e, away * 0.35, 0.2);
            FireOwn(e.Object, FreeflowIds.OnDazed, _ => true, e.Fight.Fighter?.Object, Args(("seconds", Value.FromNumber(seconds))));
        }

        /// <summary>Takes health: through Strand Stats when the enemy has stats, else its own health.</summary>
        double Hurt(FreeflowEnemy e, FreeflowFighter f, double damage, HitKind kind)
        {
            var stats = StatsService.Of(host);
            if (stats.TryGetBlock(e.Object, out var block))
            {
                if (double.IsPositiveInfinity(damage))
                {
                    double before = HealthOf(e);
                    double dealt = stats.Damage(e.Object, before * 1000 + 1, f.Settings.Kind, f.Object);
                    if (!stats.IsDead(e.Object)) stats.Set(e.Object, block.Health, 0, f.Object);
                    return Math.Min(before, Math.Max(dealt, before));
                }
                return damage > 0 ? stats.Damage(e.Object, damage, f.Settings.Kind, f.Object) : 0;
            }
            if (damage <= 0) return 0;
            double taken = Math.Min(e.health, damage);
            e.health -= taken;
            return taken;
        }

        bool IsDead(FreeflowEnemy e)
        {
            var stats = StatsService.Of(host);
            return stats.TryGetBlock(e.Object, out _) ? stats.IsDead(e.Object) : e.health <= 1e-9;
        }

        void Die(FreeflowEnemy e, EnemyReaction reaction)
        {
            var s = e.Settings;
            e.Phase = EnemyPhase.Dead;
            SetTelegraph(e, false);
            e.animSpeed = 1;
            e.Daze.EndDaze(EnemyNow(e));
            string state = reaction == EnemyReaction.FlyBack ? s.FlyBack
                : reaction == EnemyReaction.GroundDeath ? s.KnockDownLoop
                : Random.NextDouble() < 0.5 ? s.DeathForward : s.DeathBack;
            World.Play(e.Object, state, 0, 1, 0.06);
            var fight = e.Fight;
            fight.attackers.Remove(e);
            if (fight.Phase == FightPhase.Fighting && fight.AliveCount == 0) End(fight, true);
        }

        // ---- the director

        void Direct(FreeflowFight fight)
        {
            if (fight.Phase != FightPhase.Fighting) return;
            double now = fight.EnemyNow;
            var f = fight.Fighter;
            // While the fighter finishes someone nobody starts a new attack (a takedown is never interrupted).
            if (f != null && f.Phase == FighterPhase.Takedown)
            {
                fight.Turns.Hold(now, 0.5);
                return;
            }
            fight.attackers.RemoveAll(a => !a.IsTelegraphing);
            candidates.Clear();
            var busy = f != null && f.Phase != FighterPhase.Free ? f.Target : null;
            foreach (var e in fight.Enemies)
                if (e.IsAlive && e.Phase == EnemyPhase.Circling && e != busy && World.IsPresent(e.Object)) candidates.Add(e);
            int launch = fight.Turns.Decide(now, fight.attackers.Count, candidates.Count, fight.AliveCount, Random.NextDouble);
            for (int i = 0; i < launch && candidates.Count > 0; i++)
            {
                int pick = Random.Next(candidates.Count);
                var e = candidates[pick];
                candidates.RemoveAt(pick);
                BeginAttack(e);
                fight.attackers.Add(e);
            }
        }

        // ---- Character actions (Action Sets): Strike, Counter, Evade, Stun, Takedown

        static FreeflowAction ActionOf(string command) => command switch
        {
            Commands.Strike => FreeflowAction.Strike,
            Commands.Counter => FreeflowAction.Counter,
            Commands.Evade => FreeflowAction.Evade,
            Commands.Stun => FreeflowAction.Stun,
            Commands.Takedown => FreeflowAction.Takedown,
            _ => FreeflowAction.None,
        };

        bool ICharacterActionHandler.Start(CharacterState character, ActionSpec spec)
        {
            var action = ActionOf(spec.Command);
            if (action == FreeflowAction.None || !World.IsFighter(character.Object)) return false;
            Press(character.Object, action);
            return true;
        }

        void ICharacterActionHandler.Release(CharacterState character, ActionSpec spec) { }

        bool ICharacterActionHandler.IsDoing(CharacterState character, ActionSpec spec)
        {
            if (!fighters.TryGetValue(character.Object, out var f)) return false;
            return spec.Command switch
            {
                Commands.Strike => f.Phase == FighterPhase.Striking,
                Commands.Counter => f.Phase == FighterPhase.Countering,
                Commands.Evade => f.Phase == FighterPhase.Evading,
                Commands.Stun => f.Phase == FighterPhase.Stunning,
                Commands.Takedown => f.Phase == FighterPhase.Takedown,
                _ => false,
            };
        }

        // ---- names and triggers

        public static string KindName(HitKind kind) => kind switch
        {
            HitKind.Heavy => "heavy",
            HitKind.Counter => "counter",
            HitKind.Stun => "stun",
            HitKind.Takedown => "takedown",
            _ => "strike",
        };

        public static string PhaseName(FighterPhase phase) => phase switch
        {
            FighterPhase.Striking => "striking",
            FighterPhase.Countering => "countering",
            FighterPhase.Evading => "evading",
            FighterPhase.Stunning => "stunning",
            FighterPhase.Takedown => "takedown",
            FighterPhase.HitReact => "hit",
            FighterPhase.Dead => "dead",
            _ => "free",
        };

        public static string PhaseName(EnemyPhase phase) => phase switch
        {
            EnemyPhase.Approach => "approach",
            EnemyPhase.Attacking => "attacking",
            EnemyPhase.HitStun => "hit",
            EnemyPhase.Stunned => "stunned",
            EnemyPhase.KnockedDown => "down",
            EnemyPhase.GettingUp => "getting-up",
            EnemyPhase.Dead => "dead",
            _ => "circling",
        };

        public static string PhaseName(FightPhase phase) => phase switch
        {
            FightPhase.Fighting => "fighting",
            FightPhase.Won => "won",
            FightPhase.Lost => "lost",
            _ => "waiting",
        };

        static Dictionary<string, Value> Args(params (string Key, Value Value)[] items)
        {
            var d = new Dictionary<string, Value>();
            foreach (var (k, v) in items) d[k] = v;
            return d;
        }

        static Func<CompiledNode, bool> KindFilter(HitKind kind) => TextFilter("kind", KindName(kind));

        static Func<CompiledNode, bool> TextFilter(string param, string name) => node =>
            !node.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text || v.AsText.Length == 0 || v.AsText == "any" ||
            string.Equals(v.AsText, name, StringComparison.OrdinalIgnoreCase);

        void FireOwn(object obj, string trigger, Func<CompiledNode, bool> match, object? target, Dictionary<string, Value> args) =>
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), obj) && match(node), _ => new RunArgs(null, target, args));

        // ---- routines (one move of the fighter, ticked every frame)

        internal abstract class Routine
        {
            /// <summary>Starts the move. False: nothing to do.</summary>
            public abstract bool Begin(FreeflowService s, FreeflowFighter f, double now);

            /// <summary>One tick. False: the move's routine is over (the fighter stays in its phase until its end time).</summary>
            public abstract bool Tick(FreeflowService s, FreeflowFighter f, double now, double dt);
        }

        /// <summary>A blow that glides to its target and plays its clip so the impact frame meets the arrival.</summary>
        internal sealed class AttackRoutine : Routine
        {
            readonly FreeflowEnemy? target;
            readonly FreeflowMove move;
            readonly HitKind kind;
            readonly double blows, travel;
            readonly FighterPhase phase;
            Func<Vec3>? stop;
            StrikePlan plan;
            double t0, impactAt, secondAt;
            Vec3 from;
            bool started, warp, waitingSecond;

            public AttackRoutine(FreeflowEnemy? target, FreeflowMove move, HitKind kind, double blows, double travel, FighterPhase phase, Func<Vec3>? stop)
            {
                this.target = target;
                this.move = move;
                this.kind = kind;
                this.blows = blows;
                this.travel = travel;
                this.phase = phase;
                this.stop = stop;
            }

            public bool Ground { get; set; }
            public bool FullWindup { get; set; }
            public double SpeedMultiplier { get; set; } = 1;
            public double Daze { get; set; } = -1;
            public double Force { get; set; } = -1;

            public override bool Begin(FreeflowService s, FreeflowFighter f, double now)
            {
                f.Phase = phase;
                f.faceEnemy = target;
                f.faceGround = Ground;
                plan = StrikePlanner.Plan(move.Window, travel, f.Meter.Boost, SpeedMultiplier, FullWindup, f.Settings);
                t0 = now;
                impactAt = now + plan.Lead;
                f.actionableAt = now + plan.ActionableAfter;
                f.stateEndsAt = now + plan.EndsAfter;
                if (stop == null && target != null) stop = () => s.StopPoint(f, target);
                from = s.Pos(f);
                warp = target != null; // always glides to the exact striking distance: the fist meets the body
                if (target != null) s.OnIncoming(target, plan.Lead + plan.Second + 0.15);
                f.gliding = warp;
                if (plan.Delay > 0.04 && f.Settings.DashState.Length > 0) s.World.Play(f.Object, f.Settings.DashState, 0, 1, 0.05);
                return true;
            }

            public override bool Tick(FreeflowService s, FreeflowFighter f, double now, double dt)
            {
                if (waitingSecond)
                {
                    if (now < secondAt) return true;
                    s.Land(f, target, move, kind, blows, Ground, Daze, Force);
                    return false;
                }
                double elapsed = now - t0;
                if (warp && stop != null)
                {
                    var goal = stop().WithY(from.Y);
                    var p = FreeflowRules.Lerp(from, goal, FreeflowRules.OutCubic(plan.Lead > 0 ? elapsed / plan.Lead : 1));
                    s.PlaceFighter(f, s.World.ClampGlide(f.Object, s.Pos(f), p));
                }
                if (!started && elapsed >= plan.Delay)
                {
                    started = true;
                    s.PlayMove(f, move, plan.ClipStart, plan.Speed);
                }
                if (now < impactAt) return true;
                if (warp)
                {
                    warp = false;
                    f.gliding = false;
                }
                if (!started)
                {
                    started = true;
                    s.PlayMove(f, move, plan.ClipStart, plan.Speed);
                }
                if (target == null) return false;
                if (plan.Second > 0)
                {
                    // A two-beat move: the first blow does no harm, the second finishes.
                    s.Land(f, target, move, HitKind.Strike, 0, Ground, 0, 0);
                    secondAt = now + plan.Second;
                    waitingSecond = true;
                    return true;
                }
                s.Land(f, target, move, kind, blows, Ground, Daze, Force);
                return false;
            }
        }

        /// <summary>A counter: ducks under the blow gliding to the attacker, then the answering hook lands.</summary>
        internal sealed class CounterRoutine : Routine
        {
            readonly FreeflowEnemy target;
            readonly double travel;
            double t0, duckSeconds, glide, lead, hookStart, impactAt;
            Vec3 from;
            bool hooking;

            public CounterRoutine(FreeflowEnemy target, double travel)
            {
                this.target = target;
                this.travel = travel;
            }

            public override bool Begin(FreeflowService s, FreeflowFighter f, double now)
            {
                f.Phase = FighterPhase.Countering;
                f.faceEnemy = target;
                var duck = f.Settings.Duck;
                StrikePlanner.Counter(duck.Window, f.Settings.Counter.Window, travel, out duckSeconds, out glide, out lead, out hookStart);
                f.actionableAt = f.stateEndsAt = now + duckSeconds + 1;
                t0 = now;
                from = s.Pos(f);
                f.gliding = true;
                s.World.Play(f.Object, duck.State, duck.Start, duck.Speed, 0.05);
                return true;
            }

            public override bool Tick(FreeflowService s, FreeflowFighter f, double now, double dt)
            {
                if (!hooking)
                {
                    var goal = s.StopPoint(f, target).WithY(from.Y);
                    s.PlaceFighter(f, s.World.ClampGlide(f.Object, s.Pos(f), FreeflowRules.Lerp(from, goal, FreeflowRules.OutCubic((now - t0) / glide))));
                    if (now < t0 + duckSeconds) return true;
                    f.gliding = false;
                    hooking = true;
                    var hook = f.Settings.Counter;
                    impactAt = now + lead;
                    f.actionableAt = impactAt + f.Settings.ChainDelay;
                    f.stateEndsAt = impactAt + hook.Window.Recovery;
                    s.PlayMove(f, hook, hookStart, hook.Speed);
                    return true;
                }
                if (now < impactAt) return true;
                s.Land(f, target, f.Settings.Counter, HitKind.Counter, 1, false);
                return false;
            }
        }

        /// <summary>An evade: a quick roll, or a vault over the enemy in the way, landing behind it.</summary>
        internal sealed class EvadeRoutine : Routine
        {
            readonly Vec3 direction;
            readonly string state;
            readonly FreeflowEnemy? over;
            Vec3 start, goal;
            double duration, elapsed;

            public EvadeRoutine(Vec3 direction, string state, FreeflowEnemy? over)
            {
                this.direction = direction.Flat.Normalized;
                this.state = state;
                this.over = over;
            }

            public override bool Begin(FreeflowService s, FreeflowFighter f, double now)
            {
                var st = f.Settings;
                f.Phase = FighterPhase.Evading;
                f.faceEnemy = null;
                duration = Math.Max(0.05, st.EvadeDuration);
                f.actionableAt = now + duration * 0.9;
                f.stateEndsAt = now + duration + 0.1;
                s.World.Play(f.Object, state, 0, 1, 0.05);
                start = s.Pos(f);
                goal = start + direction * st.EvadeDistance;
                if (over != null)
                {
                    goal = (over.Position + direction * st.VaultLanding).WithY(start.Y);
                    duration *= 1.3;
                    f.stateEndsAt = now + duration + 0.1;
                    f.actionableAt = now + duration * 0.92;
                    s.OnVaulted(over);
                    f.Target = over;
                }
                goal = s.World.ClampGlide(f.Object, start, goal);
                f.gliding = true;
                return true;
            }

            public override bool Tick(FreeflowService s, FreeflowFighter f, double now, double dt)
            {
                elapsed += dt;
                double k = FreeflowRules.Clamp01(elapsed / duration);
                var p = FreeflowRules.Lerp(start, goal, over != null ? FreeflowRules.InOutSine(k) : FreeflowRules.OutCubic(k));
                if (over != null) p += Vec3.Up * FreeflowRules.Arc(k, f.Settings.VaultHeight);
                s.PlaceFighter(f, p);
                if (k < 1) return true;
                s.PlaceFighter(f, s.Pos(f).WithY(start.Y));
                f.gliding = false;
                if (over != null)
                {
                    // Lands facing the enemy's back.
                    var look = (over.Position - s.Pos(f)).Flat;
                    if (look.Length > 0.1) s.World.Face(f.Object, look);
                }
                return false;
            }
        }

        /// <summary>A push that brakes (taking a hit).</summary>
        internal sealed class PushRoutine : Routine
        {
            readonly Vec3 delta;
            readonly double duration;
            double elapsed, done;

            public PushRoutine(Vec3 delta, double duration)
            {
                this.delta = delta;
                this.duration = Math.Max(0.01, duration);
            }

            public override bool Begin(FreeflowService s, FreeflowFighter f, double now) => true;

            public override bool Tick(FreeflowService s, FreeflowFighter f, double now, double dt)
            {
                elapsed += dt;
                double k = FreeflowRules.OutCubic(elapsed / duration);
                var at = s.Pos(f);
                s.PlaceFighter(f, s.World.ClampGlide(f.Object, at, at + delta * (k - done)));
                done = k;
                return elapsed < duration;
            }
        }
    }
}

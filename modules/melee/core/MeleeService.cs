using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Modules.Character;
using Strand.Modules.Stats;
using Strand.Values;

namespace Strand.Modules.Melee
{
    /// <summary>The state of one fighter: its settings, what it is doing, its combo, its guard and its weapons.</summary>
    public sealed class FighterState
    {
        readonly Host host;

        internal FighterState(Host host, object obj, MeleeSettings settings)
        {
            this.host = host;
            Object = obj;
            Settings = settings;
            if (settings.Weapons.Count > 0)
            {
                Weapon = 0;
                Drawn = InHand = settings.StartDrawn;
            }
            idleSince = host.Time;
        }

        public object Object { get; }

        /// <summary>This fighter's own copy of its settings (Instructions may change it).</summary>
        public MeleeSettings Settings { get; }

        public MeleePhase Phase { get; internal set; }

        /// <summary>The fighter's own time (game time, less what it lost while slowed). Its phases are timed in it.</summary>
        public double Clock => host.Time - lag;

        /// <summary>When the current phase began and ends, in the fighter's <see cref="Clock"/>.</summary>
        public double PhaseStart { get; internal set; }
        public double PhaseEnd { get; internal set; }

        /// <summary>The current (or last) attack's place in the combo, from 0; -1 before the first.</summary>
        public int Attack { get; internal set; } = -1;

        /// <summary>How many attacks it has started; the current one's number while it attacks.</summary>
        public int Swings { get; internal set; }

        /// <summary>True while an attack is waiting to follow the current one (or the draw).</summary>
        public bool Queued => queued >= 0;

        public bool Blocking { get; internal set; }

        /// <summary>Fighter time the guard went up (for parries).</summary>
        public double BlockStart { get; internal set; }

        public bool Attacking => Phase == MeleePhase.Windup || Phase == MeleePhase.Active || Phase == MeleePhase.Recovery;
        public bool Staggered => Phase == MeleePhase.Stagger;

        /// <summary>Its place in the combo, from 1, while it attacks; 0 otherwise.</summary>
        public int Combo => Attacking ? Attack + 1 : 0;

        /// <summary>The weapon in use: its place in <see cref="MeleeSettings.Weapons"/>; -1 without weapons.</summary>
        public int Weapon { get; internal set; } = -1;

        public MeleeWeapon? CurrentWeapon => Weapon >= 0 && Weapon < Settings.Weapons.Count ? Settings.Weapons[Weapon] : null;

        /// <summary>The weapon in use's name; empty without weapons.</summary>
        public string WeaponName => CurrentWeapon?.Name ?? "";

        /// <summary>The weapon is out and ready (always, without weapons).</summary>
        public bool Drawn { get; internal set; } = true;

        /// <summary>The hand holds the weapon (out, coming out, or not yet let go on the way back).</summary>
        public bool InHand { get; internal set; } = true;

        /// <summary>The combo of the weapon in use (the fighter's own attacks when the weapon has none).</summary>
        public List<MeleeAttack> Attacks => CurrentWeapon is MeleeWeapon w && w.Attacks.Count > 0 ? w.Attacks : Settings.Attacks;

        public MeleeAttack? Current => Attack >= 0 && Attack < Attacks.Count ? Attacks[Attack] : null;

        /// <summary>The current attack is a counter (after a parry or a perfect dodge).</summary>
        public bool Counter { get; internal set; }

        /// <summary>Its next attack will be a counter.</summary>
        public bool CounterReady => Clock < counterUntil;

        /// <summary>Who it parried or dodged last (the counter's target).</summary>
        public object? CounterTarget { get; internal set; }

        /// <summary>True from a Parry press until its window closes.</summary>
        public bool Parrying => parrying;

        /// <summary>How fast its time runs: 1 normal, less while slowed by a perfect dodge.</summary>
        public double TimeScale { get; internal set; } = 1;

        public bool Slowed => TimeScale < 1;

        internal int queued = -1;
        internal int pendingWeapon = -1;
        internal double lag;
        internal double lastEnd = double.NegativeInfinity;
        internal double counterUntil = double.NegativeInfinity;
        internal double lockedUntil = double.NegativeInfinity;
        internal double parryUntil;
        internal bool parrying;
        internal double slowUntil;
        internal double idleSince;
        internal readonly HashSet<object> hit = new HashSet<object>();
        internal bool attackHeld, drawHeld, switchHeld;
        internal bool blockByButton;
    }

    /// <summary>
    /// The melee fighters of one Host. Runs their attacks (wind-up, strike, recovery), combos, guards, parries,
    /// staggers, weapons (draw, put away, switch), perfect dodges and counters, finds what each strike reaches,
    /// deals damage through the Stats module and fires the Triggers on the fighters' own Events. Get it with
    /// <see cref="Of"/>. It also runs the Melee actions of Character Action Sets (handler "melee").
    /// </summary>
    public sealed class MeleeService : ICharacterActionHandler
    {
        /// <summary>The name Melee's Character actions use as their handler.</summary>
        public const string Handler = "melee";

        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, FighterState> fighters = new Dictionary<object, FighterState>();
        readonly List<FighterState> order = new List<FighterState>();
        readonly List<object> buffer = new List<object>();
        readonly List<MeleeTarget> targets = new List<MeleeTarget>();
        readonly List<FighterState> caught = new List<FighterState>();
        readonly Dictionary<object, double> perfectReady = new Dictionary<object, double>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();
        static readonly MeleeSettings Defaults = new MeleeSettings();

        MeleeService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            characters.AddHandler(Handler, this);
            characters.Happened += OnCharacter;
            host.Ticked += OnTicked;
        }

        public static MeleeService Of(Host host) => host.Service(h => new MeleeService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleMeleeWorld"/>.</summary>
        public IMeleeWorld World { get; set; } = new SimpleMeleeWorld();

        public IReadOnlyList<FighterState> Fighters => order;

        /// <summary>
        /// Every block, parry, evaded hit and perfect dodge, before its Triggers fire: the defender, what
        /// happened and the attacker. Engines use it for animations and sounds.
        /// </summary>
        public event Action<object, MeleeEventKind, object>? Happened;

        /// <summary>The state of a fighter. Fails with a clear error when the object is not one.</summary>
        public FighterState Fighter(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (fighters.TryGetValue(obj, out var f)) return f;
            if (!World.IsFighter(obj)) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} does not fight in melee. Add a Strand Melee to it.");
            var settings = World.SettingsOf(obj).Clone();
            if (settings.Attacks.Count == 0) settings.Attacks.Add(new MeleeAttack());
            f = new FighterState(host, obj, settings);
            fighters.Add(obj, f);
            order.Add(f);
            return f;
        }

        public bool TryGetFighter(object obj, out FighterState fighter) => fighters.TryGetValue(obj, out fighter!);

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

        static double Now(FighterState f) => f.Clock + 1e-9;

        // ---- attacking

        /// <summary>
        /// Attacks. With no name it is the next attack of the combo; with a name, that attack (of the weapon in use).
        /// A fighter that is already attacking queues it to follow the current one; one with its weapon put away draws
        /// it first (Auto Draw) and attacks after. Fails (returns 0) while staggered, lowering a missed parry, or when
        /// the fighter is dead or cannot draw. Returns the number the attack gets (see <see cref="FighterState.Swings"/>).
        /// </summary>
        public int Attack(object obj, string? name = null)
        {
            var f = Fighter(obj);
            if (f.Staggered || IsDead(obj) || Now(f) < f.lockedUntil) return 0;
            int index;
            if (!string.IsNullOrEmpty(name))
            {
                index = f.Attacks.FindIndex(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
                if (index < 0) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} has no attack named \"{name}\"{(f.CurrentWeapon != null ? $" with its {f.WeaponName}" : "")}.");
            }
            else index = NextIndex(f);

            if (!f.Drawn)
            {
                if (f.Phase != MeleePhase.Draw)
                {
                    if (!f.Settings.AutoDraw || f.Attacking) return 0;
                    f.pendingWeapon = -1;
                    StartDraw(f);
                }
                if (!f.Drawn)
                {
                    f.queued = index;
                    return f.Swings + 1;
                }
            }

            if (f.Attacking)
            {
                if (f.Phase == MeleePhase.Recovery && index != 0) { Start(f, index); return f.Swings; }
                f.queued = index;
                return f.Swings + 1;
            }
            Start(f, index);
            return f.Swings;
        }

        /// <summary>The combo's next attack: the one after the current, or after the last within the combo window; else the first.</summary>
        int NextIndex(FighterState f)
        {
            int count = f.Attacks.Count;
            bool goesOn = f.Attack >= 0 && f.Attack < count && (f.Attacking || Now(f) - f.lastEnd <= f.Settings.ComboWindow);
            return goesOn ? (f.Attack + 1) % count : 0;
        }

        void Start(FighterState f, int index)
        {
            if (f.Blocking) SetBlocking(f, false);
            var a = f.Attacks[index];
            f.Attack = index;
            f.Swings++;
            f.queued = -1;
            f.hit.Clear();
            f.Counter = f.CounterReady;
            if (f.Counter) f.counterUntil = double.NegativeInfinity;
            f.Phase = MeleePhase.Windup;
            f.PhaseStart = f.Clock;
            f.PhaseEnd = f.Clock + Math.Max(0, a.Windup);
            World.ShowPhase(f.Object, MeleePhase.Windup, index, Math.Max(0, a.Windup), false);
            if (f.Counter) FireOwn(f.Object, MeleeIds.OnCounter, AttackFilter(a.Name), f.CounterTarget, Args(("attack", Value.FromText(a.Name))));
            FireOwn(f.Object, MeleeIds.OnAttack, AttackFilter(a.Name), null,
                Args(("attack", Value.FromText(a.Name)), ("combo", Value.FromNumber(index + 1)), ("counter", Value.FromBool(f.Counter))));
        }

        /// <summary>Attacks only when a counter is ready (after a parry or a perfect dodge). Returns the attack's number, or 0.</summary>
        public int Counter(object obj)
        {
            var f = Fighter(obj);
            return f.CounterReady && !f.Attacking ? Attack(obj) : 0;
        }

        /// <summary>Stops the current attack (and any queued one). False when it was not attacking.</summary>
        public bool Cancel(object obj)
        {
            var f = Fighter(obj);
            f.queued = -1;
            if (!f.Attacking) return false;
            Idle(f);
            return true;
        }

        /// <summary>Staggers a fighter: its attack (or draw) stops and it cannot attack or block for a while.</summary>
        public void Stagger(object obj, double seconds, object? source = null)
        {
            var f = Fighter(obj);
            if (seconds <= 0) return;
            f.queued = -1;
            f.pendingWeapon = -1;
            f.parrying = false;
            if (f.Phase == MeleePhase.Draw || f.Phase == MeleePhase.Sheathe) f.Drawn = f.InHand;
            if (f.Blocking) SetBlocking(f, false);
            f.Phase = MeleePhase.Stagger;
            f.PhaseStart = f.Clock;
            f.PhaseEnd = f.Clock + seconds;
            World.ShowPhase(f.Object, MeleePhase.Stagger, f.Attack, seconds, false);
            FireOwn(f.Object, MeleeIds.OnStagger, _ => true, source, Args(("seconds", Value.FromNumber(seconds))));
        }

        void Idle(FighterState f)
        {
            if (f.Attacking) f.lastEnd = f.Clock;
            f.Counter = false;
            f.Phase = MeleePhase.Idle;
            f.PhaseStart = f.PhaseEnd = f.Clock;
            World.ShowPhase(f.Object, MeleePhase.Idle, f.Attack, 0, f.Blocking);
        }

        // ---- blocking and parrying

        /// <summary>
        /// Raises the guard (drawing the weapon at once when it is put away and Auto Draw is on). False while
        /// attacking (before the recovery), staggered, lowering a missed parry or dead, or when it already blocks.
        /// </summary>
        public bool Block(object obj)
        {
            var f = Fighter(obj);
            if (f.Blocking || f.Staggered || IsDead(obj) || Now(f) < f.lockedUntil) return false;
            if (f.Phase == MeleePhase.Windup || f.Phase == MeleePhase.Active) return false;
            if (f.Phase == MeleePhase.Recovery) { f.queued = -1; f.lastEnd = f.Clock; f.Counter = false; f.Phase = MeleePhase.Idle; }
            if (!f.Drawn)
            {
                if (!f.Settings.AutoDraw) return false;
                DrawNow(f);
            }
            SetBlocking(f, true);
            return true;
        }

        /// <summary>Lowers the guard. False when it was not blocking.</summary>
        public bool StopBlocking(object obj)
        {
            var f = Fighter(obj);
            if (!f.Blocking) return false;
            f.parrying = false;
            SetBlocking(f, false);
            return true;
        }

        /// <summary>
        /// A parry: raises the guard for the parry window only. A hit inside it is parried; when nothing comes the guard
        /// drops and the fighter cannot attack or block for its parry recovery. False when it cannot block now.
        /// </summary>
        public bool Parry(object obj)
        {
            var f = Fighter(obj);
            if (!Block(obj)) return false;
            f.blockByButton = false;
            f.parrying = true;
            f.parryUntil = f.Clock + Math.Max(0, f.Settings.ParryWindow);
            return true;
        }

        void SetBlocking(FighterState f, bool on)
        {
            f.Blocking = on;
            if (on) f.BlockStart = f.Clock;
            else f.blockByButton = false;
            World.ShowPhase(f.Object, f.Phase, f.Phase == MeleePhase.Draw || f.Phase == MeleePhase.Sheathe ? f.Weapon : f.Attack, Math.Max(0, f.PhaseEnd - f.Clock), on);
        }

        // ---- weapons

        int WeaponIndex(FighterState f, string name)
        {
            int index = f.Settings.Weapons.FindIndex(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(f.Object)} has no weapon named \"{name}\".");
            return index;
        }

        /// <summary>
        /// Draws the weapon (with a name: that one, switching to it). True when it is drawing or already out; false
        /// without weapons, while attacking, staggered or dead.
        /// </summary>
        public bool Draw(object obj, string? name = null)
        {
            var f = Fighter(obj);
            if (f.Settings.Weapons.Count == 0 || f.Attacking || f.Staggered || IsDead(obj)) return false;
            if (!string.IsNullOrEmpty(name) && WeaponIndex(f, name!) != f.Weapon) return SwitchWeapon(obj, name);
            if (f.Phase == MeleePhase.Sheathe) f.pendingWeapon = -1;
            if (f.Drawn || f.Phase == MeleePhase.Draw) return true;
            if (f.Blocking) SetBlocking(f, false);
            StartDraw(f);
            return true;
        }

        /// <summary>Puts the weapon away. True when it is going away or already away; false without weapons, while attacking, staggered or dead.</summary>
        public bool Sheathe(object obj)
        {
            var f = Fighter(obj);
            if (f.Settings.Weapons.Count == 0 || f.Attacking || f.Staggered || IsDead(obj)) return false;
            f.pendingWeapon = -1;
            f.queued = -1;
            if (!f.Drawn && f.Phase != MeleePhase.Draw) return true;
            StartSheathe(f);
            return true;
        }

        /// <summary>
        /// Changes weapons (with no name: the next one) and ends with it in hand: a weapon in hand is put away first.
        /// False without weapons, while attacking, staggered or dead.
        /// </summary>
        public bool SwitchWeapon(object obj, string? name = null)
        {
            var f = Fighter(obj);
            int count = f.Settings.Weapons.Count;
            if (count == 0 || f.Attacking || f.Staggered || IsDead(obj)) return false;
            int target = string.IsNullOrEmpty(name) ? (f.Weapon + 1) % count : WeaponIndex(f, name!);
            if (target == f.Weapon && f.pendingWeapon < 0) return Draw(obj);
            f.queued = -1;
            if (f.Phase == MeleePhase.Sheathe) { f.pendingWeapon = target; return true; }
            if (f.Drawn || f.Phase == MeleePhase.Draw)
            {
                f.pendingWeapon = target;
                StartSheathe(f);
                return true;
            }
            Change(f, target);
            StartDraw(f);
            return true;
        }

        void Change(FighterState f, int target)
        {
            var previous = f.WeaponName;
            f.Weapon = target;
            f.Attack = -1;
            f.lastEnd = double.NegativeInfinity;
            FireOwn(f.Object, MeleeIds.OnSwitchWeapon, WeaponFilter(f.WeaponName), null,
                Args(("weapon", Value.FromText(f.WeaponName)), ("previous", Value.FromText(previous))));
        }

        void StartDraw(FighterState f)
        {
            var w = f.CurrentWeapon;
            if (w == null) return;
            if (f.Blocking) SetBlocking(f, false);
            double seconds = Math.Max(0, w.DrawSeconds);
            f.Phase = MeleePhase.Draw;
            f.PhaseStart = f.Clock;
            f.PhaseEnd = f.Clock + seconds;
            World.ShowPhase(f.Object, MeleePhase.Draw, f.Weapon, seconds, false);
            FireOwn(f.Object, MeleeIds.OnDraw, WeaponFilter(w.Name), null, Args(("weapon", Value.FromText(w.Name))));
            if (w.GrabAt <= 0) SetInHand(f, true);
            if (seconds <= 0) FinishDraw(f);
        }

        void FinishDraw(FighterState f)
        {
            SetInHand(f, true);
            f.Drawn = true;
            f.Phase = MeleePhase.Idle;
            f.PhaseStart = f.PhaseEnd = f.Clock;
            f.idleSince = f.Clock;
            World.ShowPhase(f.Object, MeleePhase.Idle, f.Attack, 0, false);
            if (f.queued >= 0)
            {
                int next = Math.Min(f.queued, f.Attacks.Count - 1);
                Start(f, next);
            }
        }

        /// <summary>Takes the weapon out at once, with no time (a guard cannot wait).</summary>
        void DrawNow(FighterState f)
        {
            f.pendingWeapon = -1;
            if (f.Phase != MeleePhase.Draw && f.CurrentWeapon is MeleeWeapon w)
                FireOwn(f.Object, MeleeIds.OnDraw, WeaponFilter(w.Name), null, Args(("weapon", Value.FromText(w.Name))));
            SetInHand(f, true);
            f.Drawn = true;
            f.Phase = MeleePhase.Idle;
            f.PhaseStart = f.PhaseEnd = f.Clock;
        }

        void StartSheathe(FighterState f)
        {
            var w = f.CurrentWeapon;
            if (w == null) return;
            if (f.Blocking) SetBlocking(f, false);
            double seconds = Math.Max(0, w.SheatheSeconds);
            f.Drawn = false;
            f.queued = -1;
            f.Phase = MeleePhase.Sheathe;
            f.PhaseStart = f.Clock;
            f.PhaseEnd = f.Clock + seconds;
            World.ShowPhase(f.Object, MeleePhase.Sheathe, f.Weapon, seconds, false);
            FireOwn(f.Object, MeleeIds.OnSheathe, WeaponFilter(w.Name), null, Args(("weapon", Value.FromText(w.Name))));
            if (w.ReleaseAt <= 0) SetInHand(f, false);
            if (seconds <= 0) FinishSheathe(f);
        }

        void FinishSheathe(FighterState f)
        {
            SetInHand(f, false);
            f.Phase = MeleePhase.Idle;
            f.PhaseStart = f.PhaseEnd = f.Clock;
            World.ShowPhase(f.Object, MeleePhase.Idle, f.Attack, 0, false);
            if (f.pendingWeapon < 0) return;
            int target = f.pendingWeapon;
            f.pendingWeapon = -1;
            Change(f, target);
            StartDraw(f);
        }

        void SetInHand(FighterState f, bool inHand)
        {
            if (f.InHand == inHand) return;
            f.InHand = inHand;
            World.ShowWeapon(f.Object, f.Weapon, inHand);
        }

        // ---- slow motion

        /// <summary>
        /// Slows a fighter's time (its phases, and its character's movement and animation) to <paramref name="scale"/>
        /// for <paramref name="seconds"/> of game time. A scale of 1 ends it.
        /// </summary>
        public void Slow(object obj, double scale, double seconds)
        {
            var f = Fighter(obj);
            scale = Clamp(scale, 0.01, 1);
            if (seconds <= 0) scale = 1;
            f.TimeScale = scale;
            f.slowUntil = host.Time + Math.Max(0, seconds);
            if (characters.TryGetCharacter(obj, out var c)) c.TimeScale = scale;
            World.ShowSlow(obj, scale);
        }

        // ---- reach

        /// <summary>True when a target is within reach and in front of the fighter for its next attack.</summary>
        public bool InReach(object obj, object target)
        {
            var f = Fighter(obj);
            var a = f.Attacks[NextIndex(f)];
            if (!World.TryGetPose(obj, out var middle, out var forward)) return false;
            foreach (var t in World.Nearby(obj, middle, a.Reach))
                if (Equals(t.Object, target) && Reaches(middle, forward, a, t.Point)) return true;
            return false;
        }

        static bool Reaches(Vec3 middle, Vec3 forward, MeleeAttack a, Vec3 point)
        {
            if (Vec3.Distance(middle, point) > a.Reach + 1e-9) return false;
            return Within(forward, point - middle, a.Arc);
        }

        /// <summary>True when a direction is within an arc (whole angle, degrees) around forward, on the ground plane.</summary>
        static bool Within(Vec3 forward, Vec3 direction, double arc)
        {
            if (arc >= 360) return true;
            var f = forward.Flat.Normalized;
            var d = direction.Flat;
            if (d.Length < 1e-6 || f == Vec3.Zero) return true;
            double cos = Vec3.Dot(f, d.Normalized);
            return cos >= Math.Cos(arc * Math.PI / 360) - 1e-9;
        }

        // ---- hits

        void Strike(FighterState f)
        {
            var a = f.Current;
            if (a == null || !World.TryGetPose(f.Object, out var middle, out var forward)) return;
            targets.Clear();
            targets.AddRange(World.Nearby(f.Object, middle, a.Reach));
            foreach (var t in targets)
            {
                if (t.Object == null || f.hit.Contains(t.Object) || !Reaches(middle, forward, a, t.Point)) continue;
                if (IsDead(t.Object)) continue;
                f.hit.Add(t.Object);
                if (Evading(t.Object))
                {
                    Happened?.Invoke(t.Object, MeleeEventKind.Evaded, f.Object);
                    FireOwn(t.Object, MeleeIds.OnEvade, _ => true, f.Object, Args(("attack", Value.FromText(a.Name)), ("perfect", Value.FromBool(false))));
                    continue;
                }
                Hit(f, a, t, middle);
                if (f.Phase != MeleePhase.Active) return;   // parried: the swing is over
            }
        }

        /// <summary>A character inside the invulnerable window of a dodge or a roll: hits miss it.</summary>
        bool Evading(object obj) => characters.TryGetCharacter(obj, out var c) && c.Invulnerable;

        void Hit(FighterState f, MeleeAttack a, MeleeTarget t, Vec3 attackerMiddle)
        {
            bool counter = f.Counter;
            double damage = Math.Max(0, a.Damage * f.Settings.DamageMultiplier * (counter ? Math.Max(0, f.Settings.CounterMultiplier) : 1));
            var stats = StatsService.Of(host);
            var direction = (t.Point - attackerMiddle).Flat.Normalized;
            if (direction == Vec3.Zero) direction = Vec3.Forward;
            bool guarded = false;
            var defender = World.IsFighter(t.Object) ? Fighter(t.Object) : null;
            if (defender != null && !counter && !a.Unblockable)
                guarded = defender.Blocking && World.TryGetPose(t.Object, out var dm, out var df) && Within(df, attackerMiddle - dm, defender.Settings.BlockArc);

            if (guarded && defender != null && defender.Clock - defender.BlockStart <= defender.Settings.ParryWindow + 1e-9)
            {
                FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, 0, blocked: true, parried: true, counter: false));
                defender.counterUntil = defender.Clock + Math.Max(0, defender.Settings.CounterWindow);
                defender.CounterTarget = f.Object;
                if (defender.parrying) { defender.parrying = false; SetBlocking(defender, false); }
                Happened?.Invoke(t.Object, MeleeEventKind.Parried, f.Object);
                FireOwn(t.Object, MeleeIds.OnParry, _ => true, f.Object, Args(("attack", Value.FromText(a.Name))));
                Stagger(f.Object, defender.Settings.ParryStagger, t.Object);
                return;
            }
            if (guarded && defender != null)
            {
                double left = damage * (100 - Clamp(defender.Settings.BlockReduction, 0, 100)) / 100;
                if (left > 0) stats.Damage(t.Object, left, f.Settings.Kind, f.Object);
                FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, left, blocked: true, parried: false, counter: false));
                Happened?.Invoke(t.Object, MeleeEventKind.Blocked, f.Object);
                FireOwn(t.Object, MeleeIds.OnBlock, _ => true, f.Object, Args(("damage", Value.FromNumber(left)), ("attack", Value.FromText(a.Name))));
                World.Push(t.Object, t.Point, direction * (a.Force * 0.25));
                return;
            }
            stats.Damage(t.Object, damage, f.Settings.Kind, f.Object);
            World.Push(t.Object, t.Point, direction * (a.Force * (counter ? 1.5 : 1)));
            FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, damage, blocked: false, parried: false, counter: counter));
            double stagger = counter ? Math.Max(a.Stagger, f.Settings.CounterStagger) : a.Stagger;
            if (defender != null && stagger > 0 && !IsDead(t.Object)) Stagger(t.Object, stagger, f.Object);
        }

        static Dictionary<string, Value> HitArgs(MeleeAttack a, double damage, bool blocked, bool parried, bool counter) =>
            Args(("damage", Value.FromNumber(damage)), ("attack", Value.FromText(a.Name)), ("blocked", Value.FromBool(blocked)),
                ("parried", Value.FromBool(parried)), ("counter", Value.FromBool(counter)));

        bool IsDead(object obj) => StatsService.Of(host).IsDead(obj);

        // ---- perfect dodges

        void OnCharacter(CharacterState c, CharacterEvent e)
        {
            if (e.Kind != CharacterEventKind.ActionStarted) return;
            var run = c.Action;
            if (run == null || run.Id != e.Action || run.Spec.InvulnerableTo <= run.Spec.InvulnerableFrom) return;
            JudgeDodge(c.Object);
        }

        /// <summary>
        /// A dodge or a roll just started: it is perfect when an attack aimed at the one dodging strikes within the
        /// window. The attackers caught slow down and a fighter that dodged gets a counter.
        /// </summary>
        void JudgeDodge(object dodger)
        {
            fighters.TryGetValue(dodger, out var df);
            if (df == null && World.IsFighter(dodger)) df = Fighter(dodger);
            var s = df?.Settings ?? Defaults;
            if (perfectReady.TryGetValue(dodger, out var readyAt) && host.Time < readyAt) return;
            if (!World.TryGetPose(dodger, out var dm, out _)) return;
            caught.Clear();
            foreach (var f in order)
            {
                if (Equals(f.Object, dodger) || (f.Phase != MeleePhase.Windup && f.Phase != MeleePhase.Active) || f.hit.Contains(dodger)) continue;
                var a = f.Current;
                if (a == null || !World.IsPresent(f.Object) || IsDead(f.Object)) continue;
                // Seconds of game time until the strike (negative: it began that long ago).
                double toStrike = f.Phase == MeleePhase.Windup ? (f.PhaseEnd - f.Clock) / Math.Max(0.01, f.TimeScale) : -(f.Clock - f.PhaseStart);
                if (toStrike > s.PerfectDodgeBefore + 1e-9 || toStrike < -s.PerfectDodgeAfter - 1e-9) continue;
                if (!World.TryGetPose(f.Object, out var am, out var af)) continue;
                // Aimed at the one dodging: within the attack's reach (and a step) and its arc.
                if (Vec3.Distance(am, dm) > a.Reach + 1 || !Within(af, dm - am, a.Arc)) continue;
                caught.Add(f);
            }
            if (caught.Count == 0) return;
            perfectReady[dodger] = host.Time + Math.Max(0, s.PerfectDodgeCooldown);
            var first = caught[0];
            if (df != null)
            {
                df.counterUntil = df.Clock + Math.Max(0, s.CounterWindow);
                df.CounterTarget = first.Object;
            }
            Happened?.Invoke(dodger, MeleeEventKind.PerfectDodge, first.Object);
            FireOwn(dodger, MeleeIds.OnPerfectDodge, _ => true, first.Object, Args(("attack", Value.FromText(first.Current?.Name ?? ""))));
            foreach (var f in caught)
            {
                // The attacks it caught miss it, however long their strike lasts.
                f.hit.Add(dodger);
                Happened?.Invoke(dodger, MeleeEventKind.Evaded, f.Object);
                FireOwn(dodger, MeleeIds.OnEvade, _ => true, f.Object, Args(("attack", Value.FromText(f.Current?.Name ?? "")), ("perfect", Value.FromBool(true))));
                if (s.SlowSeconds > 0 && s.SlowScale < 1) Slow(f.Object, s.SlowScale, s.SlowSeconds);
            }
        }

        bool ThreatNear(FighterState f)
        {
            if (f.Settings.ThreatRadius <= 0 || !World.TryGetPose(f.Object, out var middle, out _)) return false;
            foreach (var t in World.Nearby(f.Object, middle, f.Settings.ThreatRadius))
                if (t.Object != null && World.IsFighter(t.Object) && World.IsPresent(t.Object) && !IsDead(t.Object)) return true;
            return false;
        }

        // ---- tick

        void OnTicked(double dt)
        {
            // Slowed fighters lose time; slow motion ends in game time.
            foreach (var f in order)
            {
                if (f.TimeScale >= 1) continue;
                f.lag += Math.Max(0, dt) * (1 - f.TimeScale);
                if (host.Time + 1e-9 >= f.slowUntil) Slow(f.Object, 1, 0);
            }

            // The player's buttons.
            buffer.Clear();
            buffer.AddRange(World.PlayerFighters);
            foreach (var obj in buffer)
            {
                if (!World.IsPresent(obj) || !World.TryReadInput(obj, out var input)) continue;
                var f = Fighter(obj);
                bool pressed = input.Attack && !f.attackHeld;
                f.attackHeld = input.Attack;
                if (pressed) Attack(obj);
                if (input.Block && !f.Blocking && Block(obj)) f.blockByButton = true;
                else if (!input.Block && f.Blocking && f.blockByButton) StopBlocking(obj);
                bool draw = input.Draw && !f.drawHeld;
                f.drawHeld = input.Draw;
                if (draw) ToggleDrawn(f);
                bool next = input.Switch && !f.switchHeld;
                f.switchHeld = input.Switch;
                if (next) SwitchWeapon(obj);
            }

            for (int i = 0; i < order.Count; i++)
            {
                var f = order[i];
                if (!World.IsPresent(f.Object)) continue;
                if ((f.Attacking || f.Blocking) && IsDead(f.Object))
                {
                    f.queued = -1;
                    f.parrying = false;
                    if (f.Blocking) SetBlocking(f, false);
                    if (f.Attacking) Idle(f);
                    continue;
                }
                double now = Now(f);
                if (f.parrying && now >= f.parryUntil)
                {
                    // The window closed with nothing parried: the guard drops and the fighter is open for a moment.
                    f.parrying = false;
                    if (f.Blocking) SetBlocking(f, false);
                    f.lockedUntil = f.Clock + Math.Max(0, f.Settings.ParryRecovery);
                }
                if (f.CurrentWeapon is MeleeWeapon w)
                {
                    double length = Math.Max(1e-6, f.PhaseEnd - f.PhaseStart);
                    if (f.Phase == MeleePhase.Draw && !f.InHand && now >= f.PhaseStart + w.GrabAt * length) SetInHand(f, true);
                    if (f.Phase == MeleePhase.Sheathe && f.InHand && now >= f.PhaseStart + w.ReleaseAt * length) SetInHand(f, false);
                }
                int guard = 0;
                while (f.Phase != MeleePhase.Idle && Now(f) >= f.PhaseEnd && guard++ < 16) Advance(f);
                if (f.Phase == MeleePhase.Active) Strike(f);
                if (f.Phase != MeleePhase.Idle || f.Blocking) f.idleSince = f.Clock;
                else AutoSheathe(f);
            }
        }

        void ToggleDrawn(FighterState f)
        {
            if (f.Drawn || f.Phase == MeleePhase.Draw) Sheathe(f.Object);
            else Draw(f.Object);
        }

        /// <summary>Puts the weapon away after a while without using it (longer with another fighter near).</summary>
        void AutoSheathe(FighterState f)
        {
            var s = f.Settings;
            if (s.Weapons.Count == 0 || !f.Drawn || s.SheatheAfter <= 0) return;
            double idle = f.Clock - f.idleSince;
            if (idle < s.SheatheAfter) return;
            if ((s.SheatheAfterInCombat <= 0 || idle < s.SheatheAfterInCombat) && ThreatNear(f)) return;
            StartSheathe(f);
        }

        void Advance(FighterState f)
        {
            var a = f.Current;
            switch (f.Phase)
            {
                case MeleePhase.Windup:
                    f.Phase = MeleePhase.Active;
                    f.PhaseStart = f.PhaseEnd;
                    f.PhaseEnd += Math.Max(0, a?.Active ?? 0);
                    World.ShowPhase(f.Object, MeleePhase.Active, f.Attack, Math.Max(0, a?.Active ?? 0), false);
                    if (a != null) FireOwn(f.Object, MeleeIds.OnStrike, AttackFilter(a.Name), null, Args(("attack", Value.FromText(a.Name)), ("combo", Value.FromNumber(f.Attack + 1))));
                    Strike(f);   // a strike shorter than a tick still hits
                    break;
                case MeleePhase.Active:
                    Strike(f);
                    if (f.Phase != MeleePhase.Active) break;   // parried
                    if (f.queued > 0) { Start(f, f.queued); break; }
                    f.Phase = MeleePhase.Recovery;
                    f.PhaseStart = f.PhaseEnd;
                    f.PhaseEnd += Math.Max(0, a?.Recovery ?? 0);
                    World.ShowPhase(f.Object, MeleePhase.Recovery, f.Attack, Math.Max(0, a?.Recovery ?? 0), false);
                    break;
                case MeleePhase.Recovery:
                    if (f.queued >= 0) { Start(f, f.queued); break; }
                    Idle(f);
                    break;
                case MeleePhase.Stagger:
                    Idle(f);
                    break;
                case MeleePhase.Draw:
                    FinishDraw(f);
                    break;
                case MeleePhase.Sheathe:
                    FinishSheathe(f);
                    break;
            }
        }

        // ---- Character actions (Action Sets): Attack, Block, Parry, Counter, Draw, Sheathe, Switch Weapon

        /// <summary>The Melee commands Character actions can name.</summary>
        public static class Commands
        {
            public const string Attack = "attack";
            public const string Block = "block";
            public const string Parry = "parry";
            public const string Counter = "counter";
            public const string Draw = "draw";
            public const string Sheathe = "sheathe";
            public const string Switch = "switch";
        }

        bool ICharacterActionHandler.Start(CharacterState character, ActionSpec spec)
        {
            var obj = character.Object;
            if (!World.IsFighter(obj)) return false;
            var f = Fighter(obj);
            string arg = spec.Argument ?? "";
            switch (spec.Command)
            {
                case Commands.Attack: return Attack(obj, arg.Length == 0 ? null : arg) > 0;
                case Commands.Block:
                    if (!Block(obj)) return false;
                    f.blockByButton = false;
                    return true;
                case Commands.Parry: return Parry(obj);
                case Commands.Counter: return Counter(obj) > 0;
                case Commands.Draw:
                    if (spec.Toggle && (f.Drawn || f.Phase == MeleePhase.Draw) && (arg.Length == 0 || string.Equals(arg, f.WeaponName, StringComparison.OrdinalIgnoreCase)))
                        return Sheathe(obj);
                    return Draw(obj, arg.Length == 0 ? null : arg);
                case Commands.Sheathe: return Sheathe(obj);
                case Commands.Switch: return SwitchWeapon(obj, arg.Length == 0 ? null : arg);
            }
            return false;
        }

        void ICharacterActionHandler.Release(CharacterState character, ActionSpec spec)
        {
            if (spec.Command == Commands.Block && fighters.TryGetValue(character.Object, out var f) && f.Blocking && !f.parrying)
                StopBlocking(character.Object);
        }

        bool ICharacterActionHandler.IsDoing(CharacterState character, ActionSpec spec)
        {
            if (!fighters.TryGetValue(character.Object, out var f)) return false;
            return spec.Command switch
            {
                Commands.Attack => f.Attacking,
                Commands.Block => f.Blocking && !f.parrying,
                Commands.Parry => f.parrying,
                Commands.Counter => f.Attacking && f.Counter,
                Commands.Draw => f.Phase == MeleePhase.Draw,
                Commands.Sheathe => f.Phase == MeleePhase.Sheathe,
                Commands.Switch => f.pendingWeapon >= 0 || f.Phase == MeleePhase.Draw,
                _ => false,
            };
        }

        // ---- triggers

        static Dictionary<string, Value> Args(params (string Key, Value Value)[] items)
        {
            var d = new Dictionary<string, Value>();
            foreach (var (k, v) in items) d[k] = v;
            return d;
        }

        static Func<CompiledNode, bool> AttackFilter(string name) => TextFilter("attack", name);
        static Func<CompiledNode, bool> WeaponFilter(string name) => TextFilter("weapon", name);

        static Func<CompiledNode, bool> TextFilter(string param, string name) => node =>
            !node.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text || v.AsText.Length == 0 ||
            string.Equals(v.AsText, name, StringComparison.OrdinalIgnoreCase);

        void FireOwn(object obj, string trigger, Func<CompiledNode, bool> match, object? target, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), obj) && match(node), _ => new RunArgs(null, target, args));
        }

        static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }
}

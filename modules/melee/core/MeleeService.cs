using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Modules.Character;
using Strand.Modules.Stats;
using Strand.Values;
using CVec3 = Strand.Modules.Character.Vec3;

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
            Poise = settings.Poise;
            Guard = MaxGuard;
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

        /// <summary>The foe it is locked on (Select target, the target button); null without one.</summary>
        public object? Target { get; internal set; }

        /// <summary>Its poise left (see <see cref="MeleeSettings.Poise"/>).</summary>
        public double Poise { get; internal set; }

        /// <summary>Its guard left (see <see cref="MeleeSettings.Guard"/> and its shield's).</summary>
        public double Guard { get; internal set; }

        /// <summary>The shield it blocks with now: the highest-priority one that fits the weapon in hand; null for none.</summary>
        public MeleeShield? Shield
        {
            get
            {
                MeleeShield? best = null;
                foreach (var s in Settings.Shields)
                    if ((s.Weapon.Length == 0 || string.Equals(s.Weapon, WeaponName, StringComparison.OrdinalIgnoreCase)) && (best == null || s.Priority > best.Priority))
                        best = s;
                return best;
            }
        }

        /// <summary>How much guard it has when full: its shield's, else the Defense guard (0: it never breaks).</summary>
        public double MaxGuard => Shield is MeleeShield s && s.Guard > 0 ? s.Guard : Settings.Guard;

        /// <summary>Holding a button for a charged attack.</summary>
        public bool Charging => Phase == MeleePhase.Charge;

        /// <summary>How far the charge is, 0 to 1.</summary>
        public double ChargeProgress => Charging && chargeIndex >= 0 && chargeIndex < Attacks.Count
            ? Math.Min(1, (host.Time - chargeStart) / Math.Max(0.01, Attacks[chargeIndex].Charge)) : 0;

        /// <summary>The attack it is charging; null when not charging.</summary>
        public MeleeAttack? ChargingAttack => Charging && chargeIndex >= 0 && chargeIndex < Attacks.Count ? Attacks[chargeIndex] : null;

        /// <summary>Who it is executing or holding (Execute); null otherwise.</summary>
        public object? Executing => Phase == MeleePhase.Execute ? executing : null;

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
        internal bool attackHeld, drawHeld, switchHeld, heavyHeld, targetHeld, nextTargetHeld;
        internal bool blockByButton;
        internal string chargeInput = "";
        internal int chargeIndex = -1;
        internal double chargeStart;
        internal double lastHurt = double.NegativeInfinity;
        internal double lastBlockHit = double.NegativeInfinity;
        internal double blockLockedUntil = double.NegativeInfinity;
        internal double pauseUntil;
        internal bool paused;
        internal bool sweepFirst;
        internal object? executing;
        internal double executeHitAt, executeDamage, executeThrow;
        internal bool executeDone;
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

        /// <summary>Every attack that lands unblocked, after its damage and push. Other modules use it (cutting limbs, breaking objects).</summary>
        public event Action<MeleeStrike>? Struck;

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
        public int Attack(object obj, string? name = null) => Attack(obj, name, "", false);

        /// <summary>
        /// Attacks with a button: with no name, the combo's next attack for that input ("" is the attack button,
        /// "heavy" the second one), the charged one when <paramref name="charged"/>. See <see cref="Attack(object, string)"/>.
        /// </summary>
        public int Attack(object obj, string? name, string input, bool charged)
        {
            var f = Fighter(obj);
            if (f.Staggered || f.Phase == MeleePhase.Execute || IsDead(obj) || Now(f) < f.lockedUntil) return 0;
            if (f.Phase == MeleePhase.Charge) EndCharge(f);
            int index;
            bool follows;
            if (!string.IsNullOrEmpty(name))
            {
                index = f.Attacks.FindIndex(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
                if (index < 0) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} has no attack named \"{name}\"{(f.CurrentWeapon != null ? $" with its {f.WeaponName}" : "")}.");
                follows = index != 0;
            }
            else
            {
                (index, follows) = Next(f, input ?? "", charged);
                if (index < 0) return 0;
            }
            // The input buffer: too early a press during an attack is lost.
            if (f.Attacking && f.Settings.InputBuffer > 0 && UntilChain(f) > f.Settings.InputBuffer + 1e-9) return 0;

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
                if (follows && f.Phase != MeleePhase.Active && CanCut(f)) { Start(f, index); return f.Swings; }
                f.queued = index;
                return f.Swings + 1;
            }
            Start(f, index);
            return f.Swings;
        }

        /// <summary>The combo's next attack (attack button, tapped): see <see cref="Next"/>.</summary>
        int NextIndex(FighterState f) => Math.Max(0, Next(f, "", false).Index);

        /// <summary>
        /// The attack a button press starts, and whether it goes on from the current one. A combo tree (attacks that
        /// name the one they follow) goes along its branches; otherwise the attacks of the input follow each other in
        /// order, back to the first after the last or when the combo window closes. -1: none fits.
        /// </summary>
        (int Index, bool Follows) Next(FighterState f, string input, bool charged)
        {
            var list = f.Attacks;
            int count = list.Count;
            bool continuing = f.Attack >= 0 && f.Attack < count && (f.Attacking || Now(f) - f.lastEnd <= f.Settings.ComboWindow);
            bool tree = false;
            foreach (var a in list) if (!string.IsNullOrEmpty(a.After)) { tree = true; break; }
            bool Fits(int i)
            {
                var a = list[i];
                return string.Equals(a.Input ?? "", input, StringComparison.OrdinalIgnoreCase) && (charged ? a.Charge > 0 : a.Charge <= 0) && Allowed(f, a);
            }
            if (!tree)
            {
                int first = -1;
                for (int i = 0; i < count && first < 0; i++) if (Fits(i)) first = i;
                if (first < 0 || !continuing) return (first, false);
                for (int k = 1; k <= count; k++)
                {
                    int i = (f.Attack + k) % count;
                    if (Fits(i)) return (i, i != first);
                }
                return (first, false);
            }
            if (continuing)
            {
                string current = list[f.Attack].Name;
                for (int i = 0; i < count; i++) if (Fits(i) && string.Equals(list[i].After, current, StringComparison.OrdinalIgnoreCase)) return (i, true);
                for (int i = 0; i < count; i++) if (Fits(i) && list[i].After == "*") return (i, true);
            }
            for (int i = 0; i < count; i++) if (Fits(i) && string.IsNullOrEmpty(list[i].After)) return (i, false);
            return (-1, false);
        }

        /// <summary>The attack's condition holds (a formula over the fighter's stats, its target as target).</summary>
        bool Allowed(FighterState f, MeleeAttack a) =>
            string.IsNullOrWhiteSpace(a.Condition) || StatsService.Of(host).Evaluate(a.Condition, f.Object, f.Target) != 0;

        /// <summary>Seconds of fighter time until the current attack can go on to the next (the end of its strike).</summary>
        static double UntilChain(FighterState f)
        {
            double now = Now(f);
            return f.Phase switch
            {
                MeleePhase.Windup => f.PhaseEnd - now + Math.Max(0, f.Current?.Active ?? 0),
                MeleePhase.Active => f.PhaseEnd - now,
                _ => 0,
            };
        }

        /// <summary>The current phase of the attack can be cut short (see <see cref="MeleeAttack.Cancel"/>).</summary>
        static bool CanCut(FighterState f)
        {
            var cancel = f.Current?.Cancel ?? MeleeCancel.Recovery;
            return f.Phase switch
            {
                MeleePhase.Windup => (cancel & MeleeCancel.Windup) != 0,
                MeleePhase.Active => (cancel & MeleeCancel.Active) != 0,
                MeleePhase.Recovery => (cancel & MeleeCancel.Recovery) != 0,
                _ => true,
            };
        }

        /// <summary>Ends an attack before its time (a block, a dodge, the next attack): On Attack End, interrupted.</summary>
        void Cut(FighterState f)
        {
            var a = f.Current;
            f.queued = -1;
            f.lastEnd = f.Clock;
            f.Counter = false;
            f.Phase = MeleePhase.Idle;
            f.PhaseStart = f.PhaseEnd = f.Clock;
            if (a != null) FireOwn(f.Object, MeleeIds.OnAttackEnd, AttackFilter(a.Name), null, Args(("attack", Value.FromText(a.Name)), ("interrupted", Value.FromBool(true))));
        }

        // ---- charged attacks

        bool CanCharge(FighterState f, string input) =>
            f.Drawn && (f.Phase == MeleePhase.Idle || (f.Phase == MeleePhase.Recovery && CanCut(f))) && !f.Blocking &&
            !IsDead(f.Object) && Now(f) >= f.lockedUntil && Next(f, input, true).Index >= 0;

        void BeginCharge(FighterState f, string input)
        {
            int index = Next(f, input, true).Index;
            if (f.Phase == MeleePhase.Recovery) Cut(f);
            f.chargeInput = input;
            f.chargeIndex = index;
            f.chargeStart = host.Time;
            f.Phase = MeleePhase.Charge;
            f.PhaseStart = f.Clock;
            f.PhaseEnd = double.PositiveInfinity;
            var a = f.Attacks[index];
            World.ShowPhase(f.Object, MeleePhase.Charge, index, a.Charge, false);
            FireOwn(f.Object, MeleeIds.OnCharge, AttackFilter(a.Name), null, Args(("attack", Value.FromText(a.Name)), ("seconds", Value.FromNumber(a.Charge))));
        }

        void EndCharge(FighterState f)
        {
            f.Phase = MeleePhase.Idle;
            f.PhaseStart = f.PhaseEnd = f.Clock;
            World.ShowPhase(f.Object, MeleePhase.Idle, f.Attack, 0, f.Blocking);
        }

        /// <summary>
        /// One attack button this tick: a press attacks, or starts charging when a charged attack fits; held long
        /// enough, the charged attack goes; let go early, the tapped one.
        /// </summary>
        void Button(FighterState f, string input, bool down, ref bool held)
        {
            bool pressed = down && !held;
            bool released = !down && held;
            held = down;
            if (pressed)
            {
                if (f.Phase != MeleePhase.Charge && CanCharge(f, input)) BeginCharge(f, input);
                else Attack(f.Object, null, input, false);
                return;
            }
            if (f.Phase != MeleePhase.Charge || f.chargeInput != input) return;
            if (released)
            {
                EndCharge(f);
                Attack(f.Object, null, input, false);
            }
            else if (f.chargeIndex >= 0 && f.chargeIndex < f.Attacks.Count && host.Time - f.chargeStart >= f.Attacks[f.chargeIndex].Charge)
            {
                int index = f.chargeIndex;
                f.Phase = MeleePhase.Idle;
                Start(f, index);
            }
        }

        /// <summary>
        /// Starts charging an attack of an input (as holding its button would); <see cref="ReleaseCharge"/> lets it go.
        /// False when no charged attack of that input fits now.
        /// </summary>
        public bool Charge(object obj, string input)
        {
            var f = Fighter(obj);
            if (f.Phase == MeleePhase.Charge || !CanCharge(f, input ?? "")) return false;
            BeginCharge(f, input ?? "");
            return true;
        }

        /// <summary>Lets go of a charge: the charged attack when it is full, the tapped one before. Returns the attack's number, or 0.</summary>
        public int ReleaseCharge(object obj)
        {
            var f = Fighter(obj);
            if (f.Phase != MeleePhase.Charge) return 0;
            int index = f.chargeIndex;
            bool full = index >= 0 && index < f.Attacks.Count && host.Time - f.chargeStart >= f.Attacks[index].Charge - 1e-9;
            EndCharge(f);
            if (full) { Start(f, index); return f.Swings; }
            return Attack(f.Object, null, f.chargeInput, false);
        }

        void Start(FighterState f, int index)
        {
            if (f.Attacking && f.Current is MeleeAttack previous)
                FireOwn(f.Object, MeleeIds.OnAttackEnd, AttackFilter(previous.Name), null,
                    Args(("attack", Value.FromText(previous.Name)), ("interrupted", Value.FromBool(f.Phase == MeleePhase.Windup))));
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
            Aim(f, a);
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
            if (f.Attacking) Cut(f);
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
            if (f.Attacking)
            {
                f.lastEnd = f.Clock;
                if (f.Current is MeleeAttack a)
                    FireOwn(f.Object, MeleeIds.OnAttackEnd, AttackFilter(a.Name), null, Args(("attack", Value.FromText(a.Name)), ("interrupted", Value.FromBool(false))));
            }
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
            if (f.Blocking || f.Staggered || f.Phase == MeleePhase.Execute || IsDead(obj) || Now(f) < f.lockedUntil || Now(f) < f.blockLockedUntil) return false;
            if (f.Attacking)
            {
                if (!CanCut(f)) return false;
                Cut(f);
            }
            if (f.Phase == MeleePhase.Charge) EndCharge(f);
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
            f.parryUntil = f.Clock + Math.Max(0, f.Shield?.ParryWindow ?? f.Settings.ParryWindow);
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
            bool swept = a.Sweep && World.TrySweep(f.Object, f.sweepFirst, targets);
            f.sweepFirst = false;
            if (!swept) targets.AddRange(World.Nearby(f.Object, middle, a.Reach));
            foreach (var t in targets)
            {
                if (t.Object == null || Equals(t.Object, f.Object) || f.hit.Contains(t.Object) || (!swept && !Reaches(middle, forward, a, t.Point))) continue;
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
            var shield = defender?.Shield;
            if (defender != null && !counter && !a.Unblockable)
                guarded = defender.Blocking && World.TryGetPose(t.Object, out var dm, out var df) && Within(df, attackerMiddle - dm, shield?.BlockArc ?? defender.Settings.BlockArc);

            double parryWindow = shield?.ParryWindow ?? defender?.Settings.ParryWindow ?? 0;
            if (guarded && defender != null && a.Parryable && defender.Clock - defender.BlockStart <= parryWindow + 1e-9)
            {
                FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, 0, blocked: true, parried: true, counter: false));
                defender.counterUntil = defender.Clock + Math.Max(0, defender.Settings.CounterWindow);
                defender.CounterTarget = f.Object;
                if (defender.parrying) { defender.parrying = false; SetBlocking(defender, false); }
                Happened?.Invoke(t.Object, MeleeEventKind.Parried, f.Object);
                FireOwn(t.Object, MeleeIds.OnParry, _ => true, f.Object, Args(("attack", Value.FromText(a.Name))));
                Stagger(f.Object, shield?.ParryStagger ?? defender.Settings.ParryStagger, t.Object);
                return;
            }
            if (guarded && defender != null)
            {
                double left = damage * (100 - Clamp(shield?.BlockReduction ?? defender.Settings.BlockReduction, 0, 100)) / 100;
                if (left > 0) stats.Damage(t.Object, left, f.Settings.Kind, f.Object);
                FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, left, blocked: true, parried: false, counter: false));
                Happened?.Invoke(t.Object, MeleeEventKind.Blocked, f.Object);
                FireOwn(t.Object, MeleeIds.OnBlock, _ => true, f.Object, Args(("damage", Value.FromNumber(left)), ("attack", Value.FromText(a.Name))));
                World.Push(t.Object, t.Point, direction * (a.Force * 0.25));
                if (shield != null && shield.Push > 0 && characters.TryGetCharacter(f.Object, out _)) characters.Knock(f.Object, C(direction * -shield.Push));
                defender.lastBlockHit = defender.Clock;
                if (defender.MaxGuard > 0)
                {
                    defender.Guard -= Math.Max(0, a.GuardDamage);
                    if (defender.Guard <= 1e-9) BreakGuard(defender, f.Object);
                }
                if (a.HitPause > 0) Pause(f, a.HitPause * 0.5);
                return;
            }
            stats.Damage(t.Object, damage, f.Settings.Kind, f.Object);
            double force = a.Force * (counter ? 1.5 : 1);
            World.Push(t.Object, t.Point, direction * force);
            Struck?.Invoke(new MeleeStrike(f.Object, t.Object, t.Point, direction, damage, force, a.Name));
            FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, damage, blocked: false, parried: false, counter: counter));

            // The reaction: from which side, and how hard.
            string side = SideOf(t.Object, attackerMiddle);
            bool heavy = force >= (defender?.Settings.HeavyForce ?? Defaults.HeavyForce);
            if (a.HitPause > 0)
            {
                Pause(f, a.HitPause);
                if (defender != null) Pause(defender, a.HitPause);
            }

            double stagger = counter ? Math.Max(a.Stagger, f.Settings.CounterStagger) : a.Stagger;
            if (defender != null && !IsDead(t.Object))
            {
                defender.lastHurt = defender.Clock;
                if (defender.Settings.Poise > 0 && !counter)
                {
                    // Armor: it holds until its poise breaks.
                    defender.Poise -= Math.Max(0, a.PoiseDamage);
                    if (defender.Poise > 1e-9) stagger = 0;
                    else
                    {
                        defender.Poise = defender.Settings.Poise;
                        heavy = true;
                        FireOwn(t.Object, MeleeIds.OnPoiseBreak, _ => true, f.Object, Args(("attack", Value.FromText(a.Name))));
                    }
                }
            }
            if (!IsDead(t.Object))
            {
                World.ShowHurt(t.Object, side, heavy);
                FireOwn(t.Object, MeleeIds.OnHurt, _ => true, f.Object, Args(("side", Value.FromText(side)), ("heavy", Value.FromBool(heavy)),
                    ("damage", Value.FromNumber(damage)), ("attack", Value.FromText(a.Name)), ("staggered", Value.FromBool(defender != null && stagger > 0))));
            }
            if (defender != null && stagger > 0 && !IsDead(t.Object)) Stagger(t.Object, stagger, f.Object);
        }

        static CVec3 C(Vec3 v) => new CVec3(v.X, v.Y, v.Z);
        static Vec3 M(CVec3 v) => new Vec3(v.X, v.Y, v.Z);

        /// <summary>The side of an object a point is on: front, back, left or right.</summary>
        string SideOf(object obj, Vec3 from)
        {
            if (!World.TryGetPose(obj, out var middle, out var forward)) return "front";
            var to = (from - middle).Flat;
            var fw = forward.Flat.Normalized;
            if (to.Length < 1e-6 || fw == Vec3.Zero) return "front";
            to = to.Normalized;
            double ahead = Vec3.Dot(fw, to);
            if (ahead >= 0.7071) return "front";
            if (ahead <= -0.7071) return "back";
            return Vec3.Dot(RightOf(fw), to) >= 0 ? "right" : "left";
        }

        /// <summary>The right of a flat forward, y up.</summary>
        static Vec3 RightOf(Vec3 forward) => new Vec3(forward.Z, 0, -forward.X);

        /// <summary>Its guard broke: it is staggered and cannot block until its shield's cooldown is over.</summary>
        void BreakGuard(FighterState f, object attacker)
        {
            f.Guard = 0;
            double cooldown = f.Shield?.Cooldown ?? f.Settings.GuardBreakStagger;
            f.blockLockedUntil = f.Clock + Math.Max(cooldown, f.Settings.GuardBreakStagger);
            Stagger(f.Object, f.Settings.GuardBreakStagger, attacker);
            Happened?.Invoke(f.Object, MeleeEventKind.GuardBroken, attacker);
            FireOwn(f.Object, MeleeIds.OnGuardBreak, _ => true, attacker, Args(("seconds", Value.FromNumber(f.Settings.GuardBreakStagger))));
        }

        /// <summary>A hit pause: the fighter's time stops for a moment (its animation and movement too).</summary>
        void Pause(FighterState f, double seconds)
        {
            f.pauseUntil = Math.Max(f.pauseUntil, host.Time + seconds);
            if (f.paused) return;
            f.paused = true;
            ShowScale(f, 0.02);
        }

        void ShowScale(FighterState f, double scale)
        {
            if (characters.TryGetCharacter(f.Object, out var c)) c.TimeScale = scale;
            World.ShowSlow(f.Object, scale);
        }

        // ---- targets

        /// <summary>Foes it can pick: fighters and objects with stats within its target radius, alive, nearest first.</summary>
        List<object> Candidates(FighterState f, double radius)
        {
            var list = new List<object>();
            if (!World.TryGetPose(f.Object, out var middle, out _)) return list;
            var stats = StatsService.Of(host);
            var near = new List<(object Obj, double Distance)>();
            foreach (var t in World.Nearby(f.Object, middle, radius))
            {
                if (t.Object == null || Equals(t.Object, f.Object) || !World.IsPresent(t.Object) || IsDead(t.Object)) continue;
                if (!World.IsFighter(t.Object) && !stats.TryGetBlock(t.Object, out _)) continue;
                if (near.Exists(n => Equals(n.Obj, t.Object))) continue;
                var at = World.TryGetPose(t.Object, out var m, out _) ? m : t.Point;
                near.Add((t.Object, Vec3.Distance(middle, at)));
            }
            near.Sort((x, y) => x.Distance.CompareTo(y.Distance));
            foreach (var n in near) list.Add(n.Obj);
            return list;
        }

        /// <summary>
        /// Picks a target: "nearest", "next" or "previous" (left to right around the fighter), "direction" (the one
        /// closest to <paramref name="direction"/>, else its forward), "object" (<paramref name="specific"/>) or "clear".
        /// Returns it (null: none).
        /// </summary>
        public object? SelectTarget(object obj, string mode, object? specific = null, Vec3? direction = null)
        {
            var f = Fighter(obj);
            switch (mode)
            {
                case "clear": SetTarget(f, null); return null;
                case "object": SetTarget(f, specific); return specific;
            }
            var list = Candidates(f, f.Settings.TargetRadius);
            if (list.Count == 0) { SetTarget(f, null); return null; }
            if (mode == "nearest") { SetTarget(f, list[0]); return list[0]; }
            World.TryGetPose(obj, out var middle, out var forward);
            var fw = forward.Flat.Normalized;
            if (mode == "direction")
            {
                var want = (direction ?? fw).Flat.Normalized;
                object? best = null;
                double bestDot = double.MinValue;
                foreach (var o in list)
                {
                    if (!World.TryGetPose(o, out var m, out _)) continue;
                    double dot = Vec3.Dot(want, (m - middle).Flat.Normalized);
                    if (dot > bestDot) { bestDot = dot; best = o; }
                }
                SetTarget(f, best);
                return best;
            }
            // Left to right, as seen from behind the fighter.
            var right = RightOf(fw);
            double Bearing(object o) => World.TryGetPose(o, out var m, out _) ? Math.Atan2(Vec3.Dot(right, (m - middle).Flat), Vec3.Dot(fw, (m - middle).Flat)) : 0;
            list.Sort((x, y) => Bearing(x).CompareTo(Bearing(y)));
            int at = f.Target == null ? -1 : list.FindIndex(o => Equals(o, f.Target));
            int step = mode == "previous" ? -1 : 1;
            int next = at < 0 ? 0 : ((at + step) % list.Count + list.Count) % list.Count;
            SetTarget(f, list[next]);
            return list[next];
        }

        void SetTarget(FighterState f, object? target)
        {
            if (Equals(f.Target, target)) return;
            f.Target = target;
            FireOwn(f.Object, MeleeIds.OnTargetChange, _ => true, target, Args(("locked", Value.FromBool(target != null))));
        }

        /// <summary>An attack starts: it turns toward its target (or the nearest foe in reach) and steps in (lunge).</summary>
        void Aim(FighterState f, MeleeAttack a)
        {
            if (!World.TryGetPose(f.Object, out var middle, out var forward)) return;
            object? target = f.Target;
            if (target == null && (f.Settings.FaceTarget || a.Lunge > 0))
            {
                var near = Candidates(f, a.Reach + Math.Max(0, a.Lunge) + 0.5);
                if (near.Count > 0) target = near[0];
            }
            var toward = forward.Flat.Normalized;
            double distance = 0;
            if (target != null && World.TryGetPose(target, out var tm, out _) && (tm - middle).Flat.Length > 1e-3)
            {
                toward = (tm - middle).Flat.Normalized;
                distance = (tm - middle).Flat.Length;
                if (f.Settings.FaceTarget && characters.TryGetCharacter(f.Object, out var c))
                {
                    c.FaceGoal = C(toward);
                    characters.World.Face(f.Object, C(toward));
                }
            }
            if (a.Lunge <= 0 || a.RootMotion || toward == Vec3.Zero || !characters.TryGetCharacter(f.Object, out var mover)) return;
            // A swept blade has to reach the body itself, so it closes in nearer than a reach check needs.
            double stop = a.Sweep ? Math.Min(1.0, a.Reach * 0.6) : a.Reach * 0.6;
            double meters = target != null ? Math.Min(a.Lunge, Math.Max(0, distance - stop)) : a.Lunge;
            if (meters > 0.05) mover.Dash(C(toward), meters, Math.Max(0.08, a.Windup));
        }

        // ---- executions and grabs

        /// <summary>True when a target is open to an execution: a staggered fighter (a broken guard or poise too), or anything with stats that is not a fighter.</summary>
        public bool IsOpen(object target) =>
            World.IsFighter(target) ? Fighter(target).Staggered : StatsService.Of(host).TryGetBlock(target, out _);

        /// <summary>The foe it would execute now: its target when open and within <paramref name="meters"/>, else the nearest open one. Null: none.</summary>
        public object? Opening(object obj, double meters = 2.5)
        {
            var f = Fighter(obj);
            if (f.Target != null && World.IsPresent(f.Target) && !IsDead(f.Target) && IsOpen(f.Target) && Near(f, f.Target, meters)) return f.Target;
            foreach (var o in Candidates(f, meters)) if (IsOpen(o)) return o;
            return null;
        }

        /// <summary>
        /// An execution (or, with no damage and a throw, a grab): the fighter takes hold of a target in front of it, both
        /// play their parts for <paramref name="seconds"/>, the damage lands at <paramref name="hitAt"/> seconds and the
        /// target is thrown at the end. False when it cannot now: busy, dead, too far, or (with <paramref name="needsOpening"/>)
        /// the target is not open.
        /// </summary>
        public bool Execute(object obj, object target, double damage, double seconds, double hitAt, double distance, double throwForce, bool needsOpening)
        {
            var f = Fighter(obj);
            // An attack in a window it can be cut in (its recovery, by default) gives way to the execution.
            if (target == null || Equals(target, obj) || (f.Attacking && f.Phase != MeleePhase.Recovery) || (f.Attacking && !CanCut(f)) ||
                f.Staggered || f.Phase == MeleePhase.Execute || IsDead(obj) || IsDead(target)) return false;
            if (needsOpening && !IsOpen(target)) return false;
            if (!World.TryGetPose(obj, out var am, out var af) || !World.TryGetPose(target, out var tm, out _)) return false;
            if (Vec3.FlatDistance(am, tm) > Math.Max(2.5, distance + 1.5)) return false;
            if (f.Attacking) { Cut(f); World.ShowPhase(obj, MeleePhase.Idle, f.Attack, 0, f.Blocking); }
            if (f.Blocking) SetBlocking(f, false);
            if (f.Phase == MeleePhase.Charge) EndCharge(f);
            var toward = (tm - am).Flat.Normalized;
            if (toward == Vec3.Zero) toward = af.Flat.Normalized;
            seconds = Math.Max(0.1, seconds);
            if (characters.TryGetCharacter(obj, out var me))
            {
                me.FaceGoal = C(toward);
                characters.World.Face(obj, C(toward));
            }
            if (characters.TryGetCharacter(target, out _) && characters.World.TryGetPosition(obj, out var feet))
                characters.Teleport(target, feet + C(toward * distance), C(-toward));
            if (World.IsFighter(target)) Stagger(target, seconds, obj);
            f.executing = target;
            f.executeHitAt = f.Clock + Clamp(hitAt, 0, seconds);
            f.executeDamage = Math.Max(0, damage);
            f.executeThrow = Math.Max(0, throwForce);
            f.executeDone = false;
            f.queued = -1;
            f.Phase = MeleePhase.Execute;
            f.PhaseStart = f.Clock;
            f.PhaseEnd = f.Clock + seconds;
            World.ShowPhase(obj, MeleePhase.Execute, f.Attack, seconds, false);
            World.ShowExecution(obj, target, seconds);
            FireOwn(obj, MeleeIds.OnExecute, _ => true, target, Args(("damage", Value.FromNumber(f.executeDamage)), ("seconds", Value.FromNumber(seconds))));
            return true;
        }

        /// <summary>The execution's moment: the damage lands and, for a grab, the target is thrown.</summary>
        void Land(FighterState f)
        {
            f.executeDone = true;
            var target = f.executing;
            if (target == null || !World.IsPresent(target) || !World.TryGetPose(f.Object, out var am, out var af)) return;
            World.TryGetPose(target, out var tm, out _);
            var toward = (tm - am).Flat.Normalized;
            if (toward == Vec3.Zero) toward = af.Flat.Normalized;
            if (f.executeDamage > 0)
            {
                StatsService.Of(host).Damage(target, f.executeDamage, f.Settings.Kind, f.Object);
                Struck?.Invoke(new MeleeStrike(f.Object, target, tm, toward, f.executeDamage, Math.Max(1, f.executeThrow), "Execution"));
                if (!IsDead(target)) World.ShowHurt(target, SideOf(target, am), true);
            }
            if (f.executeThrow > 0)
            {
                if (characters.TryGetCharacter(target, out _)) characters.Knock(target, C(toward * f.executeThrow + new Vec3(0, f.executeThrow * 0.4, 0)));
                else World.Push(target, tm, toward * f.executeThrow);
            }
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
            // A dodge cuts the dodger's attack short where its cancel windows allow, and any charge.
            if (fighters.TryGetValue(c.Object, out var own))
            {
                if (own.Attacking && CanCut(own)) { Cut(own); World.ShowPhase(own.Object, MeleePhase.Idle, own.Attack, 0, own.Blocking); }
                else if (own.Phase == MeleePhase.Charge) EndCharge(own);
            }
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
                if (f.paused)
                {
                    // A hit pause: its clock stands still.
                    f.lag += Math.Max(0, dt) * f.TimeScale;
                    if (host.Time + 1e-9 >= f.pauseUntil) { f.paused = false; ShowScale(f, f.TimeScale); }
                }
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
                Button(f, "", input.Attack, ref f.attackHeld);
                Button(f, "heavy", input.Heavy, ref f.heavyHeld);
                bool lockOn = input.Target && !f.targetHeld;
                f.targetHeld = input.Target;
                if (lockOn) SelectTarget(obj, f.Target == null ? "nearest" : "clear");
                bool cycle = input.NextTarget && !f.nextTargetHeld;
                f.nextTargetHeld = input.NextTarget;
                if (cycle) SelectTarget(obj, "next");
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
                // A target that is gone, dead or far is let go.
                if (f.Target != null && (!World.IsPresent(f.Target) || IsDead(f.Target) || !Near(f, f.Target, f.Settings.TargetRadius * 1.5))) SetTarget(f, null);
                // Poise and guard come back after a while.
                double step = Math.Max(0, dt) * f.TimeScale * (f.paused ? 0 : 1);
                if (f.Settings.Poise > 0 && f.Poise < f.Settings.Poise && f.Clock - f.lastHurt >= f.Settings.PoiseDelay)
                    f.Poise = Math.Min(f.Settings.Poise, f.Poise + f.Settings.PoiseRecovery * step);
                double maxGuard = f.MaxGuard;
                if (f.Guard > maxGuard) f.Guard = maxGuard;
                else if (maxGuard > 0 && f.Guard < maxGuard && f.Clock - f.lastBlockHit >= f.Settings.GuardDelay && f.Clock >= f.blockLockedUntil)
                    f.Guard = Math.Min(maxGuard, f.Guard + f.Settings.GuardRecovery * step);
                if (f.Phase == MeleePhase.Execute && !f.executeDone && now >= f.executeHitAt) Land(f);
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
                    f.sweepFirst = true;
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
                case MeleePhase.Execute:
                    if (!f.executeDone) Land(f);
                    f.executing = null;
                    Idle(f);
                    break;
            }
        }

        bool Near(FighterState f, object other, double meters) =>
            World.TryGetPose(f.Object, out var a, out _) && World.TryGetPose(other, out var b, out _) && Vec3.Distance(a, b) <= meters;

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

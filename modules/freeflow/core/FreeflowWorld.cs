using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Freeflow
{
    /// <summary>The buttons of a freeflow fighter this tick (pressed this tick, not held).</summary>
    public readonly struct FreeflowInput
    {
        public FreeflowInput(bool strike, bool counter, bool evade, bool stun, bool takedown)
        {
            Strike = strike;
            Counter = counter;
            Evade = evade;
            Stun = stun;
            Takedown = takedown;
        }

        public bool Strike { get; }
        public bool Counter { get; }
        public bool Evade { get; }
        public bool Stun { get; }
        public bool Takedown { get; }

        public FreeflowAction Action => FreeflowRules.Pick(Strike, Counter, Evade, Stun, Takedown);
    }

    /// <summary>
    /// What the Freeflow module needs from an engine: who fights, positions, moving and placing bodies, and
    /// playing their animations. Every method takes the engine's own objects.
    /// </summary>
    public interface IFreeflowWorld
    {
        bool IsPresent(object obj);

        /// <summary>True when the object is a freeflow fighter (a Strand Freeflow Fighter).</summary>
        bool IsFighter(object obj);

        bool IsEnemy(object obj);
        bool IsFight(object obj);

        FreeflowSettings SettingsOf(object fighter);
        FreeflowEnemySettings EnemySettingsOf(object enemy);
        FreeflowFightSettings FightSettingsOf(object fight);

        /// <summary>The fights in the world (Freeflow Directors).</summary>
        void Fights(List<object> into);

        /// <summary>The enemies of a fight (dead ones too, while they are present).</summary>
        void EnemiesOf(object fight, List<object> into);

        /// <summary>The fighter of a fight (null: none yet).</summary>
        object? FighterOf(object fight);

        /// <summary>The buttons the player pressed this tick for a fighter of their own. False: none.</summary>
        bool TryReadInput(object fighter, out FreeflowInput input);

        bool TryGetPose(object obj, out Vec3 position, out Vec3 forward);

        /// <summary>Where an enemy's body is on the ground (its hips, which a stagger carries away from the root).</summary>
        Vec3 BodyOf(object enemy);

        /// <summary>Puts a body at a position, with no collision (glides, evades).</summary>
        void Place(object obj, Vec3 position);

        /// <summary>Walks an enemy by a delta, with collision and gravity.</summary>
        void Move(object enemy, Vec3 delta, double dt);

        void Face(object obj, Vec3 forward);

        /// <summary>Where a glide from <paramref name="from"/> to <paramref name="to"/> must stop short of walls.</summary>
        Vec3 ClampGlide(object fighter, Vec3 from, Vec3 to);

        /// <summary>Plays an Animator state from a second of its clip, at a speed, with a cross-fade (seconds).</summary>
        void Play(object obj, string state, double from, double speed, double fade);

        /// <summary>An enemy walks: local sideways and forward speed in walking units (1 = walk, 2.5 = run).</summary>
        void ShowMove(object enemy, double x, double y);

        /// <summary>An enemy's attack warning: on, off, and whether the fighter is close enough to counter it.</summary>
        void ShowTelegraph(object enemy, bool on, bool counterable);

        /// <summary>The pace an object's animations play at (enemies slowed by a perfect dodge).</summary>
        void ShowTimeScale(object obj, double scale);

        /// <summary>A blow landed (effects, camera shake): who hit, who was hit, the point and kind, the combo after it.</summary>
        void ShowHit(object attacker, object target, Vec3 point, HitKind kind, int combo);

        /// <summary>Lets the fighter go through an enemy (while it glides or the enemy lies down) or not.</summary>
        void Ghost(object enemy, object fighter, bool on);
    }

    /// <summary>
    /// A world of plain objects for tests and simulations: bodies on a flat floor, no walls, every animation
    /// played recorded.
    /// </summary>
    public sealed class SimpleFreeflowWorld : IFreeflowWorld
    {
        public sealed class Body
        {
            public Vec3 Position { get; set; }
            public Vec3 Forward { get; set; } = Vec3.Forward;
            public bool Present { get; set; } = true;
            public string State { get; set; } = "";
            public double Speed { get; set; } = 1;
            public bool Telegraph { get; set; }
            public double TimeScale { get; set; } = 1;
            public List<string> Played { get; } = new List<string>();
        }

        public sealed class Fight
        {
            public FreeflowFightSettings Settings { get; set; } = new FreeflowFightSettings();
            public object? Fighter { get; set; }
            public List<object> Enemies { get; } = new List<object>();
        }

        public Dictionary<object, Body> Bodies { get; } = new Dictionary<object, Body>();
        public Dictionary<object, FreeflowSettings> FighterSettings { get; } = new Dictionary<object, FreeflowSettings>();
        public Dictionary<object, FreeflowEnemySettings> EnemySettings { get; } = new Dictionary<object, FreeflowEnemySettings>();
        public Dictionary<object, Fight> FightsByObject { get; } = new Dictionary<object, Fight>();
        public Dictionary<object, FreeflowInput> Inputs { get; } = new Dictionary<object, FreeflowInput>();
        public List<string> Hits { get; } = new List<string>();

        /// <summary>The Character module's world, for characters that are fighters (their position lives there).</summary>
        public SimpleCharacterWorld? Characters { get; set; }

        public Body AddFighter(object obj, Vec3 position, FreeflowSettings? settings = null)
        {
            FighterSettings[obj] = settings ?? new FreeflowSettings();
            return BodyOf(obj, position);
        }

        public Body AddEnemy(object obj, Vec3 position, FreeflowEnemySettings? settings = null)
        {
            EnemySettings[obj] = settings ?? new FreeflowEnemySettings();
            var body = BodyOf(obj, position);
            body.Forward = Vec3.Forward;
            return body;
        }

        public Fight AddFight(object obj, object? fighter, params object[] enemies)
        {
            var fight = new Fight { Fighter = fighter };
            fight.Enemies.AddRange(enemies);
            FightsByObject[obj] = fight;
            return fight;
        }

        Body BodyOf(object obj, Vec3 position)
        {
            if (!Bodies.TryGetValue(obj, out var body)) Bodies[obj] = body = new Body();
            body.Position = position;
            if (Characters != null && Characters.Bodies.TryGetValue(obj, out var c)) c.Position = position;
            return body;
        }

        public bool IsPresent(object obj) => Bodies.TryGetValue(obj, out var b) ? b.Present : FightsByObject.ContainsKey(obj);
        public bool IsFighter(object obj) => FighterSettings.ContainsKey(obj);
        public bool IsEnemy(object obj) => EnemySettings.ContainsKey(obj);
        public bool IsFight(object obj) => FightsByObject.ContainsKey(obj);
        public FreeflowSettings SettingsOf(object fighter) => FighterSettings.TryGetValue(fighter, out var s) ? s : new FreeflowSettings();
        public FreeflowEnemySettings EnemySettingsOf(object enemy) => EnemySettings.TryGetValue(enemy, out var s) ? s : new FreeflowEnemySettings();
        public FreeflowFightSettings FightSettingsOf(object fight) => FightsByObject.TryGetValue(fight, out var f) ? f.Settings : new FreeflowFightSettings();

        public void Fights(List<object> into) => into.AddRange(FightsByObject.Keys);

        public void EnemiesOf(object fight, List<object> into)
        {
            if (FightsByObject.TryGetValue(fight, out var f)) into.AddRange(f.Enemies);
        }

        public object? FighterOf(object fight) => FightsByObject.TryGetValue(fight, out var f) ? f.Fighter : null;

        /// <summary>Presses a button for one tick.</summary>
        public void Press(object fighter, FreeflowAction action) =>
            Inputs[fighter] = new FreeflowInput(action == FreeflowAction.Strike, action == FreeflowAction.Counter, action == FreeflowAction.Evade,
                action == FreeflowAction.Stun, action == FreeflowAction.Takedown);

        public bool TryReadInput(object fighter, out FreeflowInput input)
        {
            if (!Inputs.TryGetValue(fighter, out input)) return false;
            Inputs.Remove(fighter);
            return true;
        }

        public bool TryGetPose(object obj, out Vec3 position, out Vec3 forward)
        {
            if (Characters != null && Characters.Bodies.TryGetValue(obj, out var c))
            {
                position = c.Position;
                forward = c.Forward;
                return true;
            }
            if (Bodies.TryGetValue(obj, out var b))
            {
                position = b.Position;
                forward = b.Forward;
                return true;
            }
            position = Vec3.Zero;
            forward = Vec3.Forward;
            return false;
        }

        public Vec3 BodyOf(object enemy) => TryGetPose(enemy, out var p, out _) ? p : Vec3.Zero;

        public void Place(object obj, Vec3 position)
        {
            if (Characters != null && Characters.Bodies.TryGetValue(obj, out var c)) c.Position = position;
            if (Bodies.TryGetValue(obj, out var b)) b.Position = position;
        }

        public void Move(object enemy, Vec3 delta, double dt)
        {
            if (Bodies.ContainsKey(enemy) && TryGetPose(enemy, out var at, out _)) Place(enemy, (at + delta).WithY(0));
        }

        public void Face(object obj, Vec3 forward)
        {
            var f = forward.Flat;
            if (f.Length < 1e-6) return;
            f = f.Normalized;
            if (Characters != null && Characters.Bodies.TryGetValue(obj, out var c)) c.Forward = f;
            if (Bodies.TryGetValue(obj, out var b)) b.Forward = f;
        }

        public Vec3 ClampGlide(object fighter, Vec3 from, Vec3 to) => to;

        public void Play(object obj, string state, double from, double speed, double fade)
        {
            if (!Bodies.TryGetValue(obj, out var b)) return;
            b.State = state;
            b.Speed = speed;
            b.Played.Add(state);
        }

        public void ShowMove(object enemy, double x, double y) { }

        public void ShowTelegraph(object enemy, bool on, bool counterable)
        {
            if (Bodies.TryGetValue(enemy, out var b)) b.Telegraph = on;
        }

        public void ShowTimeScale(object obj, double scale)
        {
            if (Bodies.TryGetValue(obj, out var b)) b.TimeScale = scale;
        }

        public void ShowHit(object attacker, object target, Vec3 point, HitKind kind, int combo) => Hits.Add($"{attacker} {kind} {target} x{combo}");

        public void Ghost(object enemy, object fighter, bool on) { }
    }
}

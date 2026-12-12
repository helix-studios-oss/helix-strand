using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Ragdoll
{
    /// <summary>One character's ragdoll: its state machine and the get-up in progress.</summary>
    public sealed class RagdollBody
    {
        internal RagdollBody(object obj, RagdollSettings settings)
        {
            Object = obj;
            Machine = new RagdollStateMachine(settings);
        }

        public object Object { get; }
        public RagdollStateMachine Machine { get; }
        public RagdollMode Mode => Machine.Mode;
        /// <summary>The part left to physics now (a swing or a held part), or null.</summary>
        public RagdollChain? Chain { get; internal set; }
        /// <summary>It got up (or is getting up) from its back.</summary>
        public bool FaceUp { get; internal set; } = true;
        /// <summary>Seconds the get-up still holds the character.</summary>
        public double GettingUp { get; internal set; }
        /// <summary>Hits it took, and the last one's strength.</summary>
        public int Hits { get; internal set; }
        public double LastHit { get; internal set; }

        internal bool syncing;
    }

    /// <summary>
    /// Ragdolls of the characters of one Host: a hit swings a limb or knocks the body down depending on its strength,
    /// the fallen body gets up by itself once it is still (from its back or its belly), and parts of the body can be
    /// left to physics on purpose (a limp arm). Built on the Character module: going limp and standing up are its
    /// Start ragdoll and Recover, and the get-up holds the character still. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class RagdollService
    {
        /// <summary>The controller that holds a character while it gets up.</summary>
        public static readonly object GetUpController = new GetUpToken();

        sealed class GetUpToken
        {
            public override string ToString() => "Get up";
        }

        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, RagdollBody> bodies = new Dictionary<object, RagdollBody>();
        readonly List<RagdollBody> order = new List<RagdollBody>();

        RagdollService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            characters.Happened += OnHappened;
            host.Ticked += OnTicked;
        }

        public static RagdollService Of(Host host) => host.Service(h => new RagdollService(h));

        /// <summary>The engine's ragdolls. Defaults to a <see cref="SimpleRagdollWorld"/>.</summary>
        public IRagdollWorld World { get; set; } = new SimpleRagdollWorld();

        public CharacterService Characters => characters;

        public IReadOnlyList<RagdollBody> Bodies => order;

        /// <summary>A character's ragdoll, or null when it has none.</summary>
        public RagdollBody? Get(object character)
        {
            if (bodies.TryGetValue(character, out var b)) return b;
            if (!World.HasRagdoll(character)) return null;
            characters.Character(character);
            b = new RagdollBody(character, (World.SettingsOf(character) ?? new RagdollSettings()).Clone());
            b.Machine.Changed += (old, now) => OnChanged(b, old, now);
            bodies.Add(character, b);
            order.Add(b);
            return b;
        }

        /// <summary>The mode of a character's ragdoll (Off when it has none).</summary>
        public RagdollMode ModeOf(object character) => bodies.TryGetValue(character, out var b) ? b.Mode : RagdollMode.Off;

        // ---- what scripts and other modules ask for

        /// <summary>
        /// A hit: depending on its strength nothing happens, a limb swings or the whole body falls (the hit pushes it).
        /// <paramref name="point"/> null: the chest. A character another module holds (a ladder, a ledge) can only
        /// swing a limb. Returns what it caused.
        /// </summary>
        public RagdollMode Hit(object character, Vec3 impulse, Vec3? point = null)
        {
            var b = Get(character);
            if (b == null) return RagdollMode.Off;
            var at = point ?? Chest(character);
            double strength = impulse.Length;
            if (strength >= b.Machine.Settings.FullImpulse && !CanFall(character))
                strength = Math.Max(b.Machine.Settings.PartialImpulse, Math.Min(strength, b.Machine.Settings.FullImpulse - 1e-6));
            b.Hits++;
            b.LastHit = impulse.Length;
            var reaction = b.Machine.Hit(strength);
            if (reaction == RagdollMode.Partial)
            {
                b.Chain = null;
                World.Swing(character, null, at, impulse);
            }
            else if (reaction == RagdollMode.Full)
            {
                GoLimp(b);
                World.Push(character, impulse, at);
            }
            Fire(RagdollIds.OnHit, character, new Dictionary<string, Value>
            {
                ["reaction"] = Value.FromText(RagdollStateMachine.Name(reaction)),
                ["force"] = Value.FromNumber(impulse.Length),
            }, null);
            return reaction;
        }

        /// <summary>
        /// The whole body falls, whatever the strength (a death, an explosion, a trap), pushed by
        /// <paramref name="impulse"/>. <paramref name="stayDown"/>: it never gets up by itself (only Get up does it).
        /// Already down, it is only pushed. Returns false when it has no ragdoll or another module holds it.
        /// </summary>
        public bool Fall(object character, Vec3 impulse = default, bool stayDown = false, Vec3? point = null)
        {
            var b = Get(character);
            if (b == null) return false;
            if (b.Mode != RagdollMode.Full)
            {
                if (!CanFall(character)) return false;
                EndGetUp(b);
                b.Machine.StayDown = stayDown;
                b.Machine.Fall();
                GoLimp(b);
            }
            else if (stayDown) b.Machine.StayDown = true;
            if (impulse.Length > 0) World.Push(character, impulse, point ?? Chest(character));
            return true;
        }

        /// <summary>Leaves a part of the body to physics until <see cref="Unlimp"/> (a wounded arm). False while it is down or getting up.</summary>
        public bool Limp(object character, RagdollChain chain)
        {
            var b = Get(character);
            if (b == null) return false;
            if (b.Machine.Held && b.Chain == chain) return true;
            if (b.Machine.Held) World.EndSwing(character);
            if (!b.Machine.Hold()) return false;
            b.Chain = chain;
            World.Swing(character, chain, Chest(character), Vec3.Zero);
            return true;
        }

        /// <summary>Gives the part left limp back to the animation. False when nothing was held.</summary>
        public bool Unlimp(object character)
        {
            if (!bodies.TryGetValue(character, out var b) || !b.Machine.Release()) return false;
            b.Chain = null;
            World.EndSwing(character);
            return true;
        }

        /// <summary>
        /// The fallen body gets up now, even if it was told to stay down (a revive): the character stands where the
        /// body lies and is held still for the get-up. False when it is not down.
        /// </summary>
        public bool GetUp(object character)
        {
            if (!bodies.TryGetValue(character, out var b) || b.Mode != RagdollMode.Full) return false;
            b.Machine.StayDown = false;
            b.FaceUp = World.FaceUp(character);
            b.syncing = true;
            b.Machine.BeginRecovery();
            characters.Recover(character);
            b.syncing = false;
            if (characters.TakeControl(character, GetUpController)) b.GettingUp = Math.Max(0.01, b.Machine.Settings.GetUpSeconds);
            Fire(RagdollIds.OnGetUp, character, new Dictionary<string, Value> { ["faceUp"] = Value.FromBool(b.FaceUp) }, null);
            return true;
        }

        /// <summary>Back to the animation at once, standing (a respawn).</summary>
        public void Reset(object character)
        {
            if (!bodies.TryGetValue(character, out var b)) return;
            b.syncing = true;
            if (b.Chain != null || b.Machine.Held) World.EndSwing(character);
            if (characters.TryGetCharacter(character, out var state) && state.Ragdoll) characters.Recover(character);
            EndGetUp(b);
            b.Chain = null;
            b.Machine.Reset();
            b.syncing = false;
        }

        /// <summary>Whether a fallen body may get up by itself (false: dead until Get up).</summary>
        public void SetStayDown(object character, bool stay)
        {
            if (Get(character) is RagdollBody b) b.Machine.StayDown = stay;
        }

        // ---- every tick

        void OnTicked(double dt)
        {
            foreach (var state in characters.Characters)
                if (!bodies.ContainsKey(state.Object)) Get(state.Object);
            for (int i = 0; i < order.Count; i++)
            {
                var b = order[i];
                var obj = b.Object;
                if (characters.TryGetCharacter(obj, out var state))
                {
                    // The Character module's own Start ragdoll / Recover from ragdoll nodes.
                    if (state.Ragdoll && b.Mode != RagdollMode.Full)
                    {
                        b.syncing = true;
                        if (b.Chain != null || b.Machine.Held) World.EndSwing(obj);
                        b.Chain = null;
                        b.Machine.StayDown = true;
                        b.Machine.Fall();
                        b.syncing = false;
                    }
                    else if (!state.Ragdoll && b.Mode == RagdollMode.Full)
                    {
                        b.syncing = true;
                        b.FaceUp = World.FaceUp(obj);
                        b.Machine.StayDown = false;
                        b.Machine.BeginRecovery();
                        b.syncing = false;
                    }
                }

                var before = b.Mode;
                b.Machine.Tick(dt, b.Mode == RagdollMode.Full ? World.BodySpeed(obj) : 0);
                if (before == RagdollMode.Partial && b.Mode == RagdollMode.Recovering)
                {
                    b.Chain = null;
                    World.EndSwing(obj);
                }
                if (b.Mode == RagdollMode.Full && b.Machine.Settings.AutoGetUp && b.Machine.ReadyToGetUp) GetUp(obj);

                if (b.GettingUp > 0)
                {
                    b.GettingUp -= dt;
                    if (b.GettingUp <= 0)
                    {
                        b.GettingUp = 0;
                        characters.ReleaseControl(obj, GetUpController, Vec3.Zero, true);
                    }
                }
            }
        }

        void OnHappened(CharacterState state, CharacterEvent e)
        {
            if (e.Kind != CharacterEventKind.Landed) return;
            var b = Get(state.Object);
            if (b == null) return;
            double limit = b.Machine.Settings.LandingSpeed;
            if (limit > 0 && e.Speed >= limit) Fall(state.Object, Vec3.Up * -(e.Speed * 10));
        }

        // ---- helpers

        bool CanFall(object character) =>
            !characters.TryGetCharacter(character, out var state) || state.Controller == null ||
            ReferenceEquals(state.Controller, CharacterService.RagdollController) || ReferenceEquals(state.Controller, GetUpController);

        void GoLimp(RagdollBody b)
        {
            b.syncing = true;
            if (b.Chain != null) World.EndSwing(b.Object);
            b.Chain = null;
            EndGetUp(b);
            characters.Ragdoll(b.Object);
            b.syncing = false;
        }

        void EndGetUp(RagdollBody b)
        {
            if (b.GettingUp <= 0) return;
            b.GettingUp = 0;
            characters.ReleaseControl(b.Object, GetUpController, Vec3.Zero, true);
        }

        Vec3 Chest(object character) =>
            characters.World.TryGetPosition(character, out var at) ? at + Vec3.Up * 1.3 : Vec3.Up * 1.3;

        void OnChanged(RagdollBody b, RagdollMode old, RagdollMode now)
        {
            Fire(RagdollIds.OnChange, b.Object, new Dictionary<string, Value>
            {
                ["mode"] = Value.FromText(RagdollStateMachine.Name(now)),
                ["previous"] = Value.FromText(RagdollStateMachine.Name(old)),
            }, RagdollStateMachine.Name(now));
        }

        void Fire(string trigger, object character, Dictionary<string, Value> args, string? mode)
        {
            host.FireAll(trigger, (ev, node) => Equals(characters.OwnerOf(ev), character) && Matches(node, mode),
                _ => new RunArgs(null, null, args));
        }

        static bool Matches(CompiledNode node, string? mode)
        {
            if (mode == null || !node.TryGetLiteral("mode", out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == mode;
        }
    }
}

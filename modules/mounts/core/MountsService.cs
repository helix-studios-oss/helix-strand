using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Mounts
{
    /// <summary>One mount: its model, its ride, its call and what its animation shows.</summary>
    public sealed class MountState
    {
        internal MountState(object obj, MountSettings settings, double heading)
        {
            Object = obj;
            Settings = settings;
            profile = settings.Profile;
            Model = new MountLocomotion(settings.Profile, heading);
            Poses = new MountPoses(settings.Animation);
            Call = new MountCall(settings.ArriveRadius, settings.SlowRadius, settings.Patience, settings.StuckSeconds);
        }

        public object Object { get; }
        public MountSettings Settings { get; internal set; }
        public MountLocomotion Model { get; }
        public RidingSession Session { get; } = new RidingSession();
        public MountCall Call { get; }
        public MountPoses Poses { get; }

        /// <summary>Who rides it (getting on and off included), or null.</summary>
        public object? Rider { get; internal set; }

        /// <summary>Who called it while it is coming, or null.</summary>
        public object? Caller { get; internal set; }

        /// <summary>The rider keeps it to a walk (its crouch button toggles it).</summary>
        public bool Calm { get; set; }

        public RidePhase Phase => Session.Phase;
        public MountSide Side => Session.Side;
        public bool IsFree => Rider == null && !Session.IsActive;
        public bool IsCalled => Call.IsComing;

        /// <summary>The command it carried out last step.</summary>
        public MountCommand LastCommand { get; internal set; }

        internal MountProfile profile;
        internal MountTrack? track;
        internal RiderSettings? riderSettings;
        internal Vec3 fromLocal;
        internal double fromYaw, stretch = 1, clear;
        internal bool jumpHeld = true, crouchHeld = true, jumpRequest;
        internal bool wired;
    }

    /// <summary>
    /// Mounts for the characters of one Host: every tick each mount is driven by its rider's stick, a call or
    /// nothing, its model works out speed, gait, breath and jumps, and the engine moves its body. Riders get on from
    /// the nearest free side along the way their animation takes (the Character module hands their body over while
    /// they ride) and get off once it has stopped. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class MountsService
    {
        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, MountState> mounts = new Dictionary<object, MountState>();
        readonly Dictionary<object, MountState> ridden = new Dictionary<object, MountState>();
        readonly List<object> list = new List<object>();
        readonly List<CharacterState> riders = new List<CharacterState>();
        readonly Vec3[] starts = new Vec3[3];
        readonly bool[] free = new bool[3];

        MountsService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            host.Ticked += OnTicked;
        }

        public static MountsService Of(Host host) => host.Service(h => new MountsService(h));

        IMountsWorld? world;

        /// <summary>The engine's mounts. Defaults to a <see cref="SimpleMountsWorld"/> over the Character module's world when that is a simple one.</summary>
        public IMountsWorld World
        {
            get => world ??= new SimpleMountsWorld(characters.World as SimpleCharacterWorld ?? new SimpleCharacterWorld());
            set => world = value;
        }

        public CharacterService Characters => characters;

        /// <summary>The mounts seen so far.</summary>
        public IEnumerable<MountState> All => mounts.Values;

        /// <summary>A mount's state (made the first time it is asked for).</summary>
        public MountState Mount(object obj)
        {
            if (mounts.TryGetValue(obj, out var m)) return m;
            if (!World.IsMount(obj))
                throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} is not a mount. Add a Strand Mount to it.");
            World.TryGetPose(obj, out _, out var forward);
            m = new MountState(obj, World.SettingsOf(obj), MountMath.YawOf(forward));
            mounts.Add(obj, m);
            Wire(m);
            return m;
        }

        public bool TryGetMount(object obj, out MountState state) => mounts.TryGetValue(obj, out state!);

        /// <summary>The mount a character rides (getting on and off included), or null.</summary>
        public MountState? MountOf(object rider) => ridden.TryGetValue(rider, out var m) ? m : null;

        /// <summary>Where a character is with its mount.</summary>
        public RidePhase PhaseOf(object rider) => MountOf(rider)?.Phase ?? RidePhase.None;

        /// <summary>Fires on every phase of a ride (mount, rider, old phase, new phase), before its Triggers.</summary>
        public event Action<MountState, object, RidePhase, RidePhase>? PhaseChanged;

        // ---- what scripts and the player ask for

        /// <summary>
        /// Gets a character on a mount (the nearest free one within reach when <paramref name="mount"/> is null),
        /// from the nearest free side. False when it cannot: no mount there, taken, moving, no room on any side,
        /// or the character is busy (riding, controlled by another module, in the air).
        /// </summary>
        public bool GetOn(object rider, object? mount = null)
        {
            if (ridden.ContainsKey(rider)) return false;
            var rs = World.RiderOf(rider);
            if (rs == null) return false;
            var cs = characters.Character(rider);
            if (cs.Controller != null || cs.Ragdoll || !cs.Grounded) return false;
            var m = mount != null ? (World.IsMount(mount) ? Mount(mount) : null) : Nearest(rider, true);
            if (m == null || !m.IsFree || !World.IsPresent(m.Object)) return false;
            if (!InReach(rider, m)) return false;
            if (Math.Abs(m.Model.Speed) > m.Settings.StillSpeed || m.Model.Airborne) return false;
            if (!PickSide(m, rider, rs, out var side, out var track)) return false;
            if (!characters.TakeControl(rider, this)) return false;

            m.Rider = rider;
            m.riderSettings = rs;
            m.track = track;
            ridden[rider] = m;
            EndCall(m, false, true);
            m.Poses.AllowGraze = false;
            World.TryGetPose(rider, out var at, out var facing);
            m.fromLocal = ToSeat(m, rider, at);
            m.fromYaw = MountMath.DeltaAngle(m.Model.Heading, MountMath.YawOf(facing.Flat));
            m.stretch = Stretch(m, rider, track.Start * rs.TrackScale);
            m.Calm = false;
            m.jumpHeld = m.crouchHeld = true;
            m.Session.BeginMount(side, track.Seconds);
            return true;
        }

        /// <summary>The rider wants off: the mount stops first. False when it is not riding.</summary>
        public bool GetOff(object rider) => MountOf(rider) is MountState m && m.Session.RequestDismount();

        /// <summary>Ends a ride at once, whatever its phase: the rider is let go where it is. False when it rides nothing.</summary>
        public bool ThrowOff(object rider)
        {
            if (MountOf(rider) is not MountState m) return false;
            m.Session.Abort();
            return true;
        }

        /// <summary>
        /// Calls a mount to a character (the nearest free one within its whistle's range when <paramref name="mount"/>
        /// is null): it neighs, then comes. Returns the mount, or null when none hears it.
        /// </summary>
        public MountState? Call(object caller, object? mount = null)
        {
            if (ridden.ContainsKey(caller)) return null;
            var m = mount != null ? (World.IsMount(mount) ? Mount(mount) : null) : Nearest(caller, false);
            if (m == null || !m.IsFree || !m.Settings.Callable || !World.IsPresent(m.Object)) return null;
            World.TryGetPose(m.Object, out var from, out _);
            m.Call.Configure(m.Settings.ArriveRadius, m.Settings.SlowRadius, m.Settings.Patience, m.Settings.StuckSeconds);
            m.Call.Call(from);
            m.Caller = caller;
            m.Poses.AllowGraze = false;
            m.Poses.Gesture(MountPose.Neigh, m.Model);
            FireBoth(MountsIds.OnCall, m.Object, caller, new Dictionary<string, Value> { ["state"] = Value.FromText("coming") }, "state", "coming");
            return m;
        }

        /// <summary>A neigh or a shake of the head, if it stands with nothing else to show.</summary>
        public bool Gesture(object mount, MountPose pose) => Mount(mount).Poses.Gesture(pose, Mount(mount).Model);

        /// <summary>The mount jumps on its next step (if it is on the ground and rested).</summary>
        public void Jump(object mount) => Mount(mount).jumpRequest = true;

        /// <summary>Gets all its breath back.</summary>
        public void Rest(object mount) => Mount(mount).Model.Refill();

        /// <summary>Puts a mount somewhere at once, standing (a rider on it goes along).</summary>
        public void Teleport(object mount, Vec3 position, double heading)
        {
            var m = Mount(mount);
            World.Teleport(mount, position, heading);
            m.Model.Teleport(heading);
        }

        MountState? Nearest(object rider, bool toGetOn)
        {
            World.TryGetPose(rider, out var at, out _);
            double range = toGetOn ? double.MaxValue : World.RiderOf(rider)?.CallRange ?? 80;
            MountState? best = null;
            double bestDistance = double.MaxValue;
            list.Clear();
            World.Mounts(list);
            foreach (var obj in list)
            {
                var m = Mount(obj);
                if (!m.IsFree || !World.IsPresent(obj)) continue;
                if (!toGetOn && !m.Settings.Callable) continue;
                World.TryGetPose(obj, out var p, out _);
                double d = (p - at).Flat.Length;
                if (toGetOn && d > m.Settings.Reach || d > range || d >= bestDistance) continue;
                best = m;
                bestDistance = d;
            }
            return best;
        }

        bool InReach(object rider, MountState m)
        {
            World.TryGetPose(rider, out var at, out _);
            World.TryGetPose(m.Object, out var p, out _);
            return (p - at).Flat.Length <= m.Settings.Reach;
        }

        // ---- every tick

        void OnTicked(double dt)
        {
            double step = Math.Max(0, Math.Min(0.1, dt));
            ReadButtons();
            list.Clear();
            World.Mounts(list);
            foreach (var obj in list)
            {
                if (!World.IsPresent(obj)) continue;
                Advance(Mount(obj), step);
            }
            // Mounts that went away let their riders go.
            foreach (var m in mounts.Values)
                if (m.Session.IsActive && !World.IsPresent(m.Object)) m.Session.Abort();
        }

        void ReadButtons()
        {
            riders.Clear();
            riders.AddRange(characters.Characters);
            foreach (var cs in riders)
            {
                if (!cs.Player || !World.TryReadRiderInput(cs.Object, out var b)) continue;
                if (b.Mount)
                {
                    if (MountOf(cs.Object) is MountState m)
                    {
                        if (m.Phase == RidePhase.Riding) m.Session.RequestDismount();
                    }
                    else GetOn(cs.Object);
                }
                if (b.Whistle) Call(cs.Object);
            }
        }

        void Advance(MountState m, double dt)
        {
            var settings = World.SettingsOf(m.Object);
            m.Settings = settings;
            if (!ReferenceEquals(m.profile, settings.Profile))
            {
                m.profile = settings.Profile;
                m.Model.Profile = settings.Profile;
            }
            m.Poses.Settings = settings.Animation;

            // The rider went away, or someone else took it: the ride ends where it is.
            if (m.Rider is object rider && m.Session.IsActive &&
                (!characters.World.IsPresent(rider) || !characters.TryGetCharacter(rider, out var rcs) || !ReferenceEquals(rcs.Controller, this)))
                m.Session.Abort();

            var command = Drive(m, dt);
            m.LastCommand = command;
            var model = m.Model;
            bool grounded = World.Grounded(m.Object, model.Airborne);
            double heading = model.Heading;
            var moved = model.Tick(command, grounded, dt);
            var result = World.Move(m.Object, moved, heading, model.Airborne, dt);
            if (result.Blocked) model.Stop();
            else if (result.Glancing) model.LimitSpeed(model.Profile.WalkSpeed);

            m.Poses.AllowGraze = m.IsFree && !m.IsCalled;
            m.Poses.Tick(model, dt);

            if (!m.Session.IsActive || m.Rider == null) return;
            m.Session.Tick(dt);
            if (m.Rider == null) return; // the ride ended on this tick
            switch (m.Session.Phase)
            {
                case RidePhase.Mounting:
                    PlaceGettingOn(m);
                    break;
                case RidePhase.Riding:
                    World.PlaceRider(m.Object, m.Rider, RiderPlacement.Seated);
                    if (m.Session.DismountPending) TryGetOff(m);
                    break;
                case RidePhase.Dismounting:
                    PlaceGettingOff(m);
                    break;
            }
        }

        MountCommand Drive(MountState m, double dt)
        {
            bool jump = m.jumpRequest;
            m.jumpRequest = false;
            var model = m.Model;
            if (m.Session.HasReins && m.Rider is object rider)
            {
                var input = characters.PlayerInput(rider);
                bool jumpPressed = input.Jump && !m.jumpHeld;
                m.jumpHeld = input.Jump;
                if (input.Crouch && !m.crouchHeld) m.Calm = !m.Calm;
                m.crouchHeld = input.Crouch;
                return MountSteering.Read(model.Profile.Control, model.Heading, input.Move, model.Speed, input.Sprint, m.Calm, jump || jumpPressed);
            }
            if (m.Session.IsActive) return MountCommand.None;
            if (m.Call.IsComing)
            {
                if (m.Caller == null || !World.IsPresent(m.Caller))
                {
                    EndCall(m, false, true);
                    return MountCommand.None;
                }
                // It answers first, then it goes.
                if (m.Poses.Gesturing) return MountCommand.None;
                World.TryGetPose(m.Object, out var at, out _);
                World.TryGetPose(m.Caller, out var to, out _);
                var c = m.Call.Tick(at, model.Heading, model.Speed, to, dt);
                if (m.Call.State == CallState.Arrived) EndCall(m, true, false);
                else if (m.Call.State == CallState.GaveUp) EndCall(m, false, false);
                return c;
            }
            return jump ? new MountCommand(0, 0, false, false, true) : MountCommand.None;
        }

        void EndCall(MountState m, bool arrived, bool cancelled)
        {
            var caller = m.Caller;
            if (cancelled) m.Call.Cancel();
            m.Caller = null;
            if (m.IsFree) m.Poses.AllowGraze = true;
            if (caller == null) return;
            var state = cancelled ? "cancelled" : arrived ? "arrived" : "gave-up";
            FireBoth(MountsIds.OnCall, m.Object, caller, new Dictionary<string, Value> { ["state"] = Value.FromText(state) }, "state", state);
        }

        // ---- getting on and off

        // The seat's frame: level, facing where the mount heads, its origin where the rider's feet are once seated.
        Vec3 ToSeat(MountState m, object rider, Vec3 world) => MountMath.Rotate(world - World.SeatRoot(m.Object, rider), -m.Model.Heading);
        Vec3 FromSeat(MountState m, object rider, Vec3 local) => World.SeatRoot(m.Object, rider) + MountMath.Rotate(local, m.Model.Heading);
        Vec3 Grounded(MountState m, object rider, Vec3 point) => point.WithY(World.GroundAt(m.Object, rider, point));

        // A track is measured over flat ground with the seat at one height: its rise is stretched to the height
        // this seat really is above the ground at the track's lower end.
        double Stretch(MountState m, object rider, Vec3 low)
        {
            if (low.Y > -0.2) return 1;
            double real = World.SeatRoot(m.Object, rider).Y - World.GroundAt(m.Object, rider, FromSeat(m, rider, low));
            return MountMath.Clamp(real / -low.Y, 0.75, 1.6);
        }

        bool PickSide(MountState m, object rider, RiderSettings rs, out MountSide side, out MountTrack track)
        {
            for (int i = 0; i < 3; i++)
            {
                var candidate = (MountSide)i;
                var way = m.Settings.Allows(candidate) ? rs.Track(candidate, false) : null;
                free[i] = way != null && World.IsClear(m.Object, rider, Grounded(m, rider, FromSeat(m, rider, way.Start * rs.TrackScale)));
                starts[i] = way != null ? way.Start * rs.TrackScale : Vec3.Zero;
            }
            World.TryGetPose(rider, out var at, out _);
            track = null!;
            if (!MountSidePicker.Nearest(ToSeat(m, rider, at), starts, free, out side)) return false;
            track = rs.Track(side, false);
            return true;
        }

        void PlaceGettingOn(MountState m)
        {
            var rider = m.Rider!;
            double t = m.Session.Progress;
            m.track!.Sample(t, m.riderSettings!.TrackScale, out var point, out double yaw);
            // From where the rider stood to where the animation has it, in the first moments.
            double kept = MountTrack.Settle(t, m.Settings.Settle);
            var on = point.WithY(point.Y * m.stretch);
            var local = MountMath.Lerp(on, m.fromLocal, kept);
            double facing = MountMath.LerpAngle(yaw, m.fromYaw, kept);
            // Level while it climbs, carried by the seat once on it.
            double seated = MountMath.SmoothStep01((t - 0.6) / 0.4);
            World.PlaceRider(m.Object, rider, new RiderPlacement(local, facing, seated, seated, 0));
        }

        void PlaceGettingOff(MountState m)
        {
            var rider = m.Rider!;
            double t = m.Session.Progress;
            m.track!.Sample(t, m.riderSettings!.TrackScale, out var point, out double yaw);
            var off = point.WithY(point.Y * m.stretch);
            // Stepping down it moves out a little more than the animation does, until it is clear of the mount's body.
            off = new Vec3(off.X + m.clear * MountMath.SmoothStep01((t - 0.55) / 0.45), off.Y, off.Z);
            // The track comes down to the ground it was stretched to; the last of the way goes to the ground as it is.
            double land = MountMath.SmoothStep01((t - 0.85) / 0.15);
            World.PlaceRider(m.Object, rider, new RiderPlacement(off, yaw, 0, 1 - MountMath.SmoothStep01(t / 0.3), land));
        }

        void TryGetOff(MountState m)
        {
            var model = m.Model;
            if (model.Airborne || Math.Abs(model.Speed) > m.Settings.StillSpeed) return;
            var rider = m.Rider!;
            var rs = m.riderSettings!;
            for (int i = 0; i < 3; i++)
            {
                var candidate = (MountSide)i;
                var way = m.Settings.Allows(candidate) ? rs.Track(candidate, true) : null;
                free[i] = way != null && World.IsClear(m.Object, rider, Grounded(m, rider, FromSeat(m, rider, way.End * rs.TrackScale)));
            }
            // Off on the side it got on from, if there is room there.
            if (!MountSidePicker.ForDismount(m.Session.Side, free, out var side))
            {
                m.Session.CancelDismount();
                FireOne(rider, MountsIds.OnBlocked, m.Object, new Dictionary<string, Value>());
                return;
            }
            var track = rs.Track(side, true);
            m.track = track;
            m.stretch = Stretch(m, rider, track.End * rs.TrackScale);
            double reach = track.End.X * rs.TrackScale;
            double missing = m.Settings.BodyHalfWidth + rs.Radius + 0.04 - Math.Abs(reach);
            m.clear = side == MountSide.Back || missing <= 0 ? 0 : Math.Sign(reach) * missing;
            m.Session.TryDismount(side, track.Seconds, model.Speed, model.Airborne, m.Settings.StillSpeed);
        }

        // ---- events

        void Wire(MountState m)
        {
            if (m.wired) return;
            m.wired = true;
            m.Session.PhaseChanged += (from, to) => OnPhase(m, from, to);
            m.Model.GaitChanged += (from, to) => FireOne(m.Object, MountsIds.OnGait, m.Rider, new Dictionary<string, Value>
            {
                ["gait"] = Value.FromText(GaitName(to)), ["from"] = Value.FromText(GaitName(from)),
            }, "gait", GaitName(to));
            m.Model.Jumped += () =>
            {
                m.Poses.OnJumped(m.Model);
                FireOne(m.Object, MountsIds.OnJump, m.Rider, new Dictionary<string, Value>());
            };
            m.Model.Landed += impact =>
            {
                m.Poses.OnLanded();
                FireOne(m.Object, MountsIds.OnLand, m.Rider, new Dictionary<string, Value> { ["impact"] = Value.FromNumber(impact) });
            };
            m.Model.ExhaustedChanged += exhausted => FireOne(m.Object, MountsIds.OnBreath, m.Rider, new Dictionary<string, Value>
            {
                ["event"] = Value.FromText(exhausted ? "exhausted" : "recovered"),
            }, "event", exhausted ? "exhausted" : "recovered");
        }

        void OnPhase(MountState m, RidePhase from, RidePhase to)
        {
            var rider = m.Rider;
            if (rider == null) return;
            World.ShowPhase(m.Object, rider, to, m.Session.Side);
            PhaseChanged?.Invoke(m, rider, from, to);
            if (to == RidePhase.Riding)
            {
                FireBoth(MountsIds.OnMount, m.Object, rider, new Dictionary<string, Value> { ["side"] = Value.FromText(SideName(m.Side)) });
                return;
            }
            if (to != RidePhase.None) return;

            // On the ground again (or thrown): the character gets its body back.
            m.Rider = null;
            m.track = null;
            ridden.Remove(rider);
            m.Poses.AllowGraze = true;
            if (characters.TryGetCharacter(rider, out var cs) && ReferenceEquals(cs.Controller, this))
            {
                World.TryGetPose(rider, out _, out var forward);
                characters.ReleaseControl(rider, this, Vec3.Zero, from == RidePhase.Dismounting);
                if (forward.Flat.Length > 1e-6) characters.World.Face(rider, forward.Flat.Normalized);
            }
            FireBoth(MountsIds.OnDismount, m.Object, rider, new Dictionary<string, Value>
            {
                ["how"] = Value.FromText(from == RidePhase.Dismounting ? "got-off" : "thrown"),
                ["side"] = Value.FromText(SideName(m.Side)),
            });
        }

        // Fires on the object's own Events, with the other as target.
        void FireOne(object obj, string trigger, object? target, Dictionary<string, Value> args, string filter = "", string value = "")
        {
            host.FireAll(trigger, (ev, node) => Equals(characters.OwnerOf(ev), obj) && Matches(node, filter, value),
                _ => new RunArgs(null, target, args));
        }

        // Fires on the Events of the mount and of the character, each with the other as target.
        void FireBoth(string trigger, object mount, object character, Dictionary<string, Value> args, string filter = "", string value = "")
        {
            FireOne(mount, trigger, character, args, filter, value);
            FireOne(character, trigger, mount, args, filter, value);
        }

        static bool Matches(CompiledNode node, string param, string value)
        {
            if (param.Length == 0 || !node.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == value;
        }

        public static string GaitName(Gait gait) => gait switch
        {
            Gait.Walk => "walk",
            Gait.Trot => "trot",
            Gait.Canter => "canter",
            Gait.Gallop => "gallop",
            _ => "idle",
        };

        public static string SideName(MountSide side) => side switch
        {
            MountSide.Right => "right",
            MountSide.Back => "back",
            _ => "left",
        };

        public static string PhaseName(RidePhase phase) => phase switch
        {
            RidePhase.Mounting => "getting-on",
            RidePhase.Riding => "riding",
            RidePhase.Dismounting => "getting-off",
            _ => "on-foot",
        };
    }
}

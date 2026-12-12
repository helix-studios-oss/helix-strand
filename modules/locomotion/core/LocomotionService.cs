using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Locomotion
{
    /// <summary>What the Locomotion module needs from the engine.</summary>
    public interface ILocomotionWorld
    {
        /// <summary>True when the character has locomotion (Unity: a Strand Locomotion next to its Strand Character).</summary>
        bool HasLocomotion(object character);

        /// <summary>The character's settings. The module keeps the same object, so engines may change it in place.</summary>
        LocomotionSettings SettingsOf(object character);

        /// <summary>Where the character "looks": the camera for the player, a target or its own forward for others. Null: its forward.</summary>
        Vec3? ViewDirection(object character);

        /// <summary>The player's aim input is held this tick.</summary>
        bool ReadAim(object character);
    }

    /// <summary>A world kept in memory, for tests and simulations.</summary>
    public sealed class SimpleLocomotionWorld : ILocomotionWorld
    {
        public Dictionary<object, LocomotionSettings> Settings { get; } = new Dictionary<object, LocomotionSettings>();
        public Dictionary<object, Vec3> Views { get; } = new Dictionary<object, Vec3>();
        public HashSet<object> Aiming { get; } = new HashSet<object>();

        public bool HasLocomotion(object character) => Settings.ContainsKey(character);
        public LocomotionSettings SettingsOf(object character) => Settings.TryGetValue(character, out var s) ? s : Settings[character] = new LocomotionSettings();
        public Vec3? ViewDirection(object character) => Views.TryGetValue(character, out var v) ? v : (Vec3?)null;
        public bool ReadAim(object character) => Aiming.Contains(character);
    }

    /// <summary>
    /// The locomotion of one character: the model, its overlays and what scripts asked for. It shapes the
    /// Character module's movement every tick (top speed by gait and direction, facing by rotation mode).
    /// </summary>
    public sealed class Locomotor : ICharacterLocomotion
    {
        internal Locomotor(object obj, LocomotionSettings settings)
        {
            Object = obj;
            Settings = settings;
            Model = new LocomotionModel(settings);
            BaseGait = settings.DefaultGait;
            Rotation = settings.DefaultRotation == RotationMode.ViewDirection ? RotationMode.ViewDirection : RotationMode.VelocityDirection;
            Blend.Request(settings.IndexOf(settings.StartOverlay));
            Blend.Tick(0, false, false, false);
        }

        public object Object { get; }
        public LocomotionSettings Settings { get; }
        public LocomotionModel Model { get; }
        public OverlayBlend Blend { get; } = new OverlayBlend();

        /// <summary>The gait it keeps when the sprint input is not held: walk or run (sprint: always sprints).</summary>
        public Gait BaseGait { get; set; }
        /// <summary>The rotation mode asked for: where it goes or where the camera looks.</summary>
        public RotationMode Rotation { get; set; }
        /// <summary>A script asked it to aim (the aim input also does while held).</summary>
        public bool AimOrder { get; set; }
        /// <summary>It aims this tick (input or order), whether or not the rules let it.</summary>
        public bool Aiming { get; internal set; }
        /// <summary>The view pitch, for the aimed pose: degrees up (negative is down).</summary>
        public double AimPitch { get; internal set; }

        /// <summary>The overlay asked for, or null.</summary>
        public OverlaySpec? Overlay => At(Blend.Wanted);
        /// <summary>The overlay on the body (possibly still going out), or null.</summary>
        public OverlaySpec? ShownOverlay => At(Blend.Shown);

        public OverlaySpec? At(int index) => index >= 0 && index < Settings.Overlays.Count ? Settings.Overlays[index] : null;

        public string OverlayName => Overlay?.Name ?? "";

        public void Shape(CharacterState character, ICharacterWorld world, CharacterInput input, double dt, ref MotionShape shape)
        {
            var forward = world.Forward(character.Object).Flat;
            double actorYaw = forward.Length > 1e-9 ? LocomotionMath.Yaw(forward.X, forward.Z) : 0;
            var view = (View ?? forward).Flat;
            double viewYaw = view.Length > 1e-9 ? LocomotionMath.Yaw(view.X, view.Z) : actorYaw;
            AimPitch = View is Vec3 v && v.Flat.Length > 1e-9 ? Math.Atan2(v.Y, v.Flat.Length) * 180 / Math.PI : 0;
            bool hasMove = input.Move.Length > 0.1;
            var overlay = Overlay;

            var desired = new LocomotionDesired
            {
                Gait = overlay != null && overlay.WalkOnly ? Gait.Walking
                    : input.Sprint && hasMove ? Gait.Sprinting
                    : character.Strolling ? Gait.Walking
                    : BaseGait,
                Stance = character.Prone ? LocomotionStance.Lying : character.Crouching ? LocomotionStance.Crouching : LocomotionStance.Standing,
                RotationMode = Rotation,
                Aim = Aiming,
            };
            var senses = new LocomotionSenses
            {
                Grounded = character.Grounded,
                Speed = character.HorizontalSpeed,
                HasMoveInput = hasMove,
                MoveYaw = hasMove ? LocomotionMath.Yaw(input.Move.X, input.Move.Z) : actorYaw,
                ViewYaw = viewYaw,
                ActorYaw = actorYaw,
                SprintAllowed = overlay == null || !overlay.NoSprint,
                Taken = character.Action != null,
            };
            Model.Tick(desired, senses);

            shape.Speed = Model.MaxSpeed;
            shape.Sprinting = Model.MaxAllowedGait == Gait.Sprinting && hasMove;
            if (Model.FacesVelocity)
            {
                if (Settings.VelocityTurnRate > 0) shape.TurnSpeed = Settings.VelocityTurnRate;
                return;
            }
            double r = Model.TargetYaw * Math.PI / 180;
            shape.Facing = new Vec3(Math.Sin(r), 0, Math.Cos(r));
            shape.TurnSpeed = Model.TurnRate;
        }

        /// <summary>The view direction read this tick (set by the service).</summary>
        internal Vec3? View { get; set; }
    }

    /// <summary>
    /// Gaits, rotation modes and overlays for the characters of one Host that have locomotion. Every tick it
    /// reads the aim input and the view, blends the overlays, and fires When the gait changes, When it aims and
    /// When the overlay changes on the character's own Events. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class LocomotionService
    {
        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, Locomotor> locomotors = new Dictionary<object, Locomotor>();
        readonly Dictionary<object, (Gait gait, bool aiming)> seen = new Dictionary<object, (Gait, bool)>();
        readonly List<CharacterState> buffer = new List<CharacterState>();

        LocomotionService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            host.Ticked += OnTicked;
        }

        public static LocomotionService Of(Host host) => host.Service(h => new LocomotionService(h));

        /// <summary>The engine's side. Defaults to a <see cref="SimpleLocomotionWorld"/>.</summary>
        public ILocomotionWorld World { get; set; } = new SimpleLocomotionWorld();

        public CharacterService Characters => characters;

        /// <summary>The locomotion of a character. Fails with a clear error when it has none.</summary>
        public Locomotor Get(object character)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (locomotors.TryGetValue(character, out var loco)) return loco;
            var state = characters.Character(character);
            if (!World.HasLocomotion(character))
                throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(character)} has no locomotion. Add a Strand Locomotion to it.");
            return Attach(state);
        }

        public bool TryGet(object character, out Locomotor locomotor) => locomotors.TryGetValue(character, out locomotor!);

        Locomotor Attach(CharacterState state)
        {
            var loco = new Locomotor(state.Object, World.SettingsOf(state.Object));
            locomotors[state.Object] = loco;
            state.Locomotion = loco;
            seen[state.Object] = (loco.Model.Gait, false);
            return loco;
        }

        // ---- what scripts ask for

        public void SetGait(object character, Gait gait) => Get(character).BaseGait = gait;

        public void SetRotation(object character, RotationMode mode) =>
            Get(character).Rotation = mode == RotationMode.ViewDirection ? RotationMode.ViewDirection : RotationMode.VelocityDirection;

        public void SetAim(object character, bool aim)
        {
            var loco = Get(character);
            loco.AimOrder = aim;
            Refresh(loco);
        }

        /// <summary>Asks for an overlay by name; empty takes it off. False when the character has no overlay with that name.</summary>
        public bool SetOverlay(object character, string name)
        {
            var loco = Get(character);
            int index = loco.Settings.IndexOf(name);
            if (index < 0 && !string.IsNullOrEmpty(name)) return false;
            Request(loco, index);
            return true;
        }

        /// <summary>The next overlay of the list (or the one before, with -1), going round through "none".</summary>
        public void StepOverlay(object character, int by)
        {
            var loco = Get(character);
            int count = loco.Settings.Overlays.Count;
            if (count == 0) return;
            int slots = count + 1; // "none" is a slot too
            int now = loco.Blend.Wanted + 1;
            Request(loco, ((now + by) % slots + slots) % slots - 1);
        }

        void Request(Locomotor loco, int index)
        {
            if (index == loco.Blend.Wanted) return;
            string from = loco.OverlayName;
            loco.Blend.Request(index);
            FireOwn(loco.Object, LocomotionIds.OnOverlayChange, "overlay", loco.OverlayName, new Dictionary<string, Value>
            {
                ["overlay"] = Value.FromText(loco.OverlayName),
                ["from"] = Value.FromText(from),
            });
        }

        // ---- every tick

        void OnTicked(double dt)
        {
            double step = Math.Max(0, Math.Min(0.1, dt));
            buffer.Clear();
            buffer.AddRange(characters.Characters);
            foreach (var state in buffer)
            {
                var obj = state.Object;
                if (!locomotors.TryGetValue(obj, out var loco))
                {
                    if (!characters.World.IsPresent(obj) || !World.HasLocomotion(obj)) continue;
                    loco = Attach(state);
                }
                if (!characters.World.IsPresent(obj)) continue;
                Refresh(loco);
                var s = loco.Settings;
                loco.Blend.BlendIn = s.OverlayBlendIn;
                loco.Blend.BlendOut = s.OverlayBlendOut;
                loco.Blend.StateBlend = s.OverlayStateBlend;
                loco.Blend.ReturnDelay = s.OverlayReturnDelay;
                bool letGo = state.Controller != null || state.Action != null || state.Prone || state.Ragdoll;
                loco.Blend.Tick(step, letGo, state.IsMoving, state.Crouching);

                var was = seen[obj];
                var gait = loco.Model.Gait;
                bool aiming = loco.Model.RotationMode == RotationMode.Aiming;
                seen[obj] = (gait, aiming);
                if (gait != was.gait)
                    FireOwn(obj, LocomotionIds.OnGaitChange, "gait", GaitName(gait), new Dictionary<string, Value>
                    {
                        ["gait"] = Value.FromText(GaitName(gait)),
                        ["from"] = Value.FromText(GaitName(was.gait)),
                    });
                if (aiming != was.aiming)
                    FireOwn(obj, LocomotionIds.OnAim, "when", aiming ? "start" : "stop", new Dictionary<string, Value> { ["aiming"] = Value.FromBool(aiming) });
            }
        }

        void Refresh(Locomotor loco)
        {
            var state = characters.Character(loco.Object);
            loco.View = World.ViewDirection(loco.Object);
            loco.Aiming = loco.AimOrder || state.Player && state.Controller == null && World.ReadAim(loco.Object);
        }

        public static string GaitName(Gait gait) => gait switch
        {
            Gait.Walking => "walk",
            Gait.Sprinting => "sprint",
            _ => "run",
        };

        public static string RotationName(RotationMode mode) => mode switch
        {
            RotationMode.ViewDirection => "view",
            RotationMode.Aiming => "aiming",
            _ => "velocity",
        };

        void FireOwn(object character, string trigger, string filter, string value, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(characters.OwnerOf(ev), character) && Matches(node, filter, value),
                _ => new RunArgs(null, null, args));
        }

        static bool Matches(CompiledNode node, string param, string value)
        {
            if (!node.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || string.Equals(v.AsText, value, StringComparison.OrdinalIgnoreCase);
        }
    }
}

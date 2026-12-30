using System;
using System.Collections.Generic;

namespace Strand.Modules.Character
{
    /// <summary>Something a character did during a tick, which the module turns into Triggers.</summary>
    public enum CharacterEventKind
    {
        Jumped,
        Landed,
        LeftGround,
        Step,
        ActionStarted,
        ActionEnded,
        ActionMoment,
    }

    /// <summary>One thing a character did: a jump (in the air or not), a landing (from a height), a footstep.</summary>
    public readonly struct CharacterEvent
    {
        public CharacterEvent(CharacterEventKind kind, bool air = false, double height = 0, double speed = 0, string foot = "",
            string action = "", string moment = "", string animation = "", bool completed = false)
        {
            Kind = kind;
            Air = air;
            Height = height;
            Speed = speed;
            Foot = foot;
            Action = action;
            Moment = moment;
            Animation = animation;
            Completed = completed;
        }

        /// <summary>ActionStarted, ActionEnded, ActionMoment: the action's id.</summary>
        public string Action { get; }

        /// <summary>ActionMoment: the moment's name.</summary>
        public string Moment { get; }

        /// <summary>ActionStarted: the animation to play (empty: none).</summary>
        public string Animation { get; }

        /// <summary>ActionEnded: it ran its whole length (false: stopped or interrupted).</summary>
        public bool Completed { get; }

        public CharacterEventKind Kind { get; }

        /// <summary>Jumped: it was an air jump. LeftGround: it left the ground by jumping.</summary>
        public bool Air { get; }

        /// <summary>Landed: meters fallen from the highest point.</summary>
        public double Height { get; }

        /// <summary>Landed: falling speed. Step: walking speed.</summary>
        public double Speed { get; }

        /// <summary>Step: "left" or "right".</summary>
        public string Foot { get; }
    }

    /// <summary>A scripted walk ("Walk to"): where to, and how it ended.</summary>
    public sealed class WalkOrder
    {
        internal WalkOrder(Func<Vec3?> destination, double stop, bool run)
        {
            Destination = destination;
            Stop = stop;
            Run = run;
        }

        /// <summary>Where to walk now; null when the destination is gone.</summary>
        public Func<Vec3?> Destination { get; }

        public double Stop { get; }
        public bool Run { get; }

        /// <summary>It arrived, failed or was replaced.</summary>
        public bool Ended { get; internal set; }

        /// <summary>It ended within the stop distance.</summary>
        public bool Arrived { get; internal set; }
    }

    /// <summary>
    /// The state of one character: velocity, ground, stance, jumps, the player or a script in control.
    /// Its <see cref="Step"/> is the movement model of spec character-v0 §3.
    /// </summary>
    public sealed partial class CharacterState
    {
        const double StickDown = 2;
        const double StuckSeconds = 2;

        Vec3? shapeFacing;
        double shapeTurn;

        /// <summary>
        /// Shapes the movement every tick: another module (Locomotion) sets the top speed, cancels a sprint
        /// and turns the body (facing the camera, aiming). Null: the character's own settings.
        /// </summary>
        public ICharacterLocomotion? Locomotion { get; set; }

        /// <summary>Modules that may take the character over before it moves (parkour), asked in order.</summary>
        public List<ICharacterReflex> Reflexes { get; } = new List<ICharacterReflex>();

        internal CharacterState(object obj, CharacterSettings settings, bool player)
        {
            Object = obj;
            Settings = settings;
            Player = player;
        }

        public object Object { get; }
        public CharacterSettings Settings { get; }

        /// <summary>The player's input moves it.</summary>
        public bool Player { get; set; }

        /// <summary>
        /// How fast its own time runs: 0.3 moves and acts at a third of the speed (the slow motion of a perfect
        /// dodge, set by the Melee module), 1 is normal. Engines slow its animation to match.
        /// </summary>
        public double TimeScale { get; set; } = 1;

        /// <summary>
        /// Another module has it busy (a sword swing, a stagger): the input neither moves it nor makes it jump. Dashes,
        /// pushes and falls go on.
        /// </summary>
        public bool Busy { get; set; }

        /// <summary>The share of its speed another module leaves it (a raised guard), 1 for all.</summary>
        public double SpeedScale { get; set; } = 1;

        /// <summary>Another module's word on whether an action may start now (a dodge without stamina). Null: always.</summary>
        public Func<ActionSpec, bool>? Allow { get; set; }

        /// <summary>Velocity in meters per second; Y is up.</summary>
        public Vec3 Velocity { get; set; }

        public bool Grounded { get; private set; }
        public bool Crouching { get; private set; }
        public bool Sprinting { get; private set; }

        /// <summary>Crouch even without the crouch input ("Crouch" Instruction).</summary>
        public bool ForceCrouch { get; set; }

        /// <summary>Seconds since it last stood on the ground.</summary>
        public double AirTime { get; private set; }

        public int AirJumpsUsed { get; private set; }

        /// <summary>The scripted walk it follows, if any. It overrides the player's input.</summary>
        public WalkOrder? Walk { get; private set; }

        /// <summary>
        /// Another module moves it (a ladder, a zip line): the movement model is off until it lets go.
        /// See <see cref="CharacterService.TakeControl"/>.
        /// </summary>
        public object? Controller { get; internal set; }

        /// <summary>Its ragdoll is on: it lies limp until "Recover from ragdoll".</summary>
        public bool Ragdoll { get; internal set; }

        /// <summary>The input it used in its last tick (the player's, a walk's or none).</summary>
        public CharacterInput LastInput { get; private set; }

        public double Height =>
            Prone ? Settings.ProneHeight : Crouching ? Settings.CrouchHeight : ActionHeight > 0 ? ActionHeight : Settings.Height;

        public double HorizontalSpeed => Velocity.Flat.Length;

        public bool IsMoving => HorizontalSpeed > 0.1;

        public bool IsFalling => !Grounded && Velocity.Y < 0;

        bool jumpHeld;
        bool jumpedThisAir;
        bool cutJump;
        double jumpBuffer;
        double highest;
        double dashLeft;
        bool dashStops;
        Vec3 dashVelocity;
        double pushLeft;
        double stride;
        bool leftFoot;
        Vec3 walkAnchor;
        double walkAnchorTime;
        double time;
        bool settled;
        double jumpWait;
        double? turnTarget;
        double turnVelocity;
        double turnYaw;

        // ---- actions

        /// <summary>
        /// Jumps now if it can: on the ground, within coyote time after leaving it, or with an air jump left.
        /// <paramref name="height"/> 0 uses the settings. Returns false when it cannot.
        /// </summary>
        public bool Jump(double height, List<CharacterEvent> events)
        {
            if (Controller != null || jumpWait > 0) return false;
            bool fromGround = Grounded || (!jumpedThisAir && AirTime <= Settings.CoyoteTime);
            bool air = false;
            if (!fromGround)
            {
                if (AirJumpsUsed >= Settings.AirJumps) return false;
                AirJumpsUsed++;
                air = true;
            }
            if (height <= 0) height = Settings.JumpHeight;
            Velocity = Velocity.WithY(Math.Sqrt(2 * Math.Max(0.01, Settings.Gravity) * height));
            jumpedThisAir = true;
            cutJump = !Settings.VariableJumpHeight;
            jumpWait = Math.Max(0, Settings.JumpCooldown);
            dashLeft = 0;
            if (Grounded)
            {
                Grounded = false;
                highest = double.NegativeInfinity;
                events.Add(new CharacterEvent(CharacterEventKind.LeftGround, air: true));
            }
            events.Add(new CharacterEvent(CharacterEventKind.Jumped, air: air));
            return true;
        }

        /// <summary>Throws it up to reach <paramref name="height"/> meters, plus a horizontal velocity. Input has no effect for a moment.</summary>
        public void Launch(double height, Vec3 horizontal, List<CharacterEvent> events)
        {
            double vy = height > 0 ? Math.Sqrt(2 * Math.Max(0.01, Settings.Gravity) * height) : 0;
            Knock(horizontal.Flat + Vec3.Up * vy, events);
            if (vy > 0) AirJumpsUsed = 0;
        }

        /// <summary>Sets its velocity at once (a hit, a bumper). The player cannot steer for a quarter of a second.</summary>
        public void Knock(Vec3 velocity, List<CharacterEvent> events)
        {
            if (Controller != null) return;
            Velocity = velocity;
            pushLeft = 0.25;
            dashLeft = 0;
            cutJump = true; // releasing the jump input does not cut it short
            if (Grounded && velocity.Y > 0)
            {
                Grounded = false;
                highest = double.NegativeInfinity;
                events.Add(new CharacterEvent(CharacterEventKind.LeftGround));
            }
        }

        /// <summary>Moves it fast in a direction for some seconds, ignoring gravity. At the end it goes on at a walk, or stops dead.</summary>
        public void Dash(Vec3 direction, double distance, double seconds, bool stops = false)
        {
            if (Controller != null) return;
            seconds = Math.Max(0.02, seconds);
            dashVelocity = direction.Flat.Normalized * (distance / seconds);
            dashLeft = seconds;
            dashStops = stops;
            Velocity = dashVelocity;
        }

        public bool IsDashing => dashLeft > 0;

        internal WalkOrder BeginWalk(Func<Vec3?> destination, double stop, bool run)
        {
            EndWalk(false);
            Walk = new WalkOrder(destination, stop, run);
            walkAnchorTime = time;
            walkAnchor = new Vec3(double.NaN, 0, 0);
            return Walk;
        }

        internal void EndWalk(bool arrived)
        {
            if (Walk == null) return;
            Walk.Arrived = arrived;
            Walk.Ended = true;
            Walk = null;
        }

        /// <summary>Another module let go: it starts in the air from here, with its air jumps back.</summary>
        internal void AfterControl(Vec3 position, Vec3 velocity, bool grounded)
        {
            ResetMotion();
            Velocity = grounded ? velocity.Flat : velocity;
            Grounded = grounded;
            AirTime = 0;
            AirJumpsUsed = 0;
            jumpedThisAir = velocity.Y > 0;
            cutJump = true;
            highest = position.Y;
        }

        internal void ResetMotion()
        {
            Velocity = Vec3.Zero;
            dashLeft = 0;
            pushLeft = 0;
            jumpBuffer = 0;
            turnTarget = null;
            turnVelocity = 0;
            FaceGoal = null;
            ClearActions(null);
        }

        // ---- the movement model

        /// <summary>One tick of movement: input, stance, speed, jumps, gravity, collisions and events.</summary>
        public void Step(ICharacterWorld world, CharacterInput playerInput, double dt, List<CharacterEvent> events)
        {
            time += dt;
            if (jumpWait > 0) jumpWait = Math.Max(0, jumpWait - dt);
            if (Controller != null)
            {
                jumpHeld = Player && playerInput.Jump; // the press that lets go of a ledge or a zip line is not a jump too
                return;
            }
            if (dt <= 0) return;
            var s = Settings;
            world.TryGetPosition(Object, out var position);

            var input = Walk != null ? WalkInput(world, position) : Player ? playerInput : CharacterInput.None;
            LastInput = input;
            var actionMove = input.Move;
            if (Action == null && Reflexes.Count > 0)
            {
                bool jumpPressed = input.Jump && !jumpHeld;
                foreach (var reflex in Reflexes)
                {
                    if (!reflex.React(this, world, input, jumpPressed, dt)) continue;
                    jumpHeld = input.Jump; // the press is spent
                    return;
                }
            }
            input = FilterInput(input, events);
            if (Busy) input = CharacterInput.None;
            TickActions(world, Action == null ? input : new CharacterInput(actionMove, false, false, false), dt, events);
            input = FilterInput(input, events);

            // Stance: prone stays until an action or Set stance gets it up; a slide stays low by itself.
            bool wantCrouch = input.Crouch || ForceCrouch || CrouchToggled;
            if (Prone) Crouching = false;
            else if (wantCrouch && !Crouching && Grounded) Crouching = true;
            else if (!wantCrouch && Crouching && world.HasRoom(Object, s.Height)) Crouching = false;
            if (Prone && input.Jump && !jumpHeld && world.HasRoom(Object, s.CrouchHeight))
            {
                // From prone the jump input gets up to a crouch instead of jumping.
                SetStance(Stance.Crouched, world);
                jumpHeld = true; // the press is spent: no jump until it is let go
            }
            Sprinting = input.Sprint && !Crouching && !Prone && input.Move.Length > 0.1;

            // Another module (Locomotion) may shape the speed and the facing.
            double topSpeed = Prone ? s.ProneSpeed : Crouching ? s.CrouchSpeed : Sprinting ? s.RunSpeed
                : s.WalkSpeed * (Strolling ? StrollScale : 1);
            shapeFacing = null;
            shapeTurn = 0;
            if (Locomotion != null)
            {
                var shape = new MotionShape { Speed = topSpeed, Sprinting = Sprinting };
                Locomotion.Shape(this, world, input, dt, ref shape);
                topSpeed = Math.Max(0, shape.Speed);
                Sprinting = shape.Sprinting;
                shapeFacing = shape.Facing is Vec3 f && f.Flat.Length > 1e-6 ? f.Flat.Normalized : (Vec3?)null;
                shapeTurn = Math.Max(0, shape.TurnSpeed);
            }

            topSpeed *= Math.Max(0, SpeedScale);

            // Horizontal speed.
            var horizontal = Velocity.Flat;
            if (ActionVelocity() is Vec3 acting)
            {
                horizontal = acting;
            }
            else if (dashLeft > 0)
            {
                horizontal = dashVelocity;
                dashLeft -= dt;
                // At the end of the dash, keep going no faster than walking.
                if (dashLeft <= 0) horizontal = dashStops ? Vec3.Zero : dashVelocity.Normalized * Math.Min(dashVelocity.Length, s.WalkSpeed);
            }
            else if (pushLeft > 0)
            {
                pushLeft -= dt;
            }
            else if (Busy && !Grounded)
            {
                // A blow in the air keeps the jump's momentum.
            }
            else
            {
                var desired = input.Move * topSpeed;
                if (s.SmoothSpeed)
                {
                    horizontal = SmoothTowards(horizontal, desired, s, dt);
                }
                else
                {
                    double rate = input.Move.Length > 0.01 ? s.Acceleration : s.Deceleration;
                    if (!Grounded) rate *= Math.Max(0, s.AirControl);
                    horizontal = Vec3.MoveTowards(horizontal, desired, rate * dt);
                }
            }

            // Jumps: buffered presses, coyote time, a short hop when the input is let go early.
            bool pressed = input.Jump && !jumpHeld && !Prone;
            jumpHeld = input.Jump;
            Velocity = horizontal + Vec3.Up * Velocity.Y;
            if (pressed) jumpBuffer = Math.Max(s.JumpBuffer, 1e-6);
            if (jumpBuffer > 0)
            {
                if (Jump(0, events)) jumpBuffer = 0;
                else jumpBuffer -= dt;
            }
            if (!jumpHeld && !cutJump && !Grounded && Velocity.Y > 0 && jumpedThisAir)
            {
                Velocity = Velocity.WithY(Velocity.Y * 0.5);
                cutJump = true;
            }

            // Gravity.
            double vy = Velocity.Y;
            if (dashLeft > 0) vy = Grounded ? -StickDown : 0;   // on the ground it stays on it; in the air it goes level
            else if (Grounded && vy <= 0) vy = -StickDown;
            else
            {
                vy -= s.Gravity * (vy < 0 ? Math.Max(1, s.FallMultiplier) : 1) * dt;
                vy = Math.Max(vy, -Math.Abs(s.MaxFallSpeed));
            }
            Velocity = horizontal + Vec3.Up * vy;

            // Move and collide.
            bool wasGrounded = Grounded;
            var result = world.Move(Object, Velocity * dt, Height, dt);
            world.TryGetPosition(Object, out var after);
            Grounded = result.Grounded && Velocity.Y <= 0;
            if (result.HitCeiling && Velocity.Y > 0) Velocity = Velocity.WithY(0);
            if (result.HitWall)
            {
                // Keep only the part of the velocity that the move kept (slides along walls).
                var moved = (after - position).Flat;
                var keep = dt > 0 ? moved * (1 / dt) : Vec3.Zero;
                if (keep.Length < Velocity.Flat.Length) Velocity = keep + Vec3.Up * Velocity.Y;
            }

            bool first = !settled;
            settled = true;
            if (Grounded)
            {
                if (!wasGrounded && !first)
                {
                    double fall = double.IsNegativeInfinity(highest) ? 0 : Math.Max(0, highest - after.Y);
                    events.Add(new CharacterEvent(CharacterEventKind.Landed, height: fall, speed: Math.Max(0, -vy)));
                }
                AirTime = 0;
                AirJumpsUsed = 0;
                jumpedThisAir = false;
                Velocity = Velocity.WithY(0);
            }
            else
            {
                if (wasGrounded || first)
                {
                    highest = after.Y;
                }
                if (wasGrounded)
                {
                    events.Add(new CharacterEvent(CharacterEventKind.LeftGround));
                }
                AirTime += dt;
                highest = Math.Max(highest, after.Y);
            }

            // Turn: where it goes, unless the world says otherwise (its rotation setting).
            var flat = Velocity.Flat;
            if (input.Move.Length > 0.1 && Action == null) FaceGoal = null;
            Vec3 moving;
            if (ActionTurn(out var actionFacing)) moving = actionFacing;
            else if (shapeFacing is Vec3 shaped) moving = shaped;
            else if (s.FaceVelocity) moving = horizontal.Length > 0.1 && pushLeft <= 0 ? horizontal : Vec3.Zero;
            else moving = flat.Length > 0.1 && (input.Move.Length > 0.01 || dashLeft > 0) ? (dashLeft > 0 ? flat : input.Move) : Vec3.Zero;
            Turn(world, moving, dt);

            // Footsteps.
            if (Grounded && flat.Length > 0.5 && s.StepLength > 0)
            {
                stride += flat.Length * dt;
                double step = s.StepAt(flat.Length);
                if (stride >= step)
                {
                    stride -= step;
                    leftFoot = !leftFoot;
                    events.Add(new CharacterEvent(CharacterEventKind.Step, speed: flat.Length, foot: leftFoot ? "left" : "right"));
                }
            }
            else if (!Grounded) stride = s.StepLength * 0.5;

            CheckWalk(after);
        }

        /// <summary>
        /// Smooth speed changes: the velocity closes a share of the gap every second (Acceleration while it
        /// gets faster, Deceleration otherwise), without overshooting, and stops dead below 0.1 m/s.
        /// </summary>
        static Vec3 SmoothTowards(Vec3 current, Vec3 desired, CharacterSettings s, double dt)
        {
            if (desired.Length < 0.1) desired = Vec3.Zero;
            bool faster = current.Length < desired.Length;
            double rate = Math.Max(0, faster ? s.Acceleration : s.Deceleration);
            var next = current + (desired - current) * (1 - Math.Exp(-rate * dt));
            if (faster)
            {
                if (Vec3.Dot(next, desired.Normalized) >= desired.Length) next = desired;
            }
            else if (next.Length < 0.1 && desired.Length < 0.1)
            {
                next = Vec3.Zero;
            }
            return next;
        }

        void Turn(ICharacterWorld world, Vec3 moving, double dt)
        {
            var s = Settings;
            double turnSpeed = shapeTurn > 0 && Action == null ? shapeTurn : s.TurnSpeed;
            if (turnSpeed <= 0) return;
            var wanted = FaceGoal is Vec3 goal && moving.Length < 0.1 ? goal
                : shapeFacing is Vec3 shaped && Action == null ? shaped
                : world.FacingDirection(Object, this, moving);
            bool has = wanted is Vec3 w && w.Flat.Length > 1e-6;
            if (s.TurnSmoothing <= 0)
            {
                turnTarget = null;
                if (has) world.Face(Object, Vec3.RotateTowards(world.Forward(Object), wanted!.Value.Flat, turnSpeed * dt));
                return;
            }
            var forward = world.Forward(Object).Flat;
            if (forward.Length < 1e-9) return;
            double yaw = Yaw(forward);
            // Something else turned it (a Face instruction, a teleport): start over from there.
            if (turnTarget != null && Math.Abs(DeltaAngle(yaw, turnYaw)) > 0.5)
            {
                turnTarget = null;
                turnVelocity = 0;
            }
            // Without a new direction it finishes the turn it was making.
            if (has) turnTarget = Yaw(wanted!.Value.Flat);
            if (turnTarget is not double target) return;
            double next = SmoothDampAngle(yaw, target, ref turnVelocity, s.TurnSmoothing, turnSpeed, dt);
            if (Math.Abs(DeltaAngle(next, target)) < 0.01 && Math.Abs(turnVelocity) < 0.5)
            {
                next = target;
                turnVelocity = 0;
            }
            double r = next * Math.PI / 180;
            world.Face(Object, new Vec3(Math.Sin(r), 0, Math.Cos(r)));
            turnYaw = next;
        }

        static double Yaw(Vec3 flat) => Math.Atan2(flat.X, flat.Z) * 180 / Math.PI;

        static double DeltaAngle(double from, double to)
        {
            double d = (to - from) % 360;
            if (d > 180) d -= 360;
            else if (d < -180) d += 360;
            return d;
        }

        /// <summary>A critically damped spring on an angle in degrees, at most <paramref name="maxSpeed"/> degrees per second.</summary>
        static double SmoothDampAngle(double current, double target, ref double velocity, double smoothTime, double maxSpeed, double dt)
        {
            target = current + DeltaAngle(current, target);
            smoothTime = Math.Max(1e-4, smoothTime);
            double omega = 2 / smoothTime;
            double x = omega * dt;
            double decay = 1 / (1 + x + 0.48 * x * x + 0.235 * x * x * x);
            double change = current - target;
            double maxChange = maxSpeed * smoothTime;
            change = Math.Max(-maxChange, Math.Min(maxChange, change));
            double goal = current - change;
            double temp = (velocity + omega * change) * dt;
            velocity = (velocity - omega * temp) * decay;
            double result = goal + (change + temp) * decay;
            // Do not overshoot.
            if ((target - current > 0) == (result > target))
            {
                result = target;
                velocity = 0;
            }
            return result;
        }

        CharacterInput WalkInput(ICharacterWorld world, Vec3 position)
        {
            var walk = Walk!;
            var target = walk.Destination();
            if (target == null)
            {
                EndWalk(false);
                return CharacterInput.None;
            }
            double left = Vec3.FlatDistance(position, target.Value);
            if (left <= walk.Stop) return CharacterInput.None;
            // Toward the next corner of the path (the destination itself in a straight line).
            var to = (world.NextWaypoint(Object, position, target.Value) - position).Flat;
            if (to.Length < 1e-6) to = (target.Value - position).Flat;
            // Slow down over the last meter so it does not overshoot.
            double scale = Math.Min(1, Math.Max(0.3, (left - walk.Stop) / 1.0));
            return new CharacterInput(to.Normalized * scale, false, walk.Run, false);
        }

        void CheckWalk(Vec3 position)
        {
            var walk = Walk;
            if (walk == null) return;
            var target = walk.Destination();
            if (target == null) { EndWalk(false); return; }
            if (Vec3.FlatDistance(position, target.Value) <= walk.Stop + 1e-6)
            {
                EndWalk(true);
                return;
            }
            if (double.IsNaN(walkAnchor.X) || Vec3.FlatDistance(position, walkAnchor) >= 0.25)
            {
                walkAnchor = position;
                walkAnchorTime = time;
            }
            else if (time - walkAnchorTime >= StuckSeconds) EndWalk(false);
        }
    }
}

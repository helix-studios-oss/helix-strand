using System;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Shooter
{
    /// <summary>Node ids of the shooter module (spec: modules/shooter/spec/shooter-v0.md).</summary>
    public static class ShooterIds
    {
        public const string Fire = "shooter.gun.fire@1";
        public const string Reload = "shooter.gun.reload@1";
        public const string AddAmmo = "shooter.gun.add-ammo@1";
        public const string SetAmmo = "shooter.gun.set-ammo@1";
        public const string AimAt = "shooter.gun.aim-at@1";
        public const string SetDamage = "shooter.gun.set-damage@1";

        public const string IsReloading = "shooter.gun.is-reloading@1";
        public const string HasAmmo = "shooter.gun.has-ammo@1";
        public const string Ammo = "shooter.gun.ammo@1";
        public const string Reserve = "shooter.gun.reserve@1";

        public const string OnFire = "shooter.event.on-fire@1";
        public const string OnHit = "shooter.event.on-hit@1";
        public const string OnReload = "shooter.event.on-reload@1";
        public const string OnEmpty = "shooter.event.on-empty@1";

        public const string SetSight = "shooter.gun.set-sight@1";
        public const string HoldTrigger = "shooter.gun.hold-trigger@1";
        public const string Lean = "shooter.gun.lean@1";
        public const string SetWind = "shooter.wind.set@1";
        public const string IsAiming = "shooter.gun.is-aiming@1";
        public const string IsJammed = "shooter.gun.is-jammed@1";
        public const string Sight = "shooter.gun.sight@1";
        public const string WindSpeed = "shooter.wind.speed@1";
        public const string OnSight = "shooter.event.on-sight@1";
        public const string OnJam = "shooter.event.on-jam@1";
    }

    /// <summary>Adds the shooter module's nodes to a catalog. Engines add the world (see <see cref="IShooterWorld"/>).</summary>
    public static partial class ShooterNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- actions
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.Fire, "Fire", () => new FireStep(), Gun(),
                    Integer("shots", 1).WithDescription("How many shots, as fast as the gun fires (a burst)."))
                .WithDescription("Pulls a gun's trigger: it shoots when it is ready (not reloading, past its fire rate, with bullets). Waits for a burst to end. Finishes with ok = false when it could not shoot at all.")
                .WithIcon("crosshair").WithSummary("{gun} fires[ {shots} shots]"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.Reload, "Reload", () => new ReloadStep(), Gun(),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until the magazine is full again."))
                .WithDescription("Reloads a gun from its spare bullets. Finishes with ok = false when it cannot: full, no spare bullets or already reloading.")
                .WithIcon("refresh-cw").WithSummary("Reload {gun}"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.AddAmmo, "Add ammo", () => AddAmmoStep.Shared, Gun(),
                    Integer("amount", 24).WithDescription("Spare bullets to add, up to the gun's Max Reserve."))
                .WithDescription("Gives a gun spare bullets: ammo pickups, supply crates. Finishes with ok = false when it was already full.")
                .WithIcon("package-plus").WithSummary("Add {amount} bullets to {gun}"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.SetAmmo, "Set ammo", () => SetAmmoStep.Shared, Gun(),
                    Integer("magazine", -1).WithDescription("Bullets in the magazine. -1 keeps it."),
                    Integer("reserve", -1).WithDescription("Spare bullets. -1 keeps them."))
                .WithDescription("Sets how many bullets a gun has: a new round, a refill at a checkpoint.")
                .WithIcon("package").WithSummary("Set ammo of {gun}[: magazine {magazine}][, reserve {reserve}]"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.AimAt, "Aim at", () => AimAtStep.Shared, Gun(),
                    Object("at").WithDescription("What to aim at: its middle. None: aim where the muzzle points again."))
                .WithDescription("Makes a gun aim its shots at an object instead of where its muzzle points: enemies and turrets shooting at the player.")
                .WithIcon("locate-fixed").WithSummary("{gun} aims at {at}"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.SetDamage, "Set gun damage", () => SetDamageStep.Shared, Gun(),
                    Number("damage", 10).WithDescription("Damage of each bullet, before the target's defense."),
                    Number("fireRate", 0).WithLabel("Fire rate").WithDescription("Shots per second. 0 keeps it."))
                .WithDescription("Changes how hard and how fast a gun shoots: upgrades, power-ups.")
                .WithIcon("zap").WithSummary("{gun} deals {damage}[ at {fireRate}/s]"));

            // ---- state
            catalog.Add(NodeDescriptor.ForCondition(ShooterIds.IsReloading, "Is reloading", c => State(c).Reloading, Gun())
                .WithDescription("True while a gun reloads.")
                .WithIcon("refresh-cw").WithSummary("{gun} is reloading"));
            catalog.Add(NodeDescriptor.ForCondition(ShooterIds.HasAmmo, "Has ammo", c => State(c).HasRound, Gun())
                .WithDescription("True when a gun has a bullet for its next shot (in the magazine; in the reserve for guns without one).")
                .WithIcon("package").WithSummary("{gun} has ammo"));
            catalog.Add(NodeDescriptor.ForSignal(ShooterIds.Ammo, "Ammo", ParamType.Number, c => Value.FromNumber(State(c).Ammo), Gun())
                .WithDescription("Bullets in a gun's magazine.")
                .WithIcon("package").WithSummary("ammo of {gun}"));
            catalog.Add(NodeDescriptor.ForSignal(ShooterIds.Reserve, "Spare ammo", ParamType.Number, c => Value.FromNumber(State(c).Reserve), Gun())
                .WithDescription("A gun's spare bullets, for reloading.")
                .WithIcon("package-plus").WithSummary("spare ammo of {gun}"));

            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(ShooterIds.OnFire, "When it fires")
                .WithDescription("Fires on a gun's own Events each time it shoots. Args: ammo (left in the magazine). Play the shot sound and the muzzle flash here.")
                .WithIcon("crosshair").WithSummary("When it fires"));
            catalog.Add(NodeDescriptor.Trigger(ShooterIds.OnHit, "When a shot hits")
                .WithDescription("Fires on a gun's own Events when one of its bullets hits something. Target is what it hit (none for walls and floors). Args: damage, distance, point.")
                .WithIcon("target").WithSummary("When a shot hits"));
            catalog.Add(NodeDescriptor.Trigger(ShooterIds.OnReload, "When it reloads")
                .WithDescription("Fires on a gun's own Events when a reload starts. Args: seconds (how long it takes).")
                .WithIcon("refresh-cw").WithSummary("When it reloads"));
            catalog.Add(NodeDescriptor.Trigger(ShooterIds.OnEmpty, "When it is empty")
                .WithDescription("Fires on a gun's own Events when its trigger is pulled with no bullets: the dry click.")
                .WithIcon("circle-off").WithSummary("When it is empty"));
            AddMore(catalog);
            return catalog;
        }

        static ParamDescriptor Gun() => Object("gun").WithDescription("The gun (an object with a Strand Gun). Self by default.");

        internal static ShooterService Service(NodeContext c) => ShooterService.Of(c.Host);
        internal static GunState State(NodeContext c) => Service(c).Gun(c.RequireObject("gun"));
    }

    sealed class FireStep : Instruction
    {
        GunState? gun;
        long left;
        bool any;

        protected override Step Enter(InstructionContext ctx)
        {
            gun = ShooterNodes.State(ctx);
            left = Math.Max(1, ctx.Integer("shots"));
            any = false;
            return Tick(ctx);
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (gun == null) return Step.Fail;
            var service = ShooterNodes.Service(ctx);
            if (service.Fire(gun.Object)) { any = true; left--; }
            else if (!gun.HasRound && !gun.Reloading) left = 0;   // out of bullets for good
            if (left <= 0) return any ? Step.Next : Step.Fail;
            return Step.Running;
        }
    }

    sealed class ReloadStep : Instruction
    {
        GunState? gun;

        protected override Step Enter(InstructionContext ctx)
        {
            gun = ShooterNodes.State(ctx);
            if (!ShooterNodes.Service(ctx).Reload(gun.Object)) return Step.Fail;
            return ctx.Bool("wait") && gun.Reloading ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) => gun != null && gun.Reloading ? Step.Running : Step.Next;
    }

    sealed class AddAmmoStep : Instruction
    {
        public static readonly AddAmmoStep Shared = new AddAmmoStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var gun = ShooterNodes.State(ctx);
            return ShooterNodes.Service(ctx).AddAmmo(gun.Object, (int)Math.Min(int.MaxValue, Math.Max(0, ctx.Integer("amount")))) > 0 ? Step.Next : Step.Fail;
        }
    }

    sealed class SetAmmoStep : Instruction
    {
        public static readonly SetAmmoStep Shared = new SetAmmoStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var gun = ShooterNodes.State(ctx);
            ShooterNodes.Service(ctx).SetAmmo(gun.Object, (int)Math.Max(-1, Math.Min(int.MaxValue, ctx.Integer("magazine"))),
                (int)Math.Max(-1, Math.Min(int.MaxValue, ctx.Integer("reserve"))));
            return Step.Next;
        }
    }

    sealed class AimAtStep : Instruction
    {
        public static readonly AimAtStep Shared = new AimAtStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var gun = ShooterNodes.State(ctx);
            ShooterNodes.Service(ctx).AimAt(gun.Object, ctx.Reference("at") == null ? null : ctx.ResolveObject("at"));
            return Step.Next;
        }
    }

    sealed class SetDamageStep : Instruction
    {
        public static readonly SetDamageStep Shared = new SetDamageStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var gun = ShooterNodes.State(ctx);
            gun.Settings.Damage = Math.Max(0, ctx.Number("damage"));
            double rate = ctx.Number("fireRate");
            if (rate > 0) gun.Settings.FireRate = rate;
            return Step.Next;
        }
    }
}

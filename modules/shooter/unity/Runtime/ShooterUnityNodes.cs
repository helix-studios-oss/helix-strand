#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Shooter
{
    /// <summary>Shooter nodes that only make sense in Unity: how player guns aim.</summary>
    public static class ShooterUnityNodes
    {
        public const string SetAim = "shooter.gun.set-aim@1";

        public static void AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(SetAim, "Set gun aim", () => new SetAimStep(),
                    Object("gun").WithDescription("A gun, or what carries guns (a player with a Loadout): every Strand Gun on it and under it. Self by default."),
                    Enum("mode", "camera", "camera", "mouse", "side", "muzzle").WithDescription(
                        "camera: where the camera looks (third and first person). mouse: at the cursor on the ground, or along the right stick (top-down). side: at the cursor across a side view. muzzle: where the muzzle points."))
                .WithDescription("Changes how player guns aim: when a level turns to a top-down or a side view, its guns aim at the cursor instead of the middle of the screen.")
                .WithIcon("crosshair").WithSummary("Guns of {gun} aim by {mode}"));
        }

        sealed class SetAimStep : Instruction
        {
            protected override Step Enter(InstructionContext ctx)
            {
                var obj = ctx.ResolveObject("gun");
                var go = obj is GameObject g ? g : obj is Component c ? c.gameObject : null;
                if (go == null) return Step.Fail;
                var mode = ctx.Enum("mode") switch
                {
                    "mouse" => GunAim.Mouse,
                    "side" => GunAim.Side,
                    "muzzle" => GunAim.Muzzle,
                    _ => GunAim.Camera,
                };
                var guns = go.GetComponentsInChildren<StrandGun>(true);
                foreach (var gun in guns) gun.Aim = mode;
                return guns.Length > 0 ? Step.Next : Step.Fail;
            }
        }
    }
}

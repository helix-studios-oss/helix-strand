#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Shooter.Demo
{
    /// <summary>
    /// The Character demo, with the Shooter installed, carries the Range's pistol and shotgun (see <see cref="DemoRange.Arm"/>)
    /// put away, so the scene starts as the Character module on its own: 1 takes the pistol and 2 the shotgun, the same key
    /// again puts it away (a gamepad's left shoulder goes through them). They aim, fire and reload as in the Range, but
    /// straight ahead of where the character faces: the studio camera is in front of it, and it doesn't turn to aim.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCharacterGuns
    {
        // The Character demo's gamepad has its d-pad and face buttons taken.
        const string Next = "<Gamepad>/leftShoulder";
        const string Reload = "<Keyboard>/r|<Gamepad>/rightStickPress";

        static DemoCharacterGuns() => DemoCharacter.Extras.Add(Add);

        static IEnumerable<DemoCharacter.HelpRow> Add(DemoBuilder b, GameObject player)
        {
            var (pistol, rifle, shotgun, launcher) = DemoRange.Arm(b, player, DemoCharacter.Prefab());
            Object.DestroyImmediate(rifle.gameObject);
            Object.DestroyImmediate(launcher.gameObject);
#if STRAND_INVENTORY
            // Only the two guns' ammo in its backpack.
            player.GetComponent<Inventory.StrandInventory>().Configure("Backpack", 0,
                (DemoRange.Ammo(b, pistol, "Pistol Ammo"), 48), (DemoRange.Ammo(b, shotgun, "Shotgun Shells"), 24));
            // The pistol at its hip and the shotgun on its back while they aren't in its hands; I or Tab opens the backpack.
            DemoRange.Wear(b, player, (pistol, "hip"), (shotgun, "back"));
            player.GetComponent<Inventory.StrandInventory>().OpenInput = DemoRange.Backpack;
#endif
            pistol.ReloadInput = shotgun.ReloadInput = Reload;
            pistol.Aim = shotgun.Aim = GunAim.Muzzle;
            var character = player.GetComponent<StrandCharacter>();
            character.Aim.aimAhead = true;
            DemoCharacter.Keep(character);

            var loadout = player.GetComponent<StrandLoadout>();
            loadout.EmptyHands = true;
            loadout.NextInput = Next;
            var settings = new SerializedObject(loadout);
            settings.FindProperty("start").intValue = -1;
            settings.ApplyModifiedPropertiesWithoutUndo();

            return new[]
            {
                DemoCharacter.HelpRow.Words("1 / 2", "pistol / shotgun (again: away)"),
                DemoCharacter.HelpRow.Of(pistol.AimInput, "with a gun: aim"),
                DemoCharacter.HelpRow.Of(pistol.FireInput, "with a gun: fire"),
                DemoCharacter.HelpRow.Of(Reload, "with a gun: reload"),
#if STRAND_INVENTORY
                DemoCharacter.HelpRow.Of(DemoRange.Backpack, "backpack"),
#endif
            };
        }
    }
}

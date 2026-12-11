#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Shooter.Editing
{
    /// <summary>The Strand Gun Inspector: its settings, and while playing its ammo and reload.</summary>
    [CustomEditor(typeof(StrandGun))]
    sealed class StrandGunEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var gun = (StrandGun)target;
            if (gun.Settings.Magazine > 0 && gun.Settings.ReloadSeconds <= 0)
                EditorGUILayout.HelpBox("Reload Seconds is 0: reloads are instant.", MessageType.None);
            if (!Application.isPlaying) return;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null || !ShooterService.Of(host).TryGetGun(gun.gameObject, out var state))
            {
                EditorGUILayout.HelpBox("Not fired yet.", MessageType.None);
                return;
            }
            string text = (state.Settings.Magazine > 0 ? $"Magazine {state.Ammo}/{state.Settings.Magazine}" : "No magazine") +
                          (state.Settings.InfiniteReserve ? ", spare ammo unlimited" : $", spare {state.Reserve}") +
                          $"\n{state.ShotsFired} shots fired" +
                          (state.Reloading ? $", reloading ({state.ReloadEnd - host.Time:0.0} s)" : "") +
                          (state.AimAt != null ? $"\nAiming at {host.NameOf(state.AimAt)}" : "");
            EditorGUILayout.HelpBox(text, MessageType.Info);
        }
    }
}

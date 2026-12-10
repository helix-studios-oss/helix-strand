#nullable enable
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace HelixStudios.Strand.DevTools
{
    /// <summary>
    /// Maintainer helper to test the Strand Debugger from the menu bar: open it, set a breakpoint for
    /// this Play session on a demo object's first step, continue, step, stop, and log what it holds.
    /// Uses reflection so it needs no reference to the Strand assemblies.
    /// </summary>
    static class DebuggerDriver
    {
        const string Menu = "Tools/Strand Dev/Debugger/";
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static Type? Debugger => WindowCapture.FindType("Strand.Unity.StrandDebugger");

        static object? Call(string name, params object?[] args)
        {
            var method = Debugger?.GetMethods(Any).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length);
            if (method == null) { Debug.LogWarning("[Strand Dev] StrandDebugger." + name + " not found"); return null; }
            return method.Invoke(null, args);
        }

        [MenuItem(Menu + "Open Debugger", priority = 1)]
        static void Open() => WindowCapture.FindType("Strand.Unity.Editing.StrandDebuggerWindow")?.GetMethod("Open", Any, null, Type.EmptyTypes, null)?.Invoke(null, null);

        [MenuItem(Menu + "Live Breakpoint: Door First Step", priority = 10)] static void BreakDoor() => LiveBreakpoint("Door", "instructions/0");
        [MenuItem(Menu + "Live Breakpoint: Key First Step", priority = 11)] static void BreakKey() => LiveBreakpoint("Key", "instructions/0");

        /// <summary>Sets a breakpoint for this Play session on every Strand Event of an object (the scene is not changed).</summary>
        static void LiveBreakpoint(string objectName, string path)
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Strand Dev] Live breakpoints need Play mode."); return; }
            var go = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.name == objectName);
            if (go == null) { Debug.LogWarning("[Strand Dev] No object " + objectName); return; }
            int count = 0;
            foreach (var component in go.GetComponents<Component>())
            {
                if (component == null || component.GetType().FullName != "Strand.Unity.StrandEvent") continue;
                var instance = component.GetType().GetProperty("Instance")?.GetValue(component);
                if (instance == null) continue;
                Call("SetLiveBreakpoint", instance, path, true);
                count++;
            }
            Debug.Log($"[Strand Dev] Breakpoint at {path} on {count} Event(s) of {objectName}.");
        }

        [MenuItem(Menu + "Continue", priority = 20)]
        static void Continue() { Call("Continue"); EditorApplication.isPaused = false; Debug.Log("[Strand Dev] Debugger: continue"); }

        [MenuItem(Menu + "Step", priority = 21)]
        static void Step() { Call("Step"); EditorApplication.isPaused = false; Debug.Log("[Strand Dev] Debugger: step"); }

        [MenuItem(Menu + "Stop Run", priority = 22)]
        static void StopRun() { Call("StopHeld"); EditorApplication.isPaused = false; Debug.Log("[Strand Dev] Debugger: stop run"); }

        [MenuItem(Menu + "Pause Off", priority = 23)]
        static void Unpause() => EditorApplication.isPaused = false;

        /// <summary>Logs the held runs, how many entries there are and each Event's run counts and marks.</summary>
        [MenuItem(Menu + "Log Debugger State", priority = 30)]
        static void LogState()
        {
            var t = Debugger;
            if (t == null) return;
            var sb = new System.Text.StringBuilder("[Strand Dev] Debugger: ");
            sb.Append("paused=").Append(EditorApplication.isPaused);
            sb.Append(" total=").Append(t.GetProperty("Total")?.GetValue(null));
            sb.Append(" recordAll=").Append(t.GetProperty("RecordAll")?.GetValue(null));
            if (t.GetProperty("Held")?.GetValue(null) is IEnumerable held)
                foreach (var h in held)
                    sb.Append(" held[").Append(h.GetType().GetProperty("Path")?.GetValue(h)).Append(']');
            if (t.GetProperty("Events")?.GetValue(null) is IEnumerable events)
                foreach (var r in events)
                {
                    var rt = r.GetType();
                    sb.Append("\n  ").Append(rt.GetProperty("Title")?.GetValue(r))
                      .Append(" started=").Append(rt.GetProperty("Started")?.GetValue(r))
                      .Append(" errors=").Append(rt.GetProperty("Errors")?.GetValue(r))
                      .Append(" lastError=").Append(rt.GetProperty("LastError")?.GetValue(r));
                    if (rt.GetProperty("Marks")?.GetValue(r) is IEnumerable marks)
                        foreach (var m in marks)
                        {
                            var key = m.GetType().GetProperty("Key")?.GetValue(m);
                            var value = m.GetType().GetProperty("Value")?.GetValue(m);
                            sb.Append(" | ").Append(key).Append('=').Append(value?.GetType().GetProperty("Kind")?.GetValue(value));
                        }
                }
            Debug.Log(sb.ToString());
        }
    }
}

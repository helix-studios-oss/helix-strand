#nullable enable
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Editor side of the debugger that works without the window: applies Pause on error, lets
    /// held runs go when the game is unpaused with Unity's Pause button, and saves the last Play
    /// session's trace to Library/Strand/trace.json, where the Strand MCP server reads it.
    /// </summary>
    [InitializeOnLoad]
    internal static class DebuggerSession
    {
        public const string PrefPauseOnError = "Strand.Debugger.PauseOnError";

        /// <summary>Where the last Play session's trace is saved, relative to the project folder.</summary>
        public const string TraceFile = "Library/Strand/trace.json";

        static DebuggerSession()
        {
            StrandDebugger.PauseOnError = EditorPrefs.GetBool(PrefPauseOnError, false);
            EditorApplication.pauseStateChanged += OnPauseChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPauseChanged(PauseState state)
        {
            // Unpausing with Unity's own button continues the runs held at breakpoints.
            if (state == PauseState.Unpaused && StrandDebugger.Held.Count > 0 && !StrandDebugger.IsStepping) StrandDebugger.Continue();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingPlayMode || StrandDebugger.Total == 0) return;
            try
            {
                string file = Path.GetFullPath(TraceFile);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, StrandDebugger.ToJson());
            }
            catch (IOException e)
            {
                Debug.LogWarning("[Strand] Could not save the trace to " + TraceFile + ": " + e.Message);
            }
        }
    }
}

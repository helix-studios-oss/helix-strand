using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Strand.Json;
using Xunit;

namespace Strand.Stage.Tests
{
    /// <summary>Keys, buttons and a pointer that tests set by hand.</summary>
    sealed class TestInput : IStageInput
    {
        public readonly HashSet<string> Keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Mouse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Pad = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, float> Axes = new Dictionary<string, float>();
        public Vector2 Pointer { get; set; }

        public bool IsKeyDown(string key) => Keys.Contains(key);
        public bool IsMouseDown(string button) => Mouse.Contains(button);
        public bool IsGamepadDown(string control) => Pad.Contains(control);
        public float GamepadAxis(string axis) => Axes.TryGetValue(axis, out var v) ? v : 0;
    }

    /// <summary>Records sounds and lets tests end them.</summary>
    sealed class TestAudio : IStageAudio
    {
        public sealed class Voice : IStageVoice
        {
            public string Path = "";
            public float Level;
            public bool Loop;
            public bool Playing = true;
            public float Volume { set => Level = value; }
            public bool IsPlaying => Playing;
            public void Stop() => Playing = false;
        }

        public readonly List<Voice> Voices = new List<Voice>();

        public IStageVoice? Play(string path, float volume, float pitch, bool loop)
        {
            var v = new Voice { Path = path, Level = volume, Loop = loop };
            Voices.Add(v);
            return v;
        }
    }

    static class Scenes
    {
        public static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "conformance", "cases"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        /// <summary>A world with test devices, a fixed seed, a temporary save folder and a log that fails on errors.</summary>
        public static StageWorld World(out List<string> log, TestInput? input = null, TestAudio? audio = null)
        {
            var lines = new List<string>();
            log = lines;
            return new StageWorld(input: input ?? new TestInput(), audio: audio ?? new TestAudio())
            {
                Random = new Random(7),
                SaveFolder = Path.Combine(Path.GetTempPath(), "strand-stage-tests", Guid.NewGuid().ToString("N")),
                Logger = (level, text) => lines.Add(level + ": " + text),
            };
        }

        /// <summary>Loads a scene written as JSON with single quotes.</summary>
        public static void Load(StageWorld world, string json) => world.LoadScene(SceneDocument.Parse(json.Replace('\'', '"')));

        /// <summary>An Event document with Triggers and Instructions written as JSON (single quotes).</summary>
        public static string Event(string triggers, string instructions, string name = "Test", string references = "") =>
            $"{{'document': {{'format': 'strand.event/0', 'id': '{name}', 'name': '{name}', 'triggers': [{triggers}], 'instructions': [{instructions}]}}" +
            (references.Length > 0 ? $", 'references': [{references}]" : "") + "}";

        public static void Steps(StageWorld world, int frames, double dt = 1.0 / 60)
        {
            for (int i = 0; i < frames; i++) world.Step(dt);
        }

        public static void Seconds(StageWorld world, double seconds, double dt = 1.0 / 60) =>
            Steps(world, (int)Math.Ceiling(seconds / dt - 1e-9), dt);

        public static void NoErrors(List<string> log) =>
            Assert.True(log.TrueForAll(l => !l.StartsWith("error", StringComparison.Ordinal)), string.Join("\n", log));

        public static JsonValue J(string json) => JsonValue.Parse(json.Replace('\'', '"'));
    }
}

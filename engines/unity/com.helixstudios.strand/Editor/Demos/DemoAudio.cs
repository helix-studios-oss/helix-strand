#nullable enable
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>Small sounds for the demo, synthesized so the package ships no audio files.</summary>
    internal static class DemoAudio
    {
        const int Rate = 44100;

        public static AudioClip? Create(string path, float[] samples)
        {
            if (!File.Exists(path)) File.WriteAllBytes(path, Wav(samples));
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static float[] Buffer(float seconds) => new float[(int)(Rate * seconds)];

        static void Tone(float[] b, float start, float length, float from, float to, float volume, bool square = false)
        {
            int s0 = (int)(start * Rate), n = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)n;
                phase += 2 * Math.PI * Mathf.Lerp(from, to, t) / Rate;
                float env = Mathf.Min(1f, i / (Rate * 0.004f)) * Mathf.Pow(1f - t, 1.6f);
                float wave = (float)Math.Sin(phase) + 0.25f * (float)Math.Sin(phase * 2);
                if (square) wave = Mathf.Sign(wave) * 0.6f;
                b[s0 + i] += wave * env * volume;
            }
        }

        public static float[] Pickup()
        {
            var b = Buffer(0.32f);
            Tone(b, 0f, 0.12f, 880, 900, 0.35f);
            Tone(b, 0.09f, 0.22f, 1320, 1340, 0.3f);
            return b;
        }

        public static float[] Door()
        {
            var b = Buffer(0.75f);
            var random = new System.Random(7);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                b[i] = (float)(random.NextDouble() * 2 - 1) * 0.08f * (1 - t);
            }
            Tone(b, 0f, 0.7f, 140, 70, 0.35f);
            return b;
        }

        public static float[] Locked()
        {
            var b = Buffer(0.3f);
            Tone(b, 0f, 0.1f, 120, 110, 0.3f, square: true);
            Tone(b, 0.14f, 0.12f, 110, 95, 0.3f, square: true);
            return b;
        }

        public static float[] Chime()
        {
            var b = Buffer(0.5f);
            Tone(b, 0f, 0.45f, 660, 660, 0.25f);
            Tone(b, 0.06f, 0.42f, 990, 990, 0.18f);
            return b;
        }

        public static float[] Click()
        {
            var b = Buffer(0.08f);
            Tone(b, 0f, 0.07f, 1200, 900, 0.25f);
            return b;
        }

        public static float[] Fanfare()
        {
            var b = Buffer(0.9f);
            float[] notes = { 523, 659, 784, 1047 };
            for (int i = 0; i < notes.Length; i++) Tone(b, i * 0.12f, i == notes.Length - 1 ? 0.5f : 0.16f, notes[i], notes[i], 0.22f);
            return b;
        }

        public static float[] Laser()
        {
            var b = Buffer(0.14f);
            Tone(b, 0f, 0.13f, 1500, 380, 0.16f, square: true);
            return b;
        }

        public static float[] EnemyShot()
        {
            var b = Buffer(0.16f);
            Tone(b, 0f, 0.15f, 520, 260, 0.12f, square: true);
            return b;
        }

        public static float[] Explosion()
        {
            var b = Buffer(0.6f);
            var random = new System.Random(3);
            float smooth = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                smooth = Mathf.Lerp(smooth, (float)(random.NextDouble() * 2 - 1), 0.25f);
                b[i] = smooth * 0.5f * Mathf.Pow(1 - t, 2.2f);
            }
            Tone(b, 0f, 0.35f, 120, 45, 0.3f);
            return b;
        }

        public static float[] Hit()
        {
            var b = Buffer(0.1f);
            Tone(b, 0f, 0.09f, 300, 180, 0.22f, square: true);
            return b;
        }

        public static float[] PowerUp()
        {
            var b = Buffer(0.45f);
            Tone(b, 0f, 0.42f, 400, 1400, 0.2f);
            Tone(b, 0.05f, 0.38f, 600, 2000, 0.1f);
            return b;
        }

        public static float[] Hurt()
        {
            var b = Buffer(0.4f);
            Tone(b, 0f, 0.38f, 420, 90, 0.3f, square: true);
            return b;
        }

        static byte[] Wav(float[] samples)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            int bytes = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(bytes);
            foreach (var s in samples) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32000));
            w.Flush();
            return stream.ToArray();
        }
    }
}

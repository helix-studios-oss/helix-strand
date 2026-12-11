using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using Strand.Stage;

namespace Strand.MonoGame
{
    /// <summary>
    /// Plays sounds with MonoGame's SoundEffect: WAV files, loaded once and cached. Without an audio
    /// device (servers, CI) it stays silent instead of failing.
    /// </summary>
    public sealed class MonoGameAudio : IStageAudio, IDisposable
    {
        readonly Dictionary<string, SoundEffect?> clips = new Dictionary<string, SoundEffect?>(StringComparer.Ordinal);
        bool broken;

        /// <summary>Called when a sound cannot be loaded or played.</summary>
        public Action<string, string>? Logger { get; set; }

        /// <summary>When true nothing is played (the player's <c>--mute</c>).</summary>
        public bool Muted { get; set; }

        public IStageVoice? Play(string path, float volume, float pitch, bool loop)
        {
            if (Muted || broken) return null;
            var clip = Clip(path);
            if (clip == null) return null;
            try
            {
                var instance = clip.CreateInstance();
                instance.IsLooped = loop;
                instance.Volume = Math.Max(0, Math.Min(1, volume));
                // MonoGame's pitch is in octaves (-1 to 1); Strand's is a speed factor (1 = normal).
                instance.Pitch = pitch > 0 ? Math.Max(-1f, Math.Min(1f, (float)Math.Log(pitch, 2))) : 0f;
                instance.Play();
                return new Voice(instance);
            }
            catch (Exception e) when (e is NoAudioHardwareException || e is InstancePlayLimitException || e is InvalidOperationException)
            {
                if (e is NoAudioHardwareException) broken = true;
                Logger?.Invoke("warning", $"Sound {Path.GetFileName(path)}: {e.Message}");
                return null;
            }
        }

        SoundEffect? Clip(string path)
        {
            if (clips.TryGetValue(path, out var clip)) return clip;
            try
            {
                using var stream = File.OpenRead(path);
                clip = SoundEffect.FromStream(stream);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException || e is NoAudioHardwareException || e is InvalidOperationException)
            {
                if (e is NoAudioHardwareException) broken = true;
                Logger?.Invoke("warning", $"Sound {Path.GetFileName(path)}: {e.Message}");
                clip = null;
            }
            clips[path] = clip;
            return clip;
        }

        sealed class Voice : IStageVoice
        {
            readonly SoundEffectInstance instance;
            public Voice(SoundEffectInstance instance) { this.instance = instance; }
            public float Volume { set => instance.Volume = Math.Max(0, Math.Min(1, value)); }
            public bool IsPlaying => !instance.IsDisposed && instance.State == SoundState.Playing;
            public void Stop()
            {
                if (!instance.IsDisposed) instance.Stop();
            }
        }

        public void Dispose()
        {
            foreach (var clip in clips.Values) clip?.Dispose();
            clips.Clear();
        }
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Strand.Modules.Audio
{
    /// <summary>
    /// Audio by channel: Sound Effects, Ambient, Voice, Music and UI, each with its own volume under a
    /// master volume. Sounds play on pooled AudioSources; music crossfades between two sources.
    /// Everything lives on a hidden object that survives scene loads.
    /// </summary>
    public static class StrandAudio
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string[] Channels = { "sfx", "ambient", "voice", "music", "ui" };
        public const string Master = "master";

        sealed class Voice
        {
            public AudioSource Source = null!;
            public string Channel = "sfx";
            public float Volume = 1f;
            public float Fade = 1f, FadeFrom = 1f, FadeTo = 1f, FadeTime, FadeLength;
            public bool StopAfterFade;
            /// <summary>Who speaks a voice line: a new line of the same speaker stops the old one.</summary>
            public object? Speaker;
            public bool Active => Source != null && (Source.isPlaying || FadeLength > 0);
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, float> Volumes = new Dictionary<string, float>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<Voice> Pool = new List<Voice>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static GameObject? root;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Voice? music;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, AudioMixerGroup?> Groups = new Dictionary<string, AudioMixerGroup?>();

        sealed class ChannelFade
        {
            public float From, To, Time, Length;
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, ChannelFade> ChannelFades = new Dictionary<string, ChannelFade>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Volumes.Clear();
            Pool.Clear();
            Groups.Clear();
            ChannelFades.Clear();
            root = null;
#if UNITY_EDITOR
            // Voices left by earlier Play sessions (0.6.0 and older made them with HideFlags.DontSave).
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.name == "[Strand Audio]" && go.transform.parent == null && !UnityEditor.EditorUtility.IsPersistent(go))
                    UnityEngine.Object.DestroyImmediate(go);
#endif
            music = null;
            Strand.Unity.StrandRunner.Ticked += Step;
        }

        public static float GetVolume(string channel) => Volumes.TryGetValue(channel, out var v) ? v : 1f;

        public static void SetVolume(string channel, float volume)
        {
            ChannelFades.Remove(channel);
            Volumes[channel] = Mathf.Clamp01(volume);
            foreach (var v in Pool) Apply(v);
        }

        /// <summary>Changes a channel's volume (or master's) smoothly over some seconds, in real time.</summary>
        public static void FadeVolume(string channel, float volume, float seconds)
        {
            if (seconds <= 0f)
            {
                SetVolume(channel, volume);
                return;
            }
            ChannelFades[channel] = new ChannelFade { From = GetVolume(channel), To = Mathf.Clamp01(volume), Length = seconds };
        }

        /// <summary>Sends a channel's sounds to an Audio Mixer Group (null: straight to the listener).</summary>
        public static void SetGroup(string channel, AudioMixerGroup? group)
        {
            Groups[channel] = group;
            foreach (var v in Pool)
                if (v.Source != null && v.Channel == channel) v.Source.outputAudioMixerGroup = group;
        }

        public static AudioMixerGroup? GetGroup(string channel) => Groups.TryGetValue(channel, out var g) ? g : null;

        /// <summary>Plays a looping ambient sound that fades in. Playing a clip that is already on does nothing.</summary>
        public static void PlayAmbient(AudioClip clip, float fade = 1f, float volume = 1f, Vector3? position = null, float maxDistance = 0f)
        {
            foreach (var v in Pool)
                if (v.Active && !v.StopAfterFade && v.Channel == "ambient" && v.Source.clip == clip) return;
            var source = Play(clip, "ambient", volume, 1f, position, loop: true, maxDistance: maxDistance);
            var voice = Pool.Find(v => v.Source == source)!;
            StartFade(voice, fade > 0 ? 0f : 1f, 1f, fade, stop: false);
        }

        /// <summary>Fades out and stops the sounds of a channel that play a clip (every sound of it with no clip).</summary>
        public static void StopClip(string channel, AudioClip? clip, float fade = 1f)
        {
            foreach (var v in Pool)
                if (v.Active && !v.StopAfterFade && v.Channel == channel && (clip == null || v.Source.clip == clip)) StartFade(v, v.Fade, 0f, fade, stop: true);
        }

        /// <summary>
        /// Plays a voice line. A speaker says one line at a time: the line they were saying stops.
        /// </summary>
        public static AudioSource PlayVoice(AudioClip clip, object? speaker, float volume = 1f, Vector3? position = null)
        {
            if (speaker != null)
                foreach (var v in Pool)
                    if (v.Active && v.Channel == "voice" && Equals(v.Speaker, speaker)) StartFade(v, v.Fade, 0f, 0.1f, stop: true);
            var source = Play(clip, "voice", volume, 1f, position);
            Pool.Find(v => v.Source == source)!.Speaker = speaker;
            return source;
        }

        /// <summary>
        /// Plays a clip once (or looping) on a channel. Returns the AudioSource that plays it.
        /// With a position and a <paramref name="maxDistance"/>, it is at full volume within <paramref name="minDistance"/>
        /// meters of the listener and fades evenly to silence at <paramref name="maxDistance"/>; without one, Unity's
        /// default falloff.
        /// </summary>
        public static AudioSource Play(AudioClip clip, string channel, float volume = 1f, float pitch = 1f, Vector3? position = null, bool loop = false,
            float minDistance = 1f, float maxDistance = 0f)
        {
            var voice = Take(channel);
            var source = voice.Source;
            source.clip = clip;
            source.loop = loop;
            source.pitch = pitch;
            source.spatialBlend = position.HasValue ? 1f : 0f;
            source.transform.position = position ?? Vector3.zero;
            // Voices are pooled: every play sets the falloff, so one sound's range never stays for the next.
            bool ranged = maxDistance > 0f;
            source.rolloffMode = ranged ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
            source.minDistance = ranged ? Mathf.Min(minDistance, maxDistance) : 1f;
            source.maxDistance = ranged ? maxDistance : 500f;
            source.dopplerLevel = ranged ? 0f : 1f;
            voice.Volume = Mathf.Max(0f, volume);
            voice.Fade = 1f;
            voice.FadeLength = 0f;
            voice.StopAfterFade = false;
            voice.Speaker = null;
            source.outputAudioMixerGroup = GetGroup(channel);
            Apply(voice);
            source.Play();
            return source;
        }

        /// <summary>Plays music, crossfading from the current track.</summary>
        public static void PlayMusic(AudioClip clip, float fade = 1f, float volume = 1f, bool loop = true)
        {
            if (music != null && music.Source != null && music.Source.clip == clip && music.Source.isPlaying && !music.StopAfterFade) return;
            StopMusic(fade);
            var voice = Take("music");
            voice.Source.clip = clip;
            voice.Source.loop = loop;
            voice.Source.pitch = 1f;
            voice.Source.spatialBlend = 0f;
            voice.Source.outputAudioMixerGroup = GetGroup("music");
            voice.Speaker = null;
            voice.Volume = Mathf.Max(0f, volume);
            StartFade(voice, fade > 0 ? 0f : 1f, 1f, fade, stop: false);
            voice.Source.Play();
            music = voice;
        }

        public static void StopMusic(float fade = 1f)
        {
            if (music == null) return;
            StartFade(music, music.Fade, 0f, fade, stop: true);
            music = null;
        }

        public static bool IsMusicPlaying(AudioClip? clip = null) =>
            music != null && music.Source != null && music.Source.isPlaying && (clip == null || music.Source.clip == clip);

        /// <summary>Stops every sound of a channel, or of all channels with "all".</summary>
        public static void StopChannel(string channel, float fade = 0f)
        {
            foreach (var v in Pool)
                if (v.Active && (channel == "all" || v.Channel == channel)) StartFade(v, v.Fade, 0f, fade, stop: true);
            if (music != null && (channel == "all" || channel == "music")) music = null;
        }

        static void StartFade(Voice v, float from, float to, float seconds, bool stop)
        {
            v.FadeFrom = from;
            v.Fade = from;
            v.FadeTo = to;
            v.FadeTime = 0f;
            v.FadeLength = Mathf.Max(0f, seconds);
            v.StopAfterFade = stop;
            if (v.FadeLength <= 0f) FinishFade(v);
            Apply(v);
        }

        static void FinishFade(Voice v)
        {
            v.Fade = v.FadeTo;
            v.FadeLength = 0f;
            if (v.StopAfterFade && v.Source != null) v.Source.Stop();
            v.StopAfterFade = false;
        }

        static void Apply(Voice v)
        {
            if (v.Source == null) return;
            v.Source.volume = v.Volume * v.Fade * GetVolume(v.Channel) * GetVolume(Master);
        }

        static Voice Take(string channel)
        {
            foreach (var v in Pool)
            {
                if (v.Source == null || v.Active) continue;
                v.Channel = channel;
                return v;
            }
            if (root == null)
            {
                // Not HideFlags.DontSave: in the Editor that keeps the voices alive after Play mode.
                root = new GameObject("[Strand Audio]") { hideFlags = HideFlags.NotEditable };
                UnityEngine.Object.DontDestroyOnLoad(root);
            }
            var child = new GameObject("Voice " + Pool.Count);
            child.transform.SetParent(root.transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            var voice = new Voice { Source = source, Channel = channel };
            Pool.Add(voice);
            return voice;
        }

        static void Step()
        {
            float dt = Time.unscaledDeltaTime;
            if (ChannelFades.Count > 0)
            {
                foreach (var pair in new List<KeyValuePair<string, ChannelFade>>(ChannelFades))
                {
                    var f = pair.Value;
                    f.Time += dt;
                    float k = Mathf.Clamp01(f.Time / f.Length);
                    Volumes[pair.Key] = Mathf.Lerp(f.From, f.To, k);
                    if (k >= 1f) ChannelFades.Remove(pair.Key);
                }
                foreach (var v in Pool) Apply(v);
            }
            foreach (var v in Pool)
            {
                if (v.FadeLength <= 0f) continue;
                v.FadeTime += dt;
                float k = Mathf.Clamp01(v.FadeTime / v.FadeLength);
                v.Fade = Mathf.Lerp(v.FadeFrom, v.FadeTo, k);
                if (k >= 1f) FinishFade(v);
                Apply(v);
            }
        }
    }
}

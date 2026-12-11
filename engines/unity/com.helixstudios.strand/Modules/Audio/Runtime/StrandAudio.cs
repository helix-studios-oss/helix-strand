#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Volumes.Clear();
            Pool.Clear();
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
            Volumes[channel] = Mathf.Clamp01(volume);
            foreach (var v in Pool) Apply(v);
        }

        /// <summary>Plays a clip once (or looping) on a channel. Returns the AudioSource that plays it.</summary>
        public static AudioSource Play(AudioClip clip, string channel, float volume = 1f, float pitch = 1f, Vector3? position = null, bool loop = false)
        {
            var voice = Take(channel);
            var source = voice.Source;
            source.clip = clip;
            source.loop = loop;
            source.pitch = pitch;
            source.spatialBlend = position.HasValue ? 1f : 0f;
            source.transform.position = position ?? Vector3.zero;
            voice.Volume = Mathf.Max(0f, volume);
            voice.Fade = 1f;
            voice.FadeLength = 0f;
            voice.StopAfterFade = false;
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

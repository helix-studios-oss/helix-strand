#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.GodotEngine;

namespace Strand.Modules.Audio
{
    /// <summary>
    /// Audio by channel: Sound Effects, Ambient, Voice, Music and UI, each with its own volume under a
    /// master volume. Sounds play on pooled players (AudioStreamPlayer, or the 2D and 3D players for
    /// positioned sounds); music crossfades between two players. A channel uses the audio bus of the
    /// same name when the project has one (SFX, Music…), else Master. Everything lives under the
    /// Strand runner, so it survives scene changes.
    /// </summary>
    public static class StrandAudio
    {
        public static readonly string[] Channels = { "sfx", "ambient", "voice", "music", "ui" };
        public const string Master = "master";

        /// <summary>A pooled player.</summary>
        public sealed class Voice
        {
            internal Node Player = null!;
            internal string Kind = "flat";
            internal string Channel = "sfx";
            internal float Volume = 1f;
            internal float Fade = 1f, FadeFrom = 1f, FadeTo = 1f, FadeTime, FadeLength;
            internal bool StopAfterFade, Loop, Pending;

            internal bool Valid => GodotObject.IsInstanceValid(Player);

            /// <summary>The clip it plays (or played last).</summary>
            public AudioStream? Stream => !Valid ? null : Player switch
            {
                AudioStreamPlayer p => p.Stream,
                AudioStreamPlayer2D p => p.Stream,
                AudioStreamPlayer3D p => p.Stream,
                _ => null,
            };

            /// <summary>True while it plays (or is about to, before the runner joins the tree).</summary>
            public bool IsPlaying => Valid && (Pending || Player switch
            {
                AudioStreamPlayer p => p.Playing,
                AudioStreamPlayer2D p => p.Playing,
                AudioStreamPlayer3D p => p.Playing,
                _ => false,
            });

            internal bool Active => Valid && (IsPlaying || FadeLength > 0);

            internal void Start()
            {
                if (!Player.IsInsideTree()) { Pending = true; return; }
                Pending = false;
                switch (Player)
                {
                    case AudioStreamPlayer p: p.Play(); break;
                    case AudioStreamPlayer2D p: p.Play(); break;
                    case AudioStreamPlayer3D p: p.Play(); break;
                }
            }

            internal void Stop()
            {
                Pending = false;
                Loop = false;
                switch (Player)
                {
                    case AudioStreamPlayer p: p.Stop(); break;
                    case AudioStreamPlayer2D p: p.Stop(); break;
                    case AudioStreamPlayer3D p: p.Stop(); break;
                }
            }

            internal void Set(AudioStream clip, float pitch, string bus)
            {
                switch (Player)
                {
                    case AudioStreamPlayer p: p.Stream = clip; p.PitchScale = pitch; p.Bus = bus; break;
                    case AudioStreamPlayer2D p: p.Stream = clip; p.PitchScale = pitch; p.Bus = bus; break;
                    case AudioStreamPlayer3D p: p.Stream = clip; p.PitchScale = pitch; p.Bus = bus; break;
                }
            }

            internal void SetVolumeDb(float db)
            {
                switch (Player)
                {
                    case AudioStreamPlayer p: p.VolumeDb = db; break;
                    case AudioStreamPlayer2D p: p.VolumeDb = db; break;
                    case AudioStreamPlayer3D p: p.VolumeDb = db; break;
                }
            }
        }

        static readonly Dictionary<string, float> Volumes = new Dictionary<string, float>();
        static readonly List<Voice> Pool = new List<Voice>();
        static Node? root;
        static Voice? music;

        internal static void Reset()
        {
            Volumes.Clear();
            Pool.Clear();
            root = null;
            music = null;
            StrandRunner.Ticked += Step;
        }

        public static float GetVolume(string channel) => Volumes.TryGetValue(channel, out var v) ? v : 1f;

        public static void SetVolume(string channel, float volume)
        {
            Volumes[channel] = Mathf.Clamp(volume, 0f, 1f);
            foreach (var v in Pool) Apply(v);
        }

        /// <summary>
        /// Plays a clip once (or looping) on a channel, at a 2D or 3D node's position when
        /// <paramref name="at"/> is given. Returns the voice that plays it.
        /// </summary>
        public static Voice Play(AudioStream clip, string channel, float volume = 1f, float pitch = 1f, Node? at = null, bool loop = false)
        {
            string kind = at is Node3D ? "3d" : at is Node2D ? "2d" : "flat";
            var voice = Take(channel, kind);
            voice.Set(clip, Mathf.Max(0.01f, pitch), BusOf(channel));
            if (voice.Player is AudioStreamPlayer3D p3 && at is Node3D a3) p3.Position = a3.GlobalPosition;
            if (voice.Player is AudioStreamPlayer2D p2 && at is Node2D a2) p2.Position = a2.GlobalPosition;
            voice.Volume = Mathf.Max(0f, volume);
            voice.Fade = 1f;
            voice.FadeLength = 0f;
            voice.StopAfterFade = false;
            voice.Loop = loop;
            Apply(voice);
            voice.Start();
            return voice;
        }

        /// <summary>Plays music, crossfading from the current track.</summary>
        public static void PlayMusic(AudioStream clip, float fade = 1f, float volume = 1f, bool loop = true)
        {
            if (music != null && music.Stream == clip && music.IsPlaying && !music.StopAfterFade) return;
            StopMusic(fade);
            var voice = Take("music", "flat");
            voice.Set(clip, 1f, BusOf("music"));
            voice.Volume = Mathf.Max(0f, volume);
            voice.Loop = loop;
            StartFade(voice, fade > 0 ? 0f : 1f, 1f, fade, stop: false);
            voice.Start();
            music = voice;
        }

        public static void StopMusic(float fade = 1f)
        {
            if (music == null) return;
            StartFade(music, music.Fade, 0f, fade, stop: true);
            music = null;
        }

        public static bool IsMusicPlaying(AudioStream? clip = null) =>
            music != null && music.IsPlaying && (clip == null || music.Stream == clip);

        /// <summary>Stops every sound of a channel, or of all channels with "all".</summary>
        public static void StopChannel(string channel, float fade = 0f)
        {
            foreach (var v in Pool)
                if (v.Active && (channel == "all" || v.Channel == channel)) StartFade(v, v.Fade, 0f, fade, stop: true);
            if (music != null && (channel == "all" || channel == "music")) music = null;
        }

        /// <summary>The audio bus a channel plays through: one with the channel's name (any case), else Master.</summary>
        public static string BusOf(string channel)
        {
            for (int i = 0; i < AudioServer.BusCount; i++)
            {
                string name = AudioServer.GetBusName(i);
                if (string.Equals(name, channel, StringComparison.OrdinalIgnoreCase)) return name;
            }
            return "Master";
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
            if (v.StopAfterFade && v.Valid) v.Stop();
            v.StopAfterFade = false;
        }

        static void Apply(Voice v)
        {
            if (!v.Valid) return;
            float linear = v.Volume * v.Fade * GetVolume(v.Channel) * GetVolume(Master);
            v.SetVolumeDb(Mathf.LinearToDb(Mathf.Max(linear, 0.00001f)));
        }

        static Voice Take(string channel, string kind)
        {
            foreach (var v in Pool)
            {
                if (!v.Valid || v.Active || v.Kind != kind) continue;
                v.Channel = channel;
                return v;
            }
            if (!GodotObject.IsInstanceValid(root))
            {
                root = new Node { Name = "Audio" };
                var runner = StrandRunner.Current;
                if (runner == null) { StrandRunner.EnsureHost(); runner = StrandRunner.Current; }
                runner!.AddChild(root);
            }
            Node player = kind switch
            {
                "3d" => new AudioStreamPlayer3D(),
                "2d" => new AudioStreamPlayer2D(),
                _ => new AudioStreamPlayer(),
            };
            player.Name = "Voice " + Pool.Count;
            var voice = new Voice { Player = player, Kind = kind, Channel = channel };
            // Clips loop by their import settings; the loop flag of Play music replays them instead.
            player.Connect("finished", Callable.From(() =>
            {
                if (voice.Loop && !voice.StopAfterFade) voice.Start();
            }));
            root!.AddChild(player);
            Pool.Add(voice);
            return voice;
        }

        static void Step()
        {
            float dt = (float)StrandRunner.RealDeltaTime;
            foreach (var v in Pool)
            {
                if (!v.Valid) continue;
                if (v.Pending && v.Player.IsInsideTree()) v.Start();
                if (v.FadeLength <= 0f) continue;
                v.FadeTime += dt;
                float k = Mathf.Clamp(v.FadeTime / v.FadeLength, 0f, 1f);
                v.Fade = Mathf.Lerp(v.FadeFrom, v.FadeTo, k);
                if (k >= 1f) FinishFade(v);
                Apply(v);
            }
        }
    }
}

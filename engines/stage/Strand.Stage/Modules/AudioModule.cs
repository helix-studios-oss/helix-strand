using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Stage.Modules
{
    /// <summary>
    /// The <c>audio</c> module for Stage: sounds and music by channel, with volumes and fades. Same node
    /// ids and parameters as in Unity and Godot. Clips are sound files relative to the scene (WAV in
    /// the MonoGame player); the host program's <see cref="IStageAudio"/> plays them.
    /// </summary>
    public sealed class AudioModule : IStageModule
    {
        static readonly string[] SoundChannels = { "sfx", "ambient", "voice", "ui" };
        static readonly string[] AllChannels = { "master", "sfx", "ambient", "voice", "music", "ui" };
        static readonly string[] StopChannels = { "all", "sfx", "ambient", "voice", "music", "ui" };

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction("audio.sound.play@1", "Play sound", () => new PlaySound(),
                    Asset("clip").WithHint("audio"), Labeled(Enum("channel", "sfx", SoundChannels)), Number("volume", 1), Number("pitch", 1),
                    Enum("space", "2d", "2d", "3d").WithOptionLabel("2d", "in 2D").WithOptionLabel("3d", "in 3D")
                        .WithDescription("Stage scenes are flat: both play the same, so documents from 3D engines still work."),
                    Object("at"),
                    Enum("mode", "continue", "continue", "wait").WithOptionLabel("continue", "without waiting").WithOptionLabel("wait", "and wait")
                        .WithDescription("Wait: the next Instruction starts when the sound ends."))
                .WithDescription("Plays a clip once on a channel: sound effects, ambient, voice or UI.")
                .WithIcon("volume-2").WithSummary("Play {clip}[ on {channel}][ {space}][ at {volume}× volume][ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction("audio.music.play@1", "Play music", () => PlayMusic.Shared,
                    Asset("clip").WithHint("audio"), Number("fade", 1), Number("volume", 1), Bool("loop", true))
                .WithDescription("Plays a music track, crossfading from the current one. Playing the track that is already on does nothing.")
                .WithIcon("music").WithSummary("Play music {clip}[ with a {fade} s fade]"));
            catalog.Add(NodeDescriptor.Instruction("audio.music.stop@1", "Stop music", () => StopMusic.Shared, Number("fade", 1))
                .WithDescription("Fades out and stops the music.")
                .WithIcon("volume-x").WithSummary("Stop music[ with a {fade} s fade]"));
            catalog.Add(NodeDescriptor.Instruction("audio.channel.set-volume@1", "Set volume", () => SetVolume.Shared,
                    Labeled(Enum("channel", "master", AllChannels)), Number("volume", 1))
                .WithDescription("Sets the volume (0 to 1) of a channel or of everything (master). Handy for options menus.")
                .WithIcon("sliders-horizontal").WithSummary("Set {channel} volume to {volume}"));
            catalog.Add(NodeDescriptor.Instruction("audio.channel.stop@1", "Stop sounds", () => StopChannel.Shared,
                    Labeled(Enum("channel", "all", StopChannels)), Number("fade", 0))
                .WithDescription("Stops every sound playing on a channel.")
                .WithIcon("square").WithSummary("Stop {channel} sounds[ with a {fade} s fade]"));
            catalog.Add(NodeDescriptor.ForCondition("audio.music.is-playing@1", "Music is playing",
                    c => Sounds.Of(c).IsMusicPlaying(StageWorld.Of(c).Asset(c, "clip")), Asset("clip").WithHint("audio"))
                .WithDescription("True while music plays. Choose a clip to check for that track.")
                .WithIcon("music-2").WithSummary("Music is playing[ {clip}]"));
        }

        public void SetUp(StageWorld world)
        {
            var sounds = world.Host.Service(_ => new Sounds(world));
            world.Host.Ticked += _ => sounds.Step(world.RealDeltaTime);
        }

        static ParamDescriptor Labeled(ParamDescriptor channel)
        {
            foreach (var v in channel.EnumValues)
                channel.WithOptionLabel(v, v switch { "sfx" => "SFX", "ui" => "UI", _ => char.ToUpperInvariant(v[0]) + v.Substring(1) });
            return channel;
        }

        sealed class PlaySound : Instruction
        {
            Sounds.Voice? voice;

            protected override Step Enter(InstructionContext ctx)
            {
                string clip = StageWorld.Of(ctx).Asset(ctx, "clip") ?? throw new StrandException(ErrorCodes.InvalidValue, "Play sound: choose a clip");
                voice = Sounds.Of(ctx).Play(clip, ctx.Enum("channel"), (float)ctx.Number("volume"), (float)ctx.Number("pitch"));
                return ctx.Enum("mode") == "wait" ? Step.Running : Step.Next;
            }

            protected override Step Tick(InstructionContext ctx) => voice == null || !voice.IsPlaying ? Step.Next : Step.Running;
        }

        sealed class PlayMusic : Instruction
        {
            public static readonly PlayMusic Shared = new PlayMusic();

            protected override Step Enter(InstructionContext ctx)
            {
                string clip = StageWorld.Of(ctx).Asset(ctx, "clip") ?? throw new StrandException(ErrorCodes.InvalidValue, "Play music: choose a clip");
                Sounds.Of(ctx).PlayMusic(clip, (float)ctx.Number("fade"), (float)ctx.Number("volume"), ctx.Bool("loop"));
                return Step.Next;
            }
        }

        sealed class StopMusic : Instruction
        {
            public static readonly StopMusic Shared = new StopMusic();

            protected override Step Enter(InstructionContext ctx)
            {
                Sounds.Of(ctx).StopMusic((float)ctx.Number("fade"));
                return Step.Next;
            }
        }

        sealed class SetVolume : Instruction
        {
            public static readonly SetVolume Shared = new SetVolume();

            protected override Step Enter(InstructionContext ctx)
            {
                Sounds.Of(ctx).SetVolume(ctx.Enum("channel"), (float)ctx.Number("volume"));
                return Step.Next;
            }
        }

        sealed class StopChannel : Instruction
        {
            public static readonly StopChannel Shared = new StopChannel();

            protected override Step Enter(InstructionContext ctx)
            {
                Sounds.Of(ctx).StopChannel(ctx.Enum("channel"), (float)ctx.Number("fade"));
                return Step.Next;
            }
        }
    }

    /// <summary>The sounds of a world: channel volumes, playing voices, fades and the music track.</summary>
    public sealed class Sounds
    {
        public const string Master = "master";

        /// <summary>A sound started by Play sound or Play music.</summary>
        public sealed class Voice
        {
            internal IStageVoice? Device;
            internal string Path = "";
            internal string Channel = "sfx";
            internal float Volume = 1f;
            internal float Fade = 1f, FadeFrom = 1f, FadeTo = 1f, FadeTime, FadeLength;
            internal bool StopAfterFade;
            internal bool Stopped;

            public string Clip => Path;
            public bool IsPlaying => !Stopped && Device != null && Device.IsPlaying;

            internal void Stop()
            {
                Stopped = true;
                Device?.Stop();
            }
        }

        readonly StageWorld world;
        readonly Dictionary<string, float> volumes = new Dictionary<string, float>();
        readonly List<Voice> voices = new List<Voice>();
        Voice? music;

        internal Sounds(StageWorld world) { this.world = world; }

        public static Sounds Of(NodeContext ctx) => ctx.Event.Host.Service(_ => new Sounds(StageWorld.Of(ctx)));

        public IReadOnlyList<Voice> Voices => voices;

        public float GetVolume(string channel) => volumes.TryGetValue(channel, out var v) ? v : 1f;

        public void SetVolume(string channel, float volume)
        {
            volumes[channel] = Math.Max(0f, Math.Min(1f, volume));
            foreach (var v in voices) Apply(v);
        }

        public Voice Play(string path, string channel, float volume = 1f, float pitch = 1f, bool loop = false)
        {
            var voice = new Voice { Path = path, Channel = channel, Volume = volume };
            voice.Device = world.Audio.Play(path, Effective(voice), pitch, loop);
            voices.Add(voice);
            return voice;
        }

        public void PlayMusic(string path, float fade = 1f, float volume = 1f, bool loop = true)
        {
            if (music != null && music.IsPlaying && music.Path == path && !music.StopAfterFade) return;
            if (music != null) StartFade(music, music.Fade, 0f, fade, stop: true);
            music = new Voice { Path = path, Channel = "music", Volume = volume, Fade = fade > 0 ? 0f : 1f };
            music.Device = world.Audio.Play(path, Effective(music), 1f, loop);
            voices.Add(music);
            if (fade > 0) StartFade(music, 0f, 1f, fade, stop: false);
        }

        public void StopMusic(float fade = 1f)
        {
            if (music == null) return;
            if (fade > 0) StartFade(music, music.Fade, 0f, fade, stop: true);
            else music.Stop();
            music = null;
        }

        public bool IsMusicPlaying(string? path = null) =>
            music != null && music.IsPlaying && (path == null || music.Path == path);

        public void StopChannel(string channel, float fade = 0f)
        {
            foreach (var v in voices.ToArray())
            {
                if (channel != "all" && v.Channel != channel) continue;
                if (fade > 0) StartFade(v, v.Fade, 0f, fade, stop: true);
                else v.Stop();
                if (v == music) music = null;
            }
        }

        float Effective(Voice v) => v.Volume * v.Fade * GetVolume(v.Channel) * GetVolume(Master);

        void Apply(Voice v)
        {
            if (v.Device != null && !v.Stopped) v.Device.Volume = Effective(v);
        }

        static void StartFade(Voice v, float from, float to, float seconds, bool stop)
        {
            v.FadeFrom = from;
            v.FadeTo = to;
            v.FadeTime = 0;
            v.FadeLength = Math.Max(0.0001f, seconds);
            v.StopAfterFade = stop;
            v.Fade = from;
        }

        internal void Step(double realDt)
        {
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                var v = voices[i];
                if (v.FadeLength > 0)
                {
                    v.FadeTime += (float)realDt;
                    float k = Math.Min(1f, v.FadeTime / v.FadeLength);
                    v.Fade = v.FadeFrom + (v.FadeTo - v.FadeFrom) * k;
                    Apply(v);
                    if (k >= 1)
                    {
                        v.FadeLength = 0;
                        if (v.StopAfterFade) v.Stop();
                    }
                }
                if (v.Stopped || v.Device == null || !v.Device.IsPlaying) voices.RemoveAt(i);
            }
        }
    }
}

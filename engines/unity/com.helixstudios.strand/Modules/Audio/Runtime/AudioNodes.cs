#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Audio
{
    /// <summary>The <c>audio</c> module: sounds and music by channel, with volumes and fades.</summary>
    public sealed class AudioModule : IStrandNodeProvider
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] SoundChannels = { "sfx", "ambient", "voice", "ui" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] AllChannels = { "master", "sfx", "ambient", "voice", "music", "ui" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] StopChannels = { "all", "sfx", "ambient", "voice", "music", "ui" };

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction("audio.sound.play@1", "Play sound", () => new PlaySound(),
                    Asset("clip").WithHint("audio"), Labeled(Enum("channel", "sfx", SoundChannels)), Number("volume", 1), Number("pitch", 1),
                    Enum("space", "2d", "2d", "3d").WithOptionLabel("2d", "in 2D").WithOptionLabel("3d", "in 3D")
                        .WithDescription("3D plays at the position of the 'at' object, so it gets quieter with distance."),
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
            catalog.Add(NodeDescriptor.Instruction("audio.ambient.play@1", "Play ambient", () => PlayAmbient.Shared,
                    Asset("clip").WithHint("audio"), Number("fade", 1), Number("volume", 1),
                    Enum("space", "2d", "2d", "3d").WithOptionLabel("2d", "everywhere").WithOptionLabel("3d", "around an object")
                        .WithDescription("Around an object: heard near the 'at' object, silent at 'range' meters."),
                    Object("at"), Number("range", 15))
                .WithDescription("Plays a looping ambient sound that fades in: wind, rain, a river, a crowd. Several can play at once; playing one that is already on does nothing.")
                .WithIcon("wind").WithSummary("Play ambient {clip}[ {space}][ with a {fade} s fade]"));
            catalog.Add(NodeDescriptor.Instruction("audio.ambient.stop@1", "Stop ambient", () => StopAmbient.Shared,
                    Asset("clip").WithHint("audio").WithDescription("Leave empty to stop every ambient sound."), Number("fade", 1))
                .WithDescription("Fades out an ambient sound, or all of them.")
                .WithIcon("wind").WithSummary("Stop ambient[ {clip}][ with a {fade} s fade]"));
            catalog.Add(NodeDescriptor.Instruction("audio.voice.play@1", "Play voice", () => new PlayVoice(),
                    Asset("clip").WithHint("audio"), Object("speaker").WithDescription("Who says it. A speaker says one line at a time: a new line stops the old one."),
                    Number("volume", 1), Bool("3d").WithDescription("Heard from the speaker's position, quieter far away."),
                    Enum("mode", "continue", "continue", "wait").WithOptionLabel("continue", "without waiting").WithOptionLabel("wait", "and wait"))
                .WithDescription("Plays a voice line on the Voice channel: barks, lines of dialogue, a narrator.")
                .WithIcon("audio-lines").WithSummary("{speaker} says {clip}[ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction("audio.channel.fade@1", "Fade volume", () => FadeVolume.Shared,
                    Labeled(Enum("channel", "music", AllChannels)), Number("volume", 0.3), Number("seconds", 1))
                .WithDescription("Changes a channel's volume smoothly: lower the music while someone talks, then bring it back.")
                .WithIcon("sliders-horizontal").WithSummary("Fade {channel} volume to {volume} in {seconds} s"));
            catalog.Add(NodeDescriptor.Instruction("audio.mixer.snapshot@1", "Mixer snapshot", () => MixerSnapshot.Shared,
                    Asset("snapshot").WithHint("audio-snapshot"), Number("seconds", 1))
                .WithDescription("Blends an Audio Mixer to one of its snapshots: muffled sound underwater, an echo in a cave. Send channels to the mixer with an Audio Mixer Routing component.")
                .WithIcon("blend").WithSummary("Blend the mixer to {snapshot} in {seconds} s"));
            catalog.Add(NodeDescriptor.ForCondition("audio.music.is-playing@1", "Music is playing",
                    c => StrandAudio.IsMusicPlaying(Targets.Asset<AudioClip>(c, "clip")), Asset("clip").WithHint("audio"))
                .WithDescription("True while music plays. Choose a clip to check for that track.")
                .WithIcon("music-2").WithSummary("Music is playing[ {clip}]"));
        }

        static ParamDescriptor Labeled(ParamDescriptor channel)
        {
            foreach (var v in channel.EnumValues)
                channel.WithOptionLabel(v, v switch { "sfx" => "SFX", "ui" => "UI", _ => char.ToUpperInvariant(v[0]) + v.Substring(1) });
            return channel;
        }
    }

    sealed class PlaySound : Instruction
    {
        AudioSource? source;
        AudioClip? clip;

        protected override Step Enter(InstructionContext ctx)
        {
            clip = Targets.Asset<AudioClip>(ctx, "clip");
            if (clip == null) throw new StrandException(ErrorCodes.InvalidValue, "Play sound: choose a clip");
            Vector3? position = ctx.Enum("space") == "3d" ? Targets.GameObject(ctx, "at").transform.position : (Vector3?)null;
            source = StrandAudio.Play(clip, ctx.Enum("channel"), (float)ctx.Number("volume"), (float)ctx.Number("pitch"), position);
            return ctx.Enum("mode") == "wait" ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) =>
            source == null || !source.isPlaying || source.clip != clip ? Step.Next : Step.Running;
    }

    sealed class PlayMusic : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly PlayMusic Shared = new PlayMusic();

        protected override Step Enter(InstructionContext ctx)
        {
            var clip = Targets.Asset<AudioClip>(ctx, "clip") ?? throw new StrandException(ErrorCodes.InvalidValue, "Play music: choose a clip");
            StrandAudio.PlayMusic(clip, (float)ctx.Number("fade"), (float)ctx.Number("volume"), ctx.Bool("loop"));
            return Step.Next;
        }
    }

    sealed class StopMusic : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly StopMusic Shared = new StopMusic();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandAudio.StopMusic((float)ctx.Number("fade"));
            return Step.Next;
        }
    }

    sealed class SetVolume : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly SetVolume Shared = new SetVolume();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandAudio.SetVolume(ctx.Enum("channel"), (float)ctx.Number("volume"));
            return Step.Next;
        }
    }

    sealed class StopChannel : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly StopChannel Shared = new StopChannel();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandAudio.StopChannel(ctx.Enum("channel"), (float)ctx.Number("fade"));
            return Step.Next;
        }
    }

    sealed class PlayAmbient : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly PlayAmbient Shared = new PlayAmbient();

        protected override Step Enter(InstructionContext ctx)
        {
            var clip = Targets.Asset<AudioClip>(ctx, "clip") ?? throw new StrandException(ErrorCodes.InvalidValue, "Play ambient: choose a clip");
            bool around = ctx.Enum("space") == "3d";
            Vector3? position = around ? Targets.GameObject(ctx, "at").transform.position : (Vector3?)null;
            StrandAudio.PlayAmbient(clip, (float)ctx.Number("fade"), (float)ctx.Number("volume"), position, around ? Mathf.Max(1f, (float)ctx.Number("range")) : 0f);
            return Step.Next;
        }
    }

    sealed class StopAmbient : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly StopAmbient Shared = new StopAmbient();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandAudio.StopClip("ambient", Targets.Asset<AudioClip>(ctx, "clip"), (float)ctx.Number("fade"));
            return Step.Next;
        }
    }

    sealed class PlayVoice : Instruction
    {
        AudioSource? source;
        AudioClip? clip;

        protected override Step Enter(InstructionContext ctx)
        {
            clip = Targets.Asset<AudioClip>(ctx, "clip") ?? throw new StrandException(ErrorCodes.InvalidValue, "Play voice: choose a clip");
            var speaker = Targets.GameObject(ctx, "speaker");
            source = StrandAudio.PlayVoice(clip, speaker, (float)ctx.Number("volume"), ctx.Bool("3d") ? speaker.transform.position : (Vector3?)null);
            return ctx.Enum("mode") == "wait" ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) =>
            source == null || !source.isPlaying || source.clip != clip ? Step.Next : Step.Running;
    }

    sealed class FadeVolume : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly FadeVolume Shared = new FadeVolume();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandAudio.FadeVolume(ctx.Enum("channel"), (float)ctx.Number("volume"), (float)ctx.Number("seconds"));
            return Step.Next;
        }
    }

    sealed class MixerSnapshot : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly MixerSnapshot Shared = new MixerSnapshot();

        protected override Step Enter(InstructionContext ctx)
        {
            var snapshot = Targets.Asset<UnityEngine.Audio.AudioMixerSnapshot>(ctx, "snapshot")
                ?? throw new StrandException(ErrorCodes.InvalidValue, "Mixer snapshot: choose a snapshot of an Audio Mixer");
            snapshot.TransitionTo(Mathf.Max(0f, (float)ctx.Number("seconds")));
            return Step.Next;
        }
    }
}

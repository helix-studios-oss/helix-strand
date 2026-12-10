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
}

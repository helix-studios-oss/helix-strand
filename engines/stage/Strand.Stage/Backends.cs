using System.Numerics;

namespace Strand.Stage
{
    /// <summary>
    /// The input devices a Stage host reads: keys and buttons by the names bindings use
    /// (<c>space</c>, <c>a</c>, <c>f5</c>, <c>leftShift</c>, <c>upArrow</c>; <c>leftButton</c>;
    /// <c>buttonSouth</c>, <c>dpad/up</c>), stick axes and the pointer in scene coordinates.
    /// </summary>
    public interface IStageInput
    {
        bool IsKeyDown(string key);
        bool IsMouseDown(string button);
        bool IsGamepadDown(string control);
        /// <summary>A gamepad axis: <c>leftX</c>, <c>leftY</c>, <c>rightX</c>, <c>rightY</c> (y up, -1 to 1), <c>leftTrigger</c>, <c>rightTrigger</c> (0 to 1).</summary>
        float GamepadAxis(string axis);
        /// <summary>The pointer (mouse or touch) in scene coordinates.</summary>
        Vector2 Pointer { get; }
    }

    /// <summary>A Stage host's sound output. Paths are absolute file paths.</summary>
    public interface IStageAudio
    {
        /// <summary>Starts a sound, or returns null when it cannot be played.</summary>
        IStageVoice? Play(string path, float volume, float pitch, bool loop);
    }

    /// <summary>One playing sound.</summary>
    public interface IStageVoice
    {
        float Volume { set; }
        bool IsPlaying { get; }
        void Stop();
    }

    /// <summary>No devices: nothing is pressed and the pointer is at the origin. For tests and servers.</summary>
    public sealed class NoInput : IStageInput
    {
        public static readonly NoInput Instance = new NoInput();
        public bool IsKeyDown(string key) => false;
        public bool IsMouseDown(string button) => false;
        public bool IsGamepadDown(string control) => false;
        public float GamepadAxis(string axis) => 0;
        public Vector2 Pointer => Vector2.Zero;
    }

    /// <summary>Silence: sounds are counted but not played. For tests and servers.</summary>
    public sealed class NoAudio : IStageAudio
    {
        public int Played { get; private set; }
        public string? LastPath { get; private set; }

        public IStageVoice? Play(string path, float volume, float pitch, bool loop)
        {
            Played++;
            LastPath = path;
            return null;
        }
    }
}

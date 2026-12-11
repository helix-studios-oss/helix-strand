#nullable enable
using Godot;

namespace Strand.GodotEngine.Tests
{
    /// <summary>A node with a method and a signal, for Call method and Emit signal.</summary>
    public partial class TestTarget : Node
    {
        [Signal] public delegate void PingedEventHandler();

        public int Bumped { get; private set; }

        public void Bump(int amount) => Bumped += amount;
    }
}

#nullable enable
using UnityEngine;

namespace Strand.Modules.Input
{
    /// <summary>
    /// Shows a string field as an input binding in the Inspector: the text, plus a ▾ menu of common keys,
    /// buttons, sticks and the project's Input Actions. See <see cref="InputBinding"/> for the format.
    /// </summary>
    public sealed class StrandInputAttribute : PropertyAttribute
    {
        public StrandInputAttribute(bool direction = false) => Direction = direction;

        /// <summary>The binding is read as a direction (a stick, WASD), so the menu lists those first.</summary>
        public bool Direction { get; }
    }
}

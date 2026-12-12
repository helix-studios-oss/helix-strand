#nullable enable
using System;

namespace Strand.Unity
{
    /// <summary>
    /// Names a type that the Inspector lets you pick from a searchable list with icons, such as a Shot Camera's
    /// shot type or a Character's Player, Driver or Rotation. Put it on [Serializable] classes used through a
    /// [SerializeReference] field.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class StrandTypeAttribute : Attribute
    {
        public StrandTypeAttribute(string title) => Title = title;

        public string Title { get; }

        /// <summary>A Lucide icon name.</summary>
        public string Icon { get; set; } = "circle-dot";

        /// <summary>One or two sentences shown under the picker.</summary>
        public string Description { get; set; } = "";

        /// <summary>Position in the list.</summary>
        public int Order { get; set; } = 100;

        /// <summary>The type's attribute, or one named after the type when it has none.</summary>
        public static StrandTypeAttribute Of(Type type) =>
            (StrandTypeAttribute?)GetCustomAttribute(type, typeof(StrandTypeAttribute)) ?? new StrandTypeAttribute(type.Name);
    }

    /// <summary>
    /// Makes a [Serializable] class a foldout section in Strand Inspectors (a "system" such as Zoom or
    /// Footsteps), with an icon in its header. A bool field named <c>enabled</c> becomes the header's toggle.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Field, Inherited = false)]
    public sealed class StrandSectionAttribute : Attribute
    {
        /// <summary>A Lucide icon name.</summary>
        public string Icon { get; set; } = "circle-dot";

        /// <summary>A title instead of the field's name.</summary>
        public string Title { get; set; } = "";
    }
}

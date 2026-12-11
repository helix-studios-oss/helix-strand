using System.Collections.Generic;
using Strand.Documents;
using Strand.Runtime;

namespace Strand.Stage
{
    /// <summary>
    /// An Event attached to an object of a scene: its document, its References and, once loaded, its
    /// instance in the world's Host. It is the Event's owner; local variables belong to its object.
    /// </summary>
    public sealed class StageEvent
    {
        internal StageEvent(StageObject obj, EventDocument document, bool enabled, IReadOnlyList<string> references, SceneEventData data)
        {
            Object = obj;
            Document = document;
            DocumentEnabled = enabled;
            References = references;
            Data = data;
        }

        public StageObject Object { get; }
        public EventDocument Document { get; }
        public SceneEventData Data { get; }

        /// <summary>What <c>"#index"</c> means in the document: an object path or an asset path.</summary>
        public IReadOnlyList<string> References { get; }

        /// <summary>The document's own enabled flag. The Event runs while this is true and its object is active.</summary>
        public bool DocumentEnabled { get; }

        /// <summary>The loaded Event, or null when the document could not be loaded.</summary>
        public EventInstance? Instance { get; internal set; }

        /// <summary>The reference at an index, or null.</summary>
        public string? Reference(int index) => index >= 0 && index < References.Count ? References[index] : null;

        public override string ToString() => $"{Object.Path} › {Document.Name ?? Document.Id}";
    }
}

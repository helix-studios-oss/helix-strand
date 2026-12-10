#nullable enable
using UnityEditor;
using UnityEngine.UIElements;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Opens the Strand Guide, the interactive manual inside the Editor. Pages are named
    /// <c>home</c>, <c>node:&lt;id&gt;</c>, <c>topic:&lt;id&gt;</c>, <c>term:&lt;id&gt;</c>, <c>glossary</c>,
    /// <c>lesson:&lt;id&gt;</c>, <c>module:&lt;id&gt;</c>, <c>nodes:trigger</c> and <c>demos</c>.
    /// </summary>
    public static class StrandGuide
    {
        [MenuItem("Tools/Strand/Guide", false, 0)]
        public static void Open() => StrandGuideWindow.OpenPage("home");

        public static void OpenNode(string nodeId) => StrandGuideWindow.OpenPage("node:" + nodeId);
        public static void OpenTopic(string topicId) => StrandGuideWindow.OpenPage("topic:" + topicId);
        public static void OpenTerm(string termId) => StrandGuideWindow.OpenPage("term:" + termId);
        public static void OpenPage(string page) => StrandGuideWindow.OpenPage(page);

        /// <summary>The "?" button: opens a guide page.</summary>
        public static Button HelpButton(string page, string tooltip, float size = 16) =>
            StrandEditorStyles.IconButton("circle-help", tooltip, () => OpenPage(page), size);

        [MenuItem("Tools/Strand/Glossary", false, 1)]
        static void OpenGlossary() => OpenPage("glossary");
    }
}

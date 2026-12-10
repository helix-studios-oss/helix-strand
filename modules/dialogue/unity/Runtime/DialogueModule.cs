#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// The <c>dialogue</c> module in Unity: adds its nodes, shows conversations in the Strand Dialogue UI
    /// and names speakers with their Strand Speaker component.
    /// </summary>
    public sealed class DialogueModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => DialogueNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            var service = DialogueService.Of(host);
            service.View = new BoxProxy(service);
            service.SpeakerName = SpeakerName;
        }

        static string SpeakerName(object speaker)
        {
            var go = speaker as GameObject ?? (speaker as Component)?.gameObject;
            if (go == null) return speaker?.ToString() ?? "";
            return go.TryGetComponent<StrandSpeaker>(out var s) ? s.DisplayName : go.name;
        }

        /// <summary>Finds or creates the scene's Strand Dialogue UI when the first line shows.</summary>
        sealed class BoxProxy : IDialogueView
        {
            readonly DialogueService service;
            bool warned;

            public BoxProxy(DialogueService service) { this.service = service; }

            StrandDialogueUI? UI(bool create)
            {
                var ui = StrandDialogueUI.Find(create);
                if (ui == null && create && !warned)
                {
                    warned = true;
                    Debug.LogWarning("[Strand] The dialogue box needs the Unity UI package (com.unity.ugui). Lines go on by themselves without it.");
                }
                return ui;
            }

            public void ShowLine(DialogueLine line)
            {
                var ui = UI(create: true);
                if (ui != null) ui.ShowLine(service, line);
                else service.Continue();
            }

            public void ShowChoices(System.Collections.Generic.IReadOnlyList<string> options)
            {
                var ui = UI(create: true);
                if (ui != null) ui.ShowChoices(service, options);
                else service.Choose(0);
            }

            public void ClearLine() => UI(create: false)?.ClearLine();

            public void Hide() => UI(create: false)?.Hide();
        }
    }
}

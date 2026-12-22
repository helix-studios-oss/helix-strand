#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Save;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;
#if STRAND_CAMERA
using Strand.Modules.Camera;
#endif

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// The <c>dialogue</c> module in Unity: adds its nodes, shows conversations in the Strand Dialogue UI,
    /// names speakers with their Strand Speaker (or its actor), shows each speaker's camera shot during
    /// its lines and saves visited tags with the Save module.
    /// </summary>
    public sealed class DialogueModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => DialogueNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            var service = DialogueService.Of(host);
            service.View = new BoxProxy(host, service);
            service.SpeakerName = SpeakerName;
            StrandSaveSystem.RegisterGlobalPart("dialogue",
                () =>
                {
                    var h = StrandRunner.Host;
                    return h != null ? DialogueService.Of(h).Write() : null;
                },
                data => DialogueService.Of(StrandRunner.EnsureHost()).Read(data));
        }

        static string SpeakerName(object speaker)
        {
            var go = StrandSpeaker.GameObjectOf(speaker);
            if (go == null) return speaker?.ToString() ?? "";
            return go.TryGetComponent<StrandSpeaker>(out var s) ? s.DisplayName : go.name;
        }

        /// <summary>Finds or creates the scene's Strand Dialogue UI when the first line shows.</summary>
        sealed class BoxProxy : IDialogueView
        {
            readonly Host host;
            readonly DialogueService service;
            bool warned;

            public BoxProxy(Host host, DialogueService service)
            {
                this.host = host;
                this.service = service;
            }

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
                Frame(line);
                var ui = UI(create: true);
                if (ui != null) ui.ShowLine(service, line);
                else service.Continue();
            }

            public void ShowChoices(IReadOnlyList<DialogueOption> options, double seconds)
            {
                var ui = UI(create: true);
                if (ui != null) ui.ShowChoices(service, options, seconds);
                else service.Choose(First(options));
            }

            static int First(IReadOnlyList<DialogueOption> options)
            {
                for (int i = 0; i < options.Count; i++) if (options[i].Enabled) return i;
                return -1;
            }

            public void ClearLine() => UI(create: false)?.ClearLine();

            public void Hide()
            {
                UI(create: false)?.Hide();
                Unframe();
            }

            public void ShowBubble(object speaker, string text, double seconds) => UI(create: true)?.ShowBubble(speaker, text, seconds);

#if STRAND_CAMERA
            object? before;
            readonly List<object> shown = new List<object>();

            /// <summary>Shows the line's camera shot, else its speaker's; remembers the shot to come back to.</summary>
            void Frame(DialogueLine line)
            {
                object? shot = line.Shot ?? StrandSpeaker.Of(line.Speaker)?.Shot;
                if (shot == null) return;
                var cameras = CameraService.Of(host);
                if (shown.Count == 0) before = cameras.Current?.Object;
                try
                {
                    cameras.Change(shot);
                    if (!shown.Contains(shot)) shown.Add(shot);
                }
                catch (StrandException e)
                {
                    Debug.LogWarning("[Strand] Dialogue camera: " + e.Message);
                }
            }

            /// <summary>The conversation ended: back to the shot from before it, with the dialogue shots out of the camera's history.</summary>
            void Unframe()
            {
                if (shown.Count == 0) return;
                var cameras = CameraService.Of(host);
                if (before != null && cameras.TryGetShot(before, out _)) cameras.Change(before);
                foreach (var shot in shown) cameras.Forget(shot);
                shown.Clear();
                before = null;
            }
#else
            void Frame(DialogueLine line) { }
            void Unframe() { }
#endif
        }
    }
}

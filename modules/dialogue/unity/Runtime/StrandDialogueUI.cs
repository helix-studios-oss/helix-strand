#nullable enable
// Without Unity UI (com.unity.ugui) the window settings are unused.
#pragma warning disable CS0414
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// The dialogue box: the speaker's name and portrait, the line typed letter by letter, and the
    /// options of a Choice. The continue input finishes the typing, then goes on; number keys, the
    /// arrows or a click pick an option. Strand adds one to the scene with the first line; add it
    /// yourself to change its settings.
    /// </summary>
    [AddComponentMenu("Strand/Dialogue UI")]
    [DisallowMultipleComponent]
    public sealed class StrandDialogueUI : MonoBehaviour
    {
        [Tooltip("Letters typed per second. 0 shows the whole line at once.")]
        [Min(0)]
        [SerializeField] float lettersPerSecond = 50f;
        [Tooltip("Input that finishes typing and goes on (input bindings, separated by |).")]
        [SerializeField] string continueInput = "<Keyboard>/space|<Keyboard>/enter|<Mouse>/leftButton|<Gamepad>/buttonSouth";
        [Tooltip("Input that moves the highlighted option.")]
        [SerializeField] string upInput = "<Keyboard>/upArrow|<Keyboard>/w|<Gamepad>/dpad/up";
        [SerializeField] string downInput = "<Keyboard>/downArrow|<Keyboard>/s|<Gamepad>/dpad/down";
        [SerializeField] int sortingOrder = 60;

        DialogueService? service;
        DialogueLine? line;
        readonly List<string> options = new List<string>();
        float typed;
        int shownFrame = -1, highlighted;
        readonly Dictionary<string, bool> held = new Dictionary<string, bool>();

        /// <summary>True while the box is on screen.</summary>
        public bool IsShowing => line != null || options.Count > 0;

        /// <summary>The box in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandDialogueUI? Find(bool create)
        {
#if STRAND_UGUI
            var ui = FindAnyObjectByType<StrandDialogueUI>(FindObjectsInactive.Include);
            if (ui != null) return ui;
            return create ? new GameObject("Strand Dialogue UI").AddComponent<StrandDialogueUI>() : null;
#else
            return null;
#endif
        }

        public void ShowLine(DialogueService dialogue, DialogueLine newLine)
        {
            service = dialogue;
            line = newLine;
            options.Clear();
            typed = lettersPerSecond > 0 ? 0 : float.MaxValue;
            shownFrame = Time.frameCount;
#if STRAND_UGUI
            Build();
            canvas!.gameObject.SetActive(true);
            box!.gameObject.SetActive(true);
            DrawLine();
            DrawChoices();
#endif
        }

        public void ShowChoices(DialogueService dialogue, IReadOnlyList<string> choices)
        {
            service = dialogue;
            options.Clear();
            options.AddRange(choices);
            highlighted = 0;
            typed = float.MaxValue; // the line above the options shows whole
            shownFrame = Time.frameCount;
#if STRAND_UGUI
            Build();
            canvas!.gameObject.SetActive(true);
            box!.gameObject.SetActive(line != null);
            DrawLine();
            DrawChoices();
#endif
        }

        /// <summary>Between lines: hides the box (the conversation goes on).</summary>
        public void ClearLine()
        {
            line = null;
            options.Clear();
#if STRAND_UGUI
            if (box != null) box.gameObject.SetActive(false);
            if (choiceList != null) StrandUI.Clear(choiceList);
#endif
        }

        public void Hide()
        {
            ClearLine();
#if STRAND_UGUI
            if (canvas != null) canvas.gameObject.SetActive(false);
#endif
        }

        bool Pressed(string binding)
        {
            bool now = !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);
            held.TryGetValue(binding, out bool before);
            held[binding] = now;
            return now && !before;
        }

        void Update()
        {
            bool next = Pressed(continueInput), up = Pressed(upInput), down = Pressed(downInput);
            int number = -1;
            for (int i = 0; i < 9; i++)
                if (Pressed("<Keyboard>/" + (i + 1))) number = i;
            if (service == null || !IsShowing || Time.frameCount == shownFrame) { Animate(); return; }

            if (options.Count > 0)
            {
                if (number >= 0 && number < options.Count) Pick(number);
                else if (up) { highlighted = (highlighted + options.Count - 1) % options.Count; Highlight(); }
                else if (down) { highlighted = (highlighted + 1) % options.Count; Highlight(); }
                else if (next && !PointerOverOption()) Pick(highlighted);
            }
            else if (line != null && next)
            {
                if (typed < line.Text.Length) typed = float.MaxValue;
                else service.Continue();
            }
            Animate();
        }

        void Pick(int index)
        {
            if (service == null || index < 0 || index >= options.Count) return;
            service.Choose(index);
        }

#if STRAND_UGUI
        Canvas? canvas;
        RectTransform? box, choiceList, portraitFrame;
        Image? portrait, nameTagPanel;
        Text? nameTag, body, more;
        readonly List<Image> choiceBackgrounds = new List<Image>();

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Dialogue", sortingOrder, transform);

            box = StrandUI.Rect("Box", canvas.transform, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1040, 176));
            StrandUI.Panel(box, StrandUI.Surface);

            portraitFrame = StrandUI.Rect("Portrait", box, new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(140, 140));
            StrandUI.Panel(portraitFrame, StrandUI.Raised);
            portrait = StrandUI.Fill("Image", portraitFrame, 6).gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;

            var tag = StrandUI.Rect("Name", box, new Vector2(0, 1), new Vector2(18, 20), new Vector2(240, 36));
            nameTagPanel = StrandUI.Panel(tag, StrandUI.AccentDark);
            nameTag = StrandUI.Text(StrandUI.Fill("Text", tag, 6), "", 18, StrandUI.TextColor, TextAnchor.MiddleCenter, bold: true);

            body = StrandUI.Text(StrandUI.Rect("Text", box, new Vector2(0, 1), new Vector2(28, -30), new Vector2(980, 120)), "", 22, StrandUI.TextColor);
            body.supportRichText = false;
            more = StrandUI.Text(StrandUI.Rect("More", box, new Vector2(1, 0), new Vector2(-18, 10), new Vector2(30, 30)), "▼", 18, StrandUI.Accent, TextAnchor.MiddleCenter);

            choiceList = StrandUI.Rect("Choices", canvas.transform, new Vector2(1, 0), new Vector2(-120, 214), new Vector2(460, 0));
            StrandUI.Column(choiceList, 8);
            var layout = choiceList.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.LowerRight;
            choiceList.pivot = new Vector2(1, 0);
        }

        void DrawLine()
        {
            if (line == null) return;
            bool narration = string.IsNullOrEmpty(line.Name);
            var go = line.Speaker as GameObject ?? (line.Speaker as Component)?.gameObject;
            StrandSpeaker? speaker = go != null ? go.GetComponent<StrandSpeaker>() : null;
            var picture = speaker != null ? speaker.Portrait : null;

            nameTagPanel!.gameObject.SetActive(!narration);
            nameTag!.text = line.Name;
            nameTagPanel.color = speaker != null ? Darker(speaker.Color) : StrandUI.AccentDark;
            var tagRect = (RectTransform)nameTagPanel.transform;
            tagRect.sizeDelta = new Vector2(Mathf.Clamp(nameTag.preferredWidth + 36, 120, 420), 36);

            portraitFrame!.gameObject.SetActive(picture != null);
            portrait!.sprite = picture;
            float left = picture != null ? 176 : 28;
            tagRect.anchoredPosition = new Vector2(picture != null ? 176 : 18, 20);
            var bodyRect = (RectTransform)body!.transform;
            bodyRect.anchoredPosition = new Vector2(left, -30);
            bodyRect.sizeDelta = new Vector2(box!.sizeDelta.x - left - 40, 120);
            body.fontStyle = narration ? FontStyle.Italic : FontStyle.Normal;
            body.color = narration ? StrandUI.Muted : StrandUI.TextColor;
            Animate();
        }

        void DrawChoices()
        {
            StrandUI.Clear(choiceList!);
            choiceBackgrounds.Clear();
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var rect = new GameObject("Option " + (i + 1), typeof(RectTransform)).GetComponent<RectTransform>();
                rect.SetParent(choiceList, false);
                rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
                var button = StrandUI.Button(rect, $"{i + 1}.  {options[i]}", 18, StrandUI.Raised, () => Pick(index), TextAnchor.MiddleLeft);
                choiceBackgrounds.Add((Image)button.targetGraphic);
            }
            Highlight();
        }

        void Highlight()
        {
            for (int i = 0; i < choiceBackgrounds.Count; i++)
                choiceBackgrounds[i].color = i == highlighted ? StrandUI.AccentDark : StrandUI.Raised;
        }

        bool PointerOverOption()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || !events.IsPointerOverGameObject()) return false;
            return InputBinding.IsHeld("<Mouse>/leftButton");
        }

        void Animate()
        {
            if (body == null || line == null) return;
            if (typed < line.Text.Length) typed += lettersPerSecond * Time.unscaledDeltaTime;
            int shown = Mathf.Min(line.Text.Length, Mathf.FloorToInt(typed));
            body.text = shown >= line.Text.Length ? line.Text : line.Text.Substring(0, shown);
            bool done = shown >= line.Text.Length;
            more!.gameObject.SetActive(done && options.Count == 0 && line.Seconds <= 0);
            if (more.gameObject.activeSelf) more.color = new Color(more.color.r, more.color.g, more.color.b, 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f));
        }

        static Color Darker(Color c) => new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 1f);
#else
        void Highlight() { }
        void Animate() { }
        bool PointerOverOption() => false;
#endif
    }
}

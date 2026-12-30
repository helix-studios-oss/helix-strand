#nullable enable
using UnityEditor;
using UnityEngine;
#if STRAND_UGUI
using Strand.Modules.Input;
using UnityEngine.UI;
#endif

namespace Strand.Unity.Editing
{
    /// <summary>A line of the controls panel: a binding (its picture follows the device in use) or fixed words, and what it does.</summary>
    public readonly struct HelpRow
    {
        public readonly string Binding, Fixed, Text;
        HelpRow(string binding, string words, string text) { Binding = binding; Fixed = words; Text = text; }
        public static HelpRow Of(string binding, string text) => new HelpRow(binding, "", text);
        public static HelpRow Words(string words, string text) => new HelpRow("", words, text);
    }

    /// <summary>The panel of controls of a demo.</summary>
    public static class DemoHelp
    {
        /// <summary>The controls, always on screen at the left (rich text lines). Needs uGUI.</summary>
        public static void Show(params string[] lines)
        {
#if STRAND_UGUI
            var panel = HelpPanel(new Vector2(250, 400));
            var label = new GameObject("Controls", typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            label.SetParent(panel, false);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(18, 14);
            label.offsetMax = new Vector2(-14, -14);
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 16;
            text.lineSpacing = 1.15f;
            text.color = new Color(0.92f, 0.93f, 0.95f);
            text.alignment = TextAnchor.UpperLeft;
            text.raycastTarget = false;
            text.text = string.Join("\n", lines);
#endif
        }

        /// <summary>
        /// The controls, always on screen at the left: one row per control with the button's picture for the device in
        /// use (an Input Prompt of the Input module), so it shows Space on the keyboard and A, Cross or B on a gamepad.
        /// </summary>
        public static void Show(string title, params HelpRow[] rows)
        {
#if STRAND_UGUI
            const float Row = 28, Top = 50, Key = 62, Box = Key - 8;
            var panel = HelpPanel(new Vector2(270, Top + rows.Length * Row + 14));
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text Label(string name, Transform parent, Vector2 at, Vector2 size, string text, int fontSize, bool bold, TextAnchor align = TextAnchor.MiddleLeft)
            {
                var rect = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = at;
                rect.sizeDelta = size;
                var t = rect.GetComponent<Text>();
                t.font = font;
                t.fontSize = fontSize;
                t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                t.color = new Color(0.92f, 0.93f, 0.95f);
                t.alignment = align;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = text;
                return t;
            }
            Label("Title", panel, new Vector2(18, -12), new Vector2(230, 30), title, 20, true);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = new GameObject("Row " + (i + 1) + " " + rows[i].Text, typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(panel, false);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(0, 1);
                row.anchoredPosition = new Vector2(18, -Top - i * Row);
                row.sizeDelta = new Vector2(240, Row);
                Label("Text", row, new Vector2(Key, 0), new Vector2(240 - Key, Row), rows[i].Text, 15, false);
                if (rows[i].Binding.Length == 0)
                {
                    Label("Key", row, Vector2.zero, new Vector2(Box, Row), rows[i].Fixed, 14, true, TextAnchor.MiddleCenter);
                    continue;
                }
                // The picture, centred in the key column; without one (WASD) the bold name of the key instead.
                var glyph = new GameObject("Prompt", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                glyph.SetParent(row, false);
                // Centre pivot: Preserve Aspect places the picture around it.
                glyph.anchorMin = glyph.anchorMax = new Vector2(0, 1);
                glyph.pivot = new Vector2(0.5f, 0.5f);
                glyph.anchoredPosition = new Vector2(Box / 2, -Row / 2);
                glyph.sizeDelta = new Vector2(Box, Row - 4);
                var image = glyph.GetComponent<Image>();
                image.raycastTarget = false;
                var prompt = glyph.gameObject.AddComponent<StrandInputPrompt>();
                prompt.binding = rows[i].Binding;
                prompt.image = image;
                prompt.label = Label("Key", glyph, Vector2.zero, new Vector2(Box, Row - 4), "", 14, true, TextAnchor.MiddleCenter);
                prompt.Refresh();
            }
#endif
        }

#if STRAND_UGUI
        static RectTransform HelpPanel(Vector2 size)
        {
            var canvas = new GameObject("Help", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(canvas.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 0.5f);
            panel.anchoredPosition = new Vector2(24, 0);
            panel.sizeDelta = size;
            var image = panel.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = new Color(0.08f, 0.09f, 0.11f, 0.6f);
            image.raycastTarget = false;
            return panel;
        }
#endif
    }
}

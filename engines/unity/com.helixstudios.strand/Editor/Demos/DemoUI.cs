#nullable enable
#if STRAND_UGUI
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strand.Unity.Editing
{
    /// <summary>Small uGUI builders for the demo scenes: a 1280×720 canvas, panels, texts and buttons.</summary>
    internal static class DemoUI
    {
        static Font? font;
        static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Sprite? Rounded => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        public static Sprite? Circle => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        public static Canvas Canvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>An EventSystem with the Input System's UI module when it is installed.</summary>
        public static void EventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (module != null) go.AddComponent(module);
            else go.AddComponent<StandaloneInputModule>();
        }

        /// <summary>A RectTransform centered on its parent, at a position from the center.</summary>
        public static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>A RectTransform that fills its parent.</summary>
        public static RectTransform Fill(string name, Transform parent)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Panel(RectTransform rect, string hex, Sprite? sprite = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = StrandEditorStyles.Hex(hex);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        public static Text Text(RectTransform rect, string text, int size, string hex = "#FFFFFF", TextAnchor align = TextAnchor.MiddleCenter, bool bold = false)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = StrandEditorStyles.Hex(hex);
            label.alignment = align;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        public static Text Label(string name, Transform parent, Vector2 position, Vector2 size, string text, int fontSize,
            string hex = "#FFFFFF", TextAnchor align = TextAnchor.MiddleCenter, bool bold = false) =>
            Text(Rect(name, parent, position, size), text, fontSize, hex, align, bold);

        /// <summary>A rounded button with a label child that fills it.</summary>
        public static Button Button(string name, Transform parent, Vector2 position, Vector2 size, string hex, string label, int fontSize, string? labelName = null)
        {
            var rect = Rect(name, parent, position, size);
            var image = Panel(rect, hex, Rounded);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            var text = Fill(labelName ?? "Label", rect);
            text.offsetMin = new Vector2(16, 6);
            text.offsetMax = new Vector2(-16, -6);
            Text(text, label, fontSize);
            return button;
        }
    }
}
#endif

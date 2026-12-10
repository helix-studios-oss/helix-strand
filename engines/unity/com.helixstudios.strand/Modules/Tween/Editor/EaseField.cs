#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Modules.Tween.Editing
{
    /// <summary>The "ease" field: a curve preview and a menu of easing curves grouped by family.</summary>
    [InitializeOnLoad]
    internal static class EaseField
    {
        static EaseField()
        {
            StrandFieldDrawers.Register("ease", Draw);
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Texture2D> Curves = new Dictionary<string, Texture2D>();

        static VisualElement Draw(StrandFieldContext c)
        {
            string current = c.Value as string ?? Easing.Default;
            var button = new Button();
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.height = 34;
            button.style.marginLeft = 0;
            S.Padding(button.style, 4, 2);
            var preview = new Image { image = Curve(current), scaleMode = ScaleMode.ScaleToFit };
            preview.style.width = 60;
            preview.style.height = 28;
            preview.style.backgroundColor = S.Nested;
            S.Radius(preview.style, 3);
            button.Add(preview);
            var label = new Label(Easing.Label(current));
            label.style.marginLeft = 8;
            label.style.flexGrow = 1;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.Add(label);
            button.Add(StrandIcons.Image("chevron-down", S.Muted, 12));
            button.tooltip = "The speed curve of the animation. Out curves start fast and slow down at the end; In curves do the opposite.";
            button.clicked += () =>
            {
                var menu = new GenericMenu();
                foreach (var name in Easing.Names)
                {
                    string path = name == "linear" ? "Linear" : Family(name) + "/" + Easing.Label(name);
                    string pick = name;
                    menu.AddItem(new GUIContent(path), name == current, () => c.SetAndRedraw(pick));
                }
                menu.DropDown(button.worldBound);
            };
            return button;
        }

        static string Family(string name) => Easing.Label(name.Substring(name.LastIndexOf('-') + 1));

        /// <summary>A small picture of an easing curve.</summary>
        public static Texture2D Curve(string ease)
        {
            if (Curves.TryGetValue(ease, out var tex) && tex != null) return tex;
            const int w = 120, h = 56, pad = 6;
            const float lo = -0.4f, hi = 1.4f;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[w * h];
            var line = S.Dark ? new Color32(196, 181, 253, 255) : new Color32(91, 63, 176, 255);
            var guide = S.Dark ? new Color32(255, 255, 255, 40) : new Color32(0, 0, 0, 40);
            int Y(float v) => Mathf.RoundToInt(Mathf.Lerp(0, h - 1, (v - lo) / (hi - lo)));
            for (int x = pad; x < w - pad; x++)
            {
                pixels[Y(0) * w + x] = guide;
                pixels[Y(1) * w + x] = guide;
            }
            var alpha = new float[w * h];
            for (int i = 0; i <= 600; i++)
            {
                float t = i / 600f;
                float px = Mathf.Lerp(pad, w - 1 - pad, t);
                float py = Mathf.Lerp(0, h - 1, ((float)Easing.Evaluate(ease, t) - lo) / (hi - lo));
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int xx = Mathf.RoundToInt(px) + dx, yy = Mathf.RoundToInt(py) + dy;
                        if (xx < 0 || xx >= w || yy < 0 || yy >= h) continue;
                        float d = new Vector2(xx - px, yy - py).magnitude;
                        alpha[yy * w + xx] = Mathf.Max(alpha[yy * w + xx], Mathf.Clamp01(1.7f - d));
                    }
            }
            for (int i = 0; i < pixels.Length; i++)
                if (alpha[i] > 0.02f) pixels[i] = new Color32(line.r, line.g, line.b, (byte)(255 * alpha[i]));
            tex.SetPixels32(pixels);
            tex.Apply();
            Curves[ease] = tex;
            return tex;
        }
    }
}

#if STRAND_UGUI
#nullable enable
using Strand.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats
{
    /// <summary>Shared pieces of the Stats UI components: sprites drawn in code, text, and finding the stats to show.</summary>
    static class StatsUI
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Sprite? rounded, disc, heart;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Font? font;

        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A rounded rectangle, 9-sliced.</summary>
        public static Sprite Rounded => rounded != null ? rounded : rounded = Draw(32, 32, (x, y) => RoundedAlpha(x, y, 32, 32, 8), new Vector4(10, 10, 10, 10));

        public static Sprite Disc => disc != null ? disc : disc = Draw(64, 64, (x, y) => Mathf.Clamp01(31.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32))), Vector4.zero);

        /// <summary>A heart, for attributes shown as units.</summary>
        public static Sprite Heart => heart != null ? heart : heart = Draw(64, 64, (x, y) =>
        {
            // The classic heart curve (x² + y² − 1)³ − x² y³ ≤ 0, with a soft edge.
            float u = (x + 0.5f - 32f) / 26f, v = (y + 0.5f - 30f) / 26f;
            float a = u * u + v * v - 1;
            float f = a * a * a - u * u * v * v * v;
            return Mathf.Clamp01(-f * 40f);
        }, Vector4.zero);

        static Sprite Draw(int w, int h, System.Func<int, int, float> alpha, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255));
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static float RoundedAlpha(int x, int y, int w, int h, float r)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float dx = Mathf.Max(r - px, px - (w - r), 0), dy = Mathf.Max(r - py, py - (h - r), 0);
            return Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
        }

        public static Image Image(Transform parent, string name, Sprite? sprite, Color color, bool sliced = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sliced) image.type = UnityEngine.UI.Image.Type.Sliced;
            return image;
        }

        public static Text Text(Transform parent, string name, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(1, -1);
            return text;
        }

        public static void Fill(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>The stats to show: the one set, else the player's (the object tagged Player), else this object's parents.</summary>
        public static StrandStats? Resolve(StrandStats? set, Component self, ref float nextLook)
        {
            if (set != null) return set;
            if (Time.unscaledTime < nextLook) return null;
            nextLook = Time.unscaledTime + 0.5f;
            var player = GameObject.FindWithTag("Player");
            if (player != null && player.TryGetComponent<StrandStats>(out var stats)) return stats;
            return self.GetComponentInParent<StrandStats>();
        }

        /// <summary>The live block of an object's stats, or null before play.</summary>
        public static StatBlock? BlockOf(StrandStats stats)
        {
            var host = StrandRunner.Host;
            return host != null && StatsService.Of(host).TryGetBlock(stats.gameObject, out var block) ? block : null;
        }

        public static string Number(double v, int decimals) => decimals <= 0 ? System.Math.Round(v).ToString("0") : v.ToString("0." + new string('#', decimals));
    }
}
#endif

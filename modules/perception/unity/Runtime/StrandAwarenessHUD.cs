#nullable enable
#if STRAND_UGUI
using System.Collections.Generic;
using Strand.Modules.Behavior;
using Strand.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// Stealth on screen: over each guard a ring that fills with its awareness of the player and a mark for its
    /// stage (? suspicious, ! alert, red ! aware), pinned to the screen edge with an arrow when the guard is off
    /// screen, and a light and noise meter for the player. It builds its own canvas; add it to any object.
    /// </summary>
    [AddComponentMenu("Strand/Awareness HUD")]
    [DisallowMultipleComponent]
    public sealed class StrandAwarenessHUD : MonoBehaviour
    {
        [SerializeField, Tooltip("Whose awareness to show. Empty: the object tagged Player.")]
        Transform? player = null;

        [SerializeField, Tooltip("A ring and a mark over each guard that noticed the player.")]
        bool overHeads = true;

        [SerializeField, Tooltip("Guards off screen show at the edge, with an arrow toward them.")]
        bool edgeArrows = true;

        [SerializeField, Tooltip("How lit the player is and how loud it was, in the bottom left corner.")]
        bool meters = true;

        [SerializeField] Color suspicious = new Color(1f, 0.85f, 0.3f, 1f);
        [SerializeField] Color alert = new Color(1f, 0.55f, 0.15f, 1f);
        [SerializeField] Color aware = new Color(1f, 0.25f, 0.2f, 1f);

        sealed class Indicator
        {
            public RectTransform Root = null!;
            public Image Fill = null!;
            public Text Mark = null!;
            public RectTransform Arrow = null!;
        }

        RectTransform? root, meterPanel;
        Canvas? canvas;
        Image? lightBar, noiseBar;
        readonly Dictionary<object, Indicator> indicators = new Dictionary<object, Indicator>();
        readonly List<object> stale = new List<object>();
        PerceptionService? service;
        float noise;

        public Transform? Player { get => player; set => player = value; }
        public bool OverHeads { get => overHeads; set => overHeads = value; }
        public bool EdgeArrows { get => edgeArrows; set => edgeArrows = value; }
        public bool Meters { get => meters; set => meters = value; }

        void Start() => Build();

        void OnDestroy()
        {
            if (service != null) service.NoiseMade -= OnNoise;
            if (root != null) Destroy(root.gameObject);
        }

        void OnNoise(object? source, Point3 at, double radius, string tag)
        {
            var who = Target();
            if (who != null && source is GameObject go && go == who.gameObject) noise = Mathf.Max(noise, Mathf.Clamp01((float)radius / 12f));
        }

        Transform? Target()
        {
            if (player != null) return player;
            var tagged = GameObject.FindWithTag("Player");
            return tagged != null ? tagged.transform : null;
        }

        void LateUpdate()
        {
            if (root == null || canvas == null) return;
            var host = StrandRunner.Host;
            if (host == null) return;
            if (service == null)
            {
                service = PerceptionService.Of(host);
                service.NoiseMade += OnNoise;
            }
            var who = Target();
            var cam = Camera.main;
            float scale = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;

            stale.Clear();
            stale.AddRange(indicators.Keys);
            if (who != null && cam != null && (overHeads || edgeArrows))
            {
                foreach (var p in service.Perceivers)
                {
                    if (!(p.Object is GameObject guard) || guard == null || !guard.activeInHierarchy) continue;
                    if (!p.Targets.TryGetValue(who.gameObject, out var a) || a.Value < 0.02) continue;
                    float head = guard.TryGetComponent<StrandPerception>(out var sp) ? sp.EyeHeight + 0.55f : 2.1f;
                    if (!Place(cam, guard.transform.position + Vector3.up * head, out var at, out float arrow)) continue;
                    stale.Remove(guard);
                    if (!indicators.TryGetValue(guard, out var ind)) indicators[guard] = ind = NewIndicator();
                    ind.Root.gameObject.SetActive(true);
                    ind.Root.anchoredPosition = at / scale;
                    var color = a.Stage == AwarenessStage.Aware ? aware : a.Stage == AwarenessStage.Alert ? alert : a.Stage == AwarenessStage.Suspicious ? suspicious : new Color(1f, 1f, 1f, 0.7f);
                    ind.Fill.fillAmount = (float)a.Value;
                    ind.Fill.color = color;
                    ind.Mark.text = a.Stage == AwarenessStage.Suspicious ? "?" : a.Stage >= AwarenessStage.Alert ? "!" : "";
                    ind.Mark.color = color;
                    ind.Arrow.gameObject.SetActive(!float.IsNaN(arrow));
                    if (!float.IsNaN(arrow)) ind.Arrow.localRotation = Quaternion.Euler(0, 0, arrow);
                    ind.Root.localScale = Vector3.one * (a.Stage == AwarenessStage.Aware ? 1.15f : 1f);
                }
            }
            foreach (var key in stale)
            {
                if (indicators.TryGetValue(key, out var ind) && ind.Root != null)
                {
                    if (key is GameObject g && g == null)
                    {
                        Destroy(ind.Root.gameObject);
                        indicators.Remove(key);
                    }
                    else ind.Root.gameObject.SetActive(false);
                }
            }

            if (meterPanel != null)
            {
                meterPanel.gameObject.SetActive(meters && who != null);
                if (meters && who != null && lightBar != null && noiseBar != null)
                {
                    lightBar.fillAmount = Mathf.MoveTowards(lightBar.fillAmount, (float)service.LightOn(who.gameObject), Time.unscaledDeltaTime * 2f);
                    noise = Mathf.MoveTowards(noise, 0f, Time.unscaledDeltaTime * 1.2f);
                    noiseBar.fillAmount = noise;
                }
            }
        }

        /// <summary>
        /// Where a world point goes on screen, in pixels. Off screen (or behind) it is pinned to the edge and
        /// <paramref name="arrow"/> is the angle toward it; NaN when it is on screen.
        /// </summary>
        bool Place(Camera cam, Vector3 world, out Vector2 at, out float arrow)
        {
            arrow = float.NaN;
            var s = cam.WorldToScreenPoint(world);
            at = s;
            const float margin = 48f;
            bool behind = s.z < 0;
            bool inside = !behind && s.x >= margin && s.x <= Screen.width - margin && s.y >= margin && s.y <= Screen.height - margin;
            if (inside) return overHeads;
            if (!edgeArrows) return false;
            var center = new Vector2(Screen.width, Screen.height) / 2f;
            var dir = (Vector2)s - center;
            if (behind) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.down;
            float t = Mathf.Min((center.x - margin) / Mathf.Max(0.001f, Mathf.Abs(dir.x)), (center.y - margin) / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
            at = center + dir * t;
            arrow = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            return true;
        }

        void Build()
        {
            var go = new GameObject("Awareness HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            root = (RectTransform)go.transform;

            meterPanel = Box("Meters", root, new Vector2(196, 62), Vector2.zero);
            meterPanel.anchoredPosition = new Vector2(24, 24);
            var back = meterPanel.gameObject.AddComponent<Image>();
            back.sprite = Sprites.Rounded;
            back.type = Image.Type.Sliced;
            back.color = new Color(0.08f, 0.09f, 0.11f, 0.6f);
            back.raycastTarget = false;
            lightBar = Meter(meterPanel, "LIGHT", 38, new Color(1f, 0.9f, 0.55f, 0.95f));
            noiseBar = Meter(meterPanel, "NOISE", 14, new Color(0.55f, 0.85f, 1f, 0.95f));
        }

        Indicator NewIndicator()
        {
            var ind = new Indicator();
            ind.Root = Box("Guard", root!, new Vector2(34, 34), Vector2.zero);
            ind.Root.pivot = new Vector2(0.5f, 0.5f);
            var disc = Picture("Back", ind.Root, Sprites.Disc, new Vector2(34, 34));
            disc.color = new Color(0.08f, 0.09f, 0.11f, 0.65f);
            var ring = Picture("Ring", ind.Root, Sprites.Ring, new Vector2(34, 34));
            ring.color = new Color(1f, 1f, 1f, 0.18f);
            ind.Fill = Picture("Fill", ind.Root, Sprites.Ring, new Vector2(34, 34));
            ind.Fill.type = Image.Type.Filled;
            ind.Fill.fillMethod = Image.FillMethod.Radial360;
            ind.Fill.fillOrigin = (int)Image.Origin360.Top;
            ind.Fill.fillClockwise = true;
            var mark = new GameObject("Mark", typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            mark.SetParent(ind.Root, false);
            mark.sizeDelta = new Vector2(34, 34);
            ind.Mark = mark.GetComponent<Text>();
            ind.Mark.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ind.Mark.fontSize = 22;
            ind.Mark.fontStyle = FontStyle.Bold;
            ind.Mark.alignment = TextAnchor.MiddleCenter;
            ind.Mark.raycastTarget = false;
            var arrowPivot = Box("Arrow", ind.Root, Vector2.zero, Vector2.zero);
            var tip = Picture("Tip", arrowPivot, Sprites.Triangle, new Vector2(14, 14));
            tip.rectTransform.anchoredPosition = new Vector2(27, 0);
            tip.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
            tip.color = new Color(1f, 1f, 1f, 0.85f);
            ind.Arrow = arrowPivot;
            return ind;
        }

        static Image Meter(RectTransform panel, string label, float y, Color color)
        {
            var text = new GameObject(label, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            text.SetParent(panel, false);
            text.anchorMin = text.anchorMax = text.pivot = new Vector2(0, 0);
            text.anchoredPosition = new Vector2(12, y - 5);
            text.sizeDelta = new Vector2(56, 16);
            var t = text.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 11;
            t.fontStyle = FontStyle.Bold;
            t.color = new Color(1f, 1f, 1f, 0.7f);
            t.text = label;
            t.raycastTarget = false;
            var track = Picture(label + " Track", panel, Sprites.Solid, new Vector2(112, 6));
            track.rectTransform.anchorMin = track.rectTransform.anchorMax = track.rectTransform.pivot = new Vector2(0, 0);
            track.rectTransform.anchoredPosition = new Vector2(70, y);
            track.color = new Color(1f, 1f, 1f, 0.15f);
            var fill = Picture(label + " Fill", track.rectTransform, Sprites.Solid, Vector2.zero);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            fill.color = color;
            return fill;
        }

        static RectTransform Box(string name, Transform parent, Vector2 size, Vector2 anchor)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.sizeDelta = size;
            return rect;
        }

        static Image Picture(string name, Transform parent, Sprite sprite, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Pictures made once and kept, for every HUD.</summary>
        static class Sprites
        {
#if UNITY_6000_7_OR_NEWER
            [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
            static Sprite? solid, rounded, disc, ring, triangle;

            public static Sprite Solid => solid != null ? solid : solid = Make("Solid", 4, (x, y) => 1f);

            public static Sprite Disc => disc != null ? disc : disc = Make("Disc", 64, (x, y) => Edge(32f - Distance(x, y)));

            public static Sprite Ring => ring != null ? ring : ring = Make("Ring", 64, (x, y) =>
            {
                float d = Distance(x, y);
                return Mathf.Min(Edge(31f - d), Edge(d - 25f));
            });

            public static Sprite Triangle => triangle != null ? triangle : triangle = Make("Triangle", 32, (x, y) =>
            {
                // Pointing up: the sides narrow toward the top.
                float half = (31.5f - y) / 2f;
                return Mathf.Min(Edge(half - Mathf.Abs(x + 0.5f - 16f)), Edge(y + 0.5f - 2f));
            });

            public static Sprite Rounded
            {
                get
                {
                    if (rounded != null) return rounded;
                    const int N = 24, R = 8;
                    var sprite = Make("Box", N, (x, y) =>
                    {
                        float dx = Mathf.Max(0, Mathf.Max(R - x - 0.5f, x + 0.5f - (N - R)));
                        float dy = Mathf.Max(0, Mathf.Max(R - y - 0.5f, y + 0.5f - (N - R)));
                        return Edge(R - Mathf.Sqrt(dx * dx + dy * dy));
                    });
                    rounded = Sprite.Create(sprite.texture, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
                    return rounded;
                }
            }

            static float Distance(int x, int y) => Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));

            static float Edge(float v) => Mathf.Clamp01(v + 0.5f);

            static Sprite Make(string name, int n, System.Func<int, int, float> alpha)
            {
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Awareness " + name, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, alpha(x, y)));
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
            }
        }
    }
}
#endif

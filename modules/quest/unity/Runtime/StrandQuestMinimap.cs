#nullable enable
// Without Unity UI (com.unity.ugui) the settings are unused.
#pragma warning disable CS0414
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Quests
{
    /// <summary>
    /// A round minimap in a corner: a camera looking down on the player, the player in the middle and
    /// the points of interest on it (at its rim when they are farther than its range). Strand adds one when
    /// a Strand Quest Point that shows on the minimap is enabled; add it yourself to change it.
    /// </summary>
    [AddComponentMenu("Strand/Quest Minimap")]
    [DisallowMultipleComponent]
    public sealed class StrandQuestMinimap : MonoBehaviour
    {
        public enum Corner { TopRight, BottomRight, BottomLeft, TopLeft }

        [SerializeField] bool show = true;
        [SerializeField] Corner corner = Corner.BottomRight;
        [Min(80)] [SerializeField] float size = 190f;
        [Tooltip("Meters from the middle of the map to its rim.")]
        [Min(5)] [SerializeField] float range = 30f;
        [Tooltip("Turn the map with the camera, so up is where the camera looks. Off: north is up.")]
        [SerializeField] bool turnWithCamera = true;
        [Tooltip("The layers the map camera draws.")]
        [SerializeField] LayerMask layers = ~0;
        [Tooltip("Meters above the player the map camera looks down from.")]
        [Min(5)] [SerializeField] float altitude = 60f;
        [SerializeField] int sortingOrder = 37;

        /// <summary>The minimap in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandQuestMinimap? Find(bool create)
        {
#if STRAND_UGUI
            var found = FindAnyObjectByType<StrandQuestMinimap>(FindObjectsInactive.Include);
            if (found != null) return found;
            return create ? new GameObject("Strand Quest Minimap").AddComponent<StrandQuestMinimap>() : null;
#else
            return null;
#endif
        }

        public float Range { get => range; set => range = Mathf.Max(5, value); }

#if STRAND_UGUI
        Canvas? canvas;
        RectTransform? frame, map, markersLayer, north;
        UnityEngine.Camera? mapCamera;
        RenderTexture? texture;
        Texture2D? circleTexture;
        Sprite? circle;
        readonly Dictionary<StrandQuestPoint, (RectTransform rect, Image dot, Image? icon)> markers =
            new Dictionary<StrandQuestPoint, (RectTransform, Image, Image?)>();
        readonly List<StrandQuestPoint> gone = new List<StrandQuestPoint>();

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Quest Minimap", sortingOrder, transform);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            Vector2 anchor = corner switch
            {
                Corner.TopRight => new Vector2(1, 1),
                Corner.BottomLeft => new Vector2(0, 0),
                Corner.TopLeft => new Vector2(0, 1),
                _ => new Vector2(1, 0),
            };
            Vector2 inset = new Vector2(anchor.x > 0.5f ? -20 : 20, anchor.y > 0.5f ? -20 : 20);
            circle = Circle();
            frame = StrandUI.Rect("Frame", canvas.transform, anchor, inset, new Vector2(size + 8, size + 8));
            var ring = frame.gameObject.AddComponent<Image>();
            ring.sprite = circle;
            ring.color = StrandUI.Surface;
            var mask = StrandUI.Rect("Mask", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            mask.gameObject.AddComponent<Image>().sprite = circle;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            texture = new RenderTexture(256, 256, 16) { name = "Strand Minimap" };
            var go = new GameObject("Minimap Camera");
            go.transform.SetParent(transform, false);
            mapCamera = go.AddComponent<UnityEngine.Camera>();
            mapCamera.orthographic = true;
            mapCamera.targetTexture = texture;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = StrandUI.Hex("#15111F");
            mapCamera.cullingMask = layers;
            mapCamera.nearClipPlane = 0.3f;
            mapCamera.farClipPlane = altitude + 40f;
            mapCamera.depth = -50;

            var raw = StrandUI.Fill("Map", mask).gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            map = raw.rectTransform;
            markersLayer = StrandUI.Fill("Points", mask);

            var player = StrandUI.Rect("Player", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));
            StrandUI.Panel(player, StrandUI.TextColor);
            StrandUI.Panel(StrandUI.Rect("Heading", player, new Vector2(0.5f, 1), new Vector2(0, 5), new Vector2(6, 8)), StrandUI.TextColor);
            north = StrandUI.Rect("North", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 20));
            StrandUI.Panel(north, StrandUI.Backdrop);
            StrandUI.Text(StrandUI.Fill("N", north), "N", 12, StrandUI.Accent, TextAnchor.MiddleCenter, bold: true);
        }

        Sprite Circle()
        {
            const int n = 128;
            circleTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Strand Minimap Circle" };
            var pixels = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                pixels[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d) * 255));
            }
            circleTexture.SetPixels32(pixels);
            circleTexture.Apply();
            return Sprite.Create(circleTexture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
        }

        void OnDestroy()
        {
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (circleTexture != null) Destroy(circleTexture);
            if (circle != null) Destroy(circle);
        }

        void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;
            var viewer = StrandQuestPoint.Viewer();
            if (!show || viewer == null)
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                if (mapCamera != null) mapCamera.enabled = false;
                return;
            }
            Build();
            canvas!.gameObject.SetActive(true);
            mapCamera!.enabled = true;
            float yaw = turnWithCamera && cam != null ? cam.transform.eulerAngles.y : 0f;
            Vector3 center = viewer.position;
            mapCamera.transform.SetPositionAndRotation(center + Vector3.up * altitude, Quaternion.Euler(90, yaw, 0));
            mapCamera.orthographicSize = range;

            float radius = size * 0.5f;
            var turn = Quaternion.Euler(0, -yaw, 0);
            Vector3 n = turn * Vector3.forward * 1000f;
            north!.anchoredPosition = new Vector2(n.x, n.z).normalized * (radius + 2);

            foreach (var point in StrandQuestPoint.All)
            {
                if (!point.OnMinimap || !point.IsShown()) continue;
                if (!markers.TryGetValue(point, out var m)) markers[point] = m = Make(point);
                Vector3 offset = turn * (point.transform.position - center);
                Vector2 at = new Vector2(offset.x, offset.z) / range * radius;
                float edge = radius - 9;
                bool far = at.magnitude > edge;
                if (far) at = at.normalized * edge;
                m.rect.anchoredPosition = at;
                m.rect.localScale = Vector3.one * (far ? 0.75f : 1f);
                m.dot.color = point.Tint;
                if (m.icon != null) m.icon.sprite = point.Glyph;
            }
            gone.Clear();
            foreach (var pair in markers)
                if (pair.Key == null || !pair.Key.isActiveAndEnabled || !pair.Key.OnMinimap || !pair.Key.IsShown()) gone.Add(pair.Key!);
            foreach (var point in gone)
            {
                if (markers[point].rect != null) Destroy(markers[point].rect.gameObject);
                markers.Remove(point);
            }
        }

        (RectTransform, Image, Image?) Make(StrandQuestPoint point)
        {
            var rect = StrandUI.Rect("Point " + point.name, markersLayer!, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16));
            var dot = StrandUI.Panel(rect, point.Tint);
            Image? icon = null;
            if (point.Glyph != null)
            {
                icon = StrandUI.Rect("Icon", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12)).gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
            }
            return (rect, dot, icon);
        }
#endif
    }
}

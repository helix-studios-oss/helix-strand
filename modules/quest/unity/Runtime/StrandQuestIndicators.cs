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
    /// On-screen indicators: a marker over each point of interest with its name and distance. When the
    /// point is off screen (or behind the camera) the marker waits at the edge, pointing at it. Strand adds
    /// one when a Strand Quest Point that shows an indicator is enabled; add it yourself to change it.
    /// </summary>
    [AddComponentMenu("Strand/Quest Indicators")]
    [DisallowMultipleComponent]
    public sealed class StrandQuestIndicators : MonoBehaviour
    {
        [SerializeField] bool show = true;
        [Tooltip("Show the name of the point under its marker.")]
        [SerializeField] bool labels = true;
        [Tooltip("Show the distance under its marker.")]
        [SerializeField] bool distances = true;
        [Tooltip("Keep markers of points off screen at the edge of the screen.")]
        [SerializeField] bool edges = true;
        [Tooltip("Pixels between the edge of the screen and the markers waiting there (at 1280×720).")]
        [Min(0)] [SerializeField] float margin = 48f;
        [SerializeField] int sortingOrder = 36;

        /// <summary>The indicators in the open scenes, or new ones when <paramref name="create"/> is true.</summary>
        public static StrandQuestIndicators? Find(bool create)
        {
#if STRAND_UGUI
            var found = FindAnyObjectByType<StrandQuestIndicators>(FindObjectsInactive.Include);
            if (found != null) return found;
            return create ? new GameObject("Strand Quest Indicators").AddComponent<StrandQuestIndicators>() : null;
#else
            return null;
#endif
        }

#if STRAND_UGUI
        sealed class Marker
        {
            public RectTransform Rect = null!;
            public Image Dot = null!;
            public Image? Icon;
            public RectTransform Arrow = null!;
            public Image Tip = null!;
            public Text Label = null!;
            public RectTransform Plate = null!;
            public Text Distance = null!;
        }

        Canvas? canvas;
        RectTransform? layer;
        readonly Dictionary<StrandQuestPoint, Marker> markers = new Dictionary<StrandQuestPoint, Marker>();
        readonly List<StrandQuestPoint> gone = new List<StrandQuestPoint>();

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Quest Indicators", sortingOrder, transform);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            layer = StrandUI.Fill("Markers", canvas.transform);
        }

        void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;
            if (!show || cam == null)
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                return;
            }
            Build();
            canvas!.gameObject.SetActive(true);
            var viewer = StrandQuestPoint.Viewer();
            Vector3 from = viewer != null ? viewer.position : cam.transform.position;
            Vector2 size = layer!.rect.size;
            float scale = size.x / Mathf.Max(1, Screen.width);
            Vector2 half = size * 0.5f - new Vector2(margin, margin);
            // Markers stay under the compass, when there is one.
            var compass = StrandQuestCompass.Find(create: false);
            float top = half.y - (compass != null && compass.isActiveAndEnabled ? compass.Bottom : 0);

            foreach (var point in StrandQuestPoint.All)
            {
                bool wanted = point.OnIndicator && point.IsShown();
                float meters = Vector3.Distance(from, point.transform.position);
                if (wanted && point.HideWithin > 0 && meters < point.HideWithin) wanted = false;
                if (!wanted) continue;
                if (!markers.TryGetValue(point, out var m)) markers[point] = m = Make(point);

                Vector3 screen = cam.WorldToScreenPoint(point.Position);
                bool behind = screen.z < 0;
                if (behind) screen = -screen; // mirrored, so the edge marker points the right way
                Vector2 local = new Vector2(screen.x, screen.y) * scale - size * 0.5f;
                bool off = behind || Mathf.Abs(local.x) > half.x || local.y > top || local.y < -half.y;
                if (off && !edges) { m.Rect.gameObject.SetActive(false); continue; }
                if (off)
                {
                    // Push it out along its direction until it meets the edge rectangle.
                    if (behind && local.sqrMagnitude < 1) local = Vector2.down;
                    float k = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(local.x)), (local.y > 0 ? top : half.y) / Mathf.Max(0.001f, Mathf.Abs(local.y)));
                    local *= Mathf.Min(1, k);
                }
                m.Rect.gameObject.SetActive(true);
                m.Rect.anchoredPosition = local;
                var tint = point.Tint;
                m.Dot.color = tint;
                if (m.Icon != null) m.Icon.sprite = point.Glyph;
                m.Arrow.gameObject.SetActive(off);
                if (off)
                {
                    m.Arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg - 90);
                    m.Tip.color = tint;
                }
                m.Label.text = labels && !off ? point.Label : "";
                m.Distance.text = distances ? Mathf.RoundToInt(meters) + " m" : "";
                float width = Mathf.Max(m.Label.text.Length > 0 ? m.Label.preferredWidth : 0, m.Distance.text.Length > 0 ? m.Distance.preferredWidth : 0);
                m.Plate.gameObject.SetActive(width > 0);
                m.Plate.sizeDelta = new Vector2(width + 14, m.Label.text.Length > 0 ? 36 : 20);
                m.Plate.anchoredPosition = new Vector2(0, m.Label.text.Length > 0 ? -30 : -38);
            }

            gone.Clear();
            foreach (var pair in markers)
            {
                var point = pair.Key;
                bool keep = point != null && point.isActiveAndEnabled && point.OnIndicator && point.IsShown() &&
                            !(point.HideWithin > 0 && Vector3.Distance(from, point.transform.position) < point.HideWithin);
                if (!keep) gone.Add(point!);
            }
            foreach (var point in gone)
            {
                if (markers[point].Rect != null) Destroy(markers[point].Rect.gameObject);
                markers.Remove(point);
            }
        }

        Marker Make(StrandQuestPoint point)
        {
            var m = new Marker { Rect = StrandUI.Rect("Point " + point.name, layer!, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 64)) };
            m.Arrow = StrandUI.Rect("Arrow", m.Rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 46));
            m.Tip = StrandUI.Panel(StrandUI.Rect("Tip", m.Arrow, new Vector2(0.5f, 1), Vector2.zero, new Vector2(10, 10)), point.Tint);
            m.Dot = StrandUI.Panel(StrandUI.Rect("Dot", m.Rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22)), point.Tint);
            StrandUI.Panel(StrandUI.Rect("Ring", m.Dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12)), StrandUI.Surface);
            if (point.Glyph != null)
            {
                m.Icon = StrandUI.Rect("Icon", m.Dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16)).gameObject.AddComponent<Image>();
                m.Icon.preserveAspect = true;
            }
            m.Plate = StrandUI.Rect("Plate", m.Rect, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(80, 36));
            StrandUI.Panel(m.Plate, new Color(0.043f, 0.035f, 0.07f, 0.72f));
            m.Label = StrandUI.Text(StrandUI.Rect("Label", m.Rect, new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(200, 18)), "", 14, StrandUI.TextColor, TextAnchor.MiddleCenter, bold: true);
            m.Label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            m.Distance = StrandUI.Text(StrandUI.Rect("Distance", m.Rect, new Vector2(0.5f, 0.5f), new Vector2(0, -38), new Vector2(120, 16)), "", 12, StrandUI.Muted, TextAnchor.MiddleCenter);
            m.Distance.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            return m;
        }
#endif
    }
}

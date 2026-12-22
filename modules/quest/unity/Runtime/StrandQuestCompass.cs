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
    /// The quest compass: a strip at the top of the screen with the cardinal points and the points of
    /// interest, turning with the camera, each with its distance. Strand adds one when a Strand Quest Point
    /// that shows on the compass is enabled; add it yourself to change it, or turn <see cref="show"/> off.
    /// </summary>
    [AddComponentMenu("Strand/Quest Compass")]
    [DisallowMultipleComponent]
    public sealed class StrandQuestCompass : MonoBehaviour
    {
        [SerializeField] bool show = true;
        [Tooltip("How many degrees the strip spans, from its left edge to its right edge.")]
        [Range(60, 360)] [SerializeField] float span = 180f;
        [Min(200)] [SerializeField] float width = 560f;
        [Tooltip("Show the distance under each point.")]
        [SerializeField] bool distances = true;
        [Tooltip("The north of the world: 0 is +Z.")]
        [SerializeField] float north = 0f;
        [SerializeField] int sortingOrder = 38;

        /// <summary>The compass in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandQuestCompass? Find(bool create)
        {
#if STRAND_UGUI
            var found = FindAnyObjectByType<StrandQuestCompass>(FindObjectsInactive.Include);
            if (found != null) return found;
            return create ? new GameObject("Strand Quest Compass").AddComponent<StrandQuestCompass>() : null;
#else
            return null;
#endif
        }

        /// <summary>The height the compass takes at the top of the screen, for widgets placed under it.</summary>
        public float Bottom => show ? 62f : 0f;

#if STRAND_UGUI
        Canvas? canvas;
        RectTransform? strip;
        readonly List<(Text label, float angle)> cardinals = new List<(Text, float)>();
        readonly Dictionary<StrandQuestPoint, (RectTransform rect, Image dot, Image? icon, Text distance)> markers =
            new Dictionary<StrandQuestPoint, (RectTransform, Image, Image?, Text)>();
        readonly List<StrandQuestPoint> gone = new List<StrandQuestPoint>();

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Quest Compass", sortingOrder, transform);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            strip = StrandUI.Rect("Strip", canvas.transform, new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(width, 46));
            StrandUI.Panel(strip, StrandUI.Backdrop);
            strip.gameObject.AddComponent<RectMask2D>();
            StrandUI.Panel(StrandUI.Rect("Center", strip, new Vector2(0.5f, 0), Vector2.zero, new Vector2(2, 8)), StrandUI.Accent, roundedCorners: false);
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < names.Length; i++)
            {
                bool main = i % 2 == 0;
                var label = StrandUI.Text(StrandUI.Rect(names[i], strip, new Vector2(0.5f, 0.5f), new Vector2(0, 7), new Vector2(40, 26)), names[i],
                    main ? 17 : 13, main ? StrandUI.TextColor : StrandUI.Muted, TextAnchor.MiddleCenter, bold: main);
                cardinals.Add((label, i * 45f));
            }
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
            float yaw = cam.transform.eulerAngles.y - north;
            foreach (var (label, angle) in cardinals) Place(label.rectTransform, Mathf.DeltaAngle(yaw, angle));

            var viewer = StrandQuestPoint.Viewer();
            Vector3 from = viewer != null ? viewer.position : cam.transform.position;
            foreach (var point in StrandQuestPoint.All)
            {
                if (!point.OnCompass || !point.IsShown()) continue;
                if (!markers.TryGetValue(point, out var m)) markers[point] = m = Marker(point);
                Vector3 offset = point.transform.position - from;
                float bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg - north;
                float delta = Mathf.DeltaAngle(yaw, bearing);
                // Past the edge it stays pinned there, fainter, so the player knows which way to turn.
                bool beyond = Mathf.Abs(delta) > span * 0.5f;
                Place(m.rect, Mathf.Clamp(delta, -span * 0.5f + 4, span * 0.5f - 4));
                float alpha = beyond ? 0.45f : 1f;
                m.dot.color = Faded(point.Tint, alpha);
                if (m.icon != null) { m.icon.sprite = point.Glyph; m.icon.color = Faded(Color.white, alpha); }
                float meters = new Vector2(offset.x, offset.z).magnitude;
                m.distance.text = distances ? Mathf.RoundToInt(meters) + " m" : "";
                m.distance.color = Faded(StrandUI.TextColor, alpha);
                m.rect.gameObject.SetActive(true);
                m.rect.SetAsLastSibling();
            }
            gone.Clear();
            foreach (var pair in markers)
                if (pair.Key == null || !pair.Key.isActiveAndEnabled || !pair.Key.OnCompass || !pair.Key.IsShown()) gone.Add(pair.Key!);
            foreach (var point in gone)
            {
                if (markers[point].rect != null) Destroy(markers[point].rect.gameObject);
                markers.Remove(point);
            }
        }

        void Place(RectTransform rect, float delta) => rect.anchoredPosition = new Vector2(delta / span * width, rect.anchoredPosition.y);

        static Color Faded(Color c, float alpha) { c.a = alpha; return c; }

        (RectTransform, Image, Image?, Text) Marker(StrandQuestPoint point)
        {
            var rect = StrandUI.Rect("Point " + point.name, strip!, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 46));
            var dot = StrandUI.Panel(StrandUI.Rect("Dot", rect, new Vector2(0.5f, 0.5f), new Vector2(0, 7), new Vector2(16, 16)), point.Tint);
            Image? icon = null;
            if (point.Glyph != null)
            {
                icon = StrandUI.Rect("Icon", dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12)).gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
            }
            var distance = StrandUI.Text(StrandUI.Rect("Distance", rect, new Vector2(0.5f, 0.5f), new Vector2(0, -13), new Vector2(60, 16)), "", 11, StrandUI.TextColor, TextAnchor.MiddleCenter);
            return (rect, dot, icon, distance);
        }
#endif
    }
}

#if STRAND_UGUI
#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// A screen bar for an attribute (health, stamina, mana) or for the level's experience, with a trail
    /// that shows what was just lost. Put it on a RectTransform under a Canvas; it draws itself.
    /// </summary>
    [AddComponentMenu("Strand/Stats UI/Attribute Bar")]
    [RequireComponent(typeof(RectTransform))]
    public sealed class StrandAttributeBar : MonoBehaviour
    {
        [Tooltip("Whose stats. Empty: the player's (the object tagged Player).")]
        [SerializeField] StrandStats? stats = null;

        [Tooltip("The attribute. Empty: the experience toward the next level.")]
        [SerializeField] string attribute = "health";

        [SerializeField] Color fill = new Color(0.36f, 0.86f, 0.42f);
        [Tooltip("The fill color under 25%.")]
        [SerializeField] Color low = new Color(0.95f, 0.3f, 0.3f);
        [SerializeField] Color trail = new Color(1f, 0.85f, 0.4f, 0.9f);
        [SerializeField] Color back = new Color(0f, 0f, 0f, 0.55f);

        [Tooltip("{value} {max} {percent} {name}; empty: no text.")]
        [SerializeField] string format = "{value} / {max}";

        [Tooltip("Seconds the trail waits before it catches up.")]
        [SerializeField, Min(0f)] float trailDelay = 0.4f;

        RectTransform? fillRect, trailRect;
        Image? fillImage;
        Text? label;
        float shown = -1, trailShown = 1, trailWait;
        float nextLook;

        public void Set(StrandStats? stats, string attribute, Color fill, string format)
        {
            this.stats = stats;
            this.attribute = attribute;
            this.fill = fill;
            this.format = format;
            if (fillImage != null) fillImage.color = fill;
        }

        void Awake()
        {
            var root = transform;
            var b = StatsUI.Image(root, "Back", StatsUI.Rounded, back, sliced: true);
            StatsUI.Fill(b.rectTransform);
            var t = StatsUI.Image(root, "Trail", StatsUI.Rounded, trail, sliced: true);
            trailRect = t.rectTransform;
            StatsUI.Fill(trailRect, 2);
            fillImage = StatsUI.Image(root, "Fill", StatsUI.Rounded, fill, sliced: true);
            fillRect = fillImage.rectTransform;
            StatsUI.Fill(fillRect, 2);
            if (!string.IsNullOrEmpty(format))
            {
                label = StatsUI.Text(root, "Label", 14, TextAnchor.MiddleCenter, Color.white);
                StatsUI.Fill(label.rectTransform);
            }
        }

        void Update()
        {
            var s = StatsUI.Resolve(stats, this, ref nextLook);
            if (s != null) stats = s;
            var block = stats != null ? StatsUI.BlockOf(stats) : null;
            if (stats == null || block == null || fillRect == null || trailRect == null) return;

            double value, max;
            string name;
            if (string.IsNullOrEmpty(attribute))
            {
                var service = StatsService.Of(Strand.Unity.StrandRunner.Host!);
                value = service.LevelProgress(stats.gameObject) * 100;
                max = 100;
                name = "Level " + StatsUI.Number(block.StatValue(block.LevelStat), 0);
            }
            else
            {
                if (!block.TryGetAttribute(attribute, out var a)) return;
                value = a.Current;
                max = block.MaxOf(a);
                name = stats.DisplayName(attribute);
            }
            float f = max <= 0 ? 0 : Mathf.Clamp01((float)(value / max));
            if (shown < 0) { shown = f; trailShown = f; }
            if (f < shown) trailWait = trailDelay;
            shown = Mathf.MoveTowards(shown, f, Time.unscaledDeltaTime * 3f);
            if (trailWait > 0) trailWait -= Time.unscaledDeltaTime;
            else trailShown = Mathf.MoveTowards(trailShown, shown, Time.unscaledDeltaTime * 0.8f);
            if (trailShown < shown) trailShown = shown;

            fillRect.anchorMax = new Vector2(shown, 1);
            trailRect.anchorMax = new Vector2(trailShown, 1);
            if (fillImage != null) fillImage.color = f < 0.25f && !string.IsNullOrEmpty(attribute) ? low : fill;
            if (label != null)
                label.text = format.Replace("{value}", StatsUI.Number(value, 0)).Replace("{max}", StatsUI.Number(max, 0))
                    .Replace("{percent}", StatsUI.Number(f * 100, 0)).Replace("{name}", name);
        }
    }
}
#endif

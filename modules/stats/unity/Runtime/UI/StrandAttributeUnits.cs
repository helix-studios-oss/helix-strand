#if STRAND_UGUI
#nullable enable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// An attribute shown as a row of units, such as hearts: each stands for a part of it and the last
    /// one fills partly. Put it on a RectTransform under a Canvas; it draws itself.
    /// </summary>
    [AddComponentMenu("Strand/Stats UI/Attribute Units")]
    [RequireComponent(typeof(RectTransform))]
    public sealed class StrandAttributeUnits : MonoBehaviour
    {
        [Tooltip("Whose stats. Empty: the player's (the object tagged Player).")]
        [SerializeField] StrandStats? stats = null;

        [SerializeField] string attribute = "health";

        [Tooltip("How much of the attribute one unit stands for: 20 health per heart.")]
        [SerializeField, Min(0.01f)] float perUnit = 20f;

        [Tooltip("Empty: a heart.")]
        [SerializeField] Sprite? icon = null;

        [SerializeField] Color full = new Color(0.95f, 0.28f, 0.34f);
        [SerializeField] Color empty = new Color(0f, 0f, 0f, 0.45f);
        [SerializeField, Min(4f)] float size = 26f;
        [SerializeField] float spacing = 3f;

        readonly List<Image> fronts = new List<Image>();
        readonly List<Image> backs = new List<Image>();
        float nextLook;
        float pulse;
        double lastValue = double.NaN;

        public void Set(StrandStats? stats, string attribute, float perUnit, Color full)
        {
            this.stats = stats;
            this.attribute = attribute;
            this.perUnit = perUnit;
            this.full = full;
        }

        void Update()
        {
            var s = StatsUI.Resolve(stats, this, ref nextLook);
            if (s != null) stats = s;
            var block = stats != null ? StatsUI.BlockOf(stats) : null;
            if (block == null || !block.TryGetAttribute(attribute, out var a)) return;
            double max = block.MaxOf(a);
            int count = Mathf.Clamp(Mathf.CeilToInt((float)(max / perUnit) - 0.001f), 0, 60);
            while (fronts.Count < count) Add();
            if (!double.IsNaN(lastValue) && a.Current < lastValue) pulse = 1;
            lastValue = a.Current;
            pulse = Mathf.MoveTowards(pulse, 0, Time.unscaledDeltaTime * 4);
            for (int i = 0; i < fronts.Count; i++)
            {
                bool on = i < count;
                fronts[i].gameObject.SetActive(on);
                backs[i].gameObject.SetActive(on);
                if (!on) continue;
                float amount = Mathf.Clamp01((float)((a.Current - i * perUnit) / perUnit));
                fronts[i].fillAmount = amount;
                fronts[i].color = full;
                float scale = amount > 0 && amount < 1 ? 1 + pulse * 0.25f : 1;
                fronts[i].rectTransform.localScale = Vector3.one * scale;
            }
        }

        void Add()
        {
            int i = fronts.Count;
            var sprite = icon != null ? icon : StatsUI.Heart;
            var back = StatsUI.Image(transform, "Unit " + (i + 1), sprite, empty);
            Place(back.rectTransform, i);
            var front = StatsUI.Image(back.transform, "Full", sprite, full);
            front.type = Image.Type.Filled;
            front.fillMethod = Image.FillMethod.Horizontal;
            StatsUI.Fill(front.rectTransform);
            backs.Add(back);
            fronts.Add(front);
        }

        void Place(RectTransform r, int i)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 0.5f);
            r.pivot = new Vector2(0, 0.5f);
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = new Vector2(i * (size + spacing), 0);
        }
    }
}
#endif

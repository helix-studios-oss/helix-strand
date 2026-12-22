#if STRAND_UGUI
#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// The effects on an object as a column of chips: name, stacks and a bar for the time left, colored
    /// by kind (positive, negative, neutral). Hidden effects are left out. Draws itself under a Canvas.
    /// </summary>
    [AddComponentMenu("Strand/Stats UI/Effect List")]
    [RequireComponent(typeof(RectTransform))]
    public sealed class StrandEffectList : MonoBehaviour
    {
        [Serializable]
        public sealed class EffectLook
        {
            public string effect = "poison";
            [Tooltip("Empty: the effect's name, capitalized.")]
            public string name = "";
            [Tooltip("Alpha 0: the color of its kind.")]
            public Color color = new Color(0, 0, 0, 0);
            public Sprite? icon;
        }

        [Tooltip("Whose effects. Empty: the player's (the object tagged Player).")]
        [SerializeField] StrandStats? stats = null;

        [SerializeField] Color positive = new Color(0.3f, 0.75f, 0.45f);
        [SerializeField] Color negative = new Color(0.85f, 0.3f, 0.35f);
        [SerializeField] Color neutral = new Color(0.45f, 0.5f, 0.6f);
        [SerializeField] Vector2 chipSize = new Vector2(170, 30);
        [SerializeField] float spacing = 6;

        [Tooltip("Optional names, colors and icons per effect.")]
        [SerializeField] List<EffectLook> looks = new List<EffectLook>();

        sealed class Chip
        {
            public RectTransform root = null!;
            public Image back = null!, timer = null!, icon = null!;
            public Text label = null!;
        }

        readonly List<Chip> chips = new List<Chip>();
        float nextLook;

        public List<EffectLook> Looks => looks;

        void Update()
        {
            var s = StatsUI.Resolve(stats, this, ref nextLook);
            if (s != null) stats = s;
            var block = stats != null ? StatsUI.BlockOf(stats) : null;
            int shown = 0;
            if (block != null)
            {
                double now = Strand.Unity.StrandRunner.Host!.Time;
                foreach (var e in block.Effects)
                {
                    if (e.Hidden) continue;
                    if (shown == chips.Count) chips.Add(Make());
                    var chip = chips[shown++];
                    chip.root.gameObject.SetActive(true);
                    chip.root.anchoredPosition = new Vector2(0, -(shown - 1) * (chipSize.y + spacing));
                    var look = looks.Find(l => l.effect == e.Id);
                    var color = look != null && look.color.a > 0 ? look.color : e.Kind == EffectKind.Positive ? positive : e.Kind == EffectKind.Negative ? negative : neutral;
                    chip.back.color = new Color(color.r * 0.45f, color.g * 0.45f, color.b * 0.45f, 0.85f);
                    chip.timer.color = color;
                    string name = look != null && look.name.Length > 0 ? look.name : StrandStats.Pretty(e.Id);
                    bool timed = !double.IsPositiveInfinity(e.Until);
                    chip.label.text = name + (e.Stacks > 1 ? "  x" + e.Stacks : "") + (timed ? $"  {Math.Max(0, e.Until - now):0}s" : "");
                    float left = timed && e.Duration > 0 ? Mathf.Clamp01((float)((e.Until - now) / e.Duration)) : 1;
                    chip.timer.rectTransform.anchorMax = new Vector2(left, chip.timer.rectTransform.anchorMax.y);
                    chip.icon.gameObject.SetActive(look?.icon != null);
                    if (look?.icon != null) chip.icon.sprite = look.icon;
                    chip.label.rectTransform.offsetMin = new Vector2(look?.icon != null ? chipSize.y + 4 : 10, 0);
                }
            }
            for (int i = shown; i < chips.Count; i++) chips[i].root.gameObject.SetActive(false);
        }

        Chip Make()
        {
            var chip = new Chip();
            var back = StatsUI.Image(transform, "Effect", StatsUI.Rounded, Color.black, sliced: true);
            chip.back = back;
            chip.root = back.rectTransform;
            chip.root.anchorMin = chip.root.anchorMax = new Vector2(0, 1);
            chip.root.pivot = new Vector2(0, 1);
            chip.root.sizeDelta = chipSize;
            chip.timer = StatsUI.Image(chip.root, "Time", null, Color.white);
            chip.timer.rectTransform.anchorMin = new Vector2(0, 0);
            chip.timer.rectTransform.anchorMax = new Vector2(1, 0);
            chip.timer.rectTransform.offsetMin = new Vector2(6, 3);
            chip.timer.rectTransform.offsetMax = new Vector2(-6, 6);
            chip.icon = StatsUI.Image(chip.root, "Icon", null, Color.white);
            var ir = chip.icon.rectTransform;
            ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f);
            ir.pivot = new Vector2(0, 0.5f);
            ir.sizeDelta = new Vector2(chipSize.y - 8, chipSize.y - 8);
            ir.anchoredPosition = new Vector2(4, 0);
            chip.label = StatsUI.Text(chip.root, "Label", 14, TextAnchor.MiddleLeft, Color.white);
            StatsUI.Fill(chip.label.rectTransform);
            return chip;
        }
    }
}
#endif

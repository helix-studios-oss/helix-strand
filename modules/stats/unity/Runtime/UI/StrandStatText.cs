#if STRAND_UGUI
#nullable enable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// A uGUI Text that shows a stat, an attribute, a formula, the level or the experience of an object,
    /// with a format such as "{name}: {value}". Updates while playing.
    /// </summary>
    [AddComponentMenu("Strand/Stats UI/Stat Text")]
    [RequireComponent(typeof(Text))]
    public sealed class StrandStatText : MonoBehaviour
    {
        public enum Show { Stat, Attribute, Formula, Level, Experience }

        [Tooltip("Whose stats. Empty: the player's (the object tagged Player).")]
        [SerializeField] StrandStats? stats = null;

        [SerializeField] Show show = Show.Stat;

        [Tooltip("The stat or attribute.")]
        [SerializeField] string id = "attack";

        [Tooltip("Formula: what to work out, such as strength * 2 + level.")]
        [SerializeField] string formula = "";

        [Tooltip("{name} {acronym} {value} {base} {max} {percent} {level} {next} (experience to the next level).")]
        [SerializeField, TextArea] string format = "{name}: {value}";

        [SerializeField, Range(0, 4)] int decimals = 0;

        [Tooltip("Color the text with the stat's look color.")]
        [SerializeField] bool useLookColor = false;

        Text? text;
        float nextLook;

        public void Set(StrandStats? stats, Show show, string id, string format, string formula = "")
        {
            this.stats = stats;
            this.show = show;
            this.id = id;
            this.format = format;
            this.formula = formula;
        }

        void Awake() => text = GetComponent<Text>();

        void Update()
        {
            if (text == null) return;
            var s = StatsUI.Resolve(stats, this, ref nextLook);
            if (s != null) stats = s;
            var block = stats != null ? StatsUI.BlockOf(stats) : null;
            if (stats == null || block == null) return;
            try { text.text = Render(stats, block); }
            catch (Exception) { text.text = "?"; }
            if (useLookColor && stats.LookOf(id) is { } look) text.color = look.color;
        }

        string Render(StrandStats stats, StatBlock block)
        {
            double value = 0, max = 0, baseValue = 0;
            string key = id;
            switch (show)
            {
                case Show.Stat:
                    if (block.TryGetStat(id, out var stat)) { value = stat.Value; baseValue = stat.BaseValue; }
                    break;
                case Show.Attribute:
                    if (block.TryGetAttribute(id, out var a)) { value = a.Current; max = block.MaxOf(a); }
                    break;
                case Show.Formula:
                    value = StatsService.Of(Strand.Unity.StrandRunner.Host!).Evaluate(formula, stats.gameObject, null);
                    break;
                case Show.Level:
                    key = block.LevelStat;
                    value = block.StatValue(block.LevelStat);
                    break;
                case Show.Experience:
                    key = block.XpStat;
                    value = block.StatValue(block.XpStat);
                    break;
            }
            var service = StatsService.Of(Strand.Unity.StrandRunner.Host!);
            double next = block.Progression != null ? service.ExperienceToNext(stats.gameObject) : 0;
            var look = stats.LookOf(key);
            return format
                .Replace("{name}", show == Show.Formula ? "" : stats.DisplayName(key))
                .Replace("{acronym}", look != null && look.acronym.Length > 0 ? look.acronym : key.ToUpperInvariant())
                .Replace("{value}", StatsUI.Number(value, decimals))
                .Replace("{base}", StatsUI.Number(baseValue, decimals))
                .Replace("{max}", StatsUI.Number(max, decimals))
                .Replace("{percent}", max > 0 ? StatsUI.Number(value * 100 / max, 0) : "0")
                .Replace("{level}", StatsUI.Number(block.StatValue(block.LevelStat), 0))
                .Replace("{next}", StatsUI.Number(next, 0));
        }
    }
}
#endif

#if STRAND_UGUI
#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// Numbers that pop up over whatever takes damage (and, if on, over what heals) and float away. One in a
    /// scene is enough: it draws on its own overlay canvas.
    /// </summary>
    [AddComponentMenu("Strand/Stats UI/Damage Numbers")]
    [DisallowMultipleComponent]
    public sealed class StrandDamageNumbers : MonoBehaviour
    {
        [SerializeField] Color damage = new Color(1f, 0.92f, 0.55f);
        [Tooltip("Damage at least this big shows larger and red.")]
        [SerializeField] float bigAt = 30f;
        [SerializeField] Color big = new Color(1f, 0.35f, 0.3f);

        [Tooltip("Also show heals (an attribute going up by a change, not by regeneration).")]
        [SerializeField] bool heals = true;
        [SerializeField] Color heal = new Color(0.45f, 1f, 0.55f);

        [SerializeField, Min(0.2f)] float seconds = 1.1f;
        [SerializeField] int fontSize = 26;

        sealed class Pop
        {
            public Text text = null!;
            public Vector3 at;
            public Vector2 drift;
            public float age;
            public bool on;
        }

        readonly List<Pop> pops = new List<Pop>();
        Canvas? canvas;
        StatsService? service;

        void OnDisable() => Unhook();

        void Update()
        {
            var host = StrandRunner.Host;
            if (host != null && (service == null || service.Host != host))
            {
                Unhook();
                service = StatsService.Of(host);
                service.Damaged += OnDamaged;
                service.AttributeChanged += OnChanged;
            }
            var cam = Camera.main;
            foreach (var p in pops)
            {
                if (!p.on) continue;
                p.age += Time.unscaledDeltaTime;
                float t = p.age / seconds;
                if (t >= 1 || cam == null) { p.on = false; p.text.gameObject.SetActive(false); continue; }
                var screen = cam.WorldToScreenPoint(p.at);
                if (screen.z < 0) { p.text.enabled = false; continue; }
                p.text.enabled = true;
                p.text.rectTransform.position = (Vector2)screen + p.drift * t + new Vector2(0, 70 * t);
                float pop = t < 0.12f ? 1 + (0.12f - t) * 4 : 1;
                p.text.rectTransform.localScale = Vector3.one * pop;
                var c = p.text.color;
                c.a = t < 0.6f ? 1 : 1 - (t - 0.6f) / 0.4f;
                p.text.color = c;
            }
        }

        void Unhook()
        {
            if (service == null) return;
            service.Damaged -= OnDamaged;
            service.AttributeChanged -= OnChanged;
            service = null;
        }

        void OnDamaged(object obj, double amount, string kind, object? source)
        {
            if (amount < 0.5) return;
            Spawn(obj, StatsUI.Number(amount, 0), amount >= bigAt ? big : damage, amount >= bigAt ? 1.35f : 1f);
        }

        void OnChanged(StatBlock block, Attribute attribute, double change, object? source)
        {
            if (heals && change >= 0.5 && attribute.Id == block.Health) Spawn(block.Object, "+" + StatsUI.Number(change, 0), heal, 1f);
        }

        void Spawn(object obj, string label, Color color, float scale)
        {
            var go = UnityStatsWorld.GameObjectOf(obj);
            if (go == null) return;
            if (canvas == null) MakeCanvas();
            Pop? pop = pops.Find(p => !p.on);
            if (pop == null)
            {
                pop = new Pop { text = StatsUI.Text(canvas!.transform, "Number", fontSize, TextAnchor.MiddleCenter, color) };
                var outline = pop.text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, 0.8f);
                pops.Add(pop);
            }
            pop.on = true;
            pop.age = 0;
            pop.at = Top(go);
            pop.drift = new Vector2(Random.Range(-40f, 40f), 0);
            pop.text.text = label;
            pop.text.color = color;
            pop.text.fontSize = Mathf.RoundToInt(fontSize * scale);
            pop.text.gameObject.SetActive(true);
            pop.text.rectTransform.sizeDelta = new Vector2(160, 40);
        }

        static Vector3 Top(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return go.transform.position + Vector3.up * 2;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return new Vector3(bounds.center.x, bounds.max.y + 0.2f, bounds.center.z);
        }

        void MakeCanvas()
        {
            var go = new GameObject("Damage Numbers", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
        }
    }
}
#endif

#nullable enable
#if STRAND_UGUI
using Strand.Modules.Audio;
using Strand.Modules.Stats;
using Strand.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// The player's gun on screen: a crosshair that opens with the spread, a hit marker (red for a kill), the gun's
    /// name, sight, ammo and reload (or barrel spin) in a corner, a scope's dark ring while it aims through one, and an
    /// arrow for the wind while there is any. It builds its own canvas; add it to any object in the scene.
    /// </summary>
    [AddComponentMenu("Strand/Gun HUD")]
    [DisallowMultipleComponent]
    public sealed class StrandGunHUD : MonoBehaviour
    {
        public enum Corner { TopRight, BottomRight, TopLeft, BottomLeft }

        [Tooltip("Four lines in the middle of the screen that open with the gun's spread.")]
        [SerializeField] bool crosshair = true;

        [SerializeField] Color color = new Color(1f, 1f, 1f, 0.9f);

        [Tooltip("Length of each line, in pixels at 720p.")]
        [Min(1f)] [SerializeField] float lineLength = 9f;

        [Tooltip("The smallest gap in the middle, in pixels at 720p.")]
        [Min(0f)] [SerializeField] float gap = 5f;

        [Tooltip("A cross flashes when a shot hits something with Strand Stats; red when it is a kill.")]
        [SerializeField] bool hitMarker = true;

        [SerializeField] Color killColor = new Color(1f, 0.25f, 0.2f, 1f);

        [Tooltip("Played with the hit marker, on the Sound Effects channel. Empty: silent.")]
        [SerializeField] AudioClip? hitSound = null;

        [Range(0f, 1f)] [SerializeField] float hitVolume = 0.5f;

        [Tooltip("The gun's name, its ammo and a reload bar.")]
        [SerializeField] bool ammo = true;

        [SerializeField] Corner ammoCorner = Corner.TopRight;

        [Tooltip("A dark ring round the view and a reticle while the gun aims through a Scope sight.")]
        [SerializeField] bool scope = true;

        [Tooltip("An arrow under the ammo that shows where the wind blows (seen from the camera) and how hard, while there is wind.")]
        [SerializeField] bool wind = true;

        RectTransform? root, cross, marker, ammoPanel, scopeView, windArrow;
        Text? windText;
        Image? scopeRing;
        float scoped;
        readonly Image[] lines = new Image[4];
        readonly Image[] marks = new Image[4];
        Text? gunName, ammoText;
        Image? reloadBar;
        RectTransform? quickWindow;
        float hitTime = -1f;
        bool killed;
        ShooterService? service;

        public bool Crosshair { get => crosshair; set => crosshair = value; }
        public AudioClip? HitSound { get => hitSound; set => hitSound = value; }

        void Start() => Build();

        void OnDestroy()
        {
            if (service != null) service.Hit -= OnHit;
            if (root != null) Destroy(root.gameObject);
        }

        void LateUpdate()
        {
            if (root == null) return;
            var host = StrandRunner.Host;
            if (host != null && service == null)
            {
                service = ShooterService.Of(host);
                service.Hit += OnHit;
            }
            var gun = PlayerGun();
            GunState? state = null;
            if (gun != null && service != null) service.TryGetGun(gun.gameObject, out state);

            // Through a scope: the ring comes in as the gun comes up, and the crosshair goes.
            var sight = state?.Sight;
            bool throughScope = scope && sight != null && sight.Scope && state!.Aiming && !state.Reloading;
            scoped = Mathf.MoveTowards(scoped, throughScope ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
            if (scopeView != null)
            {
                scopeView.gameObject.SetActive(scoped > 0f);
                foreach (var image in scopeView.GetComponentsInChildren<Image>()) image.canvasRenderer.SetAlpha(scoped);
            }
            bool showCross = crosshair && gun != null && (sight == null || sight.Crosshair) && scoped <= 0f;
            if (windArrow != null)
            {
                var push = service != null ? service.Wind : Vec3.Zero;
                var cam = UnityEngine.Camera.main;
                bool blows = wind && gun != null && push.Length > 0.05 && cam != null;
                windArrow.parent.gameObject.SetActive(blows);
                if (blows)
                {
                    // Seen from above, turned so up is where the camera looks (looking straight down: the top of the screen).
                    var flat = new Vector3((float)push.X, 0f, (float)push.Z);
                    var ahead = Vector3.ProjectOnPlane(cam!.transform.forward, Vector3.up);
                    if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
                    float angle = flat.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(ahead, flat, Vector3.up) : 0f;
                    windArrow.localRotation = Quaternion.Euler(0, 0, -angle);
                    windText!.text = $"WIND {push.Length:0.#}";
                }
            }

            if (cross != null)
            {
                cross.gameObject.SetActive(showCross);
                if (showCross)
                {
                    float spread = (float)(state != null ? state.CurrentSpread : gun!.Settings.Spread);
                    float open = gap + SpreadPixels(spread);
                    for (int i = 0; i < 4; i++)
                    {
                        var dir = Direction(i);
                        lines[i].rectTransform.anchoredPosition = dir * (open + lineLength / 2f);
                        lines[i].color = color;
                    }
                }
            }

            if (marker != null)
            {
                float t = Time.unscaledTime - hitTime;
                bool show = hitMarker && hitTime >= 0f && t < 0.18f;
                marker.gameObject.SetActive(show);
                if (show)
                {
                    var c = killed ? killColor : color;
                    c.a *= 1f - t / 0.18f;
                    foreach (var m in marks) m.color = c;
                    marker.localScale = Vector3.one * (1f + 0.4f * (1f - t / 0.18f));
                }
            }

            if (ammoPanel != null)
            {
                ammoPanel.gameObject.SetActive(ammo && gun != null);
                if (ammo && gun != null)
                {
                    var s = state?.Settings ?? gun.Settings;
                    gunName!.text = sight != null && s.Sights.Count > 1 ? $"{gun.name.ToUpperInvariant()}  <color=#ffffff88>{sight.Name.ToUpperInvariant()}</color>" : gun.name.ToUpperInvariant();
                    int inMagazine = state?.Ammo ?? (s.Magazine > 0 ? (s.StartAmmo < 0 ? s.Magazine : s.StartAmmo) : 0);
                    int reserve = state?.Reserve ?? s.Reserve;
                    // Unlimited spare ammo: only the magazine counts.
                    ammoText!.text = s.Magazine <= 0 ? (s.InfiniteReserve ? "" : reserve.ToString())
                        : s.InfiniteReserve ? inMagazine.ToString() : $"{inMagazine} <size=18><color=#ffffff99>/ {reserve}</color></size>";
                    if (state != null && state.Jammed && !state.Clearing) ammoText.text = "<color=#ff6655>JAMMED</color> <size=16><color=#ffffff99>reload</color></size>";
                    bool reloading = state != null && state.Reloading && host != null;
                    bool charging = state != null && state.Charge > 0;
                    // Barrels spinning up or down (Spin Up).
                    bool spinning = state != null && s.SpinUp > 0 && state.Spin > 0 && state.Spin < 1;
                    reloadBar!.transform.parent.gameObject.SetActive(reloading || charging || spinning);
                    if (reloading)
                        reloadBar.fillAmount = Mathf.Clamp01((float)((host!.Time - state!.ReloadStart) / System.Math.Max(0.01, state.ReloadEnd - state.ReloadStart)));
                    else if (charging) reloadBar.fillAmount = (float)state!.Charge;
                    else if (spinning) reloadBar.fillAmount = (float)state!.Spin;
                    reloadBar.color = reloading ? new Color(1f, 0.85f, 0.4f, 0.95f) : charging ? new Color(1f, 0.45f, 0.2f, 0.95f)
                        : new Color(0.45f, 0.8f, 1f, 0.95f);
                    // The quick reload window, while it can still be tried.
                    bool quick = reloading && !state!.Clearing && s.ReloadAmount <= 0 && s.QuickReloadTo > s.QuickReloadFrom;
                    quickWindow!.gameObject.SetActive(quick);
                    if (quick)
                    {
                        quickWindow.anchorMin = new Vector2((float)s.QuickReloadFrom, 0);
                        quickWindow.anchorMax = new Vector2((float)s.QuickReloadTo, 1);
                    }
                }
            }
        }

        void OnHit(GunState gun, ShotHit hit)
        {
            if (!(gun.Object is GameObject go) || go == null || !go.TryGetComponent<StrandGun>(out var g) || !g.PlayerControlled) return;
            // What does no harm (a flashlight's beam) marks nothing.
            if (gun.Settings.Damage <= 0) return;
            if (!(hit.Object is GameObject target) || target == null || target.GetComponentInParent<StrandStats>() == null) return;
            // The pellets of one shot hit together: one sound.
            if (hitMarker && hitSound != null && Time.unscaledTime - hitTime > 0.04f) StrandAudio.Play(hitSound, "sfx", hitVolume);
            hitTime = Time.unscaledTime;
            var host = StrandRunner.Host;
            killed = host != null && StatsService.Of(host).IsDead(target);
        }

        /// <summary>The gun the player shoots with now: the first active player gun.</summary>
        static StrandGun? PlayerGun()
        {
            foreach (var g in StrandGun.Active)
                if (g != null && g.PlayerControlled && g.isActiveAndEnabled) return g;
            return null;
        }

        /// <summary>The gap a spread cone makes on screen, in canvas pixels.</summary>
        float SpreadPixels(float degrees)
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null || root == null || degrees <= 0f) return 0f;
            float half = Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return half * root.rect.height * 0.5f;
        }

        static Vector2 Direction(int i) => i switch { 0 => Vector2.up, 1 => Vector2.right, 2 => Vector2.down, _ => Vector2.left };

        void Build()
        {
            var canvas = new GameObject("Gun HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var c = canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 5;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            root = (RectTransform)canvas.transform;

            cross = Box("Crosshair", root, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                var dir = Direction(i);
                lines[i] = Bar("Line", cross, dir.x != 0 ? new Vector2(lineLength, 2f) : new Vector2(2f, lineLength), 0f);
            }
            Bar("Dot", cross, new Vector2(2f, 2f), 0f).rectTransform.anchoredPosition = Vector2.zero;

            marker = Box("Hit Marker", root, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                float angle = 45f + i * 90f;
                var dir = (Vector2)(Quaternion.Euler(0, 0, angle) * Vector3.right);
                marks[i] = Bar("Mark", marker, new Vector2(8f, 2f), angle);
                marks[i].rectTransform.anchoredPosition = dir * 11f;
            }
            marker.gameObject.SetActive(false);

            var anchor = ammoCorner switch
            {
                Corner.TopLeft => new Vector2(0, 1),
                Corner.BottomLeft => new Vector2(0, 0),
                Corner.BottomRight => new Vector2(1, 0),
                _ => new Vector2(1, 1),
            };
            ammoPanel = Box("Ammo", root, new Vector2(220, 84), anchor);
            ammoPanel.anchoredPosition = new Vector2(anchor.x > 0 ? -24 : 24, anchor.y > 0 ? -20 : 20);
            var back = ammoPanel.gameObject.AddComponent<Image>();
            back.sprite = Rounded();
            back.type = Image.Type.Sliced;
            back.color = new Color(0.08f, 0.09f, 0.11f, 0.6f);
            back.raycastTarget = false;
            var align = anchor.x > 0 ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            gunName = Label("Gun", ammoPanel, new Vector2(0, -8), 14, FontStyle.Bold, align, new Color(1f, 1f, 1f, 0.75f));
            ammoText = Label("Count", ammoPanel, new Vector2(0, -26), 30, FontStyle.Bold, align, Color.white);
            var barBack = Box("Reload", ammoPanel, new Vector2(188, 4), new Vector2(0.5f, 0));
            barBack.anchoredPosition = new Vector2(0, 10);
            var backImage = barBack.gameObject.AddComponent<Image>();
            backImage.color = new Color(1f, 1f, 1f, 0.2f);
            backImage.raycastTarget = false;
            reloadBar = Bar("Fill", barBack, new Vector2(188, 4), 0f);
            reloadBar.rectTransform.anchorMin = Vector2.zero;
            reloadBar.rectTransform.anchorMax = Vector2.one;
            reloadBar.rectTransform.sizeDelta = Vector2.zero;
            reloadBar.sprite = Solid();
            reloadBar.type = Image.Type.Filled;
            reloadBar.fillMethod = Image.FillMethod.Horizontal;
            reloadBar.color = new Color(1f, 0.85f, 0.4f, 0.95f);
            // Where a second reload press ends it at once (a gun's Quick Reload).
            var window = new GameObject("Quick", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            window.SetParent(barBack, false);
            window.offsetMin = new Vector2(0, -3);
            window.offsetMax = new Vector2(0, 3);
            var windowImage = window.GetComponent<Image>();
            windowImage.color = new Color(0.35f, 1f, 0.5f, 0.55f);
            windowImage.raycastTarget = false;
            quickWindow = window;
            barBack.gameObject.SetActive(false);

            // The wind, under the ammo panel.
            var windBox = Box("Wind", root, new Vector2(120, 26), anchor);
            windBox.anchoredPosition = new Vector2(anchor.x > 0 ? -24 : 24, anchor.y > 0 ? -110 : 110);
            windText = Label("Speed", windBox, new Vector2(anchor.x > 0 ? -10 : 34, -2), 14, FontStyle.Bold, align, new Color(1f, 1f, 1f, 0.8f));
            windArrow = Box("Arrow", windBox, new Vector2(18, 18), new Vector2(anchor.x > 0 ? 1 : 0, 0.5f));
            windArrow.pivot = new Vector2(0.5f, 0.5f);
            windArrow.anchoredPosition = new Vector2(anchor.x > 0 ? -2 : 12, 0);
            Bar("Shaft", windArrow, new Vector2(2.5f, 14f), 0f).rectTransform.anchoredPosition = new Vector2(0, -2);
            var head = Bar("Head", windArrow, new Vector2(9f, 9f), 45f);
            head.rectTransform.anchoredPosition = new Vector2(0, 4);
            head.sprite = ArrowHead();
            windBox.gameObject.SetActive(false);

            // The scope: the round view in the middle, black round it, and a fine reticle.
            scopeView = Box("Scope", root, Vector2.zero, Vector2.zero);
            scopeView.anchorMin = Vector2.zero;
            scopeView.anchorMax = Vector2.one;
            scopeView.sizeDelta = Vector2.zero;
            scopeView.SetAsFirstSibling();
            var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            ring.SetParent(scopeView, false);
            ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(0.5f, 0.5f);
            ring.sizeDelta = new Vector2(720, 720);
            scopeRing = ring.GetComponent<Image>();
            scopeRing.sprite = ScopeRing();
            scopeRing.raycastTarget = false;
            foreach (var side in new[] { 0f, 1f })
            {
                var black = new GameObject("Side", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                black.SetParent(scopeView, false);
                black.anchorMin = new Vector2(side, 0);
                black.anchorMax = new Vector2(side > 0 ? 1 : 0.5f, 1);
                if (side > 0) { black.anchorMin = new Vector2(0.5f, 0); black.offsetMin = new Vector2(359, 0); black.offsetMax = Vector2.zero; }
                else { black.offsetMin = Vector2.zero; black.offsetMax = new Vector2(-359, 0); }
                var image = black.GetComponent<Image>();
                image.color = Color.black;
                image.raycastTarget = false;
            }
            foreach (var across in new[] { true, false })
            {
                var line = new GameObject("Reticle", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                line.SetParent(scopeView, false);
                line.anchorMin = line.anchorMax = line.pivot = new Vector2(0.5f, 0.5f);
                line.sizeDelta = across ? new Vector2(640, 2f) : new Vector2(2f, 640);
                var image = line.GetComponent<Image>();
                image.color = new Color(0, 0, 0, 0.85f);
                image.raycastTarget = false;
            }
            scopeView.gameObject.SetActive(false);
        }

        // Made once and kept: the scope's ring and the wind arrow's head.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Sprite? ring, corner;

        /// <summary>Black with a clear round hole as wide as it is, its edge soft and a thin dark rim inside.</summary>
        static Sprite ScopeRing()
        {
            if (ring != null) return ring;
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Scope Ring", wrapMode = TextureWrapMode.Clamp };
            float r = N * 0.5f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 0.99f, d));
                // A faint shade toward the edge inside, like a lens.
                a = Mathf.Max(a, Mathf.InverseLerp(0.6f, 0.95f, d) * 0.35f);
                tex.SetPixel(x, y, new Color(0, 0, 0, a));
            }
            tex.Apply();
            ring = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
            return ring;
        }

        /// <summary>The corner of a square (an arrow's head when turned 45°).</summary>
        static Sprite ArrowHead()
        {
            if (corner != null) return corner;
            const int N = 16;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "HUD Corner", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                tex.SetPixel(x, y, new Color(1, 1, 1, x >= N - 4 || y >= N - 4 ? 1f : 0f));
            tex.Apply();
            corner = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
            return corner;
        }

        static RectTransform Box(string name, Transform parent, Vector2 size, Vector2 anchor)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            bool centred = anchor == Vector2.zero && size == Vector2.zero;
            rect.anchorMin = rect.anchorMax = rect.pivot = centred ? new Vector2(0.5f, 0.5f) : anchor;
            rect.sizeDelta = size;
            return rect;
        }

        static Image Bar(string name, Transform parent, Vector2 size, float angle)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.localRotation = Quaternion.Euler(0, 0, angle);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = false;
            // A dark edge keeps white lines readable on bright backgrounds.
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.45f);
            outline.effectDistance = new Vector2(1, -1);
            return image;
        }

        static Text Label(string name, RectTransform panel, Vector2 at, int size, FontStyle style, TextAnchor align, Color colour)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            rect.SetParent(panel, false);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(-32, size + 8);
            var text = rect.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = align;
            text.color = colour;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        // Made once and kept: the same pictures for every HUD.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Sprite? solid;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Sprite? rounded;

        static Sprite Solid()
        {
            if (solid != null) return solid;
            var tex = Texture2D.whiteTexture;
            solid = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            return solid;
        }

        /// <summary>A small rounded box, sliced, for the ammo panel.</summary>
        static Sprite Rounded()
        {
            if (rounded != null) return rounded;
            const int N = 24, R = 8;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "HUD Box", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(R - x - 0.5f, x + 0.5f - (N - R)));
                float dy = Mathf.Max(0, Mathf.Max(R - y - 0.5f, y + 0.5f - (N - R)));
                float a = Mathf.Clamp01(R - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
            return rounded;
        }
    }
}
#endif

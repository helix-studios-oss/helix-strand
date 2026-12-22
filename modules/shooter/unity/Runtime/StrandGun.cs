#nullable enable
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Modules.Stats;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>How a player gun aims.</summary>
    public enum GunAim
    {
        /// <summary>Where the camera looks (the middle of the screen): third and first person.</summary>
        Camera,
        /// <summary>At the mouse cursor (or what is under it) on the ground, or along the right stick: top-down and twin-stick games.</summary>
        Mouse,
        /// <summary>Where the muzzle points.</summary>
        Muzzle,
        /// <summary>At the mouse cursor (or along the right stick) on the upright plane across the view: side views.</summary>
        Side,
    }

    /// <summary>
    /// Makes a GameObject a gun: the Shooter module fires it when its holder presses the fire button
    /// (player guns) or when an Instruction says so, deals damage through Strand Stats and fires its
    /// Triggers on this object's Events.
    /// </summary>
    [AddComponentMenu("Strand/Gun")]
    [DisallowMultipleComponent]
    public sealed class StrandGun : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandGun> active = new List<StrandGun>();

        public static IReadOnlyList<StrandGun> Active => active;

        [SerializeField] GunSettings settings = new GunSettings();

        [Tooltip("Where bullets come out, pointing forward. Empty: this object.")]
        [SerializeField] Transform? muzzle = null;

        [Tooltip("Who holds it: the source of its damage, and what its bullets never hit. Empty: the nearest parent with a Strand Stats, else the root.")]
        [SerializeField] GameObject? holder = null;

        [Tooltip("The player fires it with the buttons below. Turn off for enemies and turrets (they fire with the Fire Instruction).")]
        [SerializeField] bool playerControlled = true;

        [StrandInput] [SerializeField] string fireInput = "<Mouse>/leftButton|<Gamepad>/rightTrigger";
        [StrandInput] [SerializeField] string reloadInput = "<Keyboard>/r|<Gamepad>/buttonWest";

        [Tooltip("Held to aim: Aim Spread tightens the shots. A Strand Character with IK: Aim raises the gun, and a Shot Camera's Aim section zooms in, while the same button is held.")]
        [StrandInput] [SerializeField] string aimInput = "<Mouse>/rightButton|<Gamepad>/leftTrigger";

        [Tooltip("Pressed to go to the gun's next sight (its Sights).")]
        [StrandInput] [SerializeField] string sightInput = "<Keyboard>/t|<Gamepad>/dpad/up";

        [Tooltip("Held to lean out to the left round cover (a Strand Character holding it).")]
        [StrandInput] [SerializeField] string leanLeftInput = "<Keyboard>/q|<Gamepad>/dpad/left";

        [Tooltip("Held to lean out to the right.")]
        [StrandInput] [SerializeField] string leanRightInput = "<Keyboard>/e|<Gamepad>/dpad/right";

        [Tooltip("How player shots aim: where the camera looks, at the mouse cursor on the ground (top-down), where the muzzle points, or at the cursor across a side view.")]
        [SerializeField] GunAim aim = GunAim.Camera;

        [Tooltip("Mouse and Side aim: a stick that aims instead of the mouse while it is pushed (twin-stick).")]
        [StrandInput] [SerializeField] string stickInput = "<Gamepad>/rightStick";

        [Tooltip("What bullets and aiming can hit.")]
        [SerializeField] LayerMask hitLayers = Physics.DefaultRaycastLayers;

        [Tooltip("Draw a short line for each hitscan bullet.")]
        [SerializeField] bool tracers = true;

        [SerializeField] Color tracerColor = new Color(1f, 0.85f, 0.4f, 1f);

        [Tooltip("A short flash of light at the muzzle with each shot.")]
        [SerializeField] bool muzzleFlash = true;

        [Tooltip("Shown at the muzzle with each shot instead of the built-in flash (a particle effect). Removed after 2 seconds.")]
        [SerializeField] GameObject? muzzleFlashPrefab = null;

        [Tooltip("Sparks where bullets land, and bullet holes on walls and props (not on characters).")]
        [SerializeField] bool impacts = true;

        [Tooltip("Shown where bullets land instead of the built-in sparks, facing out of the surface (bullet holes stay, with Impacts on). Removed after 2 seconds.")]
        [SerializeField] GameObject? impactPrefab = null;

        [Tooltip("Shown where bullets hit something with Strand Stats (a character) instead of the Impact Prefab or the built-in blood. Removed after 2 seconds.")]
        [SerializeField] GameObject? fleshImpactPrefab = null;

        [Tooltip("What bullet holes look like (a material whose texture is the hole). Empty: a round dark spot.")]
        [SerializeField] Material? holeMaterial = null;

        [Tooltip("A particle system on the gun that throws the empty cases: one case with each shot (it should not play by itself). Empty: a small glowing dot.")]
        [SerializeField] ParticleSystem? casings = null;

        [Tooltip("What flying bullets look like. Empty: a small sphere.")]
        [SerializeField] GameObject? projectilePrefab = null;

        [Header("Sounds")]
        [Tooltip("One of these plays with each shot, in 3D at the muzzle: loud nearby, fainter with distance. On the Sound Effects channel of the Audio module.")]
        [SerializeField] AudioClip[] fireSounds = new AudioClip[0];

        [Tooltip("Played when a reload starts: the magazine comes out.")]
        [SerializeField] AudioClip? reloadSound = null;

        [Tooltip("Played at two thirds of the reload: the new magazine goes in.")]
        [SerializeField] AudioClip? reloadEndSound = null;

        [Tooltip("Played when the trigger is pulled with no bullets.")]
        [SerializeField] AudioClip? emptySound = null;

        [Tooltip("One of these plays where a bullet lands; with a Blast Radius, where it goes off (an explosion).")]
        [SerializeField] AudioClip[] impactSounds = new AudioClip[0];

        [Tooltip("Played when a Strand Loadout takes it in hand.")]
        [SerializeField] AudioClip? drawSound = null;

        [Tooltip("Played when a shot jams it (its Jam Chance).")]
        [SerializeField] AudioClip? jamSound = null;

        [Tooltip("Played as a reload clears a jam. Empty: the Slide Sound.")]
        [SerializeField] AudioClip? unjamSound = null;

        [Header("Streams and barrels")]
        [Tooltip("Turned round its forward axis as the gun's barrels spin (Spin Up): a minigun's barrels.")]
        [SerializeField] Transform? spinner = null;

        [Tooltip("Degrees a second the Spinner turns at full spin.")]
        [SerializeField] float spinSpeed = 1500f;

        [Tooltip("Shown while it keeps firing (a stream pouring, a Toggle gun switched on): a flame, a beam of light. Empty: a stream with damage pours built-in fire.")]
        [SerializeField] GameObject? streamObject = null;

        [Header("Trajectory")]
        [Tooltip("The color of the arc a Trajectory sight draws, and of the ring where it lands.")]
        [SerializeField] Color arcColor = new Color(1f, 1f, 1f, 0.85f);

        [Header("Laser")]
        [Tooltip("A laser from the muzzle to where its shots go, while its holder aims.")]
        [SerializeField] bool laser = false;

        [SerializeField] Color laserColor = new Color(1f, 0.1f, 0.08f, 0.85f);

        [Tooltip("How loud this gun's sounds are.")]
        [Range(0f, 1f)] [SerializeField] float volume = 1f;

        [Header("Kick")]
        [Tooltip("How hard it kicks back and up in the hands of a Strand Character with IK: Aim, from its Recoil: 1 as is, 2 twice as hard.")]
        [Min(0f)] [SerializeField] float kick = 1f;

        [Tooltip("Of the camera's Recoil, the part that stays: the view climbs while it keeps firing and the player pulls it down. 0: the view eases all the way back.")]
        [Range(0f, 1f)] [SerializeField] float climb = 0f;

        [Header("Slide")]
        [Tooltip("A part of the gun that moves back and returns with each shot and as a reload ends: a pistol's slide, a shotgun's pump. Empty: none.")]
        [SerializeField] Transform? slide = null;

        [Tooltip("Meters the Slide moves back.")]
        [Min(0f)] [SerializeField] float slideTravel = 0.05f;

        [Tooltip("Seconds after the shot the Slide moves: 0 when the shot moves it (a pistol), about 0.25 when a hand does (a pump).")]
        [Min(0f)] [SerializeField] float slideDelay = 0f;

        [Tooltip("Played as the Slide moves (the rack of a pump).")]
        [SerializeField] AudioClip? slideSound = null;

        [Header("Animation")]
        [Tooltip("While a Strand Character holds it: the number written to its Animator's \"Gun\" parameter, which picks the controller's poses for this kind of gun (its idle, walk and aim; 1 a pistol, 2 a rifle in the demo's controller). 0: none.")]
        [Min(0)] [SerializeField] int pose = 0;

        [Tooltip("The Animator state its holder plays with each shot (on the layer that has it): the finger on the trigger and the body taking the kick. Empty: the IK kick alone.")]
        [SerializeField] string fireAnimation = "";

        [Tooltip("The Animator state its holder plays when it takes it in hand (from the back, from the hip), on the layer that has it; meanwhile the hands follow the animation. Empty: it comes up from the hip by IK.")]
        [SerializeField] string drawAnimation = "";

        [Tooltip("The Animator state its holder plays as it puts it away, on the layer that has it; it is put away (inactive) near the state's end. Needs Holster After.")]
        [SerializeField] string holsterAnimation = "";

        [Tooltip("With a Holster Animation: seconds a Strand Character stands still with it lowered, after aiming, before it puts it away. Aiming or the trigger takes it out again (its Draw Animation). 0: never.")]
        [Min(0f)] [SerializeField] float holsterAfter = 0f;

        [Tooltip("The Animator state its holder plays when a Strand Loadout puts it away (its draw backwards), on the layer that has it; it stays in the hands until Put Away Seconds pass. Empty: put away at once.")]
        [SerializeField] string putAwayAnimation = "";

        [Tooltip("How long the Put Away Animation takes.")]
        [Min(0f)] [SerializeField] float putAwaySeconds = 0f;

        public GunSettings Settings => settings;
        public Transform Muzzle => muzzle != null ? muzzle : transform;
        public bool PlayerControlled { get => playerControlled; set => playerControlled = value; }
        public string FireInput { get => fireInput; set => fireInput = value; }
        public string ReloadInput { get => reloadInput; set => reloadInput = value; }
        public string AimInput { get => aimInput; set => aimInput = value; }
        public bool MuzzleFlash { get => muzzleFlash; set => muzzleFlash = value; }
        public GameObject? MuzzleFlashPrefab { get => muzzleFlashPrefab; set => muzzleFlashPrefab = value; }
        public bool Impacts { get => impacts; set => impacts = value; }
        public GameObject? ImpactPrefab { get => impactPrefab; set => impactPrefab = value; }
        public GameObject? FleshImpactPrefab { get => fleshImpactPrefab; set => fleshImpactPrefab = value; }
        public Material? HoleMaterial { get => holeMaterial; set => holeMaterial = value; }
        public ParticleSystem? Casings { get => casings; set => casings = value; }
        public AudioClip? DrawSound { get => drawSound; set => drawSound = value; }
        public AudioClip? JamSound { get => jamSound; set => jamSound = value; }
        public AudioClip? UnjamSound { get => unjamSound; set => unjamSound = value; }
        public bool Laser { get => laser; set => laser = value; }
        public Color LaserColor { get => laserColor; set => laserColor = value; }
        public float Kick { get => kick; set => kick = value; }
        public float Climb { get => climb; set => climb = value; }
        public GunAim Aim { get => aim; set => aim = value; }
        public string SightInput { get => sightInput; set => sightInput = value; }
        public string LeanLeftInput { get => leanLeftInput; set => leanLeftInput = value; }
        public string LeanRightInput { get => leanRightInput; set => leanRightInput = value; }
        public string StickInput { get => stickInput; set => stickInput = value; }
        public Transform? Spinner { get => spinner; set => spinner = value; }
        public float SpinSpeed { get => spinSpeed; set => spinSpeed = value; }
        public GameObject? StreamObject { get => streamObject; set => streamObject = value; }
        public Color ArcColor { get => arcColor; set => arcColor = value; }
        public LayerMask HitLayers { get => hitLayers; set => hitLayers = value; }
        public bool Tracers { get => tracers; set => tracers = value; }
        public Color TracerColor { get => tracerColor; set => tracerColor = value; }
        public GameObject? ProjectilePrefab { get => projectilePrefab; set => projectilePrefab = value; }
        public AudioClip[] FireSounds { get => fireSounds; set => fireSounds = value; }
        public AudioClip? ReloadSound { get => reloadSound; set => reloadSound = value; }
        public AudioClip? ReloadEndSound { get => reloadEndSound; set => reloadEndSound = value; }
        public AudioClip? EmptySound { get => emptySound; set => emptySound = value; }
        public AudioClip[] ImpactSounds { get => impactSounds; set => impactSounds = value; }
        public float Volume { get => volume; set => volume = value; }
        public Transform? Slide { get => slide; set => slide = value; }
        public float SlideTravel { get => slideTravel; set => slideTravel = value; }
        public float SlideDelay { get => slideDelay; set => slideDelay = value; }
        public AudioClip? SlideSound { get => slideSound; set => slideSound = value; }
        public int Pose { get => pose; set => pose = value; }
        public string FireAnimation { get => fireAnimation; set => fireAnimation = value; }
        public string DrawAnimation { get => drawAnimation; set => drawAnimation = value; }
        public string HolsterAnimation { get => holsterAnimation; set => holsterAnimation = value; }
        public string PutAwayAnimation { get => putAwayAnimation; set => putAwayAnimation = value; }
        public float PutAwaySeconds { get => putAwaySeconds; set => putAwaySeconds = Mathf.Max(0f, value); }
        public float HolsterAfter { get => holsterAfter; set => holsterAfter = Mathf.Max(0f, value); }

        /// <summary>Who holds it (see the field's tooltip).</summary>
        public GameObject Holder
        {
            get
            {
                if (holder != null) return holder;
                var stats = GetComponentInParent<StrandStats>();
                return stats != null ? stats.gameObject : transform.root.gameObject;
            }
            set => holder = value;
        }

        void OnEnable() => active.Add(this);

        void OnDisable()
        {
            active.Remove(this);
            ShowLaser(false, default, default);
            ShowArc(null, null);
            if (streamObject != null) streamObject.SetActive(false);
        }

        LineRenderer? laserLine;
        Transform? laserDot;
        LineRenderer? arcLine, arcRing;
        readonly List<Vec3> arcPoints = new List<Vec3>();

        /// <summary>
        /// Every frame: the Spinner turns with the barrels' spin, the Stream Object shows while it keeps firing, and while it
        /// is aimed the Laser (its own, or its sight's) and the arc of a Trajectory sight.
        /// </summary>
        void LateUpdate()
        {
            var host = Strand.Unity.StrandRunner.Host;
            GunState? state = null;
            var shooter = host != null ? ShooterService.Of(host) : null;
            if (shooter != null) shooter.TryGetGun(gameObject, out state);
            if (spinner != null && state != null && state.Spin > 0) spinner.Rotate(0f, 0f, spinSpeed * (float)state.Spin * Time.deltaTime, Space.Self);
            if (streamObject != null)
            {
                bool on = state != null && state.Firing;
                if (streamObject.activeSelf != on) streamObject.SetActive(on);
            }
            var sight = state?.Sight;
            bool aimed = state != null && state.Aiming && !state.Reloading;
            if (aimed && sight != null && sight.Trajectory && shooter!.Trajectory(gameObject, arcPoints, out var landing)) ShowArc(arcPoints, landing);
            else ShowArc(null, null);
            if (!(laser || sight is { Laser: true }) || !aimed || !shooter!.World.TryAim(gameObject, out var o, out var d))
            {
                ShowLaser(false, default, default);
                return;
            }
            var from = new Vector3((float)o.X, (float)o.Y, (float)o.Z);
            var dir = new Vector3((float)d.X, (float)d.Y, (float)d.Z);
            float range = (float)System.Math.Max(1, Settings.Range);
            var to = from + dir * range;
            float nearest = range;
            var holder = Holder;
            foreach (var h in Physics.RaycastAll(from, dir, range, hitLayers, QueryTriggerInteraction.Ignore))
                if (h.distance < nearest && (holder == null || !h.collider.transform.IsChildOf(holder.transform)))
                {
                    nearest = h.distance;
                    to = h.point;
                }
            ShowLaser(true, from, to);
        }

        /// <summary>The arc a flying bullet would take, and a ring where it lands (as wide as its blast); null hides them.</summary>
        void ShowArc(List<Vec3>? points, ShotHit? landing)
        {
            if (points == null || points.Count < 2)
            {
                if (arcLine != null) arcLine.enabled = false;
                if (arcRing != null) arcRing.enabled = false;
                return;
            }
            if (arcLine == null)
            {
                arcLine = Line("Arc", 0.025f, 0.015f);
                arcRing = Line("Landing", 0.03f, 0.03f);
                arcRing.loop = true;
            }
            arcLine.enabled = true;
            arcLine.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) arcLine.SetPosition(i, new Vector3((float)points[i].X, (float)points[i].Y, (float)points[i].Z));
            arcLine.startColor = arcColor;
            arcLine.endColor = new Color(arcColor.r, arcColor.g, arcColor.b, arcColor.a * 0.5f);
            if (!(landing is ShotHit hit)) { arcRing!.enabled = false; return; }
            var at = new Vector3((float)hit.Point.X, (float)hit.Point.Y, (float)hit.Point.Z);
            var up = new Vector3((float)hit.Normal.X, (float)hit.Normal.Y, (float)hit.Normal.Z);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            var turn = Quaternion.FromToRotation(Vector3.up, up.normalized);
            float radius = Mathf.Max(0.3f, (float)Settings.BlastRadius);
            const int N = 32;
            arcRing!.enabled = true;
            arcRing.positionCount = N;
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                arcRing.SetPosition(i, at + turn * new Vector3(Mathf.Cos(a) * radius, 0.03f, Mathf.Sin(a) * radius));
            }
            arcRing.startColor = arcRing.endColor = arcColor;
        }

        LineRenderer Line(string name, float start, float end)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.startWidth = start;
            line.endWidth = end;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.sharedMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            return line;
        }

        void ShowLaser(bool on, Vector3 from, Vector3 to)
        {
            if (!on)
            {
                if (laserLine != null) laserLine.enabled = false;
                if (laserDot != null) laserDot.gameObject.SetActive(false);
                return;
            }
            if (laserLine == null)
            {
                var material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
                laserLine = new GameObject("Laser").AddComponent<LineRenderer>();
                laserLine.transform.SetParent(transform, false);
                laserLine.positionCount = 2;
                laserLine.startWidth = 0.006f;
                laserLine.endWidth = 0.004f;
                laserLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                laserLine.sharedMaterial = material;
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dot.GetComponent<Collider>());
                dot.name = "Laser Dot";
                dot.transform.SetParent(laserLine.transform, false);
                dot.transform.localScale = Vector3.one * 0.035f;
                var r = dot.GetComponent<Renderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                laserDot = dot.transform;
            }
            laserLine.enabled = true;
            laserLine.startColor = laserColor;
            laserLine.endColor = new Color(laserColor.r, laserColor.g, laserColor.b, laserColor.a * 0.6f);
            laserLine.SetPosition(0, from);
            laserLine.SetPosition(1, to);
            laserDot!.gameObject.SetActive(true);
            laserDot.position = to;
            laserDot.GetComponent<Renderer>().material.color = laserColor;
        }
    }
}

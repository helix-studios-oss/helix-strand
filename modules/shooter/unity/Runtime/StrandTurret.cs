#nullable enable
using Strand.Modules.Stats;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// A gun no one holds that aims and shoots by itself: a sentry. It turns its Yaw and Pitch parts toward its target,
    /// at Turn Speed, and pulls the trigger while its muzzle lines up with it, in Range and in sight. With nothing to
    /// shoot it sweeps from side to side. With a Strand Stats on it, it stops once its health is gone.
    /// </summary>
    [AddComponentMenu("Strand/Turret")]
    [DisallowMultipleComponent]
    public sealed class StrandTurret : MonoBehaviour
    {
        [Tooltip("The gun it fires: a Strand Gun no player controls. Empty: the first one under it.")]
        [SerializeField] StrandGun? gun = null;

        [Tooltip("Turns left and right toward the target. Empty: this object.")]
        [SerializeField] Transform? yaw = null;

        [Tooltip("Tilts up and down toward the target (under Yaw). Empty: Yaw tilts too.")]
        [SerializeField] Transform? pitch = null;

        [Tooltip("What it shoots at. Empty: what its gun was told to aim at (Aim at), else the nearest object with the Target Tag.")]
        [SerializeField] GameObject? target = null;

        [Tooltip("Without a Target: it looks for the nearest object with this tag.")]
        [SerializeField] string targetTag = "Player";

        [Tooltip("Meters it sees and shoots.")]
        [Min(0f)] [SerializeField] float range = 18f;

        [Tooltip("Degrees a second it turns.")]
        [Min(1f)] [SerializeField] float turnSpeed = 110f;

        [Tooltip("How far it tilts down (x) and up (y), in degrees.")]
        [SerializeField] Vector2 tilt = new Vector2(30f, 50f);

        [Tooltip("It fires while the target is within these degrees of where the muzzle points.")]
        [Range(0.5f, 45f)] [SerializeField] float fireAngle = 4f;

        [Tooltip("It needs a clear line to the target: walls and cover hide it.")]
        [SerializeField] bool needsSight = true;

        [Tooltip("With nothing to shoot, it sweeps this many degrees to each side of where it started. 0: it holds still.")]
        [Range(0f, 180f)] [SerializeField] float sweep = 40f;

        [Tooltip("It is on: off, it holds still and doesn't shoot.")]
        [SerializeField] bool online = true;

        float restYaw, sweepTime, nextLook;
        GameObject? found;
        bool holding;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public StrandGun? Gun { get => gun; set => gun = value; }
        public GameObject? Target { get => target; set => target = value; }
        public bool Online { get => online; set => online = value; }

        /// <summary>What it aims at now; null while it sweeps.</summary>
        public GameObject? Current { get; private set; }

        public void Configure(Transform? yawPart, Transform? pitchPart, float meters, float degreesPerSecond, float sweepDegrees)
        {
            yaw = yawPart;
            pitch = pitchPart;
            range = meters;
            turnSpeed = degreesPerSecond;
            sweep = sweepDegrees;
        }

        void Start()
        {
            if (gun == null) gun = GetComponentInChildren<StrandGun>();
            restYaw = (yaw != null ? yaw : transform).localEulerAngles.y;
        }

        void OnDisable() => Hold(false);

        void Update()
        {
            var host = StrandRunner.Host;
            if (gun == null || host == null) return;
            var shooter = ShooterService.Of(host);
            if (!online || !gun.isActiveAndEnabled || StatsService.Of(host).IsDead(gameObject)) { Current = null; Hold(false); return; }
            var state = shooter.Gun(gun.gameObject);
            var muzzle = gun.Muzzle;

            // What to shoot: the field, the gun's Aim at, else the nearest tagged one (looked for a few times a second).
            var goal = target != null ? target : state.AimAt as GameObject;
            if (goal == null)
            {
                if (Time.time >= nextLook)
                {
                    nextLook = Time.time + 0.25f;
                    found = Nearest(muzzle.position);
                }
                goal = found;
            }
            bool seen = false;
            var aim = Vector3.zero;
            if (goal != null && goal.activeInHierarchy && !StatsService.Of(host).IsDead(goal))
            {
                aim = UnityShooterWorld.AimPointOf(goal);
                seen = Vector3.Distance(muzzle.position, aim) <= range && Visible(muzzle.position, aim, goal);
            }
            Current = seen ? goal : null;

            var turner = yaw != null ? yaw : transform;
            float step = turnSpeed * Time.deltaTime;
            if (seen)
            {
                var to = aim - muzzle.position;
                var up = turner.parent != null ? turner.parent.up : Vector3.up;
                var flat = Vector3.ProjectOnPlane(to, up);
                if (pitch == null)
                    // One part turns both ways.
                    turner.rotation = Quaternion.RotateTowards(turner.rotation, Quaternion.LookRotation(to, up), step);
                else
                {
                    // The yaw part about the up of its parent, the pitch part about its own right (down is positive).
                    if (flat.sqrMagnitude > 1e-6f) turner.rotation = Quaternion.RotateTowards(turner.rotation, Quaternion.LookRotation(flat, up), step);
                    float want = Mathf.Clamp(-Mathf.Atan2(Vector3.Dot(to, up), flat.magnitude) * Mathf.Rad2Deg, -tilt.y, tilt.x);
                    var e = pitch.localEulerAngles;
                    pitch.localEulerAngles = new Vector3(Mathf.MoveTowards(Mathf.DeltaAngle(0f, e.x), want, step), e.y, e.z);
                }
                bool lined = Vector3.Angle(muzzle.forward, to) <= fireAngle;
                var s = state.Settings;
                if (!lined) Hold(false);
                else if (s.Automatic || s.Stream || s.SpinUp > 0 || s.Toggle) Hold(true);
                else shooter.Fire(gun.gameObject);
                sweepTime = 0f;
                return;
            }
            Hold(false);
            if (sweep <= 0f) return;
            // Sweeping: slowly from side to side round where it started.
            sweepTime += Time.deltaTime;
            float swing = restYaw + Mathf.Sin(sweepTime * turnSpeed * 0.25f * Mathf.Deg2Rad) * sweep;
            var local = turner.localEulerAngles;
            turner.localRotation = Quaternion.RotateTowards(turner.localRotation, Quaternion.Euler(local.x, swing, local.z), step * 0.5f);
        }

        void Hold(bool on)
        {
            if (holding == on || gun == null) return;
            var host = StrandRunner.Host;
            if (host == null) return;
            holding = on;
            ShooterService.Of(host).HoldTrigger(gun.gameObject, on);
        }

        GameObject? Nearest(Vector3 from)
        {
            if (string.IsNullOrEmpty(targetTag)) return null;
            GameObject? best = null;
            float bestDistance = range;
            GameObject[] tagged;
            try { tagged = GameObject.FindGameObjectsWithTag(targetTag); }
            catch (UnityException) { return null; }
            foreach (var go in tagged)
            {
                float d = Vector3.Distance(from, go.transform.position);
                if (d < bestDistance && !go.transform.IsChildOf(transform)) { best = go; bestDistance = d; }
            }
            return best;
        }

        bool Visible(Vector3 from, Vector3 to, GameObject goal)
        {
            if (!needsSight) return true;
            var d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, hits, d.magnitude, gun != null ? gun.HitLayers : Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Transform? first = null;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].transform.IsChildOf(transform) || hits[i].distance >= nearest) continue;
                nearest = hits[i].distance;
                first = hits[i].transform;
            }
            return first == null || first.IsChildOf(goal.transform);
        }
    }
}

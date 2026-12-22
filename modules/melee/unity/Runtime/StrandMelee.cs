#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// Makes a GameObject a melee fighter. Set up in sections: Attacks (the combo), Defense (block, parry, perfect
    /// dodge, slow motion, counter), Weapons (drawn, put away and switched, with hand IK), Player (buttons), Hits,
    /// Animation and Simple Visuals (a weapon that swings and a shield that rises without animations). The Melee
    /// module runs its attacks when the player presses the buttons or an Instruction says so, deals damage through
    /// Strand Stats and fires its Triggers on this object's Events. Its actions also go in Character Action Sets
    /// (Block, Parry, Counter, Draw, Switch Weapon).
    /// </summary>
    [AddComponentMenu("Strand/Melee")]
    [Icon("Packages/com.helixstudios.strand.melee/Editor/StrandIcons/strand-melee.png")]
    [DisallowMultipleComponent]
    public sealed class StrandMelee : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandMelee> active = new List<StrandMelee>();

        public static IReadOnlyList<StrandMelee> Active => active;

        // Attacks and Defense (the Melee module's own numbers; the weapon ones come from the Weapons section).
        [SerializeField] MeleeSettings settings = new MeleeSettings();

        [SerializeField] MeleeWeapons weapons = new MeleeWeapons();

        [Tooltip("The player attacks and blocks with the buttons below. Turn off for enemies (they fight with the Attack and Block Instructions).")]
        [SerializeField] bool playerControlled = true;

        [StrandInput] [SerializeField] string attackInput = "<Mouse>/leftButton|<Gamepad>/buttonWest";
        [StrandInput] [SerializeField] string blockInput = "<Mouse>/rightButton|<Gamepad>/leftShoulder";

        [Tooltip("The second attack button: attacks whose Input is \"heavy\". Empty: none.")]
        [StrandInput] [SerializeField] string heavyInput = "";

        [Tooltip("Locks on the nearest foe, or lets go. Empty: none (or the Select target Instruction).")]
        [StrandInput] [SerializeField] string targetInput = "";

        [Tooltip("Goes on to the next foe while locked on. Empty: none.")]
        [StrandInput] [SerializeField] string nextTargetInput = "";

        [Tooltip("Skill assets (Create > Strand > Melee > Skill) added after the Attacks.")]
        [SerializeField] List<StrandMeleeSkill> skills = new List<StrandMeleeSkill>();

        [Tooltip("Takes the weapon out or puts it away. Empty: none (or use the Draw Weapon action of an Action Set).")]
        [StrandInput] [SerializeField] string drawInput = "";

        [Tooltip("Switches to the next weapon. Empty: none (or use the Switch Weapon action of an Action Set).")]
        [StrandInput] [SerializeField] string switchInput = "";

        [Tooltip("What attacks can hit. Only objects with a Strand Stats or a Rigidbody are hit.")]
        [SerializeField] LayerMask hitLayers = Physics.DefaultRaycastLayers;

        [Tooltip("Only objects with this tag are hit (and picked as targets). Empty: any.")]
        [SerializeField] string hitTag = "";

        [SerializeField] MeleeFeedback feedback = new MeleeFeedback();

        [SerializeField] MeleeAnimation animations = new MeleeAnimation();

        [Tooltip("A weapon pivot (the hand or the shoulder) to swing with each attack. Empty: no swing; use the Animation section or the Triggers.")]
        [SerializeField] Transform? weapon = null;

        [Tooltip("How far the weapon turns to each side when it swings, in degrees.")]
        [SerializeField] float swingAngle = 75f;

        [Tooltip("A shield to raise while blocking. Empty: the weapon is held across instead.")]
        [SerializeField] Transform? shield = null;

        [Tooltip("How far the shield moves (in its parent's space) when raised.")]
        [SerializeField] Vector3 shieldRaise = new Vector3(0f, 0.25f, 0.25f);

        [Tooltip("A marker shown over the foe it is locked on (Select target, the target button); hidden without one.")]
        [SerializeField] Transform? targetMarker = null;

        /// <summary>The Attacks and Defense numbers (Instructions and demo builders may change them before play).</summary>
        public MeleeSettings Settings => settings;
        public MeleeWeapons Weapons => weapons;
        public MeleeAnimation Animation => animations;
        public bool PlayerControlled { get => playerControlled; set => playerControlled = value; }
        public string AttackInput { get => attackInput; set => attackInput = value; }
        public string BlockInput { get => blockInput; set => blockInput = value; }
        public string DrawInput { get => drawInput; set => drawInput = value; }
        public string SwitchInput { get => switchInput; set => switchInput = value; }
        public LayerMask HitLayers { get => hitLayers; set => hitLayers = value; }
        public string HitTag { get => hitTag; set => hitTag = value ?? ""; }
        public string HeavyInput { get => heavyInput; set => heavyInput = value; }
        public string TargetInput { get => targetInput; set => targetInput = value; }
        public string NextTargetInput { get => nextTargetInput; set => nextTargetInput = value; }
        public List<StrandMeleeSkill> Skills => skills;
        public MeleeFeedback Feedback => feedback;
        public Transform? Weapon { get => weapon; set { weapon = value; CaptureRest(); } }
        public Transform? Shield { get => shield; set { shield = value; CaptureRest(); } }
        public Transform? TargetMarker { get => targetMarker; set => targetMarker = value; }

        // What the module last showed: phase, attack, how long, blocking.
        MeleePhase phase;
        int attack;
        float phaseStart;
        float phaseSeconds;
        bool blocking;
        Quaternion weaponRest = Quaternion.identity;
        Quaternion from = Quaternion.identity;
        Vector3 shieldRest;
        bool rested;
        Animator? cachedAnimator;
        StrandMeleeIK? ikRelay;
        int attackLayer = -1;
        bool drawAnimated;
        Vector3[] weaponScales = new Vector3[0];
        float animatorSpeed = 1f;
        bool slowed;
        string hurtState = "";
        int hurtFrame = -1;
        TrailRenderer?[] trails = new TrailRenderer?[0];
        AudioSource? voice;

        public MeleePhase Phase => phase;
        public bool Blocking => blocking;

        void OnEnable() { active.Add(this); CaptureRest(); }
        void OnDisable() => active.Remove(this);

        void Start()
        {
            // Weapons keep the size they have in the scene wherever they go (bones are often scaled), and start in the
            // hand (the first one, Start Drawn) or in their holsters.
            weaponScales = new Vector3[weapons.weapons.Count];
            for (int i = 0; i < weapons.weapons.Count; i++)
                weaponScales[i] = weapons.weapons[i]?.model != null ? weapons.weapons[i].model!.lossyScale : Vector3.one;
            for (int i = 0; i < weapons.weapons.Count; i++) Attach(i, weapons.startDrawn && i == 0);
            trails = new TrailRenderer?[weapons.weapons.Count];
            for (int i = 0; i < weapons.weapons.Count; i++) trails[i] = MakeTrail(weapons.weapons[i]);
        }

        /// <summary>The settings the Melee module runs: Attacks and Defense, plus the Weapons section.</summary>
        public MeleeSettings BuildSettings()
        {
            var s = settings.Clone();
            foreach (var skill in skills) if (skill != null) s.Attacks.Add(skill.Build());
            s.Weapons = new List<MeleeWeapon>();
            foreach (var w in weapons.weapons) if (w != null) s.Weapons.Add(w.Build());
            s.StartDrawn = weapons.startDrawn;
            s.AutoDraw = weapons.autoDraw;
            s.SheatheAfter = weapons.sheatheAfter;
            s.SheatheAfterInCombat = weapons.sheatheAfterInCombat;
            s.ThreatRadius = weapons.threatRadius;
            return s;
        }

        void CaptureRest()
        {
            if (weapon != null) weaponRest = weapon.localRotation;
            if (shield != null) shieldRest = shield.localPosition;
            rested = true;
        }

        /// <summary>The Animator it plays: the Animation section's, else the first on this object or its children.</summary>
        public Animator? FindAnimator()
        {
            if (animations.animator != null) return animations.animator;
            if (cachedAnimator == null) cachedAnimator = GetComponentInChildren<Animator>();
            return cachedAnimator;
        }

        FighterState? State =>
            StrandRunner.Host is Strand.Runtime.Host host && MeleeService.Of(host).TryGetFighter(gameObject, out var f) ? f : null;

        /// <summary>Called by the module when the fighter changes what it does.</summary>
        public void Show(MeleePhase newPhase, int attackIndex, float seconds, bool isBlocking)
        {
            if (!rested) CaptureRest();
            if (weapon != null) from = Quaternion.Inverse(weaponRest) * weapon.localRotation;
            var before = phase;
            phase = newPhase;
            attack = attackIndex;
            phaseStart = Time.time;
            phaseSeconds = seconds;
            blocking = isBlocking;
            if (animations.enabled) Animate(before);
            EnsureIK();
            bool swinging = newPhase == MeleePhase.Windup || newPhase == MeleePhase.Active || newPhase == MeleePhase.Recovery;
            SetRootMotion(swinging && animations.enabled && State?.Current?.RootMotion == true);
            ShowTrail(newPhase == MeleePhase.Active);
            if (newPhase == MeleePhase.Active && before != MeleePhase.Active) Sound(feedback.swing, transform.position + Vector3.up);
        }

        // ---- animation

        void Animate(MeleePhase before)
        {
            var a = FindAnimator();
            if (a == null || a.runtimeAnimatorController == null) return;
            SetBool(a, animations.blockingBool, blocking);
            if (phase == before && phase != MeleePhase.Windup) return;
            switch (phase)
            {
                case MeleePhase.Windup:
                {
                    var f = State;
                    if (f != null && f.Counter && Play(a, animations.counterState)) break;
                    Play(a, AttackState(f?.Current));
                    break;
                }
                case MeleePhase.Charge:
                {
                    var f = State;
                    if (!Play(a, AttackState(f?.ChargingAttack) + " Charge")) Play(a, animations.chargeState);
                    break;
                }
                case MeleePhase.Execute:
                    Play(a, animations.executeState);
                    break;
                case MeleePhase.Stagger:
                    // The reaction the hit that staggered it chose (by side, or heavy), else the plain one.
                    if (hurtFrame != Time.frameCount || !Play(a, hurtState)) Play(a, animations.hitState);
                    break;
                case MeleePhase.Draw:
                    drawAnimated = Play(a, animations.drawState);
                    break;
                case MeleePhase.Sheathe:
                    drawAnimated = Play(a, animations.sheatheState);
                    break;
                case MeleePhase.Idle:
                    // An attack, a hit or a draw that ends goes back to the layer's empty state.
                    if (attackLayer >= 0 && !string.IsNullOrEmpty(animations.endState) &&
                        a.HasState(attackLayer, Animator.StringToHash(animations.endState)))
                        a.CrossFadeInFixedTime(animations.endState, animations.fade, attackLayer);
                    drawAnimated = false;
                    break;
            }
        }

        /// <summary>Called by the module when this fighter blocks, parries or evades a hit.</summary>
        public void ShowDefense(MeleeEventKind what)
        {
            if (!animations.enabled) return;
            var a = FindAnimator();
            if (a == null || a.runtimeAnimatorController == null) return;
            if (what == MeleeEventKind.Parried) Play(a, animations.parryState);
            else if (what == MeleeEventKind.Blocked) Play(a, animations.blockHitState);
            else if (what == MeleeEventKind.GuardBroken) Play(a, animations.guardBreakState);
        }

        /// <summary>The Animator state an attack plays: its own State, else the prefix and its name.</summary>
        string AttackState(MeleeAttack? attack) =>
            attack == null ? animations.attackPrefix : !string.IsNullOrEmpty(attack.State) ? attack.State : animations.attackPrefix + attack.Name;

        /// <summary>Called by the module when a hit lands on this fighter: the reaction its stagger (if any) plays.</summary>
        public void ShowHurt(string side, bool heavy)
        {
            hurtFrame = Time.frameCount;
            hurtState = heavy && !string.IsNullOrEmpty(animations.hitHeavy) && HasState(animations.hitHeavy) ? animations.hitHeavy : side switch
            {
                "back" => animations.hitBack,
                "left" => animations.hitLeft,
                "right" => animations.hitRight,
                _ => animations.hitFront,
            };
        }

        bool HasState(string state)
        {
            var a = FindAnimator();
            if (a == null || a.runtimeAnimatorController == null || string.IsNullOrEmpty(state)) return false;
            int hash = Animator.StringToHash(state);
            for (int layer = 0; layer < a.layerCount; layer++) if (a.HasState(layer, hash)) return true;
            return false;
        }

        /// <summary>An Animator of something being executed or grabbed plays the Executed state.</summary>
        internal static void ShowExecuted(GameObject target)
        {
            var melee = target.GetComponent<StrandMelee>();
            if (melee != null)
            {
                if (!melee.animations.enabled) return;
                var own = melee.FindAnimator();
                if (own != null && own.runtimeAnimatorController != null) melee.Play(own, melee.animations.executedState);
                return;
            }
            var a = target.GetComponentInChildren<Animator>();
            if (a == null || a.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash("Executed");
            for (int layer = 0; layer < a.layerCount; layer++)
                if (a.HasState(layer, hash)) { a.CrossFadeInFixedTime(hash, 0.1f, layer, 0f); return; }
        }

        // ---- feedback

        /// <summary>Called by the module where this fighter's attack hit for damage.</summary>
        public void ShowStrike(Vector3 point, Vector3 direction)
        {
            Sound(feedback.hit, point);
            Effect(feedback.hitEffect, point, direction);
        }

        /// <summary>Called by the module where this fighter's guard stopped (or parried) an attack.</summary>
        public void ShowGuard(MeleeEventKind what, Vector3 point, Vector3 direction)
        {
            if (what == MeleeEventKind.Parried)
            {
                Sound(feedback.parried != null ? feedback.parried : feedback.blocked, point);
                Effect(feedback.parriedEffect != null ? feedback.parriedEffect : feedback.blockedEffect, point, direction);
            }
            else if (what == MeleeEventKind.Blocked || what == MeleeEventKind.GuardBroken)
            {
                Sound(feedback.blocked, point);
                Effect(feedback.blockedEffect, point, direction);
            }
        }

        void Sound(AudioClip? clip, Vector3 at)
        {
            if (clip == null || feedback.volume <= 0f) return;
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
            }
            voice.pitch = Random.Range(0.94f, 1.06f);
            voice.PlayOneShot(clip, feedback.volume);
        }

        void Effect(GameObject? prefab, Vector3 at, Vector3 direction)
        {
            if (prefab == null) return;
            var rotation = direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            Destroy(Instantiate(prefab, at, rotation), feedback.effectSeconds);
        }

        // ---- the blade: sweeps and trails

        /// <summary>The weapon in use's blade, in world space, and its radius. False without a weapon model.</summary>
        internal bool TryGetBlade(out Vector3 from, out Vector3 to, out float radius)
        {
            from = to = Vector3.zero;
            radius = 0f;
            int index = State?.Weapon ?? -1;
            if (index < 0 || index >= weapons.weapons.Count) return false;
            var w = weapons.weapons[index];
            if (w?.model == null || !w.model.gameObject.activeInHierarchy) return false;
            var (a, b) = BladeOf(w);
            from = w.model.TransformPoint(a);
            to = w.model.TransformPoint(b);
            radius = w.bladeRadius;
            return true;
        }

        readonly Dictionary<Transform, (Vector3, Vector3)> blades = new Dictionary<Transform, (Vector3, Vector3)>();

        /// <summary>A weapon's blade in its model's space: the one set, else the model's longest side, end to end.</summary>
        (Vector3 Base, Vector3 Tip) BladeOf(StrandMeleeWeapon w)
        {
            if (w.bladeBase != w.bladeTip) return (w.bladeBase, w.bladeTip);
            var model = w.model!;
            if (blades.TryGetValue(model, out var known)) return known;
            var bounds = new Bounds();
            bool any = false;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                var mb = f.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var p = model.InverseTransformPoint(f.transform.TransformPoint(corner));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            var size = bounds.size;
            var axis = size.x >= size.y && size.x >= size.z ? new Vector3(size.x / 2f, 0, 0) : size.y >= size.z ? new Vector3(0, size.y / 2f, 0) : new Vector3(0, 0, size.z / 2f);
            // The tip is the end farther from the grip (the model's pivot).
            var a = bounds.center - axis;
            var b = bounds.center + axis;
            var blade = a.sqrMagnitude > b.sqrMagnitude ? (b, a) : (a, b);
            blades[model] = blade;
            return blade;
        }

        TrailRenderer? MakeTrail(StrandMeleeWeapon? w)
        {
            if (w?.model == null || !w.trail) return null;
            var (_, tip) = BladeOf(w);
            var holder = new GameObject("Blade Trail");
            holder.transform.SetParent(w.model, false);
            holder.transform.localPosition = tip;
            var t = holder.AddComponent<TrailRenderer>();
            t.time = w.trailSeconds;
            t.minVertexDistance = 0.02f;
            t.widthMultiplier = 1f;
            var (bladeBase, _) = BladeOf(w);
            float length = Vector3.Distance(w.model.TransformPoint(bladeBase), w.model.TransformPoint(tip));
            t.widthCurve = new AnimationCurve(new Keyframe(0f, Mathf.Max(0.05f, length * 0.6f)), new Keyframe(1f, 0f));
            t.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(w.trailColor, 0f), new GradientColorKey(w.trailColor, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(w.trailColor.a, 0f), new GradientAlphaKey(0f, 1f) },
            };
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var m = new Material(shader) { color = Color.white };
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                t.sharedMaterial = m;
            }
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.emitting = false;
            return t;
        }

        void ShowTrail(bool on)
        {
            int index = State?.Weapon ?? -1;
            for (int i = 0; i < trails.Length; i++)
                if (trails[i] != null) trails[i]!.emitting = on && i == index;
        }

        /// <summary>Cross-fades to a state on the first layer that has it. False when no layer has it.</summary>
        bool Play(Animator a, string state)
        {
            if (string.IsNullOrEmpty(state)) return false;
            int hash = Animator.StringToHash(state);
            for (int layer = 0; layer < a.layerCount; layer++)
            {
                if (!a.HasState(layer, hash)) continue;
                a.CrossFadeInFixedTime(hash, animations.fade, layer, 0f);
                attackLayer = layer;
                return true;
            }
            return false;
        }

        static void SetBool(Animator a, string name, bool value)
        {
            if (string.IsNullOrEmpty(name)) return;
            foreach (var p in a.parameters)
                if (p.type == AnimatorControllerParameterType.Bool && p.name == name) { a.SetBool(p.nameHash, value); return; }
        }

        // ---- weapons

        /// <summary>Called by the module when a weapon moves between the hand and its holster.</summary>
        public void ShowWeapon(int index, bool inHand) => Attach(index, inHand);

        void Attach(int index, bool inHand)
        {
            if (index < 0 || index >= weapons.weapons.Count) return;
            var w = weapons.weapons[index];
            if (w?.model == null) return;
            var socket = inHand ? HandOf(w) : w.holster;
            if (socket == null)
            {
                // No holster: the weapon hides while away.
                w.model.gameObject.SetActive(inHand);
                return;
            }
            w.model.gameObject.SetActive(true);
            w.model.SetParent(socket, false);
            bool grip = inHand && w.handSocket == null;
            w.model.localPosition = grip ? w.gripPosition : Vector3.zero;
            w.model.localRotation = grip ? Quaternion.Euler(w.gripRotation) : Quaternion.identity;
            if (index < weaponScales.Length)
            {
                var parent = socket.lossyScale;
                var size = weaponScales[index];
                w.model.localScale = new Vector3(Ratio(size.x, parent.x), Ratio(size.y, parent.y), Ratio(size.z, parent.z));
            }
        }

        Transform? HandOf(StrandMeleeWeapon w)
        {
            if (w.handSocket != null) return w.handSocket;
            var a = FindAnimator();
            return a != null && a.isHuman ? a.GetBoneTransform(w.hand) : null;
        }

        void EnsureIK()
        {
            if (ikRelay != null || !weapons.handIK || weapons.weapons.Count == 0) return;
            var a = FindAnimator();
            if (a == null) return;
            if (!a.TryGetComponent(out ikRelay)) ikRelay = a.gameObject.AddComponent<StrandMeleeIK>();
            ikRelay!.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
            ikRelay.Owner = this;
        }

        /// <summary>While drawing or putting away without an animation, the hand reaches for the holster.</summary>
        internal void ApplyIK(Animator a)
        {
            if (!weapons.handIK || drawAnimated || !a.isHuman || (phase != MeleePhase.Draw && phase != MeleePhase.Sheathe)) return;
            if (attack < 0 || attack >= weapons.weapons.Count) return;
            var w = weapons.weapons[attack];
            if (w?.holster == null) return;
            float t = phaseSeconds > 0 ? Mathf.Clamp01((Time.time - phaseStart) / phaseSeconds) : 1f;
            float at = Mathf.Clamp(phase == MeleePhase.Draw ? Mathf.Max(w.grabAt, 0.05f) : w.releaseAt, 0.05f, 0.95f);
            float weight = t < at ? Smooth(t / at) : Smooth(1f - (t - at) / (1f - at));
            var goal = w.hand == HumanBodyBones.LeftHand ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
            a.SetIKPositionWeight(goal, weight * weapons.ikWeight);
            a.SetIKPosition(goal, w.holster.position);
        }

        // ---- root motion

        StrandMeleeRootMotion? rootRelay;
        bool rootWas;

        /// <summary>While an attack with Root Motion plays, the Animator's motion moves the fighter.</summary>
        void SetRootMotion(bool on)
        {
            var a = FindAnimator();
            if (a == null || on == (rootRelay != null)) return;
            if (on)
            {
                rootWas = a.applyRootMotion;
                a.applyRootMotion = true;
                rootRelay = a.gameObject.AddComponent<StrandMeleeRootMotion>();
                rootRelay.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
                rootRelay.Owner = this;
            }
            else
            {
                Destroy(rootRelay);
                rootRelay = null;
                a.applyRootMotion = rootWas;
            }
        }

        internal void ApplyRootMotion(Animator a)
        {
            var d = a.deltaPosition;
            d.y = 0f; // gravity and the ground stay the character's
            if (Time.deltaTime <= 0f || d.sqrMagnitude < 1e-8f) return;
            // A Strand Character moves (and collides) as in a dash, frame by frame; anything else moves its transform.
            if (StrandRunner.Host is Strand.Runtime.Host host && CharacterService.Of(host).TryGetCharacter(gameObject, out var c))
                c.Dash(new Strand.Modules.Character.Vec3(d.x, 0, d.z), d.magnitude, Time.deltaTime);
            else
                transform.position += d;
        }

        // ---- slow motion

        /// <summary>Called by the module when the fighter's time slows (a perfect dodge against it) or goes back to 1.</summary>
        public void ShowSlow(float scale)
        {
            // A Strand Character slows its own Animator through its time scale.
            if (TryGetComponent<StrandCharacter>(out _)) return;
            var a = FindAnimator();
            if (a == null) return;
            bool slow = !Mathf.Approximately(scale, 1f);
            if (slow && !slowed) animatorSpeed = a.speed;
            slowed = slow;
            a.speed = slow ? animatorSpeed * scale : animatorSpeed;
        }

        // ---- simple visuals

        void LateUpdate()
        {
            if (targetMarker != null) ShowMarker(targetMarker);
            if (weapon == null && shield == null) return;
            float t = phaseSeconds > 0 ? Mathf.Clamp01((Time.time - phaseStart) / phaseSeconds) : 1f;
            if (weapon != null)
            {
                Quaternion pose;
                switch (phase)
                {
                    case MeleePhase.Windup: pose = Quaternion.Slerp(from, SwingStart(), Smooth(t)); break;
                    case MeleePhase.Active: pose = Quaternion.Slerp(SwingStart(), SwingEnd(), 1f - (1f - t) * (1f - t)); break;
                    case MeleePhase.Recovery: pose = Quaternion.Slerp(from, Quaternion.identity, Smooth(t)); break;
                    case MeleePhase.Stagger: pose = Quaternion.Slerp(Quaternion.Euler(-35f, 0f, 25f), Quaternion.identity, Smooth(t)); break;
                    default:
                        var target = blocking && shield == null ? Quaternion.Euler(0f, 0f, 80f) : Quaternion.identity;
                        pose = Quaternion.Slerp(Quaternion.Inverse(weaponRest) * weapon.localRotation, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
                        break;
                }
                weapon.localRotation = weaponRest * pose;
            }
            if (shield != null)
            {
                var goal = blocking ? shieldRest + shieldRaise : shieldRest;
                shield.localPosition = Vector3.Lerp(shield.localPosition, goal, 1f - Mathf.Exp(-20f * Time.deltaTime));
            }
        }

        /// <summary>Over the top of the target, or hidden.</summary>
        void ShowMarker(Transform marker)
        {
            var target = State?.Target as GameObject;
            bool show = target != null && target.activeInHierarchy;
            if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
            if (!show) return;
            float top = target!.transform.position.y + 2f;
            if (target.TryGetComponent<CharacterController>(out var cc)) top = target.transform.TransformPoint(cc.center).y + cc.height * 0.5f * target.transform.lossyScale.y;
            else if (target.GetComponentInChildren<Collider>() is Collider c) top = c.bounds.max.y;
            marker.position = new Vector3(target.transform.position.x, top + 0.45f, target.transform.position.z);
        }

        // Attacks swing right to left, then left to right; the third and later ones come down from above.
        Quaternion SwingStart() => attack >= 2 ? Quaternion.Euler(-80f, 0f, 0f) : Quaternion.Euler(0f, attack == 1 ? -swingAngle : swingAngle, 0f);
        Quaternion SwingEnd() => attack >= 2 ? Quaternion.Euler(50f, 0f, 0f) : Quaternion.Euler(0f, attack == 1 ? swingAngle : -swingAngle, 0f);

        static float Smooth(float t) => t * t * (3f - 2f * t);

        static float Ratio(float a, float b) => Mathf.Abs(b) > 1e-6f ? a / b : a;

        void OnValidate()
        {
            if (settings.Attacks.Count == 0) Debug.LogWarning($"{name}: a Strand Melee needs at least one attack.", this);
        }

        void OnDrawGizmosSelected()
        {
            if (settings.Attacks.Count == 0) return;
            var a = settings.Attacks[0];
            Gizmos.color = new Color(0.75f, 0.52f, 0.99f, 0.8f);
            var center = transform.position + Vector3.up * 1f;
            float half = Mathf.Min(180f, (float)a.Arc / 2f);
            const int steps = 16;
            var previous = center;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(-half, half, i / (float)steps);
                var point = center + Quaternion.AngleAxis(angle, Vector3.up) * transform.forward * (float)a.Reach;
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
            Gizmos.DrawLine(previous, center);
        }
    }
}

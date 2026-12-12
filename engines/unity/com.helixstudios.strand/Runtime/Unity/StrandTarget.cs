#nullable enable
using System;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// An object picked in the Inspector: the player, this object, another object, or nothing. "Player" is
    /// found while playing, so it works with characters that spawn later.
    /// </summary>
    [Serializable]
    public sealed class StrandTarget
    {
        public enum Mode { None, Player, Self, Object }

        [SerializeField] Mode mode;
        [SerializeField] Transform? target;

        public StrandTarget() { }
        public StrandTarget(Mode mode) => this.mode = mode;

        public Mode Kind { get => mode; set => mode = value; }

        /// <summary>The picked object. Setting it makes the target that object (or None for null).</summary>
        public Transform? Target
        {
            get => target;
            set
            {
                target = value;
                mode = value != null ? Mode.Object : Mode.None;
            }
        }

        public bool IsNone => mode == Mode.None || (mode == Mode.Object && target == null);

        public GameObject? Resolve(GameObject? self) => mode switch
        {
            Mode.Player => StrandPlayer.Find(),
            Mode.Self => self,
            Mode.Object => target != null ? target.gameObject : null,
            _ => null,
        };

        public override string ToString() => mode switch
        {
            Mode.Player => "Player",
            Mode.Self => "Self",
            Mode.Object => target != null ? target.name : "(none)",
            _ => "None",
        };
    }

    /// <summary>
    /// Finds the player for every module. The Character module answers with the character the player controls;
    /// without it, the GameObject tagged Player.
    /// </summary>
    public static class StrandPlayer
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Func<GameObject?>? resolver;

        /// <summary>Set by a module that knows who the player is (the Character module).</summary>
        public static Func<GameObject?>? Resolver { get => resolver; set => resolver = value; }

        public static GameObject? Find()
        {
            var found = resolver?.Invoke();
            if (found != null) return found;
            var tagged = GameObject.FindWithTag("Player");
            return tagged != null ? tagged : null;
        }
    }
}

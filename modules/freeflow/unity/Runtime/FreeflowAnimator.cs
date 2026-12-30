#nullable enable
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>Plays freeflow states on whichever Animator layer has them, with a speed parameter and a way back.</summary>
    sealed class FreeflowAnimator
    {
        int lastLayer = -1;
        int speedHash;
        string speedName = "";
        bool hasSpeed;
        Animator? checkedFor;

        /// <summary>Cross-fades to <paramref name="state"/> from second <paramref name="from"/> of its clip. Empty state: back to <paramref name="endState"/> on the layer last used.</summary>
        public bool Play(Animator? a, string state, float from, float speed, float fade, string speedParameter, string endState)
        {
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return false;
            if (string.IsNullOrEmpty(state))
            {
                if (lastLayer > 0 && !string.IsNullOrEmpty(endState) && a.HasState(lastLayer, Animator.StringToHash(endState)))
                {
                    a.CrossFadeInFixedTime(endState, fade, lastLayer);
                    lastLayer = -1;
                    return true;
                }
                return false;
            }
            int hash = Animator.StringToHash(state);
            for (int layer = 0; layer < a.layerCount; layer++)
            {
                if (!a.HasState(layer, hash)) continue;
                SetSpeed(a, speedParameter, speed);
                // Unity counts the offset in seconds of the state, which its speed shortens: a second of the clip has to be divided by it.
                a.CrossFadeInFixedTime(hash, Mathf.Max(0f, fade), layer, Mathf.Max(0f, from) / (hasSpeed ? Mathf.Max(0.01f, speed) : 1f));
                lastLayer = layer;
                return true;
            }
            return false;
        }

        void SetSpeed(Animator a, string parameter, float speed)
        {
            if (string.IsNullOrEmpty(parameter)) return;
            if (checkedFor != a || speedName != parameter)
            {
                checkedFor = a;
                speedName = parameter;
                speedHash = Animator.StringToHash(parameter);
                hasSpeed = false;
                foreach (var p in a.parameters)
                    if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float) { hasSpeed = true; break; }
            }
            if (hasSpeed) a.SetFloat(speedHash, speed);
        }

        public static bool HasFloat(Animator a, string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            int hash = Animator.StringToHash(name);
            foreach (var p in a.parameters)
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Float) return true;
            return false;
        }
    }
}

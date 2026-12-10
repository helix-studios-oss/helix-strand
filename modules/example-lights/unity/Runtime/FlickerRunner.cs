#nullable enable
using UnityEngine;

namespace Example.Strand.Lights
{
    /// <summary>Plays a flicker on its own, for the "without waiting" mode.</summary>
    [AddComponentMenu("")]
    sealed class FlickerRunner : MonoBehaviour
    {
        Light? target;
        float end, next, rate;

        public void Begin(Light light, float seconds, float changesPerSecond)
        {
            target = light;
            end = Time.time + seconds;
            rate = changesPerSecond;
            next = 0;
            enabled = true;
        }

        void Update()
        {
            if (target == null) { enabled = false; return; }
            if (Time.time >= end) { target.enabled = true; enabled = false; return; }
            if (Time.time < next) return;
            target.enabled = Random.value > 0.4f;
            next = Time.time + 1f / rate;
        }
    }
}

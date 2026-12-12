#nullable disable
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>An arm of two bones reaching a point, with the elbow kept towards a side.</summary>
    internal static class OverlayIk
    {
        public static void Reach(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole, Quaternion handRotation, float weight)
        {
            weight = Mathf.Clamp01(weight);
            if (weight <= 0f) return;
            Quaternion upperBefore = upper.localRotation, lowerBefore = lower.localRotation;

            Vector3 root = upper.position;
            float first = Vector3.Distance(root, lower.position), second = Vector3.Distance(lower.position, hand.position);
            if (first < 1e-5f || second < 1e-5f) return;
            Vector3 to = target - root;
            float distance = Mathf.Clamp(to.magnitude, Mathf.Abs(first - second) + 0.001f, (first + second) * 0.999f);
            Vector3 along = to.sqrMagnitude > 1e-10f ? to.normalized : upper.up;

            // The elbow: on the circle around the line to the target, at the side the pole asks for.
            Vector3 side = pole - along * Vector3.Dot(pole, along);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(along, Vector3.up);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(along, Vector3.right);
            side.Normalize();
            float cos = Mathf.Clamp((first * first + distance * distance - second * second) / (2f * first * distance), -1f, 1f);
            float sin = Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
            Vector3 elbow = root + along * (cos * first) + side * (sin * first);
            Vector3 reach = root + along * distance;

            upper.rotation = Quaternion.FromToRotation(lower.position - root, elbow - root) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, reach - lower.position) * lower.rotation;

            if (weight < 1f)
            {
                upper.localRotation = Quaternion.Slerp(upperBefore, upper.localRotation, weight);
                lower.localRotation = Quaternion.Slerp(lowerBefore, lower.localRotation, weight);
            }

            hand.rotation = Quaternion.Slerp(hand.rotation, handRotation, weight);
        }
    }
}

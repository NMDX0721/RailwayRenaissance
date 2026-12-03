using UnityEngine;

namespace RailwayRenaissance.UI.Interact
{
    // The movement language of the interaction UI: things arrive on a spring (a small overshoot, then rest) and leave on a quick ease.
    public struct Spring
    {
        public float value, velocity;

        // frequency in hertz; damping 1 = no overshoot, .5 = lively. Stable for long frames because it integrates in small steps.
        public float Step(float target, float dt, float frequency = 4.5f, float damping = .62f)
        {
            if (dt <= 0f || InteractEase.Instant) { value = target; velocity = 0f; return value; }
            float w = frequency * Mathf.PI * 2f;
            for (float left = Mathf.Min(dt, .1f); left > 1e-5f; left -= 1f / 240f)
            {
                float h = Mathf.Min(left, 1f / 240f);
                velocity += (w * w * (target - value) - 2f * damping * w * velocity) * h; value += velocity * h;
            }
            if (Mathf.Abs(target - value) < .0005f && Mathf.Abs(velocity) < .005f) { value = target; velocity = 0f; }
            return value;
        }

        public void Snap(float at) { value = at; velocity = 0f; }
    }

    public static class InteractEase
    {
        // review captures: everything is already where it is going
        public static bool Instant;
        public static float Out(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
        public static float Back(float t) { t = Mathf.Clamp01(t) - 1f; const float s = 1.7f; return 1f + (s + 1f) * t * t * t + s * t * t; }
        // the i-th of a cascade: 0..1 progress of an item that starts `gap` seconds after the one before it
        public static float Stagger(float age, int i, float gap = .035f, float length = .3f) => Instant ? 1f : Mathf.Clamp01((age - i * gap) / length);
    }
}

using UnityEngine;

namespace RailwayRenaissance.World
{
    public static class CorridorBodyClearance
    {
        public const float StandingRadius = .38f;
        public const float SqueezingRadius = .29f;
        const float BodyHeight = 1.68f;
        const float StepAllowance = .13f;
        const float Skin = .012f;
        const float SqueezePace = .36f;
        const float EntryProbe = .32f;

        public static Vector3 Move(Vector3 feet, Vector3 delta, bool canSqueeze, bool wasSqueezing, out bool squeezing)
        {
            squeezing = wasSqueezing && !Fits(feet, StandingRadius);
            float length = delta.magnitude;
            if (length < .0001f) return Vector3.zero;
            Vector3 direction = delta / length;
            float normal = Travel(feet, direction, length, StandingRadius, out Vector3 normalHit);
            if (normal >= length)
            {
                squeezing = false;
                return delta;
            }

            if (canSqueeze || squeezing)
            {
                float slowDistance = length * SqueezePace;
                float probe = squeezing ? slowDistance : Mathf.Max(slowDistance, EntryProbe);
                float narrow = Travel(feet, direction, probe, SqueezingRadius, out _);
                if (narrow >= probe && (squeezing || slowDistance > normal + .002f))
                {
                    squeezing = true;
                    return direction * slowDistance;
                }
            }

            Vector3 traveled = direction * normal;
            Vector3 slide = Vector3.ProjectOnPlane(direction * (length - normal), normalHit);
            slide.y = 0;
            float slideLength = slide.magnitude;
            if (slideLength < .0001f) return traveled;
            Vector3 slideDirection = slide / slideLength;
            return traveled + slideDirection * Travel(feet + traveled, slideDirection, slideLength,
                squeezing ? SqueezingRadius : StandingRadius, out _);
        }

        static void Endpoints(Vector3 feet, float radius, out Vector3 lower, out Vector3 upper)
        {
            lower = feet + Vector3.up * (StepAllowance + radius);
            upper = feet + Vector3.up * (BodyHeight - radius);
        }

        public static bool CanStand(Vector3 feet, float scale = 1f)
        {
            Endpoints(feet, StandingRadius, out Vector3 lower, out Vector3 upper);
            return !Physics.CheckCapsule(Vector3.LerpUnclamped(feet, lower, scale),
                Vector3.LerpUnclamped(feet, upper, scale), StandingRadius * scale, ~0, QueryTriggerInteraction.Ignore);
        }

        public static Vector3 MoveSmall(Vector3 feet, Vector3 delta, float scale)
        {
            if (delta.sqrMagnitude < .00000001f) return Vector3.zero;
            Endpoints(feet, StandingRadius, out Vector3 lower, out Vector3 upper);
            float length = delta.magnitude, skin = Skin * scale;
            Vector3 direction = delta / length;
            if (!Physics.CapsuleCast(Vector3.LerpUnclamped(feet, lower, scale),
                Vector3.LerpUnclamped(feet, upper, scale), StandingRadius * scale,
                direction, out var hit, length + skin, ~0, QueryTriggerInteraction.Ignore)) return delta;
            return direction * Mathf.Clamp(hit.distance - skin, 0f, length);
        }

        static bool Fits(Vector3 feet, float radius)
        {
            Endpoints(feet, radius, out Vector3 lower, out Vector3 upper);
            return !Physics.CheckCapsule(lower, upper, radius, ~0, QueryTriggerInteraction.Ignore);
        }

        static float Travel(Vector3 feet, Vector3 direction, float length, float radius, out Vector3 normal)
        {
            Endpoints(feet, radius, out Vector3 lower, out Vector3 upper);
            if (Physics.CapsuleCast(lower, upper, radius, direction, out var hit, length + Skin, ~0,
                QueryTriggerInteraction.Ignore))
            {
                normal = hit.normal;
                return Mathf.Clamp(hit.distance - Skin, 0f, length);
            }
            normal = -direction;
            return Fits(feet + direction * length, radius) ? length : 0f;
        }
    }
}

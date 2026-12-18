using UnityEngine;

namespace RailwayRenaissance.World
{
    public enum SharedHandPose { Relaxed, PowerGrip, Pinch, ButtonPress, ToggleGrip, Fist, Point, MiddleFinger, OpenPalm, Victory, ThumbsUp }
    public enum HandDigit { Thumb, Index, Middle, Ring, Pinky }

    [CreateAssetMenu(menuName = "Railway Renaissance/World Character Motions")]
    public sealed class WorldCharacterMotionLibrary : ScriptableObject
    {
        public const string ResourcePath = "World/SharedCharacterMotions";

        [Min(.4f)] public float probeReach = .85f;
        [Min(.15f)] public float minimumObstacle = .33f;
        [Min(.3f)] public float vaultHeight = .79f;
        [Min(.6f)] public float climbHeight = 1.20f;
        [Min(.35f)] public float vaultSeconds = .88f;
        [Min(.5f)] public float climbSeconds = 1.32f;

        [Header("Rig offsets in metres")]
        [Min(.10f)] public float palmSpacing = .24f;
        [Min(.05f)] public float kneeLift = .28f;
        [Range(15f, 65f)] public float vaultLean = 43f;
        [Range(12f, 55f)] public float climbLean = 29f;
        public Vector3 raisedWrist = new(.39f, 1.285f, .266f);
        public Vector3 firstPersonRaisedWrist = new(.15f, 1.50f, .37f);
        public Vector3 firstPersonPalmWrist = new(.21f, 1.46f, .37f);
        [Min(.5f)] public float gestureSeconds = 2.6f;

        static WorldCharacterMotionLibrary shared;
        public static WorldCharacterMotionLibrary Shared
        {
            get
            {
                if (shared == null)
                    shared = Resources.Load<WorldCharacterMotionLibrary>(ResourcePath) ??
                        CreateInstance<WorldCharacterMotionLibrary>();
                return shared;
            }
        }

        public TraversalPose SampleTraversal(WorldTraversalKind kind, float progress)
        {
            bool vault = kind == WorldTraversalKind.Vault;
            float crouch = Pulse(progress, .02f, .18f, vault ? .46f : .55f, .92f);
            float plant = Pulse(progress, .025f, .19f, vault ? .30f : .35f, vault ? .49f : .57f);
            return new TraversalPose(
                new Vector3(0f, (vault ? -.27f : -.20f) * crouch, .11f * crouch),
                (vault ? vaultLean : climbLean) * crouch, (vault ? 15f : 11f) * crouch, -22f * crouch,
                plant * (vault ? .86f : 1f), plant,
                Pulse(progress, .24f, .52f, .71f, .94f), Pulse(progress, .37f, .65f, .76f, .97f));
        }

        static float Pulse(float t, float begin, float full, float release, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, full, t)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release, end, t)));

        public static Vector3 MiddleFingerPose(HandDigit digit) => digit switch
        {
            HandDigit.Thumb => new(14f, 38f, 22f),
            HandDigit.Index => new(65f, 81f, 53f),
            HandDigit.Middle => new(-2f, 3f, 2f),
            HandDigit.Ring => new(41f, 65f, 30f),
            _ => new(41f, 50f, 26f)
        };

        // Keyed from the protagonist's own bind pose. The fitted thumb's joint axes
        // differ from the generic per-finger flexion axes used for other rigs.
        static readonly Quaternion[] ThumbApproach =
        {
            new(.08289f, -.03516f, .10729f, .99014f),
            new(.00638f, .03247f, .08341f, .99597f),
            new(.00425f, .02433f, .05516f, .99817f)
        };

        static readonly Quaternion[] ThumbContact =
        {
            new(0.3201543f, 0.1628273f, 0.0336877f, 0.9326594f),
            new(-0.0990110f, 0.2633614f, 0.3318088f, 0.9004113f),
            new(0.6147332f, -0.1906103f, 0.2170410f, 0.7339373f)
        };

        static readonly Quaternion[] ThumbClearance =
        {
            new(-.1128661f, -.0193129f, -.0153622f, .9933038f),
            new(-.0174497f, .0174498f, -.0003047f, .9996955f),
            Quaternion.identity
        };

        public static Quaternion SampleProtagonistThumb(int joint, float progress, Quaternion relaxed, Vector3 liftAxis)
        {
            float approach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .52f, progress));
            // Close the phalanges while the metacarpal is still raised. Its last
            // movement lowers the bent thumb across the folded fingers.
            var (start, end) = joint == 0 ? (.73f, .99f) : joint == 1 ? (.57f, .87f) : (.61f, .88f);
            float contact = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));
            Quaternion raised = joint == 0 ? Quaternion.AngleAxis(18f, liftAxis) * ThumbApproach[joint] : ThumbApproach[joint];
            float clearance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.79f, .87f, progress)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.91f, .99f, progress)));
            Quaternion pose = Quaternion.Slerp(Quaternion.Slerp(relaxed, raised, approach), ThumbContact[joint], contact);
            return pose * Quaternion.Slerp(Quaternion.identity, ThumbClearance[joint], clearance);
        }

        public static float MiddleFingerPoseWeight(HandDigit digit, float progress)
        {
            var (start, end) = digit switch
            {
                HandDigit.Middle => (.17f, .53f),
                HandDigit.Index => (.23f, .74f),
                HandDigit.Ring => (.29f, .82f),
                HandDigit.Pinky => (.26f, .80f),
                _ => (.34f, .83f)
            };
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, progress));
        }

        // Angles in degrees along each digit's positive flexion axis, proximal to distal.
        public static Vector3 SampleHandCurl(SharedHandPose pose, HandDigit digit)
        {
            if (pose == SharedHandPose.OpenPalm) return Vector3.zero;
            if (pose == SharedHandPose.Victory)
                return digit == HandDigit.Index || digit == HandDigit.Middle ? Vector3.zero : SampleHandCurl(SharedHandPose.Fist,digit);
            if (pose == SharedHandPose.ThumbsUp)
                return digit == HandDigit.Thumb ? Vector3.zero : SampleHandCurl(SharedHandPose.Fist,digit);
            if (pose == SharedHandPose.MiddleFinger) return MiddleFingerPose(digit);
            if (pose == SharedHandPose.Fist)
                return digit == HandDigit.Thumb ? new(16f, 30f, 32f) : new(72f, 90f, 47f);
            if (pose == SharedHandPose.Point)
                return digit == HandDigit.Index ? new(1f, 2f, 2f) : SampleHandCurl(SharedHandPose.Fist, digit);
            if (pose == SharedHandPose.Relaxed)
                return digit == HandDigit.Thumb ? new(8f, 9f, 7f) : new(12f, 16f, 9f);
            if (digit == HandDigit.Thumb)
                return pose == SharedHandPose.Pinch ? new(15f, 17f, 12f) : new(10f, 15f, 9f);
            if (pose == SharedHandPose.ButtonPress && digit == HandDigit.Index)
                return new(5f, 8f, 4f);
            if (pose == SharedHandPose.Pinch && digit == HandDigit.Index)
                return new(25f, 29f, 13f);
            if (pose == SharedHandPose.ToggleGrip && digit == HandDigit.Index)
                return new(29f, 40f, 16f);
            float stagger = digit switch { HandDigit.Index => -5f, HandDigit.Ring => 6f, HandDigit.Pinky => 11f, _ => 0f };
            return pose switch
            {
                SharedHandPose.PowerGrip => new(36f + stagger, 57f + stagger, 21f + stagger * .5f),
                SharedHandPose.Pinch => new(17f + stagger, 24f + stagger, 10f),
                SharedHandPose.ButtonPress => new(29f + stagger, 44f + stagger, 16f),
                SharedHandPose.ToggleGrip => new(27f + stagger, 36f + stagger, 15f),
                _ => Vector3.zero
            };
        }

        public static float ThumbOpposition(SharedHandPose pose) => pose switch
        {
            SharedHandPose.PowerGrip => 23f,
            SharedHandPose.Pinch => 29f,
            SharedHandPose.ButtonPress => 11f,
            SharedHandPose.ToggleGrip => 21f,
            SharedHandPose.Fist or SharedHandPose.Point or SharedHandPose.MiddleFinger or SharedHandPose.Victory => 24f,
            _ => 0f
        };

        public static float HandSegmentGap(Vector3 firstStart, Vector3 firstEnd, Vector3 secondStart, Vector3 secondEnd)
        {
            Vector3 first = firstEnd - firstStart, second = secondEnd - secondStart;
            Vector3 fromSecond = firstStart - secondStart;
            float a = first.sqrMagnitude, e = second.sqrMagnitude;
            if (a < 1e-8f || e < 1e-8f) return Vector3.Distance(firstStart, secondStart);
            float b = Vector3.Dot(first, second), c = Vector3.Dot(first, fromSecond), f = Vector3.Dot(second, fromSecond);
            float denominator = a * e - b * b;
            float s = denominator > 1e-10f ? Mathf.Clamp01((b * f - c * e) / denominator) : 0f;
            float t = Mathf.Clamp01((b * s + f) / e);
            s = Mathf.Clamp01((b * t - c) / a);
            return Vector3.Distance(firstStart + first * s, secondStart + second * t);
        }
    }

    public readonly struct TraversalPose
    {
        public readonly Vector3 HipOffset;
        public readonly float HipPitch, SpinePitch, HeadPitch;
        public readonly float LeftHand, RightHand, LeadLeg, TrailLeg;

        public TraversalPose(Vector3 hipOffset, float hipPitch, float spinePitch, float headPitch,
            float leftHand, float rightHand, float leadLeg, float trailLeg)
        {
            HipOffset = hipOffset;
            HipPitch = hipPitch;
            SpinePitch = spinePitch;
            HeadPitch = headPitch;
            LeftHand = leftHand;
            RightHand = rightHand;
            LeadLeg = leadLeg;
            TrailLeg = trailLeg;
        }
    }

    public enum WorldTraversalKind { None, Vault, Climb }

    public readonly struct WorldTraversal
    {
        public readonly WorldTraversalKind Kind;
        public readonly Vector3 Start, Edge, End, Forward;
        public readonly float Duration;
        public readonly Collider Obstacle;
        public readonly float Scale;

        WorldTraversal(WorldTraversalKind kind, Vector3 start, Vector3 edge, Vector3 end, Vector3 forward,
            float duration, Collider obstacle, float scale)
        {
            Kind = kind;
            Start = start;
            Edge = edge;
            End = end;
            Forward = forward;
            Duration = duration;
            Obstacle = obstacle;
            Scale = scale;
        }

        public static bool TryPlan(Vector3 feet, Vector3 forward, WorldCharacterMotionLibrary library,
            out WorldTraversal plan, float scale = 1f)
        {
            plan = default;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f ||
                !Cast(feet + Vector3.up * (.28f * scale), forward, library.probeReach * scale, out var face) ||
                face.collider.attachedRigidbody != null || Vector3.Dot(face.normal, forward) > -.65f ||
                Mathf.Abs(face.normal.y) > .30f) return false;

            Vector3 near = face.point + forward * (.06f * scale);
            near.y = feet.y + (library.climbHeight + .09f) * scale;
            if (!Cast(near, Vector3.down, library.climbHeight * scale, out var ledge) ||
                ledge.collider != face.collider || ledge.normal.y < .8f) return false;

            Vector3 lateral = Vector3.Cross(Vector3.up, forward) * (library.palmSpacing * scale);
            if (!SupportsPalm(near - lateral, ledge, library.climbHeight * scale) ||
                !SupportsPalm(near + lateral, ledge, library.climbHeight * scale)) return false;

            float height = ledge.point.y - feet.y;
            if (height < library.minimumObstacle * scale || height > library.climbHeight * scale) return false;
            Vector3 edge = face.point;
            edge.y = ledge.point.y;
            float radius = CorridorBodyClearance.StandingRadius * scale;
            float durationScale = Mathf.Max(.65f, Mathf.Sqrt(scale));
            if (height <= library.vaultHeight * scale &&
                TryVault(feet, edge, forward, radius, face.collider, library.vaultSeconds * durationScale, scale, out plan))
                return true;

            Vector3 top = edge + forward * (radius + .11f * scale);
            if (!Cast(top + Vector3.up * (.14f * scale), Vector3.down, .23f * scale, out var platform) ||
                platform.collider != face.collider || platform.normal.y < .8f) return false;
            top.y = platform.point.y;
            var climb = new WorldTraversal(WorldTraversalKind.Climb, feet, edge, top, forward, library.climbSeconds * durationScale, face.collider, scale);
            if (!ClearPath(climb)) return false;
            plan = climb;
            return true;
        }

        static bool SupportsPalm(Vector3 origin, RaycastHit ledge, float reach) =>
            Cast(origin, Vector3.down, reach, out var hit) && hit.collider == ledge.collider &&
            hit.normal.y >= .8f && Mathf.Abs(hit.point.y - ledge.point.y) < .08f;

        static bool TryVault(Vector3 feet, Vector3 edge, Vector3 forward, float radius, Collider obstacle,
            float duration, float scale, out WorldTraversal plan)
        {
            plan = default;
            for (float beyond = radius + .24f * scale; beyond <= 1.26f * scale; beyond += .12f * scale)
            {
                Vector3 destination = edge + forward * beyond;
                if (!Cast(destination + Vector3.up * (.19f * scale), Vector3.down, 1.56f * scale, out var landing) ||
                    landing.collider == obstacle || landing.normal.y < .74f ||
                    landing.point.y < feet.y - .45f * scale || landing.point.y > feet.y + .23f * scale)
                    continue;
                var vault = new WorldTraversal(WorldTraversalKind.Vault, feet, edge, landing.point, forward, duration, obstacle, scale);
                if (!ClearPath(vault)) continue;
                plan = vault;
                return true;
            }
            return false;
        }

        static bool Cast(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit) =>
            Physics.Raycast(origin, direction, out hit, distance, ~0, QueryTriggerInteraction.Ignore);

        static bool ClearPath(WorldTraversal plan)
        {
            for (int i = 1; i <= 16; i++)
                if (!CorridorBodyClearance.CanStand(plan.FeetAt(i / 16f), plan.Scale)) return false;
            return true;
        }

        public Vector3 FeetAt(float t)
        {
            bool vault = Kind == WorldTraversalKind.Vault;
            float crest = vault ? .53f : .62f;
            float across = vault ? .80f : .86f;
            float standBack = (CorridorBodyClearance.StandingRadius + .075f) * Scale;
            float advance = Mathf.Max(0f, Vector3.Dot(Edge - Start, Forward) - standBack);
            Vector3 takeoff = Start + Forward * advance;
            Vector3 lift = takeoff + Vector3.up * (Edge.y - Start.y + (vault ? .18f : .13f) * Scale);
            Vector3 clear = new(End.x, lift.y, End.z);

            if (t <= .20f) return Vector3.Lerp(Start, takeoff, Mathf.SmoothStep(0f, 1f, t / .20f));
            if (t <= crest)
                return Vector3.Lerp(takeoff, lift, Mathf.SmoothStep(0f, 1f, (t - .20f) / (crest - .20f)));
            if (t <= across)
                return Vector3.Lerp(lift, clear, Mathf.SmoothStep(0f, 1f, (t - crest) / (across - crest)));
            return Vector3.Lerp(clear, End, Mathf.SmoothStep(0f, 1f, (t - across) / (1f - across)));
        }
    }
}

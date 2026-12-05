using System;
using System.Collections.Generic;
using RailwayRenaissance.Cab;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // One paw shape for a fitting being worked in first person. Values are for the RIGHT paw in eye space
    // (x right, y up, z ahead); the left paw mirrors x and the roll.
    [Serializable]
    public sealed class PawShape
    {
        public MouseGesture gesture;
        public Vector3 offset;                                  // from the grip point to the paw tip
        public Vector3 along = new Vector3(-.25f, .15f, 1f);    // which way the paw points
        public float roll = -15f;                               // degrees about the paw's length
        [Range(0f, 1f)] public float curl = .75f;
        [Range(-1f, 1f)] public float curlFrom = -1f;           // >= 0: curl runs from this to curl with the gesture's progress
        [Range(0f, 1f)] public float open = .1f, pinch;
        public float motion, rate;                              // how far / how fast the gesture's own movement goes (see MousePaws)

        public Vector3 Offset(int side) => new Vector3(offset.x * side, offset.y, offset.z);
        public Vector3 Along(int side) => new Vector3(along.x * side, along.y, along.z);
        public float Roll(int side) => roll * side;
    }

    // A first-person resting paw: where the tip sits and which way it points, for the RIGHT paw.
    [Serializable]
    public struct PawRest
    {
        public Vector3 tip, along;
        public float roll, curl, open, settle;

        public PawRest(Vector3 tip, Vector3 along, float roll, float curl, float open, float settle)
        {
            this.tip = tip; this.along = along; this.roll = roll; this.curl = curl; this.open = open; this.settle = settle;
        }

        public Vector3 Tip(int side) => new Vector3(tip.x * side, tip.y, tip.z);
        public Vector3 Along(int side) => new Vector3(along.x * side, along.y, along.z);
    }

    // How a mouse traversal pose reads at one moment. Weights run 0..1; angles in degrees, positive pitch leans nose down.
    public readonly struct MouseTraversalPose
    {
        public readonly float BodyPitch, HeadPitch;
        public readonly float ForeReach, ForeLand;              // paws reaching to the edge / out to the landing
        public readonly float HindPlant, HindTuck, HindPedal;   // feet kept on the take-off, drawn up, scrabbling at the face
        public readonly float Crouch;                           // squash before the spring (0..1)

        public MouseTraversalPose(float bodyPitch, float headPitch, float foreReach, float foreLand,
            float hindPlant, float hindTuck, float hindPedal, float crouch)
        {
            BodyPitch = bodyPitch; HeadPitch = headPitch; ForeReach = foreReach; ForeLand = foreLand;
            HindPlant = hindPlant; HindTuck = hindTuck; HindPedal = hindPedal; Crouch = crouch;
        }
    }

    // Tuanzi's own motions: the third-person mouse (idle life, gait, hops and scrambles, turns) and the first-person paws.
    // The human hand library does not apply; mice have paws. Resources/World/MouseMotions.asset overrides these defaults when it exists.
    [CreateAssetMenu(menuName = "Railway Renaissance/Mouse Motions")]
    public sealed class MouseMotionLibrary : ScriptableObject
    {
        public const string ResourcePath = "World/MouseMotions";

        [Header("Gait")]
        [Tooltip("Multiplies the stride measured from the walk/run clips; raise it if the feet still slide forward.")]
        [Min(.2f)] public float strideScale = 1f;
        [Min(.05f)] public float minPlayback = .35f, maxPlayback = 2.2f;
        [Min(.01f)] public float gaitBlendSeconds = .12f;
        [Range(0f, 30f)] public float runLean = 12f;

        [Header("Turning")]
        [Range(0f, 30f)] public float turnLean = 11f;           // roll into a turn at full run
        [Min(0f)] public float turnLeanPerDegree = .045f;       // degrees of roll per degree/second of yaw
        [Range(0f, 45f)] public float headLead = 22f;           // the head looks into the turn first
        [Min(0f)] public float headLeadPerDegree = .09f;

        [Header("Idle")]
        [Min(.01f)] public float settleSeconds = .22f;          // frozen stride → standing, and back
        [Min(0f)] public float stanceWidth = .022f;             // metres either side of the middle, at Tuanzi's 0.24 m height
        [Min(0f)] public float breathDepth = .008f, breathRate = 2.4f;
        public Vector2 sniffGap = new Vector2(1.6f, 4.2f);      // seconds between sniffing bursts
        [Min(0f)] public float sniffSeconds = .9f, sniffRate = 7f, sniffNod = 3.5f;   // rate in twitches per second
        public Vector2 lookGap = new Vector2(2.5f, 6f);
        [Range(0f, 70f)] public float lookYaw = 38f;
        [Range(0f, 30f)] public float lookPitch = 9f;
        [Range(0f, 1f)] public float groomChance = .22f;        // of each look being a face wash instead
        [Min(.3f)] public float groomSeconds = 1.7f;
        public Vector3 pawsAtChest = new Vector3(.016f, .118f, .034f);   // idle paws held up in front, right paw, 0.24 m figure
        public Vector3 pawsAtFace = new Vector3(.010f, .175f, .040f);

        [Header("Air and landing")]
        [Min(.01f)] public float airBlendSeconds = .10f;
        [Min(0f)] public float landingSquash = .065f, landingRecover = .45f;

        [Header("First-person paws")]
        public PawRest restPaw = new PawRest(new Vector3(.035f, -.043f, .081f), new Vector3(-.14f, .16f, 1f), -12f, .09f, .62f, .06f);
        public PawRest sleepPaw = new PawRest(new Vector3(.01f, -.037f, .078f), new Vector3(-.7f, .1f, 1f), -40f, .09f, .62f, .25f);
        public PawRest hopPaw = new PawRest(new Vector3(.043f, -.027f, .095f), new Vector3(.25f, .55f, 1f), 10f, .03f, 1f, .06f);
        [Min(0f)] public float pawStrideLift = .012f, pawStrideReach = .016f;
        [Min(0f)] public float pawWalkRate = 11f, pawRunRate = 20f;
        [Min(.01f)] public float pawWorkSettle = .035f;
        public List<PawShape> pawShapes = DefaultPaws();
        public PawShape pinchSwing = new PawShape
        {
            gesture = MouseGesture.Swing, offset = new Vector3(0f, 0f, 0f), along = new Vector3(-.58f, .20f, 1f),
            roll = -24f, curl = .55f, open = .1f, pinch = 1f, motion = .007f       // motion: pads ahead of the closed-paw reference
        };

        static MouseMotionLibrary shared;
        public static MouseMotionLibrary Shared
        {
            get
            {
                if (shared == null)
                    shared = Resources.Load<MouseMotionLibrary>(ResourcePath) ?? CreateInstance<MouseMotionLibrary>();
                return shared;
            }
        }

        public PawShape Paw(MouseGesture gesture) =>
            pawShapes.Find(s => s.gesture == gesture) ?? fallbackPaw;
        static readonly PawShape fallbackPaw = new PawShape();

        public static List<PawShape> DefaultPaws()
        {
            PawShape P(MouseGesture g, Vector3 offset, Vector3 along, float roll, float curl = .75f, float motion = 0f, float rate = 0f, float curlFrom = -1f) =>
                new PawShape { gesture = g, offset = offset, along = along, roll = roll, curl = curl, motion = motion, rate = rate, curlFrom = curlFrom, open = .1f };
            var straight = new Vector3(-.25f, .15f, 1f);
            return new List<PawShape>
            {
                // flat against it
                P(MouseGesture.Swing, Vector3.zero, new Vector3(-.38f, .25f, 1f), 27f, .55f),
                // motion: degrees the paw rolls over the whole turn
                P(MouseGesture.Turn, Vector3.zero, straight, -15f, motion: 48f),
                // motion: degrees the paw rocks as the crank goes round
                P(MouseGesture.Crank, Vector3.zero, straight, -15f, motion: 20f),
                P(MouseGesture.Lift, new Vector3(.004f, -.008f, 0f), new Vector3(-.3f, .75f, .65f), -55f),
                // hooked over the top
                P(MouseGesture.PullDown, new Vector3(0f, .007f, 0f), new Vector3(-.2f, -.55f, .8f), -10f),
                // motion: how far each tug draws back, rate: tugs per second (radians)
                P(MouseGesture.Pull, new Vector3(0f, 0f, -.004f), straight, -60f, motion: .006f, rate: 5f),
                // offset.x is the radius the paw circles at; motion: degrees turned over the whole twist
                P(MouseGesture.Twist, new Vector3(.013f, 0f, 0f), straight, -50f, motion: 150f),
                // motion: metres side to side, rate: radians per second
                P(MouseGesture.Shake, Vector3.zero, straight, -60f, motion: .011f, rate: 32f),
                P(MouseGesture.Hold, Vector3.zero, straight, -15f, .65f, curlFrom: .25f),
            };
        }

        // A mouse's hop (vault) and scramble (climb), sampled over the traversal's 0..1 progress.
        public MouseTraversalPose SampleTraversal(bool climb, float t)
        {
            if (!climb)
            {
                // crouch and gather, spring off the hind feet, stretch out with the forepaws to the landing, fold the hind legs under
                float crouch = Pulse(t, 0f, .14f, .20f, .30f);
                float stretch = Pulse(t, .22f, .38f, .62f, .80f);
                float land = Pulse(t, .48f, .70f, .84f, .97f);
                float tuck = Pulse(t, .30f, .44f, .70f, .90f);
                return new MouseTraversalPose(
                    bodyPitch: 24f * crouch - 8f * stretch + 18f * land,
                    headPitch: -10f * crouch - 12f * stretch + 6f * land,
                    foreReach: 0f, foreLand: land,
                    hindPlant: Pulse(t, 0f, .04f, .22f, .32f), hindTuck: tuck, hindPedal: 0f,
                    crouch: crouch);
            }
            // paws up to the ledge first, hind feet scrabble at the face, then haul over nose first and draw the feet up on top
            float reach = Pulse(t, .02f, .18f, .74f, .88f);
            float pedal = Pulse(t, .20f, .32f, .58f, .70f);
            float haul = Pulse(t, .56f, .72f, .86f, .98f);
            float gather = Pulse(t, 0f, .08f, .14f, .22f);
            return new MouseTraversalPose(
                bodyPitch: 14f * gather - 16f * reach * (1f - haul) + 30f * haul,
                headPitch: -18f * reach * (1f - haul) + 10f * haul,
                foreReach: reach, foreLand: 0f,
                hindPlant: Pulse(t, 0f, .04f, .16f, .26f), hindTuck: Pulse(t, .64f, .80f, .90f, 1f), hindPedal: pedal,
                crouch: gather);
        }

        static float Pulse(float t, float begin, float full, float release, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, full, t)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release, end, t)));
    }
}

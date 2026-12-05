using UnityEngine;

namespace RailwayRenaissance.Characters
{
    // The shared hand gestures for a figure seen from outside (a crew member, a passenger): put this on any human model and call
    // Play or Hold with a world point. The figure's own animation runs on; the arms leave it only while they have something to do.
    [DefaultExecutionOrder(260)]      // after HeldTablet (250) has said where the hands go this frame
    public sealed class CharacterHands : MonoBehaviour
    {
        HandActor actor; Animator animator; readonly Quaternion[][] animated = new Quaternion[2][];
        public bool Ready => Bound();

        bool Bound()
        {
            if (actor != null) return true;
            var rig = HandRig.Bind(gameObject); if (rig == null) return false;
            animator = GetComponentInChildren<Animator>(true);
            actor = new HandActor(rig) { space = transform.parent };
            return true;
        }

        // side: -1 left, +1 right, 0 whichever is on that side of the figure
        int Pick(int side, Vector3 world) => side != 0 ? side : transform.InverseTransformPoint(world).x < 0f ? -1 : 1;

        public void Play(HandGesture gesture, Vector3 world, int side = 0, Vector3 move = default)
        {
            if (Bound()) actor.Play(Pick(side, world), gesture, world, move);
        }

        public void Hold(HandGesture gesture, Vector3 world, int side = 0, float twist = 0f, float effort = 0f)
        {
            if (Bound()) actor.Hold(Pick(side, world), gesture, world, twist, effort);
        }

        public void HoldAligned(HandGesture gesture, Vector3 world, Vector3 fingers, Vector3 back, int side = 0, float effort = 0f)
        {
            if (Bound()) actor.HoldAligned(Pick(side, world), gesture, world, fingers, back, effort);
        }

        void LateUpdate()
        {
            if (!Bound()) return;
            float dt = Mathf.Max(1e-4f, Mathf.Min(Time.deltaTime, .05f));
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                if (!actor.Busy(side) && actor.Weight(side) <= 0f) continue;
                var arm = actor.Rig.Side(side);
                var bones = arm.upper.GetComponentsInChildren<Transform>();
                if (animated[i] == null || animated[i].Length != bones.Length) animated[i] = new Quaternion[bones.Length];
                for (int b = 0; b < bones.Length; b++) animated[i][b] = bones[b].localRotation;
                // the wrist waits where the animation has it
                var rest = transform.InverseTransformPoint(arm.wrist.position);
                actor.Tick(side, transform, rest, dt, false);
                float weight = actor.Weight(side);
                for (int b = 0; b < bones.Length; b++) bones[b].localRotation = Quaternion.Slerp(animated[i][b], bones[b].localRotation, weight);
                if (animator == null && weight <= 0f) actor.Rig.Restore(arm);
            }
        }
    }
}

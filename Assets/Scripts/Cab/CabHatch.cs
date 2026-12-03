using System;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // A hinged cover worked through one action prompt, step by step (e.g. turn the latch, pull the cover, push it shut).
    // Sits on the hinge pivot; each finished gesture moves to the next step and the prompt changes to the following movement.
    public sealed class CabHatch : MonoBehaviour, IHandDriven
    {
        [Serializable]
        public struct Step
        {
            public string word;
            public HoloDirection gesture;
            public bool open;           // pose of the cover once this step is done
            public bool unlatched;
            public string record;
        }

        public HoloAction action;
        public Transform latch;         // optional quarter-turn latch riding on the cover
        public Vector3 hinge = Vector3.up, latchAxis = Vector3.forward;
        public float openAngle = -105f, latchAngle = -90f, degreesPerSecond = 190f;
        public Step[] steps = new Step[0];
        // where the prompt sits (local to its parent): the handle while shut, a spot in the opening while open. It does not ride on the
        // cover, which can swing out of sight behind the fixtures next to it.
        public Vector3 shutAnchor, openAnchor;

        int next; bool open, unlatched, gripped; float grip, changedAt = -10f; Spring angle, turn;
        Quaternion rest, latchRest;
        public bool IsOpen => open;
        public int NextStep => next;

        void Awake() { rest = transform.localRotation; if (latch != null) latchRest = latch.localRotation; }
        void OnEnable() { if (action != null) { action.follower = this; action.Succeeded += Advance; Offer(); } }
        public void Hand(float amount, bool lastStep) { gripped = true; grip = amount; }
        public void Free(bool done) => gripped = false;
        void OnDisable() { if (action != null) action.Succeeded -= Advance; }

        void Advance()
        {
            if (steps.Length == 0) return;
            var done = steps[next]; open = done.open; unlatched = done.unlatched;
            next = (next + 1) % steps.Length; changedAt = Time.unscaledTime;
        }

        // the following movement is offered once the finished one has been seen
        void Offer()
        {
            if (action == null || steps.Length == 0) return;
            var s = steps[next]; action.word = s.word; action.direction = s.gesture; action.recordId = s.record;
            Place(open);
        }

        void Place(bool isOpen)
        {
            if (action != null && action.transform != transform) action.transform.localPosition = isOpen ? openAnchor : shutAnchor;
        }

        void Update()
        {
            if (changedAt >= 0f && Time.unscaledTime - changedAt > .75f) { changedAt = -10f; Offer(); }
            float wanted = open ? openAngle : 0f, latched = unlatched ? latchAngle : 0f, dt = Time.unscaledDeltaTime;
            bool following = gripped && steps.Length > 0 && changedAt < 0f;
            if (following)      // under the hand: part of the way to where this movement ends, the latch all of it
            {
                var s = steps[next];
                wanted = Mathf.Lerp(wanted, s.open ? openAngle : 0f, grip * .8f);
                latched = Mathf.Lerp(latched, s.unlatched ? latchAngle : 0f, grip);
            }
            if (!angle.Resting(wanted))
            {
                float low = Mathf.Min(0f, openAngle), high = Mathf.Max(0f, openAngle);
                float struck = angle.Step(wanted, following ? 900f : 55f, following ? 60f : 11f, dt, low, high, .28f);
                if (!following && struck > 25f) CabFeel.Hit(CabNoise.Thud, transform.position, struck / degreesPerSecond);
                transform.localRotation = rest * Quaternion.AngleAxis(angle.value, hinge); CabPhysicsQueries.MarkDirty();
            }
            if (latch != null && !turn.Resting(latched))
            {
                float struck = turn.Step(latched, following ? 900f : 260f, following ? 60f : 24f, dt, Mathf.Min(0f, latchAngle), Mathf.Max(0f, latchAngle), .25f);
                if (!following && struck > 40f) CabFeel.Sound(CabNoise.Click, latch.position, .7f);
                latch.localRotation = latchRest * Quaternion.AngleAxis(turn.value, latchAxis);
            }
        }

        // review captures: the finished pose without playing the movement
        public void Pose(bool isOpen)
        {
            transform.localRotation = rest * Quaternion.AngleAxis(isOpen ? openAngle : 0f, hinge);
            if (latch != null) latch.localRotation = latchRest * Quaternion.AngleAxis(isOpen ? latchAngle : 0f, latchAxis);
            Place(isOpen);
        }
    }
}

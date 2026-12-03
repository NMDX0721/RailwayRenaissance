using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Open luggage shelf bay: pointing at the shelf puts a bag on it or takes it off (no door to open). The bags rise with the hand;
    // taken down they come off the lip and drop out of view, put up they swing in from the aisle and settle on the shelf.
    public sealed class SaloonBinStow : MonoBehaviour, IHandDriven
    {
        public GameObject bags;
        const float TakeSeconds = .55f;
        bool ready, stowed, gripped, moving; float t; Vector3 home, held, from; Spring slide;
        public bool Stowed { get { Init(); return stowed; } }

        void Init()
        {
            if (ready || bags == null) return; ready = true;
            stowed = bags.activeSelf; home = bags.transform.localPosition;
            float x = 0f; int n = 0;
            foreach (Transform bag in bags.transform) { x += transform.InverseTransformPoint(bag.position).x; n++; }
            // where the hands hold a bag: out over the aisle and below the shelf
            held = new Vector3(-Mathf.Sign(n > 0 ? x : transform.localPosition.x) * .30f, -.34f, 0f);
        }

        Vector3 Middle { get { var r = bags.GetComponentInChildren<Renderer>(); return r != null ? r.bounds.center : bags.transform.position; } }

        public void Hand(float amount, bool lastStep)
        {
            Init(); if (bags == null) return;
            if (!gripped) { gripped = true; moving = false; CabFeel.Sound(CabNoise.Rustle, Middle, .5f); }
            if (!stowed) bags.SetActive(true);
            Vector3 at = stowed ? new Vector3(held.x * .16f, .05f, 0f) * (lastStep ? amount : 0f)
                                : held * (1f - (lastStep ? amount * .75f : 0f));
            if (!lastStep) at += Vector3.right * (Mathf.Sin(Time.unscaledTime * 42f) * .004f * amount);     // working the catch loose
            bags.transform.localPosition = home + at;
        }

        public void Free(bool done)
        {
            if (!gripped) return; gripped = false;
            if (done || bags == null) return;
            from = bags.transform.localPosition - home; moving = true; t = 0f; slide = new Spring(0f);
        }

        public void Toggle()
        {
            if (bags == null) return;
            if (!Application.isPlaying) { bags.SetActive(!bags.activeSelf); ready = false; return; }
            Init(); gripped = false; stowed = !stowed;
            from = bags.activeSelf ? bags.transform.localPosition - home : held;
            bags.SetActive(true); bags.transform.localPosition = home + from; moving = true; t = 0f; slide = new Spring(0f);
            CabFeel.Sound(CabNoise.Rustle, Middle, .7f);
        }

        void Update()
        {
            if (!moving || gripped || bags == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (stowed)          // on to the shelf (or back to it)
            {
                float struck = slide.Step(1f, 80f, 12f, dt, 0f, 1f, .18f);
                bags.transform.localPosition = home + Vector3.LerpUnclamped(from, Vector3.zero, slide.value);
                if (struck > 1.2f) CabFeel.Hit(CabNoise.Thud, Middle, Mathf.Min(1f, struck / 6f));
                if (slide.Resting(1f)) moving = false;
            }
            else                 // down out of the way, or away again after a half-hearted push
            {
                t = Mathf.Min(1f, t + dt / TakeSeconds); float s = t * t * (3f - 2f * t);
                var lip = new Vector3(held.x * .55f, Mathf.Max(from.y, .04f), 0f);        // over the lip before it drops
                var at = Vector3.Lerp(Vector3.Lerp(from, lip, s), Vector3.Lerp(lip, held, s), s);
                bags.transform.localPosition = home + at;
                if (t >= 1f) { moving = false; bags.SetActive(false); bags.transform.localPosition = home; }
            }
        }
    }
}

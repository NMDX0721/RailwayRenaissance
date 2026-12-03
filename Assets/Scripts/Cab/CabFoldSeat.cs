using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Rear-wall folding seat (pan hinged on a rod). openFraction 0 = folded up against the wall, 1 = unfolded for use.
    // Let down it drops under its own weight and bounces on the stop; pushed up it swings back against the wall.
    [DisallowMultipleComponent]
    public sealed class CabFoldSeat : MonoBehaviour, IHandDriven
    {
        bool gripped;
        public void Hand(float amount, bool lastStep) { gripped = true; moving = false; Pose(Mathf.Lerp(goal, 1f - goal, amount * .75f)); CabPhysicsQueries.MarkDirty(); }
        public void Free(bool done)
        {
            if (!gripped) return; gripped = false;
            swing = new Spring(openFraction); if (!done) { moving = true; swing.velocity = goal > .5f ? .4f : -1f; }
        }
        [SerializeField, Range(0, 1)] float openFraction;
        Spring swing; float goal; bool moving;
        public float OpenFraction => openFraction;
        public bool WantsOpen => goal > .5f;
        void Awake() => SetOpen(openFraction);
        void OnValidate() => SetOpen(openFraction);
        public void SetOpen(float fraction)
        {
            goal = Mathf.Clamp01(fraction); moving = false; swing = new Spring(goal); Pose(goal);
        }
        void Pose(float fraction)
        {
            openFraction = Mathf.Clamp01(fraction);
            transform.localRotation = Quaternion.Euler(90f * (1f - openFraction), 0, 0);
        }
        public void Toggle()
        {
            if (!Application.isPlaying) { SetOpen(goal > .5f ? 0 : 1); return; }
            goal = goal > .5f ? 0 : 1; moving = true; swing.value = openFraction; swing.velocity = goal > .5f ? .4f : -2.2f;
            CabFeel.Sound(CabNoise.Click, transform.position, .5f);
        }
        void Update()
        {
            if (!moving) return;
            float dt = Mathf.Min(Time.deltaTime, .05f), struck = 0f;
            if (goal > .5f)      // falling: gathers speed, and loses most of it at the stop each time it lands
            {
                for (float left = dt; left > 0f; left -= .008f)
                {
                    float h = Mathf.Min(left, .008f); swing.velocity += 9f * h; swing.value += swing.velocity * h;
                    if (swing.value < 1f) continue;
                    swing.value = 1f; struck = Mathf.Max(struck, swing.velocity); swing.velocity *= -.26f;
                    if (swing.velocity > -.35f) { swing.velocity = 0f; moving = false; break; }
                }
            }
            else
            {
                struck = swing.Step(0f, 60f, 10f, dt, 0f, 1f, .2f);
                if (swing.Resting(0f)) moving = false;
            }
            Pose(swing.value); CabPhysicsQueries.MarkDirty();
            if (struck > .5f) CabFeel.Hit(CabNoise.Thud, transform.position, struck / 4f);
        }
    }
}

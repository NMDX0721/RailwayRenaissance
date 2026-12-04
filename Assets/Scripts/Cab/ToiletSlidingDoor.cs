using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Washroom sliding door: the leaf first steps sideways out of the frame, then runs along the partition to the open position.
    public sealed class ToiletSlidingDoor : MonoBehaviour, IHandDial
    {
        public Vector3 openOffset = new Vector3(.08f, 0f, .74f);
        public float duration = 1.3f;
        [SerializeField] bool open;
        float t, goal; bool init, moving; Vector3 closed;
        public bool IsOpen => goal > .5f;
        public float Level { get { Init(); return t; } }
        void Init() { if (init) return; init = true; closed = transform.localPosition; goal = t = open ? 1f : 0f; }
        public void Toggle() { Init(); open = !IsOpen; goal = open ? 1f : 0f; moving = true; CabFeel.Sound(CabNoise.Slide, Middle, .6f); }
        public void SnapOpen(bool o) { Init(); open = o; goal = t = o ? 1f : 0f; moving = false; Apply(); }
        Vector3 Middle => transform.position + (transform.parent != null ? transform.parent.TransformVector(new Vector3(.4f, 1f, 18f)) : Vector3.zero);
        float sounded;
        public void Turn(float level)
        {
            Init(); if (Mathf.Abs(level - sounded) > .22f) { sounded = level; CabFeel.Sound(CabNoise.Slide, grip != null ? grip.position : transform.position, .45f); }
            t = goal = level; open = level > .5f; moving = false; Apply();
        }
        public void Settle()
        {
            if (t > .06f && t < .93f) return;      // left part open
            goal = t < .5f ? 0f : 1f; open = goal > .5f; moving = true;
        }
        public Transform grip;                      // where the hand is on the door (set at run time)
        public Vector2 Travel(Camera cam)
        {
            Init(); if (cam == null || grip == null || transform.parent == null) return Vector2.zero;
            var a = cam.WorldToScreenPoint(grip.position); var b = cam.WorldToScreenPoint(grip.position + transform.parent.TransformVector(new Vector3(0f, 0f, openOffset.z * .2f)));
            return (Vector2)(b - a) * 5f * (1080f / Mathf.Max(1, Screen.height));
        }
        void Update()
        {
            Init();
            if (!moving) return;
            t = Mathf.MoveTowards(t, goal, Time.deltaTime / duration);
            Apply();
            if (t == goal) { moving = false; CabFeel.Hit(CabNoise.Thud, grip != null ? grip.position : transform.position, .4f); }
        }
        void Apply()
        {
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .2f));
            float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .2f) / .8f));
            transform.localPosition = closed + new Vector3(openOffset.x * a, 0f, openOffset.z * b);
        }
    }
}

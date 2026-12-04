using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // End-of-car gangway door: one leaf that slides sideways into the wall pocket. Opens by itself when the viewer/walker comes close (like the real automatic
    // doors) and can also be toggled; Locked keeps it shut (e.g. at an unconnected car end).
    public sealed class GangwayDoor : MonoBehaviour
    {
        public Transform leaf;
        public Vector3 openOffset = new Vector3(1.0f, 0f, 0f);
        public Vector3 frameLocal = new Vector3(0f, 0f, 19.14f);      // centre of the door opening in this object's local frame (distance reference)
        public float duration = .9f;
        public bool autoOpen = true;
        public float autoRadius = 1.5f;
        public bool locked;
        [SerializeField] bool open;
        float t; bool init; Vector3 closedPos;
        public bool IsOpen => open;
        public float OpenFraction => t;

        void Init() { if (init || leaf == null) return; init = true; closedPos = leaf.localPosition; }
        public void Toggle() { if (!locked) open = !open; }
        public void SnapOpen(bool o) { Init(); open = o; t = o ? 1f : 0f; Apply(); }

        void Update()
        {
            Init();
            if (locked) open = false;
            else if (autoOpen && Application.isPlaying)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    var d = cam.transform.position - transform.TransformPoint(frameLocal); d.y = 0f;
                    float r = d.magnitude;
                    if (r < autoRadius) open = true; else if (r > autoRadius + .6f) open = false;
                }
            }
            float target = open ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.deltaTime / duration);
            Apply();
        }

        void Apply()
        {
            if (leaf == null) return;
            leaf.localPosition = closedPos + openOffset * Mathf.SmoothStep(0f, 1f, t);
        }
    }
}

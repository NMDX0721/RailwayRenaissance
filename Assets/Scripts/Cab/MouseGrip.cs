using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The hand movement a fitting asks for. Swing .. PullDown act continuously (the object follows the pointer);
    // Twist, Shake and Hold are recognised as a whole and then fire the toy's Click.
    public enum MouseGesture { Swing, Turn, Lift, Pull, Crank, PullDown, Twist, Shake, Hold }

    // Collider-side marker: which toy, which of its parts, and how it wants to be handled.
    public sealed class MouseGrip : MonoBehaviour
    {
        public MouseToy toy;
        public int part;
        public MouseGesture gesture;
        public string word = "操作";

        public static readonly List<MouseGrip> All = new List<MouseGrip>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public Vector3 Anchor { get { var box = GetComponent<BoxCollider>(); return box != null ? transform.TransformPoint(box.center) : transform.position; } }
        bool lookedForSurface;
        Renderer gripSurface;

        public Vector3 GripPoint
        {
            get
            {
                if (toy is not MouseToggleToy toggle || toggle.motions.Length == 0 ||
                    toggle.motions[0].target == null) return Anchor;
                var target = toggle.motions[0].target;
                if (!lookedForSurface)
                {
                    lookedForSurface = true;
                    gripSurface = target.Find("Door_Knob_Brass__brass")?.GetComponent<Renderer>();
                    if (target.name == "Curtain")
                        foreach (var surface in target.GetComponentsInChildren<Renderer>(true))
                            if (surface.name.Contains("__cloth_blue"))
                            {
                                gripSurface = surface;
                                break;
                            }
                }
                return gripSurface != null ? gripSurface.bounds.center : toggle.HandleAt(toggle.value);
            }
        }
        public Vector3 GripPointFrom(Vector3 eye)
        {
            Vector3 centre = GripPoint;
            Vector3 toward = centre - eye;
            if (!PinchGrip || gripSurface == null || toward.sqrMagnitude < .000001f) return centre;
            var ray = new Ray(eye, toward.normalized);
            return gripSurface.bounds.IntersectRay(ray, out float distance) && distance > 0f
                ? ray.GetPoint(distance)
                : centre;
        }

        public bool PinchGrip => toy != null && toy.name == "Curtain";
        public bool Discrete => gesture == MouseGesture.Twist || gesture == MouseGesture.Shake || gesture == MouseGesture.Hold;
    }
}

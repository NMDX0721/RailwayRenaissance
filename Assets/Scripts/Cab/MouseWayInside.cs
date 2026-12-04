using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // A mouse way through a partition is only drawn, never cut. While a camera is inside it, the walls that cross it are left out
    // of that camera's picture, so the way is clear and its two mouths look out on the real rooms.
    public sealed class MouseWayInside : MonoBehaviour
    {
        const float HalfWide = .1f, Below = .03f, Above = .2f, Past = .012f;
        static readonly string[] Crossing = { "Rear_Passenger_Partition", "Merged_Passenger_Skirting", "Mouse_Way_End",
            "Wall__Cladding", "Wall__Trim", "Door_Backing__wood_dark", "Hole_Tunnel__dark" };      // the cab's own lining, the door's backing, the old painted recess
        readonly List<(Vector3 a, Vector3 b)> ways = new List<(Vector3, Vector3)>();      // floor ends, in this object's frame
        readonly List<Renderer> walls = new List<Renderer>();
        readonly List<Renderer> hidden = new List<Renderer>();

        public void Set(Vector3 from, Vector3 to)
        {
            // several ways may share one parent: one hook serves them all
            var one = GetComponents<MouseWayInside>()[0];
            one.ways.Add((one.transform.InverseTransformPoint(from), one.transform.InverseTransformPoint(to)));
        }

        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; Show(); }

        public bool Within(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            foreach (var (a, b) in ways)
            {
                var along = b - a; along.y = 0f; float length = along.magnitude; if (length < 1e-4f) continue; along /= length;
                var from = p - a; float d = from.x * along.x + from.z * along.z;
                float aside = Mathf.Abs(from.x * along.z - from.z * along.x);
                if (d > -Past && d < length + Past && aside < HalfWide && from.y > -Below && from.y < Above) return true;
            }
            return false;
        }

        void Before(ScriptableRenderContext context, Camera cam)
        {
            if (ways.Count == 0 || !Within(cam.transform.position)) return;
            if (walls.Count == 0)
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (System.Array.IndexOf(Crossing, r.name) >= 0) walls.Add(r);
            foreach (var r in walls) if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        }

        void After(ScriptableRenderContext context, Camera cam) => Show();

        void Show()
        {
            foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Whether something fixed stands between the eye and a thing to be worked. Many walls, partitions and cabinets carry no collider,
    // so the line is walked through the baked solid map of the train (CabWalkMap), car by car so that it holds on curves, and shut
    // doors are tested live.
    public static class CabSight
    {
        const float Step = .02f, Near = .14f, Thick = .03f;      // the thing itself and what it is mounted on are not "in the way"
        static CabWalkMap map; static bool missing;
        static readonly Dictionary<Transform, int> cars = new Dictionary<Transform, int>();
        static (Component door, Renderer[] parts, System.Func<bool> shut)[] doors; static float soughtAt = -10f;

        public static CabWalkMap Map
        {
            get { if (map == null && !missing) { map = Resources.Load<CabWalkMap>(CabWalkMap.ResourcePath); missing = map == null; } return map; }
        }

        static int CarOf(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                if (cars.TryGetValue(t, out int known)) return known;
                int i = System.Array.IndexOf(CabWalkMap.Cars, t.name);
                if (i >= 0) { cars[t] = i; return i; }
            }
            return -1;
        }

        public static bool Walled(Vector3 eye, Vector3 target, Transform self)
        {
            if (!Application.isPlaying) return false;
            return ShutDoor(eye, target, self) || Solid(eye, target, self);
        }

        static bool Solid(Vector3 eye, Vector3 target, Transform self)
        {
            var m = Map; if (m == null || !m.HasVolume) return false;
            int car = CarOf(self); if (car < 0) return false;
            Transform root = self; while (root != null && System.Array.IndexOf(CabWalkMap.Cars, root.name) < 0) root = root.parent;
            if (root == null) return false;
            var a = m.FromCar(car, root.InverseTransformPoint(eye)); var b = m.FromCar(car, root.InverseTransformPoint(target));
            var d = b - a; float length = d.magnitude; if (length <= Near) return false;
            d /= length; float run = 0f;
            for (float s = .05f; s < length - Near; s += Step)
            {
                if (!m.Filled(a + d * s)) { run = 0f; continue; }
                run += Step; if (run >= Thick) return true;
            }
            return false;
        }

        static bool ShutDoor(Vector3 eye, Vector3 target, Transform self)
        {
            if (doors == null || Time.unscaledTime - soughtAt > 5f || soughtAt > Time.unscaledTime)
            {
                soughtAt = Time.unscaledTime; var list = new List<(Component, Renderer[], System.Func<bool>)>();
                foreach (var d in Object.FindObjectsByType<CabPassageDoor>(FindObjectsSortMode.None)) { var x = d; list.Add((x, x.GetComponentsInChildren<Renderer>(), () => x.OpenFraction < .3f)); }
                foreach (var d in Object.FindObjectsByType<ToiletSlidingDoor>(FindObjectsSortMode.None)) { var x = d; list.Add((x, x.GetComponentsInChildren<Renderer>(), () => x.Level < .3f)); }
                doors = list.ToArray();
            }
            var to = target - eye; float length = to.magnitude; if (length <= Near) return false;
            var ray = new Ray(eye, to / length);
            foreach (var (door, parts, shut) in doors)
            {
                if (door == null || self.IsChildOf(door.transform) || door.transform.IsChildOf(self) || !shut()) continue;
                foreach (var r in parts)
                {
                    // the leaf itself: broad and tall, so that a thin box round it is the door and little else
                    if (r == null || !r.enabled || r.bounds.size.y < 1.2f) continue;
                    var box = r.bounds; box.Expand(-.02f);
                    if (box.IntersectRay(ray, out float at) && at > .05f && at < length - Near && !box.Contains(target)) return true;
                }
            }
            return false;
        }
    }
}

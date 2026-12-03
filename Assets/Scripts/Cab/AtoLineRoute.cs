using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using RailwayRenaissance.Cab.Research;

namespace RailwayRenaissance.Cab
{
    // The test line's piece list and what the saved scene still needs once it is running: the route the vehicle follows, the camera
    // that rides the body, and the line's anti-aliasing. The scene file holds none of the three, so whoever opens it in a game calls
    // Prepare. The editor's track builder reads the same list.
    public static class AtoLineRoute
    {
        public const double LineStart = -60;
        public static readonly (string name, double run, double rise)[] Kit =
        {
            ("Track_Module_25m", 25, 0), ("Track_Module_5m", 5, 0),
            ("Track_Module_25m_Up10", 25, .25), ("Track_Module_25m_Down10", 25, -.25),
            ("Track_Module_25m_Up20", 25, .5), ("Track_Module_25m_Down20", 25, -.5)
        };
        // s = -60..1200 with +-10/20 permil hills, net height change zero, level start station
        public static readonly (string, int)[] Graded =
        {
            ("Track_Module_25m", 5), ("Track_Module_25m_Up10", 4), ("Track_Module_25m", 2), ("Track_Module_25m_Up20", 4), ("Track_Module_25m", 2),
            ("Track_Module_25m_Down20", 4), ("Track_Module_25m", 2), ("Track_Module_25m_Down10", 4), ("Track_Module_25m", 2), ("Track_Module_25m_Up10", 4),
            ("Track_Module_25m_Down10", 4), ("Track_Module_25m_Down20", 3), ("Track_Module_25m_Up20", 3), ("Track_Module_25m", 7), ("Track_Module_5m", 2)
        };

        // the piece list as a route for the vehicle: straight line, rail height follows the pieces' rises exactly
        public static CabReviewTrack TrackFor((string, int)[] plan)
        {
            var runs = new List<double>(); var rises = new List<double>(); double end = LineStart;
            foreach (var (name, count) in plan)
            {
                var spec = Array.Find(Kit, k => k.name == name);
                for (int i = 0; i < count; i++) { runs.Add(spec.run); rises.Add(spec.rise); end += spec.run; }
            }
            return CabReviewTrack.Straight(LineStart, end, runs.ToArray(), rises.ToArray());
        }

        // false when the scene lacks the train
        public static bool Prepare(Scene scene)
        {
            CabAtoResearchDriver host = null; CabRailMotion motion = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (host == null) host = root.GetComponentInChildren<CabAtoResearchDriver>(true);
                if (motion == null) motion = root.GetComponentInChildren<CabRailMotion>(true);
            }
            if (host == null || motion == null) { Debug.LogError("ATO_LINE_PREPARE_FAILED: the scene lacks the train or its rail motion"); return false; }
            if (motion.Track == null || !motion.Track.IsCustom) motion.UseTrack(TrackFor(Graded));
            if (host.GetComponent<AtoRenderQuality>() == null) host.gameObject.AddComponent<AtoRenderQuality>();
            if (host.GetComponent<AtoCameraViews>() == null) host.gameObject.AddComponent<AtoCameraViews>();
            // both the launcher and the line side may ask; a second tidying would switch off what was fitted since the first
            if (host.GetComponent<Prepared>() != null) return true;
            host.gameObject.AddComponent<Prepared>();
            Tidy(scene);
            Hear();
            return true;
        }

        sealed class Prepared : MonoBehaviour { }

        // The later cars were put together from copies of the first with parts taken out; the copies kept action points (and some
        // colliders) for things that are no longer there. Prompts then hang in the air, and the invisible leftovers block real ones.
        static void Tidy(Scene scene)
        {
            var empty = new List<GameObject>(); int points = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Toilet_Module") && !Array.Exists(t.GetComponentsInChildren<Renderer>(true), Seen)) empty.Add(t.gameObject);
            }
            foreach (var go in empty) go.SetActive(false);
            Rehang(scene);     // before the points are checked: the one at this door then has something to belong to
            var parts = new Dictionary<Transform, Renderer[]>(); var pushes = new List<Vector3>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var point in root.GetComponentsInChildren<HoloAction>(false))
                {
                    // the copy the point belongs to: the second level down (a car's section, or an assembly of the first car)
                    var copy = point.transform;
                    while (copy.parent != null && copy.parent.parent != null) copy = copy.parent;
                    if (!parts.TryGetValue(copy, out var list)) parts[copy] = list = copy.GetComponentsInChildren<Renderer>(true);
                    var at = point.transform.position;
                    if (point.door != null && Leafed(point.door))
                    {
                        // the door it works is there; a second copy of the same point on top of it is not wanted
                        if (pushes.Exists(p => Vector3.Distance(p, at) < .15f)) { point.enabled = false; points++; } else pushes.Add(at);
                        continue;
                    }
                    bool there = Array.Exists(list, r => { if (!Seen(r)) return false; var b = r.bounds; if (Mathf.Max(b.size.x, b.size.y, b.size.z) > 2.2f) return false; b.Expand(.3f); return b.Contains(at); });
                    if (!there) { point.enabled = false; points++; Debug.Log("ATO_LINE_NOTHING_THERE " + point.word + " " + point.transform.parent?.name + "/" + point.name + " in " + copy.name); }
                }
            // the doors between cars open early and quickly enough for someone running at them
            foreach (var root in scene.GetRootGameObjects())
                foreach (var door in root.GetComponentsInChildren<GangwayDoor>(true)) { door.duration = Mathf.Min(door.duration, .4f); door.autoRadius = Mathf.Max(door.autoRadius, 2.3f); }
            Debug.Log($"ATO_LINE_TIDIED {empty.Count} empty modules, {points} action points with nothing there");
            Upright(scene);
            OpenMouseHoles(scene);
            MouseGangway.Finish(scene);
            DecorMerger.MergeScene(scene);
        }

        // Car 2's copy of the cab partition kept the working door but none of its leaf, so the doorway read as air that still
        // answered to "push"; one doorway even has two such hinges on top of each other, one still holding the handles. Each
        // doorway ends up with one hinge carrying one whole leaf, copied from the first car's.
        static void Rehang(Scene scene)
        {
            var doors = new List<CabPassageDoor>(); CabDiffuseFill fill = null; var points = new List<HoloAction>();
            foreach (var root in scene.GetRootGameObjects())
            {
                doors.AddRange(root.GetComponentsInChildren<CabPassageDoor>(false));
                points.AddRange(root.GetComponentsInChildren<HoloAction>(true));
                if (fill == null) fill = root.GetComponentInChildren<CabDiffuseFill>(true);
            }
            var whole = doors.Find(d => d.OpenFraction <= 0f && Leafed(d));
            if (whole == null) return;
            var lit = new HashSet<Renderer>(fill != null && fill.Receivers != null ? fill.Receivers : new Renderer[0]);
            var done = new HashSet<CabPassageDoor>();
            foreach (var door in doors)
            {
                if (done.Contains(door)) continue;
                var here = doors.FindAll(d => Vector3.Distance(d.transform.position, door.transform.position) < .1f);
                var keep = here.Find(Leafed);
                if (keep == null)
                {
                    keep = door;
                    foreach (Transform old in keep.transform) old.gameObject.SetActive(false);      // stray handles
                    var more = new List<Renderer>();
                    foreach (Transform part in whole.transform)
                    {
                        var copy = UnityEngine.Object.Instantiate(part.gameObject, keep.transform, false); copy.name = part.name;
                        Renderer[] from = part.GetComponentsInChildren<Renderer>(true), to = copy.GetComponentsInChildren<Renderer>(true);
                        for (int i = 0; i < to.Length && i < from.Length; i++) if (lit.Contains(from[i])) more.Add(to[i]);
                    }
                    if (fill != null && more.Count > 0) fill.AddReceivers(more.ToArray());
                    Debug.Log("ATO_LINE_REHUNG " + keep.transform.parent?.name + " " + keep.transform.position);
                }
                foreach (var other in here)
                {
                    done.Add(other);
                    if (other == keep) continue;
                    other.gameObject.SetActive(false);
                    foreach (var point in points) if (point.door == other) point.door = keep;
                    Debug.Log("ATO_LINE_SECOND_LEAF " + other.transform.parent?.name + " " + other.transform.position);
                }
            }
            foreach (var door in doors) if (door.gameObject.activeSelf) Etch(door);
            CabPhysicsQueries.MarkDirty();
        }

        static bool Leafed(CabPassageDoor door)
        {
            var lower = door.transform.Find("Passenger_Passage_Door_Lower");
            return lower != null && Seen(lower.GetComponent<Renderer>());
        }

        // a pale safety stripe across the pane: clear glass in a dim car is otherwise taken for an open frame
        static void Etch(CabPassageDoor door)
        {
            var pane = door.transform.Find("Passenger_Passage_Door_Glass");
            var shown = pane != null ? pane.GetComponent<MeshRenderer>() : null;
            if (shown == null || door.transform.Find("Glass_Stripe") != null) return;
            var frost = new Material(shown.sharedMaterial) { name = "Passage_Glass_Frost" };
            frost.SetColor("_BaseColor", new Color(.86f, .95f, 1f, .55f));
            var mesh = pane.GetComponent<MeshFilter>().sharedMesh; var size = pane.localScale;
            foreach (var (drop, high) in new[] { (-.10f, .030f), (-.14f, .008f), (-.06f, .008f) })
            {
                var stripe = new GameObject("Glass_Stripe") { layer = pane.gameObject.layer };
                stripe.transform.SetParent(door.transform, false);
                stripe.transform.localPosition = pane.localPosition + new Vector3(0f, drop, 0f); stripe.transform.localRotation = pane.localRotation;
                stripe.transform.localScale = new Vector3(size.x * .98f, high, size.z + .003f);
                stripe.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = stripe.AddComponent<MeshRenderer>(); r.sharedMaterial = frost; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Unity's cube shows its +Z face upside down: the wall displays whose reader stands on that side are turned half round in
        // their own plane (the plate is symmetric, so only the picture changes).
        static void Upright(Scene scene)
        {
            int turned = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var plate in root.GetComponentsInChildren<Transform>(true))
                {
                    if (plate.name != "Route_Map" || plate.parent == null) continue;
                    Transform frame = null; float near = .05f;
                    foreach (Transform other in plate.parent)
                        if (other.name == "Route_Map_Frame" && Vector3.Distance(other.position, plate.position) < near) { near = Vector3.Distance(other.position, plate.position); frame = other; }
                    // the frame lies behind the plate, so the reader is on the other side of it
                    if (frame != null && plate.InverseTransformPoint(frame.position).z < 0f) { plate.Rotate(0f, 0f, 180f, Space.Self); turned++; }
                }
            Debug.Log($"ATO_LINE_UPRIGHT {turned} displays");
        }

        // The mouse holes have a tunnel recessed behind a wall that was never cut: only slivers of it showed through. The mouth is
        // painted onto the wall instead, just in front of it, inside the moulding.
        static void OpenMouseHoles(Scene scene)
        {
            Mesh mouth = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var tunnel in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!tunnel.name.StartsWith("Hole_Tunnel") || tunnel.transform.parent == null) continue;
                    var hole = tunnel.transform.parent;
                    MeshRenderer mat = null;
                    foreach (var r in hole.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("Hole_Mat")) mat = r;
                    if (mat == null) continue;
                    var outward = Vector3.ProjectOnPlane(mat.bounds.center - tunnel.bounds.center, Vector3.up).normalized;
                    if (outward == Vector3.zero) continue;
                    if (mouth == null) mouth = Arch(.16f, .17f, 20);
                    var fill = new GameObject("Hole_Mouth") { layer = tunnel.gameObject.layer };
                    fill.transform.SetPositionAndRotation(hole.position + outward * .003f, Quaternion.LookRotation(outward, Vector3.up));
                    var scale = hole.lossyScale; fill.transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1f);
                    fill.transform.SetParent(hole, true);
                    fill.AddComponent<MeshFilter>().sharedMesh = mouth;
                    var shown = fill.AddComponent<MeshRenderer>(); shown.sharedMaterial = tunnel.sharedMaterial; shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
        }

        // a flat arch standing on its foot: straight sides, half-round head, seen from either side
        static Mesh Arch(float width, float height, int steps)
        {
            float r = width * .5f, spring = height - r;
            var points = new List<Vector3> { new Vector3(0f, spring * .5f), new Vector3(r, 0f) };
            for (int i = 0; i <= steps; i++) { float a = Mathf.PI * i / steps; points.Add(new Vector3(r * Mathf.Cos(a), spring + r * Mathf.Sin(a))); }
            points.Add(new Vector3(-r, 0f));
            var faces = new List<int>();
            for (int i = 1; i < points.Count; i++) { int j = i + 1 < points.Count ? i + 1 : 1; faces.AddRange(new[] { 0, i, j, 0, j, i }); }
            var mesh = new Mesh { name = "Mouse_Hole_Mouth" }; mesh.SetVertices(points); mesh.SetTriangles(faces, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static bool Seen(Renderer r) => r != null && r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer);

        // the saved scene has no ear, and the launcher switches the host's off: without one the whole line is silent
        static void Hear()
        {
            foreach (var ear in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (ear.isActiveAndEnabled) return;
            if (Camera.main != null) Camera.main.gameObject.AddComponent<AudioListener>();
        }
    }
}

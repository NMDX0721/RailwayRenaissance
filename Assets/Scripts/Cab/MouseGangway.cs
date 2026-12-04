using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    // The mouse's ways through walls, built as the scene loads (the scene file is left as it is):
    //  - between car 1 and car 2: the hole low in the rear wall of car 1 and the one in the front wall of car 2 face each other across
    //    the gap between the cars;
    //  - through the front and the rear partition, from the mouse door in the saloon to a hole on the driver's side.
    // Each is drawn as a small mine gallery: rough rock in three tones, timber frames with braces, a cable, a track with planks and
    // gravel, and lanterns with a faint glow. The walls were never cut, so each opening is a window (see MousePortal.shader): from the
    // room the arch shows the gallery behind it, with its depth. A mouse whose body is inside a way is let through the walls (the
    // views ask `Holds`); the door ways only while their door is open (`Gate`).
    public static class MouseGangway
    {
        const string TunnelName = "Mouse_Gangway_Tunnel", FirstName = "Mouse_Hole_Car1_Rear", SecondName = "Mouse_Hole_Car2_Front", DoorName = "Mouse_Door_Model", CabMouth = "Mouse_Door_Cab_Mouth";
        const string ThirdName = "Mouse_Hole_Car2_Rear", FourthName = "Mouse_Hole_Car3_Front", CounterName = "Mouse_Hole_Counter", RackName = "Mouse_Hole_Rack";
        const float DeadEndDepth = .36f, RackDepth = .102f;   // the rack hole is in the car wall: only as deep as the wall
        // car 2 to car 3: the lane that is clear on both sides (x +.75), car 3's hole in its front lining at z 41.44; car 2's rear wall is the slab 40.46..40.55, car 3's 41.34..41.43
        const float LaneRear = .75f, RearHoleZ = 41.44f, FarFaceRear = .02f, WallOutC = .108f, WallOutD = .105f;
        const float Lane = -.75f, Width = .168f, Height = .178f, Reach = .25f, Lean = .04f, Roof = .145f, Depth = .23f, Ring = .03f;
        const int Gallery = 2003;      // drawn after the windows (2001 marks, 2002 clears depth)

        sealed class Way { public Transform home; public Vector3 a, b; public int gate; public bool dead; }
        static readonly List<Way> ways = new List<Way>();

        // asked whether the front (1) or the rear (2) mouse door is open
        public static System.Func<int, bool> Gate;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Loaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
        }

        static void Loaded(Scene scene, LoadSceneMode mode) { if (scene.isLoaded) Apply(scene); }

        sealed class Style
        {
            public Material[] rock; public Material dirt, timber, timberDark, iron, lantern, dark, mark, clear, backdrop;
            public Style(Material dark0, Material lamp)
            {
                Material Tint(string n, Color c, float metal = 0f)
                {
                    var m = new Material(dark0) { name = n }; m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .1f); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                    m.renderQueue = Gallery; return m;
                }
                rock = new[] { Tint("Mine_Rock_A", new Color(.29f, .24f, .18f)), Tint("Mine_Rock_B", new Color(.34f, .28f, .21f)), Tint("Mine_Rock_C", new Color(.25f, .21f, .16f)) };
                dirt = Tint("Mine_Dirt", new Color(.16f, .13f, .10f)); timber = Tint("Mine_Timber", new Color(.42f, .28f, .15f)); timberDark = Tint("Mine_Timber_Dark", new Color(.27f, .18f, .11f));
                iron = Tint("Mine_Iron", new Color(.12f, .12f, .13f), .6f); this.dark = Tint("Mine_Dark", new Color(.03f, .025f, .02f));
                var flat = Resources.Load<Shader>("Cab/MouseDark");
                if (flat != null) this.dark = new Material(flat) { name = "Mine_Dark_Flat", renderQueue = Gallery };
                if (lamp != null) { lantern = new Material(lamp) { name = "Mine_Lantern" }; lantern.renderQueue = Gallery; } else lantern = Tint("Mine_Lantern", new Color(1f, .8f, .5f));
                var fill = Resources.Load<Shader>("Cab/MouseBackdrop"); if (fill != null) backdrop = new Material(fill) { name = "Mouse_Portal_Backdrop", renderQueue = 2002 };
                var shader = Resources.Load<Shader>("Cab/MousePortal");
                if (shader != null)
                {
                    mark = new Material(shader) { name = "Mouse_Portal_Mark", renderQueue = 2001 };
                    mark.SetFloat("_Ref", 150f); mark.SetFloat("_Comp", 8f); mark.SetFloat("_Pass", 2f); mark.SetFloat("_ZTest", 4f); mark.SetFloat("_ZWrite", 0f); mark.SetFloat("_Far", 0f);
                    clear = new Material(shader) { name = "Mouse_Portal_Clear", renderQueue = 2002 };
                    clear.SetFloat("_Ref", 150f); clear.SetFloat("_Comp", 3f); clear.SetFloat("_Pass", 1f); clear.SetFloat("_ZTest", 8f); clear.SetFloat("_ZWrite", 1f); clear.SetFloat("_Far", 1f);
                }
            }
        }

        public static bool Apply(Scene scene)
        {
            Transform a = null, b = null; var doors = new List<Transform>(); var deadEnds = new List<Transform>(); Material lamp = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == FirstName) a = t; else if (t.name == SecondName) b = t; else if (t.name == DoorName) doors.Add(t); else if (t.name == CounterName || t.name == RackName) deadEnds.Add(t);
                    else if (lamp == null && t.name == "Lamp|Glow__lamp_glow") { var r = t.GetComponent<Renderer>(); if (r != null) lamp = r.sharedMaterial; }
                }
            if (a == null || b == null || a.parent == null || a.parent.Find(TunnelName) != null) return false;
            Material dark = null; Renderer tunnel = null, mat = null;
            foreach (var r in a.GetComponentsInChildren<MeshRenderer>(true)) { if (r.name.StartsWith("Hole_Tunnel")) { tunnel = r; dark = r.sharedMaterial; } else if (r.name.StartsWith("Hole_Mat")) mat = r; }
            if (dark == null) return false;
            var was = tunnel != null && mat != null ? Vector3.ProjectOnPlane(mat.bounds.center - tunnel.bounds.center, Vector3.up).normalized : Vector3.zero;
            // between the cars the way runs outside the bellows (their frames reach to .65 m from the middle), so the two holes move over to it
            if (a.parent == b.parent) foreach (var h in new[] { a, b }) { var p = h.localPosition; p.x = Lane; h.localPosition = p; }
            ways.Clear();
            var style = new Style(dark, lamp);
            var along = Vector3.ProjectOnPlane(b.position - a.position, Vector3.up).normalized;
            var outA = was != Vector3.zero ? was : -along;           // into car 1; the other hole faces the other way
            // car 2 to car 3: the rear hole of car 2 moves over to the same lane on the other side, and car 3 gets a hole facing it
            Transform c = null, d = null;
            if (b.parent != null)
                foreach (var t in b.parent.GetComponentsInChildren<Transform>(true)) if (t.name == ThirdName) c = t;
            if (c != null && c.parent == b.parent)
            {
                d = Object.Instantiate(b.gameObject, b.parent).transform; d.name = FourthName;
                c.localPosition = new Vector3(LaneRear, c.localPosition.y, c.localPosition.z);
                d.localPosition = new Vector3(LaneRear, 0f, RearHoleZ);
            }
            // the far wall's face stands out from its hole, so the way runs on to it: no gap shows round the window
            Make(a.parent, a.position, b.position - outA * .085f, 0, style);
            Window(a, outA, style); Window(b, -outA, style, FarFace, .008f);
            // seen from inside the gap the cars' ends are solid blue walls: the way needs a window there too, on the outer face
            Window(a, -outA, style, WallOutA, -.02f); Window(b, outA, style, WallOutB, -.02f);
            if (c != null && d != null)
            {
                Make(c.parent, c.position, d.position - outA * FarFaceRear, 0, style);
                Window(c, outA, style, .016f, .016f); Window(d, -outA, style, FarFaceRear);      // car 2's lining stands .01 in front of its hole
                Window(c, -outA, style, WallOutC, -.02f); Window(d, outA, style, WallOutD, -.02f);
            }
            // the counter's and the rack's holes lead into a short dead end: the seed store behind the counter, the nest in the rack
            foreach (var h in deadEnds)
            {
                if (h.parent == null) continue;
                var face = Facing(h); if (face == Vector3.zero) continue;
                Make(h.parent, h.position, h.position - face * (h.name == RackName ? RackDepth : DeadEndDepth), 0, style, true);
                if (h.name == RackName) Window(h, face, style, .022f, .02f); else Window(h, face, style);
                foreach (var r in h.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "Hole_Mouth") r.enabled = false;
            }
            // the mouth on the driver's side of each partition: a hole like the others, in the wall behind the door
            doors.Sort((x, y) => Vector3.Distance(x.position, a.position).CompareTo(Vector3.Distance(y.position, a.position)));
            for (int i = 0; i < doors.Count && i < 2; i++)
            {
                var door = doors[i]; var away = Vector3.ProjectOnPlane(door.position - a.position, Vector3.up).normalized;
                if (away == Vector3.zero || door.parent == null) continue;
                var end = door.position + away * Depth;
                var mouth = Object.Instantiate(a.gameObject, door.parent); mouth.name = CabMouth;
                foreach (var w in mouth.GetComponentsInChildren<Transform>(true)) if (w != null && w.name.StartsWith("Mouse_Window")) Object.Destroy(w.gameObject);
                mouth.transform.rotation = (was == Vector3.zero ? Quaternion.identity : Quaternion.FromToRotation(was, away)) * a.rotation;
                mouth.transform.position = end;
                Make(door.parent, door.position, end, i + 1, style);
                Window(mouth.transform, away, style);
                // seen from inside the way: the partition and the skirting would otherwise stand across it as a blank wall
                door.parent.gameObject.AddComponent<MouseWayInside>().Set(end, door.position);
                // the door's own dark back gives way to a window onto the way
                foreach (var r in door.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("Door_Dark_Back")) r.enabled = false;
                Window(door, -away, style);
            }
            Finish(scene);
            return true;
        }

        /// <summary>The way out of a hole into its room: from the recessed tunnel towards the door mat.</summary>
        public static Vector3 Facing(Transform hole)
        {
            Renderer tunnel = null, mat = null;
            foreach (var r in hole.GetComponentsInChildren<MeshRenderer>(true)) { if (r.name.StartsWith("Hole_Tunnel")) tunnel = r; else if (r.name.StartsWith("Hole_Mat")) mat = r; }
            return tunnel != null && mat != null ? Vector3.ProjectOnPlane(mat.bounds.center - tunnel.bounds.center, Vector3.up).normalized : Vector3.zero;
        }

        // the painted dark mouths (made by AtoLineRoute) of the holes that now lead somewhere give way to the windows
        public static void Finish(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != FirstName && t.name != SecondName && t.name != ThirdName && t.name != FourthName && t.name != CabMouth && t.name != CounterName && t.name != RackName) continue;
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "Hole_Mouth") r.enabled = false;
                }
        }

        // the arch window on a wall: `outward` is the way into the room. Two cards, drawn in turn: mark where seen, then clear the depth.
        static void Window(Transform at, Vector3 outward, Style st, float push = .004f, float shrink = .002f)
        {
            if (st.mark == null || outward == Vector3.zero) return;
            var mesh = Arch(Width - shrink, Height - shrink * .5f - .004f);          // a little inside the gallery's mouth, so that no rim of sky shows round it
            foreach (var m in new[] { st.mark, st.clear, st.backdrop })
            {
                if (m == null) continue;
                var go = new GameObject(m == st.mark ? "Mouse_Window_Mark" : m == st.backdrop ? "Mouse_Window_Backdrop" : "Mouse_Window_Clear") { layer = at.gameObject.layer };
                go.transform.SetParent(at, true); go.transform.SetPositionAndRotation(at.position + outward * push + Vector3.up * .004f, Quaternion.LookRotation(outward, Vector3.up));   // the way's floor stands a hair above the sill
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }

        // an arch standing on its foot in the XY plane, seen from +z
        static Mesh Arch(float width, float height)
        {
            float r = width * .5f, spring = height - r; var v = new List<Vector3> { new Vector3(0f, height * .4f, 0f), new Vector3(-r, 0f, 0f), new Vector3(-r, spring, 0f) };
            for (int k = 1; k <= 14; k++) { float th = Mathf.PI * (1f - k / 14f); v.Add(new Vector3(r * Mathf.Cos(th), spring + r * Mathf.Sin(th), 0f)); }
            v.Add(new Vector3(r, 0f, 0f));
            var tris = new List<int>();
            for (int i = 1; i < v.Count - 1; i++) { if (Vector3.Dot(Vector3.Cross(v[i] - v[0], v[i + 1] - v[0]), Vector3.forward) > 0f) tris.AddRange(new[] { 0, i, i + 1 }); else tris.AddRange(new[] { 0, i + 1, i }); }
            if (Vector3.Dot(Vector3.Cross(v[v.Count - 1] - v[0], v[1] - v[0]), Vector3.forward) > 0f) tris.AddRange(new[] { 0, v.Count - 1, 1 }); else tris.AddRange(new[] { 0, 1, v.Count - 1 });
            var mesh = new Mesh { name = "Mouse_Window" }; mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            return mesh;
        }

        static float Noise(int a, int b) => Mathf.Repeat(Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f, 1f) * 2f - 1f;

        // submeshes of the gallery
        // the end walls are 9 cm slabs: car 1's rear wall stands 19.16..19.25 and car 2's front wall 20.06..20.15 (holes at 19.14 and 20.15); these reach the outer faces
        const float WallOutA = .113f, WallOutB = .10f, FarFace = .03f;
        const int RockA = 0, RockB = 1, RockC = 2, Dirt = 3, Timber = 4, TimberDark = 5, Iron = 6, Glass = 7, Dim = 8, Subs = 9;

        // A mesh put together from rounded parts: logs, stones, tubes, rail profiles. Faces are drawn so that they are seen from a point given.
        sealed class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<int>[] t = new List<int>[Subs];
            public Builder() { for (int i = 0; i < Subs; i++) t[i] = new List<int>(); }
            public int Add(Vector3 p) { v.Add(p); return v.Count - 1; }

            public void Tri(int sub, int a, int b, int c, Vector3 look)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), look - v[a]) >= 0f) { t[sub].Add(a); t[sub].Add(b); t[sub].Add(c); } else { t[sub].Add(a); t[sub].Add(c); t[sub].Add(b); }
            }

            public void Quad(int sub, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 look)
            {
                int i = Add(p); Add(q); Add(r); Add(s); Tri(sub, i, i + 1, i + 2, look); Tri(sub, i, i + 2, i + 3, look);
            }

            static void Basis(Vector3 d, int seed, out Vector3 e1, out Vector3 e2)
            {
                var p = Mathf.Abs(d.y) < .95f ? Vector3.up : Vector3.right; e1 = Vector3.Cross(d, p).normalized; e2 = Vector3.Cross(d, e1);
            }

            // a log or a post or a cone: round, a little irregular and bent, tapering from ra to rb
            public void Log(int sub, Vector3 a, Vector3 b, float ra, float rb, int sides, int segs, float wobble, int seed, float bend, bool caps)
            {
                var axis = b - a; float len = axis.magnitude; if (len < 1e-5f) return; var d = axis / len; Basis(d, seed, out var e1, out var e2);
                var bendDir = (e1 * Noise(seed, 1) + e2 * Noise(seed, 2)).normalized; var ring = new int[segs + 1][];
                for (int i = 0; i <= segs; i++)
                {
                    float f = i / (float)segs; var c = a + axis * f + bendDir * (bend * Mathf.Sin(f * Mathf.PI)); float r0 = Mathf.Lerp(ra, rb, f); ring[i] = new int[sides];
                    for (int k = 0; k < sides; k++)
                    {
                        float th = k * Mathf.PI * 2f / sides, rr = r0 * (1f + wobble * Noise(seed * 7 + i, k + 3));
                        ring[i][k] = Add(c + (e1 * Mathf.Cos(th) + e2 * Mathf.Sin(th)) * rr);
                    }
                }
                for (int i = 0; i < segs; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a0 = ring[i][k], a1 = ring[i][(k + 1) % sides], b0 = ring[i + 1][k], b1 = ring[i + 1][(k + 1) % sides];
                        var o = v[a0] - (a + axis * (i / (float)segs)); var look = v[a0] + o;
                        Tri(sub, a0, a1, b1, look); Tri(sub, a0, b1, b0, look);
                    }
                if (!caps) return;
                foreach (int end in new[] { 0, segs })
                {
                    int mid = Add(end == 0 ? a : b); var look = end == 0 ? a - d : b + d;
                    for (int k = 0; k < sides; k++) Tri(sub, mid, ring[end][k], ring[end][(k + 1) % sides], look);
                }
            }

            // a tube along a line of points (closed: the last joins the first)
            public void Tube(int sub, IList<Vector3> pts, float radius, int sides, bool closed)
            {
                int n = pts.Count; if (n < 2) return; var ring = new int[n][]; var centre = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var next = pts[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)]; var prev = pts[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)];
                    var d = (next - prev).normalized; Basis(d, i, out var e1, out var e2); ring[i] = new int[sides]; centre[i] = pts[i];
                    for (int k = 0; k < sides; k++) { float th = k * Mathf.PI * 2f / sides; ring[i][k] = Add(pts[i] + (e1 * Mathf.Cos(th) + e2 * Mathf.Sin(th)) * radius); }
                }
                for (int i = 0; i < (closed ? n : n - 1); i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int j = (i + 1) % n, a0 = ring[i][k], a1 = ring[i][(k + 1) % sides], b0 = ring[j][k], b1 = ring[j][(k + 1) % sides];
                        var look = v[a0] + (v[a0] - centre[i]);
                        Tri(sub, a0, a1, b1, look); Tri(sub, a0, b1, b0, look);
                    }
            }

            static Vector3[] ico0, ico1; static int[] icoT0, icoT1;
            static void Ico()
            {
                if (ico0 != null) return;
                float g = (1f + Mathf.Sqrt(5f)) * .5f;
                var p = new List<Vector3> { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
                for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
                var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
                ico0 = p.ToArray(); icoT0 = f.ToArray();
                var q = new List<Vector3>(p); var cache = new Dictionary<long, int>(); var nf = new List<int>();
                int Mid(int a, int b) { long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a; if (cache.TryGetValue(key, out int m)) return m; q.Add(((q[a] + q[b]) * .5f).normalized); cache[key] = q.Count - 1; return q.Count - 1; }
                for (int i = 0; i < f.Count; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
                ico1 = q.ToArray(); icoT1 = nf.ToArray();
            }

            // a stone: a rounded lump, rough, with a flat foot if `flat` is under 1 (the lowest it may reach, in radii)
            public void Rock(int sub, Vector3 c, Vector3 radii, Quaternion rot, int seed, int level, float rough, float flat)
            {
                Ico(); var dirs = level == 0 ? ico0 : ico1; var tris = level == 0 ? icoT0 : icoT1; int first = v.Count;
                for (int i = 0; i < dirs.Length; i++)
                {
                    var d = dirs[i]; float r = 1f + rough * Noise(seed, i); float y = Mathf.Max(d.y, -flat);
                    Add(c + rot * Vector3.Scale(new Vector3(d.x, y, d.z) * r, radii));
                }
                for (int i = 0; i < tris.Length; i += 3) Tri(sub, first + tris[i], first + tris[i + 1], first + tris[i + 2], c + (v[first + tris[i]] - c) * 2f);
            }

            // a straight prism: a flat outline in the plane of (s, u), run from p0 to p1
            public void Prism(int sub, Vector3 p0, Vector3 p1, Vector3 s, Vector3 u, Vector2[] outline)
            {
                var mid = Vector2.zero; foreach (var o in outline) mid += o; mid /= outline.Length;
                for (int i = 0; i < outline.Length; i++)
                {
                    var a = outline[i]; var b = outline[(i + 1) % outline.Length]; var look = (p0 + p1) * .5f + s * (a.x + (a.x - mid.x)) + u * (a.y + (a.y - mid.y));
                    Quad(sub, p0 + s * a.x + u * a.y, p0 + s * b.x + u * b.y, p1 + s * b.x + u * b.y, p1 + s * a.x + u * a.y, look);
                }
            }
        }

        static readonly Vector2[] RailOutline =
        {
            new Vector2(-.0028f, .0070f), new Vector2(.0028f, .0070f), new Vector2(.0030f, .0060f), new Vector2(.0012f, .0052f), new Vector2(.0011f, .0020f), new Vector2(.0032f, .0014f), new Vector2(.0032f, 0f),
            new Vector2(-.0032f, 0f), new Vector2(-.0032f, .0014f), new Vector2(-.0011f, .0020f), new Vector2(-.0012f, .0052f), new Vector2(-.0030f, .0060f)
        };

        static void Make(Transform home, Vector3 worldFrom, Vector3 worldTo, int gate, Style st, bool dead = false)
        {
            var from = home.InverseTransformPoint(worldFrom); var to = home.InverseTransformPoint(worldTo); to.y = from.y;
            var axis = to - from; float length = axis.magnitude; if (length < .1f) return;
            var t = axis / length; var s = new Vector3(t.z, 0f, -t.x); var u = Vector3.up;
            ways.Add(new Way { home = home, a = from, b = to, gate = gate, dead = dead });

            float hw = Width * .5f, spring = Height - hw; int n = Mathf.Max(6, Mathf.CeilToInt(length / Ring));
            // the cross-section: floor corner, wall, a round roof, wall, floor corner; with the way out from the middle at each point
            var prof = new List<Vector2> { new Vector2(-hw, 0f), new Vector2(-hw, spring * .25f), new Vector2(-hw, spring * .5f), new Vector2(-hw, spring * .75f) };
            var outward = new List<Vector2> { new Vector2(-1f, 0f), new Vector2(-1f, 0f), new Vector2(-1f, 0f), new Vector2(-1f, 0f) };
            for (int k = 0; k <= 22; k++) { float th = Mathf.PI * (1f - k / 22f); prof.Add(new Vector2(hw * Mathf.Cos(th), spring + hw * Mathf.Sin(th))); outward.Add(new Vector2(Mathf.Cos(th), Mathf.Sin(th))); }
            foreach (float f in new[] { .75f, .5f, .25f, 0f }) { prof.Add(new Vector2(hw, spring * f)); outward.Add(new Vector2(1f, 0f)); }
            int R = prof.Count;
            var b = new Builder();

            // ---- the rock: one smooth skin over rings, rough, with slow swells, in patches of three tones
            var rings = new int[n + 1][]; var ringAt = new Vector3[n + 1][];
            for (int i = 0; i <= n; i++)
            {
                var c = from + t * (length * i / n); rings[i] = new int[R]; ringAt[i] = new Vector3[R]; bool end = i == 0 || i == n;
                for (int j = 0; j < R; j++)
                {
                    float push = 0f;
                    if (!end && j > 0 && j < R - 1)
                        push = (Mathf.Sin(i * .31f + j * .9f) * .5f + Mathf.Sin(i * .17f - j * 1.7f + 2f) * .5f) * .0055f + Noise(i, j) * .0028f + Mathf.Sin(i * .11f + j * .6f + 1f) * .003f;
                    var o = outward[j]; var p = c + s * (prof[j].x - o.x * push) + u * (prof[j].y - o.y * push); ringAt[i][j] = p; rings[i][j] = b.Add(p);
                }
            }
            for (int i = 0; i < n; i++)
            {
                var inside = from + t * (length * (i + .5f) / n) + u * (Height * .45f);
                for (int j = 0; j < R - 1; j++)
                {
                    int tone = Mathf.Clamp(Mathf.FloorToInt((Mathf.Sin(i * .21f + j * .5f) * .5f + Mathf.Sin(i * .13f - j * .9f) * .5f + 1f) * 1.5f), 0, 2);
                    b.Tri(tone, rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], inside); b.Tri(tone, rings[i][j], rings[i + 1][j + 1], rings[i + 1][j], inside);
                }
            }
            // the dark discs closing each end (the way goes on into the dark), seen from inside; their own points, so the rim stays crisp
            // (a way through a door gets them as a part of their own, left out while the camera is inside: its mouths then look out on the rooms)
            var ends = gate == 0 ? b : new Builder();
            foreach (int endAt in new[] { 0, n })
            {
                var c = from + t * (length * endAt / n); var look = endAt == 0 ? c + t : c - t; int mid = ends.Add(c + u * (Height * .4f)); var rim = new int[R];
                for (int j = 0; j < R; j++) rim[j] = ends.Add(c + (ringAt[endAt][j] - c) * 1.18f);   // a little wider than the rock, so no gap shows round the stones
                for (int j = 0; j < R; j++) ends.Tri(Dim, mid, rim[j], rim[(j + 1) % R], look);       // all the way round, the floor line too
            }
            // outcrops: stones half sunk in the wall and roof, and a few hanging points
            for (int k = 0; k < Mathf.CeilToInt(length * 22f); k++)
            {
                int i = 1 + Mathf.FloorToInt((Noise(k, 41) * .5f + .5f) * (n - 2)), j = 3 + Mathf.FloorToInt((Noise(k, 43) * .5f + .5f) * (R - 6));
                var o = outward[j]; var at = ringAt[i][j]; float size = .007f + (Noise(k, 47) * .5f + .5f) * .009f;
                var inward = -(s * o.x + u * o.y);
                b.Rock(k % 3, at + inward * size * .25f, new Vector3(size, size * .75f, size * 1.2f), Quaternion.LookRotation(t, inward) * Quaternion.Euler(Noise(k, 5) * 40f, Noise(k, 7) * 60f, Noise(k, 9) * 40f), k, 1, .3f, 1f);
            }
            for (int k = 0; k < Mathf.CeilToInt(length * 7f); k++)
            {
                float d = (Noise(k, 51) * .5f + .5f) * (length - .06f) + .03f, across = Noise(k, 53) * hw * .7f; var top = from + t * d + s * across + u * (spring + Mathf.Sqrt(Mathf.Max(0f, hw * hw - across * across)) - .002f);
                float drop = .012f + (Noise(k, 55) * .5f + .5f) * .014f;
                b.Log(RockA + k % 3, top, top - u * drop, .0055f, .0006f, 7, 3, .18f, 100 + k, .0015f, false);
            }

            // ---- the floor: a bumpy skin of earth, with gravel on it
            int cols = 10; var floorAt = new int[n + 1][];
            for (int i = 0; i <= n; i++)
            {
                floorAt[i] = new int[cols + 1];
                for (int j = 0; j <= cols; j++)
                {
                    float x = Mathf.Lerp(-hw, hw, j / (float)cols); float bump = (i == 0 || i == n) ? 0f : (Mathf.Sin(i * .4f + j * 1.1f) * .0012f + Noise(i, j + 60) * .0014f + Mathf.Abs(x) / hw * .0025f);
                    floorAt[i][j] = b.Add(from + t * (length * i / n) + s * x + u * (.0015f + bump));
                }
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < cols; j++) { b.Tri(Dirt, floorAt[i][j], floorAt[i][j + 1], floorAt[i + 1][j + 1], from + u * 1f); b.Tri(Dirt, floorAt[i][j], floorAt[i + 1][j + 1], floorAt[i + 1][j], from + u * 1f); }
            for (int k = 0; k < Mathf.CeilToInt(length * 48f); k++)
            {
                float along = (Noise(k, 3) * .5f + .5f) * length, across = Noise(k, 9) * (hw - .014f), size = .0028f + (Noise(k, 5) * .5f + .5f) * .0055f;
                bool big = k % 6 == 0; if (big) { across = (across < 0f ? -1f : 1f) * (hw - .018f); size *= 2.1f; }
                b.Rock(RockA + k % 3, from + t * along + s * across + u * size * .3f, new Vector3(size, size * .7f, size * 1.15f), Quaternion.Euler(0f, Noise(k, 11) * 90f, 0f), k + 200, big ? 1 : 0, .3f, .3f);
            }

            // ---- a track: two rails, and round sleepers laid across, half sunk
            foreach (float side in new[] { -.03f, .03f }) b.Prism(Iron, from + t * .004f + s * side + u * .0025f, to - t * .004f + s * side + u * .0025f, s, u, RailOutline);
            for (float d = .02f; d < length - .01f; d += .056f)
            {
                int seed = Mathf.RoundToInt(d * 1000f);
                b.Log(TimberDark, from + t * d - s * (.046f + Noise(seed, 1) * .004f) + u * .0042f, from + t * d + s * (.046f + Noise(seed, 2) * .004f) + u * .0042f, .0042f, .0042f, 7, 3, .16f, seed, .0008f, true);
                foreach (float side in new[] { -.03f, .03f }) b.Log(Iron, from + t * d + s * side + u * .0062f, from + t * d + s * side + u * .0072f, .0016f, .0016f, 6, 1, 0f, seed, 0f, true);       // a spike
            }

            // ---- timber frames of round logs, with braces and iron bands; a lantern on some of them
            int lamps = 0; var frames = new List<Vector3>(); float step = length < .5f ? length / 2.5f : .17f;
            for (float d = step * .6f; d < length - .04f; d += step)
            {
                var c = from + t * d; frames.Add(c); int seed = Mathf.RoundToInt(d * 1000f) + 300; int wood = frames.Count % 2 == 0 ? Timber : TimberDark;
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = c + s * side * (hw - .007f); var head = foot + u * (spring + .002f);
                    b.Log(wood, foot, head, .0060f, .0049f, 9, 4, .09f, seed + (int)side, .0022f, true);
                    b.Log(Iron, foot + u * .004f, foot + u * .0095f, .0069f, .0069f, 10, 1, 0f, seed, 0f, true);                      // a band at the foot
                    b.Rock(RockA + (frames.Count % 3), foot + u * .002f, new Vector3(.011f, .005f, .012f), Quaternion.Euler(0f, Noise(seed, 3) * 70f, 0f), seed, 1, .25f, .35f);   // a footing stone
                    b.Log(wood, foot + u * (spring * .72f), c + s * side * (hw - .034f) + u * (spring + .004f), .0033f, .0029f, 6, 2, .12f, seed + 5, .0012f, true);      // a brace
                }
                var beamA = c - s * (hw - .001f) + u * (spring + .0075f); var beamB = c + s * (hw - .001f) + u * (spring + .0075f);
                b.Log(wood, beamA, beamB, .0056f, .0056f, 9, 6, .1f, seed + 9, .0028f, true);                                     // the cap beam
                b.Log(Iron, beamA + s * .006f, beamA + s * .0105f, .0066f, .0066f, 10, 1, 0f, seed, 0f, true); b.Log(Iron, beamB - s * .006f, beamB - s * .0105f, .0066f, .0066f, 10, 1, 0f, seed, 0f, true);
                b.Log(wood, c - s * (hw - .012f) + u * (spring * .55f), c + s * (hw - .012f) + u * (spring * .55f), .0032f, .0032f, 6, 4, .1f, seed + 13, .0018f, true);    // a tie
                b.Rock(wood, c + s * Noise(seed, 21) * .05f + u * (spring + .0045f), new Vector3(.0042f, .0035f, .0042f), Quaternion.Euler(0f, 40f, 0f), seed, 0, .3f, 1f);        // a knot
                if (lamps < 5 && (frames.Count % 2 == 1 || length < .5f))
                {
                    var hang = c + u * (spring - .026f);
                    var ringPts = new List<Vector3>(); for (int k = 0; k < 10; k++) { float th = k * Mathf.PI * 2f / 10f; ringPts.Add(hang + u * (.0185f + Mathf.Sin(th) * .0032f) + s * Mathf.Cos(th) * .0032f); }
                    b.Tube(Iron, ringPts, .0007f, 5, true);                                                                      // the ring it hangs from
                    b.Log(Iron, c + u * (spring + .001f), hang + u * .0155f, .0007f, .0007f, 5, 1, 0f, seed, 0f, false);        // a chain
                    b.Log(Iron, hang + u * .0095f, hang + u * .0160f, .0088f, .0016f, 10, 1, 0f, seed, 0f, true);              // the cap
                    b.Log(Iron, hang - u * .0105f, hang - u * .0085f, .0070f, .0070f, 10, 1, 0f, seed, 0f, true);              // the foot
                    b.Log(Glass, hang - u * .0085f, hang + u * .0095f, .0056f, .0053f, 10, 1, 0f, seed, 0f, true);              // the glow
                    for (int k = 0; k < 4; k++) { float th = k * Mathf.PI * .5f + .4f; var off = s * Mathf.Cos(th) * .0062f + t * Mathf.Sin(th) * .0062f; b.Log(Iron, hang - u * .0085f + off, hang + u * .0095f + off, .0007f, .0007f, 4, 1, 0f, seed, 0f, false); }
                    var glow = new GameObject("Lantern_Light") { layer = home.gameObject.layer }; glow.transform.SetParent(home, false); glow.transform.localPosition = hang;
                    var l = glow.AddComponent<Light>(); l.type = LightType.Point; l.range = .5f; l.intensity = .03f; l.color = new Color(1f, .74f, .45f); l.shadows = LightShadows.None;
                    lamps++;
                }
            }
            // a cable along the right wall, sagging between small insulators
            if (frames.Count > 1)
            {
                var line = new List<Vector3>();
                for (int k = 0; k + 1 < frames.Count; k++)
                {
                    var p0 = frames[k] + s * (hw - .006f) + u * spring * .72f; var p1 = frames[k + 1] + s * (hw - .006f) + u * spring * .72f;
                    for (int q = 0; q < 6; q++) { float f = q / 6f; line.Add(Vector3.Lerp(p0, p1, f) - u * (Mathf.Sin(f * Mathf.PI) * .006f)); }
                    b.Log(Iron, p0 + s * .0045f, p0 - s * .0005f, .0022f, .0018f, 6, 1, 0f, k, 0f, true);                       // an insulator
                }
                line.Add(frames[frames.Count - 1] + s * (hw - .006f) + u * spring * .72f);
                b.Tube(Iron, line, .0013f, 5, false);
            }

            var mesh = new Mesh { name = TunnelName, subMeshCount = Subs };
            mesh.SetVertices(b.v); for (int i = 0; i < Subs; i++) mesh.SetTriangles(b.t[i], i);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(TunnelName) { layer = home.gameObject.layer }; go.transform.SetParent(home, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = go.AddComponent<MeshRenderer>(); shown.sharedMaterials = new[] { st.rock[0], st.rock[1], st.rock[2], st.dirt, st.timber, st.timberDark, st.iron, st.lantern, st.dark }; shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (ends != b)
            {
                var disc = new Mesh { name = "Mouse_Way_End" }; disc.SetVertices(ends.v); disc.SetTriangles(ends.t[Dim], 0); disc.RecalculateNormals(); disc.RecalculateBounds();
                var end = new GameObject("Mouse_Way_End") { layer = go.layer }; end.transform.SetParent(home, false);
                end.AddComponent<MeshFilter>().sharedMesh = disc;
                var back = end.AddComponent<MeshRenderer>(); back.sharedMaterial = st.dark; back.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Debug.Log($"MOUSEWAY {home.name} length {length:F2} rings {n} verts {b.v.Count} lanterns {lamps} gate {gate} windows {(st.mark != null)} from {from:F3} to {to:F3}");
        }

        // the way as a segment in the vehicle's frame, with its length and direction
        static bool Frame(Way w, Transform frame, out Vector3 a, out Vector3 t, out float length)
        {
            a = t = Vector3.zero; length = 0f;
            if (w.home == null || frame == null || (w.gate != 0 && (Gate == null || !Gate(w.gate)))) return false;
            a = frame.InverseTransformPoint(w.home.TransformPoint(w.a)); var b = frame.InverseTransformPoint(w.home.TransformPoint(w.b));
            var d = b - a; d.y = 0f; length = d.magnitude; if (length < .05f) return false;
            t = d / length; return true;
        }

        // how far along the way `eye` is, and how far off its axis (level distances)
        static void Where(Vector3 a, Vector3 t, Vector3 eye, out float along, out float across)
        {
            var rel = eye - a; rel.y = 0f; along = Vector3.Dot(rel, t); across = Mathf.Abs(rel.x * t.z - rel.z * t.x);
        }

        // whether a mouse with its eye at `eye` (vehicle frame) is in one of the ways, narrow enough to be let through the walls
        public static bool Holds(Transform frame, Vector3 eye)
        {
            if (eye.y > Roof + .005f) return false;
            foreach (var w in ways)
            {
                if (!Frame(w, frame, out var a, out var t, out float length)) continue;
                Where(a, t, eye, out float along, out float across);
                if (along >= -Reach && along <= length + (w.dead ? 0f : Reach) && across <= Lean) return true;
            }
            return false;
        }

        // the closed end of a dead-end way (a counter, a rack): the rock behind the cap is solid, however open the floor is on the other side
        public static bool Seals(Transform frame, Vector3 eye)
        {
            if (eye.y > Roof + .05f) return false;
            foreach (var w in ways)
            {
                if (!w.dead || !Frame(w, frame, out var a, out var t, out float length)) continue;
                Where(a, t, eye, out float along, out float across);
                if (along > length - .04f && along < length + .5f && across < .25f) return true;
            }
            return false;
        }

        // the roof of the way: the mouse must keep its head low once it is in it
        public static float Ceiling(Transform frame, Vector3 eye, float otherwise)
        {
            foreach (var w in ways)
            {
                if (!Frame(w, frame, out var a, out var t, out float length)) continue;
                Where(a, t, eye, out float along, out float across);
                if (along >= -Reach - .05f && along <= length + (w.dead ? 0f : Reach + .05f) && across <= Lean + .02f) return Mathf.Min(otherwise, Roof);
            }
            return otherwise;
        }

        // coming up to an opening a little off its middle, a mouse is drawn into line with it
        public static Vector3 Funnel(Transform frame, Vector3 eye, Vector3 move)
        {
            if (eye.y > Roof + .02f) return eye;
            move.y = 0f; float step = move.magnitude; if (step < 1e-6f) return eye;
            foreach (var w in ways)
            {
                if (!Frame(w, frame, out var a, out var t, out float length)) continue;
                Where(a, t, eye, out float along, out float across);
                float heading = Vector3.Dot(move, t);
                bool atStart = along > -.3f && along < .1f && heading > 0f, atEnd = along > length - .1f && along < length + .3f && heading < 0f;
                if (!(atStart || atEnd) || across >= .14f || across < 1e-4f) continue;
                var rel = eye - a; rel.y = 0f; var off = rel - t * along;          // the sideways offset, level
                return eye - off.normalized * Mathf.Min(across, step * .9f);
            }
            return eye;
        }
    }
}

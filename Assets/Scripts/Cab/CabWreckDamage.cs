using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    // What a crash does to the cars, and how it is all put back: panels crumple in round each hard blow (over a few frames, so it is
    // seen to give), windows burst into shards, small outside fittings are torn off, and the track throws up ballast and bits of
    // sleeper. Meshes are copied before they are bent; nothing of the project's assets is changed.
    public sealed class CabWreckDamage
    {
        const int MaxShards = 240, MaxParts = 36, MaxStones = 170, MaxDents = 22;
        const float GiveSeconds = .16f;

        struct Dent { public Vector3 point, inward; public float depth, radius, age; }

        sealed class Panel
        {
            public MeshFilter filter; public Mesh original, copy; public Vector3[] rest, inCar, shown;
            public Matrix4x4 fromCar; public readonly List<int> dents = new List<int>();
        }

        sealed class Body
        {
            public CabWreckPhysics.Car car; public readonly List<Dent> dents = new List<Dent>();
            public readonly Dictionary<MeshFilter, Panel> panels = new Dictionary<MeshFilter, Panel>();
        }

        struct Torn { public Transform part, parent; public int sibling; public Vector3 position, scale; public Quaternion turn; public List<Collider> silenced; public Rigidbody body; public BoxCollider box; }

        readonly List<Body> bodies = new List<Body>();
        readonly List<Renderer> broken = new List<Renderer>();
        readonly List<Torn> torn = new List<Torn>();
        readonly List<GameObject> made = new List<GameObject>();
        readonly List<Object> assets = new List<Object>();
        List<Collider> hulls = new List<Collider>();
        Scene scene; Material glass, stone, timber; Mesh shard, rock, plank; int shards, stones;

        public int Dents { get; private set; }
        public int Windows => broken.Count;
        public int Parts => torn.Count;

        public void Begin(Scene physics, List<CabWreckPhysics.Car> cars, List<Collider> carHulls, Material like)
        {
            scene = physics; hulls = carHulls; bodies.Clear(); shards = stones = 0; Dents = 0;
            foreach (var car in cars) bodies.Add(new Body { car = car });
            if (shard != null) return;
            Material Tint(string name, Color colour, bool clear)
            {
                var m = clear ? new Material(Shader.Find("Sprites/Default")) : new Material(like);
                m.name = name; m.color = colour;
                if (!clear) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .1f); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f); }
                assets.Add(m); return m;
            }
            glass = Tint("Wreck_Glass", new Color(.82f, .95f, 1f, .62f), true);
            stone = Tint("Wreck_Stone", new Color(.46f, .43f, .39f), false);
            timber = Tint("Wreck_Timber", new Color(.33f, .22f, .14f), false);
            Mesh Solid(string name, Vector3[] at, int[] tris)
            {
                // flat facets: every face gets its own corners
                var v = new Vector3[tris.Length]; var t = new int[tris.Length];
                for (int i = 0; i < tris.Length; i++) { v[i] = at[tris[i]]; t[i] = i; }
                var m = new Mesh { name = name }; m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds(); assets.Add(m); return m;
            }
            shard = Solid("Shard", new[] { new Vector3(-.5f, -.4f, 0f), new Vector3(.55f, -.25f, 0f), new Vector3(-.05f, .6f, 0f) }, new[] { 0, 1, 2, 0, 2, 1 });
            rock = Solid("Rock", new[] { new Vector3(0f, .55f, .05f), new Vector3(-.5f, -.3f, -.35f), new Vector3(.5f, -.25f, -.3f), new Vector3(.05f, -.35f, .55f) }, new[] { 0, 2, 1, 0, 3, 2, 0, 1, 3, 1, 2, 3 });
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); plank = cube.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(cube);
        }

        GameObject Piece(string name, Mesh mesh, Material material, Vector3 at, Quaternion turn, Vector3 size, float mass, Vector3 velocity, Vector3 spin)
        {
            var go = new GameObject(name); SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, turn); go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off;
            var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(1f, 1f, mesh == shard ? .08f : 1f);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = mass; rb.linearVelocity = velocity; rb.angularVelocity = spin; rb.maxDepenetrationVelocity = 1.5f;
            foreach (var hull in hulls) if (hull != null) Physics.IgnoreCollision(box, hull);
            made.Add(go); return go;
        }

        // ballast stones and the odd length of sleeper, kicked up where steel ploughs the track
        public void Kick(Vector3 at, Vector3 along)
        {
            if (stones >= MaxStones) return;
            stones++;
            bool wood = Random.value < .12f;
            var size = wood ? new Vector3(Random.Range(.35f, .9f), .12f, .2f) : Vector3.one * Random.Range(.07f, .2f);
            var velocity = along * Random.Range(.25f, .8f) + Random.insideUnitSphere * 3f + Vector3.up * Random.Range(1.5f, 5.5f);
            Piece(wood ? "Splinter" : "Stone", wood ? plank : rock, wood ? timber : stone, at + Vector3.up * .25f + Random.insideUnitSphere * .2f, Random.rotation, size, wood ? 8f : 1.5f, velocity, Random.insideUnitSphere * 12f);
        }

        // a hard blow at `point`, pushing along `inward`; jolt = the change of speed it gave the car (m/s)
        public void Hit(CabWreckPhysics.Car car, Vector3 point, Vector3 inward, float jolt)
        {
            var body = bodies.Find(b => b.car == car);
            if (body == null || car.body == null || Dents >= MaxDents) return;
            var root = car.body;
            var local = root.InverseTransformPoint(point);
            // the same spot keeps being touched while it slides: one dent there is enough
            foreach (var d in body.dents) if ((d.point - local).sqrMagnitude < 2.2f) return;
            // the physics boxes reach a little outside the skin: bring the centre of the dent in towards the car's axis
            var axis = root.InverseTransformPoint(car.proxy.position + car.proxy.rotation * new Vector3(0f, 1.9f, Vector3.Dot(point - car.proxy.position, car.proxy.rotation * Vector3.forward)));
            local = Vector3.Lerp(local, axis, .12f);
            var dent = new Dent { point = local, inward = root.InverseTransformDirection(inward).normalized, depth = Mathf.Clamp(.07f + jolt * .09f, .08f, .45f), radius = Mathf.Clamp(1.1f + jolt * .35f, 1.2f, 2.6f) };
            body.dents.Add(dent); Dents++;
            int index = body.dents.Count - 1; var centre = root.TransformPoint(local);
            var near = new Bounds(centre, Vector3.one * dent.radius * 2f);

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || !r.bounds.Intersects(near) || r.bounds.SqrDistance(centre) > dent.radius * dent.radius) continue;
                var material = r.sharedMaterial; var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (IsGlass(material)) { if (jolt > .45f) Shatter(r, car, inward, jolt); continue; }
                float largest = Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z);
                var where = root.InverseTransformPoint(r.bounds.center);
                bool outside = Mathf.Abs(where.x) > 1.38f || where.y > 2.35f || where.y < -.15f;     // proud of the sides, on the roof, under the floor
                if (outside && largest > .12f && largest < 1.5f && torn.Count < MaxParts && jolt > .8f && r.bounds.SqrDistance(centre) < dent.radius * dent.radius * .5f && Random.value < .08f + jolt * .1f && Tear(r.transform, car, inward)) continue;
                Bend(body, filter, index);
            }
        }

        static bool IsGlass(Material m) => m != null && m.renderQueue > 2500 && (m.name.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0 || m.name.IndexOf("Window", System.StringComparison.OrdinalIgnoreCase) >= 0);

        void Shatter(Renderer pane, CabWreckPhysics.Car car, Vector3 inward, float jolt)
        {
            if (broken.Contains(pane)) return;
            pane.enabled = false; broken.Add(pane);
            var b = pane.bounds; int count = Mathf.Min(MaxShards - shards, Mathf.Clamp((int)(b.size.magnitude * 14f), 6, 28));
            var carried = car.proxy.GetPointVelocity(b.center);
            for (int i = 0; i < count; i++)
            {
                shards++;
                var at = b.center + Vector3.Scale(b.extents, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)));
                var velocity = carried * Random.Range(.6f, 1f) - inward * Random.Range(.3f, 2.5f + jolt) + Random.insideUnitSphere * 1.8f;
                Piece("Shard", shard, glass, at, Random.rotation, new Vector3(1f, 1f, 1f) * Random.Range(.05f, .17f), .2f, velocity, Random.insideUnitSphere * 18f);
            }
            CabFeel.Sound(CabNoise.Tick, b.center, 1f); CabFeel.Sound(CabNoise.Click, b.center, 1f);
        }

        bool Tear(Transform part, CabWreckPhysics.Car car, Vector3 inward)
        {
            if (part == car.body || part.GetComponentInChildren<MonoBehaviour>(true) != null || torn.Exists(t => part.IsChildOf(t.part) || t.part.IsChildOf(part))) return false;
            var filter = part.GetComponent<MeshFilter>(); if (filter == null) return false;
            var t = new Torn { part = part, parent = part.parent, sibling = part.GetSiblingIndex(), position = part.localPosition, turn = part.localRotation, scale = part.localScale, silenced = new List<Collider>() };
            foreach (var c in part.GetComponentsInChildren<Collider>(true)) if (c.enabled) { c.enabled = false; t.silenced.Add(c); }
            var velocity = car.proxy.GetPointVelocity(part.position) - inward * Random.Range(.5f, 3f) + Vector3.up * Random.Range(1f, 4f) + Random.insideUnitSphere * 1.5f;
            part.SetParent(null, true); SceneManager.MoveGameObjectToScene(part.gameObject, scene);
            t.box = part.gameObject.AddComponent<BoxCollider>(); t.box.center = filter.sharedMesh.bounds.center; t.box.size = filter.sharedMesh.bounds.size;
            foreach (var hull in hulls) if (hull != null) Physics.IgnoreCollision(t.box, hull);
            t.body = part.gameObject.AddComponent<Rigidbody>(); t.body.mass = 30f; t.body.linearVelocity = velocity; t.body.angularVelocity = Random.insideUnitSphere * 8f; t.body.maxDepenetrationVelocity = 1.5f;
            torn.Add(t); return true;
        }

        void Bend(Body body, MeshFilter filter, int dent)
        {
            if (!body.panels.TryGetValue(filter, out var panel))
            {
                var source = filter.sharedMesh;
                if (!source.isReadable || source.vertexCount > 120000) return;
                for (int s = 0; s < source.subMeshCount; s++) if (source.GetTopology(s) != MeshTopology.Triangles) return;
                var size = Vector3.Scale(source.bounds.size, filter.transform.lossyScale);
                float largest = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                // a flat slab has only its corners to move: give it more of them first
                int times = largest < .6f || source.vertexCount > 3000 ? 0 : source.vertexCount < 400 ? largest > 3f ? 4 : 3 : 1;
                var copy = Finer(source, times); assets.Add(copy);
                var toCar = body.car.body.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                panel = new Panel { filter = filter, original = source, copy = copy, rest = copy.vertices, fromCar = toCar.inverse };
                panel.inCar = new Vector3[panel.rest.Length]; panel.shown = new Vector3[panel.rest.Length];
                for (int i = 0; i < panel.rest.Length; i++) panel.inCar[i] = toCar.MultiplyPoint3x4(panel.rest[i]);
                filter.sharedMesh = copy; body.panels[filter] = panel;
            }
            panel.dents.Add(dent);
        }

        // every triangle into four, `times` over
        static Mesh Finer(Mesh source, int times)
        {
            var mesh = Object.Instantiate(source); mesh.name = source.name + " (bent)"; mesh.indexFormat = IndexFormat.UInt32;
            if (times == 0) return mesh;
            var v = new List<Vector3>(source.vertices); var n = new List<Vector3>(source.normals); var uv = new List<Vector2>(source.uv);
            var subs = new List<int[]>(); for (int s = 0; s < source.subMeshCount; s++) subs.Add(source.GetTriangles(s));
            for (int pass = 0; pass < times; pass++)
            {
                var mids = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mids.TryGetValue(key, out int m)) return m;
                    m = v.Count; v.Add((v[a] + v[b]) * .5f);
                    if (n.Count > 0) n.Add((n[a] + n[b]).normalized);
                    if (uv.Count > 0) uv.Add((uv[a] + uv[b]) * .5f);
                    return mids[key] = m;
                }
                for (int s = 0; s < subs.Count; s++)
                {
                    var t = subs[s]; var fine = new int[t.Length * 4];
                    for (int i = 0, o = 0; i < t.Length; i += 3)
                    {
                        int a = t[i], b = t[i + 1], c = t[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                        fine[o++] = a; fine[o++] = ab; fine[o++] = ca; fine[o++] = ab; fine[o++] = b; fine[o++] = bc;
                        fine[o++] = ca; fine[o++] = bc; fine[o++] = c; fine[o++] = ab; fine[o++] = bc; fine[o++] = ca;
                    }
                    subs[s] = fine;
                }
            }
            mesh.Clear(); mesh.indexFormat = IndexFormat.UInt32; mesh.SetVertices(v); if (n.Count == v.Count) mesh.SetNormals(n); if (uv.Count == v.Count) mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        // crumpling goes on for a moment after each blow
        public void Advance(float dt)
        {
            foreach (var body in bodies)
            {
                bool any = false;
                for (int i = 0; i < body.dents.Count; i++)
                {
                    var d = body.dents[i]; if (d.age >= GiveSeconds) continue;
                    d.age += Mathf.Max(dt, 1e-4f); body.dents[i] = d; any = true;
                }
                if (!any) continue;
                foreach (var panel in body.panels.Values)
                {
                    if (panel.filter == null || !panel.dents.Exists(i => body.dents[i].age < GiveSeconds + dt)) continue;
                    for (int k = 0; k < panel.rest.Length; k++)
                    {
                        var p = panel.inCar[k]; var move = Vector3.zero;
                        foreach (int i in panel.dents)
                        {
                            var d = body.dents[i]; float far = (p - d.point).sqrMagnitude; if (far >= d.radius * d.radius) continue;
                            float f = 1f - Mathf.Sqrt(far) / d.radius; f = f * f * (3f - 2f * f);
                            // folds and creases: the same for every mesh at the same spot, so neighbouring parts stay together
                            float fold = Mathf.PerlinNoise(p.x * 2.3f + p.y * 1.1f + i, p.z * 2.3f - p.y * 1.7f) - .5f;
                            var side = new Vector3(Mathf.PerlinNoise(p.y * 3.1f, p.z * 3.1f) - .5f, Mathf.PerlinNoise(p.z * 3.1f, p.x * 3.1f) - .5f, Mathf.PerlinNoise(p.x * 3.1f, p.y * 3.1f) - .5f);
                            move += (d.inward * (d.depth * (1f + 1.5f * fold)) + side * (d.depth * .45f)) * (f * Mathf.Clamp01(d.age / GiveSeconds));
                        }
                        panel.shown[k] = panel.rest[k] + panel.fromCar.MultiplyVector(move);
                    }
                    panel.copy.vertices = panel.shown; panel.copy.RecalculateNormals(); panel.copy.RecalculateBounds();
                }
            }
        }

        public void Restore()
        {
            foreach (var body in bodies)
                foreach (var panel in body.panels.Values) if (panel.filter != null) panel.filter.sharedMesh = panel.original;
            bodies.Clear();
            foreach (var pane in broken) if (pane != null) pane.enabled = true;
            broken.Clear();
            foreach (var t in torn)
            {
                if (t.part == null) continue;
                Object.DestroyImmediate(t.body); Object.DestroyImmediate(t.box);
                // home again (leaving the physics scene before it is unloaded)
                SceneManager.MoveGameObjectToScene(t.part.gameObject, SceneManager.GetActiveScene());
                t.part.SetParent(t.parent, false); t.part.SetSiblingIndex(t.sibling);
                t.part.localPosition = t.position; t.part.localRotation = t.turn; t.part.localScale = t.scale;
                foreach (var c in t.silenced) if (c != null) c.enabled = true;
            }
            torn.Clear();
            Release();
        }

        // the train itself is going away: nothing is moved home (torn parts go with the physics scene), only what was made is freed
        public void Discard()
        {
            foreach (var body in bodies)
                foreach (var panel in body.panels.Values) if (panel.filter != null) panel.filter.sharedMesh = panel.original;
            bodies.Clear(); broken.Clear(); torn.Clear();
            Release();
        }

        void Release()
        {
            foreach (var go in made) if (go != null) Object.Destroy(go);
            made.Clear();
            foreach (var a in assets) if (a != null && a != plank) Object.Destroy(a);
            assets.Clear(); shard = rock = plank = null; Dents = 0;
        }
    }
}

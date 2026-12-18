#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static RailwayRenaissance.World.VillageDraft.WufengRouteLayout;

namespace RailwayRenaissance.World.VillageDraft
{
    // Lives for one Play session only. WufengSite scans these readable meshes before distributing terrain detail.
    public sealed class WufengVillageRoute : MonoBehaviour
    {
        public const string RootName = "Wufeng_Village_Walk_Draft";
        const string SessionKey = "RailwayRenaissance.Wufeng.VillageWalk.EditorOptIn.v1";
        public static bool EnabledForSession
        {
            get => SessionState.GetBool(SessionKey, false);
            set => SessionState.SetBool(SessionKey, value);
        }

        public RailwayCorridorAlignment Alignment { get; private set; }
        public MeshCollider Surface { get; private set; }
        public BoxCollider Crossing { get; private set; }
        Mesh surfaceMesh, skirtMesh;
        Texture2D laneStones;
        const float TileMetres = 8f;

        public static Vector3 World(RailwayCorridorAlignment alignment, Point p)
        {
            var sample = alignment.SampleAt(p.S);
            var at = sample.Position + sample.Right * p.R;
            at.y = p.Y;
            return at;
        }

        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException("Wufeng route: " + reason);
        }

        // No mutation until the current street, its six-step exit, and the real road slab agree with the survey.
        public static void Install(Scene scene)
        {
            if (!Application.isPlaying || !EnabledForSession || scene.name != "WufengCorridor_V1" || !scene.isLoaded) return;
            GameObject root = null;
            try
            {
                Transform street = null;
                RailwayCorridorAlignment alignment = null;
                BoxCollider slab = null;
                foreach (var obj in scene.GetRootGameObjects())
                {
                    if (obj.name == RootName)
                    {
                        Require(obj.GetComponent<WufengVillageRoute>() != null, "root name already in use.");
                        return;
                    }
                    if (obj.name == "WufengStationStreet" || obj.name == "WufengStationStreet(Clone)")
                    {
                        Require(street == null, "ambiguous station street.");
                        street = obj.transform;
                    }
                    foreach (var a in obj.GetComponentsInChildren<RailwayCorridorAlignment>(true))
                    {
                        Require(alignment == null, "ambiguous corridor alignment.");
                        alignment = a;
                    }
                    foreach (var box in obj.GetComponentsInChildren<BoxCollider>(true))
                    {
                        if (box.name != "Crossing_Road_Slab") continue;
                        Require(slab == null, "ambiguous village road slab.");
                        slab = box;
                    }
                }
                Require(alignment && street && slab, "no matching live street / alignment / road. Check the working branch.");
                var materials = ValidateBase(alignment, street, slab);
                var plan = Build();
                root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                var route = root.AddComponent<WufengVillageRoute>();
                route.Alignment = alignment;
                route.Crossing = slab;
                route.BuildSurface(plan, materials.paving, materials.stone);
                route.Guards(materials.stone);
                foreach (var dock in Docks)
                {
                    Point side = At(dock.s).Inside;
                    var t = route.Child(dock.name);
                    t.SetPositionAndRotation(World(alignment, side),
                        Quaternion.LookRotation(-alignment.SampleAt(dock.s).Right, Vector3.up));
                }
                route.Child("WF_Join_032").position = World(alignment, new Point(33.5f, 18.7f, Path[1].C.Y));
                Debug.Log("[WF_ROUTE] Installed for Play Mode only. Run Check in Play Mode after terrain preparation.");
            }
            catch (Exception ex)
            {
                if (root)
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    root.SetActive(false);
                    Destroy(root);
                }
                // A missing or changed base must not abort the normal station initialization.
                Debug.LogError("[WF_ROUTE] Skipped. " + ex.Message);
            }
        }

        static (Material paving, Material stone) ValidateBase(RailwayCorridorAlignment a, Transform street, BoxCollider slab)
        {
            Require(street.gameObject.activeInHierarchy && slab.enabled && !slab.isTrigger &&
                    slab.gameObject.activeInHierarchy, "inactive road or street.");
            Require(Math.Abs(a.CrossingWufengS - 185.0) < .001 && a.RangeStart <= -2 && a.RangeEnd >= 185,
                "crossing or alignment range changed.");
            var zero = a.SampleAt(0);
            for (int s = -2; s <= 185; s++)
            {
                var sample = a.SampleAt(s);
                Require(Vector3.Distance(sample.Position, zero.Position + s * zero.Forward) < .01f &&
                        Vector3.Dot(sample.Right, zero.Right) > .99999f, "station alignment no longer straight.");
            }

            bool Near(Vector3 pos, float s, float r, float y)
                => Vector3.Distance(pos, World(a, new Point(s, r, y))) < .004f;
            Require(Near(street.position, -2, 17, Approach[0].C.Y) &&
                    Vector3.Dot(street.right, zero.Forward) > .99999f &&
                    Vector3.Dot(street.forward, zero.Right) > .99999f &&
                    Vector3.Distance(street.lossyScale, Vector3.one) < .0001f, "street transform changed.");

            Material Check(string name, float s, float r, float top, float length, float width)
            {
                foreach (Transform t in street)
                {
                    if (t.name != name || !t.TryGetComponent<BoxCollider>(out var col) ||
                        !col.enabled || col.isTrigger || !t.gameObject.activeInHierarchy) continue;
                    var p = t.TransformPoint(col.center + Vector3.up * (col.size.y * .5f));
                    if (!Near(p, s, r, top)) continue;
                    Require(Vector3.Distance(t.TransformVector(Vector3.right * col.size.x), zero.Forward * length) < .004f &&
                            Vector3.Distance(t.TransformVector(Vector3.forward * col.size.z), zero.Right * width) < .004f,
                            name + " footprint changed.");
                    var mat = t.GetComponent<Renderer>().sharedMaterial;
                    Require(mat != null, "missing " + name + " material.");
                    return mat;
                }
                throw new InvalidOperationException("Missing " + name + " at S=" + s + ", R=" + r);
            }
            Check("PaverA", -2, 17, Approach[2].C.Y, 33, 4.4f);
            Check("PaverB", 9, 10.02f, Approach[1].C.Y, 3.3f, 7.27f);
            Check("PaverB", -2, 14.17f, Approach[4].C.Y, 33, 1.26f);
            var paving = Check("PaverB", -2, 19.83f, Approach[4].C.Y, 33, 1.26f);
            var stone = Check("Granite_Masonry", -2, 17.5f, Approach[0].C.Y - .03f, 33, 6);
            for (int i = 0; i < 6; ++i)
                Check("PaverA", 14.75f + .5f * i, 17, Approach[0].C.Y + .005f - .145f * i, .5f, 4.4f);
            var road = slab.transform;
            var edge = road.TransformPoint(slab.center + new Vector3(0, slab.size.y, slab.size.z) * .5f);
            Require(Near(edge, 182.3f, 0f, Path[Path.Length - 1].C.Y) &&
                    Vector3.Distance(road.TransformVector(Vector3.right * slab.size.x), zero.Right * 52f) < .004f &&
                    Vector3.Distance(road.TransformVector(Vector3.forward * slab.size.z), -zero.Forward * 5.4f) < .004f,
                    "road edge or elevation changed.");
            return (paving, stone);
        }

        Transform Child(string label)
        {
            var t = new GameObject(label).transform;
            t.SetParent(transform, false);
            return t;
        }

        void BuildSurface(Deck deck, Material paving, Material stone)
        {
            int count = deck.Vertices.Count;
            var vertices = new Vector3[count];
            var uv = new Vector2[count];
            for (int i = 0; i < count; ++i)
            {
                var p = deck.Vertices[i];
                vertices[i] = World(Alignment, p);
                // Follow the surveyed bends without restarting the pattern at every section.
                // The three separate street lips use an unbordered part of the same stone sheet.
                float r = p.R - At(Mathf.Max(Path[0].C.S, p.S)).C.R;
                if (p.S < Path[0].C.S && p.R < 20f) r = Mathf.Repeat(p.R, 2f) - 4f;
                uv[i] = new Vector2(.5f + r / TileMetres, p.S / TileMetres);
            }
            surfaceMesh = new Mesh { name = "WF_Walk_Top", vertices = vertices, uv = uv, triangles = deck.Indices.ToArray() };
            surfaceMesh.RecalculateNormals();
            surfaceMesh.RecalculateTangents();
            surfaceMesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = surfaceMesh;
            var top = gameObject.AddComponent<MeshRenderer>();
            top.sharedMaterial = paving;
            DressLane(top);
            Surface = gameObject.AddComponent<MeshCollider>();
            Surface.sharedMesh = surfaceMesh;

            var wall = new List<Vector3>();
            var tex = new List<Vector2>();
            var tris = new List<int>();
            foreach (var edge in deck.Boundary)
            {
                // Suppress the short curb overlays and the two flush end joints.
                var p = deck.Vertices[edge.from];
                var q = deck.Vertices[edge.to];
                if (Math.Min(p.S, q.S) < 14.5f && Math.Min(p.R, q.R) < 20.45f) continue;
                if (p.S == q.S && (p.S == 17.5f || p.S == 182.3f)) continue;
                var a = vertices[edge.from];
                var b = vertices[edge.to];
                int k = wall.Count;
                const float depth = 1.2f;
                wall.Add(a); wall.Add(a + Vector3.down * depth);
                wall.Add(b + Vector3.down * depth); wall.Add(b);
                float run = Vector3.Distance(a, b);
                tex.Add(new Vector2(0, depth)); tex.Add(Vector2.zero);
                tex.Add(new Vector2(run, 0)); tex.Add(new Vector2(run, depth));
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
            }
            skirtMesh = new Mesh { name = "WF_Walk_Base", vertices = wall.ToArray(),
                uv = tex.ToArray(), triangles = tris.ToArray() };
            skirtMesh.RecalculateNormals();
            skirtMesh.RecalculateTangents();
            skirtMesh.RecalculateBounds();
            var skirt = Child("Retaining_faces_visual_only");
            skirt.gameObject.AddComponent<MeshFilter>().sharedMesh = skirtMesh;
            skirt.gameObject.AddComponent<MeshRenderer>().sharedMaterial = stone;
        }

        // One mipmapped sheet, 64 texels/m. No overlays to flicker, collide or affect the terrain scan.
        void DressLane(MeshRenderer top)
        {
            if (!top.sharedMaterial.HasProperty("_BaseMap") || !top.sharedMaterial.HasProperty("_BaseColor")) return;
            const int size = 512;
            var pixels = new Color32[size * size];
            var rng = new System.Random(2076);
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                int row = y / 32;
                int across = x < size / 2 ? size / 2 - 1 - x : x - size / 2;
                // Two 19 cm stone margins, with a covered gutter along the outside edge.
                bool border = across >= 52 && across < 64;
                int u = border ? across - 52 : (x + row * 23) % 64;
                int edgeRun = y + (x < size / 2 ? 7 : 19);
                int v = border ? edgeRun % 64 : y % 32;
                int block = border ? (edgeRun / 64) % 8 : (x + row * 23) / 64 + row * 7;
                float tone = Mathf.Repeat(block * .618034f, 1f);
                Color stone = border ? (Color)new Color32(109, 112, 104, 255) :
                    Color.Lerp(new Color32(128, 128, 121, 255), new Color32(173, 163, 141, 255), tone);
                float grain = (float)rng.NextDouble();
                float patina = Mathf.PerlinNoise(x * .035f, y * .035f);
                float light = .88f + patina * .17f + grain * .07f;
                if (u == 0 || v == 0) light *= .58f + grain * .18f;
                else if (u == 1 || v == 1) light *= 1.12f;
                if (across >= 47 && across < 64 && patina > .52f)
                    stone = Color.Lerp(stone, new Color32(87, 104, 65, 255), (patina - .52f) * 1.7f);
                if (border && x >= size / 2 && y % 256 < 30 && u >= 2 && u <= 9)
                    light *= y % 5 < 2 ? .32f : .85f;
                pixels[y * size + x] = new Color(stone.r * light, stone.g * light, stone.b * light, 1f);
            }
            laneStones = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "WF_Village_Flagstones", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            laneStones.SetPixels32(pixels);
            laneStones.Apply(true, true);
            var blockProps = new MaterialPropertyBlock();
            top.GetPropertyBlock(blockProps);
            blockProps.SetTexture("_BaseMap", laneStones);
            blockProps.SetColor("_BaseColor", Color.white);
            top.SetPropertyBlock(blockProps);
        }

        void Guards(Material material)
        {
            // The low walls lie beyond the walking envelope; the inside one fits the 20 cm stair/ramp gap.
            void Wall(string label, Point from, Point to)
            {
                var a = World(Alignment, from);
                var b = World(Alignment, to);
                var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                t.name = label;
                t.SetParent(transform, false);
                t.SetPositionAndRotation((a + b) * .5f + Vector3.up * .31f, Quaternion.LookRotation(b - a, Vector3.up));
                t.localScale = new Vector3(.10f, .72f, Vector3.Distance(a, b));
                t.GetComponent<Renderer>().sharedMaterial = material;
            }
            float y = Path[0].C.Y, low = Path[1].C.Y;
            Wall("WF_Ramp_Inside", new Point(14.55f, 19.3f, At(14.55f).C.Y), new Point(32, 19.3f, low));
            Wall("WF_Ramp_Outside", new Point(14.5f, 21.48f, y), new Point(32, 21.48f, low));
            Wall("WF_Return_Outside", new Point(11.6f, 21.56f, y), new Point(14.5f, 21.56f, y));
            Wall("WF_Return_End", new Point(11.64f, 20.46f, y), new Point(11.64f, 21.56f, y));
        }

        void OnDestroy()
        {
            if (surfaceMesh) Destroy(surfaceMesh);
            if (skirtMesh) Destroy(skirtMesh);
            if (laneStones) Destroy(laneStones);
        }
    }
}
#endif

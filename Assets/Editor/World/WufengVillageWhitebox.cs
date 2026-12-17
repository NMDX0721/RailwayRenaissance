// Editor-only, Play-only. No automatic creation, prefab edits, asset writes or scene saves.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// Five detachable studies for the station-side footpath. Select Place only after
    /// the walk draft finishes building. Dock pose is copied, never edited or reparented.
    /// Origin = path's inside edge at grade; local +Z points into the lot, +Y is up.
    /// </summary>
    public static partial class WufengVillageWhitebox
    {
        const string Menu = "Railway/World/Wufeng Whitebox/Homes/";
        const string Route = "Wufeng_Village_Walk_Draft";
        const string Root = "WF_Village_Whitebox_B";
        const string ModelPath = "Assets/Models/World/WF_Village_Cottage.fbx";
        const string ModelGuid = "3681146185ba80e47a306ba83483412e";
        const string MatDir = "Assets/Materials/World/Wufeng_";
        const string FontPath = "Assets/Resources/Fonts/MiSans-Regular.ttf";
        const string SourceWindow = "Mat_WindowLit";
        const float DoorX = -1.20f, HouseDepth = 5.60f, Approach = 0.18f, PadHeight = .42f;
        static GameObject built;
        static Material livePane;

        // Local x centre, width, depth. No character address or world-space transform is baked in.
        readonly struct Lot
        {
            internal readonly string Id;
            internal readonly float X, Width, Depth;
            internal Lot(string id, float x, float width, float depth)
            { Id = id; X = x; Width = width; Depth = depth; }
        }

        static readonly Lot[] Lots =
        {
            new Lot("H01", -.35f, 13.6f, 9.05f),
            new Lot("H02", DoorX, 8.8f, 9.05f),
            new Lot("V01", 0f, 12f, 9f),
            new Lot("H03", DoorX, 8.8f, 9.05f),
            new Lot("T01", -0.60f, 14.20f, 8.50f)
        };

        sealed class Kit
        {
            public readonly GameObject model;
            public readonly Font font;
            public readonly Material stone, brick, timber, iron, blue, white, dirt, leaf, foliage, bark, tile, window, bamboo, tea, clay, trim;
            readonly Dictionary<string, Material> map;

            static Material Mat(string token)
            {
                string path = MatDir + token + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat || !mat.shader || mat.shader.name == "Hidden/InternalErrorShader")
                    throw new InvalidOperationException("Missing world material or shader: " + path);
                return mat;
            }

            public Kit()
            {
                model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                if (!model || AssetDatabase.AssetPathToGUID(ModelPath) != ModelGuid)
                    throw new InvalidOperationException("Expected original village cottage; check LFS/import: " + ModelPath);
                if (model.GetComponentsInChildren<Collider>(true).Length != 0 ||
                    model.GetComponentsInChildren<MonoBehaviour>(true).Length != 0)
                    throw new InvalidOperationException("Cottage contains new behaviours/colliders; review before staging.");
                font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
                stone = Mat("Stone_Block"); brick = Mat("Brick_Masonry");
                timber = Mat("Timber_Warm"); iron = Mat("Steel_Dark"); blue = Mat("Enamel_Blue");
                white = Mat("White_Paint"); dirt = Mat("Dirt_Road"); leaf = Mat("Broadleaf");
                foliage = Mat("Broadleaf_Dark"); bark = Mat("Bark"); tile = Mat("Jiangnan_Tile");
                window = Mat("Window_Lit");
                bamboo = Mat("Bamboo_Basket"); tea = Mat("Tea_Foliage_Dark");
                clay = Mat("Terracotta_Tile"); trim = Mat("StoneTrim");
                if (iron.IsKeywordEnabled("_EMISSION"))
                    throw new InvalidOperationException("H03 replacement is emissive; review Steel_Dark.");
                map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase) {
                    ["Mat_Granite"] = Mat("Granite_Masonry"), ["Mat_Plaster"] = Mat("Plaster_Wall"),
                    ["Mat_Tile"] = tile, ["Mat_Timber"] = timber, [SourceWindow] = window
                };
                // Inspect without assigning materials on the asset.
                var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials) found.Add(Slot(material));
                if (!found.SetEquals(map.Keys))
                    throw new InvalidOperationException("Cottage slots differ from the five documented slots: " +
                        string.Join(", ", found));
            }

            internal static string Slot(Material mat)
            {
                string key = mat ? mat.name.Replace(" (Instance)", "").Trim() : "";
                int dot = key.LastIndexOf('.');
                return dot > 0 && int.TryParse(key.Substring(dot + 1), out _) ? key.Substring(0, dot) : key;
            }

            public void Cottage(Transform plot, bool cold, float setback, bool redRoof)
            {
                var copy = Object.Instantiate(model, plot, false);
                copy.name = "Shell_WF_Village_Cottage";
                // FBX front = -X, door along local z=-1.2. Yaw -90 maps its centre to plot x=0.
                copy.transform.localPosition = new Vector3(DoorX, 0, HouseDepth + setback);
                copy.transform.localRotation = Quaternion.Euler(0, -90, 0);
                foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; ++i)
                    {
                        string key = Slot(materials[i]);
                        materials[i] = cold && string.Equals(key, SourceWindow, StringComparison.OrdinalIgnoreCase)
                            ? iron : redRoof && key == "Mat_Tile" ? clay
                            : redRoof && key == "Mat_Plaster" ? white
                            : cold && key == "Mat_Plaster" ? map["Mat_Granite"] : map[key];
                    }
                    renderer.sharedMaterials = materials;
                }
                // Never derive a collider by rotating a world-space AABB back into local space.
                var mesh = copy.GetComponentInChildren<MeshFilter>(true);
                if (!mesh || !mesh.sharedMesh ||
                    (mesh.sharedMesh.bounds.size - new Vector3(6.4f, 5.11f, 8.1f)).sqrMagnitude > .01f)
                    throw new InvalidOperationException("Cottage eave envelope changed; review clearance before preview.");
                var body = copy.AddComponent<BoxCollider>();
                body.center = new Vector3(0, 1.67f, 0);
                body.size = new Vector3(5.6f, 3.34f, 7.4f);
                // FBX wood backing protrudes 1 cm past the inset pane. Sit a new pane on its face.
                Box(plot, "WindowFace", -2.6f, 1.65f, 2.81f + setback, 1.01f, .89f, .012f, cold ? iron : livePane, false);
            }
        }

        [MenuItem(Menu + "1 Check project assets")]
        public static void CheckAssets()
        {
            var kit = new Kit();
            Debug.Log("[WF homes] Original cottage, all 5 slots and required materials present. " +
                      (kit.font ? "Marker font found." : "Marker font missing: hierarchy marker only."));
        }

        [MenuItem(Menu + "2 Place in Play")]
        public static void Place()
        {
            if (!EditorApplication.isPlaying || !Application.isPlaying || built)
                throw new InvalidOperationException("Enter Play with the walk draft; remove a previous preview first.");
            var scene = SceneManager.GetSceneByName("WufengCorridor_V1");
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("Open the live WufengCorridor_V1 in Play Mode first.");
            Transform route = null;
            foreach (var obj in scene.GetRootGameObjects())
            {
                if (obj.name == Root) throw new InvalidOperationException("Existing B preview found. Do not stack lots.");
                if (obj.name != Route || !obj.activeInHierarchy) continue;
                if (route) throw new InvalidOperationException("Multiple walk drafts found.");
                route = obj.transform;
            }
            if (!route)
                throw new InvalidOperationException("Wait for " + Route + " with all five WF_Dock_* markers.");
            var kit = new Kit();
            var docks = ValidateDocks(route);
            var root = new GameObject(Root);
            root.SetActive(false);
            try
            {
                SceneManager.MoveGameObjectToScene(root, scene);
                // The serialized URP window has a warm emission colour, but its keyword can be off.
                // Light only occupied homes; never mutate the project's material.
                if (livePane || plotMeshes.Count != 0) ReleasePreviewAssets();
                livePane = new Material(kit.window) { name = "WF_OccupiedPane_Preview", hideFlags = HideFlags.DontSave };
                livePane.EnableKeyword("_EMISSION");
                EditorApplication.playModeStateChanged += OnPlayState;
                AssemblyReloadEvents.beforeAssemblyReload += Remove;
                foreach (var lot in Lots)
                {
                    Transform dock = docks[lot.Id];
                    Transform plot = Node(root.transform, lot.Id);
                    plot.SetPositionAndRotation(dock.position, dock.rotation);
                    if (lot.Id == "H01")
                    {
                        PlaceRepair(plot);
                        LiLandformTieIn(plot, route, lot, kit);
                        continue;
                    }
                    Pad(plot, lot, kit);
                    switch (lot.Id)
                    {
                        case "V01": Square(plot, kit); break;
                        case "T01": Factory(plot, kit); break;
                        default: House(plot, lot.Id, kit); break;
                    }
                }
                root.SetActive(true);
                built = root;
                Audit();
            }
            catch
            {
                root.SetActive(false);
                Object.Destroy(root);
                ReleasePreviewAssets();
                built = null;
                throw;
            }
        }

        static Dictionary<string, Transform> ValidateDocks(Transform route)
        {
            var docks = new Dictionary<string, Transform>();
            var bounds = new List<Bounds>();
            foreach (var lot in Lots)
            {
                string name = "WF_Dock_" + lot.Id;
                Transform dock = null;
                foreach (Transform child in route)
                {
                    if (child.name != name) continue;
                    if (dock) throw new InvalidOperationException("Duplicate dock: " + name);
                    dock = child;
                }
                if (!dock || !dock.gameObject.activeInHierarchy || (dock.lossyScale - Vector3.one).sqrMagnitude > 1e-6f ||
                    Vector3.Dot(dock.up, Vector3.up) < .99999f || Vector3.Dot(dock.forward, Vector3.left) < .999f)
                    throw new InvalidOperationException("Missing, tilted, flipped or scaled dock: " + name);
                var box = new Bounds(dock.TransformPoint(lot.X, 0, lot.Depth / 2), Vector3.zero);
                foreach (float x in new[] { lot.X - lot.Width / 2, lot.X + lot.Width / 2 })
                    foreach (float z in new[] { 0f, lot.Depth })
                    {
                        var p = dock.TransformPoint(x, 0, z);
                        // Reject excursions from the original straight segment, don't reposition the road.
                        float s = 8.6f - p.z;
                        if (!(s >= 60 && s <= 155 && p.x >= 8 && p.x <= 20 && p.y > -3 && p.y < 0))
                            throw new InvalidOperationException("Outside reviewed station-side reserve: " + name);
                        box.Encapsulate(p);
                    }
                box.Expand(new Vector3(.15f, 8f, .15f));
                if (bounds.Exists(b => b.Intersects(box)))
                    throw new InvalidOperationException("Overlapping candidate plot: " + name);
                bounds.Add(box);
                docks.Add(lot.Id, dock);
            }
            return docks;
        }

        static Transform Node(Transform parent, string name, float x = 0f, float y = 0f, float z = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, z);
            return t;
        }

        static Transform Shape(Transform p, string label, PrimitiveType shape, Vector3 centre, Vector3 size,
                               Material mat, bool solid)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = label;
            var t = go.transform;
            t.SetParent(p, false);
            t.localPosition = centre;
            // Cylinder primitive is two metres high at unit scale.
            if (shape == PrimitiveType.Cylinder) size.y *= .5f;
            t.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col) col.enabled = false;
            if (solid && shape == PrimitiveType.Cube && col) col.enabled = true;
            // Unity cylinders use capsule colliders, unsuitable for a wide, low seat or dish.
            if (solid && shape == PrimitiveType.Cylinder)
                go.AddComponent<BoxCollider>().size = new Vector3(1, 2, 1);
            return t;
        }

        static Transform Box(Transform p, string label, float x, float y, float z, float w, float h, float d,
                             Material mat, bool solid = true)
            => Shape(p, label, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(w, h, d), mat, solid);

        static Transform Drum(Transform p, string label, float x, float y, float z, float width, float height,
                              Material mat, bool solid = false)
            => Shape(p, label, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(width, height, width), mat, solid);

        static void Crown(Transform p, string label, float x, float y, float z, float w, float h, float d, Material mat)
            => Shape(p, label, PrimitiveType.Sphere, new Vector3(x, y, z), new Vector3(w, h, d), mat, false);

        static void Pad(Transform p, Lot lot, Kit k)
        {
            // Earth under the tree; individual flagstones mark the worn approach.
            var padMat = k.dirt;
            // Cut the wide pad back from the oblique footpath. Only an inset 2 m throat touches it.
            Box(p, "Apron", lot.X, -PadHeight / 2, (lot.Depth + Approach) / 2, lot.Width, PadHeight, lot.Depth - Approach, padMat);
            if (lot.Id == "H03" || lot.Id == "T01") return;
            Box(p, "PathLip", 0, -.106f, .078f, 2f, .2f, .204f, k.stone); // 24 mm lap; top -6 mm
            Node(p, "Entry", 0, 0, .65f);
        }

        // One transient, metre-UV mesh per address. Even the thin roof seams and window bars
        // share a submesh per material; no GameObject, material clone or collider per strip.
        static readonly List<Mesh> plotMeshes = new List<Mesh>();

        sealed class Joinery
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Material> mats = new List<Material>();
            readonly List<List<int>> indices = new List<List<int>>();

            List<int> Slot(Material m)
            {
                int i = mats.IndexOf(m);
                if (i >= 0) return indices[i];
                mats.Add(m);
                var list = new List<int>();
                indices.Add(list);
                return list;
            }

            void Quad(List<int> tris, Vector3 c, Vector3 u, Vector3 v)
            {
                int i = verts.Count;
                verts.Add(c - (u + v) * .5f); verts.Add(c + (u - v) * .5f);
                verts.Add(c + (u + v) * .5f); verts.Add(c + (v - u) * .5f);
                // The old 12 m factory stretched one brick texture across its whole facade.
                float w = u.magnitude * .73f, h = v.magnitude * .73f;
                uv.Add(Vector2.zero); uv.Add(new Vector2(w, 0));
                uv.Add(new Vector2(w, h)); uv.Add(new Vector2(0, h));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            public void Part(Material m, float x, float y, float z, float w, float h, float d,
                             float pitch = 0, float yaw = 0, float roll = 0)
            {
                var t = Slot(m);
                var c = new Vector3(x, y, z);
                var r = Quaternion.Euler(pitch, yaw, roll);
                var u = r * Vector3.right * w;
                var v = r * Vector3.up * h;
                var s = r * Vector3.forward * d;
                Quad(t, c + s * .5f, u, v); Quad(t, c - s * .5f, -u, v);
                Quad(t, c + u * .5f, -s, v); Quad(t, c - u * .5f, s, v);
                Quad(t, c + v * .5f, u, -s); Quad(t, c - v * .5f, u, s);
            }

            public void Shaft(Material m, Vector3 c, float radius, float height)
            {
                const int count = 24;
                float a = Mathf.PI / count;
                var t = Slot(m);
                for (int i = 0; i < count; ++i)
                {
                    var n = new Vector3(Mathf.Cos(i * a * 2), 0, Mathf.Sin(i * a * 2));
                    var tangent = Vector3.Cross(Vector3.up, n) * (2 * radius * Mathf.Sin(a));
                    Quad(t, c + n * (radius * Mathf.Cos(a)), tangent, Vector3.up * height);
                    for (int j = uv.Count - 4; j < uv.Count; ++j)
                        uv[j] += Vector2.right * (i * tangent.magnitude * .73f);
                }
            }

            // Half-gable infill. 'run' goes from the low point to the base of the peak.
            public void Rake(Material m, Vector3 foot, Vector3 run, float rise)
            {
                var t = Slot(m);
                int i = verts.Count;
                verts.Add(foot); verts.Add(foot + run); verts.Add(foot + run + Vector3.up * rise);
                uv.Add(Vector2.zero); uv.Add(new Vector2(run.magnitude, 0) * .73f);
                uv.Add(new Vector2(run.magnitude, rise) * .73f);
                // Both sides of the thin infill are visible below a projecting gable.
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                for (int n = 2; n >= 0; --n)
                {
                    verts.Add(verts[i + n]); uv.Add(uv[i + n]); t.Add(verts.Count - 1);
                }
            }

            // Only H01 uses these short profiles: real stone bevels, glazed bowls,
            // and an open gutter. Keep them in the same house-wide mesh.
            void ProfileQuad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var t = Slot(m);
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                float w = Vector3.Distance(a, b) * .73f;
                float h = Vector3.Distance(a, d) * .73f;
                uv.Add(Vector2.zero); uv.Add(new Vector2(w, 0));
                uv.Add(new Vector2(w, h)); uv.Add(new Vector2(0, h));
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void LiStone(Material m, float x, float y, float z, float w, float h,
                                float d, float yaw, float nick)
            {
                var centre = new Vector3(x, y, z);
                var turn = Quaternion.Euler(0, yaw, 0);
                var u = turn * Vector3.right;
                var v = Vector3.up;
                var s = turn * Vector3.forward;
                // Recess the top edge rather than a flat extra trim strip.
                float chamfer = Mathf.Min(.045f, h * .23f);
                var a = new[] { -u*w*.5f-s*d*.5f, -u*w*.5f+s*d*.5f, u*w*.5f+s*d*.5f, u*w*.5f-s*d*.5f };
                var bend = new Vector3[4];
                var top = new Vector3[4];
                var foot = new Vector3[4];
                for (int i = 0; i < 4; ++i)
                {
                    foot[i] = centre + a[i] + v * (-h * .5f);
                    bend[i] = centre + a[i] + v * (h * .5f - chamfer);
                    top[i] = centre + a[i] * (1 - nick) + v * (h * .5f);
                }
                for (int i = 0; i < 4; ++i)
                {
                    int j = (i + 1) % 4;
                    ProfileQuad(m, foot[i], foot[j], bend[j], bend[i]);
                    ProfileQuad(m, bend[i], bend[j], top[j], top[i]);
                }
                ProfileQuad(m, top[0], top[1], top[2], top[3]);
            }

            public void LiBowl(Material m, Vector3 centre, params Vector2[] ring)
            {
                const int count = 20;
                Vector3 At(int i, int j)
                {
                    float a = i * Mathf.PI * 2 / count;
                    Vector2 q = ring[j];
                    return centre + new Vector3(Mathf.Cos(a) * q.x, q.y, Mathf.Sin(a) * q.x);
                }
                for (int j = 0; j + 1 < ring.Length; ++j)
                    for (int i = 0; i < count; ++i)
                        ProfileQuad(m, At(i + 1, j), At(i, j), At(i, j + 1), At(i + 1, j + 1));
            }

            public void LiTube(Material m, float radius, int sides, bool upperOpen, params Vector3[] run)
            {
                // One unbroken tube. For the horizontal gutter emit a lower U rather than
                // an opaque pipe, and connect inner & outer surfaces at its rolled edges.
                var axis = (run[1] - run[0]).normalized;
                var width = Vector3.Cross(axis, Vector3.up).normalized;
                if (width.sqrMagnitude < .5f) width = Vector3.forward;
                Vector3 At(int row, int col, float r)
                {
                    Vector3 tangent = row == 0 ? axis : row == run.Length - 1
                        ? (run[row] - run[row - 1]).normalized : (run[row + 1] - run[row - 1]).normalized;
                    var up = Vector3.Cross(width, tangent).normalized;
                    float a = (col / (float)sides) * Mathf.PI * (upperOpen ? 1 : 2);
                    return run[row] + r * (width * Mathf.Cos(a) - up * Mathf.Sin(a));
                }
                for (int i = 0; i + 1 < run.Length; ++i)
                {
                    for (int j = 0; j < sides; ++j)
                    {
                        ProfileQuad(m, At(i, j + 1, radius), At(i + 1, j + 1, radius),
                            At(i + 1, j, radius), At(i, j, radius));
                        if (!upperOpen) continue;
                        float inner = radius - .010f;
                        ProfileQuad(m, At(i, j, inner), At(i + 1, j, inner),
                            At(i + 1, j + 1, inner), At(i, j + 1, inner));
                    }
                    if (upperOpen)
                    {
                        float inner = radius - .010f;
                        ProfileQuad(m, At(i, 0, inner), At(i + 1, 0, inner),
                            At(i + 1, 0, radius), At(i, 0, radius));
                        ProfileQuad(m, At(i, sides, radius), At(i + 1, sides, radius),
                            At(i + 1, sides, inner), At(i, sides, inner));
                    }
                }
            }

            public void Attach(Transform p, string label)
            {
                var mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave };
                plotMeshes.Add(mesh);
                mesh.SetVertices(verts); mesh.SetUVs(0, uv);
                mesh.subMeshCount = mats.Count;
                for (int i = 0; i < mats.Count; ++i) mesh.SetTriangles(indices[i], i, false);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                var go = Node(p, label).gameObject;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            }
        }

        // Windows on the blank return walls read from the station approach. The FBX
        // plinth extends to x = +2.49 / -4.89; the main wall ends at +2.4 / -4.8.
        static void ReturnWindow(Joinery b, Kit k, int side, float z, Material pane, Material frame)
        {
            float x = DoorX + side * 3.6f;
            b.Part(pane, x + side * .026f, 1.67f, z, .064f, 1.17f, 1.57f);
            for (int i = -2; i <= 2; ++i)
                b.Part(frame, x + side * .077f, 1.67f, z + i * .39f, .084f, 1.24f, i % 2 == 0 ? .071f : .032f);
            foreach (float y in new[] { 1.08f, 1.88f, 2.26f })
                b.Part(frame, x + side * .075f, y, z, .081f, .064f, 1.64f);
            b.Part(k.stone, x + side * .107f, .986f, z, .23f, .123f, 1.83f);
        }

        static void FrontJoinery(Joinery b, Kit k, float front, Material frame)
        {
            foreach (int s in new[] { -1, 1 })
            {
                b.Part(frame, s * .615f, 1.12f, front - .078f, .121f, 2.24f, .148f);
                b.Part(frame, -2.60f + s * .175f, 1.65f, front - .115f, .04f, .94f, .047f);
            }
            b.Part(frame, 0, 2.19f, front - .086f, 1.48f, .15f, .19f);
            b.Part(frame, -2.60f, 1.75f, front - .118f, 1.14f, .052f, .05f);
            b.Part(k.stone, -2.60f, 1.092f, front - .117f, 1.39f, .11f, .26f);
            b.Part(k.iron, .395f, 1.13f, front - .123f, .072f, .245f, .048f);
            b.Part(k.trim, .335f, 1.18f, front - .167f, .196f, .042f, .052f);
        }

        const string LiCloseModel = "Assets/Models/World/WF_H01_CloseDetails.fbx";
        static readonly List<Material> liMaterials = new List<Material>();

        static Material LiFinish(Kit k, string name, Color color, float smoothness = .06f)
        {
            var m = new Material(k.white) { name = name, hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            liMaterials.Add(m);
            return m;
        }

        // The cream wall and quiet timber exist only on this cottage instance.
        // Shared FBX/imported materials and global weather keep their original settings.
        static void LiShellFinish(Transform p, Kit k, Material plaster, Material timber)
        {
            var shell = p.Find("Shell_WF_Village_Cottage");
            var original = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Plaster_Wall.mat");
            var originalGranite = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Granite_Masonry.mat");
            foreach (var r in shell.GetComponentsInChildren<Renderer>(true))
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; ++i)
                {
                    if (slots[i] == original) slots[i] = plaster;
                    else if (slots[i] == k.timber) slots[i] = timber;
                    else if (slots[i] == originalGranite)
                        slots[i] = LiFinish(k, "H01_GreyPlinth", new Color(.455f, .457f, .435f));
                }
                r.sharedMaterials = slots;
            }
        }

        static void LiCloseAsset(Transform p, Kit k, Material brass)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(LiCloseModel);
            if (!model || model.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("Missing or changed Blender close detail: " + LiCloseModel);
            var instance = Object.Instantiate(model, p, false);
            instance.name = "H01_Blender_CloseDetails";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            var cloth = LiFinish(k, "H01_WornLinen", new Color(.55f, .482f, .361f));
            var hem = LiFinish(k, "H01_LinenHem", new Color(.392f, .355f, .278f));
            var stitch = LiFinish(k, "H01_LinenThread", new Color(.599f, .539f, .429f));
            var darkMetal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Car2Counter/Brass_Dark.mat");
            int clothCount = 0, handleCount = 0;
            foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var slot = Kit.Slot(materials[i]);
                    switch (slot)
                    {
                        case "Li_Linen": materials[i] = cloth; clothCount++; break;
                        case "Li_LinenHem": materials[i] = hem; break;
                        case "Li_LinenThread": materials[i] = stitch; break;
                        case "Li_HandleMetal": materials[i] = brass; handleCount++; break;
                        case "Li_HandleDark": materials[i] = darkMetal ? darkMetal : k.iron; break;
                        default: throw new InvalidOperationException("Unexpected H01 detail material slot: " + slot);
                    }
                }
                r.sharedMaterials = materials;
                // Dimensions and positions checked in plot space, not FBX axes or an oblique world AABB.
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var local = p.worldToLocalMatrix * r.localToWorldMatrix;
                var bounds = new Bounds(local.MultiplyPoint3x4(mesh.bounds.center), Vector3.zero);
                foreach (int i in new[] { -1, 1 })
                    foreach (int j in new[] { -1, 1 })
                        foreach (int k2 in new[] { -1, 1 })
                            bounds.Encapsulate(local.MultiplyPoint3x4(mesh.bounds.center +
                                Vector3.Scale(mesh.bounds.extents, new Vector3(i, j, k2))));
                bool onBench = r.name == "H01_TeaCloth" &&
                    (bounds.center - new Vector3(-2.783f, .777f, 1.592f)).sqrMagnitude < .012f &&
                    bounds.size.x > .32f && bounds.size.x < .38f && bounds.size.y > .23f && bounds.size.y < .29f;
                bool onDoor = r.name == "H01_DoorHandle" &&
                    (bounds.center - new Vector3(.373f, 1.119f, 2.498f)).sqrMagnitude < .009f &&
                    bounds.size.y > .220f && bounds.size.y < .275f;
                if (!onBench && !onDoor)
                    throw new InvalidOperationException("Blender H01 scale/orientation/position changed: " + r.name + " " + bounds);
            }
            if (clothCount != 1 || handleCount != 1)
                throw new InvalidOperationException("Blender H01 must retain one cloth and one handle with named slots.");
            Debug.Log("[WF homes] H01 Blender cloth+handle: named slots and metre bounds accepted.");
        }

        sealed class LiGround
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> fill = new List<int>(), coping = new List<int>();
            public void Strip(Vector3[,] pts, bool dressLip = false)
            {
                int rows = pts.GetLength(0), cols = pts.GetLength(1), first = v.Count;
                for (int a = 0; a < rows; ++a)
                    for (int b = 0; b < cols; ++b)
                    {
                        Vector3 p = pts[a, b];
                        v.Add(p); uv.Add(new Vector2(p.x, p.z) * .71f);
                    }
                for (int a = 0; a + 1 < rows; ++a)
                    for (int b = 0; b + 1 < cols; ++b)
                    {
                        int i = first + a * cols + b, j = i + 1, k = i + cols, l = k + 1;
                        var dst = dressLip && b == 0 ? coping : fill;
                        bool positive = Vector3.Cross(v[j] - v[i], v[k] - v[i]).y > 0;
                        dst.Add(i); dst.Add(positive ? j : k); dst.Add(positive ? k : j);
                        dst.Add(j); dst.Add(positive ? l : k); dst.Add(positive ? k : l);
                    }
            }

            public void Attach(Transform p, Material earth, Material stone)
            {
                const string label = "H01_LandformTieIn";
                var mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, subMeshCount = 2 };
                plotMeshes.Add(mesh);
                mesh.SetVertices(v); mesh.SetUVs(0, uv);
                mesh.SetTriangles(fill, 0, false); mesh.SetTriangles(coping, 1, false);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                var g = Node(p, label).gameObject;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = new[] { earth, stone };
                g.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        static void LiLandformTieIn(Transform p, Transform route, Lot lot, Kit k)
        {
            var path = route.GetComponent<RailwayRenaissance.World.VillageDraft.WufengVillageRoute>();
            if (!path || !path.Surface)
                throw new InvalidOperationException("H01 ground tie-in needs the live reviewed walkway.");
            var alignment = path.Alignment;
            var terrains = Terrain.activeTerrains;
            var g = new LiGround();
            int samples = 0;
            float minDrop = float.PositiveInfinity, maxDrop = float.NegativeInfinity;
            float TerrainY(Vector3 local)
            {
                Vector3 w = p.TransformPoint(local);
                foreach (var t in terrains)
                {
                    if (!t || !t.terrainData || t.gameObject.scene != p.gameObject.scene) continue;
                    Vector3 b = t.transform.position, size = t.terrainData.size;
                    if (w.x < b.x || w.x > b.x + size.x || w.z < b.z || w.z > b.z + size.z) continue;
                    samples++;
                    return t.SampleHeight(w) + b.y - p.position.y;
                }
                throw new InvalidOperationException("H01 shoulder outside loaded terrain at " + local);
            }
            Vector3 Edge(float s, bool outer)
            {
                var section = RailwayRenaissance.World.VillageDraft.WufengRouteLayout.At(s);
                return p.InverseTransformPoint(RailwayRenaissance.World.VillageDraft.WufengVillageRoute.World(
                    alignment, outer ? section.Outside : section.Inside));
            }

            // Sample the real outer road cross-section, rather than guessing a constant depth.
            // This dedicated verge spans only the H01 frontage; the walkway and its collider do not change.
            const int length = 42;
            float centre = 8.6f - p.position.z;
            float[] easing = { 0f, .12f, .37f, .64f, .86f, 1f };
            var verge = new Vector3[length + 1, easing.Length];
            for (int i = 0; i <= length; ++i)
            {
                float s = Mathf.Lerp(centre - 5.2f, centre + 7.7f, i / (float)length);
                Vector3 edge = Edge(s, true);
                float fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(i, length - i) / 8f));
                float drop = edge.y - TerrainY(edge);
                minDrop = Mathf.Min(minDrop, drop); maxDrop = Mathf.Max(maxDrop, drop);
                float width = Mathf.Lerp(.36f, Mathf.Clamp(.94f + drop * 1.1f, 1.02f, 1.64f), fade);
                for (int j = 0; j < easing.Length; ++j)
                {
                    float f = easing[j];
                    Vector3 q = edge + Vector3.back * (.006f + f * width);
                    float ground = TerrainY(q);
                    float surface = edge.y - .023f;
                    // The pale first course is only the width of a short edge stone.
                    float ramp = j == 1 ? .050f : f * f * (3f - 2f * f);
                    float paved = Mathf.Lerp(surface, ground - .039f, ramp);
                    q.y = Mathf.Lerp(ground - .040f, paved, fade);
                    verge[i, j] = q;
                }
            }
            g.Strip(verge, true);

            // Join the real inside edge to both apron wings, never across the existing entry lip.
            float lo = lot.X - lot.Width * .5f, hi = lot.X + lot.Width * .5f;
            foreach (int side in new[] { -1, 1 })
            {
                var wing = new Vector3[18, 3];
                for (int i = 0; i < 18; ++i)
                {
                    float x = Mathf.Lerp(side < 0 ? lo : 1.025f, side < 0 ? -1.025f : hi, i / 17f);
                    Vector3 edge = Edge(8.6f - p.TransformPoint(new Vector3(x, 0, 0)).z, false);
                    float start = edge.z + .006f;
                    wing[i, 0] = new Vector3(x, edge.y - .012f, start);
                    wing[i, 1] = new Vector3(x, Mathf.Lerp(edge.y, 0, .71f) - .008f, Mathf.Lerp(start, Approach, .62f));
                    wing[i, 2] = new Vector3(x, -.003f, Approach + .012f);
                }
                g.Strip(wing);
            }

            // Thin earth shoulders bury the apron sides. Their outer toe clips below terrain
            // leaving no floating skirt or collision cliff against the native slope.
            foreach (int side in new[] { -1, 1 })
            {
                var strip = new Vector3[29, easing.Length];
                for (int i = 0; i < 29; ++i)
                {
                    float z = Mathf.Lerp(Approach, lot.Depth, i / 28f);
                    float x = side < 0 ? lo : hi;
                    var edge = new Vector3(x, 0, z);
                    float width = Mathf.Clamp(.73f - TerrainY(edge) * 1.10f, .77f, 1.25f);
                    for (int j = 0; j < easing.Length; ++j)
                    {
                        float f = easing[j];
                        var q = edge + Vector3.right * (side * (-.02f + f * width));
                        q.y = Mathf.Lerp(-.005f, TerrainY(q) - .04f, Mathf.SmoothStep(0, 1, f));
                        strip[i, j] = q;
                    }
                }
                g.Strip(strip);
            }
            Material subduedStone = LiFinish(k, "H01_WeatheredEdge", new Color(.42f, .423f, .39f));
            g.Attach(p, k.dirt, subduedStone);
            Debug.Log($"[WF homes] H01 landform: {samples} valid terrain probes, outer edge rise {minDrop:F3}..{maxDrop:F3} m; public deck unchanged.");
        }

        static void LiFrontDoor(Joinery b, Kit k, Material darkWood, Material warmWood, Material wornEdge, Material ashStone, float f)
        {
            // Five independent boards in the existing shut door. The iron hinges carry the
            // load on the left; the only bright metal is where a hand actually touches it.
            foreach (int s in new[] { -1, 1 })
            {
                b.Part(darkWood, s * .614f, 1.14f, f - .082f, .137f, 2.224f, .144f);
                b.LiStone(ashStone, s * .629f, .095f, f - .12f, .211f, .19f, .225f, 0, .19f);
                b.Part(warmWood, -2.60f + s * .175f, 1.65f, f - .115f, .040f, .948f, .047f);
            }
            b.Part(warmWood, 0, 2.221f, f - .079f, 1.611f, .163f, .151f);
            b.Part(darkWood, 0, 2.132f, f - .065f, 1.195f, .073f, .16f);
            for (int i = -2; i <= 2; ++i)
                b.Part(i == 1 ? darkWood : i % 2 == 0 ? warmWood : wornEdge, i * .221f, 1.104f + i % 2 * .003f,
                    f - .122f, .213f, 1.970f, .052f);
            foreach (float y in new[] { .44f, 1.751f })
            {
                b.Part(darkWood, 0, y, f - .148f, 1.122f, .110f, .064f);
                b.Part(k.iron, -.363f, y, f - .191f, .472f, .089f, .026f);
                foreach (float x in new[] { -.571f, -.393f, -.226f })
                    b.Part(k.iron, x, y + .001f, f - .208f, .036f, .032f, .015f);
            }
            b.Part(k.iron, .369f, 1.11f, f - .155f, .099f, .255f, .038f);
            b.Part(warmWood, -2.60f, 1.75f, f - .119f, 1.14f, .049f, .052f);
            b.LiStone(ashStone, -2.60f, 1.092f, f - .12f, 1.42f, .117f, .273f, 0, .095f);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Part(darkWood, -2.60f + s * .679f, 1.651f, f - .186f, .22f, 1.054f, .055f, yaw: 27 * s);
                foreach (float y in new[] { 1.276f, 1.977f })
                    b.Part(k.iron, -2.60f + s * .609f, y, f - .215f, .156f, .049f, .026f, yaw: 15 * s);
            }
        }

        static void LiWorkBench(Transform p, Joinery b, Kit k, Material darkWood, Material warmWood, Material wornEdge, Material teaGreen, Material springLeaf)
        {
            var bench = Node(p, "TeaSortingBench", -3.67f, .442f, 1.876f);
            bench.gameObject.AddComponent<BoxCollider>().size = new Vector3(2.64f, .884f, .82f);
            // Edges rubbed where the tray gets pulled across the worktop.
            for (int i = 0; i < 4; ++i)
                b.Part(i == 2 ? wornEdge : warmWood, -3.67f, .823f + .004f * (i % 2),
                    1.553f + i * .216f, 2.66f - .034f * (i % 3), .094f, .203f);
            foreach (int i in new[] { -1, 1 })
            {
                foreach (int j in new[] { -1, 1 })
                    b.Part(darkWood, -3.67f + i * 1.105f, .403f, 1.875f + j * .294f,
                        .101f, .806f, .10f, -j * 3, roll: i * 5);
                b.Part(warmWood, -3.67f + i * 1.10f, .36f, 1.875f, .075f, .102f, .631f);
            }
            b.Part(darkWood, -3.67f, .702f, 1.55f, 2.51f, .144f, .083f);
            b.Part(warmWood, -3.67f, .35f, 2.115f, 2.32f, .115f, .066f);
            // An actual open bamboo basket, one half still empty while the leaves are sorted.
            var tray = new Vector3(-3.74f, .883f, 1.892f);
            b.LiBowl(k.bamboo, tray, new Vector2(.362f, 0), new Vector2(.396f, .065f),
                new Vector2(.382f, .087f), new Vector2(.365f, .078f), new Vector2(.342f, .022f));
            foreach (int i in new[] { -2, -1, 0, 1, 2 })
                b.Part(k.bamboo, tray.x + .125f * i, tray.y + .017f, tray.z, .116f, .024f,
                    i == 0 ? .675f : Mathf.Abs(i) == 1 ? .612f : .424f);
            for (int i = 0; i < 29; ++i)
            {
                float u = ((i * 13) % 29 - 14) / 14f, v = ((i * 19) % 29 - 14) / 14f;
                float x = tray.x - .118f + u * .141f, z = tray.z + v * .205f;
                b.Part(i % 5 == 0 ? springLeaf : teaGreen, x, tray.y + .039f + i % 3 * .004f, z,
                    .057f + i % 4 * .008f, .013f, .030f + i % 3 * .008f, -6 + i * 3 % 17, i * 47 % 360, i % 5 * 4);
            }
            // Smaller enamel receiver and one wood scoop share the working end.
            b.LiBowl(k.blue, new Vector3(-4.54f, .873f, 1.903f), new Vector2(.118f, 0),
                new Vector2(.179f, .105f), new Vector2(.173f, .111f), new Vector2(.165f, .102f), new Vector2(.108f, .017f));
            b.Part(k.white, -4.54f, .898f, 1.903f, .184f, .024f, .177f, yaw: 14);
            b.Part(warmWood, -3.105f, .892f, 1.997f, .061f, .038f, .338f, yaw: 25);
            b.Part(k.bamboo, -3.001f, .918f, 2.21f, .156f, .055f, .211f, -8, 25);
            b.Part(k.bamboo, -3.012f, .948f, 2.213f, .12f, .013f, .181f, -8, 25);
            // Low single work stool. Warm coping grain is the polished seat where it is used.
            const float stoolX = -2.76f, stoolZ = 1.197f;
            var stool = Node(p, "SortingStool", stoolX, .173f, stoolZ);
            stool.gameObject.AddComponent<BoxCollider>().size = new Vector3(.43f, .346f, .308f);
            foreach (int s in new[] { -1, 1 })
                foreach (int end in new[] { -1, 1 })
                    b.Part(darkWood, stoolX + s * .167f, .142f, stoolZ + end * .102f, .065f, .284f, .064f,
                        -end * 7, roll: s * 7);
            b.Part(warmWood, stoolX, .297f, stoolZ, .476f, .059f, .335f);
            b.Part(wornEdge, stoolX, .325f, stoolZ, .376f, .018f, .244f);
        }

        static void LiStoneYard(Transform p, Joinery b, Material darkWood, Material ash, Material brown, Material joint, float front)
        {
            // The old apron clearances and blockers are identical; hand-fit visible rubble
            // is thinner than the designed opening and does not add per-stone colliders.
            foreach (int s in new[] { -1, 1 })
            {
                float min = s < 0 ? -5.38f : 1.24f, max = s < 0 ? -1.20f : 3.02f;
                var wall = Node(p, s < 0 ? "LowWall_L" : "LowWall_R", (min + max) * .5f, .32f, .40f);
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(s < 0 ? 4.18f : 1.82f, .64f, .26f);
                b.Part(joint, (min + max) * .5f, .299f, .40f, max - min, .60f, .189f);
                for (int i = 0; i < 3; ++i)
                {
                    float start = min;
                    int n = 0;
                    while (max - start > .072f)
                    {
                        float next = Mathf.Min(max, start + .426f + ((n++ * 5 + i * 3) % 7) * .042f);
                        if (max - next < .18f) next = max;
                        b.LiStone((n + i) % 5 == 0 ? brown : (n + i) % 3 == 0 ? joint : ash, (start + next) * .5f,
                            .104f + i * .187f + (n % 3 - 1) * .013f, .396f + (n % 3 - 1) * .013f,
                            next - start - .016f, .173f + .012f * (n % 3), .253f + .012f * (n % 3),
                            (n % 3 - 1) * 4, .13f + n % 3 * .028f);
                        start = next;
                    }
                }
                for (int n = 0, count = s < 0 ? 7 : 3; n < count; ++n)
                {
                    float w = (max - min) / count;
                    b.LiStone(n % 4 == 2 ? brown : ash, min + (n + .5f) * w,
                        .631f + .006f * (n % 3), .395f, w - .018f, .082f, .32f, (n % 3 - 1) * 2, .14f);
                }
                float x = 1.27f * s;
                var post = Node(p, "GatePost", x, .50f, .40f);
                post.gameObject.AddComponent<BoxCollider>().size = new Vector3(.34f, 1, .38f);
                b.LiStone(ash, x, .105f, .40f, .431f, .21f, .44f, 0, .15f);
                b.LiStone(ash, x - .013f, .363f, .41f, .381f, .310f, .381f, -6, .09f);
                b.LiStone(brown, x + .008f, .704f, .402f, .361f, .374f, .386f, 5, .10f);
                b.LiStone(ash, x - .008f, .925f, .396f, .389f, .094f, .407f, 0, .14f);
                b.LiStone(ash, x, 1.02f, .414f, .435f, .102f, .416f, 2, .21f);
                // Horizontal fastening pin and a weathered end-grain wedge at the stone/wood seam.
                b.Part(darkWood, s * 1.120f, .725f, .48f, .035f, .102f, .11f);
            }
            b.LiStone(brown, .007f, .047f, front - .129f, 1.43f, .093f, .273f, 0, .13f);
            b.Part(brown, -.196f, .094f, front - .168f, .475f, .009f, .136f, yaw: -2);
        }

        static void LiRoofDrain(Joinery b, Kit k, Material darkWood, Material ash, Material brown)
        {
            b.LiTube(k.iron, .078f, 10, true, new Vector3(-5.252f, 2.445f, .602f),
                new Vector3(-1.91f, 2.470f, .602f), new Vector3(1.39f, 2.496f, .602f));
            foreach (float x in new[] { -5.165f, -3.93f, -2.63f, -1.31f, -.02f, 1.261f })
            {
                b.Part(darkWood, x, 2.442f, .70f, .073f, .12f, .24f);
                b.Part(k.iron, x, 2.405f, .61f, .051f, .028f, .105f);
            }
            b.LiTube(k.iron, .031f, 8, false, new Vector3(-5.195f, 2.409f, .607f),
                new Vector3(-5.206f, 2.287f, .616f), new Vector3(-5.225f, 2.198f, .730f),
                new Vector3(-5.249f, 2.084f, .831f), new Vector3(-5.249f, .396f, .831f),
                new Vector3(-5.249f, .270f, .888f), new Vector3(-5.249f, .218f, 1.02f));
            foreach (float y in new[] { 1.72f, .64f })
            {
                b.Part(k.iron, -5.249f, y, .831f, .078f, .032f, .077f);
                b.Part(darkWood, -5.128f, y, .847f, .233f, .045f, .055f);
            }
            // Carved splash-block and a channel falling away from the door/dog corner.
            b.LiStone(ash, -5.26f, .039f, 1.247f, .369f, .078f, .581f, -2, .1f);
            b.Part(k.iron, -5.26f, .08f, 1.247f, .149f, .015f, .538f, 3, -2);
            foreach (float x in new[] { -5.391f, -5.129f })
                b.LiStone(ash, x, .092f, 1.247f, .085f, .067f, .62f, -2, .15f);
            for (int i = 0; i < 6; ++i)
                b.LiStone(i % 3 == 0 ? brown : ash, -5.29f - .008f * i, .016f, 1.61f + i * .167f,
                    .243f - .012f * i, .032f, .165f, 2 * (i - 2), .22f);
        }

        // H01: a sheltered work yard, not a decorative front porch. The long lower
        // roof runs over the tea rack but stops short of Heizi's separate low lean-to.
        static void LiGallery(Transform p, Kit k, float dz)
        {
            var b = new Joinery();
            float f = 2.9f + dz;
            Material darkWood = LiFinish(k, "H01_ShadowTimber", new Color(.281f, .173f, .100f));
            Material warmWood = LiFinish(k, "H01_WarmRafter", new Color(.363f, .235f, .144f));
            Material wornEdge = LiFinish(k, "H01_WornWoodEdge", new Color(.432f, .300f, .184f), .17f);
            Material plaster = LiFinish(k, "H01_WarmLimewash", new Color(.779f, .721f, .627f));
            Material ash = LiFinish(k, "H01_ColdRiverStone", new Color(.505f, .529f, .537f));
            Material brown = LiFinish(k, "H01_WarmRiverStone", new Color(.55f, .517f, .446f));
            Material joint = LiFinish(k, "H01_RecessedMortar", new Color(.352f, .375f, .374f));
            Material teaGreen = LiFinish(k, "H01_ShadeLeaf", new Color(.228f, .308f, .142f));
            Material springLeaf = LiFinish(k, "H01_SpringLeaf", new Color(.340f, .393f, .181f));
            Material brass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Car2Counter/Brass_Warm.mat");
            if (!brass) brass = k.trim;
            LiShellFinish(p, k, plaster, warmWood);
            LiFrontDoor(b, k, darkWood, warmWood, wornEdge, ash, f);
            LiStoneYard(p, b, darkWood, ash, brown, joint, f);
            LiRoofDrain(b, k, darkWood, ash, brown);
            LiWorkBench(p, b, k, darkWood, warmWood, wornEdge, teaGreen, springLeaf);
            b.Part(k.tile, -1.98f, 2.707f, 1.701f, 6.64f, .117f, 2.17f, -13);
            b.Part(warmWood, -1.98f, 2.353f, .91f, 6.53f, .18f, .165f);
            b.Part(warmWood, -1.98f, 2.399f, .652f, 6.67f, .113f, .092f);
            for (int i = 0; i < 14; ++i)
                b.Part(warmWood, -5.10f + .48f * i, 2.611f, 1.691f, .078f, .114f, 2.18f, -13);
            foreach (float x in new[] { -5.03f, -1.99f, 1.10f })
            {
                // Three stone shoes outside the path and the projected area of the trays.
                var column = Node(p, "WorkPorchPost", x, 1.145f, .91f);
                column.gameObject.AddComponent<BoxCollider>().size = new Vector3(.142f, 2.29f, .142f);
                b.LiStone(ash, x, .079f, .91f, .287f, .158f, .279f, 2, .18f);
                b.LiStone(brown, x, .173f, .91f, .218f, .134f, .207f, 2, .13f);
                b.Part(darkWood, x, 1.239f, .91f, .142f, 2.116f, .142f);
                b.Part(warmWood, x, 1.974f, .826f, .095f, .048f, .034f);
                b.Part(k.iron, x - .027f, .237f, .827f, .025f, .031f, .038f);
                b.Part(warmWood, x, 2.207f, .91f, .30f, .132f, .212f);
                b.Part(warmWood, x, 2.204f, 1.215f, .102f, .104f, .926f, -46);
                if (x < -.1f) b.Part(warmWood, x + .25f, 2.03f, .91f, .695f, .089f, .111f, roll: 44);
            }
            // A plank wall by the trays, a slatted windbreak and a rain chain.
            for (int i = 0; i < 15; ++i)
                b.Part(i % 5 == 2 ? wornEdge : i % 5 == 4 ? darkWood : warmWood,
                    -4.671f + .274f * i, .687f, f - .043f, .268f, .584f + .008f * (i % 3), .103f);
            foreach (float x in new[] { -4.72f, -3.59f, -1.63f, 2.34f })
                b.Part(warmWood, x, 1.731f, f - .067f, .128f, 2.712f, .152f);
            for (int i = 0; i < 7; ++i)
                b.Part(i % 4 == 1 ? wornEdge : warmWood, -5.03f, 1.438f, 1.11f + i * .223f, .064f, 1.55f, .158f, yaw: 13);
            foreach (int side in new[] { -1, 1 })
            {
                float x = DoorX + side * 3.61f;
                b.Part(warmWood, x, .648f, 5.6f + dz, .088f, .514f, 5.395f);
                foreach (float pos in new[] { .077f, 2.32f, 5.31f })
                    b.Part(warmWood, x + side * .035f, 1.756f, f + pos, .143f, 2.728f, .145f);
                ReturnWindow(b, k, side, f + 1.17f, livePane, warmWood);
                b.Part(k.tile, x + side * .26f, 2.37f, f + 3.84f, .65f, .094f, 2.91f, roll: -side * 26);
                // Slats drying under the side eave; keep the stone plinth visible.
                for (int i = 0; i < 8; ++i)
                    b.Part(i % 5 == 1 ? wornEdge : warmWood, x + side * .157f, 1.31f, f + 2.633f + i * .329f, .089f, 1.62f, .237f, -3 + i % 3);
            }
            b.Part(k.brick, -3.51f, 4.894f, 5.98f, .55f, 2.10f, .65f);
            b.Part(k.stone, -3.51f, 5.92f, 5.98f, .69f, .166f, .79f);
            b.Part(k.iron, -3.51f, 6.009f, 5.98f, .36f, .024f, .45f);
            b.Attach(p, "H01_TeaGallery");
            LiCloseAsset(p, k, brass);
        }

        // H02: a later cross-gabled addition. The outdoor dining bay and right-hand
        // bench are separate spaces; the slip-through between them stays unobstructed.
        static void AsakawaPorch(Transform p, Kit k, float dz)
        {
            var b = new Joinery();
            float f = 2.9f + dz;
            const float x = -2.63f;
            FrontJoinery(b, k, f, k.blue);
            foreach (int s in new[] { -1, 1 })
            {
                // The rear of each pitch dies into the cottage roof, below its ridge.
                b.Part(k.clay, x + s * .913f, 3.713f, 3.13f, 2.163f, .118f, 3.92f, roll: -s * 30);
                b.Rake(k.white, new Vector3(x + s * 1.62f, 3.239f, 1.531f), Vector3.left * (s * 1.62f), .935f);
                b.Part(k.timber, x + s * .885f, 3.62f, 1.229f, 2.085f, .139f, .131f, roll: -s * 30);
                b.Part(k.white, x + s * 1.564f, 3.045f, 2.415f, .126f, .466f, 1.795f);
                b.Part(k.timber, x + s * 1.56f, 2.782f, 2.348f, .159f, .167f, 1.94f);
                Box(p, "VerandaPier", x + s * 1.52f, 1.455f, 1.599f, .166f, 2.91f, .178f, k.white);
                b.Part(k.brick, x + s * 1.52f, .32f, 1.599f, .26f, .64f, .26f);
                b.Part(k.blue, x + s * 1.52f, .66f, 1.599f, .285f, .074f, .282f);
                ReturnWindow(b, k, s, f + 3.66f, livePane, k.blue);
                float wall = DoorX + s * 3.6f;
                b.Part(k.brick, wall, .606f, f + 2.70f, .095f, .429f, 5.403f);
                b.Part(k.trim, wall, .846f, f + 2.70f, .14f, .068f, 5.49f);
                b.Part(k.clay, wall + s * .225f, 2.429f, f + 3.66f, .622f, .095f, 2.25f, roll: -s * 19);
                b.Part(k.blue, wall + s * .132f, 1.59f, f + .498f, .077f, 3.121f, .077f);
            }
            b.Part(k.tile, x, 4.263f, 3.141f, .159f, .137f, 4.03f);
            b.Part(k.white, x, 3.042f, 1.59f, 3.227f, .401f, .14f);
            b.Part(k.blue, x, 2.862f, 1.495f, 3.339f, .109f, .185f);
            b.Part(k.iron, x, 3.487f, 1.493f, .947f, .423f, .091f);
            for (int i = 0; i < 4; ++i)
                b.Part(k.blue, x, 3.305f + i * .110f, 1.428f, .996f, .047f, .114f, -20);
            // Herbs in three clay pots on the shelf under the kitchen window.
            b.Part(k.blue, 2.60f, .816f, f + 3.66f, .439f, .112f, 2.01f);
            foreach (float z in new[] { 6.10f, 6.63f, 7.23f })
            {
                Drum(p, "KitchenPot", 2.695f, .985f, z, .255f, .25f, k.clay);
                Drum(p, "PotRim", 2.695f, 1.094f, z, .293f, .054f, k.clay);
                for (int i = -1; i <= 1; ++i)
                    b.Part(i == 0 ? k.tea : k.leaf, 2.701f + i * .059f, 1.206f, z, .094f, .263f, .035f, 16 * i, roll: -i * 34);
            }
            // Match the family laundry and two place settings with paired wet boots.
            foreach (int s in new[] { -1, 1 })
            {
                float bx = 1.77f + s * .137f;
                b.Part(k.iron, bx, .032f, 1.961f, .16f, .062f, .316f);
                b.Part(k.blue, bx, .097f, 1.961f, .156f, .095f, .30f);
                b.Part(k.blue, bx, .185f, 2.025f, .154f, .254f, .168f);
                b.Part(k.white, bx, .309f, 2.025f, .168f, .044f, .179f);
                b.Part(k.iron, bx, .333f, 2.025f, .114f, .014f, .125f);
            }
            b.Part(k.timber, 1.984f, .652f, 2.793f, 1.696f, .256f, .072f, 11);
            foreach (float sx in new[] { 1.316f, 2.643f })
                b.Part(k.timber, sx, .473f, 2.785f, .062f, .431f, .086f, 11);
            b.Attach(p, "H02_FamilyGable");
        }

        // H03: closed for years. A masonry return, blind vents and a torn rain hood
        // read at street scale; missing battens expose rafters, not an open doorway.
        static void AbandonedHouse(Transform p, Kit k, float dz)
        {
            var b = new Joinery();
            float f = 2.9f + dz;
            b.Part(k.stone, -3.04f, .632f, f - .036f, 3.587f, .498f, .124f);
            b.Part(k.brick, 1.657f, 1.73f, f - .036f, 1.503f, 2.67f, .111f);
            b.Part(k.timber, 0, 2.243f, f - .067f, 1.665f, .165f, .174f, roll: -1);
            for (int i = 0; i < 5; ++i)
                b.Part(i == 1 ? k.bamboo : k.timber, -2.60f, 1.235f + .2f * i, f - .145f,
                    1.34f - i % 3 * .06f, .143f, .084f, roll: i == 3 ? 9 : -2);
            b.Part(k.timber, -2.64f, 1.58f, f - .217f, .133f, 1.413f, .077f, roll: 31);
            // The broken end stops one bay short, with two exposed purlins.
            for (int i = 0; i < 7; ++i)
            {
                float x = -.89f + i * .505f;
                b.Part(k.timber, x, 2.48f - .029f * i, f - .53f, .092f, .117f, 1.21f, -21);
                if (i != 4 && i != 6)
                    b.Part(i == 3 ? k.iron : k.tile, x, 2.59f - .029f * i, f - .529f, .513f, .094f, 1.176f,
                           i == 5 ? -29 : -21, roll: -3.28f);
            }
            b.Part(k.timber, .62f, 2.78f, f - .07f, 3.38f, .154f, .13f, roll: -3.28f);
            b.Part(k.timber, 1.809f, 1.091f, f - .972f, .145f, 2.28f, .161f, roll: -6);
            foreach (int s in new[] { -1, 1 })
            {
                float x = DoorX + s * 3.6f;
                b.Part(k.stone, x, .702f, f + 2.69f, .087f, .615f, 5.39f);
                foreach (float z in new[] { 1.27f, 3.96f })
                {
                    b.Part(k.timber, x + s * .048f, 1.77f, f + z, .12f, 1.52f, 1.59f);
                    b.Part(k.brick, x + s * .116f, 1.77f, f + z, .076f, 1.33f, 1.39f);
                    b.Part(k.stone, x + s * .084f, 2.54f, f + z, .225f, .14f, 1.82f);
                    b.Part(k.iron, x + s * .163f, 2.308f, f + z, .033f, .186f, .742f);
                    for (int j = -1; j <= 1; ++j)
                        b.Part(k.brick, x + s * .175f, 2.308f, f + z + .221f * j, .041f, .196f, .083f);
                }
                // External fretwork and shoring are distinct from the intact cottage frame.
                b.Part(k.timber, x + s * .145f, 1.939f, f + 2.566f, .148f, 2.148f, .153f, 6);
                b.Part(k.timber, x + s * .199f, 1.851f, f + 2.89f, .106f, 2.352f, .156f, 29);
            }
            for (int i = 0; i < 8; ++i)
            {
                float x = 1.136f + .115f * i;
                float h = .31f + (i % 4) * .185f;
                b.Part(k.tea, x, h * .48f, f - .287f, .068f, h, .052f, roll: -10 + 4 * i);
                b.Part(i % 2 == 0 ? k.leaf : k.tea, x, h * .87f, f - .26f, .246f, .069f, .143f, 18, 12 * i, -20 + i * 6);
            }
            b.Attach(p, "H03_SettledHood");
        }

        static void House(Transform p, string id, Kit k)
        {
            bool cold = id == "H03";
            // Keep the door axis, the 1.8 m clear throat and every roof inside its own pad.
            float dz = cold ? -.86f : id == "H01" ? -.18f : .19f;
            k.Cottage(p, cold, dz, id == "H02");
            if (cold) AbandonedHouse(p, k, dz);
            else if (id == "H01") LiGallery(p, k, dz);
            else AsakawaPorch(p, k, dz);
            if (id != "H01") Box(p, "Sill", 0, .046f, 2.665f + dz, 1.42f, .092f, .27f, k.stone, false);
            // hipped roof front rises 0.829 m over 1.344 m, starting at z=2.40, y=3.13
            if (id != "H01")
                Box(p, cold ? "TileLoss_Proxy" : "RepairedGreyTiles", -2.15f, 3.618f, 3.15f + dz,
                    cold ? .69f : 1.26f, .052f, .82f, cold ? k.iron : k.stone, false)
                    .localRotation = Quaternion.Euler(-31.67f, 0, 0);
            if (cold)
            {
                foreach (int sign in new[] { -1, 1 })
                    Box(p, "Board", 0, 1.13f, 2.76f + dz + sign * .025f, 1.62f, .16f, .04f, k.timber, false)
                        .localRotation = Quaternion.Euler(0, 0, sign * 33);
                for (int i = 0; i < 5; i++)
                    Crown(p, "Overgrowth", -4.4f + .52f * i, .14f, 2.46f + dz - .17f * (i % 2),
                          .76f, .40f + .22f * (i % 3), .51f, i % 2 == 0 ? k.foliage : k.leaf);
                return; // no Entry, prompt, quest or false door trigger
            }
            Node(p, "Porch", 0, 0, 2.18f + dz);
            Pavers(p, k, 4, .52f + dz * .21f);
            if (id == "H01")
            {
                Drum(p, "Heizi_Bowl", 1.23f, .081f, 2.17f, .39f, .162f, k.blue);
                Drum(p, "BowlInside", 1.23f, .163f, 2.17f, .31f, .009f, k.iron);
                Node(p, "DogRest", 1.84f, 0, 2.10f);
                // A sheltered spot beside the enamel dish. Keep the resting spot open.
                Box(p, "ReedMat", 2.00f, .016f, 1.88f, .91f, .032f, .79f, k.bamboo, false);
                Box(p, "LeanTo", 1.93f, 1.17f, 1.94f, 1.62f, .09f, 1.42f, k.tile, false)
                    .localRotation = Quaternion.Euler(-14, 0, 0);
                foreach (float x in new[] { 1.25f, 2.61f })
                    Box(p, "LeanToPost", x, .51f, 1.40f, .075f, 1.02f, .075f, k.timber);
            }
            else
            {
                // Outside dining table and two stools; the cottage itself is still a solid mesh.
                Box(p, "FamilyTable", -2.60f, .76f, 2.18f, 1.45f, .09f, .73f, k.timber);
                Box(p, "TablePlinth", -2.60f, .36f, 2.18f, .34f, .72f, .31f, k.timber);
                for (int i = 0; i < 2; i++)
                {
                    float x = -2.98f + i * .76f;
                    Drum(p, "PlaceSetting", x, .85f, 2.18f, .18f, .096f, k.white);
                    Drum(p, "Stool", x, .20f, 1.49f, .39f, .4f, k.timber, true);
                }
                foreach (float x in new[] { -4.85f, -1.53f })
                    Drum(p, "LaundryPost", x, 1.12f, .71f, .092f, 2.24f, k.timber, true);
                Box(p, "DryingRail", -3.19f, 2.10f, .71f, 3.42f, .035f, .035f, k.timber, false);
                Box(p, "Towel", -4.19f, 1.73f, .71f, .73f, .79f, .055f, k.white, false);
                Box(p, "ApronDrying", -3.12f, 1.54f, .71f, .86f, 1.14f, .05f, k.blue, false);
                Box(p, "Hem", -3.12f, 1.08f, .71f, .865f, .048f, .061f, k.white, false);
                foreach (float x in new[] { -4.43f, -3.94f, -3.44f, -2.82f })
                    Box(p, "Peg", x, 2.095f, .68f, .034f, .133f, .056f, k.timber, false);
                Drum(p, "Kettle", -2.61f, .934f, 2.34f, .206f, .26f, k.blue);
                Drum(p, "KettleLid", -2.61f, 1.073f, 2.34f, .22f, .023f, k.white);
                Box(p, "BambooAwning", 1.97f, 2.58f, 2.21f, 2.12f, .065f, 1.68f, k.bamboo, false)
                    .localRotation = Quaternion.Euler(-13, 0, 0);
                foreach (float x in new[] { 1.11f, 2.82f })
                    Box(p, "CanopyPost", x, 1.21f, 1.53f, .087f, 2.42f, .087f, k.timber);
                Box(p, "PorchBench", 1.98f, .35f, 2.55f, 1.69f, .11f, .45f, k.timber);
                foreach (float x in new[] { 1.31f, 2.65f })
                    Box(p, "BenchFoot", x, .15f, 2.55f, .12f, .30f, .35f, k.stone, false);
            }
        }

        static void Pavers(Transform p, Kit k, int count, float step)
        {
            for (int i = 0; i < count; ++i)
            {
                float offset = (i % 3 - 1) * .065f;
                Box(p, "WornFlag", offset, .003f, .49f + step * i,
                    1.19f + offset, .018f, step * .79f, i % 3 == 1 ? k.trim : k.stone, false)
                    .localRotation = Quaternion.Euler(0, offset * 43, 0);
            }
        }

        // Open slatted rack with shallow split-bamboo trays. One collider for the rack itself.
        static void TeaRack(Transform p, Kit k, float x, float z, float yaw)
        {
            var rack = Node(p, "TeaRack", x, 0, z);
            rack.localRotation = Quaternion.Euler(0, yaw, 0);
            var body = rack.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0, .44f, 0);
            body.size = new Vector3(2.69f, .88f, .87f);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int end in new[] { -1, 1 })
                    Box(rack, "Leg", side * 1.17f, .38f, end * .31f, .075f, .76f, .075f, k.timber, false);
                Box(rack, "Rail", 0, .77f, side * .27f, 2.70f, .082f, .075f, k.timber, false);
            }
            for (int i = -1; i <= 1; ++i)
            {
                Drum(rack, "WovenTray", .89f * i, .85f, 0, .85f, .097f, k.bamboo);
                Drum(rack, "TeaLeaves", .89f * i, .901f, 0, .757f, .012f, i == 1 ? k.leaf : k.tea);
            }
        }

        static void Square(Transform p, Kit k)
        {
            // Use the existing corridor broadleaf, including its authored branches & vertex shading.
            var tree = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/World/WF_Tree_Broadleaf_A.fbx");
            if (!tree || tree.GetComponentsInChildren<Collider>(true).Length != 0 ||
                tree.GetComponentsInChildren<MonoBehaviour>(true).Length != 0)
                throw new InvalidOperationException("Review broadleaf mesh before staging.");
            var locust = Object.Instantiate(tree, p, false);
            locust.name = "OldLocust";
            locust.transform.localPosition = new Vector3(1.60f, 0, 5.05f);
            locust.transform.localScale = Vector3.Scale(locust.transform.localScale, new Vector3(1.32f, 1.24f, 1.32f));
            foreach (var r in locust.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string slot = Kit.Slot(mats[i]);
                    mats[i] = slot == "Mat_Bark" ? k.bark : slot == "Mat_BroadleafDark" ? k.foliage : k.leaf;
                }
                r.sharedMaterials = mats;
            }
            var trunk = p.gameObject.AddComponent<BoxCollider>();
            trunk.center = new Vector3(1.60f, 2.03f, 5.05f);
            trunk.size = new Vector3(.94f, 4.06f, .94f);
            Pavers(p, k, 6, .55f);
            TeaRack(p, k, -3.41f, 3.65f, 13);
            Box(p, "TerraceWall", -5.47f, .31f, 5.19f, .37f, .62f, 5.96f, k.stone);
            Box(p, "TerraceReturn", -3.57f, .31f, 8.00f, 3.46f, .62f, .34f, k.stone);
            Box(p, "WallCoping", -5.47f, .66f, 5.19f, .43f, .09f, 6.03f, k.trim, false);
            Box(p, "BrickSeat", 2.31f, .225f, 3.94f, 3.31f, .45f, .53f, k.brick);
            Box(p, "BrickReturn", 3.70f, .225f, 5.02f, .53f, .45f, 1.63f, k.brick);
            Box(p, "OldGatepost_霧峰村", -4.36f, 1.19f, 1.22f, .83f, 2.38f, .70f, k.stone);
            Box(p, "GateCap", -4.36f, 2.41f, 1.22f, .96f, .14f, .83f, k.tile, false);
            Box(p, "PlaqueFrame", -4.36f, 1.32f, .84f, .66f, 1.87f, .094f, k.timber, false);
            Box(p, "PlaquePanel", -4.36f, 1.32f, .78f, .55f, 1.74f, .042f, k.bamboo, false);
            var marker = Node(p, "霧峰村", -4.36f, 1.32f, .753f);
            if (k.font && k.font.HasCharacter('霧') && k.font.HasCharacter('峰') && k.font.HasCharacter('村'))
            {
                var text = marker.gameObject.AddComponent<TextMesh>();
                text.font = k.font; text.fontSize = 80; text.characterSize = .046f;
                text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
                text.text = "霧\n峰\n村"; text.color = new Color(.19f, .13f, .08f);
                text.GetComponent<Renderer>().sharedMaterial = k.font.material;
            }
            else Debug.LogWarning("[WF homes] Marker text unavailable. Check MiSans import or glyph coverage.");
            foreach (float x in new[] { -4.32f, -3.52f })
            {
                Drum(p, "TeaBasket", x, .30f, 6.19f, .73f, .60f, k.bamboo, true);
                Drum(p, "Hoop", x, .55f, 6.19f, .76f, .048f, k.timber);
                Drum(p, "BasketFill", x, .605f, 6.19f, .64f, .023f, k.tea);
            }
            Node(p, "Pickup_Wait", 1.88f, 0, 2.81f);
            Node(p, "Pickup_Child", .75f, 0, 2.01f);
        }

        static void Factory(Transform p, Kit k)
        {
            // Full-length ventilated monitor, sealed roller door and disused loading bay.
            // The main body and chimney keep their previous collision envelopes.
            var b = new Joinery();
            var body = Node(p, "ClosedTeaWorks", 0, 2.24f, 4.39f).gameObject.AddComponent<BoxCollider>();
            body.size = new Vector3(12f, 4.48f, 7f);
            b.Part(k.brick, 0, 2.24f, 4.39f, 12f, 4.48f, 7f);
            b.Part(k.stone, 0, .237f, 4.39f, 12.13f, .474f, 7.14f);
            b.Part(k.brick, 0, 5.145f, 4.39f, 11.95f, 1.57f, 1.68f);
            foreach (int s in new[] { -1, 1 })
            {
                float z = 4.39f + s * 2.28f;
                b.Part(k.tile, 0, 4.853f, z, 12.45f, .136f, 3.28f, s * 14);
                b.Part(k.iron, 0, 6.045f, 4.39f + s * .546f, 12.26f, .121f, 1.19f, s * 18);
                b.Part(k.iron, 0, 4.408f, 4.39f + s * 3.84f, 12.47f, .167f, .104f);
                for (int i = -8; i <= 8; ++i)
                    b.Part(k.iron, i * .748f, 4.928f, z, .055f, .053f, 3.27f, s * 14);
                // No warm glazing at the idle works. Three close louvres run the
                // length of each face, with mullions on the structural grid.
                b.Part(k.iron, 0, 5.539f, 4.39f + s * .849f, 11.62f, .68f, .066f);
                for (int i = -1; i <= 1; ++i)
                    b.Part(k.stone, 0, 5.554f + .182f * i, 4.39f + s * .912f, 11.65f, .055f, .16f, s * 16);
                for (int i = -5; i <= 5; ++i)
                    b.Part(k.iron, i * 1.15f, 5.552f, 4.39f + s * .964f, .089f, .65f, .119f);
                foreach (int end in new[] { -1, 1 })
                {
                    b.Rake(k.brick, new Vector3(end * 5.98f, 4.462f, 4.39f + s * 3.496f),
                        Vector3.back * (2.695f * s), .677f);
                    b.Rake(k.brick, new Vector3(end * 5.93f, 5.923f, 4.39f + s * .838f),
                        Vector3.back * (.838f * s), .249f);
                }
                // Pier, three steel-sash windows and apron on each long return.
                foreach (float bay in new[] { 2.10f, 4.39f, 6.68f })
                {
                    b.Part(k.iron, s * 6.021f, 2.442f, bay, .068f, 1.87f, 1.652f);
                    for (int i = -1; i <= 1; ++i)
                        b.Part(k.stone, s * 6.079f, 2.447f, bay + i * .403f, .058f, 1.86f, .045f);
                    b.Part(k.stone, s * 6.08f, 2.932f, bay, .063f, .044f, 1.645f);
                    b.Part(k.stone, s * 6.076f, 1.479f, bay, .207f, .107f, 1.848f);
                }
                foreach (float x in new[] { 1.884f, 3.565f, 5.82f })
                    b.Part(k.stone, x * s, 2.254f, .814f, .243f, 4.512f, .235f);
                foreach (float x in new[] { 2.74f, 4.65f })
                {
                    b.Part(k.iron, s * x, 2.42f, .857f, 1.141f, 1.60f, .09f);
                    b.Part(k.stone, s * x, 2.42f, .797f, .049f, 1.64f, .045f);
                    b.Part(k.stone, s * x, 2.72f, .797f, 1.15f, .041f, .045f);
                    b.Part(k.stone, s * x, 1.60f, .774f, 1.34f, .125f, .23f);
                }
                b.Part(k.iron, s * 2.111f, 3.441f, .54f, .091f, .094f, .784f, -38);
                b.Part(k.iron, s * 1.746f, 1.718f, .741f, .121f, 3.456f, .135f);
            }
            b.Part(k.iron, 0, 6.234f, 4.39f, 12.33f, .115f, .163f);
            b.Part(k.iron, 0, 1.675f, .749f, 3.52f, 3.35f, .175f);
            for (int i = 0; i < 17; ++i)
                b.Part(k.iron, 0, .137f + .188f * i, .638f, 3.41f, .061f, .081f, -21);
            b.Part(k.stone, 0, 3.45f, .696f, 3.924f, .30f, .345f);
            b.Part(k.blue, 0, 3.76f, .575f, 5.22f, .098f, .733f, -12);
            b.Part(k.iron, 0, 3.644f, .249f, 5.243f, .116f, .087f);
            b.Part(k.iron, -5.48f, 2.173f, .654f, .104f, 4.35f, .112f);
            b.Part(k.blue, -5.46f, 1.227f, .519f, .433f, .566f, .223f);
            for (int i = 0; i < 3; ++i)
                b.Part(k.iron, -5.46f, 1.23f + i * .063f, .406f, .275f, .025f, .049f, -16);
            // The flue shaft uses continuous masonry UVs, not a single 13 m stretch.
            var stack = Node(p, "IdleChimney", -6.82f, 6.5f, 5.74f).gameObject.AddComponent<BoxCollider>();
            stack.size = new Vector3(1.04f, 13f, 1.04f);
            b.Shaft(k.brick, stack.transform.localPosition, .52f, 13f);
            foreach (float y in new[] { 4.11f, 7.83f, 11.59f })
                Drum(p, "FlueBand", -6.82f, y, 5.74f, 1.084f, .092f, k.iron);
            Drum(p, "BrickCap", -6.82f, 12.85f, 5.74f, 1.26f, .30f, k.stone);
            Drum(p, "ColdFlue", -6.82f, 13.01f, 5.74f, .85f, .028f, k.iron);
            b.Attach(p, "T01_ColdMonitor");
        }

        [MenuItem(Menu + "3 Audit in Play")]
        public static void Audit()
        {
            if (!EditorApplication.isPlaying || !built)
                throw new InvalidOperationException("No live preview owned by this editor session.");
            Physics.SyncTransforms();
            var scene = built.scene;
            var physics = scene.GetPhysicsScene();
            var hits = new Collider[64];
            int warnings = 0;
            foreach (var lot in Lots)
            {
                var p = built.transform.Find(lot.Id);
                if (!p) throw new InvalidOperationException("Lost plot: " + lot.Id);
                if (lot.Id == "H01") VerifyRepair(p.Find(RepairNode));
                else if (lot.Id.StartsWith("H", StringComparison.Ordinal))
                {
                    var shell = p.Find("Shell_WF_Village_Cottage");
                    if (!shell) throw new InvalidOperationException("Lost FBX: " + lot.Id);
                    var body = shell.GetComponent<BoxCollider>();
                    if (!body || !body.enabled || (shell.lossyScale - Vector3.one).sqrMagnitude > 1e-6f)
                        throw new InvalidOperationException("Invalid cottage scale/body: " + lot.Id);
                    if (lot.Id == "H03")
                        foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                            foreach (var m in r.sharedMaterials)
                                if (m && (m.IsKeywordEnabled("_EMISSION") || m.name == "Wufeng_Window_Lit"))
                                    throw new InvalidOperationException("H03 still has lit material: " + m.name);
                }

                // Probe the whole apron, not a single point on the path. No editing, clearing or flattening.
                float highest = float.NegativeInfinity, lowest = float.PositiveInfinity;
                int samples = 0;
                var terrains = Terrain.activeTerrains;
                for (int i = 0; i <= 8; ++i)
                    for (int j = 0; j <= 8; ++j)
                    {
                        var q = p.TransformPoint(lot.X + (i / 8f - .5f) * lot.Width, 0,
                                Mathf.Lerp(Approach, lot.Depth, j / 8f));
                        foreach (var t in terrains)
                        {
                            if (!t || !t.terrainData || t.gameObject.scene != scene) continue;
                            Vector3 origin = t.transform.position, size = t.terrainData.size;
                            if (q.x < origin.x || q.z < origin.z || q.x > origin.x + size.x || q.z > origin.z + size.z)
                                continue;
                            float delta = t.SampleHeight(q) + origin.y - q.y;
                            highest = Mathf.Max(highest, delta); lowest = Mathf.Min(lowest, delta);
                            samples++;
                            break;
                        }
                    }

                bool publicEntry = p.Find("Entry") != null;
                int blocks = 0;
                if (publicEntry)
                {
                    int count = physics.OverlapBox(p.TransformPoint(0, 1.06f, 1.19f),
                        new Vector3(.90f, 1.01f, 1.13f), hits, p.rotation, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; ++i)
                    {
                        var h = hits[i];
                        if (!h || h is TerrainCollider) continue;
                        ++blocks;
                        Debug.LogWarning("[WF homes] " + lot.Id + " entrance overlaps " + h.name, h);
                    }
                }
                string ground = samples > 0 ? $"{lowest:F3}..{highest:F3} m" : "unverified";
                string result = $"[WF homes] {lot.Id}: terrain minus pad {ground} ({samples}/81), " +
                    (publicEntry ? $"1.8 m entrance blockers={blocks}" : "closed shell");
                if (blocks > 0 || samples < 81 || highest > .02f || lowest < -PadHeight)
                {
                    ++warnings;
                    Debug.LogWarning(result + "; manually inspect lot and approach.", p);
                }
                else Debug.Log(result, p);
            }
            Debug.Log($"[WF homes] 5 preview lots; {warnings} warnings. Walk, weather, foliage and sightlines still need review.");
        }

        static void OnPlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Remove();
        }

        static void ReleasePreviewAssets()
        {
            EditorApplication.playModeStateChanged -= OnPlayState;
            AssemblyReloadEvents.beforeAssemblyReload -= Remove;
            if (livePane) Object.Destroy(livePane);
            livePane = null;
            foreach (var mesh in plotMeshes) if (mesh) Object.Destroy(mesh);
            plotMeshes.Clear();
            foreach (var m in liMaterials) if (m) Object.Destroy(m);
            liMaterials.Clear();
        }

        [MenuItem(Menu + "4 Remove in Play")]
        public static void Remove()
        {
            if (!EditorApplication.isPlaying) return;
            ReleasePreviewAssets();
            if (!built) return;
            built.SetActive(false);
            Object.Destroy(built); // only the root owned by this session; never a name-based delete
            built = null;
        }
    }
}
#endif

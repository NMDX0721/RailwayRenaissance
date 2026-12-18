// Static, site-specific asset only. Never append preview chainage to the operating V1 route.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public static class WFSongqiaoWestPortalAuthoring
    {
        const string Menu = "Railway/World/松桥西洞门/";
        const string Parent = "Assets/Prefabs/World";
        const string Folder = Parent + "/SongqiaoWest";
        const string Name = "WF_SongqiaoWest_K08224";
        const string Model = WufengCorridorBuilder.ModelDir + "WF_Songqiao_WestPortalDetail.fbx";
        const string ScenePath = WufengCorridorBuilder.ScenePath;
        const string Seal = "SiteFit.sha256.txt";
        const int Join = 8200, West = 8224;
        static readonly float HalfSpan = (float)RailwayCorridorAlignment.RailCenterSpan * .5f;

        static void Need(bool valid, string why)
        {
            if (!valid) throw new InvalidOperationException("Songqiao west: " + why);
        }

        // The actual build scene is opened read-only as a preview. SampleAt() extrapolates
        // beyond RangeEnd, so test the boundary explicitly and only read the existing endpoint.
        static Pose ReadSite()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && PrefabStageUtility.GetCurrentPrefabStage() == null, "Wait for Edit Mode.");
            Need(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == ScenePath), "V1 is not in the build.");
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                T One<T>() where T : Component => roots.SelectMany(g => g.GetComponentsInChildren<T>(true)).Single();
                var line = One<RailwayCorridorAlignment>();
                var terrain = One<CorridorTerrainStreamer>();
                Need(One<WufengCorridorTrainBridge>().enabled && line.Segments.Count > 0 &&
                    Math.Abs(line.RangeStart + 120) < .001 && Math.Abs(line.RangeEnd - Join) < .001 &&
                    line.Stations.Any(s => s.stationId == "chashan" && Math.Abs(s.stopS - 8000) < .001 && s.endS < Join),
                    "Review production alignment, train binding or Chashan stop before adoption.");
                var seam = line.SampleAt(Join);
                Need(Math.Abs(seam.Curvature) < 1e-6 && Math.Abs(seam.GradePermille) < .01 &&
                    Math.Abs(seam.ActualCantMm) < .01, "V1 seam is no longer straight, level and unbanked.");
                var site = seam.Position + seam.Forward * (West - Join);
                Need(terrain.TrySampleHeight(site, out float elevation) && Mathf.Abs(elevation - site.y - 6.82f) < .20f,
                    $"K8+224 relief changed ({elevation - site.y:F3} m). Recheck surveyed headwall.");
                Need(!AssetDatabase.GetDependencies(ScenePath, true).Any(p => p.StartsWith(Folder + "/", StringComparison.Ordinal)),
                    "Do not install this facade in V1 before the cut and bore are approved.");
                Debug.Log($"WF_WEST_SITE_OK serialized V1 {line.RangeStart}..{line.RangeEnd}, " +
                    $"stations={line.Stations.Count}; terrain={terrain.Tiles.Count}, K8+224 relief={elevation - site.y:F3} m.");
                return new Pose(site, Quaternion.LookRotation(-seam.Forward, Vector3.up));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem(Menu + "生成静态预制体（已有则只验证）")]
        public static void Bake()
        {
            if (Directory.Exists(Folder)) { Validate(); return; }
            Need(!File.Exists(Folder) && !File.Exists(Folder + ".meta"), "Occupied path. No overwrite.");
            var active = SceneManager.GetActiveScene();
            Need(active.IsValid() && active.isLoaded && active.rootCount == 0 && SceneManager.sceneCount == 1,
                "Use one empty Edit Mode scene. Do not open V1 or a live draft.");
            var pose = ReadSite();
            string stage = null;
            GameObject kit = null;
            try
            {
                var draft = WFSongqiaoChapter4Preview.BuildTieIn();
                var src = draft.transform.Find("ChashanTieIn_K08200/WestPortal_K08224");
                Need(src && Vector3.Distance(src.position, pose.position) < .004f &&
                    Quaternion.Angle(src.rotation, pose.rotation) < .05f, "Profile recipe differs from the saved V1 seam.");
                if (!AssetDatabase.IsValidFolder(Parent))
                    Need(!Directory.Exists(Parent) && !File.Exists(Parent + ".meta") &&
                        AssetDatabase.CreateFolder("Assets/Prefabs", "World").Length > 0, "Cannot create prefab parent.");
                stage = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Parent, "WestStage_" + Guid.NewGuid().ToString("N")));
                Need(!string.IsNullOrEmpty(stage), "Cannot stage the site asset.");
                kit = new GameObject(Name);
                Extract(src, kit.transform, stage);
                Need(PrefabUtility.SaveAsPrefabAsset(kit, Prefab(stage)), "Could not save staged prefab.");
                CheckKit(stage);
                File.WriteAllLines(stage + "/" + Seal, Fingerprint(stage));
                AssetDatabase.ImportAsset(stage + "/" + Seal, ImportAssetOptions.ForceSynchronousImport);
                Need(!Directory.Exists(Folder) && !File.Exists(Folder + ".meta"), "Destination changed during bake.");
                string error = AssetDatabase.MoveAsset(stage, Folder);
                Need(string.IsNullOrEmpty(error), error);
            }
            finally
            {
                if (kit) Object.DestroyImmediate(kit);
                WFSongqiaoChapter4Preview.Clear();
            }
            ReopenAndVerify(pose);
        }

        [MenuItem(Menu + "只验证已保存资产与 V1 接口")]
        public static void Validate() => ReopenAndVerify(ReadSite());

        static string Prefab(string dir) => dir + "/" + Name + ".prefab";

        static void ReopenAndVerify(Pose pose)
        {
            Need(File.Exists(Folder + "/" + Seal) && File.ReadAllLines(Folder + "/" + Seal).SequenceEqual(Fingerprint(Folder)),
                "Source or baked asset changed. Existing files were not overwritten. Review before replacing the kit.");
            CheckKit(Folder);
            Debug.Log($"WF_WEST_PREFAB_OK {Prefab(Folder)} | world rail datum={pose.position:F3}, " +
                $"towards Chashan={pose.rotation * Vector3.forward:F5}; V1 still ends at K8+200. No operational extension.");
        }

        static Transform Node(Transform parent, string name, Vector3 position = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        static Material Stock(string key)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_" + key + ".mat");
            Need(material, "Missing material " + key);
            return material;
        }

        // Allowlist only the stake-local front. No track, tunnel, clocks, lamps, cameras,
        // terrain, debug components, floating cable runs or grates requiring a continuous drain.
        static void Extract(Transform src, Transform kit, string dir)
        {
            var fit = Node(kit, "SiteFit_K08224");
            Transform CopyFace(string what, string label, Material material, bool solid)
            {
                var tf = src.Find(what);
                Need(tf, "Missing west component " + what);
                var piece = Node(fit, label, tf.localPosition);
                piece.localRotation = tf.localRotation;
                piece.localScale = tf.localScale;
                var mesh = Object.Instantiate(tf.GetComponent<MeshFilter>().sharedMesh);
                mesh.name = label;
                mesh.hideFlags = HideFlags.None;
                mesh.colors32 = null; // discard draft-only atmospheric and lamp weights
                AssetDatabase.CreateAsset(mesh, dir + "/" + label + ".asset");
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
                if (solid) piece.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
                return piece;
            }
            CopyFace("Visible_arch_ring_not_a_blocker", "Arch", Stock("Granite_Masonry"), true);
            CopyFace("Native_elevation_headwall_infill", "Headwall", Stock("Granite_Masonry"), true);
            CopyFace("Embedded_crest_coping_not_a_terrain_cut", "Coping", Stock("StoneTrim"), false);
            var plate = CopyFace("Enamel_quoin_plate", "Plate", Stock("PaintBlue"), false);
            AddLettering(fit, plate, dir);

            var art = Object.Instantiate(src.Find("Blender_Metre_Overlay").gameObject, kit, false);
            art.name = "Stonework";
            var saved = new Dictionary<string, Material>();
            foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                string piece = renderer.name;
                if (piece.StartsWith("05_Cable_", StringComparison.Ordinal) ||
                    piece.StartsWith("07_Drain_", StringComparison.Ordinal))
                {
                    Need(renderer.transform.childCount == 0, "Review dependent services in the revised Blender file.");
                    Object.DestroyImmediate(renderer.gameObject); // transient, unlinked copy only
                    continue;
                }
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    Need(m, "Missing material slot on " + piece);
                    if (EditorUtility.IsPersistent(m)) continue;
                    Need(m.name == "Songqiao_Quoin_A" || m.name == "Songqiao_Quoin_B" || m.name == "Songqiao_Quoin_C",
                        "Unknown temporary material " + m.name);
                    if (!saved.TryGetValue(m.name, out var permanent))
                    {
                        permanent = new Material(m) { name = m.name, hideFlags = HideFlags.None };
                        AssetDatabase.CreateAsset(permanent, dir + "/" + m.name + ".mat");
                        saved.Add(m.name, permanent);
                    }
                    materials[i] = permanent;
                }
                renderer.sharedMaterials = materials;
            }
            foreach (var t in kit.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.tag = "Untagged";
                t.gameObject.hideFlags = HideFlags.None;
            }
            var datum = Node(kit, "RailDatum_K08224");
            Node(datum, "RailLeft", Vector3.left * HalfSpan);
            Node(datum, "RailRight", Vector3.right * HalfSpan);
            Node(datum, "ToChashan_1m", Vector3.forward);
            Node(datum, "ToSongqiao_1m", Vector3.back);
            Node(datum, "Crown", Vector3.up * 5.85f);
        }

        // Enamel numerals with no dynamic font, TextMesh, texture atlas or runtime script.
        static void AddLettering(Transform fit, Transform plate, string dir)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Stroke(int character, params Vector2[] points)
            {
                // Viewed from +Z: screen-right is local -X.
                Vector3 Local(Vector2 p) => new Vector3((2.5f - character) * .197f - p.x * .062f, p.y * .105f, 0f);
                for (int i = 1; i < points.Length; ++i)
                {
                    Vector3 a = Local(points[i - 1]), b = Local(points[i]);
                    var along = (b - a).normalized;
                    var normal = Vector3.Cross(Vector3.forward, along) * .011f;
                    a -= along * .004f;
                    b += along * .004f;
                    int n = vertices.Count;
                    vertices.AddRange(new[] { a - normal, b - normal, b + normal, a + normal });
                    triangles.AddRange(new[] { n, n+1, n+2, n, n+2, n+3 });
                }
            }
            Stroke(0, new(-1,-1), new(-1,1));
            Stroke(0, new(1,1), new(-1,0), new(1,-1));
            foreach (int s in new[] { -1, 1 })
                Stroke(1, new(-.5f,0), new(-1,.22f*s), new(-1,.78f*s), new(-.6f,s), new(.6f,s),
                    new(1,.78f*s), new(1,.22f*s), new(.5f,0), new(-.5f,0));
            Stroke(2, new(-.88f,0), new(.88f,0));
            Stroke(2, new(0,-.5f), new(0,.5f));
            foreach (int i in new[] { 3, 4 })
                Stroke(i, new(-1,.6f), new(-1,.78f), new(-.6f,1), new(.6f,1), new(1,.78f), new(1,.4f),
                    new(.8f,.16f), new(-1,-.8f), new(-1,-1), new(1,-1));
            Stroke(5, new(.58f,-1), new(.58f,1), new(-1,-.33f), new(1,-.33f));
            var mesh = new Mesh { name = "K8+224" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, dir + "/Chainage.asset");
            var sign = Node(fit, "Chainage", plate.localPosition + Vector3.forward * (plate.localScale.z * .5f + .004f));
            sign.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            sign.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Stock("White_Paint");
        }

        static void CheckKit(string dir)
        {
            var kit = PrefabUtility.LoadPrefabContents(Prefab(dir));
            try
            {
                Transform root = kit.transform;
                Need(root.localPosition == Vector3.zero && root.localRotation == Quaternion.identity &&
                    root.localScale == Vector3.one && root.name == Name, "Bad prefab origin or scale.");
                var refs = root.Find("RailDatum_K08224");
                Need(refs && refs.localPosition == Vector3.zero &&
                    refs.Find("RailLeft").localPosition == Vector3.left * HalfSpan &&
                    refs.Find("RailRight").localPosition == Vector3.right * HalfSpan &&
                    refs.Find("ToChashan_1m").localPosition == Vector3.forward &&
                    refs.Find("ToSongqiao_1m").localPosition == Vector3.back &&
                    refs.Find("Crown").localPosition == Vector3.up * 5.85f, "Lost measured local anchors.");
                foreach (var c in kit.GetComponentsInChildren<Component>(true))
                    Need(c && (c is Transform || c is MeshFilter || c is MeshRenderer || c is MeshCollider) &&
                        (c.hideFlags & HideFlags.DontSave) == 0 && !c.CompareTag("EditorOnly") &&
                        (c.gameObject.hideFlags & HideFlags.DontSave) == 0 && c.gameObject.activeSelf,
                        "Hidden, missing, non-static or editor-only component detected.");
                int artCount = 0, faces = 0;
                foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = mf.sharedMesh;
                    var renderer = mf.GetComponent<MeshRenderer>();
                    Need(mesh && mesh.isReadable && EditorUtility.IsPersistent(mesh) && renderer && renderer.enabled &&
                        renderer.sharedMaterials.Length == mesh.subMeshCount, "Broken mesh or renderer " + mf.name);
                    string path = AssetDatabase.GetAssetPath(mesh);
                    if (path == Model) ++artCount;
                    else Need(path.StartsWith(dir + "/", StringComparison.Ordinal), "Unowned mesh " + path);
                    foreach (var mat in renderer.sharedMaterials)
                        Need(mat && EditorUtility.IsPersistent(mat) && mat.shader && !ShaderUtil.ShaderHasError(mat.shader) &&
                            mat.shader.name != "Hidden/InternalErrorShader" && !mat.shader.name.Contains("Preview") &&
                            (mat.hideFlags & HideFlags.DontSave) == 0, "Preview or missing material on " + mf.name);
                    var points = mesh.vertices;
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    for (int i = 0; i < points.Length; i++) points[i] = m.MultiplyPoint3x4(points[i]);
                    int[] idx = mesh.triangles;
                    for (int i = 0; i < idx.Length; i += 3)
                        Need(ClearOfGauge(points[idx[i]], points[idx[i + 1]], points[idx[i + 2]]),
                            "Face enters the static sample envelope: " + mf.name);
                    faces += idx.Length / 3;
                }
                var hits = kit.GetComponentsInChildren<MeshCollider>(true);
                Need(artCount == 6 && faces > 7500 && hits.Length == 2 && hits.All(h =>
                    h.enabled && !h.isTrigger && h.sharedMesh && h.sharedMesh == h.GetComponent<MeshFilter>().sharedMesh),
                    "Incomplete static stonework or collision surface.");
                Need(root.Find("SiteFit_K08224/Headwall") && root.Find("SiteFit_K08224/Arch") &&
                    root.Find("SiteFit_K08224/Coping") && root.Find("SiteFit_K08224/Plate") &&
                    root.Find("SiteFit_K08224/Chainage"), "Missing site-fit part.");
                Debug.Log($"WF_WEST_GEOMETRY_OK {artCount} FBX pieces; {faces} triangles clear ±2.20 × 4.80 m; two colliders.");
            }
            finally { PrefabUtility.UnloadPrefabContents(kit); }
        }

        // Test entire projected triangles, not only their vertices. No assumptions about train dynamics.
        static bool ClearOfGauge(Vector2 a, Vector2 b, Vector2 c)
        {
            var center = new Vector2(0, 2.40f);
            a -= center; b -= center; c -= center;
            bool Separated(Vector2 axis)
            {
                float d = 2.20f * Mathf.Abs(axis.x) + 2.40f * Mathf.Abs(axis.y);
                float x = Vector2.Dot(axis, a), y = Vector2.Dot(axis, b), z = Vector2.Dot(axis, c);
                return (x > d && y > d && z > d) || (x < -d && y < -d && z < -d);
            }
            return Separated(Vector2.right) || Separated(Vector2.up) ||
                Separated(Vector2.Perpendicular(b-a)) || Separated(Vector2.Perpendicular(c-b)) ||
                Separated(Vector2.Perpendicular(a-c));
        }

        // Relative names survive atomic folder promotion. Fingerprint asset identities and the files
        // themselves, not a platform-dependent Library import hash. No runtime manifest loading.
        static IEnumerable<string> Fingerprint(string dir)
        {
            const string dem = WufengCorridorBuilder.TerrainAssetDir;
            var files = new SortedSet<string>(AssetDatabase.GetDependencies(Prefab(dir), true), StringComparer.Ordinal)
            {
                Prefab(dir), Model, dem + "Tile_2_-2_DEM.raw", dem + "Wufeng_8km_Alignment.json"
            };
            var rows = new List<string>();
            using var sha = SHA256.Create();
            foreach (string p in files)
            {
                // URP attaches an editor-only material version stamp as a .mat subasset.
                // It is not a component, shader or dependency of the player-side prefab.
                if (p == "Packages/com.unity.render-pipelines.universal/Editor/AssetVersion.cs") continue;
                Need(!p.Contains("/Editor/") && !p.EndsWith(".cs") && !p.EndsWith(".unity"),
                    "Non-player dependency " + p);
                if (!p.StartsWith("Assets/", StringComparison.Ordinal)) continue;
                Need(File.Exists(p), "Missing asset " + p);
                string key = p.StartsWith(dir + "/", StringComparison.Ordinal) ? "./" + p.Substring(dir.Length + 1) : p;
                using var stream = File.OpenRead(p);
                var hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                rows.Add($"{hash} {AssetDatabase.AssetPathToGUID(p)} {key}");
            }
            return rows.OrderBy(s => s, StringComparer.Ordinal);
        }
    }
}
#endif


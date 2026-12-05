using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 地表散件验收：在站房附近的一小块山坡上临时摆放待验收资产，拍单张单视角图并记录开销。
    /// 不重建、不保存场景，不改动正式的栽种。批处理入口：WufengScatterReview.Batch（不加 -quit）。
    /// 每一轮写进新的 rNN_stones 目录，已有目录从不覆盖；环境变量 SCATTER_REVIEW_OUT 可指到草稿目录。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengScatterReview
    {
        const string PendingKey = "WufengScatterReview.Pending";
        const string KitPath = "Assets/Models/World/Scatter/WF_Scatter_Stones.fbx";
        const string Root = "tools/world_review/component_03_scatter";
        const string RockShader = "Assets/Resources/Shaders/AnimeRock.shader";
        static double deadline;
        static IEnumerator drive;              // 沿线连续行车回归（SCATTER_DRIVE=1）：每个游戏帧走一步
        static int driveFrame;
        static string output;

        static WufengScatterReview()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 240.0;
            EditorApplication.update += PlayUpdate;
        }

        public static void Batch()
        {
            WufengWorldMaterials.EnsureAnimeRockMaterial();
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 240.0;
            EditorApplication.update += PlayUpdate;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void PlayUpdate()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("timeout"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4) return;
            try
            {
                if (drive == null) { Run(); if (drive == null) Finish(null); return; }
                if (Time.frameCount == driveFrame) return;
                driveFrame = Time.frameCount;
                if (!drive.MoveNext()) { drive = null; Finish(null); }
            }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= PlayUpdate;
            SessionState.SetBool(PendingKey, false);
            if (error == null) Debug.Log("WUFENG_SCATTER_REVIEW_OK " + output);
            else Debug.LogError("WUFENG_SCATTER_REVIEW_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        sealed class Model
        {
            public string kind;
            public int variant;
            public readonly Mesh[] mesh = new Mesh[3];
            public Matrix4x4 node;
            public Bounds box;             // L0 经导入节点变换后的包围盒
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static List<Model> Load(string path, string prefix)
        {
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(kit != null, "Missing " + path);
            var found = new SortedDictionary<string, Model>(StringComparer.Ordinal);
            foreach (var filter in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                var part = filter.name.Split('_');
                if (part.Length != 4 || part[0] != prefix) continue;
                string key = part[1] + "_" + part[2];
                if (!found.TryGetValue(key, out var model)) found[key] = model = new Model { kind = part[1].ToLowerInvariant(), variant = int.Parse(part[2]) };
                int lod = Mathf.Clamp(part[3][1] - '0', 0, 2);
                model.mesh[lod] = filter.sharedMesh;
                if (lod != 0) continue;
                model.node = filter.transform.localToWorldMatrix;
                var source = filter.sharedMesh.bounds;
                var box = new Bounds(model.node.MultiplyPoint3x4(source.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                    box.Encapsulate(model.node.MultiplyPoint3x4(source.center + Vector3.Scale(source.extents,
                        new Vector3((c & 1) * 2 - 1, (c >> 1 & 1) * 2 - 1, (c >> 2 & 1) * 2 - 1))));
                model.box = box;
            }
            return found.Values.ToList();
        }

        static float Height(float x, float z) => WufengCorridorBuilder.SampleTerrainHeight(new Vector3(x, 0f, z));

        static Vector3 Normal(float x, float z) =>
            new Vector3(Height(x - 0.6f, z) - Height(x + 0.6f, z), 1.2f, Height(x, z - 0.6f) - Height(x, z + 0.6f)).normalized;

        static void Run()
        {
            output = Environment.GetEnvironmentVariable("SCATTER_REVIEW_OUT");
            if (string.IsNullOrEmpty(output))
            {
                int round = 1;
                while (Directory.Exists(Root) && Directory.GetDirectories(Root, $"r{round:D2}_*").Length > 0) round++;
                output = $"{Root}/r{round:D2}_stones";
                Require(!Directory.Exists(output), "Round directory already exists: " + output);
            }
            Directory.CreateDirectory(output);

            var models = Load(KitPath, "SCT");
            var old = Load("Assets/Resources/Vegetation/WF_Veg_Kit.fbx", "VEG").Where(m => m.kind == "boulder").ToList();
            var plant = Resources.Load<Material>("Shaders/AnimeGrass");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(RockShader);
            Require(models.Count > 0 && plant != null && shader != null && shader.isSupported, "Missing models or material");
            var material = new Material(shader) { enableInstancing = true };
            var house = GameObject.Find("Wufeng_Station_Building")?.transform;
            var cam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            var turf = UnityEngine.Object.FindAnyObjectByType<WufengGrassField>();
            var litter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            Require(house != null && cam != null && turf != null && litter != null, "Scene is missing the station, camera or planting");
            Require(WufengAnimeInterior.On, "The anime outdoor look is switched off; planting would not draw");
            if (driver != null) driver.ReviewPanelVisible = false;
            if (views != null) views.WorldWalkSuspended = true;
            if (bridge != null) bridge.enabled = false;
            cam.transform.SetParent(null, true);
            var hud = GameObject.Find("Ato_Hud");
            if (hud != null) hud.SetActive(false);
            foreach (var r in cam.GetComponentsInChildren<Renderer>(false)) r.enabled = false;
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            var sun = -RenderSettings.sun.transform.forward;
            var sunFlat = new Vector3(sun.x, 0f, sun.z).normalized;

            // 找一块试验坡：10 到 24 度、周围空着、坡面朝着太阳这一侧
            Vector3 centre = default, down = default;
            bool found = false;
            int steepOk = 0, sunOk = 0;
            for (float ring = 20f; ring < 600f && !found; ring += 6f)
                for (int a = 0; a < 36 && !found; a++)
                {
                    var at = house.position + Quaternion.Euler(0f, a * 10f, 0f) * Vector3.forward * ring;
                    var grad = new Vector2(Height(at.x + 4f, at.z) - Height(at.x - 4f, at.z), Height(at.x, at.z + 4f) - Height(at.x, at.z - 4f)) / 8f;
                    float slope = Mathf.Atan(grad.magnitude) * Mathf.Rad2Deg;
                    if (slope < 9f || slope > 26f) continue;
                    steepOk++;
                    var fall = new Vector3(-grad.x, 0f, -grad.y).normalized;
                    if (Vector3.Dot(fall, sunFlat) < 0f) continue;
                    sunOk++;
                    bool free = true;
                    for (int k = 0; k < 25 && free; k++)
                    {
                        float x = at.x + (k % 5 - 2) * 2f, z = at.z + (k / 5 - 2) * 2f;
                        free = WufengSite.TileAt(x, z) != null && WufengSite.Clear(x, z, 1f) && !WufengSite.Wet(x, z, 0.5f) && !litter.Blocked(x, z, 0.5f);
                    }
                    if (!free) continue;
                    centre = new Vector3(at.x, Height(at.x, at.z), at.z);
                    down = fall;
                    found = true;
                }
            Require(found, $"No free test slope near the station (slope ok {steepOk}, facing sun {sunOk})");
            var across = Vector3.Cross(down, Vector3.up).normalized;        // 面向上坡时的右手方向
            Vector3 On(float u, float w, float lift = 0f)
            {
                var p = centre + across * u - down * w;
                p.y = Height(p.x, p.z) + lift;
                return p;
            }

            var made = new List<GameObject>();
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Reach", 240f);
            GameObject Place(Model model, Vector3 at, float yaw, float scale, bool trailDownhill = false, Material paint = null)
            {
                var go = new GameObject($"Scatter_{model.kind}_{model.variant}");
                var tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, Normal(at.x, at.z), trailDownhill ? 1f : 0.85f));
                if (trailDownhill)
                {
                    var trail = new Vector3(model.box.center.x, 0f, model.box.center.z);
                    yaw = Vector3.SignedAngle(trail, down, Vector3.up) + (yaw % 40f - 20f);
                }
                var matrix = Matrix4x4.TRS(at, tilt * Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale) * model.node;
                go.transform.SetPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
                go.transform.localScale = matrix.lossyScale;
                if (paint == null) go.transform.position += Vector3.down * Drop(model.mesh[0], go.transform.localToWorldMatrix, scale);
                go.AddComponent<MeshFilter>().sharedMesh = model.mesh[0];
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = paint != null ? paint : material;
                renderer.SetPropertyBlock(block);
                made.Add(go);
                return go;
            }
            void Clear()
            {
                foreach (var go in made) UnityEngine.Object.DestroyImmediate(go);
                made.Clear();
            }
            Model Pick(string kind, int variant) => models.Where(m => m.kind == kind).ElementAt(variant % models.Count(m => m.kind == kind));

            if (Environment.GetEnvironmentVariable("SCATTER_DRIVE") == "1")
            {
                deadline = EditorApplication.timeSinceStartup + 420.0;
                drive = Drive(cam, litter);
                return;
            }

            if (Environment.GetEnvironmentVariable("SCATTER_PROBE") == "1")
            {
                turf.enabled = false;
                litter.enabled = false;
                var at = On(0.6f, -0.2f);
                var go = Place(Pick("cluster", 0), at, 40f, 1.1f);
                var text = new StringBuilder($"probe at={at} builder={Height(at.x, at.z):F3}");
                foreach (var t in Terrain.activeTerrains)
                {
                    var o = t.transform.position;
                    var size = t.terrainData.size;
                    if (at.x < o.x || at.z < o.z || at.x > o.x + size.x || at.z > o.z + size.z) continue;
                    text.Append($" | {t.name} terrain={t.SampleHeight(at) + o.y:F3} pixelError={t.heightmapPixelError} draw={t.drawHeightmap} res={t.terrainData.heightmapResolution} size={size.x:F0}");
                }
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 8f, Vector3.down, 20f)) text.Append($" | ray {hit.collider.name} {hit.point.y:F3}");
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.enabled && r.bounds.Contains(new Vector3(at.x, r.bounds.center.y, at.z)) && Mathf.Abs(r.bounds.center.y - at.y) < 6f && r.bounds.size.x < 600f)
                        text.Append($" | renderer {r.name} y={r.bounds.min.y:F2}..{r.bounds.max.y:F2}");
                Debug.Log("WUFENG_SCATTER_PROBE " + text);
                var probeLook = at + Vector3.up * 0.2f;
                for (int k = 0; k < 4; k++)
                {
                    var side = Quaternion.Euler(0f, k * 90f, 0f) * down;
                    var from = at + side * 2.2f;
                    from.y = Height(from.x, from.z) + 0.35f;
                    Shoot(cam, $"probe_{k}", from, probeLook, 45f);
                }
                Clear();
                return;
            }

            // ---- 单类资产：一排变体，裸地，单视角
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var showOld = typeof(WufengGroundScatter).GetMethod("ShowOld", hidden);
            turf.enabled = false;
            litter.enabled = false;
            showOld.Invoke(litter, new object[] { false });

            void Row(string name, List<Model> row, Material paint = null)
            {
                float gap = 0.25f;
                float total = row.Sum(m => Mathf.Max(m.box.size.x, m.box.size.z)) + gap * (row.Count - 1);
                float u = -total * 0.5f;
                foreach (var m in row)
                {
                    float wide = Mathf.Max(m.box.size.x, m.box.size.z);
                    Place(m, On(u + wide * 0.5f, 0f), 25f + m.variant * 40f, 1f, false, paint);
                    u += wide + gap;
                }
                float away = Mathf.Max(1.5f, total * 0.78f);
                Shoot(cam, name, centre + down * away + Vector3.up * (away * 0.62f), centre + Vector3.up * 0.08f, 42f);
                if (Environment.GetEnvironmentVariable("SCATTER_MASK") == "1" && paint == null)
                {
                    Shader.SetGlobalFloat("_RockMask", 0.7f);
                    Shoot(cam, "mask_" + name, centre + down * away + Vector3.up * (away * 0.62f), centre + Vector3.up * 0.08f, 42f);
                    Shader.SetGlobalFloat("_RockMask", 0f);
                }
                Clear();
            }
            Row("00_old_round_stones_for_comparison", old, plant);
            var rounded = Load("Assets/Resources/Vegetation/WF_Rock_Round.fbx", "VEG");
            foreach (var (pass, mask, bare) in new[] { ("1_mesh", 6f, 0f), ("2_world_normal", 7f, 0f), ("3_base_material", 0f, 1f), ("4_full", 0f, 0f) })
            {
                Shader.SetGlobalFloat("_RockMask", mask);
                Shader.SetGlobalVector("_RockOff", new Vector4(0, 0, 0, bare));
                Row("20_round_" + pass, rounded);
            }
            Shader.SetGlobalFloat("_RockMask", 0f);
            Shader.SetGlobalVector("_RockOff", Vector4.zero);
            {
                var used = (IList)typeof(WufengGroundScatter).GetField("models", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(litter);
                var text = new StringBuilder();
                foreach (var item in used)
                {
                    var kind = item.GetType().GetField("kind").GetValue(item).ToString();
                    if (kind != "Boulder") continue;
                    var meshes = (Mesh[])item.GetType().GetField("mesh").GetValue(item);
                    text.Append(string.Join(",", meshes.Select(m => AssetDatabase.GetAssetPath(m).Split('/').Last() + ":" + m.name + ":" + m.GetIndexCount(0) / 3))).Append("; ");
                }
                var rockMat = (Material)typeof(WufengGroundScatter).GetField("rock", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(litter);
                Debug.Log($"WUFENG_SCATTER_INGAME material={(rockMat == null ? "null" : rockMat.shader.name)} boulders={text}");
            }
            Row("01_chunks", models.Where(m => m.kind == "chunk").ToList());
            Row("02_flat_slabs", models.Where(m => m.kind == "slab").ToList());
            Row("03_weathered_ledges", models.Where(m => m.kind == "ledge").ToList());
            Row("04_grit", models.Where(m => m.kind == "grit").ToList());
            Row("05_clusters", models.Where(m => m.kind == "cluster").ToList());

            // ---- 山坡组合：恢复植被，让草避开大石、石脚接地（复用现有的接触贴图）
            turf.enabled = true;
            litter.enabled = true;
            var solidsField = typeof(WufengGroundScatter).GetField("fixedSolids", hidden);
            var solids = (IList)solidsField.GetValue(litter);
            var thing = solidsField.FieldType.GetGenericArguments()[0];
            var kindField = thing.GetField("kind");
            int before = solids.Count;
            void Solid(Vector3 at, float radius)
            {
                var t = Activator.CreateInstance(thing);
                kindField.SetValue(t, Enum.Parse(kindField.FieldType, "Boulder"));
                thing.GetField("at").SetValue(t, at);
                thing.GetField("scale").SetValue(t, radius / 0.48f);
                solids.Add(t);
            }

            // 聚集、过渡、留白：上坡是露头岩片，中间两三堆主石，下坡拖出碎石和砂砾
            var layout = new (string kind, int variant, float u, float w, float scale, float body)[]
            {
                ("ledge", 0, -1.9f, 2.3f, 1.25f, 0.55f), ("ledge", 1, -0.5f, 2.9f, 0.85f, 0.35f),
                ("cluster", 0, -1.3f, 0.9f, 1.1f, 0.45f), ("cluster", 1, 2.5f, 0.1f, 0.85f, 0.35f), ("cluster", 2, 3.4f, 3.2f, 0.65f, 0.28f),
                ("chunk", 0, -2.5f, 1.2f, 1.2f, 0.24f), ("chunk", 1, 1.8f, 0.7f, 0.8f, 0.18f), ("chunk", 2, -3.9f, -0.6f, 0.65f, 0.12f),
                ("slab", 0, -0.2f, 1.7f, 1.1f, 0.34f), ("slab", 1, 0.4f, -1.1f, 0.75f, 0.22f), ("slab", 2, 3.1f, -0.7f, 0.7f, 0.2f),
                ("grit", 0, -0.8f, -0.4f, 1.15f, 0f), ("grit", 1, -0.3f, -1.5f, 1.0f, 0f), ("grit", 2, 2.4f, -1.2f, 1.1f, 0f),
                ("grit", 0, -2.2f, 0.1f, 0.8f, 0f), ("grit", 1, 1.2f, 0.2f, 0.7f, 0f), ("grit", 2, -1.7f, -2.2f, 0.75f, 0f),
            };
            int n = 0;
            foreach (var (kind, variant, u, w, scale, body) in layout)
            {
                var at = On(u, w);
                Place(Pick(kind, variant), at, n * 77f + 13f, scale, kind == "cluster" || kind == "grit");
                if (body > 0f) Solid(at, body);
                n++;
            }
            ((IDictionary)typeof(WufengGrassField).GetField("patches", hidden).GetValue(turf)).Clear();
            typeof(WufengGrassField).GetField("filledAt", hidden).SetValue(turf, new Vector3(1e9f, 0f, 0f));

            Shoot(cam, "06_slope_near", On(0.4f, -3.4f, 1.55f), On(-0.5f, 0.8f, 0.1f), 55f);
            Shoot(cam, "07_slope_mid", On(2.5f, -8.5f, 3.4f), On(-0.2f, 0.8f), 48f);
            Shoot(cam, "08_slope_low", On(-3.6f, -1.9f, 0.55f), On(0.2f, 1.2f, 0.2f), 52f);
            Shoot(cam, "09_slope_far", On(6f, -24f, 7f), On(0f, 0.8f), 40f);

            Clear();
            n = 0;
            foreach (var (u, w, yaw, scale) in new[] { (-1.6f, 0.9f, 20f, 1.9f), (0.9f, 0.4f, 200f, 1.5f), (2.4f, 2.2f, 110f, 2.2f), (-0.4f, -0.9f, 300f, 0.9f) })
            {
                var at = On(u, w);
                Place(rounded[n++ % rounded.Count], at, yaw, scale);
                Solid(at, 0.4f * scale);
            }
            ((IDictionary)typeof(WufengGrassField).GetField("patches", hidden).GetValue(turf)).Clear();
            typeof(WufengGrassField).GetField("filledAt", hidden).SetValue(turf, new Vector3(1e9f, 0f, 0f));
            Shoot(cam, "21_round_on_slope", On(0.4f, -3.4f, 1.55f), On(0.1f, 0.8f, 0.1f), 55f);
            {                                                // 记下这一画面近处摆了哪些散件（认左下角那类东西）
                var kit = (IList)typeof(WufengGroundScatter).GetField("models", hidden).GetValue(litter);
                var layer = typeof(WufengGroundScatter).GetField("litter", hidden).GetValue(litter);
                var text = new StringBuilder();
                foreach (var patch in ((IDictionary)layer.GetType().GetField("patches").GetValue(layer)).Values)
                {
                    var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                    if (items == null) continue;
                    for (int i = 0; i < items.Length; i++)
                    {
                        if (items[i] == null) continue;
                        foreach (var m in items[i])
                        {
                            Vector3 at = m.GetColumn(3);
                            var v = cam.WorldToViewportPoint(at);
                            if (v.z <= 0f || v.z > 6f || v.x < -0.1f || v.x > 0.4f || v.y < -0.35f || v.y > 0.35f) continue;
                            var meshes = (Mesh[])kit[i].GetType().GetField("mesh").GetValue(kit[i]);
                            text.Append($"{kit[i].GetType().GetField("kind").GetValue(kit[i])}:{meshes[0].name} view=({v.x:F2},{v.y:F2}) dist={v.z:F1}; ");
                        }
                    }
                }
                Debug.Log("WUFENG_SCATTER_CORNER " + text);
            }
            Clear();
            n = 0;
            foreach (var (kind, variant, u, w, scale, body) in layout)
            {
                var at = On(u, w);
                Place(Pick(kind, variant), at, n * 77f + 13f, scale, kind == "cluster" || kind == "grit");
                n++;
            }

            // ---- 车窗：线路旁看过去的高度与距离（模拟机位，不是在车厢里拍）
            Shoot(cam, "10_window_distance", On(2.5f, -8.5f, 3.4f), On(-1.6f, 0.8f, 0.9f), 74f);

            // ---- 顺光、逆光、黄昏
            var hero = On(-1.3f, 0.9f, 0.25f);
            Vector3 Around(Vector3 side, float far, float lift)
            {
                var q = hero + side * far;
                q.y = Height(q.x, q.z) + lift;
                return q;
            }
            Shoot(cam, "11_front_lit", Around(sunFlat, 3.2f, 1.2f), hero, 45f);
            Shoot(cam, "12_back_lit", Around(-sunFlat, 3.2f, 1.2f), hero, 45f);
            CorridorAtmosphereController.Current?.SetHour(17.6f);
            Shoot(cam, "13_dusk", On(0.4f, -3.4f, 1.55f), On(-0.5f, 0.8f, 0.1f), 55f);
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            Clear();

            // ---- 近景与材质分层调试图：相机真的靠近，不是裁切放大
            var near = Pick("cluster", 0);
            var spotAt = On(0.6f, -0.2f);
            var placed = Place(near, spotAt, 40f, 1.1f);
            float worst = 0f;
            foreach (var t in Terrain.activeTerrains)
            {
                var local = spotAt - t.transform.position;
                if (local.x < 0f || local.z < 0f || local.x > t.terrainData.size.x || local.z > t.terrainData.size.z) continue;
                worst = spotAt.y - (t.SampleHeight(spotAt) + t.transform.position.y);
            }
            var b = placed.GetComponent<MeshRenderer>().bounds;
            Debug.Log($"WUFENG_SCATTER_SEAT sample-minus-terrain={worst:F3} m, rock bottom={b.min.y - spotAt.y:F3} top={b.max.y - spotAt.y:F3} m");
            Solid(spotAt, 0.55f);                        // 和实际摆放一样压接触暗部、让草避开
            ((IDictionary)typeof(WufengGrassField).GetField("patches", hidden).GetValue(turf)).Clear();
            typeof(WufengGrassField).GetField("filledAt", hidden).SetValue(turf, new Vector3(1e9f, 0f, 0f));
            var look = spotAt + Vector3.up * 0.28f;
            var eye = look + (sunFlat * 0.8f + across * 0.55f).normalized * 1.5f + Vector3.up * 0.5f;
            Shoot(cam, "14_close", eye, look, 45f);
            {
                var local = placed.transform.worldToLocalMatrix;
                var mb = placed.GetComponent<MeshFilter>().sharedMesh.bounds;
                var sunLocal = local.MultiplyVector(sun).normalized;
                Debug.Log($"WUFENG_SCATTER_HERO eye={local.MultiplyPoint3x4(eye).ToString("F3")} look={local.MultiplyPoint3x4(look).ToString("F3")} up={local.MultiplyVector(Vector3.up).normalized.ToString("F3")} sun={sunLocal.ToString("F3")} boundsMin={mb.min.ToString("F3")} boundsMax={mb.max.ToString("F3")}");
            }
            for (int k = 0; k < 3; k++)                    // 贴地看接地：三个方向的低机位
            {
                var side = Quaternion.Euler(0f, (k - 1) * 75f, 0f) * (eye - look);
                var low = look + new Vector3(side.x, 0f, side.z).normalized * 1.5f;
                low.y = Height(low.x, low.z) + 0.22f;
                Shoot(cam, $"22_ground_contact_{k}", low, spotAt + Vector3.up * 0.14f, 40f);
                if (k != 2 || Environment.GetEnvironmentVariable("SCATTER_STRIPES") != "1") continue;
                foreach (var (tag, mask, hide) in new[] { ("mesh", 6f, Vector4.zero), ("normal", 7f, Vector4.zero), ("albedo", 1f, Vector4.zero),
                    ("no_cracks", 0f, new Vector4(0, 1, 0, 0)), ("base_only", 0f, new Vector4(0, 0, 0, 1)) })
                {
                    Shader.SetGlobalFloat("_RockMask", mask);
                    Shader.SetGlobalVector("_RockOff", hide);
                    Shoot(cam, "stripe_" + tag, low, spotAt + Vector3.up * 0.14f, 40f);
                }
                Shader.SetGlobalFloat("_RockMask", 0f);
                Shader.SetGlobalVector("_RockOff", Vector4.zero);
                var rr = placed.GetComponent<MeshRenderer>();
                var casting = rr.shadowCastingMode;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Shoot(cam, "stripe_no_selfshadow", low, spotAt + Vector3.up * 0.14f, 40f);
                rr.shadowCastingMode = casting;
            }
            if (Environment.GetEnvironmentVariable("SCATTER_HERO") == "1") { Clear(); return; }
            var off = new (string name, Vector4 value)[]
            {
                ("1_full", Vector4.zero), ("2_no_grains", new Vector4(1, 0, 0, 0)), ("3_no_cracks", new Vector4(0, 1, 0, 0)),
                ("4_no_moss", new Vector4(0, 0, 1, 0)), ("5_base_only", new Vector4(0, 0, 0, 1)),
            };
            foreach (var (name, value) in off)
            {
                Shader.SetGlobalVector("_RockOff", value);
                Shoot(cam, $"17_layer_{name}", eye, look, 45f);
            }
            Shader.SetGlobalVector("_RockOff", Vector4.zero);
            string[] passes = { "albedo", "normal", "roughness", "moss_mask", "layers" };
            for (int k = 0; k < passes.Length; k++)
            {
                Shader.SetGlobalFloat("_RockMask", k + 1f);
                Shoot(cam, $"15_debug_{k + 1}_{passes[k]}", eye, look, 45f);
            }
            Shader.SetGlobalFloat("_RockMask", 0f);
            Clear();

            // ---- 对照目标图的构图：一块主石、左右各一块、前景散石（尺寸仍在大型块石 50–200 厘米内）
            var matched = new (string kind, int variant, float u, float w, float yaw, float scale, float body)[]
            {
                ("cluster", 0, -0.7f, 0.9f, 20f, 1.7f, 0.75f), ("cluster", 1, -3.1f, 3.0f, 200f, 1.35f, 0.55f),
                ("cluster", 2, 2.6f, 1.4f, 120f, 1.0f, 0.45f), ("chunk", 1, 0.5f, 0.1f, 80f, 1.7f, 0.3f),
                ("slab", 0, -2.0f, 0.2f, 10f, 1.6f, 0.3f), ("slab", 1, -1.2f, -1.2f, 140f, 1.1f, 0.18f),
                ("slab", 2, 1.6f, -0.8f, 250f, 1.3f, 0.2f), ("chunk", 0, -3.2f, 0.4f, 300f, 0.8f, 0.15f),
                ("grit", 0, -1.6f, -0.6f, 30f, 1.2f, 0f), ("grit", 1, 0.2f, -1.0f, 170f, 1.1f, 0f),
                ("grit", 2, 1.2f, 0.3f, 260f, 1.0f, 0f), ("grit", 0, -2.6f, -1.3f, 100f, 0.9f, 0f),
            };
            foreach (var (kind, variant, u, w, yaw, scale, body) in matched)
            {
                var at = On(u, w);
                Place(Pick(kind, variant), at, yaw, scale);
                if (body > 0f) Solid(at, body);
            }
            ((IDictionary)typeof(WufengGrassField).GetField("patches", hidden).GetValue(turf)).Clear();
            typeof(WufengGrassField).GetField("filledAt", hidden).SetValue(turf, new Vector3(1e9f, 0f, 0f));
            Shoot(cam, "16_target_view", On(-3.6f, -1.9f, 0.55f), On(0.2f, 1.2f, 0.2f), 52f);
            Clear();
            while (solids.Count > before) solids.RemoveAt(solids.Count - 1);

            Debug.Log($"WUFENG_SCATTER_GROUNDING 主石地面线离地最大 {maxGap:F3} m，最大压低 {maxDrop:F3} m，压低后 85% 分位最高仍离地 {maxLeft:F3} m");
            Cost(cam, models, material, block, centre, down, across, On(0f, -9f, 3f), On(0f, 8f), slopeNote:
                $"test slope centre={centre} downhill={down} house offset={(centre - house.position).magnitude:F0} m");
        }

        /// <summary>车窗高度沿线路连续前进（每帧 0.5 米），植被和石头照游戏里那样边走边铺；每 3 米记一格画面拼成接触表。
        /// 机位是沿轨道移动的模拟车窗，不是在车厢里驾驶。</summary>
        static IEnumerator Drive(Camera cam, WufengGroundScatter litter)
        {
            var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            Require(alignment != null, "No corridor alignment");
            alignment.EnsureBuilt();
            var errors = new List<string>();
            void Heard(string text, string trace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(text);
            }
            Application.logMessageReceived += Heard;
            var olds = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => WufengSite.IsOldRock(t.name)).Select(t => t.position).ToList();
            var used = (IList)typeof(WufengGroundScatter).GetField("models", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(litter);
            Require(used.Count > 0, "Scatter kit not loaded");
            foreach (float start in new[] { 2070f, 3470f, 5170f })
            {
                var middle = alignment.SampleAt(start + 30f);
                float lean = 0f;
                foreach (var p in olds)
                    if ((p - middle.Position).sqrMagnitude < 90f * 90f) lean += Mathf.Sign(Vector3.Dot(p - middle.Position, middle.Right));
                float side = lean < 0f ? -1f : 1f;
                var sheet = new Texture2D(2560, 1800, TextureFormat.RGB24, false);
                var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
                var cell = new Texture2D(640, 360, TextureFormat.RGB24, false);
                void Aim(float s)
                {
                    var at = alignment.SampleAt(s);
                    var look = at.Forward * 0.6f + at.Right * (side * 0.8f) + Vector3.down * 0.14f;
                    cam.transform.SetPositionAndRotation(at.Position + Vector3.up * 3f, Quaternion.LookRotation(look.normalized, Vector3.up));
                    cam.fieldOfView = 60f;
                }
                rt.Create();                                     // 批处理没有后备缓冲，预热也必须画进纹理
                for (int warm = 0; warm < 40; warm++) { Aim(start); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }
                for (int step = 0; step < 120; step++)
                {
                    Aim(start + step * 0.5f);
                    var light = RenderSettings.sun;
                    Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    if (step % 6 == 0)
                    {
                        RenderTexture.active = rt;
                        cell.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
                        RenderTexture.active = null;
                        int n = step / 6;
                        sheet.SetPixels((n % 4) * 640, (4 - n / 4) * 360, 640, 360, cell.GetPixels());
                    }
                    yield return null;
                }
                File.WriteAllBytes(Path.Combine(output, $"drive_K{(int)start}.png"), sheet.EncodeToPNG());
                Debug.Log($"WUFENG_SCATTER_DRIVE K{(int)start} side={(side > 0 ? "right" : "left")} oldRocksNearby={olds.Count(p => (p - middle.Position).sqrMagnitude < 90f * 90f)} steps=120 metres=60");
                UnityEngine.Object.DestroyImmediate(sheet);
                UnityEngine.Object.DestroyImmediate(cell);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            var stones = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("CheckStone_", StringComparison.Ordinal)).OrderBy(t => t.name).ToList();
            Require(stones.Count == 3, "CheckStone count " + stones.Count);
            var heap = (stones[0].position + stones[1].position + stones[2].position) / 3f;
            var rail = alignment.SampleAt(3500f);
            var toRail = Vector3.ProjectOnPlane(-rail.Right, Vector3.up).normalized;
            var from = heap + (toRail * 0.5f + rail.Forward * 0.85f).normalized * 3.6f;
            from.y = Height(from.x, from.z) + 1.5f;
            var spare = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
            spare.Create();
            for (int warm = 0; warm < 40; warm++)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(heap - from, Vector3.up));
                cam.targetTexture = spare;
                cam.Render();
                cam.targetTexture = null;
                yield return null;
            }
            Shoot(cam, "23_check_stones", from, heap, 50f);
            Debug.Log($"WUFENG_SCATTER_CHECKSTONES renderersEnabled={stones.Count(t => t.GetComponent<Renderer>().enabled)} replaced={litter.ReplacedRocks}");
            Debug.Log($"WUFENG_SCATTER_COUNTS things={litter.Things} trees={litter.Trees} replacedRocks={litter.ReplacedRocks} teaBushes={litter.TeaBushes}");
            // ---- 游戏里实际摆放的各种岩块：每种形态找离线路最近的几处，按真实铺设结果拍
            Debug.Log($"WUFENG_SCATTER_ROCKS forms={WufengGroundScatter.RockForms} placed={string.Join(",", litter.Rocks)}");
            var hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var forms = used.Cast<object>().Select(m => (char)m.GetType().GetField("form").GetValue(m)).ToArray();
            var names = used.Cast<object>().Select(m => ((Mesh[])m.GetType().GetField("mesh").GetValue(m))[0].name).ToArray();
            for (int i = 0; i < forms.Length; i++)           // 只看岩块，别的散件不算
                if (!names[i].StartsWith("VEG_boulder_", StringComparison.Ordinal)) forms[i] = ' ';
            foreach (var (tag, s) in new[] { ("K2100", 2100f), ("K3500", 3500f), ("K5200", 5200f) })
            {
                var at = alignment.SampleAt(s);
                var stand = at.Position + Vector3.up * 3f;
                for (int warm = 0; warm < 12; warm++)
                {
                    cam.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(at.Forward, Vector3.up));
                    cam.targetTexture = spare;
                    cam.Render();
                    cam.targetTexture = null;
                    yield return null;
                }
                var found = new List<(char form, string name, Vector3 at, float size)>();
                var layer = typeof(WufengGroundScatter).GetField("litter", hidden).GetValue(litter);
                var patches = ((IDictionary)layer.GetType().GetField("patches").GetValue(layer)).Values.Cast<object>()
                    .Concat(((IList)typeof(WufengGroundScatter).GetField("fixedPatches", hidden).GetValue(litter)).Cast<object>());
                foreach (var patch in patches)
                {
                    var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                    for (int i = 0; i < items.Length; i++)
                    {
                        if (forms[i] == ' ' || items[i] == null) continue;
                        foreach (var m in items[i])
                            found.Add((forms[i], names[i], m.GetColumn(3), ((Vector3)m.GetColumn(0)).magnitude));
                    }
                }
                var near = found.Where(f => (f.at - at.Position).sqrMagnitude < 60f * 60f).ToList();
                {                                            // 岩块三角面：按绘制时同样的分级距离算；对照值是同样位置全用圆润岩
                    var meshes = used.Cast<object>().Select(m => (Mesh[])m.GetType().GetField("mesh").GetValue(m)).ToArray();
                    var round = Enumerable.Range(0, forms.Length).Where(i => forms[i] == 'r').ToList();
                    long now = 0, was = 0;
                    var fixedList = (IList)typeof(WufengGroundScatter).GetField("fixedPatches", hidden).GetValue(litter);
                    foreach (var patch in patches.ToList())
                    {
                        var bounds = (Bounds)patch.GetType().GetField("bounds").GetValue(patch);
                        var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                        float d = Mathf.Sqrt(bounds.SqrDistance(stand));
                        bool placedOnce = fixedList.Contains(patch);
                        int lod = d < (placedOnce ? 25f : 17f) ? 0 : d < (placedOnce ? 85f : 70f) ? 1 : 2;
                        for (int i = 0; i < items.Length; i++)
                        {
                            if (forms[i] == ' ' || items[i] == null || items[i].Length == 0 || d > 260f) continue;
                            now += (long)meshes[i][lod].GetIndexCount(0) / 3 * items[i].Length;
                            was += (long)round.Average(r => meshes[r][lod].GetIndexCount(0) / 3.0) * items[i].Length;
                        }
                    }
                    Debug.Log($"WUFENG_SCATTER_ROCKTRIS {tag} now={now} allRounded={was}");
                }
                Debug.Log($"WUFENG_SCATTER_NEAR {tag} " + string.Join(" ", WufengGroundScatter.RockForms.Select(c => $"{c}={near.Count(f => f.form == c)}")));
                foreach (char c in WufengGroundScatter.RockForms)
                {
                    var pick = near.Where(f => f.form == c).OrderByDescending(f => f.size - (f.at - at.Position).magnitude * 0.01f).Take(1).ToList();
                    if (pick.Count == 0) continue;
                    var target = pick[0].at + Vector3.up * 0.15f;
                    var side = Vector3.ProjectOnPlane(RenderSettings.sun.transform.forward * -1f, Vector3.up).normalized;
                    var eye = target + (Quaternion.Euler(0f, 35f, 0f) * side) * (1.4f + pick[0].size * 1.2f);
                    eye.y = Mathf.Max(Height(eye.x, eye.z) + 0.9f, target.y + 0.5f);
                    for (int warm = 0; warm < 4; warm++)
                    {
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
                        cam.targetTexture = spare;
                        cam.Render();
                        cam.targetTexture = null;
                        yield return null;
                    }
                    Shoot(cam, $"game_{tag}_{c}", eye, target, 50f);
                    Debug.Log($"WUFENG_SCATTER_SHOT {tag} {c} {pick[0].name} scale={pick[0].size:F2} at={pick[0].at}");
                }
                Shoot(cam, $"game_{tag}_window", stand, stand + at.Forward * 6f + at.Right * 8f + Vector3.down * 1.6f, 60f);
            }
            spare.Release();
            Application.logMessageReceived -= Heard;
            Debug.Log($"WUFENG_SCATTER_DRIVE errors={errors.Count} {string.Join(" | ", errors.Take(5))}");
        }

        /// <summary>按石头实际的地面线轮廓（资产地面高度上的一圈顶点，只看主石）算要压低多少，坡面起伏处不悬空。</summary>
        static float Drop(Mesh mesh, Matrix4x4 place, float scale)
        {
            var gaps = new List<float>();
            using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var d = data[0];
                using var v = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
                using var uv = new Unity.Collections.NativeArray<Vector2>(d.vertexCount, Unity.Collections.Allocator.Temp);
                using var col = new Unity.Collections.NativeArray<Color>(d.vertexCount, Unity.Collections.Allocator.Temp);
                d.GetVertices(v);
                d.GetUVs(0, uv);
                d.GetColors(col);
                for (int i = 0; i < d.vertexCount; i++)
                {
                    if (Mathf.Abs(uv[i].y) > 0.025f || col[i].a < 0.12f) continue;
                    var p = place.MultiplyPoint3x4(v[i]);
                    gaps.Add(p.y - Height(p.x, p.z));
                }
            }
            if (gaps.Count == 0) return 0f;
            gaps.Sort();
            float drop = Mathf.Clamp(gaps[(int)((gaps.Count - 1) * 0.85f)] + 0.008f, 0f, 0.045f * scale);   // 压多了脚下碎石会整个埋没
            maxGap = Mathf.Max(maxGap, gaps[gaps.Count - 1]);
            maxLeft = Mathf.Max(maxLeft, gaps[(int)((gaps.Count - 1) * 0.85f)] - drop);
            maxDrop = Mathf.Max(maxDrop, drop);
            return drop;
        }

        static float maxGap, maxDrop, maxLeft = -9f;

        static void Shoot(Camera cam, string name, Vector3 from, Vector3 to, float fov)
        {
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
            cam.fieldOfView = fov;
            var light = RenderSettings.sun;
            Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
            var rt = RenderTexture.GetTemporary(2560, 1440, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(2560, 1440, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            var target = cam.targetTexture;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 2560, 1440), 0, 0);
                var path = Path.Combine(output, name + ".png");
                Require(!File.Exists(path) || path.Replace('\\', '/').StartsWith("Library/"), "Refusing to overwrite " + path);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>散件自身开销（编辑器内估计）：600 件实例化摆在视野里，比较不画、画、画且投影三种。</summary>
        static void Cost(Camera cam, List<Model> models, Material material, MaterialPropertyBlock block, Vector3 centre,
                         Vector3 down, Vector3 across, Vector3 from, Vector3 to, string slopeNote)
        {
            const int count = 600;
            var random = new System.Random(5);
            var batches = new Dictionary<(int, int), List<Matrix4x4>>();
            long drawn = 0;
            for (int i = 0; i < count; i++)
            {
                int m = i % models.Count;
                var p = centre + across * ((float)random.NextDouble() * 40f - 20f) - down * ((float)random.NextDouble() * 60f - 10f);
                p.y = Height(p.x, p.z);
                float d = Vector3.Distance(p, from);
                int lod = d < 17f ? 0 : d < 70f ? 1 : 2;
                if (!batches.TryGetValue((m, lod), out var list)) batches[(m, lod)] = list = new List<Matrix4x4>();
                list.Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one) * models[m].node);
                drawn += models[m].mesh[lod].GetIndexCount(0) / 3;
            }
            var ready = batches.Select(b => (mesh: models[b.Key.Item1].mesh[b.Key.Item2], items: b.Value.ToArray())).ToArray();

            int mode = 0;
            var submit = new System.Diagnostics.Stopwatch();
            void Draw(ScriptableRenderContext context, Camera which)
            {
                if (which != cam || mode == 0) return;
                submit.Start();
                var settings = new RenderParams(material)
                {
                    camera = cam, matProps = block, receiveShadows = true,
                    shadowCastingMode = mode == 2 ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    worldBounds = new Bounds(centre, Vector3.one * 200f),
                };
                foreach (var (mesh, items) in ready) Graphics.RenderMeshInstanced(settings, mesh, 0, items);
                submit.Stop();
            }

            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
            cam.fieldOfView = 55f;
            var rt = RenderTexture.GetTemporary(2560, 1440, 24, RenderTextureFormat.ARGB32);
            var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            var target = cam.targetTexture;
            const int rounds = 9, frames = 40, warm = 8;
            var ms = new double[3, rounds];
            var cpu = new double[3];
            RenderPipelineManager.beginCameraRendering += Draw;
            try
            {
                cam.targetTexture = rt;
                for (int r = 0; r < rounds; r++)
                    for (int k = 0; k < 3; k++)
                    {
                        mode = r % 2 == 0 ? k : 2 - k;
                        var watch = new System.Diagnostics.Stopwatch();
                        for (int f = -warm; f < frames; f++)
                        {
                            if (f == 0) { watch.Start(); submit.Reset(); }
                            cam.Render();
                            RenderTexture.active = rt;
                            probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);      // 等 GPU 画完
                        }
                        ms[mode, r] = watch.Elapsed.TotalMilliseconds / frames;
                        cpu[mode] += submit.Elapsed.TotalMilliseconds / frames / rounds;
                    }
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= Draw;
                cam.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(probe);
            }

            double Over(int which)
            {
                var d = Enumerable.Range(0, rounds).Select(r => ms[which, r] - ms[0, r]).OrderBy(v => v).ToArray();
                return d[rounds / 2];
            }
            var report = new StringBuilder();
            report.AppendLine("散件石类开销记录，编辑器内估计，非打包版");
            report.AppendLine($"time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} unity={Application.unityVersion} render=2560x1440 hour=9.5");
            report.AppendLine(slopeNote);
            report.AppendLine($"stress: instances={count} drawCalls={ready.Length} triangles={drawn} lodDistance=17/70 m rounds={rounds} frames={frames}");
            report.AppendLine($"extra frame ms over none: noShadow={Over(1):F2} withShadow={Over(2):F2} (CPU submit ms={cpu[2]:F3})");
            report.AppendLine("materials=1 (RailwayRenaissance/AnimeRock, GPU instancing) textures=0 (颜色/法线/粗糙度全部在着色器里按世界坐标程序生成；只读取已有的生态湿度图)");
            report.AppendLine("terrain shader and sky: unchanged");
            report.AppendLine("model | triangles L0/L1/L2 | size m (x,y,z) | mesh memory KB");
            long total = 0;
            foreach (var m in models)
            {
                long bytes = m.mesh.Sum(x => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(x));
                total += bytes;
                report.AppendLine($"{m.kind}_{m.variant} | {string.Join("/", m.mesh.Select(x => x.GetIndexCount(0) / 3))} | {m.box.size.x:F2},{m.box.size.y:F2},{m.box.size.z:F2} | {bytes / 1024}");
            }
            report.AppendLine($"mesh memory total KB={total / 1024} (editor figure, includes CPU copy)");
            File.WriteAllText(Path.Combine(output, "report.txt"), report.ToString());
            Debug.Log("WUFENG_SCATTER_COST\n" + report);
        }
    }
}

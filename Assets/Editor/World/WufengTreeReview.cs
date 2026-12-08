using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 乔木现状审计（R1，只读）：在正式走廊场景里盘点所有乔木相关渲染器与散布乔木，输出清单 CSV/MD。
    /// 环境变量 TREE_OUT 指定输出目录。批处理入口 WufengTreeReview.Audit。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengTreeReview
    {
        const string PendingKey = "WufengTreeReview.Pending";
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        static double deadline;
        static IEnumerator job;
        static int jobFrame;
        static string Mode { get => SessionState.GetString("WufengTreeReview.Mode", "audit"); set => SessionState.SetString("WufengTreeReview.Mode", value); }

        static WufengTreeReview()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 900.0;
            EditorApplication.update += Tick;
        }

        public static void Audit()
        {
            Mode = "audit";
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 900.0;
            EditorApplication.update += Tick;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        public static void Shots()
        {
            Mode = "shots";
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 1500.0;
            EditorApplication.update += Tick;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("timeout"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4 || Time.frameCount == jobFrame) return;
            jobFrame = Time.frameCount;
            try
            {
                job ??= Mode == "shots" ? Shots_() : Audit_();
                if (!job.MoveNext()) Finish(null);
            }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(PendingKey, false);
            if (error == null) Debug.Log("WUFENG_TREE_REVIEW_OK"); else Debug.LogError("WUFENG_TREE_REVIEW_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        static int Tris(Mesh m) { if (m == null) return 0; long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return (int)n; }
        static string Path_(Transform t, int depth)
        {
            var parts = new List<string>();
            while (t != null && parts.Count < depth) { parts.Add(t.name); t = t.parent; }
            parts.Reverse(); return string.Join("/", parts);
        }

        static readonly string[] Keys = { "tree", "pine", "broadleaf", "lush", "sakura", "forest", "canopy", "trunk", "conifer", "foliage", "oak", "camphor" };
        static bool Treeish(string s) { s = s.ToLowerInvariant(); return Keys.Any(k => s.Contains(k)); }


        const int W = 2560, H = 1440;
        static float Ground(float x, float z)
        {
            var terrain = WufengSite.TileAt(x, z);
            return terrain == null ? 0f : terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }
        static Vector3 On(Vector3 p, float lift) => new(p.x, Ground(p.x, p.z) + lift, p.z);

        static void Save(RenderTexture rt, string path)
        {
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var act = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = act;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        sealed class Species
        {
            public string id; public Func<GameObject> make; public int count; public string note;
        }

        static IEnumerator Shots_()
        {
            var output = Environment.GetEnvironmentVariable("TREE_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/tree_shots";
            if (Directory.Exists(output) && Directory.GetFiles(output, "*.png").Length > 0) throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);
            var only = Environment.GetEnvironmentVariable("TREE_ONLY");
            bool wanted(string n) => string.IsNullOrEmpty(only) || only.Split(',').Any(o => n.StartsWith(o) || o.StartsWith(n));

            var cam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            var scatter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (cam == null || scatter == null || alignment == null || !WufengAnimeInterior.On) throw new Exception("Scene is missing camera, scatter or alignment");
            alignment.EnsureBuilt();
            if (driver != null) driver.ReviewPanelVisible = false;
            if (views != null) views.WorldWalkSuspended = true;
            if (bridge != null) bridge.enabled = false;
            cam.transform.SetParent(null, true);
            var hud = GameObject.Find("Ato_Hud"); if (hud != null) hud.SetActive(false);
            foreach (var r in cam.GetComponentsInChildren<Renderer>(false)) r.enabled = false;
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            yield return null;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int msaa = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rt.Create();
            float nearClip = cam.nearClipPlane;
            var sunDir = -RenderSettings.sun.transform.forward;
            var sunFlat = new Vector3(sunDir.x, 0f, sunDir.z).normalized;
            var side = Quaternion.Euler(0f, 90f, 0f) * sunFlat;

            void Aim(Vector3 from, Vector3 to, float fov)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                cam.fieldOfView = fov;
                Shader.SetGlobalFloat("_WufengWindShift", 3.7f - Time.timeSinceLevelLoad);   // 固定风相位，保证逐项对照同一画面
                var light = RenderSettings.sun;
                Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
            }
            IEnumerator Take(string name, Vector3 from, Vector3 to, float fov, int warm = 14)
            {
                cam.nearClipPlane = name.Contains("mouse") || name.Contains("root") || name.Contains("trunk") ? 0.05f : nearClip;
                for (int i = 0; i < warm; i++) { Aim(from, to, fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }
                Aim(from, to, fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                Save(rt, Path.Combine(output, name + ".png"));
            }

            // —— 找树 ——
            Transform[] Children(string rootName)
            {
                var root = GameObject.Find(rootName);
                return root == null ? new Transform[0] : root.transform.Cast<Transform>().ToArray();
            }
            var lush = Children("Meshy_LushTree_Forest"); var broad = Children("Meshy_Broadleaf_Forest");
            var sakura = new List<Transform>();
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("WF_Meshy_Sakura_Tree_LOD0")) sakura.Add((mr.GetComponentInParent<LODGroup>() ?? mr.GetComponent<LODGroup>())?.transform ?? mr.transform);
            }
            var report = new StringBuilder();
            report.AppendLine("# 乔木拍摄记录（自动生成）");
            report.AppendLine($"time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={W}x{H} msaa={msaa} sun={sunDir}");
            report.AppendLine($"scene trees: lush={lush.Length} broadleaf={broad.Length} sakura={sakura.Count}");

            // 让散布器在几个站点附近生成林位，再收集散布乔木实例
            var models = (IList)typeof(WufengGroundScatter).GetField("models", Hidden).GetValue(scatter);
            var treeModels = new List<int>();
            for (int i = 0; i < models.Count; i++) if (models[i].GetType().GetField("kind").GetValue(models[i]).ToString() == "Tree") treeModels.Add(i);
            var scatterTrees = new List<(Vector3 p, float s, int m)>();
            foreach (float s in new[] { 3500f, 5200f })
            {
                var stand = alignment.SampleAt(s);
                for (int w = 0; w < 40; w++)
                {
                    Aim(stand.Position + Vector3.up * 3f, stand.Position + stand.Forward * 30f + Vector3.up * 2f, 50f);
                    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null;
                }
            }
            var forestLayer = typeof(WufengGroundScatter).GetField("forest", Hidden).GetValue(scatter);
            foreach (var patch in ((IDictionary)forestLayer.GetType().GetField("patches").GetValue(forestLayer)).Values)
            {
                var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                foreach (int m in treeModels) foreach (var mat in items[m]) scatterTrees.Add((mat.GetColumn(3), mat.GetColumn(0).magnitude, m));
            }
            report.AppendLine($"scatter trees generated near stations: {scatterTrees.Count} (by model: {string.Join(", ", treeModels.Select(m => m + "=" + scatterTrees.Count(x => x.m == m)))}); scatter.Trees={scatter.Trees}");

            // —— 独立树种图：高空平台，一棵树，五个视角 ——
            var stage = new Vector3(4000f, 900f, 4000f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "TreeStageFloor";
            floor.transform.position = stage; floor.transform.localScale = new Vector3(40f, 1f, 40f);
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.38f, 0.22f) };
            floor.GetComponent<MeshRenderer>().sharedMaterial = fm;
            var scatterMat = typeof(WufengGroundScatter).GetField("material", Hidden).GetValue(scatter) as Material;

            GameObject MakeScatterTree(int m)
            {
                var model = models[m];
                var meshes = (Mesh[])model.GetType().GetField("mesh").GetValue(model);
                var node = (Matrix4x4)model.GetType().GetField("node").GetValue(model);
                var block = (MaterialPropertyBlock)model.GetType().GetField("block").GetValue(model);
                var go = new GameObject("StageScatterTree_" + m);
                var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = meshes[0];
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = scatterMat; mr.SetPropertyBlock(block);
                mr.shadowCastingMode = ShadowCastingMode.On; mr.receiveShadows = true;
                go.transform.SetPositionAndRotation(node.GetColumn(3), node.rotation);
                go.transform.localScale = node.lossyScale;
                return go;
            }
            GameObject CloneScene(Transform src) { var go = UnityEngine.Object.Instantiate(src.gameObject); go.SetActive(true); return go; }

            var species = new List<Species>();
            if (lush.Length > 0) species.Add(new Species { id = "Lush", make = () => CloneScene(lush[0]), count = lush.Length, note = "Meshy 外部模型，烘进场景" });
            if (broad.Length > 0) species.Add(new Species { id = "Broadleaf", make = () => CloneScene(broad[0]), count = broad.Length, note = "Meshy 外部模型，烘进场景" });
            if (sakura.Count > 0) species.Add(new Species { id = "Sakura", make = () => CloneScene(sakura[0]), count = sakura.Count, note = "Meshy 外部模型，车站樱花" });
            foreach (int m in treeModels) { int mm = m; species.Add(new Species { id = "ProcTree" + m, make = () => MakeScatterTree(mm), count = scatterTrees.Count(x => x.m == mm), note = "程序化散布乔木(WF_Veg_Kit VEG_tree)" }); }

            Bounds BoundsOf(GameObject go)
            {
                Bounds? b = null;
                var lg = go.GetComponent<LODGroup>();
                var rs = lg != null && lg.lodCount > 0 ? lg.GetLODs()[0].renderers.Where(r => r != null).ToArray() : go.GetComponentsInChildren<Renderer>();
                foreach (var r in rs) { if (b == null) b = r.bounds; else { var bb = b.Value; bb.Encapsulate(r.bounds); b = bb; } }
                return b ?? new Bounds(go.transform.position, Vector3.one);
            }

            foreach (var sp in species)
            {
                if (!wanted("S_" + sp.id)) continue;
                var go = sp.make();
                go.transform.position = stage + new Vector3(0f, 0.05f, 0f) + (sp.id.StartsWith("ProcTree") ? Vector3.zero : Vector3.zero);
                if (!sp.id.StartsWith("ProcTree")) go.transform.rotation = Quaternion.identity;
                var lg = go.GetComponent<LODGroup>(); if (lg != null) lg.ForceLOD(0);
                yield return null;
                var b = BoundsOf(go);
                // 贴地：把树底抬/压到地板上
                go.transform.position += new Vector3(stage.x - b.center.x, stage.y - b.min.y + 0.0f, stage.z - b.center.z);
                yield return null;
                b = BoundsOf(go);
                float h = b.size.y, c = b.center.y, baseY = b.min.y;
                var ctr = new Vector3(b.center.x, 0f, b.center.z);
                report.AppendLine($"species {sp.id}: {sp.note}; 场景数量={sp.count}; LOD0 包围盒 {b.size.x:F1}x{b.size.y:F1}x{b.size.z:F1} m");
                Vector3 Pos(float dist, float height, float yawDeg) => new Vector3(ctr.x, 0f, ctr.z) + Quaternion.Euler(0f, yawDeg, 0f) * (side * dist) + Vector3.up * (baseY + height);
                // 太阳在侧面：side 与 sunFlat 垂直，画面既有受光又有背光面
                { var tk = Take($"S_{sp.id}_1_full", Pos(h * 2.4f, h * 0.45f, 0f), new Vector3(ctr.x, baseY + h * 0.48f, ctr.z), 38f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"S_{sp.id}_2_canopy", Pos(h * 0.65f, h * 0.65f, 0f), new Vector3(ctr.x, baseY + h * 0.72f, ctr.z), 50f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"S_{sp.id}_3_trunk", Pos(h * 0.30f, h * 0.16f, 0f), new Vector3(ctr.x, baseY + h * 0.17f, ctr.z), 52f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"S_{sp.id}_4_root", Pos(h * 0.16f, h * 0.05f, 0f), new Vector3(ctr.x, baseY + h * 0.012f, ctr.z), 58f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"S_{sp.id}_5_worm", Pos(h * 0.40f, 0.15f, 0f), new Vector3(ctr.x, baseY + h * 0.75f, ctr.z), 62f); while (tk.MoveNext()) yield return null; }
                // 真逆光：相机在太阳对面
                var back = new Vector3(ctr.x, 0f, ctr.z) - sunFlat * (h * 0.85f) + Vector3.up * (baseY + h * 0.45f);
                { var tk = Take($"S_{sp.id}_6_backlit", back, new Vector3(ctr.x, baseY + h * 0.74f, ctr.z), 50f); while (tk.MoveNext()) yield return null; }
                // 自阴影消融（真逆光同机位）：基线 / 不投影 / 不接收 / LOD1 / LOD2
                if (wanted("S_" + sp.id + "_abl") || string.IsNullOrEmpty(only))
                {
                    var rends = go.GetComponentsInChildren<Renderer>();
                    var cast0 = rends.Select(r => r.shadowCastingMode).ToArray(); var recv0 = rends.Select(r => r.receiveShadows).ToArray();
                    foreach (var r in rends) r.shadowCastingMode = ShadowCastingMode.Off;
                    { var tk = Take($"S_{sp.id}_7_abl_nocast", back, new Vector3(ctr.x, baseY + h * 0.74f, ctr.z), 50f, 8); while (tk.MoveNext()) yield return null; }
                    for (int k = 0; k < rends.Length; k++) rends[k].shadowCastingMode = cast0[k];
                    foreach (var r in rends) r.receiveShadows = false;
                    { var tk = Take($"S_{sp.id}_8_abl_norecv", back, new Vector3(ctr.x, baseY + h * 0.74f, ctr.z), 50f, 8); while (tk.MoveNext()) yield return null; }
                    for (int k = 0; k < rends.Length; k++) rends[k].receiveShadows = recv0[k];
                    if (lg != null)
                    {
                        lg.ForceLOD(1); { var tk = Take($"S_{sp.id}_9_abl_lod1", back, new Vector3(ctr.x, baseY + h * 0.74f, ctr.z), 50f, 8); while (tk.MoveNext()) yield return null; }
                        lg.ForceLOD(2); { var tk = Take($"S_{sp.id}_9_abl_lod2", back, new Vector3(ctr.x, baseY + h * 0.74f, ctr.z), 50f, 8); while (tk.MoveNext()) yield return null; }
                    }
                }
                UnityEngine.Object.Destroy(go);
                yield return null;
            }
            floor.SetActive(false);

            // —— 八类标准机位（走廊里的真实位置） ——
            // 目标：站点 5200 一侧最近的一棵 Meshy 乔木；散布乔木在画面里自然出现
            var stand0 = alignment.SampleAt(5200f);
            Transform bestT = null; float bestD = 1e9f;
            foreach (var tr in lush.Concat(broad))
            {
                var d = tr.position - (stand0.Position + stand0.Right * 18f);
                if (d.magnitude < bestD) { bestD = d.magnitude; bestT = tr; }
            }
            var T = bestT != null ? bestT.position : stand0.Position + stand0.Right * 18f;
            T = On(T, 0f);
            Vector3 Eye(Vector3 target, Vector3 dir, float dist, float height)
            {
                foreach (float shrink in new[] { 1f, 0.75f, 0.55f, 0.4f })
                    foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f })
                    {
                        var d = Quaternion.Euler(0f, turn, 0f) * dir; var from = On(target - d * dist * shrink, height);
                        if (!Physics.Linecast(from, target + Vector3.up * 3f)) return from;
                    }
                return On(target - dir * dist * 0.5f, height);
            }
            var crown = T + Vector3.up * 6f;
            // 真逆光：相机在树的背阳一侧，周围要空（不钻进树干里），视线通畅；多棵树里挑第一棵放得下的
            Vector3 BackEye(out Vector3 tree)
            {
                foreach (var tr in lush.Concat(broad).OrderBy(x => (x.position - stand0.Position).sqrMagnitude).Take(60))
                {
                    var p0 = On(tr.position, 0f);
                    foreach (float dist in new[] { 18f, 14f, 10f })
                    {
                        var from = On(p0 - sunFlat * dist, 2.0f);
                        if (Physics.CheckSphere(from, 1.2f)) continue;
                        if (Physics.Linecast(from, p0 + Vector3.up * 5f)) continue;
                        tree = p0; return from;
                    }
                }
                tree = T; return Eye(T, sunFlat, 20f, 2.0f);
            }
            var shots = new List<(string name, Vector3 from, Vector3 to, float fov, float hour)>
            {
                ("1_close", Eye(T, side, 7f, 1.6f), T + Vector3.up * 4f, 55f, 9.5f),
                ("2_mid", Eye(T, side, 26f, 2.5f), crown, 45f, 9.5f),
                ("3_far", Eye(T, side, 110f, 6f), T + Vector3.up * 8f, 32f, 9.5f),
                ("4_window", stand0.Position + Vector3.up * 3f, crown, 50f, 9.5f),
                ("5_sunlit", Eye(T, -sunFlat, 20f, 2.5f), crown, 45f, 9.5f),
                ("6_backlit", BackEye(out var bt), bt + Vector3.up * 6f, 48f, 9.5f),
                ("7_dusk", Eye(T, side, 20f, 2.0f), crown, 48f, 17.6f),
                ("8_mouse_up", Eye(T, side, 12f, 0.12f), crown, 62f, 9.5f),
            };
            float[] timesOn = new float[shots.Count];
            var stats = new StringBuilder();
            stats.AppendLine("| 机位 | drawCalls | 三角面 | 顶点 | 阴影投射 | setPass | 整帧ms(有树) | 整帧ms(隐藏乔木) | 差 |");
            stats.AppendLine("|---|---|---|---|---|---|---|---|---|");
            // 每机位估算：与 LODGroup/散布器同一规则，数视锥内乔木按 LOD 的实例与三角面
            int[] LodTris(Transform tr)
            {
                var lg = tr.GetComponent<LODGroup>() ?? tr.GetComponentInChildren<LODGroup>(); var res = new int[3];
                if (lg == null) return res;
                var l = lg.GetLODs();
                for (int i = 0; i < Mathf.Min(3, l.Length); i++) res[i] = l[i].renderers.Where(r => r != null).Sum(r => Tris(r.GetComponent<MeshFilter>()?.sharedMesh));
                return res;
            }
            var lushTri = lush.Length > 0 ? LodTris(lush[0]) : new int[3]; var broadTri = broad.Length > 0 ? LodTris(broad[0]) : new int[3];
            var treeLines = new StringBuilder();
            treeLines.AppendLine("| 机位 | Meshy 实例 L0/L1/L2 | Meshy 三角面 | Meshy 投影三角(L0) | 散布乔木实例 L0/L1/L2 | 散布三角面 | 散布投影三角 | 乔木总三角 |");
            treeLines.AppendLine("|---|---|---|---|---|---|---|---|");
            void CountTrees(string name, Vector3 eye, float fov)
            {
                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                var mi = new int[3]; long mt = 0, mshadow = 0;
                foreach (var (arr, tri) in new[] { (lush, lushTri), (broad, broadTri) })
                    foreach (var tr in arr)
                    {
                        var c = tr.position + Vector3.up * 4f;
                        if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(c, new Vector3(10f, 9f, 10f)))) continue;
                        float d = Vector3.Distance(c, eye);
                        float rel = 8f / (2f * d * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));    // LODGroup 屏幕相对高度近似（树高约 8 m）
                        int lod = rel >= 0.18f ? 0 : rel >= 0.06f ? 1 : rel >= 0.01f ? 2 : -1;
                        if (lod < 0) continue;
                        mi[lod]++; mt += tri[lod]; if (lod == 0) mshadow += tri[0];
                    }
                var si2 = new int[3]; long st2 = 0, sshadow = 0;
                var fl = typeof(WufengGroundScatter).GetField("forest", Hidden).GetValue(scatter);
                foreach (var patch in ((IDictionary)fl.GetType().GetField("patches").GetValue(fl)).Values)
                {
                    var bounds = (Bounds)patch.GetType().GetField("bounds").GetValue(patch);
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                    float d = Mathf.Sqrt(bounds.SqrDistance(eye)); if (d > 750f) continue;
                    int lod = d < 30f ? 0 : d < 120f ? 1 : 2;
                    var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                    foreach (int m in treeModels)
                    {
                        var meshes = (Mesh[])models[m].GetType().GetField("mesh").GetValue(models[m]);
                        var mesh = meshes[lod] != null ? meshes[lod] : meshes[0];
                        int n = items[m].Length; if (n == 0) continue;
                        si2[lod] += n; st2 += (long)Tris(mesh) * n; if (lod < 2) sshadow += (long)Tris(mesh) * n;
                    }
                }
                treeLines.AppendLine($"| {name} | {mi[0]}/{mi[1]}/{mi[2]} | {mt} | {mshadow} | {si2[0]}/{si2[1]}/{si2[2]} | {st2} | {sshadow} | {mt + st2} |");
            }
            var sceneRoots = new[] { "Meshy_LushTree_Forest", "Meshy_Broadleaf_Forest" }.Select(GameObject.Find).Where(g => g != null).ToArray();
            for (int si = 0; si < shots.Count; si++)
            {
                var s = shots[si]; if (!wanted(s.name)) continue;
                CorridorAtmosphereController.Current?.SetHour(s.hour);
                yield return null;
                { var tk = Take("T_" + s.name, s.from, s.to, s.fov, 24); while (tk.MoveNext()) yield return null; }
                yield return null;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null;
                CountTrees(s.name, s.from, s.fov);
                var st = $"{UnityStats.drawCalls} | {UnityStats.triangles} | {UnityStats.vertices} | {UnityStats.shadowCasters} | {UnityStats.setPassCalls}";
                var on = new List<double>(); var off = new List<double>();
                for (int r = 0; r < 7; r++)
                    foreach (bool treesOn in new[] { r % 2 == 0, r % 2 != 0 })
                    {
                        foreach (var g in sceneRoots) g.SetActive(treesOn);
                        WufengGroundScatter.ReviewHide = treesOn ? -1 : 6;
                        yield return null;
                        var watch = new System.Diagnostics.Stopwatch();
                        Aim(s.from, s.to, s.fov); cam.targetTexture = rt;
                        var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                        for (int f = -2; f < 8; f++)
                        {
                            if (f == 0) watch.Start();
                            cam.Render();
                            var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32); Graphics.Blit(rt, small);
                            var act = RenderTexture.active; RenderTexture.active = small; probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                        }
                        watch.Stop(); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(probe);
                        (treesOn ? on : off).Add(watch.Elapsed.TotalMilliseconds / 8.0);
                    }
                foreach (var g in sceneRoots) g.SetActive(true);
                WufengGroundScatter.ReviewHide = -1;
                on.Sort(); off.Sort();
                stats.AppendLine($"| {s.name} | {st} | {on[3]:F2} ({on[0]:F2}..{on[6]:F2}) | {off[3]:F2} ({off[0]:F2}..{off[6]:F2}) | {on[3] - off[3]:F2} |");
                yield return null;
            }
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            // —— 叶冠自阴影斑驳：同机位（灌木评审的真逆光位）逐项改阴影参数，看斑驳是否随之变化 ——
            if (Environment.GetEnvironmentVariable("TREE_MOTTLE") == "1" && urp != null)
            {
                var bf = BindingFlags.Instance | BindingFlags.NonPublic;
                var fRes = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_MainLightShadowmapResolution", bf);
                var fSoft = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_SoftShadowsSupported", bf);
                var fCas = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_ShadowCascadeCount", bf);
                var fDist = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_ShadowDistance", bf);
                var fBias = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_ShadowDepthBias", bf);
                var fNorm = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_ShadowNormalBias", bf);
                report.AppendLine($"mottle reflection: res={fRes != null} soft={fSoft != null} cascades={fCas != null} dist={fDist != null} bias={fBias != null}");
                var from0 = new Vector3(2064.371f, 21.23807f, -2108.748f); var to0 = new Vector3(2066.254f, 21.68996f, -2108.136f);
                from0 = new Vector3(2062.6f, 21.3f, -2108.9f); to0 = new Vector3(2071f, 25.2f, -2108.1f);   // 偏向后方树冠
                WufengGroundScatter.ReviewHide = 2;                     // 先隐藏灌木，只看乔木
                var scat = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
                var fMat = typeof(WufengGroundScatter).GetField("material", Hidden);
                var origMat = fMat.GetValue(scat) as Material;
                var dbgMat = new Material(Shader.Find("RailwayRenaissance/Review/AnimeGrass_TreeDbg"));
                dbgMat.CopyPropertiesFromMaterial(origMat);
                Action<int> dbg = m => { Shader.SetGlobalFloat("_TreeShadowDbg", m); fMat.SetValue(scat, dbgMat); };
                Action undoDbg = () => { fMat.SetValue(scat, origMat); Shader.SetGlobalFloat("_TreeShadowDbg", 0); };
                var variants = new (string tag, Action apply, Action undo)[]
                {
                    ("base", () => { }, () => { }),
                    ("dbg0", () => dbg(0), undoDbg),
                    ("noleaf", () => dbg(1), undoDbg),
                    ("nocore", () => dbg(2), undoDbg),
                    ("nowood", () => dbg(3), undoDbg),
                    ("nofoliage", () => dbg(4), undoDbg),
                    ("onlywood", () => dbg(5), undoDbg),
                    ("res8192", () => fRes?.SetValue(urp, 8192), () => fRes?.SetValue(urp, 4096)),
                    ("res1024", () => fRes?.SetValue(urp, 1024), () => fRes?.SetValue(urp, 4096)),
                    ("nosoft", () => fSoft?.SetValue(urp, false), () => fSoft?.SetValue(urp, true)),
                    ("cascade1", () => fCas?.SetValue(urp, 1), () => fCas?.SetValue(urp, 4)),
                    ("dist200", () => fDist?.SetValue(urp, 200f), () => fDist?.SetValue(urp, 50f)),
                    ("bias0", () => { fBias?.SetValue(urp, 0f); fNorm?.SetValue(urp, 0f); }, () => { fBias?.SetValue(urp, 1f); fNorm?.SetValue(urp, 1f); }),
                    ("noshadow", () => RenderSettings.sun.shadows = LightShadows.None, () => RenderSettings.sun.shadows = LightShadows.Soft),
                    ("bias3", () => { fBias?.SetValue(urp, 3f); fNorm?.SetValue(urp, 3f); }, () => { fBias?.SetValue(urp, 1f); fNorm?.SetValue(urp, 1f); }),
                };
                foreach (var v in variants)
                {
                    v.apply();
                    var tk = Take("M_" + v.tag, from0, to0, 50f, 24); while (tk.MoveNext()) yield return null;
                    v.undo();
                    yield return null;
                }
                WufengGroundScatter.ReviewHide = -1;
            }
            report.AppendLine(); report.AppendLine("## 标准机位性能（编辑器整帧 CPU 墙钟；Unity 渲染统计取自最后一次 Render；隐藏=关闭场景内 Meshy 乔木与散布乔木）");
            report.Append(stats.ToString());
            report.AppendLine(); report.AppendLine("## 标准机位乔木提交量估算（Meshy 按 LODGroup 屏幕比 0.18/0.06/0.01、树高约 8 m 近似；散布按块距离 30/120 m）"); report.Append(treeLines.ToString());
            File.WriteAllText(Path.Combine(output, "report.md"), report.ToString(), new UTF8Encoding(false));
            yield return null;
        }

        static IEnumerator Audit_()
        {
            var output = Environment.GetEnvironmentVariable("TREE_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/tree_review";
            Directory.CreateDirectory(output);
            yield return null; yield return null;

            var sb = new StringBuilder();
            sb.AppendLine("# 乔木现状盘点（自动生成）");
            sb.AppendLine($"time={DateTime.Now:yyyy-MM-dd HH:mm} scene={WufengCorridorBuilder.ScenePath}");

            // 1) 场景里的乔木相关渲染器：按 (父链, 网格, 材质, 着色器) 聚合
            var rows = new Dictionary<string, (int n, int tri, int vert, long mem, string shadow, string lodgroup, string shader, string mat)>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                string chain = Path_(r.transform, 4);
                var mat = r.sharedMaterial;
                string matName = mat != null ? mat.name : "(null)";
                string meshName = mesh != null ? mesh.name : "(none)";
                if (!(Treeish(chain) || Treeish(meshName) || Treeish(matName))) continue;
                var lg = r.GetComponentInParent<LODGroup>();
                string lodInfo = "";
                if (lg != null)
                {
                    var lods = lg.GetLODs();
                    lodInfo = $"LODGroup[{lods.Length}]:" + string.Join("/", lods.Select(l => l.screenRelativeTransitionHeight.ToString("F3")));
                }
                string key = $"{(lg != null ? Path_(lg.transform.parent, 3) : Path_(r.transform.parent, 3))}|{meshName}|{matName}";
                int t = Tris(mesh), v = mesh != null ? mesh.vertexCount : 0;
                long mem = mesh != null ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh) : 0;
                rows.TryGetValue(key, out var cur);
                rows[key] = (cur.n + 1, t, v, mem, r.shadowCastingMode.ToString(), lodInfo, mat != null && mat.shader != null ? mat.shader.name : "(none)", matName);
            }
            sb.AppendLine();
            sb.AppendLine("## 场景内乔木相关渲染器（按 父链|网格|材质 聚合）");
            sb.AppendLine("| 父链 | 网格 | 材质 | 着色器 | 实例(渲染器)数 | 三角面 | 顶点 | 网格内存KB | 投影 | LOD |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var kv in rows.OrderBy(k => k.Key))
            {
                var p = kv.Key.Split('|'); var v = kv.Value;
                sb.AppendLine($"| {p[0]} | {p[1]} | {p[2]} | {v.shader} | {v.n} | {v.tri} | {v.vert} | {v.mem / 1024} | {v.shadow} | {v.lodgroup} |");
            }

            // 2) 散布乔木（WufengGroundScatter Kind.Tree）：按模型统计各 LOD 与实例数
            var scatter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            sb.AppendLine();
            sb.AppendLine("## 散布乔木（WufengGroundScatter，Kind=Tree，来源 Resources/Vegetation/WF_Veg_Kit）");
            if (scatter == null) sb.AppendLine("场景里没有 WufengGroundScatter。");
            else
            {
                var models = (IList)typeof(WufengGroundScatter).GetField("models", Hidden).GetValue(scatter);
                var counts = new Dictionary<int, long>();
                IEnumerable<object> patches()
                {
                    foreach (var name in new[] { "litter", "forest" })
                    {
                        var layer = typeof(WufengGroundScatter).GetField(name, Hidden).GetValue(scatter);
                        foreach (var p in ((IDictionary)layer.GetType().GetField("patches").GetValue(layer)).Values) yield return p;
                    }
                    foreach (var p in (IList)typeof(WufengGroundScatter).GetField("fixedPatches", Hidden).GetValue(scatter)) yield return p;
                }
                int patchCount = 0;
                foreach (var patch in patches())
                {
                    patchCount++;
                    var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                    for (int m = 0; m < items.Length; m++) { counts.TryGetValue(m, out long c); counts[m] = c + items[m].Length; }
                }
                sb.AppendLine($"已规划块数={patchCount}（仅玩家附近的块已生成，实例数是当前已生成量，不是全世界总量）；Trees 计数={scatter.Trees}");
                sb.AppendLine("| 模型索引 | 种类 | 形态 | LOD0 三角/顶点 | LOD1 | LOD2 | 网格内存KB(三LOD) | 已生成实例 |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|");
                var mat = typeof(WufengGroundScatter).GetField("material", Hidden)?.GetValue(scatter) as Material;
                for (int i = 0; i < models.Count; i++)
                {
                    var m = models[i];
                    var kind = m.GetType().GetField("kind").GetValue(m).ToString();
                    if (kind != "Tree") continue;
                    var meshes = (Mesh[])m.GetType().GetField("mesh").GetValue(m);
                    string form = m.GetType().GetField("form").GetValue(m).ToString();
                    string Cell(Mesh me) => me == null ? "-" : $"{Tris(me)}/{me.vertexCount}";
                    long mem = meshes.Where(x => x != null).Sum(x => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(x));
                    counts.TryGetValue(i, out long inst);
                    sb.AppendLine($"| {i} | {kind} | {form} | {Cell(meshes[0])} | {Cell(meshes.Length > 1 ? meshes[1] : null)} | {Cell(meshes.Length > 2 ? meshes[2] : null)} | {mem / 1024} | {inst} |");
                }
                sb.AppendLine($"散布材质：{(mat != null ? mat.name + " / " + mat.shader.name : "?")}");
            }

            // 3) 场景里所有 Renderer 的总数，作为参照
            sb.AppendLine();
            sb.AppendLine($"参照：场景内渲染器总数 {UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include).Length}，LODGroup 总数 {UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include).Length}");
            File.WriteAllText(Path.Combine(output, "inventory.md"), sb.ToString(), new UTF8Encoding(false));
            yield return null;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 乔木 R2 原型评审：把 WF_Camphor_Kit.fbx 里的三个香樟原型（young/mature/old）放到高空平台，拍独立图、近景、仰视、逆光、黄昏，并输出面数/内存。
    /// 不改场景、不改正式散布。环境变量：CAMPHOR_OUT 输出目录；CAMPHOR_ONLY 以逗号分隔的名字前缀过滤；CAMPHOR_LOD 强制 LOD（默认 0）；
    /// CAMPHOR_CUT 叶片投影的冠内深度阈值（默认 2=全部投影）。入口 WufengCamphorReview.Run。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengCamphorReview
    {
        const string PendingKey = "WufengCamphorReview.Pending";
        const string KitPath = "Assets/Models/World/CamphorProto/WF_Camphor_Kit.fbx";
        const int W = 2560, H = 1440;
        static double deadline;
        static IEnumerator job;
        static int jobFrame;

        static WufengCamphorReview()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 900.0;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 900.0;
            EditorApplication.update += Tick;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("timeout"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4 || Time.frameCount == jobFrame) return;
            jobFrame = Time.frameCount;
            try { job ??= (Environment.GetEnvironmentVariable("CAMPHOR_MODE") is string md && md.Length > 0 ? Job2(md) : Job()); if (!job.MoveNext()) Finish(null); }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(PendingKey, false);
            if (error == null) Debug.Log("WUFENG_CAMPHOR_REVIEW_OK"); else Debug.LogError("WUFENG_CAMPHOR_REVIEW_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        static void Save(RenderTexture rt, string path)
        {
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var act = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = act;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static int Tris(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return (int)n; }

        static IEnumerator Job()
        {
            var output = Environment.GetEnvironmentVariable("CAMPHOR_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/camphor_review";
            if (Directory.Exists(output) && Directory.GetFiles(output, "*.png").Length > 0) throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);
            var only = Environment.GetEnvironmentVariable("CAMPHOR_ONLY");
            bool wanted(string n) => string.IsNullOrEmpty(only) || only.Split(',').Any(o => n.StartsWith(o));
            int lod = int.TryParse(Environment.GetEnvironmentVariable("CAMPHOR_LOD"), out var l) ? l : 0;
            float cut = float.TryParse(Environment.GetEnvironmentVariable("CAMPHOR_CUT"), out var c) ? c : 2f;

            var cam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            if (cam == null) throw new Exception("no camera");
            if (driver != null) driver.ReviewPanelVisible = false;
            if (views != null) views.WorldWalkSuspended = true;
            if (bridge != null) bridge.enabled = false;
            cam.transform.SetParent(null, true);
            var hud = GameObject.Find("Ato_Hud"); if (hud != null) hud.SetActive(false);
            foreach (var r in cam.GetComponentsInChildren<Renderer>(false)) r.enabled = false;
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            yield return null;
            var urp = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int msaa = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rt.Create();
            var sunDir = -RenderSettings.sun.transform.forward;
            var sunFlat = new Vector3(sunDir.x, 0f, sunDir.z).normalized;
            var side = Quaternion.Euler(0f, 90f, 0f) * sunFlat;

            void Aim(Vector3 from, Vector3 to, float fov)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                cam.fieldOfView = fov;
                Shader.SetGlobalFloat("_WufengWindShift", 3.7f - Time.timeSinceLevelLoad);
                var light = RenderSettings.sun;
                Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
            }
            IEnumerator Take(string name, Vector3 from, Vector3 to, float fov, int warm = 10)
            {
                cam.nearClipPlane = 0.05f;
                for (int i = 0; i < warm; i++) { Aim(from, to, fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }
                Aim(from, to, fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                Save(rt, Path.Combine(output, name + ".png"));
            }

            var shader = Shader.Find("RailwayRenaissance/AnimeTree");
            if (shader == null) throw new Exception("AnimeTree shader missing");
            var mat = new Material(shader);
            mat.SetFloat("_ShadowDepthCut", cut);
            var meshes = AssetDatabase.LoadAllAssetsAtPath(KitPath).OfType<Mesh>().ToDictionary(m => m.name, m => m);
            var report = new StringBuilder();
            report.AppendLine("# 香樟原型评审记录（自动生成）");
            report.AppendLine($"time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={W}x{H} msaa={msaa} lod={lod} shadowDepthCut={cut}");
            report.AppendLine("| 网格 | 三角面 | 顶点 | 运行时内存 KB |"); report.AppendLine("|---|---|---|---|");
            foreach (var kv in meshes.OrderBy(k => k.Key))
                report.AppendLine($"| {kv.Key} | {Tris(kv.Value)} | {kv.Value.vertexCount} | {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(kv.Value) / 1024} |");

            var stage = new Vector3(4000f, 900f, 4000f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "CamphorStageFloor";
            floor.transform.position = stage; floor.transform.localScale = new Vector3(40f, 1f, 40f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.38f, 0.22f) };

            foreach (var variant in new[] { "young", "mature", "old" })
            {
                if (!wanted("C_" + variant)) continue;
                if (!meshes.TryGetValue($"VEG_camphor_{variant}_L{lod}", out var mesh)) { report.AppendLine("missing mesh " + variant); continue; }
                var go = new GameObject("Camphor_" + variant);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On; mr.receiveShadows = true;
                go.transform.position = stage + Vector3.up * 0.0f;
                yield return null;
                var b = mr.bounds; float h = b.size.y, baseY = b.min.y;
                var ctr = new Vector3(b.center.x, 0f, b.center.z);
                // 躯干附近（模型原点在根部）：近景以原点为准
                var origin = go.transform.position;
                float rad = Mathf.Max(b.size.x, b.size.z) * 0.5f;
                Vector3 Pos(float dist, float height, Vector3 dir) => new Vector3(origin.x, 0f, origin.z) + dir * dist + Vector3.up * (baseY + height);
                Vector3 Look(float height) => new Vector3(ctr.x, baseY + height, ctr.z);
                Vector3 LookO(float height) => new Vector3(origin.x, baseY + height, origin.z);
                float trunkR = variant == "young" ? 0.11f : variant == "mature" ? 0.30f : 0.50f;
                report.AppendLine($"{variant}: 包围盒 {b.size.x:F1}x{b.size.y:F1}x{b.size.z:F1} m, 三角面 {Tris(mesh)}");
                var sideV = side;
                { var tk = Take($"C_{variant}_1_full", Pos(h * 2.1f, h * 0.52f, sideV), Look(h * 0.5f), 38f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"C_{variant}_2_crown", Pos(h * 1.0f, h * 0.72f, sideV), Look(h * 0.74f), 55f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"C_{variant}_3_trunk", Pos(trunkR * 6f + 0.8f, 1.4f, sideV), LookO(1.4f), 50f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"C_{variant}_4_root", Pos(trunkR * 5f + 0.9f, 0.9f, sideV), LookO(0.2f), 55f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"C_{variant}_5_mouse_up", Pos(trunkR * 3f + 0.6f, 1.6f, sideV), LookO(h * 0.75f), 80f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"C_{variant}_6_backlit", Pos(h * 1.5f, h * 0.35f, -sunFlat), Look(h * 0.58f), 48f); while (tk.MoveNext()) yield return null; }
                { var tk = Take($"C_{variant}_7_shade", Pos(rad * 0.45f, 1.7f, sideV), Pos(rad * 1.6f, 1.7f, -sideV), 60f); while (tk.MoveNext()) yield return null; }
                if (variant == "mature")
                {
                    CorridorAtmosphereController.Current?.SetHour(17.8f);
                    yield return null;
                    { var tk = Take($"C_{variant}_8_dusk", Pos(h * 2.1f, h * 0.52f, sideV), Look(h * 0.5f), 38f); while (tk.MoveNext()) yield return null; }
                    CorridorAtmosphereController.Current?.SetHour(9.5f);
                    yield return null;
                }
                UnityEngine.Object.Destroy(go);
                yield return null;
            }
            File.WriteAllText(Path.Combine(output, "report.md"), report.ToString(), new UTF8Encoding(false));
        }

        // ———————————————————————————————— 对照与 LOD 实测 ————————————————————————————————
        static Mesh FirstMesh(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();

        sealed class Proto { public string name; public Mesh[] lod; public Material mat; public float lift; }

        static IEnumerator Job2(string mode)
        {
            var output = Environment.GetEnvironmentVariable("CAMPHOR_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/camphor_review2";
            if (Directory.Exists(output) && Directory.GetFiles(output).Length > 0) throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);
            var cam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            if (driver != null) driver.ReviewPanelVisible = false;
            if (views != null) views.WorldWalkSuspended = true;
            if (bridge != null) bridge.enabled = false;
            cam.transform.SetParent(null, true);
            var hud = GameObject.Find("Ato_Hud"); if (hud != null) hud.SetActive(false);
            foreach (var r in cam.GetComponentsInChildren<Renderer>(false)) r.enabled = false;
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            yield return null;
            var urp = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int msaa = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rt.Create();
            var rtS = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rtS.Create();
            var sunDir = -RenderSettings.sun.transform.forward;
            var sunFlat = new Vector3(sunDir.x, 0f, sunDir.z).normalized;
            var side = Quaternion.Euler(0f, 90f, 0f) * sunFlat;
            void Aim(Vector3 from, Vector3 to, float fov)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                cam.fieldOfView = fov; cam.nearClipPlane = 0.05f;
                Shader.SetGlobalFloat("_WufengWindShift", 3.7f - Time.timeSinceLevelLoad);
                var light = RenderSettings.sun;
                Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
            }
            Texture2D Grab(RenderTexture target)
            {
                var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                var act = RenderTexture.active; RenderTexture.active = target;
                tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); tex.Apply(); RenderTexture.active = act; return tex;
            }
            IEnumerator Take(string name, Vector3 from, Vector3 to, float fov, int warm = 8)
            {
                for (int i = 0; i < warm; i++) { Aim(from, to, fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }
                Aim(from, to, fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                Save(rt, Path.Combine(output, name + ".png"));
            }

            var treeMat = new Material(Shader.Find("RailwayRenaissance/AnimeTree"));
            var oldMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_Meshy_Broadleaf.mat");
            var maskMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); maskMat.SetColor("_BaseColor", Color.magenta); maskMat.color = Color.magenta;
            var kit = AssetDatabase.LoadAllAssetsAtPath(KitPath).OfType<Mesh>().ToDictionary(m => m.name, m => m);
            var protos = new List<Proto>();
            foreach (var v in new[] { "young", "mature", "old" }) protos.Add(new Proto { name = "camphor_" + v, lod = Enumerable.Range(0, 3).Select(i => kit[$"VEG_camphor_{v}_L{i}"]).ToArray(), mat = treeMat });
            const string mf = "Assets/Models/World/MeshyFoliage/";
            protos.Add(new Proto { name = "broadleaf_old", lod = Enumerable.Range(0, 3).Select(i => FirstMesh($"{mf}WF_Meshy_Broadleaf_Tree_LOD{i}.fbx")).ToArray(), mat = oldMat });
            protos.Add(new Proto { name = "broadleaf_new", lod = Enumerable.Range(0, 3).Select(i => FirstMesh($"{mf}WF_Meshy_Broadleaf_Tree_G_LOD{i}.fbx")).ToArray(), mat = oldMat });
            var rep = new StringBuilder();
            rep.AppendLine($"# 对照/LOD 实测（mode={mode}） time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} msaa={msaa}");
            rep.AppendLine("| 原型 | LOD | 三角面 | 顶点 | 内存KB | 包围盒(m) |"); rep.AppendLine("|---|---|---|---|---|---|");
            foreach (var pr in protos)
                for (int i = 0; i < 3; i++)
                {
                    if (pr.lod[i] == null) { rep.AppendLine($"| {pr.name} | {i} | 缺失 | | | |"); continue; }
                    var bb = pr.lod[i].bounds.size;
                    rep.AppendLine($"| {pr.name} | {i} | {Tris(pr.lod[i])} | {pr.lod[i].vertexCount} | {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(pr.lod[i]) / 1024} | {bb.x:F1}x{bb.y:F1}x{bb.z:F1} |");
                }

            var stage = new Vector3(4000f, 900f, 4000f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "StageFloor";
            floor.transform.position = stage; floor.transform.localScale = new Vector3(60f, 1f, 60f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.38f, 0.22f) };

            GameObject Spawn(Proto pr, int lod, Vector3 at, float yaw = 0f, Material mat = null)
            {
                var go = new GameObject($"{pr.name}_L{lod}");
                go.AddComponent<MeshFilter>().sharedMesh = pr.lod[lod];
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat ?? pr.mat; mr.shadowCastingMode = ShadowCastingMode.On; mr.receiveShadows = true;
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                return go;
            }
            // 贴地并居中（按 LOD0 包围盒；LOD1/2 与 LOD0 用同一个枢轴偏移，确保叠放时位置一致）
            Vector3 Pivot(Proto pr) { var b = pr.lod[0].bounds; return new Vector3(-b.center.x, -b.min.y, -b.center.z); }
            float Height(Proto pr) => pr.lod[0].bounds.size.y;

            if (mode == "compare")
            {
                // A) 同机位同距离：Meshy 阔叶 旧 / 新 各 LOD
                foreach (var pr in protos.Where(p => p.name.StartsWith("broadleaf")))
                    foreach (int d in new[] { 16, 40, 90 })
                        for (int lod = 0; lod < 3; lod++)
                        {
                            var go = Spawn(pr, lod, stage + Pivot(pr));
                            yield return null;
                            float h = Height(pr);
                            var tk = Take($"B_{pr.name}_d{d:000}_L{lod}", stage + new Vector3(0f, 1.6f, 0f) + side * d, stage + Vector3.up * h * 0.45f, 32f, 4); while (tk.MoveNext()) yield return null;
                            UnityEngine.Object.Destroy(go); yield return null;
                        }
                // B) 香樟 mature + Meshy 新 + Meshy 旧 并排：向阳 / 真逆光 / 黄昏 / 冠下
                var cam1 = protos.First(p => p.name == "camphor_mature"); var bn = protos.First(p => p.name == "broadleaf_new"); var bo = protos.First(p => p.name == "broadleaf_old");
                var left = stage - side * 12f; var mid = stage; var right = stage + side * 12f;
                var g1 = Spawn(cam1, 0, left + Pivot(cam1)); var g2 = Spawn(bn, 0, mid + Pivot(bn)); var g3 = Spawn(bo, 0, right + Pivot(bo));
                yield return null;
                { var tk = Take("X_sun", stage + sunFlat * 42f + Vector3.up * 3f, stage + Vector3.up * 4f, 50f); while (tk.MoveNext()) yield return null; }
                { var tk = Take("X_back", stage - sunFlat * 42f + Vector3.up * 2.5f, stage + Vector3.up * 4.5f, 50f); while (tk.MoveNext()) yield return null; }
                CorridorAtmosphereController.Current?.SetHour(17.8f); yield return null;
                { var tk = Take("X_dusk", stage + sunFlat * 42f + Vector3.up * 3f, stage + Vector3.up * 4f, 50f); while (tk.MoveNext()) yield return null; }
                CorridorAtmosphereController.Current?.SetHour(9.5f); yield return null;
                { var tk = Take("X_close_camphor", left + sunFlat * 13f + Vector3.up * 2.2f, left + Vector3.up * 4.8f, 55f); while (tk.MoveNext()) yield return null; }
                { var tk = Take("X_close_meshy", mid + sunFlat * 13f + Vector3.up * 2.2f, mid + Vector3.up * 4.2f, 55f); while (tk.MoveNext()) yield return null; }
                { var tk = Take("X_shade", left + side * 1.2f + Vector3.up * 1.7f, left + sunFlat * 6f + Vector3.up * 1.5f, 70f); while (tk.MoveNext()) yield return null; }
            }
            else if (mode == "lodmask")
            {
                var csv = new StringBuilder("proto,dist,lod,coverage_px,bbox_w,bbox_h,meanLuma,shadowTris\n");
                var dists = new[] { 10f, 18f, 30f, 45f, 65f, 90f, 130f };
                foreach (var pr in protos.Where(p => p.name != "camphor_young"))
                {
                    float h = Height(pr);
                    foreach (float d in dists)
                    {
                        var eye = stage + new Vector3(0f, 1.6f, 0f) + side * d; var tgt = stage + Vector3.up * h * 0.45f;
                        float fov = Mathf.Clamp(Mathf.Atan(h * 0.75f / d) * 2f * Mathf.Rad2Deg, 12f, 60f);
                        // 背景（无树）
                        for (int w = 0; w < 4; w++) { Aim(eye, tgt, fov); cam.targetTexture = rtS; cam.Render(); cam.targetTexture = null; yield return null; }
                        Aim(eye, tgt, fov); cam.targetTexture = rtS; cam.Render(); cam.targetTexture = null;
                        var bg = Grab(rtS); var bgPix = bg.GetPixels32();
                        for (int lod = 0; lod < 3; lod++)
                        {
                            var go = Spawn(pr, lod, stage + Pivot(pr)); var mr = go.GetComponent<MeshRenderer>();
                            yield return null;
                            for (int w = 0; w < 4; w++) { Aim(eye, tgt, fov); cam.targetTexture = rtS; cam.Render(); cam.targetTexture = null; yield return null; }
                            Aim(eye, tgt, fov); cam.targetTexture = rtS; cam.Render(); cam.targetTexture = null;
                            var lit = Grab(rtS); var litPix = lit.GetPixels32();
                            mr.sharedMaterial = maskMat; mr.shadowCastingMode = ShadowCastingMode.Off;
                            yield return null;
                            Aim(eye, tgt, fov); cam.targetTexture = rtS; cam.Render(); cam.targetTexture = null;
                            var mk = Grab(rtS); var mkPix = mk.GetPixels32();
                            double cov = 0, luma = 0, ln = 0; int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
                            for (int i = 0; i < mkPix.Length; i++)
                            {
                                float sOn = (mkPix[i].r + mkPix[i].b) * 0.5f - mkPix[i].g, sOff = (bgPix[i].r + bgPix[i].b) * 0.5f - bgPix[i].g;
                                float m = Mathf.Clamp01((sOn - sOff) / Mathf.Max(1f, 255f - sOff));
                                if (m <= 0.01f) continue;
                                cov += m;
                                if (m > 0.5f) { int x = i % 1280, y = i / 1280; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); luma += 0.2126 * litPix[i].r + 0.7152 * litPix[i].g + 0.0722 * litPix[i].b; ln++; }
                            }
                            csv.AppendLine($"{pr.name},{d},{lod},{cov:F0},{(x1 - x0 + 1)},{(y1 - y0 + 1)},{(ln > 0 ? luma / ln : 0):F1},{(lod < 2 ? Tris(pr.lod[lod]) : 0)}");
                            if (Mathf.Approximately(d, 45f) || Mathf.Approximately(d, 18f) || Mathf.Approximately(d, 65f)) Save(rtS, Path.Combine(output, $"mask_{pr.name}_d{d:000}_L{lod}.png"));
                            UnityEngine.Object.DestroyImmediate(lit); UnityEngine.Object.DestroyImmediate(mk);
                            UnityEngine.Object.Destroy(go); yield return null;
                        }
                        UnityEngine.Object.DestroyImmediate(bg);
                    }
                }
                File.WriteAllText(Path.Combine(output, "lod_mask.csv"), csv.ToString(), new UTF8Encoding(false));
            }
            else if (mode == "forest")
            {
                var rnd = new System.Random(5);
                var root = new GameObject("ProtoForest");
                var bnP = protos.First(p => p.name == "broadleaf_new");
                var items = new List<(GameObject go, Proto pr, float scale, float t0, float t1, float t2)>();
                for (int gx = 0; gx <= 10; gx++)
                    for (int gz = 0; gz <= 10; gz++)
                    {
                        double r = rnd.NextDouble();
                        var pr = r < 0.06 ? bnP : r < 0.30 ? protos[0] : r < 0.68 ? protos[1] : protos[2];
                        float sc = 0.9f + (float)rnd.NextDouble() * 0.25f;
                        var pos = stage + new Vector3((gx - 5) * 6.5f + ((float)rnd.NextDouble() - 0.5f) * 4f, 0f, (gz - 5) * 6.5f + ((float)rnd.NextDouble() - 0.5f) * 4f);
                        var go = new GameObject("tree_" + pr.name); go.transform.SetParent(root.transform, false);
                        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f)); go.transform.localScale = Vector3.one * sc;
                        var rends = new Renderer[3];
                        for (int i = 0; i < 3; i++)
                        {
                            var c = new GameObject("L" + i); c.transform.SetParent(go.transform, false); c.transform.localPosition = Pivot(pr);
                            c.AddComponent<MeshFilter>().sharedMesh = pr.lod[i];
                            var mr = c.AddComponent<MeshRenderer>(); mr.sharedMaterial = pr.mat; mr.shadowCastingMode = i < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off; mr.receiveShadows = true; rends[i] = mr;
                        }
                        bool boutique = pr == bnP; float a = boutique ? 0.18f : 0.22f, b = boutique ? 0.06f : 0.07f, d = boutique ? 0.01f : 0.015f;
                        var lg = go.AddComponent<LODGroup>();
                        lg.SetLODs(new[] { new LOD(a, new[] { rends[0] }), new LOD(b, new[] { rends[1] }), new LOD(d, new[] { rends[2] }) }); lg.RecalculateBounds();
                        items.Add((go, pr, sc, a, b, d));
                    }
                yield return null;
                var fviews = new (string name, Vector3 eye, Vector3 tgt, float fov)[]
                {
                    ("F_a_edge", stage + new Vector3(-34f, 1.7f, -34f), stage + new Vector3(0f, 5f, 0f), 55f),
                    ("F_b_high", stage + new Vector3(-45f, 22f, -45f), stage + new Vector3(0f, 3f, 0f), 50f),
                    ("F_c_backlit", stage - sunFlat * 34f + Vector3.up * 1.7f, stage + Vector3.up * 6f, 55f),
                    ("F_d_under", stage + new Vector3(-6f, 1.7f, -6f), stage + new Vector3(8f, 7f, 8f), 70f),
                };
                var fr = new StringBuilder(); fr.AppendLine("| 机位 | 视锥内树数 | 实际 LOD0/1/2/剔除 | 三角面 | 投影三角(L0+L1) | 整帧ms(有树) | 整帧ms(无树) | 差 |"); fr.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (var v in fviews)
                {
                    { var tk = Take(v.name, v.eye, v.tgt, v.fov, 10); while (tk.MoveNext()) yield return null; }
                    Aim(v.eye, v.tgt, v.fov);
                    var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                    int[] cnt = new int[4]; long tris = 0, shadowTris = 0; int vis = 0;
                    foreach (var it in items)
                    {
                        var c = it.go.transform.position + Vector3.up * it.pr.lod[0].bounds.size.y * 0.5f * it.scale;
                        var bnd = new Bounds(c, it.pr.lod[0].bounds.size * it.scale);
                        if (!GeometryUtility.TestPlanesAABB(planes, bnd)) continue;
                        vis++;
                        float dist = Vector3.Distance(v.eye, c), rel = it.pr.lod[0].bounds.size.y * it.scale / (2f * dist * Mathf.Tan(v.fov * 0.5f * Mathf.Deg2Rad));
                        int lod = rel > it.t0 ? 0 : rel > it.t1 ? 1 : rel > it.t2 ? 2 : 3;
                        cnt[lod]++;
                        if (lod < 3) { tris += Tris(it.pr.lod[lod]); if (lod < 2) shadowTris += Tris(it.pr.lod[lod]); }
                    }
                    var on = new List<double>(); var off = new List<double>();
                    for (int r2 = 0; r2 < 7; r2++)
                        foreach (bool treesOn in new[] { r2 % 2 == 0, r2 % 2 != 0 })
                        {
                            root.SetActive(treesOn); yield return null;
                            var watch = new System.Diagnostics.Stopwatch();
                            Aim(v.eye, v.tgt, v.fov); cam.targetTexture = rt;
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
                    root.SetActive(true); on.Sort(); off.Sort();
                    fr.AppendLine($"| {v.name} | {vis} | {cnt[0]}/{cnt[1]}/{cnt[2]}/{cnt[3]} | {tris} | {shadowTris} | {on[3]:F2} ({on[0]:F2}..{on[6]:F2}) | {off[3]:F2} ({off[0]:F2}..{off[6]:F2}) | {on[3] - off[3]:F2} |");
                    yield return null;
                }
                rep.AppendLine(); rep.AppendLine("## 原型林地（121 株：香樟 young/mature/old + 约 6% Meshy 阔叶新 LOD；块内抖动 6.5 m 网格）"); rep.Append(fr.ToString());
                rep.AppendLine("说明：LOD 按屏幕占高比 0.22/0.07/0.015（Meshy 0.18/0.06/0.01）手算（含视锥剔除）；整帧 ms 为编辑器整帧 CPU 墙钟中位数，不是 GPU 时间；L2 不投影。");
            }
            File.WriteAllText(Path.Combine(output, "report.md"), rep.ToString(), new UTF8Encoding(false));
        }
    }
}

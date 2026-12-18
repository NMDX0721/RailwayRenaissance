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
    /// 乔木 R4 评审：香樟 R3 / R2 / 旧程序化树 / Meshy 旧与 R3 材质，同机位同布局对比。只放在高空平台，不改场景与正式散布。
    /// 环境变量：R61_MODE = solo | compare | three | forest | lod | shadow（可逗号分隔多个）；R61_OUT 输出目录（必须是空的或不存在）。
    /// 入口：WufengTreeR61Lod.Run。R2 的评审脚本 WufengCamphorReview 原样保留。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengTreeR61Lod
    {
        const string PendingKey = "WufengTreeR61Lod.Pending";
        const string R3Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R3.fbx";
        const string R5Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R6.fbx";
        const string R2Kit = "Assets/Models/World/CamphorProto/WF_Camphor_Kit.fbx";
        const string Mf = "Assets/Models/World/MeshyFoliage/";
        const string MeshyR3Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R3.mat";
        const string R4Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R4.fbx";
        const string MeshyR4Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R4.mat";
        const string MeshyR5Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R5.mat";
        const int W = 2560, H = 1440;
        static double deadline;
        static IEnumerator job;
        static int jobFrame;

        static WufengTreeR61Lod()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 2400.0;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 2400.0;
            EditorApplication.update += Tick;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("timeout"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4 || Time.frameCount == jobFrame) return;
            jobFrame = Time.frameCount;
            try { job ??= Job(Environment.GetEnvironmentVariable("R61_MODE") ?? "solo"); if (!job.MoveNext()) Finish(null); }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(PendingKey, false);
            if (error == null) Debug.Log("WUFENG_TREE_R61_OK"); else Debug.LogError("WUFENG_TREE_R61_FAILED: " + error);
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
        static Dictionary<string, Mesh> Meshes(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
        static Mesh First(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();

        sealed class Proto
        {
            public string name; public Mesh[] lod; public Mesh sh; public Mesh ground; public Material mat; public bool atOrigin = true; public float[] thr = { 0.22f, 0.07f, 0.015f };
            public Quaternion fix = Quaternion.identity; public Vector3 scale = Vector3.one;
        }

        sealed class Stat { public double cov, luma, p95, r, g, b, sat; public int w, h; }

        static Material EnsureMeshyMat(bool r4)
        {
            string matPath = r4 ? MeshyR5Mat : MeshyR3Mat;
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var orig = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_Meshy_Broadleaf.mat");
            var sh = Shader.Find("RailwayRenaissance/AnimeTreeMeshy");
            if (sh == null) return orig;
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.shader = sh;
            if (orig != null)
            {
                m.SetFloat("_AnimeSoft", 1.6f);
                m.SetTexture("_BaseMap", orig.GetTexture("_BaseMap"));
                m.SetTexture("_BumpMap", orig.GetTexture("_BumpMap"));
                m.SetFloat("_BumpScale", orig.GetFloat("_BumpScale"));
            }
            if (r4)
            {   // R4：恢复适量受光亮度与真逆光透光，继续控制黄绿饱和度
                m.SetFloat("_Sat", 0.64f); m.SetFloat("_Tame", 0.08f); m.SetFloat("_Trans", 0.80f); m.SetFloat("_Gain", 1.22f); m.SetFloat("_InnerFloor", 0.82f);
                m.SetColor("_WarmSun", new Color(0.98f, 1.00f, 0.95f, 1f)); m.SetColor("_CoolIn", new Color(0.82f, 0.95f, 1.00f, 1f));
            }
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }

        static string metaCtx = ""; static float metaHour = 9.5f; static StringBuilder meta;
        static IEnumerator Job(string modes)
        {
            meta = new StringBuilder("file,context(模型|版本|LOD|材质),hour,camera_pos,camera_target,fov,resolution\n");
            var output = Environment.GetEnvironmentVariable("R61_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/tree_r5_review";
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
            CorridorAtmosphereController.Current?.SetHour(metaHour = 9.5f);
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            yield return null;
            var urp = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int msaa = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rt.Create();
            var rtS = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rtS.Create();
            var rtM = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rtM.Create();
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
            IEnumerator Take(string name, Vector3 from, Vector3 to, float fov, int warm = 6, RenderTexture target = null)
            {
                target ??= rt;
                for (int i = 0; i < warm; i++) { Aim(from, to, fov); cam.targetTexture = target; cam.Render(); cam.targetTexture = null; yield return null; }
                Aim(from, to, fov); cam.targetTexture = target; cam.Render(); cam.targetTexture = null;
                Save(target, Path.Combine(output, name + ".png"));
                meta.AppendLine($"{name}.png,{metaCtx},{metaHour:F1},({from.x - 4000f:F1} {from.y - 900f:F1} {from.z - 4000f:F1}),({to.x - 4000f:F1} {to.y - 900f:F1} {to.z - 4000f:F1}),{fov:F0},{target.width}x{target.height}");
            }
            IEnumerable Settle(Vector3 from, Vector3 to, float fov, RenderTexture target, int n = 3)
            {
                for (int i = 0; i < n; i++) { Aim(from, to, fov); cam.targetTexture = target; cam.Render(); cam.targetTexture = null; yield return null; }
                Aim(from, to, fov); cam.targetTexture = target; cam.Render(); cam.targetTexture = null;
            }

            // ———— 材质与原型 ————
            var r3Mat = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR3"));
            var r5Mat = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR6"));
            var r2Mat = new Material(Shader.Find("RailwayRenaissance/AnimeTree"));
            var meshyRaw = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_Meshy_Broadleaf.mat");
            // 游戏里 WufengAnimeLandscape 在运行时把 URP/Lit 原材质换成 AnimeStation 副本（_AnimeSoft 1.6、_WorldTone 1、风 0.17/1/5）；R2 对照误用了未转换的原材质，R3 起以游戏内实际外观为基线
            var meshyOld = new Material(meshyRaw) { name = "Meshy_Broadleaf_game_equivalent" };
            meshyOld.shader = Shader.Find("RailwayRenaissance/AnimeStation");
            meshyOld.SetFloat("_AnimeSoft", 1.6f); meshyOld.SetFloat("_WorldTone", 1f); meshyOld.SetFloat("_WindSway", 0.17f); meshyOld.SetFloat("_WindFrom", 1f); meshyOld.SetFloat("_WindOver", 5f);
            var meshyR3Mat = EnsureMeshyMat(false); var meshyR5Mat = EnsureMeshyMat(true);
            var maskMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); maskMat.SetColor("_BaseColor", Color.magenta); maskMat.color = Color.magenta;
            var k3 = Meshes(R3Kit); var k2 = Meshes(R2Kit); var k5 = Meshes(R5Kit);
            var protos = new Dictionary<string, Proto>();
            foreach (var v in new[] { "young", "mature", "old", "mature_slope", "old_slope" })
                if (k3.ContainsKey($"VEG_camphorR3_{v}_L0"))
                    protos["r3_" + v] = new Proto { name = "r3_" + v, mat = r3Mat, lod = Enumerable.Range(0, 3).Select(i => k3[$"VEG_camphorR3_{v}_L{i}"]).ToArray(), sh = k3[$"VEG_camphorR3_{v}_SH"], ground = k3.TryGetValue($"GROUND_{v}", out var gm) ? gm : null };
            foreach (var key in k5.Keys.Where(k => k.StartsWith("VEG_camphorR6_") && k.EndsWith("_L0")).ToList())
            {
                var v = key.Substring("VEG_camphorR6_".Length, key.Length - "VEG_camphorR6_".Length - 3);
                protos["r6_" + v] = new Proto { name = "r6_" + v, mat = r5Mat, lod = Enumerable.Range(0, 3).Select(i => k5[$"VEG_camphorR6_{v}_L{i}"]).ToArray(), sh = k5[$"VEG_camphorR6_{v}_SH"], ground = k5.TryGetValue($"GROUND_{v}", out var gm5) ? gm5 : null };
            }
            {   // R4 基线：同机位对照用（R4 着色器 + R4 网格 + R4 Meshy 材质，保持原样）
                var r4Mat = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR4")); var k4 = Meshes(R4Kit);
                foreach (var key in k4.Keys.Where(k => k.StartsWith("VEG_camphorR4_") && k.EndsWith("_L0")).ToList())
                {
                    var v = key.Substring("VEG_camphorR4_".Length, key.Length - "VEG_camphorR4_".Length - 3);
                    protos["r4_" + v] = new Proto { name = "r4_" + v, mat = r4Mat, lod = Enumerable.Range(0, 3).Select(i => k4[$"VEG_camphorR4_{v}_L{i}"]).ToArray(), sh = k4[$"VEG_camphorR4_{v}_SH"], ground = k4.TryGetValue($"GROUND_{v}", out var gm4) ? gm4 : null };
                }
            }
            foreach (var v in new[] { "young", "mature", "old" })
                if (k2.ContainsKey($"VEG_camphor_{v}_L0")) protos["r2_" + v] = new Proto { name = "r2_" + v, mat = r2Mat, lod = Enumerable.Range(0, 3).Select(i => k2[$"VEG_camphor_{v}_L{i}"]).ToArray() };
            var thrM = new[] { 0.18f, 0.06f, 0.01f };
            protos["meshy_raw"] = new Proto { name = "meshy_raw", mat = meshyRaw, atOrigin = false, thr = thrM, lod = Enumerable.Range(0, 3).Select(i => First($"{Mf}WF_Meshy_Broadleaf_Tree_G_LOD{i}.fbx")).ToArray() };
            protos["meshy_old"] = new Proto { name = "meshy_old", mat = meshyOld, atOrigin = false, thr = thrM, lod = Enumerable.Range(0, 3).Select(i => First($"{Mf}WF_Meshy_Broadleaf_Tree_LOD{i}.fbx")).ToArray() };
            protos["meshy_r2"] = new Proto { name = "meshy_r2", mat = meshyOld, atOrigin = false, thr = thrM, lod = Enumerable.Range(0, 3).Select(i => First($"{Mf}WF_Meshy_Broadleaf_Tree_G_LOD{i}.fbx")).ToArray() };
            var r3Lods = Enumerable.Range(0, 3).Select(i => First($"{Mf}WF_Meshy_Broadleaf_Tree_R3_LOD{i}.fbx")).ToArray();
            if (r3Lods.All(m => m != null)) protos["meshy_r3"] = new Proto { name = "meshy_r3", mat = meshyR3Mat, atOrigin = false, thr = thrM, lod = r3Lods };
            else protos["meshy_r3"] = new Proto { name = "meshy_r3", mat = meshyR3Mat, atOrigin = false, thr = thrM, lod = protos["meshy_r2"].lod };
            protos["meshy_r4"] = new Proto { name = "meshy_r4", mat = AssetDatabase.LoadAssetAtPath<Material>(MeshyR4Mat), atOrigin = false, thr = thrM, lod = protos["meshy_r3"].lod };
            protos["meshy_r5"] = new Proto { name = "meshy_r5", mat = meshyR5Mat, atOrigin = false, thr = thrM, lod = protos["meshy_r3"].lod };
            // 旧程序化散布乔木（WF_Veg_Kit VEG_tree_*，AnimeGrass，_Reach 750）
            var oldGrass = Resources.Load<Material>("Shaders/AnimeGrass");
            var kitGo = Resources.Load<GameObject>("Vegetation/WF_Veg_Kit");
            var oldBlock = new MaterialPropertyBlock(); oldBlock.SetFloat("_Reach", 750f);
            var oldList = new List<Proto>();
            if (kitGo != null && oldGrass != null)
            {
                var filters = kitGo.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("VEG_tree_", StringComparison.Ordinal)).ToList();
                foreach (var grp in filters.GroupBy(f => f.name.Split('_')[2]).OrderBy(g => g.Key))
                {
                    var lods = Enumerable.Range(0, 3).Select(i => grp.FirstOrDefault(f => f.name.EndsWith("_L" + i))?.sharedMesh).ToArray();
                    if (lods.Any(m => m == null)) continue;
                    var node = grp.First(f => f.name.EndsWith("_L0")).transform.localToWorldMatrix;
                    var p = new Proto { name = "old_proc" + grp.Key, mat = oldGrass, lod = lods, fix = node.rotation, scale = node.lossyScale };
                    protos[p.name] = p; oldList.Add(p);
                }
            }
            var sbR = new StringBuilder();
            sbR.AppendLine($"# R5 评审记录 modes={modes} time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={W}x{H} msaa={msaa} meshyR3Mesh={(protos["meshy_r3"].lod == protos["meshy_r2"].lod ? "回退 G" : "R3")}");
            sbR.AppendLine("| 原型 | LOD | 三角面 | 顶点 | 内存KB | 包围盒(m) |"); sbR.AppendLine("|---|---|---|---|---|---|");
            foreach (var pr in protos.Values.OrderBy(p => p.name))
                for (int i = 0; i < 3; i++)
                    sbR.AppendLine($"| {pr.name} | {i} | {Tris(pr.lod[i])} | {pr.lod[i].vertexCount} | {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(pr.lod[i]) / 1024} | {pr.lod[i].bounds.size.x:F1}x{pr.lod[i].bounds.size.y:F1}x{pr.lod[i].bounds.size.z:F1} |");
            foreach (var pr in protos.Values.Where(p => p.sh != null).OrderBy(p => p.name))
                sbR.AppendLine($"| {pr.name} | SH(阴影代理) | {Tris(pr.sh)} | {pr.sh.vertexCount} | {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(pr.sh) / 1024} | {pr.sh.bounds.size.x:F1}x{pr.sh.bounds.size.y:F1}x{pr.sh.bounds.size.z:F1} |");

            var stage = new Vector3(4000f, 900f, 4000f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "StageFloor";
            floor.transform.position = stage; floor.transform.localScale = new Vector3(60f, 1f, 60f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.38f, 0.22f) };
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            Vector3 Pivot(Proto pr) { if (pr.atOrigin) return Vector3.zero; var b = pr.lod[0].bounds; return new Vector3(-b.center.x, -b.min.y, -b.center.z); }
            float Height(Proto pr) { var b = pr.lod[0].bounds; return pr.atOrigin ? b.max.y : b.size.y; }
            GameObject Spawn(Proto pr, int lod, Vector3 at, float yaw = 0f, Material mat = null, bool cast = true)
            {
                var go = new GameObject($"{pr.name}_L{lod}");
                go.AddComponent<MeshFilter>().sharedMesh = pr.lod[lod];
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat ?? pr.mat; mr.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off; mr.receiveShadows = true;
                if (pr.mat == oldGrass) mr.SetPropertyBlock(oldBlock);
                go.transform.SetPositionAndRotation(at + Pivot(pr), Quaternion.Euler(0f, yaw, 0f) * pr.fix);
                go.transform.localScale = pr.scale;
                return go;
            }
            float DistFor(Proto pr, float fov, float thr, float scale = 1f) => Height(pr) * scale / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * thr);
            Vector3 Mid(Proto pr, Vector3 at, float k = 0.5f) => at + Vector3.up * Height(pr) * k;

            // ———— 测量：同机位，有/无树，洋红遮罩 ————
            Stat last = null;
            IEnumerator Measure(GameObject go, Vector3 eye, Vector3 tgt, float fov, string savePath = null)
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                go.SetActive(false);
                foreach (var _s in Settle(eye, tgt, fov, rtS)) yield return null;
                var bg = Grab(rtS); var bgPix = bg.GetPixels32();
                go.SetActive(true);
                yield return null;
                foreach (var _s in Settle(eye, tgt, fov, rtS)) yield return null;
                var lit = Grab(rtS); var litPix = lit.GetPixels32();
                if (savePath != null) Save(rtS, savePath);
                var oldMats = rs.Select(r => r.sharedMaterials).ToArray(); var oldShadow = rs.Select(r => r.shadowCastingMode).ToArray();
                foreach (var r in rs) { var ms = new Material[r.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = maskMat; r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.Off; }
                yield return null;
                Aim(eye, tgt, fov); cam.targetTexture = rtS; cam.Render(); cam.targetTexture = null;
                var mk = Grab(rtS); var mkPix = mk.GetPixels32();
                for (int i = 0; i < rs.Length; i++) { rs[i].sharedMaterials = oldMats[i]; rs[i].shadowCastingMode = oldShadow[i]; }
                var st = new Stat(); int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1; var lumas = new List<float>();
                double sr = 0, sg = 0, sb = 0, ssat = 0, ln = 0, lsum = 0;
                for (int i = 0; i < mkPix.Length; i++)
                {
                    float sOn = (mkPix[i].r + mkPix[i].b) * 0.5f - mkPix[i].g, sOff = (bgPix[i].r + bgPix[i].b) * 0.5f - bgPix[i].g;
                    float m = Mathf.Clamp01((sOn - sOff) / Mathf.Max(1f, 255f - sOff));
                    if (m <= 0.01f) continue;
                    st.cov += m;
                    if (m > 0.5f)
                    {
                        int x = i % 1280, y = i / 1280; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                        float lr = litPix[i].r / 255f, lg = litPix[i].g / 255f, lb = litPix[i].b / 255f, lu = 0.2126f * lr + 0.7152f * lg + 0.0722f * lb;
                        lumas.Add(lu); lsum += lu; sr += lr; sg += lg; sb += lb; Color.RGBToHSV(new Color(lr, lg, lb), out _, out float s, out _); ssat += s; ln++;
                    }
                }
                st.w = x1 - x0 + 1; st.h = y1 - y0 + 1;
                if (ln > 0) { st.luma = lsum / ln; st.r = sr / ln; st.g = sg / ln; st.b = sb / ln; st.sat = ssat / ln; lumas.Sort(); st.p95 = lumas[Mathf.Min(lumas.Count - 1, (int)(lumas.Count * 0.95f))]; }
                UnityEngine.Object.DestroyImmediate(bg); UnityEngine.Object.DestroyImmediate(lit); UnityEngine.Object.DestroyImmediate(mk);
                last = st;
            }

            foreach (var mode in modes.Split(','))
            {
                // ================================ solo：三型香樟独立图 + 根部（平地/坡地）+ 微型视角仰视 ================================
                if (mode == "solo")
                {
                    foreach (var variant in new[] { "young", "mature", "old" })
                    {
                        var pr = protos["r6_" + variant];
                        metaCtx = $"{pr.name}|R5|LOD0|{pr.mat.shader.name}";
                        var go = Spawn(pr, 0, stage);
                        yield return null;
                        float h = Height(pr), rad = Mathf.Max(go.GetComponent<MeshRenderer>().bounds.size.x, go.GetComponent<MeshRenderer>().bounds.size.z) * 0.5f;
                        float trunkR = variant == "young" ? 0.11f : variant == "mature" ? 0.30f : 0.52f;
                        Vector3 Pos(float dist, float height, Vector3 dir) => stage + dir * dist + Vector3.up * height;
                        Vector3 Ctr(float height) => stage + Vector3.up * height;
                        { var tk = Take($"C_{variant}_1_full", Pos(h * 2.1f, h * 0.52f, side), Ctr(h * 0.5f), 38f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_2_crown", Pos(h * 1.0f, h * 0.72f, side), Ctr(h * 0.74f), 55f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_2b_crown_close", Pos(h * 0.55f, h * 0.78f, side), Ctr(h * 0.80f), 50f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_3_trunk", Pos(trunkR * 6f + 0.8f, 1.4f, side), Ctr(1.4f), 50f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_3b_trunk_close", Pos(trunkR * 3f + 0.45f, 1.2f, side), Ctr(1.2f), 45f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_3c_bark_micro", Pos(trunkR + 0.20f, 1.3f, side), Ctr(1.3f), 36f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_4_root_side", Pos(trunkR * 5f + 1.0f, 0.8f, side), Ctr(0.2f), 55f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_4b_root_oblique", Pos(trunkR * 4f + 0.9f, 1.4f, Quaternion.Euler(0f, 55f, 0f) * side), Ctr(0.1f), 60f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_4d_root_low", Pos(trunkR * 4f + 1.1f, 0.22f, Quaternion.Euler(0f, -40f, 0f) * side), Ctr(0.25f), 62f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_4c_root_top", Pos(0.3f, trunkR * 6f + 2.2f, side), Ctr(0f), 70f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_5_mouse_up", Pos(trunkR * 3f + 0.6f, 0.30f, side), Ctr(h * 0.75f), 85f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_5b_figure_up", Pos(trunkR * 3f + 2.4f, 1.6f, side), Ctr(h * 0.7f), 80f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_6_backlit", Pos(h * 1.5f, h * 0.35f, -sunFlat), Ctr(h * 0.58f), 48f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"C_{variant}_7_shade", Pos(rad * 0.45f, 1.7f, side), Pos(rad * 1.6f, 1.7f, -side), 60f); while (tk.MoveNext()) yield return null; }
                        if (variant == "mature")
                        {
                            CorridorAtmosphereController.Current?.SetHour(metaHour = 17.8f); yield return null;
                            { var tk = Take($"C_{variant}_8_dusk", Pos(h * 2.1f, h * 0.52f, side), Ctr(h * 0.5f), 38f); while (tk.MoveNext()) yield return null; }
                            CorridorAtmosphereController.Current?.SetHour(metaHour = 9.5f); yield return null;
                        }
                        UnityEngine.Object.Destroy(go); yield return null;
                    }
                    // 坡地：地面网格与树同一变换；下坡方向由网格自己的最低顶点推出
                    floor.SetActive(false);
                    foreach (var variant in protos.Keys.Where(k => k.StartsWith("r5_") && protos[k].ground != null).Select(k => k.Substring(3)).OrderBy(k => k).ToList())
                    {
                        var pr = protos["r6_" + variant];
                        metaCtx = $"{pr.name}|R5|LOD0|{pr.mat.shader.name}|slope";
                        var go = Spawn(pr, 0, stage);
                        var gg = new GameObject("SlopeGround"); gg.AddComponent<MeshFilter>().sharedMesh = pr.ground;
                        var gmr = gg.AddComponent<MeshRenderer>(); gmr.sharedMaterial = floorMat; gmr.receiveShadows = true;
                        gg.transform.SetPositionAndRotation(stage, Quaternion.identity);
                        yield return null;
                        var vs = pr.ground.vertices; float miny = vs.Min(v => v.y);
                        var low = vs.Where(v => v.y < miny + 0.01f).Select(v => new Vector3(v.x, 0f, v.z)).ToList();
                        var dh = new Vector3(low.Average(v => v.x), 0f, low.Average(v => v.z)).normalized;
                        var sd = Quaternion.Euler(0f, 90f, 0f) * dh;
                        float trunkR = variant.StartsWith("old") ? 0.52f : 0.30f;
                        var mm = System.Text.RegularExpressions.Regex.Match(variant, @"_s(\d+)");
                        float slopeT = Mathf.Tan((mm.Success ? float.Parse(mm.Groups[1].Value) : 20f) * Mathf.Deg2Rad);
                        Vector3 At(float dist, float height) => stage + dh * dist + Vector3.up * (height - slopeT * dist);
                        { var tk = Take($"R_{variant}_down", At(trunkR * 5f + 2.2f, 1.2f), stage + Vector3.up * 0.2f, 62f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"R_{variant}_contour", stage + sd * (trunkR * 5f + 2.8f) + Vector3.up * 0.9f, stage + Vector3.up * 0.1f, 58f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"R_{variant}_up", At(-(trunkR * 4f + 1.8f), 1.1f), stage + dh * 0.8f - Vector3.up * 0.4f, 62f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"R_{variant}_wide", At(9f, 3.2f), stage + Vector3.up * 1.2f, 50f); while (tk.MoveNext()) yield return null; }
                        UnityEngine.Object.Destroy(go); UnityEngine.Object.Destroy(gg); yield return null;
                    }
                    floor.SetActive(true);
                }

                // ================================ ablate：树皮噪点逐变量消融（固定机位，同曝光同光照） ================================
                if (mode == "ablate")
                {
                    var pr = protos["r6_old"]; metaCtx = "r5_old|R5|LOD0|AnimeTreeR5|ablate";
                    var go = Spawn(pr, 0, stage); yield return null;
                    float trunkR = 0.52f;
                    var abls = new (string n, int bits)[] { ("00_base", 0), ("01_noBump", 1), ("02_noCrack", 2), ("03_noMoss", 4), ("04_shadowOff", 8), ("05_noMicro", 16), ("06_noSoil", 32), ("07_noBump_noShadow", 9), ("08_all", 63) };
                    foreach (var a in abls)
                    {
                        Shader.SetGlobalFloat("_R5Abl", a.bits);
                        { var tk = Take($"A_micro_{a.n}", stage + side * (trunkR + 0.20f) + Vector3.up * 1.3f, stage + Vector3.up * 1.3f, 36f); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"A_close_{a.n}", stage + side * (trunkR * 3f + 0.45f) + Vector3.up * 1.2f, stage + Vector3.up * 1.2f, 45f); while (tk.MoveNext()) yield return null; }
                    }
                    Shader.SetGlobalFloat("_R5Abl", 0);
                    UnityEngine.Object.Destroy(go); yield return null;
                }

                // ================================ compare：四棵并排（R3 成熟/老龄香樟 + Meshy R3 材质 + Meshy 原材质），多光照 + 色彩统计 ================================
                if (mode == "compare")
                {
                    var csv = new StringBuilder("proto,light,luma_mean,luma_p95,r,g,b,saturation\n");
                    var row = new[] { protos["r6_mature"], protos["r6_old"], protos["meshy_r5"], protos["meshy_old"] };
                    metaCtx = "compare row: r5_mature(AnimeTreeR5) | r5_old | meshy_r5(AnimeTreeMeshy R4 mat) | meshy_old(game-equivalent AnimeStation) all LOD0";
                    var xs = new[] { -19f, -6.5f, 6.5f, 19f };
                    var gos = new List<GameObject>();
                    for (int i = 0; i < row.Length; i++) gos.Add(Spawn(row[i], 0, stage + side * xs[i]));
                    yield return null;
                    void Eye(string light, out Vector3 e, out Vector3 t, out float f)
                    {
                        switch (light)
                        {
                            case "sun": e = stage + sunFlat * 46f + Vector3.up * 3.2f; t = stage + Vector3.up * 4.6f; f = 58f; break;
                            case "back": e = stage - sunFlat * 46f + Vector3.up * 2.6f; t = stage + Vector3.up * 4.8f; f = 58f; break;
                            default: e = stage + sunFlat * 46f + Vector3.up * 3.2f; t = stage + Vector3.up * 4.6f; f = 58f; break;
                        }
                    }
                    foreach (var light in new[] { "sun", "back" })
                    {
                        Eye(light, out var e, out var t, out var f);
                        { var tk = Take($"X_{light}", e, t, f, 8); while (tk.MoveNext()) yield return null; }
                    }
                    CorridorAtmosphereController.Current?.SetHour(metaHour = 17.8f); yield return null;
                    { Eye("sun", out var e, out var t, out var f); var tk = Take("X_dusk", e, t, f, 8); while (tk.MoveNext()) yield return null; }
                    CorridorAtmosphereController.Current?.SetHour(metaHour = 9.5f); yield return null;
                    for (int i = 0; i < row.Length; i++)
                    {
                        var at = stage + side * xs[i];
                        var tk = Take($"X_close_{row[i].name}", at + sunFlat * 14f + Vector3.up * 2.4f, at + Vector3.up * Mathf.Min(5.5f, Height(row[i]) * 0.55f), 52f, 6); while (tk.MoveNext()) yield return null;
                        var tk2 = Take($"X_shade_{row[i].name}", at + side * 1.0f + Vector3.up * 1.7f, at + sunFlat * 6f + Vector3.up * 2.0f, 70f, 6); while (tk2.MoveNext()) yield return null;
                    }
                    foreach (var g in gos) UnityEngine.Object.Destroy(g);
                    yield return null;
                    // 色彩统计：每棵单独、同机位同曝光，向阳与真逆光
                    foreach (var pr in new[] { protos["r6_mature"], protos["r6_old"], protos["r6_young"], protos["r3_mature"], protos["r2_mature"], protos["meshy_r5"], protos["meshy_r3"], protos["meshy_old"], protos["meshy_raw"] })
                    {
                        var go = Spawn(pr, 0, stage); yield return null;
                        float h = Height(pr), d = h * 2.4f;
                        foreach (var light in new[] { "sun", "back" })
                        {
                            var eye = stage + (light == "sun" ? sunFlat : -sunFlat) * d + Vector3.up * h * 0.35f; var tgt = Mid(pr, stage, 0.55f);
                            var mk = Measure(go, eye, tgt, 42f, Path.Combine(output, $"col_{pr.name}_{light}.png")); while (mk.MoveNext()) yield return null;
                            csv.AppendLine($"{pr.name},{light},{last.luma:F4},{last.p95:F4},{last.r:F4},{last.g:F4},{last.b:F4},{last.sat:F4}");
                        }
                        UnityEngine.Object.Destroy(go); yield return null;
                    }
                    File.WriteAllText(Path.Combine(output, "color_stats.csv"), csv.ToString(), new UTF8Encoding(false));
                }

                // ================================ three：旧程序化树 / R2 / R3 同机位同布局 ================================
                if (mode == "three")
                {
                    var trio = new List<Proto>();
                    if (oldList.Count > 1) trio.Add(oldList[1]); else if (oldList.Count > 0) trio.Add(oldList[0]);
                    trio.Add(protos["r3_mature"]); trio.Add(protos["r4_mature"]); trio.Add(protos["r6_mature"]);
                    var trio2 = new List<Proto>(); if (oldList.Count > 2) trio2.Add(oldList[2]); else if (oldList.Count > 0) trio2.Add(oldList[0]); trio2.Add(protos["r3_old"]); trio2.Add(protos["r4_old"]); trio2.Add(protos["r6_old"]);
                    foreach (var (set, tag) in new[] { (trio, "mature"), (trio2, "old") })
                    {
                        var xs = new[] { -19.5f, -6.5f, 6.5f, 19.5f };
                        metaCtx = "three: " + string.Join(" | ", set.Select(q => q.name + "(" + q.mat.shader.name + ")")) + " all LOD0, left to right";
                        var gos = new List<GameObject>();
                        for (int i = 0; i < set.Count; i++) gos.Add(Spawn(set[i], 0, stage + side * xs[i]));
                        yield return null;
                        { var tk = Take($"T3_{tag}_sun", stage + sunFlat * 40f + Vector3.up * 3.2f, stage + Vector3.up * 4.8f, 62f, 8); while (tk.MoveNext()) yield return null; }
                        { var tk = Take($"T3_{tag}_back", stage - sunFlat * 40f + Vector3.up * 2.6f, stage + Vector3.up * 4.8f, 62f, 8); while (tk.MoveNext()) yield return null; }
                        for (int i = 0; i < set.Count; i++)
                        {
                            var at = stage + side * xs[i];
                            foreach (var (nm, eye, tgt, fov) in new[] {
                                ("full", at + side * 24f + Vector3.up * 4.2f, at + Vector3.up * 4.6f, 40f),
                                ("crown", at + side * 12f + Vector3.up * 5.2f, at + Vector3.up * 5.8f, 55f),
                                ("trunk", at + side * 3.0f + Vector3.up * 1.4f, at + Vector3.up * 1.4f, 50f),
                                ("under", at + side * 1.2f + Vector3.up * 0.3f, at + Vector3.up * 6.2f, 85f) })
                            { var tk = Take($"P_{tag}_{set[i].name}_{nm}", eye, tgt, fov, 5); while (tk.MoveNext()) yield return null; }
                        }
                        foreach (var g in gos) UnityEngine.Object.Destroy(g);
                        yield return null;
                    }
                }

                // ================================ forest：121 株原型林地（旧 / R2 / R3；R3 另测三种投影方案） ================================
                if (mode == "forest")
                {
                    var fviews = new (string name, Vector3 eye, Vector3 tgt, float fov)[]
                    {
                        ("F_a_edge", stage + new Vector3(-34f, 1.7f, -34f), stage + new Vector3(0f, 5f, 0f), 55f),
                        ("F_b_high", stage + new Vector3(-45f, 22f, -45f), stage + new Vector3(0f, 3f, 0f), 50f),
                        ("F_c_backlit", stage - sunFlat * 34f + Vector3.up * 1.7f, stage + Vector3.up * 6f, 55f),
                        ("F_d_under", stage + new Vector3(-6f, 1.7f, -6f), stage + new Vector3(8f, 7f, 8f), 70f),
                    };
                    var sets = (Environment.GetEnvironmentVariable("R61_SETS") ?? "r3,r4,r5").Split(',');
                    var table = new StringBuilder("| 方案 | 机位 | 视锥内树 | LOD0/1/2/剔除 | 三角面 | 投影三角 | 整帧墙钟ms(有树) | 整帧墙钟ms(无树) | 墙钟差 | FrameTiming CPU ms 有/无 | FrameTiming GPU ms 有/无 |\n|---|---|---|---|---|---|---|---|---|---|---|\n");
                    foreach (var setTag in sets)
                    {
                        var shadowModes = new[] { "A" };
                        foreach (var smode in shadowModes)
                        {
                            Proto yng, mat, old, bou;
                            if (setTag == "old") { yng = oldList[0]; mat = oldList.Count > 1 ? oldList[1] : oldList[0]; old = oldList.Count > 2 ? oldList[2] : oldList[0]; bou = protos["meshy_old"]; }
                            else if (setTag == "r2") { yng = protos["r2_young"]; mat = protos["r2_mature"]; old = protos["r2_old"]; bou = protos["meshy_r2"]; }
                            else if (setTag == "r4") { yng = protos["r4_young"]; mat = protos["r4_mature"]; old = protos["r4_old"]; bou = protos["meshy_r4"]; }
                            else if (setTag == "r3") { yng = protos["r3_young"]; mat = protos["r3_mature"]; old = protos["r3_old"]; bou = protos["meshy_r3"]; }
                            else { yng = protos["r6_young"]; mat = protos["r6_mature"]; old = protos["r6_old"]; bou = protos["meshy_r5"]; }
                            var rnd = new System.Random(5);
                            var root = new GameObject("ProtoForest_" + setTag + smode);
                            var items = new List<(GameObject go, Proto pr, float scale, float[] thr, bool useShadowProxy)>();
                            for (int gx = 0; gx <= 10; gx++)
                                for (int gz = 0; gz <= 10; gz++)
                                {
                                    double r = rnd.NextDouble();
                                    var pr = r < 0.06 ? bou : r < 0.30 ? yng : r < 0.68 ? mat : old;
                                    float sc = 0.9f + (float)rnd.NextDouble() * 0.25f;
                                    var pos = stage + new Vector3((gx - 5) * 6.5f + ((float)rnd.NextDouble() - 0.5f) * 4f, 0f, (gz - 5) * 6.5f + ((float)rnd.NextDouble() - 0.5f) * 4f);
                                    float yaw = (float)rnd.NextDouble() * 360f;
                                    var go = new GameObject("tree_" + pr.name); go.transform.SetParent(root.transform, false);
                                    go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = Vector3.one * sc;
                                    var rs = new List<Renderer[]>();
                                    Renderer MakeR(Mesh m, string nm, ShadowCastingMode sm)
                                    {
                                        var c = new GameObject(nm); c.transform.SetParent(go.transform, false);
                                        c.transform.localPosition = Pivot(pr); c.transform.localRotation = pr.fix; c.transform.localScale = pr.scale;
                                        c.AddComponent<MeshFilter>().sharedMesh = m;
                                        var mr = c.AddComponent<MeshRenderer>(); mr.sharedMaterial = pr.mat; mr.shadowCastingMode = sm; mr.receiveShadows = true;
                                        if (pr.mat == oldGrass) mr.SetPropertyBlock(oldBlock);
                                        return mr;
                                    }
                                    bool hasProxy = smode == "B" && pr.sh != null;
                                    var l0 = MakeR(pr.lod[0], "L0", ShadowCastingMode.On);
                                    var lg = go.AddComponent<LODGroup>();
                                    var levels = new List<LOD>();
                                    float a = pr.thr[0], b = pr.thr[1], d = pr.thr[2];
                                    levels.Add(new LOD(a, new[] { l0 }));
                                    if (smode == "C" || smode == "E")
                                    {
                                        float mid = Mathf.Sqrt(a * b);
                                        var l1a = MakeR(pr.lod[1], "L1a", smode == "C" ? ShadowCastingMode.On : ShadowCastingMode.Off);
                                        var l1b = MakeR(pr.lod[1], "L1b", ShadowCastingMode.Off);
                                        levels.Add(new LOD(mid, new[] { l1a })); levels.Add(new LOD(b, new[] { l1b }));
                                    }
                                    else if (hasProxy)
                                    {
                                        var l1 = MakeR(pr.lod[1], "L1", ShadowCastingMode.Off); var sh = MakeR(pr.sh, "L1sh", ShadowCastingMode.ShadowsOnly);
                                        levels.Add(new LOD(b, new[] { l1, sh }));
                                    }
                                    else levels.Add(new LOD(b, new[] { MakeR(pr.lod[1], "L1", ShadowCastingMode.On) }));
                                    levels.Add(new LOD(d, new[] { MakeR(pr.lod[2], "L2", ShadowCastingMode.Off) }));
                                    lg.SetLODs(levels.ToArray()); lg.RecalculateBounds();
                                    items.Add((go, pr, sc, pr.thr, hasProxy));
                                }
                            yield return null;
                            foreach (var v in fviews)
                            {
                                if (smode == "A")
                                { var tk = Take($"F_{setTag}_{v.name}", v.eye, v.tgt, v.fov, 10); while (tk.MoveNext()) yield return null; }
                                else { var tk = Take($"F_{setTag}{smode}_{v.name}", v.eye, v.tgt, v.fov, 10, rtS); while (tk.MoveNext()) yield return null; }
                                Aim(v.eye, v.tgt, v.fov);
                                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                                int[] cnt = new int[4]; long tris = 0, shadowTris = 0; int vis = 0;
                                foreach (var it in items)
                                {
                                    float hh = it.pr.lod[0].bounds.size.y * it.scale; var c = it.go.transform.position + Vector3.up * hh * 0.5f;
                                    if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(c, it.pr.lod[0].bounds.size * it.scale))) continue;
                                    vis++;
                                    float dist = Vector3.Distance(v.eye, c), rel = hh / (2f * dist * Mathf.Tan(v.fov * 0.5f * Mathf.Deg2Rad));
                                    int lod = rel > it.thr[0] ? 0 : rel > it.thr[1] ? 1 : rel > it.thr[2] ? 2 : 3;
                                    cnt[lod]++;
                                    if (lod < 3) tris += Tris(it.pr.lod[lod]);
                                    if (lod == 0) shadowTris += Tris(it.pr.lod[0]);
                                    else if (lod == 1)
                                    {
                                        float midT = Mathf.Sqrt(it.thr[0] * it.thr[1]);
                                        if (smode == "A") shadowTris += Tris(it.pr.lod[1]);
                                        else if (smode == "B") shadowTris += it.useShadowProxy ? Tris(it.pr.sh) : Tris(it.pr.lod[1]);
                                        else if (smode == "C" && rel > midT) shadowTris += Tris(it.pr.lod[1]);
                                    }
                                }
                                var on = new List<double>(); var off = new List<double>();
                                for (int r2 = 0; r2 < 5; r2++)
                                    foreach (bool treesOn in new[] { r2 % 2 == 0, r2 % 2 != 0 })
                                    {
                                        root.SetActive(treesOn); yield return null;
                                        var watch = new System.Diagnostics.Stopwatch();
                                        Aim(v.eye, v.tgt, v.fov); cam.targetTexture = rt;
                                        var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                                        for (int f = -2; f < 6; f++)
                                        {
                                            if (f == 0) watch.Start();
                                            cam.Render();
                                            var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32); Graphics.Blit(rt, small);
                                            var act = RenderTexture.active; RenderTexture.active = small; probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                                        }
                                        watch.Stop(); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(probe);
                                        (treesOn ? on : off).Add(watch.Elapsed.TotalMilliseconds / 6.0);
                                    }
                                // FrameTimingManager：逐帧一次 Render，取 cpuFrameTime / gpuFrameTime 中位数；全为 0 则标“未测”
                                var ft = new double[4]; bool ftOk = FrameTimingManager.IsFeatureEnabled();
                                if (ftOk)
                                    for (int k = 0; k < 2; k++)
                                    {
                                        root.SetActive(k == 0); yield return null;
                                        var cl = new List<double>(); var gl = new List<double>(); var arr = new FrameTiming[1];
                                        for (int f = 0; f < 30; f++)
                                        {
                                            Aim(v.eye, v.tgt, v.fov); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null;
                                            FrameTimingManager.CaptureFrameTimings();
                                            if (f >= 8 && FrameTimingManager.GetLatestTimings(1, arr) > 0) { cl.Add(arr[0].cpuFrameTime); gl.Add(arr[0].gpuFrameTime); }
                                        }
                                        cl.Sort(); gl.Sort();
                                        ft[k * 2] = cl.Count > 0 ? cl[cl.Count / 2] : 0; ft[k * 2 + 1] = gl.Count > 0 ? gl[gl.Count / 2] : 0;
                                    }
                                string ftCpu = ft[0] > 0 ? $"{ft[0]:F2}/{ft[2]:F2}" : "未测", ftGpu = (ft[1] > 0 || ft[3] > 0) ? $"{ft[1]:F2}/{ft[3]:F2}" : "未测(无GPU计时)";
                                root.SetActive(true); on.Sort(); off.Sort();
                                table.AppendLine($"| {setTag} | {v.name} | {vis} | {cnt[0]}/{cnt[1]}/{cnt[2]}/{cnt[3]} | {tris} | {shadowTris} | {on[2]:F2} | {off[2]:F2} | {on[2] - off[2]:F2} | {ftCpu} | {ftGpu} |");
                                yield return null;
                            }
                            UnityEngine.Object.Destroy(root); yield return null;
                        }
                    }
                    sbR.AppendLine(); sbR.AppendLine("## 原型林地（121 株，同种子同布局；块内抖动 6.5 m 网格；约 6% Meshy）"); sbR.Append(table.ToString());
                    sbR.AppendLine("方案：old=旧程序化树 VEG_tree + AnimeGrass；r2=R2 香樟+AnimeTree+Meshy G LOD；r3=R3 香樟+AnimeTreeR3+Meshy R3 材质；r4=R4 香樟+AnimeTreeR5+Meshy R4 材质。全部使用投影方案 A（L0/L1 显示网格投影，L2 不投影）；阴影代理 B 仅作实验资产留档，C 未采用。");
                    sbR.AppendLine("LOD 阈值：香樟 0.22/0.07/0.015，Meshy 0.18/0.06/0.01。“整帧墙钟”为编辑器整帧 CPU 墙钟中位数（5 轮交替有树/无树，含渲染提交与回读等待，不是 GPU 时间）；“FrameTiming”列来自 FrameTimingManager（cpuFrameTime/gpuFrameTime 中位数），为 0 时标未测，不得用墙钟差代替 GPU 时间。");
                }

                // ================================ lod：切换点两侧密集采样 + 连续运动帧序列 ================================
                if (mode == "lod")
                {
                    const float fovL = 45f;
                    var pairs = new StringBuilder("proto,boundary,dist,covA,covB,ratioB_A,lumaA,lumaB,dLuma,rgbA,rgbB,satA,satB\n");
                    var seq = new StringBuilder("proto,seq,frame,dist,rel,lod,cov,covDeltaPct,luma,dLuma,tris\n");
                    foreach (var pn in new[] { "r6_young", "r6_mature", "r6_old", "meshy_r5" })
                    {
                        var pr = protos[pn];
                        var goA = Spawn(pr, 0, stage); var goB = Spawn(pr, 1, stage); var goC = Spawn(pr, 2, stage);
                        var gl = new[] { goA, goB, goC };
                        foreach (var g in gl) g.SetActive(false);
                        yield return null;
                        float hs = Height(pr);
                        for (int bnd = 0; bnd < 2; bnd++)
                        {
                            float dB = DistFor(pr, fovL, pr.thr[bnd]);
                            foreach (float k in new[] { 0.80f, 0.86f, 0.92f, 0.96f, 1.0f, 1.04f, 1.08f, 1.14f, 1.2f, 1.28f })
                            {
                                float d = dB * k; var eye = stage + side * d + Vector3.up * 1.6f; var tgt = Mid(pr, stage, 0.5f);
                                gl[bnd].SetActive(true); gl[bnd + 1].SetActive(false);
                                var sa = Measure(gl[bnd], eye, tgt, fovL, (Mathf.Abs(k - 0.92f) < 0.01f || Mathf.Abs(k - 1.08f) < 0.01f) ? Path.Combine(output, $"P_{pn}_b{bnd}_k{k:0.00}_A.png") : null); while (sa.MoveNext()) yield return null;
                                var A = last; gl[bnd].SetActive(false); gl[bnd + 1].SetActive(true);
                                var sb = Measure(gl[bnd + 1], eye, tgt, fovL, (Mathf.Abs(k - 0.92f) < 0.01f || Mathf.Abs(k - 1.08f) < 0.01f) ? Path.Combine(output, $"P_{pn}_b{bnd}_k{k:0.00}_B.png") : null); while (sb.MoveNext()) yield return null;
                                var B = last; gl[bnd + 1].SetActive(false);
                                pairs.AppendLine($"{pn},{bnd}->{bnd + 1},{d:F1},{A.cov:F0},{B.cov:F0},{(A.cov > 0 ? B.cov / A.cov : 0):F3},{A.luma:F4},{B.luma:F4},{B.luma - A.luma:F4},({A.r:F3} {A.g:F3} {A.b:F3}),({B.r:F3} {B.g:F3} {B.b:F3}),{A.sat:F3},{B.sat:F3}");
                            }
                        }
                        // 连续运动双序列：完全相同的相机路径/光照/风相位。auto = 按屏占比自动切 LOD；fixed0/1/2 = 全程固定在某一级。
                        // 真实 pop = auto 在切换帧的覆盖/亮度变化 - 同一帧固定 LOD 序列的变化（相机推进本身造成的变化被扣掉），后处理汇总到 lod_pop.csv。
                        int N = 48; float dStart = DistFor(pr, fovL, pr.thr[1]) * 1.35f, dEnd = DistFor(pr, fovL, pr.thr[0]) * 0.78f;
                        foreach (var sm in new[] { "auto", "fixed0", "fixed1", "fixed2" })
                        {
                            double prevCov = 0, prevLuma = 0;
                            for (int fr = 0; fr < N; fr++)
                            {
                                float t = fr / (float)(N - 1); float d = dStart * Mathf.Pow(dEnd / dStart, t);
                                float rel = hs / (2f * d * Mathf.Tan(fovL * 0.5f * Mathf.Deg2Rad));
                                int lod = sm == "auto" ? (rel > pr.thr[0] ? 0 : rel > pr.thr[1] ? 1 : 2) : (sm[5] - '0');
                                foreach (var g in gl) g.SetActive(false);
                                gl[lod].SetActive(true);
                                var eye = stage + side * d + Vector3.up * 1.6f; var tgt = Mid(pr, stage, 0.5f);
                                metaCtx = $"{pn}|R5|LOD{lod}({sm})|{pr.mat.shader.name}|seq frame {fr}";
                                var ms = Measure(gl[lod], eye, tgt, fovL, sm == "auto" ? Path.Combine(output, $"S_{pn}_{fr:00}_L{lod}.png") : null); while (ms.MoveNext()) yield return null;
                                var s = last;
                                seq.AppendLine($"{pn},{sm},{fr},{d:F1},{rel:F4},{lod},{s.cov:F0},{(fr > 0 && prevCov > 0 ? (s.cov / prevCov - 1) * 100 : 0):F2},{s.luma:F4},{(fr > 0 ? s.luma - prevLuma : 0):F4},{Tris(pr.lod[lod])}");
                                prevCov = s.cov; prevLuma = s.luma;
                            }
                        }
                        foreach (var g in gl) UnityEngine.Object.Destroy(g);
                        yield return null;
                    }
                    File.WriteAllText(Path.Combine(output, "lod_pairs.csv"), pairs.ToString(), new UTF8Encoding(false));
                    File.WriteAllText(Path.Combine(output, "lod_sequence.csv"), seq.ToString(), new UTF8Encoding(false));
                    sbR.AppendLine("\n## LOD：lod_pairs.csv（切换点两侧 0.80–1.28 倍距离，相邻两级同距离覆盖/颜色差）、lod_sequence.csv（相机匀速对数推进 48 帧，手动按屏占比切 LOD；帧图 S_*.png）。\n局限：静态逐帧序列，不是实时视频；LOD 切换由本脚本按与 LODGroup 相同的屏占比公式手动执行，未测 LODGroup 的淡入淡出。");
                }

                // ================================ stress：近景多株 LOD0 压力测试（16 株，全部强制 LOD0，机位在树间，视角 70°） ================================
                if (mode == "stress")
                {
                    var tab = new StringBuilder("| 方案 | 株数 | 三角面(全 LOD0) | 整帧墙钟ms(有树) | 整帧墙钟ms(无树) | 墙钟差 | FrameTiming CPU ms 有/无 | FrameTiming GPU ms 有/无 |\n|---|---|---|---|---|---|---|---|\n");
                    foreach (var tag in new[] { "r3", "r4", "r5" })
                    {
                        Proto A, B;
                        if (tag == "old") { A = oldList.Count > 1 ? oldList[1] : oldList[0]; B = oldList.Count > 2 ? oldList[2] : oldList[0]; }
                        else { A = protos[tag + "_mature"]; B = protos[tag + "_old"]; }
                        var root = new GameObject("Stress_" + tag); long tris = 0;
                        for (int gx = 0; gx < 4; gx++)
                            for (int gz = 0; gz < 4; gz++)
                            {
                                var pr = ((gx + gz) % 2 == 0) ? A : B;
                                var go = Spawn(pr, 0, stage + new Vector3(-8.25f + gx * 5.5f + (gz % 2) * 1.2f, 0f, -8.25f + gz * 5.5f), (gx * 53 + gz * 29) % 360);
                                go.transform.SetParent(root.transform, true); tris += Tris(pr.lod[0]);
                            }
                        yield return null;
                        var eye = stage + new Vector3(-2.75f, 1.7f, -2.75f); var tgt = stage + new Vector3(12f, 4.5f, 12f);
                        metaCtx = $"stress {tag}: 16 trees all LOD0 ({A.name}/{B.name}) {A.mat.shader.name}";
                        { var tk = Take($"Z_{tag}_stress", eye, tgt, 70f, 8); while (tk.MoveNext()) yield return null; }
                        var onL = new List<double>(); var offL = new List<double>();
                        for (int r2 = 0; r2 < 5; r2++)
                            foreach (bool treesOn in new[] { r2 % 2 == 0, r2 % 2 != 0 })
                            {
                                root.SetActive(treesOn); yield return null;
                                var watch = new System.Diagnostics.Stopwatch(); Aim(eye, tgt, 70f); cam.targetTexture = rt;
                                var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                                for (int f = -2; f < 6; f++)
                                {
                                    if (f == 0) watch.Start();
                                    cam.Render();
                                    var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32); Graphics.Blit(rt, small);
                                    var act = RenderTexture.active; RenderTexture.active = small; probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                                }
                                watch.Stop(); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(probe);
                                (treesOn ? onL : offL).Add(watch.Elapsed.TotalMilliseconds / 6.0);
                            }
                        var ft = new double[4]; bool ftOk = FrameTimingManager.IsFeatureEnabled();
                        if (ftOk)
                            for (int k = 0; k < 2; k++)
                            {
                                root.SetActive(k == 0); yield return null;
                                var cl = new List<double>(); var gl2 = new List<double>(); var arr = new FrameTiming[1];
                                for (int f = 0; f < 30; f++)
                                {
                                    Aim(eye, tgt, 70f); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null;
                                    FrameTimingManager.CaptureFrameTimings();
                                    if (f >= 8 && FrameTimingManager.GetLatestTimings(1, arr) > 0) { cl.Add(arr[0].cpuFrameTime); gl2.Add(arr[0].gpuFrameTime); }
                                }
                                cl.Sort(); gl2.Sort();
                                ft[k * 2] = cl.Count > 0 ? cl[cl.Count / 2] : 0; ft[k * 2 + 1] = gl2.Count > 0 ? gl2[gl2.Count / 2] : 0;
                            }
                        root.SetActive(true); onL.Sort(); offL.Sort();
                        string ftCpu = ft[0] > 0 ? $"{ft[0]:F2}/{ft[2]:F2}" : "未测", ftGpu = (ft[1] > 0 || ft[3] > 0) ? $"{ft[1]:F2}/{ft[3]:F2}" : "未测(无GPU计时)";
                        tab.AppendLine($"| {tag} | 16 | {tris} | {onL[2]:F2} | {offL[2]:F2} | {onL[2] - offL[2]:F2} | {ftCpu} | {ftGpu} |");
                        UnityEngine.Object.Destroy(root); yield return null;
                    }
                    sbR.AppendLine(); sbR.AppendLine("## 近景多株 LOD0 压力测试（16 株，强制 LOD0，机位在树间）"); sbR.Append(tab.ToString());
                    sbR.AppendLine("整帧墙钟 = 编辑器整帧 CPU 墙钟中位数（含渲染提交与回读等待）；FrameTiming 列为 FrameTimingManager 数据，0 则标未测。墙钟差不能当 GPU 时间。");
                }

                // ================================ shadow：投影代理 A/B/C 的地面树影、树冠自阴影、外来阴影 ================================
                if (mode == "shadow")
                {
                    var sh = new StringBuilder("proto,option,shadow_px,shadow_m2,iou_vs_L0,mean_dark_inside_ref\n");
                    var sh2 = new StringBuilder("proto,option,crown_luma,crown_luma_std,cov\n");
                    float topH = 28f, fovT = 50f; float pxM = 2f * topH * Mathf.Tan(fovT * 0.5f * Mathf.Deg2Rad) / H;
                    foreach (var pn in new[] { "r6_young", "r6_mature", "r6_old", "meshy_r5" })
                    {
                        var pr = protos[pn];
                        var eye = stage + Vector3.up * topH + sunFlat * 0.01f; var tgt = stage;
                        foreach (var _s in Settle(eye, tgt, fovT, rt)) yield return null;
                        var gb = Grab(rt); var gbPix = gb.GetPixels32(); double baseLuma = 0; int bn = 0;
                        for (int i = 0; i < gbPix.Length; i += 37) { baseLuma += 0.2126 * gbPix[i].r + 0.7152 * gbPix[i].g + 0.0722 * gbPix[i].b; bn++; }
                        baseLuma /= bn; UnityEngine.Object.DestroyImmediate(gb);
                        bool[] refMask = null;
                        var opts = new List<(string name, Mesh mesh, bool on)> { ("REF_L0", pr.lod[0], true), ("A_L1_mesh", pr.lod[1], true) };
                        if (pr.sh != null) opts.Add(("B_L1_proxy", pr.sh, true));
                        opts.Add(("C_L1_far_none", pr.lod[1], false)); opts.Add(("L2_mesh(no cast)", pr.lod[2], false));
                        foreach (var o in opts)
                        {
                            var go = new GameObject("ShadowCaster"); go.AddComponent<MeshFilter>().sharedMesh = o.mesh;
                            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = pr.mat; mr.shadowCastingMode = o.on ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
                            go.transform.SetPositionAndRotation(stage + Pivot(pr), pr.fix); go.transform.localScale = pr.scale;
                            if (pr.mat == oldGrass) mr.SetPropertyBlock(oldBlock);
                            yield return null;
                            foreach (var _s in Settle(eye, tgt, fovT, rt)) yield return null;
                            var gt = Grab(rt); var px = gt.GetPixels32(); var mask = new bool[px.Length]; int cnt = 0;
                            for (int i = 0; i < px.Length; i++) { double lu = 0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b; if (lu < baseLuma * 0.80) { mask[i] = true; cnt++; } }
                            if (o.name == "REF_L0") refMask = mask;
                            int inter = 0, uni = 0; double dark = 0; int dn = 0;
                            for (int i = 0; i < mask.Length; i++) { bool a = mask[i], b = refMask[i]; if (a && b) inter++; if (a || b) uni++; if (b) { dark += 1.0 - (0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b) / baseLuma; dn++; } }
                            sh.AppendLine($"{pn},{o.name},{cnt},{cnt * pxM * pxM:F1},{(uni > 0 ? (double)inter / uni : 0):F3},{(dn > 0 ? dark / dn : 0):F3}");
                            Save(rt, Path.Combine(output, $"SH_{pn}_{o.name.Replace('(', '_').Replace(')', '_')}.png"));
                            UnityEngine.Object.DestroyImmediate(gt); UnityEngine.Object.Destroy(go); yield return null;
                        }
                        // 树冠自阴影：可见 L1 网格 + 投影来自（A：自身 / B：代理 / REF：L0 全细节显示+投影）；固定侧光机位
                        float hs = Height(pr); float dView = DistFor(pr, 45f, pr.thr[0]) * 0.9f;
                        var eyeC = stage + side * dView + sunFlat * dView * 0.25f + Vector3.up * 1.6f; var tgtC = Mid(pr, stage, 0.5f);
                        var variants = new List<(string name, int visLod, Mesh caster, ShadowCastingMode visMode)> { ("REF_L0_visible_L0_cast", 0, null, ShadowCastingMode.On), ("A_visL1_castL1", 1, null, ShadowCastingMode.On) };
                        if (pr.sh != null) variants.Add(("B_visL1_castProxy", 1, pr.sh, ShadowCastingMode.Off));
                        variants.Add(("E_visL1_nocast", 1, null, ShadowCastingMode.Off));
                        foreach (var vr in variants)
                        {
                            var go = Spawn(pr, vr.visLod, stage); go.GetComponent<MeshRenderer>().shadowCastingMode = vr.visMode;
                            GameObject proxy = null;
                            if (vr.caster != null) { proxy = new GameObject("Proxy"); proxy.AddComponent<MeshFilter>().sharedMesh = vr.caster; var pm = proxy.AddComponent<MeshRenderer>(); pm.sharedMaterial = pr.mat; pm.shadowCastingMode = ShadowCastingMode.ShadowsOnly; proxy.transform.SetPositionAndRotation(go.transform.position, go.transform.rotation); proxy.transform.localScale = go.transform.localScale; }
                            yield return null;
                            var mk = Measure(go, eyeC, tgtC, 45f, Path.Combine(output, $"SC_{pn}_{vr.name}.png")); while (mk.MoveNext()) yield return null;
                            sh2.AppendLine($"{pn},{vr.name},{last.luma:F4},{last.p95:F4},{last.cov:F0}");
                            UnityEngine.Object.Destroy(go); if (proxy != null) UnityEngine.Object.Destroy(proxy); yield return null;
                        }
                    }
                    // 外来阴影：一堵墙遮住半棵树，树本身仍须接收（接收端未动，只看是否正常）
                    {
                        var pr = protos["r6_mature"]; var go = Spawn(pr, 0, stage);
                        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = stage + sunFlat * 4.5f + Vector3.up * 5f; wall.transform.localScale = new Vector3(0.6f, 10f, 9f);
                        wall.transform.rotation = Quaternion.LookRotation(sideV(side), Vector3.up);
                        yield return null;
                        { var tk = Take("SF_foreign_wall", stage + side * 22f + Vector3.up * 3.5f, stage + Vector3.up * 4.5f, 45f, 8); while (tk.MoveNext()) yield return null; }
                        UnityEngine.Object.Destroy(wall); UnityEngine.Object.Destroy(go); yield return null;
                    }
                    File.WriteAllText(Path.Combine(output, "shadow_ground.csv"), sh.ToString(), new UTF8Encoding(false));
                    File.WriteAllText(Path.Combine(output, "shadow_selfshadow.csv"), sh2.ToString(), new UTF8Encoding(false));
                }
            }
            File.WriteAllText(Path.Combine(output, "report.md"), sbR.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(output, "shots_meta.csv"), meta.ToString(), new UTF8Encoding(false));
        }

        static Vector3 sideV(Vector3 s) => s;
    }
}

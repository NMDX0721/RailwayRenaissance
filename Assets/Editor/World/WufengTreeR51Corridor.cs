using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 乔木 R5.1：真实走廊集成预览（仅编辑器、Play 模式、不保存场景、不改正式脚本）。
    /// 做法：打开 WufengCorridor_V1，运行期隐藏 WufengGroundScatter 的散布乔木（ReviewHide），用它的同一批实例矩阵
    /// （位置/数量/随机种子/缩放全部原样，只去掉旧模型节点变换）自绘 旧 / R4 / R5 三套；固定在场景里的 Meshy 乔木只在内存里换网格与材质。
    /// 退出 Play 即还原。环境变量：R51_OUT 输出目录（必须为空）；R51_MODE=shots|seq|stats 逗号分隔；R51_CAMS 机位文件（首次写、之后读，保证三套同机位）。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengTreeR51Corridor
    {
        const string PendingKey = "WufengTreeR51Corridor.Pending";
        const string R4Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R4.fbx";
        const string R5Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R5.fbx";
        const string Mf = "Assets/Models/World/MeshyFoliage/";
        const string MeshyR4Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R4.mat";
        const string MeshyR5Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R5.mat";
        const int W = 2560, H = 1440;
        const BindingFlags Hid = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string[] ModeName = { "old", "r4", "r5" };
        static readonly float[] LodThr = { 0.22f, 0.07f, 0.015f };       // 与 R5 验证一致的香樟屏幕比例阈值
        static readonly string[] VariantOf = { "young", "mature", "old" };   // 散布里 3 个旧模型槽 → 3 个龄级，等权
        static double deadline;
        static IEnumerator job;
        static int jobFrame;

        static WufengTreeR51Corridor()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 3300.0;
            EditorApplication.update += Tick;
            RenderPipelineManager.beginCameraRendering += OnBegin;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 3300.0;
            EditorApplication.update += Tick;
            RenderPipelineManager.beginCameraRendering += OnBegin;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("timeout"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4 || Time.frameCount == jobFrame) return;
            jobFrame = Time.frameCount;
            try { job ??= Job(Environment.GetEnvironmentVariable("R51_MODE") ?? "shots"); if (!job.MoveNext()) Finish(null); }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            SessionState.SetBool(PendingKey, false);
            WufengGroundScatter.ReviewHide = -1;
            if (error == null) Debug.Log("WUFENG_TREE_R51_OK"); else Debug.LogError("WUFENG_TREE_R51_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        // ------------------------------------------------------------------ 基础工具
        static void Save(RenderTexture rt, string path)
        {
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var act = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = act;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
        static Dictionary<string, Mesh> Meshes(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
        static Mesh First(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
        static readonly Dictionary<Mesh, (int tri, int vert)> meshCount = new();
        static (int tri, int vert) Count(Mesh m)
        {
            if (m == null) return (0, 0);
            if (meshCount.TryGetValue(m, out var c)) return c;
            long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return meshCount[m] = ((int)n, m.vertexCount);
        }
        static float Ground(float x, float z)
        {
            var t = WufengSite.TileAt(x, z);
            return t == null ? 0f : t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;
        }
        static Vector3 On(Vector3 p, float lift) => new(p.x, Ground(p.x, p.z) + lift, p.z);
        static float SlopeDeg(float x, float z)
        {
            const float d = 1.5f;
            float gx = (Ground(x + d, z) - Ground(x - d, z)) / (2f * d), gz = (Ground(x, z + d) - Ground(x, z - d)) / (2f * d);
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }
        static string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:F3},{1:F3},{2:F3}", v.x, v.y, v.z);
        static Vector3 V(string s) { var c = s.Split(','); return new Vector3(float.Parse(c[0], CultureInfo.InvariantCulture), float.Parse(c[1], CultureInfo.InvariantCulture), float.Parse(c[2], CultureInfo.InvariantCulture)); }

        // ------------------------------------------------------------------ 散布乔木实例
        struct Inst { public Matrix4x4 m; public Vector3 p; public float s; public int slot; }
        sealed class ModelSlot { public int index, ord; public Matrix4x4 nodeInv; public Mesh[] oldMesh; public Mesh[][] mesh = new Mesh[3][]; public float[] size = new float[3]; }
        static WufengGroundScatter scatter;
        static readonly List<ModelSlot> slots = new();
        static readonly List<(object patch, float near, float mid)> patchList = new();
        static readonly Dictionary<Matrix4x4[], Inst[]> converted = new();
        static Material[] camphorMat = new Material[3];          // [mode]
        static Material[] meshyMat = new Material[3];
        static int mode;                                          // 0 旧（场景原样）1 R4 2 R5
        static Mesh[] meshyR3;
        static readonly Plane[] planes = new Plane[6];
        static readonly List<Matrix4x4>[] pool = new List<Matrix4x4>[9];
        static readonly Bounds[] poolBounds = new Bounds[9];
        static readonly bool[] poolUsed = new bool[9];
        static readonly Matrix4x4[] chunk = new Matrix4x4[1023];
        static int diagN;
        static Camera reviewCam;
        static bool drawOn = true;

        sealed class Stat
        {
            public int[] lodInst = new int[4];                     // L0 L1 L2 剔除/远
            public long tri, vert, shadowTri; public int inst, calls, shadowCalls;
            public HashSet<Mesh> meshes = new();
            public void Add(Stat o) { for (int i = 0; i < 4; i++) lodInst[i] += o.lodInst[i]; tri += o.tri; vert += o.vert; shadowTri += o.shadowTri; inst += o.inst; calls += o.calls; shadowCalls += o.shadowCalls; foreach (var m in o.meshes) meshes.Add(m); }
        }
        static Stat lastScatter = new();
        static readonly Dictionary<long, int> lodMemo = new();    // 实例键 → 上一次 LOD（连续性）
        static int lodSwitches;

        static IEnumerable<(object patch, float near, float mid)> AllPatches()
        {
            foreach (var name in new[] { "litter", "forest" })
            {
                var layer = typeof(WufengGroundScatter).GetField(name, Hid).GetValue(scatter);
                float near = (float)layer.GetType().GetField("near").GetValue(layer), mid = (float)layer.GetType().GetField("mid").GetValue(layer);
                foreach (var p in ((IDictionary)layer.GetType().GetField("patches").GetValue(layer)).Values) yield return (p, near, mid);
            }
            foreach (var p in (IList)typeof(WufengGroundScatter).GetField("fixedPatches", Hid).GetValue(scatter)) yield return (p, 25f, 85f);
        }
        static Bounds PatchBounds(object patch) => (Bounds)patch.GetType().GetField("bounds").GetValue(patch);
        static Matrix4x4[][] PatchItems(object patch) => (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);

        static Inst[] Convert(Matrix4x4[] arr, ModelSlot sl)
        {
            if (converted.TryGetValue(arr, out var c) && c.Length == arr.Length) return c;
            c = new Inst[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                var m = arr[i] * sl.nodeInv;
                c[i] = new Inst { m = m, p = new Vector3(m.m03, m.m13, m.m23), s = m.GetColumn(0).magnitude, slot = sl.index };
            }
            return converted[arr] = c;
        }

        static int PickLod(float size, float d, float tanHalf, out float rel)
        {
            rel = size / Mathf.Max(0.001f, 2f * d * tanHalf);
            return rel >= LodThr[0] ? 0 : rel >= LodThr[1] ? 1 : rel >= LodThr[2] ? 2 : 3;
        }

        // 评审期绘制（R4/R5 的 3 个龄级）与统计（旧：复刻散布自己的“块距离”规则；R4/R5：逐株按屏幕占比选级）
        static void OnBegin(ScriptableRenderContext ctx, Camera c)
        {
            if (!drawOn || scatter == null || c != reviewCam || c.cameraType != CameraType.Game) return;
            var st = new Stat();
            GeometryUtility.CalculateFrustumPlanes(c, planes);
            var eye = c.transform.position; float tanHalf = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
            if (mode == 0)
            {   // 旧树仍由散布自己画；这里只复刻它的规则做统计
                foreach (var (patch, near, mid) in AllPatches())
                {
                    var b = PatchBounds(patch); var bb = b; bb.Expand(14f);
                    if (!GeometryUtility.TestPlanesAABB(planes, bb)) continue;
                    float d = Mathf.Sqrt(b.SqrDistance(eye)); int lod = d < near ? 0 : d < mid ? 1 : 2;
                    var items = PatchItems(patch);
                    foreach (var sl in slots)
                    {
                        var arr = items[sl.index]; if (arr.Length == 0 || d > 750f) continue;
                        int n = 0;
                        foreach (var m in arr)
                        {
                            var p = new Vector3(m.m03, m.m13, m.m23); bool seen = true;
                            for (int q = 0; q < 6; q++) if (planes[q].GetDistanceToPoint(p) < -14f) { seen = false; break; }
                            if (seen) n++;
                        }
                        if (n == 0) continue;
                        var mesh = sl.oldMesh[lod] != null ? sl.oldMesh[lod] : sl.oldMesh[0]; var cnt = Count(mesh);
                        st.lodInst[lod] += n; st.inst += n; st.tri += (long)cnt.tri * n; st.vert += (long)cnt.vert * n; st.meshes.Add(mesh); st.calls++;
                        if (lod < 2) { st.shadowTri += (long)cnt.tri * n; st.shadowCalls++; }
                    }
                }
                lastScatter = st; return;
            }
            foreach (var l in pool) l.Clear();
            Array.Clear(poolUsed, 0, poolUsed.Length);
            foreach (var (patch, _, _) in AllPatches())
            {
                var b = PatchBounds(patch); var bb = b; bb.Expand(14f);
                if (!GeometryUtility.TestPlanesAABB(planes, bb)) continue;
                var items = PatchItems(patch);
                foreach (var sl in slots)
                {
                    var arr = items[sl.index]; if (arr.Length == 0) continue;
                    var conv = Convert(arr, sl);
                    foreach (var it in conv)
                    {
                        float d = Vector3.Distance(eye, it.p + Vector3.up * 4f * it.s); if (d > 750f) continue;
                        bool seen = true;
                        for (int q = 0; q < 6; q++) if (planes[q].GetDistanceToPoint(it.p + Vector3.up * 4f * it.s) < -14f * it.s) { seen = false; break; }
                        if (!seen) continue;
                        int lod = PickLod(sl.size[0] * it.s, d, tanHalf, out float relDbg);
                        if (diagN < 6 && (lod == 3 || diagN < 2)) { diagN++; Debug.Log($"R51_DIAG inst slot={sl.index} s={it.s:F4} d={d:F1} rel={relDbg:F4} size0={sl.size[0]:F3} lod={lod} tanHalf={tanHalf:F3}"); }
                        long key = ((long)Mathf.RoundToInt(it.p.x * 10f) << 32) ^ (uint)Mathf.RoundToInt(it.p.z * 10f);
                        if (lodMemo.TryGetValue(key, out int prev) && prev != lod) lodSwitches++;
                        lodMemo[key] = lod;
                        if (lod >= 3) { st.lodInst[3]++; continue; }
                        int slot = sl.ord * 3 + lod; if (slot >= 9) continue;
                        pool[slot].Add(it.m);
                        var one = new Bounds(it.p + Vector3.up * 5f * it.s, Vector3.one * 16f * it.s);
                        if (!poolUsed[slot]) { poolUsed[slot] = true; poolBounds[slot] = one; } else poolBounds[slot].Encapsulate(one);
                    }
                }
            }
            for (int slot = 0; slot < 9; slot++)
            {
                var list = pool[slot]; if (list.Count == 0) continue;
                int j = slot / 3, lod = slot % 3; var sl = j < slots.Count ? slots[j] : null; if (sl == null) continue;
                var mesh = sl.mesh[lod][mode]; var cnt = Count(mesh);
                var rp = new RenderParams(camphorMat[mode]) { camera = c, receiveShadows = true, shadowCastingMode = lod < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, worldBounds = poolBounds[slot] };
                for (int off = 0; off < list.Count; off += 1023)
                {
                    int n = Mathf.Min(1023, list.Count - off);
                    list.CopyTo(off, chunk, 0, n);
                    Graphics.RenderMeshInstanced(rp, mesh, 0, chunk, n);
                    st.calls++; if (lod < 2) st.shadowCalls++;
                }
                st.lodInst[lod] += list.Count; st.inst += list.Count; st.tri += (long)cnt.tri * list.Count; st.vert += (long)cnt.vert * list.Count; st.meshes.Add(mesh);
                if (lod < 2) st.shadowTri += (long)cnt.tri * list.Count;
            }
            lastScatter = st;
        }

        // ------------------------------------------------------------------ Meshy 固定树（场景里的 LODGroup 实例）
        sealed class MeshyTree { public Transform t; public LODGroup g; public MeshRenderer[] mr; public MeshFilter[] mf; public Mesh[] origMesh; public Material[] origMat; public float[] thr; public float size; public bool lush; }
        static readonly List<MeshyTree> meshy = new();
        static void CollectMeshy()
        {
            meshy.Clear();
            foreach (var (root, lush) in new[] { ("Meshy_Broadleaf_Forest", false), ("Meshy_LushTree_Forest", true) })
            {
                var go = GameObject.Find(root); if (go == null) continue;
                foreach (Transform t in go.transform)
                {
                    var g = t.GetComponent<LODGroup>(); if (g == null) continue;
                    var lods = g.GetLODs();
                    var mfs = t.GetComponentsInChildren<MeshFilter>(true); var mrs = t.GetComponentsInChildren<MeshRenderer>(true);
                    if (mfs.Length < 3) continue;
                    meshy.Add(new MeshyTree { t = t, g = g, mf = mfs, mr = mrs, origMesh = mfs.Select(m => m.sharedMesh).ToArray(), origMat = mrs.Select(m => m.sharedMaterial).ToArray(), thr = lods.Select(l => l.screenRelativeTransitionHeight).ToArray(), size = g.size * Mathf.Max(t.lossyScale.x, t.lossyScale.y), lush = lush });
                }
            }
        }
        static void ApplyMeshy(int m)
        {
            foreach (var t in meshy)
            {
                if (t.lush) continue;
                for (int i = 0; i < Mathf.Min(3, t.mf.Length); i++)
                {
                    t.mf[i].sharedMesh = m == 0 ? t.origMesh[i] : meshyR3[i];
                    t.mr[i].sharedMaterial = m == 0 ? t.origMat[i] : meshyMat[m];
                }
            }
        }
        static Stat MeshyStats(Camera c, bool lushToo)
        {
            var st = new Stat(); var eye = c.transform.position; float tanHalf = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
            GeometryUtility.CalculateFrustumPlanes(c, planes);
            foreach (var t in meshy)
            {
                if (t.lush && !lushToo) continue;
                var ctr = t.t.position + Vector3.up * 3f * t.t.lossyScale.y; float d = Vector3.Distance(eye, ctr);
                bool seen = true; for (int q = 0; q < 6; q++) if (planes[q].GetDistanceToPoint(ctr) < -7f * t.t.lossyScale.y) { seen = false; break; }
                if (!seen || d > 800f) continue;
                float rel = t.size / Mathf.Max(0.001f, 2f * d * tanHalf);
                int lod = -1; for (int i = 0; i < t.thr.Length; i++) if (rel >= t.thr[i]) { lod = i; break; }
                if (lod < 0) { st.lodInst[3]++; continue; }
                var mesh = t.mf[Mathf.Min(lod, t.mf.Length - 1)].sharedMesh; var cn = Count(mesh);
                st.lodInst[lod]++; st.inst++; st.tri += cn.tri; st.vert += cn.vert; st.meshes.Add(mesh); st.calls++;
                if (lod == 0) { st.shadowTri += cn.tri; st.shadowCalls++; }
            }
            return st;
        }

        static void SetMode(int m)
        {
            mode = m;
            WufengGroundScatter.ReviewHide = m == 0 ? -1 : 6;     // Kind.Tree
            ApplyMeshy(m);
            lodMemo.Clear();
        }

        // ------------------------------------------------------------------ 作业
        sealed class Shot { public string name; public Vector3 from, to; public float fov, hour; public float near = 0.05f; public string note = ""; }
        static StringBuilder meta, statCsv, report;

        static IEnumerator Job(string modes)
        {
            var output = Environment.GetEnvironmentVariable("R51_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/tree_r51";
            if (Directory.Exists(output) && Directory.GetFiles(output).Length > 0) throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);
            meta = new StringBuilder("file,mode,hour,camera_pos,camera_target,fov,resolution,note\n");
            statCsv = new StringBuilder("shot,mode,scatterInst,L0,L1,L2,far,scatterTri,scatterVert,scatterShadowTri,scatterCalls,shadowCalls,meshyInst,meshyL0,meshyL1,meshyL2,meshyTri,meshyVert,lushInst,lushTri,totalTreeTri,totalTreeVert,instBytes,meshKB,unityBatches,unityTris,unityVerts,unityShadowCasters,frameMsMedian,frameMsMin,frameMsMax,ftCpuMs,ftGpuMs\n");
            report = new StringBuilder();
            var cam = reviewCam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            scatter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (cam == null || scatter == null || alignment == null) throw new Exception("Scene is missing camera, scatter or alignment");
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

            // ———— 资产 ————
            var k4 = Meshes(R4Kit); var k5 = Meshes(R5Kit);
            var mat4 = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR4")) { enableInstancing = true, name = "R51_R4" };
            var mat5 = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR5")) { enableInstancing = true, name = "R51_R5" };
            camphorMat[1] = mat4; camphorMat[2] = mat5;
            meshyMat[1] = AssetDatabase.LoadAssetAtPath<Material>(MeshyR4Mat); meshyMat[2] = AssetDatabase.LoadAssetAtPath<Material>(MeshyR5Mat);
            meshyR3 = Enumerable.Range(0, 3).Select(i => First($"{Mf}WF_Meshy_Broadleaf_Tree_R3_LOD{i}.fbx")).ToArray();
            if (meshyR3.Any(m => m == null)) throw new Exception("Meshy R3 LOD meshes missing");
            var modelsList = (IList)typeof(WufengGroundScatter).GetField("models", Hid).GetValue(scatter);
            for (int i = 0; i < pool.Length; i++) pool[i] = new List<Matrix4x4>();
            slots.Clear();
            for (int i = 0; i < modelsList.Count; i++)
            {
                var mo = modelsList[i]; var kind = mo.GetType().GetField("kind").GetValue(mo).ToString();
                if (kind != "Tree") continue;
                var sl = new ModelSlot { index = i, ord = slots.Count, nodeInv = ((Matrix4x4)mo.GetType().GetField("node").GetValue(mo)).inverse, oldMesh = (Mesh[])mo.GetType().GetField("mesh").GetValue(mo) };
                string v = VariantOf[slots.Count % 3];
                sl.mesh[0] = new Mesh[3]; sl.mesh[1] = new Mesh[3]; sl.mesh[2] = new Mesh[3];
                for (int l = 0; l < 3; l++)
                {
                    sl.mesh[l] = new Mesh[3];
                    sl.mesh[l][1] = k4[$"VEG_camphorR4_{v}_L{l}"]; sl.mesh[l][2] = k5[$"VEG_camphorR5_{v}_L{l}"]; sl.mesh[l][0] = sl.oldMesh[l];
                }
                var b0 = sl.mesh[0][2].bounds; sl.size[0] = Mathf.Max(b0.size.x, b0.size.y, b0.size.z);
                { var ob = sl.oldMesh[0].bounds; var nd = sl.nodeInv.inverse; Debug.Log($"R51_DIAG slot={i} r5L0size={b0.size} oldL0size={ob.size} nodeScale={nd.lossyScale} nodeRot={nd.rotation.eulerAngles}"); }
                slots.Add(sl);
            }
            if (slots.Count == 0) throw new Exception("No tree models in scatter");
            CollectMeshy();
            report.AppendLine($"# R5.1 真实走廊集成预览记录 time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={W}x{H}");
            report.AppendLine($"散布乔木模型槽 {slots.Count}（旧：{string.Join("/", slots.Select(s => Count(s.oldMesh[0]).tri))} L0 三角）→ 龄级 {string.Join("/", slots.Select((s, i) => VariantOf[i % 3]))}；Meshy 固定树：阔叶 {meshy.Count(t => !t.lush)} 株，Lush {meshy.Count(t => t.lush)} 株（Lush 三套均保持原样，只换阔叶）。");
            report.AppendLine("模型槽到龄级的映射为评审假设（3 个旧槽 ↔ young/mature/old 等权），正式接入时需另定占比；位置、数量、缩放、种子均为正式散布原样。");

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            int msaa = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rt.Create();
            var rtM = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rtM.Create();
            float baseFov = cam.fieldOfView;
            var sunDir = -RenderSettings.sun.transform.forward;
            var sunFlat = new Vector3(sunDir.x, 0f, sunDir.z).normalized;
            var sideV = Quaternion.Euler(0f, 90f, 0f) * sunFlat;

            void Aim(Vector3 from, Vector3 to, float fov, float near = 0.05f, float hour = 9.5f)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                cam.fieldOfView = fov; cam.nearClipPlane = near;
                Shader.SetGlobalFloat("_WufengWindShift", 3.7f - Time.timeSinceLevelLoad);
                var light = RenderSettings.sun;
                Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
            }
            IEnumerable Warm(Vector3 from, Vector3 to, int frames, float hour = 9.5f)
            {
                CorridorAtmosphereController.Current?.SetHour(hour);
                for (int i = 0; i < frames; i++) { Aim(from, to, 60f); cam.targetTexture = rtM; cam.Render(); cam.targetTexture = null; yield return null; }
            }
            IEnumerable<Inst> TreesIn(Vector3 c0, float r)
            {
                foreach (var (patch, _, _) in AllPatches())
                {
                    var b = PatchBounds(patch); b.Expand(r * 2f);
                    if (!b.Contains(c0)) continue;
                    var items = PatchItems(patch);
                    foreach (var sl in slots)
                        foreach (var it in Convert(items[sl.index], sl))
                            if ((new Vector3(it.p.x, 0, it.p.z) - new Vector3(c0.x, 0, c0.z)).sqrMagnitude < r * r) yield return it;
                }
            }

            // ———— 机位（文件固定，保证三套同机位） ————
            var camFile = Environment.GetEnvironmentVariable("R51_CAMS");
            var shots = new List<Shot>();
            if (!string.IsNullOrEmpty(camFile) && File.Exists(camFile))
            {
                foreach (var line in File.ReadAllLines(camFile))
                {
                    var f = line.Split(';'); if (f.Length < 6) continue;
                    shots.Add(new Shot { name = f[0], from = V(f[1]), to = V(f[2]), fov = float.Parse(f[3], CultureInfo.InvariantCulture), hour = float.Parse(f[4], CultureInfo.InvariantCulture), near = float.Parse(f[5], CultureInfo.InvariantCulture), note = f.Length > 6 ? f[6] : "" });
                }
            }
            else
            {
                // 候选里程扫描：每处暖机，数散布乔木、成熟/老龄株、地形起伏
                var cand = new List<(double s, int n, int big, float relief, int dense, Vector3 densePos)>();
                for (double s = 300; s <= 7800; s += 300)
                {
                    var st = alignment.SampleAt(s);
                    foreach (var __w in Warm(st.Position + Vector3.up * 3f, st.Position + st.Forward * 30f + Vector3.up * 2f, 22)) yield return null;
                    var ts = TreesIn(st.Position, 90f).ToList();
                    int bigCount = ts.Count(t => t.slot != slots[0].index);
                    float relief = ts.Count == 0 ? 0f : ts.Max(t => SlopeDeg(t.p.x, t.p.z));
                    int dense = 0; Vector3 dp = st.Position;
                    foreach (var t in ts) { int c2 = ts.Count(o => (o.p - t.p).sqrMagnitude < 30f * 30f && o.slot != slots[0].index); if (c2 > dense) { dense = c2; dp = t.p; } }
                    cand.Add((s, ts.Count, bigCount, relief, dense, dp));
                    report.AppendLine($"scan s={s:F0} trees90={ts.Count} bigSlots={bigCount} maxSlope={relief:F0} denseBig30={dense}");
                }
                var A = cand.OrderByDescending(c => c.big - Mathf.Abs(c.n - 90) * 0.3f).First();
                var C = cand.OrderByDescending(c => c.relief + c.big * 0.05f).First();
                var D = cand.OrderByDescending(c => c.dense).First();
                report.AppendLine($"anchors A(s={A.s}) 平坦林缘 C(s={C.s}) 起伏地 D(s={D.s}) 密林");
                // —— A：铁路旁 ——
                var stA = alignment.SampleAt(A.s);
                foreach (var __w in Warm(stA.Position + Vector3.up * 3f, stA.Position + stA.Forward * 30f, 30)) yield return null;
                var treesA = TreesIn(stA.Position, 70f).Where(t => t.slot != slots[0].index).ToList();
                Inst? PickNear(IEnumerable<Inst> src, Vector3 origin, float min, float max, Func<Inst, bool> ok = null)
                {
                    Inst? best = null; float bd = 1e9f;
                    foreach (var t in src)
                    {
                        float d = (t.p - origin).magnitude; if (d < min || d > max || (ok != null && !ok(t))) continue;
                        if (Mathf.Abs(d - (min + max) * 0.5f) < bd) { bd = Mathf.Abs(d - (min + max) * 0.5f); best = t; }
                    }
                    return best;
                }
                float LatOf(Vector3 p, CorridorTrackSample st0) => Vector3.Dot(p - st0.Position, st0.Right);
                var near1 = PickNear(treesA, stA.Position, 14f, 24f, t => t.s >= 0.9f) ?? PickNear(treesA, stA.Position, 8f, 40f) ?? treesA.First();
                float sideSgn = Mathf.Sign(LatOf(near1.p, stA));
                var rightDir = stA.Right * sideSgn;
                var eyeRail = stA.Position + Vector3.up * 1.7f;
                shots.Add(new Shot { name = "01_ped_rail_near", from = On(stA.Position + rightDir * 5f, 1.7f), to = near1.p + Vector3.up * 4.5f * near1.s, fov = 50f, hour = 9.5f, note = "普通人物高度（1.7 m），铁路旁约 5 m 处看 15–25 m 外乔木" });
                shots.Add(new Shot { name = "02_rail_mid", from = eyeRail + Vector3.up * 0.3f, to = stA.Position + stA.Forward * 120f + Vector3.up * 4f, fov = 52f, hour = 9.5f, note = "铁路沿线中景，站在线路上顺线看" });
                shots.Add(new Shot { name = "04_cab", from = stA.Position + Vector3.up * 2.74f + stA.Right * 0.65f, to = stA.Position + stA.Forward * 80f + Vector3.up * 3.2f, fov = baseFov, hour = 9.5f, note = "驾驶室司机眼位（车体系 1.38 m + 轨面 1.36 m），顺线前看" });
                shots.Add(new Shot { name = "05_window", from = stA.Position + Vector3.up * 2.45f + rightDir * 1.35f, to = stA.Position + Vector3.up * 3.2f + rightDir * 20f + stA.Forward * 7f, fov = 56f, hour = 9.5f, note = "客运车厢车窗眼位（无车体网格，位置按客舱高度）斜前方看车外" });
                shots.Add(new Shot { name = "10_dusk_rail", from = eyeRail + Vector3.up * 0.3f, to = stA.Position + stA.Forward * 110f + Vector3.up * 4f, fov = 52f, hour = 17.6f, note = "黄昏铁路沿线" });
                // 太阳向机位：大乔木（mature/old 槽、缩放≥1）
                var big = PickNear(treesA, stA.Position, 14f, 40f, t => t.slot != slots[0].index && t.s >= 1.0f) ?? PickNear(treesA, stA.Position, 10f, 50f, t => t.slot != slots[0].index) ?? near1;
                var bt = big.p;
                shots.Add(new Shot { name = "07_sunlit_mature", from = On(bt + sunFlat * 17f, 1.7f), to = bt + Vector3.up * 5.5f * big.s, fov = 46f, hour = 9.5f, note = "太阳在背后的受光乔木" });
                shots.Add(new Shot { name = "08_backlit_crown", from = On(bt - sunFlat * 16f, 1.4f), to = bt + Vector3.up * 7f * big.s, fov = 50f, hour = 9.5f, note = "真逆光，看树冠与透光" });
                var shadeC = bt - sunFlat * 3.5f * big.s;
                shots.Add(new Shot { name = "09_canopy_shade", from = On(shadeC + sideV * 2.0f, 1.4f), to = On(shadeC - sunFlat * 5f - sideV * 3f, 0.4f), fov = 55f, hour = 9.5f, note = "树冠遮阴里的地面与灌木" });
                shots.Add(new Shot { name = "11_mouse_up_tree", from = On(bt + sideV * 5f, 0.04f), to = bt + Vector3.up * 4f, fov = 62f, hour = 9.5f, near = 0.01f, note = "3 cm 微型角色仰视乔木" });
                shots.Add(new Shot { name = "12_mouse_root", from = On(bt + sideV * 1.0f * big.s, 0.04f), to = On(bt, 0.20f), fov = 60f, hour = 9.5f, near = 0.01f, note = "3 cm 微型角色看根部" });
                // 林内步行：近邻最多的一株周围
                var inForest = treesA.OrderByDescending(t => treesA.Count(o => (o.p - t.p).sqrMagnitude < 20f * 20f)).First();
                var other = PickNear(treesA, inForest.p, 6f, 14f) ?? inForest;
                shots.Add(new Shot { name = "06_forest_walk", from = On(inForest.p + (inForest.p - other.p).normalized * 4f + sideV * 2f, 1.7f), to = other.p + Vector3.up * 5f * other.s, fov = 58f, hour = 9.5f, note = "林内人物步行视角" });
                // —— C：起伏地形（远景与不规则地形根部）——
                var stC = alignment.SampleAt(C.s);
                foreach (var __w in Warm(stC.Position + Vector3.up * 3f, stC.Position + stC.Forward * 30f, 30)) yield return null;
                var treesC = TreesIn(stC.Position, 80f).Where(t => t.slot != slots[0].index).ToList();
                var steep = treesC.OrderByDescending(t => SlopeDeg(t.p.x, t.p.z) - Mathf.Abs((t.p - stC.Position).magnitude - 35f) * 0.15f).First();
                var down = (steep.p - On(steep.p, 0f)); // placeholder
                var n = Vector3.up; var tile = WufengSite.TileAt(steep.p.x, steep.p.z);
                if (tile != null) { var td = tile.terrainData; var tOrg = tile.transform.position; n = td.GetInterpolatedNormal((steep.p.x - tOrg.x) / td.size.x, (steep.p.z - tOrg.z) / td.size.z); }
                var downhill = new Vector3(n.x, 0f, n.z).normalized; if (downhill.sqrMagnitude < 0.01f) downhill = sideV;
                shots.Add(new Shot { name = "13_irregular_root", from = On(steep.p + downhill * 2.6f * steep.s, 0.7f), to = On(steep.p, 0.35f), fov = 52f, hour = 9.5f, note = $"不规则地形上的根部（坡度 {SlopeDeg(steep.p.x, steep.p.z):F0}°，缩放 {steep.s:F2}，槽 {steep.slot}）" });
                shots.Add(new Shot { name = "13b_irregular_root_wide", from = On(steep.p + downhill * 7f * steep.s - sunFlat * 0f, 1.5f), to = On(steep.p, 1.2f), fov = 55f, hour = 9.5f, note = "同一株的较远视角" });
                var hill = On(stC.Position + stC.Right * (sideSgn * 150f), 0f); hill.y = Mathf.Max(hill.y, stC.Position.y) + 30f;
                shots.Add(new Shot { name = "03_slope_far", from = hill, to = stC.Position + stC.Forward * 120f + Vector3.up * 10f, fov = 46f, hour = 9.5f, note = "山坡森林远景（线路侧方高处俯看）" });
                // —— D：密林 ——
                var stD = alignment.SampleAt(D.s);
                foreach (var __w in Warm(stD.Position + Vector3.up * 3f, stD.Position + stD.Forward * 30f, 30)) yield return null;
                var treesD = TreesIn(D.densePos, 40f).Where(t => t.slot != slots[0].index).ToList();
                var cen = treesD.Count == 0 ? D.densePos : (Vector3)(treesD.Aggregate(Vector3.zero, (a, t) => a + t.p) / treesD.Count);
                var farT = treesD.OrderByDescending(t => (t.p - cen).magnitude).FirstOrDefault();
                var dirD = (cen - farT.p).sqrMagnitude > 1f ? (cen - farT.p).normalized : sideV;
                shots.Add(new Shot { name = "14_dense_forest", from = On(cen - dirD * 22f, 2.2f), to = cen + dirD * 8f + Vector3.up * 5f, fov = 55f, hour = 9.5f, note = $"多株成熟/老龄乔木密生处（30 m 内 {D.dense} 株）" });
                shots = shots.OrderBy(s => s.name).ToList();
                if (!string.IsNullOrEmpty(camFile))
                    File.WriteAllLines(camFile, shots.Select(s => $"{s.name};{F(s.from)};{F(s.to)};{s.fov.ToString(CultureInfo.InvariantCulture)};{s.hour.ToString(CultureInfo.InvariantCulture)};{s.near.ToString(CultureInfo.InvariantCulture)};{s.note}"));
            }
            File.WriteAllText(Path.Combine(output, "shots_plan.txt"), string.Join("\n", shots.Select(s => $"{s.name} | {F(s.from)} -> {F(s.to)} | fov {s.fov} | hour {s.hour} | {s.note}")));

            // ———— 逐机位 × 三套 ————
            foreach (var shot in shots.Where(_ => modes.Contains("shots")))
            {
                foreach (var __w in Warm(shot.from, shot.to, 26, shot.hour)) yield return null;
                foreach (int m in new[] { 0, 1, 2 })
                {
                    SetMode(m);
                    cam.targetTexture = rt;
                    for (int w = 0; w < 5; w++) { Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render(); yield return null; }
                    Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render();
                    Save(rt, Path.Combine(output, $"{shot.name}__{ModeName[m]}.png"));
                    meta.AppendLine($"{shot.name}__{ModeName[m]}.png,{ModeName[m]},{shot.hour:F1},({shot.from.x - 4000f:F1} {shot.from.y - 900f:F1} {shot.from.z - 4000f:F1}),({shot.to.x - 4000f:F1} {shot.to.y - 900f:F1} {shot.to.z - 4000f:F1}),{shot.fov:F0},{W}x{H},\"{shot.note}\"");
                    var sc = lastScatter; var my = MeshyStats(cam, false); var lush = MeshyStats(cam, true);
                    lush.tri -= my.tri; lush.inst -= my.inst;
                    long instBytes = (long)sc.inst * 64; long meshKB = 0; foreach (var me in sc.meshes.Concat(my.meshes)) meshKB += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(me) / 1024;
                    // 整帧墙钟：5 轮 × 8 帧取中位数；FrameTiming 另取
                    var times = new List<double>(); var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                    for (int r = 0; r < 5; r++)
                    {
                        var watch = new System.Diagnostics.Stopwatch();
                        for (int f = -2; f < 8; f++)
                        {
                            if (f == 0) watch.Start();
                            Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render();
                            var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32); Graphics.Blit(rt, small);
                            var act = RenderTexture.active; RenderTexture.active = small; probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                        }
                        watch.Stop(); times.Add(watch.Elapsed.TotalMilliseconds / 8.0);
                    }
                    UnityEngine.Object.DestroyImmediate(probe); times.Sort();
                    int ub = UnityStats.drawCalls, ut = UnityStats.triangles, uv = UnityStats.vertices, usc = UnityStats.shadowCasters;
                    double ftc = 0, ftg = 0;
                    if (FrameTimingManager.IsFeatureEnabled())
                    {
                        var cl = new List<double>(); var gl = new List<double>(); var arr = new FrameTiming[1];
                        for (int f = 0; f < 20; f++)
                        {
                            Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render(); yield return null;
                            FrameTimingManager.CaptureFrameTimings();
                            if (f >= 6 && FrameTimingManager.GetLatestTimings(1, arr) > 0) { cl.Add(arr[0].cpuFrameTime); gl.Add(arr[0].gpuFrameTime); }
                        }
                        cl.Sort(); gl.Sort(); ftc = cl.Count > 0 ? cl[cl.Count / 2] : 0; ftg = gl.Count > 0 ? gl[gl.Count / 2] : 0;
                    }
                    cam.targetTexture = null;
                    statCsv.AppendLine(string.Join(",", shot.name, ModeName[m], sc.inst, sc.lodInst[0], sc.lodInst[1], sc.lodInst[2], sc.lodInst[3], sc.tri, sc.vert, sc.shadowTri, sc.calls, sc.shadowCalls,
                        my.inst, my.lodInst[0], my.lodInst[1], my.lodInst[2], my.tri, my.vert, lush.inst, lush.tri, sc.tri + my.tri + lush.tri, sc.vert + my.vert, instBytes, meshKB, ub, ut, uv, usc,
                        times[2].ToString("F2"), times[0].ToString("F2"), times[4].ToString("F2"), ftc > 0 ? ftc.ToString("F2") : "未测", ftg > 0 ? ftg.ToString("F2") : "未测"));
                    yield return null;
                }
                SetMode(0);
            }

            // ———— 车窗运动连续性：相机沿线 20 m/s、0.5 s 一帧，逐帧记录树的 LOD 切换株数与整帧亮度变化 ————
            if (modes.Contains("seq"))
            {
                var seqDir = Path.Combine(output, "seq"); Directory.CreateDirectory(seqDir);
                var seqCsv = new StringBuilder("mode,frame,s,trees,L0,L1,L2,lodSwitches,meanLuma,dLuma\n");
                var sShot = shots.FirstOrDefault(x => x.name == "05_window");
                double s0 = 0; { double best = 0; for (double s = 300; s < 7800; s += 5) { var p = alignment.SampleAt(s).Position; var pf = sShot?.from ?? p; if (new Vector2(p.x - pf.x, p.z - pf.z).magnitude < 2.2f) { best = s; break; } } s0 = best > 0 ? best : 300; }
                foreach (int m in new[] { 0, 1, 2 })
                {
                    SetMode(m); double prevLuma = -1; var rtSeq = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa }; rtSeq.Create();
                    for (int fr = 0; fr < 48; fr++)
                    {
                        lodSwitches = 0; double s = s0 + fr * 10.0; var st = alignment.SampleAt(s); var side = st.Right * (sShot != null ? Mathf.Sign(Vector3.Dot(sShot.to - sShot.from, st.Right)) : 1f);
                        var from = st.Position + Vector3.up * 2.45f + side * 1.35f; var to = from + side * 20f + st.Forward * 7f + Vector3.up * 0.8f;
                        for (int w = 0; w < (fr == 0 ? 8 : 2); w++) { Aim(from, to, 56f); cam.targetTexture = rtSeq; cam.Render(); yield return null; }
                        Aim(from, to, 56f); cam.targetTexture = rtSeq; cam.Render();
                        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); var act = RenderTexture.active; RenderTexture.active = rtSeq; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); RenderTexture.active = act;
                        var px = tex.GetPixels32(); double lum = 0; foreach (var c in px) lum += (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0; lum /= px.Length;
                        if (fr % 6 == 0) File.WriteAllBytes(Path.Combine(seqDir, $"{ModeName[m]}_{fr:D2}.png"), tex.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(tex); cam.targetTexture = null;
                        var sc = lastScatter;
                        seqCsv.AppendLine($"{ModeName[m]},{fr},{s:F0},{sc.inst},{sc.lodInst[0]},{sc.lodInst[1]},{sc.lodInst[2]},{(m == 0 ? -1 : lodSwitches)},{lum:F4},{(prevLuma < 0 ? 0 : lum - prevLuma):F4}");
                        prevLuma = lum;
                    }
                }
                SetMode(0);
                File.WriteAllText(Path.Combine(output, "seq.csv"), seqCsv.ToString());
            }

            File.WriteAllText(Path.Combine(output, "shots_meta.csv"), meta.ToString());
            File.WriteAllText(Path.Combine(output, "stats.csv"), statCsv.ToString());
            File.WriteAllText(Path.Combine(output, "run_log.md"), report.ToString());
            SetMode(0);
        }
    }
}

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
    public static class WufengTreePlacement
    {
        const string PendingKey = "WufengTreePlacement.Pending";
        const string R4Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R4.fbx";
        const string R5Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R5.fbx";
        const string R6Kit = "Assets/Models/World/CamphorProto/WF_Camphor_R6.fbx";
        const string Mf = "Assets/Models/World/MeshyFoliage/";
        const string MeshyR4Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R4.mat";
        const string MeshyR5Mat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R5.mat";
        const int W = 2560, H = 1440;
        const BindingFlags Hid = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string[] ModeName = { "old", "r4", "r5", "r6b", "r6a", "r6c" };
        static readonly float[][] Wts = { null, null, null, new[] { 0.30f, 0.60f, 0.10f }, new[] { 0.45f, 0.50f, 0.05f }, new[] { 0.15f, 0.65f, 0.20f } };   // R6 龄级占比 B(优先) / A / C
        static readonly float[] AgeMid = { 5.0f, 8.5f, 11.5f };            // young 4–6 / mature 7–10 / old 10–13 m 的目标中位高度
        static readonly Mesh[][] r6Mesh = { new Mesh[3], new Mesh[3], new Mesh[3] };   // [age][lod]
        static readonly float[] r6Size = new float[3], r6K = new float[3];
        static readonly int[,] ageLod = new int[3, 4];
        static readonly Dictionary<long, int> ageFix = new();
        static Dictionary<long, (Vector3 np, int age)> place; static bool placeLoaded;
        static long K(float x, float z) => (long)Mathf.RoundToInt(x * 10f) * 1000003L + Mathf.RoundToInt(z * 10f);
        static void LoadPlace()
        {
            placeLoaded = true; var path = Environment.GetEnvironmentVariable("R7_PLACE"); if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            place = new();
            foreach (var line in File.ReadAllLines(path).Skip(1)) { var c = line.Split(','); if (c.Length < 5) continue; var f = CultureInfo.InvariantCulture; place[K(float.Parse(c[0], f), float.Parse(c[1], f))] = (new Vector3(float.Parse(c[2], f), 0f, float.Parse(c[3], f)), int.Parse(c[4])); }
            Debug.Log("R7_PLACE loaded overrides=" + place.Count);
        }
        static int AgeOf(Vector3 p, int m)
        {
            if (m == 3 && ageFix.Count > 0 && ageFix.TryGetValue(K(p.x, p.z), out var fixedAge)) return fixedAge;
            var w = Wts[m]; uint h = (uint)(Mathf.RoundToInt(p.x * 10f) * 73856093) ^ (uint)(Mathf.RoundToInt(p.z * 10f) * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
            float u = (h % 10007u) / 10007f; return u < w[0] ? 0 : u < w[0] + w[1] ? 1 : 2;
        }
        static readonly float[] LodThr = { 0.22f, 0.07f, 0.015f };       // 与 R5 验证一致的香樟屏幕比例阈值
        static readonly string[] VariantOf = { "young", "mature", "old" };   // 散布里 3 个旧模型槽 → 3 个龄级，等权
        static double deadline;
        static IEnumerator job;
        static int jobFrame;

        static WufengTreePlacement()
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
        static Material[] camphorMat = new Material[6];          // [mode]
        static Material[] meshyMat = new Material[6];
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
        static Stat lastScatter = new(), oldRule = new();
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
                if (!placeLoaded) LoadPlace();
                if (place != null && place.TryGetValue(K(m.m03, m.m23), out var pl))
                {
                    float dy = m.m13 - Ground(m.m03, m.m23); int ageOrig = pl.age;
                    m.m03 = pl.np.x; m.m23 = pl.np.z; m.m13 = Ground(pl.np.x, pl.np.z) + dy;
                    c[i].m = m; c[i].p = new Vector3(m.m03, m.m13, m.m23); ageFix[K(m.m03, m.m23)] = ageOrig;
                }
            }
            return converted[arr] = c;
        }

        static int PickLod(float size, float d, float tanHalf, out float rel)
        {
            rel = size / Mathf.Max(0.001f, 2f * d * tanHalf);
            return rel >= LodThr[0] ? 0 : rel >= LodThr[1] ? 1 : rel >= LodThr[2] ? 2 : 3;
        }

        // 评审期绘制（R4/R5 的 3 个龄级）与统计（旧：复刻散布自己的“块距离”规则；R4/R5：逐株按屏幕占比选级）
        static bool rtMode;
        static int AL(int a, int l) => rtMode && scatter != null && scatter.TreeR6 != null ? scatter.TreeR6.AgeLod[a, l] : ageLod[a, l];
        static Stat RtStat()
        {
            var t = scatter != null ? scatter.TreeR6 : null; var st = new Stat(); if (t == null) return st;
            for (int l = 0; l < 4; l++) for (int a = 0; a < 3; a++) st.lodInst[l] += t.AgeLod[a, l];
            st.inst = t.Instances; st.tri = t.Triangles; st.shadowTri = t.ShadowTriangles; st.calls = t.Calls; st.shadowCalls = t.ShadowCalls; return st;
        }
        static bool skipCamphor; static readonly int[] ClearW = new int[3];
        static void OnBegin(ScriptableRenderContext ctx, Camera c)
        {
            if (skipCamphor && mode >= 3) { lastScatter = new Stat(); return; }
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
                // 同剔除规则（逐株按屏幕占比，<1.5% 不画）下旧模型的三角/株数：与 R5/R6 对照用
                var rs = new Stat(); float tanH0 = tanHalf;
                foreach (var (patch, _, _) in AllPatches())
                {
                    var bb2 = PatchBounds(patch); bb2.Expand(14f);
                    if (!GeometryUtility.TestPlanesAABB(planes, bb2)) continue;
                    var items2 = PatchItems(patch);
                    foreach (var sl in slots)
                    {
                        var arr2 = items2[sl.index]; if (arr2.Length == 0) continue;
                        foreach (var it in Convert(arr2, sl))
                        {
                            float d = Vector3.Distance(eye, it.p + Vector3.up * 4f * it.s); if (d > 750f) continue;
                            bool seen = true; for (int q = 0; q < 6; q++) if (planes[q].GetDistanceToPoint(it.p + Vector3.up * 4f * it.s) < -14f * it.s) { seen = false; break; }
                            if (!seen) continue;
                            var ob = sl.oldMesh[0].bounds; float osz = Mathf.Max(ob.size.x, ob.size.y, ob.size.z);
                            int lod2 = PickLod(osz * it.s, d, tanH0, out _);
                            if (lod2 >= 3) { rs.lodInst[3]++; continue; }
                            var m2 = sl.oldMesh[lod2] != null ? sl.oldMesh[lod2] : sl.oldMesh[0]; var c2 = Count(m2);
                            rs.lodInst[lod2]++; rs.inst++; rs.tri += c2.tri; rs.vert += c2.vert; if (lod2 < 2) rs.shadowTri += c2.tri;
                        }
                    }
                }
                oldRule = rs;
                lastScatter = st; return;
            }
            foreach (var l in pool) l.Clear();
            Array.Clear(poolUsed, 0, poolUsed.Length);
            Array.Clear(ageLod, 0, ageLod.Length);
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
                        int age = sl.ord % 3; float eff = it.s; Matrix4x4 mm = it.m;
                        if (mode >= 3) { age = AgeOf(it.p, mode); eff = r6K[age] * Mathf.Clamp(it.s, 0.80f, 1.20f); mm = it.m * Matrix4x4.Scale(Vector3.one * (eff / Mathf.Max(1e-4f, it.s))); }
                        int lod = PickLod((mode >= 3 ? r6Size[age] : sl.size[0]) * (mode >= 3 ? eff : it.s), d, tanHalf, out float relDbg);
                        if (diagN < 6 && (lod == 3 || diagN < 2)) { diagN++; Debug.Log($"R51_DIAG inst slot={sl.index} s={it.s:F4} d={d:F1} rel={relDbg:F4} size0={sl.size[0]:F3} lod={lod} tanHalf={tanHalf:F3}"); }
                        long key = ((long)Mathf.RoundToInt(it.p.x * 10f) << 32) ^ (uint)Mathf.RoundToInt(it.p.z * 10f);
                        if (lodMemo.TryGetValue(key, out int prev) && prev != lod) lodSwitches++;
                        lodMemo[key] = lod;
                        if (lod >= 3) { st.lodInst[3]++; ageLod[age, 3]++; continue; }
                        int slot = (mode >= 3 ? age : sl.ord) * 3 + lod; if (slot >= 9) continue;
                        ageLod[age, lod]++;
                        pool[slot].Add(mm);
                        var one = new Bounds(it.p + Vector3.up * 5f * eff, Vector3.one * 18f * eff);
                        if (!poolUsed[slot]) { poolUsed[slot] = true; poolBounds[slot] = one; } else poolBounds[slot].Encapsulate(one);
                    }
                }
            }
            for (int slot = 0; slot < 9; slot++)
            {
                var list = pool[slot]; if (list.Count == 0) continue;
                int j = slot / 3, lod = slot % 3; var sl = j < slots.Count ? slots[j] : null; if (sl == null) continue;
                var mesh = mode >= 3 ? r6Mesh[j][lod] : sl.mesh[lod][mode]; var cnt = Count(mesh);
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

        static int[] RunModes() => (Environment.GetEnvironmentVariable("R6_RUN") ?? "0,2,3").Split(',').Select(int.Parse).ToArray();
        static readonly string[] RatioShots = { "02_rail_mid", "03_slope_far", "06_forest_walk", "14_dense_forest", "05_window" };
        static int[] ModesFor(string shot)
        {
            var l = RunModes().ToList();
            if (Environment.GetEnvironmentVariable("R6_RATIOS") == "1" && RatioShots.Contains(shot)) { if (!l.Contains(4)) l.Add(4); if (!l.Contains(5)) l.Add(5); }
            return l.ToArray();
        }
        static void SetMode(int m)
        {
            mode = m; Array.Clear(ageLod, 0, ageLod.Length);   // R6.1：切模式时清空龄级统计，避免旧模式残留
            WufengGroundScatter.ReviewHide = m == 0 ? -1 : 6;     // Kind.Tree
            ApplyMeshy(m);
            lodMemo.Clear();
        }

        // ------------------------------------------------------------------ 作业
        sealed class Shot { public string name; public Vector3 from, to; public float fov, hour; public float near = 0.05f; public string note = ""; }
        static StringBuilder meta, statCsv, report;

        // ------------------------------------------------------------------ 三角面几何（枝条面片与电线 / 限界的真实相交检查，不只看顶点）
        static Vector3 ClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a; var ac = c - a; var ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            var bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2; if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            var cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6; if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4; if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float den = 1f / (va + vb + vc); return a + ab * (vb * den) + ac * (vc * den);
        }
        static float SegSegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            var d1 = q1 - p1; var d2 = q2 - p2; var r = p1 - p2; float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r), s, t;
            if (a <= 1e-9f && e <= 1e-9f) return r.magnitude;
            if (a <= 1e-9f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-9f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    s = den > 1e-9f ? Mathf.Clamp01((b * f - c * e) / den) : 0f; t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); } else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return (p1 + d1 * s - (p2 + d2 * t)).magnitude;
        }
        static float SegTriDist(Vector3 a, Vector3 b, Vector3 t0, Vector3 t1, Vector3 t2)
        {
            var n = Vector3.Cross(t1 - t0, t2 - t0); float da = Vector3.Dot(a - t0, n), db = Vector3.Dot(b - t0, n);
            if (n.sqrMagnitude > 1e-12f && da * db <= 0f && Mathf.Abs(da - db) > 1e-12f)
            {
                var pt = a + (b - a) * (da / (da - db));
                if ((ClosestOnTri(pt, t0, t1, t2) - pt).sqrMagnitude < 1e-10f) return 0f;
            }
            float d = Mathf.Min((ClosestOnTri(a, t0, t1, t2) - a).magnitude, (ClosestOnTri(b, t0, t1, t2) - b).magnitude);
            d = Mathf.Min(d, SegSegDist(a, b, t0, t1)); d = Mathf.Min(d, SegSegDist(a, b, t1, t2)); return Mathf.Min(d, SegSegDist(a, b, t2, t0));
        }
        // 三角形裁到轨面以上 (0, hTop) 的高度带后，剩余多边形到轨道中线的最小横距（跨过中线记 0）
        static float ClippedMinLat(Span<Vector2> poly, int n, float hTop, Span<Vector2> tmp)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                float lim = pass == 0 ? 0f : hTop; int m = 0;
                for (int i = 0; i < n; i++)
                {
                    var a = poly[i]; var b = poly[(i + 1) % n];
                    bool ia = pass == 0 ? a.y > lim : a.y < lim, ib = pass == 0 ? b.y > lim : b.y < lim;
                    if (ia) tmp[m++] = a;
                    if (ia != ib) { float t = (lim - a.y) / (b.y - a.y); tmp[m++] = new Vector2(Mathf.Lerp(a.x, b.x, t), lim); }
                }
                n = m; if (n == 0) return float.PositiveInfinity;
                for (int i = 0; i < n; i++) poly[i] = tmp[i];
            }
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            for (int i = 0; i < n; i++) { lo = Mathf.Min(lo, poly[i].x); hi = Mathf.Max(hi, poly[i].x); }
            return lo <= 0f && hi >= 0f ? 0f : Mathf.Min(Mathf.Abs(lo), Mathf.Abs(hi));
        }

        static IEnumerator Job(string modes)
        {
            var output = Environment.GetEnvironmentVariable("R51_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/tree_r51";
            if (Directory.Exists(output) && Directory.GetFiles(output).Length > 0) throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);
            meta = new StringBuilder("file,mode,hour,camera_pos,camera_target,fov,resolution,note\n");
            statCsv = new StringBuilder("shot,mode,scatterInst,L0,L1,L2,far,scatterTri,scatterVert,scatterShadowTri,scatterCalls,shadowCalls,meshyInst,meshyL0,meshyL1,meshyL2,meshyTri,meshyVert,lushInst,lushTri,totalTreeTri,totalTreeVert,instBytes,meshKB,unityBatches,unityTris,unityVerts,unityShadowCasters,frameMsMedian,frameMsMin,frameMsMax,ftCpuMs,ftGpuMs,ageY_L0,ageY_L1,ageY_L2,ageY_far,ageM_L0,ageM_L1,ageM_L2,ageM_far,ageO_L0,ageO_L1,ageO_L2,ageO_far,oldRuleInst,oldRuleL0,oldRuleL1,oldRuleL2,oldRuleFar,oldRuleTri,oldRuleShadowTri\n");
            report = new StringBuilder();
            var cam = reviewCam = Camera.main;
            rtMode = Environment.GetEnvironmentVariable("R7_RT") == "1"; if (rtMode) drawOn = false;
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
            var k4 = Meshes(R4Kit); var k5 = Meshes(R5Kit); var k6 = Meshes(R6Kit);
            var mat4 = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR4")) { enableInstancing = true, name = "R51_R4" };
            var mat5 = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR5")) { enableInstancing = true, name = "R51_R5" };
            camphorMat[1] = mat4; camphorMat[2] = mat5;
            var mat6 = new Material(Shader.Find("RailwayRenaissance/AnimeTreeR6")) { enableInstancing = true, name = "R6" };
            for (int mi = 3; mi < 6; mi++) camphorMat[mi] = mat6;
            for (int a = 0; a < 3; a++)
            {
                for (int l = 0; l < 3; l++) r6Mesh[a][l] = k6[$"VEG_camphorR6_{VariantOf[a]}_L{l}"];
                var bb6 = r6Mesh[a][0].bounds; r6Size[a] = Mathf.Max(bb6.size.x, bb6.size.y, bb6.size.z); r6K[a] = AgeMid[a] / Mathf.Max(0.5f, bb6.size.y);
                Debug.Log($"R6_DIAG age={VariantOf[a]} L0 bounds={bb6.size} k={r6K[a]:F3}");
            }
            meshyMat[1] = AssetDatabase.LoadAssetAtPath<Material>(MeshyR4Mat); meshyMat[2] = AssetDatabase.LoadAssetAtPath<Material>(MeshyR5Mat);
            for (int mi = 3; mi < 6; mi++) meshyMat[mi] = meshyMat[2];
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
            report.AppendLine($"# R6 真实走廊验收记录 time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={W}x{H}");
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
            // ———— R6：真实地形根部特写（0/10/20/32/42° 左右各取一株真实实例，从坡的侧面看，能看出下坡侧根是否悬空） ————
            if (!shots.Any(x => x.name.StartsWith("15_")))
            {
                var cand15 = new List<Inst>(); var used15 = new HashSet<Vector2Int>();
                for (double s15 = 300; s15 <= 7800; s15 += 400) { var st15 = alignment.SampleAt(s15); foreach (var __w15 in Warm(st15.Position + Vector3.up * 3f, st15.Position + st15.Forward * 30f, 12)) yield return null; cand15.AddRange(TreesIn(st15.Position, 120f).Where(t => t.s > 0.85f && t.s < 1.25f && AgeOf(t.p, 3) >= 1)); }
                Debug.Log($"R6_DIAG root candidates={cand15.Count}");
                foreach (var tg in new[] { 2f, 10f, 20f, 32f, 42f })
                {
                    Inst? best = null; float bd = 1e9f;
                    foreach (var t in cand15)
                    {
                        var key15 = new Vector2Int(Mathf.RoundToInt(t.p.x), Mathf.RoundToInt(t.p.z)); if (used15.Contains(key15)) continue;
                        float dg = Mathf.Abs(SlopeDeg(t.p.x, t.p.z) - tg); if (dg < bd) { bd = dg; best = t; }
                    }
                    if (best == null) continue;
                    var b15 = best.Value; used15.Add(new Vector2Int(Mathf.RoundToInt(b15.p.x), Mathf.RoundToInt(b15.p.z)));
                    float x15 = b15.p.x, z15 = b15.p.z; const float dd = 1.5f;
                    float gx15 = (Ground(x15 + dd, z15) - Ground(x15 - dd, z15)) / (2f * dd), gz15 = (Ground(x15, z15 + dd) - Ground(x15, z15 - dd)) / (2f * dd);
                    var fall = new Vector3(-gx15, 0f, -gz15); fall = fall.sqrMagnitude > 1e-4f ? fall.normalized : sideV;
                    var side15 = Vector3.Cross(Vector3.up, fall).normalized;
                    var g15 = On(new Vector3(x15, 0f, z15), 0f);
                    var cpos = On(g15 + side15 * 3.4f, 0.55f);
                    shots.Add(new Shot { name = $"15_root_s{Mathf.RoundToInt(SlopeDeg(x15, z15)):D2}", from = cpos, to = g15 + Vector3.up * 0.40f, fov = 55f, hour = 9.5f, near = 0.01f, note = $"真实地形根部（坡度 {SlopeDeg(x15, z15):F0}°，目标 {tg:F0}°，缩放 {b15.s:F2}），侧面看" });
                }
                shots = shots.OrderBy(x => x.name).ToList();
                if (!string.IsNullOrEmpty(camFile))
                    File.WriteAllLines(camFile, shots.Select(x => $"{x.name};{F(x.from)};{F(x.to)};{x.fov.ToString(CultureInfo.InvariantCulture)};{x.hour.ToString(CultureInfo.InvariantCulture)};{x.near.ToString(CultureInfo.InvariantCulture)};{x.note}"));
            }
            File.WriteAllText(Path.Combine(output, "shots_plan.txt"), string.Join("\n", shots.Select(s => $"{s.name} | {F(s.from)} -> {F(s.to)} | fov {s.fov} | hour {s.hour} | {s.note}")));

            // ———— 逐机位 × 三套 ————
            var onlyShots = (Environment.GetEnvironmentVariable("R6_SHOTS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var shot in shots.Where(x => modes.Contains("shots") && (onlyShots.Length == 0 || onlyShots.Any(o => x.name.StartsWith(o)))))
            {
                foreach (var __w in Warm(shot.from, shot.to, 26, shot.hour)) yield return null;
                foreach (int m in ModesFor(shot.name))
                {
                    SetMode(m);
                    cam.targetTexture = rt;
                    for (int w = 0; w < 5; w++) { Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render(); yield return null; }
                    Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render();
                    Save(rt, Path.Combine(output, $"{shot.name}__{ModeName[m]}.png"));
                    meta.AppendLine($"{shot.name}__{ModeName[m]}.png,{ModeName[m]},{shot.hour:F1},({shot.from.x - 4000f:F1} {shot.from.y - 900f:F1} {shot.from.z - 4000f:F1}),({shot.to.x - 4000f:F1} {shot.to.y - 900f:F1} {shot.to.z - 4000f:F1}),{shot.fov:F0},{W}x{H},\"{shot.note}\"");
                    var sc = rtMode ? RtStat() : lastScatter; var my = MeshyStats(cam, false); var lush = MeshyStats(cam, true);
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
                        times[2].ToString("F2"), times[0].ToString("F2"), times[4].ToString("F2"), ftc > 0 ? ftc.ToString("F2") : "未测", ftg > 0 ? ftg.ToString("F2") : "未测",
                        AL(0, 0), AL(0, 1), AL(0, 2), AL(0, 3), AL(1, 0), AL(1, 1), AL(1, 2), AL(1, 3), AL(2, 0), AL(2, 1), AL(2, 2), AL(2, 3),
                        m == 0 ? oldRule.inst : 0, m == 0 ? oldRule.lodInst[0] : 0, m == 0 ? oldRule.lodInst[1] : 0, m == 0 ? oldRule.lodInst[2] : 0, m == 0 ? oldRule.lodInst[3] : 0, m == 0 ? oldRule.tri : 0, m == 0 ? oldRule.shadowTri : 0));
                    yield return null;
                }
                SetMode(0);
            }

            // ———— R6.1 叶色来源隔离：同机位逐一改单变量（Meshy/香樟/调色板/透射），看荧光黄绿叶从哪来 ————
            if (modes.Contains("iso"))
            {
                var isoShots = (Environment.GetEnvironmentVariable("R6_SHOTS") ?? "04_cab,06_forest_walk,09_canopy_shade,01_ped_rail_near").Split(',', StringSplitOptions.RemoveEmptyEntries);
                var palMat = new Material(mat6) { name = "R6_palette_flat", enableInstancing = true }; palMat.SetColor("_LeafYoung", mat6.GetColor("_Leaf")); palMat.SetColor("_LeafSun", mat6.GetColor("_Leaf"));
                var ntMat = new Material(mat6) { name = "R6_notrans", enableInstancing = true }; ntMat.SetFloat("_TreeDebug", -1f);
                foreach (var shot in shots.Where(x => isoShots.Any(o => x.name.StartsWith(o))))
                {
                    foreach (var __w in Warm(shot.from, shot.to, 26, shot.hour)) yield return null;
                    foreach (var v in new[] { "base", "nomeshy", "nocamphor", "palette", "notrans" })
                    {
                        SetMode(3); skipCamphor = v == "nocamphor"; camphorMat[3] = v == "palette" ? palMat : v == "notrans" ? ntMat : mat6;
                        foreach (var t in meshy) foreach (var r in t.mr) r.enabled = v != "nomeshy";
                        cam.targetTexture = rt;
                        for (int w = 0; w < 5; w++) { Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render(); yield return null; }
                        Aim(shot.from, shot.to, shot.fov, shot.near, shot.hour); cam.Render();
                        Save(rt, Path.Combine(output, $"ISO_{shot.name}__{v}.png")); cam.targetTexture = null;
                    }
                    skipCamphor = false; camphorMat[3] = mat6; foreach (var t in meshy) foreach (var r in t.mr) r.enabled = true;
                    SetMode(0);
                }
            }

            // ———— R6.1 铁路净空：B 方案全部实例（静态 + 风动最大位移）对列车限界、电线杆/电线、建筑/道路类物体的几何净空 ————
            if (modes.Contains("clear"))
            {
                const float windMax = 0.25f;      // AnimeTreeR6 顶点风：lean ≤ 1·(0.03+0.16·gust≤1)=0.19 m，flutter ≤ 0.04 m，下垂 ≤ 0.03 m
                const float halfW = 2.44f, hTop = 5.50f;   // 建筑限界：半宽 2.44 m，轨面以上 5.5 m（≥ 机车车辆限界 3.4 m 宽 × 4.8 m 高）
                var stn = new List<(Vector3 p, Vector3 r)>(); for (double s = 0; s <= 8100; s += 2.0) { var q = alignment.SampleAt(s); stn.Add((q.Position, q.Right)); }
                var grid = new Dictionary<Vector2Int, List<int>>();
                for (int i = 0; i < stn.Count; i++) { var k = new Vector2Int(Mathf.FloorToInt(stn[i].p.x / 8f), Mathf.FloorToInt(stn[i].p.z / 8f)); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i); }
                int Nearest(Vector3 p, out float d2)
                {
                    int best = -1; d2 = 1e18f; var k0 = new Vector2Int(Mathf.FloorToInt(p.x / 8f), Mathf.FloorToInt(p.z / 8f));
                    for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
                        if (grid.TryGetValue(new Vector2Int(k0.x + dx, k0.y + dz), out var l)) foreach (int i in l) { float dd = (stn[i].p.x - p.x) * (stn[i].p.x - p.x) + (stn[i].p.z - p.z) * (stn[i].p.z - p.z); if (dd < d2) { d2 = dd; best = i; } }
                    return best;
                }
                var wires = new List<(Vector3 a, Vector3 b)>(); var poleB = new List<Bounds>(); var bldB = new List<(string n, Bounds b)>();
                foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    var nm = tr.name;
                    if (nm == "Telegraph_Wire") { var ax = tr.rotation * Vector3.up * tr.localScale.y; wires.Add((tr.position - ax, tr.position + ax)); }
                    else if (nm.StartsWith("Telegraph_Pole_")) { var rr = tr.GetComponentsInChildren<Renderer>(); if (rr.Length > 0) { var b = rr[0].bounds; foreach (var r in rr) b.Encapsulate(r.bounds); poleB.Add(b); } }
                    else { var l = nm.ToLowerInvariant(); if ((l.Contains("station") || l.Contains("building") || l.Contains("house") || l.Contains("platform") || l.Contains("bridge") || l.Contains("road") || l.Contains("shed") || l.Contains("站") || l.Contains("房")) && tr.childCount == 0) { var r = tr.GetComponent<Renderer>(); if (r != null && r.bounds.size.x < 60f && r.bounds.size.z < 60f) bldB.Add((nm, r.bounds)); } }
                }
                if (wires.Count == 0)
                {   // 运行时场景里没有可查询的 Telegraph_Wire 物体：按 WufengCorridorBuilder 同一公式（80 m 一杆，杆距线 -4.6 m / 站区 -8.6 / -8.2，线高 5.98 m，线距 ±0.56 m，垂度 0.34 m，3 段）解析重建
                    Vector3 pA = Vector3.zero, pB = Vector3.zero; bool hp = false;
                    for (double s = -60; s <= 8140; s += 80)
                    {
                        if (Math.Abs(s - alignment.CulvertS) < 35.0) { hp = false; continue; }
                        var sm = alignment.SampleAt(s); float lat = (s >= -75 && s <= 155) ? -8.6f : (s >= 7915 && s <= 8105 ? -8.2f : -4.6f);
                        var pb = sm.Position + sm.Right * lat; pb.y = Ground(pb.x, pb.z) - 0.15f;
                        poleB.Add(new Bounds(pb + Vector3.up * 3.1f, new Vector3(0.5f, 6.2f, 0.5f)));
                        var wa = pb + sm.Right * -0.56f + Vector3.up * 5.98f; var wb = pb + sm.Right * 0.56f + Vector3.up * 5.98f;
                        if (hp) foreach (var (u, v) in new[] { (pA, wa), (pB, wb) }) { var q0 = u; for (int k = 1; k <= 3; k++) { float tt = k / 3f; var q1 = Vector3.Lerp(u, v, tt) + Vector3.down * (4f * tt * (1f - tt) * 0.34f); wires.Add((q0, q1)); q0 = q1; } }
                        pA = wa; pB = wb; hp = true;
                    }
                }
                float SegDist(Vector3 p, Vector3 a, Vector3 b) { var ab = b - a; float tt = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); return Vector3.Distance(p, a + ab * tt); }
                var vcache = new Vector3[3][]; var tcache = new int[3][]; for (int a2 = 0; a2 < 3; a2++) { vcache[a2] = r6Mesh[a2][0].vertices; tcache[a2] = r6Mesh[a2][0].triangles; }
                var clr = new StringBuilder("age,x,z,scale_eff,lat_dist_to_gauge_min_m,gauge_intrusion_static_cm,gauge_intrusion_wind_cm,min_wire_dist_m,pole_hit,building_hit,building_name,root_lat_m\n");
                float WThr = float.TryParse(System.Environment.GetEnvironmentVariable("R7_WTHR"), out var wt) ? wt : 0.5f;
                int nTrees = 0; var intrS = new int[3]; var ageN = new int[3]; var maxIntrS = new float[3]; var maxIntrW = new float[3]; float minWire = 1e9f; int wireClose = 0, wireMargin = 0, poleHits = 0, bldHits = 0; float worstLat = 1e9f;
                var allT = new List<(Vector3 p, float s, int age, Matrix4x4 m, float eff)>(); var probs = new List<int>();
                (float dmin, float intr, float intrW, float wdMin, bool pole, float poleD, bool bld, string bname) Eval(Matrix4x4 mm, int age, Vector3 p, int stride)
                {
                    var cw = wires.Where(wv => (wv.a - p).sqrMagnitude < 1600f || (wv.b - p).sqrMagnitude < 1600f).ToList();
                    var pb2 = poleB.Where(b => (b.center - p).sqrMagnitude < 2500f).ToList();
                    var vs = vcache[age]; float dmin = 1e9f, intr = 0f, intrW = 0f, wdMin = 1e9f, poleSq = 1e18f; bool bld = false; string bname = "";
                    for (int i = 0; i < vs.Length; i += stride)
                    {
                        var w = mm.MultiplyPoint3x4(vs[i]);
                        int sj = Nearest(w, out float nd); if (sj < 0 || nd > 36f) continue;
                        var q = stn[sj]; float lat = Mathf.Abs(Vector3.Dot(w - q.p, q.r)), vert = w.y - q.p.y;
                        if (vert > 0f && vert < hTop) { float gap = lat - halfW; if (gap < dmin) dmin = gap; if (gap < 0f) intr = Mathf.Max(intr, -gap); if (gap < windMax) intrW = Mathf.Max(intrW, windMax - gap); }
                        if (wires.Count > 0 && lat > 2f && lat < 12f && vert > 3f && vert < 9f) foreach (var wv in cw) { float dw = SegDist(w, wv.a, wv.b); if (dw < wdMin) wdMin = dw; }
                        foreach (var pb in pb2) { float sq = pb.SqrDistance(w); if (sq < poleSq) poleSq = sq; }
                        foreach (var bb in bldB) if (bb.b.Contains(w)) { bld = true; bname = bb.n; }
                    }
                    return (dmin, intr, intrW, wdMin, poleSq <= 0f, poleSq > 1e17f ? 1e9f : Mathf.Sqrt(poleSq), bld, bname);
                }
                (float gS, float gW, float wTri, int nTri) TriEval(Matrix4x4 mm, int age, Vector3 p)
                {   // 逐三角面：高度带裁剪后的最小横距 → 限界侵入（静态/风动）；三角面到每段电线的最短距离
                    var vs = vcache[age]; var ts = tcache[age]; var wv = new Vector3[vs.Length]; for (int i = 0; i < vs.Length; i++) wv[i] = mm.MultiplyPoint3x4(vs[i]);
                    var cw = wires.Where(wvx => (wvx.a - p).sqrMagnitude < 2500f || (wvx.b - p).sqrMagnitude < 2500f).ToList();
                    float gS = 0f, gW = 0f, wmin = 1e9f; int nTri = ts.Length / 3; Span<Vector2> poly = stackalloc Vector2[8]; Span<Vector2> tmp = stackalloc Vector2[8];
                    for (int t = 0; t < ts.Length; t += 3)
                    {
                        var a = wv[ts[t]]; var b = wv[ts[t + 1]]; var c = wv[ts[t + 2]]; var ctr = (a + b + c) / 3f;
                        int sj = Nearest(ctr, out float nd); if (sj < 0 || nd > 36f * 36f) continue;
                        var q = stn[sj]; float rad = Mathf.Max((a - ctr).magnitude, Mathf.Max((b - ctr).magnitude, (c - ctr).magnitude));
                        float latC = Mathf.Abs(Vector3.Dot(ctr - q.p, q.r));
                        if (latC - rad < halfW + windMax + 0.05f)
                        {
                            poly[0] = new Vector2(Vector3.Dot(a - q.p, q.r), a.y - q.p.y); poly[1] = new Vector2(Vector3.Dot(b - q.p, q.r), b.y - q.p.y); poly[2] = new Vector2(Vector3.Dot(c - q.p, q.r), c.y - q.p.y);
                            float ml = ClippedMinLat(poly, 3, hTop, tmp);
                            if (!float.IsInfinity(ml)) { float gap = ml - halfW; if (gap < 0f) gS = Mathf.Max(gS, -gap); if (gap < windMax) gW = Mathf.Max(gW, windMax - gap); }
                        }
                        if (latC - rad < 14f) foreach (var wvx in cw) { if (SegDist(ctr, wvx.a, wvx.b) - rad > 2f) continue; float dw = SegTriDist(wvx.a, wvx.b, a, b, c); if (dw < wmin) wmin = dw; }
                    }
                    return (gS, gW, wmin, nTri);
                }
                int dupKeys = 0, triGaugeFail = 0, triWireFail = 0, rtFail = 0; float rtMinTriWire = 1e9f;
                var rtc = new StringBuilder("instance_id,age,x,z,scale_eff,moved_by_override,orig_x,orig_z,lat_gap_to_gauge_min_m,gauge_static_vertex_cm,gauge_wind_vertex_cm,gauge_static_tri_cm,gauge_wind_tri_cm,min_wire_vertex_m,min_wire_tri_m,pole_hit,pole_dist_m,building_hit,building_name,pass\n");
                bool RT = Environment.GetEnvironmentVariable("R7_RT") == "1";   // 正式运行时路径：实例矩阵与龄级取自正式散布 + WufengTreeR6
                Inst[] ConvertAny(Matrix4x4[] arr, ModelSlot sl)
                {
                    if (!RT) return Convert(arr, sl);
                    var rr = WufengTreeR6.Convert(arr, sl.nodeInv); var o = new Inst[rr.Length];
                    for (int i = 0; i < rr.Length; i++) o[i] = new Inst { m = rr[i].m, p = rr[i].p, s = rr[i].s, slot = sl.index };
                    return o;
                }
                var seen = new HashSet<long>(); var gathered = new List<Inst>(); var gathered2 = new List<Inst>(); var seen2 = new HashSet<long>();
                for (int gpass = 0; gpass < (RT && Environment.GetEnvironmentVariable("R7_RELOAD") == "1" ? 2 : 1); gpass++)
                {
                    if (gpass == 1)
                    {   // 分块卸载后重新加载：传到线路另一端暖机，让线路开头的分块被卸掉，再回来重新生成
                        var far = alignment.SampleAt(8100); foreach (var __wf in Warm(far.Position + Vector3.up * 3f, far.Position + far.Forward * 30f, 90)) yield return null;
                    }
                    var hiS = gpass == 0 ? 8100 : 1500; 
                    for (double sw = 0; sw <= hiS; sw += 150)
                    {
                        var stw = alignment.SampleAt(sw);
                        foreach (var __w in Warm(stw.Position + Vector3.up * 3f, stw.Position + stw.Forward * 30f, 12)) yield return null;
                        var snap = new Dictionary<long, int>();
                        foreach (var (patch0, _, _) in AllPatches())
                        {
                            var items0 = PatchItems(patch0);
                            foreach (var sl0 in slots)
                            {
                                var arr0 = items0[sl0.index]; if (arr0.Length == 0) continue;
                                foreach (var it0 in ConvertAny(arr0, sl0))
                                {
                                    if (gpass == 0) { long kk = K(it0.p.x, it0.p.z); snap[kk] = snap.TryGetValue(kk, out int sc0) ? sc0 + 1 : 1; }
                                    if (!(gpass == 0 ? seen : seen2).Add(K(it0.p.x, it0.p.z))) continue;
                                    int n0 = Nearest(it0.p, out float d0); if (n0 < 0 || d0 > 28f * 28f) continue;
                                    (gpass == 0 ? gathered : gathered2).Add(it0);
                                }
                            }
                        }
                        dupKeys += snap.Values.Count(v => v > 1);
                    }
                }
                Debug.Log("R7_GATHER " + gathered.Count);
                if (modes.Contains("verify"))
                {   // 隔离验证读取层：开关关 → 0 变化；开关开 → 表项全部命中，非目标实例矩阵逐位不变，命中实例几何复核通过
                    var vpath = Environment.GetEnvironmentVariable("R7_VERIFY_CSV"); var vtext = File.ReadAllText(vpath);
                    int rows = vtext.Split('\n').Skip(1).Count(l => l.Trim().Split(',').Length >= 5);
                    WufengTreeOverrides.Enabled = false; WufengTreeOverrides.Load(vtext, true);
                    int offChanged = 0; foreach (var it in gathered) { var m0 = it.m; if (WufengTreeOverrides.Apply(ref m0) || !m0.Equals(it.m)) offChanged++; }
                    WufengTreeOverrides.Enabled = true; WufengTreeOverrides.Load(vtext, true);
                    int hit = 0, nonTargetChanged = 0, geomFail = 0, ageMiss = 0; float maxDisp = 0f, sumDisp = 0f; var vr = new StringBuilder("orig_x,orig_z,new_x,new_z,disp_m,age,min_wire_m,gauge_static_cm,gauge_wind_cm,pass\n");
                    foreach (var it in gathered)
                    {
                        var m1 = it.m; bool h = WufengTreeOverrides.Apply(ref m1);
                        if (!h) { if (!m1.Equals(it.m)) nonTargetChanged++; continue; }
                        hit++; var np = new Vector3(m1.m03, m1.m13, m1.m23); float disp = new Vector2(np.x - it.p.x, np.z - it.p.z).magnitude; maxDisp = Mathf.Max(maxDisp, disp); sumDisp += disp;
                        if (!WufengTreeOverrides.TryAge(it.p.x, it.p.z, out int vage)) { ageMiss++; continue; }
                        float eff = r6K[vage] * Mathf.Clamp(it.s, 0.80f, 1.20f); var mm = m1 * Matrix4x4.Scale(Vector3.one * (eff / Mathf.Max(1e-4f, it.s)));
                        var e = Eval(mm, vage, np, 1); bool ok = e.intr <= 0f && e.intrW <= 0f && (e.wdMin < 0f || e.wdMin >= 0.75f) && !e.pole && e.poleD >= 0.5f && !e.bld; if (!ok) geomFail++;
                        vr.AppendLine($"{it.p.x:F3},{it.p.z:F3},{np.x:F3},{np.z:F3},{disp:F2},{vage},{(e.wdMin > 1e8f ? -1f : e.wdMin):F3},{e.intr * 100f:F1},{e.intrW * 100f:F1},{ok}");
                    }
                    File.WriteAllText(Path.Combine(output, "verify.csv"), vr.ToString());
                    Debug.Log($"R7_VERIFY gathered={gathered.Count} tableRows={rows} loaded={WufengTreeOverrides.Count} offChanged={offChanged} hit={hit} nonTargetChanged={nonTargetChanged} unmatchedRows={rows - hit} ageMiss={ageMiss} geomFail={geomFail} meanDisp={(hit > 0 ? sumDisp / hit : 0f):F2} maxDisp={maxDisp:F2}");
                    WufengTreeOverrides.Enabled = false;
                }
                {
                    {
                        foreach (var it in gathered)
                        {
                            int ni = Nearest(it.p, out float nd2);
                            int age; float eff; Matrix4x4 mm;
                            if (RT) mm = scatter.TreeR6.FinalMatrix(new WufengTreeR6.Inst { m = it.m, p = it.p, s = it.s }, out age, out eff);
                            else { age = AgeOf(it.p, 3); eff = r6K[age] * Mathf.Clamp(it.s, 0.80f, 1.20f); mm = it.m * Matrix4x4.Scale(Vector3.one * (eff / Mathf.Max(1e-4f, it.s))); }
                            var e = Eval(mm, age, it.p, 1); float dmin = e.dmin, intr = e.intr, intrW = e.intrW, wdMin = e.wdMin; bool pole = e.pole, bld = e.bld; string bname = e.bname;
                            bool rtBad = false;
                            if (RT)
                            {
                                var te = TriEval(mm, age, it.p); bool moved = WufengTreeOverrides.IsMovedTo(it.p.x, it.p.z, out var og);
                                bool okRt = intr <= 0f && intrW <= 0f && te.gS <= 0f && te.gW <= 0f && (wdMin > 1e8f || wdMin >= 0.75f) && (te.wTri > 1e8f || te.wTri >= 0.75f) && !pole && e.poleD >= 0.5f && !bld;
                                rtBad = !okRt; if (te.gS > 0f || te.gW > 0f) triGaugeFail++; if (te.wTri < 0.75f) triWireFail++; if (!okRt) rtFail++; if (te.wTri < rtMinTriWire) rtMinTriWire = te.wTri;
                                rtc.AppendLine($"T{VariantOf[age]}_{it.p.x:F1}_{it.p.z:F1},{VariantOf[age]},{it.p.x:F3},{it.p.z:F3},{eff:F3},{moved},{(moved ? og.x : it.p.x):F3},{(moved ? og.y : it.p.z):F3},{dmin:F3},{intr * 100f:F1},{intrW * 100f:F1},{te.gS * 100f:F1},{te.gW * 100f:F1},{(wdMin > 1e8f ? -1f : wdMin):F3},{(te.wTri > 1e8f ? -1f : te.wTri):F3},{pole},{(e.poleD > 1e8f ? -1f : e.poleD):F2},{bld},{bname},{okRt}");
                            }
                            nTrees++; ageN[age]++; if (dmin < worstLat) worstLat = dmin; if (intr > 0f) { intrS[age]++; maxIntrS[age] = Mathf.Max(maxIntrS[age], intr); }
                            if (intrW > 0f) { ClearW[age]++; maxIntrW[age] = Mathf.Max(maxIntrW[age], intrW); }
                            if (wdMin < minWire) minWire = wdMin; if (wdMin < 0.5f) wireClose++; if (wdMin >= 0f && wdMin < 0.75f) wireMargin++; if (pole) poleHits++; if (bld) bldHits++;
                            clr.AppendLine($"{VariantOf[age]},{it.p.x:F1},{it.p.z:F1},{eff:F3},{dmin:F3},{intr * 100f:F1},{intrW * 100f:F1},{(wdMin > 1e8f ? -1f : wdMin):F3},{pole},{bld},{bname},{Mathf.Abs(Vector3.Dot(it.p - stn[ni].p, stn[ni].r)):F2}");
                            allT.Add((it.p, it.s, age, mm, eff));
                            if (intr > 0f || intrW > 0f || (wdMin < WThr && wdMin >= 0f) || pole || bld || rtBad) probs.Add(allT.Count - 1);
                        }
                    }
                }
                if (RT)
                {
                    File.WriteAllText(Path.Combine(output, "runtime_clearance.csv"), rtc.ToString());
                    string H(Matrix4x4 m) { var sb = new StringBuilder(); for (int r = 0; r < 3; r++) for (int cc = 0; cc < 4; cc++) sb.Append(Mathf.RoundToInt(m[r, cc] * 10000f)).Append('/'); return sb.ToString(); }
                    var dump = new StringBuilder("key_x,key_z,age,scale_eff,moved,cell_cross,outside_cell_m,matrix_hash\n"); int cross = 0; float maxOut = 0f; int moved2 = 0; var byKey = new Dictionary<long, string>();
                    foreach (var it in gathered.OrderBy(t => t.p.x).ThenBy(t => t.p.z))
                    {
                        var fm = scatter.TreeR6.FinalMatrix(new WufengTreeR6.Inst { m = it.m, p = it.p, s = it.s }, out int ag, out float ef); string hs = H(fm); byKey[K(it.p.x, it.p.z)] = hs;
                        bool mv = WufengTreeOverrides.IsMovedTo(it.p.x, it.p.z, out var og2); bool cr = false; float outM = 0f;
                        if (mv) { moved2++; int cx0 = Mathf.FloorToInt(og2.x / 48f), cz0 = Mathf.FloorToInt(og2.y / 48f); cr = Mathf.FloorToInt(it.p.x / 48f) != cx0 || Mathf.FloorToInt(it.p.z / 48f) != cz0;
                            float ox0 = Mathf.Max(cx0 * 48f - it.p.x, 0f, it.p.x - (cx0 + 1) * 48f), oz0 = Mathf.Max(cz0 * 48f - it.p.z, 0f, it.p.z - (cz0 + 1) * 48f); outM = Mathf.Max(ox0, oz0); if (cr) cross++; maxOut = Mathf.Max(maxOut, outM); }
                        dump.AppendLine($"{it.p.x:F3},{it.p.z:F3},{ag},{ef:F4},{mv},{cr},{outM:F2},{hs}");
                    }
                    File.WriteAllText(Path.Combine(output, "runtime_instances.csv"), dump.ToString());
                    int rel = 0, relBad = 0, relMissing = 0; foreach (var it in gathered2) { rel++; var fm = scatter.TreeR6.FinalMatrix(new WufengTreeR6.Inst { m = it.m, p = it.p, s = it.s }, out _, out _); if (!byKey.TryGetValue(K(it.p.x, it.p.z), out var h0)) relMissing++; else if (h0 != H(fm)) relBad++; }
                    Debug.Log($"R7_RT instances={gathered.Count} dupKeys={dupKeys} movedFound={moved2}/{WufengTreeOverrides.Count} crossCell={cross} maxOutsideCell={maxOut:F2} triGaugeFail={triGaugeFail} triWireFail={triWireFail} minTriWire={rtMinTriWire:F3} rtFail={rtFail} reloadChecked={rel} reloadMismatch={relBad} reloadMissing={relMissing} ovrEnabled={WufengTreeOverrides.Enabled} r6Active={scatter.TreeR6 != null && scatter.TreeR6.Active}");
                }
                if (modes.Contains("place"))
                {
                    var iss = new StringBuilder("instance_id,age,x,z,scale_eff,lat_dist_to_gauge_min_m,gauge_intrusion_static_cm,gauge_intrusion_wind_cm,min_wire_dist_m,pole_hit,building_hit,issue\n");
                    var chg = new StringBuilder("instance_id,age,orig_x,orig_z,issue,new_x,new_z,disp_m,dir_deg,before_gauge_static_cm,before_gauge_wind_cm,before_min_wire_m,after_lat_to_gauge_m,after_gauge_static_cm,after_gauge_wind_cm,after_min_wire_m,after_pole_dist_m,status\n");
                    var ovr = new StringBuilder("orig_x,orig_z,new_x,new_z,age\n");
                    bool Pass((float dmin, float intr, float intrW, float wdMin, bool pole, float poleD, bool bld, string bname) r) => r.intr <= 0f && r.intrW <= 0f && (r.wdMin < 0f || r.wdMin >= 0.75f) && !r.pole && r.poleD >= 0.5f && !r.bld;
                    bool Placeable(float nx, float nz, float s, int self)
                    {
                        var tr = WufengSite.TileAt(nx, nz); if (tr == null) return false;
                        var td = tr.terrainData; var org = tr.transform.position; float u = (nx - org.x) / td.size.x, v = (nz - org.z) / td.size.z;
                        if (td.GetSteepness(u, v) > 40f) return false;
                        int res = td.alphamapResolution; if (td.GetAlphamaps(Mathf.Clamp((int)(u * res), 0, res - 1), Mathf.Clamp((int)(v * res), 0, res - 1), 1, 1)[0, 0, 3] > 0.3f) return false;
                        if (!WufengSite.Clear(nx, nz, 3.0f * s + 1.5f) || WufengSite.Wet(nx, nz, 0.5f)) return false;
                        for (int j = 0; j < allT.Count; j++) { if (j == self) continue; float dx = allT[j].p.x - nx, dz = allT[j].p.z - nz, rr = 3.0f * 0.55f * (allT[j].s + s); if (dx * dx + dz * dz < rr * rr) return false; }
                        return true;
                    }
                    var origP = probs.ToDictionary(i2 => i2, i2 => allT[i2].p);
                    foreach (int pi in probs.OrderBy(i => allT[i].p.x))
                    {
                        var t = allT[pi]; var e0 = Eval(t.m, t.age, t.p, 1); int ni0 = Nearest(t.p, out _); var q0 = stn[ni0];
                        var baseP = t.p; var baseM = t.m;      // 搜索起点：被覆盖表移动过的树从原位置重新找（保证相对原位置位移最小）
                        if (RT && WufengTreeOverrides.IsMovedTo(t.p.x, t.p.z, out var og3)) { float dyb = t.m.m13 - Ground(t.p.x, t.p.z); baseM.m03 = og3.x; baseM.m23 = og3.y; baseM.m13 = Ground(og3.x, og3.y) + dyb; baseP = new Vector3(og3.x, baseM.m13, og3.y); }
                        string issue = ((e0.intr > 0f || e0.intrW > 0f) ? "gauge" : "") + ((e0.wdMin >= 0f && e0.wdMin < WThr) ? ((e0.intr > 0f || e0.intrW > 0f) ? "+wire" : "wire") : "") + (e0.pole ? "+pole" : "") + (e0.bld ? "+building" : "");
                        if (RT) { var t0 = TriEval(t.m, t.age, t.p); if (t0.wTri < 0.75f) issue += "+wire_tri"; if (t0.gS > 0f || t0.gW > 0f) issue += "+gauge_tri"; if (baseP != t.p) issue += "(moved_before)"; }
                        string id = $"T{VariantOf[t.age]}_{baseP.x:F1}_{baseP.z:F1}";
                        iss.AppendLine($"{id},{VariantOf[t.age]},{t.p.x:F3},{t.p.z:F3},{t.eff:F3},{e0.dmin:F3},{e0.intr * 100f:F1},{e0.intrW * 100f:F1},{(e0.wdMin > 1e8f ? -1f : e0.wdMin):F3},{e0.pole},{e0.bld},{issue}");
                        var away = new Vector3(q0.r.x, 0f, q0.r.z).normalized * Mathf.Sign(Vector3.Dot(t.p - q0.p, q0.r)); float y0 = Ground(baseP.x, baseP.z), dy = baseM.m13 - y0;
                        bool found = false; float bestD = 0f, bestA = 0f; Vector3 bestP = baseP; Matrix4x4 bestM = t.m; (float dmin, float intr, float intrW, float wdMin, bool pole, float poleD, bool bld, string bname) bestE = e0;
                        var angs = new List<float> { 0f }; for (int a = 1; a <= 12; a++) { angs.Add(a * 15f); angs.Add(-a * 15f); }
                        for (float d = 0.5f; d <= 14f && !found; d += 0.5f)
                            foreach (float ang in angs)
                            {
                                var dir = Quaternion.Euler(0f, ang, 0f) * away; float nx = baseP.x + dir.x * d, nz = baseP.z + dir.z * d;
                                if (!Placeable(nx, nz, t.s, pi)) continue;
                                var m2 = baseM; m2.m03 = nx; m2.m23 = nz; m2.m13 = Ground(nx, nz) + dy; var p2 = new Vector3(nx, m2.m13, nz);
                                if (!Pass(Eval(m2, t.age, p2, 9))) continue;
                                var e2 = Eval(m2, t.age, p2, 1); if (!Pass(e2)) continue;
                                if (RT) { var te2 = TriEval(m2, t.age, p2); if (te2.gS > 0f || te2.gW > 0f || te2.wTri < 0.75f) continue; }
                                found = true; bestD = d; bestA = ang; bestP = p2; bestM = m2; bestE = e2; break;
                            }
                        if (found)
                        {
                            allT[pi] = (bestP, t.s, t.age, bestM, t.eff);
                            ovr.AppendLine($"{baseP.x:F3},{baseP.z:F3},{bestP.x:F3},{bestP.z:F3},{t.age}");
                            chg.AppendLine($"{id},{VariantOf[t.age]},{baseP.x:F3},{baseP.z:F3},{issue},{bestP.x:F3},{bestP.z:F3},{bestD:F1},{bestA:F0},{e0.intr * 100f:F1},{e0.intrW * 100f:F1},{(e0.wdMin > 1e8f ? -1f : e0.wdMin):F3},{bestE.dmin:F3},{bestE.intr * 100f:F1},{bestE.intrW * 100f:F1},{(bestE.wdMin > 1e8f ? -1f : bestE.wdMin):F3},{(bestE.poleD > 1e8f ? -1f : bestE.poleD):F2},MOVED");
                        }
                        else chg.AppendLine($"{id},{VariantOf[t.age]},{baseP.x:F3},{baseP.z:F3},{issue},,,,,{e0.intr * 100f:F1},{e0.intrW * 100f:F1},{(e0.wdMin > 1e8f ? -1f : e0.wdMin):F3},,,,,,BLOCKED(no valid spot within 14 m)");
                        yield return null;
                    }
                    {   // 机位：对选定的问题树，在线路上 28 m 外顺线看向树冠（评审同机位前后对比用）
                        var pick = new (float x, float z)[] { (375.4f, -1763.1f), (1195.5f, -2386.6f), (2260.8f, -2157.7f), (724.4f, -2090.1f), (835.3f, -2193.6f), (4395.4f, -2787.0f) };
                        var cl = new List<string>(); int ci = 0;
                        foreach (var pk in pick)
                            foreach (int pi2 in probs)
                            {
                                var t2 = allT[pi2]; if (Mathf.Abs(origP[pi2].x - pk.x) > 0.2f || Mathf.Abs(origP[pi2].z - pk.z) > 0.2f) continue;
                                int n2 = Nearest(t2.p, out _); var q2 = stn[n2]; var fw = new Vector3(-q2.r.z, 0f, q2.r.x).normalized;
                                var from = q2.p - fw * 28f + Vector3.up * 2.6f; var to = t2.p + Vector3.up * 6f;
                                cl.Add($"20_tree{++ci}_{t2.p.x:F0}_{t2.p.z:F0};{F(from)};{F(to)};55;9.5;0.05;问题树 {VariantOf[t2.age]}，线路上顺线看");
                                from = q2.p + fw * 28f + Vector3.up * 2.6f; cl.Add($"20_tree{++ci}b_{t2.p.x:F0}_{t2.p.z:F0};{F(from)};{F(to)};55;9.5;0.05;问题树 {VariantOf[t2.age]}，反向看");
                            }
                        File.WriteAllLines(Path.Combine(output, "placement_cams.txt"), cl);
                    }
                    File.WriteAllText(Path.Combine(output, "placement_issues.csv"), iss.ToString());
                    File.WriteAllText(Path.Combine(output, "placement_changes.csv"), chg.ToString());
                    File.WriteAllText(Path.Combine(output, "placement_overrides.csv"), ovr.ToString());
                    Debug.Log($"R7_PLACE problems={probs.Count}");
                }
                File.WriteAllText(Path.Combine(output, "clearance.csv"), clr.ToString());
                report.AppendLine($"## 铁路净空（B 方案，全线 0–8.1 km；限界半宽 {halfW} m、高 {hTop} m；风动最大位移 {windMax} m）");
                report.AppendLine($"检查树数（距线 ≤28 m）：{nTrees}；young/mature/old = {ageN[0]}/{ageN[1]}/{ageN[2]}");
                report.AppendLine($"静态侵入限界的树数 young/mature/old：{intrS[0]}/{intrS[1]}/{intrS[2]}，最大侵入 cm：{maxIntrS[0] * 100:F0}/{maxIntrS[1] * 100:F0}/{maxIntrS[2] * 100:F0}");
                report.AppendLine($"风动最大位移下侵入树数：{ClearW[0]}/{ClearW[1]}/{ClearW[2]}，最大 cm：{maxIntrW[0] * 100:F0}/{maxIntrW[1] * 100:F0}/{maxIntrW[2] * 100:F0}；最近树冠到限界水平间距最小值 {worstLat:F2} m");
                report.AppendLine("建筑/道路候选名：" + string.Join(" | ", bldB.Select(x => x.n).Distinct().Take(30)));
                report.AppendLine($"电线：{wires.Count} 段，最近树冠顶点到电线 {(minWire > 1e8f ? -1f : minWire):F2} m，<0.5 m 的树 {wireClose}；电杆包围盒内的树 {poleHits}；建筑/道路类包围盒内的树 {bldHits}（候选 {bldB.Count} 个，关键词匹配）");
                Debug.Log($"R6_CLEAR trees={nTrees} intrStatic={intrS[0]}/{intrS[1]}/{intrS[2]} intrWind={ClearW[0]}/{ClearW[1]}/{ClearW[2]} worstLat={worstLat:F2} minWire={minWire:F2} wireClose={wireClose} wireMargin075={wireMargin} poleHits={poleHits} bldCand={bldB.Count} bldHits={bldHits} wires={wires.Count}");
            }

            // ———— 车窗运动连续性：相机沿线 20 m/s、0.5 s 一帧，逐帧记录树的 LOD 切换株数与整帧亮度变化 ————
            if (modes.Contains("seq"))
            {
                var seqDir = Path.Combine(output, "seq"); Directory.CreateDirectory(seqDir);
                var seqCsv = new StringBuilder("mode,frame,s,trees,L0,L1,L2,lodSwitches,meanLuma,dLuma\n");
                var sShot = shots.FirstOrDefault(x => x.name == "05_window");
                double s0 = 0; { double best = 0; for (double s = 300; s < 7800; s += 5) { var p = alignment.SampleAt(s).Position; var pf = sShot?.from ?? p; if (new Vector2(p.x - pf.x, p.z - pf.z).magnitude < 2.2f) { best = s; break; } } s0 = best > 0 ? best : 300; }
                foreach (int m in RunModes())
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

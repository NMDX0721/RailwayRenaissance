using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 正式运行时乔木（tree_frozen_v1）：用冻结的 R6.1 香樟（young / mature / old 三龄级，各 3 级细节）
    /// 替换散布里旧的乔木绘制；位置、数量、旋转、缩放、随机序列仍是散布原样（等比缩放只在 Clamp(0.8,1.2) 内乘冻结系数）。
    /// 与评审 harness 的 mode 3（R6 B 方案）逻辑一致：逐株按屏幕占比选细节级，LOD0/1 投影，LOD2 不投影。
    /// 回滚：Enabled=false（环境变量 TREE_R6=0）即退回旧乔木绘制。
    /// </summary>
    public sealed class WufengTreeR6
    {
        public static bool Enabled = Environment.GetEnvironmentVariable("TREE_R6") != "0";
        public static bool MeshyEnabled = Environment.GetEnvironmentVariable("TREE_R6_MESHY") != "0";

        public const string KitPath = "Vegetation/WF_TreeR6_Kit";
        public static readonly string[] AgeName = { "young", "mature", "old" };
        static readonly float[] Share = { 0.30f, 0.60f, 0.10f };           // B 方案
        static readonly float[] AgeMid = { 5.0f, 8.5f, 11.5f };            // young / mature / old 目标中位高度
        static readonly float[] LodThr = { 0.22f, 0.07f, 0.015f };         // 屏幕占比阈值（冻结）
        const float Reach = 750f, CullPad = 14f;

        readonly Mesh[][] mesh = { new Mesh[3], new Mesh[3], new Mesh[3] };
        readonly float[] size = new float[3];
        readonly float[] k = new float[3];
        readonly List<Matrix4x4>[] pool = new List<Matrix4x4>[9];
        readonly Bounds[] poolBounds = new Bounds[9];
        readonly bool[] poolUsed = new bool[9];
        readonly Matrix4x4[] chunk = new Matrix4x4[1023];
        readonly Plane[] planes = new Plane[6];
        Material material;
        Mesh[] meshyMesh; Material meshyMaterial;
        public bool Active { get; private set; }

        public struct Inst { public Matrix4x4 m; public Vector3 p; public float s; }
        static readonly ConditionalWeakTable<Matrix4x4[], Inst[]> converted = new();

        // 统计（最近一次绘制）
        public readonly int[,] AgeLod = new int[3, 4];        // [龄级, L0 L1 L2 剔除]
        public long Triangles, ShadowTriangles; public int Instances, Calls, ShadowCalls;
        readonly Dictionary<Mesh, int> tris = new();

        public bool Load()
        {
            Active = false;
            if (!Enabled) return false;
            var kit = Resources.Load<GameObject>(KitPath);
            var shader = Shader.Find("RailwayRenaissance/AnimeTreeR6");
            if (kit == null || shader == null) return false;
            var byName = new Dictionary<string, Mesh>();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) byName[f.name] = f.sharedMesh;
            for (int a = 0; a < 3; a++)
            {
                for (int l = 0; l < 3; l++) if (!byName.TryGetValue($"VEG_camphorR6_{AgeName[a]}_L{l}", out mesh[a][l])) return false;
                var b = mesh[a][0].bounds; size[a] = Mathf.Max(b.size.x, b.size.y, b.size.z); k[a] = AgeMid[a] / Mathf.Max(0.5f, b.size.y);
            }
            material = new Material(shader) { enableInstancing = true, name = "TreeR6" };
            for (int i = 0; i < pool.Length; i++) pool[i] = new List<Matrix4x4>();
            if (byName.TryGetValue("MESHY_L0", out var m0) && byName.TryGetValue("MESHY_L1", out var m1) && byName.TryGetValue("MESHY_L2", out var m2))
            {
                meshyMesh = new[] { m0, m1, m2 };
                foreach (var r in kit.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "MESHY_L0") meshyMaterial = r.sharedMaterial;
            }
            return Active = true;
        }

        /// <summary>冻结等比缩放系数（young/mature/old）。</summary>
        public float ScaleK(int age) => k[age];

        /// <summary>龄级：覆盖表给出的（被移动的树）优先，否则按位置哈希 30/60/10。</summary>
        public static int AgeOf(Vector3 p)
        {
            if (WufengTreeOverrides.TryAge(p.x, p.z, out int fixedAge)) return fixedAge;
            uint h = (uint)(Mathf.RoundToInt(p.x * 10f) * 73856093) ^ (uint)(Mathf.RoundToInt(p.z * 10f) * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
            float u = (h % 10007u) / 10007f; return u < Share[0] ? 0 : u < Share[0] + Share[1] ? 1 : 2;
        }

        /// <summary>某块散布里乔木槽的实例（去掉旧模型节点矩阵后）。</summary>
        public static Inst[] Convert(Matrix4x4[] arr, Matrix4x4 nodeInv)
        {
            if (converted.TryGetValue(arr, out var c) && c.Length == arr.Length) return c;
            c = new Inst[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                var m = arr[i] * nodeInv;
                c[i] = new Inst { m = m, p = new Vector3(m.m03, m.m13, m.m23), s = m.GetColumn(0).magnitude };
            }
            converted.Remove(arr); converted.Add(arr, c);
            return c;
        }

        /// <summary>最终绘制矩阵（含冻结缩放系数）与龄级。</summary>
        public Matrix4x4 FinalMatrix(in Inst it, out int age, out float eff)
        {
            age = AgeOf(it.p); eff = k[age] * Mathf.Clamp(it.s, 0.80f, 1.20f);
            return it.m * Matrix4x4.Scale(Vector3.one * (eff / Mathf.Max(1e-4f, it.s)));
        }

        public void Begin(Camera cam)
        {
            foreach (var l in pool) l.Clear();
            Array.Clear(poolUsed, 0, poolUsed.Length);
            Array.Clear(AgeLod, 0, AgeLod.Length);
            Triangles = ShadowTriangles = 0; Instances = Calls = ShadowCalls = 0;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
        }

        public void Add(Camera cam, Bounds patch, Matrix4x4[] arr, Matrix4x4 nodeInv)
        {
            if (arr.Length == 0) return;
            patch.Expand(CullPad);
            if (!GeometryUtility.TestPlanesAABB(planes, patch)) return;
            var eye = cam.transform.position; float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var it in Convert(arr, nodeInv))
            {
                var ctr = it.p + Vector3.up * 4f * it.s;
                float d = Vector3.Distance(eye, ctr); if (d > Reach) continue;
                bool seen = true;
                for (int q = 0; q < 6; q++) if (planes[q].GetDistanceToPoint(ctr) < -CullPad * it.s) { seen = false; break; }
                if (!seen) continue;
                var mm = FinalMatrix(it, out int age, out float eff);
                float rel = size[age] * eff / Mathf.Max(0.001f, 2f * d * tanHalf);
                int lod = rel >= LodThr[0] ? 0 : rel >= LodThr[1] ? 1 : rel >= LodThr[2] ? 2 : 3;
                AgeLod[age, lod]++;
                if (lod >= 3) continue;
                int slot = age * 3 + lod;
                pool[slot].Add(mm);
                var one = new Bounds(it.p + Vector3.up * 5f * eff, Vector3.one * 18f * eff);
                if (!poolUsed[slot]) { poolUsed[slot] = true; poolBounds[slot] = one; } else poolBounds[slot].Encapsulate(one);
            }
        }

        public void End(Camera cam)
        {
            for (int slot = 0; slot < 9; slot++)
            {
                var list = pool[slot]; if (list.Count == 0) continue;
                int age = slot / 3, lod = slot % 3; var m = mesh[age][lod]; int tri = Tris(m);
                var rp = new RenderParams(material) { camera = cam, receiveShadows = true, shadowCastingMode = lod < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, worldBounds = poolBounds[slot] };
                for (int off = 0; off < list.Count; off += 1023)
                {
                    int n = Mathf.Min(1023, list.Count - off);
                    list.CopyTo(off, chunk, 0, n);
                    Graphics.RenderMeshInstanced(rp, m, 0, chunk, n);
                    Calls++; if (lod < 2) ShadowCalls++;
                }
                Instances += list.Count; Triangles += (long)tri * list.Count; if (lod < 2) ShadowTriangles += (long)tri * list.Count;
            }
        }

        int Tris(Mesh m)
        {
            if (tris.TryGetValue(m, out int n)) return n;
            long t = 0; for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
            return tris[m] = (int)t;
        }

        /// <summary>场景里固定的 Meshy 阔叶树（LODGroup）换成冻结的 Meshy R3 LOD 网格 + R5 材质；Lush 三套保持原样。</summary>
        public int ApplyMeshyFixed()
        {
            if (!Active || !MeshyEnabled || meshyMesh == null || meshyMaterial == null) return 0;
            var go = GameObject.Find("Meshy_Broadleaf_Forest"); if (go == null) return 0;
            int n = 0;
            foreach (Transform t in go.transform)
            {
                if (t.GetComponent<LODGroup>() == null) continue;
                var mfs = t.GetComponentsInChildren<MeshFilter>(true); var mrs = t.GetComponentsInChildren<MeshRenderer>(true);
                if (mfs.Length < 3) continue;
                for (int i = 0; i < 3; i++) { mfs[i].sharedMesh = meshyMesh[i]; mrs[i].sharedMaterial = meshyMaterial; }
                n++;
            }
            return n;
        }
    }
}

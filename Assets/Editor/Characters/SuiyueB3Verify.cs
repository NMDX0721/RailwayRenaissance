using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EarLab E0.4-B3 - Unity verification of the E0.4-B2-A left-eye closure candidate.
    /// Variants: A = official (Suiyue_Base.prefab mesh), B = E0.2-B, C = E0.4-B2-A. B and C are built IN MEMORY from the official Mesh
    /// (same vertices / UV / skin / bind poses) by replacing only the BlendShape deltas with Blender data exported to Library/HairV2/E04D.
    /// No project asset is written or overwritten. Output: Library/B3.
    /// </summary>
    public static class SuiyueB3Verify
    {
        public const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        public const string Exp = "Library/HairV2/E04D";
        public const string Out = "Library/B3";
        [Serializable] class ExpInfo { public string[] names; public int nverts; }

        public class Variants
        {
            public Mesh A, B, C; public Matrix4x4 P; public float S;
            public int[] uToB; public int[] b2u;                 // unity vertex -> blender vertex (-1 if none)
            public byte[] isl, s1, sheet;      // per blender vertex labels
            public StringBuilder Log = new StringBuilder();
        }

        public const float ImportThreshold = 1e-5f;   // empirically: Unity's FBX importer drops BlendShape deltas below 1e-5 local units (= 1 mm on this 0.01-scale mesh)
        static Vector3 Thr(Vector3 v) => v.magnitude < ImportThreshold ? Vector3.zero : v;
        static float[] ReadF(string f) { var b = File.ReadAllBytes(f); var r = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, r, 0, b.Length); return r; }

        public static Mesh OfficialMesh()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return pf.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body").sharedMesh;
        }

        public static Variants Build()
        {
            var V = new Variants(); var L = V.Log;
            var off = OfficialMesh(); var info = JsonUtility.FromJson<ExpInfo>(File.ReadAllText(Exp + "/export.json"));
            int Nb = info.nverts, K = info.names.Length - 1;
            var basis = ReadF(Exp + "/basis.bin"); var dA = ReadF(Exp + "/delta_A.bin"); var dB = ReadF(Exp + "/delta_B.bin"); var dC = ReadF(Exp + "/delta_C.bin");
            V.isl = File.ReadAllBytes(Exp + "/isl.bin"); V.s1 = File.ReadAllBytes(Exp + "/s1.bin"); V.sheet = File.ReadAllBytes(Exp + "/sheet.bin");
            var uv = off.vertices; int Nu = uv.Length;
            L.AppendLine($"official mesh '{off.name}': unity verts {Nu}, blender verts {Nb}, submeshes {off.subMeshCount}, blendshapes {off.blendShapeCount}, bones/bindposes {off.bindposes.Length}, readable={off.isReadable}");
            var bs = off.bounds; L.AppendLine($"unity local bounds min {bs.min:F4} max {bs.max:F4}");
            // ---- find the axis map: Unity = S * P * Blender (signed permutation)
            var perms = new int[][] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
            Matrix4x4 bestP = Matrix4x4.identity; float bestS = 1f; double bestErr = 1e30;
            float bminx = 1e9f, bminy = 1e9f, bminz = 1e9f, bmaxx = -1e9f, bmaxy = -1e9f, bmaxz = -1e9f;
            for (int i = 0; i < Nb; i++) { float x = basis[3 * i], y = basis[3 * i + 1], z = basis[3 * i + 2]; bminx = Mathf.Min(bminx, x); bmaxx = Mathf.Max(bmaxx, x); bminy = Mathf.Min(bminy, y); bmaxy = Mathf.Max(bmaxy, y); bminz = Mathf.Min(bminz, z); bmaxz = Mathf.Max(bmaxz, z); }
            float[] bmin = { bminx, bminy, bminz }, bmax = { bmaxx, bmaxy, bmaxz };
            foreach (var pr in perms) for (int sg = 0; sg < 8; sg++) foreach (float s in new[] { 1f, 0.01f, 100f })
            {
                double err = 0; var m = Matrix4x4.zero; m[3, 3] = 1;
                for (int r = 0; r < 3; r++) { float sign = ((sg >> r) & 1) == 1 ? -1f : 1f; m[r, pr[r]] = sign; float lo = sign > 0 ? bmin[pr[r]] : -bmax[pr[r]], hi = sign > 0 ? bmax[pr[r]] : -bmin[pr[r]]; lo *= s; hi *= s; err += Math.Abs(lo - bs.min[r]) + Math.Abs(hi - bs.max[r]); }
                if (err < bestErr) { bestErr = err; bestP = m; bestS = s; }
            }
            V.P = bestP; V.S = bestS; L.AppendLine($"axis map (bbox fit err {bestErr:E2}): scale {bestS}; rows = [{bestP.GetRow(0)}] [{bestP.GetRow(1)}] [{bestP.GetRow(2)}]");
            Vector3 Map(float x, float y, float z) => bestS * (bestP.MultiplyVector(new Vector3(x, y, z)));
            // ---- spatial hash of blender verts
            const float cell = 4e-6f; var H = new Dictionary<long, List<int>>();
            long Key(int a, int b, int c) => ((long)(a + 100000) * 1000003L + (b + 100000)) * 1000003L + (c + 100000);
            for (int i = 0; i < Nb; i++) { var p = Map(basis[3 * i], basis[3 * i + 1], basis[3 * i + 2]); long k = Key(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell)); if (!H.TryGetValue(k, out var l)) H[k] = l = new List<int>(); l.Add(i); }
            // ---- unity official deltas
            var names = Enumerable.Range(0, off.blendShapeCount).Select(off.GetBlendShapeName).ToList();
            L.AppendLine("unity blendshapes: " + string.Join(", ", names.Select((n, i) => $"{i}:{n}(frames {off.GetBlendShapeFrameCount(i)} w {off.GetBlendShapeFrameWeight(i, 0)})")));
            var order = new int[names.Count]; for (int i = 0; i < names.Count; i++) order[i] = Array.IndexOf(info.names, names[i]) - 1;   // blender delta index per unity shape
            L.AppendLine("name/order match with blender export: " + string.Join(",", order));
            var uD = new Vector3[names.Count][]; var uN = new Vector3[names.Count][]; var uT = new Vector3[names.Count][];
            for (int i = 0; i < names.Count; i++) { uD[i] = new Vector3[Nu]; uN[i] = new Vector3[Nu]; uT[i] = new Vector3[Nu]; off.GetBlendShapeFrameVertices(i, 0, uD[i], uN[i], uT[i]); }
            // ---- map unity vertex -> blender vertex
            V.uToB = new int[Nu]; int dbgN = 0, chgU = 0, chgBad = 0, chgBad1 = 0, errGt1 = 0, errGt01 = 0; double maxAmbC = 0, maxAmbB = 0; var worst = new List<(double, int)>(); int noCand = 0, ambiguous = 0, ambDiffB = 0, ambDiffC = 0, multi = 0; double maxErr = 0, sumErr = 0; var hit = new bool[Nb];
            var shapesChk = Enumerable.Range(0, names.Count).Where(i => order[i] >= 0).ToArray();
            for (int u = 0; u < Nu; u++)
            {
                var p = uv[u]; int cx = Mathf.FloorToInt(p.x / cell), cy = Mathf.FloorToInt(p.y / cell), cz = Mathf.FloorToInt(p.z / cell);
                var cands = new List<int>();
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++)
                    if (H.TryGetValue(Key(cx + a, cy + b, cz + c), out var l)) foreach (int bi in l) { var q = Map(basis[3 * bi], basis[3 * bi + 1], basis[3 * bi + 2]); if ((q - p).sqrMagnitude < 1e-14f) cands.Add(bi); }
                if (cands.Count == 0) { V.uToB[u] = -1; noCand++; continue; }
                if (cands.Count > 1) multi++;
                int best = -1; double be = 1e30, second = 1e30;
                foreach (int bi in cands)
                {
                    double e = 0; foreach (int k in shapesChk) { var m = Thr(Map(dA[(order[k] * Nb + bi) * 3], dA[(order[k] * Nb + bi) * 3 + 1], dA[(order[k] * Nb + bi) * 3 + 2])); e += (m - uD[k][u]).sqrMagnitude; }
                    if (e < be) { second = be; be = e; best = bi; } else if (e < second) second = e;
                }
                if (cands.Count > 1 && second - be < 1e-14)
                {
                    ambiguous++; bool dB_ = false, dC_ = false;
                    foreach (int bi in cands) if (bi != best) for (int k = 0; k < K; k++) for (int c = 0; c < 3; c++) { if (dB[(k * Nb + bi) * 3 + c] != dB[(k * Nb + best) * 3 + c]) dB_ = true; if (dC[(k * Nb + bi) * 3 + c] != dC[(k * Nb + best) * 3 + c]) dC_ = true; }
                    if (dB_) ambDiffB++; if (dC_) ambDiffC++;
                }
                if (dbgN < 5 && be > 1e-12 && Math.Sqrt(be) * 1e5 > 1.0) { dbgN++; L.AppendLine($"DBG u={u} pos real-y {p.y * 100:F4} cands {cands.Count} err {Math.Sqrt(be) * 1e5:F3}mm"); foreach (int k in shapesChk) { var uu = uD[k][u] * 1e5f; var bm = Map(dA[(order[k] * Nb + best) * 3], dA[(order[k] * Nb + best) * 3 + 1], dA[(order[k] * Nb + best) * 3 + 2]) * 1e5f; if ((uu - bm).magnitude > 0.5f) L.AppendLine($"   key {names[k]} RAW unity {uD[k][u].x:E3},{uD[k][u].y:E3},{uD[k][u].z:E3} unity {uu:F2} best-cand {bm:F2} others: " + string.Join(" ", cands.Where(c => c != best).Select(c => (Map(dA[(order[k] * Nb + c) * 3], dA[(order[k] * Nb + c) * 3 + 1], dA[(order[k] * Nb + c) * 3 + 2]) * 1e5f).ToString("F2")))); } }
                V.uToB[u] = best; hit[best] = true; { double eR = Math.Sqrt(be) * 1e5; if (eR > 1) errGt1++; if (eR > 0.1) errGt01++; if (eR > 0.1) worst.Add((eR, u)); bool chg = false; for (int k = 0; k < K && !chg; k++) for (int c = 0; c < 3; c++) if (dC[(k * Nb + best) * 3 + c] != dA[(k * Nb + best) * 3 + c] || dB[(k * Nb + best) * 3 + c] != dA[(k * Nb + best) * 3 + c]) { chg = true; break; } if (chg) { chgU++; if (eR > 0.1) chgBad++; if (eR > 1) chgBad1++; } }
                if (cands.Count > 1 && second - be < 1e-14) foreach (int bi in cands) if (bi != best) { for (int k = 0; k < K; k++) { double a1 = 0, a2 = 0; for (int c = 0; c < 3; c++) { double xc = dC[(k * Nb + bi) * 3 + c] - dC[(k * Nb + best) * 3 + c], xb = dB[(k * Nb + bi) * 3 + c] - dB[(k * Nb + best) * 3 + c]; a1 += xc * xc; a2 += xb * xb; } maxAmbC = Math.Max(maxAmbC, Math.Sqrt(a1) * 1000); maxAmbB = Math.Max(maxAmbB, Math.Sqrt(a2) * 1000); } } maxErr = Math.Max(maxErr, Math.Sqrt(be)); sumErr += be;
            }
            L.AppendLine($"official-delta mismatch after mapping (real mm): >0.1mm {errGt01} verts, >1mm {errGt1} verts; worst (mm,z): " + string.Join(" ", worst.OrderByDescending(w => w.Item1).Take(6).Select(w => $"{w.Item1:F2}@y{uv[w.Item2].y * 100:F3}")) + $"; max C-delta difference among coincident candidates {maxAmbC:F3} mm, B {maxAmbB:F3} mm");
            L.AppendLine($"unity verts whose B or C data differs from official: {chgU}; of these official-delta mismatch >0.1mm: {chgBad}, >1mm: {chgBad1}");
            L.AppendLine($"mapping: unity verts without candidate {noCand}; with several coincident blender candidates {multi}; ambiguous after delta signature {ambiguous} (of which B-data differs among candidates {ambDiffB}, C-data differs {ambDiffC}); max official-delta mismatch {maxErr * 1000:F6} mm; blender verts never referenced by unity {hit.Count(h => !h)}");
            { double minNz = 1e9, maxZeroed = 0, maxZeroedMag = 0; int zeroed = 0, nz = 0; double minNzComp = 1e9, maxZComp = 0;
              for (int u = 0; u < Nu; u++) { int b = V.uToB[u]; if (b < 0) continue; foreach (int k in shapesChk) { var m = Map(dA[(order[k] * Nb + b) * 3], dA[(order[k] * Nb + b) * 3 + 1], dA[(order[k] * Nb + b) * 3 + 2]); var d = uD[k][u]; if (d == Vector3.zero) { if (m != Vector3.zero) { zeroed++; maxZeroed = Math.Max(maxZeroed, m.magnitude); } } else { nz++; minNz = Math.Min(minNz, d.magnitude); } } }
              L.AppendLine($"unity zero-delta entries where blender delta non-zero: {zeroed} (largest blender magnitude zeroed {maxZeroed * 1e5:F3} mm real); smallest non-zero unity delta {minNz * 1e5:F3} mm real; non-zero entries {nz}"); }
            // ---- blender vertex -> a unity vertex (welded duplicates map to the unity vertex at the same position)
            V.b2u = Enumerable.Repeat(-1, Nb).ToArray(); for (int u = 0; u < Nu; u++) if (V.uToB[u] >= 0 && V.b2u[V.uToB[u]] < 0) V.b2u[V.uToB[u]] = u;
            { var HU = new Dictionary<long, List<int>>(); for (int u = 0; u < Nu; u++) { var p = uv[u]; long k = Key(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell)); if (!HU.TryGetValue(k, out var l)) HU[k] = l = new List<int>(); l.Add(u); }
              int fixedN = 0; for (int b = 0; b < Nb; b++) { if (V.b2u[b] >= 0) continue; var q = Map(basis[3 * b], basis[3 * b + 1], basis[3 * b + 2]); int cx = Mathf.FloorToInt(q.x / cell), cy = Mathf.FloorToInt(q.y / cell), cz = Mathf.FloorToInt(q.z / cell);
                for (int a = -1; a <= 1 && V.b2u[b] < 0; a++) for (int bb = -1; bb <= 1 && V.b2u[b] < 0; bb++) for (int c = -1; c <= 1 && V.b2u[b] < 0; c++) if (HU.TryGetValue(Key(cx + a, cy + bb, cz + c), out var l)) foreach (int u in l) if ((uv[u] - q).sqrMagnitude < 1e-14f) { V.b2u[b] = u; fixedN++; break; } }
              L.AppendLine($"blender verts folded into a welded unity vertex (position match): {fixedN}; still unmapped {V.b2u.Count(x => x < 0)}"); }
            // ---- build B and C meshes (official mesh clone, same vertices / UV / skin; only blendshape deltas replaced)
            V.A = off; V.B = Rebuild(off, names, order, dB, dA, Nb, V); V.C = Rebuild(off, names, order, dC, dA, Nb, V); V.B.name = "Suiyue_Body_B3_B_E02B"; V.C.name = "Suiyue_Body_B3_C_B2A";
            return V;
        }

        static Mesh Rebuild(Mesh off, List<string> names, int[] order, float[] dX, float[] dA, int Nb, Variants V)
        {
            var m = UnityEngine.Object.Instantiate(off); m.hideFlags = HideFlags.HideAndDontSave; m.ClearBlendShapes(); int Nu = off.vertexCount;
            for (int i = 0; i < names.Count; i++)
            {
                var dv = new Vector3[Nu]; var dn = new Vector3[Nu]; var dt = new Vector3[Nu];
                off.GetBlendShapeFrameVertices(i, 0, dv, dn, dt);
                if (order[i] >= 0)
                    for (int u = 0; u < Nu; u++) { int b = V.uToB[u]; if (b < 0) continue; int o = (order[i] * Nb + b) * 3; if (dX[o] == dA[o] && dX[o + 1] == dA[o + 1] && dX[o + 2] == dA[o + 2]) continue; dv[u] = Thr(V.S * V.P.MultiplyVector(new Vector3(dX[o], dX[o + 1], dX[o + 2]))); }
                m.AddBlendShapeFrame(names[i], off.GetBlendShapeFrameWeight(i, 0), dv, dn, dt);
            }
            return m;
        }

        public static void RunBuildCheck()
        {
            Directory.CreateDirectory(Out); var V = Build(); var L = V.Log;
            foreach (var (tag, m) in new[] { ("A", V.A), ("B", V.B), ("C", V.C) })
            {
                var sb = new StringBuilder();
                for (int i = 0; i < m.blendShapeCount; i++) { var dv = new Vector3[m.vertexCount]; var dn = new Vector3[m.vertexCount]; var dt = new Vector3[m.vertexCount]; m.GetBlendShapeFrameVertices(i, 0, dv, dn, dt); sb.Append($"{m.GetBlendShapeName(i)}:{dv.Max(v => v.magnitude) * 1000:F2}mm "); }
                L.AppendLine($"variant {tag}: verts {m.vertexCount} tris {m.triangles.Length / 3} submeshes {m.subMeshCount} bindposes {m.bindposes.Length} blendshapes {m.blendShapeCount}; max |delta| per key: {sb}");
            }
            File.WriteAllText(Out + "/build_report.txt", L.ToString()); Debug.Log("[B3] " + L); EditorApplication.Exit(0);
        }
    }
}

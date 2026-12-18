#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;
using Lab = RailwayRenaissance.Characters.Lab;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EyeLab E1.2-H2-B1 (LEFT eye, outer corner only, built IN MEMORY + one lab mesh asset): the F2 mesh plus
    ///   submesh 6  end wall between the front lid sheet edge and the back lid sheet edge,
    ///   submesh 7  the few faces missing from the front sheet along that edge,
    ///   submesh 8  a short skirt from the back edge towards / through the static eyeball disc.
    /// Pairing comes from tools/SuiyueHairV2/e12h2/rim.txt (design.py). No official asset is modified. Output: Library/E12H2.
    /// Run = build checks + geometry export + render matrix; Play = real Play Mode recordings with the G3 runner.
    /// </summary>
    public static class SuiyueEyeLabH2
    {
        const string Out = "Library/E12H2", Shots = Out + "/shots", Rim = "tools/SuiyueHairV2/e12h2/rim.txt", AssetDir = "Assets/Experimental/EyeLabE12";
        const float SkirtDepth = 0.0012f, DeltaScale = 10f;
        static readonly Vector3 EC = new Vector3(-0.0481f, 1.5451f, 0.0595f);
        static readonly float[] Yaws = { 0, 45, 60, 75, 85, -45, -60, -75 };   // > 0 = outer side of the left eye
        internal static readonly StringBuilder R = new StringBuilder(); internal static void Log(string s) { R.AppendLine(s); Debug.Log("[B3] H2 " + s); }

        static float G2c(float wide, float blink) => wide * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 92f, blink)));

        internal static List<(string name, (string, float)[] pose, float blink)> States()
        {
            var l = new List<(string, (string, float)[], float)>();
            foreach (var w in new[] { 0f, 85f, 100f }) foreach (var b in new[] { 0f, 25f, 50f, 75f, 85f, 90f, 95f, 100f }) l.Add(($"W{w:0}_B{b:0}", new[] { ("Blink", b), ("Eye_Wide", G2c(w, b)) }, b));
            foreach (var b in new[] { 0f, 50f, 100f }) { l.Add(($"Smile44_B{b:0}", new[] { ("Blink", b), ("Eye_Smile", 44f) }, b)); l.Add(($"MouthA80_B{b:0}", new[] { ("Blink", b), ("Mouth_A", 80f) }, b)); }
            return l;
        }

        // Vector3.normalized returns ZERO below 1e-5 and this mesh is so small in local units that face normals are ~1e-10
        static Vector3 Dir(Vector3 v) { float m = Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); return m > 0f ? (v / m).normalized : Vector3.zero; }

        // ---------------------------------------------------------------- build
        /// <summary>E1.2-H2-B2 options. The defaults reproduce H2-B1 exactly (SuiyueEyeLabH2B checks that against the committed asset).</summary>
        internal class Opts { public string rim = Rim, name = "Suiyue_Body_H2_B1"; public bool skirt = true, pickDiagonal = false; public float retract = 0f, retractLower = 0f; }
        internal class Built { public Mesh mesh; public List<int> wall, fill, skirt; public int firstNew; public List<string> map = new List<string>(); }

        internal static Built Build(Mesh src, Opts o = null)
        {
            o = o ?? new Opts(); R.Clear();
            var sk = new SuiyueEyeLabE11Diag.Skin(SuiyueEyeLabAnatomy.body, src);
            int N = src.vertexCount, K = src.blendShapeCount;
            var verts = src.vertices.ToList(); var nrm = src.normals.ToList(); var tan = src.tangents.ToList(); var uv = src.uv.ToList(); var col = src.colors.ToList(); var bw = src.boneWeights.ToList(); bool hasCol = col.Count == N;
            var dv = new Vector3[K][]; var dn = new Vector3[K][]; var dt = new Vector3[K][];
            for (int k = 0; k < K; k++) { dv[k] = new Vector3[N]; dn[k] = new Vector3[N]; dt[k] = new Vector3[N]; src.GetBlendShapeFrameVertices(k, 0, dv[k], dn[k], dt[k]); }
            var newV = new List<Vector3[]>(); var newN = new List<Vector3[]>(); var newT = new List<Vector3[]>();
            var B = new Built { firstNew = N };
            int Append(Vector3 p, Vector3 n, Vector4 t, Vector2 u, Color c, BoneWeight w, Vector3[] d, Vector3[] n_, Vector3[] t_)
            { verts.Add(p); nrm.Add(n); tan.Add(t); uv.Add(u); if (hasCol) col.Add(c); bw.Add(w); newV.Add(d); newN.Add(n_); newT.Add(t_); return verts.Count - 1; }

            var names = new Dictionary<string, int>(); var combos = new Dictionary<int, (int s, float c)[]>(); string[] front = null, back = null; var fills = new List<string[]>();
            float maxWeightDiff = 0;
            foreach (var line in File.ReadAllLines(o.rim).Where(l => l.Length > 0))
            {
                var t = line.Split(' ');
                if (t[0] == "WALL") { front = t.Skip(1).ToArray(); continue; }
                if (t[0] == "BACK") { back = t.Skip(1).ToArray(); continue; }
                if (t[0] == "FILL") { fills.Add(t.Skip(1).ToArray()); continue; }
                int uvSrc = int.Parse(t[2]);
                var combo = t.Skip(3).Select(x => x.Split(':')).Select(x => (s: int.Parse(x[0]), c: float.Parse(x[1], CultureInfo.InvariantCulture))).ToArray();
                Vector3 p = Vector3.zero, n = Vector3.zero; var d = new Vector3[K]; var nn = new Vector3[K]; var tt = new Vector3[K];
                foreach (var (s, c) in combo) { p += verts[s] * c; n += nrm[s] * c; for (int k = 0; k < K; k++) { d[k] += dv[k][s] * c; nn[k] += dn[k][s] * c; } }
                var lead = combo.OrderByDescending(x => Mathf.Abs(x.c)).First().s;
                foreach (var (s, _) in combo) { var a = bw[s]; var b = bw[lead]; if (a.boneIndex0 != b.boneIndex0) maxWeightDiff = 1; else maxWeightDiff = Mathf.Max(maxWeightDiff, Mathf.Abs(a.weight0 - b.weight0)); }
                int id = Append(p, Dir(n), tan[uvSrc], uv[uvSrc], hasCol ? col[uvSrc] : Color.white, bw[lead], d, nn, tt);
                names[t[1]] = id; combos[id] = combo; B.map.Add($"{id}\t{t[1]}\t{string.Join(" ", t.Skip(3))}\tuv<-{uvSrc}");
            }
            Log($"rim spec: {names.Count} paired points, {front.Length} ring columns, {fills.Count} fill faces; max bone-weight difference inside a combination {maxWeightDiff:F4}");
            int Ref(string s) => names.TryGetValue(s, out var i) ? i : int.Parse(s);

            // posed positions (rest + the key at 100) of the lab-mesh-local vertices used by the wall
            Vector3 Local(int i, int key) => verts[i] + (key < 0 ? Vector3.zero : (i < N ? dv[key][i] : newV[i - N][key]) / DeltaScale);
            Vector3 NormalAt(int i, int key) => Dir(nrm[i] + (key < 0 ? Vector3.zero : (i < N ? dn[key][i] : newN[i - N][key]) / DeltaScale));

            var F = front.Select(Ref).ToArray(); var Bk = back.Select(Ref).ToArray(); int M = F.Length;
            // B2: the wall's BACK edge may fold towards its front edge while blinking (new vertices only; rest pose untouched).
            // Weight tapers to 0 where the lid does not move, so the hinge stays where it was.
            var blinkKeys = new[] { "Blink", "Blink_L", "Blink_R" }.Select(src.GetBlendShapeIndex).ToArray(); int kb = blinkKeys[0];
            var fold = new Vector3[M]; var folded = new float[M];
            for (int i = 0; i < M; i++)
            {
                Vector3 df = (F[i] < N ? dv[kb][F[i]] : newV[F[i] - N][kb]), db = (Bk[i] < N ? dv[kb][Bk[i]] : newV[Bk[i] - N][kb]);
                var moved = sk.Blend(combos[F[i]][0].s).MultiplyVector(df / DeltaScale);
                float taper = Mathf.Clamp01(Mathf.Abs(moved.y) / 0.004f), a = (moved.y < 0f ? o.retract : o.retractLower) * taper;
                fold[i] = a * ((verts[F[i]] + df / DeltaScale) - (verts[Bk[i]] + db / DeltaScale)) * DeltaScale; folded[i] = a;
            }
            if (o.retract > 0f || o.retractLower > 0f) Log($"back edge fold while blinking: upper {o.retract:F2}, lower {o.retractLower:F2}; columns with weight > 0.01: {folded.Count(x => x > 0.01f)}/{M}");
            float Share(int key, int i)          // which blink keys carry this column: Blink always, plus the one-eye key(s) that move it
            {
                if (key == kb) return 1f;
                if (key != blinkKeys[1] && key != blinkKeys[2]) return 0f;
                int s = combos[F[i]][0].s; float l = dv[blinkKeys[1]][s].magnitude, r = dv[blinkKeys[2]][s].magnitude;
                if (l + r > 0f) return (key == blinkKeys[1] ? l : r) / (l + r);
                return key == blinkKeys[1] ? 1f : 0f;                      // the lab works on the left eye
            }
            // skirt ring: straight back in world space, converted through the vertex's own skinning
            var skirtOff = new Vector3[M]; for (int i = 0; i < M; i++) { int lead = combos[Bk[i]][0].s; skirtOff[i] = sk.Blend(lead).inverse.MultiplyVector(new Vector3(0, 0, -SkirtDepth)); }

            // topology in ring coordinates: ring 0 = front, 1 = back (wall), 2 = back again (skirt top), 3 = skirt bottom
            var quadsWall = new List<(int r, int i)[]>(); var quadsSkirt = new List<(int r, int i)[]>();
            for (int i = 0; i + 1 < M; i++)
            {
                quadsWall.Add(new[] { (0, i), (0, i + 1), (1, i + 1), (1, i) });
                quadsSkirt.Add(new[] { (2, i), (2, i + 1), (3, i + 1), (3, i) });
            }
            Vector3 P(int r, int i, int key) => r == 0 ? Local(F[i], key) : (r == 3 ? Local(Bk[i], key) + skirtOff[i] : Local(Bk[i], key)) + (key < 0 ? Vector3.zero : fold[i] * Share(key, i) / DeltaScale);

            // one global winding: the wall faces INTO the aperture. Decide in world space by majority over all quads
            var rest = new Vector3[M * 2]; for (int i = 0; i < M; i++) { rest[i] = sk.Blend(combos[F[i]][0].s).MultiplyPoint3x4(verts[F[i]]); rest[M + i] = sk.Blend(combos[Bk[i]][0].s).MultiplyPoint3x4(verts[Bk[i]]); }
            var apertureCentre = EC + new Vector3(-0.002f, 0f, 0.0f); int inward = 0, outward = 0;
            foreach (var q in quadsWall)
            {
                var w = q.Select(c => rest[c.r * M + c.i]).ToArray(); var n = Vector3.Cross(w[1] - w[0], w[3] - w[0]) + Vector3.Cross(w[3] - w[2], w[1] - w[2]);
                var to = apertureCentre - (w[0] + w[1] + w[2] + w[3]) / 4f; to.z = 0; n.z = 0;
                if (Vector3.Dot(Dir(n), Dir(to)) > 0) inward++; else outward++;
            }
            bool flip = inward < outward; Log($"winding: {inward} quads face the aperture, {outward} face away with the file order -> {(flip ? "flipped" : "kept")}");

            var keys = new[] { -1 }.Concat(Enumerable.Range(0, K)).ToArray();
            // the rim crosses a UV seam: a triangle must sample ONE chart, otherwise it sweeps across the atlas (dark hairline)
            bool SameChart(int a, int b) => (uv[a] - uv[b]).magnitude < 0.02f;
            int ChartRep(int a, int b, int c) => SameChart(a, b) || SameChart(a, c) ? a : SameChart(b, c) ? b : a;
            int seamFixed = 0;
            (int[][] tris, int[] ids) Make(List<(int r, int i)[]> quads, bool blendFront)
            {
                var tris = new List<(int r, int i)[]>();
                // B2: per quad, take the diagonal whose worst triangle (rest, half and full blink) is the better shaped one
                float Quality((int r, int i)[] t)
                {
                    float worst = 1f;
                    foreach (var half in new[] { 0f, 0.5f, 1f })
                    {
                        var p = t.Select(c => Vector3.Lerp(P(c.r, c.i, -1), P(c.r, c.i, kb), half) * 1e5f).ToArray();
                        float area = Vector3.Cross(p[1] - p[0], p[2] - p[0]).magnitude / 2f, sq = (p[1] - p[0]).sqrMagnitude + (p[2] - p[1]).sqrMagnitude + (p[0] - p[2]).sqrMagnitude;
                        worst = Mathf.Min(worst, sq > 0f ? 6.93f * area / sq : 0f);
                    }
                    return worst;
                }
                int swapped = 0;
                foreach (var q in quads)
                {
                    var a = new[] { q[0], q[1], q[2] }; var b = new[] { q[0], q[2], q[3] };
                    if (o.pickDiagonal)
                    {
                        var c = new[] { q[0], q[1], q[3] }; var d = new[] { q[1], q[2], q[3] };
                        if (Mathf.Min(Quality(c), Quality(d)) > Mathf.Min(Quality(a), Quality(b)) * 1.05f) { a = c; b = d; swapped++; }
                    }
                    if (flip) { (a[1], a[2]) = (a[2], a[1]); (b[1], b[2]) = (b[2], b[1]); }
                    tris.Add(a); tris.Add(b);
                }
                if (o.pickDiagonal) Log($"diagonals: {swapped} of {quads.Count} quads use the other diagonal");
                float Area((int r, int i)[] t, int key) => Vector3.Cross(P(t[1].r, t[1].i, key) - P(t[0].r, t[0].i, key), P(t[2].r, t[2].i, key) - P(t[0].r, t[0].i, key)).magnitude;
                float unit = Vector3.Distance(verts[F[0]], verts[F[M - 1]]) / 1000f;            // about 1/1000 of the ring's end-to-end size
                tris = tris.Where(t => keys.Any(key => Area(t, key) > unit * unit * 0.05f)).ToList();
                var used = tris.SelectMany(t => t).Distinct().ToArray();
                var normals = new Dictionary<(int, int), Vector3[]>(); foreach (var u in used) normals[u] = new Vector3[keys.Length];
                for (int kk = 0; kk < keys.Length; kk++)
                {
                    foreach (var t in tris) { var fn = Vector3.Cross(P(t[1].r, t[1].i, keys[kk]) - P(t[0].r, t[0].i, keys[kk]), P(t[2].r, t[2].i, keys[kk]) - P(t[0].r, t[0].i, keys[kk])); foreach (var c in t) normals[c][kk] += fn; }
                    foreach (var u in used)
                    {
                        var n = normals[u][kk] != Vector3.zero && Dir(normals[u][kk]) != Vector3.zero ? Dir(normals[u][kk]) : NormalAt(F[u.Item2], keys[kk]);
                        if (blendFront) n = Dir(n + NormalAt(F[u.Item2], keys[kk]));   // rounded lid margin, shading continues from the lid skin
                        normals[u][kk] = n;
                    }
                }
                var index = new Dictionary<(int, int, int), int>(); var ids = new List<int>();
                (int r, int i, int uvSrc) Corner((int r, int i) c, int chart) { bool same = SameChart(F[c.i], chart); if (!same) seamFixed++; return (c.r, c.i, same ? F[c.i] : chart); }
                var corners = tris.Select(t => { int chart = ChartRep(F[t[0].i], F[t[1].i], F[t[2].i]); return t.Select(c => Corner(c, chart)).ToArray(); }).ToList();
                foreach (var corner in corners.SelectMany(t => t).Distinct())
                {
                    var u = (Item1: corner.r, Item2: corner.i); int from = u.Item1 == 0 ? F[u.Item2] : Bk[u.Item2]; var d = new Vector3[K]; var nd = new Vector3[K]; var td = new Vector3[K];
                    for (int k = 0; k < K; k++) { d[k] = (from < N ? dv[k][from] : newV[from - N][k]) + (u.Item1 == 0 ? Vector3.zero : fold[u.Item2] * Share(k, u.Item2)); nd[k] = (normals[u][k + 1] - normals[u][0]) * DeltaScale; }
                    var p = verts[from] + (u.Item1 == 3 ? skirtOff[u.Item2] : Vector3.zero);
                    var edge = (verts[F[Mathf.Min(M - 1, u.Item2 + 1)]] - verts[F[Mathf.Max(0, u.Item2 - 1)]]); edge = Dir(edge);
                    var tg = edge - normals[u][0] * Vector3.Dot(edge, normals[u][0]); tg = Dir(tg);
                    int id = Append(p, normals[u][0], new Vector4(tg.x, tg.y, tg.z, 1f), uv[corner.uvSrc], hasCol ? col[from] : Color.white, bw[from], d, nd, td);
                    index[corner] = id; ids.Add(id);
                    B.map.Add($"{id}\t{(u.Item1 == 0 ? "wallFront" : u.Item1 == 1 ? "wallBack" : u.Item1 == 2 ? "skirtTop" : "skirtBottom")}{u.Item2}\t{from}:1{(u.Item1 == 3 ? $" +skirt {SkirtDepth * 1000:F1} mm along world -z" : "")}\tuv<-{corner.uvSrc}");
                }
                return (corners.Select(t => t.Select(c => index[c]).ToArray()).ToArray(), ids.ToArray());
            }
            var wall = Make(quadsWall, true); var skirt = o.skirt ? Make(quadsSkirt, false) : (new int[0][], new int[0]);
            B.wall = wall.tris.SelectMany(t => t).ToList(); B.skirt = skirt.Item1.SelectMany(t => t).ToList();

            // fill faces: front sheet, so they must face the same way as the front skin around them
            B.fill = new List<int>();
            foreach (var f in fills)
            {
                var v = f.Select(Ref).ToArray(); var pa = verts[v[0]]; var geo = Vector3.Cross(verts[v[1]] - pa, verts[v[2]] - pa); var avg = nrm[v[0]] + nrm[v[1]] + nrm[v[2]];
                if (Vector3.Dot(geo, avg) < 0) (v[1], v[2]) = (v[2], v[1]);
                int chart = ChartRep(v[0], v[1], v[2]);
                for (int c = 0; c < 3; c++)
                {
                    int src0 = v[c]; if (SameChart(src0, chart)) continue;
                    var d = new Vector3[K]; var nd = new Vector3[K]; var td = new Vector3[K]; for (int k = 0; k < K; k++) { d[k] = src0 < N ? dv[k][src0] : newV[src0 - N][k]; nd[k] = src0 < N ? dn[k][src0] : newN[src0 - N][k]; td[k] = src0 < N ? dt[k][src0] : newT[src0 - N][k]; }
                    v[c] = Append(verts[src0], nrm[src0], tan[src0], uv[chart], hasCol ? col[src0] : Color.white, bw[src0], d, nd, td); seamFixed++;
                    B.map.Add($"{v[c]}\tfillSeamCopy\t{src0}:1\tuv<-{chart}");
                }
                B.fill.AddRange(v);
            }

            Log($"UV seam: {seamFixed} triangle corners re-mapped to the chart of their triangle");
            var m = UnityEngine.Object.Instantiate(src); m.hideFlags = HideFlags.HideAndDontSave; m.name = o.name; m.ClearBlendShapes();
            m.SetVertices(verts); m.SetNormals(nrm); m.SetTangents(tan); m.SetUVs(0, uv); if (hasCol) m.SetColors(col); m.boneWeights = bw.ToArray();
            var subs = Enumerable.Range(0, src.subMeshCount).Select(s => src.GetTriangles(s)).ToList();
            m.subMeshCount = subs.Count + 3; for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.SetTriangles(B.wall, 6); m.SetTriangles(B.fill, 7); m.SetTriangles(B.skirt, 8);
            for (int k = 0; k < K; k++)
            {
                var v2 = new Vector3[verts.Count]; var n2 = new Vector3[verts.Count]; var t2 = new Vector3[verts.Count]; Array.Copy(dv[k], v2, N); Array.Copy(dn[k], n2, N); Array.Copy(dt[k], t2, N);
                for (int i = 0; i < newV.Count; i++) { v2[N + i] = newV[i][k]; n2[N + i] = newN[i][k]; t2[N + i] = newT[i][k]; }
                m.AddBlendShapeFrame(src.GetBlendShapeName(k), src.GetBlendShapeFrameWeight(k, 0), v2, n2, t2);      // frames already carry the x10 scale
            }
            m.RecalculateBounds(); B.mesh = m;
            Log($"new vertices {verts.Count - N}; wall {B.wall.Count / 3} tris, fill {B.fill.Count / 3} tris, skirt {B.skirt.Count / 3} tris");
            Verify(src, m);
            return B;
        }

        // original data must be bit-identical, every key must cover every vertex, Blink = Blink_L + Blink_R
        internal static void Verify(Mesh a, Mesh b)
        {
            int N = a.vertexCount; var same = a.vertices.SequenceEqual(b.vertices.Take(N)) && a.normals.SequenceEqual(b.normals.Take(N)) && a.uv.SequenceEqual(b.uv.Take(N));
            var subs = Enumerable.Range(0, a.subMeshCount).All(s => a.GetTriangles(s).SequenceEqual(b.GetTriangles(s)));
            float worst = 0; var va = new Vector3[N]; var na = new Vector3[N]; var ta = new Vector3[N]; var vb = new Vector3[b.vertexCount]; var nb = new Vector3[b.vertexCount]; var tb = new Vector3[b.vertexCount];
            for (int k = 0; k < a.blendShapeCount; k++)
            {
                a.GetBlendShapeFrameVertices(k, 0, va, na, ta); b.GetBlendShapeFrameVertices(k, 0, vb, nb, tb);
                for (int i = 0; i < N; i++) worst = Mathf.Max(worst, (va[i] - vb[i]).magnitude, (na[i] - nb[i]).magnitude);
            }
            Log($"protection vs F2: original positions/normals/uv identical {same}; original 6 submeshes identical {subs}; max original blendshape delta difference {worst:E2}; shape count {a.blendShapeCount} -> {b.blendShapeCount}");
            var bl = new Vector3[b.vertexCount]; var l = new Vector3[b.vertexCount]; var r = new Vector3[b.vertexCount];
            b.GetBlendShapeFrameVertices(b.GetBlendShapeIndex("Blink"), 0, bl, nb, tb); b.GetBlendShapeFrameVertices(b.GetBlendShapeIndex("Blink_L"), 0, l, nb, tb); b.GetBlendShapeFrameVertices(b.GetBlendShapeIndex("Blink_R"), 0, r, nb, tb);
            float res = 0; for (int i = N; i < b.vertexCount; i++) res = Mathf.Max(res, (bl[i] - l[i] - r[i]).magnitude);
            Log($"new vertices: max |Blink - (Blink_L + Blink_R)| {res / DeltaScale * 1e5f:F5} mm");
            var mouth = Enumerable.Range(0, b.blendShapeCount).Where(k => b.GetBlendShapeName(k).StartsWith("Mouth")).Max(k => { b.GetBlendShapeFrameVertices(k, 0, vb, nb, tb); float x = 0; for (int i = N; i < b.vertexCount; i++) x = Mathf.Max(x, vb[i].magnitude); return x; });
            Log($"new vertices: max mouth-key delta {mouth / DeltaScale * 1e5f:F5} mm");
        }

        // ---------------------------------------------------------------- variants
        internal class Variant { public string name; public Mesh mesh; public Material[] mats; }

        internal static Mesh Without(Mesh m, params int[] subs) { var c = UnityEngine.Object.Instantiate(m); c.hideFlags = HideFlags.HideAndDontSave; foreach (var s in subs) c.SetTriangles(new int[0], s); return c; }

        static (List<Variant> v, Built b, E11.Kind f2) Variants()
        {
            var f2 = E12.Kinds("E12F2")[2]; f2.name = "F2";
            E11.Use(f2, false, 0);
            var built = Build(f2.mesh);
            var mats = f2.mats.Concat(new[] { f2.mats[0], f2.mats[0], f2.mats[0] }).ToArray();
            var list = new List<Variant>
            {
                new Variant { name = "F2", mesh = f2.mesh, mats = f2.mats },
                new Variant { name = "H2", mesh = built.mesh, mats = mats },
                new Variant { name = "H2nb", mesh = Without(built.mesh, 4), mats = mats },          // backing off
                new Variant { name = "F2nb", mesh = Without(f2.mesh, 4), mats = f2.mats },
                new Variant { name = "H2ns", mesh = Without(built.mesh, 8), mats = mats },          // no skirt
            };
            return (list, built, f2);
        }

        internal static void Apply(Variant v, Material[] mats)
        {
            var body = SuiyueEyeLabAnatomy.body; body.sharedMesh = v.mesh; body.sharedMaterials = mats;
            for (int i = 0; i < mats.Length; i++) body.SetPropertyBlock(null, i);
        }

        internal static void View(Vector3 target, float yaw, float fov)
        {
            var cam = SuiyueEyeLabAnatomy.cam;
            cam.transform.position = target + Quaternion.Euler(0f, -yaw, 0f) * Vector3.forward * 0.5f; cam.transform.LookAt(target); cam.fieldOfView = fov;
        }

        static readonly Vector3 Main = new Vector3(-0.050f, 1.546f, 0.085f), Corner = new Vector3(-0.062f, 1.547f, 0.072f);

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var (vars, built, f2) = Variants();
            var body = SuiyueEyeLabAnatomy.body; var cam = SuiyueEyeLabAnatomy.cam;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var bf = Shader.Find("Hidden/RailwayRenaissance/Lab/H2Backface") ?? throw new Exception("H2 shader missing");
            var idMat = new Material(bf); var stripMat = new Material(bf); stripMat.SetColor("_BackColor", Color.white);   // lash is two-sided by design
            var none = new Material(bf); none.SetColor("_BaseColor", new Color(0, 0, 0, 1));
            Func<Color, Material> flat = SuiyueEyeLabAnatomy.Flat;
            Material fSkin = flat(new Color(.6f, .6f, .6f)), fOther = flat(new Color(.3f, .3f, .35f)), fBall = flat(new Color(0, 1, 0)), fLash = flat(new Color(1, .5f, 0)), fBack = flat(new Color(1, 0, 1)), fCrease = flat(new Color(0, 1, 1)), fWall = flat(new Color(0, 0, 1)), fFill = flat(new Color(1, 1, 0)), fSkirt = flat(new Color(.5f, 0, .5f));
            fLash.SetFloat("_Cull", 0f);
            var flats = new[] { fSkin, fOther, fBall, fLash, fBack, fCrease, fWall, fFill, fSkirt };

            Export("F2", f2.mesh); Export("H2", built.mesh);
            File.WriteAllLines(Out + "/vertex_map.tsv", new[] { "newVertex\trole\tsources (F2 vertex:coefficient)\tuv source" }.Concat(built.map));
            var bg = cam.backgroundColor;
            foreach (var (name, pose, blink) in States())
            {
                foreach (var v in vars)
                {
                    Apply(v, v.mats); SuiyueEyeLabAnatomy.Pose(pose); E12.SetFade(blink); hair.enabled = false;
                    if (v.name != "H2ns") foreach (var yaw in Yaws) { View(Main, yaw, 8f); SuiyueEyeLabAnatomy.Shot($"{Shots}/{v.name}_{name}_y{yaw:0}.png", 700, 700); }
                    // leak pass: no culling anywhere, red = first surface seen from behind. The multiply crease strip is transparent: removed
                    var lm = Without(v.mesh, 5); body.sharedMesh = lm; SuiyueEyeLabAnatomy.Pose(pose);
                    body.sharedMaterials = Enumerable.Range(0, v.mats.Length).Select(i => i == 3 ? stripMat : idMat).ToArray(); cam.backgroundColor = Color.black;
                    foreach (var yaw in Yaws) { View(Main, yaw, 8f); SuiyueEyeLabAnatomy.Shot($"{Shots}/leak_{v.name}_{name}_y{yaw:0}.png", 700, 700); }
                    cam.backgroundColor = bg; UnityEngine.Object.DestroyImmediate(lm);
                    if (v.name == "F2" || v.name == "H2")
                    {
                        Apply(v, flats.Take(v.mats.Length).ToArray()); SuiyueEyeLabAnatomy.Pose(pose); cam.backgroundColor = Color.black;
                        foreach (var yaw in Yaws) { View(Main, yaw, 8f); SuiyueEyeLabAnatomy.Shot($"{Shots}/flat_{v.name}_{name}_y{yaw:0}.png", 700, 700); }
                        cam.backgroundColor = bg;
                        Apply(v, v.mats); SuiyueEyeLabAnatomy.Pose(pose);
                        foreach (var yaw in new[] { 0f, 45f, 75f }) { View(Corner, yaw, 2.6f); SuiyueEyeLabAnatomy.Shot($"{Shots}/co_{v.name}_{name}_y{yaw:0}.png", 700, 700); }
                        if (blink == 0f || blink == 75f || blink == 100f) { hair.enabled = true; foreach (var yaw in new[] { 0f, 45f, -45f }) { View(Main, yaw, 8f); SuiyueEyeLabAnatomy.Shot($"{Shots}/hair_{v.name}_{name}_y{yaw:0}.png", 700, 700); } hair.enabled = false; }
                    }
                }
                Debug.Log($"[B3] H2 state {name} done");
            }
            // lab asset so the candidate can be opened and inspected; not referenced by any prefab or scene
            var save = UnityEngine.Object.Instantiate(built.mesh); save.hideFlags = HideFlags.None; save.name = "Suiyue_Body_H2_B1";
            var path = AssetDir + "/Suiyue_Body_H2_B1.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(save, path); old = save; } else { EditorUtility.CopySerialized(save, old); EditorUtility.SetDirty(old); }
            AssetDatabase.SaveAssetIfDirty(old); Log("lab asset written " + path);
            File.WriteAllText(Out + "/run.txt", R.ToString());
            Debug.Log("[B3] H2 finish code 0"); EditorApplication.Exit(0);
        }

        // triangles within 45 mm of the left eye, posed by Unity's skinning (same format as the H1 export)
        internal static void Export(string name, Mesh mesh, string dir = Out)
        {
            var sk = new SuiyueEyeLabE11Diag.Skin(SuiyueEyeLabAnatomy.body, mesh); var all = Enumerable.Range(0, mesh.vertexCount).ToArray(); sk.Pose(all, new (string, float)[0], out var w0, out _);
            var tris = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++) { var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) if ((w0[t[i]] - EC).magnitude < 0.045f || (w0[t[i + 1]] - EC).magnitude < 0.045f || (w0[t[i + 2]] - EC).magnitude < 0.045f) tris.Add(new[] { t[i], t[i + 1], t[i + 2], s, i / 3 }); }
            var ids = tris.SelectMany(t => new[] { t[0], t[1], t[2] }).Distinct().ToArray(); var map = new Dictionary<int, int>(); for (int i = 0; i < ids.Length; i++) map[ids[i]] = i;
            var uv = mesh.uv; var states = States();
            using (var bw = new BinaryWriter(File.Create($"{dir}/geo_{name}.bin")))
            {
                bw.Write(ids.Length); foreach (var u in ids) { bw.Write(u); bw.Write(uv[u].x); bw.Write(uv[u].y); }
                bw.Write(tris.Count); foreach (var t in tris) { bw.Write(map[t[0]]); bw.Write(map[t[1]]); bw.Write(map[t[2]]); bw.Write(t[3]); bw.Write(t[4]); }
                bw.Write(states.Count);
                foreach (var (n, p, _) in states) { sk.Pose(ids, p, out var pos, out _); bw.Write(n); foreach (var q in pos) { bw.Write(q.x); bw.Write(q.y); bw.Write(q.z); } }
            }
            Debug.Log($"[B3] H2 {name}: exported {ids.Length} verts, {tris.Count} tris");
        }

        // ---------------------------------------------------------------- real Play Mode, G3 runner and controller copy
        public static void Play()
        {
            Directory.CreateDirectory(Out + "/logs"); Directory.CreateDirectory(Out + "/rec"); E11.Init();
            var (vars, _, _) = Variants(); var which = File.ReadAllText(Out + "/variant.txt").Trim(); var v = vars.First(x => x.name == which);
            var body = SuiyueEyeLabAnatomy.body; var root = body.transform.root.gameObject;
            var hair = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair"); hair.enabled = false;
            Apply(v, v.mats); SuiyueEyeLabAnatomy.Pose();
            foreach (var b in root.GetComponentsInChildren<Behaviour>(true)) b.enabled = false;   // same framing as the edit-mode renders
            var ctl = root.AddComponent<Lab.SuiyueFaceControllerLab>(); ctl.Bind(body); ctl.onBlinkFade = E12.SetFade;
            var r = new GameObject("g3runner").AddComponent<Lab.G3Runner>(); r.root = Out; r.ctl = ctl; r.body = body; r.captureFn = Capture; r.finishFn = Finish;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            Debug.Log($"[B3] H2 entering play mode with {which}"); EditorApplication.EnterPlaymode();
        }

        static void Finish(int code)
        {
            EditorSettings.enterPlayModeOptionsEnabled = false; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
            Debug.Log("[B3] H2 play finish code " + code); EditorApplication.Exit(code);
        }

        static void Capture(string dir, string view, int f)
        {
            View(Main, view == "F" ? 0f : view == "L45" ? 45f : -45f, 8f); SuiyueEyeLabAnatomy.Shot($"{dir}/{view}_{f:000}.png", 480, 480);
        }
    }
}
#endif

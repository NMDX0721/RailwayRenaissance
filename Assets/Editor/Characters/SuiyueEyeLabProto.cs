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
    /// EyeLab E1.0-B: two tiny single-eye (left, world x&gt;0) structure prototypes, built IN MEMORY from the E0.4-B2-A mesh (official mesh + B2-A closure of the left lids).
    /// B1 = static shallow-curved eyeball (no blink deformation) + lid-attached lash/lid-band mesh; iris stays on the existing shader/UV gaze.
    /// B2 = shallow concave white socket + independent slightly curved iris mesh (moved by gaze) + the same lid-attached band mesh.
    /// Nothing is written to Assets (lab textures/meshes are runtime objects; PNG copies go to Library/E10p). Output: Library/E10p.
    /// </summary>
    public static class SuiyueEyeLabProto
    {
        const string Out = "Library/E10p";
        const float MM = 1e-5f;   // 1 mm in mesh-local units
        static SuiyueB3Verify.Variants V; static Mesh C;
        static Texture2D texBall, texBand, texIris, texIrisSrc; static Material matBall1, matBall2, matBand, matIris;
        static StringBuilder R = new StringBuilder(); static void Log(string s) { R.AppendLine(s); Debug.Log("[B3] " + s); }

        // ---- lab textures: erase the painted black lash band from the left-eye tile of the base texture and keep it as a separate alpha mask
        static Texture2D LoadPng(string asset) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(asset)); t.hideFlags = HideFlags.HideAndDontSave; return t; }
        static float SStep(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float Lum(Color c) => c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
        static float[] bandA; static int TW, TH;
        static void MakeTextures()
        {
            var baseT = LoadPng("Assets/Models/Characters/Suiyue/Textures/Suiyue_Eye_Base.png"); texIrisSrc = LoadPng("Assets/Models/Characters/Suiyue/Textures/Suiyue_Eye_Iris.png");
            TW = baseT.width; TH = baseT.height; var px = baseT.GetPixels(); bandA = new float[px.Length];
            Color fill = Color.black; int n = 0; var acc = Vector3.zero; foreach (var c in px) if (Lum(c) > 0.82f) { acc += new Vector3(c.r, c.g, c.b); n++; } fill = new Color(acc.x / n, acc.y / n, acc.z / n, 1f);
            var ball = new Color[px.Length]; var band = new Color[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                float a = 1f - SStep(0.12f, 0.45f, Lum(px[i])); if (px[i].a < 0.5f) a = 0f; bandA[i] = a;
                ball[i] = a > 0 ? Color.Lerp(px[i], new Color(fill.r, fill.g, fill.b, px[i].a), a) : px[i]; band[i] = new Color(0.035f, 0.03f, 0.03f, a);
            }
            texBall = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; texBall.SetPixels(ball); texBall.Apply();
            texBand = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; texBand.SetPixels(band); texBand.Apply();
            Directory.CreateDirectory(Out); File.WriteAllBytes(Out + "/tex_ball_erased.png", texBall.EncodeToPNG()); File.WriteAllBytes(Out + "/tex_band_mask.png", texBand.EncodeToPNG());
            Log($"lab textures: sclera fill {fill}, band pixels {bandA.Count(a => a > 0.5f)}");
            var eye = SuiyueEyeLabAnatomy.origMats[1];
            matBall1 = new Material(eye) { name = "lab_ball_B1" }; matBall1.SetTexture("_BaseMap", texBall);
            matBall2 = new Material(eye) { name = "lab_socket_B2" }; matBall2.SetTexture("_BaseMap", texBall); matBall2.SetFloat("_UseIris", 0f);
            matIris = new Material(eye) { name = "lab_iris_B2" }; matIris.SetTexture("_BaseMap", texIrisSrc); matIris.SetFloat("_UseIris", 0f); matIris.SetFloat("_Cutoff", 0.5f);
            matBand = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "lab_band" }; matBand.SetTexture("_BaseMap", texBand); matBand.SetColor("_BaseColor", Color.white);
            matBand.SetFloat("_AlphaClip", 1f); matBand.SetFloat("_Cutoff", 0.5f); matBand.EnableKeyword("_ALPHATEST_ON"); matBand.SetFloat("_Cull", 0f); matBand.renderQueue = 2450;
        }
        static float Samp(float[] a, Vector2 uv) { int x = Mathf.Clamp((int)(uv.x * TW), 0, TW - 1), y = Mathf.Clamp((int)(uv.y * TH), 0, TH - 1); return a[y * TW + x]; }

        // ---- geometry helpers
        class Tri { public int a, b, c; }
        static Vector2 BarySolve(Vector2 p, Vector2 a, Vector2 b, Vector2 c, out bool inside)
        {
            var v0 = b - a; var v1 = c - a; var v2 = p - a; float d = v0.x * v1.y - v1.x * v0.y; if (Mathf.Abs(d) < 1e-20f) { inside = false; return Vector2.zero; }
            float u = (v2.x * v1.y - v1.x * v2.y) / d, w = (v0.x * v2.y - v2.x * v0.y) / d; inside = u >= -1e-4f && w >= -1e-4f && u + w <= 1.0001f; return new Vector2(u, w);
        }

        public static Mesh Build(string kind, Vector2 gazeUV, StringBuilder info)
        {
            var A = V.A; int N0 = C.vertexCount; var verts = C.vertices.ToList(); var nrm = C.normals.ToList(); var tan = C.tangents.ToList(); var uv = C.uv.ToList(); var col = C.colors.ToList(); var bw = C.boneWeights.ToList();
            bool hasCol = col.Count == N0;
            // cache blendshapes
            int K = C.blendShapeCount; var names = new string[K]; var wts = new float[K]; var dv = new Vector3[K][]; var dn = new Vector3[K][]; var dt = new Vector3[K][];
            for (int k = 0; k < K; k++) { names[k] = C.GetBlendShapeName(k); wts[k] = C.GetBlendShapeFrameWeight(k, 0); dv[k] = new Vector3[N0]; dn[k] = new Vector3[N0]; dt[k] = new Vector3[N0]; C.GetBlendShapeFrameVertices(k, 0, dv[k], dn[k], dt[k]); }
            var t0 = C.GetTriangles(0); var t1 = C.GetTriangles(1);
            // left eye = slot1 vertices with local x < 0 (same split as the anatomy pass)
            var s1 = new HashSet<int>(t1); var le = new HashSet<int>(s1.Where(u => verts[u].x < 0));
            var lt = new List<Tri>(); var rt = new List<int>();
            for (int i = 0; i < t1.Length; i += 3) { if (le.Contains(t1[i]) && le.Contains(t1[i + 1]) && le.Contains(t1[i + 2])) lt.Add(new Tri { a = t1[i], b = t1[i + 1], c = t1[i + 2] }); else { rt.Add(t1[i]); rt.Add(t1[i + 1]); rt.Add(t1[i + 2]); } }
            info.AppendLine($"[{kind}] left-eye disc verts {le.Count}, tris {lt.Count}; remaining slot1 tris {rt.Count / 3}");
            // rim = boundary edges of the left disc patch
            var ec = new Dictionary<long, int>(); Func<int, int, long> key = (a, b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            foreach (var t in lt) foreach (var (a, b) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }) { long kk = key(a, b); ec[kk] = ec.TryGetValue(kk, out var v) ? v + 1 : 1; }
            var rim = new HashSet<int>(); foreach (var kv in ec) if (kv.Value == 1) { rim.Add((int)(kv.Key >> 32)); rim.Add((int)(kv.Key & 0xffffffff)); }
            // disc and skin do not share vertex indices in Unity (split at the material boundary): match the lid copy by position
            var cell = new Dictionary<(int, int, int), int>(); Func<Vector3, (int, int, int)> ck = p => (Mathf.RoundToInt(p.x / (0.2f * MM)), Mathf.RoundToInt(p.y / (0.2f * MM)), Mathf.RoundToInt(p.z / (0.2f * MM)));
            foreach (var u in new HashSet<int>(t0)) cell[ck(verts[u])] = u;
            var lidOf = new Dictionary<int, int>(); foreach (var u in rim) { var c0 = ck(verts[u]); int best = -1; float bd = (0.25f * MM) * (0.25f * MM); for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++) if (cell.TryGetValue((c0.Item1 + dx, c0.Item2 + dy, c0.Item3 + dz), out var s2)) { float d = (verts[s2] - verts[u]).sqrMagnitude; if (d <= bd) { bd = d; best = s2; } } if (best >= 0) lidOf[u] = best; }
            var rimL = lidOf.Keys.ToList(); info.AppendLine($"[{kind}] disc boundary verts {rim.Count}, with a co-located lid-skin vertex {rimL.Count}");
            // eyeball frame
            Vector3 cen = Vector3.zero, ax = Vector3.zero; foreach (var u in le) { cen += verts[u]; ax += nrm[u]; } cen /= le.Count; ax = ax.normalized;
            var uAx = Vector3.Cross(Vector3.up, ax).normalized; var vAx = Vector3.Cross(ax, uAx).normalized;
            Vector3 P(int u) => verts[u];
            // new vertex helper
            Func<int, Vector3, Vector3, int> addV = (src, pos, n) => { verts.Add(pos); nrm.Add(n); tan.Add(tan[src]); uv.Add(uv[src]); if (hasCol) col.Add(col[src]); bw.Add(bw[src]); return verts.Count - 1; };
            var addDelta = new List<(int idx, Func<int, Vector3> dvf)>();   // per new vertex: function key->delta
            var newDelta = new List<Vector3[]>();   // [newIndex - N0][k]
            Action<int, Vector3[]> setD = (idx, arr) => { while (newDelta.Count <= idx - N0) newDelta.Add(null); newDelta[idx - N0] = arr; };
            var zeroD = new Vector3[K];

            // ---- eyeball surface (B1: rest cap, static; B2: inverted shallow bowl)
            var ballMap = new Dictionary<int, int>(); float hRim = rimL.Average(u => Vector3.Dot(P(u) - cen, ax));
            var ballPos = new Dictionary<int, Vector3>();
            // B2: concave socket, PINNED at the lid rim (rim vertices keep their position, so no gap can open at the aperture), recess grows inwards
            foreach (var u in le)
            {
                float h = Vector3.Dot(P(u) - cen, ax), h2 = h;
                if (kind == "B2") { float dmin = 1e9f; foreach (var j in rimL) dmin = Mathf.Min(dmin, (P(j) - P(u)).magnitude); float w = SStep(0f, 7f * MM, dmin); h2 = h - w * 1.6f * Mathf.Max(0f, h - hRim); }
                ballPos[u] = P(u) + ax * (h2 - h);
            }
            // normals from the new surface
            var bn = new Dictionary<int, Vector3>(); foreach (var u in le) bn[u] = Vector3.zero;
            foreach (var t in lt) { var n = Vector3.Cross(ballPos[t.b] - ballPos[t.a], ballPos[t.c] - ballPos[t.a]); if (Vector3.Dot(n, ax) < 0) n = -n; bn[t.a] += n; bn[t.b] += n; bn[t.c] += n; }
            foreach (var u in le) { ballMap[u] = addV(u, ballPos[u], kind == "B1" ? nrm[u] : bn[u].normalized); setD(ballMap[u], zeroD); }
            var ballTris = new List<int>(); foreach (var t in lt) { ballTris.Add(ballMap[t.a]); ballTris.Add(ballMap[t.b]); ballTris.Add(ballMap[t.c]); }

            // ---- lash / lid band: left-disc triangles that overlap the painted band; each vertex rides the nearest rim vertex (= lid margin)
            var bandMap = new Dictionary<int, int>(); var bandTris = new List<int>();
            Func<int, bool> inBand = u => Samp(bandA, uv[u]) > 0.1f;
            foreach (var t in lt)
            {
                var cuv = (uv[t.a] + uv[t.b] + uv[t.c]) / 3f; if (!(inBand(t.a) || inBand(t.b) || inBand(t.c) || Samp(bandA, cuv) > 0.1f)) continue;
                foreach (var u in new[] { t.a, t.b, t.c })
                {
                    if (!bandMap.ContainsKey(u))
                    {
                        int jn = -1; float bd = 1e9f; foreach (var j in rimL) { float d = (P(j) - P(u)).sqrMagnitude; if (d < bd) { bd = d; jn = j; } }
                        var off = P(u) - P(jn); int lj = lidOf[jn]; int ni = addV(u, P(u) + nrm[u] * (0.15f * MM * 1f), nrm[u]); bandMap[u] = ni;
                        var arr = new Vector3[K];
                        for (int k = 0; k < K; k++)
                        {
                            arr[k] = dv[k][lj];
                            if (names[k] == "Blink" || names[k] == "Blink_L") arr[k] += -0.88f * off + nrm[lj] * (0.55f * MM);   // collapse to a thin line on the lid surface at 100 %
                        }
                        setD(ni, arr);
                    }
                    bandTris.Add(bandMap[u]);
                }
            }
            info.AppendLine($"[{kind}] band verts {bandMap.Count}, tris {bandTris.Count / 3}");

            // ---- B2: independent iris patch floating on the socket
            var irisTris = new List<int>();
            if (kind == "B2")
            {
                float[] irisA = texIrisSrc.GetPixels().Select(c => c.a).ToArray();
                // uv -> plane affine fit over the disc
                var pl = new Dictionary<int, Vector2>(); foreach (var u in le) { var q = ballPos[u] - cen; pl[u] = new Vector2(Vector3.Dot(q, uAx), Vector3.Dot(q, vAx)); }
                // least squares: plane = M*[u v 1]
                double[,] AtA = new double[3, 3]; double[] Atx = new double[3], Aty = new double[3];
                foreach (var u in le) { double[] r = { uv[u].x, uv[u].y, 1 }; for (int i = 0; i < 3; i++) { for (int j = 0; j < 3; j++) AtA[i, j] += r[i] * r[j]; Atx[i] += r[i] * pl[u].x; Aty[i] += r[i] * pl[u].y; } }
                Func<double[,], double[], double[]> solve = (M, b) => { var m = (double[,])M.Clone(); var x = (double[])b.Clone(); for (int i = 0; i < 3; i++) { int p = i; for (int r = i + 1; r < 3; r++) if (Math.Abs(m[r, i]) > Math.Abs(m[p, i])) p = r; for (int c = 0; c < 3; c++) { var tmp = m[i, c]; m[i, c] = m[p, c]; m[p, c] = tmp; } var tb = x[i]; x[i] = x[p]; x[p] = tb; for (int r = i + 1; r < 3; r++) { var f = m[r, i] / m[i, i]; for (int c = i; c < 3; c++) m[r, c] -= f * m[i, c]; x[r] -= f * x[i]; } } var o = new double[3]; for (int i = 2; i >= 0; i--) { double s = x[i]; for (int c = i + 1; c < 3; c++) s -= m[i, c] * o[c]; o[i] = s / m[i, i]; } return o; };
                var cx = solve(AtA, Atx); var cy = solve(AtA, Aty); var Jm = new Vector2(1, 0); var shift = new Vector2((float)(cx[0] * gazeUV.x + cx[1] * gazeUV.y), (float)(cy[0] * gazeUV.x + cy[1] * gazeUV.y));
                info.AppendLine($"[{kind}] uv->plane jacobian rows ({cx[0] / MM:F0},{cx[1] / MM:F0}) ({cy[0] / MM:F0},{cy[1] / MM:F0}) mm per uv unit, gaze shift {shift / MM} mm");
                var map = new Dictionary<int, int>();
                foreach (var t in lt)
                {
                    bool any = false; foreach (var u in new[] { t.a, t.b, t.c }) { var p = uv[u]; if (Samp2(irisA, texIrisSrc.width, texIrisSrc.height, p) > 0.05f) any = true; }
                    if (!any) continue;
                    foreach (var u in new[] { t.a, t.b, t.c })
                    {
                        if (!map.ContainsKey(u))
                        {
                            // iris keeps the ORIGINAL slightly curved cap (the socket is recessed behind it, so they cannot intersect); gaze slides it over that cap
                            var q0 = new Vector2(Vector3.Dot(P(u) - cen, uAx), Vector3.Dot(P(u) - cen, vAx)); var q = q0 + shift; float hh = Vector3.Dot(P(u) - cen, ax); Vector3 nn = nrm[u];
                            if (shift.sqrMagnitude > 0) { float best = -1e9f; foreach (var tt in lt) { var b = BarySolve(q, new Vector2(Vector3.Dot(P(tt.a) - cen, uAx), Vector3.Dot(P(tt.a) - cen, vAx)), new Vector2(Vector3.Dot(P(tt.b) - cen, uAx), Vector3.Dot(P(tt.b) - cen, vAx)), new Vector2(Vector3.Dot(P(tt.c) - cen, uAx), Vector3.Dot(P(tt.c) - cen, vAx)), out bool ins); if (!ins) continue; float w0 = 1 - b.x - b.y; float h1 = w0 * Vector3.Dot(P(tt.a) - cen, ax) + b.x * Vector3.Dot(P(tt.b) - cen, ax) + b.y * Vector3.Dot(P(tt.c) - cen, ax); if (h1 > best) { best = h1; hh = h1; nn = (w0 * nrm[tt.a] + b.x * nrm[tt.b] + b.y * nrm[tt.c]).normalized; } } }
                            var pos = cen + uAx * q.x + vAx * q.y + ax * hh + nn * (0.5f * MM); int ni = addV(u, pos, nn); setD(ni, zeroD); map[u] = ni;
                        }
                        irisTris.Add(map[u]);
                    }
                }
                info.AppendLine($"[{kind}] iris patch verts {map.Count}, tris {irisTris.Count / 3}");
            }

            // ---- assemble mesh
            var m2 = UnityEngine.Object.Instantiate(C); m2.hideFlags = HideFlags.HideAndDontSave; m2.ClearBlendShapes();
            m2.SetVertices(verts); m2.SetNormals(nrm); m2.SetTangents(tan); m2.SetUVs(0, uv); if (hasCol) m2.SetColors(col); m2.boneWeights = bw.ToArray();
            m2.subMeshCount = 5; m2.SetTriangles(t0, 0); m2.SetTriangles(rt, 1); m2.SetTriangles(ballTris, 2); m2.SetTriangles(bandTris, 3); m2.SetTriangles(irisTris, 4);
            int NN = verts.Count;
            for (int k = 0; k < K; k++)
            {
                var v2 = new Vector3[NN]; var n2 = new Vector3[NN]; var t2 = new Vector3[NN]; Array.Copy(dv[k], v2, N0); Array.Copy(dn[k], n2, N0); Array.Copy(dt[k], t2, N0);
                for (int i = 0; i < newDelta.Count; i++) if (newDelta[i] != null) v2[N0 + i] = newDelta[i][k];
                m2.AddBlendShapeFrame(names[k], wts[k], v2, n2, t2);
            }
            m2.RecalculateBounds(); return m2;
        }
        /// <summary>E1.1 reuses the unchanged B1 prototype as a comparison baseline.</summary>
        internal static void Init(SuiyueB3Verify.Variants variants) { Directory.CreateDirectory(Out); V = variants; C = V.C; MakeTextures(); }
        internal static Material EyeballMat => matBall1;
        /// <summary>E1.1: B1 eyeball whose erased area also swallows the soft grey edge of the painted lash band (grown by <paramref name="grow"/> px).</summary>
        internal static Material EyeballMatGrown(int grow)
        {
            var px = texBall.GetPixels(); var o = (Color[])px.Clone(); var fill = new Color(0, 0, 0, 0); int n = 0; foreach (var c in px) if (Lum(c) > 0.82f) { fill += c; n++; } fill /= n;
            for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++)
            {
                int i = y * TW + x; if (bandA[i] <= 0.5f) continue;
                for (int dy = -grow; dy <= grow; dy++) for (int dx = -grow; dx <= grow; dx++)
                {
                    int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= TW || yy >= TH || dx * dx + dy * dy > grow * grow) continue;
                    int j = yy * TW + xx; float sat = Mathf.Max(px[j].r, px[j].g, px[j].b) - Mathf.Min(px[j].r, px[j].g, px[j].b);
                    if (px[j].a >= 0.5f && sat < 0.07f && Lum(px[j]) < Lum(fill) - 0.015f) o[j] = new Color(fill.r, fill.g, fill.b, px[j].a);   // only the grey soft edge, never skin tones
                }
            }
            var t = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; t.SetPixels(o); t.Apply();
            var m = new Material(matBall1) { name = "lab_ball_E11" }; m.SetTexture("_BaseMap", t); return m;
        }
        internal static Material[] B1Mats(bool color) => Mats("B1", color);
        static float Samp2(float[] a, int w, int h, Vector2 uv) { int x = Mathf.Clamp((int)(uv.x * w), 0, w - 1), y = Mathf.Clamp((int)(uv.y * h), 0, h - 1); return a[y * w + x]; }

        static Material[] Mats(string kind, bool color)
        {
            var o = SuiyueEyeLabAnatomy.origMats; var f = (Func<Color, Material>)SuiyueEyeLabAnatomy.Flat;
            if (color) return new[] { f(new Color(.62f, .6f, .62f)), f(new Color(.35f, .35f, .4f)), f(new Color(.1f, .75f, .25f)), f(new Color(1f, .55f, .05f)), f(new Color(.55f, .1f, .85f)) };
            return new[] { o[0], o[1], kind == "B1" ? matBall1 : matBall2, matBand, matIris };
        }
        static void GazeBlock(float mmx, float mmy, params int[] idx)
        {
            var pb = new MaterialPropertyBlock(); pb.SetVector("_GazeR", new Vector4(mmx * 0.01078f, mmy * 0.02156f, 0, 0)); pb.SetVector("_GazeL", new Vector4(mmx * 0.01004f, mmy * 0.02008f, 0, 0));
            foreach (var i in idx) SuiyueEyeLabAnatomy.body.SetPropertyBlock(pb, i);
        }

        public static void Run()
        {
            Directory.CreateDirectory(Out); V = SuiyueB3Verify.Build(); C = V.C; SuiyueEyeLabAnatomy.Setup(); SuiyueEyeLabAnatomy.origMats = SuiyueEyeLabAnatomy.body.sharedMaterials; MakeTextures(); var body = SuiyueEyeLabAnatomy.body; var info = new StringBuilder();
            var views = new (string d, float yaw, string n)[] { ("eye", 0, "F"), ("eye", 45, "L45"), ("eye", 80, "L80") };
            var gazes = new[] { (-4.5f, 0f), (0f, 0f), (4.5f, 0f) };
            var kinds = new[] { "A", "C", "B1", "B2" };   // C = B2-A lids with the original eye disc: control for the eyeball change
            foreach (var kind in kinds)
            {
                foreach (var g in gazes)
                {
                    Mesh mesh; if (kind == "A") mesh = V.A; else if (kind == "C") mesh = V.C; else mesh = Build(kind, new Vector2(g.Item1 * (kind == "B2" ? 0.01004f : 0f), g.Item2 * (kind == "B2" ? 0.02008f : 0f)), info);
                    foreach (var color in new[] { false, true })
                    {
                        body.sharedMesh = mesh; body.sharedMaterials = kind == "A" || kind == "C" ? (color ? ColorA() : SuiyueEyeLabAnatomy.origMats) : Mats(kind, color);
                        if (color) { for (int bi = 0; bi < body.sharedMaterials.Length; bi++) body.SetPropertyBlock(null, bi); if (g.Item1 == 0f && kind == "B1") Log("colour mats: " + string.Join(" | ", body.sharedMaterials.Select(m => m.name + ":" + m.GetColor("_BaseColor")))+ $" sub={body.sharedMesh.subMeshCount}"); } else if (kind == "A" || kind == "C") GazeBlock(g.Item1, g.Item2, 1); else GazeBlock(g.Item1, g.Item2, 1, 2);
                        foreach (var v in views) foreach (var wb in new[] { 0f, 50f, 75f, 90f, 100f })
                        { SuiyueEyeLabAnatomy.View(v.d, v.yaw); SuiyueEyeLabAnatomy.Pose(("Blink", wb)); SuiyueEyeLabAnatomy.Shot($"{Out}/p_{kind}_{(color ? "c" : "n")}_{v.n}_g{g.Item1}_{(int)wb}.png"); }
                        if (color && g.Item1 == 0f) foreach (var wb in new[] { 85f, 95f }) { SuiyueEyeLabAnatomy.View("eye", 0); SuiyueEyeLabAnatomy.Pose(("Blink", wb)); SuiyueEyeLabAnatomy.Shot($"{Out}/p_{kind}_c_F_g0_{(int)wb}.png"); }
                        if (!color && g.Item1 == 0f) for (int i = 0; i <= 9; i++) foreach (var v in views.Take(2)) { float tt = i / 60f, dur = 0.14f, half = dur * 0.45f; float wv = tt <= half ? Mathf.SmoothStep(0, 100, tt / half) : tt <= dur ? Mathf.SmoothStep(100, 0, (tt - half) / (dur - half)) : 0f; SuiyueEyeLabAnatomy.View(v.d, v.yaw); SuiyueEyeLabAnatomy.Pose(("Blink", wv)); SuiyueEyeLabAnatomy.Shot($"{Out}/pn_{kind}_{v.n}_{i:00}.png", 360, 360); }
                        // combos at centre gaze
                        if (g.Item1 == 0f) foreach (var pose in new (string n, (string, float)[] p)[] { ("Wide85", new[] { ("Eye_Wide", 85f) }), ("Wide85_B90", new[] { ("Eye_Wide", 85f), ("Blink", 90f) }), ("Wide85_B100", new[] { ("Eye_Wide", 85f), ("Blink", 100f) }), ("Smile44_B100", new[] { ("Eye_Smile", 44f), ("Blink", 100f) }), ("MouthA80_B100", new[] { ("Mouth_A", 80f), ("Blink", 100f) }) })
                            foreach (var v in views.Take(2)) { SuiyueEyeLabAnatomy.View(v.d, v.yaw); SuiyueEyeLabAnatomy.Pose(pose.p); SuiyueEyeLabAnatomy.Shot($"{Out}/pc_{kind}_{(color ? "c" : "n")}_{v.n}_{pose.n}.png"); }
                        // slow blink sequence (centre gaze, normal materials, front + L45)
                        if (g.Item1 == 0f && !color) for (int i = 0; i <= 16; i++) foreach (var v in views.Take(2)) { SuiyueEyeLabAnatomy.View(v.d, v.yaw); SuiyueEyeLabAnatomy.Pose(("Blink", BlinkCurve(i / 16f))); SuiyueEyeLabAnatomy.Shot($"{Out}/ps_{kind}_{v.n}_{i:00}.png", 360, 360); }
                    }
                    if (kind == "B1" || kind == "B2") UnityEngine.Object.DestroyImmediate(mesh);
                }
                Log($"{kind} renders done");
            }
            // section dump for B1/B2 (centre gaze) - positions of everything within 4 cm of the eye centre
            foreach (var kind in new[] { "B1", "B2" }) DumpSection(kind, info);
            Log(info.ToString()); File.WriteAllText($"{Out}/proto.txt", R.ToString()); Debug.Log("[B3] E10 proto done"); EditorApplication.Exit(0);
        }
        static float BlinkCurve(float t) { float s = t * 2f; if (s > 1f) s = 2f - s; return Mathf.SmoothStep(0, 100, s); }   // 0..1..0 full cycle
        static Material[] ColorA() { var f = (Func<Color, Material>)SuiyueEyeLabAnatomy.Flat; return new[] { f(new Color(.62f, .6f, .62f)), f(new Color(.1f, .75f, .25f)) }; }

        static void DumpSection(string kind, StringBuilder info)
        {
            var body = SuiyueEyeLabAnatomy.body; var mesh = Build(kind, Vector2.zero, new StringBuilder()); body.sharedMesh = mesh; body.sharedMaterials = Mats(kind, true);
            SuiyueEyeLabAnatomy.Pose(); var p0 = SuiyueEyeLabAnatomy.Bake();
            var t1 = new HashSet<int>(mesh.GetTriangles(2)); Vector3 c = Vector3.zero; foreach (var u in t1) c += p0[u]; c /= t1.Count; var cw = SuiyueEyeLabAnatomy.WP(c);
            var near = new List<int>(); for (int u = 0; u < p0.Length; u++) if ((SuiyueEyeLabAnatomy.WP(p0[u]) - cw).magnitude < 0.04f) near.Add(u); var idx = new Dictionary<int, int>(); for (int i = 0; i < near.Count; i++) idx[near[i]] = i;
            var states = new (string n, (string, float)[] p)[] { ("Blink0", new (string, float)[0]), ("Blink50", new[] { ("Blink", 50f) }), ("Blink90", new[] { ("Blink", 90f) }), ("Blink100", new[] { ("Blink", 100f) }) };
            using (var bw = new BinaryWriter(File.Create($"{Out}/section_{kind}.bin")))
            {
                bw.Write(near.Count); var tl = new List<int[]>();
                for (int sm = 0; sm < 5; sm++) { var tt = mesh.GetTriangles(sm); for (int i = 0; i < tt.Length; i += 3) if (idx.ContainsKey(tt[i]) && idx.ContainsKey(tt[i + 1]) && idx.ContainsKey(tt[i + 2])) tl.Add(new[] { idx[tt[i]], idx[tt[i + 1]], idx[tt[i + 2]], sm }); }
                bw.Write(tl.Count); foreach (var t in tl) foreach (var x in t) bw.Write(x); bw.Write(states.Length);
                foreach (var s in states) { SuiyueEyeLabAnatomy.Pose(s.p); var P = SuiyueEyeLabAnatomy.Bake(); bw.Write(s.n); foreach (var u in near) { var w = SuiyueEyeLabAnatomy.WP(P[u]); bw.Write(w.x); bw.Write(w.y); bw.Write(w.z); } }
            }
            SuiyueEyeLabAnatomy.Pose(); UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}

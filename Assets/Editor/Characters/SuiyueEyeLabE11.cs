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
    /// EyeLab E1.1: candidate D for the character's LEFT eye, built IN MEMORY: E0.4-B2-A lids + corrected upper-lid Blink target and Blink normals
    /// (from tools/SuiyueHairV2/e11/design.py) + the E1.0-B1 static eyeball + a clean lash ribbon + the crease line as its own strip (lab albedo copy
    /// with the painted line removed). Renders A / C / B1 / D / Ds (Ds = lighter crease strip). No project asset is modified. Output: Library/E11/shots, geometry dumps in Library/E11.
    /// </summary>
    public static class SuiyueEyeLabE11
    {
        const string Out = "Library/E11"; const string Shots = Out + "/shots";
        static readonly StringBuilder R = new StringBuilder(); internal static string Report => R.ToString(); static void Log(string s) { R.AppendLine(s); Debug.Log("[B3] " + s); }
        static SuiyueB3Verify.Variants V; static SkinnedMeshRenderer body; static Material[] orig; static Material matBall; static Material matBand, matSkinClean, matCrease, matCreaseSoft;

        internal static void Init()
        {
            Directory.CreateDirectory(Shots);
            V = SuiyueB3Verify.Build(); SuiyueEyeLabAnatomy.Setup(); body = SuiyueEyeLabAnatomy.body; orig = body.sharedMaterials; SuiyueEyeLabAnatomy.origMats = orig;
            SuiyueEyeLabProto.Init(V); matBall = SuiyueEyeLabProto.EyeballMatGrown(12);
            matBand = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "lab_band_E11" }; matBand.SetColor("_BaseColor", new Color(0.035f, 0.03f, 0.03f)); matBand.SetFloat("_Cull", 0f);
            matSkinClean = SkinWith("body_clean", "lab_skin_clean", false);       // official albedo minus the LEFT painted crease line
            matCrease = SkinWith("crease_D", "lab_crease", true); matCreaseSoft = SkinWith("crease_Ds", "lab_crease_soft", true);
        }

        static Material SkinWith(string png, string name, bool clamp)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave }; tex.LoadImage(File.ReadAllBytes($"{Out}/{png}.png"));
            var src = orig[0].GetTexture("_BaseMap"); tex.wrapMode = clamp ? TextureWrapMode.Clamp : src.wrapMode; tex.filterMode = src.filterMode; tex.anisoLevel = src.anisoLevel;
            var m = new Material(orig[0]) { name = name }; m.SetTexture("_BaseMap", tex); if (clamp) { if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); } return m;
        }

        const float DeltaScale = 10f;
        internal static Mesh BuildD(string bin, StringBuilder info)
        {
            var C = V.C; int N0 = C.vertexCount; var verts = C.vertices.ToList(); var nrm = C.normals.ToList(); var tan = C.tangents.ToList(); var uv = C.uv.ToList(); var col = C.colors.ToList(); var bw = C.boneWeights.ToList(); bool hasCol = col.Count == N0;
            int K = C.blendShapeCount; var names = new string[K]; var wts = new float[K]; var dv = new Vector3[K][]; var dn = new Vector3[K][]; var dt = new Vector3[K][];
            for (int k = 0; k < K; k++) { names[k] = C.GetBlendShapeName(k); wts[k] = C.GetBlendShapeFrameWeight(k, 0); dv[k] = new Vector3[N0]; dn[k] = new Vector3[N0]; dt[k] = new Vector3[N0]; C.GetBlendShapeFrameVertices(k, 0, dv[k], dn[k], dt[k]); }
            int kb = Array.IndexOf(names, "Blink"), kl = Array.IndexOf(names, "Blink_L");
            var sk = new SuiyueEyeLabE11Diag.Skin(body, C);

            var skinTargets = new List<(int u, Vector3 p, Vector3 n)>(); var rib = new List<(Vector3 p0, Vector3 p1, int a, int b, float f)>(); var ribTris = new List<int>();
            var crease = new List<(Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1, int a, Vector2 uv)>(); var creaseTris = new List<int>();
            using (var r = new BinaryReader(File.OpenRead($"{Out}/{bin}.bin")))
            {
                Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                int n = r.ReadInt32(); for (int i = 0; i < n; i++) { int u = r.ReadInt32(); var p = V3(); var nn = V3(); skinTargets.Add((u, p, nn)); }
                n = r.ReadInt32(); for (int i = 0; i < n; i++) { var a = V3(); var b = V3(); int ia = r.ReadInt32(), ib = r.ReadInt32(); rib.Add((a, b, ia, ib, r.ReadSingle())); }
                n = r.ReadInt32(); for (int i = 0; i < n * 3; i++) ribTris.Add(r.ReadInt32());
                n = r.ReadInt32(); for (int i = 0; i < n; i++) { var a = V3(); var b = V3(); var na = V3(); var nb = V3(); int ia = r.ReadInt32(); crease.Add((a, b, na, nb, ia, new Vector2(r.ReadSingle(), r.ReadSingle()))); }
                n = r.ReadInt32(); for (int i = 0; i < n * 3; i++) creaseTris.Add(r.ReadInt32());
            }
            float maxMove = 0; int nrmN = 0;
            foreach (var (u, p, n) in skinTargets)
            {
                var inv = sk.Blend(u).inverse; var d = inv.MultiplyPoint3x4(p) - verts[u]; var diff = d - dv[kb][u];
                maxMove = Mathf.Max(maxMove, diff.magnitude);
                dv[kl][u] += diff; dv[kb][u] = d;
                var nl = inv.MultiplyVector(n).normalized; var ddn = nl - nrm[u].normalized; if (ddn.magnitude > 0.01f) { dn[kb][u] = ddn; dn[kl][u] = ddn; nrmN++; }
            }
            info.AppendLine($"[{bin}] upper-lid vertices retargeted {skinTargets.Count} (max change vs C {maxMove * 1e5f:F2} mm), with Blink normal deltas {nrmN}");

            // static eyeball (identical to E1.0-B1)
            var t0 = C.GetTriangles(0); var t1 = C.GetTriangles(1);
            var le = new HashSet<int>(t1.Where(u => verts[u].x < 0)); var ball = new List<int>(); var rest = new List<int>(); var ballMap = new Dictionary<int, int>(); var newDelta = new List<Vector3[]>(); var newN = new Dictionary<int, Vector3>(); var zero = new Vector3[K];
            int Add(int src, Vector3 pos, Vector3 n, Vector3[] deltas) { verts.Add(pos); nrm.Add(n); tan.Add(tan[src]); uv.Add(uv[src]); if (hasCol) col.Add(col[src]); bw.Add(bw[src]); newDelta.Add(deltas); return verts.Count - 1; }
            for (int i = 0; i < t1.Length; i += 3)
            {
                if (!(le.Contains(t1[i]) && le.Contains(t1[i + 1]) && le.Contains(t1[i + 2]))) { rest.Add(t1[i]); rest.Add(t1[i + 1]); rest.Add(t1[i + 2]); continue; }
                for (int e = 0; e < 3; e++) { int u = t1[i + e]; if (!ballMap.ContainsKey(u)) ballMap[u] = Add(u, verts[u], nrm[u], zero); ball.Add(ballMap[u]); }
            }
            // static backing: rest-pose copy of the corner skin, 1.2 mm behind, closes the see-through slivers the static eyeball leaves (holes.py)
            var backing = new List<int>(); var backMap = new Dictionary<int, int>();
            using (var r = new BinaryReader(File.OpenRead(Out + "/backing.bin")))
            {
                int n = r.ReadInt32() * 3;
                for (int i = 0; i < n; i++) { int u = r.ReadInt32(); if (!backMap.ContainsKey(u)) backMap[u] = Add(u, verts[u] + sk.Blend(u).inverse.MultiplyVector(new Vector3(0, 0, -0.0012f)), nrm[u], zero); backing.Add(backMap[u]); }
            }
            info.AppendLine($"[{bin}] backing patch {backMap.Count} verts, {backing.Count / 3} tris");
            // lash ribbon
            int first = verts.Count; var band = new List<int>();
            // other expressions: each column moves rigidly with a SMOOTHED copy of the lid-edge motion (per-vertex anchoring tore the ribbon under
            // Eye_Wide), pushed forward a little where that key moves the lid so lid faces cannot cut through it
            int M = rib.Count / 3; var colD = new Vector3[K][];
            for (int k = 0; k < K; k++)
            {
                var d = new Vector3[M];
                for (int i = 0; i < M; i++) { var (_, _, ia, ib, f) = rib[2 * M + i]; d[i] = sk.Blend(ia).MultiplyVector(Vector3.Lerp(dv[k][ia], dv[k][ib], f)); }   // world metres
                var z = d.Select(v => v.z).ToArray();
                for (int pass = 0; pass < 40; pass++) { var s2 = (Vector3[])d.Clone(); for (int i = 1; i < M - 1; i++) s2[i] = 0.25f * d[i - 1] + 0.5f * d[i] + 0.25f * d[i + 1]; d = s2; }
                for (int i = 0; i < M; i++) { float zm = d[i].z; for (int j = Mathf.Max(0, i - 6); j <= Mathf.Min(M - 1, i + 6); j++) zm = Mathf.Max(zm, z[j]); d[i].z = zm + Mathf.Min(d[i].magnitude * 0.35f, 0.0012f); }
                colD[k] = d;
            }
            for (int r = 0; r < rib.Count; r++)
            {
                var (p0, p1, ia, ib, f) = rib[r];
                var inv = sk.Blend(ia).inverse; var v0 = inv.MultiplyPoint3x4(p0); var closed = inv.MultiplyPoint3x4(p1) - v0;
                var arr = new Vector3[K]; for (int k = 0; k < K; k++) arr[k] = k == kb || k == kl ? closed : inv.MultiplyVector(colD[k][r % M]);
                Add(ia, v0, inv.MultiplyVector(Vector3.forward).normalized, arr);
            }
            foreach (var i in ribTris) band.Add(first + i);
            // crease strip
            int cfirst = verts.Count; var fold = new List<int>();
            // same treatment as the lash for the other expressions: one smoothed motion per column
            const int CR = 5; int CM = crease.Count / CR; var cD = new Vector3[K][];
            for (int k = 0; k < K; k++)
            {
                var d = new Vector3[CM]; for (int i = 0; i < CM; i++) { int ia = crease[2 * CM + i].a; d[i] = sk.Blend(ia).MultiplyVector(dv[k][ia]); }
                var z = d.Select(v => v.z).ToArray();
                for (int pass = 0; pass < 30; pass++) { var s2 = (Vector3[])d.Clone(); for (int i = 1; i < CM - 1; i++) s2[i] = 0.25f * d[i - 1] + 0.5f * d[i] + 0.25f * d[i + 1]; d = s2; }
                for (int i = 0; i < CM; i++) { float zm = d[i].z; for (int j = Mathf.Max(0, i - 4); j <= Mathf.Min(CM - 1, i + 4); j++) zm = Mathf.Max(zm, z[j]); d[i].z = zm + Mathf.Min(d[i].magnitude * 0.35f, 0.0012f); }
                cD[k] = d;
            }
            for (int r = 0; r < crease.Count; r++)
            {
                var (p0, p1, n0, n1, ia, cu) = crease[r];
                var inv = sk.Blend(ia).inverse; var v0 = inv.MultiplyPoint3x4(p0); var closed = inv.MultiplyPoint3x4(p1) - v0; var ln = inv.MultiplyVector(n0).normalized;
                var arr = new Vector3[K]; for (int k = 0; k < K; k++) arr[k] = k == kb || k == kl ? closed : inv.MultiplyVector(cD[k][r % CM]);
                int id = Add(ia, v0, ln, arr); uv[id] = cu; newN[id] = inv.MultiplyVector(n1).normalized - ln;
            }
            foreach (var i in creaseTris) fold.Add(cfirst + i);

            var m = UnityEngine.Object.Instantiate(C); m.hideFlags = HideFlags.HideAndDontSave; m.name = "Suiyue_Body_E11_" + bin; m.ClearBlendShapes();
            m.SetVertices(verts); m.SetNormals(nrm); m.SetTangents(tan); m.SetUVs(0, uv); if (hasCol) m.SetColors(col); m.boneWeights = bw.ToArray();
            m.subMeshCount = 6; m.SetTriangles(t0, 0); m.SetTriangles(rest, 1); m.SetTriangles(ball, 2); m.SetTriangles(band, 3); m.SetTriangles(backing, 4); m.SetTriangles(fold, 5);
            int NN = verts.Count;
            for (int k = 0; k < K; k++)
            {
                var v2 = new Vector3[NN]; var n2 = new Vector3[NN]; var t2 = new Vector3[NN]; Array.Copy(dv[k], v2, N0); Array.Copy(dn[k], n2, N0); Array.Copy(dt[k], t2, N0);
                for (int i = 0; i < newDelta.Count; i++) v2[N0 + i] = newDelta[i][k];
                if (k == kb || k == kl) foreach (var kv in newN) n2[kv.Key] = kv.Value;
                // Unity silently drops deltas below 1e-5 mesh units (= 1 mm on this x100 mesh), which tore the new strips; scaling deltas AND
                // frame weight by the same factor gives the identical pose at every weight and keeps the small motions
                for (int i = 0; i < NN; i++) { v2[i] *= DeltaScale; n2[i] *= DeltaScale; t2[i] *= DeltaScale; }
                m.AddBlendShapeFrame(names[k], wts[k] * DeltaScale, v2, n2, t2);
            }
            m.RecalculateBounds(); return m;
        }

        internal class Kind { public bool lab; public string name; public Mesh mesh; public Material[] mats, color; public int[] gazeSlots; }
        internal static List<Kind> Kinds(params string[] wanted)
        {
            var f = (Func<Color, Material>)SuiyueEyeLabAnatomy.Flat; Material backF = f(new Color(.85f, .15f, .6f)), skinF = f(new Color(.62f, .6f, .62f)), other = f(new Color(.35f, .35f, .4f)), ball = f(new Color(.1f, .75f, .25f)), bandF = f(new Color(1f, .55f, .05f));
            if (bandF.HasProperty("_Cull")) bandF.SetFloat("_Cull", 0f);
            var info = new StringBuilder(); var list = new List<Kind>();
            foreach (var w in wanted)
            {
                if (w == "A" || w == "C") list.Add(new Kind { name = w, mesh = w == "A" ? V.A : V.C, mats = orig, color = new[] { skinF, ball }, gazeSlots = new[] { 1 } });
                else if (w == "B1") list.Add(new Kind { name = w, mesh = SuiyueEyeLabProto.Build("B1", Vector2.zero, info), mats = SuiyueEyeLabProto.B1Mats(false), color = SuiyueEyeLabProto.B1Mats(true), gazeSlots = new[] { 1, 2 } });
                else
                {
                    bool soft = w == "Ds";
                    list.Add(new Kind { name = w, mesh = BuildD(soft ? "D" : w, info), mats = new[] { matSkinClean, orig[1], matBall, matBand, matSkinClean, soft ? matCreaseSoft : matCrease }, color = new[] { skinF, other, ball, bandF, backF, f(new Color(.1f, .8f, .9f)) }, gazeSlots = new[] { 1, 2 } });
                }
            }
            Log(info.ToString()); return list;
        }

        static SkinnedMeshRenderer hairR; static Mesh hairOrig, hairLab;
        static void UseHair(bool lab)
        {
            if (hairR == null)
            {
                hairR = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair"); hairOrig = hairR.sharedMesh;
                var v = hairOrig.vertices; var bad = new[] { v[205377], v[205378], v[205379] };
                var isBad = v.Select(p => bad.Any(b => (p - b).sqrMagnitude < 1e-14f)).ToArray();
                // the sliver is a few faces: take the faces touching those three positions, but only small ones (the long strand faces nearby stay)
                var tr = hairOrig.triangles; var hs = new SuiyueEyeLabE11Diag.Skin(hairR, hairOrig); hs.Pose(Enumerable.Range(0, v.Length).ToArray(), new (string, float)[0], out var w, out _);
                var centre = (w[205377] + w[205378] + w[205379]) / 3f;
                var keep = new List<int>(); for (int i = 0; i < tr.Length; i += 3) { bool touch = isBad[tr[i]] || isBad[tr[i + 1]] || isBad[tr[i + 2]]; bool small = (w[tr[i]] - centre).magnitude < 0.012f && (w[tr[i + 1]] - centre).magnitude < 0.012f && (w[tr[i + 2]] - centre).magnitude < 0.012f; if (!(touch && small)) { keep.Add(tr[i]); keep.Add(tr[i + 1]); keep.Add(tr[i + 2]); } }
                hairLab = UnityEngine.Object.Instantiate(hairOrig); hairLab.hideFlags = HideFlags.HideAndDontSave; hairLab.name = "Suiyue_Hair_E11"; hairLab.triangles = keep.ToArray();
                Log($"lab hair copy: removed {(tr.Length - keep.Count) / 3} sliver triangle(s) around hair triangle 283222");
            }
            hairR.sharedMesh = lab ? hairLab : hairOrig;
        }

        internal static void Use(Kind k, bool color, float gaze)
        {
            UseHair(k.lab || k.name.StartsWith("D"));
            body.sharedMesh = k.mesh; body.sharedMaterials = color ? k.color : k.mats;
            for (int i = 0; i < body.sharedMaterials.Length; i++) body.SetPropertyBlock(null, i);
            if (color) return;
            var pb = new MaterialPropertyBlock(); pb.SetVector("_GazeR", new Vector4(gaze * 0.01078f, 0, 0, 0)); pb.SetVector("_GazeL", new Vector4(gaze * 0.01004f, 0, 0, 0));
            foreach (var i in k.gazeSlots) body.SetPropertyBlock(pb, i);
        }

        // yaw > 0 looks from the outer side of the LEFT eye (camera towards world -x); pitch > 0 looks from above
        internal static void View(string name)
        {
            var cam = SuiyueEyeLabAnatomy.cam; var t = new Vector3(-0.050f, 1.546f, 0.085f); float d = 0.5f, fov = 8f, yaw = 0, pitch = 0;
            switch (name)
            {
                case "F": break; case "L45": yaw = 45; break; case "R45": yaw = -45; break; case "Side": yaw = 85; break; case "Top": pitch = 25; break; case "Bot": pitch = -25; break;
                case "CO": t = new Vector3(-0.064f, 1.556f, 0.085f); fov = 3.2f; break;   // outer corner close-up
                case "CI": t = new Vector3(-0.032f, 1.549f, 0.085f); fov = 3.2f; break;   // inner corner close-up
                case "Face": t = new Vector3(0, 1.535f, 0.07f); d = 0.6f; fov = 20f; break;
                case "Talk": t = new Vector3(0, 1.45f, 0.05f); d = 1.25f; fov = 30f; break;   // head and shoulders, dialogue framing
            }
            var dir = Quaternion.Euler(-pitch, -yaw, 0) * Vector3.forward;
            cam.transform.position = t + dir * d; cam.transform.LookAt(t); cam.fieldOfView = fov;
        }

        static void Shot(string file, int w = 480, int h = 480) => SuiyueEyeLabAnatomy.Shot($"{Shots}/{file}.png", w, h);
        static void Pose(params (string, float)[] p) => SuiyueEyeLabAnatomy.Pose(p);
        static float Smooth(float t) => Mathf.SmoothStep(0, 100, t);

        /// <summary>Quick look used while tuning: band width variants.</summary>
        public static void RunTune()
        {
            Init();
            foreach (var k in Kinds("C", "B1", "Dn", "D", "Dw", "Ds"))
            {
                Use(k, false, 0);
                foreach (var v in new[] { "F", "L45", "Talk" }) foreach (var w in new[] { 0f, 50f, 90f, 100f }) { View(v); Pose(("Blink", w)); if (v == "Talk") Shot($"t_{k.name}_{v}_{w:0}", 960, 540); else Shot($"t_{k.name}_{v}_{w:0}"); }
            }
            File.WriteAllText(Out + "/tune.txt", R.ToString()); Debug.Log("[B3] E11 tune done"); EditorApplication.Exit(0);
        }

        /// <summary>Corner close-ups for cleanup work; "noHair" hides every renderer except the body to tell skin holes from hair pieces.</summary>
        public static void RunClose()
        {
            Init();
            var others = body.transform.root.GetComponentsInChildren<Renderer>(true).Where(r => r != body && r.enabled && r.gameObject.activeInHierarchy).ToArray();
            Log("other renderers: " + string.Join(", ", others.Select(r => r.name)));
            foreach (var k in Kinds("A", "D"))
            {
                foreach (var v in new[] { "CO", "CI" }) foreach (var w in new[] { 0f, 25f, 50f, 90f, 100f })
                {
                    View(v); Pose(("Blink", w));
                    Use(k, false, 0); Shot($"x_{k.name}_{v}_{w:0}", 700, 700);
                    Use(k, true, 0); Shot($"xp_{k.name}_{v}_{w:0}", 700, 700);
                    if (w == 0f) { foreach (var r in others) r.enabled = false; Use(k, false, 0); Shot($"xn_{k.name}_{v}", 700, 700); foreach (var r in others) r.enabled = true; }
                }
            }
            // which hair triangles produce the sliver above the outer corner (pixel 389,175 of the 700 px CO view)
            View("CO"); Pose();
            var hair = (SkinnedMeshRenderer)others.First(r => r.name == "Suiyue_Hair"); var hm = hair.sharedMesh; var cam = SuiyueEyeLabAnatomy.cam;
            var hs = new SuiyueEyeLabE11Diag.Skin(hair, hm); hs.Pose(Enumerable.Range(0, hm.vertexCount).ToArray(), new (string, float)[0], out var hw, out _);
            cam.aspect = 1f; var scr = hw.Select(q => { var v = cam.WorldToViewportPoint(q); return new Vector3(v.x * 700f, (1f - v.y) * 700f, v.z); }).ToArray(); cam.ResetAspect();
            var ht = hm.triangles; var target = new Vector2(389, 175); float Cr(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
            var weld = new Dictionary<Vector3Int, int>(); var par = Enumerable.Range(0, hm.vertexCount).ToArray(); int Find(int x) { while (par[x] != x) x = par[x] = par[par[x]]; return x; }
            var hv = hm.vertices; for (int u = 0; u < hv.Length; u++) { var key = Vector3Int.RoundToInt(hv[u] * 1e7f); if (weld.TryGetValue(key, out var o)) par[Find(u)] = Find(o); else weld[key] = u; }
            for (int i = 0; i < ht.Length; i += 3) { par[Find(ht[i + 1])] = Find(ht[i]); par[Find(ht[i + 2])] = Find(ht[i]); }
            Log($"hair mesh: {hm.vertexCount} verts, {ht.Length / 3} tris, submeshes {hm.subMeshCount}, blendshapes {hm.blendShapeCount}, lossyScale {hair.transform.lossyScale.x}");
            for (int i = 0; i < ht.Length; i += 3)
            {
                Vector2 a = scr[ht[i]], b = scr[ht[i + 1]], c = scr[ht[i + 2]]; float d1 = Cr(b - a, target - a), d2 = Cr(c - b, target - b), d3 = Cr(a - c, target - c);
                if (!((d1 >= 0 && d2 >= 0 && d3 >= 0) || (d1 <= 0 && d2 <= 0 && d3 <= 0))) continue;
                int root = Find(ht[i]); var comp = Enumerable.Range(0, hm.vertexCount).Where(u => Find(u) == root).ToArray();
                var mn = comp.Aggregate(Vector3.one * 1e9f, (m, u) => Vector3.Min(m, hw[u])); var mx = comp.Aggregate(Vector3.one * -1e9f, (m, u) => Vector3.Max(m, hw[u]));
                Log($"  hit tri {i / 3} depth {(scr[ht[i]].z + scr[ht[i + 1]].z + scr[ht[i + 2]].z) / 3f:F4} verts {ht[i]},{ht[i + 1]},{ht[i + 2]} world {hw[ht[i]]:F4} {hw[ht[i + 1]]:F4} {hw[ht[i + 2]]:F4}; piece: {comp.Length} verts, bounds {mn:F3}..{mx:F3}");
            }
            foreach (var k in Kinds("D", "C"))
            {
                View("F"); Pose(("Eye_Wide", 85f)); Use(k, true, 0); Shot($"w_{k.name}_part", 900, 900); Use(k, false, 0); Shot($"w_{k.name}_game", 900, 900);
            }
            File.WriteAllText(Out + "/close.txt", R.ToString()); Debug.Log("[B3] E11 close done"); EditorApplication.Exit(0);
        }

        public static void Run()
        {
            Init();
            var kinds = Kinds("A", "C", "B1", "D", "Ds");
            var weights = new[] { 0f, 25f, 50f, 75f, 85f, 90f, 95f, 100f };
            var combos = new (string n, (string, float)[] p)[] {
                ("Wide85", new[] { ("Eye_Wide", 85f) }), ("Wide85_B50", new[] { ("Eye_Wide", 85f), ("Blink", 50f) }), ("Wide85_B90", new[] { ("Eye_Wide", 85f), ("Blink", 90f) }), ("Wide85_B100", new[] { ("Eye_Wide", 85f), ("Blink", 100f) }),
                ("Smile44_B50", new[] { ("Eye_Smile", 44f), ("Blink", 50f) }), ("Smile44_B100", new[] { ("Eye_Smile", 44f), ("Blink", 100f) }),
                ("MouthA80_B50", new[] { ("Mouth_A", 80f), ("Blink", 50f) }), ("MouthA80_B100", new[] { ("Mouth_A", 80f), ("Blink", 100f) }), ("MouthA80", new[] { ("Mouth_A", 80f) }) };
            foreach (var k in kinds)
            {
                Use(k, false, 0);
                foreach (var v in new[] { "F", "L45", "R45", "Side", "Top", "Bot" }) foreach (var w in weights) { View(v); Pose(("Blink", w)); Shot($"n_{k.name}_{v}_{w:0}"); }
                foreach (var v in new[] { "Face", "Talk" }) foreach (var w in new[] { 0f, 50f, 90f, 100f }) { View(v); Pose(("Blink", w)); Shot($"n_{k.name}_{v}_{w:0}", v == "Talk" ? 1280 : 720, 720); }
                foreach (var g in new[] { -4.5f, 4.5f }) { Use(k, false, g); foreach (var v in new[] { "F", "L45" }) foreach (var w in new[] { 0f, 50f, 90f, 100f }) { View(v); Pose(("Blink", w)); Shot($"g{(g < 0 ? "m" : "p")}_{k.name}_{v}_{w:0}"); } }
                Use(k, false, 0);
                foreach (var c in combos) foreach (var v in new[] { "F", "L45" }) { View(v); Pose(c.p); Shot($"c_{k.name}_{v}_{c.n}"); }
                // blink animations: normal speed (0.14 s, 60 fps) and slow (full cycle, 32 steps)
                for (int i = 0; i <= 9; i++) foreach (var v in new[] { "F", "Talk" }) { float t = i / 60f, dur = 0.14f, half = dur * 0.45f; float w = t <= half ? Smooth(t / half) : t <= dur ? Smooth(1 - (t - half) / (dur - half)) : 0f; View(v); Pose(("Blink", w)); if (v == "Talk") Shot($"an_{k.name}_{v}_{i:00}", 640, 360); else Shot($"an_{k.name}_{v}_{i:00}", 360, 360); }
                for (int i = 0; i <= 32; i++) foreach (var v in new[] { "F", "L45" }) { float s = i / 16f; if (s > 1) s = 2 - s; View(v); Pose(("Blink", Smooth(s))); Shot($"as_{k.name}_{v}_{i:00}", 360, 360); }
                Use(k, true, 0);
                foreach (var v in new[] { "F", "L45" }) foreach (var w in weights) { View(v); Pose(("Blink", w)); Shot($"p_{k.name}_{v}_{w:0}"); }
                foreach (var c in combos) { View("F"); Pose(c.p); Shot($"p_{k.name}_F_{c.n}"); }
                Log($"{k.name} renders done");
            }
            Protection(kinds.First(k => k.name == "D").mesh);
            Dump("C", V.C); Dump("B1", kinds.First(k => k.name == "B1").mesh); Dump("D", kinds.First(k => k.name == "D").mesh);
            File.WriteAllText(Out + "/run.txt", R.ToString()); Debug.Log("[B3] E11 run done"); EditorApplication.Exit(0);
        }

        // what changed in D relative to C / official on the shared (original) vertices
        internal static void Protection(Mesh D)
        {
            var A = V.A; var C = V.C; int N = C.vertexCount; var vD = D.vertices; var vA = A.vertices; var nD = D.normals; var nA = A.normals;
            bool same = true; for (int u = 0; u < N; u++) if (vD[u] != vA[u] || nD[u] != nA[u]) { same = false; break; }
            Log($"protection: rest positions and normals of all {N} original vertices identical to official: {same}; skin triangles identical: {D.GetTriangles(0).SequenceEqual(A.GetTriangles(0))}");
            var sk = new SuiyueEyeLabE11Diag.Skin(body, C); var all = Enumerable.Range(0, N).ToArray(); sk.Pose(all, new (string, float)[0], out var w, out _);
            var a = new Vector3[D.vertexCount]; var b = new Vector3[D.vertexCount]; var c = new Vector3[D.vertexCount]; var x = new Vector3[N]; var y = new Vector3[N]; var z = new Vector3[N];
            for (int k = 0; k < C.blendShapeCount; k++)
            {
                D.GetBlendShapeFrameVertices(k, 0, a, b, c); C.GetBlendShapeFrameVertices(k, 0, x, y, z); float sc = C.GetBlendShapeFrameWeight(k, 0) / D.GetBlendShapeFrameWeight(k, 0); for (int u = 0; u < a.Length; u++) { a[u] *= sc; b[u] *= sc; }
                var diff = Enumerable.Range(0, N).Where(u => (a[u] - x[u]).magnitude > 2e-8f || (b[u] - y[u]).magnitude > 1e-4f).ToArray(); if (diff.Length == 0) continue;
                Log($"  key {D.GetBlendShapeName(k)}: {diff.Length} original vertices differ from C; world x {diff.Min(u => w[u].x):F3}..{diff.Max(u => w[u].x):F3}, y {diff.Min(u => w[u].y):F3}..{diff.Max(u => w[u].y):F3}; on the right side (x>0): {diff.Count(u => w[u].x > 0)}, in the lip band (y<1.52): {diff.Count(u => w[u].y < 1.52f)}");
            }
            // Blink = Blink_L + Blink_R
            var l = new Vector3[D.vertexCount]; var r = new Vector3[D.vertexCount];
            D.GetBlendShapeFrameVertices(D.GetBlendShapeIndex("Blink"), 0, a, b, c); D.GetBlendShapeFrameVertices(D.GetBlendShapeIndex("Blink_L"), 0, l, b, c); D.GetBlendShapeFrameVertices(D.GetBlendShapeIndex("Blink_R"), 0, r, b, c);
            float res = 0; for (int u = 0; u < N; u++) res = Mathf.Max(res, (a[u] - l[u] - r[u]).magnitude);
            C.GetBlendShapeFrameVertices(C.GetBlendShapeIndex("Blink"), 0, x, y, z); var lc = new Vector3[N]; var rc = new Vector3[N]; C.GetBlendShapeFrameVertices(C.GetBlendShapeIndex("Blink_L"), 0, lc, y, z); C.GetBlendShapeFrameVertices(C.GetBlendShapeIndex("Blink_R"), 0, rc, y, z);
            float resC = 0; for (int u = 0; u < N; u++) resC = Mathf.Max(resC, (x[u] - lc[u] - rc[u]).magnitude);
            Log($"  max |Blink - (Blink_L + Blink_R)|: D {res / DeltaScale * 1e5f:F4} mm, C {resC * 1e5f:F4} mm");
        }

        // posed world positions around the left eye, for the intersection analysis
        internal static void Dump(string name, Mesh mesh)
        {
            var sk = new SuiyueEyeLabE11Diag.Skin(body, mesh); var all = Enumerable.Range(0, mesh.vertexCount).ToArray(); sk.Pose(all, new (string, float)[0], out var w0, out _);
            var ec = new Vector3(-0.0481f, 1.5451f, 0.0595f);
            var tris = new List<int[]>(); for (int s = 0; s < mesh.subMeshCount; s++) { var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) if ((w0[t[i]] - ec).magnitude < 0.045f && (w0[t[i + 1]] - ec).magnitude < 0.045f && (w0[t[i + 2]] - ec).magnitude < 0.045f) tris.Add(new[] { t[i], t[i + 1], t[i + 2], s }); }
            var ids = tris.SelectMany(t => new[] { t[0], t[1], t[2] }).Distinct().ToArray(); var map = new Dictionary<int, int>(); for (int i = 0; i < ids.Length; i++) map[ids[i]] = i;
            var states = new List<(string, (string, float)[])>(); for (int p = 0; p <= 100; p += 5) states.Add(("B" + p, p == 0 ? new (string, float)[0] : new[] { ("Blink", (float)p) }));
            states.Add(("Wide85_B100", new[] { ("Eye_Wide", 85f), ("Blink", 100f) })); states.Add(("Smile44_B100", new[] { ("Eye_Smile", 44f), ("Blink", 100f) })); states.Add(("MouthA80_B100", new[] { ("Mouth_A", 80f), ("Blink", 100f) }));
            using (var bw = new BinaryWriter(File.Create($"{Out}/geo_{name}.bin")))
            {
                bw.Write(ids.Length); foreach (var u in ids) bw.Write(u);
                bw.Write(tris.Count); foreach (var t in tris) { bw.Write(map[t[0]]); bw.Write(map[t[1]]); bw.Write(map[t[2]]); bw.Write(t[3]); }
                bw.Write(states.Count);
                foreach (var (n, p) in states) { sk.Pose(ids, p, out var pos, out _); bw.Write(n); foreach (var q in pos) { bw.Write(q.x); bw.Write(q.y); bw.Write(q.z); } }
            }
        }
    }
}

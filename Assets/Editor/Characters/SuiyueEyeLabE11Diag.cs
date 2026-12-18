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
    /// EyeLab E1.1-A: read-only isolation of the wavy lid crease on the character's LEFT eye (mesh C = E0.4-B2-A, built in memory).
    /// Skins the left-eye region on the CPU into static world-space meshes (exactly what the SkinnedMeshRenderer draws) and renders it
    /// as albedo / clay with the normals Unity really uses (rest normals, blendshape normals are not imported) / clay with geometric normals /
    /// flat / normal colours / skin pieces / single layers. Also dumps positions for section plots. Writes only to Library/E11.
    /// </summary>
    public static class SuiyueEyeLabE11Diag
    {
        const string Out = "Library/E11";
        static readonly StringBuilder R = new StringBuilder(); static void Log(string s) { R.AppendLine(s); Debug.Log("[B3] " + s); }

        internal class Skin
        {
            public Vector3[] v; public Vector3[] n; public BoneWeight[] bw; public Matrix4x4[] M; public Mesh mesh;
            public Skin(SkinnedMeshRenderer r, Mesh m)
            {
                mesh = m; v = m.vertices; n = m.normals; bw = m.boneWeights; var bones = r.bones; var bp = m.bindposes;
                M = new Matrix4x4[bones.Length]; for (int i = 0; i < bones.Length; i++) M[i] = bones[i].localToWorldMatrix * bp[i];
            }
            public Matrix4x4 Blend(int u)
            {
                var w = bw[u]; var m = new Matrix4x4();
                for (int e = 0; e < 16; e++) m[e] = M[w.boneIndex0][e] * w.weight0 + M[w.boneIndex1][e] * w.weight1 + M[w.boneIndex2][e] * w.weight2 + M[w.boneIndex3][e] * w.weight3;
                return m;
            }
            public void Pose(int[] ids, (string, float)[] pose, out Vector3[] pos, out Vector3[] nrm)
            {
                var acc = new Vector3[v.Length]; var d = new Vector3[v.Length]; var dn = new Vector3[v.Length]; var dt = new Vector3[v.Length];
                foreach (var (name, weight) in pose) { int k = mesh.GetBlendShapeIndex(name); mesh.GetBlendShapeFrameVertices(k, 0, d, dn, dt); float f = weight / mesh.GetBlendShapeFrameWeight(k, 0); for (int u = 0; u < v.Length; u++) acc[u] += d[u] * f; }
                pos = new Vector3[ids.Length]; nrm = new Vector3[ids.Length];
                for (int i = 0; i < ids.Length; i++) { int u = ids[i]; var m = Blend(u); pos[i] = m.MultiplyPoint3x4(v[u] + acc[u]); nrm[i] = m.MultiplyVector(n[u]).normalized; }
            }
        }

        static Vector3 L;   // towards the key light
        static Color Clay(Vector3 n, Vector3 view) { if (Vector3.Dot(n, view) < 0) n = -n; float c = 0.30f + 0.62f * Mathf.Max(0, Vector3.Dot(n, L)) + 0.10f * Mathf.Max(0, Vector3.Dot(n, view)); return new Color(c, c, c); }
        static Color NCol(Vector3 n) { if (n.z < 0) n = -n; return new Color(n.x * 1.2f + 0.5f, n.y * 1.2f + 0.5f, n.z * 0.5f + 0.5f); }

        static GameObject Static(string name, Vector3[] p, Color[] c, Vector2[] uv, List<int>[] subs, Material[] mats)
        {
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = p; if (c != null) m.colors = c; if (uv != null) m.uv = uv; m.subMeshCount = subs.Length; for (int s = 0; s < subs.Length; s++) m.SetTriangles(subs[s], s); m.RecalculateBounds();
            var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = mats; return g;
        }

        public static void Run()
        {
            Directory.CreateDirectory(Out);
            var V = SuiyueB3Verify.Build(); SuiyueEyeLabAnatomy.Setup(); var body = SuiyueEyeLabAnatomy.body; var origMats = body.sharedMaterials; SuiyueEyeLabAnatomy.origMats = origMats;
            L = -(Quaternion.Euler(32f, 155f, 0f) * Vector3.forward);
            var A = V.A; var C = V.C; int N = C.vertexCount;
            var skA = new Skin(body, A); var skC = new Skin(body, C);

            // ---- 0. which eye, in which coordinates: vertices whose Blink delta differs between B (E0.2-B) and C
            var dC = new Vector3[N]; var dB = new Vector3[N]; var t_ = new Vector3[N]; var t2 = new Vector3[N]; int bi = C.GetBlendShapeIndex("Blink");
            C.GetBlendShapeFrameVertices(bi, 0, dC, t_, t2); V.B.GetBlendShapeFrameVertices(bi, 0, dB, t_, t2);
            var changed = Enumerable.Range(0, N).Where(u => dC[u] != dB[u]).ToArray();
            skC.Pose(changed, new (string, float)[0], out var cw, out _);
            var mean = Vector3.zero; foreach (var p in cw) mean += p; mean /= cw.Length;
            var local = C.vertices; var ml = Vector3.zero; foreach (var u in changed) ml += local[u]; ml /= changed.Length;
            var head = body.bones.FirstOrDefault(b => b.name.ToLower().Contains("head"));
            Log($"changed-by-B2A verts {changed.Length}: unity mesh-local mean x {ml.x * 1e5f:F1} mm, SKINNED WORLD mean {mean:F4} (min x {cw.Min(p => p.x):F4} max x {cw.Max(p => p.x):F4}); character forward = {(head ? "head bone '" + head.name + "' at " + head.position.ToString("F3") : "?")}; root forward {SuiyueEyeLabAnatomy.go.transform.forward}, root right {SuiyueEyeLabAnatomy.go.transform.right}");
            var bake = new Mesh(); body.sharedMesh = C; SuiyueEyeLabAnatomy.Pose(); body.BakeMesh(bake, true); var bv = bake.vertices;
            var mb = Vector3.zero; foreach (var u in changed) mb += body.transform.TransformPoint(bv[u]); mb /= changed.Length;
            Log($"cross-check BakeMesh+TransformPoint mean {mb:F4}; SMR transform lossyScale {body.transform.lossyScale}");

            // ---- 1. left-eye region
            var rest = new int[N]; for (int u = 0; u < N; u++) rest[u] = u;
            skC.Pose(rest, new (string, float)[0], out var wp0, out _);
            var tA = new[] { C.GetTriangles(0), C.GetTriangles(1) };
            var eyeV = new HashSet<int>(tA[1].Where(u => wp0[u].x < 0));
            var ec = Vector3.zero; foreach (var u in eyeV) ec += wp0[u]; ec /= eyeV.Count;
            Log($"left eye disc centre (world) {ec:F4}, verts {eyeV.Count}");
            var tris = new List<(int a, int b, int c, int sm)>();
            for (int s = 0; s < 2; s++) for (int i = 0; i < tA[s].Length; i += 3) { int a = tA[s][i], b = tA[s][i + 1], c = tA[s][i + 2]; if ((wp0[a] - ec).magnitude < 0.045f && (wp0[b] - ec).magnitude < 0.045f && (wp0[c] - ec).magnitude < 0.045f) tris.Add((a, b, c, s)); }
            var ids = tris.SelectMany(t => new[] { t.a, t.b, t.c }).Distinct().ToArray(); var map = new Dictionary<int, int>(); for (int i = 0; i < ids.Length; i++) map[ids[i]] = i;
            int B(int u) => V.uToB[u];
            bool Sheet((int a, int b, int c, int sm) t) => t.sm == 0 && V.sheet[B(t.a)] == 1 && V.sheet[B(t.b)] == 1 && V.sheet[B(t.c)] == 1;
            bool Margin((int a, int b, int c, int sm) t) => t.sm == 0 && !Sheet(t) && (V.s1[B(t.a)] == 1 || V.s1[B(t.b)] == 1 || V.s1[B(t.c)] == 1);
            var islB = File.ReadAllBytes(SuiyueB3Verify.Exp + "/isl.bin"); var islOf = ids.Select(u => BitConverter.ToInt32(islB, B(u) * 4)).ToArray();
            Log($"region tris {tris.Count} (sheet {tris.Count(Sheet)}, margin {tris.Count(Margin)}), verts {ids.Length}");
            Log("skin pieces in region (id:tris): " + string.Join(" ", tris.Where(t => t.sm == 0).GroupBy(t => islOf[map[t.a]]).OrderByDescending(g => g.Count()).Take(10).Select(g => $"{g.Key}:{g.Count()}")));

            var uvAll = C.uv; var uv = ids.Select(u => uvAll[u]).ToArray();
            var vcol = new Material(Shader.Find("Hidden/RR/E11VColor"));
            Material Unlit(Material src) { var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetTexture("_BaseMap", src.GetTexture("_BaseMap")); m.SetFloat("_Cull", 0f); return m; }
            var albedo = new[] { Unlit(origMats[0]), Unlit(origMats[1]) };
            var palette = new[] { new Color(.85f, .3f, .3f), new Color(.3f, .7f, .3f), new Color(.3f, .45f, .85f), new Color(.85f, .7f, .2f), new Color(.7f, .3f, .8f), new Color(.2f, .75f, .75f), new Color(.9f, .5f, .2f), new Color(.5f, .5f, .5f) };
            var pieceRank = tris.Where(t => t.sm == 0).GroupBy(t => islOf[map[t.a]]).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();

            var views = new (float yaw, string n)[] { (0, "F"), (45, "L45") };
            var poses = new (string mesh, float w)[] { ("A", 0), ("A", 50), ("A", 100), ("C", 0), ("C", 25), ("C", 50), ("C", 75), ("C", 90), ("C", 100) };
            body.enabled = false;
            var dump = new BinaryWriter(File.Create(Out + "/region.bin"));
            dump.Write(ids.Length); foreach (var u in ids) dump.Write(u); foreach (var i in islOf) dump.Write(i); foreach (var u in ids) { dump.Write(uvAll[u].x); dump.Write(uvAll[u].y); }
            dump.Write(tris.Count); foreach (var t in tris) { dump.Write(map[t.a]); dump.Write(map[t.b]); dump.Write(map[t.c]); dump.Write(t.sm == 1 ? 1 : Sheet(t) ? 2 : Margin(t) ? 3 : 0); }
            dump.Write(ec.x); dump.Write(ec.y); dump.Write(ec.z); dump.Write(poses.Length);

            foreach (var (mn, w) in poses)
            {
                var sk = mn == "A" ? skA : skC; sk.Pose(ids, w > 0 ? new[] { ("Blink", w) } : new (string, float)[0], out var pos, out var nR);
                // geometric normals, welded by position over skin pieces (skin only; eye patch separate)
                var cell = new Dictionary<(int, int, int, int), Vector3>(); (int, int, int, int) Key(int i, int sm) => (Mathf.RoundToInt(pos[i].x / 5e-5f), Mathf.RoundToInt(pos[i].y / 5e-5f), Mathf.RoundToInt(pos[i].z / 5e-5f), sm);
                var smOf = new int[ids.Length]; foreach (var t in tris) { smOf[map[t.a]] = t.sm; smOf[map[t.b]] = t.sm; smOf[map[t.c]] = t.sm; }
                foreach (var t in tris)
                {
                    int a = map[t.a], b = map[t.b], c = map[t.c]; var fn = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]) * 1e6f; if (Vector3.Dot(fn, nR[a] + nR[b] + nR[c]) < 0) fn = -fn;
                    foreach (var i in new[] { a, b, c }) { var k = Key(i, t.sm); cell[k] = cell.TryGetValue(k, out var s) ? s + fn : fn; }
                }
                var nG = new Vector3[ids.Length]; for (int i = 0; i < ids.Length; i++) nG[i] = cell.TryGetValue(Key(i, smOf[i]), out var s2) ? s2.normalized : nR[i];
                dump.Write(mn + w.ToString("0")); foreach (var p in pos) { dump.Write(p.x); dump.Write(p.y); dump.Write(p.z); } foreach (var p in nR) { dump.Write(p.x); dump.Write(p.y); dump.Write(p.z); } foreach (var p in nG) { dump.Write(p.x); dump.Write(p.y); dump.Write(p.z); }
                if (w == 25 || w == 75) continue;

                // game render (official shader, whole character)
                body.enabled = true; body.sharedMesh = mn == "A" ? A : C; body.sharedMaterials = origMats; SuiyueEyeLabAnatomy.Pose(("Blink", w));
                foreach (var v in views) { SuiyueEyeLabAnatomy.View("eye", v.yaw); SuiyueEyeLabAnatomy.Shot($"{Out}/d_{mn}{w:0}_game_{v.n}.png"); }
                body.enabled = false;
                var hidden = SuiyueEyeLabAnatomy.go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray(); foreach (var r in hidden) r.enabled = false;

                foreach (var v in views)
                {
                    SuiyueEyeLabAnatomy.View("eye", v.yaw); var cam = SuiyueEyeLabAnatomy.cam; var view = -cam.transform.forward;
                    void Shoot(string mode, GameObject g) { StaticShot($"{Out}/d_{mn}{w:0}_{mode}_{v.n}.png"); UnityEngine.Object.DestroyImmediate(g); }
                    List<int>[] Subs(Func<(int a, int b, int c, int sm), bool> keep) { var l = new[] { new List<int>(), new List<int>() }; foreach (var t in tris) if (keep(t)) { l[t.sm].Add(map[t.a]); l[t.sm].Add(map[t.b]); l[t.sm].Add(map[t.c]); } return l; }
                    var all = Subs(t => true);
                    Shoot("albedo", Static("a", pos, null, uv, all, albedo));
                    Shoot("clayRest", Static("r", pos, nR.Select(n => Clay(n, view)).ToArray(), null, all, new[] { vcol, vcol }));
                    Shoot("clayGeo", Static("g", pos, nG.Select(n => Clay(n, view)).ToArray(), null, all, new[] { vcol, vcol }));
                    Shoot("nrmRest", Static("nr", pos, nR.Select(NCol).ToArray(), null, all, new[] { vcol, vcol }));
                    Shoot("nrmGeo", Static("ng", pos, nG.Select(NCol).ToArray(), null, all, new[] { vcol, vcol }));
                    // flat + pieces: unwelded
                    var fp = new List<Vector3>(); var fc = new List<Color>(); var pc = new List<Color>(); var idx = new List<int>();
                    foreach (var t in tris)
                    {
                        int a = map[t.a], b = map[t.b], c = map[t.c]; var fn = (Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]) * 1e9f).normalized; var cl = Clay(fn, view);
                        var tint = t.sm == 1 ? new Color(.25f, .25f, .3f) : Sheet(t) ? new Color(1f, .15f, .15f) : palette[1 + pieceRank.IndexOf(islOf[a]) % 7];
                        foreach (var i in new[] { a, b, c }) { idx.Add(fp.Count); fp.Add(pos[i]); fc.Add(cl); pc.Add(tint * (0.45f + 0.55f * cl.r)); }
                    }
                    Shoot("flat", Static("f", fp.ToArray(), fc.ToArray(), null, new[] { idx }, new[] { vcol }));
                    Shoot("pieces", Static("p", fp.ToArray(), pc.ToArray(), null, new[] { idx }, new[] { vcol }));
                    var gc = nG.Select(n => Clay(n, view)).ToArray();
                    bool Upper((int a, int b, int c, int sm) t) => t.sm == 0 && !Sheet(t) && !Margin(t) && (wp0[t.a].y + wp0[t.b].y + wp0[t.c].y) / 3f > ec.y;
                    Shoot("onlySheet", Static("s", pos, gc, null, Subs(Sheet), new[] { vcol, vcol }));
                    Shoot("onlyUpper", Static("u", pos, gc, null, Subs(Upper), new[] { vcol, vcol }));
                    Shoot("onlyMargin", Static("m", pos, gc, null, Subs(Margin), new[] { vcol, vcol }));
                    Shoot("noSheet", Static("ns", pos, nR.Select(n => Clay(n, view)).ToArray(), null, Subs(t => !Sheet(t)), new[] { vcol, vcol }));
                    Shoot("noSheetAlbedo", Static("nsa", pos, null, uv, Subs(t => !Sheet(t)), albedo));
                }
                foreach (var r in hidden) r.enabled = true;
                Log($"{mn}{w:0} done");
            }
            dump.Close();
            File.WriteAllText(Out + "/diag.txt", R.ToString()); Debug.Log("[B3] E11 diag done"); EditorApplication.Exit(0);
        }

        static void StaticShot(string path, int w = 480, int h = 480)
        {
            var cam = SuiyueEyeLabAnatomy.cam;
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 }); var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o); var prev = RenderTexture.active; RenderTexture.active = o;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }
    }
}

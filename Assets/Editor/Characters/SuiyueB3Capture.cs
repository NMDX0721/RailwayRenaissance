using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>E0.4-B3 capture: real URP materials, same camera / light / pose for A (official), B (E0.2-B), C (E0.4-B2-A). Output Library/B3/shots, seq, combo, diag, overlay.</summary>
    public static class SuiyueB3Capture
    {
        static Camera cam; static GameObject go; static SkinnedMeshRenderer body; static SuiyueB3Verify.Variants V; static StringBuilder R = new StringBuilder();
        static readonly string[] Ver = { "A", "B", "C" };
        static Mesh M(string v) => v == "A" ? V.A : v == "B" ? V.B : V.C;
        static void Log(string s) { R.AppendLine(s); Debug.Log("[B3] " + s); }

        // ---------------------------------------------------------------- scene
        static void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f); RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1f; sun.color = new Color(1f, .96f, .9f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = .28f; fill.color = new Color(.84f, .9f, 1f); fill.transform.rotation = Quaternion.Euler(20f, -45f, 0f);
            go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueB3Verify.PrefabPath));
            body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body");
            var fc = go.GetComponentInChildren<SuiyueFaceController>(true); if (fc) fc.enabled = false;   // gaze at default (0,0), no auto blink: identical for all versions
            body.localBounds = new Bounds(body.localBounds.center, body.localBounds.size * 1.5f);
            cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.92f, .92f, .94f); cam.nearClipPlane = .05f; cam.farClipPlane = 50f;
        }

        static readonly Dictionary<string, (Vector3 t, float d, float fov)> Dist = new Dictionary<string, (Vector3, float, float)> {
            { "eye", (new Vector3(0.050f, 1.546f, 0.085f), 0.5f, 8f) }, { "head", (new Vector3(0, 1.53f, 0.07f), 0.6f, 20f) }, { "talk", (new Vector3(0, 1.50f, 0.07f), 1.2f, 28f) } };
        static void View(string dist, float yaw) { var (t, d, f) = Dist[dist]; cam.transform.position = t + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * d, 0, Mathf.Cos(yaw * Mathf.Deg2Rad) * d); cam.transform.LookAt(t); cam.fieldOfView = f; }
        static void Use(string v) { body.sharedMesh = M(v); for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0); }
        static void W(string n, float w) { int i = body.sharedMesh.GetBlendShapeIndex(n); if (i >= 0) body.SetBlendShapeWeight(i, w); }
        static void Pose(Dictionary<string, float> p) { for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0); foreach (var kv in p) W(kv.Key, kv.Value); }
        static Texture2D Grab(int w, int h)
        {
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 }); var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; Pend(); cam.Render(); Pend(); cam.Render(); Graphics.Blit(rt, o); var prev = RenderTexture.active; RenderTexture.active = o;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o); return t;
        }
        static Mesh pendMesh; static Material pendMat;
        static void Pend() { if (pendMesh != null) Graphics.DrawMesh(pendMesh, Matrix4x4.Scale(new Vector3(-1, 1, 1)), pendMat, 0, cam); }
        static void Shot(string path, int w = 640, int h = 640) { body.enabled = false; body.enabled = true; var t = Grab(w, h);   // toggle: forces re-skinning (weights changed within one frame are otherwise not applied)
             File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); }

        static float BlinkCurve(float t, float dur) { float half = dur * .45f; if (t <= half) return Mathf.SmoothStep(0, 100, t / half); if (t <= dur) return Mathf.SmoothStep(100, 0, (t - half) / (dur - half)); return 0; }

        // ---------------------------------------------------------------- overlay
        static Material matZ, matAll;
        static readonly Color[] ClsCol = { new Color(0, .3f, 1), new Color(1, .9f, 0), new Color(1, 0, 0), new Color(1, 0, 1), new Color(0, 1, .2f) };
        static Mesh BuildOverlay(string ver, int wpct)
        {
            var bk = new Mesh(); body.BakeMesh(bk, true); var bv = bk.vertices; int Nb = V.b2u.Length;
            string st = $"{ver}_{wpct}"; var tri = new int[File.ReadAllBytes($"{SuiyueB3Verify.Exp}/cls_{st}_tri.bin").Length / 4]; Buffer.BlockCopy(File.ReadAllBytes($"{SuiyueB3Verify.Exp}/cls_{st}_tri.bin"), 0, tri, 0, tri.Length * 4);
            var cls = File.ReadAllBytes($"{SuiyueB3Verify.Exp}/cls_{st}_cls.bin"); int n = tri.Length / 3; var vs = new List<Vector3>(); var cs = new List<Color>(); var ix = new List<int>();
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int u = V.b2u[tri[3 * i + k]]; vs.Add(u >= 0 ? bv[u] : Vector3.zero); cs.Add(ClsCol[(sbyte)cls[i]]); ix.Add(vs.Count - 1); }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(ix, 0); UnityEngine.Object.DestroyImmediate(bk); return m;
        }
        static void OverlayShot(string path, Mesh ov, bool depthTest)
        {
            if (matZ == null) { var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/Characters/B3Overlay.shader"); matZ = new Material(sh); matZ.SetFloat("_ZTestMode", 4); matAll = new Material(sh); matAll.SetFloat("_ZTestMode", 8); }
            var g = new GameObject("ov"); g.AddComponent<MeshFilter>().sharedMesh = ov; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = depthTest ? matZ : matAll; mr.shadowCastingMode = ShadowCastingMode.Off; g.transform.localScale = new Vector3(-100, 100, 100);
            Shot(path); UnityEngine.Object.DestroyImmediate(g);
        }

        // ---------------------------------------------------------------- diagnostics meshes
        static Mesh Partition(Mesh src, bool sheetOnlyHide)
        {
            var m = UnityEngine.Object.Instantiate(src); m.hideFlags = HideFlags.HideAndDontSave; var t0 = src.GetTriangles(0); var t1 = src.GetTriangles(1);
            var other = new List<int>(); var sheet = new List<int>(); var margin = new List<int>();
            for (int i = 0; i < t0.Length; i += 3)
            {
                int b0 = V.uToB[t0[i]], b1 = V.uToB[t0[i + 1]], b2 = V.uToB[t0[i + 2]];
                bool isSheet = V.sheet[b0] == 1 && V.sheet[b1] == 1 && V.sheet[b2] == 1; bool isMargin = V.s1[b0] == 1 || V.s1[b1] == 1 || V.s1[b2] == 1;
                var dst = isSheet ? sheet : isMargin ? margin : other; dst.Add(t0[i]); dst.Add(t0[i + 1]); dst.Add(t0[i + 2]);
            }
            if (sheetOnlyHide) { m.subMeshCount = 2; m.SetTriangles(other.Concat(margin).ToArray(), 0); m.SetTriangles(t1, 1); return m; }
            m.subMeshCount = 4; m.SetTriangles(other, 0); m.SetTriangles(t1, 1); m.SetTriangles(sheet, 2); m.SetTriangles(margin, 3); return m;
        }
        static Material Flat(Color c) { var mt = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mt.SetColor("_BaseColor", c); return mt; }

        // ---------------------------------------------------------------- integrity (unity side)
        static void Integrity()
        {
            Log("=== Unity-side integrity (A official vs B / C experimental meshes) ===");
            Func<Mesh, string> hv = m => string.Join("", new[] { m.vertices.Length.ToString() });
            foreach (var v in new[] { "B", "C" })
            {
                var a = V.A; var b = M(v);
                bool pos = a.vertices.SequenceEqual(b.vertices), uv = a.uv.SequenceEqual(b.uv), nrm = a.normals.SequenceEqual(b.normals), tri0 = a.GetTriangles(0).SequenceEqual(b.GetTriangles(0)), tri1 = a.GetTriangles(1).SequenceEqual(b.GetTriangles(1));
                bool bp = a.bindposes.SequenceEqual(b.bindposes), bw = a.boneWeights.SequenceEqual(b.boneWeights);
                Log($"{v}: vertices equal {pos}, normals equal {nrm}, uv0 equal {uv}, submesh0 tris equal {tri0}, submesh1 tris equal {tri1}, bindposes equal {bp}, boneweights equal {bw}, submeshes {b.subMeshCount}, vertexCount {b.vertexCount}");
                var sbd = new StringBuilder(); var dn = new Vector3[a.vertexCount]; var dt = new Vector3[a.vertexCount];
                for (int i = 0; i < a.blendShapeCount; i++)
                {
                    bool nm = a.GetBlendShapeName(i) == b.GetBlendShapeName(i) && a.GetBlendShapeFrameCount(i) == b.GetBlendShapeFrameCount(i) && a.GetBlendShapeFrameWeight(i, 0) == b.GetBlendShapeFrameWeight(i, 0);
                    var d1 = new Vector3[a.vertexCount]; var d2 = new Vector3[a.vertexCount]; a.GetBlendShapeFrameVertices(i, 0, d1, dn, dt); b.GetBlendShapeFrameVertices(i, 0, d2, dn, dt);
                    int diff = 0; float mx = 0; for (int u = 0; u < d1.Length; u++) { float m = (d1[u] - d2[u]).magnitude; if (m > 0) { diff++; mx = Mathf.Max(mx, m); } }
                    sbd.Append($"{a.GetBlendShapeName(i)}[{i}] name/frames/weight {(nm ? "same" : "DIFF")} verts-diff {diff} max {mx * 1e5f:F2}mm; ");
                }
                Log($"{v} blendshape vs A: " + sbd);
            }
        }
        static void LipCheck()
        {
            Log("=== Blink influence on the mouth region (unity, posed vertices, world space) ===");
            foreach (var v in Ver)
            {
                Use(v); var bk = new Mesh(); W("Blink", 0); body.BakeMesh(bk, true); var p0 = bk.vertices; W("Blink", 100); body.BakeMesh(bk, true); var p1 = bk.vertices; UnityEngine.Object.DestroyImmediate(bk);
                float mxLip = 0, mxAll = 0; int nLip = 0; for (int i = 0; i < p0.Length; i++) { var w0 = body.transform.TransformPoint(p0[i]); float d = (p1[i] - p0[i]).magnitude; mxAll = Mathf.Max(mxAll, d); if (w0.y < 1.50f && w0.y > 1.40f) { mxLip = Mathf.Max(mxLip, d); if (d > 1e-4f) nLip++; } }
                Log($"{v}: Blink 100 vs 0, max vertex displacement overall {mxAll * 1000:F2} mm, in mouth band y 1.40-1.50 m: {mxLip * 1000:F3} mm, vertices moving >0.1 mm there: {nLip}");
            }
        }

        static void DoOverlay()
        {
            string o = SuiyueB3Verify.Out;
            // overlay: depth-tested (what the Unity render really shows) and all-flagged, classes from Blender (v252_classify.py)
                foreach (var v in Ver) { Use(v); foreach (var wp in new[] { 90, 95, 100 }) { W("Blink", wp); var ov = BuildOverlay(v, wp); if (v == "C" && wp == 100) { var bb = ov.bounds; Debug.Log($"[B3] overlay local bounds center {bb.center:F4} size {bb.size:F4}; smr pos {body.transform.position:F3} scale {body.transform.lossyScale}; world center {body.transform.TransformPoint(bb.center):F3}; cam target {Dist["eye"].t}; verts {ov.vertexCount}; shader supported {matZ?.shader.isSupported}"); } foreach (var (vn, y) in new[] { ("F", 0f), ("L45", 45f), ("L80", 80f) }) { View("eye", y); OverlayShot($"{o}/overlay/{v}_{wp}_{vn}_depth.png", ov, true); OverlayShot($"{o}/overlay/{v}_{wp}_{vn}_all.png", ov, false); Shot($"{o}/overlay/{v}_{wp}_{vn}_plain.png"); } UnityEngine.Object.DestroyImmediate(ov); } }
        }
        /// <summary>Correction run (E1.0): the original "eye" preset framed the UNMODIFIED right eye (world +x). This frames the modified LEFT eye (world -x).</summary>
        public static void RunLeftEye()
        {
            string o = SuiyueB3Verify.Out + "/shotsL"; Directory.CreateDirectory(o); V = SuiyueB3Verify.Build(); Setup();
            var t = new Vector3(-0.050f, 1.546f, 0.085f);
            foreach (var v in Ver) { Use(v); foreach (var (yaw, n) in new[] { (0f, "F"), (-45f, "L45"), (-80f, "L80") }) foreach (var wb in new[] { 0f, 25f, 50f, 75f, 85f, 90f, 95f, 100f })
            { cam.transform.position = t + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * 0.5f, 0, Mathf.Cos(yaw * Mathf.Deg2Rad) * 0.5f); cam.transform.LookAt(t); cam.fieldOfView = 8f; Pose(new Dictionary<string, float> { { "Blink", wb } }); Shot($"{o}/{v}_{n}_{(int)wb}.png", 480, 480); } }
            Debug.Log("[B3] left eye shots done"); EditorApplication.Exit(0);
        }

        public static void RunOverlay() { Directory.CreateDirectory(SuiyueB3Verify.Out + "/overlay"); V = SuiyueB3Verify.Build(); Setup(); DoOverlay(); Debug.Log("[B3] overlay only done"); EditorApplication.Exit(0); }
        public static void RunOvTest()
        {
            V = SuiyueB3Verify.Build(); Setup(); Use("C"); W("Blink", 100); View("eye", 0); string o = SuiyueB3Verify.Out + "/test/"; Directory.CreateDirectory(o);
            var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/Characters/B3Overlay.shader"); var mt = new Material(sh); mt.SetFloat("_ZTestMode", 8);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.transform.position = new Vector3(0.05f, 1.546f, 0.2f); cube.transform.localScale = Vector3.one * 0.02f; cube.GetComponent<MeshRenderer>().sharedMaterial = mt; Shot(o + "ov_cube.png");
            Debug.Log("[B3] shader supported " + sh.isSupported + " pass count " + mt.passCount + " shader name " + sh.name);
            var ov = BuildOverlay("C", 100); foreach (var sg in new[] { 1f, -1f }) { var g = new GameObject("ov"); g.AddComponent<MeshFilter>().sharedMesh = ov; g.AddComponent<MeshRenderer>().sharedMaterial = mt; g.transform.localScale = new Vector3(sg * 100f, 100f, 100f); Debug.Log($"[B3] ov world bounds sign {sg}: {g.GetComponent<MeshRenderer>().bounds}"); Shot(o + $"ov_mesh_{(sg > 0 ? "p" : "m")}.png"); UnityEngine.Object.DestroyImmediate(g); }
            EditorApplication.Exit(0);
        }
        public static void RunTest()
        {
            Directory.CreateDirectory(SuiyueB3Verify.Out + "/test"); V = SuiyueB3Verify.Build(); Setup(); Use("A"); View("eye", 0); string o = SuiyueB3Verify.Out + "/test/";
            W("Blink", 0); Shot(o + "t0_w0.png"); W("Blink", 100); Shot(o + "t1_plain100.png");
            body.enabled = false; body.enabled = true; Shot(o + "t2_toggle100.png");
            var m = body.sharedMesh; body.sharedMesh = null; body.sharedMesh = m; W("Blink", 100); Shot(o + "t3_reassign100.png");
            for (int i = 0; i < m.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0); W("Blink_L", 100); W("Blink_R", 100); Shot(o + "t4_LR100.png");
            var bk = new Mesh(); body.BakeMesh(bk, true); var p1 = bk.vertices; W("Blink_L", 0); W("Blink_R", 0); body.BakeMesh(bk, true); var p0 = bk.vertices; float mx = 0; for (int i = 0; i < p0.Length; i++) mx = Mathf.Max(mx, (p1[i] - p0[i]).magnitude); Debug.Log("[B3] test bake LR100 vs 0 max disp (world m) " + mx);
            var pf = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueB3Verify.PrefabPath)); var b2 = pf.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body"); go.SetActive(false);
            b2.SetBlendShapeWeight(b2.sharedMesh.GetBlendShapeIndex("Blink"), 100); Shot(o + "t5_fresh100.png");
            EditorApplication.Exit(0);
        }
        // ---------------------------------------------------------------- main
        public static void Run()
        {
            string o = SuiyueB3Verify.Out; foreach (var d in new[] { "shots", "seq", "combo", "diag", "overlay" }) Directory.CreateDirectory($"{o}/{d}");
            int errs = 0; Application.logMessageReceived += (c, s, t) => { if (t == LogType.Error || t == LogType.Exception) errs++; };
            try
            {
                V = SuiyueB3Verify.Build(); R.Append(V.Log); Setup(); Integrity(); LipCheck();
                float[] ws = { 0, 25, 50, 75, 85, 90, 95, 100 }; var angs = new (string n, float y)[] { ("front", 0), ("L45", 45), ("R45", -45), ("L80", 80) };
                foreach (var v in Ver) { Use(v); foreach (var dn in new[] { "eye", "head", "talk" }) foreach (var a in angs) foreach (var w in ws) { W("Blink", w); View(dn, a.y); Shot($"{o}/shots/{v}_{dn}_{a.n}_{(int)w:000}.png"); } }
                Log("shots done");
                // sequences: controller curve, 0.14 s at 60 fps and 10x slow at 14 fps
                foreach (var v in Ver) { Use(v);
                    for (int i = 0; i <= 10; i++) { float t = i / 60f; W("Blink", BlinkCurve(t, .14f)); foreach (var (vn, dn, y) in new[] { ("eyeF", "eye", 0f), ("eyeL45", "eye", 45f), ("headF", "head", 0f) }) { View(dn, y); Shot($"{o}/seq/{v}_normal_{vn}_{i:00}.png"); } }
                    for (int i = 0; i <= 21; i++) { float t = i * .07f; W("Blink", BlinkCurve(t, 1.4f)); foreach (var (vn, dn, y) in new[] { ("eyeF", "eye", 0f), ("eyeL45", "eye", 45f), ("headF", "head", 0f) }) { View(dn, y); Shot($"{o}/seq/{v}_slow_{vn}_{i:00}.png"); } } }
                Log("sequences done (normal: 11 frames @60fps of the 0.14 s controller blink; slow: 22 frames @0.07 s of a 1.4 s blink)");
                // combos
                var combos = new (string n, Dictionary<string, float> extra)[] { ("Blink", new Dictionary<string, float>()), ("BlinkSmile", new Dictionary<string, float> { { "Eye_Smile", 44 } }), ("BlinkWide", new Dictionary<string, float> { { "Eye_Wide", 85 } }), ("BlinkMouthA", new Dictionary<string, float> { { "Mouth_A", 80 } }) };
                foreach (var v in Ver) { Use(v); foreach (var c in combos) foreach (var w in new[] { 50f, 90f, 100f }) { var p = new Dictionary<string, float>(c.extra) { { "Blink", w } }; Pose(p); foreach (var (vn, dn, y) in new[] { ("eyeF", "eye", 0f), ("eyeL45", "eye", 45f), ("headF", "head", 0f) }) { View(dn, y); Shot($"{o}/combo/{v}_{c.n}_{(int)w:000}_{vn}.png"); } }
                    foreach (var c in combos.Skip(1)) { Pose(new Dictionary<string, float>(c.extra)); foreach (var (vn, dn, y) in new[] { ("eyeF", "eye", 0f), ("headF", "head", 0f) }) { View(dn, y); Shot($"{o}/combo/{v}_{c.n}_alone_{vn}.png"); } } }
                Log("combos done");
                // diagnostics: partition / sheet hidden / no hair, for A and C
                var origMats = body.sharedMaterials; var partMats = new[] { Flat(new Color(.72f, .72f, .72f)), Flat(new Color(.2f, .8f, .3f)), Flat(new Color(.9f, .1f, .1f)), Flat(new Color(1f, .55f, 0f)) };
                foreach (var v in new[] { "A", "C" })
                {
                    var part = Partition(M(v), false); var nosheet = Partition(M(v), true); var cnt = new StringBuilder(); cnt.Append($"{v}: submesh tris other/eye/sheet/margin = "); for (int i = 0; i < 4; i++) cnt.Append(part.GetTriangles(i).Length / 3 + "/"); Log(cnt.ToString());
                    foreach (var w in new[] { 0f, 50f, 100f }) foreach (var (vn, y) in new[] { ("F", 0f), ("L45", 45f) })
                    {
                        View("eye", y);
                        body.sharedMesh = part; body.sharedMaterials = partMats; for (int i = 0; i < part.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0); W("Blink", w); Shot($"{o}/diag/{v}_partition_{vn}_{(int)w:000}.png");
                        body.sharedMesh = nosheet; body.sharedMaterials = origMats; for (int i = 0; i < nosheet.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0); W("Blink", w); Shot($"{o}/diag/{v}_nosheet_{vn}_{(int)w:000}.png");
                        Use(v); body.sharedMaterials = origMats; W("Blink", w); foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != body) r.enabled = false; Shot($"{o}/diag/{v}_nohair_{vn}_{(int)w:000}.png"); foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                    }
                }
                Use("A"); body.sharedMaterials = origMats; Log("diag done");
                DoOverlay();
                Log("overlay done");
            }
            catch (Exception e) { Log("EXCEPTION " + e); errs++; }
            Log($"console errors: {errs}"); File.WriteAllText(SuiyueB3Verify.Out + "/capture_report.txt", R.ToString()); EditorApplication.Exit(errs == 0 ? 0 : 1);
        }
    }
}

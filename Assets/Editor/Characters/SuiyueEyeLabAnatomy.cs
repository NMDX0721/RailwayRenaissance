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
    /// <summary>
    /// EyeLab E1.0-A: READ-ONLY anatomy of Suiyue's current eye system (official runtime mesh, official materials).
    /// Nothing is written to the project; meshes are in-memory partitions, materials are runtime copies. Output: Library/E10.
    /// </summary>
    public static class SuiyueEyeLabAnatomy
    {
        const string OutDir = "Library/E10";
        internal static Camera cam; internal static GameObject go; internal static SkinnedMeshRenderer body; static StringBuilder R = new StringBuilder();
        static Mesh off; static SuiyueB3Verify.Variants V;
        static void Log(string s) { R.AppendLine(s); Debug.Log("[B3] " + s); }

        internal static void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f); RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1f; sun.color = new Color(1f, .96f, .9f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = .28f; fill.color = new Color(.84f, .9f, 1f); fill.transform.rotation = Quaternion.Euler(20f, -45f, 0f);
            go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueB3Verify.PrefabPath));
            body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body");
            var fc = go.GetComponentInChildren<SuiyueFaceController>(true); if (fc) fc.enabled = false;
            body.localBounds = new Bounds(body.localBounds.center, body.localBounds.size * 1.5f);
            cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.92f, .92f, .94f); cam.nearClipPlane = .02f; cam.farClipPlane = 50f;
        }
        static readonly Dictionary<string, (Vector3 t, float d, float fov)> Dist = new Dictionary<string, (Vector3, float, float)> {
            { "eye", (new Vector3(-0.050f, 1.546f, 0.085f), 0.5f, 8f) }, { "head", (new Vector3(0, 1.53f, 0.07f), 0.6f, 20f) } };
        internal static void View(string dist, float yaw) { if (dist == "eye") yaw = -yaw;   // the LEFT eye (modified one) is at world -x; "L45/L80" mean 45/80 deg towards its outer side
            var (t, d, f) = Dist[dist]; cam.transform.position = t + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * d, 0, Mathf.Cos(yaw * Mathf.Deg2Rad) * d); cam.transform.LookAt(t); cam.fieldOfView = f; }
        static void W(string n, float w) { int i = body.sharedMesh.GetBlendShapeIndex(n); if (i >= 0) body.SetBlendShapeWeight(i, w); }
        internal static void Pose(params (string, float)[] p) { for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0); foreach (var kv in p) W(kv.Item1, kv.Item2); }
        internal static void Shot(string path, int w = 480, int h = 480)
        {
            body.enabled = false; body.enabled = true;
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 }); var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o); var prev = RenderTexture.active; RenderTexture.active = o;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }

        // partition: 0 other skin, 1 eye disc (slot1), 2 sheet(360), 3 margin (skin tris touching slot1 verts)
        static List<int>[] Parts;
        static Mesh Part(bool[] show)   // show[0..3]
        {
            var m = UnityEngine.Object.Instantiate(off); m.hideFlags = HideFlags.HideAndDontSave; m.subMeshCount = 4;
            for (int k = 0; k < 4; k++) m.SetTriangles(show[k] ? Parts[k] : new List<int>(), k);
            return m;
        }
        internal static Material[] origMats; internal static Material Flat(Color c) { var mt = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mt.SetColor("_BaseColor", c); return mt; }
        static Material eyeNoIris;

        static void Mode(string mode)
        {
            var toon = origMats[0]; var eye = origMats[1]; Mesh mesh; Material[] mats;
            switch (mode)
            {
                case "full": mesh = Part(new[] { true, true, true, true }); mats = new[] { toon, eye, toon, toon }; break;
                case "skinOnly": mesh = Part(new[] { true, false, true, true }); mats = new[] { toon, eye, toon, toon }; break;
                case "eyeOnly": mesh = Part(new[] { false, true, false, false }); mats = new[] { toon, eye, toon, toon }; break;
                case "eyeNoIris": mesh = Part(new[] { false, true, false, false }); mats = new[] { toon, eyeNoIris, toon, toon }; break;
                case "fullNoIris": mesh = Part(new[] { true, true, true, true }); mats = new[] { toon, eyeNoIris, toon, toon }; break;
                case "marginOnly": mesh = Part(new[] { false, false, false, true }); mats = new[] { toon, eye, toon, toon }; break;
                case "marginEye": mesh = Part(new[] { false, true, false, true }); mats = new[] { toon, eye, toon, toon }; break;
                case "noSheet": mesh = Part(new[] { true, true, false, true }); mats = new[] { toon, eye, toon, toon }; break;
                case "color": mesh = Part(new[] { true, true, true, true }); mats = new[] { Flat(new Color(.62f, .6f, .62f)), Flat(new Color(.1f, .75f, .25f)), Flat(new Color(.9f, .15f, .15f)), Flat(new Color(1f, .6f, .1f)) }; break;
                case "colorNoSkin": mesh = Part(new[] { false, true, true, true }); mats = new[] { Flat(Color.gray), Flat(new Color(.1f, .75f, .25f)), Flat(new Color(.9f, .15f, .15f)), Flat(new Color(1f, .6f, .1f)) }; break;
                default: throw new Exception(mode);
            }
            body.sharedMesh = mesh; body.sharedMaterials = mats; Pose();
        }
        static void Gaze(float mmx, float mmy)
        {
            var pb = new MaterialPropertyBlock();
            pb.SetVector("_GazeR", new Vector4(mmx * 0.01078f, mmy * 0.02156f, 0, 0)); pb.SetVector("_GazeL", new Vector4(mmx * 0.01004f, mmy * 0.02008f, 0, 0));
            body.SetPropertyBlock(pb, 1);
        }

        // ---- quant
        static int[] leftEye;   // unity vertex ids of left-eye disc
        internal static Vector3 WP(Vector3 b) => new Vector3(-100f * b.x, 100f * b.y, 100f * b.z);   // overlay map used in B3
        internal static Vector3[] Bake() { var bk = new Mesh(); body.enabled = false; body.enabled = true; body.BakeMesh(bk, true); var v = bk.vertices; UnityEngine.Object.DestroyImmediate(bk); return v; }

        public static void Run()
        {
            Directory.CreateDirectory(OutDir); V = SuiyueB3Verify.Build(); off = V.A; Setup(); origMats = body.sharedMaterials;
            Log($"materials: slot0 '{origMats[0].name}' shader '{origMats[0].shader.name}'; slot1 '{origMats[1].name}' shader '{origMats[1].shader.name}' UseIris={origMats[1].GetFloat("_UseIris")} queue {origMats[1].renderQueue}");
            eyeNoIris = new Material(origMats[1]); eyeNoIris.SetFloat("_UseIris", 0f);
            var t0 = off.GetTriangles(0); var t1 = off.GetTriangles(1);
            Parts = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < t0.Length; i += 3)
            {
                int b0 = V.uToB[t0[i]], b1 = V.uToB[t0[i + 1]], b2 = V.uToB[t0[i + 2]];
                bool isSheet = V.sheet[b0] == 1 && V.sheet[b1] == 1 && V.sheet[b2] == 1; bool isMargin = V.s1[b0] == 1 || V.s1[b1] == 1 || V.s1[b2] == 1;
                var dst = isSheet ? Parts[2] : isMargin ? Parts[3] : Parts[0]; dst.Add(t0[i]); dst.Add(t0[i + 1]); dst.Add(t0[i + 2]);
            }
            Parts[1].AddRange(t1);
            Log($"triangles: skin-other {Parts[0].Count / 3}, eye-disc(slot1) {Parts[1].Count / 3}, sheet360 {Parts[2].Count / 3}, margin {Parts[3].Count / 3}");
            Log($"eye texture _BaseMap {origMats[1].GetTexture("_BaseMap")?.name}, _IrisMap {origMats[1].GetTexture("_IrisMap")?.name}");

            // left eye cluster: slot1 vertices with baked x < 0 (world x > 0 via the (-100,100,100) map)
            body.sharedMesh = off; Pose(); var p0 = Bake();
            var s1v = new HashSet<int>(t1); leftEye = s1v.Where(u => p0[u].x < 0).ToArray(); var rightEye = s1v.Where(u => p0[u].x >= 0).ToArray();
            Log($"slot1 verts {s1v.Count}: left(world x>0) {leftEye.Length}, right {rightEye.Length}");

            // ---- 1. isolated renders: modes x views x pose
            var views = new (string d, float yaw, string n)[] { ("eye", 0, "F"), ("eye", 45, "L45"), ("eye", 80, "L80"), ("eye", -45, "R45") };
            foreach (var mode in new[] { "full", "skinOnly", "eyeOnly", "eyeNoIris", "fullNoIris", "marginOnly", "marginEye", "noSheet", "color", "colorNoSkin" })
            {
                Mode(mode);
                foreach (var v in views) foreach (var wb in new[] { 0f, 50f, 75f, 90f, 100f })
                { View(v.d, v.yaw); Pose(("Blink", wb)); Shot($"{OutDir}/m_{mode}_{v.n}_{(int)wb}.png"); }
            }
            Log("isolated renders done");
            // ---- 2. gaze: left/centre/right x blink 0/50, eye-only and full
            foreach (var mode in new[] { "full", "eyeOnly", "color" })
            {
                Mode(mode);
                foreach (var g in new[] { (-4.5f, 0f), (0f, 0f), (4.5f, 0f), (0f, 2.6f), (0f, -2.6f) })
                    foreach (var v in views.Take(3)) foreach (var wb in new[] { 0f, 50f })
                    { Gaze(g.Item1, g.Item2); View(v.d, v.yaw); Pose(("Blink", wb)); Shot($"{OutDir}/g_{mode}_{v.n}_{g.Item1}_{g.Item2}_{(int)wb}.png"); }
                Gaze(0, 0);
            }
            Log("gaze renders done");
            // ---- 3. Eye_Wide x Blink conflict
            foreach (var mode in new[] { "full", "eyeOnly", "color" })
            {
                Mode(mode);
                foreach (var pose in new (string n, (string, float)[] p)[] { ("Wide85", new[] { ("Eye_Wide", 85f) }), ("Wide85_B50", new[] { ("Eye_Wide", 85f), ("Blink", 50f) }), ("Wide85_B90", new[] { ("Eye_Wide", 85f), ("Blink", 90f) }), ("Wide85_B100", new[] { ("Eye_Wide", 85f), ("Blink", 100f) }), ("Smile44_B100", new[] { ("Eye_Smile", 44f), ("Blink", 100f) }) })
                    foreach (var v in views.Take(2)) { View(v.d, v.yaw); Pose(pose.p); Shot($"{OutDir}/w_{mode}_{v.n}_{pose.n}.png"); }
            }
            Log("wide renders done");

            // ---- 4. numbers: per-key deltas on the left eye disc / margin / sheet; disc deformation under Blink
            var margin = new HashSet<int>(Parts[3]); var sheet = new HashSet<int>(Parts[2]); var dn = new Vector3[off.vertexCount]; var dt = new Vector3[off.vertexCount];
            var d = new Vector3[off.vertexCount]; Log("--- BlendShape deltas on LEFT eye disc (slot1 verts) / margin tris verts / sheet verts (mm, unity local*1e5) ---");
            for (int k = 0; k < off.blendShapeCount; k++)
            {
                off.GetBlendShapeFrameVertices(k, 0, d, dn, dt);
                Func<IEnumerable<int>, string> st = ids => { int n = 0; float mx = 0; foreach (var u in ids) { float m = d[u].magnitude * 1e5f; if (m > 0) n++; mx = Mathf.Max(mx, m); } return $"{n} moved, max {mx:F2}"; };
                var l = leftEye.ToList(); var mg = margin.Where(u => p0[u].x < 0).ToList(); var sh = sheet.Where(u => p0[u].x < 0).ToList();
                Log($"{off.GetBlendShapeName(k),-16} disc[{l.Count}]: {st(l)} | margin[{mg.Count}]: {st(mg)} | sheet[{sh.Count}]: {st(sh)}");
            }
            body.sharedMesh = off; Pose();
            Log("--- left eye disc under Blink: bbox (mm), centroid shift (mm), per-axis scale vs rest, rigid-fit residual ---");
            Vector3 c0 = Vector3.zero; foreach (var u in leftEye) c0 += p0[u]; c0 /= leftEye.Length;
            Func<Vector3[], Vector3[]> ext = P => { var mn = Vector3.one * 1e9f; var mx = -Vector3.one * 1e9f; foreach (var u in leftEye) { var w = WP(P[u]); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w); } return new[] { mn, mx }; };
            var e0 = ext(p0); var dump = new List<float>();
            var states = new (string n, (string, float)[] p)[] { ("Blink0", new (string, float)[0]), ("Blink25", new[] { ("Blink", 25f) }), ("Blink50", new[] { ("Blink", 50f) }), ("Blink75", new[] { ("Blink", 75f) }), ("Blink90", new[] { ("Blink", 90f) }), ("Blink100", new[] { ("Blink", 100f) }),
                ("Blink_L100", new[] { ("Blink_L", 100f) }), ("Wide85", new[] { ("Eye_Wide", 85f) }), ("Wide85_B100", new[] { ("Eye_Wide", 85f), ("Blink", 100f) }), ("Smile44", new[] { ("Eye_Smile", 44f) }), ("Smile44_B100", new[] { ("Eye_Smile", 44f), ("Blink", 100f) }) };
            // section dump set: all verts within 4 cm of left eye centre (world)
            var cw = WP(c0); var near = new List<int>(); for (int u = 0; u < p0.Length; u++) if ((WP(p0[u]) - cw).magnitude < 0.04f) near.Add(u);
            var nearSet = new Dictionary<int, int>(); for (int i = 0; i < near.Count; i++) nearSet[near[i]] = i;
            using (var bw = new BinaryWriter(File.Create($"{OutDir}/section.bin")))
            {
                bw.Write(near.Count); foreach (var u in near) bw.Write(u);
                var tl = new List<int[]>(); for (int sm = 0; sm < 2; sm++) { var tt = off.GetTriangles(sm); for (int i = 0; i < tt.Length; i += 3) if (nearSet.ContainsKey(tt[i]) && nearSet.ContainsKey(tt[i + 1]) && nearSet.ContainsKey(tt[i + 2])) { int cls = sm == 1 ? 1 : (sheet.Contains(tt[i]) && sheet.Contains(tt[i + 1]) && sheet.Contains(tt[i + 2]) ? 2 : (margin.Contains(tt[i]) || margin.Contains(tt[i + 1]) || margin.Contains(tt[i + 2]) ? 3 : 0)); tl.Add(new[] { nearSet[tt[i]], nearSet[tt[i + 1]], nearSet[tt[i + 2]], cls }); } }
                bw.Write(tl.Count); foreach (var t in tl) foreach (var x in t) bw.Write(x);
                bw.Write(states.Length);
                foreach (var s in states)
                {
                    Pose(s.p); var P = Bake(); bw.Write(s.n); foreach (var u in near) { var w = WP(P[u]); bw.Write(w.x); bw.Write(w.y); bw.Write(w.z); }
                    // metrics on disc
                    var e = ext(P); Vector3 c = Vector3.zero; foreach (var u in leftEye) c += WP(P[u]); c /= leftEye.Length; Vector3 cr = Vector3.zero; foreach (var u in leftEye) cr += WP(p0[u]); cr /= leftEye.Length;
                    Vector3 num = Vector3.zero, den = Vector3.zero; double res = 0; foreach (var u in leftEye) { var a = WP(p0[u]) - cr; var b = WP(P[u]) - c; num += new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); den += new Vector3(a.x * a.x, a.y * a.y, a.z * a.z); res += (b - a).sqrMagnitude; }
                    var sc = new Vector3(num.x / den.x, num.y / den.y, num.z / den.z);
                    var size = (e[1] - e[0]) * 1000f; var size0 = (e0[1] - e0[0]) * 1000f; var sh = (c - cr) * 1000f;
                    Log($"{s.n,-13} disc size mm ({size.x:F2},{size.y:F2},{size.z:F2}) rest ({size0.x:F2},{size0.y:F2},{size0.z:F2}) | centroid shift mm ({sh.x:F2},{sh.y:F2},{sh.z:F2}) | scale fit ({sc.x:F3},{sc.y:F3},{sc.z:F3}) | rms residual after centroid {Mathf.Sqrt((float)(res / leftEye.Length)) * 1000f:F3} mm");
                }
            }
            Pose(); Log("section dump done");
            File.WriteAllText($"{OutDir}/anatomy.txt", R.ToString());
            Debug.Log("[B3] E10 anatomy done"); EditorApplication.Exit(0);
        }
    }
}

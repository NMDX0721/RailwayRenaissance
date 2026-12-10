using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>R8-Preview.1a diagnosis: same model / camera / light / pose rendered with a series of material overrides, plus
    /// vertex-level statistics of the perioral region (vertex colour, UV, tangent, normal) for Preview.1 vs R7.2.
    /// Output Library/SuiyuePreview1a. Run: -executeMethod RailwayRenaissance.Characters.EditorTools.SuiyuePreview1aDiag.Run</summary>
    public static class SuiyuePreview1aDiag
    {
        public static string PrePath = "Assets/Prefabs/Characters/Preview/Suiyue_R8_Preview1.prefab";
        const string R72Path = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        public static string OutDir = "Library/SuiyuePreview1a";
        static readonly StringBuilder Rep = new StringBuilder();
        static void R(string s) { Rep.AppendLine(s); Debug.Log("[P1aDiag] " + s); }

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            try { Inner(); } catch (Exception e) { R("EXCEPTION " + e); }
            File.WriteAllText(OutDir + "/diag.txt", Rep.ToString());
            EditorApplication.Exit(0);
        }

        public static SkinnedMeshRenderer Body(GameObject go) => go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body");

        public static Camera SetupScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("KeySun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1f; sun.color = new Color(1f, .96f, .9f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = .28f; fill.color = new Color(.84f, .9f, 1f); fill.transform.rotation = Quaternion.Euler(20f, -45f, 0f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.92f, .92f, .94f); cam.nearClipPlane = .02f; cam.farClipPlane = 50f;
            return cam;
        }

        public static GameObject Fresh(string path, out SkinnedMeshRenderer body)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            go.transform.position = Vector3.zero;
            var fc = go.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
            body = Body(go);
            for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0);
            var an = go.GetComponent<Animator>(); an.Play("Idle", 0, 0); an.Update(0f); an.enabled = false;
            return go;
        }

        public static Vector3 MouthCenter(SkinnedMeshRenderer b)
        {
            var m = b.sharedMesh; int idx = m.GetBlendShapeIndex("Mouth_A");
            var dv = new Vector3[m.vertexCount]; var dn = new Vector3[m.vertexCount]; var dt = new Vector3[m.vertexCount];
            m.GetBlendShapeFrameVertices(idx, 0, dv, dn, dt);
            float mx = 0; for (int i = 0; i < dv.Length; i++) mx = Mathf.Max(mx, dv[i].magnitude);
            var baked = new Mesh(); b.BakeMesh(baked);
            var vs = baked.vertices; Vector3 c = Vector3.zero, c2 = Vector3.zero; int n = 0;
            for (int i = 0; i < vs.Length; i++) if (dv[i].magnitude > mx * 0.35f) { c += b.transform.TransformPoint(vs[i]); c2 += vs[i]; n++; }
            UnityEngine.Object.DestroyImmediate(baked);
            c /= Mathf.Max(1, n); c2 /= Mathf.Max(1, n);
            R($"mouth centre candidates (n={n}): TransformPoint {c}  raw {c2}");
            return (c.y > 1f && c.y < 1.9f) ? c : (c2.y > 1f && c2.y < 1.9f ? c2 : c);
        }

        public static void Shot(Camera cam, string file, int w = 600, int h = 450)
        {
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
            var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
            var prev = RenderTexture.active; RenderTexture.active = o;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            File.WriteAllBytes($"{OutDir}/{file}.png", t.EncodeToPNG());
            RenderTexture.active = prev; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
        }

        public static void MouthCam(Camera cam, Vector3 mc, float yaw, float fov = 7f, float dist = .4f, float pitch = 0f)
        {
            float cp = Mathf.Cos(pitch * Mathf.Deg2Rad);
            cam.transform.position = mc + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * dist * cp, Mathf.Sin(pitch * Mathf.Deg2Rad) * dist, Mathf.Cos(yaw * Mathf.Deg2Rad) * dist * cp);
            cam.transform.LookAt(mc); cam.fieldOfView = fov;
        }

        static Texture2D FlatNormal()
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false, true); var c = new Color(.5f, .5f, 1f, 1f);
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) t.SetPixel(x, y, c); t.Apply(); return t;
        }

        static void Inner()
        {
            var cam = SetupScene();
            var diagShader = Shader.Find("Hidden/RR/PreviewDiag");
            R("diag shader found: " + (diagShader != null));
            SkinnedMeshRenderer b; GameObject go;

            // ---- mesh statistics
            foreach (var (tag, path) in new[] { ("R7.2", R72Path), ("Preview1", PrePath) })
            {
                go = Fresh(path, out b);
                MeshStats(tag, b);
                UnityEngine.Object.DestroyImmediate(go);
            }

            // ---- render variants
            var variants = new (string name, Func<Material, Material> make)[]
            {
                ("00_orig", m => m),
                ("01_nonormal", m => { var x = new Material(m); x.SetFloat("_NormalScale", 0); x.SetFloat("_FaceNormalScale", 0); return x; }),
                ("02_neutralmap", m => { var x = new Material(m); x.SetTexture("_BumpMap", FlatNormal()); return x; }),
                ("03_unlitAlbedo", m => D(diagShader, m, 0)),
                ("04_flatLit", m => D(diagShader, m, 8)),
                ("05_worldN", m => D(diagShader, m, 1)),
                ("06_tangent", m => D(diagShader, m, 2)),
                ("07_bitangent", m => D(diagShader, m, 3)),
                ("08_vcolor", m => D(diagShader, m, 4)),
                ("09_uvchecker", m => D(diagShader, m, 5)),
                ("10_mappedN", m => D(diagShader, m, 6)),
                ("11_uvcolor", m => D(diagShader, m, 7)),
            };
            foreach (var (tag, path) in new[] { ("r72", R72Path), ("p1", PrePath) })
            {
                foreach (var (name, make) in variants)
                {
                    if (tag == "r72" && !(name.StartsWith("00") || name.StartsWith("03") || name.StartsWith("08") || name.StartsWith("10"))) continue;
                    go = Fresh(path, out b);
                    var mc = MouthCenter(b);
                    var mats = b.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name == "Suiyue_Toon") mats[i] = make(mats[i]);
                    b.sharedMaterials = mats;
                    MouthCam(cam, mc, 0f); Shot(cam, $"{tag}_{name}_front");
                    MouthCam(cam, mc, 50f); Shot(cam, $"{tag}_{name}_deg50");
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        // hypothesis test: recolour the white (1,1,1,1) vertices to the surrounding skin value, orig material
        public static void RunFix()
        {
            Directory.CreateDirectory(OutDir);
            var cam = SetupScene(); SkinnedMeshRenderer b;
            foreach (var (nm, fix) in new[] { ("fixed", true), ("white", false) })
            {
                var go = Fresh(PrePath, out b); var mc = MouthCenter(b);
                if (fix)
                {
                    var m = UnityEngine.Object.Instantiate(b.sharedMesh); var c = m.colors; int n = 0;
                    for (int i = 0; i < c.Length; i++) if (c[i].r > .99f && c[i].g > .99f && c[i].b > .99f) { c[i] = new Color(0, 0, 0, 1); n++; }
                    m.colors = c; b.sharedMesh = m; R("recoloured " + n);
                }
                foreach (var (an, yaw, pitch) in new[] { ("front", 0f, 0f), ("deg50", 50f, 0f), ("low", 0f, -25f), ("deg90", 90f, 0f) })
                { MouthCam(cam, mc, yaw, 7f, .4f, pitch); Shot(cam, $"fix_{nm}_{an}"); }
                UnityEngine.Object.DestroyImmediate(go);
            }
            File.WriteAllText(OutDir + "/fix.txt", Rep.ToString());
            EditorApplication.Exit(0);
        }

        // acceptance renders with the formal material: five light directions x (rest, A100) x (front, 50deg), blink and A+blink
        public static void RunLights()
        {
            Directory.CreateDirectory(OutDir);
            var cam = SetupScene(); SkinnedMeshRenderer b;
            var sun = GameObject.Find("KeySun").transform;
            int k = 0;
            foreach (var path in new[] { PrePath, R72Path })
            {
                string tag = path == PrePath ? "p1a" : "r72";
                foreach (var yaw in new[] { 155f, 90f, 215f, 20f, 270f })
                {
                    sun.rotation = Quaternion.Euler(32f, yaw, 0f);
                    foreach (var (pn, w) in new[] { ("rest", 0f), ("A100", 100f) })
                    {
                        var go = Fresh(path, out b); var mc = MouthCenter(b); SetW(b, "Mouth_A", w);
                        MouthCam(cam, mc, 0f, 7f, .4f); Shot(cam, $"lt_{tag}_{pn}_L{(int)yaw}_front");
                        MouthCam(cam, mc, 50f, 7f, .4f); Shot(cam, $"lt_{tag}_{pn}_L{(int)yaw}_deg50");
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                }
                sun.rotation = Quaternion.Euler(32f, 155f, 0f);
                foreach (var (nm, keys) in new[] { ("blink", new[] { ("Blink_L", 100f), ("Blink_R", 100f) }), ("A100blink", new[] { ("Mouth_A", 100f), ("Blink_L", 100f), ("Blink_R", 100f) }), ("A50blink", new[] { ("Mouth_A", 50f), ("Blink_L", 100f), ("Blink_R", 100f) }) })
                {
                    var go = Fresh(path, out b); foreach (var (kn, v) in keys) SetW(b, kn, v);
                    var mc = MouthCenter(b); var fc = new Vector3(0, mc.y + .075f, mc.z);
                    MouthCam(cam, fc, 0f, 14f, .6f); Shot(cam, $"lt_{tag}_{nm}_face", 600, 600);
                    UnityEngine.Object.DestroyImmediate(go);
                }
                k++;
            }
            EditorApplication.Exit(0);
        }
        static void SetW(SkinnedMeshRenderer b, string n, float v) { int i = b.sharedMesh.GetBlendShapeIndex(n); if (i >= 0) b.SetBlendShapeWeight(i, v); }

        static Material D(Shader s, Material src, float mode)
        {
            var m = new Material(s); m.SetTexture("_BaseMap", src.GetTexture("_BaseMap")); m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.SetFloat("_Mode", mode); m.SetFloat("_Scale", 1f); return m;
        }

        public static void MeshStats(string tag, SkinnedMeshRenderer b)
        {
            var m = b.sharedMesh; int idx = m.GetBlendShapeIndex("Mouth_A");
            var dv = new Vector3[m.vertexCount]; var dn = new Vector3[m.vertexCount]; var dt = new Vector3[m.vertexCount];
            if (idx >= 0) m.GetBlendShapeFrameVertices(idx, 0, dv, dn, dt);
            var baked = new Mesh(); b.BakeMesh(baked);
            var vs = m.vertices; var nrm = m.normals; var tan = m.tangents; var uv = m.uv; var col = m.colors; var tris = m.triangles;
            R($"[{tag}] verts {vs.Length} normals {nrm.Length} tangents {tan.Length} uv {uv.Length} colors {col.Length} submeshes {m.subMeshCount} indexFormat {m.indexFormat}");
            // region: radius around mouth centre in mesh space
            var mcW = MouthCenter(b); var mcL = b.transform.InverseTransformPoint(mcW);
            // sets: A = verts moved by Mouth_A ; N = verts within 0.045 m world of mouth centre
            float rad = 0.045f;
            var inRegion = new bool[vs.Length]; int nReg = 0;
            for (int i = 0; i < vs.Length; i++) { if ((b.transform.TransformPoint(vs[i]) - mcW).magnitude < rad) { inRegion[i] = true; nReg++; } }
            R($"[{tag}] verts within {rad} m of mouth centre: {nReg}; moved by Mouth_A: {dv.Count(v => v.sqrMagnitude > 1e-12f)}");
            // vertex colour stats
            if (col.Length > 0)
            {
                var hist = new System.Collections.Generic.Dictionary<string, int>();
                for (int i = 0; i < vs.Length; i++) if (inRegion[i]) { var c = col[i]; string k = $"({c.r:F1},{c.g:F1},{c.b:F1},{c.a:F1})"; hist[k] = hist.TryGetValue(k, out var n) ? n + 1 : 1; }
                R($"[{tag}] region vertex colour histogram: " + string.Join("  ", hist.OrderByDescending(kv => -kv.Value).Select(kv => kv.Key + "x" + kv.Value)));
                var all = new System.Collections.Generic.Dictionary<string, int>();
                for (int i = 0; i < vs.Length; i++) { var c = col[i]; string k = $"({c.r:F1},{c.g:F1},{c.b:F1},{c.a:F1})"; all[k] = all.TryGetValue(k, out var n) ? n + 1 : 1; }
                R($"[{tag}] whole-mesh vertex colour top: " + string.Join("  ", all.OrderByDescending(kv => kv.Value).Take(8).Select(kv => kv.Key + "x" + kv.Value)));
            }
            // per-triangle checks inside region
            int degUV = 0, flipUV = 0, posUV = 0, tcount = 0, badTan = 0, nrmOpp = 0, tanW1 = 0, tanWm1 = 0;
            double minUa = double.MaxValue;
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], c1 = tris[t + 1], d = tris[t + 2];
                if (!(inRegion[a] || inRegion[c1] || inRegion[d])) continue;
                tcount++;
                var e1 = uv[c1] - uv[a]; var e2 = uv[d] - uv[a]; float ua = e1.x * e2.y - e1.y * e2.x;
                if (Mathf.Abs(ua) < 1e-10f) degUV++; else if (ua < 0) flipUV++; else posUV++;
                var fn = Vector3.Cross(vs[c1] - vs[a], vs[d] - vs[a]).normalized;
                foreach (var v in new[] { a, c1, d }) if (Vector3.Dot(fn, nrm[v]) < 0.1f) nrmOpp++;
            }
            for (int i = 0; i < vs.Length; i++) if (inRegion[i]) { if (tan[i].w > 0) tanW1++; else tanWm1++; if (tan[i].sqrMagnitude < .5f || float.IsNaN(tan[i].x)) badTan++; }
            R($"[{tag}] region tris {tcount}: UV area>0 {posUV}, <0 {flipUV}, ~0 {degUV}; vertex normals disagreeing with face normal (dot<0.1) {nrmOpp}; tangent.w>0 {tanW1}, <0 {tanWm1}; bad tangents {badTan}");
            // UV island bounds of region verts
            Vector2 mn = new Vector2(9, 9), mx = new Vector2(-9, -9);
            for (int i = 0; i < vs.Length; i++) if (inRegion[i]) { mn = Vector2.Min(mn, uv[i]); mx = Vector2.Max(mx, uv[i]); }
            R($"[{tag}] region UV bounds {mn} .. {mx}");
            // texture size
            foreach (var mat in b.sharedMaterials) if (mat && mat.name == "Suiyue_Toon") { var t = mat.GetTexture("_BaseMap"); R($"[{tag}] Toon albedo {(t ? t.name + " " + t.width + "x" + t.height : "null")}; bump {(mat.GetTexture("_BumpMap") ? mat.GetTexture("_BumpMap").name : "null")}"); }
            // sub-mesh membership of region verts
            for (int s = 0; s < m.subMeshCount; s++) { var ti = m.GetTriangles(s); int c = ti.Count(i => inRegion[i]); R($"[{tag}] submesh {s}: region index refs {c} / {ti.Length}"); }
            UnityEngine.Object.DestroyImmediate(baked);
        }
    }
}

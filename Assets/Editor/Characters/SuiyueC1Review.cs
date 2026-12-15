using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>R8-C1 / 03-A minimal Unity check: same-condition ablation renders (Baseline / Vestibule / Full) and import checks of the
    /// experimental proxies. Nothing is saved: the frozen prefab and test scene are only instantiated, body triangles are removed on an
    /// in-memory clone. -executeMethod ...SuiyueC1Review.Run   env: C1_OUT, C1_EXPECTED</summary>
    public static class SuiyueC1Review
    {
        const string ProxyPath = "Assets/Experimental/OralC1/Oral_C1_Proxies.fbx";
        static readonly string Out = System.Environment.GetEnvironmentVariable("C1_OUT") ?? "docs/for-ai/r8_c1/unity";
        static readonly string Expected = System.Environment.GetEnvironmentVariable("C1_EXPECTED") ?? "docs/for-ai/r8_c1/data/proxy_expected_bounds.json";
        static readonly string[] States = { "Baseline", "Vestibule", "Full" };
        static Camera cam;
        static readonly List<Object> temp = new List<Object>();

        static void Configure()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var mi = (ModelImporter)AssetImporter.GetAtPath(ProxyPath);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importBlendShapes = true;
            mi.importBlendShapeNormals = ModelImporterNormals.Calculate;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshPolygons = false;
            mi.optimizeMeshVertices = false;
            mi.isReadable = true;
            mi.SaveAndReimport();
        }

        static bool InUvBlock(Vector2 uv, float x0, float x1)
        {
            float px = uv.x * 4096f, py = (1f - uv.y) * 4096f;
            return px >= x0 && px < x1 && py >= 160f && py <= 224f;
        }

        // remove the original oral bag (and tongue) from an in-memory copy of the body mesh
        static Mesh Strip(SkinnedMeshRenderer body, bool tongue, out int removed)
        {
            var src = body.sharedMesh;
            var m = Object.Instantiate(src);
            temp.Add(m);
            var uv = src.uv;
            var tri = src.GetTriangles(0);
            var keep = new List<int>(tri.Length);
            removed = 0;
            for (int i = 0; i < tri.Length; i += 3)
            {
                var c = uv[tri[i]];
                bool cav = InUvBlock(c, 1264f, 1284f), tng = InUvBlock(c, 1316f, 1328f);
                if (cav || (tongue && tng)) { removed++; continue; }
                keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]);
            }
            m.SetTriangles(keep, 0, false);
            return m;
        }

        static GameObject root, proxy;

        static void Pose(string state, float a, bool log = false)
        {
            if (root) Object.DestroyImmediate(root);
            if (proxy) Object.DestroyImmediate(proxy);
            foreach (var o in temp) if (o) Object.DestroyImmediate(o);
            temp.Clear();
            root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueT1Setup.PrefabPath));
            root.transform.position = Vector3.zero;
            var fc = root.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
            var mir = root.GetComponent<SuiyueBlendShapeMirror>(); if (mir) mir.enabled = false;
            var an = root.GetComponent<Animator>(); if (an) an.enabled = false;           // bind pose: matches the geometric masks
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body = smrs.First(s => s.name == "Suiyue_Body");
            for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0);
            foreach (var s in smrs)
            {
                if (s.name.StartsWith("Suiyue_Hair")) s.enabled = false;
                int k = s.sharedMesh ? s.sharedMesh.GetBlendShapeIndex("Mouth_A") : -1;
                if (k >= 0) s.SetBlendShapeWeight(k, a);
            }
            if (state == "Baseline") return;
            body.sharedMesh = Strip(body, state == "Full", out int removed);
            if (log) Debug.Log($"[C1] {state}: removed {removed} original oral triangles from the in-memory body copy");
            proxy = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ProxyPath));
            proxy.transform.position = Vector3.zero;
            foreach (var s in proxy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                s.sharedMaterials = new[] { body.sharedMaterials[0] };                  // identical material for every state
                s.enabled = state == "Full" || s.name.EndsWith("_vest");
                s.updateWhenOffscreen = true;
                s.shadowCastingMode = body.shadowCastingMode; s.receiveShadows = body.receiveShadows;
                int k = s.sharedMesh.GetBlendShapeIndex("Mouth_A"); if (k >= 0) s.SetBlendShapeWeight(k, a);
            }
        }

        static Vector3[] Baked(SkinnedMeshRenderer s)
        {
            var m = new Mesh(); s.BakeMesh(m);
            var vs = m.vertices.Select(v => s.transform.TransformPoint(v)).ToArray();
            if (vs.Length > 0 && vs.Max(v => Mathf.Abs(v.y)) > 10f) vs = vs.Select(v => v * 0.01f).ToArray();
            Object.DestroyImmediate(m);
            return vs;
        }

        static Texture2D Render(int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 4; var o = RenderTexture.GetTemporary(w, h, 0);
            cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
            var prev = RenderTexture.active; RenderTexture.active = o; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
            return t;
        }

        static void Snap(string name, int w = 1920, int h = 1080)
        {
            var t = Render(w, h);
            File.WriteAllBytes($"{Out}/{name}.png", t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static void Check()
        {
            var exp = File.ReadAllText(Expected);
            foreach (int a in new[] { 0, 25, 50, 75, 100 })
            {
                Pose("Full", a);
                foreach (var s in proxy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var m = s.sharedMesh;
                    var v = Baked(s);
                    var b = new Bounds(v[0], Vector3.zero); foreach (var p in v) b.Encapsulate(p);
                    var e = ReadBounds(exp, s.name, a);
                    float err = Mathf.Max((b.min - e[0]).magnitude, (b.max - e[1]).magnitude) * 1000f;
                    var bw = m.boneWeights;
                    int bad = bw.Count(x => x.weight0 < 0.999f || !s.bones[x.boneIndex0].name.Contains("Head"));
                    int nanN = m.normals.Count(n => float.IsNaN(n.x) || n.sqrMagnitude < 0.5f);
                    int nanT = m.tangents.Count(t => float.IsNaN(t.x));
                    if (a == 0)
                        Debug.Log($"[C1] import {s.name} verts {m.vertexCount} tris {m.triangles.Length / 3} submeshes {m.subMeshCount} materials {s.sharedMaterials.Length} blendshapes {m.blendShapeCount} normals {m.normals.Length} (bad {nanN}) tangents {m.tangents.Length} (nan {nanT}) uv {m.uv.Length} colors {m.colors32.Length} nonHeadWeights {bad} lossyScale {s.transform.lossyScale}");
                    Debug.Log($"[C1] bounds {s.name} A={a} error {err:0.000} mm size {b.size * 1000f}");
                }
            }
        }

        static Vector3[] ReadBounds(string json, string obj, int level)
        {
            int i = json.IndexOf("\"" + obj + "\"", System.StringComparison.Ordinal);
            i = json.IndexOf("\"" + level + "\"", i, System.StringComparison.Ordinal);
            var nums = new List<float>();
            i = json.IndexOf('[', i);
            while (nums.Count < 6)
            {
                while (!(char.IsDigit(json[i]) || json[i] == '-')) i++;
                int j = i; while (char.IsDigit(json[j]) || "-.eE+".IndexOf(json[j]) >= 0) j++;
                nums.Add(float.Parse(json.Substring(i, j - i), System.Globalization.CultureInfo.InvariantCulture));
                i = j;
            }
            return new[] { new Vector3(nums[0], nums[1], nums[2]), new Vector3(nums[3], nums[4], nums[5]) };
        }

        // indicative render cost: one reused 1920x1080 target, GPU sync every frame, three interleaved rounds (batch mode, not a profiler capture)
        static void Cost(Vector3 mc)
        {
            SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 7f, .4f);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
            for (int round = 0; round < 3; round++)
                foreach (var st in round % 2 == 0 ? States : States.Reverse().ToArray())
                {
                    Pose(st, 100);
                    cam.targetTexture = rt;
                    var sw = new System.Diagnostics.Stopwatch();
                    for (int i = -5; i < 60; i++)
                    {
                        if (i == 0) sw.Start();
                        cam.Render();
                        RenderTexture.active = rt; px.ReadPixels(new Rect(960, 540, 1, 1), 0, 0); RenderTexture.active = null;
                    }
                    sw.Stop();
                    cam.targetTexture = null;
                    var all = root.GetComponentsInChildren<Renderer>().Concat(proxy ? proxy.GetComponentsInChildren<Renderer>() : new Renderer[0]).Where(r => r.enabled).ToArray();
                    int slots = all.Sum(r => r.sharedMaterials.Length), passes = all.Sum(r => r.sharedMaterials.Where(m => m).Sum(m => m.passCount));
                    Debug.Log($"[C1] cost round {round} {st} renderers {all.Length} materialSlots {slots} shaderPassesSum {passes} msPerFrame {sw.Elapsed.TotalMilliseconds / 60.0:0.00}");
                }
            Object.DestroyImmediate(rt); Object.DestroyImmediate(px);
        }

        public static void Run()
        {
            Directory.CreateDirectory(Out);
            Configure();
            EditorSceneManager.OpenScene("Assets/Scenes/Experimental/Suiyue_R8_T1_Test.unity");
            var existing = GameObject.Find("Suiyue_R8_T1"); if (existing) Object.DestroyImmediate(existing);
            cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .72f); cam.nearClipPlane = 0.003f; cam.farClipPlane = 20f;
            bool costOnly = System.Environment.GetEnvironmentVariable("C1_COST_ONLY") == "1";
            Pose("Baseline", 0);
            var U = Baked(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Teeth_Upper"));
            var L = Baked(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Teeth_Lower"));
            var uc = U.Where(v => Mathf.Abs(v.x) < 0.0025f).ToArray();
            var mc = new Vector3(0, (U.Max(v => v.y) + L.Min(v => v.y)) * 0.5f, (uc.Max(v => v.z) + U.Min(v => v.z)) * 0.5f);
            Debug.Log($"[C1] camera target {mc.ToString("F5")}");
            if (mc.y < 1.4f || mc.y > 1.6f) throw new System.Exception("[C1] camera target not at the mouth");
            foreach (var st in costOnly ? new string[0] : States)
                foreach (int a in new[] { 0, 25, 50, 75, 100 })
                {
                    Pose(st, a, a == 0);
                    SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 7f, .4f); Snap($"{st}_front_A{a:000}");
                    SuiyuePreview1aDiag.MouthCam(cam, mc, 45, 7f, .4f); Snap($"{st}_q45_A{a:000}");
                    if (a == 100) { SuiyuePreview1aDiag.MouthCam(cam, mc + new Vector3(0, 0.075f, 0), 0, 25f, .8f); Snap($"{st}_head_A{a:000}", 1440, 1440); }
                }
            if (!costOnly) Check();
            Cost(mc);
            if (root) Object.DestroyImmediate(root);
            if (proxy) Object.DestroyImmediate(proxy);
            Debug.Log("[C1] done");
        }
    }
}

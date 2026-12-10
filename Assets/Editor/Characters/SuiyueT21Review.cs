using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>R8-T2.1 acceptance renders (individual high-resolution files). -executeMethod ...SuiyueT21Review.Run   env: T21_OUT (default docs/for-ai/r8_t2_1/unity), T21_TAG (file prefix, e.g. before/after)</summary>
    public static class SuiyueT21Review
    {
        static string Out = System.Environment.GetEnvironmentVariable("T21_OUT") ?? "docs/for-ai/r8_t2_1/unity";
        static string Tag = System.Environment.GetEnvironmentVariable("T21_TAG") ?? "";
        static GameObject cur; static Camera cam; static string Variant = "Final";
        static GameObject Fresh()
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueT1Setup.PrefabPath));
            go.transform.position = Vector3.zero;
            var fc = go.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
            var mir = go.GetComponent<SuiyueBlendShapeMirror>(); if (mir) mir.enabled = false;
            var body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body");
            for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0);
            var an = go.GetComponent<Animator>(); if (an) { an.Play("Idle", 0, 0); an.Update(0f); an.enabled = false; }
            return go;
        }
        static void Pose(float a, string variant = "Final", params string[] hide)
        {
            if (cur != null) Object.DestroyImmediate(cur);
            cur = Fresh();
            foreach (var s in cur.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.name.StartsWith("Suiyue_Teeth") || s.name.StartsWith("Suiyue_Gum"))
                {
                    var mc = new Material(s.sharedMaterial); SuiyueT1Setup.Apply(mc, s.name.StartsWith("Suiyue_Teeth") ? "Teeth" : "Gum", variant); s.sharedMaterial = mc;
                }
                int i = s.sharedMesh != null ? s.sharedMesh.GetBlendShapeIndex("Mouth_A") : -1; if (i >= 0) s.SetBlendShapeWeight(i, a * 100f);
                s.enabled = !hide.Any(h => s.name.StartsWith(h));
            }
        }
        static void Snap(string name, int w = 1920, int h = 1080)
        {
            var rt = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 4; var o = RenderTexture.GetTemporary(w, h, 0);
            cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
            var prev = RenderTexture.active; RenderTexture.active = o; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            File.WriteAllBytes($"{Out}/{Tag}{name}.png", t.EncodeToPNG()); RenderTexture.active = prev; cam.targetTexture = null;
            Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
        }
        static Vector3[] Verts(string smr)
        {
            var s = cur.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == smr); var m = new Mesh(); s.BakeMesh(m);
            var vs = m.vertices.Select(v => s.transform.TransformPoint(v)).ToArray();
            if (vs.Length > 0 && vs.Max(v => Mathf.Abs(v.y)) > 10f) vs = vs.Select(v => v * 0.01f).ToArray();
            return vs;
        }
        // structural checks on the assets actually imported into Unity (T2.2 section 5/6)
        static void Check()
        {
            Pose(0f);
            var all = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(r => r.name.Contains("Teeth") || r.name.Contains("Gum")).OrderBy(r => r.name).ToArray();
            foreach (var r in all)
            {
                var m = r.sharedMesh; var col = m.colors32.Select(c => (c.r, c.g, c.b, c.a)).Distinct().ToArray();
                var bw = m.boneWeights; int badW = bw.Count(w => w.weight0 < 0.999f || r.bones[w.boneIndex0].name.IndexOf("Head") < 0);
                var keys = string.Join(",", Enumerable.Range(0, m.blendShapeCount).Select(i => i + ":" + m.GetBlendShapeName(i)));
                var sh = r.sharedMaterial.shader;
                Debug.Log($"[T22C] {r.name} verts {m.vertexCount} tris {m.triangles.Length / 3} submeshes {m.subMeshCount} materials {r.sharedMaterials.Length} normals {m.normals.Length} tangents {m.tangents.Length} uv {m.uv.Length} colours {string.Join("/", col)} nonHeadWeights {badW} keys [{keys}] shader {sh.name} supported {sh.isSupported} shaderMessages {ShaderUtil.GetShaderMessageCount(sh)} shadows {r.shadowCastingMode}/{r.receiveShadows}");
            }
            var anim = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).FirstOrDefault(a => a.GetComponentsInChildren<SkinnedMeshRenderer>().Any(x => x.name.Contains("Teeth")));
            Debug.Log($"[T22C] animator {(anim ? anim.name : "none")} avatar {(anim && anim.avatar ? anim.avatar.name + " valid=" + anim.avatar.isValid + " human=" + anim.avatar.isHuman : "none")}");
            Vector3[] rest = null; int[] sample = null;
            foreach (var nm in all.Select(x => x.name).ToArray())
            {
                Pose(0f); var base0 = Verts(nm);
                foreach (float a in new[] { .25f, .5f, .75f, 1f })
                {
                    Pose(a); var v = Verts(nm); float max = 0; for (int i = 0; i < v.Length; i++) max = Mathf.Max(max, (v[i] - base0[i]).magnitude);
                    int step = Mathf.Max(1, v.Length / 90); float spread = 0; for (int i = 0; i < v.Length; i += step) for (int j = i + step; j < v.Length; j += step) spread = Mathf.Max(spread, Mathf.Abs((v[i] - v[j]).magnitude - (base0[i] - base0[j]).magnitude));
                    Debug.Log($"[T22C] {nm} A={a:0.00} max displacement {max * 1000:0.000} mm, internal distance change {spread * 1000:0.0000} mm");
                }
            }
            Pose(0f);
        }

        public static void Run()
        {
            Directory.CreateDirectory(Out);
            EditorSceneManager.OpenScene("Assets/Scenes/Experimental/Suiyue_R8_T1_Test.unity");
            var existing = GameObject.Find("Suiyue_R8_T1"); if (existing) Object.DestroyImmediate(existing);
            cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .72f); cam.nearClipPlane = 0.003f; cam.farClipPlane = 20f;
            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).First();
            var sunRot0 = sun.transform.rotation;
            Pose(0f);
            var U = Verts("Suiyue_Teeth_Upper"); var L = Verts("Suiyue_Teeth_Lower");
            var uc = U.Where(v => Mathf.Abs(v.x) < 0.0025f).ToArray(); var lc = L.Where(v => Mathf.Abs(v.x) < 0.002f).ToArray();
            float upEdgeY = uc.Min(v => v.y), upFrontZ = uc.Max(v => v.z), loEdgeY = lc.Max(v => v.y), loFrontZ = lc.Max(v => v.z);
            var mc = new Vector3(0, (U.Max(v => v.y) + L.Min(v => v.y)) * 0.5f, (upFrontZ + U.Min(v => v.z)) * 0.5f);
            Debug.Log($"[T21] upEdgeY {upEdgeY} loEdgeY {loEdgeY} upFrontZ {upFrontZ} loFrontZ {loFrontZ} mc {mc}");
            var upC = U.Where(v => v.x > 0.0085f && v.x < 0.0135f).ToArray(); var cp = new Vector3(0.011f, upEdgeY + 0.0045f, upC.Max(v => v.z) - 0.002f);
            var Body = new[] { "Suiyue_Body", "Suiyue_Hair", "Suiyue_Underwear" };
            // 1-3 gum junction super-close (teeth+gum only, opposing jaw hidden), formal material, final geometry
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower" }).ToArray());
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0, upEdgeY + 0.0062f, upFrontZ - 0.001f), 0, 3.4f, .35f); Snap("1_upper_incisor_gum");
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0, upEdgeY + 0.0062f, upFrontZ - 0.001f), 30, 3.4f, .35f, 12f); Snap("1b_upper_incisor_gum_angle");
            SuiyuePreview1aDiag.MouthCam(cam, cp, 35, 4.2f, .35f); Snap("3_canine_premolar_gum_upper");
            SuiyuePreview1aDiag.MouthCam(cam, cp + new Vector3(0.012f, 0f, -0.006f), 70, 4.2f, .35f); Snap("3b_premolar_molar_gum_upper_side");
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Upper", "Suiyue_Gum_Upper" }).ToArray());
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0, loEdgeY - 0.0045f, loFrontZ - 0.001f), 0, 3.4f, .35f, 0f); Snap("2_lower_incisor_gum");
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0.010f, loEdgeY - 0.0042f, loFrontZ - 0.003f), 35, 4.2f, .35f); Snap("3c_canine_premolar_gum_lower");
            // 4 rear teeth inside + occlusal surfaces
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower" }).ToArray());
            float occZ = upFrontZ - 0.012f; sun.transform.rotation = Quaternion.Euler(-55f, 160f, 0f);
            cam.transform.position = new Vector3(0, mc.y - 0.08f, occZ); cam.transform.LookAt(new Vector3(0, mc.y, occZ), Vector3.back); cam.fieldOfView = 30f; Snap("4_upper_occlusal_surface");
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Upper", "Suiyue_Gum_Upper" }).ToArray());
            sun.transform.rotation = Quaternion.Euler(60f, 150f, 0f);
            cam.transform.position = new Vector3(0, mc.y + 0.08f, occZ); cam.transform.LookAt(new Vector3(0, mc.y, occZ), Vector3.back); cam.fieldOfView = 30f; Snap("4b_lower_occlusal_surface");
            sun.transform.rotation = sunRot0;
            // rear teeth seen from the tongue side (dentition only)
            sun.transform.rotation = Quaternion.Euler(25f, 255f, 0f);
            Pose(1f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Upper", "Suiyue_Gum_Upper" }).ToArray());
            var rl = new Vector3(0.015f, loEdgeY - 0.008f, upFrontZ - 0.020f);
            cam.transform.position = rl + new Vector3(-0.040f, 0.022f, 0.012f); cam.transform.LookAt(rl); cam.fieldOfView = 28f; Snap("4c_rear_teeth_inside_A100");
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower" }).ToArray());
            var ru = new Vector3(0.015f, upEdgeY + 0.004f, upFrontZ - 0.020f);
            cam.transform.position = ru + new Vector3(-0.040f, -0.022f, 0.012f); cam.transform.LookAt(ru); cam.fieldOfView = 28f; Snap("4d_upper_rear_teeth_inside");
            sun.transform.rotation = sunRot0;
            // 5 strict side view: dentition only, rest
            Pose(0f, "Final", Body);
            SuiyuePreview1aDiag.MouthCam(cam, mc + new Vector3(0, 0, -0.012f), 90, 6.5f, .4f); Snap("5_dentition_side_rest");
            SuiyuePreview1aDiag.MouthCam(cam, mc + new Vector3(0, 0, -0.012f), 90, 6.5f, .4f); 
            // 6/7 head renders
            foreach (float a in new[] { 0f, .25f, .5f, .75f, 1f })
            {
                Pose(a); var fc = new Vector3(0, mc.y + 0.075f, mc.z);
                SuiyuePreview1aDiag.MouthCam(cam, fc, 0, 25f, .8f); Snap($"6_head_A{(int)(a * 100)}", 1440, 1440);
                SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 7f, .4f); Snap($"8_mouth_front_A{(int)(a * 100)}");
                SuiyuePreview1aDiag.MouthCam(cam, mc, 45, 7f, .4f); Snap($"8_mouth_45_A{(int)(a * 100)}");
            }
            // 9 real-material multi-light comparison (final vs legacy), A=50 mouth close-up
            int k = 0;
            foreach (var yaw in new[] { 155f, 90f, 215f, 20f, 270f })
            {
                sun.transform.rotation = Quaternion.Euler(32f, yaw, 0f);
                foreach (var v in new[] { "Final", "LegacyC" })
                {
                    Pose(.5f, v); SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 6f, .4f); Snap($"9_light{(int)yaw}_{v}_A50_front", 1280, 800);
                }
                Pose(1f, "Final"); SuiyuePreview1aDiag.MouthCam(cam, mc, 40, 6f, .4f); Snap($"9_light{(int)yaw}_Final_A100_45", 1280, 800);
                k++;
            }
            sun.transform.rotation = sunRot0;
            // 11 interdental papillae (same camera before/after), 12 matte / gloss / recommended under identical conditions
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower" }).ToArray());
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0, upEdgeY + 0.0050f, upFrontZ - 0.001f), 0, 2.1f, .35f, 0f); Snap("11_papilla_upper_front");
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0.004f, upEdgeY + 0.0050f, upFrontZ - 0.002f), 28, 2.1f, .35f); Snap("11b_papilla_upper_angle");
            Pose(0f, "Final", Body.Concat(new[] { "Suiyue_Teeth_Upper", "Suiyue_Gum_Upper" }).ToArray());
            SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0, loEdgeY - 0.0035f, loFrontZ - 0.001f), 0, 2.1f, .35f, 0f); Snap("11c_papilla_lower_front");
            foreach (var v in new[] { "Matte", "Gloss", "Final" })
            {
                Pose(0f, v, Body.Concat(new[] { "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower" }).ToArray());
                SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0.0045f, upEdgeY + 0.0045f, upFrontZ - 0.002f), 22, 3.2f, .35f); Snap($"12_material_close_{v}", 1280, 800);
                Pose(.5f, v); SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 6f, .4f); Snap($"12_material_face_{v}", 1280, 800);
            }
            // channel isolation on a tooth/gum close-up (formal geometry)
            foreach (var v in new[] { "Albedo", "Geo", "NormalMap", "Blinn", "Wide", "Final", "LegacyA", "LegacyC" })
            {
                Pose(0f, v, Body.Concat(new[] { "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower" }).ToArray());
                SuiyuePreview1aDiag.MouthCam(cam, new Vector3(0.0045f, upEdgeY + 0.0035f, upFrontZ - 0.002f), 22, 3.0f, .35f); Snap($"10_channel_{v}", 1280, 800);
            }
            if (cur != null) Object.DestroyImmediate(cur);
            Check();
            foreach (var kind in new[] { "Teeth", "Gum" }) SuiyueT1Setup.Apply(AssetDatabase.LoadAssetAtPath<Material>($"Assets/Models/Characters/Suiyue/T1/Materials/Suiyue_{kind}_T1.mat"), kind, "Final");
            Debug.Log("[T21] done");
            EditorApplication.Exit(0);
        }
    }
}

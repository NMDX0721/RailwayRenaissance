using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// Same-camera, same-light skin shading isolation renders for Suiyue (SSS 0.14/0.035/0, albedo unlit,
    /// solid skin, no shadow/spec/rim, world normal, no normal map). Output: Library/SuiyueSkinIsolation.
    /// </summary>
    public static class SuiyueSkinIsolation
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string OutDir = "Library/SuiyueSkinIsolation";
        const string AlbedoPath = "Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png";

        public static void Run() { RunImpl(false); }
        public static void RunBlink() { RunImpl(true); }

        static void RunImpl(bool blink)
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);

            var sunGo = new GameObject("KeySun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.0f; sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.shadows = LightShadows.Soft; sunGo.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.28f; fill.color = new Color(0.84f, 0.90f, 1.0f);
            fill.shadows = LightShadows.None; fillGo.transform.rotation = Quaternion.Euler(20f, -45f, 0f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var suiyue = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            SkinnedMeshRenderer body = null;
            foreach (var smr in suiyue.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.name == "Suiyue_Body") body = smr;
            if (body == null) { Debug.LogError("[SkinIsolation] no Suiyue_Body"); EditorApplication.Exit(1); return; }
            var original = body.sharedMaterials;

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.92f, 0.92f, 0.94f, 1f);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0.065f, 1.55f, 0.96f);
            cam.transform.LookAt(new Vector3(0f, 1.525f, 0f)); cam.fieldOfView = 23f;
            string suffix = "";
            if (blink)
            {
                cam.transform.position = new Vector3(0f, 1.545f, 0.60f);
                cam.transform.LookAt(new Vector3(0f, 1.545f, 0f)); cam.fieldOfView = 12f;
                int bi = body.sharedMesh.GetBlendShapeIndex("Blink");
                if (bi >= 0) body.SetBlendShapeWeight(bi, 100f);
                suffix = "_blink";
            }

            var toon = original[0];
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            Material Clone(System.Action<Material> edit)
            {
                var m = new Material(toon);
                edit?.Invoke(m);
                return m;
            }
            var skinColor = new Color(0.80f, 0.66f, 0.60f, 1f);
            Material Unlit(Texture tex)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); return m;
            }

            var variants = new (string name, Material mat, bool shadows)[]
            {
                ("Z_current_material", Clone(null), true),
                ("A_sss_0.14", Clone(m => m.SetFloat("_SssIntensity", 0.14f)), true),
                ("B_sss_0.035", Clone(m => m.SetFloat("_SssIntensity", 0.035f)), true),
                ("C_sss_0", Clone(m => m.SetFloat("_SssIntensity", 0f)), true),
                ("D_albedo_unlit", Unlit(albedo), true),
                ("E_solid_skin_lit", Clone(m => { m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", skinColor); }), true),
                ("F_solid_skin_noshadow_nospec_norim_nosss", Clone(m =>
                    {
                        m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", skinColor);
                        m.SetFloat("_SssIntensity", 0f); m.SetFloat("_SpecIntensity", 0f); m.SetFloat("_RimIntensity", 0f);
                    }), false),
                ("G_world_normal", new Material(Shader.Find("RailwayRenaissance/Debug/WorldNormal")), true),
                ("H_full_no_shadow", Clone(m => m.SetFloat("_SssIntensity", 0.035f)), false),
                ("I_full_no_normalmap", Clone(m => { m.SetFloat("_SssIntensity", 0.035f); m.SetTexture("_BumpMap", null); }), true),
                ("J_albedo_only_lit_no_sss_spec_rim", Clone(m =>
                    {
                        m.SetFloat("_SssIntensity", 0f); m.SetFloat("_SpecIntensity", 0f); m.SetFloat("_RimIntensity", 0f);
                    }), true),
            };

            const int w = 900, h = 1200;
            { body.sharedMaterials = original; cam.targetTexture = RenderTexture.GetTemporary(w, h, 24); cam.Render(); var t0 = cam.targetTexture; cam.targetTexture = null; RenderTexture.ReleaseTemporary(t0); }
            foreach (var v in variants)
            {
                var mats = (Material[])original.Clone();
                mats[0] = v.mat;
                body.sharedMaterials = mats;
                sun.shadows = v.shadows ? LightShadows.Soft : LightShadows.None;
                var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                var outRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                Graphics.Blit(rt, outRt);
                var prev = RenderTexture.active;
                RenderTexture.active = outRt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, v.name + suffix + ".png"), tex.EncodeToPNG());
                RenderTexture.active = prev; cam.targetTexture = null;
                Object.DestroyImmediate(tex);
                RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(outRt);
                Debug.Log("[SkinIsolation] wrote " + v.name);
            }
            Debug.Log("[SkinIsolation] done");
            EditorApplication.Exit(0);
        }
    }
}

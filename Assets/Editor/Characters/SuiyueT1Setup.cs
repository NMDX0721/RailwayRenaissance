using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>R8-T1 teeth experiment: texture import, materials (RRAnimeToon, teeth/gum), experimental prefab, test scene.
    /// Run: -executeMethod RailwayRenaissance.Characters.EditorTools.SuiyueT1Setup.Run</summary>
    public static class SuiyueT1Setup
    {
        const string Dir = "Assets/Models/Characters/Suiyue/T1";
        public const string PrefabPath = "Assets/Prefabs/Characters/Experimental/Suiyue_R8_T1.prefab";
        const string ScenePath = "Assets/Scenes/Experimental/Suiyue_R8_T1_Test.unity";

        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var f in new[] { "Teeth", "Gum" })
            {
                SetTex($"{Dir}/Textures/Suiyue_{f}_T1_Albedo.png", false);
                SetTex($"{Dir}/Textures/Suiyue_{f}_T1_Normal.png", true);
            }
            var toon = Shader.Find("RailwayRenaissance/AnimeToon");
            var teeth = Mat($"{Dir}/Materials/Suiyue_Teeth_T1.mat", toon, "Teeth");
            var gum = Mat($"{Dir}/Materials/Suiyue_Gum_T1.mat", toon, "Gum");
            AssetDatabase.SaveAssets();

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.StartsWith("Suiyue_Teeth")) smr.sharedMaterials = new[] { teeth };
                else if (smr.name.StartsWith("Suiyue_Gum")) smr.sharedMaterials = new[] { gum };
                if (smr.name.StartsWith("Suiyue_Teeth") || smr.name.StartsWith("Suiyue_Gum"))
                { smr.shadowCastingMode = ShadowCastingMode.On; smr.receiveShadows = true; smr.updateWhenOffscreen = true; }
            }
            if (root.GetComponent<SuiyueBlendShapeMirror>() == null) root.AddComponent<SuiyueBlendShapeMirror>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("[T1Setup] prefab updated; SMRs: " + string.Join(",", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => s.name + "(" + s.sharedMesh?.vertexCount + ")")));

            Directory.CreateDirectory("Assets/Scenes/Experimental");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f); RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("KeySun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1f; sun.color = new Color(1f, .96f, .9f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = .28f; fill.color = new Color(.84f, .9f, 1f); fill.transform.rotation = Quaternion.Euler(20f, -45f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Ground"; ground.transform.localScale = new Vector3(.6f, 1f, .6f);
            var cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.transform.position = new Vector3(0, 1.2f, 3f); cam.transform.LookAt(new Vector3(0, 1f, 0));
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)); inst.name = "Suiyue_R8_T1";
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            Debug.Log("[T1Setup] scene saved " + ScenePath);
            EditorApplication.Exit(0);
        }

        static void SetTex(string path, bool normal)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal; ti.mipmapEnabled = true; ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.anisoLevel = 8;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        /// <summary>Teeth/gum shading variants (RRAnimeToon): A = first T1 look (strong porcelain highlight), B = soft low-spec, C = slight enamel gloss anime (chosen).
        /// Vertex colour (0,1,0,1): R=faceMask 0 -> face normal/skin-soft paths off; G=hairMask 1 -> enables material normal strength, the Blinn spec term (_HairSpecIntensity*0.45) AND the
        /// anisotropic 'angel ring' term (glint^_HairAnisoTightness * _HairSpecIntensity*0.65): with a low tightness that term is a broad wash over every lit face, so C pushes tightness high.
        /// G also selects _HairShadowColor (set = _ShadowColor), the 0.14 ambient floor, hair-only features (all zeroed) and disables _SssColor / skin-soft (R=0,G=1).</summary>
        public static void Apply(Material m, string kind, string variant)
        {
            bool teeth = kind == "Teeth";
            m.SetFloat("_NormalScale", teeth ? 0.32f : 0.30f);
            m.SetFloat("_ShadowThreshold", 0.36f); m.SetFloat("_ShadowSmooth", 0.2f);
            m.SetColor("_SpecColor", Color.white); m.SetFloat("_SmoothnessScale", 1f);
            m.SetFloat("_RimIntensity", 0.04f); m.SetFloat("_AmbientFloor", 0.28f);
            switch (variant)
            {
                case "A": m.SetFloat("_HairSpecIntensity", teeth ? 0.55f : 0.30f); m.SetFloat("_SpecSmoothness", teeth ? 56f : 24f); m.SetFloat("_HairAnisoTightness", 40f); m.SetFloat("_RimIntensity", 0.06f); break;
                case "B": m.SetFloat("_HairSpecIntensity", teeth ? 0.10f : 0.06f); m.SetFloat("_SpecSmoothness", 24f); m.SetFloat("_HairAnisoTightness", 900f); break;
                default:  m.SetFloat("_HairSpecIntensity", teeth ? 0.34f : 0.12f); m.SetFloat("_SpecSmoothness", teeth ? 90f : 30f); m.SetFloat("_HairAnisoTightness", 900f); break;
            }
        }

        static Material Mat(string path, Shader toon, string kind)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(toon); AssetDatabase.CreateAsset(m, path); }
            m.shader = toon;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/Suiyue_{kind}_T1_Albedo.png"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/Suiyue_{kind}_T1_Normal.png"));
            m.SetColor("_BaseColor", Color.white);
            // Vertex colour of teeth/gum = (R 0, G 1): hairMask 1 -> enables specular + the material normal strength; the hair-only features are neutralised here
            var shadow = kind == "Teeth" ? new Color(0.84f, 0.79f, 0.80f) : new Color(0.80f, 0.55f, 0.56f);
            m.SetColor("_ShadowColor", shadow); m.SetColor("_HairShadowColor", shadow);
            m.SetFloat("_HairSatin", 0f); m.SetFloat("_HairDepth", 0f); m.SetFloat("_HairHemi", 0f); m.SetFloat("_HairSoft", 0f); m.SetFloat("_HairRootDark", 0f);
            m.SetFloat("_ScalpCap", 0f); m.SetFloat("_ScalpDebug", 0f); m.SetColor("_HairRingTint", Color.white);
            m.SetFloat("_SkinForm", 0f); m.SetFloat("_UseIris", 0f); m.SetFloat("_Cutoff", 0f); m.SetFloat("_OutlineWidth", 0f);
            Apply(m, kind, "C");
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

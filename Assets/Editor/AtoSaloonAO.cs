using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Adds screen-space ambient occlusion to the Forward+ renderer used by the saloon camera, so seat bases, rack edges and
// wall joints get contact darkening. Idempotent. Run: Unity -executeMethod AtoSaloonAO.Batch
public static class AtoSaloonAO
{
    const string Path = "Assets/Settings/URP/NF5KForwardPlus.asset";
    public static void Menu() { Apply(); }
    public static void Batch() { Apply(); EditorApplication.Exit(0); }

    public static void Apply()
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(Path);
        if (data == null) { Debug.LogError("AO: renderer data missing"); return; }
        ScreenSpaceAmbientOcclusion ssao = null;
        foreach (var f in data.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion s) ssao = s;
        if (ssao == null)
        {
            ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); ssao.name = "SaloonSSAO";
            AssetDatabase.AddObjectToAsset(ssao, data);
            var so = new SerializedObject(data); var list = so.FindProperty("m_RendererFeatures");
            list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ssao;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        var sso = new SerializedObject(ssao);
        void F(string n, float v) { var p = sso.FindProperty("m_Settings." + n); if (p != null) p.floatValue = v; else Debug.LogWarning("AO: missing " + n); }
        F("Intensity", .8f); F("Radius", .22f); F("Falloff", 60f); F("DirectLightingStrength", .15f);
        var src = sso.FindProperty("m_Settings.Source"); if (src != null) src.enumValueIndex = 1;   // DepthNormals
        sso.ApplyModifiedPropertiesWithoutUndo();
        ssao.SetActive(true);
        EditorUtility.SetDirty(ssao); EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
        Debug.Log("AO applied, features=" + data.rendererFeatures.Count);
    }
}

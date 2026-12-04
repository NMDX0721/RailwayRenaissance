using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class VNDengliPreviewSetup
{
    private const string RendererPath = "Assets/Settings/URP/UniversalRenderer.asset";
    private const string BaseFolder = "Assets/Resources/VNPortraits/Dengli/";
    private const string AbFolder = "Assets/Resources/VNPortraits/DengliAB/";

    [MenuItem("Tools/VN/Dengli/Enable Live2D preview")]
    public static void EnablePreview()
    {
        Prepare(importAb: false);
        PlayerPrefs.DeleteKey(VNDengliPortrait.AbCandidateKey);
        PlayerPrefs.SetInt(VNDengliPortrait.EnableKey, 1);
    }

    [MenuItem("Tools/VN/Dengli/Enable A-B candidate preview")]
    public static void EnableAbPreview()
    {
        Prepare(importAb: true);
        PlayerPrefs.SetInt(VNDengliPortrait.EnableKey, 1);
        PlayerPrefs.SetInt(VNDengliPortrait.AbCandidateKey, 1);
    }

    [MenuItem("Tools/VN/Dengli/Disable Live2D preview")]
    private static void DisablePreview()
    {
        PlayerPrefs.DeleteKey(VNDengliPortrait.EnableKey);
        PlayerPrefs.DeleteKey(VNDengliPortrait.AbCandidateKey);
    }

    [MenuItem("Tools/VN/Dengli/Enable MAvatar preview (浅川灯里 v7)")]
    public static void EnableMavatarPreview()
    {
        PlayerPrefs.SetInt(RailwayRenaissance.VN.Mavatar.VNMavatarPortrait.EnableKey, 1);
    }

    [MenuItem("Tools/VN/Dengli/Disable MAvatar preview")]
    private static void DisableMavatarPreview()
    {
        PlayerPrefs.DeleteKey(RailwayRenaissance.VN.Mavatar.VNMavatarPortrait.EnableKey);
    }

    public static void Prepare(bool importAb = true)
    {
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (renderer == null) throw new InvalidOperationException("The main VN URP renderer is missing.");
        if (!renderer.TryGetRendererFeature<VNSuiyueCubismRenderFeature>(out _))
        {
            var feature = ScriptableObject.CreateInstance<VNSuiyueCubismRenderFeature>();
            feature.name = "VN Suiyue Cubism";
            AssetDatabase.AddObjectToAsset(feature, renderer);
            renderer.rendererFeatures.Add(feature);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
            var serializedRenderer = new SerializedObject(renderer);
            var map = serializedRenderer.FindProperty("m_RendererFeatureMap");
            map.InsertArrayElementAtIndex(map.arraySize);
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            serializedRenderer.ApplyModifiedPropertiesWithoutUndo();
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
        }

        EnsureModelImported(BaseFolder, "dengli.moc3", "dengli.model3.json", "dengli.prefab", "dengli.2048/texture_00.png");
        if (importAb && AssetDatabase.LoadMainAssetAtPath(AbFolder + "dengli_ab.model3.json") != null)
            EnsureModelImported(AbFolder, "dengli_ab.moc3", "dengli_ab.model3.json", "dengli_ab.prefab", "dengli_ab.2048/texture_00.png");
    }

    private static void EnsureModelImported(string folder, string mocFile, string modelFile, string prefabFile, string texRelPath)
    {
        var texPath = folder + texRelPath;
        var atlas = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (atlas == null)
        {
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            atlas = AssetImporter.GetAtPath(texPath) as TextureImporter;
        }
        if (atlas != null && (atlas.maxTextureSize != 2048 || atlas.textureCompression != TextureImporterCompression.Uncompressed))
        {
            atlas.maxTextureSize = 2048;
            atlas.textureCompression = TextureImporterCompression.Uncompressed;
            atlas.SaveAndReimport();
        }

        AssetDatabase.ImportAsset(folder + mocFile, ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(folder + modelFile, ImportAssetOptions.ForceSynchronousImport);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(folder + prefabFile) == null)
            throw new InvalidOperationException("Cubism did not import " + folder + prefabFile);
    }
}

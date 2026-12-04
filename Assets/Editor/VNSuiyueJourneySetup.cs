using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class VNSuiyueJourneySetup
{
    private const string RendererPath = "Assets/Settings/URP/UniversalRenderer.asset";
    private const string ModelFolder = "Assets/Resources/VNPortraits/Suiyue/";

    [MenuItem("Tools/VN/Suiyue/Enable Journey preview")]
    public static void EnablePreview()
    {
        Prepare();
        PlayerPrefs.SetInt(VNSuiyuePortrait.EnableKey, 1);
    }

    [MenuItem("Tools/VN/Suiyue/Disable Journey preview")]
    private static void DisablePreview() => PlayerPrefs.DeleteKey(VNSuiyuePortrait.EnableKey);

    public static void Prepare()
    {
        Prepare(4096);
    }

    internal static void Prepare(int atlasSize)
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

        var atlas = AssetImporter.GetAtPath(ModelFolder + "texture_00.png") as TextureImporter;
        if (atlas == null) throw new InvalidOperationException("Suiyue texture is missing.");
        if (atlas.maxTextureSize != atlasSize || atlas.textureCompression != TextureImporterCompression.Uncompressed)
        {
            atlas.maxTextureSize = atlasSize;
            atlas.textureCompression = TextureImporterCompression.Uncompressed;
            atlas.SaveAndReimport();
        }
        AssetDatabase.ImportAsset(ModelFolder + "suiyue.model3.json", ImportAssetOptions.ForceSynchronousImport);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "suiyue.prefab") == null)
            throw new InvalidOperationException("Cubism did not import the Suiyue prefab.");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelFolder + "texture_00.png");
        if (texture == null || texture.width != atlasSize || texture.height != atlasSize)
            throw new InvalidOperationException("Suiyue atlas import does not match " + atlasSize);
        Debug.Log($"VN_SUIYUE_ASSETS_READY atlas={texture.width}x{texture.height}");
    }
}

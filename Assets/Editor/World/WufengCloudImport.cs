using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>The painted cloud panoramas holds data, not colour: full size, linear, wrapping only around the compass.</summary>
    sealed class WufengCloudImport : AssetPostprocessor
    {
        // after SpriteImportFixer, which turns every png under Resources into a clamped sprite
        public override int GetPostprocessOrder() => 100;
        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Sky/WF_Cloud")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 8192;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;      // alpha is cover; the colour channels must stay untouched
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}

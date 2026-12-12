using UnityEditor;

// The held tablet (Assets/Resources/Models/Tablet, from tools/tablet/build_tablet.py) is read at run time: HeldTablet fits the
// glass from the Screen__glass mesh's vertices and UVs, so the mesh has to stay readable.
sealed class HeldTabletImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Models/Tablet/")) return;
        var importer = (ModelImporter)assetImporter;
        importer.isReadable = true;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
    }
}

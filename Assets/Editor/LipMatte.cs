using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Luggage-rack lips: satin instead of mirror steel, so the wall-wash and strip lights stop making blown-out highlights on them. Idempotent. Batch: LipMatte.Apply
public static class LipMatte
{
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        const string path = "Assets/Resources/Cab/Passenger_Bin_Lip.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path); int n = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name != "Bin_Lip") continue;
            if (mat == null) { mat = new Material(r.sharedMaterial) { name = "Passenger_Bin_Lip" }; AssetDatabase.CreateAsset(mat, path); }
            r.sharedMaterial = mat; EditorUtility.SetDirty(r); n++;
        }
        if (mat != null) { mat.SetFloat("_Smoothness", .22f); mat.SetFloat("_Metallic", .35f); mat.SetColor("_BaseColor", new Color(.50f, .51f, .53f)); EditorUtility.SetDirty(mat); }
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes();
        Debug.Log("LIPMATTE lips " + n);
        EditorApplication.Exit(0);
    }
}

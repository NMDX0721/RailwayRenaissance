using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Reading lamps: wide soft cone (reaches the headrests, not just the lap). Idempotent. Batch: ReadingSoft.Apply
public static class ReadingSoft
{
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        int n = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.name == "Reading_Spot") { l.spotAngle = 70; l.innerSpotAngle = 30; l.range = 2.4f; EditorUtility.SetDirty(l); n++; }
        foreach (var r in Object.FindObjectsByType<SaloonReadingLights>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { r.spotIntensity = 1.6f; EditorUtility.SetDirty(r); }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes();
        Debug.Log("READSOFT spots " + n);
        EditorApplication.Exit(0);
    }
}

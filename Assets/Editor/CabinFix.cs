using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Removes the specular hot spots on the luggage-rack lips: the under-rack fill points sat right at the glossy lip. Moves them inward and down. Idempotent. Batch: CabinFix.Apply
public static class CabinFix
{
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        int n = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!l.name.StartsWith("Saloon_Rack_Fill_")) continue;
            var p = l.transform.position; float side = Mathf.Sign(l.name.Contains("_L_") ? -1f : 1f);
            // keep the car's own offset: only touch x/y relative to the aisle centre (x=0 for car 1; other cars are rotated/shifted, so work in local space)
            var lp = l.transform.localPosition; lp.x = side * .62f; lp.y = 1.62f; l.transform.localPosition = lp;
            l.range = 2.2f; l.color = new Color(1f, .93f, .82f) * .32f; EditorUtility.SetDirty(l); n++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes();
        Debug.Log("FIX rack fills moved " + n);
        EditorApplication.Exit(0);
    }
}

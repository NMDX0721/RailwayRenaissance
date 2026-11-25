using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Exterior detail pass on car 1's livery (sakura clusters, roof fittings, panel joints). Entry points: ExteriorDetail.Apply (then Car2Build.Build / Car3Build.Build), ExteriorDetail.Diag.
public static class ExteriorDetail
{
    // Refresh sakura + body details on car 1's livery, add the glow driver. Then run Car2Build.Build and Car3Build.Build.
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cb = GameObject.Find("CabInterior_Blockout");
        var lv = cb.transform.Find("Reference_Livery");
        NF5KLivery.RebuildExterior(lv);
        if (lv.GetComponent<RailwayRenaissance.Cab.SakuraGlow>() == null) lv.gameObject.AddComponent<RailwayRenaissance.Cab.SakuraGlow>();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("EXT apply ok, livery children " + lv.childCount);
        EditorApplication.Exit(0);
    }

    public static void Diag()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cb = GameObject.Find("CabInterior_Blockout");
        foreach (var n in new[] { "Roof", "Lower_Blue_Shell", "Window_Sill", "Cream_Waist_Lower", "Red_Waist_Line", "Cream_Waist_Upper", "Blue_Belt_Shell", "Cream_Roof_Edge", "Blue_Cant_Rail", "Right_Passenger_Window_3_Frame", "Right_Passenger_Window_3_Painted_Spandrel", "Right_Passenger_Window_3_Fill" })
            foreach (Transform t in cb.transform) if (t.name == n) { foreach (var r in t.GetComponentsInChildren<Renderer>(true)) Debug.Log("EXT " + n + " b=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2") + " mat=" + r.sharedMaterial.name); break; }
        var lv = cb.transform.Find("Reference_Livery"); int c = 0; foreach (Transform t in lv) c++;
        Debug.Log("EXT livery children " + c);
        EditorApplication.Exit(0);
    }
}

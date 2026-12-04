using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DestDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
        {
            if (t.name != "Dest_Text") continue;
            var c = t.GetComponent<WorldTextDepth>(); var r = t.GetComponent<MeshRenderer>();
            Debug.Log("DT comp=" + (c != null) + " dm=" + (c != null && c.depthMaterial != null ? c.depthMaterial.name : "none") + " font=" + (t.font != null ? t.font.name : "null") + " mat=" + r.sharedMaterial.name + " shader=" + r.sharedMaterial.shader.name);
        }
        EditorApplication.Exit(0);
    }
}

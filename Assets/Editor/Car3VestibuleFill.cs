using System.Collections.Generic;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Car 3 side tail vestibule measured below 0.4 mean brightness: add its wall / floor / panel renderers as diffuse-fill receivers (same remedy as car 1's vestibule). Batch: Car3VestibuleFill.Run
public static class Car3VestibuleFill
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>(); var car3 = GameObject.Find("Car3_Tail");
        var rc = new List<Renderer>();
        foreach (var r in car3.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds; string n = r.name;
            if (b.center.z < 41.3f || b.center.z > 44.4f || Mathf.Abs(b.center.x) > 1.5f || b.max.y > 2.4f) continue;
            if (n.Contains("Livery") || n.Contains("Petal") || n.Contains("Sakura") || n.Contains("Glow") || n.Contains("Bellows") || n.Contains("Sparkle")) continue;
            if (r.transform.parent != null && (r.transform.parent.name.Contains("Livery") || r.transform.parent.name.Contains("Sakura") || r.transform.parent.name == "Destination_Board")) continue;
            rc.Add(r);
        }
        fill.AddReceivers(rc.ToArray()); EditorUtility.SetDirty(fill);
        Debug.Log("CAR3FILL added " + rc.Count + " receivers");
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        EditorApplication.Exit(0);
    }
}

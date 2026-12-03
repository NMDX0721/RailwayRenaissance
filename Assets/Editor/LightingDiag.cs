using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LightingDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var l = Object.FindAnyObjectByType<CabInteriorLighting>();
        foreach (var f in l.Fixtures) if (f.circuit == InteriorLightCircuit.Instrument) Debug.Log("INSTFIX " + (f.light != null ? f.light.name + " " + f.light.transform.position.ToString("F2") : "-") + " diff=" + (f.diffuser != null ? f.diffuser.name : "-") + " car=" + f.car);
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = r.name; if (r.transform.root.name == "Car3_Tail" || r.bounds.center.z > 2.6f) continue;
            if (n.Contains("Lamp") || n.Contains("Indicator") || n.Contains("LED") || n.Contains("Dial") || n.Contains("Light") || n.Contains("Pilot") || n.Contains("Clip") || n.Contains("Timetable") || n.Contains("Board") || n.Contains("Note"))
            { string k = n.Substring(0, Mathf.Min(n.Length, 28)); if (seen.Add(k)) Debug.Log("CABR " + n + " c=" + r.bounds.center.ToString("F2") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + " par=" + (r.transform.parent != null ? r.transform.parent.name : "-")); }
        }
        EditorApplication.Exit(0);
    }
}

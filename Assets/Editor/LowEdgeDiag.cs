using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class LowEdgeDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        foreach (var rootName in new[] { "Car2_Intermediate", "CabInterior_Blockout" })
        {
            var root = GameObject.Find(rootName);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds; if (b.size.z < 3f || b.min.y > .75f || b.max.y < -.9f) continue;
                if (r.name.Contains("Bogie")) continue;
                sb.AppendLine("E " + rootName + " | " + r.name + " | " + (r.transform.parent ? r.transform.parent.name : "-") + " | ymin=" + b.min.y.ToString("F3") + " ymax=" + b.max.y.ToString("F3") + " x=" + b.center.x.ToString("F2") + " xs=" + b.size.x.ToString("F2") + " z=" + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2") + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "-"));
            }
        }
        Debug.Log("LOWEDGE\n" + sb);
        EditorApplication.Exit(0);
    }
}

using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Diagnostics for the car 2 rear counter job: top-level layout and what sits near the car's tail. Batch: Car2Diag.Run
public static class Car2Diag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            sb.AppendLine("ROOT " + go.name + " pos=" + go.transform.position.ToString("F2") + " rot=" + go.transform.eulerAngles.ToString("F0") + " kids=" + go.transform.childCount);
        Debug.Log(sb.ToString());
        sb.Clear();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = t.name;
            if (n.Contains("Car2") || n.Contains("Car_2") || n.Contains("Reference_Livery") || n.Contains("Gangway") || n.Contains("Vestibule") || n.Contains("Interior_Root") || n.Contains("Saloon_Root")) sb.AppendLine("T " + n + " pos=" + t.position.ToString("F2") + " parent=" + (t.parent != null ? t.parent.name : "-") + " kids=" + t.childCount);
        }
        Debug.Log(sb.ToString());
        sb.Clear();
        var car2 = GameObject.Find("Car2_Intermediate");
        foreach (var r in car2.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds; if (b.max.z < 34.0f || b.min.z > 41.2f) continue;
            sb.AppendLine("R " + r.name + " | " + (r.transform.parent != null ? r.transform.parent.name : "-") + " | c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") + " en=" + r.enabled + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
        }
        Debug.Log("CAR2TAIL " + sb.ToString());
        EditorApplication.Exit(0);
    }
}

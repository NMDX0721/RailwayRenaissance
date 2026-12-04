using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class CabDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        var root = GameObject.Find("CabInterior_Blockout");
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds; if (b.center.z < -.9f || b.center.z > 3.2f) continue;
            if (b.size.x > 2f && b.size.y > 1.5f) continue;
            sb.AppendLine("C " + r.name + " | " + (r.transform.parent ? r.transform.parent.name : "-") + " | c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") + " en=" + r.gameObject.activeInHierarchy);
        }
        Debug.Log("CABDIAG\n" + sb);
        EditorApplication.Exit(0);
    }
}

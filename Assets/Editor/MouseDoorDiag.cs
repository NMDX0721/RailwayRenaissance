using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MouseDoorDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        var dm = GameObject.Find("Mouse_Door_Model");
        sb.AppendLine("MODEL pos=" + dm.transform.position.ToString("F3") + " rot=" + dm.transform.eulerAngles.ToString("F1") + " scale=" + dm.transform.lossyScale.ToString("F3"));
        foreach (var t in dm.GetComponentsInChildren<Transform>(true))
        {
            var r = t.GetComponent<Renderer>();
            sb.AppendLine("T " + t.name + " lp=" + t.localPosition.ToString("F3") + " lr=" + t.localEulerAngles.ToString("F1") + " ls=" + t.localScale.ToString("F2") + (r != null ? " bounds c=" + r.bounds.center.ToString("F3") + " s=" + r.bounds.size.ToString("F3") + " en=" + r.enabled : ""));
        }
        Debug.Log("MDOOR\n" + sb);
        EditorApplication.Exit(0);
    }
}

using System.Linq;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Car2Diag2
{
    static string Path(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var p = t.position;
            if ((t.name == "Rack" || t.name == "Wall_Cabinets" || t.name == "Rear_Door_Parts" || t.name == "Toilet_Module_v1" || t.name.StartsWith("Bellows_Ring_0") || t.name == "Gangway_Link_Rig_2" || t.name == "Gangway_Link_Rig" || t.name == "End_A") )
                sb.AppendLine("P " + Path(t) + " pos=" + p.ToString("F2") + " rot=" + t.eulerAngles.ToString("F0") + " scl=" + t.lossyScale.ToString("F2"));
        }
        foreach (var d in Object.FindObjectsByType<GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("D " + Path(d.transform) + " pos=" + d.transform.position.ToString("F2") + " rotY=" + d.transform.eulerAngles.y.ToString("F0") + " off=" + d.openOffset.ToString("F2") + " frame=" + d.frameLocal.ToString("F2") + " locked=" + d.locked);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.transform.position.z > 37f && l.transform.position.z < 41.5f) sb.AppendLine("L " + l.name + " " + l.type + " pos=" + l.transform.position.ToString("F2") + " int=" + l.intensity + " par=" + (l.transform.parent ? l.transform.parent.name : "-"));
        var cil = Object.FindAnyObjectByType<CabInteriorLighting>();
        sb.AppendLine("CIL fixtures " + cil.Fixtures.Length);
        Debug.Log("CAR2D2\n" + sb);
        EditorApplication.Exit(0);
    }
}

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Logs tea-corner geometry overlaps and ceiling clearance, plus directional lights. Batch: PendantDiag.Run
public static class PendantDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        bool Under(Transform t, string g) { for (; t != null; t = t.parent) if (t.name == g) return true; return false; }
        var parts = all.Where(r => Under(r.transform, "Pendants") || Under(r.transform, "Sign_Hanging")).ToArray();
        foreach (var r in parts) Debug.Log("PEND part " + r.transform.parent.parent.name + "/" + r.name + " min=" + r.bounds.min.ToString("F3") + " max=" + r.bounds.max.ToString("F3"));
        var region = new Bounds(); region.SetMinMax(parts[0].bounds.min, parts[0].bounds.max); foreach (var r in parts) region.Encapsulate(r.bounds); region.Expand(new Vector3(.3f, 1.6f, .3f));
        var temp = new System.Collections.Generic.List<GameObject>();
        foreach (var r in all.Where(r => !parts.Contains(r) && r.bounds.Intersects(region)))
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var g = new GameObject("probe:" + r.name); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); g.transform.localScale = r.transform.lossyScale; g.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; temp.Add(g);
        }
        Physics.SyncTransforms(); Physics.queriesHitBackfaces = true;
        foreach (var r in parts.Where(r => r.name.Contains("glass")))
        {
            var c = new Vector3(r.bounds.center.x, 1.85f, r.bounds.center.z);
            foreach (var d in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                foreach (var h in Physics.RaycastAll(c, d, 1.2f).OrderBy(h => h.distance).Take(3)) Debug.Log("PEND ray z=" + c.z.ToString("F2") + " x=" + c.x.ToString("F2") + " dir=" + d + " hit " + h.collider.name + " dist=" + h.distance.ToString("F3") + " y=" + h.point.y.ToString("F3"));
        }
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.type == LightType.Directional))
            Debug.Log("PEND dirlight " + l.name + " enabled=" + l.enabled + " I=" + l.intensity + " mask=" + l.cullingMask + " shadows=" + l.shadows + " fwd=" + l.transform.forward);
        EditorApplication.Exit(0);
    }
}

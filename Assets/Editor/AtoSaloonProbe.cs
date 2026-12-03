using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AtoSaloonProbe
{
    // Groups the renderers hanging in the saloon ceiling zone (y > 1.9, z 2..17, |x| < 1.4) by name so stray fittings can be identified.
    public static void Batch()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var groups = new Dictionary<string, (int n, Vector3 c, Vector3 s, string mat)>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r.gameObject.layer != 30) continue;
            var c = r.bounds.center;
            if (c.y < 1.9f || c.z < 2f || c.z > 17f || Mathf.Abs(c.x) > 1.4f || r.bounds.size.z > 8f) continue;
            string key = r.name.Replace("(Clone)", "") + " <" + (r.transform.parent != null ? r.transform.parent.name : "-") + ">";
            var mat = r.sharedMaterial != null ? r.sharedMaterial.name : "null";
            groups[key] = groups.TryGetValue(key, out var g) ? (g.n + 1, g.c, g.s, g.mat) : (1, c, r.bounds.size, mat);
        }
        foreach (var kv in groups) Debug.Log("PROBE " + kv.Value.n + " x " + kv.Key + " first@" + kv.Value.c.ToString("F2") + " size=" + kv.Value.s.ToString("F2") + " mat=" + kv.Value.mat);
        EditorApplication.Exit(0);
    }
}

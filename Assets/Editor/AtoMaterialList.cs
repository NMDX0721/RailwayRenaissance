using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class AtoMaterialList
{
    public static void Batch()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var d = new Dictionary<Material, int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials) if (m != null) d[m] = d.GetValueOrDefault(m) + 1;
        foreach (var kv in d.OrderByDescending(k => k.Value))
        {
            var m = kv.Key; bool b = m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null;
            Debug.Log("MATLIST " + kv.Value + " " + m.name + " sm=" + (m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("0.00") : "-") + " me=" + (m.HasProperty("_Metallic") ? m.GetFloat("_Metallic").ToString("0.00") : "-") + " bump=" + b + " " + AssetDatabase.GetAssetPath(m));
        }
        EditorApplication.Exit(0);
    }
}

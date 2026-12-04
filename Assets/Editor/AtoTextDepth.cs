using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using RailwayRenaissance.Cab;

// Gives every world-space TextMesh in the open scene the depth-tested text material (signs no longer show through walls and roofs).
public static class AtoTextDepth
{
    public static int Apply()
    {
        var sh = Shader.Find("RR/WorldText"); if (sh == null) { Debug.LogError("TEXTDEPTH: shader RR/WorldText missing"); return 0; }
        var mats = new Dictionary<Font, Material>(); int n = 0;
        foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
        {
            if (tm.font == null || tm.GetComponent<CabWorldLabel>() != null) continue;
            var mr = tm.GetComponent<MeshRenderer>(); if (mr == null) continue;
            if (!mats.TryGetValue(tm.font, out var m))
            {
                string path = "Assets/Resources/Cab/WorldText_" + tm.font.name + ".mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
                m.mainTexture = tm.font.material.mainTexture; EditorUtility.SetDirty(m); mats[tm.font] = m;
            }
            var c = tm.GetComponent<WorldTextDepth>(); if (c == null) c = tm.gameObject.AddComponent<WorldTextDepth>();
            c.depthMaterial = m; mr.sharedMaterial = m; n++;
        }
        Debug.Log("TEXTDEPTH applied to " + n + " TextMesh objects");
        return n;
    }
}

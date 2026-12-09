#if UNITY_EDITOR
using System.IO; using System.Text; using UnityEditor; using UnityEngine;
namespace RailwayRenaissance.Characters.EditorTools
{
    // HairLab V2: read-only export of the official fitted hair mesh to OBJ (Blender-side diagnostics). Writes only to Library/HairV2.
    public static class SuiyueHairV2Export
    {
        public static void Run()
        {
            var m = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Characters/Suiyue/Suiyue_Hair_Fit.asset");
            var sb = new StringBuilder(); var v = m.vertices; var uv = m.uv; var t = m.triangles;
            foreach (var p in v) sb.AppendLine($"v {p.x:F6} {p.y:F6} {p.z:F6}");
            foreach (var u in uv) sb.AppendLine($"vt {u.x:F5} {u.y:F5}");
            for (int i = 0; i < t.Length; i += 3) sb.AppendLine($"f {t[i]+1}/{t[i]+1} {t[i+1]+1}/{t[i+1]+1} {t[i+2]+1}/{t[i+2]+1}");
            Directory.CreateDirectory("Library/HairV2"); File.WriteAllText("Library/HairV2/fit_unity.obj", sb.ToString());
            Debug.Log($"HAIRV2_EXPORT verts={v.Length} tris={t.Length/3} uv={uv.Length} sub={m.subMeshCount} bw={m.boneWeights.Length}");
        }
    }
}
#endif

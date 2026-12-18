using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>EyeLab E1.0-A: which BlendShape deltas does Unity's FBX importer keep? Reads an isolated lab FBX (Assets/Experimental/EyeLabE10).</summary>
    public static class SuiyueEyeLabThreshold
    {
        public static void Run()
        {
            var sb = new StringBuilder(); foreach (var f in new[] { "thr", "thr_big" }) foreach (var nrm in new[] { ModelImporterNormals.Import, ModelImporterNormals.None }) { string p = $"Assets/Experimental/EyeLabE10/ThresholdTest/{f}.fbx"; sb.AppendLine($"=== {f}, blendShapeNormals {nrm}"); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); var imp0 = (ModelImporter)AssetImporter.GetAtPath(p); imp0.importBlendShapeNormals = nrm == ModelImporterNormals.None ? ModelImporterNormals.None : ModelImporterNormals.Calculate; imp0.SaveAndReimport();
            var imp = (ModelImporter)AssetImporter.GetAtPath(p); sb.AppendLine($"importer: globalScale {imp.globalScale}, useFileScale {imp.useFileScale}, weld {imp.weldVertices}, meshCompression {imp.meshCompression}, importBlendShapeNormals {imp.importBlendShapeDeformPercent}, blendShapeNormalImportMode {imp.importBlendShapeNormals}");
            var m = System.Array.Find(AssetDatabase.LoadAllAssetsAtPath(p), o => o is Mesh) as Mesh;
            var bx = m.bounds; sb.AppendLine($"mesh verts {m.vertexCount}, shapes {m.blendShapeCount}, bounds size {bx.size}");
            var d = new Vector3[m.vertexCount]; var n = new Vector3[m.vertexCount]; var t = new Vector3[m.vertexCount]; m.GetBlendShapeFrameVertices(0, 0, d, n, t);
            var v = m.vertices; float[] src = { 0.00005f, 0.0001f, 0.0002f, 0.0005f, 0.0008f, 0.0009f, 0.00095f, 0.00099f, 0.00101f, 0.0011f, 0.002f, 0.005f };
            // each triangle's first vertex: find by order (welding keeps triangles separate)
            for (int i = 0; i < d.Length; i++) if (d[i].magnitude > 0) sb.AppendLine($"vertex {i} kept delta magnitude {d[i].magnitude:E3} (unity local units)");
            sb.AppendLine("source deltas (Blender metres): " + string.Join(", ", src));
            
            }
            System.IO.File.WriteAllText("Library/E10/threshold.txt", sb.ToString()); Debug.Log("[B3] threshold done\n" + sb); EditorApplication.Exit(0);
        }
    }
}

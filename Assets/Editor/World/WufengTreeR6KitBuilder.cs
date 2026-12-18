using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>生成运行时乔木资源包 Resources/Vegetation/WF_TreeR6_Kit.prefab：只引用冻结的 R6 / Meshy R3 网格与 Meshy R5 材质，不修改它们。</summary>
    public static class WufengTreeR6KitBuilder
    {
        const string R6 = "Assets/Models/World/CamphorProto/WF_Camphor_R6.fbx";
        const string Mf = "Assets/Models/World/MeshyFoliage/";
        const string MeshyMat = "Assets/Materials/World/Wufeng_Meshy_Broadleaf_R5.mat";
        const string Out = "Assets/Resources/Vegetation/WF_TreeR6_Kit.prefab";

        [MenuItem("Tools/Wufeng/Build Tree R6 Kit")]
        public static void Build()
        {
            var root = new GameObject("WF_TreeR6_Kit");
            var meshes = AssetDatabase.LoadAllAssetsAtPath(R6).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var age in new[] { "young", "mature", "old" })
                for (int l = 0; l < 3; l++)
                {
                    string n = $"VEG_camphorR6_{age}_L{l}";
                    if (!meshes.TryGetValue(n, out var m)) throw new System.Exception("missing mesh " + n);
                    var c = new GameObject(n); c.transform.SetParent(root.transform, false); c.AddComponent<MeshFilter>().sharedMesh = m;
                }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MeshyMat);
            for (int l = 0; l < 3; l++)
            {
                var m = AssetDatabase.LoadAllAssetsAtPath($"{Mf}WF_Meshy_Broadleaf_Tree_R3_LOD{l}.fbx").OfType<Mesh>().FirstOrDefault();
                if (m == null) throw new System.Exception("missing meshy LOD" + l);
                var c = new GameObject("MESHY_L" + l); c.transform.SetParent(root.transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = m; c.AddComponent<MeshRenderer>().sharedMaterial = mat;
                c.GetComponent<MeshRenderer>().enabled = false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Out));
            PrefabUtility.SaveAsPrefabAsset(root, Out);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("TREE_R6_KIT_OK " + Out);
        }
    }
}

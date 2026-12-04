using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using RailwayRenaissance.World;

public static class TuanziRigImport
{
    const float StandingHeightM = .24f;
    const string Dir = "Assets/Models/Meshy/Tuanzi/";
    public static void Build()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(Dir + "Tuanzi.fbx");
        importer.animationType = ModelImporterAnimationType.Legacy;
        importer.importAnimation = true;
        importer.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
        var root = new GameObject("Tuanzi");
        try
        {
            var mesh = UnityEngine.Object.Instantiate(model, root.transform);
            var skins = mesh.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length == 0 || skins.Any(s => s.bones.Length == 0)) throw new Exception("Missing weighted skeleton");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Tuanzi.mat");
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, Dir + "Tuanzi.mat");
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Tuanzi.png"));
            mat.SetFloat("_Smoothness", .3f);
            EditorUtility.SetDirty(mat);
            foreach (var skin in skins)
            {
                skin.sharedMaterials = skin.sharedMaterials.Select(_ => mat).ToArray();
            }
            Bounds bounds = MeasureGeometry(skins);
            if (bounds.size.y <= 0f) throw new Exception("Missing standing geometry");
            float scale = StandingHeightM / bounds.size.y;
            mesh.transform.localScale *= scale;
            mesh.transform.localPosition = (mesh.transform.localPosition -
                new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)) * scale;
            bounds = MeasureGeometry(skins);
            if (Mathf.Abs(bounds.size.y - StandingHeightM) > .001f || Mathf.Abs(bounds.min.y) > .001f)
                throw new Exception($"Unexpected Tuanzi standing bounds {bounds}");
            Debug.Log($"TUANZI_SIZE_OK height={bounds.size.y:F4}m feetY={bounds.min.y:F4}m");
            var avatar = root.AddComponent<CorridorMouseAvatar>();
            avatar.rig = mesh.GetComponentInChildren<Animation>();
            avatar.rig.playAutomatically = false;
            avatar.rig.wrapMode = WrapMode.Loop;
            var states = avatar.rig.Cast<AnimationState>().ToArray();
            avatar.walking = states.Single(s => s.name.IndexOf("Walking", StringComparison.OrdinalIgnoreCase) >= 0).name;
            avatar.running = states.Single(s => s.name.IndexOf("Running", StringComparison.OrdinalIgnoreCase) >= 0).name;
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/World/Tuanzi.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("TUANZI_RIG_OK bones=" + skins[0].bones.Length + " clips=" + string.Join(",", states.Select(s => s.name)));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static Bounds MeasureGeometry(SkinnedMeshRenderer[] skins)
    {
        var baked = new Mesh();
        try
        {
            var bounds = new Bounds();
            bool hasVertex = false;
            foreach (var skin in skins)
            {
                skin.BakeMesh(baked);
                Matrix4x4 transform = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                foreach (var vertex in baked.vertices)
                {
                    Vector3 position = transform.MultiplyPoint3x4(vertex);
                    if (hasVertex)
                        bounds.Encapsulate(position);
                    else
                    {
                        bounds = new Bounds(position, Vector3.zero);
                        hasVertex = true;
                    }
                }
            }
            return bounds;
        }
        finally { UnityEngine.Object.DestroyImmediate(baked); }
    }
}

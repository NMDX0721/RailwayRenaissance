using System;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Rebuild only the four opt-in third-person corridor looks. The original Tuanzi is untouched.</summary>
public static class MouseCrewImport
{
    const string Models = "Assets/Models/Meshy/MouseCrew/";
    const string Prefabs = "Assets/Resources/World/MouseCrew";

    [MenuItem("Railway/Characters/Mouse crew/Rebuild four skins")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit play mode before rebuilding mouse skins.");
        if (!AssetDatabase.IsValidFolder(Prefabs))
            AssetDatabase.CreateFolder("Assets/Resources/World", "MouseCrew");
        // 角色设定.md §八 / 五鼠总表: ground to upright crown; ears and uniform caps excluded.
        // Crown fractions are measured in front AND profile on these specific bind meshes.
        // Zisu's cap is fused to the source: use the inferred scalp under its band, not its peak.
        Make(MouseCrewLook.Zisu,    .210f, .862f, .071f, .0105f, 1.02f, .92f);
        Make(MouseCrewLook.Xiaosui, .180f, .891f, .065f, .0100f,  .68f, .65f);
        Make(MouseCrewLook.Shitou,  .220f, .898f, .078f, .0075f,  .53f, .47f);
        Make(MouseCrewLook.Doubao,  .200f, .884f, .070f, .0090f,  .81f, .88f);
    }

    static void Make(MouseCrewLook look, float crown, float crownFraction, float travel, float lift, float sway, float tail)
    {
        var path = Models + look;
        var importer = (ModelImporter)AssetImporter.GetAtPath(path + ".fbx");
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = false;
        importer.preserveHierarchy = true;
        importer.optimizeGameObjects = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.generateSecondaryUV = false;
        importer.importBlendShapes = true;
        // Recalculate local eyelid normals when blending, instead of importing Blender's empty shape normals.
        importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
        importer.isReadable = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.SaveAndReimport();
        var tex = (TextureImporter)AssetImporter.GetAtPath(path + ".jpg");
        tex.sRGBTexture = true;
        tex.mipmapEnabled = true;
        tex.maxTextureSize = 2048;
        tex.isReadable = false;
        tex.SaveAndReimport();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path + ".mat");
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + ".jpg"));
        mat.SetFloat("_Smoothness", .22f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        var root = new GameObject(look.ToString());
        var baked = new Mesh();
        try
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx"), root.transform);
            model.name = look + "_Body";
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animator);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            skin.sharedMaterials = Enumerable.Repeat(mat, skin.sharedMesh.subMeshCount).ToArray();
            if (skin.bones.Length < 8 || !mat.GetTexture("_BaseMap"))
                throw new Exception($"{look}: unweighted skin or missing albedo");
            var nodes = model.GetComponentsInChildren<Transform>(true);
            var face = nodes.Single(t => t.name == "headfront").position - nodes.Single(t => t.name == "Head").position;
            var forward = Vector3.ProjectOnPlane(face, Vector3.up).normalized;
            model.transform.rotation = Quaternion.FromToRotation(forward, Vector3.forward) * model.transform.rotation;
            var box = BoundsOf(skin, baked);
            if (!(box.size.y > .00001f)) throw new Exception($"{look}: invalid bind bounds");
            float scale = crown / (crownFraction * box.size.y);
            model.transform.localPosition = (model.transform.localPosition - Vector3.up * box.min.y) * scale;
            model.transform.localScale *= scale;
            box = BoundsOf(skin, baked);
            if (Mathf.Abs(box.size.y * crownFraction - crown) > .0003f || Mathf.Abs(box.min.y) > .0003f)
                throw new Exception($"{look}: invalid crown or standing bounds {box}");
            var vertices = Vertices(skin, baked);
            var left = nodes.Single(t => t.name == "LeftFoot").position;
            var right = nodes.Single(t => t.name == "RightFoot").position;
            Vector3 Sole(Vector3 own, Vector3 other)
            {
                Vector3 center = Vector3.zero;
                int count = 0;
                foreach (var v in vertices)
                    if (v.y - box.min.y < .00115f && (v-own).sqrMagnitude < (v-other).sqrMagnitude)
                    {
                        center += v;
                        count++;
                    }
                if (count < 4) throw new Exception($"{look}: missing a planted sole");
                center /= count;
                center.y = box.min.y;
                return root.transform.InverseTransformPoint(center);
            }
            var bounds = skin.localBounds;
            bounds.Expand(bounds.size * .48f);
            skin.localBounds = bounds;
            skin.quality = SkinQuality.Bone4;
            var view = root.AddComponent<MouseCrewSkin>();
            view.appearance = look;
            view.supportTravel = travel;
            view.toeClearance = lift;
            view.swagger = sway;
            view.tailSwing = tail;
            view.Configure(crown, Sole(left,right), Sole(right,left));
            view.Bind();
            if (!view.HasLiveExpressions)
                throw new Exception($"{look}: missing independent eyelids/focus shapes");
            if (!PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{look}.prefab"))
                throw new Exception($"{look}: prefab failure");
            Debug.Log($"CREW_PREFAB {look} crown={box.size.y*crownFraction:F5}m silhouette={box.size.y:F5}m ground={box.min.y:F6}m joints={skin.bones.Length} expressions={skin.sharedMesh.blendShapeCount} tris={skin.sharedMesh.GetIndexCount(0)/3} forward={forward} scale={scale:F5}");
        }
        finally { Object.DestroyImmediate(root); Object.DestroyImmediate(baked); }
    }

    // As for Tuanzi, use default BakeMesh and apply only rotation + translation.
    public static Vector3[] Vertices(SkinnedMeshRenderer skin, Mesh scratch)
    {
        skin.BakeMesh(scratch);
        var vertices = scratch.vertices;
        var matrix = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
        for (int i = 0; i < vertices.Length; ++i) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
        return vertices;
    }

    static Bounds BoundsOf(SkinnedMeshRenderer skin, Mesh scratch)
    {
        var vertices = Vertices(skin, scratch);
        var bounds = new Bounds(vertices[0], Vector3.zero);
        foreach (var point in vertices) bounds.Encapsulate(point);
        return bounds;
    }
}


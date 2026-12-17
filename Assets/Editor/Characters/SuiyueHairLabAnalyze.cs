using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    public static class SuiyueHairLabAnalyze
    {
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Suiyue_Base.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var an = go.GetComponentInChildren<Animator>(); var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var orig = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx").OfType<Mesh>().First(m => m.name == "Suiyue_Hair");
            var tex = new Texture2D(2, 2); tex.LoadImage(System.IO.File.ReadAllBytes("Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Hair_Albedo.png"));
            var v = orig.vertices; var uv = orig.uv; var l2w = hair.transform.localToWorldMatrix;
            var sb = new StringBuilder("HAIRLAB\n");
            sb.AppendLine($"orig verts={v.Length} tris={orig.triangles.Length / 3} submeshes={orig.subMeshCount} uvSet={uv.Length} bones={hair.bones.Length} rootBone={hair.rootBone?.name}");
            var red = new System.Collections.Generic.List<int>();
            for (int i = 0; i < v.Length; i++)
            {
                var c = tex.GetPixelBilinear(uv[i].x, uv[i].y);
                if (c.r > 0.55f && c.g < 0.3f && c.b < 0.35f) red.Add(i);
            }
            Vector3 mn = Vector3.one * 1e9f, mx = -mn;
            foreach (var i in red) { var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(v[i]) - C); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            sb.AppendLine($"red (bow) verts={red.Count} bounds(headframe) {mn} .. {mx}");
            // bone info
            sb.AppendLine("hair bones: " + string.Join(",", hair.bones.Take(6).Select(b => b.name)));
            var bw = orig.boneWeights; int maxBone = 0; foreach (var w in bw) maxBone = Mathf.Max(maxBone, w.boneIndex0);
            sb.AppendLine($"boneWeights={bw.Length} maxIndex={maxBone}");
            // head bone index in hair bones
            sb.AppendLine("head bone index in hair.bones = " + System.Array.IndexOf(hair.bones, head));
            // hair bounds in head frame
            Vector3 hmn = Vector3.one * 1e9f, hmx = -hmn;
            foreach (var p0 in v) { var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(p0) - C); hmn = Vector3.Min(hmn, p); hmx = Vector3.Max(hmx, p); }
            sb.AppendLine($"hair bounds(headframe) {hmn} .. {hmx}");
            Debug.Log(sb.ToString()); Object.DestroyImmediate(go); EditorApplication.Exit(0);
        }
    }
}

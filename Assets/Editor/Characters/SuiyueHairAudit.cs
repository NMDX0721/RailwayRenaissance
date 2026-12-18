using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Geometry audit of Suiyue's hair (no textures, no lighting): scalp coverage, skin penetration, triangle/material counts.
    public static class SuiyueHairAudit
    {
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Suiyue_Base.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var an = go.GetComponentInChildren<Animator>();
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Body");
            var sb = new StringBuilder("HAIRAUDIT\n");
            if (System.Environment.GetCommandLineArgs().Contains("-auditOrig"))
            {
                var orig = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx").OfType<Mesh>().First(m => m.name == "Suiyue_Hair");
                hair.sharedMesh = orig; sb.AppendLine("(auditing ORIGINAL FBX hair)");
            }
            var hm = new Mesh(); hair.BakeMesh(hm);
            var hv = hm.vertices; var l2w = hair.transform.localToWorldMatrix;
            sb.AppendLine($"hair verts={hv.Length} tris={hm.triangles.Length / 3} materials={hair.sharedMaterials.Length} mesh={hair.sharedMesh.name}");

            var holder = new GameObject("audit"); var mc = holder.AddComponent<MeshCollider>();
            var world = new Mesh(); world.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            world.vertices = hv.Select(p => l2w.MultiplyPoint3x4(p)).ToArray(); world.triangles = hm.triangles; mc.sharedMesh = world;
            Physics.SyncTransforms();

            var bm = new Mesh(); bm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; body.BakeMesh(bm);
            var bv = bm.vertices; var bl = Matrix4x4.TRS(body.transform.position, body.transform.rotation, Vector3.one);
            var radii = new Vector3(0.083f, 0.105f, 0.097f);
            { Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f; foreach (var p0 in bv) { var w = bl.MultiplyPoint3x4(p0); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w); }
              sb.AppendLine($"body bake verts={bv.Length} world bounds {mn} .. {mx} headC={C} bodyScale={body.transform.lossyScale}"); }
            int[,] total = new int[8, 9]; int[,] bare = new int[8, 9];
            int zoneTotal = 0, zoneBare = 0;
            foreach (var p0 in bv)
            {
                var pw = bl.MultiplyPoint3x4(p0);
                var p = go.transform.InverseTransformVector(pw - C);
                var q = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z); float r = q.magnitude;
                if (r > 1.25f || r < 0.7f) continue;                 // skull-surface skin only (excludes ears/nose/neck)
                var u = q / r; float phi = Mathf.Atan2(Mathf.Abs(u.x), u.z) * Mathf.Rad2Deg; float th = Mathf.Asin(Mathf.Clamp(u.y, -1, 1)) * Mathf.Rad2Deg;
                if (th < -5f) continue;
                // face front (below the hairline) is designed skin: skip the forehead/face patch
                if (phi < 28f && th < 60f) continue;
                bool covered = Physics.Raycast(pw + (pw - C).normalized * 0.5f, -(pw - C).normalized, out var hit, 0.5f - 0.004f) ;
                int pi = Mathf.Clamp((int)(phi / 20f), 0, 7), ti = Mathf.Clamp((int)((th + 5f) / 10f), 0, 8);
                total[pi, ti]++; zoneTotal++; if (!covered) { bare[pi, ti]++; zoneBare++; }
            }
            sb.AppendLine($"scalp-zone skin verts={zoneTotal} bare={zoneBare} ({100f * zoneBare / Mathf.Max(1, zoneTotal):F1}%)");
            for (int pi = 1; pi < 8; pi++)
                for (int ti = 0; ti < 9; ti++)
                    if (total[pi, ti] > 20 && bare[pi, ti] > 0)
                        sb.AppendLine($"  phi {pi * 20}-{pi * 20 + 20} theta {ti * 10 - 5}..{ti * 10 + 5}: bare {bare[pi, ti]}/{total[pi, ti]} ({100f * bare[pi, ti] / total[pi, ti]:F0}%)");

            int inside = 0;
            foreach (var pw in hv.Select(p => l2w.MultiplyPoint3x4(p)))
            {
                var p = go.transform.InverseTransformVector(pw - C);
                var q = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z);
                if (q.magnitude < 0.93f && p.y > -0.02f) inside++;
            }
            sb.AppendLine($"hair verts inside skull ellipsoid (r<0.93, above neck): {inside}");
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(holder); Object.DestroyImmediate(go);
            EditorApplication.Exit(0);
        }
    }
}

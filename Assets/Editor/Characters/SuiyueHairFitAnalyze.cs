using UnityEngine;
using UnityEditor;
using System.Text;

namespace RailwayRenaissance.Characters.EditorTools
{
    public static class SuiyueHairFitAnalyze
    {
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Suiyue_Base.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var an = go.GetComponentInChildren<Animator>();
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var smr = System.Array.Find(go.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == "Suiyue_Hair");
            var body = System.Array.Find(go.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == "Suiyue_Body");
            var radii = new Vector3(0.083f, 0.105f, 0.097f);
            var sb = new StringBuilder();
            sb.AppendLine("HAIRFIT head=" + head.position + " C=" + C + " hairVerts=" + smr.sharedMesh.vertexCount + " blend=" + smr.sharedMesh.blendShapeCount + " rootRot=" + go.transform.eulerAngles);
            var m = smr.sharedMesh; var v = m.vertices; var l2w = smr.transform.localToWorldMatrix;
            for (int ph = 30; ph < 140; ph += 20)
            {
                var th = new System.Collections.Generic.List<float>();
                int total = 0;
                foreach (var p0 in v)
                {
                    var p = l2w.MultiplyPoint3x4(p0) - C; p = go.transform.InverseTransformVector(p);
                    var q = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z); float r = q.magnitude; var u = q / r;
                    float phi = Mathf.Atan2(Mathf.Abs(u.x), u.z) * Mathf.Rad2Deg; float theta = Mathf.Asin(Mathf.Clamp(u.y, -1, 1)) * Mathf.Rad2Deg;
                    if (phi >= ph && phi < ph + 20) { total++; if (r < 1.3f && r > 0.9f) th.Add(theta); }
                }
                th.Sort();
                sb.AppendLine($"phi {ph}-{ph + 20}: total={total} near={th.Count} theta min={(th.Count > 0 ? th[0] : 0):F0} p10={(th.Count > 0 ? th[th.Count / 10] : 0):F0} p50={(th.Count > 0 ? th[th.Count / 2] : 0):F0}");
            }
            for (int ph2 = 40; ph2 < 130; ph2 += 30)
            {
                for (int tb = -40; tb < 90; tb += 10)
                {
                    var rs = new System.Collections.Generic.List<float>();
                    foreach (var p0 in v)
                    {
                        var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(p0) - C);
                        var q = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z); float r = q.magnitude; var u = q / r;
                        float phi = Mathf.Atan2(Mathf.Abs(u.x), u.z) * Mathf.Rad2Deg; float theta = Mathf.Asin(Mathf.Clamp(u.y, -1, 1)) * Mathf.Rad2Deg;
                        if (phi >= ph2 && phi < ph2 + 30 && theta >= tb && theta < tb + 10 && r < 3f) rs.Add(r);
                    }
                    rs.Sort();
                    if (rs.Count > 0) sb.AppendLine($"phi {ph2}-{ph2 + 30} theta {tb}..{tb + 10}: n={rs.Count} r p5={rs[rs.Count / 20]:F2} p50={rs[rs.Count / 2]:F2} p95={rs[rs.Count * 19 / 20]:F2}");
                }
            }
            // ear: body verts near x>0 side in the ear region, report lowest/highest theta for r<1.15 and phi 85..115 on skin
            var bm = new Mesh(); body.BakeMesh(bm); var bv = bm.vertices; var bl = body.transform.localToWorldMatrix;
            float tmin = 99, tmax = -99; int n = 0;
            foreach (var p0 in bv)
            {
                var p = go.transform.InverseTransformVector(bl.MultiplyPoint3x4(p0) - C);
                var q = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z); float r = q.magnitude;
                if (r > 1.06f && r < 1.35f && Mathf.Abs(p.z) < 0.04f && Mathf.Abs(p.x) > 0.06f && p.y > -0.06f && p.y < 0.08f) { n++; float th2 = Mathf.Asin(Mathf.Clamp(q.y / r, -1, 1)) * Mathf.Rad2Deg; tmin = Mathf.Min(tmin, th2); tmax = Mathf.Max(tmax, th2); }
            }
            sb.AppendLine($"EAR-ish skin verts n={n} theta {tmin:F0}..{tmax:F0}");
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go);
            EditorApplication.Exit(0);
        }
    }
}

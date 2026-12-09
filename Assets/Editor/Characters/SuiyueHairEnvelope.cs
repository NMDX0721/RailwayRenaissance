using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Reads the ORIGINAL hair mesh and prints, per azimuth (0 = front, 90 = character-left side?, 180 = back), the hair silhouette
    // (horizontal radius vs height, lowest point) in the head frame. Used to drive the lab hair generator.
    public static class SuiyueHairEnvelope
    {
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Suiyue_Base.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var an = go.GetComponentInChildren<Animator>(); var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var orig = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx").OfType<Mesh>().First(m => m.name == "Suiyue_Hair");
            var v = orig.vertices; var l2w = hair.transform.localToWorldMatrix;
            var sb = new StringBuilder("ENVELOPE\n");
            sb.AppendLine($"C={C} headBone={head.position} rootRot={go.transform.rotation.eulerAngles} up={go.transform.up}");
            // az: atan2(x, z) in head frame, signed degrees (-180..180), 0 = +z (front)
            const int NA = 24;
            var minY = new float[NA]; var maxR = new float[NA]; var cnt = new int[NA]; var topY = new float[NA];
            for (int a = 0; a < NA; a++) { minY[a] = 9; topY[a] = -9; }
            var ys = new System.Collections.Generic.List<float>[NA];
            for (int a = 0; a < NA; a++) ys[a] = new System.Collections.Generic.List<float>();
            foreach (var p0 in v)
            {
                var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(p0) - C);
                float az = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; int a = Mathf.Clamp((int)((az + 180f) / (360f / NA)), 0, NA - 1);
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                minY[a] = Mathf.Min(minY[a], p.y); topY[a] = Mathf.Max(topY[a], p.y); maxR[a] = Mathf.Max(maxR[a], r); cnt[a]++; ys[a].Add(p.y);
            }
            for (int a = 0; a < NA; a++)
            {
                float lo = -180f + a * (360f / NA);
                var l = ys[a]; l.Sort();
                string pct = l.Count > 0 ? $"p5={l[(int)(l.Count * .05f)]:F3} p50={l[l.Count / 2]:F3} p95={l[(int)(l.Count * .95f)]:F3}" : "";
                sb.AppendLine($"az {lo,5:F0}..{lo + 360f / NA,5:F0}: n={cnt[a],6} minY={minY[a]:F3} topY={topY[a]:F3} maxR={maxR[a]:F3} {pct}");
            }
            // radial profile for the back (az 150..180 and -180..-150): max r per y slab
            for (int sec = 0; sec < 3; sec++)
            {
                float a0 = sec == 0 ? 160f : sec == 1 ? 100f : 40f;
                sb.AppendLine($"profile |az| {a0}..{a0 + 20}: y -> r(min..max)");
                for (float y = 0.22f; y > -0.42f; y -= 0.06f)
                {
                    float rmin = 9, rmax = 0; int n = 0;
                    foreach (var p0 in v)
                    {
                        var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(p0) - C);
                        float az = Mathf.Abs(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg);
                        if (az < a0 || az > a0 + 20f || p.y > y || p.y < y - 0.06f) continue;
                        float r = Mathf.Sqrt(p.x * p.x + p.z * p.z); rmin = Mathf.Min(rmin, r); rmax = Mathf.Max(rmax, r); n++;
                    }
                    if (n > 0) sb.AppendLine($"  y {y - 0.06f:F2}..{y:F2}: r {rmin:F3}..{rmax:F3} n={n}");
                }
            }
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go); EditorApplication.Exit(0);
        }
    }
}

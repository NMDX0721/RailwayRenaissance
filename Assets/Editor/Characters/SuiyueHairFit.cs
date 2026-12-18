using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Lets the side hair mass hang down over the temple and above the ear instead of floating above bare skin:
    // vertices of the side hair are stretched down the head (elevation) and eased in toward the scalp, smoothly (no cut, no new geometry).
    public static class SuiyueHairFit
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string FbxPath = "Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx";
        const string MeshPath = "Assets/Models/Characters/Suiyue/Suiyue_Hair_Fit.asset";

        static float Arg(string n, float d)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == n && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
            return d;
        }

        public static void Run()
        {
            float thetaA = Arg("-fitA", 18f), thetaB = Arg("-fitB", 55f), drop = Arg("-fitDrop", 28f), pull = Arg("-fitPull", 0.3f);
            float phiLo = Arg("-fitPhiLo", 45f), phiHi = Arg("-fitPhiHi", 105f), fade = Arg("-fitFade", 15f);
            var radii = new Vector3(0.083f, 0.105f, 0.097f);

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var an = root.GetComponentInChildren<Animator>();
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                Vector3 C = head.position + Vector3.up * 0.075f;
                var smr = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");

                // always deform the original FBX mesh so re-runs do not accumulate
                var orig = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Mesh>().FirstOrDefault(m => m.name == "Suiyue_Hair" || m.name.Contains("Hair"));
                if (orig == null) orig = smr.sharedMesh;
                var mesh = Object.Instantiate(orig);
                mesh.name = "Suiyue_Hair_Fit";
                var v = mesh.vertices;
                var l2w = smr.transform.localToWorldMatrix; var w2l = smr.transform.worldToLocalMatrix;
                int moved = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = root.transform.InverseTransformVector(l2w.MultiplyPoint3x4(v[i]) - C);
                    var q = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z);
                    float r = q.magnitude; if (r < 1e-4f) continue;
                    var u = q / r;
                    float phi = Mathf.Atan2(Mathf.Abs(u.x), u.z) * Mathf.Rad2Deg;
                    float theta = Mathf.Asin(Mathf.Clamp(u.y, -1, 1)) * Mathf.Rad2Deg;
                    float wphi = Smooth(phiLo - fade, phiLo, phi) * (1f - Smooth(phiHi, phiHi + fade, phi));
                    float wr = 1f - Smooth(2.5f, 3.2f, r);            // stray far-out strands stay as they are
                    float w = wphi * wr;
                    if (w <= 0f) continue;

                    float newTheta = theta; float d;
                    float s = (thetaB - thetaA + drop) / (thetaB - thetaA);
                    if (theta >= thetaB) { d = 0f; }
                    else if (theta >= thetaA) { newTheta = thetaB - (thetaB - theta) * s; d = (thetaB - theta) / (thetaB - thetaA); }
                    else { newTheta = theta - drop * Mathf.Exp(-(thetaA - theta) / 30f); d = 1f; }
                    newTheta = Mathf.Lerp(theta, newTheta, w);
                    float f = Mathf.Lerp(1f, pull, Smooth(0.15f, 1f, d) * w * (theta >= thetaA ? 1f : Mathf.Exp(-(thetaA - theta) / 12f)));
                    float newR = 1f + (r - 1f) * f;
                    if (r < 1f) newR = r;

                    float th = newTheta * Mathf.Deg2Rad; float sign = u.x >= 0 ? 1f : -1f; float ph = phi * Mathf.Deg2Rad;
                    var nu = new Vector3(sign * Mathf.Cos(th) * Mathf.Sin(ph), Mathf.Sin(th), Mathf.Cos(th) * Mathf.Cos(ph));
                    var np = new Vector3(nu.x * radii.x, nu.y * radii.y, nu.z * radii.z) * newR;
                    var pw = root.transform.TransformVector(np) + C;
                    if ((pw - (root.transform.TransformVector(p) + C)).sqrMagnitude > 1e-10f) moved++;
                    v[i] = w2l.MultiplyPoint3x4(pw);
                }
                mesh.vertices = v;
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, MeshPath);
                smr.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"HAIRFIT_DONE moved={moved}/{v.Length} source={orig.name}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            EditorApplication.Exit(0);
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a)); return t * t * (3f - 2f * t); }
    }
}

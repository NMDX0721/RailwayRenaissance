using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Extracts shape constraints from the ORIGINAL hair mesh: front/top coverage map (where hair really is, incl. the asymmetric bangs),
    // and prints the lower coverage boundary per azimuth. Isolated spikes are rejected by requiring several vertices per bin.
    public static class SuiyueHairOrigMap
    {
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueHairLabGen.BasePrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var an = go.GetComponentInChildren<Animator>(); var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var orig = AssetDatabase.LoadAllAssetsAtPath(SuiyueHairLabGen.Fbx).OfType<Mesh>().First(m => m.name == "Suiyue_Hair");
            var tex = new Texture2D(2, 2); tex.LoadImage(System.IO.File.ReadAllBytes("Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Hair_Albedo.png"));
            var v = orig.vertices; var uv = orig.uv; var l2w = hair.transform.localToWorldMatrix; var R = SuiyueHairLabGen.R;
            const int NP = 90, NT = 36;   // 4 deg bins, phi -180..180, theta -40..104
            var cnt = new int[NP, NT]; var rrs = new System.Collections.Generic.List<float>[NP, NT];
            for (int i = 0; i < NP; i++) for (int j = 0; j < NT; j++) rrs[i, j] = new System.Collections.Generic.List<float>();
            for (int i = 0; i < v.Length; i++)
            {
                var c = tex.GetPixelBilinear(uv[i].x, uv[i].y); if (c.r > 0.40f && c.r > 2.2f * Mathf.Max(c.g, c.b)) continue;   // skip bow
                var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(v[i]) - C);
                var q = new Vector3(p.x / R.x, p.y / R.y, p.z / R.z); float rr = q.magnitude; if (rr < 0.9f || rr > 2.6f) continue;
                var u = q / rr; float phi = Mathf.Atan2(u.x, u.z) * Mathf.Rad2Deg, th = Mathf.Asin(Mathf.Clamp(u.y, -1, 1)) * Mathf.Rad2Deg;
                int bp = Mathf.Clamp(Mathf.FloorToInt((phi + 180f) / 4f), 0, NP - 1), bt = Mathf.FloorToInt((th + 40f) / 4f); if (bt < 0 || bt >= NT) continue;
                cnt[bp, bt]++; rrs[bp, bt].Add(rr);
            }
            // map image: x = phi (-120..120 front hemisphere centred on 0), y = theta (top = 100)
            int W = 61, H = NT; var img = new Texture2D(W * 8, H * 8, TextureFormat.RGB24, false);
            var sb = new StringBuilder("ORIGMAP lower coverage boundary (theta deg) per phi (negative phi = -x side). cnt>=6 contiguous from top\n");
            for (int pi = -30; pi <= 30; pi++)
            {
                int bp = pi + 45; // phi = pi*4
                int bd = -1;
                for (int bt = NT - 1; bt >= 0; bt--) { if (cnt[bp, bt] >= 6) bd = bt; else if (bd >= 0 && bt < bd - 1) break; }
                float th = bd >= 0 ? bd * 4f - 40f : 99f;
                sb.Append($"{pi * 4,4}:{th,4:F0}");
                if ((pi + 30) % 10 == 9) sb.AppendLine();
                for (int bt = 0; bt < NT; bt++)
                {
                    float c = Mathf.Clamp01(cnt[bp, bt] / 30f); Color col = new Color(c, c, c);
                    for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) img.SetPixel((pi + 30) * 8 + x, (NT - 1 - bt) * 8 + y, col);
                }
            }
            img.Apply(); System.IO.Directory.CreateDirectory("Library/SuiyueHairLab"); System.IO.File.WriteAllBytes("Library/SuiyueHairLab/origmap_front.png", img.EncodeToPNG());
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go); EditorApplication.Exit(0);
        }
    }
}

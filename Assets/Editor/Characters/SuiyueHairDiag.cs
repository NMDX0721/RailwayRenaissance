using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // P0-B reliable multi-view scalp-coverage diagnostic. Every visible skin pixel is rendered with its head-frame position coded in the colour
    // (hair pixels are flagged), so coverage is decided per pixel from the true surface position, not from rays or guessed visibility.
    // Zone logic: face skin below the hairline and the ear region are NORMAL exposed skin; skin that must be covered by hair
    // (forehead above the hairline, temple/sideburn, behind the ear, back of the head, crown) and is visible = BARE SCALP defect.
    public static class SuiyueHairDiag
    {
        const string Out = "Library/SuiyueHairLab";
        static string Arg(string n, string d) { var a = System.Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return a[i + 1]; return d; }
        static string sbHeader = "";
        static readonly Vector3 R = new Vector3(0.083f, 0.105f, 0.097f);

        // 0 = not scalp, 1 = normal exposed (face / ear / nape neck), 2 = must be covered
        static int Zone(Vector3 p)
        {
            var q = new Vector3(p.x / R.x, p.y / R.y, p.z / R.z); float rr = q.magnitude;
            if (rr < 0.80f || rr > 1.45f) return 0;
            float phi = Mathf.Abs(Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg); float y = p.y;
            if (y < -0.10f) return 0;                               // neck and below: not scalp
            if (phi >= 74f && phi <= 120f && y >= -0.075f && y <= 0.048f) return 1;   // the ear and the skin directly around it
            if (phi < 55f) return y >= 0.075f ? 2 : 1;               // forehead: below the hairline is the face
            return y >= -0.012f ? 2 : 1;                             // temple, sideburn, behind the ear, back of head
        }

        public static void Run()
        {
            string tag = Arg("-tag", "orig");
            string prefabPath = Arg("-diagPrefab", "Assets/Prefabs/Characters/Suiyue_Base.prefab");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = 0.30f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.allowMSAA = false; cam.allowHDR = false; cam.nearClipPlane = 0.05f; cam.farClipPlane = 4f;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
            var an = go.GetComponentInChildren<Animator>(); var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            if (System.Environment.GetCommandLineArgs().Contains("-diagOrigMesh"))
            {
                hair.sharedMesh = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx").OfType<Mesh>().First(m => m.name == "Suiyue_Hair");
                sbHeader = "(ORIGINAL unmodified hair mesh from the FBX)";
            }
            var sh = Shader.Find("Hidden/SuiyueHairIdPos");
            if (sh == null) { Debug.LogError("ID shader missing"); EditorApplication.Exit(2); return; }
            var skinMat = new Material(sh); skinMat.SetFloat("_Hair", 0); skinMat.SetMatrix("_W2H", Matrix4x4.Translate(-C));
            var hairMat = new Material(sh); hairMat.SetFloat("_Hair", 1); hairMat.SetMatrix("_W2H", Matrix4x4.Translate(-C));
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = r == hair ? hairMat : skinMat; var ms = new Material[r.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = m; r.sharedMaterials = ms;
            }
            var views = new (string n, float yaw, float pitch)[] { ("front", 0, 5), ("f45L", 45, 5), ("sideL", 90, 5), ("b135L", 135, 5), ("back", 180, 5), ("b135R", 225, 5), ("sideR", 270, 5), ("f45R", 315, 5), ("top", 0, 85), ("tilt", 150, 55) };
            const int N = 1024;
            var sb = new StringBuilder($"HAIRDIAG tag={tag} prefab={prefabPath}\n");
            long totBare = 0, totMust = 0, totNormal = 0; var worst = ("", 0f);
            Directory.CreateDirectory(Out);
            foreach (var v in views)
            {
                var dir = Quaternion.Euler(-v.pitch, v.yaw, 0) * Vector3.forward;
                cam.transform.position = C + new Vector3(0, -0.06f, 0) + dir * 1.5f; cam.transform.LookAt(C + new Vector3(0, -0.06f, 0));
                var rt = new RenderTexture(N, N, 24, RenderTextureFormat.ARGBFloat); rt.antiAliasing = 1; cam.targetTexture = rt;
                for (int k = 0; k < 3; k++) { cam.Render(); System.Threading.Thread.Sleep(200); }
                RenderTexture.active = rt; var tex = new Texture2D(N, N, TextureFormat.RGBAFloat, false); tex.ReadPixels(new Rect(0, 0, N, N), 0, 0); tex.Apply();
                var px = tex.GetPixels(); var img = new Texture2D(N, N, TextureFormat.RGB24, false); var op = new Color[N * N];
                int must = 0, bare = 0, normal = 0, hairPx = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i]; Color o;
                    if (c.a > 0.9f)
                    {
                        int z = Zone(new Vector3(c.r, c.g, c.b));
                        if (z == 2) { bare++; must++; o = new Color(0.95f, 0.1f, 0.1f); }
                        else if (z == 1) { normal++; o = new Color(0.62f, 0.85f, 0.62f); }
                        else o = new Color(0.85f, 0.85f, 0.88f);
                    }
                    else if (c.a > 0.4f) { hairPx++; o = new Color(0.30f, 0.30f, 0.36f); }
                    else o = new Color(0.07f, 0.07f, 0.09f);
                    op[i] = o;
                }
                img.SetPixels(op); img.Apply(); File.WriteAllBytes($"{Out}/diag_{tag}_{v.n}.png", img.EncodeToPNG());
                sb.AppendLine($"  view {v.n,-6}: hairPx={hairPx,6} normalExposedSkinPx={normal,6} BARE-SCALP px={bare,6}");
                totBare += bare; totNormal += normal; totMust += hairPx;
                if (bare > worst.Item2) worst = (v.n, bare);
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(img);
            }
            sb.AppendLine($"TOTAL over {views.Length} views: bare-scalp px={totBare} (worst view {worst.Item1}: {worst.Item2}), normal exposed skin px={totNormal}, hair px={totMust}");
            sb.AppendLine(totBare > 2500 ? "RESULT: DEFECT DETECTED (visible bare scalp)" : totBare > 400 ? "RESULT: MINOR bare scalp" : "RESULT: PASS (no visible bare scalp)");
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go);
            EditorApplication.Exit(0);
        }
    }
}

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// Same camera / light / exposure renders for before-after comparisons. Output Library/SuiyueBeforeAfter/&lt;tag&gt;_&lt;shot&gt;.png.
    /// Pass -baTag before|after on the command line.
    /// </summary>
    public static class SuiyueBeforeAfter
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string OutDir = "Library/SuiyueBeforeAfter";

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        public static void Run()
        {
            string tag = Arg("-baTag") ?? "run";
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sunGo = new GameObject("KeySun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.0f; sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.shadows = LightShadows.Soft; sunGo.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fillGo = new GameObject("Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.28f; fill.color = new Color(0.84f, 0.90f, 1.0f);
            fill.shadows = LightShadows.None; fillGo.transform.rotation = Quaternion.Euler(20f, -45f, 0f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.92f, 0.92f, 0.94f, 1f);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;

            var shots = new (string name, Vector3 pos, Vector3 look, float fov, int w, int h, string[] keys, float[] vals)[]
            {
                ("story", new Vector3(0.1f, 1.30f, 2.8f), new Vector3(0f, 1.2f, 0f), 24f, 900, 1200, null, null),
                ("fullbody", new Vector3(0f, 0.95f, 4.4f), new Vector3(0f, 0.88f, 0f), 30f, 900, 1300, null, null),
                ("closeup", new Vector3(0.065f, 1.55f, 0.96f), new Vector3(0f, 1.525f, 0f), 23f, 900, 1200, null, null),
                ("closeup_smile", new Vector3(0.065f, 1.55f, 0.96f), new Vector3(0f, 1.525f, 0f), 23f, 900, 1200, new[] { "Mouth_Smile", "Eye_Smile" }, new[] { 66f, 44f }),
                ("eyes_closed", new Vector3(0f, 1.545f, 0.60f), new Vector3(0f, 1.545f, 0f), 12f, 900, 600, new[] { "Blink" }, new[] { 100f }),
                ("profile_A", new Vector3(0.9f, 1.52f, 0.06f), new Vector3(0f, 1.52f, 0.06f), 12f, 900, 900, new[] { "Mouth_A" }, new[] { 70f }),
                ("profile", new Vector3(0.9f, 1.52f, 0.06f), new Vector3(0f, 1.52f, 0.06f), 12f, 900, 900, null, null),
                ("quarter45", new Vector3(0.60f, 1.56f, 0.60f), new Vector3(0f, 1.52f, 0.05f), 16f, 900, 1200, null, null),
                ("three_quarter", new Vector3(0.55f, 1.56f, 0.8f), new Vector3(0f, 1.52f, 0.05f), 18f, 900, 1200, null, null),
            };
            foreach (var sh in shots)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                SkinnedMeshRenderer body = null;
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr.name == "Suiyue_Body") body = smr;
                var face = go.GetComponentInChildren<SuiyueFaceController>(true);
                if (face != null) face.enabled = false;
                if (sh.keys != null)
                    for (int k = 0; k < sh.keys.Length; k++)
                    {
                        int idx = body.sharedMesh.GetBlendShapeIndex(sh.keys[k]);
                        if (idx >= 0) body.SetBlendShapeWeight(idx, sh.vals[k]);
                    }
                cam.transform.position = sh.pos; cam.transform.LookAt(sh.look); cam.fieldOfView = sh.fov;
                var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(sh.w * 2, sh.h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                var outRt = RenderTexture.GetTemporary(sh.w, sh.h, 0, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, outRt);
                var prev = RenderTexture.active; RenderTexture.active = outRt;
                var tex = new Texture2D(sh.w, sh.h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, sh.w, sh.h), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, $"{tag}_{sh.name}.png"), tex.EncodeToPNG());
                RenderTexture.active = prev; cam.targetTexture = null;
                Object.DestroyImmediate(tex); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(outRt);
                Object.DestroyImmediate(go);
                Debug.Log($"[BeforeAfter] wrote {tag}_{sh.name}");
            }
            EditorApplication.Exit(0);
        }
    }
}

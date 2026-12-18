using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using RailwayRenaissance.Characters;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>High-res mouth / eye close-ups per pose. Output: Library/SuiyueCloseup. Args: -cuTag name.</summary>
    public static class SuiyueMouthEyeCloseup
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";

        public static void Run()
        {
            string tag = ""; bool noShadow = false; bool noNormal = false; string matMode = ""; float yaw = 0f; string onlyView = ""; float eyeFov = 4.2f; bool noHair = false; string bg = ""; float pitch = 0f; string poseList = "";
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) { if (a[i] == "-cuTag") tag = a[i + 1]; if (a[i] == "-cuNoHair") noHair = a[i + 1] == "1"; if (a[i] == "-cuFov") eyeFov = float.Parse(a[i + 1]); if (a[i] == "-cuView") onlyView = a[i + 1]; if (a[i] == "-cuYaw") yaw = float.Parse(a[i + 1]); if (a[i] == "-cuMat") matMode = a[i + 1]; if (a[i] == "-cuNoNormal") noNormal = a[i + 1] == "1"; if (a[i] == "-cuNoShadow") noShadow = a[i + 1] == "1"; if (a[i] == "-cuBg") bg = a[i + 1]; if (a[i] == "-cuPitch") pitch = float.Parse(a[i + 1]); if (a[i] == "-cuPoses") poseList = a[i + 1]; }
            string outDir = "Library/SuiyueCloseup"; Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1f; sun.color = new Color(1f, .96f, .9f);
            sun.shadows = noShadow ? LightShadows.None : LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = .28f; fill.color = new Color(.84f, .9f, 1f);
            fill.transform.rotation = Quaternion.Euler(20f, -45f, 0f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg == "green" ? new Color(0f, 1f, 0f) : bg == "purple" ? new Color(.75f, 0f, 1f) : new Color(.92f, .92f, .94f);
            cam.nearClipPlane = .05f; cam.farClipPlane = 50f;
            string[] poses = onlyView != "" && matMode == "" && !noShadow && !noNormal ? new[]{"rest","blink","smileblink","gazeR","gazeD"} : (noShadow || noNormal || matMode != "") ? new[]{"A"} : new[]{ "rest", "A", "I", "U", "E", "O", "smile" };
            if (poseList != "") poses = poseList.Split(',');   // e.g. rest,A,A@40 (weight after @, default 80)
            const int w = 900, h = 600;
            foreach (var view in onlyView != "" ? new[] { onlyView } : new[] { "mouth", "eyes" })
            {
                foreach (var pose in poses)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    SkinnedMeshRenderer body = null;
                    foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.name == "Suiyue_Body") body = s;
                    var fc = go.GetComponentInChildren<SuiyueFaceController>(true); if (fc) fc.enabled = false;
                    if (noNormal) { var ms = body.sharedMaterials; ms[0] = new Material(ms[0]); ms[0].SetTexture("_BumpMap", null); body.sharedMaterials = ms; }
                    if (matMode != "")
                    {
                        var ms = body.sharedMaterials; var src = ms[0];
                        if (matMode == "unlit") { var u = new Material(Shader.Find("Universal Render Pipeline/Unlit")); u.SetTexture("_BaseMap", src.GetTexture("_BaseMap")); ms[0] = u; }
                        else if (matMode == "norim") { var c = new Material(src); c.SetFloat("_SpecIntensity", 0f); c.SetFloat("_RimIntensity", 0f); ms[0] = c; }
                        else if (matMode == "norimsss") { var c = new Material(src); c.SetFloat("_SpecIntensity", 0f); c.SetFloat("_RimIntensity", 0f); c.SetFloat("_SssIntensity", 0f); ms[0] = c; }
                        else if (matMode == "solid2") { var u0 = new Material(Shader.Find("Universal Render Pipeline/Unlit")); u0.SetColor("_BaseColor", new Color(.85f, .2f, .2f)); ms[0] = u0; var u1 = new Material(Shader.Find("Universal Render Pipeline/Unlit")); u1.SetColor("_BaseColor", new Color(.2f, .75f, .3f)); ms[1] = u1; }
                        else if (matMode == "slot1red") { var u = new Material(Shader.Find("Universal Render Pipeline/Unlit")); u.SetColor("_BaseColor", Color.red); ms[1] = u; }
                        else if (matMode == "slot0red") { var u = new Material(Shader.Find("Universal Render Pipeline/Unlit")); u.SetColor("_BaseColor", Color.red); ms[0] = u; }
                        else if (matMode == "clay") { for (int q = 0; q < ms.Length; q++) { var c = new Material(Shader.Find("Universal Render Pipeline/Lit")); c.SetColor("_BaseColor", new Color(.72f, .72f, .72f)); c.SetFloat("_Smoothness", .25f); ms[q] = c; } }
                        else if (matMode == "normal") ms[0] = new Material(Shader.Find("RailwayRenaissance/Debug/WorldNormal"));
                        else if (matMode == "normal2") { for (int q = 0; q < ms.Length; q++) ms[q] = new Material(Shader.Find("RailwayRenaissance/Debug/WorldNormal")); foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != body) r.enabled = false; }
                        body.sharedMaterials = ms;
                    }
                    if (noHair) foreach (var rnd in go.GetComponentsInChildren<Renderer>(true)) if (rnd != body) rnd.enabled = false;
                    var m = body.sharedMesh;
                    void Set(string n, float v) { int i = m.GetBlendShapeIndex(n); if (i >= 0) body.SetBlendShapeWeight(i, v); }
                    if (pose.Contains("+")) { foreach (var tk in pose.Split('+')) { var tw = tk.Split('@'); float wv = tw.Length > 1 ? float.Parse(tw[1]) : 80f; if (tw[0] == "Blink") { Set("Blink_L", wv); Set("Blink_R", wv); } else if (tw[0] == "EyeSmile") Set("Eye_Smile", wv); else if (tw[0] == "Smile") Set("Mouth_Smile", wv); else Set("Mouth_" + tw[0], wv); } }
                    else if (pose == "blink" || pose == "smileblink") { Set("Blink_L", 100f); Set("Blink_R", 100f); if (pose == "smileblink") { Set("Mouth_Smile", 66f); Set("Eye_Smile", 45f); } }
                    else if (pose == "gazeR" || pose == "gazeD") { var pb = new MaterialPropertyBlock(); var mmv = pose == "gazeR" ? new Vector2(4.5f, 0f) : new Vector2(0f, -2.6f); pb.SetVector("_GazeR", new Vector4(mmv.x * 0.01078f, mmv.y * 0.02156f, 0, 0)); pb.SetVector("_GazeL", new Vector4(mmv.x * 0.01004f, mmv.y * 0.02008f, 0, 0)); body.SetPropertyBlock(pb, 1); }
                    else if (pose == "smile") Set("Mouth_Smile", 66f);
                    else if (pose != "rest") { var pw = pose.Split('@'); Set("Mouth_" + pw[0], pw.Length > 1 ? float.Parse(pw[1]) : 80f); }
                    if (view == "mouth") { float cp = Mathf.Cos(pitch * Mathf.Deg2Rad);   // pitch < 0: camera below, looking up
                        cam.transform.position = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * .5f * cp, 1.488f + Mathf.Sin(pitch * Mathf.Deg2Rad) * .5f, .08f + Mathf.Cos(yaw * Mathf.Deg2Rad) * .5f * cp); cam.transform.LookAt(new Vector3(0, 1.488f, .08f)); cam.fieldOfView = 9f; }
                    else if (view == "eyeR" || view == "eyeL") { bool bl = pose == "blink" || pose == "smileblink"; float ex = (view == "eyeR" ? -1f : 1f) * (bl ? .060f : .048f); float ey = bl ? 1.5415f : 1.548f; cam.transform.position = new Vector3(ex + Mathf.Sin(yaw * Mathf.Deg2Rad) * .5f, ey, .085f + Mathf.Cos(yaw * Mathf.Deg2Rad) * .5f); cam.transform.LookAt(new Vector3(ex, ey, .085f)); cam.fieldOfView = eyeFov; }
                    else { cam.transform.position = new Vector3(0, 1.548f, .5f); cam.transform.LookAt(new Vector3(0, 1.548f, 0)); cam.fieldOfView = 12f; }
                    var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                    var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
                    var prev = RenderTexture.active; RenderTexture.active = o;
                    var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                    File.WriteAllBytes($"{outDir}/{tag}{view}_{pose.Replace('@', '_').Replace('+', 'p')}.png", t.EncodeToPNG());
                    RenderTexture.active = prev; cam.targetTexture = null;
                    Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
                    Object.DestroyImmediate(go);
                }
            }
            EditorApplication.Exit(0);
        }
    }
}

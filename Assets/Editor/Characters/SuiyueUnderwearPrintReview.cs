using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>Pelvis close-ups with the underwear print off/on. Output: Library/SuiyueCloseup/up_*.png</summary>
    public static class SuiyueUnderwearPrintReview
    {
        public static void Run()
        {
            string outDir = "Library/SuiyueCloseup"; Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f); RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1f; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.92f, .92f, .94f); cam.nearClipPlane = .05f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Suiyue_Base.prefab");
            foreach (var mode in new[] { "off", "on", "night" })
            foreach (var yaw in new[] { 0f, 40f })
            {
                bool on = mode != "off"; bool isNight = mode == "night";
                sun.intensity = isNight ? 0.03f : 1f; cam.backgroundColor = isNight ? new Color(.03f, .035f, .06f) : new Color(.92f, .92f, .94f);
                RenderSettings.ambientSkyColor = isNight ? new Color(.05f, .06f, .12f) : new Color(0.74f, 0.78f, 0.86f); RenderSettings.ambientEquatorColor = isNight ? new Color(.04f, .045f, .08f) : new Color(0.58f, 0.56f, 0.58f); RenderSettings.ambientGroundColor = isNight ? new Color(.02f, .02f, .04f) : new Color(0.35f, 0.32f, 0.34f);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var fc = go.GetComponentInChildren<SuiyueFaceController>(true); if (fc) fc.enabled = false;
                var tog = go.GetComponent<SuiyueUnderwearPrint>(); if (tog == null) { Debug.LogError("no toggle on prefab"); EditorApplication.Exit(1); return; }
                tog.SetVisible(on); tog.SetNightOverride(isNight ? 1f : 0f);
                Vector3 c = new Vector3(0, .935f, .08f);
                cam.transform.position = c + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad)) * .8f; cam.transform.LookAt(c); cam.fieldOfView = 14f;
                const int w = 900, h = 600;
                var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
                var prev = RenderTexture.active; RenderTexture.active = o;
                var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                File.WriteAllBytes($"{outDir}/up_{mode}_{(int)yaw}.png", t.EncodeToPNG());
                RenderTexture.active = prev; cam.targetTexture = null;
                Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o); Object.DestroyImmediate(go);
            }
            EditorApplication.Exit(0);
        }
    }
}

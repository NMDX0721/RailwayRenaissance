using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using RailwayRenaissance.Characters;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// Continuous face animation test (no Play Mode): independent L/R blink, gaze, smile + blink, Japanese vowels
    /// "a i u e o" with smooth transitions. Renders a frame strip + contact sheet frames to Library/SuiyueFaceAnim.
    /// </summary>
    public static class SuiyueFaceAnimationTest
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string OutDir = "Library/SuiyueFaceAnim";

        struct Pose
        {
            public float blinkL, blinkR, smile, eyeSmile, a, i, u, e, o;
            public Vector2 gaze;
        }

        static float Seg(float t, float t0, float t1) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(t0, t1, t));
        static float Pulse(float t, float a, float b, float c, float d) => Seg(t, a, b) * (1f - Seg(t, c, d));

        // timeline in seconds
        static Pose Evaluate(float t)
        {
            var p = new Pose();
            // 0.0 - 1.6  independent blinks: left, then right
            p.blinkL = Pulse(t, 0.10f, 0.22f, 0.30f, 0.45f);
            p.blinkR = Pulse(t, 0.70f, 0.82f, 0.90f, 1.05f);
            // 1.6 - 3.6  gaze sweep: right, up, left, down, centre
            if (t > 1.6f && t < 3.8f)
            {
                float k = t - 1.6f;
                var g = Vector2.zero;
                g.x = Seg(k, 0f, 0.3f) - Seg(k, 0.5f, 0.8f) * 2f + Seg(k, 1.3f, 1.6f) * 1f;
                g.y = Seg(k, 0.5f, 0.8f) * 0.0f + Pulse(k, 0.0f, 0.1f, 0.2f, 0.3f) * 0f;
                if (k > 0.8f && k < 1.4f) { g.x = -1f; g.y = 0f; }
                if (k >= 1.4f) { g.x = 0f; g.y = -Seg(k, 1.4f, 1.7f) + Seg(k, 1.9f, 2.2f); }
                if (k > 0.3f && k <= 0.5f) { g.x = 1f; g.y = Seg(k, 0.3f, 0.5f); }
                p.gaze = g;
            }
            // 3.8 - 5.2 smile with a blink in the middle
            p.smile = Pulse(t, 3.8f, 4.2f, 5.0f, 5.4f);
            p.eyeSmile = p.smile * 0.45f;
            float sb = Pulse(t, 4.40f, 4.50f, 4.58f, 4.70f);
            p.blinkL = Mathf.Max(p.blinkL, sb); p.blinkR = Mathf.Max(p.blinkR, sb);
            // 5.6 - 9.6 Japanese vowels, 0.8 s each with overlap
            p.a = Pulse(t, 5.6f, 5.8f, 6.1f, 6.4f);
            p.i = Pulse(t, 6.3f, 6.5f, 6.8f, 7.1f);
            p.u = Pulse(t, 7.0f, 7.2f, 7.5f, 7.8f);
            p.e = Pulse(t, 7.7f, 7.9f, 8.2f, 8.5f);
            p.o = Pulse(t, 8.4f, 8.6f, 8.9f, 9.2f);
            // vowels with a blink + tiny gaze drift
            float vb = Pulse(t, 7.55f, 7.65f, 7.73f, 7.85f);
            p.blinkL = Mathf.Max(p.blinkL, vb); p.blinkR = Mathf.Max(p.blinkR, vb);
            return p;
        }

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir, "*.png")) File.Delete(f);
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
            GameObject go = null;
            SkinnedMeshRenderer body = null;
            Mesh mesh = null;
            int Idx(string n) => mesh.GetBlendShapeIndex(n);
            void Spawn()
            {
                if (go != null) Object.DestroyImmediate(go);
                go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr.name == "Suiyue_Body") body = smr;
                var face = go.GetComponentInChildren<SuiyueFaceController>(true);
                if (face != null) face.enabled = false;      // weights are driven directly, deterministic
                mesh = body.sharedMesh;
            }
            Spawn();

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.92f, 0.92f, 0.94f, 1f);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0.0f, 1.525f, 0.80f);
            cam.transform.LookAt(new Vector3(0f, 1.523f, 0f)); cam.fieldOfView = 15f;

            var block = new MaterialPropertyBlock();
            const float fps = 15f, duration = 9.6f;
            int frames = Mathf.RoundToInt(fps * duration);
            const int w = 600, h = 640;
            var rtDesc = new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            float maxWeightJump = 0f; float prevA = 0f;
            for (int f = 0; f <= frames; f++)
            {
                float t = f / fps;
                Spawn();
                var p = Evaluate(t);
                for (int s = 0; s < mesh.blendShapeCount; s++) body.SetBlendShapeWeight(s, 0f);
                void Set(string n, float v) { int i = Idx(n); if (i >= 0) body.SetBlendShapeWeight(i, Mathf.Clamp(v, 0f, 100f)); }
                Set("Blink_L", p.blinkL * 100f); Set("Blink_R", p.blinkR * 100f);
                Set("Mouth_Smile", p.smile * 66f); Set("Eye_Smile", p.eyeSmile * 100f);
                Set("Mouth_A", p.a * 80f); Set("Mouth_I", p.i * 80f); Set("Mouth_U", p.u * 80f); Set("Mouth_E", p.e * 80f); Set("Mouth_O", p.o * 80f);
                maxWeightJump = Mathf.Max(maxWeightJump, Mathf.Abs(p.a - prevA)); prevA = p.a;

                // gaze: same math as SuiyueFaceController.ApplyGaze
                block.Clear();
                var mm = new Vector2(p.gaze.x * 4.5f, p.gaze.y * 2.6f);
                block.SetVector("_GazeR", new Vector4(mm.x * 0.01078f, mm.y * 0.02156f, 0, 0));
                block.SetVector("_GazeL", new Vector4(mm.x * 0.01004f, mm.y * 0.02008f, 0, 0));
                body.SetPropertyBlock(block, 1);

                var rt = RenderTexture.GetTemporary(rtDesc);
                var outRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, outRt);   // second render: blend shapes update one render late
                var prev = RenderTexture.active; RenderTexture.active = outRt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, $"f{f:D3}.png"), tex.EncodeToPNG());
                RenderTexture.active = prev; cam.targetTexture = null;
                Object.DestroyImmediate(tex); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(outRt);
            }
            Debug.Log($"[FaceAnim] wrote {frames + 1} frames, max per-frame vowel step {maxWeightJump:F3}");
            EditorApplication.Exit(0);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// 团子展示出图（中华杯造型页与转台视频）。只读模型，不改任何资源。
    /// 输出 Library/TuanziShowcase/&lt;tag&gt;/：
    ///   views/front|side|back|three_quarter|three_quarter_back.png（正交，同机位同光，用于三视图）
    ///   views/sheet.png（四视图拼成一张）
    ///   detail/head|head_back|tail_clip.png（透视特写）
    ///   hero.png（四分之三透视主视觉）
    ///   turntable/frame_000.png…（360° 序列），turntable.mp4（编辑器支持时由 MediaEncoder 直接写出）
    /// 命令行：-executeMethod RailwayRenaissance.Characters.EditorTools.TuanziShowcaseCapture.Run
    ///   -tuanziModel &lt;模型或预制体路径&gt;  默认 Assets/Models/Meshy/Tuanzi/Tuanzi.fbx
    ///   -tuanziMaterial &lt;材质路径&gt;     默认 Assets/Models/Meshy/Tuanzi/Tuanzi.mat（不存在则沿用模型自带材质）
    ///   -tuanziTag &lt;名字&gt;  -tuanziClip &lt;动作名&gt; -tuanziTime &lt;0..1&gt;  -tuanziFrames &lt;帧数&gt;  -tuanziTransparent
    /// </summary>
    public static class TuanziShowcaseCapture
    {
        const string DefaultModel = "Assets/Models/Meshy/Tuanzi/Tuanzi.fbx";
        const string DefaultMaterial = "Assets/Models/Meshy/Tuanzi/Tuanzi.mat";
        const string OutRoot = "Library/TuanziShowcase";
        const int ViewSize = 2048;
        const int VideoSize = 1080;
        static readonly Color Paper = new Color(0.96f, 0.95f, 0.93f, 1f);

        public sealed class Settings
        {
            public string model = DefaultModel, material = DefaultMaterial, tag = "run", clip;
            public float clipTime;
            public int frames = 180;
            public bool transparent;
        }

        [MenuItem("Railway/Characters/团子展示出图（三视图 + 转台）")]
        static void FromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.GetActiveScene().path;
            try
            {
                string dir = Capture(new Settings { tag = DateTime.Now.ToString("MMdd_HHmm") });
                EditorUtility.RevealInFinder(dir);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!string.IsNullOrEmpty(scene)) EditorSceneManager.OpenScene(scene);
            }
        }

        public static void Run()
        {
            int code = 0;
            try
            {
                var s = new Settings
                {
                    model = Arg("-tuanziModel") ?? DefaultModel,
                    material = Arg("-tuanziMaterial") ?? DefaultMaterial,
                    tag = Arg("-tuanziTag") ?? "run",
                    clip = Arg("-tuanziClip"),
                    transparent = Environment.GetCommandLineArgs().Contains("-tuanziTransparent"),
                };
                if (float.TryParse(Arg("-tuanziTime"), out float t)) s.clipTime = Mathf.Clamp01(t);
                if (int.TryParse(Arg("-tuanziFrames"), out int f)) s.frames = Mathf.Clamp(f, 12, 720);
                Capture(s);
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            finally { EditorUtility.ClearProgressBar(); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        public static string Capture(Settings s)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(s.model);
            if (!source) throw new FileNotFoundException("找不到团子模型", s.model);
            string dir = Path.Combine(OutRoot, s.tag);
            Directory.CreateDirectory(Path.Combine(dir, "views"));
            Directory.CreateDirectory(Path.Combine(dir, "detail"));
            Directory.CreateDirectory(Path.Combine(dir, "turntable"));

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light();
            var pivot = new GameObject("Turntable").transform;
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(source);
            if (!actor) actor = Object.Instantiate(source);
            actor.transform.SetParent(pivot, false);
            foreach (var mb in actor.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;   // 只看静态造型，不跑游戏脚本

            var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var meshes = actor.GetComponentsInChildren<MeshRenderer>(true);
            if (skins.Length == 0 && meshes.Length == 0) throw new Exception("模型里没有可渲染的网格: " + s.model);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(s.material);
            if (mat)
                foreach (var r in skins.Cast<Renderer>().Concat(meshes))
                    r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();
            foreach (var skin in skins) skin.updateWhenOffscreen = true;

            Pose(actor, s);
            Bounds b = Measure(actor);
            // 脚底放到原点、身体中心放到转轴上，所有视角都绕身体中心转
            actor.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            b = Measure(actor);
            float height = b.size.y;
            float radius = Mathf.Max(b.extents.x, b.extents.z) * 1.15f;
            Vector3 mid = new Vector3(0f, b.center.y, 0f);
            Vector3 tailLocal = TailClip(actor, b);   // 转台此时未转，世界坐标即转台本地坐标
            Debug.Log($"[TuanziShowcase] model={s.model} height={height:F3} radius={radius:F3} skins={skins.Length}");

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = s.transparent ? new Color(Paper.r, Paper.g, Paper.b, 0f) : Paper;
            cam.nearClipPlane = 0.001f * height;
            cam.farClipPlane = 100f * height;
            cam.allowHDR = false;

            // 三视图：正交，转模型不转灯
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(height, radius * 2f) * 0.56f;
            Place(cam, mid, 0f, height * 4f, 0f);
            var views = new (string name, float yaw)[] { ("front", 0f), ("three_quarter", 35f), ("side", 90f), ("back", 180f), ("three_quarter_back", 215f) };
            var sheetParts = new Texture2D[4];
            for (int i = 0; i < views.Length; i++)
            {
                EditorUtility.DisplayProgressBar("团子展示出图", views[i].name, i / (float)views.Length * 0.3f);
                pivot.rotation = Quaternion.Euler(0f, -views[i].yaw, 0f);
                var tex = Grab(cam, ViewSize, ViewSize, s.transparent);
                File.WriteAllBytes(Path.Combine(dir, "views", views[i].name + ".png"), tex.EncodeToPNG());
                int slot = Array.IndexOf(new[] { "front", "side", "back", "three_quarter" }, views[i].name);
                if (slot >= 0) sheetParts[slot] = tex; else Object.DestroyImmediate(tex);
            }
            Sheet(sheetParts, Path.Combine(dir, "views", "sheet.png"));
            foreach (var t in sheetParts) Object.DestroyImmediate(t);

            // 透视：主视觉与特写
            cam.orthographic = false;
            pivot.rotation = Quaternion.Euler(0f, -30f, 0f);
            cam.fieldOfView = 26f;
            Place(cam, mid + Vector3.up * height * 0.04f, 0f, height * 2.7f, -6f);
            Save(cam, Path.Combine(dir, "hero.png"), 1600, 2000, s.transparent);

            Vector3 head = new Vector3(0f, b.min.y + height * 0.78f, 0f);
            cam.fieldOfView = 22f;
            pivot.rotation = Quaternion.Euler(0f, -20f, 0f);
            Place(cam, head, 0f, height * 1.25f, -4f);
            Save(cam, Path.Combine(dir, "detail", "head.png"), 1600, 1600, s.transparent);
            pivot.rotation = Quaternion.Euler(0f, -180f, 0f);
            Save(cam, Path.Combine(dir, "detail", "head_back.png"), 1600, 1600, s.transparent);
            float tailYaw = Mathf.Atan2(tailLocal.x, tailLocal.z) * Mathf.Rad2Deg;
            pivot.rotation = Quaternion.Euler(0f, -tailYaw + 25f, 0f);   // 尾夹转向镜头，略偏一点看出厚度
            Place(cam, pivot.TransformPoint(tailLocal), 0f, height * 0.9f, -8f);
            Save(cam, Path.Combine(dir, "detail", "tail_clip.png"), 1600, 1600, s.transparent);

            // 转台：透视，镜头略俯，转一整圈
            cam.fieldOfView = 24f;
            Place(cam, mid, 0f, Mathf.Max(height, radius * 2f) * 2.6f, -8f);
            string mp4 = Path.Combine(dir, "turntable.mp4");
            MediaEncoder encoder = null;
            try
            {
                encoder = new MediaEncoder(mp4, new VideoTrackAttributes
                {
                    frameRate = new MediaRational(30),
                    width = VideoSize,
                    height = VideoSize,
                    includeAlpha = false,
                    bitRateMode = VideoBitrateMode.High,
                });
            }
            catch (Exception e) { Debug.LogWarning("[TuanziShowcase] 本机编辑器不能直接写 mp4，只输出 PNG 序列：" + e.Message); encoder = null; }
            try
            {
                for (int i = 0; i < s.frames; i++)
                {
                    EditorUtility.DisplayProgressBar("团子展示出图", $"转台 {i + 1}/{s.frames}", 0.3f + 0.7f * i / s.frames);
                    pivot.rotation = Quaternion.Euler(0f, -360f * i / s.frames, 0f);
                    var frame = Grab(cam, VideoSize, VideoSize, false);
                    File.WriteAllBytes(Path.Combine(dir, "turntable", $"frame_{i:D3}.png"), frame.EncodeToPNG());
                    encoder?.AddFrame(frame);
                    Object.DestroyImmediate(frame);
                }
            }
            finally { encoder?.Dispose(); }

            bool wroteMp4 = encoder != null && File.Exists(mp4);
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(pivot.gameObject);
            string full = Path.GetFullPath(dir);
            Debug.Log($"TUANZI_SHOWCASE_OK dir={full} frames={s.frames} mp4={(wroteMp4 ? "yes" : "no")}");
            return full;
        }

        static void Light()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.80f, 0.82f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.60f, 0.60f);
            RenderSettings.ambientGroundColor = new Color(0.40f, 0.37f, 0.36f);
            Directional("Key", 1.05f, new Color(1f, 0.96f, 0.90f), new Vector3(30f, 150f, 0f), LightShadows.Soft);
            Directional("Fill", 0.35f, new Color(0.85f, 0.90f, 1f), new Vector3(15f, -140f, 0f), LightShadows.None);
            Directional("Rim", 0.55f, new Color(1f, 0.97f, 0.92f), new Vector3(20f, 10f, 0f), LightShadows.None);
        }

        static void Directional(string name, float intensity, Color color, Vector3 euler, LightShadows shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Directional; l.intensity = intensity; l.color = color; l.shadows = shadows;
            l.transform.rotation = Quaternion.Euler(euler);
        }

        static void Pose(GameObject actor, Settings s)
        {
            if (string.IsNullOrEmpty(s.clip)) return;   // 默认：模型自带的绑定姿势
            var legacy = actor.GetComponentInChildren<Animation>(true);
            if (legacy)
            {
                var state = legacy.Cast<AnimationState>().FirstOrDefault(st => st.name.IndexOf(s.clip, StringComparison.OrdinalIgnoreCase) >= 0);
                if (state == null) throw new Exception("模型里没有动作 " + s.clip);
                legacy.Play(state.name);
                state.normalizedTime = s.clipTime;
                legacy.Sample();
                legacy.Stop();
                return;
            }
            var clip = AssetDatabase.LoadAllAssetsAtPath(s.model).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.name.IndexOf(s.clip, StringComparison.OrdinalIgnoreCase) >= 0);
            if (!clip) throw new Exception("模型里没有动作 " + s.clip);
            clip.SampleAnimation(actor, clip.length * s.clipTime);
        }

        static Bounds Measure(GameObject actor)
        {
            bool any = false;
            var bounds = new Bounds();
            var baked = new Mesh();
            try
            {
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.BakeMesh(baked, true);
                    var m = skin.transform.localToWorldMatrix;
                    foreach (var v in baked.vertices) Add(m.MultiplyPoint3x4(v));
                }
                foreach (var mf in actor.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices) Add(m.MultiplyPoint3x4(v));
                }
            }
            finally { Object.DestroyImmediate(baked); }
            if (!any) throw new Exception("无法测量模型尺寸");
            return bounds;

            void Add(Vector3 p)
            {
                if (any) bounds.Encapsulate(p);
                else { bounds = new Bounds(p, Vector3.zero); any = true; }
            }
        }

        // 尾夹在尾巴中段：取身体后方、离转轴最远的一段网格的中点附近
        static Vector3 TailClip(GameObject actor, Bounds b)
        {
            var baked = new Mesh();
            try
            {
                Vector3 best = new Vector3(0f, b.center.y, b.min.z);
                float bestScore = float.NegativeInfinity;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.BakeMesh(baked, true);
                    var m = skin.transform.localToWorldMatrix;
                    var verts = baked.vertices;
                    for (int i = 0; i < verts.Length; i += 7)
                    {
                        var p = m.MultiplyPoint3x4(verts[i]);
                        float h = (p.y - b.min.y) / b.size.y;
                        if (h < 0.35f || h > 0.75f) continue;
                        float score = -p.z + Mathf.Abs(p.x) * 0.5f;
                        if (score > bestScore) { bestScore = score; best = p; }
                    }
                }
                return best;
            }
            finally { Object.DestroyImmediate(baked); }
        }

        static void Place(Camera cam, Vector3 target, float yaw, float distance, float pitchDown)
        {
            var dir = Quaternion.Euler(-pitchDown, yaw, 0f) * Vector3.forward;
            cam.transform.position = target + dir * distance;
            cam.transform.LookAt(target);
        }

        static void Save(Camera cam, string path, int w, int h, bool alpha)
        {
            var tex = Grab(cam, w, h, alpha);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static Texture2D Grab(Camera cam, int w, int h, bool alpha)
        {
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 8 });
            var prev = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();   // 第二次让阴影与蒙皮都已更新
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                if (!alpha)
                {
                    var px = tex.GetPixels32();
                    for (int i = 0; i < px.Length; i++) px[i].a = 255;
                    tex.SetPixels32(px);
                }
                tex.Apply();
                return tex;
            }
            finally
            {
                RenderTexture.active = prev;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        // 正、侧、背、四分之三四张横排
        static void Sheet(Texture2D[] parts, string path)
        {
            int size = parts[0].width, gap = size / 16;
            var sheet = new Texture2D(size * 4 + gap * 5, size + gap * 2, TextureFormat.RGBA32, false);
            var fill = Enumerable.Repeat((Color32)Paper, sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(fill);
            for (int i = 0; i < parts.Length; i++)
                sheet.SetPixels(gap + i * (size + gap), gap, size, size, parts[i].GetPixels());
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }
    }
}

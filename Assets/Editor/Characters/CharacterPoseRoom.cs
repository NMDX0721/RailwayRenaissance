using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Read the existing shared review scene in isolation. Never start the actor import/rebuild path.
    public sealed class CharacterPoseRoom : EditorWindow
    {
        const string Source = "Assets/Scenes/Experimental/Suiyue_R8_Preview1_Test.unity";
        const string XingningPath = "Assets/Prefabs/Characters/Xingning.prefab";
        const string ClothShader = "Assets/Editor/Characters/Diag/RRCharacterPoseRoom.shader";
        static readonly string[] States = { "Idle", "Walk", "Run", "Wave", "Talk", "Inspect", "Sit_Idle", "Jump", "Idle_LookAround" };
        static readonly string[] Poses = { "待机", "走路", "跑步", "挥手", "交谈", "检查", "坐姿", "跳跃", "张望" };
        static readonly string[] Actors = { "岁月  ·  Preview 1a", "苏星柠" };
        static readonly string[] Views = { "全身", "面部", "脚下" };
        static readonly string[] Lights = { "原棚基准", "侧光展示" };
        static readonly string[] Angles = { "正面", "斜侧", "侧面", "背面" };
        static readonly float[] Yaw = { 0, 35, 90, 180 };
        static readonly float[] Height = { 2.12f, .54f, .76f };

        Room room;
        int who, pose, shot, angle, light;
        float phase = .28f;
        bool guides, section;
        bool redraw = true;
        string error;

        [MenuItem("Railway/Characters/角色检查棚")]
        public static void Open() => GetWindow<CharacterPoseRoom>("角色检查棚").Show();

        void OnEnable()
        {
            minSize = new Vector2(390, 425);
            EditorApplication.playModeStateChanged += OnPlayMode;
            redraw = true;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            CloseRoom();
        }

        void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) CloseRoom();
            if (state == PlayModeStateChange.EnteredEditMode) Repaint();
        }

        void CloseRoom() { room?.Dispose(); room = null; redraw = true; }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("请退出播放模式后检查角色。", MessageType.Info);
                return;
            }
            if (error != null)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                if (GUILayout.Button("重新加载原棚")) { who = 0; error = null; redraw = true; }
                return;
            }

            EditorGUI.BeginChangeCheck();
            who = GUILayout.Toolbar(who, Actors);
            using (new EditorGUILayout.HorizontalScope())
            {
                pose = EditorGUILayout.Popup(pose, Poses, GUILayout.Width(94));
                phase = GUILayout.HorizontalSlider(phase, 0, .999f);
                GUILayout.Label(phase.ToString("P0"), GUILayout.Width(44));
            }
            shot = GUILayout.Toolbar(shot, Views);
            angle = GUILayout.Toolbar(angle, Angles);
            using (new EditorGUILayout.HorizontalScope())
            {
                light = GUILayout.Toolbar(light, Lights, GUILayout.ExpandWidth(true));
                guides = GUILayout.Toggle(guides, "刻度", "Button", GUILayout.Width(60));
                using (new EditorGUI.DisabledScope(shot != 2))
                    section = GUILayout.Toggle(section, "地面剖视", "Button", GUILayout.Width(78));
            }
            if (EditorGUI.EndChangeCheck()) redraw = true;

            Rect frame = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                try
                {
                    if (redraw)
                    {
                        room ??= new Room();
                        room.Sample(who, pose, phase);
                        room.Draw(shot, angle, light, guides, section && shot == 2);
                        redraw = false;
                    }
                    EditorGUI.DrawRect(frame, new Color(.115f, .132f, .146f));
                    GUI.DrawTexture(frame, room.Frame, ScaleMode.ScaleToFit);
                }
                catch (Exception ex) { CloseRoom(); error = ex.Message; Debug.LogException(ex); Repaint(); }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                string height = $"画幅 {Height[shot]:0.00} m";
                GUILayout.Label(room == null ? height : height + $"   素体最低点 {room.BottomMm:+0.0;-0.0;0} mm");
                using (new EditorGUI.DisabledScope(room == null || redraw))
                if (GUILayout.Button("导出 PNG", GUILayout.Width(84)))
                {
                    var name = $"{Actors[who]}_{States[pose]}_{Views[shot]}_{Angles[angle]}_{Lights[light]}_{phase:0.000}";
                    string path = EditorUtility.SaveFilePanel("导出检查图", "", name, "png");
                    if (!string.IsNullOrEmpty(path)) File.WriteAllBytes(path, room.Frame.EncodeToPNG());
                }
            }
            GUILayout.Label("动作定帧，星柠固定常态表情，不含运行时 IK。刻度每大格 10 cm，负值在地面以下。", EditorStyles.wordWrappedMiniLabel);
        }

        sealed class Room : IDisposable
        {
            readonly Scene scene;
            readonly Camera camera;
            readonly Light key, fill;
            readonly Quaternion keyAngle, fillAngle;
            readonly Color keyColor, fillColor;
            readonly float keyPower, fillPower;
            readonly GameObject ground;
            readonly Material cloth;
            readonly Mesh backdrop, skin;
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly GameObject[] actors = new GameObject[2];
            Animator actor;
            Action sampleNormal;
            int lastActor = -1, lastPose = -1;
            float lastPhase;
            public Texture2D Frame { get; private set; }
            public float BottomMm { get; private set; }

            public Room()
            {
                scene = EditorSceneManager.OpenPreviewScene(Source);
                if (!scene.IsValid()) throw new InvalidOperationException("未能以预览方式打开 " + Source);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    GameObject Root(string name) => roots.SingleOrDefault(x => x.name == name)
                        ?? throw new InvalidOperationException("检查棚缺少 " + name);
                    actors[0] = Root("Suiyue_R8_Preview1");
                    camera = Root("Main Camera").GetComponent<Camera>();
                    camera.enabled = false;
                    camera.scene = scene;
                    camera.cameraType = CameraType.Preview;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(.55f, .59f, .61f);
                    camera.orthographic = true;
                    camera.nearClipPlane = .025f;
                    camera.farClipPlane = 12;
                    camera.useOcclusionCulling = false;
                    key = Root("KeySun").GetComponent<Light>();
                    fill = Root("Fill").GetComponent<Light>();
                    keyAngle = key.transform.rotation; fillAngle = fill.transform.rotation;
                    keyColor = key.color; fillColor = fill.color;
                    keyPower = key.intensity; fillPower = fill.intensity;

                    // Reuse the original ground at Y=0. The rear panel follows the lens, never the actor.
                    ground = Root("Ground");
                    if (Mathf.Abs(ground.transform.position.y) > .0001f)
                        throw new InvalidOperationException("原检查棚地面不在零点，请核对基准。");
                    var shader = AssetDatabase.LoadAssetAtPath<Shader>(ClothShader);
                    if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                        throw new InvalidOperationException("检查棚背景着色器不可用。");
                    cloth = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    skin = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                    backdrop = new Mesh { hideFlags = HideFlags.HideAndDontSave, name = "Metre backdrop" };
                    backdrop.vertices = new[] {
                        new Vector3(-4,0,-2), new Vector3(4,0,-2), new Vector3(4,0,4), new Vector3(-4,0,4),
                        new Vector3(-4,-2,-2), new Vector3(4,-2,-2), new Vector3(4,4,-2), new Vector3(-4,4,-2)
                    };
                    backdrop.triangles = new[] { 0,2,1, 0,3,2, 4,5,6, 4,6,7 };
                    backdrop.RecalculateNormals();
                    ground.transform.localScale = Vector3.one;
                    ground.GetComponent<MeshFilter>().sharedMesh = backdrop;
                    var renderer = ground.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = cloth;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                catch { Dispose(); throw; }
            }

            public void Dispose()
            {
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
                foreach (Object obj in new Object[] { Frame, cloth, backdrop, skin }) if (obj) Object.DestroyImmediate(obj);
            }

            // Xingning is a local development asset, not required to compile or open Suiyue.
            // Its serialized mesh has all facial weights at 100. Sample only its own face driver
            // on this disposable instance. Never broadcast lifecycle messages to the whole rig.
            static Action BindNormal(GameObject instance)
            {
                var face = instance.GetComponents<MonoBehaviour>().SingleOrDefault(c =>
                    c && c.GetType().FullName == "RailwayRenaissance.Characters.XingningFace");
                if (!face) throw new InvalidOperationException("星柠缺少原有的 XingningFace 组件。");
                Type type = face.GetType();
                const BindingFlags local = BindingFlags.Instance | BindingFlags.NonPublic;
                var awake = type.GetMethod("Awake", local);
                var step = type.GetMethod("LateUpdate", local);
                var set = type.GetMethod("SetEmotion");
                var blink = type.GetField("autoBlink");
                if (awake == null || step == null || set == null || blink == null)
                    throw new InvalidOperationException("星柠表情驱动有更新，请复核常态采样接口。");
                awake.Invoke(face, null);
                blink.SetValue(face, false);
                var normal = Enum.Parse(set.GetParameters().Single().ParameterType, "Normal");
                set.Invoke(face, new[] { normal });
                return () => step.Invoke(face, null);
            }

            public void Sample(int who, int pose, float phase)
            {
                if (lastActor == who && lastPose == pose && Mathf.Approximately(lastPhase, phase)) return;
                if (!actors[who])
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XingningPath);
                    if (!prefab) throw new InvalidOperationException("本机未安装星柠预制体。");
                    actors[who] = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                }
                for (int i = 0; i < actors.Length; i++) if (actors[i]) actors[i].SetActive(i == who);
                actor = actors[who].GetComponent<Animator>();
                if (!actor || !actor.isHuman || !actor.runtimeAnimatorController) throw new InvalidOperationException("检查对象没有可采样的人形动作。");
                // Several poses can be sampled within a single editor frame.
                foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.updateWhenOffscreen = true;
                    renderer.forceMatrixRecalculationPerRender = true;
                }
                actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                actor.Rebind();
                // Hold the shared controller in the requested state rather than transitioning to Idle.
                actor.SetFloat("Speed", pose == 1 ? 2f : pose == 2 ? 5f : 0f);
                actor.SetBool("IsSitting", States[pose] == "Sit_Idle");
                actor.SetBool("IsTalking", States[pose] == "Talk");
                if (who == 1)
                {
                    sampleNormal ??= BindNormal(actors[1]);
                    // Sample neutral before the requested body clip; dialogue must not add a
                    // time-dependent mouth shape. Keep the authored seated corrective.
                    actor.Play(States[pose] == "Sit_Idle" ? "Sit_Idle" : "Idle", 0, 0f);
                    actor.Update(0);
                    sampleNormal();
                }
                actor.Play(States[pose], 0, phase);
                actor.Update(0);
                if (actor.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash(States[pose]))
                    throw new InvalidOperationException("动作未进入 " + States[pose]);

                var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == (who == 0 ? "Suiyue_Body" : "BodyBase"));
                if (who == 1)
                {
                    float Weight(string key) => body.GetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex(key));
                    if (!(Weight("Blink") < 1 && Weight("Grin") < 1 && Weight("Smile") > 90))
                        throw new InvalidOperationException("星柠常态表情未正确采样，已停止绘制。");
                }
                // As in XingningSetup, the imported FBX scale is baked once. Do not apply it again.
                body.BakeMesh(skin);
                var worldUp = Quaternion.Inverse(body.transform.rotation) * Vector3.up;
                float baseY = body.transform.position.y;
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                skin.GetVertices(vertices);
                foreach (Vector3 p in vertices)
                {
                    float y = Vector3.Dot(worldUp, p) + baseY;
                    low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                }
                if (!(high - low > .45f && high - low < 2.3f))
                    throw new InvalidOperationException($"请核对蒙皮比例：{high - low:F3} m");
                BottomMm = low * 1000;
                lastActor = who; lastPose = pose; lastPhase = phase;
            }

            public void Draw(int shot, int angle, int lighting, bool guides, bool section)
            {
                // Keep the sampled pose unchanged between lamps/lenses. No material edits on characters.
                bool side = lighting == 1;
                key.transform.rotation = side ? Quaternion.Euler(24, 138, 0) : keyAngle;
                fill.transform.rotation = side ? Quaternion.Euler(14, -63, 0) : fillAngle;
                key.color = side ? new Color(1f, .956f, .894f) : keyColor;
                fill.color = side ? new Color(.77f, .87f, 1f) : fillColor;
                key.intensity = side ? 1.14f : keyPower;
                fill.intensity = side ? .44f : fillPower;
                Quaternion turn = Quaternion.Euler(0, Yaw[angle], 0);
                ground.transform.rotation = turn;
                cloth.SetFloat("_Guides", guides ? 1 : 0);
                cloth.SetFloat("_Section", section ? 1 : 0);
                Vector3 target = new Vector3(0, .91f, 0);
                if (shot == 1) target = actor.GetBoneTransform(HumanBodyBones.Head).position + .055f * Vector3.up;
                if (shot == 2)
                {
                    target = (actor.GetBoneTransform(HumanBodyBones.LeftFoot).position + actor.GetBoneTransform(HumanBodyBones.RightFoot).position) * .5f;
                    target.y = .16f;
                }
                var pitch = section || shot == 1 ? 0 : (shot == 2 ? 12 : 5);
                camera.transform.position = target + turn * Quaternion.Euler(-pitch, 0, 0) * Vector3.forward * 4;
                camera.transform.LookAt(target, Vector3.up);
                camera.orthographicSize = Height[shot] * .5f;
                int w = shot == 2 ? 1600 : 1080, h = shot == 2 ? 960 : 1080;
                camera.aspect = (float)w / h;
                if (!Frame || Frame.width != w || Frame.height != h)
                {
                    if (Frame) Object.DestroyImmediate(Frame);
                    Frame = new Texture2D(w, h, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                }
                var previous = RenderTexture.active;
                RenderTexture rt = null, down = null;
                try
                {
                    rt = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32);
                    down = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                    camera.targetTexture = rt;
                    camera.Render();
                    Graphics.Blit(rt, down);
                    RenderTexture.active = down;
                    Frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    Frame.Apply(false);
                }
                finally
                {
                    camera.targetTexture = null;
                    RenderTexture.active = previous;
                    if (down) RenderTexture.ReleaseTemporary(down);
                    if (rt) RenderTexture.ReleaseTemporary(rt);
                }
            }
        }

        // Exercise the same sampler and renderer as the editor window. No Play Mode or asset rebuild.
        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the editor window for interactive previews.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("A graphics device is required.");
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-rrPoseOut");
            string dir = i >= 0 && i + 1 < args.Length ? args[i+1] : "Library/CharacterPoseRoom";
            Directory.CreateDirectory(dir);
            var active = SceneManager.GetActiveScene();
            bool dirty = active.isDirty;
            int count = EditorSceneManager.previewSceneCount;
            using (var room = new Room())
            for (int person = 0; person < Actors.Length; person++)
            {
                string id = person == 0 ? "Suiyue" : "Xingning";
                for (int state = 0; state < States.Length; state++)
                {
                    room.Sample(person, state, .28f);
                    Debug.Log($"[PoseRoom] {id}/{States[state]} mesh bottom {room.BottomMm:F2} mm");
                }
                byte[] Snap(string name, int view, int angle, int lamp, bool guides = false, bool cut = false)
                {
                    room.Draw(view, angle, lamp, guides, cut);
                    var pixels = room.Frame.GetPixels32();
                    int magenta = 0, darkest = 255, brightest = 0;
                    for (int k = 0; k < pixels.Length; k += 31)
                    {
                        Color32 p = pixels[k];
                        if (p.r > 242 && p.g < 10 && p.b > 242) magenta++;
                        darkest = Mathf.Min(darkest, p.g);
                        brightest = Mathf.Max(brightest, p.g);
                    }
                    if (magenta > 4 || brightest - darkest < 65)
                        throw new InvalidOperationException("Invalid or blank render: " + name);
                    var image = room.Frame.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(dir, id + "_" + name + ".png"), image);
                    return image;
                }
                room.Sample(person, 0, .28f);
                Snap("body", 0, 0, 0, true);
                var a = Snap("face_A", 1, 0, 0);
                var b = Snap("face_B", 1, 0, 1);
                if (a.SequenceEqual(b)) throw new InvalidOperationException("Lighting A/B did not change the image.");
                room.Draw(0, 1, 1, false, false);
                var rest = room.Frame.GetPixels32();
                room.Sample(person, 3, .46f);
                Snap("wave", 0, 1, 1);
                var wave = room.Frame.GetPixels32();
                int changed = 0;
                for (int k = 0; k < rest.Length; ++k)
                    if (Mathf.Abs(rest[k].g - wave[k].g) > 20) ++changed;
                Debug.Log($"[PoseRoom] {id} idle/wave same lens: {changed} pixels changed");
                if (changed < rest.Length / 100)
                    throw new InvalidOperationException("Pose did not update in the rendered frame: " + id);
                room.Sample(person, 1, .22f);
                Snap("walk", 2, 2, 0, true);
                Snap("section", 2, 2, 0, true, true);
            }
            if (active != SceneManager.GetActiveScene() || dirty != active.isDirty || EditorSceneManager.previewSceneCount != count)
                throw new InvalidOperationException("Preview did not close cleanly.");
            Debug.Log("CHARACTER_POSE_ROOM_OK actors=2 poses=9 frames=12");
        }
    }
}

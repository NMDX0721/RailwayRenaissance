#if UNITY_EDITOR
using System;
using System.Linq;
using RailwayRenaissance.World.VillageDraft;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools.WalkExperience
{
    // Editor session only. The player build, default scene and save remain untouched.
    [InitializeOnLoad]
    public static class WufengWalkExperience
    {
        internal const string SceneName = "WufengCorridor_V1";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";
        const string MenuPath = "Railway/World/雾峰站与村道/打开观察线面板";
        const string Key = "RR.WF.WalkExperience.R1";
        const string RootName = "WF_Walk_Experience_R1_Preview";
        // Batch-only screenshot hold: pre-arm by the same public Editor panel path,
        // then switch its actual visual toggle deliberately after capturing original A.
        internal const string SoloReviewHoldKey = "RR.WF.WalkExperience.SoloQA.Hold";
        static WufengWalkLook appearance;
        static WufengWalkLandmarks landscape;
        static WufengWalkSound sound;
        static GameObject root;
        static double poll;
        static bool Building => WufengSite.Building;
        internal static bool Armed => SessionState.GetBool(Key, false);
        internal static bool Active => root;
        internal static bool HasProposals => landscape != null && landscape.HasProposals;
        internal static bool HasSound => sound != null;
        internal static WufengWalkLook Appearance => appearance;
        internal static WufengWalkLandmarks Landscape => landscape;
        internal static string Status { get; private set; } = "此功能默认关闭。";
        internal static Scene Corridor => SceneManager.GetSceneByName(SceneName);
        static Scene ReadyScene => EditorApplication.isPlaying && Corridor.IsValid() && Corridor.isLoaded &&
            !Building && Time.frameCount >= 10 ? Corridor : default;

        static WufengWalkExperience()
        {
            EditorApplication.playModeStateChanged += mode =>
            {
                if (mode == PlayModeStateChange.EnteredPlayMode && Armed) Listen();
                if (mode == PlayModeStateChange.ExitingPlayMode ||
                    mode == PlayModeStateChange.EnteredEditMode && Armed)
                    Disarm();
            };
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            SceneManager.sceneUnloaded += scene => { if (scene.name != SceneName) return; Stop(); if (Armed) Listen(); };
            if (Armed) EditorApplication.delayCall += Listen;
        }

        [MenuItem(MenuPath)]
        public static void OpenPanel() => WufengWalkWindow.ShowPanel();

        internal static void ArmBeforePlay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先结束当前 Play，再启动带原村路的完整观察线。");
            if (!Armed)
            {
                SessionState.SetBool(Key + ".RouteWas", WufengVillageRoute.EnabledForSession);
                SessionState.SetBool(Key, true);
            }
            // The original route must register terrain occupation during WufengSite.Steps.
            // Never late-install its colliders on settled ecology/terrain.
            WufengVillageRoute.EnabledForSession = true;
            Status = "下次进入雾峰走廊时加载观察线；退出 Play 后还原。";
        }

        internal static void Disarm()
        {
            if (Armed)
            {
                WufengVillageRoute.EnabledForSession = SessionState.GetBool(Key + ".RouteWas", false);
                SessionState.SetBool(Key, false);
            }
            Stop();
            Status = "已还原造型、灯位和材质。若本次 Play 已加载原村路，退出 Play 即撤回临时道路。";
        }

        static void Listen()
        {
            if (!Armed || !EditorApplication.isPlaying) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!Armed || !EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            if (EditorApplication.timeSinceStartup < poll) return;
            poll = EditorApplication.timeSinceStartup + .23;
            if (Application.isBatchMode && SessionState.GetBool(SoloReviewHoldKey,false)) return;
            if (!ReadyScene.IsValid() || Active || Find<WufengCorridorTrainBridge>(ReadyScene) == null) return;
            try
            {
                ApplyNow();
                EditorApplication.update -= Tick;
            }
            catch (Exception ex)
            {
                Disarm();
                Status = "没有应用观察线：" + ex.Message;
                Debug.LogException(ex);
            }
        }

        internal static void ApplyNow()
        {
            var scene = ReadyScene;
            Need(scene.IsValid(), "尚未进入已加载完的雾峰走廊 Play。");
            if (Active) return;
            var align = Find<RailwayCorridorAlignment>(scene);
            var terrain = Find<CorridorTerrainStreamer>(scene);
            var route = Find<WufengVillageRoute>(scene);
            Need(align && terrain && Math.Abs(align.CrossingWufengS - 185.0) < .010, "现行走廊的地形或 K0+185 不匹配。");
            root = new GameObject(RootName) { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                appearance = new WufengWalkLook(scene, align, root.transform);
                landscape = new WufengWalkLandmarks(align, terrain, root.transform);
                landscape.BuildValley();
                Status = "观察线已启用：雨棚、黄带、村路景框。" +
                    (route && route.Surface ? " 旧村路正在本次 Play 中生效。" :
                        " 本次没有启用既有村路；退出 Play 再用完整入口。");
                Debug.Log("[WF WALK] READY " + appearance.Diagnostics + " | " + landscape.Diagnostics);
            }
            catch { Stop(); throw; }
        }

        internal static void ToggleAppearance()
        {
            if (Active) Disarm();
            else ApplyNow();
        }

        internal static void SetProposals(bool enabled)
        {
            if (landscape == null) return;
            landscape.Proposals(enabled);
            Status = enabled ? landscape.Diagnostics : "兼容性轮廓已隐藏。";
        }

        internal static void SetSound(bool enabled)
        {
            if (!root) return;
            if (enabled && sound == null)
                sound = new WufengWalkSound(root.transform, Find<RailwayCorridorAlignment>(Corridor));
            else if (!enabled && sound != null)
            {
                sound.Dispose();
                sound = null;
            }
        }

        internal static void Stop()
        {
            EditorApplication.update -= Tick;
            sound?.Dispose(); sound = null;
            landscape?.Dispose(); landscape = null;
            appearance?.Dispose(); appearance = null;
            if (root) HideAndDestroy(root);
            root = null;
        }

        internal static void HideAndDestroy(GameObject g)
        {
            if (!g) return;
            g.SetActive(false);
            if (Application.isPlaying) Object.Destroy(g);
            else Object.DestroyImmediate(g);
        }

        internal static void DestroyTransient(Object o)
        {
            if (!o) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        internal static T Find<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var g in scene.GetRootGameObjects())
            {
                var component = g.GetComponentInChildren<T>();
                if (component) return component;
            }
            return null;
        }

        internal static Transform Find(Scene scene, string name)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            // Queried at initialization, never from a render or per-frame path.
            return scene.GetRootGameObjects().SelectMany(t => t.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == name).Take(2).ToArray() switch
                {
                    { Length: 1 } hit => hit[0],
                    _ => null
                };
        }

        internal static void Need(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException("[WF WALK] " + why);
        }

        internal static Vector3 At(RailwayCorridorAlignment a, float chainage, float right, float up = 0)
        {
            var sample = a.SampleAt(chainage);
            return sample.Position + sample.Right * right + Vector3.up * up;
        }
    }

    public sealed class WufengWalkWindow : EditorWindow
    {
        static readonly GUIContent Heading = new("雾峰观察线 · Play 预览");
        Vector2 scroll;

        internal static void ShowPanel()
        {
            var w = GetWindow<WufengWalkWindow>("雾峰观察线");
            w.minSize = new Vector2(405, 375);
        }

        void OnInspectorUpdate() => Repaint();

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(Heading, EditorStyles.largeLabel);
            EditorGUILayout.HelpBox(WufengWalkExperience.Status, MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("下次 Play 启用（可经游戏原入口进入）"))
                    Try(WufengWalkExperience.ArmBeforePlay);
                if (GUILayout.Button("直接开原雾峰走廊并 Play"))
                    Try(() =>
                    {
                        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                        EditorSceneManager.OpenScene(WufengWalkExperience.ScenePath, OpenSceneMode.Single);
                        WufengWalkExperience.ArmBeforePlay();
                        EditorApplication.EnterPlaymode();
                    });
            }

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button(WufengWalkExperience.Active ? "A · 恢复原画面" : "B · 应用局部光影"))
                    Try(WufengWalkExperience.ToggleAppearance);
            }
            using (new EditorGUI.DisabledScope(!WufengWalkExperience.Active))
            {
                bool outline = EditorGUILayout.ToggleLeft("附加勘查轮廓：远处村屋与旧茶厂",
                    WufengWalkExperience.HasProposals);
                if (outline != WufengWalkExperience.HasProposals)
                    Try(() => WufengWalkExperience.SetProposals(outline));
                bool audio = EditorGUILayout.ToggleLeft("近处檐滴与山风（仍受现有效果音设置控制）",
                    WufengWalkExperience.HasSound);
                if (audio != WufengWalkExperience.HasSound)
                    Try(() => WufengWalkExperience.SetSound(audio));
            }

            if (WufengWalkExperience.Armed && !EditorApplication.isPlaying &&
                GUILayout.Button("取消下次启用"))
                WufengWalkExperience.Disarm();
            EditorGUILayout.Space(7f);
            EditorGUILayout.LabelField("两条原地走线", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("A 站台：X 下车，沿站房侧走。经西侧雨棚向东，抬眼找站牌，再向轨道一侧转身看南坡。", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("B 村道：由站房东侧巷道进站前街，沿缓坡到村路，走到 K0+185 路边停看。两侧均从路肩观察，不引导跨越落杆。", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("既有操作：WASD 走、V 换视角、M 换人/鼠。路、信号和列车仍走原逻辑；勘查轮廓无室内。北河和新西库只在规划图预留。", EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        static void Try(Action run)
        {
            try { run(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}
#endif

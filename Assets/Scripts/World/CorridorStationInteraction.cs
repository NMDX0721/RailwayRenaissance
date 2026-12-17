using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Quests;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.UI.Tablet.Apps;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰 3D 走廊站房与五鼠设施交互驱动：
    /// 1) 依据玩家脚底位置（自动适配 1.65 m 人类与 0.20 m 五鼠尺度）就近高亮提示 `[E] 交互对象`；
    /// 2) 按 E 键打开对应经营终端页签，或触发五鼠暖窝回血、五鼠滚轮加速旋转、沙发小憩与摇樱花互动。
    /// </summary>
    public sealed class CorridorStationInteraction : MonoBehaviour
    {
        WufengCorridorTrainBridge bridge;
        InteractPanel promptHint;
        InteractPanel toastHint;
        float toastUntil;
        CorridorInteractableAnchor nearestAnchor;
        readonly List<CorridorInteractableAnchor> anchors = new();
        readonly Dictionary<Transform, float> wheelSpinVelocities = new();
        float nextRefreshTime;
        string lastPromptId, lastPromptKey;
        CabContextInteraction cabInput;
        static bool anchorsDirty;
        public static string NearbyAnchorTitle { get; private set; }

        // every anchor use, after it has been reported to the quests (the quest runner listens for its own spots)
        public static event System.Action<CorridorInteractableAnchor> AnchorUsed;

        // anchors made or removed at run time: look the list up again
        public static void InvalidateAnchors() => anchorsDirty = true;

        void Awake()
        {
            bridge = GetComponent<WufengCorridorTrainBridge>();
            if (GetComponent<WorldQuestRunner>() == null) gameObject.AddComponent<WorldQuestRunner>();
            TabletRDAAppUI.OnDayEnded += HandleRdaDayEnded;
        }

        void Start()
        {
            if (PlayerPrefs.GetInt("Wufeng.TabletHintShown.v1", 0) == 0)
            {
                PlayerPrefs.SetInt("Wufeng.TabletHintShown.v1", 1);
                PlayerPrefs.Save();
                ShowQuickNotice("Xiaomi Pad 36 Ultra 已就绪",
                    CorridorMobileGamepadInput.IsTouchOnlyMode
                        ? "点顶部「平板」随时抬起平板：打开 RDA 经营调度、音乐原声与归途档案；靠近站房设施点按「交互」即可直达对应页面。"
                        : "按 Tab 随时抬起平板：打开 RDA 经营调度、音乐原声与归途档案；靠近站房设施按 E 可直达对应页面。");
            }
        }

        void OnDisable() => CloseAll();
        void OnDestroy()
        {
            TabletRDAAppUI.OnDayEnded -= HandleRdaDayEnded;
            CloseAll();
        }

        void HandleRdaDayEnded()
        {
            CrewVitals.Rest(1.0f);
            CrewVitals.Eat(0.25f);
            var atmos = CorridorAtmosphereController.Current ?? FindAnyObjectByType<CorridorAtmosphereController>();
            if (atmos != null) atmos.SetHour(7.5f);
        }

        void CloseAll()
        {
            ClearPrompt();
            ClearToast();
            NearbyAnchorTitle = null;
            WufengManagementUI.Close();      // its panel is modal and lives on the shared layer: left open it outlives the scene
        }

        void RefreshAnchorList()
        {
            anchors.Clear();
            anchors.AddRange(FindObjectsByType<CorridorInteractableAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateWheelSpins(dt);
            WufengManagementUI.Tick();

            if (toastHint != null && Time.unscaledTime >= toastUntil)
                ClearToast();
            else
                toastHint?.Refresh();

            if (bridge == null || !bridge.IsWorldWalking || bridge.IsFreeFlying || InteractPanel.ModalShown)
            {
                ClearPrompt();
                return;
            }

            if (Time.unscaledTime >= nextRefreshTime)
            {
                nextRefreshTime = Time.unscaledTime + 0.5f;
                if (anchors.Count == 0) RefreshAnchorList();
            }
            if (anchorsDirty) { anchorsDirty = false; RefreshAnchorList(); }

            nearestAnchor = FindNearestAnchor();
            if (nearestAnchor == null)
            {
                NearbyAnchorTitle = null;
                ClearPrompt();
                return;
            }
            NearbyAnchorTitle = nearestAnchor.title;

            ShowPrompt(nearestAnchor);
            promptHint?.Refresh();

            // the quest runner may have taken this press (aiming at a signal, the flag sweep)
            if (WorldQuestRunner.Busy || WorldQuestRunner.PressTakenFrame == Time.frameCount) return;
            if (Pressed()) TriggerAnchor(nearestAnchor);
        }

        // the interact key chosen in the settings; E when the cab controls that hold it are not around
        CabContextInteraction Bound()
        {
            if (cabInput == null) cabInput = FindAnyObjectByType<CabContextInteraction>();
            return cabInput != null && cabInput.isActiveAndEnabled ? cabInput : null;
        }

        bool Pressed()
        {
            if (CorridorMobileGamepadInput.ConsumeInteractPressed()) return true;
            var cab = Bound();
            if (cab != null) return cab.PrimaryPressed;
            var kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
        }

        CorridorInteractableAnchor FindNearestAnchor()
        {
            Vector3 feet = bridge.PlayerFeetPosition;
            bool isMouse = bridge.IsMouseScale;
            CorridorInteractableAnchor best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < anchors.Count; i++)
            {
                var a = anchors[i];
                if (a == null || !a.gameObject.activeInHierarchy) continue;
                if (isMouse && !a.mouseFriendly) continue;

                float radius = isMouse ? Mathf.Max(1.35f, a.interactRadius * 0.78f) : a.interactRadius;
                Vector3 delta = a.transform.position - feet;
                if (Mathf.Abs(delta.y) > (isMouse ? 1.4f : 2.4f)) continue;

                float dSq = delta.x * delta.x + delta.z * delta.z;
                if (dSq <= radius * radius && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = a;
                }
            }
            return best;
        }

        void ShowPrompt(CorridorInteractableAnchor a)
        {
            var cab = Bound();
            string key = CorridorMobileGamepadInput.IsGamepadActive
                ? "X"
                : (CorridorMobileGamepadInput.IsTouchOnlyMode
                    ? "点按交互"
                    : (cab != null ? cab.PrimaryLabel : "E"));
            if (lastPromptId == a.anchorId && lastPromptKey == key && promptHint != null && promptHint.Alive) return;
            ClearPrompt();
            lastPromptId = a.anchorId;
            lastPromptKey = key;
            promptHint = new InteractPanel(PanelDock.BottomCenter, 420f, $"[{key}] {a.title}", margin: 78f).Passive();
            string sub = a.subtitle ?? "";
            if (CorridorMobileGamepadInput.IsTouchOnlyMode)
                sub = sub.Replace("按 E ", "点按「交互」").Replace("按E", "点按「交互」");
            promptHint.Text(() => sub, InteractTheme.Small);
            promptHint.Refresh();
        }

        void ClearPrompt()
        {
            promptHint?.Remove();
            promptHint = null;
            lastPromptId = null;
            NearbyAnchorTitle = null;
        }

        void ClearToast()
        {
            toastHint?.Remove();
            toastHint = null;
        }

        void TriggerAnchor(CorridorInteractableAnchor a)
        {
            ClearPrompt();
            // quests hear every use; the phone is a conversation, signals and gates report the state they were left in
            switch (a.kind)
            {
                case CorridorAnchorKind.Telephone:
                    WorldQuests.Report(WorldQuests.Kind.Talk, a.anchorId);
                    break;
                case CorridorAnchorKind.SignalLever:
                    if (a.target is SemaphoreSignal signal)
                    {
                        signal.IsProceed = !signal.IsProceed;
                        ShowQuickNotice(a.title, signal.IsProceed ? "臂板扬起，信号开放（绿）。" : "臂板落平，信号关闭（红）。");
                        WorldQuests.Report(WorldQuests.Kind.Signal, a.anchorId + (signal.IsProceed ? ".clear" : ".stop"));
                    }
                    break;
                case CorridorAnchorKind.CrossingGate:
                    if (a.target is LevelCrossingGate gate)
                    {
                        gate.IsClosed = !gate.IsClosed;
                        ShowQuickNotice(a.title, gate.IsClosed ? "栏杆放下，警示灯闪烁。" : "栏杆抬起，道口放行。");
                        WorldQuests.Report(WorldQuests.Kind.Gate, a.anchorId + (gate.IsClosed ? ".closed" : ".open"));
                    }
                    break;
                default:
                    WorldQuests.Report(WorldQuests.Kind.Interact, a.anchorId);
                    break;
            }
            AnchorUsed?.Invoke(a);

            switch (a.kind)
            {
                case CorridorAnchorKind.DispatchDesk:
                    if (!GameMainUI.ShowOverlayRda(1, 0, false, "平板 RDA · 发车方案"))
                        WufengManagementUI.Open(0, "已接入雾峰站行车调度台");
                    break;
                case CorridorAnchorKind.StrategyBoard:
                    if (!GameMainUI.ShowOverlayRda(1, 1, false, "平板 RDA · 经营策略"))
                        WufengManagementUI.Open(1, "已翻开站务四维经营策略板");
                    break;
                case CorridorAnchorKind.OrderBoard:
                    if (!GameMainUI.ShowOverlayRda(3, 0, false, "平板 RDA · 在办订单"))
                        WufengManagementUI.Open(2, "已查看站务大厅委托公告板");
                    break;
                case CorridorAnchorKind.DepotShed:
                    if (!GameMainUI.ShowOverlayRda(2, 0, false, "平板 RDA · 车库与班组人员"))
                        WufengManagementUI.Open(3, "已调阅老陈地沟车库与班组名册");
                    break;
                case CorridorAnchorKind.TicketCounter:
                case CorridorAnchorKind.ShortwaveRadio:
                    if (!GameMainUI.ShowOverlayRda(4, 0, false, $"平板 RDA · {a.title}"))
                        WufengManagementUI.Open(4, $"已接入「{a.title}」");
                    break;
                case CorridorAnchorKind.RestSofa:
                    CrewVitals.Rest(0.35f);
                    if (!GameMainUI.ShowOverlayRda(0, 1, false, "在沙发小憩片刻（活力 +35%），右下角可「结束一天」"))
                        WufengManagementUI.Open(5, "在值班沙发歇脚或结算今日");
                    break;
                case CorridorAnchorKind.MouseNest:
                    CrewVitals.Rest(0.45f);
                    CrewVitals.Eat(0.30f);
                    ShowQuickNotice("五鼠暖窝歇脚", "钻进铺满干稻草与奶酪碎屑的小木箱，活力 +45%，饱食 +30%！");
                    break;
                case CorridorAnchorKind.MouseWheel:
                    if (a.spinTarget != null)
                        wheelSpinVelocities[a.spinTarget] = 520f;
                    CrewVitals.Rest(0.15f);
                    ShowQuickNotice("五鼠跑轮全速运转", "小爪子踩得飞快！鼠鼠士气大振，活力 +15%！");
                    break;
                case CorridorAnchorKind.SakuraTree:
                    ShowQuickNotice("轻摇雾峰樱花树", "几瓣淡粉樱花顺着春风飘落到站台盲道砖上。");
                    break;
            }
        }

        void ShowQuickNotice(string title, string body)
        {
            ClearToast();
            toastHint = new InteractPanel(PanelDock.BottomCenter, 440f, title, margin: 78f).Passive();
            toastHint.Text(() => body, InteractTheme.Small);
            toastHint.Refresh();
            toastUntil = Time.unscaledTime + 3.0f;
        }

        void UpdateWheelSpins(float dt)
        {
            if (wheelSpinVelocities.Count == 0) return;
            var keys = new List<Transform>(wheelSpinVelocities.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Transform t = keys[i];
                if (t == null) { wheelSpinVelocities.Remove(t); continue; }
                float vel = wheelSpinVelocities[t];
                t.Rotate(Vector3.forward, vel * dt, Space.Self);
                vel = Mathf.MoveTowards(vel, 0f, 95f * dt);
                if (vel <= 0.1f) wheelSpinVelocities.Remove(t);
                else wheelSpinVelocities[t] = vel;
            }
        }
    }
}

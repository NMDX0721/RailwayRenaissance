using System;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰走廊探索的二级/三级折叠交互卡片与新手引导：
    /// 1) 一级：右侧边栏折叠圆钮「走廊漫游」；
    /// 2) 二级：3 个页签（视角与出行 / 摄影与天时 / 指南与快捷键）；
    /// 3) 三级：可折叠子卡（指定上车位置、完整快捷键对照表）与非模态 4 步交互引导。
    /// </summary>
    public sealed class WufengCorridorExploreUI : MonoBehaviour
    {
        const string GuidePrefKey = "Wufeng.Corridor.ExploreGuide.v1";
        static readonly string[] PresetLabels =
        {
            "清晨 07:30", "上午 10:00", "午后 14:30", "金色 16:45", "黄昏 18:15"
        };

        WufengCorridorTrainBridge bridge;
        InteractPanel drawer, tutorialPanel;
        VisualElement thirdPersonDistRow, hourSliderRow, autoAdvanceRow;
        int activeTab, tutorialStep;
        bool showSeatPicker, showShortcutTable, tutorialActive;

        public bool DrawerOpen
        {
            get => drawer != null && drawer.Alive && drawer.Open;
            set { EnsureDrawer(); if (drawer != null) drawer.Open = value; }
        }

        public int ActiveTab
        {
            get => activeTab;
            set => activeTab = Mathf.Clamp(value, 0, 2);
        }

        public int TutorialStep => tutorialStep;
        public bool TutorialVisible => tutorialActive && tutorialPanel != null && tutorialPanel.Alive;

        void Awake()
        {
            bridge = GetComponent<WufengCorridorTrainBridge>() ?? FindAnyObjectByType<WufengCorridorTrainBridge>();
        }

        void Start()
        {
            EnsureDrawer();
            if (!Application.isBatchMode && PlayerPrefs.GetInt(GuidePrefKey, 1) == 1)
                BeginTutorial(persistEnable: false);
        }

        void Update()
        {
            if (bridge == null)
                bridge = GetComponent<WufengCorridorTrainBridge>() ?? FindAnyObjectByType<WufengCorridorTrainBridge>();
            if (bridge == null) return;

            EnsureDrawer();
            SyncConditionalRows();
            drawer?.Refresh();

            if (tutorialActive)
            {
                AdvanceTutorialByState();
                tutorialPanel?.Refresh();
            }
        }

        void OnDisable()
        {
            drawer?.Remove();
            drawer = null;
            tutorialPanel?.Remove();
            tutorialPanel = null;
        }

        public void RestartTutorial() => BeginTutorial(persistEnable: true);

        public void SyncNow()
        {
            if (bridge == null)
                bridge = GetComponent<WufengCorridorTrainBridge>() ?? FindAnyObjectByType<WufengCorridorTrainBridge>();
            EnsureDrawer();
            SyncConditionalRows();
            drawer?.Refresh();
            if (tutorialActive)
            {
                AdvanceTutorialByState();
                tutorialPanel?.Refresh();
            }
        }

        public void DismissTutorial()
        {
            tutorialActive = false;
            tutorialPanel?.Remove();
            tutorialPanel = null;
            if (!Application.isBatchMode)
            {
                PlayerPrefs.SetInt(GuidePrefKey, 0);
                PlayerPrefs.Save();
            }
        }

        void BeginTutorial(bool persistEnable)
        {
            tutorialStep = 0;
            tutorialActive = true;
            if (persistEnable && !Application.isBatchMode)
            {
                PlayerPrefs.SetInt(GuidePrefKey, 1);
                PlayerPrefs.Save();
            }
            EnsureTutorialPanel();
        }

        void EnsureDrawer()
        {
            if (drawer != null && drawer.Alive) return;
            drawer = new InteractPanel(PanelDock.TopRight, 430f, folded: "漫游", icon: Icon.Outside);

            // 二级页签切换
            drawer.Chips(
                new InteractPanel.Chip("视角与出行", () => activeTab = 0, () => activeTab == 0),
                new InteractPanel.Chip("摄影与天时", () => activeTab = 1, () => activeTab == 1),
                new InteractPanel.Chip("指南与快捷键", () => activeTab = 2, () => activeTab == 2));

            BuildTravelTab();
            BuildAtmosphereTab();
            BuildGuideTab();
        }

        void BuildTravelTab()
        {
            Func<bool> onTab = () => activeTab == 0;

            drawer.Text(() =>
            {
                if (bridge == null) return "";
                if (bridge.IsFreeFlying) return "当前状态：自由穿墙视角（可在「摄影与天时」或按 F8/Esc 退出）";
                if (!bridge.IsWorldWalking)
                    return bridge.CurrentSpeedMps >= 0.5f
                        ? $"当前状态：列车运行中（{bridge.CurrentSpeedMps:F1} m/s，停车后可开门或点击下车）"
                        : "当前状态：车内乘务/驾驶位（可直接走出已打开的车门，或点击下车）";
                string cam = bridge.IsThirdPerson ? "第三人称" : "第一人称";
                string scale = bridge.IsMouseScale ? "0.20 m 五鼠尺度" : "1.65 m 常规尺度";
                return $"当前状态：车外步行 · {cam} · {scale}";
            }, InteractTheme.Small, InteractTheme.TextSoft, visible: onTab);

            // 上下车控制
            drawer.Dials(
                new InteractPanel.Chip("下车步行 (X)", () => bridge?.StepOffTrain(),
                    () => false,
                    () => onTab() && bridge != null && !bridge.IsWorldWalking && !bridge.IsFreeFlying).With(Icon.Walk),
                new InteractPanel.Chip("返回列车 (X)", () => bridge?.StepOnTrain(),
                    () => false,
                    () => onTab() && bridge != null && bridge.IsWorldWalking).With(Icon.Cab));

            // 三级折叠卡：指定上车位置
            drawer.Chips(
                new InteractPanel.Chip(
                    () => showSeatPicker ? "收起上车位置 ▴" : "选择上车位置 ▾",
                    () => showSeatPicker = !showSeatPicker,
                    () => showSeatPicker,
                    onTab));

            drawer.Chips(
                new InteractPanel.Chip("驾驶室 (1)", () => bridge?.StepOnTrain(0), null, () => onTab() && showSeatPicker),
                new InteractPanel.Chip("客室前 (2)", () => bridge?.StepOnTrain(1), null, () => onTab() && showSeatPicker),
                new InteractPanel.Chip("客室后 (3)", () => bridge?.StepOnTrain(2), null, () => onTab() && showSeatPicker),
                new InteractPanel.Chip("尾端 (4)", () => bridge?.StepOnTrain(3), null, () => onTab() && showSeatPicker),
                new InteractPanel.Chip("站台外 (6)", () => bridge?.StepOnTrain(5), null, () => onTab() && showSeatPicker));

            // 第一/第三人称切换（车外步行时显示）
            drawer.Text(() => "人称视角（滚轮或滑块可调 3P 镜距）", InteractTheme.Small, InteractTheme.TextSoft,
                visible: () => onTab() && bridge != null && bridge.IsWorldWalking);

            drawer.Chips(
                new InteractPanel.Chip("第一人称 (V/F5)", () => bridge?.SetThirdPerson(false),
                    () => bridge != null && !bridge.IsThirdPerson,
                    () => onTab() && bridge != null && bridge.IsWorldWalking),
                new InteractPanel.Chip("第三人称 (V/F5)", () => bridge?.SetThirdPerson(true),
                    () => bridge != null && bridge.IsThirdPerson,
                    () => onTab() && bridge != null && bridge.IsWorldWalking));

            drawer.Slider(
                () => bridge == null ? "第三人称镜距" : $"第三人称镜距：{bridge.ThirdPersonDistance:F2} m",
                0.65f, 6.0f,
                () => bridge != null ? bridge.ThirdPersonDistance : 3.2f,
                v => { if (bridge != null) bridge.ThirdPersonDistance = v; });
            thirdPersonDistRow = LastBodyChild(drawer);

            // 角色尺度（车外步行时显示）
            drawer.Text(() => "角色尺度", InteractTheme.Small, InteractTheme.TextSoft,
                visible: () => onTab() && bridge != null && bridge.IsWorldWalking);

            drawer.Chips(
                new InteractPanel.Chip("正常身高 1.65 m (M)", () => bridge?.SetMouseScale(false),
                    () => bridge != null && !bridge.IsMouseScale,
                    () => onTab() && bridge != null && bridge.IsWorldWalking),
                new InteractPanel.Chip("五鼠视角 0.20 m (M)", () => bridge?.SetMouseScale(true),
                    () => bridge != null && bridge.IsMouseScale,
                    () => onTab() && bridge != null && bridge.IsWorldWalking));

            drawer.Chips(
                new InteractPanel.Chip("站务与模拟经营终端", () => { DrawerOpen = false; WufengManagementUI.Open(0); },
                    () => WufengManagementUI.IsOpen, onTab));
        }

        void BuildAtmosphereTab()
        {
            Func<bool> onTab = () => activeTab == 1;

            drawer.Chips(
                new InteractPanel.Chip(
                    () => bridge != null && bridge.IsFreeFlying ? "退出自由穿墙视角 (F8/Esc)" : "开启自由穿墙视角 (F8)",
                    () => bridge?.ToggleFreeFly(),
                    () => bridge != null && bridge.IsFreeFlying,
                    onTab));

            drawer.Text(
                () => "穿墙飞操作：WASD 前后左右 · E/空格 上升 · Q/Ctrl 下降 · Shift/Alt 加速",
                InteractTheme.Small, InteractTheme.TextSoft,
                visible: () => onTab() && bridge != null && bridge.IsFreeFlying);

            drawer.Text(() => "时段快选 (F6)", InteractTheme.Small, InteractTheme.TextSoft, visible: onTab);

            var presetChips = new InteractPanel.Chip[PresetLabels.Length];
            for (int i = 0; i < PresetLabels.Length; i++)
            {
                int idx = i;
                presetChips[i] = new InteractPanel.Chip(
                    PresetLabels[idx],
                    () => bridge?.SetTimePreset(idx),
                    () => bridge != null && bridge.TimePresetIndex == idx && bridge.Atmosphere != null && !bridge.Atmosphere.AutoAdvance,
                    () => onTab() && bridge != null && bridge.Atmosphere != null);
            }
            drawer.Chips(presetChips);

            drawer.Slider(
                () =>
                {
                    if (bridge == null || bridge.Atmosphere == null) return "天时：未就绪";
                    float h = bridge.Atmosphere.Hour;
                    int hh = Mathf.FloorToInt(h);
                    int mm = Mathf.FloorToInt((h - hh) * 60f);
                    return $"天时调节：{hh:00}:{mm:00}";
                },
                5.5f, 20.5f,
                () => bridge != null && bridge.Atmosphere != null ? bridge.Atmosphere.Hour : 10f,
                v =>
                {
                    if (bridge == null || bridge.Atmosphere == null) return;
                    bridge.Atmosphere.AutoAdvance = false;
                    bridge.Atmosphere.SetHour(v);
                });
            hourSliderRow = LastBodyChild(drawer);

            drawer.Toggle(
                () => "自动昼夜流转 (F7)",
                () => bridge != null && bridge.Atmosphere != null && bridge.Atmosphere.AutoAdvance,
                v => { if (bridge != null && bridge.Atmosphere != null) bridge.Atmosphere.AutoAdvance = v; });
            autoAdvanceRow = LastBodyChild(drawer);
        }

        void BuildGuideTab()
        {
            Func<bool> onTab = () => activeTab == 2;

            drawer.Text(() => "交互教程与全功能卡片入口", InteractTheme.Small, InteractTheme.TextSoft, visible: onTab);
            drawer.Chips(
                new InteractPanel.Chip("重播漫游引导", RestartTutorial, () => TutorialVisible, onTab),
                new InteractPanel.Chip("收起引导", DismissTutorial, null, () => onTab() && TutorialVisible));

            // 三级折叠卡：完整快捷键对照表
            drawer.Chips(
                new InteractPanel.Chip(
                    () => showShortcutTable ? "收起完整快捷键对照表 ▴" : "展开完整快捷键对照表 ▾",
                    () => showShortcutTable = !showShortcutTable,
                    () => showShortcutTable,
                    onTab));

            drawer.Text(
                () => "· 上下车：停车后直接走过已打开车门，或按 X\n" +
                      "· 1P / 3P 切换：车外按 V 或 F5（滚轮缩放镜距）\n" +
                      "· 五鼠 0.20 m 尺度：车外按 M\n" +
                      "· 自由穿墙视角：随时按 F8 进入/退出（Esc 也可退出）\n" +
                      "· 时段预设 / 自动昼夜：F6 / F7\n" +
                      "· 快捷上车位：1~5 车厢位，6 站台位\n" +
                      "· 平板：Tab 呼出/收起，F 切换窗口与全屏；视角循环改为 Z\n" +
                      "（以上全部功能均可在「视角与出行」「摄影与天时」卡片中鼠标点击完成）",
                InteractTheme.Small, InteractTheme.TextSoft,
                visible: () => onTab() && showShortcutTable);
        }

        void EnsureTutorialPanel()
        {
            if (tutorialPanel != null && tutorialPanel.Alive) return;
            tutorialPanel = new InteractPanel(PanelDock.BottomCenter, 560f, "漫游引导", margin: 22f);

            tutorialPanel.Text(() => tutorialStep switch
            {
                0 => "步骤 1/4 · 下车步行：停车状态下，您可以直接走过已打开的侧门下车，或按 X / 点击下方按钮下车。",
                1 => "步骤 2/4 · 切换第一 / 第三人称：在车外按 V / F5 或点击下方按钮切换第三人称，滚轮可调整镜距。",
                2 => "步骤 3/4 · 五鼠 0.20 m 视角：按 M 或点击下方按钮，体验五鼠贴地尺度的站台与缝隙穿行。",
                _ => "步骤 4/4 · 摄影与天时：点击右侧边栏「漫游 → 摄影与天时」，可开启 F8 穿墙自由视角与 F6/F7 魔幻黄昏。"
            }, InteractTheme.Body, InteractTheme.Text);

            tutorialPanel.Chips(
                new InteractPanel.Chip("立即下车 (X)", () => bridge?.StepOffTrain(), null, () => tutorialStep == 0),
                new InteractPanel.Chip("切换第三人称 (V/F5)", () => bridge?.SetThirdPerson(true), null, () => tutorialStep == 1),
                new InteractPanel.Chip("切换五鼠视角 (M)", () => bridge?.SetMouseScale(true), null, () => tutorialStep == 2),
                new InteractPanel.Chip("打开漫游", () => { DrawerOpen = true; ActiveTab = 1; }, null, () => tutorialStep >= 3),
                new InteractPanel.Chip("完成引导", DismissTutorial, null, () => tutorialStep >= 3),
                new InteractPanel.Chip("跳过此步", () =>
                {
                    if (tutorialStep < 3) tutorialStep++;
                    else DismissTutorial();
                }, null, () => tutorialStep < 3),
                new InteractPanel.Chip("不再提示", DismissTutorial));
        }

        void AdvanceTutorialByState()
        {
            if (bridge == null) return;
            if (tutorialStep == 0 && bridge.IsWorldWalking) tutorialStep = 1;
            else if (tutorialStep == 1 && bridge.IsWorldWalking && bridge.IsThirdPerson) tutorialStep = 2;
            else if (tutorialStep == 2 && bridge.IsWorldWalking && bridge.IsMouseScale) tutorialStep = 3;
            else if (tutorialStep == 3 && (bridge.IsFreeFlying || (DrawerOpen && activeTab == 1))) DismissTutorial();
        }

        void SyncConditionalRows()
        {
            SetRowVisible(thirdPersonDistRow, activeTab == 0 && bridge != null && bridge.IsWorldWalking && bridge.IsThirdPerson);
            bool hasAtmos = activeTab == 1 && bridge != null && bridge.Atmosphere != null;
            SetRowVisible(hourSliderRow, hasAtmos);
            SetRowVisible(autoAdvanceRow, hasAtmos);
        }

        static VisualElement LastBodyChild(InteractPanel panel) =>
            panel.Body.childCount > 0 ? panel.Body.ElementAt(panel.Body.childCount - 1) : null;

        static void SetRowVisible(VisualElement row, bool visible)
        {
            if (row != null)
                row.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰 3D 走廊一体化模拟经营面板（移植原 2D 调度/策略/委托/车库人员/电台账房/日结系统）：
    /// 使用原生 InteractPanel(PanelDock.Center, isModal: true).Window(Close) 构建，
    /// 打开时自动暂停角色移动，支持在 3D 站房内走近物件按 E 呼出或从「漫游」抽屉直达。
    /// </summary>
    public static class WufengManagementUI
    {
        static InteractPanel modal;
        static int activeTab;
        static string statusToast;
        static float statusToastUntil;

        static readonly string[] TabNames = { "调度台", "策略板", "委托订单", "车库人员", "电台账房", "休息日结" };

        public static bool IsOpen => modal != null && modal.Alive;

        public static void Open(int initialTab = 0, string contextHint = null)
        {
            Close();
            activeTab = Mathf.Clamp(initialTab, 0, TabNames.Length - 1);
            if (!string.IsNullOrEmpty(contextHint))
            {
                statusToast = contextHint;
                statusToastUntil = Time.unscaledTime + 4.0f;
            }
            Rebuild();
        }

        public static void Close()
        {
            modal?.Remove();
            modal = null;
        }

        public static void Tick()
        {
            if (modal != null && modal.Alive)
                modal.Refresh();
        }

        static void ShowToast(string msg)
        {
            statusToast = msg;
            statusToastUntil = Time.unscaledTime + 3.5f;
            Rebuild();
        }

        static void Rebuild()
        {
            modal?.Remove();
            modal = new InteractPanel(PanelDock.Center, 720f,
                    $"雾峰站务与经营终端  ·  第 {GameData.GetDay()} 日  ·  资金 {GameData.GetMoney():N0} 沙币  ·  口碑 {GameData.Trust}",
                    isModal: true)
                .Window(Close);

            // 顶部 6 页签切换条
            var tabChips = new InteractPanel.Chip[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                int idx = i;
                tabChips[i] = new InteractPanel.Chip(
                    TabNames[i],
                    () => { activeTab = idx; Rebuild(); },
                    () => activeTab == idx);
            }
            modal.Chips(tabChips);

            if (!string.IsNullOrEmpty(statusToast) && Time.unscaledTime <= statusToastUntil)
                modal.Text(() => $"▶ {statusToast}", InteractTheme.Small, InteractTheme.Accent, bold: true);

            modal.Space(6f);

            switch (activeTab)
            {
                case 0: BuildDispatchTab(); break;
                case 1: BuildStrategyTab(); break;
                case 2: BuildOrdersTab(); break;
                case 3: BuildCrewTab(); break;
                case 4: BuildFinanceRadioTab(); break;
                case 5: BuildRestEndDayTab(); break;
            }

            modal.Space(10f);
            modal.Chips(new InteractPanel.Chip("关闭面板 (Esc)", Close));
            modal.Refresh();
            modal.Settle();
        }

        static void BuildDispatchTab()
        {
            var plan = GameData.GetCurrentDispatchPlan();
            modal.Text(() => "今日行车调度方案", InteractTheme.Body + 1, InteractTheme.Text, bold: true);
            modal.Text(() => $"当前方案：{plan.Name}（{plan.Summary} · 预计客流 {plan.PassengerDelta:+#;-#;0} · 车况 {plan.TrainConditionDelta:+#;-#;0}）\n" +
                             $"列车车况：{GameData.TrainCondition}% · 上日客流：{GameData.DailyPassengerChange:+#;-#;0} 人 · 上日盈亏：{GameData.DailyMoneyChange:+#;-#;0} 沙币");

            modal.Chips(
                new InteractPanel.Chip("切换下一档发车方案", () =>
                {
                    GameData.CycleDispatchPlan();
                    var next = GameData.GetCurrentDispatchPlan();
                    ShowToast($"已将发车方案调整为：{next.Name}");
                }, () => true),
                new InteractPanel.Chip("前往日结出发", () =>
                {
                    activeTab = 5;
                    Rebuild();
                }));
        }

        static void BuildStrategyTab()
        {
            modal.Text(() => "站务与经营四维策略", InteractTheme.Body + 1, InteractTheme.Text, bold: true);
            for (int s = 0; s < DayLoopController.StrategyTitles.Length; s++)
            {
                int slot = s;
                int curVal = DayLoopController.GetStrategyValue(slot);
                string[] opts = DayLoopController.StrategyOptions(slot);
                string desc = DayLoopController.StrategyDescription(slot, curVal);

                modal.Text(() => $"【{DayLoopController.StrategyTitles[slot]}】当前：{opts[curVal]} — {desc}", InteractTheme.Small);
                var seg = new InteractPanel.Chip[opts.Length];
                for (int o = 0; o < opts.Length; o++)
                {
                    int optVal = o;
                    seg[o] = new InteractPanel.Chip(
                        opts[o],
                        () =>
                        {
                            DayLoopController.SetStrategyValue(slot, optVal);
                            ShowToast($"{DayLoopController.StrategyTitles[slot]} 已切换为「{opts[optVal]}」");
                        },
                        () => optVal == curVal);
                }
                modal.Chips(seg);
            }
        }

        static void BuildOrdersTab()
        {
            OrderManager.Initialize();
            List<GameOrder> orders = OrderManager.GetActiveOrders();
            modal.Text(() => $"委托公告板（在办 {orders?.Count ?? 0} 项 · 累计完成 {OrderManager.GetCompletedCount()} 项）",
                InteractTheme.Body + 1, InteractTheme.Text, bold: true);

            if (orders == null || orders.Count == 0)
            {
                modal.Text(() => "当前暂无待办委托。可在「休息日结」推进至次日刷新新的沿线订单。");
                modal.Chips(new InteractPanel.Chip("刷新今日委托", () =>
                {
                    OrderManager.GenerateDailyOrders();
                    ShowToast("已重新生成今日委托列表。");
                }, () => true));
                return;
            }

            int shown = 0;
            foreach (var ord in orders)
            {
                if (ord == null || shown >= 4) break;
                shown++;
                string title = ord.title;
                string origin = ord.origin;
                string dest = ord.destination;
                int reward = ord.reward;
                int trustDelta = ord.trustDelta;
                int days = ord.DaysRemaining;
                string oid = ord.id;

                modal.Text(() => $"• {title}（{origin} → {dest}） · 报酬 {reward} 沙币 · 声望 {trustDelta:+#;-#;0} · 剩余 {days} 日",
                    InteractTheme.Small);
                modal.Chips(new InteractPanel.Chip($"核销完成「{title}」", () =>
                {
                    OrderManager.CompleteOrder(oid);
                    ShowToast($"已完成委托「{title}」，收益将在日结入账！");
                }, () => true));
            }
        }

        static void BuildCrewTab()
        {
            CrewManager.Initialize();
            var crew = CrewManager.GetAllCrew();
            modal.Text(() => $"车库与班组成员（{crew?.Count ?? 0} 人） · 机车车况 {GameData.TrainCondition}%",
                InteractTheme.Body + 1, InteractTheme.Text, bold: true);

            if (crew == null || crew.Count == 0)
            {
                modal.Text(() => "暂无在册乘务/保线成员。");
                return;
            }

            int shown = 0;
            foreach (var m in crew)
            {
                if (m == null || shown >= 5) break;
                shown++;
                string status = CrewManager.GetCrewStatusText(m.id);
                string restTag = m.isResting ? "休假中" : $"连班 {m.consecutiveWorkDays} 天";
                string line = $"• {m.name}（{m.role} · 日薪 {m.baseSalary}）— 疲劳 {m.fatigue}% · 忠诚 {m.loyalty:F0} · {restTag}\n  {status}";
                modal.Text(() => line, InteractTheme.Small);
            }
        }

        static void BuildFinanceRadioTab()
        {
            modal.Text(() => "电台与账房简报（定量与定性双口径）", InteractTheme.Body + 1, InteractTheme.Text, bold: true);
            string sandLine = DayLoopController.DescribeSandPenetration(SandRivalManager.GetPenetration("wufeng"));
            string polTier = GameData.GetSanctionTierName();
            string infraGrade = GameData.GetDecayGradeWord();

            modal.Text(() =>
                $"• 可用资金：{GameData.GetMoney():N0} 沙币（上日变动 {GameData.DailyMoneyChange:+#;-#;0}）\n" +
                $"• 沿线信任：{GameData.Trust}（上日变动 {GameData.DailyTrustChange:+#;-#;0}）\n" +
                $"• 沙能动向：{sandLine}\n" +
                $"• 监管评级：{(string.IsNullOrEmpty(polTier) ? "暂无新通报" : polTier)}\n" +
                $"• 线路状况：{(string.IsNullOrEmpty(infraGrade) ? "线路状况尚可" : infraGrade)}");

            if (DayLoopController.HasReport)
            {
                var r = DayLoopController.LastReport;
                modal.Space(6f);
                modal.Text(() => $"最近一次日结（第 {r.Day} 日）：{r.EventTitle}", InteractTheme.Body, InteractTheme.Text, bold: true);
                modal.Text(() => r.EventDescription, InteractTheme.Small);
            }
        }

        static void BuildRestEndDayTab()
        {
            modal.Text(() => "休息与每日经营结算", InteractTheme.Body + 1, InteractTheme.Text, bold: true);
            modal.Text(() => $"当前体力/活力：{Mathf.RoundToInt(CrewVitals.Vitality * 100f)}% · 饱食度：{Mathf.RoundToInt(CrewVitals.Satiety * 100f)}%\n" +
                             "可在站房沙发/茶山小院短暂歇脚恢复活力，或直接「结束今日并结算」推进至次日清晨（07:30）并自动存档。");

            modal.Chips(
                new InteractPanel.Chip("小憩片刻（恢复 35% 活力）", () =>
                {
                    CrewVitals.Rest(0.35f);
                    ShowToast("在值班沙发小憩片刻，活力已恢复。");
                }),
                new InteractPanel.Chip("结束今日并结算（自动存档）", () =>
                {
                    var report = DayLoopController.EndDay();
                    CrewVitals.Rest(1.0f);
                    CrewVitals.Eat(0.25f);
                    var atmos = CorridorAtmosphereController.Current ?? Object.FindAnyObjectByType<CorridorAtmosphereController>();
                    if (atmos != null) atmos.SetHour(7.5f);
                    ShowToast($"第 {report.Day} 日已结算：资金 {report.MoneyDelta:+#;-#;0} · {report.FinanceLine} · {report.TrustLine}（已自动存档）");
                }, () => true));
        }
    }
}

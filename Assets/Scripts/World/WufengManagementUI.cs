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
        static int selectedCrewIndex;
        static int lastSupplyTrustDay = -1;
        static int lastTeaIntelDay = -1;
        static int lastTeaOrderDay = -1;

        /// <summary>每日限购的日期标记随经营存档一起存取：[补给, 茶客消息, 茶单]；读档或没有旧数据时清零。</summary>
        public static int[] CaptureDailyLimits() => new[] { lastSupplyTrustDay, lastTeaIntelDay, lastTeaOrderDay };
        public static void RestoreDailyLimits(int[] days)
        {
            lastSupplyTrustDay = days != null && days.Length > 0 ? days[0] : -1;
            lastTeaIntelDay = days != null && days.Length > 1 ? days[1] : -1;
            lastTeaOrderDay = days != null && days.Length > 2 ? days[2] : -1;
            cachedTeaRumor = null;
        }
        static string cachedTeaRumor;
        static string statusToast;
        static float statusToastUntil;

        static readonly string[] TabNames = { "调度台", "策略板", "委托订单", "车库人员", "电台账房", "休息日结", "小卖部与茶摊" };
        static readonly (string id, string label)[] RoleOptions =
        {
            ("driver", "司机"),
            ("mechanic", "机修"),
            ("conductor", "站务"),
            ("dispatcher", "调度"),
            ("attendant", "乘务")
        };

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
                case 6: BuildShopAndTeaTab(); break;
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

        static string RoleLabel(string roleId)
        {
            for (int i = 0; i < RoleOptions.Length; i++)
                if (RoleOptions[i].id == roleId) return RoleOptions[i].label;
            return string.IsNullOrEmpty(roleId) ? "待命" : roleId;
        }

        static void BuildCrewTab()
        {
            CrewManager.Initialize();
            var crew = CrewManager.GetAllCrew();
            modal.Text(() => $"车库与班组成员（{crew?.Count ?? 0} 人） · 机车车况 {GameData.TrainCondition}%",
                InteractTheme.Body + 1, InteractTheme.Text, bold: true);

            if (crew != null && crew.Count > 0)
            {
                selectedCrewIndex = Mathf.Clamp(selectedCrewIndex, 0, crew.Count - 1);
                var selectorChips = new InteractPanel.Chip[crew.Count];
                for (int i = 0; i < crew.Count; i++)
                {
                    int idx = i;
                    var member = crew[i];
                    selectorChips[i] = new InteractPanel.Chip(
                        $"{member.name}·{RoleLabel(member.role)}",
                        () => { selectedCrewIndex = idx; Rebuild(); },
                        () => selectedCrewIndex == idx);
                }
                modal.Chips(selectorChips);

                var m = crew[selectedCrewIndex];
                if (m != null)
                {
                    string status = CrewManager.GetCrewStatusText(m.id);
                    string restTag = m.isResting ? "休假中" : $"连班 {m.consecutiveWorkDays} 天";
                    string trainTag = m.trainingCooldownDays > 0 ? $"培训冷却 {m.trainingCooldownDays} 天" : "可安排培训";
                    modal.Text(() =>
                        $"• {m.name}（{RoleLabel(m.role)} · 日薪 {m.baseSalary} 沙币）— 疲劳 {m.fatigue}% · 忠诚 {m.loyalty:F0} · {restTag} · {trainTag}\n" +
                        $"  {status}",
                        InteractTheme.Small);

                    var roleChips = new InteractPanel.Chip[RoleOptions.Length];
                    for (int r = 0; r < RoleOptions.Length; r++)
                    {
                        string roleId = RoleOptions[r].id;
                        string roleLabel = RoleOptions[r].label;
                        roleChips[r] = new InteractPanel.Chip(
                            $"派岗:{roleLabel}",
                            () =>
                            {
                                CrewManager.AssignRole(m.id, roleId);
                                ShowToast($"已将 {m.name} 调派至「{roleLabel}」岗位。");
                            },
                            () => m.role == roleId);
                    }
                    modal.Chips(roleChips);

                    string restBtn = m.isResting ? "召回返岗" : "安排休假";
                    string trainBtn = m.trainingCooldownDays > 0
                        ? $"技能培训（冷却 {m.trainingCooldownDays} 天）"
                        : "技能培训（200 沙币）";
                    modal.Chips(
                        new InteractPanel.Chip(restBtn, () =>
                        {
                            bool nextRest = !m.isResting;
                            CrewManager.SetResting(m.id, nextRest);
                            ShowToast(nextRest ? $"已安排 {m.name} 休假恢复。" : $"已召回 {m.name} 返岗执勤。");
                        }),
                        new InteractPanel.Chip(trainBtn, () =>
                        {
                            if (CrewManager.Train(m.id))
                                ShowToast($"已为 {m.name} 安排技能培训（花费 200 沙币，技能稳步提升）。");
                            else if (m.trainingCooldownDays > 0)
                                ShowToast($"{m.name} 培训冷却中，还需 {m.trainingCooldownDays} 天。");
                            else
                                ShowToast("资金不足 200 沙币，暂无法安排技能培训。");
                        }));
                }
            }
            else
            {
                modal.Text(() => "暂无在册乘务/保线成员。");
            }

            modal.Space(6f);
            modal.Text(() => "站务人才招募", InteractTheme.Body, InteractTheme.Text, bold: true);
            var cooldowns = CrewManager.GetChannelCooldowns();
            modal.Chips(
                BuildRecruitChip("community", "社区推荐", 0, cooldowns),
                BuildRecruitChip("ad", "广告招聘", 500, cooldowns),
                BuildRecruitChip("headhunter", "猎头推荐", 2000, cooldowns));
        }

        static InteractPanel.Chip BuildRecruitChip(string channel, string label, int cost, Dictionary<string, int> cooldowns)
        {
            int cd = cooldowns != null && cooldowns.TryGetValue(channel, out int rem) ? rem : 0;
            string costStr = cost <= 0 ? "免费" : $"{cost} 沙币";
            string text = cd > 0 ? $"{label}（冷却 {cd} 天）" : $"{label}（{costStr}）";
            return new InteractPanel.Chip(text, () =>
            {
                if (CrewManager.RecruitByChannel(channel))
                {
                    var all = CrewManager.GetAllCrew();
                    if (all != null && all.Count > 0) selectedCrewIndex = all.Count - 1;
                    string newbie = all != null && all.Count > 0 ? all[all.Count - 1].name : "新成员";
                    ShowToast($"已通过{label}录用「{newbie}」，已加入车库班组！");
                }
                else if (cd > 0)
                {
                    ShowToast($"{label}冷却中，还需 {cd} 天。");
                }
                else
                {
                    ShowToast($"资金不足 {cost} 沙币，无法通过{label}招募。");
                }
            });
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
                if (!string.IsNullOrEmpty(r.OperationsStoryNotice))
                    modal.Text(() => r.OperationsStoryNotice, InteractTheme.Small, InteractTheme.Accent);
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
                    string summary = $"第 {report.Day} 日已结算：资金 {report.MoneyDelta:+#;-#;0} · {report.FinanceLine} · {report.TrustLine}（已自动存档）";
                    if (!string.IsNullOrEmpty(report.OperationsStoryNotice))
                        summary += "\n" + report.OperationsStoryNotice;
                    ShowToast(summary);
                }, () => true));

            var episode = OperationsStory.Pending(GameData.GetDay());
            if (episode != null)
                modal.Chips(new InteractPanel.Chip("阅读运营来讯 · " + episode.Title, () =>
                {
                    if (VNManager.TryStartOperationsEpisode(episode, () => Open(5)))
                        Close();
                    else
                        ShowToast("这条运营来讯暂时无法打开。");
                }));
        }

        static void BuildShopAndTeaTab()
        {
            int today = GameData.GetDay();
            modal.Text(() => "站前铁路小卖部（日常补给与机车备品）", InteractTheme.Body + 1, InteractTheme.Text, bold: true);
            modal.Text(() => $"当前资金：{GameData.GetMoney():N0} 沙币 · 活力 {Mathf.RoundToInt(CrewVitals.Vitality * 100f)}% · 饱食 {Mathf.RoundToInt(CrewVitals.Satiety * 100f)}% · 车况 {GameData.TrainCondition}%",
                InteractTheme.Small);

            bool supplyDoneToday = lastSupplyTrustDay == today;
            modal.Chips(
                new InteractPanel.Chip("站台热便当（18 沙币）", () =>
                {
                    if (!TrySpendMoney(18)) return;
                    CrewVitals.Eat(0.45f);
                    CrewVitals.Rest(0.10f);
                    ShowToast("吃了热气腾腾的站台便当，饱食 +45%，活力 +10%。");
                }),
                new InteractPanel.Chip("五鼠奶酪干粮（12 沙币）", () =>
                {
                    if (!TrySpendMoney(12)) return;
                    CrewVitals.Eat(0.35f);
                    CrewVitals.Rest(0.20f);
                    ShowToast("给五鼠买了奶酪干粮，饱食 +35%，活力 +20%。");
                }),
                new InteractPanel.Chip("机车润滑检修包（80 沙币）", () =>
                {
                    if (GameData.TrainCondition >= 100) { ShowToast("NF-5K 车况已达 100%，无需额外润滑检修。"); return; }
                    if (!TrySpendMoney(80)) return;
                    GameData.AddTrainCondition(12);
                    ShowToast($"已完成机车轴箱与连杆润滑，车况提升至 {GameData.TrainCondition}%。");
                }),
                new InteractPanel.Chip(supplyDoneToday ? "信号电池与手旗（今日已购）" : "信号电池与手旗（45 沙币）", () =>
                {
                    if (lastSupplyTrustDay == GameData.GetDay()) { ShowToast("今日已补充过信号电池与手旗，明日再来。"); return; }
                    if (!TrySpendMoney(45)) return;
                    lastSupplyTrustDay = GameData.GetDay();
                    GameData.AddTrust(2);
                    ShowToast("补充了站台手旗与信号灯电池，沿线口碑 +2。");
                }));

            modal.Space(6f);
            modal.Text(() => "站前老茶摊 · 李阿姨茶棚", InteractTheme.Body + 1, InteractTheme.Text, bold: true);
            bool orderDoneToday = lastTeaOrderDay == today;
            modal.Chips(
                new InteractPanel.Chip("沏一壶茶山青茶（15 沙币）", () =>
                {
                    if (!TrySpendMoney(15)) return;
                    CrewVitals.Rest(0.30f);
                    CrewVitals.Eat(0.10f);
                    lastTeaIntelDay = GameData.GetDay();
                    cachedTeaRumor = ComposeQualitativeTeaRumor();
                    ShowToast("在茶棚歇脚喝茶，活力 +30%，顺便打听到了镇上近况。");
                }),
                new InteractPanel.Chip(orderDoneToday ? "打听货主委托（今日已问）" : "打听货主委托（15 沙币）", () =>
                {
                    if (lastTeaOrderDay == GameData.GetDay()) { ShowToast("今日茶客消息已打听完毕，请查看「委托订单」。"); return; }
                    if (!TrySpendMoney(15)) return;
                    lastTeaOrderDay = GameData.GetDay();
                    OrderManager.Initialize();
                    OrderManager.GenerateDailyOrders();
                    ShowToast("茶客捎来新的沿线货运消息，已刷新「委托订单」！", switchTab: 2);
                }));

            if (lastTeaIntelDay == today && !string.IsNullOrEmpty(cachedTeaRumor))
                modal.Text(() => $"李阿姨茶棚近况：\n{cachedTeaRumor}", InteractTheme.Small);
        }

        static bool TrySpendMoney(int cost)
        {
            if (GameData.GetMoney() < cost)
            {
                ShowToast($"资金不足 {cost} 沙币，无法购买。");
                return false;
            }
            GameData.AddMoney(-cost);
            return true;
        }

        static void ShowToast(string msg, int switchTab)
        {
            activeTab = Mathf.Clamp(switchTab, 0, TabNames.Length - 1);
            ShowToast(msg);
        }

        static string ComposeQualitativeTeaRumor()
        {
            string sandLine = DayLoopController.DescribeSandPenetration(SandRivalManager.GetPenetration("wufeng"));
            string polTier = GameData.GetSanctionTierName();
            string infraGrade = GameData.GetDecayGradeWord();
            string conditionNote = GameData.TrainCondition >= 75 ? "站外机车声气还算顺畅" : "老陈嘀咕机车该抽空抹抹油了";
            return $"• 沿线风声：{sandLine}\n" +
                   $"• 站房传闻：{(string.IsNullOrEmpty(polTier) ? "镇上安稳，未见上面来新检查。" : $"听说近来有「{polTier}」动静。")}\n" +
                   $"• 工务与车况：{(string.IsNullOrEmpty(infraGrade) ? "道砟轨面大致稳当" : infraGrade)}；{conditionNote}。";
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet.SystemShell;
using static RailwayRenaissance.UI.Tablet.TabletUIHelper;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// HyperOS Pad 风格「时钟」应用：
    /// 1) 闹钟：铁路班次默认闹钟 + 自定义新增/开关/删除 + 距下次响铃倒计时 + PlayerPrefs 持久化；
    /// 2) 世界时钟：实时模拟表盘（TabletAnalogClock）+ 数字授时（阿里郎1号）+ 5 城市实时对比；
    /// 3) 秒表：百分秒高精度计时 + 60 秒环形进度 + 计次分圈（高亮最快/最慢圈）+ 超级岛联动；
    /// 4) 计时器：常用铁路/日常预设（试风/泡茶/站停/折返/小憩）+ 环形倒计时 + 超级岛进度与结束通知。
    /// </summary>
    public static class TabletClockAppUI
    {
        const string AlarmsPrefKey = "RR.TabletClock.Alarms.v1";

        [Serializable]
        private sealed class AlarmItem
        {
            public int hour;
            public int minute;
            public string label;
            public string repeat; // "工作日" | "每天" | "仅一次"
            public bool enabled;
            public bool isCustom;
            [NonSerialized] public string lastFired; // 本次运行里已响过的“日期+分钟”，避免同一分钟重复提醒
        }

        [Serializable]
        private sealed class AlarmStore
        {
            public List<AlarmItem> items = new List<AlarmItem>();
        }

        private readonly struct LapRecord
        {
            public readonly int index;
            public readonly float split;
            public readonly float total;

            public LapRecord(int index, float split, float total)
            {
                this.index = index;
                this.split = split;
                this.total = total;
            }
        }

        private static int s_activeTab = 1; // 默认先进入「世界时钟」，其余页签记忆切换
        private static Action<string> s_showToast;

        // Alarm state
        private static List<AlarmItem> s_alarms;
        private static bool s_addingAlarm;
        private static int s_draftHour = 7;
        private static int s_draftMin = 0;
        private static string s_draftLabel = "早班出车";
        private static string s_draftRepeat = "每天";

        // Stopwatch state (shared with TabletSystemToolsAppUI / Super Island)
        private static bool s_swRunning;
        private static float s_swElapsed;
        private static float s_swLastLapAt;
        private static readonly List<LapRecord> s_swLaps = new List<LapRecord>();

        // Countdown timer state
        private static bool s_timerRunning;
        private static float s_timerTotalSec = 180f;
        private static float s_timerRemainingSec = 180f;
        private static string s_timerPresetTitle = "泡茶计时";

        public static bool IsStopwatchRunning => s_swRunning;

        public static void SetToastHandler(Action<string> showToast) => s_showToast = showToast;

        private static void Toast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (s_showToast != null) s_showToast(msg);
            else Debug.Log("[TabletClock] " + msg);
        }

        public static void ToggleStopwatch()
        {
            s_swRunning = !s_swRunning;
            if (s_swRunning)
            {
                s_timerRunning = false;
                RegisterTimerIsland("区间行车测时秒表", "雾峰至茶山单程区间时分", FormatMinSec(s_swElapsed), 0f,
                    () => ToggleStopwatch(), () => ResetStopwatch());
                Toast("秒表已在小米超级岛置顶启动");
            }
            else
            {
                TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
                Toast("秒表已暂停");
            }
        }

        public static void ResetStopwatch()
        {
            s_swRunning = false;
            s_swElapsed = 0f;
            s_swLastLapAt = 0f;
            s_swLaps.Clear();
            TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
            Toast("秒表已归零");
        }

        static float s_alarmCheckTimer;

        static void CheckAlarmsDue(float dt)
        {
            s_alarmCheckTimer += dt;
            if (s_alarmCheckTimer < 1f) return;
            s_alarmCheckTimer = 0f;
            EnsureAlarmsLoaded();
            DateTime now = DateTime.Now;
            string stamp = now.ToString("yyyyMMddHHmm");
            bool weekday = now.DayOfWeek != DayOfWeek.Saturday && now.DayOfWeek != DayOfWeek.Sunday;
            bool changed = false;
            foreach (var al in s_alarms)
            {
                if (!al.enabled || al.hour != now.Hour || al.minute != now.Minute || al.lastFired == stamp) continue;
                if (al.repeat == "工作日" && !weekday) continue;
                al.lastFired = stamp;
                EnsureClockChannel();
                TabletNotify.Post("clock", "闹钟", $"{al.hour:D2}:{al.minute:D2} {al.label}");
                AndroidNative.HapticDouble();
                Toast($"闹钟：{al.label}");
                if (al.repeat == "仅一次") { al.enabled = false; changed = true; }
            }
            if (changed) SaveAlarms();
        }

        public static void TickBackground(float dt)
        {
            CheckAlarmsDue(dt);
            if (s_swRunning)
            {
                s_swElapsed += dt;
                TabletSuperIsland.Instance?.UpdateSession(TabletSuperIsland.IslandAppType.Timer, s =>
                {
                    s.Metric = FormatMinSec(s_swElapsed);
                });
            }
            else if (s_timerRunning)
            {
                s_timerRemainingSec = Mathf.Max(0f, s_timerRemainingSec - dt);
                float prog = s_timerTotalSec > 0.01f ? 1f - (s_timerRemainingSec / s_timerTotalSec) : 1f;
                TabletSuperIsland.Instance?.UpdateSession(TabletSuperIsland.IslandAppType.Timer, s =>
                {
                    s.Metric = FormatMinSec(Mathf.CeilToInt(s_timerRemainingSec));
                    s.Progress = Mathf.Clamp01(prog);
                });

                if (s_timerRemainingSec <= 0f)
                {
                    s_timerRunning = false;
                    s_timerRemainingSec = s_timerTotalSec;
                    TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
                    EnsureClockChannel();
                    TabletNotify.Post("clock", "计时结束", $"{s_timerPresetTitle}已完成");
                    AndroidNative.HapticDouble();
                    Toast($"{s_timerPresetTitle}结束");
                }
            }
        }

        public static void BuildClockApp(VisualElement win)
        {
            EnsureAlarmsLoaded();
            var body = BuildAppBody(win, "时钟", "阿里郎高精度授时中心 · 闹钟 · 世界时钟 · 秒表 · 计时器");

            // 顶部 HyperOS 分段胶囊栏
            var segBar = new VisualElement();
            segBar.style.flexDirection = FlexDirection.Row;
            segBar.style.alignSelf = Align.Center;
            segBar.style.backgroundColor = new Color(0f, 0f, 0f, 0.055f);
            segBar.style.paddingTop = segBar.style.paddingBottom = 4;
            segBar.style.paddingLeft = segBar.style.paddingRight = 4;
            segBar.style.marginBottom = 16;
            RoundCorners(segBar, 22);

            var contentHost = new VisualElement();
            contentHost.style.flexDirection = FlexDirection.Column;

            string[] tabTitles = { "闹钟", "世界时钟", "秒表", "计时器" };
            var tabBtns = new Button[tabTitles.Length];

            Action rebuildActive = null;
            Action updateTabPills = () =>
            {
                for (int i = 0; i < tabBtns.Length; i++)
                {
                    bool active = i == s_activeTab;
                    tabBtns[i].style.backgroundColor = active ? Color.white : Color.clear;
                    tabBtns[i].style.color = active ? AccentSystem : InkSecondary;
                    tabBtns[i].style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
                }
            };

            for (int i = 0; i < tabTitles.Length; i++)
            {
                int idx = i;
                var b = new Button(() =>
                {
                    if (s_activeTab == idx) return;
                    s_activeTab = idx;
                    AndroidNative.HapticTick();
                    updateTabPills();
                    rebuildActive();
                }) { text = tabTitles[i] };
                b.style.height = 36;
                b.style.minWidth = 104;
                b.style.paddingLeft = b.style.paddingRight = 18;
                b.style.fontSize = 14;
                b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
                b.style.unityFontDefinition = Fd();
                RoundCorners(b, 18);
                tabBtns[i] = b;
                segBar.Add(b);
            }

            body.Add(segBar);
            body.Add(contentHost);

            rebuildActive = () =>
            {
                contentHost.Clear();
                switch (s_activeTab)
                {
                    case 0: BuildAlarmTab(contentHost, rebuildActive); break;
                    case 1: BuildWorldClockTab(contentHost); break;
                    case 2: BuildStopwatchTab(contentHost, rebuildActive); break;
                    case 3: BuildTimerTab(contentHost, rebuildActive); break;
                }
            };

            updateTabPills();
            rebuildActive();
        }

        // ==================== Tab 0: 闹钟 ====================
        private static void BuildAlarmTab(VisualElement host, Action refresh)
        {
            var banner = BuildAppCard();
            banner.style.flexDirection = FlexDirection.Row;
            banner.style.justifyContent = Justify.SpaceBetween;
            banner.style.alignItems = Align.Center;

            var infoCol = new VisualElement();
            var nextTitle = new Label(ComputeNextAlarmText());
            nextTitle.style.fontSize = 18;
            nextTitle.style.color = InkPrimary;
            nextTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            nextTitle.style.unityFontDefinition = FdBold();
            infoCol.Add(nextTitle);

            var sub = new Label("闹钟开关变更将实时同步至先民排班与通知中心");
            sub.style.fontSize = 12;
            sub.style.color = InkSecondary;
            sub.style.marginTop = 4;
            sub.style.unityFontDefinition = Fd();
            infoCol.Add(sub);
            banner.Add(infoCol);

            var addBtn = MakePillButton(s_addingAlarm ? "收起" : "+ 新建闹钟", AccentSystem, Color.white, () =>
            {
                s_addingAlarm = !s_addingAlarm;
                AndroidNative.HapticTick();
                refresh();
            });
            banner.Add(addBtn);
            host.Add(banner);

            if (s_addingAlarm)
            {
                var editor = BuildAppCard("新建闹钟");
                var timeRow = new VisualElement();
                timeRow.style.flexDirection = FlexDirection.Row;
                timeRow.style.justifyContent = Justify.Center;
                timeRow.style.alignItems = Align.Center;
                timeRow.style.marginBottom = 14;

                timeRow.Add(MakeStepper("时", () => $"{s_draftHour:D2}", d =>
                {
                    s_draftHour = (s_draftHour + d + 24) % 24;
                    AndroidNative.HapticTick();
                    refresh();
                }));

                var colon = new Label(":");
                colon.style.fontSize = 34; colon.style.color = InkPrimary;
                colon.style.marginLeft = colon.style.marginRight = 14;
                colon.style.unityFontDefinition = FdBold();
                timeRow.Add(colon);

                timeRow.Add(MakeStepper("分", () => $"{s_draftMin:D2}", d =>
                {
                    s_draftMin = (s_draftMin + d * 5 + 60) % 60;
                    AndroidNative.HapticTick();
                    refresh();
                }));
                editor.Add(timeRow);

                editor.Add(MakeChipRow("标签", new[] { "早班出车", "交接班", "保养提醒", "日常闹钟" },
                    () => s_draftLabel, v => { s_draftLabel = v; refresh(); }));
                editor.Add(MakeChipRow("重复", new[] { "仅一次", "每天", "工作日" },
                    () => s_draftRepeat, v => { s_draftRepeat = v; refresh(); }));

                var actRow = new VisualElement();
                actRow.style.flexDirection = FlexDirection.Row;
                actRow.style.justifyContent = Justify.FlexEnd;
                actRow.style.marginTop = 10;
                actRow.Add(MakePillButton("取消", new Color(0f, 0f, 0f, 0.06f), InkPrimary, () =>
                {
                    s_addingAlarm = false;
                    refresh();
                }));
                var save = MakePillButton("保存闹钟", AccentSystem, Color.white, () =>
                {
                    s_alarms.Add(new AlarmItem
                    {
                        hour = s_draftHour,
                        minute = s_draftMin,
                        label = s_draftLabel,
                        repeat = s_draftRepeat,
                        enabled = true,
                        isCustom = true
                    });
                    s_alarms.Sort((a, b) => (a.hour * 60 + a.minute).CompareTo(b.hour * 60 + b.minute));
                    SaveAlarms();
                    s_addingAlarm = false;
                    EnsureClockChannel();
                    TabletNotify.Post("clock", "闹钟已添加", $"{s_draftHour:D2}:{s_draftMin:D2} {s_draftLabel}（{s_draftRepeat}）");
                    AndroidNative.HapticClick();
                    refresh();
                });
                save.style.marginLeft = 10;
                actRow.Add(save);
                editor.Add(actRow);
                host.Add(editor);
            }

            var listCard = BuildAppCard("全部闹钟");
            for (int i = 0; i < s_alarms.Count; i++)
            {
                int idx = i;
                var al = s_alarms[i];
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = row.style.paddingBottom = 12;
                if (i > 0)
                {
                    row.style.borderTopWidth = 1;
                    row.style.borderTopColor = new Color(0f, 0f, 0f, 0.06f);
                }

                var left = new VisualElement();
                var hm = new Label($"{al.hour:D2}:{al.minute:D2}");
                hm.style.fontSize = 32;
                hm.style.color = al.enabled ? InkPrimary : InkSecondary;
                hm.style.unityFontStyleAndWeight = FontStyle.Bold;
                hm.style.unityFontDefinition = FdBold();
                left.Add(hm);

                var meta = new Label($"{al.label} · {al.repeat}");
                meta.style.fontSize = 13;
                meta.style.color = InkSecondary;
                meta.style.unityFontDefinition = Fd();
                left.Add(meta);
                row.Add(left);

                var right = new VisualElement();
                right.style.flexDirection = FlexDirection.Row;
                right.style.alignItems = Align.Center;

                if (al.isCustom)
                {
                    var del = MakePillButton("删除", new Color(0.90f, 0.25f, 0.22f, 0.10f), new Color(0.84f, 0.20f, 0.18f, 1f), () =>
                    {
                        s_alarms.RemoveAt(idx);
                        SaveAlarms();
                        AndroidNative.HapticTick();
                        refresh();
                    });
                    del.style.height = 30;
                    del.style.marginRight = 12;
                    right.Add(del);
                }

                right.Add(MakeToggleSwitch(al.enabled, () =>
                {
                    al.enabled = !al.enabled;
                    SaveAlarms();
                    AndroidNative.HapticClick();
                    if (al.enabled)
                    {
                        EnsureClockChannel();
                        TabletNotify.Post("clock", "闹钟已开启", $"{al.hour:D2}:{al.minute:D2} {al.label}（{al.repeat}）");
                    }
                    refresh();
                }));

                row.Add(right);
                listCard.Add(row);
            }
            host.Add(listCard);
        }

        // ==================== Tab 1: 世界时钟 ====================
        private static void BuildWorldClockTab(VisualElement host)
        {
            var heroCard = BuildAppCard();
            heroCard.style.flexDirection = FlexDirection.Row;
            heroCard.style.alignItems = Align.Center;
            heroCard.style.justifyContent = Justify.Center;
            heroCard.style.paddingTop = heroCard.style.paddingBottom = 26;

            // 左侧模拟表盘（复用 TabletAnalogClock）
            var dialWrap = new VisualElement();
            dialWrap.style.width = 176;
            dialWrap.style.height = 176;
            dialWrap.style.marginRight = 34;
            dialWrap.style.backgroundColor = new Color(0.97f, 0.975f, 0.985f, 1f);
            dialWrap.style.borderTopWidth = dialWrap.style.borderBottomWidth =
                dialWrap.style.borderLeftWidth = dialWrap.style.borderRightWidth = 2;
            dialWrap.style.borderTopColor = dialWrap.style.borderBottomColor =
                dialWrap.style.borderLeftColor = dialWrap.style.borderRightColor = new Color(0f, 0f, 0f, 0.08f);
            RoundCorners(dialWrap, 88);
            dialWrap.Add(new TabletAnalogClock(() => dialWrap.panel != null));
            AddDialNumber(dialWrap, "12", 78, 10);
            AddDialNumber(dialWrap, "3", 150, 77);
            AddDialNumber(dialWrap, "6", 81, 146);
            AddDialNumber(dialWrap, "9", 14, 77);
            heroCard.Add(dialWrap);

            // 右侧数字授时读数
            var rightCol = new VisualElement();
            rightCol.style.alignItems = Align.FlexStart;

            var timeLbl = new Label(DateTime.Now.ToString("HH:mm:ss"));
            timeLbl.style.fontSize = 50;
            timeLbl.style.color = InkPrimary;
            timeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            timeLbl.style.unityFontDefinition = FdBold();
            rightCol.Add(timeLbl);

            var sDate = TabletDateTime.Now;
            var dateLbl = new Label($"运营第 {GameData.Day} 天 · 主体历 {TabletDateTime.EraYear} 年 {sDate.Month} 月 {sDate.Day} 日");
            dateLbl.style.fontSize = 14;
            dateLbl.style.color = AccentSystem;
            dateLbl.style.marginTop = 4;
            dateLbl.style.unityFontDefinition = Fd();
            rightCol.Add(dateLbl);

            var syncRow = new VisualElement();
            syncRow.style.flexDirection = FlexDirection.Row;
            syncRow.style.alignItems = Align.Center;
            syncRow.style.marginTop = 12;

            var syncBadge = new Label("偏移 +0.002s · 阿里郎1号卫星已校准");
            syncBadge.style.fontSize = 12;
            syncBadge.style.color = InkSecondary;
            syncBadge.style.unityFontDefinition = Fd();
            syncRow.Add(syncBadge);

            var syncBtn = MakePillButton("立即校时", new Color(0.16f, 0.52f, 0.96f, 0.12f), AccentSystem, () =>
            {
                AndroidNative.HapticTick();
                syncBadge.text = $"校准于 {DateTime.Now:HH:mm:ss} · 偏移 +0.001s";
                Toast("阿里郎授时服务器校准完成");
            });
            syncBtn.style.height = 30;
            syncBtn.style.marginLeft = 12;
            syncRow.Add(syncBtn);
            rightCol.Add(syncRow);
            heroCard.Add(rightCol);
            host.Add(heroCard);

            // 世界城市时区对比
            var worldCard = BuildAppCard("世界时区");
            (string city, int utcOffsetHours)[] cities =
            {
                ("平壤 / 雾峰走廊（本地）", 9),
                ("北京（UTC+8）", 8),
                ("东京（UTC+9）", 9),
                ("莫斯科（UTC+3）", 3),
                ("伦敦（UTC+0）", 0)
            };

            var cityTimeLabels = new Label[cities.Length];
            var cityMetaLabels = new Label[cities.Length];
            int localOffset = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).Hours;

            for (int i = 0; i < cities.Length; i++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = row.style.paddingBottom = 11;
                if (i > 0)
                {
                    row.style.borderTopWidth = 1;
                    row.style.borderTopColor = new Color(0f, 0f, 0f, 0.06f);
                }

                var lCol = new VisualElement();
                var cName = new Label(cities[i].city);
                cName.style.fontSize = 15;
                cName.style.color = InkPrimary;
                cName.style.unityFontDefinition = Fd();
                lCol.Add(cName);

                var cMeta = new Label("");
                cMeta.style.fontSize = 12;
                cMeta.style.color = InkSecondary;
                cMeta.style.unityFontDefinition = Fd();
                lCol.Add(cMeta);
                cityMetaLabels[i] = cMeta;
                row.Add(lCol);

                var cTime = new Label("");
                cTime.style.fontSize = 24;
                cTime.style.color = InkPrimary;
                cTime.style.unityFontStyleAndWeight = FontStyle.Bold;
                cTime.style.unityFontDefinition = FdBold();
                cityTimeLabels[i] = cTime;
                row.Add(cTime);

                worldCard.Add(row);
            }
            host.Add(worldCard);

            Action refreshTimes = () =>
            {
                DateTime nowLocal = DateTime.Now;
                DateTime nowUtc = DateTime.UtcNow;
                timeLbl.text = nowLocal.ToString("HH:mm:ss");
                for (int i = 0; i < cities.Length; i++)
                {
                    DateTime ct = nowUtc.AddHours(cities[i].utcOffsetHours);
                    int diff = cities[i].utcOffsetHours - localOffset;
                    string diffTxt = diff == 0 ? "与本地同步" : (diff > 0 ? $"快 {diff} 小时" : $"慢 {-diff} 小时");
                    string dayTxt = ct.Date == nowLocal.Date ? "今天" : (ct.Date > nowLocal.Date ? "明天" : "昨天");
                    cityMetaLabels[i].text = $"{dayTxt} · {diffTxt}";
                    cityTimeLabels[i].text = ct.ToString("HH:mm");
                }
            };
            refreshTimes();
            heroCard.schedule.Execute(() =>
            {
                if (heroCard.panel != null) refreshTimes();
            }).Every(250);
        }

        // ==================== Tab 2: 秒表 ====================
        private static void BuildStopwatchTab(VisualElement host, Action refresh)
        {
            var ringCard = BuildAppCard();
            ringCard.style.alignItems = Align.Center;
            ringCard.style.paddingTop = ringCard.style.paddingBottom = 24;

            var ringBox = new VisualElement();
            ringBox.style.width = 228;
            ringBox.style.height = 228;
            ringBox.style.justifyContent = Justify.Center;
            ringBox.style.alignItems = Align.Center;

            ringBox.generateVisualContent += ctx =>
            {
                var r = ringBox.contentRect;
                if (r.width <= 0f) return;
                float frac = (s_swElapsed % 60f) / 60f;
                DrawProgressRing(ctx.painter2D, r.center, 102f, frac, new Color(0.16f, 0.56f, 0.96f, 1f));
            };

            var swReadout = new Label(FormatCentisec(s_swElapsed));
            swReadout.style.fontSize = 36;
            swReadout.style.color = InkPrimary;
            swReadout.style.unityFontStyleAndWeight = FontStyle.Bold;
            swReadout.style.unityFontDefinition = FdBold();
            ringBox.Add(swReadout);

            var swSub = new Label(s_swRunning ? "区间测时进行中（已置顶超级岛）" : "用于测定雾峰至茶山单程区间时分");
            swSub.style.fontSize = 11;
            swSub.style.color = InkSecondary;
            swSub.style.marginTop = 6;
            swSub.style.unityFontDefinition = Fd();
            ringBox.Add(swSub);
            ringCard.Add(ringBox);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.marginTop = 20;

            var leftBtn = MakePillButton(
                s_swRunning ? "计次" : "复位",
                new Color(0f, 0f, 0f, 0.07f),
                InkPrimary,
                () =>
                {
                    if (s_swRunning)
                    {
                        float split = s_swElapsed - s_swLastLapAt;
                        s_swLastLapAt = s_swElapsed;
                        s_swLaps.Insert(0, new LapRecord(s_swLaps.Count + 1, split, s_swElapsed));
                        AndroidNative.HapticTick();
                    }
                    else
                    {
                        ResetStopwatch();
                        AndroidNative.HapticTick();
                    }
                    refresh();
                });
            leftBtn.style.minWidth = 112;
            leftBtn.SetEnabled(s_swRunning || s_swElapsed > 0.01f);
            btnRow.Add(leftBtn);

            var rightBtn = MakePillButton(
                s_swRunning ? "暂停" : "开始",
                s_swRunning ? new Color(0.92f, 0.36f, 0.24f, 1f) : AccentSystem,
                Color.white,
                () =>
                {
                    ToggleStopwatch();
                    AndroidNative.HapticClick();
                    refresh();
                });
            rightBtn.style.minWidth = 112;
            rightBtn.style.marginLeft = 14;
            btnRow.Add(rightBtn);

            ringCard.Add(btnRow);
            host.Add(ringCard);

            if (s_swLaps.Count > 0)
            {
                float best = float.MaxValue, worst = float.MinValue;
                if (s_swLaps.Count >= 2)
                {
                    foreach (var l in s_swLaps)
                    {
                        if (l.split < best) best = l.split;
                        if (l.split > worst) worst = l.split;
                    }
                }

                var lapCard = BuildAppCard($"计次记录（{s_swLaps.Count}）");
                for (int i = 0; i < s_swLaps.Count; i++)
                {
                    var l = s_swLaps[i];
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.paddingTop = row.style.paddingBottom = 8;
                    if (i > 0)
                    {
                        row.style.borderTopWidth = 1;
                        row.style.borderTopColor = new Color(0f, 0f, 0f, 0.06f);
                    }

                    Color col = InkPrimary;
                    string tag = "";
                    if (s_swLaps.Count >= 2 && Mathf.Abs(l.split - best) < 0.005f)
                    {
                        col = new Color(0.14f, 0.64f, 0.34f, 1f);
                        tag = " · 最快";
                    }
                    else if (s_swLaps.Count >= 2 && Mathf.Abs(l.split - worst) < 0.005f)
                    {
                        col = new Color(0.86f, 0.26f, 0.22f, 1f);
                        tag = " · 最慢";
                    }

                    var idxLbl = new Label($"第 {l.index:D2} 圈{tag}");
                    idxLbl.style.fontSize = 14; idxLbl.style.color = col;
                    idxLbl.style.unityFontDefinition = Fd();
                    row.Add(idxLbl);

                    var splitLbl = new Label("+" + FormatCentisec(l.split));
                    splitLbl.style.fontSize = 14; splitLbl.style.color = col;
                    splitLbl.style.unityFontDefinition = Fd();
                    row.Add(splitLbl);

                    var totLbl = new Label(FormatCentisec(l.total));
                    totLbl.style.fontSize = 14; totLbl.style.color = InkSecondary;
                    totLbl.style.unityFontDefinition = Fd();
                    row.Add(totLbl);

                    lapCard.Add(row);
                }
                host.Add(lapCard);
            }

            ringBox.schedule.Execute(() =>
            {
                if (ringBox.panel == null) return;
                if (s_swRunning)
                {
                    swReadout.text = FormatCentisec(s_swElapsed);
                    ringBox.MarkDirtyRepaint();
                }
            }).Every(33);
        }

        // ==================== Tab 3: 计时器 ====================
        private static void BuildTimerTab(VisualElement host, Action refresh)
        {
            var timerCard = BuildAppCard();
            timerCard.style.alignItems = Align.Center;
            timerCard.style.paddingTop = timerCard.style.paddingBottom = 24;

            var ringBox = new VisualElement();
            ringBox.style.width = 228;
            ringBox.style.height = 228;
            ringBox.style.justifyContent = Justify.Center;
            ringBox.style.alignItems = Align.Center;

            ringBox.generateVisualContent += ctx =>
            {
                var r = ringBox.contentRect;
                if (r.width <= 0f) return;
                float frac = s_timerTotalSec > 0.01f ? Mathf.Clamp01(s_timerRemainingSec / s_timerTotalSec) : 0f;
                DrawProgressRing(ctx.painter2D, r.center, 102f, frac, new Color(0.95f, 0.56f, 0.14f, 1f));
            };

            var readout = new Label(FormatHMS(Mathf.CeilToInt(s_timerRemainingSec)));
            readout.style.fontSize = 36;
            readout.style.color = InkPrimary;
            readout.style.unityFontStyleAndWeight = FontStyle.Bold;
            readout.style.unityFontDefinition = FdBold();
            ringBox.Add(readout);

            var sub = new Label(s_timerPresetTitle);
            sub.style.fontSize = 13;
            sub.style.color = InkSecondary;
            sub.style.marginTop = 6;
            sub.style.unityFontDefinition = Fd();
            ringBox.Add(sub);
            timerCard.Add(ringBox);

            // 未运行时显示微调按钮
            if (!s_timerRunning)
            {
                var adjRow = new VisualElement();
                adjRow.style.flexDirection = FlexDirection.Row;
                adjRow.style.marginTop = 14;
                (string lbl, float delta)[] adjs = { ("-1分", -60f), ("-10秒", -10f), ("+10秒", 10f), ("+1分", 60f) };
                for (int i = 0; i < adjs.Length; i++)
                {
                    float d = adjs[i].delta;
                    var b = MakePillButton(adjs[i].lbl, new Color(0f, 0f, 0f, 0.055f), InkPrimary, () =>
                    {
                        s_timerTotalSec = Mathf.Clamp(s_timerTotalSec + d, 10f, 7200f);
                        s_timerRemainingSec = s_timerTotalSec;
                        s_timerPresetTitle = "自定义计时";
                        AndroidNative.HapticTick();
                        refresh();
                    });
                    b.style.height = 32;
                    if (i > 0) b.style.marginLeft = 8;
                    adjRow.Add(b);
                }
                timerCard.Add(adjRow);
            }

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.marginTop = 18;

            var resetBtn = MakePillButton("重置", new Color(0f, 0f, 0f, 0.07f), InkPrimary, () =>
            {
                s_timerRunning = false;
                s_timerRemainingSec = s_timerTotalSec;
                TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
                AndroidNative.HapticTick();
                refresh();
            });
            resetBtn.style.minWidth = 104;
            btnRow.Add(resetBtn);

            var toggleBtn = MakePillButton(
                s_timerRunning ? "暂停" : "开始计时",
                s_timerRunning ? new Color(0.92f, 0.36f, 0.24f, 1f) : new Color(0.95f, 0.56f, 0.14f, 1f),
                Color.white,
                () =>
                {
                    s_timerRunning = !s_timerRunning;
                    if (s_timerRunning)
                    {
                        s_swRunning = false;
                        RegisterTimerIsland(s_timerPresetTitle, "倒计时进行中",
                            FormatMinSec(Mathf.CeilToInt(s_timerRemainingSec)),
                            1f - (s_timerRemainingSec / Mathf.Max(1f, s_timerTotalSec)),
                            () => { s_timerRunning = !s_timerRunning; },
                            () =>
                            {
                                s_timerRunning = false;
                                s_timerRemainingSec = s_timerTotalSec;
                                TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
                            });
                        Toast($"{s_timerPresetTitle}已置顶超级岛");
                    }
                    else
                    {
                        TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
                    }
                    AndroidNative.HapticClick();
                    refresh();
                });
            toggleBtn.style.minWidth = 124;
            toggleBtn.style.marginLeft = 14;
            btnRow.Add(toggleBtn);
            timerCard.Add(btnRow);
            host.Add(timerCard);

            // 快捷预设
            var presetCard = BuildAppCard("快捷预设");
            var chipWrap = new VisualElement();
            chipWrap.style.flexDirection = FlexDirection.Row;
            chipWrap.style.flexWrap = Wrap.Wrap;

            (string name, float sec)[] presets =
            {
                ("1 分 · 试风", 60f),
                ("3 分 · 泡茶", 180f),
                ("5 分 · 站停", 300f),
                ("15 分 · 折返", 900f),
                ("30 分 · 小憩", 1800f)
            };
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                bool selected = !s_timerRunning && Mathf.Abs(s_timerTotalSec - p.sec) < 0.5f && s_timerPresetTitle == p.name;
                var chip = MakePillButton(
                    p.name,
                    selected ? new Color(0.95f, 0.56f, 0.14f, 0.16f) : new Color(0f, 0f, 0f, 0.055f),
                    selected ? new Color(0.84f, 0.44f, 0.06f, 1f) : InkPrimary,
                    () =>
                    {
                        s_timerRunning = false;
                        s_timerTotalSec = p.sec;
                        s_timerRemainingSec = p.sec;
                        s_timerPresetTitle = p.name;
                        TabletSuperIsland.Instance?.RemoveSession(TabletSuperIsland.IslandAppType.Timer);
                        AndroidNative.HapticTick();
                        refresh();
                    });
                chip.style.height = 34;
                chip.style.marginRight = 8;
                chip.style.marginBottom = 8;
                chipWrap.Add(chip);
            }
            presetCard.Add(chipWrap);
            host.Add(presetCard);

            ringBox.schedule.Execute(() =>
            {
                if (ringBox.panel == null) return;
                if (s_timerRunning)
                {
                    readout.text = FormatHMS(Mathf.CeilToInt(s_timerRemainingSec));
                    ringBox.MarkDirtyRepaint();
                }
            }).Every(100);
        }

        // ==================== Helpers ====================
        private static void RegisterTimerIsland(string title, string sub, string metric, float progress, Action primary, Action secondary)
        {
            TabletSuperIsland.Instance?.RegisterSession(new TabletSuperIsland.IslandSession
            {
                AppType = TabletSuperIsland.IslandAppType.Timer,
                Priority = 60,
                Title = title,
                Subtitle = sub,
                Metric = metric,
                Progress = progress,
                AccentColor = new Color(0.35f, 0.75f, 1f, 1f),
                OnPrimaryAction = primary,
                OnSecondaryAction = secondary
            });
        }

        private static void EnsureClockChannel()
        {
            TabletNotify.RegisterChannel(new TabletNotifyChannel
            {
                Id = "clock",
                AppId = "时钟",
                AppName = "时钟",
                Name = "闹钟与计时",
                Icon = TabletIconKind.Clock
            });
        }

        private static void EnsureAlarmsLoaded()
        {
            if (s_alarms != null) return;
            s_alarms = new List<AlarmItem>();
            try
            {
                string json = PlayerPrefs.GetString(AlarmsPrefKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    var store = JsonUtility.FromJson<AlarmStore>(json);
                    if (store?.items != null && store.items.Count > 0)
                    {
                        s_alarms.AddRange(store.items);
                        return;
                    }
                }
            }
            catch (Exception) { }

            s_alarms.Add(new AlarmItem { hour = 5, minute = 30, label = "晨间出车早班", repeat = "工作日", enabled = true, isCustom = false });
            s_alarms.Add(new AlarmItem { hour = 12, minute = 0, label = "茶山午间交接", repeat = "每天", enabled = false, isCustom = false });
            s_alarms.Add(new AlarmItem { hour = 21, minute = 40, label = "机车入库检点", repeat = "每天", enabled = true, isCustom = false });
            SaveAlarms();
        }

        private static void SaveAlarms()
        {
            try
            {
                var store = new AlarmStore { items = s_alarms };
                PlayerPrefs.SetString(AlarmsPrefKey, JsonUtility.ToJson(store));
                PlayerPrefs.Save();
            }
            catch (Exception) { }
        }

        private static string ComputeNextAlarmText()
        {
            DateTime now = DateTime.Now;
            int nowMin = now.Hour * 60 + now.Minute;
            int bestDiff = int.MaxValue;
            AlarmItem best = null;
            foreach (var al in s_alarms)
            {
                if (!al.enabled) continue;
                int target = al.hour * 60 + al.minute;
                int diff = target > nowMin ? (target - nowMin) : (target + 1440 - nowMin);
                if (diff < bestDiff) { bestDiff = diff; best = al; }
            }
            if (best == null) return "所有闹钟已关闭";
            int h = bestDiff / 60, m = bestDiff % 60;
            return h > 0
                ? $"距离「{best.label}」还有 {h} 小时 {m} 分钟"
                : $"距离「{best.label}」还有 {m} 分钟";
        }

        private static void DrawProgressRing(Painter2D p, Vector2 center, float radius, float frac, Color accent)
        {
            p.lineCap = LineCap.Round;
            p.lineWidth = 7f;
            p.strokeColor = new Color(0f, 0f, 0f, 0.08f);
            p.BeginPath();
            p.Arc(center, radius, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();

            float clamped = Mathf.Clamp01(frac);
            if (clamped > 0.002f)
            {
                float start = -90f;
                float end = start + clamped * 360f;
                p.strokeColor = accent;
                p.BeginPath();
                p.Arc(center, radius, Angle.Degrees(start), Angle.Degrees(end));
                p.Stroke();

                float rad = end * Mathf.Deg2Rad;
                Vector2 dot = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
                p.fillColor = Color.white;
                p.BeginPath();
                p.Arc(dot, 5.5f, Angle.Degrees(0), Angle.Degrees(360));
                p.Fill();
                p.strokeColor = accent;
                p.lineWidth = 2.5f;
                p.Stroke();
            }
        }

        private static VisualElement MakeStepper(string caption, Func<string> valGetter, Action<int> step)
        {
            var box = new VisualElement();
            box.style.alignItems = Align.Center;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            var minus = MakePillButton("−", new Color(0f, 0f, 0f, 0.06f), InkPrimary, () => step(-1));
            minus.style.width = 36; minus.style.minWidth = 36; minus.style.height = 36;
            var val = new Label(valGetter());
            val.style.fontSize = 32; val.style.color = InkPrimary;
            val.style.marginLeft = val.style.marginRight = 10;
            val.style.unityFontStyleAndWeight = FontStyle.Bold;
            val.style.unityFontDefinition = FdBold();
            var plus = MakePillButton("+", new Color(0f, 0f, 0f, 0.06f), InkPrimary, () => step(+1));
            plus.style.width = 36; plus.style.minWidth = 36; plus.style.height = 36;
            row.Add(minus); row.Add(val); row.Add(plus);
            box.Add(row);
            var cap = new Label(caption);
            cap.style.fontSize = 11; cap.style.color = InkSecondary; cap.style.marginTop = 4;
            cap.style.unityFontDefinition = Fd();
            box.Add(cap);
            return box;
        }

        private static VisualElement MakeChipRow(string title, string[] options, Func<string> current, Action<string> onPick)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 8;
            var lbl = new Label(title);
            lbl.style.width = 48; lbl.style.fontSize = 13; lbl.style.color = InkSecondary;
            lbl.style.unityFontDefinition = Fd();
            row.Add(lbl);
            for (int i = 0; i < options.Length; i++)
            {
                string opt = options[i];
                bool sel = current() == opt;
                var b = MakePillButton(opt, sel ? new Color(0.16f, 0.52f, 0.96f, 0.14f) : new Color(0f, 0f, 0f, 0.05f),
                    sel ? AccentSystem : InkPrimary, () => { AndroidNative.HapticTick(); onPick(opt); });
                b.style.height = 30;
                b.style.marginRight = 8;
                row.Add(b);
            }
            return row;
        }

        private static VisualElement MakeToggleSwitch(bool on, Action onToggle)
        {
            var track = new VisualElement();
            track.style.width = 48;
            track.style.height = 28;
            track.style.paddingLeft = track.style.paddingRight = 3;
            track.style.justifyContent = Justify.Center;
            track.style.backgroundColor = on ? AccentSystem : new Color(0f, 0f, 0f, 0.16f);
            RoundCorners(track, 14);
            track.pickingMode = PickingMode.Position;

            var knob = new VisualElement();
            knob.style.width = 22;
            knob.style.height = 22;
            knob.style.backgroundColor = Color.white;
            knob.style.translate = new Translate(on ? 20f : 0f, 0f);
            knob.pickingMode = PickingMode.Ignore;
            RoundCorners(knob, 11);
            track.Add(knob);
            track.RegisterCallback<ClickEvent>(_ => onToggle?.Invoke());
            return track;
        }

        private static Button MakePillButton(string text, Color bg, Color fg, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.style.height = 38;
            b.style.paddingLeft = b.style.paddingRight = 16;
            b.style.fontSize = 14;
            b.style.backgroundColor = bg;
            b.style.color = fg;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            b.style.unityFontDefinition = Fd();
            RoundCorners(b, 19);
            return b;
        }

        private static void AddDialNumber(VisualElement dial, string text, float x, float y)
        {
            var lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.position = Position.Absolute;
            lbl.style.left = x; lbl.style.top = y;
            lbl.style.fontSize = 12;
            lbl.style.color = new Color(0.28f, 0.28f, 0.32f, 0.85f);
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.unityFontDefinition = FdBold();
            dial.Add(lbl);
        }

        private static void RoundCorners(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        private static string FormatMinSec(float sec)
        {
            int s = Mathf.Max(0, (int)sec);
            return $"{s / 60:D2}:{s % 60:D2}";
        }

        private static string FormatHMS(int totalSec)
        {
            int s = Mathf.Max(0, totalSec);
            int h = s / 3600;
            int m = (s % 3600) / 60;
            int r = s % 60;
            return h > 0 ? $"{h:D2}:{m:D2}:{r:D2}" : $"{m:D2}:{r:D2}";
        }

        private static string FormatCentisec(float sec)
        {
            float clamped = Mathf.Max(0f, sec);
            int totalCs = Mathf.FloorToInt(clamped * 100f);
            int cs = totalCs % 100;
            int totalSec = totalCs / 100;
            return $"{totalSec / 60:D2}:{totalSec % 60:D2}.{cs:D2}";
        }
    }
}

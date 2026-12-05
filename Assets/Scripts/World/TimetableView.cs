using System.Collections.Generic;
using RailwayRenaissance.Operations;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.World
{
    // The wooden timetable board on a platform, read up close: today's services of the current dispatch plan with planned and actual
    // times, a small train graph (雾峰 above, 茶山 below, planned runs dashed, driven runs solid), the day's punctuality and the last
    // seven days, who is waiting, and the fares taken on the platforms. Read-only, as the board is in the design (EXPLORE_INTERIORS
    // §3.1): the dispatch plan itself is changed at the dispatch desk. Closes with the round button or Esc.
    public static class TimetableView
    {
        const float Width = 760f, GraphHeight = 150f, From = 6f, To = 22f;

        static InteractPanel panel;
        static WorldOperations ops;
        static string station;
        static readonly List<(Label no, Label run, Label dep, Label arr, Label real, Label state)> rows = new();
        static Label head, sums;
        static VisualElement graph, week;

        public static bool IsOpen => panel != null && panel.Alive;

        public static void Open(string at, WorldOperations source)
        {
            Close();
            station = at; ops = source;
            panel = new InteractPanel(PanelDock.Center, Width, "雾峰—茶山 列车时刻表").Window(Close);
            head = panel.Text(Header, T.Small, T.TextSoft);

            graph = T.Box(); graph.style.height = GraphHeight; graph.style.marginTop = 6f; graph.style.marginBottom = 10f;
            graph.generateVisualContent += DrawGraph;
            panel.Body.Add(graph);

            rows.Clear();
            panel.Body.Add(Row("车次", "区间", "开", "到", "实际", "状态", true));
            foreach (var s in LineOperations.Services()) panel.Body.Add(Row(s.id + " 次", "", "", "", "", "", false));

            sums = T.Label("", T.Small, T.TextSoft); sums.style.whiteSpace = WhiteSpace.Normal; sums.style.marginTop = 10f; panel.Body.Add(sums);
            week = T.Box(); week.style.height = 54f; week.style.marginTop = 4f; week.generateVisualContent += DrawWeek; panel.Body.Add(week);
            var note = T.Label("改图（发车方案）在调度台。准点：晚点不超过 " + LineOperations.Settings.onTimeMinutes + " 分钟，提前开车不算准点。", T.Small, T.TextMute);
            note.style.whiteSpace = WhiteSpace.Normal; note.style.marginTop = 6f; panel.Body.Add(note);
            Fill();
            panel.Refresh();
            LineOperations.Changed += Fill;
            Pump.Ensure();
        }

        public static void Close()
        {
            LineOperations.Changed -= Fill;
            panel?.Remove(); panel = null; rows.Clear();
        }

        static float Hour => ops != null ? ops.CurrentHour : 9.5f;

        static string Header()
        {
            var plan = GameData.GetCurrentDispatchPlan();
            return $"第 {GameData.GetDay()} 天 · 现在 {LineOperations.Clock(Hour)} · 今日方案：{plan.Name}（{LineOperations.Services().Length} 趟）· 你在{LineOperations.StationName(station)}站";
        }

        static VisualElement Row(string a, string b, string c, string d, string e, string f, bool header)
        {
            var row = T.Row(); row.style.height = header ? 26f : 30f;
            row.style.borderBottomWidth = 1f; row.style.borderBottomColor = T.Fade(T.Text, header ? .35f : .12f);
            Color ink = header ? T.TextMute : T.Text; int size = header ? T.Small : T.Body;
            Label Cell(string text, float w) { var l = T.Label(text, size, ink, !header); l.style.width = w; row.Add(l); return l; }
            var r = (Cell(a, 92f), Cell(b, 150f), Cell(c, 80f), Cell(d, 80f), Cell(e, 130f), Cell(f, 180f));
            if (!header) rows.Add(r);
            return row;
        }

        static void Fill()
        {
            if (!IsOpen) return;
            var services = LineOperations.Services();
            float now = Hour;
            var next = LineOperations.NextFrom(station, now);
            for (int i = 0; i < rows.Count && i < services.Length; i++)
            {
                var s = services[i]; var r = rows[i];
                int? dep = LineOperations.Departed(s), arr = LineOperations.Arrived(s);
                r.no.text = s.id + " 次";
                r.run.text = LineOperations.StationName(s.from) + " → " + LineOperations.StationName(s.to);
                r.dep.text = LineOperations.Clock(s.dep); r.arr.text = LineOperations.Clock(s.arr);
                r.real.text = dep.HasValue ? LineOperations.Clock(s.dep + dep.Value / 60f) + (arr.HasValue ? " / " + LineOperations.Clock(s.arr + arr.Value / 60f) : " / —") : "—";
                string state; Color c;
                if (dep.HasValue)
                {
                    bool ok = LineOperations.OnTime(dep.Value);
                    state = dep.Value < -1 ? $"早开 {-dep.Value} 分" : ok ? (dep.Value <= 0 ? "正点" : $"准点（晚 {dep.Value} 分）") : $"晚点 {dep.Value} 分";
                    if (!arr.HasValue) state += " · 运行中";
                    c = ok ? T.Good : dep.Value < -1 ? T.Urgent : T.Missed;
                }
                else if (now * 60f - s.dep * 60f > LineOperations.Settings.matchAfterMinutes) { state = "未开行"; c = T.TextMute; }
                else if (now > s.dep) { state = $"待发 · 已过点 {Mathf.RoundToInt((now - s.dep) * 60f)} 分"; c = T.Urgent; }
                else { state = s == next ? $"下一班 · 还有 {Mathf.RoundToInt((s.dep - now) * 60f)} 分" : "待发"; c = s == next ? T.Accent : T.TextSoft; }
                r.state.text = state; r.state.style.color = c;
                r.no.style.color = s == next ? T.Accent : T.Text;
            }
            var (run, ok2) = LineOperations.TodayCounts();
            float recent = LineOperations.RecentRate();
            string w = ops != null ? $"候车：雾峰 {ops.WaitingAt("wufeng")} 人（售票窗口排队 {ops.QueueAt("wufeng")}）、茶山 {ops.WaitingAt("chashan")} 人" : "";
            sums.text = (run > 0 ? $"今日实跑 {run} 趟，准点 {ok2} 趟（{Mathf.RoundToInt(ok2 * 100f / run)}%）" : "今日还没实跑")
                + (recent >= 0f ? $" · 近 7 天准点率 {Mathf.RoundToInt(recent * 100f)}%" : "")
                + $"\n站台票款 {LineOperations.FaresCollectedToday} 沙币（售票与补票 {LineOperations.SoldToday - LineOperations.RefundedToday} 张）"
                + (LineOperations.LostToday > 0 ? $" · 流失乘客 {LineOperations.LostToday} 人" : "")
                + (w.Length > 0 ? "\n" + w : "")
                + "\n" + FareLine();
            graph?.MarkDirtyRepaint(); week?.MarkDirtyRepaint();
        }

        // the stage fares from Wufeng, by distance (雾峰—茶山 8 km 15, to 松桥 25, the whole 23 km line 35)
        static string FareLine()
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var st in LineOperations.Settings.stations)
                if (st != null && st.id != "wufeng") parts.Add($"{LineOperations.StationName(st.id)} {LineOperations.FareBetween("wufeng", st.id)}");
            return "票价（按里程，自雾峰）：" + string.Join(" · ", parts) + " 沙币；车票由老钱在雾峰售票窗口发售";
        }

        // a train graph: time across, 雾峰 on the top line and 茶山 on the bottom one
        static void DrawGraph(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; float w = graph.layout.width, h = graph.layout.height; if (!(w > 10f)) return;
            const float left = 46f, top = 18f, bottom = 22f; float right = w - 8f, y0 = top, y1 = h - bottom;
            float X(float hour) => left + (Mathf.Clamp(hour, From, To) - From) / (To - From) * (right - left);
            // station lines and hour ticks
            T.Poly(p, new[] { new Vector2(left, y0), new Vector2(right, y0) }, T.Fade(T.Text, .55f), 1.4f);
            T.Poly(p, new[] { new Vector2(left, y1), new Vector2(right, y1) }, T.Fade(T.Text, .55f), 1.4f);
            for (int hr = (int)From; hr <= (int)To; hr++)
                T.Poly(p, new[] { new Vector2(X(hr), y0), new Vector2(X(hr), y1) }, T.Fade(T.Text, hr % 3 == 0 ? .18f : .07f), 1f);
            float Y(string st) => st == "wufeng" ? y0 : y1;
            foreach (var s in LineOperations.Services())
            {
                Vector2 a = new(X(s.dep), Y(s.from)), b = new(X(s.arr), Y(s.to));
                // planned: a dashed line
                for (float t = 0f; t < 1f; t += .16f) T.Poly(p, new[] { Vector2.Lerp(a, b, t), Vector2.Lerp(a, b, Mathf.Min(1f, t + .09f)) }, T.Fade(T.TextSoft, .55f), 1.6f);
                int? dep = LineOperations.Departed(s), arr = LineOperations.Arrived(s);
                if (!dep.HasValue) continue;
                float d = s.dep + dep.Value / 60f, e = arr.HasValue ? s.arr + arr.Value / 60f : Mathf.Min(Hour, d + (s.arr - s.dep) * 3f);
                var colour = LineOperations.OnTime(dep.Value) ? T.Good : T.Missed;
                var end = arr.HasValue ? new Vector2(X(e), Y(s.to)) : Vector2.Lerp(new Vector2(X(d), Y(s.from)), new Vector2(X(d + (s.arr - s.dep)), Y(s.to)), Mathf.Clamp01((Hour - d) / Mathf.Max(.01f, s.arr - s.dep)));
                T.Poly(p, new[] { new Vector2(X(d), Y(s.from)), end }, colour, 3f);
                T.Node(p, new Vector2(X(d), Y(s.from)), 3f, colour);
            }
            // now
            float x = X(Hour);
            T.Poly(p, new[] { new Vector2(x, y0 - 8f), new Vector2(x, y1 + 8f) }, T.Accent, 2f);
            T.Node(p, new Vector2(x, y0 - 8f), 3.5f, T.Accent);
        }

        // the last seven days' punctuality as small bars, today on the right
        static void DrawWeek(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; float h = week.layout.height; if (!(h > 4f)) return;
            int today = LineOperations.DayReader();
            for (int i = 0; i < 7; i++)
            {
                int day = today - 6 + i; float r = LineOperations.OnTimeRate(day);
                float x = 6f + i * 26f, bar = h - 14f;
                T.Poly(p, new[] { new Vector2(x, h - 6f), new Vector2(x + 16f, h - 6f) }, T.Fade(T.Text, .25f), 1.2f);
                if (r < 0f) continue;
                float top = h - 6f - bar * Mathf.Max(.06f, r);
                p.fillColor = r >= .85f ? T.Good : r >= .5f ? T.Urgent : T.Missed;
                p.BeginPath(); p.MoveTo(new Vector2(x, h - 6f)); p.LineTo(new Vector2(x, top)); p.LineTo(new Vector2(x + 16f, top)); p.LineTo(new Vector2(x + 16f, h - 6f)); p.ClosePath(); p.Fill();
            }
        }

        // refreshes the open board a few times a second (the clock and the waiting numbers move on their own)
        sealed class Pump : MonoBehaviour
        {
            static Pump instance; float next;
            public static void Ensure()
            {
                if (instance != null) return;
                var go = new GameObject("TimetableViewPump") { hideFlags = HideFlags.HideAndDontSave };
                instance = go.AddComponent<Pump>();
            }
            void Update()
            {
                if (!IsOpen) return;
                panel.Refresh();
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + .25f; Fill();
            }
        }
    }
}

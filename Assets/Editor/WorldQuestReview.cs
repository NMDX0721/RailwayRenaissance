using System;
using System.Collections.Generic;
using RailwayRenaissance.Operations;
using RailwayRenaissance.Quests;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEngine;

// Checks the world quest core and the content in Resources/Quests/world_quests.json without opening a scene: plays the sample chapter
// "第一班车" along five routes (by the book, 岁月's announcement, driving off at once, a missed crossing, an unanswered choice) and builds
// its flow chart. Rewards are not paid and the player's record is left alone.
// Batch: Unity.exe -batchmode -projectPath . -executeMethod WorldQuestReview.Batch -logFile Library/world_quests.log  → WORLD_QUESTS_OK
public static class WorldQuestReview
{
    static int failures;

    [MenuItem("Railway Renaissance/Quests/Review World Quests")]
    public static void Menu() { Run(); EditorUtility.DisplayDialog("World quests", failures == 0 ? "All checks passed." : failures + " checks failed, see the console.", "OK"); }

    public static void Batch()
    {
        int code = 1;
        try { Run(); code = failures == 0 ? 0 : 1; }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(code);
    }

    static void Run()
    {
        failures = 0;
        bool? persist = InteractRecord.PersistOverride; bool pay = WorldQuests.PayRewards;
        var before = new List<string>(InteractRecord.All);
        InteractRecord.PersistOverride = false; WorldQuests.PayRewards = false;
        try
        {
            var asset = Resources.Load<TextAsset>(WorldQuests.ResourcePath);
            Check("quest file loads", asset != null);
            if (asset == null) return;
            WorldQuests.Use(asset.text);
            var q = WorldQuests.Find("first_train");
            Check("first_train exists", q != null);
            if (q == null) return;
            CheckContent(q);

            Route("by the book", q, () =>
            {
                Talk(q); R("Interact", "dispatch_desk"); R("Interact", "ft_tea"); R("Signal", "signal_wufeng.clear"); R("Point", "signal_wufeng.clear");
                R("Gate", "gate_wufeng.closed"); Pick(q, 0); R("Timing", "ft_flag_post", .03f); R("Depart", "wufeng"); R("Stop", "chashan", 2f); R("Interact", "ft_unload");
            }, "by_the_book");
            Route("岁月 announces", q, () =>
            {
                Talk(q); R("Interact", "ft_tea"); R("Interact", "dispatch_desk"); R("Signal", "signal_wufeng.clear"); R("Point", "signal_wufeng.clear");
                Pick(q, 1); Check("flag does not apply after 岁月 was picked", !WorldQuests.Applies(q, WorldQuests.Objective(q, "flag")));
                R("Interact", "dispatch_desk"); R("Gate", "gate_wufeng.closed"); R("Depart", "wufeng"); R("Stop", "chashan", 12f); R("Interact", "ft_unload");
            }, "made_it");
            Route("drives off at once", q, () =>
            {
                Talk(q); R("Depart", "wufeng");
                Check("everything before departure is missed", WorldQuests.Missed(q, WorldQuests.Objective(q, "gate")) && WorldQuests.Missed(q, WorldQuests.Objective(q, "choose")));
                R("Stop", "chashan", 3f);
                Check("no tea, nothing to hand over", !WorldQuests.Applies(q, WorldQuests.Objective(q, "unload")));
            }, "close_call");
            Route("crossing left open, choice ran out", q, () =>
            {
                Talk(q); R("Interact", "dispatch_desk"); R("Interact", "ft_tea"); R("Signal", "signal_wufeng.clear"); R("Point", "signal_wufeng.clear");
                Pick(q, -1); Check("time out takes the flag", InteractRecord.Has("wq.first_train.pick.flag"));
                R("Timing", "ft_flag_post", 1f); Check("a late flag is done but not good", WorldQuests.Done(q, WorldQuests.Objective(q, "flag")) && !WorldQuests.Good(q, WorldQuests.Objective(q, "flag")));
                R("Depart", "wufeng"); R("Stop", "chashan", 1f); R("Interact", "ft_unload");
            }, "close_call");
            Route("order is kept", q, () =>
            {
                Check("nothing counts before the phone", R("Point", "signal_wufeng.clear") == 0 && R("Depart", "wufeng") == 0);
                Talk(q);
                Check("pointing before the signal is open does not count", R("Point", "signal_wufeng.clear") == 0);
                Check("current objective follows the list", WorldQuests.Current(q)?.id == "timetable");
            }, null);

            foreach (var d in WorldQuests.All) if (WorldQuests.Daily(d)) CheckContent(d);
            Planner();
            Operations();

            InteractRecord.Load(new List<string>());
            ResetQuest(q); WorldQuests.Start(q);
            var chart = WorldQuestRunner.Chart(q);
            Check("flow chart has every objective but the choice, two options and the endings",
                chart.nodes.Count == 1 + (q.objectives.Length - 1) + 2 + q.endings.Length);
        }
        finally
        {
            InteractRecord.Load(before);
            InteractRecord.PersistOverride = persist; WorldQuests.PayRewards = pay;
            WorldQuests.Use(Resources.Load<TextAsset>(WorldQuests.ResourcePath)?.text);
        }
        Debug.Log(failures == 0 ? "WORLD_QUESTS_OK" : "WORLD_QUESTS_FAILED count=" + failures);
    }

    // the day planner with stubbed day, stats and order board
    static void Planner()
    {
        var day = WorldQuests.DayReader; var stat = WorldQuests.StatReader; var orders = WorldQuests.OrderSource; var complete = WorldQuests.OrderCompleter;
        var board = new List<(string id, string title)> { ("o1", "茶叶十箱"), ("o2", "木料") };
        var completed = new List<string>();
        int today = 10;
        try
        {
            WorldQuests.DayReader = () => today;
            WorldQuests.StatReader = k => k == "trainCondition" ? 60f : 50f;
            WorldQuests.OrderSource = type => type == "freight" ? board : new List<(string id, string title)>();
            WorldQuests.OrderCompleter = id => { completed.Add(id); board.RemoveAll(o => o.id == id); };
            InteractRecord.Load(new List<string>());

            var seen = new HashSet<string>(); var counts = new HashSet<int>();
            for (today = 10; today < 40; today++)
            {
                var got = WorldQuests.PlanToday("wufeng");
                int routine = 0; var mech = new HashSet<string>();
                foreach (var d in got) { if (d.source == "routine") routine++; Check($"day {today}: one quest per mechanic", mech.Add(d.mechanic)); seen.Add(d.id); }
                var dir = WorldQuests.Director; counts.Add(got.Count);
                Check($"day {today}: between the floor and the cap (got {got.Count})", got.Count >= dir.minPerDay && got.Count <= dir.maxPerDay);
                Check($"day {today}: as many as drawn while the pool allows", got.Count == WorldQuests.CountToday());
                Check($"day {today}: at most one routine quest", routine <= 1);
                Check($"day {today}: planned once", WorldQuests.PlanToday("wufeng").Count == 0);
                foreach (var d in got) Check($"day {today}: {d.id} active", WorldQuests.Active(d));
            }
            foreach (var d in WorldQuests.All) if (WorldQuests.Daily(d)) Check("planner picks " + d.id + " some day", seen.Contains(d.id));
            Check("the daily count is not the same every day", counts.Count > 1);

            // the floor holds when most of the pool is closed: no orders, a sound train, the patrol already done today
            today = 45; InteractRecord.Load(new List<string>());
            var savedBoard = new List<(string id, string title)>(board); board.Clear();
            WorldQuests.StatReader = k => 95f;
            WorldQuests.Start(WorldQuests.Find("patrol_gully"));
            var thin = WorldQuests.PlanToday("wufeng");
            Check($"floor of {WorldQuests.Director.minPerDay} reached with routine quests (got {thin.Count})", thin.Count >= WorldQuests.Director.minPerDay);
            board.AddRange(savedBoard);

            today = 50; InteractRecord.Load(new List<string>());
            WorldQuests.StatReader = k => 95f;
            foreach (var d in WorldQuests.PlanToday("wufeng")) Check("gauge check needs a worn train", d.id != "curve_gauge");

            // a story quest that is running takes one place
            today = 60; InteractRecord.Load(new List<string>());
            WorldQuests.Start(WorldQuests.Find("first_train"));
            { int c = WorldQuests.CountToday(); Check("story quest takes a place", WorldQuests.PlanToday("wufeng").Count == Math.Max(1, c - 1)); }

            // freight carries an order, names it and completes it
            today = 70; InteractRecord.Load(new List<string>());
            var f = WorldQuests.Find("freight_run");
            Check("freight starts with an order", WorldQuests.Start(f) && WorldQuests.BoundOrder(f) == "o1");
            Check("freight title names the order", WorldQuests.Title(f).Contains("茶叶十箱"));
            bool pay = WorldQuests.PayRewards; WorldQuests.PayRewards = true;   // freight pays nothing itself; the order pays on the board
            try { R("Interact", "goods_load"); R("Depart", "wufeng"); R("Stop", "chashan", 2f); R("Interact", "goods_unload"); }
            finally { WorldQuests.PayRewards = pay; }
            Check("freight finished", WorldQuests.Finished(f));
            Check("order o1 completed once", completed.Count == 1 && completed[0] == "o1");
            board.Clear(); today = 71;
            Check("no open order, no freight", !WorldQuests.CanStart(f));

            // dailies shared the signal lever with the sample chapter: both count
            today = 72; InteractRecord.Load(new List<string>());
            var s = WorldQuests.Find("signal_drill");
            WorldQuests.Start(s);
            R("Signal", "signal_wufeng.clear"); R("Point", "signal_wufeng.clear"); R("Signal", "signal_wufeng.stop"); R("Point", "signal_wufeng.stop");
            Check("signal drill finished", WorldQuests.Finished(s));
        }
        finally
        {
            WorldQuests.DayReader = day; WorldQuests.StatReader = stat; WorldQuests.OrderSource = orders; WorldQuests.OrderCompleter = complete;
        }
    }

    // the line's timetable, punctuality and fares, with a stubbed day and plan
    static void Operations()
    {
        var day = LineOperations.DayReader; var plan = LineOperations.PlanReader; bool pay = LineOperations.PayFares;
        int today = 20, planIndex = 1;
        try
        {
            LineOperations.DayReader = () => today; LineOperations.PlanReader = () => planIndex; LineOperations.PayFares = false;
            InteractRecord.Load(new List<string>());
            LineOperations.Use(Resources.Load<TextAsset>(LineOperations.ResourcePath)?.text);
            Check("timetable loads with 3, 4 and 5 trip plans", LineOperations.Services().Length == 4);
            planIndex = 0; Check("保守 has 3 services", LineOperations.Services().Length == 3);
            planIndex = 2; Check("加开 has 5 services", LineOperations.Services().Length == 5);
            planIndex = 1;
            foreach (var s in LineOperations.Services()) Check($"service {s.id} runs between the two stations, arriving after it leaves",
                (s.from == "wufeng" || s.from == "chashan") && (s.to == "wufeng" || s.to == "chashan") && s.from != s.to && s.arr > s.dep);

            Check("no departure matches far from any service", LineOperations.RecordDeparture("wufeng", 4f) == null);
            var first = LineOperations.Services()[0];
            var got = LineOperations.RecordDeparture(first.from, first.dep + 2f / 60f);
            Check("a departure two minutes late runs the first service", got == first && LineOperations.Departed(first) == 2);
            Check("two minutes late is on time", LineOperations.OnTime(2) && !LineOperations.OnTime(5) && !LineOperations.OnTime(-3));
            Check("the same service is not run twice", LineOperations.MatchDeparture(first.from, first.dep) == null || LineOperations.MatchDeparture(first.from, first.dep) != first);
            var arr = LineOperations.RecordArrival(first.to, first.arr + 1f / 60f);
            Check("the arrival closes the service", arr == first && LineOperations.Arrived(first) == 1);
            Check("arriving again records nothing", LineOperations.RecordArrival(first.to, first.arr + .2f) == null);
            var second = LineOperations.Services()[1];
            LineOperations.RecordDeparture(second.from, second.dep + 9f / 60f);
            Check("today: two run, one on time", LineOperations.TodayCounts() == (2, 1));
            Check("half on time gives the middle factor", Mathf.Abs(LineOperations.PunctualityFactor() - 1f) < .001f);
            planIndex = 0; bool keptUnder3 = LineOperations.TodayCounts() == (2, 1) && Mathf.Approximately(LineOperations.OnTimeRate(today), .5f);
            planIndex = 2; bool keptUnder5 = LineOperations.TodayCounts() == (2, 1) && Mathf.Approximately(LineOperations.OnTimeRate(today), .5f);
            planIndex = 1;
            Check("changing the dispatch plan keeps the day's punctuality", keptUnder3 && keptUnder5);
            Check("next from wufeng skips what ran", LineOperations.NextFrom("wufeng", first.dep) != first);

            LineOperations.Sell(); LineOperations.Sell(); LineOperations.Refund(); LineOperations.Lose();
            Check("fares: two sold, one refunded, one lost", LineOperations.SoldToday == 2 && LineOperations.RefundedToday == 1 && LineOperations.LostToday == 1);
            int wc = LineOperations.FareBetween("wufeng", "chashan");
            Check("collected fares are net of refunds", LineOperations.FaresCollectedToday == wc);
            Check("settlement numbers published", GameData.WorldFaresCollectedToday == wc && GameData.WorldFaresLostToday == wc
                && Mathf.Abs(GameData.WorldPunctualityFactor - 1f) < .001f && GameData.WorldOpsSummary.Length > 0);

            // fares by distance: 雾峰—茶山 8 km 13, to 松桥 15 km 23, the whole 23 km line the settled 35
            Check("stage fare Wufeng-Chashan, same both ways", wc == 13 && LineOperations.FareBetween("chashan", "wufeng") == 13);
            Check("stage fare to Songqiao", LineOperations.FareBetween("wufeng", "songqiao") == 23 && LineOperations.FareBetween("chashan", "kuangqu") == 23);
            Check("whole line is the settled 35", LineOperations.FareBetween("wufeng", "kuangqu") == LineOperations.FullLineFare && LineOperations.FullLineFare == 35);
            LineOperations.Sell(25); LineOperations.Recount();
            Check("fares are read back from the record", LineOperations.FaresCollectedToday == wc + 25 && LineOperations.SoldToday == 3);

            today = 21; LineOperations.Recount();
            Check("a new day starts clean", LineOperations.SoldToday == 0 && LineOperations.TodayCounts().run == 0 && Mathf.Approximately(LineOperations.PunctualityFactor(), 1f));
            Check("yesterday counts in the recent rate", Mathf.Abs(LineOperations.RecentRate() - .5f) < .001f);
            today = 40; LineOperations.Use(Resources.Load<TextAsset>(LineOperations.ResourcePath)?.text);
            bool old = false; foreach (var id in InteractRecord.All) if (id.StartsWith("op.d20.", StringComparison.Ordinal)) old = true;
            Check("records older than a week are pruned", !old);
        }
        finally
        {
            LineOperations.DayReader = day; LineOperations.PlanReader = plan; LineOperations.PayFares = pay;
            GameData.WorldFaresCollectedToday = 0; GameData.WorldFaresLostToday = 0; GameData.WorldPunctualityFactor = 1f; GameData.WorldOpsSummary = "";
            LineOperations.Use(Resources.Load<TextAsset>(LineOperations.ResourcePath)?.text);
        }
    }

    static void CheckContent(WorldQuestDef q)
    {
        var ids = new HashSet<string>();
        foreach (var o in q.objectives) Check("objective id unique: " + o.id, ids.Add(o.id));
        foreach (var o in q.objectives)
        {
            foreach (var a in o.after) Check($"{o.id}: after {a} exists", WorldQuests.Objective(q, a) != null);
            if (!string.IsNullOrEmpty(o.before)) Check($"{o.id}: before {o.before} exists", WorldQuests.Objective(q, o.before) != null);
            if (o.kind == WorldQuests.Kind.Choose) Check($"{o.id}: choice {o.key} exists", WorldQuests.Choice(q, o.key) != null);
        }
        foreach (var s in q.spots)
            if (!string.IsNullOrEmpty(s.showWhen)) Check($"spot {s.id}: showWhen {s.showWhen} exists", WorldQuests.Objective(q, s.showWhen) != null);
    }

    static void Route(string name, WorldQuestDef q, Action play, string ending)
    {
        ResetQuest(q);
        Check(name + ": starts", WorldQuests.Start(q));
        play();
        if (ending == null) return;
        Check(name + ": finished", WorldQuests.Finished(q));
        var e = WorldQuests.EndingOf(q);
        Check($"{name}: ending {ending} (got {(e != null ? e.id : "none")})", e != null && e.id == ending);
    }

    static void ResetQuest(WorldQuestDef q) => WorldQuests.Restart(q);
    static int R(string kind, string key, float value = 0f) => WorldQuests.Report(kind, key, value);
    static void Talk(WorldQuestDef q) => Check("phone answered", R("Talk", "ft_phone") == 1);
    static void Pick(WorldQuestDef q, int index)
    {
        var o = WorldQuests.Objective(q, "choose");
        Check("choice is ready", WorldQuests.Ready(q, o));
        WorldQuests.Choose(q, o, index);
    }

    static void Check(string what, bool ok)
    {
        if (ok) return;
        failures++;
        Debug.LogError("[WorldQuestReview] FAILED: " + what);
    }
}

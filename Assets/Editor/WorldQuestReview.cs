using System;
using System.Collections.Generic;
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
                Talk(q); R("Interact", "dispatch_desk"); R("Interact", "ft_tea"); R("Signal", "ft_signal_lever.clear"); R("Point", "ft_signal_lever.clear");
                R("Gate", "ft_gate.closed"); Pick(q, 0); R("Timing", "ft_flag_post", .03f); R("Depart", "wufeng"); R("Stop", "chashan", 2f); R("Interact", "ft_unload");
            }, "by_the_book");
            Route("岁月 announces", q, () =>
            {
                Talk(q); R("Interact", "ft_tea"); R("Interact", "dispatch_desk"); R("Signal", "ft_signal_lever.clear"); R("Point", "ft_signal_lever.clear");
                Pick(q, 1); Check("flag does not apply after 岁月 was picked", !WorldQuests.Applies(q, WorldQuests.Objective(q, "flag")));
                R("Interact", "dispatch_desk"); R("Gate", "ft_gate.closed"); R("Depart", "wufeng"); R("Stop", "chashan", 12f); R("Interact", "ft_unload");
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
                Talk(q); R("Interact", "dispatch_desk"); R("Interact", "ft_tea"); R("Signal", "ft_signal_lever.clear"); R("Point", "ft_signal_lever.clear");
                Pick(q, -1); Check("time out takes the flag", InteractRecord.Has("wq.first_train.pick.flag"));
                R("Timing", "ft_flag_post", 1f); Check("a late flag is done but not good", WorldQuests.Done(q, WorldQuests.Objective(q, "flag")) && !WorldQuests.Good(q, WorldQuests.Objective(q, "flag")));
                R("Depart", "wufeng"); R("Stop", "chashan", 1f); R("Interact", "ft_unload");
            }, "close_call");
            Route("order is kept", q, () =>
            {
                Check("nothing counts before the phone", R("Point", "ft_signal_lever.clear") == 0 && R("Depart", "wufeng") == 0);
                Talk(q);
                Check("pointing before the signal is open does not count", R("Point", "ft_signal_lever.clear") == 0);
                Check("current objective follows the list", WorldQuests.Current(q)?.id == "timetable");
            }, null);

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

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 2026-12-14 PR #27 外部评审（b1b80e1）三类问题的回归测试。Test Runner → EditMode 运行。
public class PrologueReviewRegressionTests
{
    private static readonly string[] PrologueScripts =
    {
        "prologue_01_news", "prologue_02_day0", "prologue_03_journey", "prologue_04_arrival", "prologue_05_inspection",
        "prologue_06_team", "prologue_07_first_repair", "prologue_08_first_run", "prologue_09_funding", "prologue_10_transition",
    };

    private static ScriptData LoadScript(string name)
    {
        string path = Path.Combine(Application.dataPath, "Resources/Scripts/" + name + ".json");
        return JsonUtility.FromJson<ScriptData>(File.ReadAllText(path));
    }

    // ---- 1. 归途回看第 10 段不再重新开局经营 ----

    [Test]
    public void ReplayOfFinalEpisode_DoesNotReapplyExitData_OnceGameplayStarted()
    {
        Assert.IsFalse(PrologueReplayPolicy.ShouldApplyExitData(replayInjected: true, prologueSettled: true));
        Assert.IsTrue(PrologueReplayPolicy.ShouldApplyExitData(replayInjected: false, prologueSettled: false), "新游戏照常开局");
        Assert.IsTrue(PrologueReplayPolicy.ShouldApplyExitData(replayInjected: false, prologueSettled: true), "续播走正常流程");
        Assert.IsTrue(PrologueReplayPolicy.ShouldApplyExitData(replayInjected: true, prologueSettled: false), "从未开局的书签跳转仍要开局");
    }

    [Test]
    public void LoadedDay9Save_IsSettled_SoReplayKeepsDayAndMoney()
    {
        GameData.RestoreFromSave(new GameDataSaveData { day = 9, money = 123456, trust = 50, trainCondition = 60, carCount = 2 });
        Assert.IsTrue(GameData.PrologueSettled);
        bool apply = PrologueReplayPolicy.ShouldApplyExitData(replayInjected: true, GameData.PrologueSettled);
        Assert.IsFalse(apply);
        Assert.AreEqual(9, GameData.GetDay());
        Assert.AreEqual(123456, GameData.GetMoney());
    }

    // ---- 2a. 「继续观看」是续播，不是回看 ----

    private static readonly string[] JumpKeys =
    {
        "VN_ReplayScript", "VN_ReplayScene", "VN_ReplayDialogue", "VN_ReplayVariables",
        "VN_AutoLoad", "VN_LoadSaveSlot", "VN_ShowLoadUI", BookmarkManager.ResumeLiveRunKey,
    };

    [Test]
    public void ContinueWatching_MarksLiveRun_ReplayBookmarkDoesNot()
    {
        var saved = new Dictionary<string, string>();
        foreach (var k in JumpKeys)
            if (PlayerPrefs.HasKey(k)) saved[k] = PlayerPrefs.GetString(k, PlayerPrefs.GetInt(k, 0).ToString());
        try
        {
            var bm = new BookmarkManager.Bookmark { scriptName = "prologue_06_team", sceneIndex = 0, dialogueIndex = 8, recordedInLiveRun = true };
            Assert.IsTrue(BookmarkManager.JumpToBookmark(bm, resumeLiveRun: true));
            Assert.AreEqual(1, PlayerPrefs.GetInt(BookmarkManager.ResumeLiveRunKey, 0), "继续观看：续播后自动书签要跟着推进");
            Assert.IsTrue(BookmarkManager.JumpToBookmark(bm));
            Assert.IsFalse(PlayerPrefs.HasKey(BookmarkManager.ResumeLiveRunKey), "归途书签：只读回看");
        }
        finally
        {
            foreach (var k in JumpKeys) PlayerPrefs.DeleteKey(k);
            foreach (var kv in saved)
            {
                if (int.TryParse(kv.Value, out int i) && (kv.Key == "VN_ReplayScene" || kv.Key == "VN_ReplayDialogue" ||
                    kv.Key == "VN_AutoLoad" || kv.Key == "VN_LoadSaveSlot" || kv.Key == "VN_ShowLoadUI" || kv.Key == BookmarkManager.ResumeLiveRunKey))
                    PlayerPrefs.SetInt(kv.Key, i);
                else PlayerPrefs.SetString(kv.Key, kv.Value);
            }
            PlayerPrefs.Save();
        }
    }

    // ---- 2a.1. 自动书签只属于正常进度，旧误写索引不能重开进行中的经营 ----

    private const string ArchivedFinal = "ArchiveScene_" + PrologueReplayPolicy.FinalScript;
    private const string Episode6 = "prologue_06_team";
    private const string Archive6 = "ArchiveScene_" + Episode6;
    private const string OtherEpisode = "prologue_09_funding";
    private const string ManualSnapshotKey = "Bookmark_Manual_bookmark-lifecycle-test";
    private const string ManualGameSlotKey = "SaveSlot_3";

    [Test]
    public void ReplayingSameOrOtherEpisode_NeitherUpdatesNorClearsLiveBookmarks()
    {
        InBookmarkTestScope(vn =>
        {
            SetReader(vn, Episode6, 1, 24, replay: false);
            CallReader(vn, "AutoBookmarkTrack");
            SetReader(vn, OtherEpisode, 0, 6, replay: false);
            CallReader(vn, "AutoBookmarkTrack");

            var original6 = PlayerPrefs.GetString("Bookmark_Auto_0");
            var original9 = PlayerPrefs.GetString("Bookmark_Auto_1");
            SetReader(vn, Episode6, 1, 10, replay: true);
            var exit = (IEnumerator)CallReader(vn, "ExitStoryNextFrame");
            Assert.IsTrue(exit.MoveNext());  // 执行退出前的写书签尝试，不构建平板 UI
            CallReader(vn, "EndScript");      // 测试本话结束，不切到下一话
            Assert.AreEqual(original6, PlayerPrefs.GetString("Bookmark_Auto_0"));
            Assert.AreEqual(original9, PlayerPrefs.GetString("Bookmark_Auto_1"));
            Assert.AreEqual(1, PlayerPrefs.GetInt(Archive6), "仍可正常记录已读");

            SetReader(vn, "prologue_07_first_repair", 0, 1, replay: true);
            CallReader(vn, "AutoBookmarkTrack"); // 模拟跨到原本没有书签的剧目
            CallReader(vn, "CompleteLiveAutoBookmark");
            Assert.AreEqual(2, BookmarkManager.GetAllAuto().Count);
        });
    }

    [Test]
    public void FinalHandoff_KeepsLastReadableLineUntilSuccess_ClearsOnlyItsLiveBookmark()
    {
        InBookmarkTestScope(vn =>
        {
            PlayerPrefs.SetString(ManualSnapshotKey, "keep-manual-bookmark");
            PlayerPrefs.SetString(ManualGameSlotKey, "{\"day\":7,\"money\":98765}");
            BookmarkManager.UpdateAutoBookmark(OtherEpisode, OtherEpisode, 9, 0, 4, "keep-other");
            var script = LoadScript(PrologueReplayPolicy.FinalScript);
            int scene = script.scenes.Length - 1;
            int command = script.scenes[scene].d.Length - 1;

            SetReader(vn, script.id, scene, command - 1, replay: false);
            CallReader(vn, "AutoBookmarkTrack");
            var resume = BookmarkManager.FindIncompleteAuto();
            Assert.AreEqual(command - 1, resume.dialogueIndex);
            Assert.IsTrue(BookmarkManager.JumpToBookmark(resume, resumeLiveRun: true));
            Assert.IsTrue(BookmarkManager.CanResumeQueuedLiveRun(script.id, scene, command - 1));

            SetReader(vn, script.id, scene, command, replay: false);
            CallReader(vn, "AutoBookmarkTrack");
            Assert.AreEqual(command - 1, BookmarkManager.FindIncompleteAuto().dialogueIndex);
            var previous = new BookmarkManager.Bookmark { scriptName = Episode6, sceneIndex = 1, dialogueIndex = 24, isAuto = true };
            var oldRaw = JsonUtility.ToJson(previous);
            PlayerPrefs.SetString("Bookmark_Auto_2", oldRaw);
            typeof(GameData).GetProperty(nameof(GameData.PrologueSettled)).SetValue(null, true); // 模拟结算成功
            CallReader(vn, "CompleteLiveAutoBookmark"); // 真实交接在 ApplyVNExitData 成功后调用
            CollectionAssert.AreEqual(new[] { OtherEpisode, Episode6 }, BookmarkManager.GetAllAuto().ConvertAll(b => b.scriptName));
            Assert.AreEqual(oldRaw, PlayerPrefs.GetString("Bookmark_Auto_2"), "较早的旧书签保留回看，不冒充续播");
            Assert.AreEqual(OtherEpisode, BookmarkManager.FindIncompleteAuto().scriptName);
            Assert.AreEqual("keep-manual-bookmark", PlayerPrefs.GetString(ManualSnapshotKey));
            Assert.AreEqual("{\"day\":7,\"money\":98765}", PlayerPrefs.GetString(ManualGameSlotKey));
        });
    }

    [Test]
    public void LegacyPrologueBookmark_CannotReopenEstablishedGameplay_ButNewRunCanResume()
    {
        InBookmarkTestScope(vn =>
        {
            var previous = new BookmarkManager.Bookmark { scriptName = Episode6, sceneIndex = 0, dialogueIndex = 56, isAuto = true };
            var gameAutoKey = "SaveSlot_" + DayLoopController.AutoSaveSlot;
            PlayerPrefs.SetString("Bookmark_Auto_0", JsonUtility.ToJson(previous));
            Assert.IsTrue(BookmarkManager.JumpToBookmark(previous, resumeLiveRun: true), "没开局的老书签仍能续播");

            var day9 = "{\"day\":9,\"money\":123456}";
            PlayerPrefs.SetInt(ArchivedFinal, 1);
            PlayerPrefs.SetString(ManualGameSlotKey, day9);
            PlayerPrefs.SetString(gameAutoKey, "{}");
            Assert.IsNotNull(BookmarkManager.FindIncompleteAuto(), "其他手动经营槽、已读记录与非经营 JSON 不代表本局已结算");

            PlayerPrefs.SetString(gameAutoKey, day9);
            Assert.IsNull(BookmarkManager.FindIncompleteAuto(), "旧续播不得重开已有经营进度");
            Assert.IsFalse(BookmarkManager.JumpToBookmark(previous, resumeLiveRun: true));
            Assert.IsFalse(BookmarkManager.CanResumeQueuedLiveRun(Episode6, 0, 56));
            Assert.IsTrue(BookmarkManager.JumpToBookmark(previous), "旧位置仍可作为回看入口");
            Assert.AreEqual(day9, PlayerPrefs.GetString(gameAutoKey));
            Assert.AreEqual(day9, PlayerPrefs.GetString(ManualGameSlotKey));
            Assert.AreEqual(1, PlayerPrefs.GetInt(ArchivedFinal));
            Assert.IsTrue(BookmarkManager.CanResumeQueuedLiveRun("chapter1_episode", 0, 0));

            SetReader(vn, Episode6, 0, 12, replay: false);
            CallReader(vn, "AutoBookmarkTrack");
            var fresh = BookmarkManager.FindIncompleteAuto();
            Assert.IsNotNull(fresh, "不同周目的真实进度不依赖全局已读标记");
            Assert.AreEqual(12, fresh.dialogueIndex);
            Assert.IsTrue(BookmarkManager.JumpToBookmark(fresh, resumeLiveRun: true));
            Assert.IsTrue(BookmarkManager.CanResumeQueuedLiveRun(Episode6, 0, 12));
            Assert.AreEqual(day9, PlayerPrefs.GetString(gameAutoKey));
        });
    }

    [Test]
    public void ArchivedLegacyHandoffWithoutAutosave_IsSkippedWithoutDeletingHistory()
    {
        InBookmarkTestScope(vn =>
        {
            var j = LoadScript(PrologueReplayPolicy.FinalScript);
            int scene = j.scenes.Length - 1;
            int dialogue = j.scenes[scene].d.Length - 1;
            var old = new BookmarkManager.Bookmark { scriptName = j.id, sceneIndex = scene, dialogueIndex = dialogue, isAuto = true };
            string raw = JsonUtility.ToJson(old);
            PlayerPrefs.SetString("Bookmark_Auto_0", raw);
            Assert.IsNotNull(BookmarkManager.FindIncompleteAuto(), "未交接的旧尾句仍可恢复");
            PlayerPrefs.SetInt(ArchivedFinal, 1); // 旧版第一天尚未生成经营自动存档
            Assert.IsNull(BookmarkManager.FindIncompleteAuto());
            Assert.IsFalse(BookmarkManager.CanResumeQueuedLiveRun(j.id, scene, dialogue));
            Assert.AreEqual(raw, PlayerPrefs.GetString("Bookmark_Auto_0"));
            Assert.AreEqual(1, PlayerPrefs.GetInt(ArchivedFinal));
        });
    }

    private const BindingFlags ReaderFlags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void SetReader(VNManager vn, string script, int scene, int dialogue, bool replay)
    {
        var data = LoadScript(script);
        data.nextScript = null;
        var t = typeof(VNManager);
        t.GetField("currentScript", ReaderFlags).SetValue(vn, data);
        t.GetField("currentScriptName", ReaderFlags).SetValue(vn, script);
        t.GetField("currentSceneIndex", ReaderFlags).SetValue(vn, scene);
        t.GetField("currentDialogueIndex", ReaderFlags).SetValue(vn, dialogue);
        t.GetField("VN_ReplayInjected", ReaderFlags).SetValue(vn, replay);
    }

    private static object CallReader(VNManager vn, string method) =>
        typeof(VNManager).GetMethod(method, ReaderFlags).Invoke(vn, null);

    private static void InBookmarkTestScope(Action<VNManager> test)
    {
        var keys = new HashSet<string>(JumpKeys) { ArchivedFinal, Archive6, ManualSnapshotKey, ManualGameSlotKey, "SaveSlot_" + DayLoopController.AutoSaveSlot };
        for (int i = 0; i < 5; i++) keys.Add("Bookmark_Auto_" + i);
        var stringKeys = new HashSet<string> { "VN_ReplayScript", "VN_ReplayVariables", ManualSnapshotKey, ManualGameSlotKey, "SaveSlot_" + DayLoopController.AutoSaveSlot };
        for (int i = 0; i < 5; i++) stringKeys.Add("Bookmark_Auto_" + i);
        var strings = new Dictionary<string, string>();
        var ints = new Dictionary<string, int>();
        foreach (var key in keys)
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            if (stringKeys.Contains(key)) strings[key] = PlayerPrefs.GetString(key);
            else ints[key] = PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
        }
        var settled = typeof(GameData).GetProperty(nameof(GameData.PrologueSettled));
        var wasSettled = GameData.PrologueSettled;
        GameObject go = null;
        try
        {
            settled.SetValue(null, false); // 不变更或加载当前经营运行态的其他属性
            go = new GameObject("PrologueBookmarkRegression");
            go.SetActive(false);
            test(go.AddComponent<VNManager>());
        }
        finally
        {
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
            BookmarkManager.FlushPendingSaves();
            settled.SetValue(null, wasSettled);
            foreach (var key in keys) PlayerPrefs.DeleteKey(key);
            foreach (var kv in strings) PlayerPrefs.SetString(kv.Key, kv.Value);
            foreach (var kv in ints) PlayerPrefs.SetInt(kv.Key, kv.Value);
            PlayerPrefs.Save();
        }
    }

    // ---- 2b. 旧版 06 的存档/书签坐标 ----

    [Test]
    public void OldEpisode06Coordinates_AllResolveInsideCurrentScript()
    {
        int[] oldLengths = { 65, 49, 41, 54 }; // main 上旧版 06 各场句数
        int[] current = VNManager.SceneLengths(LoadScript("prologue_06_team"));
        int outOfRange = 0;
        for (int s = 0; s < oldLengths.Length; s++)
        {
            for (int d = 0; d < oldLengths[s]; d++)
            {
                int scene = s, dialogue = d;
                if (!VNCursorPolicy.Resolve(current, ref scene, ref dialogue))
                {
                    outOfRange++;
                    Assert.AreEqual(s, scene, "场景还在，留在原场景");
                    Assert.AreEqual(0, dialogue, "退回该场景开头");
                }
                Assert.That(scene, Is.InRange(0, current.Length - 1));
                Assert.That(dialogue, Is.InRange(0, current[scene] - 1));
            }
        }
        Assert.AreEqual(30, outOfRange, "评审报告的 30 处越界都被接住");
        Assert.IsTrue(VNCursorPolicy.IsResumable(current, 3), "越界句号的书签仍可续播");
    }

    // ---- 2c. 回顾后改选不留两边标记 ----

    private static List<string> SetValues(DialogueEntry choice)
    {
        var list = new List<string>();
        foreach (var o in choice.opts) list.Add(o?.setValue);
        return list;
    }

    private static void Choose(Dictionary<string, bool> vars, VNVariableHistory history, int scene, int dlg, List<string> setValues, int chosen)
    {
        var before = new Dictionary<string, bool>(vars);
        foreach (var f in VNChoiceFlags.SiblingFlagsToClear(setValues, chosen)) vars.Remove(f);
        foreach (var kv in VNChoiceFlags.Parse(setValues[chosen])) vars[kv.Key] = kv.Value;
        history.Record(scene, dlg, before, vars);
    }

    private static void JumpTo(Dictionary<string, bool> vars, VNVariableHistory history, int scene, int dlg)
    {
        if (!history.StateAt(scene, dlg, out var state)) return;
        vars.Clear();
        foreach (var kv in state) vars[kv.Key] = kv.Value;
    }

    [Test]
    public void Rechoice_AfterBacklogJump_LeavesOnlyNewChoiceFlags_ForEveryPrologueChoice()
    {
        int combos = 0;
        foreach (var name in PrologueScripts)
        {
            var script = LoadScript(name);
            for (int s = 0; s < script.scenes.Length; s++)
            {
                var d = script.scenes[s].d;
                for (int i = 0; i < d.Length; i++)
                {
                    if (d[i].t != "c" || d[i].opts == null || d[i].opts.Length < 2) continue;
                    var setValues = SetValues(d[i]);
                    for (int a = 0; a < setValues.Count; a++)
                    {
                        for (int b = 0; b < setValues.Count; b++)
                        {
                            if (a == b) continue;
                            combos++;
                            var vars = new Dictionary<string, bool>();
                            var history = new VNVariableHistory();
                            Choose(vars, history, s, i, setValues, a);
                            JumpTo(vars, history, s, System.Math.Max(0, i - 1)); // 回顾点选项前一句
                            Choose(vars, history, s, i, setValues, b);
                            var expected = new Dictionary<string, bool>();
                            foreach (var kv in VNChoiceFlags.Parse(setValues[b])) expected[kv.Key] = kv.Value;
                            foreach (var kv in VNChoiceFlags.Parse(setValues[a]))
                            {
                                if (expected.ContainsKey(kv.Key)) continue;
                                Assert.IsFalse(vars.TryGetValue(kv.Key, out bool v) && v,
                                    $"{name} 场{s} 句{i}：先选 {a} 再改选 {b}，{kv.Key} 仍为真");
                            }
                        }
                    }
                }
            }
        }
        Assert.Greater(combos, 0);
    }

    [Test]
    public void Rechoice_WithoutHistory_SiblingClearStillRemovesOldFlag()
    {
        var setValues = new List<string> { "final_vow=determined", "final_vow=modest" };
        var vars = new Dictionary<string, bool>();
        var history = new VNVariableHistory();
        Choose(vars, history, 0, 5, setValues, 0);
        history.Clear(); // 读档后没有本话历史
        Choose(vars, history, 0, 5, setValues, 1);
        Assert.IsFalse(vars.ContainsKey("final_vow_determined"));
        Assert.IsTrue(vars["final_vow_modest"]);
    }

    [Test]
    public void JumpBackThenForward_WithoutRechoice_KeepsOriginalChoice()
    {
        var setValues = new List<string> { "path=left", "path=right" };
        var vars = new Dictionary<string, bool>();
        var history = new VNVariableHistory();
        Choose(vars, history, 1, 10, setValues, 0);
        JumpTo(vars, history, 1, 2);
        Assert.IsFalse(vars.ContainsKey("path_left"), "跳回选项前：还没选");
        JumpTo(vars, history, 2, 0);
        Assert.IsTrue(vars.TryGetValue("path_left", out bool v) && v, "跳回再跳前：保留原来的选择");
    }

    // ---- 3. 李阿姨第一章第 2 集才转正 ----

    [Test]
    public void LiAyi_NotOnRosterOrPayroll_UntilChapter1Episode2()
    {
        CrewManager.Initialize();
        CrewManager.ResetStoryCrew();
        Assert.IsNull(CrewManager.GetCrew("liayi"), "序章结算：李阿姨还不是正式职工");
        int before = WageCost();
        int countBefore = CrewManager.GetAllCrew().Count;

        CrewManager.OnStoryEpisodeCompleted("chapter1_01_tuanzi");
        Assert.IsNull(CrewManager.GetCrew("liayi"), "第 1 集：仍是义务帮忙");

        CrewManager.OnStoryEpisodeCompleted("chapter1_02_reopen");
        Assert.IsNotNull(CrewManager.GetCrew("liayi"), "第 2 集播完：转正");
        Assert.AreEqual(countBefore + 1, CrewManager.GetAllCrew().Count);
        Assert.Greater(WageCost(), before, "转正后才算工资");
        CollectionAssert.Contains(CrewManager.GetStoryJoinedIds(), "liayi");

        CrewManager.RestoreStoryJoined(null); // 老档：没有这一项
        Assert.IsNull(CrewManager.GetCrew("liayi"));
        CrewManager.RestoreStoryJoined(new[] { "liayi" });
        Assert.IsNotNull(CrewManager.GetCrew("liayi"));
        CrewManager.ResetStoryCrew();
    }

    private static int WageCost()
    {
        var m = typeof(GameData).GetMethod("CalculateWageCost", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(m, "GameData.CalculateWageCost");
        return (int)m.Invoke(null, null);
    }
}

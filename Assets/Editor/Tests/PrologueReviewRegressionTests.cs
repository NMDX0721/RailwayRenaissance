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
            var bm = new BookmarkManager.Bookmark { scriptName = "prologue_06_team", sceneIndex = 0, dialogueIndex = 8 };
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

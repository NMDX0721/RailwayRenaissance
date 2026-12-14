using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;

public partial class VNManager
{
    /// <summary>从书签指定的场景/对话位置开始播放脚本。</summary>
    private void StartBookmarkScript(string scriptName, int sceneIndex, int dialogueIndex)
    {
        StartScriptAt(scriptName, sceneIndex, dialogueIndex);
    }

    private void StartScriptAt(string scriptName, int sceneIndex, int dialogueIndex)
    {
        if (string.IsNullOrEmpty(scriptName)) return;
        ClearJumpUndo();
        currentScript = jsonParser.LoadScript(scriptName);
        if (currentScript == null) { Debug.LogError("Failed to load: " + scriptName); return; }
        if (!VNCursorPolicy.IsResumable(SceneLengths(currentScript), sceneIndex))
        {
            BookmarkManager.TakeReplayVariables();
            StartScript(scriptName);
            return;
        }
        // 脚本改写后旧书签的句号可能越界：退回该场景开头，而不是整话重来
        if (!VNCursorPolicy.Resolve(SceneLengths(currentScript), ref sceneIndex, ref dialogueIndex))
            Debug.LogWarning($"[VN] 书签坐标已越界，退回 {scriptName} 第 {sceneIndex} 场开头");
        currentScriptName = scriptName;
        currentSceneIndex = sceneIndex;
        currentDialogueIndex = dialogueIndex;
        RebuildProgressCache();
        ResetProgressShown();
        RefreshBookmarkMarks();
        isScriptRunning = true;

        StoryArchiveProgress.AutoUnlock(scriptName);

        vnBacklog?.Clear();
        characterSpriteManager?.ClearAll();
        RestoreVariableState(BookmarkManager.TakeReplayVariables());
        variableHistory.Clear();

        var scene = currentScript.scenes[Mathf.Min(sceneIndex, currentScript.scenes.Length - 1)];
        if (!string.IsNullOrEmpty(scene.bg))
            backgroundManager?.SetBackgroundImmediate(scene.bg);
        RestoreCursorBgm(scene, dialogueIndex);
        characterSpriteManager?.ClearAll();
        ShowCurrentDialogue();
    }

    /// <summary>各场景句数（坐标校验用）。</summary>
    public static int[] SceneLengths(ScriptData script)
    {
        if (script?.scenes == null) return new int[0];
        var lengths = new int[script.scenes.Length];
        for (int i = 0; i < lengths.Length; i++) lengths[i] = script.scenes[i]?.d?.Length ?? 0;
        return lengths;
    }

    private string ResolveCursorBgm(SceneData scene, int dialogueIndex)
    {
        if (scene.d != null)
        {
            for (int i = Mathf.Min(dialogueIndex, scene.d.Length - 1); i >= 0; i--)
            {
                var entry = scene.d[i];
                if (!string.IsNullOrEmpty(entry?.bgm) && EvaluateCondition(entry.condition))
                    return entry.bgm;
            }
        }
        return scene.bgm;
    }

    private void RestoreCursorBgm(SceneData scene, int dialogueIndex)
    {
        var bgm = ResolveCursorBgm(scene, dialogueIndex);
        if (!string.IsNullOrEmpty(bgm)) VNAudioManager.Instance?.PlayBGM(bgm);
    }

    private VNSaveData LoadLatestSave()
    {
        VNSaveData latest = null;
        for (int i = 0; i < saveSystem.MaxSlotCount; i++)
        {
            var data = saveSystem.LoadGame(i);
            if (data != null && (latest == null || string.CompareOrdinal(data.timestamp, latest.timestamp) > 0))
                latest = data;
        }
        return latest;
    }


    /// <summary>添加书签（手动）：Menu → 书签，自动获取话数/话标题/台词预览。</summary>
    private void AddBookmark()
    {
        CloseMenuExpanded();
        ToggleBookmarkAt(currentSceneIndex, currentDialogueIndex);
    }

    private bool IsBookmarkedAt(int sceneIndex, int dialogueIndex) =>
        !string.IsNullOrEmpty(currentScriptName) && BookmarkManager.FindManual(currentScriptName, sceneIndex, dialogueIndex) != null;

    /// <summary>该句已有书签则移除，否则添加（回顾逐句收藏与对话框书签键共用）；无文字提示，由图标变化反馈。</summary>
    private void ToggleBookmarkAt(int sceneIndex, int dialogueIndex)
    {
        if (currentScript?.scenes == null || string.IsNullOrEmpty(currentScriptName)) return;
        if (sceneIndex < 0 || sceneIndex >= currentScript.scenes.Length) return;
        var existing = BookmarkManager.FindManual(currentScriptName, sceneIndex, dialogueIndex);
        if (existing != null)
        {
            BookmarkManager.RemoveManual(existing.id);
            dialogueBox?.SetBookmarked(IsBookmarkedAt(currentSceneIndex, currentDialogueIndex));
            RefreshBookmarkMarks();
            return;
        }
        var scene = currentScript.scenes[sceneIndex];
        var entry = scene?.d != null && dialogueIndex >= 0 && dialogueIndex < scene.d.Length ? scene.d[dialogueIndex] : null;
        string preview = entry != null ? entry.text : "(无文本)";
        BookmarkManager.AddManual(
            currentScriptName,
            GetEpisodeTitle(currentScriptName),
            GetEpisodeNumber(currentScriptName),
            sceneIndex,
            dialogueIndex,
            preview);
        dialogueBox?.SetBookmarked(IsBookmarkedAt(currentSceneIndex, currentDialogueIndex));
        RefreshBookmarkMarks();
    }

    // ---- 回顾界面配音重放：独立播放器，不打断/污染当前句的 lineVoice ----
    private VNVoicePlayer backlogVoice;

    private DialogueEntry BacklogDialogue(int sceneIndex, int dialogueIndex)
    {
        var scenes = currentScript?.scenes;
        if (scenes == null || sceneIndex < 0 || sceneIndex >= scenes.Length) return null;
        var d = scenes[sceneIndex]?.d;
        return d != null && dialogueIndex >= 0 && dialogueIndex < d.Length ? d[dialogueIndex] : null;
    }

    private bool BindBacklogVoice(int sceneIndex, int dialogueIndex, bool autoPlay)
    {
        var entry = BacklogDialogue(sceneIndex, dialogueIndex);
        if (entry == null) return false;
        if (backlogVoice == null) backlogVoice = gameObject.AddComponent<VNVoicePlayer>();
        string script = !string.IsNullOrEmpty(currentScript?.id) ? currentScript.id : currentScriptName;
        backlogVoice.Bind(script, sceneIndex, dialogueIndex, entry, autoPlay);
        return backlogVoice.HasClip;
    }

    private bool BacklogEntryHasVoice(int sceneIndex, int dialogueIndex)
    {
        bool has = BindBacklogVoice(sceneIndex, dialogueIndex, false);
        backlogVoice?.Clear();
        return has;
    }

    private void PlayBacklogVoice(int sceneIndex, int dialogueIndex)
    {
        BindBacklogVoice(sceneIndex, dialogueIndex, true);
    }


    private string MapBGMDisplayName(string clipName)
    {
        switch (clipName)
        {
            case "iron_and_ash": return "铁与灰";
            case "cloud_rail": return "云轨";
            case "embers": return "余烬";
            case "night_cargo": return "夜行货";
            case "first_light": return "晨光";
            case "platform": return "站台";
            case "borderline": return "国境线";
            case "wheels_joke": return "方向盘在笑";
            case "train_through_keys": return "旧曲";
            case "south_wind": return "南风";
            case "starlit_rails": return "星光铁轨";
            case "chollima_ride": return "千里马驰骋新时代";
            case "sleepers": return "铁轨沉睡者";
            case "calm": return "平静";
            case "ambient_nature": return "风沙自然";
            case "train_ambient": return "轮轨声响";
            case "determination": return "破沙前行";
            case "emotional": return "岁月回声";
            case "melancholy": return "铁轨叹息";
            case "mystery": return "边境暗涌";
            case "curious": return "沙能微光";
            case "warm": return "车厢炉火";
            case "silence": return "荒原长夜";
            case "morning": return "破晓晨曦";
            case "news": return "时代电波";
            case "news_explosive": return "重大快讯";
            default: return clipName;
        }
    }


    private void LoadFromSave(VNSaveData saveData)
    {
        ClearJumpUndo();
        StopAutoPlay();

        currentScriptName = saveData.scriptName;
        currentScript = jsonParser.LoadScript(currentScriptName);
        if (currentScript == null)
        {
            Debug.LogError("[VN] Failed to load script for save: " + saveData.scriptName);
            return;
        }

        RestoreVariableState(saveData.variables);
        variableHistory.Clear();
        int loadScene = saveData.sceneIndex, loadDialogue = saveData.dialogueIndex;
        // 存档写于旧版脚本时坐标可能越界（如 06 改写后旧档 30 处）：退回该场景开头，避免越界报错卡死
        if (!VNCursorPolicy.Resolve(SceneLengths(currentScript), ref loadScene, ref loadDialogue))
            Debug.LogWarning($"[VN] 存档坐标已越界，退回 {currentScriptName} 第 {loadScene} 场开头");
        currentSceneIndex = loadScene;
        currentDialogueIndex = loadDialogue;
        RebuildProgressCache();
        ResetProgressShown();
        RefreshBookmarkMarks();
        isScriptRunning = true;

        vnBacklog?.Clear();

        if (currentSceneIndex < currentScript.scenes.Length)
        {
            var scene = currentScript.scenes[currentSceneIndex];
            if (!string.IsNullOrEmpty(saveData.bgName))
                backgroundManager?.SetBackgroundImmediate(saveData.bgName);
            else if (!string.IsNullOrEmpty(scene.bg))
                backgroundManager?.SetBackgroundImmediate(scene.bg);

            if (!string.IsNullOrEmpty(saveData.bgmName))
                VNAudioManager.Instance?.PlayBGM(saveData.bgmName);
            else
                RestoreCursorBgm(scene, currentDialogueIndex);
        }

        characterSpriteManager?.ClearAll();
        ShowCurrentDialogue();
    }


    /// <summary>底部进度条：当前句在全本中的位置（0~1）。</summary>
    private float progressShown = 0f;
    private bool progressSeeking; // 进度条拖动中：抑制日期地点卡
    private bool episodeCardActive; // 话标题卡强制播放中：屏蔽一切输入
    private bool locCardAutoAdvance; // 日期地点卡：隐退后自动推进

    private float progressFrontier = 0f; // 历史到达上限：进度条可跳转范围；progressShown 是当前所在位置（火车图标）

    private int cachedTotalDialogues;
    private int[] cachedSceneStarts;
    private readonly List<float> cachedBookmarkMarks = new List<float>();

    private void ResetProgressShown() { progressShown = 0f; progressFrontier = 0f; }

    private void RebuildProgressCache()
    {
        if (currentScript?.scenes == null)
        {
            cachedTotalDialogues = 0;
            cachedSceneStarts = null;
            return;
        }
        int len = currentScript.scenes.Length;
        if (cachedSceneStarts == null || cachedSceneStarts.Length != len)
            cachedSceneStarts = new int[len];
        int total = 0;
        for (int i = 0; i < len; i++)
        {
            cachedSceneStarts[i] = total;
            total += currentScript.scenes[i].d?.Length ?? 0;
        }
        cachedTotalDialogues = total;
    }

    private void UpdateProgress()
    {
        if (dialogueBox == null || currentScript?.scenes == null) return;
        if (cachedSceneStarts == null || cachedSceneStarts.Length != currentScript.scenes.Length)
            RebuildProgressCache();
        if (cachedTotalDialogues <= 0) { dialogueBox.SetProgress(0f); return; }
        int cur = (currentSceneIndex >= 0 && currentSceneIndex < cachedSceneStarts.Length
            ? cachedSceneStarts[currentSceneIndex]
            : cachedTotalDialogues) + currentDialogueIndex + 1;
        if (cur > cachedTotalDialogues) cur = cachedTotalDialogues;
        float p = (float)cur / cachedTotalDialogues;
        progressShown = p;                                   // 火车跟随当前句，可随跳转往回走
        if (p > progressFrontier) progressFrontier = p;      // 可跳转上限只增不减
        dialogueBox.SetProgress(p);
    }

    /// <summary>手动书签在进度条上的位置：与 UpdateProgress 同口径（仅在切话/增删书签时刷新）。</summary>
    private void RefreshBookmarkMarks()
    {
        if (dialogueBox == null || currentScript?.scenes == null || string.IsNullOrEmpty(currentScriptName)) return;
        if (cachedSceneStarts == null || cachedSceneStarts.Length != currentScript.scenes.Length)
            RebuildProgressCache();
        if (cachedTotalDialogues <= 0) return;
        cachedBookmarkMarks.Clear();
        var manuals = BookmarkManager.GetAllManual();
        for (int i = 0; i < manuals.Count; i++)
        {
            var bm = manuals[i];
            if (bm.scriptName != currentScriptName) continue;
            if (bm.sceneIndex < 0 || bm.sceneIndex >= cachedSceneStarts.Length) continue;
            cachedBookmarkMarks.Add(Mathf.Clamp01((cachedSceneStarts[bm.sceneIndex] + bm.dialogueIndex + 1f) / cachedTotalDialogues));
        }
        dialogueBox.SetBookmarkMarks(cachedBookmarkMarks);
    }

    /// <summary>进度条 seek：只允许跳到已解锁部分（progressShown=历史到达上限），反查句索引后复用回顾跳转。</summary>
    private void HandleProgressSeek(float ratio)
    {
        if (!isScriptRunning || currentScript?.scenes == null) return;
        int total = 0;
        foreach (var s in currentScript.scenes) total += s.d?.Length ?? 0;
        if (total <= 0) return;
        ratio = Mathf.Clamp01(ratio);
        if (ratio > progressFrontier + 0.005f) ratio = progressFrontier; // 超出已读范围：停在最远已读处
        int target = Mathf.Clamp(Mathf.RoundToInt(ratio * total) - 1, 0, total - 1);
        int acc = 0;
        for (int si = 0; si < currentScript.scenes.Length; si++)
        {
            int len = currentScript.scenes[si].d?.Length ?? 0;
            if (target < acc + len)
            {
                OnBacklogEntryClicked(si, target - acc, true);
                return;
            }
            acc += len;
        }
        int last = currentScript.scenes.Length - 1;
        var d = currentScript.scenes[last].d;
        OnBacklogEntryClicked(last, Mathf.Max(0, (d?.Length ?? 1) - 1), true);
    }

    /// <summary>进度条松手后补显示：当前句若是日期地点卡则补弹（拖动期间被抑制）。</summary>
    private void RefreshAfterSeek()
    {
        if (!isScriptRunning || currentScript?.scenes == null) return;
        if (currentSceneIndex < 0 || currentSceneIndex >= currentScript.scenes.Length) return;
        var scene = currentScript.scenes[currentSceneIndex];
        if (scene.d == null || currentDialogueIndex < 0 || currentDialogueIndex >= scene.d.Length) return;
        var entry = scene.d[currentDialogueIndex];
        if (entry.t == "loc")
        {
            dialogueBox?.Hide();
            ShowLocationCard(LocalizeLine(entry).PrimaryText);
        }
        else BindLineVoice(entry);
    }


    /// <summary>更新当前话的自动书签位置。</summary>
    private void AutoBookmarkTrack()
    {
        if (VN_ReplayInjected || currentScript == null || string.IsNullOrEmpty(currentScriptName)) return;
        var scenes = currentScript.scenes;
        if (scenes == null || currentSceneIndex < 0 || currentSceneIndex >= scenes.Length) return;
        var entries = scenes[currentSceneIndex]?.d;
        if (entries == null || currentDialogueIndex < 0 || currentDialogueIndex >= entries.Length) return;
        var entry = entries[currentDialogueIndex];
        // 自动恢复到最后一句可读文字，而不是一加载就重新运行结算。
        if (PrologueReplayPolicy.IsHandoff(currentScriptName, entry?.t, entry?.text)) return;
        string preview = entry != null ? entry.text : "";
        if (entry != null && entry.t == "cg" && string.IsNullOrEmpty(entry.text))
            preview = "(CG)";
        BookmarkManager.UpdateAutoBookmark(
            currentScriptName,
            GetEpisodeTitle(currentScriptName),
            GetEpisodeNumber(currentScriptName),
            currentSceneIndex,
            currentDialogueIndex,
            preview);
    }

    private void CompleteLiveAutoBookmark()
    {
        if (!VN_ReplayInjected && !string.IsNullOrEmpty(currentScriptName))
            BookmarkManager.ClearAutoBookmark(currentScriptName);
    }

    private VNLocalizedLine LocalizeLine(DialogueEntry entry)
    {
        string scriptId = !string.IsNullOrEmpty(currentScript?.id) ? currentScript.id : currentScriptName;
        return VNLocalization.Resolve(scriptId, VNLocalization.Key(scriptId, currentSceneIndex, currentDialogueIndex, entry), entry.text, entry.textJa);
    }


    private static readonly Dictionary<string, string> EpisodeTitles = new Dictionary<string, string>
    {
        {"prologue_01_news", "广播里的时代"},
        {"prologue_02_day0", "启程之日"},
        {"prologue_03_journey", "边境危机"},
        {"prologue_04_arrival", "抵达雾峰"},
        {"prologue_05_inspection", "线路巡视"},
        {"prologue_06_team", "旧人重逢"},
        {"prologue_07_first_repair", "第一次检修"},
        {"prologue_08_first_run", "首班车"},
        {"prologue_09_funding", "两条来路"},
        {"prologue_10_transition", "序章落幕"},
    };

    private static readonly Dictionary<string, int> EpisodeNumbers = new Dictionary<string, int>
    {
        {"prologue_01_news", 1}, {"prologue_02_day0", 2}, {"prologue_03_journey", 3},
        {"prologue_04_arrival", 4}, {"prologue_05_inspection", 5}, {"prologue_06_team", 6},
        {"prologue_07_first_repair", 7}, {"prologue_08_first_run", 8},
        {"prologue_09_funding", 9}, {"prologue_10_transition", 10},
    };

    private string GetEpisodeTitle(string scriptName) =>
        !string.IsNullOrEmpty(scriptName) && EpisodeTitles.TryGetValue(scriptName, out var t) ? t : scriptName;

    private int GetEpisodeNumber(string scriptName) =>
        !string.IsNullOrEmpty(scriptName) && EpisodeNumbers.TryGetValue(scriptName, out var n) ? n : 0;


    private void OnBacklogEntryClicked(int sceneIndex, int dialogueIndex)
    {
        OnBacklogEntryClicked(sceneIndex, dialogueIndex, false);
    }

    private void RestoreCharacterSpritesUpTo(SceneData scene, int targetDialogueIndex)
    {
        if (characterSpriteManager == null || scene == null) return;
        characterSpriteManager.SuiyueJourneyActive = currentScript?.id == "prologue_03_journey";
        characterSpriteManager.SuiyueHasTablet = VNPortraitStoryStage.SuiyueHasTablet(currentScript, currentSceneIndex, targetDialogueIndex);
        characterSpriteManager.ClearAll();
        if (scene.d == null || targetDialogueIndex < 0 || targetDialogueIndex >= scene.d.Length) return;

        CharacterEntry[] activeChars = null;
        string activeEmotion = null;
        string activeSpeaker = null;
        string[] activeReactions = null;

        for (int i = targetDialogueIndex; i >= 0; i--)
        {
            var e = scene.d[i];
            if (e == null) continue;
            if (e.t == "n" || (string.IsNullOrEmpty(e.s) && e.t != "loc"))
            {
                // 目标本身是旁白 → 无立绘；目标是旁白之后的对白 → 回到场景默认立绘（与顺序播放一致，
                // 否则进度条/回顾跳到旁白后的台词会整屏没人，或沿用旁白之前的旧立绘）
                if (i == targetDialogueIndex) { characterSpriteManager.ClearAll(); return; }
                break;
            }
            if (e.chars != null && e.chars.Length > 0)
            {
                activeChars = e.chars;
                activeEmotion = !string.IsNullOrEmpty(e.e) ? e.e : scene.e;
                activeSpeaker = e.s;
                activeReactions = e.reactions;
                break;
            }
        }

        if (activeChars == null && scene.chars != null && scene.chars.Length > 0)
        {
            activeChars = scene.chars;
            activeEmotion = scene.e;
            var targetEntry = scene.d[targetDialogueIndex];
            if (targetEntry != null && !string.IsNullOrEmpty(targetEntry.e)) activeEmotion = targetEntry.e;
            activeSpeaker = targetEntry?.s;
        }

        if (activeChars != null && activeChars.Length > 0)
        {
            characterSpriteManager.UpdateDisplay(activeChars, activeEmotion, activeSpeaker, activeReactions);
        }
    }


    private void OnBacklogEntryClicked(int sceneIndex, int dialogueIndex, bool preserveProgressFrontier)
    {
        if (!isScriptRunning || currentScript == null) return;
        if (sceneIndex < 0 || sceneIndex >= currentScript.scenes.Length) return;

        // 拖动进度条期间由 OnProgressDragChanged 统一在松手时提交撤销点；其余跳转（回顾点句）立即提交
        JumpOrigin undoOrigin = (!progressSeeking && !applyingUndo) ? CaptureJumpOrigin() : default;

        StopAutoPlay();
        currentSceneIndex = sceneIndex;
        currentDialogueIndex = dialogueIndex;
        // 跳回选项之前：还原当时的变量，之后改选不会留下另一边的标记；跳回再跳前则还原当时的选择
        RestoreVariablesAt(sceneIndex, dialogueIndex);
        if (!preserveProgressFrontier)
        {
            ResetProgressShown();
        }

        // 恢复场景背景和BGM
        var scene = currentScript.scenes[sceneIndex];
        if (!string.IsNullOrEmpty(scene.bg))
            backgroundManager?.SetBackgroundImmediate(scene.bg);
        RestoreCursorBgm(scene, dialogueIndex);

        // 恢复立绘：回放当前场景历史立绘，避免跳转后立绘丢失
        RestoreCharacterSpritesUpTo(scene, dialogueIndex);

        // 回顾以跳转点重建：丢弃目标之后的未来条目，(0,0)→目标前一句重放历史；
        // 目标句随后由 ShowCurrentDialogue 追加为末条（否则旧列表里目标条会重复出现在底部）
        RebuildBacklogUpTo(sceneIndex, dialogueIndex);

        ShowCurrentDialogue();

        // 恢复菜单栏
        if (menuBar != null) menuBar.style.display = DisplayStyle.Flex;

        if (undoOrigin.valid) CommitJumpUndo(undoOrigin);
    }

    /// <summary>回顾列表重建：清空后按脚本顺序重放 (0,0) 到目标句（不含目标句）的历史，
    /// 条件不满足/空文本的条目跳过，与 ShowCurrentDialogue 的入列口径一致。</summary>
    private void RebuildBacklogUpTo(int sceneIndex, int dialogueIndex)
    {
        vnBacklog?.Clear();
        if (vnBacklog == null || currentScript?.scenes == null) return;
        for (int si = 0; si <= sceneIndex && si < currentScript.scenes.Length; si++)
        {
            var scene = currentScript.scenes[si];
            if (scene.d == null) continue;
            int dMax = si < sceneIndex ? scene.d.Length : dialogueIndex;
            for (int di = 0; di < dMax; di++)
            {
                var e = scene.d[di];
                if (e == null || string.IsNullOrWhiteSpace(e.text)) continue;
                if (e.t == "c" || e.t == "special") continue; // 选项/特殊指令不入回顾，口径与 ShowCurrentDialogue 一致
                if (!EvaluateCondition(e.condition)) continue;
                vnBacklog.AddEntry(ResolveSpeakerName(e.s), e.text, si, di);
            }
        }
    }

}

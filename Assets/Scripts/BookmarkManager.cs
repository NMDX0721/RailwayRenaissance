using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>书签管理器：自动书签（5个滚动销毁）+ 手动书签（永久）。存储于 PlayerPrefs。</summary>
public static class BookmarkManager
{
    // ================= 数据结构 =================

    [Serializable]
    public class Bookmark
    {
        public string id;
        public string name;
        public string scriptName;
        public int sceneIndex;
        public int dialogueIndex;
        public int episodeNum;
        public string episodeTitle;
        public string previewText;
        public bool isAuto;
        public bool isCompleted;
        // 旧自动书签无此字段，可能被回看误写；有来源的正常阅读书签仍可续播新周目。
        public bool recordedInLiveRun;
        public long updatedAt;
        public VNVariableState[] variables;
    }

    [Serializable] private class ReplayState { public VNVariableState[] variables; }

    /// <summary>本次 VN_ReplayScript 是续播（正常进度）而不是回看。</summary>
    public const string ResumeLiveRunKey = "VN_ReplayResume";

    private const int AutoSlotCount = 5;
    private const string AutoKey = "Bookmark_Auto_";     // Bookmark_Auto_0 ~ 4
    private const string ManualKey = "Bookmark_Manual_"; // Bookmark_Manual_<id>
    private const string ManualIndexKey = "Bookmark_ManualIndex"; // 手动书签 id 列表
    private const float AutoSaveFlushInterval = 5f;

    // 原始 JSON 与解析结果缓存：外部直接改写 PlayerPrefs 时按原文对比自动失效，正常切句零反序列化、节流写盘。
    private static readonly string[] cachedAutoJson = new string[AutoSlotCount];
    private static readonly Bookmark[] cachedAuto = new Bookmark[AutoSlotCount];
    private static string cachedManualIndexJson;
    private static readonly List<string> cachedManualIds = new List<string>();
    private static readonly Dictionary<string, (string json, Bookmark bm)> cachedManualMap = new Dictionary<string, (string, Bookmark)>();
    private static bool pendingAutoSaveDirty;
    private static float lastFlushTime = -999f;

    /// <summary>将节流挂起的自动书签变更立即同步落盘（切后台/退出/暂停/切话前调用）。</summary>
    public static void FlushPendingSaves()
    {
        if (!pendingAutoSaveDirty) return;
        pendingAutoSaveDirty = false;
        lastFlushTime = Time.unscaledTime;
        PlayerPrefs.Save();
    }

    // ================= 自动书签 =================

    /// <summary>更新当前话的自动书签（自动推进）。已存在则覆盖，否则新建；满员滚动覆盖最旧。</summary>
    public static void UpdateAutoBookmark(string scriptName, string episodeTitle, int episodeNum, int sceneIndex, int dialogueIndex, string preview,
        VNVariableState[] state = null, bool flushNow = false)
    {
        for (int i = 0; i < AutoSlotCount; i++)
        {
            var bm = LoadAuto(i);
            if (bm != null && bm.scriptName == scriptName)
            {
                bm.sceneIndex = sceneIndex;
                bm.dialogueIndex = dialogueIndex;
                bm.previewText = TrimPreview(preview);
                bm.episodeTitle = episodeTitle;
                bm.episodeNum = episodeNum;
                bm.updatedAt = Now();
                bm.isCompleted = false;
                bm.recordedInLiveRun = true;
                bm.variables = state ?? VNManager.Instance?.CaptureVariableState();
                SaveAuto(i, bm, flushNow);
                return;
            }
        }

        int slot = FindOldestAutoSlot();
        var nb = new Bookmark
        {
            id = "auto_" + slot,
            name = "第" + episodeNum + "话 " + episodeTitle,
            scriptName = scriptName,
            sceneIndex = sceneIndex,
            dialogueIndex = dialogueIndex,
            episodeNum = episodeNum,
            episodeTitle = episodeTitle,
            previewText = TrimPreview(preview),
            isAuto = true,
            isCompleted = false,
            recordedInLiveRun = true,
            updatedAt = Now(),
            variables = state ?? VNManager.Instance?.CaptureVariableState()
        };
        SaveAuto(slot, nb, flushNow);
    }

    /// <summary>话完成：销毁该话的自动书签（从头回看不需书签）。</summary>
    public static void ClearAutoBookmark(string scriptName)
    {
        bool removed = false;
        for (int i = 0; i < AutoSlotCount; i++)
        {
            var bm = LoadAuto(i);
            if (bm == null || bm.scriptName != scriptName) continue;
            PlayerPrefs.DeleteKey(AutoKey + i);
            cachedAutoJson[i] = null;
            cachedAuto[i] = null;
            removed = true;
        }
        if (!removed) return;
        pendingAutoSaveDirty = false;
        lastFlushTime = Time.unscaledTime;
        PlayerPrefs.Save();
    }

    /// <summary>获取所有自动书签。</summary>
    public static List<Bookmark> GetAllAuto()
    {
        var list = new List<Bookmark>();
        for (int i = 0; i < AutoSlotCount; i++)
        {
            var bm = LoadAuto(i);
            if (bm != null) list.Add(bm);
        }
        list.Sort((a, b) => b.updatedAt.CompareTo(a.updatedAt));
        return list;
    }

    /// <summary>查找未完成的自动书签（用于强制退出恢复提示）；无则返回 null。</summary>
    public static Bookmark FindIncompleteAuto()
    {
        foreach (var bm in GetAllAuto())
            if (!bm.isCompleted && CanResumeLive(bm)) return bm;
        return null;
    }

    // ArchiveScene 是跨周目已读记录，不单独充当经营状态。
    public static bool HasEstablishedPrologueGameplay() =>
        GameData.PrologueSettled ||
        (HasArchivedFinalEpisode() && VNSaveSystem.HasUsableGameplayData(DayLoopController.AutoSaveSlot));

    public static bool CanResumeQueuedLiveRun(string scriptName, int sceneIndex, int dialogueIndex)
    {
        if (!PrologueReplayPolicy.IsPrologueScript(scriptName)) return true;
        // 旧版可能已把跳转意图写入磁盘；重载后消费时也检查实际书签来源。
        foreach (var bm in GetAllAuto())
            if (bm.scriptName == scriptName && bm.sceneIndex == sceneIndex && bm.dialogueIndex == dialogueIndex &&
                bm.recordedInLiveRun)
                return true;
        return !IsStaleLegacyPrologueBookmark(new Bookmark
        {
            scriptName = scriptName,
            sceneIndex = sceneIndex,
            dialogueIndex = dialogueIndex,
        });
    }

    private static bool CanResumeLive(Bookmark bm)
    {
        var script = LoadBookmarkScript(bm?.scriptName);
        return IsPlayable(bm, script) && !IsStaleLegacyPrologueBookmark(bm, script);
    }

    private static bool HasArchivedFinalEpisode() => PlayerPrefs.GetInt("ArchiveScene_" + PrologueReplayPolicy.FinalScript, 0) == 1;

    private static bool IsStaleLegacyPrologueBookmark(Bookmark bm, ScriptData script = null)
    {
        if (bm.recordedInLiveRun || !PrologueReplayPolicy.IsPrologueScript(bm.scriptName)) return false;
        if (HasEstablishedPrologueGameplay()) return true;

        // 旧版第 10 幕会把执行过的结算指令存成未完书签。即使玩家还没过日、没创建经营自动槽，
        // 已记通关后只忽略精确落在结算指令的旧自动书签；普通可阅读坐标仍按旧档续播。
        if (bm.scriptName != PrologueReplayPolicy.FinalScript || !HasArchivedFinalEpisode()) return false;
        script ??= LoadBookmarkScript(bm.scriptName);
        if (bm.sceneIndex < 0 || bm.sceneIndex >= (script?.scenes?.Length ?? 0)) return false;
        var entries = script.scenes[bm.sceneIndex]?.d;
        if (bm.dialogueIndex < 0 || bm.dialogueIndex >= (entries?.Length ?? 0)) return false;
        var entry = entries[bm.dialogueIndex];
        return PrologueReplayPolicy.IsHandoff(bm.scriptName, entry?.t, entry?.text);
    }

    /// <summary>标记自动书签已完成（话完成时先标记，若后续回看仍保留位置但不再提示）。</summary>
    public static void MarkAutoCompleted(string scriptName)
    {
        for (int i = 0; i < AutoSlotCount; i++)
        {
            var bm = LoadAuto(i);
            if (bm != null && bm.scriptName == scriptName)
            {
                bm.isCompleted = true;
                SaveAuto(i, bm, true);
                return;
            }
        }
    }

    // ================= 手动书签 =================

    /// <summary>添加手动书签。</summary>
    public static void AddManual(string scriptName, string episodeTitle, int episodeNum, int sceneIndex, int dialogueIndex, string preview,
        VNVariableState[] state = null)
    {
        DateTime stamp = DateTime.Now;
        string id = "bm_" + stamp.ToString("yyyyMMddHHmmssfff");
        while (PlayerPrefs.HasKey(ManualKey + id))
        {
            stamp = stamp.AddMilliseconds(1);
            id = "bm_" + stamp.ToString("yyyyMMddHHmmssfff");
        }
        var bm = new Bookmark
        {
            id = id,
            name = "第" + episodeNum + "话 " + episodeTitle + " · " + TrimPreview(preview),
            scriptName = scriptName,
            sceneIndex = sceneIndex,
            dialogueIndex = dialogueIndex,
            episodeNum = episodeNum,
            episodeTitle = episodeTitle,
            previewText = TrimPreview(preview),
            isAuto = false,
            isCompleted = false,
            updatedAt = Now(),
            variables = state ?? VNManager.Instance?.CaptureVariableState()
        };
        string json = JsonUtility.ToJson(bm);
        PlayerPrefs.SetString(ManualKey + id, json);
        cachedManualMap[id] = (json, bm);
        AddToIndex(id);
        pendingAutoSaveDirty = false;
        lastFlushTime = Time.unscaledTime;
        PlayerPrefs.Save();
    }

    /// <summary>获取全部手动书签（按时间倒序）。</summary>
    public static List<Bookmark> GetAllManual()
    {
        var ids = ManualIndex();
        var list = new List<Bookmark>(ids.Count);
        List<string> dead = null;
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            var bm = LoadManual(id);
            if (bm != null) list.Add(bm);
            else (dead ??= new List<string>()).Add(id);
        }
        if (dead != null)
            foreach (string id in dead) RemoveFromIndex(id);
        list.Sort((a, b) => b.updatedAt.CompareTo(a.updatedAt));
        return list;
    }

    /// <summary>查找某句上的手动书签；没有则返回 null。</summary>
    public static Bookmark FindManual(string scriptName, int sceneIndex, int dialogueIndex)
    {
        var ids = ManualIndex();
        for (int i = 0; i < ids.Count; i++)
        {
            var bm = LoadManual(ids[i]);
            if (bm != null && bm.scriptName == scriptName && bm.sceneIndex == sceneIndex && bm.dialogueIndex == dialogueIndex) return bm;
        }
        return null;
    }

    /// <summary>删除手动书签。</summary>
    public static void RemoveManual(string id)
    {
        PlayerPrefs.DeleteKey(ManualKey + id);
        cachedManualMap.Remove(id);
        RemoveFromIndex(id);
        pendingAutoSaveDirty = false;
        lastFlushTime = Time.unscaledTime;
        PlayerPrefs.Save();
    }

    /// <summary>跳转到书签位置（故事回看，走 VN_ReplayScript 机制）。</summary>
    /// <param name="resumeLiveRun">「继续观看」未完成的正常进度：续播后照常推进自动书签、照常开局经营；
    /// 归途书签/回看为 false（只读回看，不动自动书签和经营）。</param>
    public static bool JumpToBookmark(Bookmark bm, bool resumeLiveRun = false)
    {
        if (!(resumeLiveRun ? CanResumeLive(bm) : IsPlayable(bm))) return false;
        if (resumeLiveRun) PlayerPrefs.SetInt(ResumeLiveRunKey, 1);
        else PlayerPrefs.DeleteKey(ResumeLiveRunKey);
        PlayerPrefs.SetString("VN_ReplayScript", bm.scriptName);
        PlayerPrefs.SetInt("VN_ReplayScene", bm.sceneIndex);
        PlayerPrefs.SetInt("VN_ReplayDialogue", bm.dialogueIndex);
        PlayerPrefs.DeleteKey("VN_AutoLoad");
        PlayerPrefs.DeleteKey("VN_LoadSaveSlot");
        PlayerPrefs.DeleteKey("VN_ShowLoadUI");
        PlayerPrefs.SetString("VN_ReplayVariables", JsonUtility.ToJson(new ReplayState { variables = bm.variables }));
        PlayerPrefs.Save();
        return true;
    }

    public static bool IsPlayable(Bookmark bm) => IsPlayable(bm, LoadBookmarkScript(bm?.scriptName));

    private static bool IsPlayable(Bookmark bm, ScriptData script) =>
        // 场景还在即可续播：脚本改写后句号越界时由 VNManager 退回该场景开头（VNCursorPolicy）
        bm != null && VNCursorPolicy.IsResumable(VNManager.SceneLengths(script), bm.sceneIndex);

    private static ScriptData LoadBookmarkScript(string scriptName)
    {
        if (string.IsNullOrEmpty(scriptName)) return null;
        var asset = Resources.Load<TextAsset>("Scripts/" + scriptName);
        if (asset == null) return null;
        try { return JsonUtility.FromJson<ScriptData>(asset.text); }
        catch { return null; }
    }

    public static VNVariableState[] TakeReplayVariables()
    {
        string json = PlayerPrefs.GetString("VN_ReplayVariables", "");
        PlayerPrefs.DeleteKey("VN_ReplayVariables");
        PlayerPrefs.Save();
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<ReplayState>(json)?.variables; }
        catch { return null; }
    }

    // ================= 索引维护 =================

    private static void AddToIndex(string id)
    {
        var list = ManualIndex();
        if (!list.Contains(id)) list.Add(id);
        string raw = string.Join(",", list.ToArray());
        cachedManualIndexJson = raw;
        PlayerPrefs.SetString(ManualIndexKey, raw);
    }

    private static void RemoveFromIndex(string id)
    {
        var list = ManualIndex();
        list.Remove(id);
        string raw = string.Join(",", list.ToArray());
        cachedManualIndexJson = raw;
        PlayerPrefs.SetString(ManualIndexKey, raw);
    }

    private static List<string> ManualIndex()
    {
        string raw = PlayerPrefs.GetString(ManualIndexKey, "");
        if (cachedManualIndexJson == raw) return cachedManualIds;
        cachedManualIndexJson = raw;
        cachedManualIds.Clear();
        if (!string.IsNullOrEmpty(raw))
            cachedManualIds.AddRange(raw.Split(','));
        return cachedManualIds;
    }

    // ================= 存储实现 =================

    private static void SaveAuto(int slot, Bookmark bm, bool flushNow)
    {
        string json = JsonUtility.ToJson(bm);
        cachedAutoJson[slot] = json;
        cachedAuto[slot] = bm;
        PlayerPrefs.SetString(AutoKey + slot, json);
        if (flushNow || (Time.unscaledTime - lastFlushTime >= AutoSaveFlushInterval))
        {
            pendingAutoSaveDirty = false;
            lastFlushTime = Time.unscaledTime;
            PlayerPrefs.Save();
        }
        else
        {
            pendingAutoSaveDirty = true;
        }
    }

    private static Bookmark LoadAuto(int slot)
    {
        if (!PlayerPrefs.HasKey(AutoKey + slot))
        {
            cachedAutoJson[slot] = null;
            cachedAuto[slot] = null;
            return null;
        }
        string json = PlayerPrefs.GetString(AutoKey + slot, "");
        if (string.IsNullOrEmpty(json))
        {
            cachedAutoJson[slot] = null;
            cachedAuto[slot] = null;
            return null;
        }
        if (cachedAutoJson[slot] == json && cachedAuto[slot] != null) return cachedAuto[slot];
        try
        {
            var bm = JsonUtility.FromJson<Bookmark>(json);
            cachedAutoJson[slot] = json;
            cachedAuto[slot] = bm;
            return bm;
        }
        catch { return null; }
    }

    private static Bookmark LoadManual(string id)
    {
        string key = ManualKey + id;
        if (!PlayerPrefs.HasKey(key))
        {
            cachedManualMap.Remove(id);
            return null;
        }
        string json = PlayerPrefs.GetString(key, "");
        if (string.IsNullOrEmpty(json))
        {
            cachedManualMap.Remove(id);
            return null;
        }
        if (cachedManualMap.TryGetValue(id, out var entry) && entry.json == json && entry.bm != null)
            return entry.bm;
        try
        {
            var bm = JsonUtility.FromJson<Bookmark>(json);
            cachedManualMap[id] = (json, bm);
            return bm;
        }
        catch { return null; }
    }

    /// <summary>滚动覆盖最旧的自动书签槽。</summary>
    private static int FindOldestAutoSlot()
    {
        long oldest = long.MaxValue;
        int slot = 0;
        for (int i = 0; i < AutoSlotCount; i++)
        {
            var bm = LoadAuto(i);
            if (bm == null) return i;
            if (bm.updatedAt < oldest) { oldest = bm.updatedAt; slot = i; }
        }
        return slot;
    }

    private static long latestStamp;
    private static long Now()
    {
        if (latestStamp == 0)
        {
            foreach (var bm in GetAllAuto()) latestStamp = Math.Max(latestStamp, bm.updatedAt);
            foreach (var bm in GetAllManual()) latestStamp = Math.Max(latestStamp, bm.updatedAt);
        }
        latestStamp = Math.Max(DateTime.UtcNow.Ticks, latestStamp + 1);
        return latestStamp;
    }

    private static string TrimPreview(string text)
    {
        if (string.IsNullOrEmpty(text)) return "(无文本)";
        text = text.Trim();
        if (text.Length > 40) return text.Substring(0, 40) + "...";
        return text;
    }
}

using System;
using System.Collections.Generic;

// 剧情状态的纯逻辑规则（不依赖 UnityEngine，便于编辑器测试直接覆盖）。
// 2026-12-14 针对 PR #27 外部评审的三类问题：回看重置经营、续播/读档坐标、改选后双边标记、剧情与经营名单。

/// <summary>读档/书签坐标校验：脚本改写后旧坐标可能越界，越界时退回该场景开头（场景也不在则退回全话开头）。</summary>
public static class VNCursorPolicy
{
    /// <summary>坐标在范围内返回 true；否则把 scene/dialogue 改成可用位置并返回 false。</summary>
    public static bool Resolve(IList<int> sceneLengths, ref int scene, ref int dialogue)
    {
        if (sceneLengths == null || sceneLengths.Count == 0)
        {
            scene = 0;
            dialogue = 0;
            return false;
        }
        if (scene < 0 || scene >= sceneLengths.Count)
        {
            scene = 0;
            dialogue = 0;
            return false;
        }
        if (dialogue < 0 || dialogue >= sceneLengths[scene])
        {
            dialogue = 0;
            return false;
        }
        return true;
    }

    /// <summary>场景存在即可续播（句号越界会退回场景开头）。</summary>
    public static bool IsResumable(IList<int> sceneLengths, int scene)
    {
        return sceneLengths != null && scene >= 0 && scene < sceneLengths.Count && sceneLengths[scene] > 0;
    }
}

/// <summary>
/// 变量回溯：每次 setValue 生效时按脚本内线性位置记下「生效前 / 生效后」两份变量快照。
/// 回顾、进度条、撤销跳转到某句时，用 StateAt 还原该句之前的变量，改选不会残留另一边的标记；
/// 跳回再跳前（没改选）时，记录还在，跳前会还原到当时的选择。只有在同一位置做出不同赋值（改选）时才丢弃后面的记录。
/// </summary>
public sealed class VNVariableHistory
{
    private struct Entry
    {
        public int scene;
        public int dialogue;
        public Dictionary<string, bool> before;
        public Dictionary<string, bool> after;
    }

    private readonly List<Entry> records = new List<Entry>(); // 按位置递增

    public int Count => records.Count;

    public void Clear() => records.Clear();

    /// <summary>(scene, dialogue) 处的 setValue 已生效：记下生效前后的变量。</summary>
    public void Record(int scene, int dialogue, IDictionary<string, bool> before, IDictionary<string, bool> after)
    {
        var b = new Dictionary<string, bool>(before);
        var a = new Dictionary<string, bool>(after);
        int i = 0;
        while (i < records.Count && Compare(records[i].scene, records[i].dialogue, scene, dialogue) < 0) i++;
        if (i < records.Count && records[i].scene == scene && records[i].dialogue == dialogue &&
            SameState(records[i].before, b) && SameState(records[i].after, a))
            return; // 重放同一段历史（如跳回后顺读经过同一句），后面的记录仍然有效
        // 新的赋值或改选：后面的历史作废
        records.RemoveRange(i, records.Count - i);
        records.Add(new Entry { scene = scene, dialogue = dialogue, before = b, after = a });
    }

    /// <summary>
    /// 跳到 (scene, dialogue) 时应有的变量：目标句及之后有记录 → 最早那条的生效前快照；
    /// 都在目标之前 → 最后一条的生效后快照；没有记录 → false（保持当前变量）。
    /// </summary>
    public bool StateAt(int scene, int dialogue, out Dictionary<string, bool> state)
    {
        state = null;
        if (records.Count == 0) return false;
        for (int i = 0; i < records.Count; i++)
        {
            if (Compare(records[i].scene, records[i].dialogue, scene, dialogue) >= 0)
            {
                state = new Dictionary<string, bool>(records[i].before);
                return true;
            }
        }
        state = new Dictionary<string, bool>(records[records.Count - 1].after);
        return true;
    }

    private static bool SameState(Dictionary<string, bool> x, Dictionary<string, bool> y)
    {
        if (x.Count != y.Count) return false;
        foreach (var kv in x)
            if (!y.TryGetValue(kv.Key, out bool v) || v != kv.Value) return false;
        return true;
    }

    private static int Compare(int s1, int d1, int s2, int d2)
    {
        if (s1 != s2) return s1 < s2 ? -1 : 1;
        if (d1 != d2) return d1 < d2 ? -1 : 1;
        return 0;
    }
}

/// <summary>选项赋值：与 VNManager.ApplySetValue 同一口径解析，并给出「同一选项组其余选项」要撤销的标记。</summary>
public static class VNChoiceFlags
{
    /// <summary>把一条 setValue 解析成 (变量名, 值) 列表。字符串值登记为 varName_value=true。</summary>
    public static List<KeyValuePair<string, bool>> Parse(string setValue)
    {
        var result = new List<KeyValuePair<string, bool>>();
        if (string.IsNullOrEmpty(setValue)) return result;
        foreach (string assignment in setValue.Split(','))
        {
            var parts = assignment.Split('=');
            if (parts.Length != 2) continue;
            string varName = parts[0].Trim();
            string valStr = parts[1].Trim();
            if (string.IsNullOrEmpty(varName)) continue;
            if (valStr == "true" || valStr == "1") { result.Add(new KeyValuePair<string, bool>(varName, true)); continue; }
            if (valStr == "false" || valStr == "0") { result.Add(new KeyValuePair<string, bool>(varName, false)); continue; }
            result.Add(new KeyValuePair<string, bool>(varName + "_" + valStr.ToLowerInvariant(), true));
        }
        return result;
    }

    /// <summary>选中 chosen 时，其余选项置为 true 的标记要先清掉（选中项自己也设的标记不清）。</summary>
    public static List<string> SiblingFlagsToClear(IList<string> optionSetValues, int chosen)
    {
        var keep = new HashSet<string>();
        if (optionSetValues != null && chosen >= 0 && chosen < optionSetValues.Count)
            foreach (var kv in Parse(optionSetValues[chosen])) keep.Add(kv.Key);

        var clear = new List<string>();
        if (optionSetValues == null) return clear;
        for (int i = 0; i < optionSetValues.Count; i++)
        {
            if (i == chosen) continue;
            foreach (var kv in Parse(optionSetValues[i]))
                if (kv.Value && !keep.Contains(kv.Key) && !clear.Contains(kv.Key)) clear.Add(kv.Key);
        }
        return clear;
    }
}

/// <summary>序章第 10 段结尾 TRANSITION_TO_GAMEPLAY 是否写入经营开局数据。</summary>
public static class PrologueReplayPolicy
{
    public const string FinalScript = "prologue_10_transition";
    public const string HandoffCommand = "TRANSITION_TO_GAMEPLAY";

    public static bool IsPrologueScript(string scriptName) =>
        scriptName != null && scriptName.StartsWith("prologue_", StringComparison.Ordinal);

    public static bool IsHandoff(string scriptName, string entryType, string text) =>
        scriptName == FinalScript && entryType == "special" && text == HandoffCommand;

    /// <summary>
    /// 归途回看/书签跳转（replayInjected）且本局经营已经开局（prologueSettled）时，只回到归途，不再初始化经营。
    /// 新游戏、续播、或从未开局的存档照常开局。
    /// </summary>
    public static bool ShouldApplyExitData(bool replayInjected, bool prologueSettled)
    {
        return !(replayInjected && prologueSettled);
    }
}

/// <summary>剧情入职表：这些员工要等对应剧情话播完才算正式职工（进工资、进排班）。</summary>
public static class StoryCrewSchedule
{
    // 员工 id → 入职剧情话的脚本名前缀
    private static readonly Dictionary<string, string> JoinEpisodePrefix = new Dictionary<string, string>
    {
        // 李阿姨（李秀兰）：序章 06 起在站台义务帮忙，第一章第 2 集正式转正（用户 2026-12-13 方案 A）
        { "liayi", "chapter1_02" },
    };

    public static IEnumerable<string> PendingIds => JoinEpisodePrefix.Keys;

    /// <summary>该员工需要剧情入职（尚未入职前不在名单上）。</summary>
    public static bool RequiresStoryJoin(string crewId) =>
        !string.IsNullOrEmpty(crewId) && JoinEpisodePrefix.ContainsKey(crewId);

    /// <summary>员工此刻是否在正式名单上。</summary>
    public static bool IsOnRoster(string crewId, ICollection<string> joinedIds) =>
        !RequiresStoryJoin(crewId) || (joinedIds != null && joinedIds.Contains(crewId));

    /// <summary>播完 scriptName 后应入职的员工。</summary>
    public static List<string> JoiningOn(string scriptName)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(scriptName)) return result;
        foreach (var kv in JoinEpisodePrefix)
            if (scriptName.StartsWith(kv.Value, StringComparison.Ordinal)) result.Add(kv.Key);
        return result;
    }
}

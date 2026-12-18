using System;
using System.Collections.Generic;

/// <summary>Calendar chapters and completed decisions for the current operations save.</summary>
public static class OperationsStory
{
    private const string FirstSandScript = "post_001_first_sand";
    private const string FirstSandPrOption = "sand_response=pr";
    private const string FirstSandPrChoice = "sand_response_pr";
    private const string FirstSandObserveChoice = "sand_response_observe";
    private const int FirstSandDay = 30;
    private const int FirstSandPrCost = 200;
    private const int FirstSandPrTrust = 2;
    private const float FirstSandCampaignIncrease = 0.05f;

    public static bool FirstSandCampaignStarted { get; private set; }
    public static bool FirstSandResponseSettled { get; private set; }

    public sealed class Episode
    {
        public readonly string Script;
        public readonly string Title;
        public readonly int Day;

        public Episode(string script, string title, int day)
        {
            Script = script;
            Title = title;
            Day = day;
        }
    }

    private static readonly Episode[] episodes =
    {
        new Episode(FirstSandScript, "沙能广告车", FirstSandDay),
        new Episode("post_002_zhao_visit", "监督员来访", 45),
        new Episode("post_003_qingxi_freight", "青溪货运", 60),
        new Episode("post_004_chen_mayor", "陈市长来访", 90),
        new Episode("post_005_irondragon", "基金会来访", 120),
        new Episode("post_006_zhou_meeting", "白鹭洲会面", 180),
        new Episode("post_007_expose", "公开铁龙计划", 240),
        new Episode("post_008_sandwhale_leak", "沙鲸事故泄密", 300),
        new Episode("post_009_ending", "春天来了", 365)
    };

    private static readonly HashSet<string> completed = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, bool> choices = new(StringComparer.Ordinal);

    public static Episode Find(string script) => Array.Find(episodes, episode => episode.Script == script);

    public static Episode Pending(int day)
    {
        foreach (var episode in episodes)
            if (!completed.Contains(episode.Script))
                return episode.Day <= day ? episode : null;
        return null;
    }

    public static void Complete(Episode episode, VNVariableState[] decisions)
    {
        if (episode == null || !completed.Add(episode.Script)) return;
        RestoreChoices(decisions);
    }

    public static bool CanSelect(Episode episode, OptionData option)
    {
        return episode?.Script != FirstSandScript || option?.setValue != FirstSandPrOption ||
            GameData.GetMoney() >= FirstSandPrCost;
    }

    public static bool StartFirstSandCampaignIfDue(int day)
    {
        if (day < FirstSandDay || FirstSandCampaignStarted) return false;
        string city = FirstSandCityId();
        SandRivalManager.SetPenetration(city, SandRivalManager.GetPenetration(city) + FirstSandCampaignIncrease);
        FirstSandCampaignStarted = true;
        return true;
    }

    public static (int Cost, int Trust, string Notice) SettleFirstSandResponse(int cash)
    {
        if (!FirstSandCampaignStarted || FirstSandResponseSettled || !completed.Contains(FirstSandScript))
            return default;
        bool publicity = choices.TryGetValue(FirstSandPrChoice, out var selected) && selected;
        bool observe = choices.TryGetValue(FirstSandObserveChoice, out selected) && selected;
        if (!publicity && !observe) return default;

        FirstSandResponseSettled = true;
        if (!publicity) return (0, 0, "乌金岭：继续观望，未支出宣传费，沙能广告攻势仍在持续。");
        if (cash < FirstSandPrCost)
            return (0, 0, "乌金岭：日结时资金不足，本次社区宣传未执行，也未扣款。");
        SandRivalManager.PlayerPR(FirstSandCityId(), FirstSandPrCost);
        return (FirstSandPrCost, FirstSandPrTrust,
            $"乌金岭：社区宣传已执行，支出 {FirstSandPrCost} 沙币，沙能渗透小幅回落，信任奖励 +{FirstSandPrTrust}。");
    }

    private static string FirstSandCityId()
    {
        var cities = GameData.CurrentSeed?.cities;
        if (cities != null)
            foreach (var city in cities)
                if (city.Value.name == "乌金岭") return city.Key;
        return "kuangqu";
    }

    public static string[] CaptureCompleted()
    {
        var result = new string[completed.Count];
        completed.CopyTo(result);
        Array.Sort(result, StringComparer.Ordinal);
        return result;
    }

    public static VNVariableState[] CaptureChoices()
    {
        var result = new List<VNVariableState>();
        foreach (var pair in choices)
            result.Add(new VNVariableState { name = pair.Key, value = pair.Value });
        return result.ToArray();
    }

    public static void Restore(string[] completedScripts, VNVariableState[] decisions,
        bool firstSandStarted = false, bool firstSandSettled = false)
    {
        completed.Clear();
        choices.Clear();
        FirstSandCampaignStarted = firstSandStarted;
        FirstSandResponseSettled = firstSandSettled;
        if (completedScripts != null)
            foreach (var script in completedScripts)
                if (Find(script) != null) completed.Add(script);
        RestoreChoices(decisions);
    }

    private static void RestoreChoices(VNVariableState[] decisions)
    {
        if (decisions == null) return;
        foreach (var decision in decisions)
            if (decision != null && !string.IsNullOrEmpty(decision.name))
                choices[decision.name] = decision.value;
    }
}

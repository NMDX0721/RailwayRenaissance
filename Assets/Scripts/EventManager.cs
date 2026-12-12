using System.Collections.Generic;
using UnityEngine;

public static class EventManager
{
    private static List<GameEvent> eventTemplates;
    private static GameEvent currentEvent;
    private static int eventCooldown;

    // G9: 资源分布 pattern 缓存（来自种子），用于事件概率修正
    private static string resourcePattern = "dispersed";

    // 单事件日触发概率上限（叠加老化/资源分布/难度频率后封顶，防止高老化时事件刷屏）
    private const float MaxEventProbability = 0.5f;

    public static void Initialize()
    {
        TextAsset json = Resources.Load<TextAsset>("events");
        if (json == null)
        {
            Debug.LogWarning("[EventManager] events.json not found at Resources/events.json");
            eventTemplates = new List<GameEvent>();
            return;
        }
        EventList wrapper = JsonUtility.FromJson<EventList>(json.text);
        if (wrapper != null && wrapper.events != null)
        {
            eventTemplates = new List<GameEvent>(wrapper.events);
        }
        else
        {
            eventTemplates = new List<GameEvent>();
        }
        eventCooldown = 0;
        resourcePattern = "dispersed";
    }

    /// <summary>G9: 从种子设置资源分布 pattern，影响后续事件概率修正。</summary>
    public static void SetPatternModifiers(WorldGen.WorldSeedData seed)
    {
        if (seed == null)
        {
            resourcePattern = "dispersed";
            return;
        }
        resourcePattern = seed.resourceDistribution.pattern;
    }

    public static GameEvent TryTriggerEvent(float frequencyMultiplier)
    {
        if (eventTemplates == null || eventTemplates.Count == 0)
            return null;

        if (eventCooldown > 0)
        {
            eventCooldown--;
            return null;
        }

        foreach (GameEvent evt in eventTemplates)
        {
            // G9: 根据资源分布 pattern 与难度频率乘数修正事件触发概率（G4）
            // 路网老化事故放大：P × [1 + D² × 3]（跨系统联动公式 §核心反作用力 1）
            float adjustedProb = evt.probability * GetPatternMultiplier(evt.type) * GetDecayAccidentMultiplier(evt.type) * frequencyMultiplier;
            adjustedProb = Mathf.Min(adjustedProb, MaxEventProbability);
            if (Random.Range(0f, 1f) < adjustedProb)
            {
                currentEvent = evt;
                eventCooldown = Random.Range(3, 7);
                return evt;
            }
        }
        return null;
    }

    public static GameEvent TryTriggerEvent()
    {
        return TryTriggerEvent(1.0f);
    }

    /// <summary>事故/故障类事件：accident、breakdown，以及 events.json 现有的 operation（设备故障、配件短缺、恶劣天气）。</summary>
    private static bool IsAccidentType(string eventType)
    {
        if (string.IsNullOrEmpty(eventType)) return false;
        string lowerType = eventType.ToLower();
        return lowerType.Contains("accident") || lowerType.Contains("breakdown") || lowerType.Contains("operation");
    }

    /// <summary>路网老化对事故类事件的概率放大系数：1 + D² × 3（D=0.3 约 ×1.27，D=0.6 约 ×2.08）。</summary>
    private static float GetDecayAccidentMultiplier(string eventType)
    {
        if (!IsAccidentType(eventType)) return 1.0f;
        float d = Mathf.Clamp01(GameData.InfrastructureDecay);
        return 1.0f + d * d * 3.0f;
    }

    /// <summary>G9: 根据资源分布 pattern 和事件类型，返回概率修正系数。</summary>
    private static float GetPatternMultiplier(string eventType)
    {
        if (string.IsNullOrEmpty(eventType)) return 1.0f;

        string lowerType = eventType.ToLower();

        switch (resourcePattern)
        {
            case "concentrated":
                // 集中型：单点故障事件（事故/故障类）概率 ×1.5
                if (IsAccidentType(lowerType))
                    return 1.5f;
                return 1.0f;

            case "political":
                // 政治型：政府干预事件（policy/tax）概率 ×1.5
                if (lowerType.Contains("policy") || lowerType.Contains("tax"))
                    return 1.5f;
                return 1.0f;

            case "dispersed":
                // 分散型：所有事件概率 ×1.2（多线影响）
                return 1.2f;

            default:
                return 1.0f;
        }
    }

    public static GameEvent GetCurrentEvent()
    {
        return currentEvent;
    }

    public static void ClearEvent()
    {
        currentEvent = null;
    }
}

[System.Serializable]
public class GameEvent
{
    public string id;
    public string type;
    public string title;
    public string description;
    public float probability;
    public EventEffects effects;
    public int duration;
}

[System.Serializable]
public class EventEffects
{
    public int moneyDelta;
    public int trustDelta;
    public int trainConditionDelta;
    public int passengerDelta;
    public float fuelCostMultiplier = 1.0f;
    public float passengerMultiplier = 1.0f;
    public int efficiencyDelta;
}

[System.Serializable]
public class EventList
{
    public GameEvent[] events;
}
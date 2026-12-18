using System;
using UnityEngine;

[System.Serializable]
public class VNVariableState
{
    public string name;
    public bool value;
}

[System.Serializable]
public class VNSaveData
{
    public string scriptName;
    public int sceneIndex;
    public int dialogueIndex;
    public string timestamp;
    public string bgName;
    public string bgmName;
    public VNVariableState[] variables;
}

public class VNSaveSystem
{
    private const int MaxSlots = 61;
    private const string SaveKeyPrefix = "VN_Save_";
    private readonly string[] cachedRawJson = new string[MaxSlots];
    private readonly VNSaveData[] cachedSaves = new VNSaveData[MaxSlots];

    public bool SaveGame(int slot, string scriptName, int sceneIndex, int dialogueIndex, string bgName, string bgmName,
        VNVariableState[] variableState = null)
    {
        if (slot < 0 || slot >= MaxSlots)
        {
            Debug.LogError("[VN Save] Invalid slot: " + slot);
            return false;
        }

        var saveData = new VNSaveData
        {
            scriptName = scriptName,
            sceneIndex = sceneIndex,
            dialogueIndex = dialogueIndex,
            timestamp = DateTime.Now.ToString("yyyy/MM/dd HH:mm"),
            bgName = bgName,
            bgmName = bgmName,
            variables = variableState ?? VNManager.Instance?.CaptureVariableState()
        };

        string json = JsonUtility.ToJson(saveData);
        cachedRawJson[slot] = json;
        cachedSaves[slot] = saveData;
        PlayerPrefs.SetString(SaveKeyPrefix + slot, json);
        PlayerPrefs.Save();

        return true;
    }

    public VNSaveData LoadGame(int slot)
    {
        if (slot < 0 || slot >= MaxSlots)
        {
            Debug.LogError("[VN Save] Invalid slot: " + slot);
            return null;
        }

        string key = SaveKeyPrefix + slot;
        if (!PlayerPrefs.HasKey(key))
        {
            cachedRawJson[slot] = null;
            cachedSaves[slot] = null;
            return null;
        }

        string json = PlayerPrefs.GetString(key);
        if (string.IsNullOrEmpty(json))
        {
            cachedRawJson[slot] = null;
            cachedSaves[slot] = null;
            return null;
        }

        if (cachedRawJson[slot] == json && cachedSaves[slot] != null)
            return cachedSaves[slot];

        try
        {
            var saveData = JsonUtility.FromJson<VNSaveData>(json);
            cachedRawJson[slot] = json;
            cachedSaves[slot] = saveData;
            return saveData;
        }
        catch (Exception e)
        {
            Debug.LogError("[VN Save] Failed to parse save data for slot " + slot + ": " + e.Message);
            return null;
        }
    }

    public void DeleteSave(int slot)
    {
        if (slot < 0 || slot >= MaxSlots) return;
        cachedRawJson[slot] = null;
        cachedSaves[slot] = null;
        PlayerPrefs.DeleteKey(SaveKeyPrefix + slot);
        PlayerPrefs.Save();
    }

    public VNSaveData[] GetAllSaves()
    {
        var saves = new VNSaveData[MaxSlots];
        for (int i = 0; i < MaxSlots; i++)
        {
            saves[i] = LoadGame(i);
        }
        return saves;
    }

    public bool HasSave(int slot)
    {
        if (slot < 0 || slot >= MaxSlots) return false;
        return PlayerPrefs.HasKey(SaveKeyPrefix + slot);
    }

    public int MaxSlotCount => MaxSlots;

    public static void SaveGameplayData(int slotIndex)
    {
        // 保存经营数据
        GameDataSaveData gameplay = new GameDataSaveData();
        gameplay.money = GameData.GetMoney();
        gameplay.trust = GameData.GetTrust();
        gameplay.trainCondition = GameData.GetTrainCondition();
        gameplay.expectedPassengers = GameData.GetExpectedPassengers();
        gameplay.day = GameData.GetDay();
        gameplay.carCount = GameData.CarCount;
        gameplay.interactions = new System.Collections.Generic.List<string>(RailwayRenaissance.UI.Interact.InteractRecord.All).ToArray();
        gameplay.operationsEpisodes = OperationsStory.CaptureCompleted();
        gameplay.operationsChoices = OperationsStory.CaptureChoices();
        gameplay.firstSandCampaignStarted = OperationsStory.FirstSandCampaignStarted;
        gameplay.firstSandResponseSettled = OperationsStory.FirstSandResponseSettled;
        gameplay.sandRival = SandRivalManager.CaptureState();
        if (DayLoopController.HasReport && DayLoopController.LastReport.Day == gameplay.day - 1)
            gameplay.lastDayReport = DayLoopController.LastReport;
        gameplay.storyCrew = CrewManager.GetStoryJoinedIds();
        gameplay.shopDailyLimits = RailwayRenaissance.World.WufengManagementUI.CaptureDailyLimits();

        string json = JsonUtility.ToJson(gameplay);
        PlayerPrefs.SetString("SaveSlot_" + slotIndex, json);
        PlayerPrefs.Save();
    }

    public static bool LoadGameplayData(int slotIndex)
    {
        string json = PlayerPrefs.GetString("SaveSlot_" + slotIndex, "");
        if (string.IsNullOrEmpty(json)) return false;

        GameDataSaveData data;
        try { data = JsonUtility.FromJson<GameDataSaveData>(json); }
        catch (ArgumentException) { return false; }
        if (data == null || data.day < 1) return false;
        GameData.InitializeIfNeeded();
        GameData.RestoreFromSave(data);
        CrewManager.RestoreStoryJoined(data.storyCrew); // slots written before this field existed: nobody has story-joined yet
        RailwayRenaissance.UI.Interact.InteractRecord.Load(data.interactions);     // slots written before this field existed hold none
        return true;
    }
}

[System.Serializable]
public class GameDataSaveData
{
    public int money;
    public int trust;
    public int trainCondition;
    public int expectedPassengers;
    public int day;
    public int carCount = 2;
    public string[] interactions;   // 3D interaction record (what was done and chosen on the train)
    public string[] operationsEpisodes;
    public VNVariableState[] operationsChoices;
    public bool firstSandCampaignStarted;
    public bool firstSandResponseSettled;
    public SandRivalManager.SaveState sandRival;
    public DayLoopController.DayReport lastDayReport;
    public int[] shopDailyLimits;   // WufengManagementUI 的每日限购日期标记
    public string[] storyCrew;      // crew who joined through story episodes (e.g. 李阿姨 after chapter 1 episode 2)
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;

public partial class VNManager : MonoBehaviour
{
    public static VNManager Instance { get; private set; }

    private DialogueBox dialogueBox;
    private BackgroundManager backgroundManager;
    private CharacterSpriteManager characterSpriteManager;
    private VNBacklog vnBacklog;
    private VNSaveSystem saveSystem;
    private VNSaveLoadUI saveLoadUI;
    private FullScreenNews fullScreenNews;
    private JSONParser jsonParser;
    private ScriptData currentScript;
    private string currentScriptName;
    private int currentSceneIndex;
    private int currentDialogueIndex;
    private bool isScriptRunning;
    private VisualElement optionsContainer;
    private VisualElement optionsOverlay;
    private Font gameFont => VNFonts.Game;   // 随「剧情字体」设置实时变化

    // Variable system
    private Dictionary<string, bool> variables = new Dictionary<string, bool>();
    // 本话内每次赋值的前后快照：回顾/进度条跳回时还原变量，改选不残留另一边的标记
    private readonly VNVariableHistory variableHistory = new VNVariableHistory();

    // Auto-play
    private bool isAutoPlay;
    private float autoPlayDelay = 2.0f;
    private Coroutine autoPlayCoroutine;
    private UnityEngine.UIElements.Button autoBtn;
    // 长按空格加速（0.35s 后进入；Shift 仍是跳过式快进）
    private bool spaceHeld;
    private float spaceHoldStart;
    private bool spaceSpeedActive;
    private const float SpaceSpeedThreshold = 0.35f;
    private const float SpaceSpeedInterval = 0.4f;
    private float spaceSpeedNextAt;
    // Shift 倍速模式
    private VisualElement fastFwdBadge;
    private float ffNextAt;
    // 地点/时间标注居中卡片
    private VisualElement locCard;
    private Label locCardText, locCardSub;
    private VisualElement locCardBox;
    private int locCardShowToken;
    private Coroutine locCardHideCo;

    // Confirm dialog
    private VisualElement confirmDialog;
    private VisualElement exitDialog;
    private VisualElement bootScreen;
    private VisualElement cgScreen;
    private bool VN_ReplayInjected;
    private Label bookmarkToast;
    private Coroutine bookmarkToastCoroutine;
    private VisualElement episodeClearOverlay;
    private string pendingEpisodeScript;
    private Coroutine autoAdvanceCoroutine;
    private bool clickedButtonThisFrame; // 按钮点击标记，防止 root BubbleUp 误推进
    private Label musicToast;
    private Coroutine musicToastCoroutine;
    private VNPrologueQuiz prologueQuiz; // 序章跳过答题（Day0 前）

    // Menu bar
    private VisualElement menuBar;

    // UI Document reference
    private UIDocument uiDoc;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        isAutoPlay = PlayerPrefs.GetInt("AutoPlay", 0) == 1;   // 设置页“自动播放模式”

        if (gameObject.name != "OperationsVNManager" && gameObject.name != "WorldBookmarkVNManager")
        {
            foreach (var go in FindObjectsByType<GameObject>(FindObjectsInactive.Exclude))
            {
                if (go != gameObject && go.name == "VN_TestManager")
                    Destroy(go);
                if (go.name == "UIDocument" && go.GetComponent<UIDocument>() != null)
                    Destroy(go);
            }
        }

        jsonParser = new JSONParser();

        if (VNAudioManager.Instance == null)
        {
            var audioObj = new GameObject("VN_AudioManager");
            audioObj.AddComponent<VNAudioManager>();
        }
        // 订阅 BGM 播放事件，显示歌曲名 Toast
        VNAudioManager.Instance.OnBGMStarted += ShowMusicToast;
    }

    private void OnDestroy()
    {
        BookmarkManager.FlushPendingSaves();
        lineVoice?.Clear();
        if (VNAudioManager.Instance != null)
            VNAudioManager.Instance.OnBGMStarted -= ShowMusicToast;
    }

    private void Start()
    {
        SetupGameCursor();
        SetupCanvas();
        if (isAutoPlay) UpdateAutoPlayButtonVisual();
        GameData.ApplyVolume();
        SetupEventSystem();
        if (ReadingInWorld)
        {
            StartCoroutine(ShowWorldReaderNextFrame());
            return;
        }
        // 预热阶段一（文档+锁屏，日志验证安全段）；桌面由 Show 时后台错帧加载
        StartCoroutine(PreloadTabletSoon());

        // 标题界面"继续运营" → 直接显示读档界面，不播序章
        if (PlayerPrefs.GetInt("VN_ShowLoadUI", 0) == 1)
        {
            PlayerPrefs.SetInt("VN_ShowLoadUI", 0);
            PlayerPrefs.Save();
            // 停止标题场景的全局 BGM（DontDestroyOnLoad 的 "BGM" 物体）避免与 VN BGM 重叠
            StopGlobalTitleBGM();
            // 立即隐藏 VN 界面元素，不等下一帧
            HideVnForLoadUI();
            isFromTitleScreenMode = true;
            StartCoroutine(ShowLoadUIDelayed());
            return;
        }

        // 从读档界面选择存档后重载场景 → 自动加载存档
        if (PlayerPrefs.HasKey("VN_LoadSaveSlot"))
        {
            int slot = PlayerPrefs.GetInt("VN_LoadSaveSlot");
            PlayerPrefs.DeleteKey("VN_LoadSaveSlot");
            PlayerPrefs.Save();
            var saveData = saveSystem.LoadGame(slot);
            if (saveData != null)
            {
                LoadFromSave(saveData);
            }
            return;
        }

        // 标题界面自动加载（旧逻辑，保留兼容）
        if (PlayerPrefs.GetInt("VN_AutoLoad", 0) == 1)
        {
            PlayerPrefs.SetInt("VN_AutoLoad", 0);
            PlayerPrefs.Save();
            VNSaveData save = LoadLatestSave();
            if (save != null)
            {
                LoadFromSave(save);
                return;
            }
        }

        // 平板归途·故事回看：跳播指定章节脚本（支持书签跳转——指定场景/对话索引）
        string replay = PlayerPrefs.GetString("VN_ReplayScript", "");
        if (!string.IsNullOrEmpty(replay))
        {
            PlayerPrefs.DeleteKey("VN_ReplayScript");
            bool resumeLiveRun = PlayerPrefs.GetInt(BookmarkManager.ResumeLiveRunKey, 0) == 1;
            PlayerPrefs.DeleteKey(BookmarkManager.ResumeLiveRunKey);
            PlayerPrefs.Save();

            // 书签跳转：若带场景/对话索引，则从该位置开始
            // 「继续观看」是正常进度的续播：照常推进自动书签（否则书签停在续播起点），到第 10 段照常开局；
            // 归途回看/书签跳转才算回看注入
            VN_ReplayInjected = !resumeLiveRun;
            if (PlayerPrefs.HasKey("VN_ReplayScene"))
            {
                int bookmarkScene = PlayerPrefs.GetInt("VN_ReplayScene");
                int bookmarkDialogue = PlayerPrefs.GetInt("VN_ReplayDialogue", 0);
                PlayerPrefs.DeleteKey("VN_ReplayScene");
                PlayerPrefs.DeleteKey("VN_ReplayDialogue");
                PlayerPrefs.Save();
                StartBookmarkScript(replay, bookmarkScene, bookmarkDialogue);
            }
            else
            {
                StartScript(replay);
            }
            return;
        }

        bool newGame = PlayerPrefs.GetInt("VN_NewGame", 0) == 1;
        PlayerPrefs.DeleteKey("VN_NewGame");

        // 强制退出恢复：存在未完成的自动书签，且非读档/继续运营/回看进入 → 提示继续观看
        bool isLoadFlow = PlayerPrefs.GetInt("VN_AutoLoad", 0) == 1 || PlayerPrefs.GetInt("VN_ShowLoadUI", 0) == 1 ||
            !string.IsNullOrEmpty(PlayerPrefs.GetString("VN_ReplayScript", "")) || PlayerPrefs.HasKey("VN_LoadSaveSlot");
        var incomplete = BookmarkManager.FindIncompleteAuto();
        if (incomplete != null && !isLoadFlow && !newGame)
        {
            pendingResumeBookmark = incomplete;
            ShowResumePrompt(incomplete);
            return; // 等待玩家选择
        }

        if (!newGame && PlayerPrefs.GetInt("ArchiveScene_prologue_10_transition", 0) == 1 &&
            VNSaveSystem.LoadGameplayData(DayLoopController.AutoSaveSlot))
        {
            OpenOperationsWorld(false);
            return;
        }

        StartScript("prologue_01_news");
    }


    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) BookmarkManager.FlushPendingSaves();
        else if (LoginManager.cursorTexture != null)
            UnityEngine.Cursor.SetCursor(LoginManager.cursorTexture, Vector2.zero, UnityEngine.CursorMode.ForceSoftware);
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        if (isScriptRunning && currentScript != null && !VN_ReplayInjected)
            AutoBookmarkTrack();
        BookmarkManager.FlushPendingSaves();
    }


    public void StartScript(string scriptName)
    {
        StartScriptInternal(scriptName, false);
    }

    private void StartScriptInternal(string scriptName, bool preserveVariables)
    {
        if (string.IsNullOrEmpty(scriptName)) return;
        if (jsonParser == null)
        {
            Debug.LogError("[VN] jsonParser is null — cannot start " + scriptName);
            return;
        }
        ClearJumpUndo();
        currentScript = jsonParser.LoadScript(scriptName);
        if (currentScript == null) { Debug.LogError("Failed to load: " + scriptName); return; }
        currentScriptName = scriptName;
        currentSceneIndex = 0;
        currentDialogueIndex = 0;
        RebuildProgressCache();
        ResetProgressShown();
        RefreshBookmarkMarks();
        isScriptRunning = true;

        // 剧情收集解锁绑定：进入序章脚本时解锁对应 CG/角色/列车
        StoryArchiveProgress.AutoUnlock(scriptName);

        vnBacklog?.Clear();
        characterSpriteManager?.ClearAll();
        characterSpriteManager?.TrimCacheIfNeeded();
        if (!preserveVariables) variables.Clear();
        variableHistory.Clear();

        if (currentScript.scenes.Length > 0)
        {
            var firstScene = currentScript.scenes[0];
            if (!string.IsNullOrEmpty(firstScene.bg))
                backgroundManager?.SetBackgroundImmediate(firstScene.bg);
            if (!string.IsNullOrEmpty(firstScene.bgm))
                VNAudioManager.Instance?.PlayBGM(firstScene.bgm);
        }

        // 序章首次：先全屏 Logo+制作信息（非 VN 对话），再进话标题卡
        if (scriptName == "prologue_01_news" && !openingLogoShown)
        {
            openingLogoShown = true;
            ShowOpeningLogo(() => ShowEpisodeTitleCard(scriptName, () => ShowCurrentDialogue()));
        }
        else
        {
            ShowEpisodeTitleCard(scriptName, () => ShowCurrentDialogue());
        }

        // 仅当自然流程已完成 prologue_01 或已通过答题时才确认 Day0 闸门
        if (scriptName == "prologue_02_day0" && PlayerPrefs.GetInt("ArchiveScene_prologue_01_news", 0) == 1)
        {
            if (PlayerPrefs.GetInt("VN_Got0721", 0) != 1)
            {
                PlayerPrefs.SetInt("VN_Got0721", 1);
                PlayerPrefs.Save();
            }
        }
    }


    public void NextDialogue()
    {
        if (!isScriptRunning || currentScript == null) return;
        dialogueBox?.HideContinueIndicator();
        currentDialogueIndex++;

        if (currentSceneIndex >= currentScript.scenes.Length) { EndScript(); return; }

        var scene = currentScript.scenes[currentSceneIndex];
        if (currentDialogueIndex >= scene.d.Length)
        {
            if (scene.endScript) { EndScript(); return; }
            currentSceneIndex++;
            currentDialogueIndex = 0;
            if (currentSceneIndex >= currentScript.scenes.Length) { EndScript(); return; }

            var newScene = currentScript.scenes[currentSceneIndex];
            if (!string.IsNullOrEmpty(newScene.bg))
            {
                var transType = ParseTransition(newScene.transition);
                backgroundManager?.SetBackground(newScene.bg, transType);
            }
            if (!string.IsNullOrEmpty(newScene.bgm))
                VNAudioManager.Instance?.PlayBGM(newScene.bgm, 1.0f, false); // 顺序推进：受 1800 字最短驻留闸门约束

            characterSpriteManager?.ClearAll();
        }

        // 自动书签推进：记录当前位置（仅正常播放入口，非跳转）
        if (!string.IsNullOrEmpty(currentScriptName) && VN_ReplayInjected == false)
            AutoBookmarkTrack();
        ShowCurrentDialogue();
    }


    private void ShowCurrentDialogue()
    {
        if (currentScript == null || currentSceneIndex >= currentScript.scenes.Length) return;
        if (characterSpriteManager != null)
        {
            characterSpriteManager.SuiyueJourneyActive = currentScript.id == "prologue_03_journey";
            characterSpriteManager.SuiyueHasTablet = VNPortraitStoryStage.SuiyueHasTablet(currentScript, currentSceneIndex, currentDialogueIndex);
        }
        var scene = currentScript.scenes[currentSceneIndex];
        // 通话条：按场景 phone 字段开关
        if (dialogueBox != null)
        {
            if (string.IsNullOrEmpty(scene.phone))
                dialogueBox.SetPhoneCall("__off__");
            else
                dialogueBox.SetPhoneCall(scene.phone == "1" || scene.phone == "true" ? "" : scene.phone);
        }
        if (currentDialogueIndex >= scene.d.Length) return;
        var entry = scene.d[currentDialogueIndex];

        ResetLineVoice();
        dialogueBox?.SetStoryRoute(currentScriptName);
        // 底部剧情进度条：当前句/全本句数（所有推进路径都汇聚到这里，单点刷新）
        UpdateProgress();

        // 切换对话时始终隐藏 boot screen，boot 类型会在下面重新显示；CG 同理（cg 句会重新显示）
        HideBootScreen();
        HideCgScreen();
        HideLocationCard();

        // Check condition - skip this entry if condition not met
        if (!EvaluateCondition(entry.condition))
        {
            NextDialogue();
            return;
        }

        // Apply setValue when entering this dialogue
        ApplySetValueTracked(entry.setValue);

        // 作者在条目上显式指定的换曲（如“岁月放歌”的玩笑段）：无视场景级最短驻留闸门
        if (!string.IsNullOrEmpty(entry.bgm))
            VNAudioManager.Instance?.PlayBGM(entry.bgm, 1.0f, true);

        // 空旁白（标题卡占位行）：不弹对话框，直接下一条
        if (entry.t != "c" && (entry.t == "n" || string.IsNullOrEmpty(entry.s)) && string.IsNullOrWhiteSpace(entry.text))
        {
            NextDialogue();
            return;
        }

        // BGM 最短驻留闸门：每显示一句上报字数（VNAudioManager 累计，1800 字后补播挂起的换曲）
        if (!string.IsNullOrEmpty(entry.text))
            VNAudioManager.Instance?.ReportChars(entry.text.Length);

        if (entry.t == "c")
        {
            ShowOptions(entry.opts, LocalizeLine(entry).PrimaryText);
        }
        else if (entry.t == "scroll")
        {
            // 全屏滚动新闻模式
            dialogueBox?.Hide();
            HideOptions();
            if (menuBar != null) menuBar.style.display = DisplayStyle.None;
            fullScreenNews?.Show(LocalizeLine(entry).PrimaryText, scene.bg == "news_broadcast");
            vnBacklog?.AddEntry(entry.s, entry.text, currentSceneIndex, currentDialogueIndex);
        }
        else if (entry.t == "boot")
        {
            // 系统启动画面——居中科技感显示
            dialogueBox?.Hide();
            HideOptions();
            if (menuBar != null) menuBar.style.display = DisplayStyle.None;
            ShowBootScreen(LocalizeLine(entry).PrimaryText, entry.s);
            vnBacklog?.AddEntry(entry.s, entry.text, currentSceneIndex, currentDialogueIndex);
            return; // 不显示常规对话，由BootScreen处理点击
        }
        else if (entry.t == "cg")
        {
            // CG 插画——size="full"全屏展示 / size="small"居中小插画; text=Resources/cg/ 下的图片名
            dialogueBox?.Hide();
            HideOptions();
            if (menuBar != null) menuBar.style.display = DisplayStyle.None;
            bool isSmall = entry.size == "small";
            ShowCgScreen(entry.text, isSmall);
            if (worldBookmark == null) StoryArchiveProgress.UnlockCG(entry.text);
            vnBacklog?.AddEntry(entry.s, entry.text, currentSceneIndex, currentDialogueIndex);
            return;
        }
        else if (entry.t == "special")
        {
            // 特殊游戏操作指令
            HandleSpecialCommand(entry.text);
        }
        else if (entry.t == "loc")
        {
            // 时间/地点标注：居中卡片显示，不用对话框；点击/空格照常推进
            vnBacklog?.AddEntry(entry.s, entry.text, currentSceneIndex, currentDialogueIndex);
            characterSpriteManager?.ClearAll();   // 日期地点卡是独立的"章节过场"，不留上一幕的立绘在后面
            if (progressSeeking) return; // 拖动扫过：不弹卡不切界面（松手后由 RefreshAfterSeek 补显示）
            dialogueBox?.Hide();
            HideOptions();
            ShowLocationCard(LocalizeLine(entry).PrimaryText);
        }
        else
        {
            HideOptions();
            // 说话者显示名：主角替换为别名（如果设置了）
            var displaySpeaker = ResolveSpeakerName(entry.s);
            dialogueBox?.ShowDialogue(displaySpeaker, entry.text, entry.textJa, LocalizeLine(entry));
            BindLineVoice(entry);

            bool isNarration = entry.t == "n" || string.IsNullOrEmpty(entry.s);
            if (isNarration)
            {
                // 旁白不显示立绘
                characterSpriteManager?.ClearAll();
            }
            else
            {
                // 条目级chars/e优先，回退到场景级默认值
                var entryChars = entry.chars != null && entry.chars.Length > 0 ? entry.chars : scene.chars;
                var entryEmotion = !string.IsNullOrEmpty(entry.e) ? entry.e : scene.e;
                if (entryChars != null && entryChars.Length > 0)
                    characterSpriteManager?.UpdateDisplay(entryChars, entryEmotion, entry.s, entry.reactions);
            }

            vnBacklog?.AddEntry(displaySpeaker, entry.text, currentSceneIndex, currentDialogueIndex);
        }
    }


    private void SelectOption(OptionData option)
    {
        if (!OperationsStory.CanSelect(operationsEpisode, option)) return;
        if (option == null || currentScript?.scenes == null || option.next < 0 ||
            option.next >= currentScript.scenes.Length || option.nextDialogue < 0 ||
            option.nextDialogue >= (currentScript.scenes[option.next].d?.Length ?? 0))
        {
            Debug.LogError("[VN] Invalid option destination; selection was not applied.");
            return;
        }
        ApplyChoice(option);
        HideOptions();
        bool sceneChanged = currentSceneIndex != option.next;
        currentSceneIndex = option.next;
        currentDialogueIndex = option.nextDialogue;
        if (sceneChanged)
        {
            var destination = currentScript.scenes[currentSceneIndex];
            if (!string.IsNullOrEmpty(destination.bg))
                backgroundManager?.SetBackground(destination.bg, ParseTransition(destination.transition));
            if (!string.IsNullOrEmpty(destination.bgm))
                VNAudioManager.Instance?.PlayBGM(destination.bgm, 1.0f, false);
            characterSpriteManager?.ClearAll();
        }
        ResetProgressShown();
        ShowCurrentDialogue();
        if (isScriptRunning && currentScript != null && !VN_ReplayInjected) AutoBookmarkTrack();
    }


    private void EndScript()
    {
        if (ReadingInWorld)
        {
            FinishOperationsEpisode(true);
            return;
        }
        ClearJumpUndo();
        ResetLineVoice();
        StoryArchiveProgress.CompleteEpisode(currentScriptName);
        // 剧情入职（如李阿姨第一章第 2 集转正）：只算正常进度，回看不动经营名单
        if (!VN_ReplayInjected) CrewManager.OnStoryEpisodeCompleted(currentScriptName);
        StopAutoPlay();
        isScriptRunning = false;
        dialogueBox?.SetPhoneCall("__off__");

        // 话完成：销毁当前话的自动书签（从头回看不需书签）
        if (!string.IsNullOrEmpty(currentScriptName))
            BookmarkManager.ClearAutoBookmark(currentScriptName);
        BookmarkManager.FlushPendingSaves();

        // 检查是否有下一个剧本需要自动加载（序章链）
        if (currentScript != null && !string.IsNullOrEmpty(currentScript.nextScript))
        {
            string next = currentScript.nextScript;
            string curName = currentScriptName;
            currentScript = null;
            currentScriptName = null;
            // 话完成：剧情中不弹重奖励窗，直接节过渡（解锁静默入档）
            var newUnlocks = StoryArchiveProgress.TakePendingUnlocks();
            _ = newUnlocks; // 已入库，不在剧情中打断
            ShowEpisodeClear(curName, next);
            return;
        }

        currentScript = null;
        currentScriptName = null;
        HideOptions();
        vnBacklog?.Clear();
        variables.Clear();
        saveLoadUI?.ClosePanel();
        dialogueBox?.Hide();
        characterSpriteManager?.ClearAll();
        VNAudioManager.Instance?.StopBGM();
    }


    // Variable system methods
    public void SetVariable(string name, bool value)
    {
        variables[name] = value;
    }

    public bool GetVariable(string name)
    {
        if (variables.TryGetValue(name, out bool val)) return val;
        // Old saves used driving-strategy names for this dialogue-only choice.
        if (name == "first_run_briefing_vehicle")
            return variables.TryGetValue("first_run_conservative", out val) && val;
        if (name == "first_run_briefing_return")
            return variables.TryGetValue("first_run_aggressive", out val) && val;
        return false;
    }

    public void ClearVariables()
    {
        variables.Clear();
    }

    public VNVariableState[] CaptureVariableState()
    {
        var snapshot = new List<VNVariableState>();
        foreach (var item in variables)
            snapshot.Add(new VNVariableState { name = item.Key, value = item.Value });
        return snapshot.ToArray();
    }

    private void RestoreVariableState(VNVariableState[] snapshot)
    {
        variables.Clear();
        if (snapshot == null) return;
        foreach (var item in snapshot)
            if (item != null && !string.IsNullOrEmpty(item.name)) variables[item.name] = item.value;
    }

    private bool EvaluateCondition(string condition)
    {
        if (string.IsNullOrEmpty(condition)) return true;
        condition = condition.Trim();

        if (condition.StartsWith("!"))
        {
            string varName = condition.Substring(1).Trim();
            return !GetVariable(varName);
        }

        return GetVariable(condition);
    }

    private void ApplySetValue(string setValue)
    {
        if (string.IsNullOrEmpty(setValue)) return;
        foreach (string assignment in setValue.Split(','))
        {
            var parts = assignment.Split('=');
            if (parts.Length != 2) continue;
            string varName = parts[0].Trim();
            string valStr = parts[1].Trim();
            if (string.IsNullOrEmpty(varName)) continue;
            if (valStr == "true" || valStr == "1")
            {
                SetVariable(varName, true);
                continue;
            }
            if (valStr == "false" || valStr == "0")
            {
                SetVariable(varName, false);
                continue;
            }
            // 字符串值：注册 varName_value flag，条件写 condition="varName_value"
            SetVariable(varName + "_" + valStr.ToLower(), true);
        }
    }

    /// <summary>赋值并记入本话变量历史（跳回时据此还原）。</summary>
    private void ApplySetValueTracked(string setValue)
    {
        if (string.IsNullOrEmpty(setValue)) return;
        var before = new Dictionary<string, bool>(variables);
        ApplySetValue(setValue);
        variableHistory.Record(currentSceneIndex, currentDialogueIndex, before, variables);
    }

    /// <summary>选项赋值：先撤掉同一组其余选项设过的标记，再应用所选项（改选不留两边标记）。</summary>
    private void ApplyChoice(OptionData option)
    {
        var before = new Dictionary<string, bool>(variables);
        var scenes = currentScript?.scenes;
        var choiceEntry = scenes != null && currentSceneIndex >= 0 && currentSceneIndex < scenes.Length &&
            scenes[currentSceneIndex]?.d != null && currentDialogueIndex >= 0 && currentDialogueIndex < scenes[currentSceneIndex].d.Length
            ? scenes[currentSceneIndex].d[currentDialogueIndex] : null;
        if (choiceEntry?.opts != null)
        {
            int chosen = System.Array.IndexOf(choiceEntry.opts, option);
            if (chosen >= 0)
            {
                var setValues = new List<string>();
                foreach (var o in choiceEntry.opts) setValues.Add(o?.setValue);
                foreach (var flag in VNChoiceFlags.SiblingFlagsToClear(setValues, chosen)) variables.Remove(flag);
            }
        }
        ApplySetValue(option.setValue);
        variableHistory.Record(currentSceneIndex, currentDialogueIndex, before, variables);
    }

    /// <summary>跳转到某句时还原该句之前的变量（无记录则保持现状）。</summary>
    private void RestoreVariablesAt(int sceneIndex, int dialogueIndex)
    {
        if (!variableHistory.StateAt(sceneIndex, dialogueIndex, out var state)) return;
        variables.Clear();
        foreach (var kv in state) variables[kv.Key] = kv.Value;
    }

    private TransitionType ParseTransition(string transition)
    {
        if (string.IsNullOrEmpty(transition)) return TransitionType.Fade;
        switch (transition.ToLower())
        {
            case "slideleft": return TransitionType.SlideLeft;
            case "slideright": return TransitionType.SlideRight;
            case "none": return TransitionType.None;
            case "fade":
            default: return TransitionType.Fade;
        }
    }

    /// <summary>主角说话者显示为别名（若设置了表字）。</summary>
    private string ResolveSpeakerName(string speaker)
    {
        // 名字输入已移除，直接使用JSON中的名字
        return speaker;
    }

    /// <summary>处理特殊游戏操作指令（t:"special"）。</summary>
    private void HandleSpecialCommand(string command)
    {
        switch (command)
        {
            case "TRANSITION_TO_GAMEPLAY":
                TransitionToGameplay();
                break;
            case "TABLET_SETUP":
                if (worldBookmark != null) NextDialogue();
                else ShowTabletSetup();
                break;
            default:
                Debug.LogWarning("[VN] Unknown special command: " + command);
                NextDialogue();
                break;
        }
    }


    /// <summary>VN→经营场景过渡：构建 VNExitData 并切换场景。</summary>
    private void TransitionToGameplay()
    {
        if (worldBookmark != null)
        {
            FinishOperationsEpisode(false);
            return;
        }
        StoryArchiveProgress.CompleteEpisode(currentScriptName);
        if (VN_ReplayInjected)
        {
            ReturnToTitle();
            return;
        }
        StopAutoPlay();
        isScriptRunning = false;

        // 归途回看第 10 段：本局经营已开局，只回到归途，不再写入开局数据（否则经营日回到第 1 天、资金回到开局值，
        // 下一次过日自动存档还会把这份重置写进存档）
        if (!PrologueReplayPolicy.ShouldApplyExitData(VN_ReplayInjected, GameData.PrologueSettled))
        {
            Debug.Log("[VN] TransitionToGameplay: replay of " + currentScriptName + " ended, gameplay state kept");
            CleanupForTablet();
            StoryReplayService.OpenLibrary();
            return;
        }

        VNExitData exitData = new VNExitData();

        // 基础数据
        // 起始资金取新游戏所选难度；信任/车况留 0 交给创世核种子（初值铁律：正常开局禁止固定数值）。
        // 剧情若要奖惩，应在种子值上加减，而不是写死。
        exitData.startMoney = GameConfig.Load().startMoney;
        exitData.startTrust = 0;
        exitData.startTrainCondition = 0;
        exitData.difficulty = GameConfig.Load().difficulty;
        exitData.playerAlias = GameConfig.Load().PlayerDisplayName;

        // 员工数据（序章结束时在岗的正式职工，对齐《先民人事系统》v3.0 八级工体系）。
        // 李阿姨（李秀兰）序章里只是在站台义务帮忙，第一章第 2 集才转正，见 StoryCrewSchedule。
        exitData.crew = new CrewData[]
        {
            new CrewData { id = "laochen",     name = "老陈",   role = "driver",     skillLevel = 70, fatigue = 0f,   specialty = "safety" },     // 特级司机 (7级)
            new CrewData { id = "zhanggong",   name = "张工",   role = "mechanic",   skillLevel = 70, fatigue = 0.2f, specialty = "repair" },     // 特级技师 (7级)
            new CrewData { id = "zhaoshifu",   name = "赵师傅", role = "dispatcher", skillLevel = 60, fatigue = 0.1f, specialty = "management" }, // 高级工务/调度 (6级)
            new CrewData { id = "akari",       name = "浅川灯里", role = "attendant", skillLevel = 15, fatigue = 0f,   specialty = "learning" }    // 见习调度/乘务 (1级)
        };

        // 完成标记与解锁区域
        exitData.completedFlags = new string[] { "prologue_complete" };
        exitData.unlockedRegions = new string[] { "wufeng_mine" };

        // 原地承接过渡数据，直接进入「巡线」俯视角探索主场景（旧 StationSlice_V1 仅作 fallback）
        try
        {
            GameData.InitializeIfNeeded();
            GameData.ApplyVNExitData(exitData);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[VN] ApplyVNExitData failed, fallback to legacy scene: " + ex);
            PlayerPrefs.SetString("VNExitData", JsonUtility.ToJson(exitData));
            PlayerPrefs.Save();
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("StationSlice_V1");
            return;
        }

        BookmarkManager.ClearAutoBookmark(currentScriptName);
        DayLoopController.SaveOperations();
        bool letFinish = currentScriptName == "prologue_10_transition"
            && VNAudioManager.Instance != null
            && VNAudioManager.Instance.IsCurrentVocalBgm;
        OpenOperationsWorld(letFinish);
    }

    private void OpenOperationsWorld(bool letFinish)
    {
        bool open3D = RailwayRenaissance.Cab.AtoLineLauncher.Available;
        CleanupForTablet(letFinish);
        GameMainUI.OpenTabletApp(open3D ? "驾驶台" : "巡线");
    }

}

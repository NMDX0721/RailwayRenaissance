using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;

public partial class VNManager
{
    /// <summary>除 Shift 外是否还有其他按键按住——纯 Shift 倍速时徽标置顶用。</summary>
    private static readonly KeyCode[] _otherKeyScan =
    {
        KeyCode.Space, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape, KeyCode.Tab,
        KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow,
        KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt,
        KeyCode.LeftWindows, KeyCode.RightWindows,
        KeyCode.Backspace, KeyCode.Delete,
    };

    /// <summary>Win 键按住（Win+S 等系统组合）——禁用 Shift 倍速用。</summary>
    private static bool WinHeld() =>
        LegacyInputAdapter.GetKey(KeyCode.LeftWindows) || LegacyInputAdapter.GetKey(KeyCode.RightWindows);

    private static bool AnyOtherHeldKey()
    {
        for (int i = 0; i < _otherKeyScan.Length; i++)
            if (LegacyInputAdapter.GetKey(_otherKeyScan[i])) return true;
        // 字母/数字：防 Shift+字母类快捷键被误判为纯 Shift
        for (int k = (int)KeyCode.A; k <= (int)KeyCode.Z; k++)
            if (LegacyInputAdapter.GetKey((KeyCode)k)) return true;
        for (int k = (int)KeyCode.Alpha0; k <= (int)KeyCode.Alpha9; k++)
            if (LegacyInputAdapter.GetKey((KeyCode)k)) return true;
        return false;
    }


    /// <summary>Backlog/面板关闭同帧点击：吞掉下一次 root 推进。</summary>
    public void SuppressNextAdvance()
    {
        clickedButtonThisFrame = true;
        lastAdvanceTime = Time.unscaledTime;
    }


    /// <summary>分镜强制播放中（开场/话标题卡）：输入一律屏蔽——所有拦截点统一走此判断。</summary>
    private bool IsCinematicBlocking() => openingLogoActive || episodeCardActive;

    private void Update()
    {
        if (uiDoc == null || uiDoc.rootVisualElement.style.display == DisplayStyle.None) return;
        UpdateReadingPresentation();
        clickedButtonThisFrame = false; // 每帧重置按钮标记

        // 应用失焦（如 Win+S 截图、切窗口）时不处理键鼠，避免 Shift 被系统快捷键误触发倍速
        if (!Application.isFocused || GameMainUI.VnTipsBlockStory)
        {
            spaceHeld = false;
            spaceSpeedActive = false;
            ffNextAt = 0f;
            if (fastFwdBadge != null) fastFwdBadge.style.display = DisplayStyle.None;
            return;
        }

        // 面板关闭时恢复菜单栏（放在各 return 之前：开场/Win/新闻等提前返回后也保证自愈）
        if (menuBar != null && menuBar.style.display == DisplayStyle.None && !uiHidden && !isFromTitleScreenMode)
        {
            bool anyPanelOpen = (vnBacklog != null && vnBacklog.IsOpen) ||
                                (saveLoadUI != null && saveLoadUI.IsOpen) ||
                                (prologueQuiz != null && prologueQuiz.IsOpen) ||
                                (confirmDialog != null && confirmDialog.style.display == DisplayStyle.Flex) ||
                                (exitDialog != null && exitDialog.style.display == DisplayStyle.Flex) ||
                                tabletSetupOpen;
            if (!anyPanelOpen)
                menuBar.style.display = DisplayStyle.Flex;
        }
        // 回顾打开时无论从哪条路径进入，Auto/Menu 都不应盖在回顾页上
        else if (menuBar != null && menuBar.style.display == DisplayStyle.Flex && vnBacklog != null && vnBacklog.IsOpen)
            menuBar.style.display = DisplayStyle.None;

        // 开场/话标题卡分镜强制播放：期间屏蔽一切输入（点击/按键均不跳过，播完自动进入）
        if (IsCinematicBlocking())
        {
            return;
        }

        // Win 键（Win+S 截图等系统组合）按住期间：禁用 Shift 倍速，防止系统快捷键误触
        if (WinHeld())
        {
            if (fastFwdBadge != null) fastFwdBadge.style.display = DisplayStyle.None;
            ffNextAt = 0f;
            return;
        }

        // Ctrl+Z：撤销最近一次跳转（进度条/回顾），窗口期内与右下角弹窗同效
        if (LegacyInputAdapter.GetKeyDown(KeyCode.Z) &&
            (LegacyInputAdapter.GetKey(KeyCode.LeftControl) || LegacyInputAdapter.GetKey(KeyCode.RightControl)))
        {
            if (UndoJump()) return;
        }

        // 右键：隐藏/恢复全部 VN UI（背景保留），隐藏状态下点击仍可推进
        if (LegacyInputAdapter.GetMouseButtonDown(1))
        {
            if (uiHidden)
                RestoreVNUI();
            else if (!OverlayOpen() && !(fullScreenNews != null && fullScreenNews.IsActive))
                HideVNUI();      // not from under a page or dialog that is open over it
            return;
        }

        // ESC：全屏新闻时关闭新闻，其余按面板优先级处理
        if (LegacyInputAdapter.GetKeyDown(KeyCode.Escape) || KeyBindings.IsDown(KeyBindings.Action.OpenMenu))
        {
            if (fullScreenNews != null && fullScreenNews.IsActive)
            {
                fullScreenNews.Close();
                return;
            }
            if (confirmDialog != null && confirmDialog.style.display == DisplayStyle.Flex)
            {
                confirmDialog.style.display = DisplayStyle.None;
                return;
            }
            if (exitDialog != null && exitDialog.style.display == DisplayStyle.Flex)
            {
                exitDialog.style.display = DisplayStyle.None;
                return;
            }
            if (prologueQuiz != null && prologueQuiz.IsOpen)
            {
                // 答题中 ESC = 放弃跳过（不通过）
                prologueQuiz.CancelFromOutside();
                return;
            }
            if (vnBacklog != null && vnBacklog.IsOpen)
            {
                vnBacklog.ToggleBacklog();
                SuppressNextAdvance();
                return;
            }
            if (saveLoadUI != null && saveLoadUI.IsOpen)
            {
                saveLoadUI.ClosePanel();
                // 读档界面按下ESC：直接返回平板桌面
                if (isFromTitleScreenMode)
                {
                    isFromTitleScreenMode = false;
                    ReturnToTitle();
                }
                return;
            }
            // ESC 默认 = 退出确认（跳过走菜单「跳过」按钮）
            ShowExitDialog();
            return;
        }

        // 全屏新闻显示时忽略其他输入
        if (fullScreenNews != null && fullScreenNews.IsActive) return;

        if (!isScriptRunning) return;

        // F5：切换Auto模式
        if (LegacyInputAdapter.GetKeyDown(KeyCode.F5) || KeyBindings.IsDown(KeyBindings.Action.ToggleAuto))
        {
            ToggleAutoPlay();
            return;
        }

        // Shift+→：快进下一句（快退已按需求移除）
        bool shiftHeld = LegacyInputAdapter.GetKey(KeyCode.LeftShift) || LegacyInputAdapter.GetKey(KeyCode.RightShift);
        // 平板激活向导等面板打开时，Shift+→ 不得推进背后的剧情（向导输入框里 Shift+方向键选字也会触发）
        if (shiftHeld && !AdvanceBlockedByPanels())
        {
            if (LegacyInputAdapter.GetKeyDown(KeyCode.RightArrow) || KeyBindings.IsDown(KeyBindings.Action.SkipForward))
            {
                NextDialogue();
                return;
            }
        }

        // Shift 倍速模式：打字加速由 TypewriterEffect 负责，这里做句间自动快进 + 倍速标
        bool ffActive = shiftHeld && !AdvanceBlockedByPanels() &&
                        !(fullScreenNews != null && fullScreenNews.IsActive);
        if (fastFwdBadge != null)
        {
            fastFwdBadge.style.display = ffActive ? DisplayStyle.Flex : DisplayStyle.None;
            if (ffActive)
            {
                // 纯 Shift（只按住 Shift、无其他键同时按下）：徽标移到屏幕顶部中央；
                // Shift+其他键（如 Shift+→ 快进）保持右上原位
                if (!AnyOtherHeldKey())
                {
                    fastFwdBadge.style.top = 10;
                    fastFwdBadge.style.right = StyleKeyword.Auto;
                    fastFwdBadge.style.left = new Length(50f, LengthUnit.Percent);
                    fastFwdBadge.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), 0f);
                }
                else
                {
                    fastFwdBadge.style.top = 112;
                    fastFwdBadge.style.left = StyleKeyword.Auto;
                    fastFwdBadge.style.right = 10;
                    fastFwdBadge.style.translate = new Translate(0f, 0f);
                }
            }
        }
        if (ffActive)
        {
            bool typing = dialogueBox != null && dialogueBox.IsTyping();
            if (!typing && Time.unscaledTime >= ffNextAt)
            {
                NextDialogue();
                ffNextAt = Time.unscaledTime + 0.15f;
            }
        }
        else
        {
            ffNextAt = 0f;
        }

        // 鼠标推进已迁移到 OnRootPointerDown（UI Toolkit 事件驱动，帧序安全）。
        // 键盘：空格短按推进 / 长按加速；Shift+方向 = 快进/回退（上方已处理）
        bool spaceDown = LegacyInputAdapter.GetKey(KeyCode.Space)
            || (!AndroidGamepadRuntime.VirtualCursorOwnsSouthButton && UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonSouth.isPressed);
        if (spaceDown && !spaceHeld)
        {
            spaceHeld = true;
            spaceHoldStart = Time.unscaledTime;
            spaceSpeedActive = false;
            spaceSpeedNextAt = 0f;
            if (!AdvanceBlockedByPanels())
            {
                StopAutoPlay();
                if (dialogueBox != null && dialogueBox.IsTyping())
                    dialogueBox.SkipTyping();
                else
                    NextDialogue();
            }
        }
        else if (spaceDown && spaceHeld && !spaceSpeedActive &&
                 Time.unscaledTime - spaceHoldStart >= SpaceSpeedThreshold)
        {
            spaceSpeedActive = true;
            spaceSpeedNextAt = Time.unscaledTime; // 到点立即推进，不留空窗
        }
        if (!spaceDown && spaceHeld)
        {
            spaceHeld = false;
            spaceSpeedActive = false;
        }
        if (spaceSpeedActive && isScriptRunning && Time.unscaledTime >= spaceSpeedNextAt)
        {
            if (!AdvanceBlockedByPanels())
            {
                if (dialogueBox != null && dialogueBox.IsTyping())
                {
                    dialogueBox.SkipTyping();
                    // skip 后短停顿就推进——消掉「句子显示完干等一拍」的顿挫
                    spaceSpeedNextAt = Time.unscaledTime + 0.12f;
                }
                else
                {
                    NextDialogue();
                    spaceSpeedNextAt = Time.unscaledTime + SpaceSpeedInterval;
                }
            }
        }
    }

    private bool AdvanceBlockedByPanels()
    {
        if (GameMainUI.VnTipsBlockStory) return true;
        if (IsCinematicBlocking()) return true; // 分镜强制播放：空格/长按/点击不可穿透
        if (optionsContainer != null && optionsContainer.style.display == DisplayStyle.Flex) return true;
        return OverlayOpen();
    }

    // a page or dialog that lies over the story (the choice list is part of it)
    private bool OverlayOpen()
    {
        if (GameMainUI.VnTipsBlockStory) return true;
        if (tabletSetupOpen) return true;       // 平板激活向导打开时，键盘/点击不得推进剧情
        if (confirmDialog != null && confirmDialog.style.display == DisplayStyle.Flex) return true;
        if (exitDialog != null && exitDialog.style.display == DisplayStyle.Flex) return true;
        if (resumeDialog != null && resumeDialog.style.display == DisplayStyle.Flex) return true;
        if (vnBacklog != null && vnBacklog.IsOpen) return true;
        if (saveLoadUI != null && saveLoadUI.IsOpen) return true;
        if (prologueQuiz != null && prologueQuiz.IsOpen) return true;
        return false;
    }

    /// <summary>
    /// 鼠标推进唯一入口（事件 Bubble 阶段：按钮自身 handler 先执行并 StopImmediatePropagation，
    /// 因此只有"空白区域点击"才会 Bubble 到这里。彻底消除命中链误判）。
    /// </summary>
    private float lastAdvanceTime;
    private const float AdvanceCooldown = 0.15f; // 防抖间隔（秒）

    private void OnRootClick(ClickEvent evt)
    {
        if (evt.button != 0 || GameMainUI.VnTipsBlockStory) return; // 仅左键，百科期间不穿透

        // 开场/话标题卡分镜强制播放：左键点击冒泡到这里也不推进
        if (IsCinematicBlocking()) return;
        if (tabletSetupOpen) return;

        // 防抖：避免快速双击导致打字机被跳过
        if (Time.unscaledTime - lastAdvanceTime < AdvanceCooldown) return;

        // 按钮已先处理并设了标记 → 检查标记跳过
        if (clickedButtonThisFrame)
        {
            clickedButtonThisFrame = false;
            return;
        }

        // 菜单展开时点击空白：仅收起菜单，不推进对话
        if (menuExpanded)
        {
            CloseMenuExpanded();
            return;
        }

        // UI 隐藏状态下（右键隐藏）点击推进
        if (uiHidden)
        {
            AdvanceOnClick();
            return;
        }
        if (confirmDialog != null && confirmDialog.style.display == DisplayStyle.Flex) return;
        if (exitDialog != null && exitDialog.style.display == DisplayStyle.Flex) return;
        if (optionsContainer != null && optionsContainer.style.display == DisplayStyle.Flex) return;
        if (vnBacklog != null && vnBacklog.IsOpen) return;
        if (saveLoadUI != null && saveLoadUI.IsOpen) return;
        if (prologueQuiz != null && prologueQuiz.IsOpen) return;
        if (fullScreenNews != null && fullScreenNews.IsActive) return;
        if (resumeDialog != null && resumeDialog.style.display == DisplayStyle.Flex) return;

        AdvanceOnClick();
    }

    private void AdvanceOnClick()
    {
        // Touch-only devices must retain a way to advance even with an old desktop preference.
        if (!Application.isMobilePlatform && PlayerPrefs.GetInt("ClickAdvance", 1) == 0) return;
        lastAdvanceTime = Time.unscaledTime;
        StopAutoPlay();
        if (dialogueBox != null && dialogueBox.IsTyping())
            dialogueBox.SkipTyping();
        else
            NextDialogue();
    }

    /// <summary>实时 Pick 检测指针是否在任意交互 UI（按钮/菜单/面板）上方。</summary>
    private bool IsPointerOverAnyUI()
    {
        if (uiDoc == null) return false;
        var panel = uiDoc.rootVisualElement.panel;
        if (panel == null) return false;
        var local = RuntimePanelUtils.ScreenToPanel(panel, LegacyInputAdapter.MousePosition);
        var picked = panel.Pick(local);
        while (picked != null)
        {
            if (picked is UnityEngine.UIElements.Button) return true;
            if (picked == menuBar || picked == menuExpandedContainer) return true;
            picked = picked.parent;
        }
        return false;
    }


    // Auto-play
    private void ToggleAutoPlay()
    {
        isAutoPlay = !isAutoPlay;
        UpdateAutoPlayButtonVisual();

        if (isAutoPlay)
        {
            // 当前句已播完且无选项/面板挡着 → 立刻跳下一句，不等 autoPlayDelay
            bool typing = dialogueBox != null && dialogueBox.IsTyping();
            bool optionsShowing = optionsContainer != null && optionsContainer.style.display == DisplayStyle.Flex;
            if (!typing && !optionsShowing && !AdvanceBlockedByPanels() && (lineVoice == null || !lineVoice.IsPending))
                NextDialogue();
            StartAutoPlayTimer();
        }
        else
            StopAutoPlay();
    }

    private void UpdateAutoPlayButtonVisual()
    {
        if (autoBtn == null) return;
        if (isAutoPlay)
        {
            // 激活：棋盘格暖金底 + 双层金边（不加额外图标）
            autoBtn.style.backgroundImage = new StyleBackground(PixelIconHelper.ActivePattern());
            autoBtn.style.unityBackgroundImageTintColor = Color.white;
            autoBtn.style.backgroundColor = new Color(0.45f, 0.28f, 0.12f, 0.95f);
            autoBtn.style.color = new Color(1f, 0.9f, 0.55f, 1f);
            autoBtn.text = "Auto";
            autoIcon.style.display = DisplayStyle.None;
            SetGoldBorder(autoBtn, 2, new Color(1f, 0.8f, 0.4f, 0.9f), new Color(1f, 0.9f, 0.6f, 0.45f));
        }
        else
        {
            autoBtn.style.backgroundImage = null;
            autoBtn.style.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.85f);
            autoBtn.style.color = new Color(1f, 1f, 1f, 0.8f);
            autoBtn.text = "Auto";
            autoIcon.style.display = DisplayStyle.None;
            SetGoldBorder(autoBtn, 2, new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.25f), new Color(200f / 255f, 150f / 255f, 80f / 255f, 0.1f));
        }
    }

    /// <summary>双层金边：外层亮金边框 + 内层淡金虚线（用细内边框模拟层次，UI Toolkit 无 boxShadow）。</summary>
    private void SetGoldBorder(VisualElement ve, float w, Color outer, Color inner)
    {
        VNUIHelpers.SetBorder(ve, w, outer);
        // 内部层次：子伪元素细金边（boxShadow 在 Unity 6.5 IStyle 不存在，改用独立内衬元素）
        var innerRing = ve.Q<VisualElement>("gold-inner-ring");
        if (innerRing == null)
        {
            innerRing = new VisualElement { name = "gold-inner-ring" };
            innerRing.pickingMode = PickingMode.Ignore;
            innerRing.style.position = Position.Absolute;
            innerRing.style.top = 2; innerRing.style.left = 2;
            innerRing.style.right = 2; innerRing.style.bottom = 2;
            VNUIHelpers.SetBorder(innerRing, 1, inner);
            ve.Add(innerRing);
            return;
        }
        VNUIHelpers.SetBorderColor(innerRing, inner);
    }

    private void OnDialogueTypewriterComplete()
    {
        // 只有在Auto模式开启且没有选项显示时才启动自动播放
        if (isAutoPlay && isScriptRunning)
        {
            bool optionsShowing = optionsContainer != null && optionsContainer.style.display == DisplayStyle.Flex;
            if (!optionsShowing)
                StartAutoPlayTimer();
        }
    }

    private void OnFullScreenNewsClosed()
    {
        if (!isScriptRunning) return;
        if (menuBar != null) menuBar.style.display = DisplayStyle.Flex;
        NextDialogue();
    }


    // ---- 跳转撤销：进度条/回顾跳走后 3 秒内可撤回（右下角弹窗 或 Ctrl+Z）----
    private struct JumpOrigin
    {
        public ScriptData script;
        public bool valid;
        public int scene, dlg;
        public float frontier;
    }
    private JumpOrigin dragOrigin, pendingUndo;
    private bool applyingUndo;
    private VisualElement undoToast;
    private IVisualElementScheduledItem undoToastHide;
    private int undoToastToken;

    private JumpOrigin CaptureJumpOrigin() =>
        new JumpOrigin { script = currentScript, valid = isScriptRunning && currentScript != null, scene = currentSceneIndex, dlg = currentDialogueIndex, frontier = progressFrontier };

    private void CommitJumpUndo(JumpOrigin origin)
    {
        if (!origin.valid || origin.script != currentScript || applyingUndo) return;
        if (origin.scene == currentSceneIndex && origin.dlg == currentDialogueIndex) return; // 没动
        pendingUndo = origin;
        ShowUndoToast();
    }

    private bool UndoJump()
    {
        if (!pendingUndo.valid || pendingUndo.script != currentScript || !isScriptRunning) return false;
        var o = pendingUndo;
        pendingUndo = default;
        HideUndoToast();
        applyingUndo = true;
        try
        {
            OnBacklogEntryClicked(o.scene, o.dlg, true);
            progressFrontier = Mathf.Max(progressFrontier, o.frontier);
        }
        finally { applyingUndo = false; }
        return true;
    }

    private void ClearJumpUndo()
    {
        dragOrigin = default;
        pendingUndo = default;
        progressSeeking = false;
        HideUndoToast();
    }

    private void ShowUndoToast()
    {
        if (uiDoc == null) return;
        HideUndoToast();
        var gold = new Color(1f, 0.85f, 0.25f, 1f);
        var edge = new Color(0.82f, 0.62f, 0.35f, 0.9f);
        var toast = new VisualElement { name = "jump-undo-toast" };
        toast.style.position = Position.Absolute;
        toast.style.right = 28; toast.style.bottom = 190;
        toast.style.flexDirection = FlexDirection.Row;
        toast.style.alignItems = Align.Center;
        toast.style.paddingLeft = 16; toast.style.paddingRight = 8;
        toast.style.paddingTop = 8; toast.style.paddingBottom = 8;
        toast.style.backgroundColor = new Color(0.08f, 0.05f, 0.04f, 0.94f);
        VNUIHelpers.SetBorder(toast, 1, edge);
        VNUIHelpers.SetRadius(toast, 8);
        toast.pickingMode = PickingMode.Position;
        VNUIHelpers.BlockAdvanceOnPointerAndClick(toast, SuppressNextAdvance);

        var msg = new Label("已跳转");
        msg.style.fontSize = 20; msg.style.color = new Color(0.96f, 0.94f, 0.90f, 0.95f);
        msg.style.unityFontDefinition = new FontDefinition { font = gameFont };
        msg.style.marginRight = 12;
        toast.Add(msg);

        var btn = new UnityEngine.UIElements.Button(() => UndoJump()) { text = "撤销 (Ctrl+Z)", focusable = false };
        btn.style.fontSize = 18; btn.style.color = gold;
        btn.style.unityFontDefinition = new FontDefinition { font = gameFont };
        btn.style.backgroundColor = new Color(0.20f, 0.14f, 0.09f, 0.95f);
        VNUIHelpers.SetBorder(btn, 1, edge);
        btn.style.paddingLeft = btn.style.paddingRight = 12;
        btn.RegisterCallback<PointerEnterEvent>(_ => UiCursor.ShowHand());
        btn.RegisterCallback<PointerLeaveEvent>(_ => UiCursor.ShowArrow());
        toast.Add(btn);

        uiDoc.rootVisualElement.Add(toast);
        undoToast = toast;
        int token = ++undoToastToken;
        undoToastHide = toast.schedule.Execute(() =>
        {
            if (token != undoToastToken) return;
            pendingUndo = default;   // 窗口期过，撤销作废
            HideUndoToast();
        }).StartingIn(3000);
    }

    private void HideUndoToast()
    {
        undoToastToken++;
        undoToastHide?.Pause();
        undoToastHide = null;
        undoToast?.RemoveFromHierarchy();
        undoToast = null;
    }


    private void StartAutoPlayTimer()
    {
        // 只清协程，不关 isAutoPlay（否则刚开启的 Auto 会被自己关掉）
        if (autoPlayCoroutine != null)
        {
            StopCoroutine(autoPlayCoroutine);
            autoPlayCoroutine = null;
        }
        if (isAutoPlay && isScriptRunning)
            autoPlayCoroutine = StartCoroutine(AutoPlayTimer());
    }

    private IEnumerator AutoPlayTimer()
    {
        // 设置页“自动播放间隔”(1–10 秒)；未设置过时沿用原来的 2 秒
        float delay = PlayerPrefs.HasKey("AutoInterval") ? Mathf.Clamp(PlayerPrefs.GetInt("AutoInterval", 2), 1, 10) : autoPlayDelay;
        yield return new WaitForSeconds(delay);

        while (isAutoPlay && isScriptRunning &&
               ((lineVoice != null && lineVoice.IsPending) || menuExpanded || uiHidden || AdvanceBlockedByPanels()))
            yield return null;
        if (!isAutoPlay || !isScriptRunning) yield break;
        if (tabletSetupOpen) yield break;

        // 面板/菜单/对话框打开时暂停自动推进（防止点菜单后面板开着仍跳句）
        if (menuExpanded) yield break;
        if (confirmDialog != null && confirmDialog.style.display == DisplayStyle.Flex) yield break;
        if (optionsContainer != null && optionsContainer.style.display == DisplayStyle.Flex) yield break;
        if (vnBacklog != null && vnBacklog.IsOpen) yield break;
        if (saveLoadUI != null && saveLoadUI.IsOpen) yield break;

        if (dialogueBox != null && dialogueBox.IsTyping())
            dialogueBox.SkipTyping();
        else
            NextDialogue();
    }

    /// <summary>停止自动协程；默认同时关闭 Auto 模式与高亮（手动推进用）。</summary>
    private void StopAutoPlay(bool disableMode = true)
    {
        if (autoPlayCoroutine != null)
        {
            StopCoroutine(autoPlayCoroutine);
            autoPlayCoroutine = null;
        }
        if (disableMode && isAutoPlay)
        {
            isAutoPlay = false;
            UpdateAutoPlayButtonVisual();
        }
    }
}

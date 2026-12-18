using System.Collections.Generic;
using RailwayRenaissance.VN.Mavatar;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps.MiChat
{
    /// <summary>
    /// HyperOS Pad "米聊" studio UI powered by AITuberOnAirCore + 2K `.mavatar` 浅川灯里.
    /// </summary>
    public static class TabletMiChatAppUI
    {
        private static readonly Color BgCanvas = new(0.945f, 0.953f, 0.969f, 1f);
        private static readonly Color BgCard = Color.white;
        private static readonly Color BgMuted = new(0.929f, 0.937f, 0.953f, 1f);
        private static readonly Color BgStage = new(0.965f, 0.973f, 0.988f, 1f);
        private static readonly Color TextPrimary = new(0.11f, 0.12f, 0.16f, 1f);
        private static readonly Color BorderSubtle = new(0.88f, 0.90f, 0.93f, 1f);

        private static readonly (string key, string label)[] ExpressionLabels =
        {
            ("normal", "常态"), ("happy", "开心"), ("curious", "好奇"), ("sad", "委屈"),
            ("angry", "生气"), ("surprise", "惊讶"), ("shy", "害羞"), ("sleepy", "犯困")
        };

        private static readonly (string key, string label)[] OverlayLabels =
        {
            ("sweat", "汗滴"), ("tears", "泪花"), ("starry", "星星眼"), ("gloom", "黑线"),
            ("anger", "怒筋"), ("blush_heavy", "爆红脸"), ("shock_lines", "震惊线"),
            ("question", "问号"), ("exclaim", "感叹"), ("crying", "大哭"), ("sparkle_aura", "闪耀")
        };

        public static void Build(VisualElement win)
        {
            var uiFont = TabletFonts.Ui();
            var uiBold = TabletFonts.UiBold();

            win.style.backgroundColor = BgCanvas;
            win.style.flexDirection = FlexDirection.Row;
            win.style.overflow = Overflow.Hidden;
            win.style.paddingLeft = 18;
            win.style.paddingRight = 18;
            win.style.paddingTop = 12;
            win.style.paddingBottom = 16;

            var hostGo = new GameObject("MiChatRuntimeHost");
            var core = hostGo.AddComponent<AITuberOnAirCore>();
            var mavatar = VNMavatarPortrait.TryCreate(hostGo.transform, null);
            core.AttachDriver(mavatar);

            win.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                mavatar?.Dispose();
                if (hostGo != null) Object.Destroy(hostGo);
            });

            // ===== Left Column: Avatar Live Stage =====
            var leftCard = MakeCard();
            leftCard.style.width = Length.Percent(40);
            leftCard.style.flexShrink = 0;
            leftCard.style.marginRight = 14;
            leftCard.style.flexDirection = FlexDirection.Column;

            // Stage Header
            var stageHeader = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    marginBottom = 10
                }
            };

            var nameCol = new VisualElement();
            var nameRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var liveDot = new VisualElement
            {
                style =
                {
                    width = 8, height = 8, marginRight = 6,
                    borderTopLeftRadius = 4, borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4, borderBottomRightRadius = 4,
                    backgroundColor = TabletTheme.SignalGreen
                }
            };
            var nameLbl = MakeLabel("浅川灯里", 16, TextPrimary, uiBold);
            nameRow.Add(liveDot);
            nameRow.Add(nameLbl);
            var subLbl = MakeLabel("五峰铁道当番 · 2K MAvatar", 11, TabletTheme.TextSecondary, uiFont);
            nameCol.Add(nameRow);
            nameCol.Add(subLbl);

            var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var visionBtn = MakeIconPill(TabletIconKind.Camera, "看图", false, uiFont);
            visionBtn.RegisterCallback<ClickEvent>(_ => core.RequestVisionComment());
            var onAirBtn = MakeIconPill(TabletIconKind.Play, "直播: 关", false, uiFont);
            actionRow.Add(visionBtn);
            actionRow.Add(onAirBtn);

            stageHeader.Add(nameCol);
            stageHeader.Add(actionRow);
            leftCard.Add(stageHeader);

            // Avatar Viewport
            var stageBox = new VisualElement
            {
                style =
                {
                    flexGrow = 1,
                    backgroundColor = BgStage,
                    borderTopLeftRadius = 16, borderTopRightRadius = 16,
                    borderBottomLeftRadius = 16, borderBottomRightRadius = 16,
                    borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                    borderTopColor = BorderSubtle, borderBottomColor = BorderSubtle,
                    borderLeftColor = BorderSubtle, borderRightColor = BorderSubtle,
                    overflow = Overflow.Hidden,
                    marginBottom = 10
                }
            };
            if (mavatar?.RootView != null) stageBox.Add(mavatar.RootView);
            else stageBox.Add(MakeLabel("未找到 akari_v7.mavatar", 13, TabletTheme.TextSecondary, uiFont));

            // Gaze follow + click touch reaction
            stageBox.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (mavatar == null || stageBox.resolvedStyle.width <= 1f) return;
                float nx = (evt.localPosition.x / stageBox.resolvedStyle.width - 0.5f) * 2f;
                float ny = (0.5f - evt.localPosition.y / stageBox.resolvedStyle.height) * 2f;
                mavatar.SetGaze(new Vector2(nx, ny));
            });
            stageBox.RegisterCallback<ClickEvent>(_ => core.TriggerTouchReaction());

            // Live Danmaku Overlay Pill
            var danmakuPill = MakeLabel("", 11, Color.white, uiFont);
            danmakuPill.style.position = Position.Absolute;
            danmakuPill.style.top = 10;
            danmakuPill.style.left = 10;
            danmakuPill.style.right = 10;
            danmakuPill.style.backgroundColor = new Color(0.10f, 0.12f, 0.18f, 0.72f);
            danmakuPill.style.paddingLeft = 10;
            danmakuPill.style.paddingRight = 10;
            danmakuPill.style.paddingTop = 5;
            danmakuPill.style.paddingBottom = 5;
            danmakuPill.style.borderTopLeftRadius = 10;
            danmakuPill.style.borderTopRightRadius = 10;
            danmakuPill.style.borderBottomLeftRadius = 10;
            danmakuPill.style.borderBottomRightRadius = 10;
            danmakuPill.style.display = DisplayStyle.None;
            danmakuPill.pickingMode = PickingMode.Ignore;
            stageBox.Add(danmakuPill);

            // Live VTuber Subtitle Pill
            var subtitleLbl = MakeLabel(core.LatestSubtitle, 12, Color.white, uiFont);
            subtitleLbl.style.position = Position.Absolute;
            subtitleLbl.style.bottom = 10;
            subtitleLbl.style.left = 10;
            subtitleLbl.style.right = 10;
            subtitleLbl.style.whiteSpace = WhiteSpace.Normal;
            subtitleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitleLbl.style.backgroundColor = new Color(0.08f, 0.10f, 0.15f, 0.76f);
            subtitleLbl.style.paddingLeft = 12;
            subtitleLbl.style.paddingRight = 12;
            subtitleLbl.style.paddingTop = 7;
            subtitleLbl.style.paddingBottom = 7;
            subtitleLbl.style.borderTopLeftRadius = 12;
            subtitleLbl.style.borderTopRightRadius = 12;
            subtitleLbl.style.borderBottomLeftRadius = 12;
            subtitleLbl.style.borderBottomRightRadius = 12;
            subtitleLbl.pickingMode = PickingMode.Ignore;
            stageBox.Add(subtitleLbl);

            core.OnSubtitleChanged += s => subtitleLbl.text = s;
            core.OnDanmakuReceived += d =>
            {
                danmakuPill.text = d;
                danmakuPill.style.display = DisplayStyle.Flex;
            };

            onAirBtn.RegisterCallback<ClickEvent>(_ =>
            {
                core.OnAirEnabled = !core.OnAirEnabled;
                onAirBtn.text = core.OnAirEnabled ? "直播: 开" : "直播: 关";
                onAirBtn.style.backgroundColor = core.OnAirEnabled ? TabletTheme.SignalGreen : BgMuted;
                onAirBtn.style.color = core.OnAirEnabled ? Color.white : TextPrimary;
                liveDot.style.backgroundColor = core.OnAirEnabled ? new Color(0.95f, 0.25f, 0.30f, 1f) : TabletTheme.SignalGreen;
                if (!core.OnAirEnabled) danmakuPill.style.display = DisplayStyle.None;
            });

            leftCard.Add(stageBox);

            // Collapsible Studio Control Bar (Collapsed / Expressions / Overlays)
            var ctrlBar = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
            var modeRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var tabExpr = MakePill("表情", false, uiFont);
            var tabOv = MakePill("特效 (11)", false, uiFont);
            var clearOvBtn = MakePill("清除", false, uiFont);
            modeRow.Add(tabExpr);
            modeRow.Add(tabOv);
            ctrlBar.Add(modeRow);
            ctrlBar.Add(clearOvBtn);
            leftCard.Add(ctrlBar);

            var drawerBox = new VisualElement { style = { display = DisplayStyle.None, marginTop = 6, flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            leftCard.Add(drawerBox);

            var exprPanel = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            foreach (var (k, lbl) in ExpressionLabels)
            {
                var key = k;
                var b = MakePill(lbl, false, uiFont);
                b.RegisterCallback<ClickEvent>(_ => mavatar?.SetExpression(key));
                exprPanel.Add(b);
            }

            var ovPanel = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            var activeOv = new HashSet<string>();
            var ovButtons = new List<Button>();
            foreach (var (k, lbl) in OverlayLabels)
            {
                var key = k;
                var b = MakePill(lbl, false, uiFont);
                b.RegisterCallback<ClickEvent>(_ =>
                {
                    bool next = !activeOv.Contains(key);
                    if (next) activeOv.Add(key); else activeOv.Remove(key);
                    mavatar?.SetOverlay(key, next);
                    b.style.backgroundColor = next ? TabletTheme.AccentOnLight : BgMuted;
                    b.style.color = next ? Color.white : TextPrimary;
                });
                ovButtons.Add(b);
                ovPanel.Add(b);
            }

            clearOvBtn.RegisterCallback<ClickEvent>(_ =>
            {
                activeOv.Clear();
                mavatar?.ClearOverlays();
                foreach (var b in ovButtons)
                {
                    b.style.backgroundColor = BgMuted;
                    b.style.color = TextPrimary;
                }
            });

            int openMode = 0; // 0=none, 1=expr, 2=ov
            void ToggleDrawer(int target)
            {
                openMode = openMode == target ? 0 : target;
                drawerBox.Clear();
                drawerBox.style.display = openMode == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                if (openMode == 1) drawerBox.Add(exprPanel);
                else if (openMode == 2) drawerBox.Add(ovPanel);
                tabExpr.style.backgroundColor = openMode == 1 ? TabletTheme.AccentOnLight : BgMuted;
                tabExpr.style.color = openMode == 1 ? Color.white : TextPrimary;
                tabOv.style.backgroundColor = openMode == 2 ? TabletTheme.AccentOnLight : BgMuted;
                tabOv.style.color = openMode == 2 ? Color.white : TextPrimary;
            }
            tabExpr.RegisterCallback<ClickEvent>(_ => ToggleDrawer(1));
            tabOv.RegisterCallback<ClickEvent>(_ => ToggleDrawer(2));

            // ===== Right Column: Segmented Tabs (对话 / 记忆本 / API & TTS) =====
            var rightCard = MakeCard();
            rightCard.style.flexGrow = 1;
            rightCard.style.flexShrink = 1;
            rightCard.style.minWidth = 0;
            rightCard.style.flexDirection = FlexDirection.Column;

            var topNav = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    paddingBottom = 10,
                    marginBottom = 10,
                    borderBottomWidth = 1,
                    borderBottomColor = BorderSubtle
                }
            };

            var segGroup = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    backgroundColor = BgMuted,
                    paddingLeft = 4, paddingRight = 4, paddingTop = 4, paddingBottom = 4,
                    borderTopLeftRadius = 12, borderTopRightRadius = 12,
                    borderBottomLeftRadius = 12, borderBottomRightRadius = 12
                }
            };
            var segChat = MakeSegTab("对话", true, uiBold);
            var segMem = MakeSegTab("记忆本", false, uiBold);
            var segCfg = MakeSegTab("API & TTS", false, uiBold);
            segGroup.Add(segChat);
            segGroup.Add(segMem);
            segGroup.Add(segCfg);

            var statusLbl = MakeLabel("引擎就绪", 12, TabletTheme.TextSecondary, uiFont);
            core.OnStatusChanged += s => statusLbl.text = s;

            topNav.Add(segGroup);
            topNav.Add(statusLbl);
            rightCard.Add(topNav);

            // --- Tab 1: Chat ---
            var chatView = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Column } };
            var scroll = new ScrollView { style = { flexGrow = 1, marginBottom = 10 } };
            chatView.Add(scroll);

            var quickRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
            foreach (var qp in new[] { "你好呀灯里！", "汇报今天运营", "帮我看看当前画面", "有点累了…" })
            {
                var p = qp;
                var qBtn = MakePill(p, false, uiFont);
                qBtn.RegisterCallback<ClickEvent>(_ =>
                {
                    if (p == "帮我看看当前画面") core.RequestVisionComment();
                    else core.SendUserMessage(p);
                });
                quickRow.Add(qBtn);
            }
            chatView.Add(quickRow);

            var inputRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    backgroundColor = BgMuted,
                    paddingLeft = 12, paddingRight = 6, paddingTop = 5, paddingBottom = 5,
                    borderTopLeftRadius = 16, borderTopRightRadius = 16,
                    borderBottomLeftRadius = 16, borderBottomRightRadius = 16
                }
            };
            var inputField = new TextField { style = { flexGrow = 1, marginRight = 8 } };
            inputField.style.fontSize = 14;
            if (uiFont != null) inputField.style.unityFontDefinition = FontDefinition.FromFont(uiFont);
            var sendBtn = MakePill("发送", true, uiBold);
            void Submit()
            {
                if (string.IsNullOrWhiteSpace(inputField.value)) return;
                core.SendUserMessage(inputField.value);
                inputField.value = string.Empty;
            }
            sendBtn.RegisterCallback<ClickEvent>(_ => Submit());
            inputField.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return) Submit(); });
            inputRow.Add(inputField);
            inputRow.Add(sendBtn);
            chatView.Add(inputRow);

            // --- Tab 2: 3-Tier Memory ---
            var memView = new VisualElement { style = { flexGrow = 1, display = DisplayStyle.None, flexDirection = FlexDirection.Column } };
            var sumCard = new VisualElement
            {
                style =
                {
                    backgroundColor = BgMuted,
                    paddingLeft = 14, paddingRight = 14, paddingTop = 12, paddingBottom = 12,
                    borderTopLeftRadius = 14, borderTopRightRadius = 14,
                    borderBottomLeftRadius = 14, borderBottomRightRadius = 14,
                    marginBottom = 10
                }
            };
            sumCard.Add(MakeLabel("长期事实摘要（每12轮自动整理）", 13, TextPrimary, uiBold));
            var sumBody = MakeLabel(string.IsNullOrEmpty(core.LongTermSummary) ? "暂无摘要，对话后可点击下方按钮生成。" : core.LongTermSummary, 13, TabletTheme.TextSecondary, uiFont);
            sumBody.style.whiteSpace = WhiteSpace.Normal;
            sumBody.style.marginTop = 6;
            sumCard.Add(sumBody);
            memView.Add(sumCard);

            var memCountLbl = MakeLabel($"当前短期上下文：{core.History.Count} / 40 条", 13, TextPrimary, uiFont);
            memCountLbl.style.marginBottom = 10;
            memView.Add(memCountLbl);

            var memBtns = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var sumBtn = MakeIconPill(TabletIconKind.Bookmark, "立即整理记忆", true, uiBold);
            sumBtn.RegisterCallback<ClickEvent>(_ => core.SummarizeMemory());
            var clrBtn = MakeIconPill(TabletIconKind.Trash, "清空记忆", false, uiFont);
            clrBtn.RegisterCallback<ClickEvent>(_ => core.ClearMemory());
            memBtns.Add(sumBtn);
            memBtns.Add(clrBtn);
            memView.Add(memBtns);

            // --- Tab 3: API & TTS ---
            var cfgView = new VisualElement { style = { flexGrow = 1, display = DisplayStyle.None, flexDirection = FlexDirection.Column } };
            var presetRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
            var urlField = new TextField("LLM 接口") { value = PlayerPrefs.GetString(AITuberOnAirCore.PrefBaseUrl, AITuberOnAirCore.DefaultBaseUrl) };
            var modelField = new TextField("模型名") { value = PlayerPrefs.GetString(AITuberOnAirCore.PrefModel, AITuberOnAirCore.DefaultModel) };
            var keyField = new TextField("API Key") { isPasswordField = true, value = PlayerPrefs.GetString(AITuberOnAirCore.PrefApiKey, "") };
            TabletPasswordEye.Attach(TextPrimary, keyField);

            void AddPreset(string title, string url, string mdl)
            {
                var b = MakePill(title, false, uiFont);
                b.RegisterCallback<ClickEvent>(_ => { urlField.value = url; modelField.value = mdl; });
                presetRow.Add(b);
            }
            AddPreset("DeepSeek", "https://api.deepseek.com/v1/chat/completions", "deepseek-chat");
            AddPreset("OpenAI", "https://api.openai.com/v1/chat/completions", "gpt-4o-mini");
            AddPreset("Gemini 兼容", "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions", "gemini-2.5-flash");

            var ttsToggle = new Toggle("启用真实 WAV TTS 语音合成与音频口型") { value = PlayerPrefs.GetInt(AITuberOnAirCore.PrefTtsEnabled, 0) == 1 };
            var ttsUrlField = new TextField("TTS 接口") { value = PlayerPrefs.GetString(AITuberOnAirCore.PrefTtsUrl, AITuberOnAirCore.DefaultTtsUrl) };
            var ttsVoiceField = new TextField("音色") { value = PlayerPrefs.GetString(AITuberOnAirCore.PrefTtsVoice, AITuberOnAirCore.DefaultTtsVoice) };
            SystemShell.TabletChineseInputRules.Preserve(urlField, modelField, keyField, ttsUrlField, ttsVoiceField);

            var saveCfg = MakePill("保存设置", true, uiBold);
            saveCfg.style.marginTop = 8;
            saveCfg.RegisterCallback<ClickEvent>(_ =>
            {
                PlayerPrefs.SetString(AITuberOnAirCore.PrefBaseUrl, urlField.value);
                PlayerPrefs.SetString(AITuberOnAirCore.PrefModel, modelField.value);
                PlayerPrefs.SetString(AITuberOnAirCore.PrefApiKey, keyField.value);
                PlayerPrefs.SetInt(AITuberOnAirCore.PrefTtsEnabled, ttsToggle.value ? 1 : 0);
                PlayerPrefs.SetString(AITuberOnAirCore.PrefTtsUrl, ttsUrlField.value);
                PlayerPrefs.SetString(AITuberOnAirCore.PrefTtsVoice, ttsVoiceField.value);
                statusLbl.text = "API & TTS 配置已保存";
            });

            cfgView.Add(MakeLabel("一键预设服务商", 12, TabletTheme.TextSecondary, uiFont));
            cfgView.Add(presetRow);
            cfgView.Add(urlField);
            cfgView.Add(modelField);
            cfgView.Add(keyField);
            cfgView.Add(ttsToggle);
            cfgView.Add(ttsUrlField);
            cfgView.Add(ttsVoiceField);
            cfgView.Add(saveCfg);

            rightCard.Add(chatView);
            rightCard.Add(memView);
            rightCard.Add(cfgView);

            void SwitchTab(int idx)
            {
                chatView.style.display = idx == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                memView.style.display = idx == 1 ? DisplayStyle.Flex : DisplayStyle.None;
                cfgView.style.display = idx == 2 ? DisplayStyle.Flex : DisplayStyle.None;
                SetSegState(segChat, idx == 0);
                SetSegState(segMem, idx == 1);
                SetSegState(segCfg, idx == 2);
            }
            segChat.RegisterCallback<ClickEvent>(_ => SwitchTab(0));
            segMem.RegisterCallback<ClickEvent>(_ => SwitchTab(1));
            segCfg.RegisterCallback<ClickEvent>(_ => SwitchTab(2));

            void RefreshChat()
            {
                scroll.Clear();
                sumBody.text = string.IsNullOrEmpty(core.LongTermSummary) ? "暂无摘要，对话后可点击下方按钮生成。" : core.LongTermSummary;
                memCountLbl.text = $"当前短期上下文：{core.History.Count} / 40 条";

                if (core.History.Count == 0)
                {
                    var welcome = new VisualElement
                    {
                        style =
                        {
                            backgroundColor = BgMuted,
                            paddingLeft = 16, paddingRight = 16, paddingTop = 14, paddingBottom = 14,
                            borderTopLeftRadius = 14, borderTopRightRadius = 14,
                            borderBottomLeftRadius = 14, borderBottomRightRadius = 14
                        }
                    };
                    welcome.Add(MakeLabel("欢迎来到米聊 · 浅川灯里互动演播室", 14, TextPrimary, uiBold));
                    var desc = MakeLabel("支持情绪表情联动、点击立绘互动、On-Air 铁道弹幕播报、看图吐槽与三层记忆。未填写 API Key 时也可直接使用内置人格对话。", 12, TabletTheme.TextSecondary, uiFont);
                    desc.style.whiteSpace = WhiteSpace.Normal;
                    desc.style.marginTop = 6;
                    welcome.Add(desc);
                    scroll.Add(welcome);
                    return;
                }

                foreach (var turn in core.History)
                {
                    bool isUser = turn.role == "user";
                    bool isDanmaku = turn.role == "danmaku";
                    var row = new VisualElement
                    {
                        style =
                        {
                            flexDirection = FlexDirection.Row,
                            justifyContent = isUser ? Justify.FlexEnd : Justify.FlexStart,
                            marginBottom = 8
                        }
                    };

                    var bubbleBox = new VisualElement
                    {
                        style =
                        {
                            maxWidth = Length.Percent(80),
                            paddingLeft = 12, paddingRight = 12, paddingTop = 8, paddingBottom = 8,
                            borderTopLeftRadius = 14, borderTopRightRadius = 14,
                            borderBottomLeftRadius = 14, borderBottomRightRadius = 14,
                            backgroundColor = isUser ? TabletTheme.AccentOnLight : (isDanmaku ? new Color(0.95f, 0.93f, 0.87f, 1f) : BgMuted)
                        }
                    };

                    var metaText = isDanmaku ? $"弹幕 · {turn.sender}  {turn.timestamp}" : $"{turn.sender}  {turn.timestamp}";
                    var metaLbl = MakeLabel(metaText, 10, isUser ? new Color(1f, 1f, 1f, 0.8f) : TabletTheme.TextSecondary, uiFont);
                    metaLbl.style.marginBottom = 2;
                    var msgLbl = MakeLabel(turn.text, 14, isUser ? Color.white : TextPrimary, uiFont);
                    msgLbl.style.whiteSpace = WhiteSpace.Normal;

                    bubbleBox.Add(metaLbl);
                    bubbleBox.Add(msgLbl);
                    row.Add(bubbleBox);
                    scroll.Add(row);
                }
                scroll.schedule.Execute(() => scroll.scrollOffset = new Vector2(0, 999999f));
            }

            core.OnHistoryUpdated += RefreshChat;
            RefreshChat();

            win.Add(leftCard);
            win.Add(rightCard);
        }

        private static VisualElement MakeCard()
        {
            return new VisualElement
            {
                style =
                {
                    backgroundColor = BgCard,
                    borderTopLeftRadius = 20, borderTopRightRadius = 20,
                    borderBottomLeftRadius = 20, borderBottomRightRadius = 20,
                    paddingLeft = 16, paddingRight = 16, paddingTop = 14, paddingBottom = 14
                }
            };
        }

        private static Label MakeLabel(string text, int size, Color color, Font font)
        {
            var l = new Label(text) { style = { fontSize = size, color = color } };
            if (font != null) l.style.unityFontDefinition = FontDefinition.FromFont(font);
            return l;
        }

        private static Button MakePill(string text, bool primary, Font font)
        {
            var b = new Button
            {
                text = text,
                style =
                {
                    backgroundColor = primary ? TabletTheme.AccentOnLight : BgMuted,
                    color = primary ? Color.white : TextPrimary,
                    fontSize = 12,
                    paddingLeft = 10, paddingRight = 10, paddingTop = 5, paddingBottom = 5,
                    marginRight = 5, marginBottom = 5,
                    borderTopLeftRadius = 11, borderTopRightRadius = 11,
                    borderBottomLeftRadius = 11, borderBottomRightRadius = 11,
                    borderTopWidth = 0, borderBottomWidth = 0, borderLeftWidth = 0, borderRightWidth = 0
                }
            };
            if (font != null) b.style.unityFontDefinition = FontDefinition.FromFont(font);
            return b;
        }

        private static Button MakeIconPill(TabletIconKind icon, string text, bool primary, Font font)
        {
            var b = MakePill("  " + text, primary, font);
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.paddingLeft = 8;
            var ic = new TabletIconElement(icon, 14f, primary ? Color.white : TextPrimary) { pickingMode = PickingMode.Ignore };
            b.Insert(0, ic);
            return b;
        }

        private static Button MakeSegTab(string text, bool active, Font font)
        {
            var b = new Button
            {
                text = text,
                style =
                {
                    fontSize = 12,
                    paddingLeft = 12, paddingRight = 12, paddingTop = 5, paddingBottom = 5,
                    borderTopLeftRadius = 9, borderTopRightRadius = 9,
                    borderBottomLeftRadius = 9, borderBottomRightRadius = 9,
                    borderTopWidth = 0, borderBottomWidth = 0, borderLeftWidth = 0, borderRightWidth = 0
                }
            };
            if (font != null) b.style.unityFontDefinition = FontDefinition.FromFont(font);
            SetSegState(b, active);
            return b;
        }

        private static void SetSegState(Button b, bool active)
        {
            b.style.backgroundColor = active ? BgCard : Color.clear;
            b.style.color = active ? TextPrimary : TabletTheme.TextSecondary;
        }
    }
}

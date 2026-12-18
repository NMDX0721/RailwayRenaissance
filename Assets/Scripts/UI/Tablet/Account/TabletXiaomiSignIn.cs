using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Tablet.SystemShell;

namespace RailwayRenaissance.UI.Tablet.Account
{
    /// <summary>
    /// “使用小米账号登录”：应用（例如音乐）向系统申请登录时弹出的悬浮窗，交互参照常见的“用某账号登录”弹窗——
    /// 先选账号，再确认授权范围。账号只有本机这一个（见 <see cref="AccountService"/>），授权记录只保存在本机，不联网。
    /// 标题栏可以拖动，点遮罩或 ✕ 取消。
    /// </summary>
    public static class TabletXiaomiSignIn
    {
        private const string GrantKey = "TabletXiaomiSignInApps";
        private static readonly Color Blue = new Color(0.10f, 0.45f, 0.91f, 1f);
        private static readonly Color Ink = new Color(0.12f, 0.12f, 0.14f, 1f);
        private static readonly Color Soft = new Color(0.40f, 0.42f, 0.46f, 1f);
        private static readonly Color Line = new Color(0.86f, 0.87f, 0.89f, 1f);
        private static readonly Color PhoneSurface = new Color32(255, 246, 238, 255);
        public static event Action Changed;
        public enum Verification { Consent, PasswordThenPhone, Phone }

        private static VisualElement active;
        private static Action<bool> cancelActive;
#if UNITY_EDITOR
        internal static Func<VisualElement, float?> SmsKeyboardTopForReview;
#endif

        public static bool HandleBack()
        {
            if (active == null) return false;
            cancelActive?.Invoke(false);
            return true;
        }

        public static void Dismiss() => cancelActive?.Invoke(true);

        private static void Motion(VisualElement element, int ms, EasingMode easing, params string[] properties)
        {
            var names = new List<StylePropertyName>(properties.Length);
            foreach (string property in properties) names.Add(new StylePropertyName(property));
            element.style.transitionProperty = names;
            element.style.transitionDuration = new List<TimeValue> { new TimeValue(ms, TimeUnit.Millisecond) };
            element.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(easing) };
        }

        private static VisualElement BuildBrandBadge()
        {
            // Source: Xiaomi Trust Center, group-mi-logo-mobile.svg (square emblem).
            var badge = new Image
            {
                name = "tablet-xiaomi-signin-badge",
                image = Resources.Load<Texture2D>("UI/xiaomi_account_mark"),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            badge.style.width = badge.style.height = 32;
            badge.style.flexShrink = 0;
            return badge;
        }


        // ---------- 授权记录 ----------

        public static bool IsSignedIn(string appId)
        {
            if (!AccountService.IsRegistered || string.IsNullOrEmpty(appId)) return false;
            return Load().Contains(appId);
        }

        public static void SignOut(string appId)
        {
            var list = Load();
            if (!list.Remove(appId)) return;
            Save(list);
            Changed?.Invoke();
        }

        private static List<string> Load()
        {
            var list = new List<string>();
            string saved = null;
            try { saved = PlayerPrefs.GetString(GrantKey, string.Empty); } catch { }
            if (!string.IsNullOrEmpty(saved))
                foreach (var id in saved.Split(',')) if (id.Length > 0 && !list.Contains(id)) list.Add(id);
            return list;
        }

        private static void Save(List<string> list)
        {
            try { PlayerPrefs.SetString(GrantKey, string.Join(",", list)); PlayerPrefs.Save(); } catch { }
        }

        // ---------- 悬浮窗 ----------

        /// <summary>弹出登录悬浮窗；host 只用来找到所在界面，结果通过 done(是否登录成功) 回调。返回窗口的遮罩层。</summary>
        public static VisualElement Request(VisualElement host, string appId, string appName, Color appColor, Action<bool> done,
            Verification verification = Verification.Consent)
        {
            if (active != null) return active;
            // 挂到宿主所在界面的最外层（紧贴面板根的那一层），这样悬浮窗盖住整个平板屏幕
            VisualElement root = host;
            while (root != null && root.parent != null && root.parent != root.panel?.visualTree) root = root.parent;
            if (root?.panel == null) { done?.Invoke(false); return null; }

            var font = TabletFonts.Ui();
            var fontBold = TabletFonts.UiBold();
            bool closing = false, completed = false, accepted = false;
            var previousFocus = root.panel.focusController.focusedElement as VisualElement;

            var overlay = new VisualElement { name = "tablet-xiaomi-signin-overlay", focusable = true };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.top = 0; overlay.style.right = 0; overlay.style.bottom = 0;
            overlay.pickingMode = PickingMode.Position;
            bool animate = !TabletTheme.ReduceMotion;
            overlay.style.backgroundColor = new Color(0f, 0f, 0f, animate ? 0f : 0.42f);

            var viewport = new VisualElement { pickingMode = PickingMode.Ignore };
            viewport.style.position = Position.Absolute;
            viewport.style.left = viewport.style.right = viewport.style.top = viewport.style.bottom = 0;
            viewport.style.alignItems = Align.Center;
            viewport.style.justifyContent = Justify.Center;
            overlay.Add(viewport);
            var position = new VisualElement { pickingMode = PickingMode.Ignore };
            position.style.maxWidth = Length.Percent(94);
            viewport.Add(position);

            var card = new VisualElement { name = "tablet-xiaomi-signin-window" };
            card.style.width = 400;
            card.style.maxWidth = Length.Percent(100);
            card.style.backgroundColor = Color.white;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = 28;
            card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 28;
            card.style.paddingLeft = 32; card.style.paddingRight = 32; card.style.paddingBottom = 26; card.style.paddingTop = 0;
            if (animate)
            {
                card.style.opacity = 0;
                card.style.scale = new Scale(new Vector3(0.965f, 0.965f, 1f));
                card.style.translate = new Translate(0, 14);
            }
            position.Add(card);

            void Complete(bool restoreFocus)
            {
                if (completed) return;
                completed = true;
                active = null;
                cancelActive = null;
                if (overlay.parent != null) overlay.RemoveFromHierarchy();
                if (restoreFocus && previousFocus?.panel == root.panel) previousFocus?.Focus();
                if (accepted) Changed?.Invoke();
                done?.Invoke(accepted);
            }

            void Finish(bool ok, bool immediate = false)
            {
                if (closing) { if (immediate) Complete(false); return; }
                closing = true;
                accepted = ok;
                if (immediate || TabletTheme.ReduceMotion) { Complete(!immediate); return; }
                Motion(overlay, 140, EasingMode.EaseIn, "background-color");
                Motion(card, 145, EasingMode.EaseIn, "opacity", "scale", "translate");
                overlay.style.backgroundColor = Color.clear;
                card.style.opacity = 0;
                card.style.scale = new Scale(new Vector3(0.98f, 0.98f, 1f));
                card.style.translate = new Translate(0, 9);
                overlay.schedule.Execute(() => Complete(true)).StartingIn(158);
            }

            Label Text(string s, int size, bool bold, Color color, TextAnchor align = TextAnchor.MiddleLeft)
            {
                var l = new Label(s) { pickingMode = PickingMode.Ignore };
                l.style.fontSize = size; l.style.color = color; l.style.unityTextAlign = align;
                l.style.whiteSpace = WhiteSpace.Normal;
                l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
                l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
                var f = bold ? fontBold : font;
                if (f != null) l.style.unityFontDefinition = FontDefinition.FromFont(f);
                return l;
            }

            VisualElement Avatar(AccountProfile p, float size)
            {
                var a = TabletAvatar.Build(p, size);
                a.style.flexShrink = 0;
                return a;
            }

            Button TextButton(string label, bool primary, Action click)
            {
                var b = new Button(click) { text = label };
                b.style.height = 44; b.style.minWidth = 92;
                b.style.marginLeft = 8; b.style.marginRight = 0; b.style.marginTop = 0; b.style.marginBottom = 0;
                b.style.paddingLeft = 22; b.style.paddingRight = 22; b.style.paddingTop = 0; b.style.paddingBottom = 0;
                b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius = 22;
                b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 22;
                b.style.backgroundColor = primary ? Blue : Color.clear;
                b.style.color = primary ? Color.white : Blue;
                b.style.fontSize = 15;
                if (fontBold != null) b.style.unityFontDefinition = FontDefinition.FromFont(fontBold);
                return b;
            }

            // ---- 标题栏：小米标识 + 关闭；整条可拖动 ----
            var bar = new VisualElement { name = "tablet-xiaomi-signin-bar" };
            bar.style.height = 64;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.marginLeft = -32; bar.style.marginRight = -32;
            bar.style.paddingLeft = 32; bar.style.paddingRight = 14;
            var brand = new VisualElement { pickingMode = PickingMode.Ignore };
            brand.style.flexDirection = FlexDirection.Row; brand.style.alignItems = Align.Center;
            brand.Add(BuildBrandBadge());
            var brandName = Text("小米账号", 16, true, Ink);
            brandName.style.marginLeft = 10;
            brand.Add(brandName);
            bar.Add(brand);
            var close = new Button(() => Finish(false)) { name = "tablet-xiaomi-signin-close", tooltip = "取消" };
            close.style.width = 36; close.style.height = 36;
            close.style.marginLeft = 0; close.style.marginRight = 0; close.style.marginTop = 0; close.style.marginBottom = 0;
            close.style.paddingLeft = close.style.paddingRight = close.style.paddingTop = close.style.paddingBottom = 0;
            close.style.backgroundColor = Color.clear;
            close.style.borderTopWidth = close.style.borderBottomWidth = close.style.borderLeftWidth = close.style.borderRightWidth = 0;
            close.style.alignItems = Align.Center; close.style.justifyContent = Justify.Center;
            close.Add(new TabletIconElement(TabletIconKind.Close, 16, Soft) { pickingMode = PickingMode.Ignore });
            close.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            bar.Add(close);
            card.Add(bar);

            Vector2 dragStart = Vector2.zero, dragOrigin = Vector2.zero;
            int dragPointer = -1;
            Vector2 DragOffset() => new Vector2(position.resolvedStyle.translate.x, position.resolvedStyle.translate.y);
            void MoveWindow(Vector2 p)
            {
                if (float.IsNaN(viewport.layout.width) || float.IsNaN(position.layout.width)) return;
                Vector2 limits = Vector2.Max(Vector2.zero, (viewport.layout.size - position.layout.size) * 0.5f - Vector2.one * 8);
                var clamped = new Vector2(Mathf.Clamp(p.x, -limits.x, limits.x), Mathf.Clamp(p.y, -limits.y, limits.y));
                if (clamped != DragOffset()) position.style.translate = new Translate(clamped.x, clamped.y);
            }
            position.RegisterCallback<GeometryChangedEvent>(_ => MoveWindow(DragOffset()));
            viewport.RegisterCallback<GeometryChangedEvent>(_ => MoveWindow(DragOffset()));
            bar.RegisterCallback<PointerDownEvent>(e =>
            {
                if (closing || e.button != 0 || dragPointer >= 0) return;
                dragPointer = e.pointerId;
                dragStart = e.position;
                dragOrigin = DragOffset();
                bar.CapturePointer(e.pointerId);
            });
            bar.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (closing || e.pointerId != dragPointer) return;
                MoveWindow(dragOrigin + ((Vector2)e.position - dragStart));
            });
            bar.RegisterCallback<PointerUpEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) bar.ReleasePointer(e.pointerId); });
            bar.RegisterCallback<PointerCancelEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) bar.ReleasePointer(e.pointerId); });
            bar.RegisterCallback<PointerCaptureOutEvent>(e => { if (e.pointerId == dragPointer) dragPointer = -1; });

            var body = new VisualElement { name = "tablet-xiaomi-signin-body" };
            card.Add(body);

            void RevealBody()
            {
                bool move = !TabletTheme.ReduceMotion;
                Motion(body, 0, EasingMode.EaseOut, "opacity", "translate");
                body.style.opacity = move ? 0.35f : 1f;
                body.style.translate = new Translate(move ? 9 : 0, 0);
                if (!move) return;
                body.schedule.Execute(() =>
                {
                    if (closing) return;
                    Motion(body, TabletTheme.MotionMs(155), EasingMode.EaseOut, "opacity", "translate");
                    body.style.opacity = 1f;
                    body.style.translate = new Translate(0, 0);
                }).StartingIn(16);
            }

            void Grant()
            {
                if (closing || !AccountService.IsRegistered) return;
                var list = Load();
                if (!list.Contains(appId)) { list.Add(appId); Save(list); }
                Finish(true);
            }

            VisualElement AddVerificationHeading(string title, string description, TextAnchor align = TextAnchor.MiddleCenter)
            {
                body.Clear();
                var heading = new VisualElement();
                heading.Add(Text(title, 22, true, Ink, align));
                var hint = Text(description, 14, false, Soft, align);
                hint.style.marginTop = 9;
                hint.style.marginBottom = 18;
                heading.Add(hint);
                body.Add(heading);
                return heading;
            }

            VisualElement VerificationActions()
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.flexWrap = Wrap.Wrap;
                row.style.justifyContent = Justify.FlexEnd;
                row.style.marginTop = 14;
                row.Add(TextButton("取消", false, () => Finish(false)));
                body.Add(row);
                return row;
            }

            void ShowPhone(AccountProfile profile)
            {
                string destination = AccountService.MaskedPhone(profile);
                string code = "";
                double expires = 0, resendAt = 0;
                int attempts = 0;

                void IssueCode()
                {
                    double now = Time.realtimeSinceStartupAsDouble;
                    code = UnityEngine.Random.Range(100000, 1000000).ToString();
                    expires = now + 120;
                    resendAt = now + 15;
                    attempts = 0;
                }

                AddVerificationHeading("确认是你", "向小米账号绑定的手机号发送游戏内短信。", TextAnchor.MiddleLeft);
                var recipient = new VisualElement();
                recipient.style.flexDirection = FlexDirection.Row;
                recipient.style.alignItems = Align.Center;
                recipient.style.paddingLeft = 14;
                recipient.style.paddingRight = 14;
                recipient.style.paddingTop = recipient.style.paddingBottom = 12;
                recipient.style.backgroundColor = PhoneSurface;
                recipient.style.borderTopLeftRadius = recipient.style.borderTopRightRadius =
                    recipient.style.borderBottomLeftRadius = recipient.style.borderBottomRightRadius = 12;
                var icon = new TabletIconElement(TabletIconKind.Chat, 20, new Color32(164, 73, 19, 255)) { pickingMode = PickingMode.Ignore };
                icon.style.marginRight = 12;
                recipient.Add(icon);
                var address = new VisualElement();
                address.style.flexShrink = 1;
                address.Add(Text("短信接收号码", 12, false, Soft));
                var number = Text(destination, 17, true, Ink);
                number.style.marginTop = 3;
                address.Add(number);
                recipient.Add(address);
                body.Add(recipient);
                var send = TextButton("发送验证码", true, () =>
                {
                    if (closing || Time.realtimeSinceStartupAsDouble < resendAt) return;
                    IssueCode();
                    ShowCodeEntry();
                });
                send.name = "tablet-xiaomi-signin-send-code";
                VerificationActions().Add(send);
                overlay.Focus();
                RevealBody();

                void ShowCodeEntry()
                {
                    var heading = AddVerificationHeading("输入验证码", "已向 " + destination.Replace(' ', '\u00A0') + " 发送游戏内短信。", TextAnchor.MiddleLeft);
                    body.Add(Text("6 位验证码", 13, true, Ink));
                    var input = new TextField
                    {
                        name = "tablet-xiaomi-signin-code",
                        maxLength = 6,
                        keyboardType = TouchScreenKeyboardType.NumberPad
                    };
                    TabletChineseInputRules.Preserve(input);
                    input.style.marginLeft = input.style.marginRight = 0;
                    input.style.marginTop = 7;
                    input.style.height = 46;
                    input.style.fontSize = 18;
                    if (font != null) input.style.unityFontDefinition = FontDefinition.FromFont(font);
                    var entry = input.Q(className: "unity-text-field__input");
                    if (entry != null)
                    {
                        entry.style.backgroundColor = Color.white;
                        entry.style.paddingLeft = 12;
                        entry.style.borderTopLeftRadius = entry.style.borderTopRightRadius =
                            entry.style.borderBottomLeftRadius = entry.style.borderBottomRightRadius = 9;
                        entry.style.borderTopWidth = entry.style.borderBottomWidth = entry.style.borderLeftWidth = entry.style.borderRightWidth = 1;
                    }
                    var status = Text("", 13, false, new Color(0.68f, 0.18f, 0.16f));
                    void PaintEntry(Color color)
                    {
                        if (entry == null) return;
                        entry.style.borderTopColor = entry.style.borderBottomColor = entry.style.borderLeftColor = entry.style.borderRightColor = color;
                    }
                    PaintEntry(Line);
                    input.RegisterCallback<FocusInEvent>(_ => PaintEntry(Blue));
                    input.RegisterCallback<FocusOutEvent>(_ => PaintEntry(status.text.Length > 0 ? status.style.color.value : Line));
                    input.RegisterValueChangedCallback(_ =>
                    {
                        status.text = "";
                        PaintEntry(Blue);
                    });
                    body.Add(input);
                    body.Add(status);

                    var links = new VisualElement();
                    links.style.flexDirection = FlexDirection.Row;
                    links.style.flexWrap = Wrap.Wrap;
                    links.style.justifyContent = Justify.SpaceBetween;
                    var smsExtras = new VisualElement();
                    smsExtras.Add(links);
                    body.Add(smsExtras);
                    var message = Text("游戏内短信 · " + code, 15, true, Ink);
                    message.name = "tablet-xiaomi-signin-sms";
                    message.style.display = DisplayStyle.None;
                    message.style.paddingLeft = 12;
                    message.style.paddingTop = message.style.paddingBottom = 8;
                    message.style.backgroundColor = PhoneSurface;
                    message.style.borderTopLeftRadius = message.style.borderTopRightRadius =
                        message.style.borderBottomLeftRadius = message.style.borderBottomRightRadius = 9;
                    var inbox = TextButton("查看游戏内短信", false, () =>
                    {
                        message.style.display = message.style.display.value == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
                    });
                    inbox.name = "tablet-xiaomi-signin-inbox";
                    links.Add(inbox);
                    Button resend = null;
                    void WaitForResend()
                    {
                        resend.SetEnabled(false);
                        resend.schedule.Execute(() => resend.SetEnabled(true)).StartingIn(15000);
                    }
                    resend = TextButton("重新发送", false, () =>
                    {
                        if (closing || Time.realtimeSinceStartupAsDouble < resendAt) return;
                        IssueCode();
                        input.SetValueWithoutNotify("");
                        status.text = "";
                        PaintEntry(Line);
                        message.text = "游戏内短信 · " + code;
                        WaitForResend();
                    });
                    links.Add(resend);
                    WaitForResend();
                    smsExtras.Add(message);

                    void Verify()
                    {
                        if (closing) return;
                        if (code.Length == 0 || Time.realtimeSinceStartupAsDouble > expires)
                            status.text = "验证码已失效，请重新发送。";
                        else if (input.value == code) { Grant(); return; }
                        else if (input.value.Length != 6)
                            status.text = "请输入完整的 6 位验证码。";
                        else if (++attempts < 5)
                            status.text = "验证码不正确，请核对后重试。";
                        else { code = ""; status.text = "尝试次数已用完，请重新发送。"; }
                        PaintEntry(status.style.color.value);
                    }

                    input.RegisterCallback<KeyDownEvent>(e =>
                    {
                        if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                        Verify();
                        e.StopImmediatePropagation();
                    }, TrickleDown.TrickleDown);
                    var submit = TextButton("验证", true, Verify);
                    submit.name = "tablet-xiaomi-signin-verify-code";
                    VerificationActions().Add(submit);

                    float unoccludedScreenHeight = Screen.height;
                    float lastBottom = -1f;
                    bool lastCompact = false, lastMinimal = false;
                    void UpdateKeyboardLayout()
                    {
                        if (closing || overlay.layout.height <= 0 || overlay.panel == null) return;
                        float? keyboardTop = null;
#if UNITY_EDITOR
                        keyboardTop = SmsKeyboardTopForReview?.Invoke(overlay);
#elif UNITY_ANDROID
                        if (TouchScreenKeyboard.visible)
                        {
                            Rect area = TouchScreenKeyboard.area;
                            if (area.height > 0 && area.yMin > 0)
                                keyboardTop = RuntimePanelUtils.ScreenToPanel(overlay.panel, new Vector2(0, area.yMin)).y;
                            else if (Screen.height >= unoccludedScreenHeight * 0.92f)
                            {
                                float visible = AndroidNative.KeyboardVisibleFraction();
                                float top = Screen.height * (visible < 0.94f ? visible : 0.50f);
                                keyboardTop = RuntimePanelUtils.ScreenToPanel(overlay.panel, new Vector2(0, top)).y;
                            }
                            else keyboardTop = overlay.worldBound.yMax;
                        }
                        else unoccludedScreenHeight = Screen.height;
#endif
                        float bottom = keyboardTop.HasValue
                            ? Mathf.Clamp(overlay.layout.height - overlay.WorldToLocal(new Vector2(overlay.worldBound.xMin, keyboardTop.Value)).y, 0, overlay.layout.height)
                            : 0;
                        bool compact = keyboardTop.HasValue;
                        bool minimal = compact && overlay.layout.height - bottom < 250;
                        if (Mathf.Abs(lastBottom - bottom) < 0.5f && compact == lastCompact && minimal == lastMinimal) return;
                        lastBottom = bottom;
                        lastCompact = compact;
                        lastMinimal = minimal;
                        viewport.style.bottom = bottom;
                        heading.style.display = compact ? DisplayStyle.None : DisplayStyle.Flex;
                        smsExtras.style.display = minimal ? DisplayStyle.None : DisplayStyle.Flex;
                        bar.style.display = minimal ? DisplayStyle.None : DisplayStyle.Flex;
                        bar.style.height = compact ? 44 : 64;
                        card.style.paddingBottom = compact ? 12 : 26;
                        card.style.paddingTop = minimal ? 12 : 0;
                    }

#if UNITY_ANDROID || UNITY_EDITOR
                    input.schedule.Execute(UpdateKeyboardLayout).Every(32);
#endif
                    overlay.Focus();
                    RevealBody();
                }
            }

            void ShowPassword(AccountProfile profile)
            {
                AddVerificationHeading("确认是你", "输入这台平板的小米账号密码，再完成游戏内短信验证。");
                var password = new TextField("本机账号密码") { name = "tablet-xiaomi-signin-password", isPasswordField = true, maxLength = AccountService.MaxPasswordLength };
                TabletChineseInputRules.Preserve(password);
                body.Add(password);
                var status = Text("", 13, false, new Color(0.68f, 0.18f, 0.16f));
                body.Add(status);
                var submit = TextButton("下一步", true, () =>
                {
                    if (!AccountService.VerifyPassword(password.value)) { status.text = "本机账号密码不匹配。"; return; }
                    password.SetValueWithoutNotify("");
                    ShowPhone(profile);
                });
                submit.name = "tablet-xiaomi-signin-verify-password";
                VerificationActions().Add(submit);
                overlay.Focus();
                RevealBody();
            }

            void ShowChooser()
            {
                body.Clear();
                var p = AccountService.Profile;
                var title = Text("使用小米账号登录", 24, true, Ink, TextAnchor.MiddleCenter);
                title.style.marginTop = 6;
                body.Add(title);
                var sub = Text(p == null ? "这台平板还没有小米账号" : "选择账号以继续使用「" + appName + "」", 14, false, Soft, TextAnchor.MiddleCenter);
                sub.style.marginTop = 8; sub.style.marginBottom = 22;
                body.Add(sub);

                if (p == null)
                {
                    var tip = Text("请先在“设置 → 小米账号”里注册，之后各个应用都可以用它登录。", 14, false, Ink);
                    tip.style.marginBottom = 22;
                    body.Add(tip);
                    var rowEnd = new VisualElement(); rowEnd.style.flexDirection = FlexDirection.Row; rowEnd.style.justifyContent = Justify.FlexEnd;
                    rowEnd.Add(TextButton("知道了", true, () => Finish(false)));
                    body.Add(rowEnd);
                    return;
                }

                var row = new Button(() => ShowConsent(p)) { name = "tablet-xiaomi-signin-account" };
                row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center;
                row.style.height = 72;
                row.style.marginLeft = -32; row.style.marginRight = -32; row.style.marginTop = 0; row.style.marginBottom = 0;
                row.style.paddingLeft = 32; row.style.paddingRight = 32;
                row.style.backgroundColor = Color.clear;
                row.style.borderLeftWidth = row.style.borderRightWidth = 0;
                row.style.borderTopWidth = row.style.borderBottomWidth = 1;
                row.style.borderTopColor = row.style.borderBottomColor = Line;
                row.style.borderTopLeftRadius = row.style.borderTopRightRadius = row.style.borderBottomLeftRadius = row.style.borderBottomRightRadius = 0;
                var av = Avatar(p, 40); av.style.marginRight = 14; av.pickingMode = PickingMode.Ignore;
                row.Add(av);
                var col = new VisualElement { pickingMode = PickingMode.Ignore }; col.style.flexGrow = 1;
                col.Add(Text(p.nickname, 16, true, Ink));
                var phone = Text(AccountService.MaskedPhone(p), 13, false, Soft); phone.style.marginTop = 2;
                col.Add(phone);
                row.Add(col);
                body.Add(row);

                var foot = Text("继续即表示你同意把昵称与头像提供给「" + appName + "」。账号资料只保存在这台平板上。", 12, false, Soft);
                foot.style.marginTop = 18;
                body.Add(foot);
            }

            void ShowConsent(AccountProfile p)
            {
                if (closing) return;
                body.Clear();
                var chip = new VisualElement { pickingMode = PickingMode.Ignore };
                chip.style.flexDirection = FlexDirection.Row; chip.style.alignItems = Align.Center; chip.style.alignSelf = Align.Center;
                chip.style.paddingLeft = 6; chip.style.paddingRight = 16; chip.style.paddingTop = 6; chip.style.paddingBottom = 6;
                chip.style.borderTopWidth = chip.style.borderBottomWidth = chip.style.borderLeftWidth = chip.style.borderRightWidth = 1;
                chip.style.borderTopColor = chip.style.borderBottomColor = chip.style.borderLeftColor = chip.style.borderRightColor = Line;
                chip.style.borderTopLeftRadius = chip.style.borderTopRightRadius = chip.style.borderBottomLeftRadius = chip.style.borderBottomRightRadius = 22;
                var av = Avatar(p, 28); av.style.marginRight = 10; chip.Add(av);
                chip.Add(Text(p.nickname, 14, false, Ink));
                chip.style.marginTop = 6;
                body.Add(chip);

                var appBadge = Text(appName.Substring(0, 1), 22, true, Color.white, TextAnchor.MiddleCenter);
                appBadge.style.width = 52; appBadge.style.height = 52; appBadge.style.alignSelf = Align.Center; appBadge.style.marginTop = 20;
                appBadge.style.backgroundColor = appColor;
                appBadge.style.borderTopLeftRadius = appBadge.style.borderTopRightRadius = 14;
                appBadge.style.borderBottomLeftRadius = appBadge.style.borderBottomRightRadius = 14;
                body.Add(appBadge);

                var title = Text("「" + appName + "」想要访问你的小米账号", 20, true, Ink, TextAnchor.MiddleCenter);
                title.style.marginTop = 14; title.style.marginBottom = 18;
                body.Add(title);

                var lead = Text("这会让「" + appName + "」：", 14, false, Soft);
                lead.style.marginBottom = 10;
                body.Add(lead);
                string profileAccess = verification == Verification.PasswordThenPhone
                    ? "使用你的昵称作为新建笔记的署名"
                    : "查看你的昵称和头像";
                foreach (var s in new[] { profileAccess, "在这台平板上记住你的登录状态" })
                {
                    var item = new VisualElement { pickingMode = PickingMode.Ignore };
                    item.style.flexDirection = FlexDirection.Row; item.style.alignItems = Align.Center; item.style.marginBottom = 8;
                    item.Add(new TabletIconElement(TabletIconKind.Check, 16, Blue) { pickingMode = PickingMode.Ignore });
                    var t = Text(s, 14, false, Ink); t.style.marginLeft = 10;
                    item.Add(t);
                    body.Add(item);
                }
                var note = Text("不会共享你的手机号和密码，也不会发送到其他地方。随时可以在应用里退出登录。", 12, false, Soft);
                note.style.marginTop = 8; note.style.marginBottom = 22;
                body.Add(note);

                var buttons = new VisualElement(); buttons.style.flexDirection = FlexDirection.Row; buttons.style.justifyContent = Justify.FlexEnd;
                buttons.Add(TextButton("取消", false, () => Finish(false)));
                var allow = TextButton(verification == Verification.Consent ? "允许" : "继续验证", true, () =>
                {
                    if (verification == Verification.PasswordThenPhone) ShowPassword(p);
                    else if (verification == Verification.Phone) ShowPhone(p);
                    else Grant();
                });
                allow.name = "tablet-xiaomi-signin-allow";
                buttons.Add(allow);
                body.Add(buttons);
                overlay.Focus();
                RevealBody();
            }

            ShowChooser();

            overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay) Finish(false); });
            overlay.RegisterCallback<ClickEvent>(e => { if (closing) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
            overlay.RegisterCallback<KeyDownEvent>(e =>
            {
                if (closing && e.keyCode != KeyCode.Escape) e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);

            void ShowRestingPose(int ms)
            {
                Motion(overlay, ms == 0 ? 0 : 160, EasingMode.EaseOut, "background-color");
                Motion(card, ms, EasingMode.EaseOutCubic, "opacity", "scale", "translate");
                overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.42f);
                card.style.opacity = 1;
                card.style.scale = new Scale(Vector3.one);
                card.style.translate = new Translate(0, 0);
            }

            void ApplyReducedMotion()
            {
                if (!TabletTheme.ReduceMotion) return;
                if (closing) { Complete(true); return; }
                ShowRestingPose(0);
                Motion(body, 0, EasingMode.EaseOut, "opacity", "translate");
                body.style.opacity = 1;
                body.style.translate = new Translate(0, 0);
            }

            overlay.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                TabletTheme.Changed -= ApplyReducedMotion;
                Complete(false);
            });
            active = overlay;
            cancelActive = immediate => Finish(false, immediate);
            root.Add(overlay);
            overlay.BringToFront();
            overlay.Focus();
            TabletTheme.Changed += ApplyReducedMotion;
            if (animate) overlay.schedule.Execute(() =>
            {
                if (!closing) ShowRestingPose(TabletTheme.MotionMs(220));
            }).StartingIn(16);
            return overlay;
        }
    }
}

using System;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Characters;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Theme = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.World
{
    [DefaultExecutionOrder(-65)]
    [DisallowMultipleComponent]
    public sealed class WorldActionWheel : MonoBehaviour
    {
        const float Diameter = 384f;
        const float Outer = 180f;
        const float Inner = 62f;
        static readonly Vector2 Center = Vector2.one * (Diameter * .5f);
        readonly struct Entry
        {
            public readonly string Label;
            public readonly Func<bool> Play;

            public Entry(string label, Func<bool> play)
            {
                Label = label;
                Play = play;
            }
        }

        WufengCorridorTrainBridge bridge;
        VisualElement launcherHost, plate;
        Label status;
        Button confirm;
        Button[] sectors;
        InteractPanel panel;
        Entry[] entries;
        int selected;
        float statusUntil;
        SuiyueFaceController nearbySuiyue;
        bool showingSuiyue, showingXingning, useLeftHand;
        XingningHands nearbyXingning;
        static bool pendingToggle;

        public static void RequestToggle() => pendingToggle = true;

        bool Available => bridge.IsWorldWalking && bridge.WalkingProtagonist != null && !bridge.IsBoarding &&
            !bridge.IsFreeFlying && !CabDerailment.Active && bridge.ActiveTraversal == WorldTraversalKind.None;

        void Awake() => bridge = GetComponent<WufengCorridorTrainBridge>();

        void Update()
        {
            if (!Available || InteractPanel.ExternalShown)
            {
                Close();
                if (launcherHost != null) launcherHost.style.display = DisplayStyle.None;
                return;
            }

            if (launcherHost == null) BuildLauncher();
            var keys = Keyboard.current;
            var gp = Gamepad.current;
            bool toggleReq = pendingToggle;
            pendingToggle = false;

            if (panel == null)
            {
                launcherHost.style.display = (InteractPanel.ModalShown || CorridorMobileGamepadInput.IsTouchHudVisible) ? DisplayStyle.None : DisplayStyle.Flex;
                if (statusUntil > 0f && Time.unscaledTime >= statusUntil)
                {
                    status.text = "";
                    statusUntil = 0f;
                }
                bool openPressed = toggleReq || keys?.kKey.wasPressedThisFrame == true || (gp != null && gp.leftShoulder.wasPressedThisFrame);
                if (openPressed && !InteractPanel.ModalShown) Open();
                return;
            }

            if (toggleReq || keys?.escapeKey.wasPressedThisFrame == true || keys?.kKey.wasPressedThisFrame == true || (gp != null && gp.buttonEast.wasPressedThisFrame))
            {
                Close();
                return;
            }
            float delta = Mouse.current?.scroll.ReadValue().y ?? 0f;
            if (Mathf.Abs(delta) > .01f) Select((selected + (delta < 0f ? 1 : entries.Length - 1)) % entries.Length);
            if (gp != null)
            {
                if (gp.dpad.right.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame)
                    Select((selected + 1) % entries.Length);
                else if (gp.dpad.left.wasPressedThisFrame || gp.leftShoulder.wasPressedThisFrame)
                    Select((selected + entries.Length - 1) % entries.Length);
            }
            if (keys?.enterKey.wasPressedThisFrame == true || keys?.numpadEnterKey.wasPressedThisFrame == true || (gp != null && gp.buttonSouth.wasPressedThisFrame))
            {
                Activate(selected);
                return;
            }
            panel.Refresh();
        }

        void BuildLauncher()
        {
            launcherHost = Theme.Absolute();
            launcherHost.style.right = 28;
            launcherHost.style.bottom = 30;
            launcherHost.style.alignItems = Align.FlexEnd;
            InteractLayer.Sheet("world-action-launcher", InteractLayer.Hud + 1).Add(launcherHost);
            status = Theme.Label("", Theme.Small);
            launcherHost.Add(status);
            var launch = MakeButton("动作  K", Open);
            launch.name = "world-action-open";
            launch.style.width = 132;
            launch.style.height = 52;
            launch.style.marginTop = 5;
            launcherHost.Add(launch);
            InteractPanel.Pressable(launch);
        }

        void Open()
        {
            if (!Available || InteractPanel.ModalShown) return;
            nearbySuiyue = null;
            float bestDistance = 9f;
            foreach (var face in FindObjectsByType<SuiyueFaceController>(FindObjectsInactive.Exclude))
            {
                float distance = (face.transform.position - bridge.PlayerFeetPosition).sqrMagnitude;
                if (!face.isActiveAndEnabled || distance > bestDistance) continue;
                nearbySuiyue = face;
                bestDistance = distance;
            }
            nearbyXingning = null;
            bestDistance = 9f;
            foreach (var hands in FindObjectsByType<XingningHands>(FindObjectsInactive.Exclude))
            {
                float distance = (hands.transform.position - bridge.PlayerFeetPosition).sqrMagnitude;
                if (!hands.isActiveAndEnabled || distance > bestDistance) continue;
                nearbyXingning = hands;
                bestDistance = distance;
            }
            ShowWheel(false);
        }

        void ShowWheel(bool suiyue, bool xingning = false)
        {
            panel?.Remove();
            launcherHost.style.display = DisplayStyle.None;
            showingSuiyue = suiyue;
            showingXingning = xingning;
            Entry Gesture(string label, SharedHandPose pose) => new Entry(label, () =>
                nearbyXingning && (nearbyXingning.transform.position-bridge.PlayerFeetPosition).sqrMagnitude <= 9f &&
                nearbyXingning.Play(pose,useLeftHand));
            entries = xingning ? new[]
            {
                Gesture("伸掌",SharedHandPose.OpenPalm), Gesture("握拳",SharedHandPose.Fist),
                Gesture("竖中指",SharedHandPose.MiddleFinger), Gesture("指向",SharedHandPose.Point),
                Gesture("点赞",SharedHandPose.ThumbsUp), Gesture("比耶",SharedHandPose.Victory),
                Gesture("捏取",SharedHandPose.Pinch), Gesture("握持",SharedHandPose.PowerGrip)
            } : suiyue ? new[]
            {
                new Entry("挥手", WaveSuiyue), new Entry("浅笑", () => Emote(SuiyueEmotion.Happy)),
                new Entry("惊讶", () => Emote(SuiyueEmotion.Surprised)), new Entry("恢复自然", () => Emote(SuiyueEmotion.Neutral)),
            } : new[]
            {
                new Entry("右手伸掌", () => bridge.TryShowOpenPalm()),
                new Entry("左手伸掌", () => bridge.TryShowOpenPalm(true)),
                new Entry("竖中指", bridge.TryShowMiddleFinger),
                new Entry(CorridorUmbrella.Current != null && CorridorUmbrella.Current.IsOpen ? "收伞" : "撑伞",
                    () => { var u = CorridorUmbrella.EnsureInScene(); u.Toggle(); return true; }),
            };

            panel = new InteractPanel(PanelDock.Center, 470f, xingning ? (useLeftHand ? "苏星柠 · 左手" : "苏星柠 · 右手") : suiyue ? "岁月 · 动作" : "动作轮盘").Window(Close, escape: false);
            if (nearbySuiyue != null)
            {
                var target = MakeButton(suiyue ? "切换到自己" : "切换到岁月", () => ShowWheel(!showingSuiyue));
                target.name = "world-action-target";
                target.style.alignSelf = Align.Center;
                target.style.height = 38f;
                target.style.paddingLeft = target.style.paddingRight = 15f;
                panel.Body.Add(target);
            }
            if (nearbyXingning)
            {
                var target = MakeButton(xingning ? "切换到自己" : "切换到苏星柠", () => ShowWheel(false,!showingXingning));
                target.name = "world-action-xingning";
                target.style.alignSelf = Align.Center;
                panel.Body.Add(target);
                if (xingning)
                {
                    var swap = MakeButton(useLeftHand ? "改用右手" : "改用左手", () =>
                    {
                        useLeftHand = !useLeftHand;
                        ShowWheel(false,true);
                    });
                    swap.style.alignSelf = Align.Center;
                    panel.Body.Add(swap);
                }
            }
            plate = Theme.Box();
            plate.style.width = plate.style.height = Diameter;
            plate.style.alignSelf = Align.Center;
            plate.generateVisualContent += DrawPlate;
            panel.Body.Add(plate);
            sectors = new Button[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                int index = i;
                var button = MakeButton(entries[index].Label, () => Activate(index));
                button.name = $"world-action-sector-{i}";
                button.RegisterCallback<PointerEnterEvent>(_ => Select(index));
                var position = Center + Direction(i) * 121f;
                Place(button, position, xingning ? 84f : 120f, 45f);
                plate.Add(button);
                sectors[i] = button;
            }
            confirm = MakeButton("", () => Activate(selected));
            confirm.name = "world-action-confirm";
            Place(confirm, Center, 92f, 92f);
            Theme.Round(confirm, 46f);
            plate.Add(confirm);
            var hint = Theme.Label("滚轮选择 · 点击或回车执行", Theme.Small, Theme.TextSoft);
            hint.style.alignSelf = Align.Center;
            panel.Body.Add(hint);
            Select(0);
        }

        bool Emote(SuiyueEmotion emotion)
        {
            if (nearbySuiyue == null || !nearbySuiyue.isActiveAndEnabled) return false;
            nearbySuiyue.SetEmotion(emotion);
            return true;
        }

        bool WaveSuiyue()
        {
            var actor = nearbySuiyue != null ? nearbySuiyue.GetComponent<Animator>() : null;
            if (actor == null || !actor.HasState(0, Animator.StringToHash("Base Layer.Wave"))) return false;
            actor.SetTrigger("Wave");
            return true;
        }

        void Select(int index)
        {
            selected = index;
            for (int i = 0; i < sectors.Length; i++)
                sectors[i].style.backgroundColor = i == selected ? new Color(.13f, .34f, .37f, .96f) : new Color(.08f, .13f, .20f, .85f);
            confirm.text = "执行";
            confirm.tooltip = entries[index].Label;
            plate.MarkDirtyRepaint();
        }

        void Activate(int index)
        {
            bool played = Available && entries[index].Play();
            Close();
            if (!played)
            {
                status.text = showingSuiyue || showingXingning ? "当前无法执行" : "请站稳后再试";
                statusUntil = Time.unscaledTime + 2f;
            }
        }

        Vector2 Direction(float index)
        {
            float radians = index * 2f * Mathf.PI / entries.Length;
            return new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
        }

        void DrawPlate(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            for (int i = 0; i < entries.Length; i++)
            {
                const int Steps = 24;
                painter.BeginPath();
                for (int j = 0; j <= Steps; j++)
                {
                    var point = Center + Direction(i + Mathf.Lerp(-.48f, .48f, j / (float)Steps)) * Outer;
                    if (j == 0) painter.MoveTo(point); else painter.LineTo(point);
                }
                for (int j = Steps; j >= 0; j--)
                    painter.LineTo(Center + Direction(i + Mathf.Lerp(-.46f, .46f, j / (float)Steps)) * Inner);
                painter.ClosePath();
                painter.fillColor = i == selected ? new Color(.12f, .28f, .32f, .97f) : new Color(.05f, .09f, .15f, .91f);
                painter.strokeColor = Theme.Fade(i == selected ? Theme.Accent : Theme.Text, i == selected ? .82f : .22f);
                painter.lineWidth = i == selected ? 2f : 1f;
                painter.Fill();
                painter.Stroke();
            }
        }

        static void Place(VisualElement element, Vector2 position, float width, float height)
        {
            element.style.position = Position.Absolute;
            element.style.left = position.x - width * .5f;
            element.style.top = position.y - height * .5f;
            element.style.width = width;
            element.style.height = height;
        }

        static Button MakeButton(string text, Action action)
        {
            var button = new Button { text = text, clickable = null };
            button.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                evt.StopPropagation();
                action();
            }, TrickleDown.TrickleDown);
            button.RegisterCallback<NavigationSubmitEvent>(evt =>
            {
                evt.StopPropagation();
                action();
            });
            button.style.color = Theme.Text;
            button.style.backgroundColor = new Color(.08f, .14f, .22f, .94f);
            button.style.fontSize = Theme.Body;
            button.style.marginLeft = button.style.marginRight = button.style.marginTop = button.style.marginBottom = 0f;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = Theme.Fade(Theme.Accent, .52f);
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1f;
            Theme.Round(button, 14f);
            return button;
        }

        void Close()
        {
            panel?.Remove();
            panel = null;
        }

        void OnDisable()
        {
            Close();
            launcherHost?.RemoveFromHierarchy();
            launcherHost = null;
        }
    }
}

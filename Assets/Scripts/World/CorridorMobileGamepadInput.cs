using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰 3D 走廊手机端触控 HUD 与安卓/PC 手柄深度适配：
    /// 1) 触控 ↔ 手柄无缝热切换：触摸屏幕立即切回触控态，按下手柄按键/摇杆自动隐藏触控 HUD；
    /// 2) 全屏非阻塞单指滑动视角（驾驶/车内/车外通用）+ 双指捏合缩放第三人称镜距；
    /// 3) 大尺寸人体工学虚拟摇杆（外推疾跑、上拉锁定疾跑）+ 极简交互/跳跃双钮；
    /// 4) 驾驶模式采用左右垂直推杆滑块（牵引 0~8 级、制动 6 档）+ 极简底部胶囊（启机/换向/鸣笛）。
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class CorridorMobileGamepadInput : MonoBehaviour
    {
        const string TouchHudPref = "Wufeng.TouchHud.v1";
        const float StickDeadzone = 0.15f;
        const float JoyRadius = 78f;
        const float LookDragThresholdPx = 6f;
        const float SliderTravel = 152f; // 216 track - 38 thumb - 26 padding

        public static Vector2 MoveAxis { get; private set; }
        public static bool SprintHeld { get; private set; }
        public static bool SprintPressed { get; private set; }
        public static float ThirdPersonZoomDelta { get; private set; }
        public static bool IsGamepadActive { get; private set; }
        public static bool IsTouchHudVisible { get; private set; }
        public static bool IsTouchOnlyMode => Application.isMobilePlatform && !IsGamepadActive;

        static Vector2 pendingLookDelta;
        static bool pendingJump;
        static bool pendingCabJump;   // 车厢内的跳跃：由 SyncVirtualCabKeys 合成一帧空格，交给车厢步行器
        static bool pendingInteract;
        static bool pendingBoardToggle;
        static bool pendingViewToggle;
        static bool pendingMouseScaleToggle;

        static bool? forceTouchHud;
        public static bool ForceTouchHud
        {
            get => forceTouchHud ??= PlayerPrefs.GetInt(TouchHudPref, (Application.isMobilePlatform || Touchscreen.current != null) ? 1 : 0) == 1;
            set
            {
                forceTouchHud = value;
                PlayerPrefs.SetInt(TouchHudPref, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static Vector2 ConsumeLookDelta() { var d = pendingLookDelta; pendingLookDelta = Vector2.zero; return d; }
        public static bool ConsumeJumpPressed() { bool v = pendingJump; pendingJump = false; return v; }
        public static bool ConsumeInteractPressed() { bool v = pendingInteract; pendingInteract = false; return v; }
        public static bool ConsumeBoardTogglePressed() { bool v = pendingBoardToggle; pendingBoardToggle = false; return v; }
        public static bool ConsumeViewTogglePressed() { bool v = pendingViewToggle; pendingViewToggle = false; return v; }
        public static bool ConsumeMouseScaleTogglePressed() { bool v = pendingMouseScaleToggle; pendingMouseScaleToggle = false; return v; }

        public static bool TryHandleBackExternal()
        {
            if (WufengManagementUI.IsOpen)
            {
                WufengManagementUI.Close();
                return true;
            }
            var explore = FindAnyObjectByType<WufengCorridorExploreUI>();
            if (explore != null && explore.DrawerOpen)
            {
                explore.DrawerOpen = false;
                return true;
            }
            return false;
        }

        WufengCorridorTrainBridge bridge;
        CabEngineState engineState;
        AtoCameraViews atoViews;
        WufengCorridorExploreUI exploreUi;
        CabSideDoor[] sideDoors;
        Keyboard virtualKeyboard;
        bool virtualKeysHeld;
        float nextThrottleRepeatTime;
        float rumbleStopTime;
        float lastPinchDistance = -1f;

        // Joystick 3-tier gait state: 0 = Walk, 1 = 疾跑 (Run), 2 = 超级疾跑 (Sprint)
        int touchGaitTier;
        bool touchSuperLocked;
        bool pendingSprintPulse;
        float queuedSecondSprintTime = -1f;

        // In-world edge-swipe back for 3D drawers / management UI
        int worldBackTouchId = -1;
        Vector2 worldBackStartPos;
        bool worldBackFromLeft;

        // Touch HUD elements
        VisualElement hudSheet;
        VisualElement safeContainer;
        VisualElement joyPad;
        VisualElement joyBase;
        VisualElement joyKnob;
        VisualElement sprintBadge;
        Label sprintBadgeLabel;
        VisualElement walkControls;
        VisualElement driveControls;
        VisualElement actionBtn;
        Label interactLabel;
        Label reverserLabel;
        Label prepBtnLabel;
        VisualElement interactBtn;
        VisualElement prepBtn;

        // Driving vertical sliders
        VisualElement throttleTrack;
        VisualElement throttleThumb;
        Label throttleValLabel;
        int throttlePointerId = -1;

        VisualElement brakeTrack;
        VisualElement brakeThumb;
        Label brakeValLabel;
        int brakePointerId = -1;

        int reverserPointerId = -1;
        float reverserStartX;
        bool reverserSwiped;

        int joyPointerId = -1;
        Vector2 joyOriginPanel;
        Vector2 touchMoveAxis;

        // Full-screen non-blocking camera look state
        int lookTouchId = -1;
        Vector2 lookStartScreenPos;
        Vector2 lastLookScreenPos;
        bool lookDragging;

        void Awake()
        {
            bridge = GetComponent<WufengCorridorTrainBridge>();
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
#endif
        }

        void OnDisable() => StopRumble();

        void OnDestroy()
        {
            ReleaseVirtualCabKeys();
            if (virtualKeyboard != null)
            {
                InputSystem.RemoveDevice(virtualKeyboard);
                virtualKeyboard = null;
            }
            StopRumble();
            if (hudSheet != null) hudSheet.RemoveFromHierarchy();
            MoveAxis = Vector2.zero;
            SprintHeld = false;
            SprintPressed = false;
            ThirdPersonZoomDelta = 0f;
            pendingLookDelta = Vector2.zero;
            IsGamepadActive = false;
            IsTouchHudVisible = false;
            AndroidGamepadRuntime.SuppressGlobalCursor = false;
        }

        void Update()
        {
            if (bridge == null) bridge = GetComponent<WufengCorridorTrainBridge>();
            if (engineState == null) engineState = FindAnyObjectByType<CabEngineState>();
            if (atoViews == null) atoViews = FindAnyObjectByType<AtoCameraViews>();
            if (exploreUi == null) exploreUi = GetComponent<WufengCorridorExploreUI>() ?? FindAnyObjectByType<WufengCorridorExploreUI>();
            if (sideDoors == null || sideDoors.Length == 0)
                sideDoors = FindObjectsByType<CabSideDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            if (rumbleStopTime > 0f && Time.unscaledTime >= rumbleStopTime)
                StopRumble();

            // 触摸屏幕立即切回触控态
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
                IsGamepadActive = false;

            MoveAxis = Vector2.zero;
            SprintHeld = false;
            SprintPressed = false;
            ThirdPersonZoomDelta = 0f;

            PollGamepad();
            UpdateHudTouchOwnership();
            StepPinchZoom();
            StepWorldEdgeBack();
            UpdateTouchHud();
            StepTouchCameraLook();

            if (touchMoveAxis.sqrMagnitude > 0.001f)
            {
                Vector2 combined = MoveAxis + touchMoveAxis;
                if (combined.sqrMagnitude > 1f) combined.Normalize();
                MoveAxis = combined;
            }

            if (queuedSecondSprintTime > 0f && Time.unscaledTime >= queuedSecondSprintTime)
            {
                queuedSecondSprintTime = -1f;
                pendingSprintPulse = true;
            }

            bool touchSprint = (touchGaitTier > 0 || touchSuperLocked) && touchMoveAxis.sqrMagnitude > 0.04f;
            if (touchSprint && (bridge == null || !bridge.IsMouseScale))
                SprintHeld = true;
            if (pendingSprintPulse)
            {
                SprintPressed = true;
                pendingSprintPulse = false;
            }

            SyncVirtualCabKeys();
        }

        void LateUpdate()
        {
            // 非车外步行（驾驶座或车厢走动）时，把单指滑屏视角直接应用到主相机
            if (bridge != null && bridge.IsWorldWalking) return;
            if (InteractPanel.ModalShown || GameMainUI.OverlayActive || CabDerailment.Active) return;
            if (pendingLookDelta.sqrMagnitude <= 0.00001f) return;

            var cam = Camera.main;
            if (cam == null) return;
            Vector2 d = ConsumeLookDelta();
            var e = cam.transform.localEulerAngles;
            float pitch = e.x > 180f ? e.x - 360f : e.x;
            cam.transform.localRotation = Quaternion.Euler(Mathf.Clamp(pitch - d.y, -75f, 75f), e.y + d.x, 0f);
        }

        bool IsCabInteriorWalking =>
            (bridge == null || !bridge.IsWorldWalking) &&
            atoViews != null && !atoViews.Driving && !atoViews.Seated;

        void SyncVirtualCabKeys()
        {
            if (!Application.isMobilePlatform && !IsGamepadActive)           // 手柄走车厢也靠这套虚拟按键驱动车厢步行
            {
                ReleaseVirtualCabKeys();                                     // 手柄拔掉时把合成的 WASD 松开，免得人物一直走
                return;
            }
            bool cabWalk = IsCabInteriorWalking && !InteractPanel.ModalShown && !GameMainUI.OverlayActive;
            bool cabJump = cabWalk && pendingCabJump;
            pendingCabJump = false;   // 不在车厢里按下的跳跃不留存，免得出车后意外起跳
            if (!cabWalk || (MoveAxis.sqrMagnitude < 0.04f && !cabJump))
            {
                ReleaseVirtualCabKeys();
                return;
            }

            var kb = Keyboard.current ?? virtualKeyboard;
            if (kb == null)
            {
                virtualKeyboard = InputSystem.AddDevice<Keyboard>("MobileVirtualKeyboard");
                kb = virtualKeyboard;
            }
            if (kb == null) return;

            var ks = new KeyboardState();
            ks.Set(Key.W, MoveAxis.y > 0.25f);
            ks.Set(Key.S, MoveAxis.y < -0.25f);
            ks.Set(Key.D, MoveAxis.x > 0.25f);
            ks.Set(Key.A, MoveAxis.x < -0.25f);
            ks.Set(Key.LeftShift, touchGaitTier > 0 || touchSuperLocked || SprintHeld);   // SprintHeld 含手柄右肩键
            ks.Set(Key.Space, cabJump);
            InputSystem.QueueStateEvent(kb, ks);
            virtualKeysHeld = true;
        }

        void ReleaseVirtualCabKeys()
        {
            if (!virtualKeysHeld) return;
            virtualKeysHeld = false;
            var kb = Keyboard.current ?? virtualKeyboard;
            if (kb == null) return;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
        }

        void StepWorldEdgeBack()
        {
            if (GameMainUI.OverlayActive)
            {
                worldBackTouchId = -1;
                return;
            }
            bool modalOpen = WufengManagementUI.IsOpen || (exploreUi != null && exploreUi.DrawerOpen);
            if (!modalOpen)
            {
                worldBackTouchId = -1;
                return;
            }

            if (Application.isMobilePlatform && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (WufengManagementUI.IsOpen) WufengManagementUI.Close();
                else if (exploreUi != null && exploreUi.DrawerOpen) exploreUi.DrawerOpen = false;
                AndroidNative.HapticTick();
                return;
            }

            if (Touchscreen.current == null)
            {
                worldBackTouchId = -1;
                return;
            }

            var touches = Touchscreen.current.touches;
            if (worldBackTouchId >= 0)
            {
                for (int i = 0; i < touches.Count; i++)
                {
                    var t = touches[i];
                    if (t.touchId.ReadValue() != worldBackTouchId) continue;
                    Vector2 pos = t.position.ReadValue();
                    if (!t.press.isPressed)
                    {
                        Vector2 delta = pos - worldBackStartPos;
                        bool ok = (worldBackFromLeft ? delta.x >= 52f : delta.x <= -52f) &&
                                  Mathf.Abs(delta.x) > Mathf.Abs(delta.y) * 1.15f;
                        worldBackTouchId = -1;
                        if (ok)
                        {
                            if (WufengManagementUI.IsOpen) WufengManagementUI.Close();
                            else if (exploreUi != null && exploreUi.DrawerOpen) exploreUi.DrawerOpen = false;
                        }
                    }
                    return;
                }
                worldBackTouchId = -1;
                return;
            }

            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                if (!t.press.wasPressedThisFrame) continue;
                Vector2 pos = t.position.ReadValue();
                if (pos.x <= 64f || pos.x >= Screen.width - 64f)
                {
                    worldBackTouchId = t.touchId.ReadValue();
                    worldBackStartPos = pos;
                    worldBackFromLeft = pos.x <= 64f;
                    break;
                }
            }
        }

        // 按下时落在摇杆/按钮等 HUD 上的触点归 HUD 所有，直到抬起：它们不参与转视角和双指捏合判定
        readonly HashSet<int> hudOwnedTouches = new HashSet<int>();

        void UpdateHudTouchOwnership()
        {
            var ts = Touchscreen.current;
            if (ts == null) { hudOwnedTouches.Clear(); return; }
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                int id = t.touchId.ReadValue();
                if (!t.press.isPressed) { hudOwnedTouches.Remove(id); continue; }
                if (!t.press.wasPressedThisFrame || hudSheet?.panel == null) continue;
                Vector2 pos = t.position.ReadValue();
                Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(hudSheet.panel, new Vector2(pos.x, Screen.height - pos.y));
                if (hudSheet.panel.Pick(panelPos) != null || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(id)))
                    hudOwnedTouches.Add(id);
            }
        }

        void StepTouchCameraLook()
        {
            if (!IsTouchHudVisible || Touchscreen.current == null || hudSheet?.panel == null)
            {
                lookTouchId = -1;
                lookDragging = false;
                return;
            }

            var touches = Touchscreen.current.touches;
            int pressedCount = 0;
            for (int i = 0; i < touches.Count; i++)
                if (touches[i].press.isPressed && !hudOwnedTouches.Contains(touches[i].touchId.ReadValue())) pressedCount++;

            // 双指捏合缩放时取消单指转视角，防止镜头乱甩
            if (pressedCount >= 2)
            {
                lookTouchId = -1;
                lookDragging = false;
                return;
            }

            if (lookTouchId >= 0)
            {
                bool found = false;
                for (int i = 0; i < touches.Count; i++)
                {
                    var t = touches[i];
                    if (t.touchId.ReadValue() != lookTouchId) continue;
                    found = true;
                    if (!t.press.isPressed)
                    {
                        lookTouchId = -1;
                        lookDragging = false;
                        break;
                    }

                    Vector2 pos = t.position.ReadValue();
                    Vector2 delta = pos - lastLookScreenPos;
                    lastLookScreenPos = pos;

                    if (!lookDragging)
                    {
                        if (Vector2.Distance(pos, lookStartScreenPos) >= LookDragThresholdPx)
                            lookDragging = true;
                    }
                    else
                    {
                        pendingLookDelta += new Vector2(delta.x * 0.22f, delta.y * 0.18f);
                    }
                    break;
                }
                if (!found)
                {
                    lookTouchId = -1;
                    lookDragging = false;
                }
                return;
            }

            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                if (!t.press.wasPressedThisFrame) continue;
                int id = t.touchId.ReadValue();
                Vector2 pos = t.position.ReadValue();

                // 跳过落在任何交互 UI 上的触点，确保 3D 按钮与驾驶台开关点击不被抢占
                Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(hudSheet.panel, new Vector2(pos.x, Screen.height - pos.y));
                if (hudSheet.panel.Pick(panelPos) != null) continue;
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(id)) continue;

                lookTouchId = id;
                lookStartScreenPos = pos;
                lastLookScreenPos = pos;
                lookDragging = false;
                break;
            }
        }

        void StepPinchZoom()
        {
            if (bridge == null || !bridge.IsWorldWalking || !bridge.IsThirdPerson || Touchscreen.current == null)
            {
                lastPinchDistance = -1f;
                return;
            }
            var touches = Touchscreen.current.touches;
            int pa = -1, pb = -1;                               // 只取不属于 HUD 的前两个按下的触点
            for (int i = 0; i < touches.Count && pb < 0; i++)
            {
                if (!touches[i].press.isPressed || hudOwnedTouches.Contains(touches[i].touchId.ReadValue())) continue;
                if (pa < 0) pa = i; else pb = i;
            }
            if (pb >= 0)
            {
                float dist = Vector2.Distance(touches[pa].position.ReadValue(), touches[pb].position.ReadValue());
                if (lastPinchDistance > 0f)
                    ThirdPersonZoomDelta += (dist - lastPinchDistance) * 0.008f;
                lastPinchDistance = dist;
            }
            else
            {
                lastPinchDistance = -1f;
            }
        }

        static bool HasGamepadActivity(Gamepad gp)
        {
            if (gp == null) return false;
            if (gp.leftStick.ReadValue().magnitude > 0.2f || gp.rightStick.ReadValue().magnitude > 0.2f) return true;
            if (gp.dpad.ReadValue().sqrMagnitude > 0.1f) return true;
            if (gp.leftTrigger.ReadValue() > 0.2f || gp.rightTrigger.ReadValue() > 0.2f) return true;
            return gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame ||
                   gp.buttonWest.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame ||
                   gp.leftShoulder.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame ||
                   gp.startButton.wasPressedThisFrame || gp.selectButton.wasPressedThisFrame ||
                   gp.leftStickButton.wasPressedThisFrame || gp.rightStickButton.wasPressedThisFrame;
        }

        void PollGamepad()
        {
            var gp = Gamepad.current;
            if (gp == null)
            {
                IsGamepadActive = false;
                AndroidGamepadRuntime.SuppressGlobalCursor = false;
                return;
            }

            if (HasGamepadActivity(gp))
                IsGamepadActive = true;

            bool uiOpen = GameMainUI.OverlayActive || WufengManagementUI.IsOpen || InteractPanel.ModalShown;
            AndroidGamepadRuntime.SuppressGlobalCursor = !uiOpen;
            if (uiOpen)
            {
                if (gp.buttonEast.wasPressedThisFrame || gp.selectButton.wasPressedThisFrame)
                {
                    if (WufengManagementUI.IsOpen) WufengManagementUI.Close();
                    else if (exploreUi != null && exploreUi.DrawerOpen) exploreUi.DrawerOpen = false;
                    else if (GameMainUI.OverlayActive) GameMainUI.HideOverlay();
                }
                return;
            }

            if (CabDerailment.Active) return;

            if (gp.selectButton.wasPressedThisFrame || gp.startButton.wasPressedThisFrame)
            {
                GameMainUI.ToggleOverlay();
                return;
            }

            if (gp.leftStickButton.wasPressedThisFrame && exploreUi != null)
            {
                exploreUi.DrawerOpen = !exploreUi.DrawerOpen;
                return;
            }

            if (bridge != null && bridge.IsWorldWalking)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 dpad = gp.dpad.ReadValue();
                Vector2 move = ls.magnitude >= StickDeadzone ? ls : dpad;
                if (move.sqrMagnitude > 1f) move.Normalize();
                MoveAxis = move;

                Vector2 rs = gp.rightStick.ReadValue();
                if (rs.magnitude >= StickDeadzone)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    pendingLookDelta += new Vector2(rs.x * 145f * dt, rs.y * 105f * dt);
                }

                if (gp.buttonSouth.wasPressedThisFrame) pendingJump = true;
                if (gp.buttonWest.wasPressedThisFrame) { pendingInteract = true; PulseRumble(0.15f, 0.25f, 0.06f); }
                if (gp.buttonNorth.wasPressedThisFrame) { pendingBoardToggle = true; PulseRumble(0.2f, 0.1f, 0.07f); }
                if (gp.buttonEast.wasPressedThisFrame) pendingMouseScaleToggle = true;
                if (gp.rightStickButton.wasPressedThisFrame) pendingViewToggle = true;

                bool gpSprint = gp.rightShoulder.isPressed;
                bool gpSprintDown = gp.rightShoulder.wasPressedThisFrame;
                if (gpSprint) SprintHeld = true;
                if (gpSprintDown) SprintPressed = true;

                if (bridge.IsThirdPerson)
                {
                    float zOut = gp.leftTrigger.ReadValue();
                    float zIn = gp.rightTrigger.ReadValue();
                    if (zIn > 0.15f || zOut > 0.15f)
                        ThirdPersonZoomDelta = (zIn - zOut) * 3.0f * Time.unscaledDeltaTime;
                }
            }
            else if (IsCabInteriorWalking)
            {
                // 车厢内步行（含 StartOnFoot 的初始状态）：摇杆走动和转视角，按键做走动类操作，而不是开车指令
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 dpad = gp.dpad.ReadValue();
                Vector2 move = ls.magnitude >= StickDeadzone ? ls : dpad;
                if (move.sqrMagnitude > 1f) move.Normalize();
                MoveAxis = move;

                Vector2 rs = gp.rightStick.ReadValue();
                if (rs.magnitude >= StickDeadzone)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    pendingLookDelta += new Vector2(rs.x * 145f * dt, rs.y * 105f * dt);
                }

                if (gp.buttonSouth.wasPressedThisFrame) pendingCabJump = true;
                if (gp.buttonWest.wasPressedThisFrame)
                {
                    if (!string.IsNullOrEmpty(CorridorStationInteraction.NearbyAnchorTitle)) pendingInteract = true;
                    else if (atoViews != null) atoViews.Show(0);          // 入座
                    PulseRumble(0.15f, 0.25f, 0.06f);
                }
                if (gp.buttonNorth.wasPressedThisFrame) { pendingBoardToggle = true; PulseRumble(0.2f, 0.1f, 0.07f); }
                if (gp.rightShoulder.isPressed) SprintHeld = true;
                if (gp.rightShoulder.wasPressedThisFrame) SprintPressed = true;
            }
            else
            {
                if (gp.buttonNorth.wasPressedThisFrame) pendingBoardToggle = true;
                if (engineState == null) return;

                if (gp.buttonSouth.wasPressedThisFrame) { PerformEnginePrepStep(); PulseRumble(0.25f, 0.35f, 0.09f); }
                if (gp.buttonEast.wasPressedThisFrame) { ToggleAllSideDoors(); PulseRumble(0.18f, 0.20f, 0.07f); }
                if (gp.rightStickButton.wasPressedThisFrame) ToggleHeadlight();
                if (gp.buttonWest.wasPressedThisFrame) { engineState.TriggerHorn(); PulseRumble(0.40f, 0.25f, 0.14f); }
                if (gp.rightShoulder.wasPressedThisFrame) { engineState.BrakeApplyStep(); PulseRumble(0.30f, 0.15f, 0.06f); }
                if (gp.leftShoulder.wasPressedThisFrame) { engineState.BrakeReleaseStep(); PulseRumble(0.12f, 0.18f, 0.05f); }

                if (gp.dpad.right.wasPressedThisFrame) StepReverser(+1);
                else if (gp.dpad.left.wasPressedThisFrame) StepReverser(-1);

                bool rtHeld = gp.rightTrigger.ReadValue() > 0.55f || gp.dpad.up.isPressed;
                bool ltHeld = gp.leftTrigger.ReadValue() > 0.55f || gp.dpad.down.isPressed;
                bool rtDown = gp.rightTrigger.wasPressedThisFrame || gp.dpad.up.wasPressedThisFrame;
                bool ltDown = gp.leftTrigger.wasPressedThisFrame || gp.dpad.down.wasPressedThisFrame;

                float now = Time.unscaledTime;
                if (rtDown || (rtHeld && now >= nextThrottleRepeatTime))
                {
                    engineState.ThrottleUp();
                    PulseRumble(0.10f, 0.18f, 0.04f);
                    nextThrottleRepeatTime = now + (rtDown ? 0.32f : 0.22f);
                }
                else if (ltDown || (ltHeld && now >= nextThrottleRepeatTime))
                {
                    engineState.ThrottleDown();
                    nextThrottleRepeatTime = now + (ltDown ? 0.32f : 0.22f);
                }
            }
        }

        void PulseRumble(float low, float high, float duration = 0.08f)
        {
            var gp = Gamepad.current;
            if (gp == null) return;
            gp.SetMotorSpeeds(low, high);
            rumbleStopTime = Time.unscaledTime + duration;
        }

        void StopRumble()
        {
            rumbleStopTime = 0f;
            Gamepad.current?.SetMotorSpeeds(0f, 0f);
        }

        void PerformEnginePrepStep()
        {
            if (engineState == null) return;
            if (!engineState.FuelPumpOn)
                engineState.FuelPumpOn = true;
            if (!engineState.IsEngineStarted)
            {
                engineState.SetReverser(ReverserPosition.Neutral);
                engineState.SetThrottle(0);
                engineState.StartEngine();
                return;
            }
            if (engineState.DetailedSimulation != null)
                engineState.DetailedSimulation.ParkingBrake = !engineState.DetailedSimulation.ParkingBrake;
        }

        bool AnyDoorWantsOpen()
        {
            if (sideDoors == null) return false;
            for (int i = 0; i < sideDoors.Length; i++)
                if (sideDoors[i] != null && sideDoors[i].WantsOpen) return true;
            return false;
        }

        void ToggleAllSideDoors()
        {
            if (sideDoors == null || sideDoors.Length == 0) return;
            bool closeAll = AnyDoorWantsOpen();
            for (int i = 0; i < sideDoors.Length; i++)
            {
                if (sideDoors[i] == null) continue;
                if (closeAll) sideDoors[i].Close();
                else if (!CabDoorInterlock.SpeedLocked) sideDoors[i].Open();
            }
        }

        void ToggleHeadlight()
        {
            if (engineState == null) return;
            engineState.HeadlightOn = !engineState.HeadlightOn;
        }

        void StepReverser(int dir)
        {
            if (engineState == null) return;
            var cur = engineState.Reverser;
            if (dir > 0)
            {
                var next = cur == ReverserPosition.Reverse ? ReverserPosition.Neutral : ReverserPosition.Forward;
                engineState.SetReverser(next);
            }
            else
            {
                var next = cur == ReverserPosition.Forward ? ReverserPosition.Neutral : ReverserPosition.Reverse;
                engineState.SetReverser(next);
            }
            AndroidNative.HapticTick();
        }

        void CycleReverser()
        {
            if (engineState == null) return;
            var next = engineState.Reverser switch
            {
                ReverserPosition.Neutral => ReverserPosition.Forward,
                ReverserPosition.Forward => ReverserPosition.Reverse,
                _ => ReverserPosition.Neutral
            };
            engineState.SetReverser(next);
            AndroidNative.HapticTick();
        }

        void UpdateTouchHud()
        {
            bool hideForGamepad = IsGamepadActive && Application.isMobilePlatform;
            bool show = ForceTouchHud && !hideForGamepad && !InteractPanel.ModalShown && !GameMainUI.OverlayActive && !CabDerailment.Active;
            IsTouchHudVisible = show;
            if (!show)
            {
                if (hudSheet != null) hudSheet.style.display = DisplayStyle.None;
                joyPointerId = -1;
                throttlePointerId = -1;
                brakePointerId = -1;
                reverserPointerId = -1;
                lookTouchId = -1;
                touchMoveAxis = Vector2.zero;
                touchGaitTier = 0;
                return;
            }

            EnsureTouchHudBuilt();
            hudSheet.style.display = DisplayStyle.Flex;
            ApplySafeAreaMargins();

            bool worldWalking = bridge != null && bridge.IsWorldWalking;
            bool cabWalking = IsCabInteriorWalking;
            bool walking = worldWalking || cabWalking;
            walkControls.style.display = walking ? DisplayStyle.Flex : DisplayStyle.None;
            driveControls.style.display = walking ? DisplayStyle.None : DisplayStyle.Flex;
            actionBtn.style.display = worldWalking && !bridge.IsMouseScale ? DisplayStyle.Flex : DisplayStyle.None;

            if (walking)
            {
                string nearby = worldWalking ? CorridorStationInteraction.NearbyAnchorTitle : null;
                bool hasAnchor = !string.IsNullOrEmpty(nearby);
                interactLabel.text = hasAnchor ? nearby : (cabWalking ? "入座" : "上车");
                interactLabel.style.color = hasAnchor ? InteractTheme.Urgent : InteractTheme.Text;
                interactBtn.style.backgroundColor = hasAnchor
                    ? new Color(0.30f, 0.22f, 0.08f, 0.78f)
                    : InteractTheme.Fade(new Color(.09f, .15f, .33f, .64f), 0.92f);

                bool sprintUi = touchGaitTier > 0 || touchSuperLocked;
                sprintBadge.style.display = sprintUi ? DisplayStyle.Flex : DisplayStyle.None;
                if (sprintUi)
                {
                    sprintBadgeLabel.text = touchSuperLocked
                        ? "锁定超级疾跑 · 点按取消"
                        : (touchGaitTier >= 2 ? "超级疾跑" : "疾跑");
                    sprintBadgeLabel.style.color = (touchGaitTier >= 2 || touchSuperLocked)
                        ? InteractTheme.Urgent
                        : InteractTheme.Accent;
                }
                Color ringCol = (touchGaitTier >= 2 || touchSuperLocked)
                    ? InteractTheme.Urgent
                    : (touchGaitTier == 1 ? InteractTheme.Accent : new Color(1f, 1f, 1f, 0.22f));
                joyBase.style.borderTopColor = joyBase.style.borderBottomColor =
                    joyBase.style.borderLeftColor = joyBase.style.borderRightColor = ringCol;
            }
            else if (engineState != null)
            {
                if (reverserLabel != null)
                    reverserLabel.text = $"换向·{engineState.GetReverserString()}";

                bool parkOn = engineState.DetailedSimulation != null && engineState.DetailedSimulation.ParkingBrake;
                bool readyToDrive = engineState.IsEngineStarted && !parkOn;
                if (prepBtn != null)
                    prepBtn.style.display = readyToDrive ? DisplayStyle.None : DisplayStyle.Flex;
                if (prepBtnLabel != null)
                    prepBtnLabel.text = !engineState.IsEngineStarted ? "启机" : "松停放";

                SyncThrottleSliderVisual();
                SyncBrakeSliderVisual();
            }
        }

        void SyncThrottleSliderVisual()
        {
            if (engineState == null || throttleThumb == null || throttleValLabel == null) return;
            float t = Mathf.Clamp01(engineState.ThrottleNotch / 8f);
            float y = Mathf.Lerp(SliderTravel, 0f, t);
            throttleThumb.style.translate = new Translate(0f, y);
            throttleValLabel.text = $"牵引 {engineState.ThrottleNotch}";
        }

        void SyncBrakeSliderVisual()
        {
            if (engineState == null || brakeThumb == null || brakeValLabel == null) return;
            int maxNotch = (int)BrakeNotch.Emergency;
            float t = Mathf.Clamp01((int)engineState.BrakePos / (float)Mathf.Max(1, maxNotch));
            float y = Mathf.Lerp(0f, SliderTravel, t);
            brakeThumb.style.translate = new Translate(0f, y);
            brakeValLabel.text = engineState.BrakePos switch
            {
                BrakeNotch.Release => "缓解",
                BrakeNotch.Run => "运转",
                BrakeNotch.Common => "常用",
                BrakeNotch.Full => "全制",
                BrakeNotch.Emergency => "紧急",
                _ => "制动"
            };
        }

        void ApplySafeAreaMargins()
        {
            if (safeContainer == null || hudSheet == null) return;
            Rect safe = Screen.safeArea;
            Vector2 sheetSize = InteractLayer.Size(hudSheet);
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            float left = safe.xMin / sw * sheetSize.x;
            float right = (sw - safe.xMax) / sw * sheetSize.x;
            float bottom = safe.yMin / sh * sheetSize.y;
            float top = (sh - safe.yMax) / sh * sheetSize.y;
            safeContainer.style.paddingLeft = Mathf.Max(16f, left + 10f);
            safeContainer.style.paddingRight = Mathf.Max(16f, right + 10f);
            safeContainer.style.paddingTop = Mathf.Max(12f, top + 8f);
            safeContainer.style.paddingBottom = Mathf.Max(14f, bottom + 8f);
        }

        void EnsureTouchHudBuilt()
        {
            if (hudSheet != null) return;
            hudSheet = InteractLayer.Sheet("MobileTouchHud", InteractLayer.Hud + 5);
            hudSheet.pickingMode = PickingMode.Ignore;

            safeContainer = new VisualElement();
            safeContainer.style.position = Position.Absolute;
            safeContainer.style.left = 0; safeContainer.style.right = 0;
            safeContainer.style.top = 0; safeContainer.style.bottom = 0;
            safeContainer.style.justifyContent = Justify.SpaceBetween;
            safeContainer.pickingMode = PickingMode.Ignore;
            hudSheet.Add(safeContainer);

            // 顶部居中极简胶囊：只留「平板」与车外「动作」（视角与五鼠已收进右侧漫游抽屉）
            var topCenterBar = new VisualElement();
            topCenterBar.style.flexDirection = FlexDirection.Row;
            topCenterBar.style.alignSelf = Align.Center;
            topCenterBar.style.justifyContent = Justify.Center;
            topCenterBar.pickingMode = PickingMode.Ignore;
            safeContainer.Add(topCenterBar);

            topCenterBar.Add(MakeGlassButton("平板", 76, 38, 19f, InteractTheme.Accent, null, GameMainUI.ToggleOverlayFromTouch, out _));
            actionBtn = MakeGlassButton("动作", 72, 38, 19f, InteractTheme.Text, null, () => WorldActionWheel.RequestToggle(), out _);
            topCenterBar.Add(actionBtn);

            // 底部控制区容器
            var bottomArea = new VisualElement();
            bottomArea.style.position = Position.Relative;
            bottomArea.style.height = 280;
            bottomArea.pickingMode = PickingMode.Ignore;
            safeContainer.Add(bottomArea);

            // 1) 步行模式控件：左侧 188px 大摇杆 + 右侧仅保留交互/跳跃两枚大钮
            walkControls = new VisualElement();
            walkControls.style.position = Position.Absolute;
            walkControls.style.left = 0; walkControls.style.right = 0;
            walkControls.style.top = 0; walkControls.style.bottom = 0;
            walkControls.pickingMode = PickingMode.Ignore;
            bottomArea.Add(walkControls);

            var joyCol = new VisualElement();
            joyCol.style.position = Position.Absolute;
            joyCol.style.left = 22;
            joyCol.style.bottom = 44;
            joyCol.style.alignItems = Align.Center;
            joyCol.pickingMode = PickingMode.Ignore;

            sprintBadge = MakeGlassButton("疾跑", 156, 30, 15f, InteractTheme.Urgent, new Color(0.12f, 0.24f, 0.34f, 0.84f), () =>
            {
                touchSuperLocked = false;
                touchGaitTier = 0;
            }, out sprintBadgeLabel);
            sprintBadge.style.marginLeft = 0;
            sprintBadge.style.marginBottom = 8;
            sprintBadge.style.display = DisplayStyle.None;
            joyCol.Add(sprintBadge);

            joyPad = new VisualElement();
            joyPad.style.width = 232; joyPad.style.height = 232;
            joyPad.style.justifyContent = Justify.Center; joyPad.style.alignItems = Align.Center;
            joyPad.pickingMode = PickingMode.Position;
            joyPad.RegisterCallback<PointerDownEvent>(OnJoyDown);
            joyPad.RegisterCallback<PointerMoveEvent>(OnJoyMove);
            joyPad.RegisterCallback<PointerUpEvent>(OnJoyUp);
            joyPad.RegisterCallback<PointerCancelEvent>(OnJoyUp);

            joyBase = new VisualElement();
            joyBase.style.width = 188; joyBase.style.height = 188;
            joyBase.style.justifyContent = Justify.Center; joyBase.style.alignItems = Align.Center;
            joyBase.pickingMode = PickingMode.Ignore;
            InteractGlass.Dress(joyBase, 94f, 0.86f, blur: false);

            joyKnob = new VisualElement();
            joyKnob.style.width = 76; joyKnob.style.height = 76;
            joyKnob.pickingMode = PickingMode.Ignore;
            InteractGlass.Dress(joyKnob, 38f, 1.0f, blur: false);
            joyKnob.style.backgroundColor = new Color(0.36f, 0.95f, 0.90f, 0.34f);
            joyBase.Add(joyKnob);
            joyPad.Add(joyBase);
            joyCol.Add(joyPad);
            walkControls.Add(joyCol);

            var walkRight = new VisualElement();
            walkRight.style.position = Position.Absolute;
            walkRight.style.right = 22;
            walkRight.style.bottom = 94;
            walkRight.style.flexDirection = FlexDirection.Row;
            walkRight.style.alignItems = Align.FlexEnd;
            walkRight.pickingMode = PickingMode.Ignore;

            interactBtn = MakeGlassButton("上车", 76, 76, 38f, InteractTheme.Text, null, () =>
            {
                AndroidNative.HapticClick();
                if (!string.IsNullOrEmpty(CorridorStationInteraction.NearbyAnchorTitle))
                    pendingInteract = true;
                else if (IsCabInteriorWalking && atoViews != null)
                    atoViews.Show(0);
                else
                    pendingBoardToggle = true;
            }, out interactLabel);
            walkRight.Add(interactBtn);
            walkRight.Add(MakeGlassButton("跳跃", 82, 82, 41f, InteractTheme.Accent, new Color(0.10f, 0.28f, 0.36f, 0.78f), () =>
            {
                AndroidNative.HapticClick();
                if (IsCabInteriorWalking) pendingCabJump = true;
                else pendingJump = true;
            }, out _));
            walkControls.Add(walkRight);

            // 2) 驾驶模式控件：左侧垂直牵引滑块 + 右侧垂直制动滑块 + 底部居中 3 枚极简胶囊
            driveControls = new VisualElement();
            driveControls.style.position = Position.Absolute;
            driveControls.style.left = 0; driveControls.style.right = 0;
            driveControls.style.top = 0; driveControls.style.bottom = 0;
            driveControls.pickingMode = PickingMode.Ignore;
            bottomArea.Add(driveControls);

            BuildVerticalSlider("牵引 0", isLeft: true, out throttleTrack, out throttleThumb, out throttleValLabel,
                OnThrottleDown, OnThrottleMove, OnThrottleUp);
            BuildVerticalSlider("运转", isLeft: false, out brakeTrack, out brakeThumb, out brakeValLabel,
                OnBrakeDown, OnBrakeMove, OnBrakeUp);

            var centerBar = new VisualElement();
            centerBar.style.position = Position.Absolute;
            centerBar.style.bottom = 14;
            centerBar.style.alignSelf = Align.Center;
            centerBar.style.flexDirection = FlexDirection.Row;
            centerBar.style.alignItems = Align.Center;
            centerBar.pickingMode = PickingMode.Ignore;

            prepBtn = MakeGlassButton("启机", 88, 42, 21f, InteractTheme.Accent, new Color(0.12f, 0.26f, 0.38f, 0.78f), PerformEnginePrepStep, out prepBtnLabel);
            prepBtn.style.marginLeft = 0;
            centerBar.Add(prepBtn);

            var revPill = MakeGlassButton("换向·空", 104, 42, 21f, InteractTheme.Text, null, null, out reverserLabel);
            revPill.RegisterCallback<PointerDownEvent>(OnReverserDown);
            revPill.RegisterCallback<PointerMoveEvent>(OnReverserMove);
            revPill.RegisterCallback<PointerUpEvent>(OnReverserUp);
            revPill.RegisterCallback<PointerCancelEvent>(OnReverserUp);
            centerBar.Add(revPill);

            centerBar.Add(MakeGlassButton("鸣笛", 74, 42, 21f, InteractTheme.Urgent, null, () =>
            {
                AndroidNative.HapticHeavy();
                engineState?.TriggerHorn();
            }, out _));
            driveControls.Add(centerBar);
        }

        void BuildVerticalSlider(
            string initialLabel,
            bool isLeft,
            out VisualElement trackOut,
            out VisualElement thumbOut,
            out Label labelOut,
            EventCallback<PointerDownEvent> onDown,
            EventCallback<PointerMoveEvent> onMove,
            EventCallback<PointerUpEvent> onUp)
        {
            var col = new VisualElement();
            col.style.position = Position.Absolute;
            if (isLeft) col.style.left = 24;
            else col.style.right = 24;
            col.style.bottom = 114;
            col.style.alignItems = Align.Center;
            col.pickingMode = PickingMode.Ignore;

            var lbl = InteractTheme.Label(initialLabel, 14, isLeft ? InteractTheme.Accent : InteractTheme.Text, bold: true);
            lbl.style.marginBottom = 6;
            lbl.pickingMode = PickingMode.Ignore;
            col.Add(lbl);
            labelOut = lbl;

            var track = new VisualElement();
            track.style.width = 68;
            track.style.height = 216;
            track.style.paddingTop = 13;
            track.style.paddingBottom = 13;
            track.style.alignItems = Align.Center;
            track.pickingMode = PickingMode.Position;
            InteractGlass.Dress(track, 24f, 0.88f, blur: false);
            track.RegisterCallback(onDown);
            track.RegisterCallback(onMove);
            track.RegisterCallback(onUp);
            track.RegisterCallback<PointerCancelEvent>(_ =>
            {
                if (isLeft) throttlePointerId = -1;
                else brakePointerId = -1;
            });

            var thumb = new VisualElement();
            thumb.style.width = 56;
            thumb.style.height = 38;
            thumb.pickingMode = PickingMode.Ignore;
            InteractGlass.Dress(thumb, 14f, 1.0f, blur: false);
            thumb.style.backgroundColor = isLeft
                ? new Color(0.20f, 0.72f, 0.78f, 0.65f)
                : new Color(0.76f, 0.34f, 0.28f, 0.65f);
            track.Add(thumb);

            col.Add(track);
            driveControls.Add(col);
            trackOut = track;
            thumbOut = thumb;
        }

        static VisualElement MakeGlassButton(string text, float w, float h, float radius, Color textCol, Color? tintOverride, Action onClick, out Label labelOut)
        {
            var btn = new VisualElement();
            btn.style.width = w; btn.style.height = h;
            btn.style.marginLeft = 10;
            btn.style.justifyContent = Justify.Center;
            btn.style.alignItems = Align.Center;
            btn.pickingMode = PickingMode.Position;
            InteractGlass.Dress(btn, radius, 0.92f, blur: false);
            if (tintOverride.HasValue)
                btn.style.backgroundColor = tintOverride.Value;

            var lbl = InteractTheme.Label(text, w <= 64f ? 14 : 16, textCol, bold: true);
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.pickingMode = PickingMode.Ignore;
            btn.Add(lbl);
            labelOut = lbl;

            btn.RegisterCallback<PointerDownEvent>(evt =>
            {
                btn.style.scale = new Scale(new Vector3(0.93f, 0.93f, 1f));
                onClick?.Invoke();
                evt.StopPropagation();
            });
            btn.RegisterCallback<PointerUpEvent>(_ => btn.style.scale = new Scale(Vector3.one));
            btn.RegisterCallback<PointerCancelEvent>(_ => btn.style.scale = new Scale(Vector3.one));
            btn.RegisterCallback<PointerLeaveEvent>(_ => btn.style.scale = new Scale(Vector3.one));
            return btn;
        }

        // ---- 牵引推杆滑块 ----
        void OnThrottleDown(PointerDownEvent evt)
        {
            if (throttlePointerId >= 0) return;
            throttlePointerId = evt.pointerId;
            throttleTrack.CapturePointer(evt.pointerId);
            ApplyThrottleFromPanelY(evt.position.y);
            evt.StopPropagation();
        }

        void OnThrottleMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != throttlePointerId) return;
            ApplyThrottleFromPanelY(evt.position.y);
            evt.StopPropagation();
        }

        void OnThrottleUp(PointerUpEvent evt)
        {
            if (evt.pointerId != throttlePointerId) return;
            if (throttleTrack.HasPointerCapture(evt.pointerId)) throttleTrack.ReleasePointer(evt.pointerId);
            throttlePointerId = -1;
        }

        void ApplyThrottleFromPanelY(float panelY)
        {
            if (engineState == null || throttleTrack == null) return;
            Rect wb = throttleTrack.worldBound;
            float t = 1f - Mathf.Clamp01((panelY - (wb.yMin + 24f)) / Mathf.Max(1f, wb.height - 48f));
            int notch = Mathf.Clamp(Mathf.RoundToInt(t * 8f), 0, 8);
            if (notch != engineState.ThrottleNotch)
            {
                engineState.SetThrottle(notch);
                AndroidNative.HapticTick();
            }
        }

        // ---- 制动推杆滑块 ----
        void OnBrakeDown(PointerDownEvent evt)
        {
            if (brakePointerId >= 0) return;
            brakePointerId = evt.pointerId;
            brakeTrack.CapturePointer(evt.pointerId);
            ApplyBrakeFromPanelY(evt.position.y);
            evt.StopPropagation();
        }

        void OnBrakeMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != brakePointerId) return;
            ApplyBrakeFromPanelY(evt.position.y);
            evt.StopPropagation();
        }

        void OnBrakeUp(PointerUpEvent evt)
        {
            if (evt.pointerId != brakePointerId) return;
            if (brakeTrack.HasPointerCapture(evt.pointerId)) brakeTrack.ReleasePointer(evt.pointerId);
            brakePointerId = -1;
        }

        void ApplyBrakeFromPanelY(float panelY)
        {
            if (engineState == null || brakeTrack == null) return;
            Rect wb = brakeTrack.worldBound;
            float t = Mathf.Clamp01((panelY - (wb.yMin + 24f)) / Mathf.Max(1f, wb.height - 48f));
            int maxNotch = (int)BrakeNotch.Emergency;
            int notch = Mathf.Clamp(Mathf.RoundToInt(t * maxNotch), 0, maxNotch);
            if (notch != (int)engineState.BrakePos)
            {
                engineState.SetBrakeNotch((BrakeNotch)notch);
                AndroidNative.HapticTick();
            }
        }

        // ---- 换向胶囊（点击循环 / 左右划切档） ----
        void OnReverserDown(PointerDownEvent evt)
        {
            if (reverserPointerId >= 0) return;
            reverserPointerId = evt.pointerId;
            reverserStartX = evt.position.x;
            reverserSwiped = false;
            ((VisualElement)evt.currentTarget).CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        void OnReverserMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != reverserPointerId || reverserSwiped) return;
            float dx = evt.position.x - reverserStartX;
            if (Mathf.Abs(dx) >= 24f)
            {
                reverserSwiped = true;
                StepReverser(dx > 0f ? +1 : -1);
            }
            evt.StopPropagation();
        }

        void OnReverserUp(PointerUpEvent evt) => ReleaseReverser(evt.pointerId, (VisualElement)evt.currentTarget, tap: !reverserSwiped);
        void OnReverserUp(PointerCancelEvent evt) => ReleaseReverser(evt.pointerId, (VisualElement)evt.currentTarget, tap: false);

        void ReleaseReverser(int pointerId, VisualElement target, bool tap)
        {
            if (pointerId != reverserPointerId) return;
            if (target.HasPointerCapture(pointerId)) target.ReleasePointer(pointerId);
            reverserPointerId = -1;
            if (tap) CycleReverser();
        }

        // ---- 大摇杆（外推疾跑 + 上拉锁定疾跑） ----
        void OnJoyDown(PointerDownEvent evt)
        {
            if (joyPointerId >= 0) return;
            joyPointerId = evt.pointerId;
            joyPad.CapturePointer(evt.pointerId);
            joyOriginPanel = joyBase.worldBound.center;
            UpdateJoyDrag(evt.position);
            evt.StopPropagation();
        }

        void OnJoyMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != joyPointerId) return;
            UpdateJoyDrag(evt.position);
            evt.StopPropagation();
        }

        void OnJoyUp(PointerUpEvent evt) => ReleaseJoy(evt.pointerId);
        void OnJoyUp(PointerCancelEvent evt) => ReleaseJoy(evt.pointerId);

        void ReleaseJoy(int pointerId)
        {
            if (pointerId != joyPointerId) return;
            if (joyPad.HasPointerCapture(pointerId)) joyPad.ReleasePointer(pointerId);
            joyPointerId = -1;
            touchMoveAxis = Vector2.zero;
            if (!touchSuperLocked) touchGaitTier = 0;
            joyKnob.style.translate = new Translate(0, 0);
        }

        void UpdateJoyDrag(Vector2 panelPos)
        {
            Vector2 rawDelta = panelPos - joyOriginPanel;
            float rawMag = rawDelta.magnitude;

            if (rawMag < 0.45f * JoyRadius)
            {
                touchSuperLocked = false;
                touchGaitTier = 0;
            }
            else if (rawMag < 0.82f * JoyRadius)
            {
                if (!touchSuperLocked)
                    touchGaitTier = 0;
            }
            else if (rawMag < 1.14f * JoyRadius)
            {
                if (touchGaitTier < 1)
                {
                    touchGaitTier = 1;
                    pendingSprintPulse = true;
                    AndroidNative.HapticClick();
                }
                else if (!touchSuperLocked)
                {
                    touchGaitTier = 1;
                }
            }
            else
            {
                if (touchGaitTier < 2)
                {
                    touchGaitTier = 2;
                    pendingSprintPulse = true;
                    queuedSecondSprintTime = Time.unscaledTime + 0.08f;
                    AndroidNative.HapticHeavy();
                }
                if (rawDelta.y < -JoyRadius * 1.28f && !touchSuperLocked)
                {
                    touchSuperLocked = true;
                    AndroidNative.HapticHeavy();
                }
            }

            Vector2 clamped = rawMag > JoyRadius ? rawDelta.normalized * JoyRadius : rawDelta;
            joyKnob.style.translate = new Translate(clamped.x, clamped.y);
            touchMoveAxis = new Vector2(clamped.x / JoyRadius, -clamped.y / JoyRadius);
        }
    }
}

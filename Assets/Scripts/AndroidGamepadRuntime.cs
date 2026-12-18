using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using RailwayRenaissance.UI.Interact;

/// <summary>
/// 全局安卓生命周期与全场景手柄虚拟光标：
/// 1) 移动端启动即锁定息屏常亮（NeverSleep）、锁定横屏（#if UNITY_ANDROID）与默认 60 FPS；
/// 2) 当任意场景处于 UI/菜单/平板/登录/VN 选项状态时（3D 自由操控未接管期间），
///    连接手柄并操作摇杆或按键即可唤醒全局虚拟光标（左摇杆移光标、右摇杆滚轮、A 点击），
///    触摸屏幕则自动隐藏虚拟光标，实现全游戏（含主菜单/VN/独立平板/3D世界）无死角手柄支持。
/// </summary>
public sealed class AndroidGamepadRuntime : MonoBehaviour
{
    const float StickDeadzone = 0.16f;

    static AndroidGamepadRuntime instance;

    public static bool SuppressGlobalCursor { get; set; }
    public static bool HasGlobalGamepadActivity { get; private set; }
    /// <summary>全局虚拟光标此刻在把南键映射成鼠标左键；这时别处不要再直接响应南键，免得一次点按触发两遍。</summary>
    public static bool VirtualCursorOwnsSouthButton => !SuppressGlobalCursor && HasGlobalGamepadActivity;

    Mouse virtualMouse;
    Vector2 cursorPos;
    bool cursorInit;
    bool leftHeld;
    float lastLowMemoryCleanupTime = -10f;
    float lastOsBackAt = -10f;
    VisualElement cursorSheet;
    VisualElement cursorDot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SkipPcKeybindIntroOnMobile()
    {
        if (!Application.isMobilePlatform) return;
        // 移动端跳过 PC 端「选一个顺手的交互键（E 键 / 鼠标左键）」首次引导弹窗
        if (PlayerPrefs.GetInt("Cab.Interaction.Intro.v1", 0) == 0)
        {
            PlayerPrefs.SetInt("Cab.Interaction.Intro.v1", 1);
            PlayerPrefs.Save();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("AndroidGamepadRuntime");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AndroidGamepadRuntime>();
    }

    void Awake()
    {
        if (Application.isMobilePlatform)
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.lowMemory += OnLowMemory;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
        QualitySettings.vSyncCount = 0;
#if ENABLE_LEGACY_INPUT_MANAGER
        Input.backButtonLeavesApp = false;
#endif
        if (Application.targetFrameRate <= 0)
            Application.targetFrameRate = 60;
        AndroidNative.ApplyImmersiveMode();
        AndroidNative.InstallBackGuard(gameObject.name, nameof(OnAndroidNativeBackInvoked));
#endif
    }

    void OnApplicationFocus(bool hasFocus)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (hasFocus)
        {
            AndroidNative.ApplyImmersiveMode();
            AndroidNative.ApplyGameGestureGuard();
        }
#endif
    }

    public void OnAndroidNativeBackInvoked(string _)
    {
        float now = Time.unscaledTime;
        if (now - lastOsBackAt > 2.0f)
        {
            lastOsBackAt = now;
            AndroidNative.HapticTick();
            AndroidNative.ShowToast("防误触：2 秒内再滑一次触发返回");
            return;
        }
        lastOsBackAt = -10f;
        if (RailwayRenaissance.World.CorridorMobileGamepadInput.TryHandleBackExternal())
        {
            AndroidNative.HapticTick();
            return;
        }
        // 平板被藏起来（正在 3D 世界里）时不要把返回键交给它，否则会在看不见的平板根下弹出退出确认框
        if (GameMainUI.Instance != null && GameMainUI.Instance.isActiveAndEnabled && GameMainUI.Instance.TabletVisible)
        {
            GameMainUI.Instance.HandleSystemBackExternal();
            return;
        }
        var kb = Keyboard.current;
        if (kb == null)   // 纯触屏设备没有键盘设备：建一个虚拟键盘，返回手势才不会被悄悄吞掉
            kb = InputSystem.GetDevice<Keyboard>("MobileVirtualKeyboard") ?? InputSystem.AddDevice<Keyboard>("MobileVirtualKeyboard");
        if (kb != null)
        {
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Escape));
            InputSystem.QueueStateEvent(kb, new KeyboardState());
        }
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && Application.isMobilePlatform)
            PlayerPrefs.Save();
    }

    void OnDestroy()
    {
        Application.lowMemory -= OnLowMemory;
        HideCursor();
        if (cursorSheet != null) cursorSheet.RemoveFromHierarchy();
        if (virtualMouse != null)
        {
            InputSystem.RemoveDevice(virtualMouse);
            virtualMouse = null;
        }
        if (instance == this) instance = null;
    }

    void OnLowMemory()
    {
        if (Time.unscaledTime - lastLowMemoryCleanupTime < 5f) return;
        lastLowMemoryCleanupTime = Time.unscaledTime;
        Debug.Log("[AndroidGamepadRuntime] Low memory warning — unloading unused assets.");
        Resources.UnloadUnusedAssets();
        System.GC.Collect();
    }

    void Update()
    {
        if (Application.isMobilePlatform && UnityEngine.Cursor.lockState != CursorLockMode.None)
            UnityEngine.Cursor.lockState = CursorLockMode.None;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            HasGlobalGamepadActivity = false;

        var gp = Gamepad.current;
        if (gp == null)
        {
            HasGlobalGamepadActivity = false;
            HideCursor();
            return;
        }

        if (AnyGamepadInput(gp))
            HasGlobalGamepadActivity = true;

        if (SuppressGlobalCursor || !HasGlobalGamepadActivity)
        {
            HideCursor();
            return;
        }

        StepVirtualCursor(gp);
    }

    static bool AnyGamepadInput(Gamepad gp)
    {
        if (gp.leftStick.ReadValue().magnitude > 0.2f || gp.rightStick.ReadValue().magnitude > 0.2f) return true;
        if (gp.dpad.ReadValue().sqrMagnitude > 0.1f) return true;
        if (gp.leftTrigger.ReadValue() > 0.2f || gp.rightTrigger.ReadValue() > 0.2f) return true;
        return gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame ||
               gp.buttonWest.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame ||
               gp.leftShoulder.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame ||
               gp.startButton.wasPressedThisFrame || gp.selectButton.wasPressedThisFrame;
    }

    void StepVirtualCursor(Gamepad gp)
    {
        if (virtualMouse == null)
            virtualMouse = InputSystem.AddDevice<Mouse>("GlobalGamepadMouse");

        if (!cursorInit)
        {
            cursorPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            cursorInit = true;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float scale = Mathf.Max(1f, Screen.width / 1920f);
        Vector2 ls = gp.leftStick.ReadValue();
        if (ls.magnitude >= StickDeadzone)
        {
            cursorPos += ls * (960f * scale * dt);
            cursorPos.x = Mathf.Clamp(cursorPos.x, 4f, Mathf.Max(8f, Screen.width - 4f));
            cursorPos.y = Mathf.Clamp(cursorPos.y, 4f, Mathf.Max(8f, Screen.height - 4f));
        }

        Vector2 rs = gp.rightStick.ReadValue();
        float scrollY = Mathf.Abs(rs.y) >= StickDeadzone ? rs.y * 120f * dt * 8f : 0f;
        bool leftPressed = gp.buttonSouth.isPressed;
        leftHeld = leftPressed;

        var state = new MouseState
        {
            position = cursorPos,
            scroll = new Vector2(0f, scrollY),
            buttons = leftPressed ? (ushort)(1 << (int)UnityEngine.InputSystem.LowLevel.MouseButton.Left) : (ushort)0
        };
        InputSystem.QueueStateEvent(virtualMouse, state);

        EnsureCursorVisual();
        if (cursorSheet != null)
        {
            cursorSheet.style.display = DisplayStyle.Flex;
            Vector2 panelPos = InteractLayer.FromScreen(cursorSheet, cursorPos);
            cursorDot.style.left = panelPos.x - 12f;
            cursorDot.style.top = panelPos.y - 12f;
            cursorDot.style.backgroundColor = leftPressed
                ? new Color(0.95f, 0.65f, 0.20f, 0.92f)
                : new Color(1f, 1f, 1f, 0.85f);
        }
    }

    void HideCursor()
    {
        if (virtualMouse != null && leftHeld)
        {
            leftHeld = false;
            InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = cursorPos, buttons = 0 });
        }
        if (cursorSheet != null) cursorSheet.style.display = DisplayStyle.None;
    }

    void EnsureCursorVisual()
    {
        if (cursorSheet != null) return;
        cursorSheet = InteractLayer.Sheet("GamepadCursor", InteractLayer.Chart + 20);
        cursorSheet.pickingMode = PickingMode.Ignore;
        cursorDot = new VisualElement();
        cursorDot.style.position = Position.Absolute;
        cursorDot.style.width = 24; cursorDot.style.height = 24;
        cursorDot.style.borderTopLeftRadius = 12; cursorDot.style.borderTopRightRadius = 12;
        cursorDot.style.borderBottomLeftRadius = 12; cursorDot.style.borderBottomRightRadius = 12;
        cursorDot.style.borderLeftWidth = 3; cursorDot.style.borderRightWidth = 3;
        cursorDot.style.borderTopWidth = 3; cursorDot.style.borderBottomWidth = 3;
        var borderCol = new Color(0.10f, 0.14f, 0.20f, 0.95f);
        cursorDot.style.borderLeftColor = borderCol; cursorDot.style.borderRightColor = borderCol;
        cursorDot.style.borderTopColor = borderCol; cursorDot.style.borderBottomColor = borderCol;
        cursorDot.pickingMode = PickingMode.Ignore;
        cursorSheet.Add(cursorDot);
    }
}

using System;
using UnityEngine;

/// <summary>
/// Android 原生能力轻量封装（刘海/挖孔沉浸全屏、线性马达震动反馈、原生 Toast）。
/// 非 Android 真机环境自动静默跳过。
/// </summary>
public static class AndroidNative
{
    public static float KeyboardVisibleFraction()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var bridge = new AndroidJavaClass("com.railwayrenaissance.nativebridge.AndroidNativeBridge");
            return bridge.CallStatic<float>("getKeyboardVisibleFraction", activity);
        }
        catch (Exception) { }
#endif
        return 1f;
    }

    public static void ApplyImmersiveMode()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Call("applyImmersive");
#endif
    }

    public static void ApplyGameGestureGuard()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Call("applyGestureGuard");
#endif
    }

    public static void InstallBackGuard(string receiverGo, string method)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var bridge = new AndroidJavaClass("com.railwayrenaissance.nativebridge.AndroidNativeBridge");
            bridge.CallStatic("installBackGuard", activity, receiverGo, method);
        }
        catch (Exception) { }
#endif
    }

    public static void HapticTick()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        CallHaptic(0);
#endif
    }

    public static void HapticClick()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        CallHaptic(1);
#endif
    }

    public static void HapticHeavy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        CallHaptic(2);
#endif
    }

    public static void HapticDouble()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        CallHaptic(3);
#endif
    }

    public static void ShowToast(string message)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (string.IsNullOrEmpty(message)) return;
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var bridge = new AndroidJavaClass("com.railwayrenaissance.nativebridge.AndroidNativeBridge");
            bridge.CallStatic("showToast", activity, message);
        }
        catch (Exception) { }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static void Call(string method)
    {
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var bridge = new AndroidJavaClass("com.railwayrenaissance.nativebridge.AndroidNativeBridge");
            bridge.CallStatic(method, activity);
        }
        catch (Exception) { }
    }

    static void CallHaptic(int kind)
    {
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var bridge = new AndroidJavaClass("com.railwayrenaissance.nativebridge.AndroidNativeBridge");
            bridge.CallStatic("haptic", activity, kind);
        }
        catch (Exception) { }
    }
#endif
}

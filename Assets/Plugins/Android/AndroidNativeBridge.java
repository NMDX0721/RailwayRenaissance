package com.railwayrenaissance.nativebridge;

import android.app.Activity;
import android.content.Context;
import android.graphics.Rect;
import android.os.Build;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.os.VibratorManager;
import android.view.View;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.widget.Toast;

import com.unity3d.player.UnityPlayer;

import java.util.ArrayList;
import java.util.List;

public class AndroidNativeBridge {

    private static boolean sBackGuardInstalled = false;

    public static float getKeyboardVisibleFraction(final Activity activity) {
        if (activity == null) return 1f;
        View decor = activity.getWindow().getDecorView();
        int height = decor.getHeight();
        if (height <= 0) return 1f;
        Rect frame = new Rect();
        decor.getWindowVisibleDisplayFrame(frame);
        int[] origin = new int[2];
        decor.getLocationOnScreen(origin);
        return Math.max(0f, Math.min(1f, (frame.bottom - origin[1]) / (float) height));
    }

    public static void applyImmersive(final Activity activity) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    Window window = activity.getWindow();
                    if (window == null) return;

                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
                        WindowManager.LayoutParams lp = window.getAttributes();
                        lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
                        window.setAttributes(lp);
                    }

                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                        window.setDecorFitsSystemWindows(false);
                        WindowInsetsController controller = window.getInsetsController();
                        if (controller != null) {
                            controller.hide(WindowInsets.Type.statusBars() | WindowInsets.Type.navigationBars());
                            controller.setSystemBarsBehavior(
                                    WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
                        }
                    } else {
                        View decor = window.getDecorView();
                        if (decor != null) {
                            decor.setSystemUiVisibility(
                                    View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                                            | View.SYSTEM_UI_FLAG_FULLSCREEN
                                            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                                            | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                                            | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
                                            | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN);
                        }
                    }
                    applyGestureGuardInternal(activity, window.getDecorView());
                } catch (Throwable ignored) {}
            }
        });
    }

    /**
     * Android 10+ (API 29+) 边缘防误触排除区：
     * 在左右拇指操作区各划出 <= 190dp 高的排除带（严格低于系统 200dp 单边上限），
     * 防止滑摇杆、推杆或软件内侧滑返回时被系统手势劫持退出。
     */
    public static void applyGestureGuard(final Activity activity) {
        if (activity == null || Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    Window window = activity.getWindow();
                    if (window != null) applyGestureGuardInternal(activity, window.getDecorView());
                } catch (Throwable ignored) {}
            }
        });
    }

    private static void applyGestureGuardInternal(final Activity activity, final View decor) {
        if (decor == null || Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return;
        decor.post(new Runnable() {
            @Override
            public void run() {
                try {
                    int w = decor.getWidth();
                    int h = decor.getHeight();
                    if (w <= 0 || h <= 0) return;

                    float density = activity.getResources().getDisplayMetrics().density;
                    int stripW = Math.min(w / 6, Math.round(48f * density));
                    int maxEdgeH = Math.round(190f * density);
                    int stripH = Math.min(maxEdgeH, Math.round(h * 0.65f));
                    int top = Math.max(0, Math.round(h * 0.58f) - stripH / 2);
                    if (top + stripH > h) top = Math.max(0, h - stripH);

                    List<Rect> rects = new ArrayList<Rect>(2);
                    rects.add(new Rect(0, top, stripW, top + stripH));
                    rects.add(new Rect(Math.max(0, w - stripW), top, w, top + stripH));
                    decor.setSystemGestureExclusionRects(rects);
                } catch (Throwable ignored) {}
            }
        });
    }

    /**
     * Android 13+ (API 33+) 系统预测性返回拦截：
     * 阻止系统侧滑直接把游戏退到后台，转交 Unity 游戏内防误触二次确认处理。
     */
    public static void installBackGuard(final Activity activity, final String receiverGo, final String method) {
        if (activity == null || sBackGuardInstalled || Build.VERSION.SDK_INT < 33) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    if (sBackGuardInstalled) return;
                    activity.getOnBackInvokedDispatcher().registerOnBackInvokedCallback(
                            android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT,
                            new android.window.OnBackInvokedCallback() {
                                @Override
                                public void onBackInvoked() {
                                    UnityPlayer.UnitySendMessage(receiverGo, method, "");
                                }
                            });
                    sBackGuardInstalled = true;
                } catch (Throwable ignored) {}
            }
        });
    }

    public static void haptic(final Activity activity, final int kind) {
        if (activity == null) return;
        try {
            Vibrator vibrator = null;
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                VibratorManager vm = (VibratorManager) activity.getSystemService(Context.VIBRATOR_MANAGER_SERVICE);
                if (vm != null) vibrator = vm.getDefaultVibrator();
            } else {
                vibrator = (Vibrator) activity.getSystemService(Context.VIBRATOR_SERVICE);
            }
            if (vibrator == null || !vibrator.hasVibrator()) return;

            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                int effectId;
                switch (kind) {
                    case 0: effectId = VibrationEffect.EFFECT_TICK; break;
                    case 2: effectId = VibrationEffect.EFFECT_HEAVY_CLICK; break;
                    case 3: effectId = VibrationEffect.EFFECT_DOUBLE_CLICK; break;
                    default: effectId = VibrationEffect.EFFECT_CLICK; break;
                }
                vibrator.vibrate(VibrationEffect.createPredefined(effectId));
            } else if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                if (kind == 3) {
                    vibrator.vibrate(VibrationEffect.createWaveform(
                            new long[]{0L, 14L, 40L, 18L},
                            new int[]{0, 120, 0, 160}, -1));
                } else {
                    long ms = kind == 0 ? 12L : (kind == 2 ? 32L : 18L);
                    int amp = kind == 0 ? 70 : (kind == 2 ? 200 : 120);
                    vibrator.vibrate(VibrationEffect.createOneShot(ms, amp));
                }
            }
        } catch (Throwable ignored) {}
    }

    public static void showToast(final Activity activity, final String msg) {
        if (activity == null || msg == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    Toast.makeText(activity, msg, Toast.LENGTH_SHORT).show();
                } catch (Throwable ignored) {}
            }
        });
    }
}

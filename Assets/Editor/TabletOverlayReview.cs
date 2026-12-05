using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Cursor = UnityEngine.Cursor;

namespace RailwayRenaissance.Editor
{
    // 3D 世界里按 Tab 呼出的平板叠层（GameMainUI.Overlay.cs）的批处理验收。
    // 走真实入口：空场景 → GameMainUI.Show → AtoLineLauncher.Open 叠加加载 3D 场景 → 用一块评审键盘按 Tab / F / Esc。
    // 键盘事件进不去时（批处理没有 Game 视图）退回直接调用同一入口，日志里会写 KEY_FALLBACK。
    // 画面：3D 相机 → RT；InteractLayer 面板（准星等）以它为底渲染到第二张 RT；平板面板再以第二张为底渲染到最终 RT，按排序叠好再读出。
    // 批处理（带图形，不要 -nographics，不要 -quit）：-executeMethod RailwayRenaissance.Editor.TabletOverlayReview.Batch
    // 输出：tools/compile/tablet_overlay_review/*.png，日志里 TABLET_OVERLAY_REVIEW 开头的行是断言结果。
    [InitializeOnLoad]
    public static class TabletOverlayReview
    {
        const string PendingKey = "TabletOverlayReview.Pending";
        const string OutputDir = "tools/compile/tablet_overlay_review";
        const string OverlayPref = "Tablet.Overlay.Windowed.v1";
        const int W = 1920, H = 1080;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        static double deadline;
        static int lastFrame = -1, failures;
        static IEnumerator<object> steps;
        static Camera cam;
        static RenderTexture view, interactRt, finalRt;
        static VisualElement interactBackdrop, tabletBackdrop;
        static Keyboard keyboard;
        static InputSettings savedInputSettings;
        static bool hadOverlayPref, hadAimPref; static int overlayPrefSaved, aimPrefSaved;

        static TabletOverlayReview() { if (SessionState.GetBool(PendingKey, false)) Begin(); }

        public static void Batch()
        {
            Directory.CreateDirectory(OutputDir);
            SessionState.SetBool(PendingKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Begin();
            EditorApplication.isPlaying = true;
        }

        static void Begin()
        {
            deadline = EditorApplication.timeSinceStartup + 600.0;
            steps = null; lastFrame = -1; failures = 0;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("tablet overlay review timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                EditorApplication.QueuePlayerLoopUpdate();
                if (Time.frameCount == lastFrame) return;
                lastFrame = Time.frameCount;
                steps ??= Steps();
                if (!steps.MoveNext())
                {
                    Log("done, failures " + failures);
                    Finish(failures == 0 ? 0 : 1);
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(1); }
        }

        static void Finish(int code)
        {
            SessionState.SetBool(PendingKey, false);
            EditorApplication.update -= Tick;
            try { RestorePrefs(); } catch (Exception e) { Debug.LogException(e); }
            try
            {
                if (savedInputSettings != null) InputSystem.settings = savedInputSettings;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(code);
        }

        static void Log(string line) => Debug.Log("TABLET_OVERLAY_REVIEW " + line);

        static void Check(bool ok, string what)
        {
            if (!ok) failures++;
            Debug.Log("TABLET_OVERLAY_REVIEW " + (ok ? "PASS " : "FAIL ") + what);
        }

        // ---------- the run ----------

        static IEnumerator<object> Steps()
        {
            SavePrefs();
            PrepareKeyboard();

            // presentation settings from a throwaway file, so the motion runs at its defaults whatever this machine has chosen (减少动效)
            string scratch = Path.GetFullPath("Library/TabletOverlayReview/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            typeof(GameMainUI).GetField("PresentationReviewStorage", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, Path.Combine(scratch, "presentation.json"));

            // the tablet exists first, as when the player opens 驾驶台 from it; then the 3D line loads over the empty host scene
            GameMainUI.Show();
            var ui = GameMainUI.Instance;
            Check(ui != null, "GameMainUI built");
            var uiDoc = (UIDocument)typeof(GameMainUI).GetField("uiDoc", Hidden).GetValue(ui);
            var root = (VisualElement)typeof(GameMainUI).GetField("root", Hidden).GetValue(ui);
            root.style.display = DisplayStyle.None;                       // OpenCabApp hides the tablet the same way
            float sortingBefore = uiDoc.panelSettings.sortingOrder;
            Log("tablet sortingOrder at rest " + sortingBefore + "; reduce motion " + (ui.PresentationPreferences != null && ui.PresentationPreferences.ReduceMotion));

            Check(AtoLineLauncher.Open(null), "AtoLineLauncher.Open (" + AtoLineLauncher.TargetSceneName + ")");
            while (!AtoLineLauncher.Running) yield return null;
            foreach (var w in Frames(90)) yield return w;

            // crosshair mode for this run only: set the cached choice, not the saved one
            typeof(AimInput).GetField("crosshair", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, (bool?)true);
            var day = Object.FindAnyObjectByType<CabDaylightEnvironment>();
            if (day != null) { day.UseSkyInstance(); day.SetHour(12f); }
            PrepareCapture(uiDoc, root);
            foreach (var w in Frames(20)) yield return w;

            // 01 the world as it is, crosshair mode
            Check(!GameMainUI.OverlayActive, "01 overlay not active at start");
            Check(AimInput.Locked, "01 AimInput.Locked in crosshair mode");
            Check(!InteractPanel.ModalShown, "01 InteractPanel.ModalShown false");
            LogCursor("01");
            var lockAtRest = Cursor.lockState;      // batch mode has no game view to lock to, so the crosshair's lock reads back as it does here
            Check(!Cursor.visible, "01 pointer hidden in crosshair mode");
            foreach (var w in Capture("01_world_crosshair")) yield return w;

            // 02 Tab: the tablet rises; caught part way
            // every frame of the rise is read back; the one nearest half way is kept (batch frames are slow, so a fixed delay misses it)
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
            var rise = new List<(float opacity, float y, Texture2D image)>();
            double pressedAt = EditorApplication.timeSinceStartup; int pressedFrame = Time.frameCount;
            while (EditorApplication.timeSinceStartup - pressedAt < .6)
            {
                if (Time.frameCount - pressedFrame == 2) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                if (GameMainUI.OverlayActive)
                {
                    if (cam != null) cam.Render();
                    rise.Add((root.resolvedStyle.opacity, root.resolvedStyle.translate.y, Read()));
                }
                yield return null;
            }
            if (!GameMainUI.OverlayActive) { Log("KEY_FALLBACK Tab (show): calling the entry directly"); GameMainUI.ShowOverlay(); foreach (var w in Ms(600)) yield return w; }
            else Log("key Tab (show) handled by the game");
            Check(GameMainUI.OverlayActive, "02 OverlayActive after Tab");
            Log("02 rise samples (opacity / translate y): " + string.Join("  ", rise.ConvertAll(r => r.opacity.ToString("F2") + "/" + r.y.ToString("F0"))));
            int best = -1; float bestDistance = float.MaxValue;
            for (int i = 0; i < rise.Count; i++) { float d = Mathf.Abs(rise[i].opacity - .5f); if (d < bestDistance) { bestDistance = d; best = i; } }
            // the picture lags the style by up to a frame, so the frame after the chosen sample is the one that shows it
            int shown = Mathf.Min(best + 1, rise.Count - 1);
            Check(rise.Exists(r => r.opacity > .02f && r.opacity < .98f), "02 the tablet fades and rises in over several frames");
            if (shown >= 0) Save(rise[shown].image, "02_windowed_rising");
            foreach (var r in rise) Object.DestroyImmediate(r.image);

            // 03 windowed at rest
            foreach (var w in Ms(600)) yield return w;
            Check(GameMainUI.OverlayActive && GameMainUI.OverlayWindowed, "03 windowed overlay");
            Check(InteractPanel.ModalShown, "03 InteractPanel.ModalShown true");
            Check(InteractPanel.ExternalShown, "03 InteractPanel.ExternalShown true");
            Check(AimInput.Suspended, "03 AimInput.Suspended true");
            Check(!AimInput.Locked, "03 AimInput.Locked false");
            Check(Cursor.lockState != CursorLockMode.Locked && Cursor.visible, "03 cursor unlocked and visible (" + Cursor.lockState + ", visible " + Cursor.visible + ")");
            Check(uiDoc.panelSettings.sortingOrder >= 120f, "03 tablet sortingOrder >= 120 (" + uiDoc.panelSettings.sortingOrder + ")");
            Check(Mathf.Abs(root.resolvedStyle.opacity - 1f) < .01f, "03 opacity settled (" + root.resolvedStyle.opacity.ToString("F2") + ")");
            Check(Mathf.Abs(root.resolvedStyle.scale.value.x - .62f) < .01f, "03 window scale .62 (" + root.resolvedStyle.scale.value.x.ToString("F3") + ")");
            CheckChrome(root, "全屏 · F", "03");
            Check(!AtoLineLauncher.IsPaused, "03 world not paused");
            LogFrame(root, "03");
            foreach (var w in Capture("03_windowed")) yield return w;

            // 04 F: full screen
            foreach (var w in Press(Key.F, () => !GameMainUI.OverlayWindowed, GameMainUI.ToggleOverlayMode, "F (full screen)")) yield return w;
            foreach (var w in Ms(600)) yield return w;
            Check(GameMainUI.OverlayActive && !GameMainUI.OverlayWindowed, "04 full-screen overlay");
            Check(Mathf.Abs(root.resolvedStyle.scale.value.x - 1f) < .01f, "04 scale 1 (" + root.resolvedStyle.scale.value.x.ToString("F3") + ")");
            Check(!AimInput.Locked && Cursor.lockState != CursorLockMode.Locked, "04 still the mouse");
            CheckChrome(root, "窗口 · F", "04");
            foreach (var w in Capture("04_fullscreen")) yield return w;

            // 05 F again: back to the window
            foreach (var w in Press(Key.F, () => GameMainUI.OverlayWindowed, GameMainUI.ToggleOverlayMode, "F (window)")) yield return w;
            foreach (var w in Ms(600)) yield return w;
            Check(GameMainUI.OverlayActive && GameMainUI.OverlayWindowed, "05 windowed again");
            Check(Mathf.Abs(root.resolvedStyle.scale.value.x - .62f) < .01f, "05 window scale .62 (" + root.resolvedStyle.scale.value.x.ToString("F3") + ")");
            CheckChrome(root, "全屏 · F", "05");
            foreach (var w in Capture("05_windowed_again")) yield return w;

            // 06 Tab: put away, crosshair back
            foreach (var w in Press(Key.Tab, () => !GameMainUI.OverlayActive, GameMainUI.ToggleOverlay, "Tab (hide)")) yield return w;
            foreach (var w in Ms(600)) yield return w;
            Check(!GameMainUI.OverlayActive, "06 overlay put away");
            Check(root.resolvedStyle.display == DisplayStyle.None, "06 tablet root hidden");
            Check(!InteractPanel.ModalShown, "06 InteractPanel.ModalShown false");
            Check(!AimInput.Suspended && AimInput.Locked, "06 AimInput back to the crosshair");
            Check(Cursor.lockState == lockAtRest && !Cursor.visible, "06 cursor back as in 01: hidden, lock " + Cursor.lockState + " (01: " + lockAtRest + "), visible " + Cursor.visible);
            Check(Mathf.Approximately(uiDoc.panelSettings.sortingOrder, sortingBefore), "06 tablet sortingOrder restored (" + uiDoc.panelSettings.sortingOrder + ")");
            foreach (var w in Capture("06_put_away")) yield return w;

            // Esc on the desktop puts the tablet away and does not open the pause menu
            foreach (var w in Press(Key.Tab, () => GameMainUI.OverlayActive, GameMainUI.ToggleOverlay, "Tab (show again)")) yield return w;
            foreach (var w in Ms(500)) yield return w;
            foreach (var w in Press(Key.Escape, () => !GameMainUI.OverlayActive, GameMainUI.HideOverlay, "Esc (put away)")) yield return w;
            foreach (var w in Ms(500)) yield return w;
            foreach (var w in Frames(5)) yield return w;
            Check(!GameMainUI.OverlayActive, "07 Esc on the desktop put the tablet away");
            Check(!AtoLineLauncher.IsPaused, "07 the same Esc did not open the pause menu");
            Check(AimInput.Locked, "07 crosshair back after Esc");

            // the saved choices stay as they were
            Check(PlayerPrefs.GetInt(AimInput.Pref, -99) == (hadAimPref ? aimPrefSaved : -99), "Cab.Interaction.Aim.v1 unchanged (" + PlayerPrefs.GetInt(AimInput.Pref, -99) + ")");
            Check(PlayerPrefs.GetInt(OverlayPref, -99) == 1, "Tablet.Overlay.Windowed.v1 ends windowed after F twice");
        }

        // ---------- helpers ----------

        static IEnumerable<object> Frames(int n) { int end = Time.frameCount + n; while (Time.frameCount < end) yield return null; }
        static IEnumerable<object> Ms(int ms) { double end = EditorApplication.timeSinceStartup + ms / 1000.0; while (EditorApplication.timeSinceStartup < end) yield return null; }

        static void PrepareKeyboard()
        {
            savedInputSettings = InputSystem.settings;
            var s = Object.Instantiate(savedInputSettings);
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = s;
            keyboard = InputSystem.AddDevice<Keyboard>("TabletOverlayReviewKeyboard");
            keyboard.MakeCurrent();
        }

        // press and release a key on the review keyboard; if the press never reaches the game, call the same entry directly
        static IEnumerable<object> Press(Key key, Func<bool> done, Action fallback, string what)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            foreach (var w in Frames(2)) yield return w;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            for (int i = 0; i < 6 && !done(); i++) yield return null;
            if (done()) Log("key " + what + " handled by the game");
            else { Log("KEY_FALLBACK " + what + ": the key press did not reach the game, calling the entry directly"); fallback(); }
            yield return null;
        }

        static void SavePrefs()
        {
            hadOverlayPref = PlayerPrefs.HasKey(OverlayPref); overlayPrefSaved = PlayerPrefs.GetInt(OverlayPref, 1);
            hadAimPref = PlayerPrefs.HasKey(AimInput.Pref); aimPrefSaved = PlayerPrefs.GetInt(AimInput.Pref, 1);
            Log("prefs before: " + OverlayPref + "=" + (hadOverlayPref ? overlayPrefSaved.ToString() : "unset") + ", " + AimInput.Pref + "=" + (hadAimPref ? aimPrefSaved.ToString() : "unset"));
            PlayerPrefs.SetInt(OverlayPref, 1);           // the run starts from the default (windowed)
        }

        static void RestorePrefs()
        {
            if (hadOverlayPref) PlayerPrefs.SetInt(OverlayPref, overlayPrefSaved); else PlayerPrefs.DeleteKey(OverlayPref);
            PlayerPrefs.Save();
            Log("prefs restored: " + OverlayPref + "=" + (PlayerPrefs.HasKey(OverlayPref) ? PlayerPrefs.GetInt(OverlayPref).ToString() : "unset") + ", " + AimInput.Pref + "=" + (PlayerPrefs.HasKey(AimInput.Pref) ? PlayerPrefs.GetInt(AimInput.Pref).ToString() : "unset"));
        }

        static void PrepareCapture(UIDocument uiDoc, VisualElement root)
        {
            cam = Camera.main;
            if (cam == null) foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c.enabled && c.targetTexture == null) { cam = c; break; }
            Log("camera " + (cam != null ? cam.name : "none") + ", screen " + Screen.width + "x" + Screen.height);
            view = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; view.Create();
            interactRt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); interactRt.Create();
            finalRt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); finalRt.Create();
            if (cam != null) cam.targetTexture = view;

            // 3D interaction layer (crosshair, prompts) over the camera picture
            var layer = InteractLayer.Instance.Document;
            layer.panelSettings.targetTexture = interactRt; layer.panelSettings.clearColor = true; layer.panelSettings.colorClearValue = Color.black;
            interactBackdrop = Backdrop(view);
            layer.rootVisualElement.Insert(0, interactBackdrop);

            // the tablet panel over that
            uiDoc.panelSettings.targetTexture = finalRt; uiDoc.panelSettings.clearColor = true; uiDoc.panelSettings.colorClearValue = Color.black;
            tabletBackdrop = Backdrop(interactRt);
            root.parent.Insert(0, tabletBackdrop);
            Log("tablet root parent " + root.parent?.GetType().Name + " children " + root.parent?.childCount);
        }

        static VisualElement Backdrop(RenderTexture rt)
        {
            var e = new VisualElement { name = "tablet-overlay-review-backdrop", pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
            e.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(rt));
            return e;
        }

        // render the world, let both panels repaint over it, then read the composed picture
        static IEnumerable<object> Capture(string name)
        {
            if (cam != null) cam.Render();
            foreach (var w in Frames(2)) yield return w;
            if (cam != null) cam.Render();
            yield return null;
            var image = Read();
            Save(image, name);
            Object.DestroyImmediate(image);
        }

        static Texture2D Read()
        {
            var previous = RenderTexture.active;
            RenderTexture.active = finalRt;
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
            RenderTexture.active = previous;
            return image;
        }

        static void Save(Texture2D image, string name)
        {
            string path = Path.GetFullPath(Path.Combine(OutputDir, name + ".png"));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Log("shot " + path);
        }

        static void LogCursor(string tag) => Log(tag + " cursor " + Cursor.lockState + " visible " + Cursor.visible + ", Locked " + AimInput.Locked + ", Suspended " + AimInput.Suspended + ", ModalShown " + InteractPanel.ModalShown);

        static void LogFrame(VisualElement root, string tag)
        {
            var b = root.worldBound;
            Log(tag + " tablet bounds " + b + " in panel " + root.panel?.visualTree.layout.size + ", border " + root.resolvedStyle.borderTopWidth.ToString("F1") + " radius " + root.resolvedStyle.borderTopLeftRadius.ToString("F1"));
        }

        static void CheckChrome(VisualElement root, string modeText, string tag)
        {
            var chrome = root.panel.visualTree.Q<VisualElement>("tablet-overlay-chrome");
            Check(chrome != null && chrome.resolvedStyle.display == DisplayStyle.Flex && chrome.resolvedStyle.opacity > .99f, tag + " overlay buttons shown");
            if (chrome == null) return;
            var labels = chrome.Query<Label>().ToList();
            Check(labels.Count == 2 && labels[0].text == modeText && labels[1].text == "收起 · Tab", tag + " buttons read '" + string.Join("' '", labels.ConvertAll(l => l.text)) + "'");
            var b = chrome.worldBound; var r = root.worldBound; var p = root.panel.visualTree.layout;
            Check(b.xMin >= 0 && b.yMin >= 0 && b.xMax <= p.width + 1 && b.yMax <= p.height + 1, tag + " buttons on screen (" + b + " in " + p.size + ")");
            if (GameMainUI.OverlayWindowed)
                Check(b.yMin >= r.yMax - .5f && Mathf.Abs(b.xMax - r.xMax) < 1.5f, tag + " buttons hang under the window's lower right corner, clear of the tablet (" + b + " under " + r + ")");
            else
                Check(b.xMin < r.width * .25f && b.yMax > r.height * .85f, tag + " buttons in the lower left in full screen, clear of the 岁月 bubble (" + b + ")");
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.UI.Tablet;
using RailwayRenaissance.UI.Tablet.Account;
using RailwayRenaissance.UI.Tablet.SystemShell;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.Editor
{
    // Batch review of the tablet held in the hands (HeldTablet, stage 1b). Same real entry as TabletOverlayReview:
    // empty scene → GameMainUI.Show → AtoLineLauncher.Open, then a review keyboard and mouse press Tab / F and click on the glass.
    // For the cab walking view (5) and the driver's seat (0) it captures: before Tab, mid pull-out, held with the pointer over a
    // desktop icon, the button held (finger down), after F (full screen, tablet put away) and after Tab (put away, pitch back).
    // If the line scene has the corridor bridge, it also steps off the train and captures first and third person.
    // Batch (with graphics, no -nographics, no -quit): -executeMethod RailwayRenaissance.Editor.HeldTabletReview.Batch
    // Output: HELD_TABLET_REVIEW_OUT (default tools/compile/held_tablet_review); log lines start HELD_TABLET_REVIEW.
    [InitializeOnLoad]
    public static class HeldTabletReview
    {
        const string PendingKey = "HeldTabletReview.Pending";
        const string OutKey = "HeldTabletReview.Out";
        const string OverlayPref = "Tablet.Overlay.Windowed.v1";
        const int CaptureWidth = 1920;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags HiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;
        static readonly string[] SafeApps = { "设置", "笔记", "相册", "天气", "音乐" };

        static double deadline;
        static int lastFrame = -1, failures;
        static IEnumerator<object> steps;
        static Camera cam;
        static RenderTexture view, interactRt, finalRt;
        static VisualElement interactBackdrop, tabletBackdrop;
        static Keyboard keyboard;
        static Mouse mouse;
        static InputSettings savedInputSettings;
        static bool hadOverlayPref; static int overlayPrefSaved;
        static string outDir;
        static GameMainUI ui; static UIDocument uiDoc; static VisualElement root;

        static HeldTabletReview() { if (SessionState.GetBool(PendingKey, false)) Begin(); }

        public static void Batch()
        {
            string dir = Environment.GetEnvironmentVariable("HELD_TABLET_REVIEW_OUT");
            if (string.IsNullOrEmpty(dir)) dir = "tools/compile/held_tablet_review";
            SessionState.SetString(OutKey, Path.GetFullPath(dir));
            SessionState.SetBool(PendingKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Begin();
            EditorApplication.isPlaying = true;
        }

        static void Begin()
        {
            outDir = SessionState.GetString(OutKey, Path.GetFullPath("tools/compile/held_tablet_review"));
            Directory.CreateDirectory(outDir);
            deadline = EditorApplication.timeSinceStartup + 900.0;
            steps = null; lastFrame = -1; failures = 0;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("held tablet review timed out");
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
                if (mouse != null) InputSystem.RemoveDevice(mouse);
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(code);
        }

        static void Log(string line) => Debug.Log("HELD_TABLET_REVIEW " + line);
        static void Check(bool ok, string what) { if (!ok) failures++; Debug.Log("HELD_TABLET_REVIEW " + (ok ? "PASS " : "FAIL ") + what); }

        // ---------- the run ----------

        static IEnumerator<object> Steps()
        {
            SavePrefs();
            PrepareInput();

            // presentation settings from a throwaway file: reduce motion off, the motion at its defaults
            string scratch = Path.GetFullPath("Library/HeldTabletReview/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            typeof(GameMainUI).GetField("PresentationReviewStorage", HiddenStatic)?.SetValue(null, Path.Combine(scratch, "presentation.json"));

            GameMainUI.Show();
            ui = GameMainUI.Instance;
            Check(ui != null, "GameMainUI built");
            uiDoc = (UIDocument)typeof(GameMainUI).GetField("uiDoc", Hidden).GetValue(ui);
            root = (VisualElement)typeof(GameMainUI).GetField("root", Hidden).GetValue(ui);
            root.style.display = DisplayStyle.None;
            bool reduce = ui.PresentationPreferences != null && ui.PresentationPreferences.ReduceMotion;
            Check(!reduce, "reduce motion is off for the run (" + reduce + ")");

            Check(AtoLineLauncher.Open(null), "AtoLineLauncher.Open (" + AtoLineLauncher.TargetSceneName + ")");
            while (!AtoLineLauncher.Running) yield return null;
            foreach (var w in Frames(90)) yield return w;

            typeof(AimInput).GetField("crosshair", HiddenStatic).SetValue(null, (bool?)true);
            var day = Object.FindAnyObjectByType<CabDaylightEnvironment>();
            if (day != null) { day.UseSkyInstance(); day.SetHour(12f); }
            var views = Object.FindAnyObjectByType<AtoCameraViews>();
            Check(views != null, "AtoCameraViews in the scene");
            PrepareCapture();
            Log("model " + (Resources.Load<GameObject>("Models/Tablet/HeldTablet") != null ? "Resources/Models/Tablet/HeldTablet loaded" : "missing, plain slab"));

            foreach (var (index, tag) in new[] { (5, "view5_walk"), (0, "view0_seat") })
            {
                views.Show(index);
                foreach (var w in Frames(60)) yield return w;
                Log(tag + " views.Current " + views.Current + " walking " + views.Walking + " driving " + views.Driving);
                foreach (var w in RunView(tag, true)) yield return w;
                foreach (var w in Ms(400)) yield return w;
            }

            // the corridor, as the protagonist on foot
            var bridge = Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            if (bridge == null) { Log("CORRIDOR not reachable: no WufengCorridorTrainBridge in " + AtoLineLauncher.TargetSceneName); yield break; }
            views.Show(5);
            foreach (var w in Frames(30)) yield return w;
            bool off = bridge.StepOffTrain();
            foreach (var w in Frames(90)) yield return w;
            Log("CORRIDOR StepOffTrain " + off + ", walking " + bridge.IsWorldWalking + ", protagonist " + (bridge.WalkingProtagonist != null) + ", boarding " + bridge.IsBoarding);
            if (!off || !bridge.IsWorldWalking) { Log("CORRIDOR not reachable: could not step off the train"); yield break; }
            if (bridge.WalkingProtagonist == null) Log("CORRIDOR walking without a protagonist figure: HeldTablet has no holder here (crew member / mouse?)");

            bridge.SetThirdPerson(false);
            foreach (var w in Frames(30)) yield return w;
            if (cam != Camera.main) PrepareCamera();
            foreach (var w in RunCorridor("corridor_first", false)) yield return w;

            bridge.SetThirdPerson(true);
            foreach (var w in Frames(30)) yield return w;
            if (cam != Camera.main) PrepareCamera();
            foreach (var w in RunCorridor("corridor_third", true)) yield return w;

            bridge.SetThirdPerson(false);
            bridge.StepOnTrain(5);
            foreach (var w in Frames(30)) yield return w;
            foreach (var w in ReviewTouchWake()) yield return w;
        }

        // one cab view: a before, b pull-out, c held + pointer over an icon, d finger down, e F full screen, f Tab put away
        static IEnumerable<object> RunView(string tag, bool full)
        {
            if (cam != Camera.main) PrepareCamera();
            ReturnHome();
            foreach (var w in Frames(10)) yield return w;
            float pitch0 = Pitch(), near0 = cam.nearClipPlane;
            int worldMask = cam.cullingMask;
            var worldClear = cam.clearFlags;
            var quality = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            float renderScale = quality != null ? quality.renderScale : 1f;
            int samples = quality != null ? quality.msaaSampleCount : 1;
            Check(!HeldTablet.Held && !GameMainUI.OverlayActive, tag + " a nothing in the hands before Tab");
            Log(tag + " a camera local pitch " + pitch0.ToString("F2") + " near " + near0.ToString("F3"));
            foreach (var w in Capture(tag + "_a_before")) yield return w;

            // b: request the lift, then inspect the first animated frames.
            float gameTimeBefore = Time.time, timeScaleBefore = Time.timeScale;
            var simulation = Object.FindAnyObjectByType<CabSimulationDriver>();
            long? tickBefore = simulation?.Model?.State.Tick;
            double pressedAt = EditorApplication.timeSinceStartup;
            foreach (var w in Press(Key.Tab, () => GameMainUI.OverlayActive, HeldTablet.Raise, "Tab (raise)")) yield return w;
            while (EditorApplication.timeSinceStartup - pressedAt < .25) yield return null;
            float shownB = Shown(), pitchB = Pitch();
            Log(tag + " b at " + (EditorApplication.timeSinceStartup - pressedAt).ToString("F2") + " s: shown " + shownB.ToString("F2") + " pitch " + pitchB.ToString("F2"));
            Check(GameMainUI.OverlayActive && shownB > 0f, tag + " b lift started (shown " + shownB.ToString("F2") + ")");
            foreach (var w in Capture(tag + "_b_pullout")) yield return w;

            // c: held, pointer over a desktop icon on the glass
            while (EditorApplication.timeSinceStartup - pressedAt < 1.0) yield return null;
            float pitchC = Pitch();
            Check(HeldTablet.Held && Shown() >= .999f, tag + " c HeldTablet.Held, fully out (shown " + Shown().ToString("F2") + ")");
            Check(GameMainUI.OverlayActive && GameMainUI.OverlayWindowed, tag + " c overlay active, windowed");
            Check(GameMainUI.OverlayOnSurface, tag + " c GameMainUI.OverlayOnSurface");
            Check(cam.cullingMask == worldMask && cam.clearFlags == worldClear &&
                (quality == null || (quality.renderScale == renderScale && quality.msaaSampleCount == samples)),
                tag + " c handheld retains the world camera quality");
            var display = uiDoc.panelSettings.targetTexture;
            Check(display != null && display.height >= 540 && display.height <= 1080,
                tag + " c bounded display texture (" + (display != null ? display.width + "x" + display.height : "none") + ")");
            long? tickAfter = simulation?.Model?.State.Tick;
            Check(InteractPanel.ModalShown && Time.timeScale == timeScaleBefore && Time.time > gameTimeBefore &&
                tickBefore.HasValue && tickAfter > tickBefore, tag + " c world time and simulation tick advance with modal input (" + tickBefore + " -> " + tickAfter + ")");
            Check(pitchC > pitch0 + 1f, tag + " c looks down: pitch " + pitch0.ToString("F2") + " -> " + pitchC.ToString("F2") + " (+" + (pitchC - pitch0).ToString("F2") + ")");
            Log(tag + " c near plane " + cam.nearClipPlane.ToString("F3"));

            CheckAttachedActions(tag);
            if (TabletFlag("screenOff"))
            {
                var part = GameObject.Find("HeldTablet_Model").transform.Find("PowerKey__camera_trim");
                if (part == null)
                    part = Array.Find(GameObject.Find("HeldTablet_Model").GetComponentsInChildren<Transform>(),
                        element => element.name == "PowerKey__camera_trim");
                var projected = cam.WorldToScreenPoint(part.GetComponent<Renderer>().bounds.center);
                int key = (int)typeof(HeldTablet).GetMethod("ModelKeyAt", Hidden)
                    .Invoke(Held(), new object[] { new Vector2(projected.x, projected.y) });
                Check(key == 0, "WAKE the real power key is picked by the camera ray");
                Check(root.Q("tablet-lock-art").resolvedStyle.display == DisplayStyle.None, "WAKE screen starts dark");
                foreach (var w in WakeAndUnlock(true)) yield return w;
            }
            var icon = PickIcon(out string app);
            Check(icon != null, tag + " c a desktop icon to point at (" + app + ")");
            Vector2 screen = Vector2.zero; bool aimed = false;
            if (icon != null)
            {
                var size = root.panel.visualTree.layout.size;
                var c = icon.worldBound.center;
                Vector2 uv = new Vector2(c.x / size.x, 1f - c.y / size.y);
                Vector3 world = GlassPoint(uv.x, uv.y);
                Vector3 sp = cam.WorldToScreenPoint(world);
                screen = new Vector2(sp.x, sp.y);
                var back = ScreenToUv(screen);
                aimed = back.HasValue && (back.Value - uv).magnitude < .01f;
                Log(tag + " c icon '" + app + "' panel " + c + " of " + size + " uv " + uv.ToString("F3") + " screen " + screen.ToString("F1") + " (camera " + cam.pixelWidth + "x" + cam.pixelHeight + ", Screen " + Screen.width + "x" + Screen.height + ")");
                Check(aimed, tag + " c screen point maps back onto the icon on the glass (" + (back.HasValue ? back.Value.ToString("F3") : "off the glass") + ")");
                MoveMouse(screen, false);
            }
            float validHoverSeconds = 0f;
            for (int frame = 0; frame < 12; frame++)
            {
                if (aimed)
                {
                    // Exercise an active pointer. Stationary hover now intentionally lowers the finger.
                    MoveMouse(screen + new Vector2(frame % 2 == 0 ? 2f : -2f, 0f), false);
                    validHoverSeconds = (AimInput.Position - screen).sqrMagnitude < 25f
                        ? validHoverSeconds + Mathf.Min(Time.unscaledDeltaTime, .05f)
                        : 0f;
                }
                yield return null;
            }
            Vector3 finger = FingerUv();
            Log(tag + " c finger uv " + finger.ToString("F3") + " pointer " + AimInput.Position.ToString("F1"));
            if (aimed && validHoverSeconds >= .3f && ScreenToUv(AimInput.Position) is Vector2 stableUv)
                Check(((Vector2)finger - stableUv).magnitude < .03f, tag + " c finger follows an active pointer");
            else if (aimed) Log(tag + " c hover needs a focused Game view; the batch pointer was not stable");
            foreach (var w in Capture(tag + "_c_held_pointer")) yield return w;

            // d: left button held over the icon
            if (icon != null)
            {
                var before = ActiveApp();
                MoveMouse(screen, true);
                foreach (var w in Ms(200)) yield return w;
                float press = Press01();
                Check(press > .9f, tag + " d finger pressed (press " + press.ToString("F2") + ")");
                foreach (var w in Capture(tag + "_d_pressed")) yield return w;
                MoveMouse(screen, false);
                foreach (var w in Ms(500)) yield return w;
                string after = ActiveApp();
                bool opened = after == app && before != app;
                if (opened) Log(tag + " d click reached the tablet UI through the input system: '" + app + "' opened");
                else
                {
                    Log("CLICK_FALLBACK " + tag + " the click did not open '" + app + "' (active '" + after + "'); dispatching it at the glass point instead");
                    opened = DispatchAt(screen, icon) && ActiveApp() == app;
                    foreach (var w in Frames(5)) yield return w;
                    opened = opened || ActiveApp() == app;
                }
                Check(opened, tag + " d a click on the glass opened '" + app + "' (active '" + ActiveApp() + "')");
                foreach (var w in Ms(400)) yield return w;
            }

            if (tag == "view0_seat" && !string.IsNullOrEmpty(ActiveApp()))
            {
                string suspended = ActiveApp();
                ReviewHardwareClick("overlay-world-hardware-power");
                foreach (var w in Frames(2)) yield return w;
                Check(TabletFlag("screenOff") && !ui.unlocked, "WAKE power locks the active app");
                foreach (var w in WakeAndUnlock(false)) yield return w;
                Check(ActiveApp() == suspended, "WAKE unlock restores the same task");

                var savedVolume = RailwayRenaissance.UI.Tablet.Apps.MusicLibrarySession.State.volume;
                ReviewHardwareClick(savedVolume >= .5f ? "overlay-world-hardware-down" : "overlay-world-hardware-up");
                Check(Mathf.Abs(RailwayRenaissance.UI.Tablet.Apps.MusicLibrarySession.State.volume - savedVolume) > .03f,
                    "WAKE rocker changes tablet media volume");
                RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.SetVolume(savedVolume);
            }

            // e: F, full screen: the tablet goes down, the UI goes to the screen
            float beforeFullscreen = Time.time;
            long? fullscreenStartTick = simulation?.Model?.State.Tick;
            foreach (var w in Press(Key.F, () => !GameMainUI.OverlayWindowed, GameMainUI.ToggleOverlayMode, "F (full screen)")) yield return w;
            foreach (var w in Ms(900)) yield return w;
            float pitchE = Pitch();
            Check(GameMainUI.OverlayActive && !GameMainUI.OverlayWindowed, tag + " e full-screen overlay");
            Check(!HeldTablet.Held, tag + " e tablet put down in full screen");
            Check(!GameMainUI.OverlayOnSurface, tag + " e UI off the glass");
            var fallback = root.parent.Q<Button>("overlay-world-power");
            Check(fallback?.resolvedStyle.display == DisplayStyle.Flex, "WAKE full screen offers the screen action");
            Check(Camera.main == cam && cam.enabled && cam.cullingMask == 0 && cam.clearFlags == CameraClearFlags.SolidColor,
                tag + " e opaque tablet hides world drawing without disabling its camera");
            Check(Time.time > beforeFullscreen && fullscreenStartTick.HasValue && simulation?.Model?.State.Tick > fullscreenStartTick,
                tag + " e simulation advances behind the fullscreen tablet");
            Check(Mathf.Abs(pitchE - pitch0) < .05f, tag + " e pitch back " + pitchE.ToString("F2") + " (start " + pitch0.ToString("F2") + ")");
            foreach (var w in CaptureScreenPanel(tag + "_e_fullscreen")) yield return w;

            // back to the window: the tablet comes up again, then Tab puts it away
            foreach (var w in Press(Key.F, () => GameMainUI.OverlayWindowed, GameMainUI.ToggleOverlayMode, "F (window)")) yield return w;
            foreach (var w in Ms(1000)) yield return w;
            Check(HeldTablet.Held && GameMainUI.OverlayOnSurface, tag + " F again: in the hands and on the glass again");
            Check(cam.cullingMask == worldMask && cam.clearFlags == worldClear, tag + " F again: world rendering restored");
            double tabAt = EditorApplication.timeSinceStartup;
            foreach (var w in Press(Key.Tab, () => !GameMainUI.OverlayActive, GameMainUI.ToggleOverlay, "Tab (put away)")) yield return w;
            while (EditorApplication.timeSinceStartup - tabAt < 1.0) yield return null;
            float pitchF = Pitch();
            Check(!GameMainUI.OverlayActive && !HeldTablet.Held && !GameMainUI.OverlayOnSurface, tag + " f put away (overlay " + GameMainUI.OverlayActive + ", held " + HeldTablet.Held + ", on glass " + GameMainUI.OverlayOnSurface + ")");
            Check(Mathf.Abs(pitchF - pitch0) < .05f, tag + " f camera pitch back to its start " + pitchF.ToString("F2") + " (start " + pitch0.ToString("F2") + ", held " + pitchC.ToString("F2") + ")");
            Check(Mathf.Approximately(cam.nearClipPlane, near0), tag + " f near plane restored " + cam.nearClipPlane.ToString("F3") + " (start " + near0.ToString("F3") + ")");
            Check(AimInput.Locked, tag + " f crosshair back");
            foreach (var w in Capture(tag + "_f_put_away")) yield return w;
        }

        static IEnumerable<object> RunCorridor(string tag, bool third)
        {
            float pitch0 = Pitch();
            double at = EditorApplication.timeSinceStartup;
            foreach (var w in Press(Key.Tab, () => GameMainUI.OverlayActive, HeldTablet.Raise, "Tab (raise, " + tag + ")")) yield return w;
            while (EditorApplication.timeSinceStartup - at < 1.0) yield return null;
            Log(tag + " held " + HeldTablet.Held + " shown " + Shown().ToString("F2") + " on glass " + GameMainUI.OverlayOnSurface + " pitch " + pitch0.ToString("F2") + " -> " + Pitch().ToString("F2"));
            Check(HeldTablet.Held, tag + " HeldTablet.Held");
            Check(GameMainUI.OverlayOnSurface == !third, tag + " OverlayOnSurface " + GameMainUI.OverlayOnSurface + " (expected " + !third + ")");
            if (third) foreach (var w in CaptureScreenPanel(tag + "_held")) yield return w;
            else foreach (var w in Capture(tag + "_held")) yield return w;
            at = EditorApplication.timeSinceStartup;
            foreach (var w in Press(Key.Tab, () => !GameMainUI.OverlayActive, GameMainUI.ToggleOverlay, "Tab (put away, " + tag + ")")) yield return w;
            while (EditorApplication.timeSinceStartup - at < 1.0) yield return null;
            Check(!HeldTablet.Held && !GameMainUI.OverlayActive, tag + " put away");
            Check(Mathf.Abs(Pitch() - pitch0) < .05f, tag + " pitch back " + Pitch().ToString("F2") + " (start " + pitch0.ToString("F2") + ")");
        }

        // ---------- reflection on the pieces under review ----------

        static object Held() => typeof(HeldTablet).GetField("instance", HiddenStatic)?.GetValue(null);
        static float Shown() { var h = Held(); return h == null ? 0f : (float)typeof(HeldTablet).GetField("shown", Hidden).GetValue(h); }
        static float Press01() { var h = Held(); return h == null ? 0f : (float)typeof(HeldTablet).GetField("press", Hidden).GetValue(h); }
        static Vector3 FingerUv() { var h = Held(); return h == null ? Vector3.zero : (Vector3)typeof(HeldTablet).GetField("fingerUv", Hidden).GetValue(h); }
        static Vector3 GlassPoint(float u, float v) => (Vector3)typeof(HeldTablet).GetMethod("GlassPoint", Hidden).Invoke(Held(), new object[] { u, v, 0f });
        static Vector2? ScreenToUv(Vector2 p) => (Vector2?)typeof(HeldTablet).GetMethod("ScreenToUv", Hidden).Invoke(Held(), new object[] { p });

        static string ActiveApp()
        {
            var task = typeof(GameMainUI).GetField("activeTabletTask", Hidden).GetValue(ui);
            return task == null ? "" : (string)task.GetType().GetProperty("AppId")?.GetValue(task) ?? "";
        }

        static bool TabletFlag(string name) => (bool)typeof(GameMainUI).GetField(name, Hidden).GetValue(ui);

        static void CheckAttachedActions(string tag)
        {
            var actions = InteractLayer.Instance.Root.Q("tablet-overlay-chrome");
            var sheet = actions?.parent;
            Check(sheet != null, tag + " tablet actions share the world interaction panel");
            if (sheet == null) return;
            var size = InteractLayer.Size(sheet);
            Vector3 a = GlassPoint(-.025f, -.04f), b = GlassPoint(-.025f, 1.04f);
            Vector3 c = GlassPoint(1.025f, -.04f), d = GlassPoint(1.025f, 1.04f);
            float right = size.x * Mathf.Max(cam.WorldToViewportPoint(c).x, cam.WorldToViewportPoint(d).x);
            float start = actions.style.translate.value.x.value;
            if (right + 134f < size.x)
                Check(Mathf.Abs(start - right - 14f) < 6f, tag + " tablet actions sit next to the projected bezel");
            var position = typeof(GameMainUI).GetMethod("PositionHeldTabletChrome", HiddenStatic);
            Vector3 exampleMotion = cam.transform.right * .016f;
            position.Invoke(null, new object[] { cam, a + exampleMotion, b + exampleMotion, c + exampleMotion, d + exampleMotion });
            float after = actions.style.translate.value.x.value;
            Check(Mathf.Abs(after - start) > 3f, tag + " tablet actions move with the model projection");
            position.Invoke(null, new object[] { cam, a, b, c, d });
        }

        static IEnumerable<object> WakeAndUnlock(bool capture)
        {
            var rail = InteractLayer.Instance.Root.Q("tablet-overlay-chrome");
            var screenAction = InteractLayer.Instance.Root.Q<Button>("overlay-world-hardware-power");
            var modeAction = rail.Q<Button>("overlay-world-mode");
            var closeAction = rail.Q<Button>("overlay-world-close");
            Check(closeAction.worldBound.yMin - modeAction.worldBound.yMax >= 4f, "WAKE window actions have a visible gap");
            Check(rail.Q("overlay-world-power").resolvedStyle.display == DisplayStyle.None &&
                rail.Q("overlay-world-volume-down").resolvedStyle.display == DisplayStyle.None &&
                rail.Q("overlay-world-volume-up").resolvedStyle.display == DisplayStyle.None,
                "WAKE visible hardware keys have no duplicate rail buttons");
            Check(screenAction.Q<Label>("action-label").text == "亮屏", "WAKE standby action reads 亮屏");
            ReviewHardwareClick("overlay-world-hardware-power");
            Check(!TabletFlag("screenOff") && !ui.unlocked, "WAKE power opens the lock screen");
            Check(screenAction.Q<Label>("action-label").text == "息屏",
                "WAKE active screen actions read 息屏");
            foreach (var w in Ms(620)) yield return w;
            var art = root.Q<Image>("tablet-lock-art");
            Check(art.image?.name == "wufeng_lock_blue_hour", "WAKE dedicated wallpaper loaded");
            Check(TabletFlag("faceReady") && !ui.unlocked, "WAKE face confirmation waits on lock screen");
            if (capture) foreach (var w in Capture("lockscreen_held")) yield return w;
            var lockView = root.Q("tablet-lock");
            using (var evt = ClickEvent.GetPooled()) { evt.target = lockView; lockView.SendEvent(evt); }
            foreach (var w in Ms(350)) yield return w;
            Check(ui.unlocked && lockView.resolvedStyle.display == DisplayStyle.None, "WAKE tap enters the device");
        }

        static void ReviewHardwareClick(string name)
        {
            var button = InteractLayer.Instance.Root.Q<Button>(name);
            ReviewButtonClick(button, name);
        }

        static IEnumerable<object> ReviewTouchWake()
        {
            GameMainUI.ToggleOverlayFromTouch();
            foreach (var w in Ms(500)) yield return w;
            if (GameMainUI.OverlayWindowed) GameMainUI.ToggleOverlayMode();
            foreach (var w in Ms(500)) yield return w;
            var outsideActions = root.parent.Q("tablet-overlay-chrome");
            Check(outsideActions != null && outsideActions.worldBound.yMin >= root.worldBound.yMax,
                "WAKE fullscreen game controls stay outside the tablet display");

            var screenButton = root.parent.Q<Button>("overlay-world-power");
            var lockView = root.Q("tablet-lock");
            var art = root.Q<Image>("tablet-lock-art");
            ReviewButtonClick(screenButton, "touch screen toggle");
            foreach (var w in Frames(2)) yield return w;
            Check(TabletFlag("screenOff"), "WAKE touch overlay permits manual standby");
            using (var evt = ClickEvent.GetPooled()) { evt.target = lockView; lockView.SendEvent(evt); }
            foreach (var w in Ms(580)) yield return w;
            Check(!TabletFlag("screenOff") && art.resolvedStyle.display == DisplayStyle.Flex && !ui.unlocked,
                "WAKE tapping the dark software screen lights the lock screen");

            ReviewButtonClick(screenButton, "touch screen toggle before reopening");
            foreach (var w in Frames(2)) yield return w;
            GameMainUI.HideOverlayImmediate();
            GameMainUI.ToggleOverlayFromTouch();
            foreach (var w in Ms(650)) yield return w;
            Check(!TabletFlag("screenOff") && art.resolvedStyle.display == DisplayStyle.Flex && !ui.unlocked,
                "WAKE touch entry opens a visible fullscreen lock screen after standby");
            using (var evt = ClickEvent.GetPooled()) { evt.target = lockView; lockView.SendEvent(evt); }
            foreach (var w in Ms(500)) yield return w;
            ReviewButtonClick(root.parent.Q<Button>("overlay-world-home"), "fullscreen home before pager");
            foreach (var w in Frames(3)) yield return w;
            ReviewDesktopIsland();
            foreach (var w in ReviewDesktopPager()) yield return w;
            foreach (var w in ReviewArirangStore()) yield return w;
            foreach (var w in ReviewLoginMotion()) yield return w;
            foreach (var w in ReviewSiliVaccine()) yield return w;
            GameMainUI.HideOverlayImmediate();
        }

        static IEnumerable<object> ReviewSiliVaccine()
        {
            const string history = "Tablet.SiliVaccine.History.v1", receipt = "Tablet.Arirang.Receipt.training";
            bool hadHistory = PlayerPrefs.HasKey(history), hadReceipt = PlayerPrefs.HasKey(receipt);
            string priorHistory = PlayerPrefs.GetString(history);
            int priorReceipt = PlayerPrefs.GetInt(receipt);
            try
            {
                PlayerPrefs.DeleteKey(history);
                PlayerPrefs.SetInt(receipt, 7);
                GameMainUI.OpenTabletApp("白头疫苗");
                foreach (var w in Ms(350)) yield return w;
                Check(root.Q("sili-vaccine") != null && root.Q("sili-tab-overview") != null &&
                      root.Q("sili-tab-scan") != null && root.Q("sili-tab-history") != null,
                    "SILI tablet launcher opens all three tabs");
                foreach (var w in CaptureScreenPanel("sili_overview")) yield return w;
                ReviewButtonClick(root.Q<Button>("sili-quick"), "sili starts quick check");
                foreach (var w in Ms(520)) yield return w;
                Check(root.Q<Button>("sili-record-0")?.text.Contains("1 项待核对") == true &&
                      PlayerPrefs.GetString(history).Contains("白头教育") && PlayerPrefs.GetInt(receipt) == 7,
                    "SILI flags a malformed installed receipt, records it and preserves the source");
                foreach (var w in CaptureScreenPanel("sili_history")) yield return w;
                PlayerPrefs.SetInt(receipt, 1);
                ReviewButtonClick(root.Q<Button>("sili-tab-scan"), "sili opens scan tab");
                foreach (var w in Frames(3)) yield return w;
                foreach (var w in CaptureScreenPanel("sili_scan")) yield return w;
                ReviewButtonClick(root.Q<Button>("sili-start-full"), "sili starts full check");
                foreach (var w in Ms(1070)) yield return w;
                string saved = PlayerPrefs.GetString(history);
                Check(root.Q("sili-record-1") != null && saved.Contains("桌面布局") && saved.Contains("笔记存档") &&
                      saved.Contains("完整检查"), "SILI full scan records storage checks alongside previous results");
                ReviewButtonClick(root.Q<Button>("sili-tab-overview"), "sili returns to overview");
                foreach (var w in Frames(3)) yield return w;
                Check(root.Q("sili-quick") != null, "SILI overview remains accessible after completed checks");
            }
            finally
            {
                if (hadHistory) PlayerPrefs.SetString(history, priorHistory); else PlayerPrefs.DeleteKey(history);
                if (hadReceipt) PlayerPrefs.SetInt(receipt, priorReceipt); else PlayerPrefs.DeleteKey(receipt);
                PlayerPrefs.Save();
            }
        }

        static IEnumerable<object> ReviewLoginMotion()
        {
            const string profile = "XiaomiAccountProfile_v1", grants = "TabletXiaomiSignInApps";
            const string legacy = "XiaomiAccount", setup = "TabletSetupDone_v1", password = "ReviewPad48";
            var saved = new Dictionary<string, string>();
            foreach (string key in new[] { profile, grants, legacy })
            {
                if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetString(key);
                PlayerPrefs.DeleteKey(key);
            }
            int previousSetup = PlayerPrefs.GetInt(setup, -1);
            bool reduced = TabletTheme.ReduceMotion;
            var accent = TabletTheme.AccentKind;
            bool contrast = TabletTheme.HighContrast;
            try
            {
                AccountService.ReloadFromPrefs();
                Check(AccountService.Register("10123456789", password, "验收旅客", 0) == null, "LOGIN local fixture account available");
                TabletTheme.Apply(accent, contrast, false);
                GameMainUI.OpenTabletApp("笔记");
                foreach (var w in Ms(340)) yield return w;
                ReviewButtonClick(root.Q<Button>("notes-account"), "notes login entry");
                var overlay = root.Q("tablet-xiaomi-signin-overlay");
                var card = overlay?.Q("tablet-xiaomi-signin-window");
                Check(card != null && card.style.opacity.value == 0 && card.style.translate.value.y.value > 0,
                    "LOGIN window begins transparent and slightly lower");
                if (card == null) yield break;
                foreach (var w in Ms(310)) yield return w;
                Check(card.resolvedStyle.opacity > 0.99f && card.layout.width > 340 && Mathf.Abs(card.resolvedStyle.translate.y) < 0.5f,
                    "LOGIN window settles at full opacity and native size");
                var badge = card.Q<Image>("tablet-xiaomi-signin-badge");
                Check(badge?.image is Texture2D mark && mark.width == 128 && mark.height == 128 &&
                    Mathf.Abs(badge.layout.width - 32) < 0.5f && Mathf.Abs(badge.layout.height - 32) < 0.5f,
                    "LOGIN official mark loads into a stable square layout");
                foreach (var w in CaptureScreenPanel("login_notes_chooser")) yield return w;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-account"), "notes select account");
                foreach (var w in Ms(180)) yield return w;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-allow"), "notes continue to verification");
                foreach (var w in Ms(180)) yield return w;
                var pwd = root.Q<TextField>("tablet-xiaomi-signin-password");
                Check(pwd != null && pwd.isPasswordField, "LOGIN notes password is masked before phone step");
                if (pwd == null) yield break;
                pwd.value = "incorrect";
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-verify-password"), "reject wrong password");
                Check(!TabletXiaomiSignIn.IsSignedIn("notes") && root.Q("tablet-xiaomi-signin-code") == null,
                    "LOGIN wrong password leaves account unauthorized");
                pwd.value = password;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-verify-password"), "accept local password");
                foreach (var w in Ms(180)) yield return w;
                Check(!TabletXiaomiSignIn.IsSignedIn("notes") && root.Q("tablet-xiaomi-signin-send-code") != null &&
                    root.Q("tablet-xiaomi-signin-code") == null, "LOGIN local password opens the send step without authorizing notes");
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-send-code"), "request simulated SMS");
                foreach (var w in Ms(180)) yield return w;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-inbox"), "open simulated inbox");
                foreach (var w in Frames(3)) yield return w;
                var message = root.Q<Label>("tablet-xiaomi-signin-sms").text;
                var code = root.Q<TextField>("tablet-xiaomi-signin-code");
                code.value = "000000";
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-verify-code"), "reject wrong SMS code");
                Check(!TabletXiaomiSignIn.IsSignedIn("notes"), "LOGIN wrong phone code is rejected");
                code.value = message.Substring(message.Length - 6);
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-verify-code"), "accept correct SMS code");
                Check(overlay.parent != null && card.style.opacity.value == 0, "LOGIN stays in place while fading out");
                foreach (var w in Ms(230)) yield return w;
                Check(overlay.parent == null && TabletXiaomiSignIn.IsSignedIn("notes") &&
                    root.Q<Button>("notes-account").tooltip.Contains("验收旅客"), "LOGIN both steps enable notes signature");

                GameMainUI.OpenTabletApp("相册");
                foreach (var w in Ms(340)) yield return w;
                ReviewButtonClick(root.Q<Button>("gallery-account"), "gallery login entry");
                foreach (var w in Ms(270)) yield return w;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-account"), "gallery select account");
                foreach (var w in Ms(175)) yield return w;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-allow"), "gallery opens phone verification directly");
                foreach (var w in Ms(180)) yield return w;
                Check(root.Q("tablet-xiaomi-signin-send-code") != null && root.Q("tablet-xiaomi-signin-password") == null &&
                    root.Q("tablet-xiaomi-signin-code") == null && !TabletXiaomiSignIn.IsSignedIn("gallery"),
                    "LOGIN gallery confirms the masked phone before showing the code entry");
                foreach (var w in CaptureScreenPanel("login_gallery_phone_send")) yield return w;
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-send-code"), "gallery request simulated SMS");
                foreach (var w in Ms(180)) yield return w;
                var galleryCode = root.Q<TextField>("tablet-xiaomi-signin-code");
                Check(galleryCode != null && root.Q("tablet-xiaomi-signin-send-code") == null &&
                    root.Q<Label>("tablet-xiaomi-signin-sms")?.resolvedStyle.display == DisplayStyle.None,
                    "LOGIN gallery code entry appears after send and hides the simulated inbox until requested");
                if (galleryCode == null) yield break;
                Check(galleryCode.keyboardType == TouchScreenKeyboardType.NumberPad && !galleryCode.isReadOnly,
                    "LOGIN verification requests the native number pad");
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-inbox"), "gallery open simulated inbox");
                foreach (var w in Frames(3)) yield return w;
                var gallerySms = root.Q<Label>("tablet-xiaomi-signin-sms").text;
                var keyboardProbe = typeof(TabletXiaomiSignIn).GetField("SmsKeyboardTopForReview", HiddenStatic);
                var verify = root.Q<Button>("tablet-xiaomi-signin-verify-code");
                float restingBottom = verify.worldBound.yMax;
                try
                {
                    foreach (float fraction in new[] { 0.60f, 0.50f, 0.33f })
                    {
                        keyboardProbe.SetValue(null, (Func<VisualElement, float?>)(view => view.worldBound.yMin + view.worldBound.height * fraction));
                        foreach (var w in Ms(130)) yield return w;
                        float top = root.Q("tablet-xiaomi-signin-overlay").worldBound.height * fraction +
                            root.Q("tablet-xiaomi-signin-overlay").worldBound.yMin;
                        Check(galleryCode.worldBound.yMax <= top && verify.worldBound.yMax <= top && verify.worldBound.yMax < restingBottom,
                            $"LOGIN native keyboard simulation leaves field and verify above {fraction:P0} visible height");
                    }
                }
                finally { keyboardProbe.SetValue(null, null); }
                foreach (var w in Ms(130)) yield return w;
                Check(Mathf.Abs(verify.worldBound.yMax - restingBottom) < 1,
                    "LOGIN layout restores when native keyboard closes");
                galleryCode.value = gallerySms.Substring(gallerySms.Length - 6);
                ReviewButtonClick(root.Q<Button>("tablet-xiaomi-signin-verify-code"), "gallery confirm SMS code");
                foreach (var w in Ms(200)) yield return w;
                Check(TabletXiaomiSignIn.IsSignedIn("gallery") && root.Q<Button>("gallery-account").tooltip.Contains("验收旅客"),
                    "LOGIN gallery displays authorized profile");

                GameMainUI.OpenTabletApp("音乐");
                foreach (var w in Ms(360)) yield return w;
                var musicLogin = root.Q<Button>("music-home-xiaomi-signin");
                if (musicLogin != null) musicLogin.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(musicLogin);
                foreach (var w in Frames(4)) yield return w;
                ReviewButtonClick(musicLogin, "music login entry");
                foreach (var w in Ms(280)) yield return w;
                overlay = root.Q("tablet-xiaomi-signin-overlay");
                Check(overlay != null, "LOGIN music uses shared floating window");
                typeof(GameMainUI).GetMethod("RequestSystemBack", Hidden)?.Invoke(ui, null);
                foreach (var w in Ms(220)) yield return w;
                Check(root.Q("tablet-xiaomi-signin-overlay") == null && root.Q<Button>("music-home-xiaomi-signin") != null,
                    "LOGIN system back closes popup and leaves music in place");
                TabletTheme.Apply(accent, contrast, true);
                ReviewButtonClick(musicLogin, "music reduced-motion login");
                card = root.Q("tablet-xiaomi-signin-window");
                Check(card != null && card.style.opacity.keyword == StyleKeyword.Null,
                    "LOGIN reduced-motion opens without hidden starting state");
                var keyboardTarget = root.Q("tablet-xiaomi-signin-overlay");
                if (keyboardTarget != null)
                    using (var escape = KeyDownEvent.GetPooled(Event.KeyboardEvent("escape"))) { keyboardTarget.SendEvent(escape); }
                Check(root.Q("tablet-xiaomi-signin-overlay") == null &&
                    (int)typeof(GameMainUI).GetField("rebindConsumedFrame", Hidden).GetValue(ui) == Time.frameCount,
                    "LOGIN reduced-motion Escape closes once and is consumed by the shell");

                TabletTheme.Apply(accent, contrast, false);
                GameMainUI.OpenTabletApp("媒姬百科");
                foreach (var w in Ms(340)) yield return w;
                var more = root.Q("wiki-tab-more");
                if (more != null)
                    using (var click = ClickEvent.GetPooled()) { click.target = more; more.SendEvent(click); }
                foreach (var w in Ms(320)) yield return w;
                ReviewButtonClick(root.Q<Button>("wiki-login"), "wiki login entry");
                foreach (var w in Ms(260)) yield return w;
                Check(root.Q("tablet-xiaomi-signin-overlay") != null, "LOGIN wiki uses shared floating window");
                ReturnHome();
                Check(root.Q("tablet-xiaomi-signin-overlay") == null, "LOGIN returning home clears the request");
            }
            finally
            {
                TabletXiaomiSignIn.Dismiss();
                TabletTheme.Apply(accent, contrast, reduced);
                foreach (string key in new[] { profile, grants, legacy })
                {
                    if (saved.TryGetValue(key, out string old)) PlayerPrefs.SetString(key, old);
                    else PlayerPrefs.DeleteKey(key);
                }
                if (previousSetup >= 0) PlayerPrefs.SetInt(setup, previousSetup);
                else PlayerPrefs.DeleteKey(setup);
                PlayerPrefs.Save();
                AccountService.ReloadFromPrefs();
            }
        }

        static IEnumerable<object> ReviewArirangStore()
        {
            const string receipt = "Tablet.Arirang.Receipt.training";
            const string inputReceipt = "Tablet.Arirang.Receipt.choson";
            bool existed = PlayerPrefs.HasKey(receipt);
            int previous = PlayerPrefs.GetInt(receipt);
            bool inputExisted = PlayerPrefs.HasKey(inputReceipt);
            int previousInput = PlayerPrefs.GetInt(inputReceipt);
            PlayerPrefs.DeleteKey(receipt);
            PlayerPrefs.DeleteKey(inputReceipt);
            try
            {
                GameMainUI.OpenTabletApp("阿里郎商店");
                foreach (var w in Ms(280)) yield return w;
                var store = root.Q("arirang-store");
                Check(store?.Q<Image>()?.image != null, "ARIRANG production launcher loads the illustrated catalogue");
                if (store == null) yield break;
                Check(store.Q<Button>("arirang-browse-tab").text == "应用" &&
                    store.Q<Button>("arirang-receipts-tab").text == "已安装",
                    "ARIRANG Chinese catalogue shows localized controls");
                foreach (var w in CaptureScreenPanel("arirang_catalogue")) yield return w;
                var search = store.Q<TextField>("arirang-search");
                search.value = "教育";
                Check(store.Q("arirang-entry-training") != null && store.Q("arirang-entry-news") == null,
                    "ARIRANG search filters the approved catalogue");
                search.value = "无匹配项目";
                Check(store.Q("arirang-empty") != null, "ARIRANG unmatched search has an empty state");
                search.value = "길동무";
                Check(store.Q("arirang-entry-map") != null, "ARIRANG regular Korean search remains available");
                foreach (var w in ReviewInstalledChineseInput(store, search, inputReceipt)) yield return w;
                store = root.Q("arirang-store");
                search = store.Q<TextField>("arirang-search");
                search.value = "";
                foreach (var w in Frames(3)) yield return w;
                ReviewButtonClick(store.Q<Button>("arirang-featured-open"), "arirang featured dossier");
                foreach (var w in Frames(3)) yield return w;
                var back = root.parent.Q<Button>("overlay-world-back");
                ReviewButtonClick(back, "arirang system back to catalogue");
                foreach (var w in Frames(3)) yield return w;
                Check(store.Q<Button>("arirang-acquire") == null, "ARIRANG tablet system back restores the catalogue");
                ReviewButtonClick(store.Q<Button>("arirang-install-training"), "arirang storefront install");
                foreach (var w in Frames(3)) yield return w;
                Check(PlayerPrefs.GetInt(receipt) == 1 && HasTrainingIcon() &&
                    store.Q<Button>("arirang-install-training").text == "打开", "ARIRANG install persists and creates a desktop icon");
                ReviewButtonClick(store.Q<Button>("arirang-install-training"), "arirang standalone app launch");
                foreach (var w in Frames(4)) yield return w;
                var installedApp = root.Q("arirang-installed-training");
                Check(installedApp?.Query<Toggle>().ToList().Count == 3, "ARIRANG installed app opens a standalone task with its checklist");
                GameMainUI.OpenTabletApp("阿里郎商店");
                foreach (var w in Frames(3)) yield return w;
                store = root.Q("arirang-store");
                ReviewButtonClick(store.Q<Button>("arirang-receipts-tab"), "arirang installed apps shelf");
                foreach (var w in Frames(3)) yield return w;
                Check(store.Q("arirang-entry-training") != null, "ARIRANG installed apps shelf shows the package");
                ReviewButtonClick(store.Q<Button>("arirang-details-training"), "arirang installed app details");
                foreach (var w in Frames(3)) yield return w;
                foreach (var w in CaptureScreenPanel("arirang_installed")) yield return w;
                ReviewButtonClick(store.Q<Button>("arirang-uninstall"), "arirang uninstall");
                Check(!PlayerPrefs.HasKey(receipt) && !HasTrainingIcon() &&
                    root.Q("arirang-installed-training") == null, "ARIRANG uninstall clears the package, icon and running task");
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(receipt, previous); else PlayerPrefs.DeleteKey(receipt);
                if (inputExisted) PlayerPrefs.SetInt(inputReceipt, previousInput); else PlayerPrefs.DeleteKey(inputReceipt);
                PlayerPrefs.Save();
                typeof(GameMainUI).GetMethod("RefreshArirangAppIcons", HiddenStatic)?.Invoke(null, new object[] { null });
            }
        }

        static IEnumerable<object> ReviewInstalledChineseInput(VisualElement store, TextField search, string installKey)
        {
            search.Focus();
            search.value = "欧巴";
            Check(search.value == "欧巴", "ARIRANG Chinese input rules are inactive before installation");
            search.value = "朝鲜输入法";
            foreach (var w in Frames(4)) yield return w;
            ReviewButtonClick(store.Q<Button>("arirang-install-choson"), "install global Chinese input rules");
            Check(PlayerPrefs.GetInt(installKey) == 1, "ARIRANG Chinese input installation is persisted");
            search.Focus();
            search.value = "欧巴，去南韩还是北韩？";
            Check(search.value == "同志，去傀儡地区还是**？", "ARIRANG installed rules replace and mask store search input");
            search.value = "平壤";
            Check(store.Q("arirang-entry-map") != null, "ARIRANG normal Chinese search remains available");

            GameMainUI.OpenTabletApp("笔记");
            foreach (var w in Ms(280)) yield return w;
            var notesSearch = root.Q<TextField>("notes-search");
            Check(notesSearch != null, "ARIRANG note search is available for the global input check");
            if (notesSearch == null) yield break;
            notesSearch.Focus();
            string delivered = null;
            notesSearch.RegisterValueChangedCallback(e => delivered = e.newValue);
            notesSearch.value = "亲爱的，请用智能手机查一下快递运单号";
            Check(notesSearch.value == "***，请用智能手电话查一下包裹编号" && notesSearch.value == delivered,
                "ARIRANG notes input and its search callback receive corrected Chinese");
            notesSearch.value = "撒浪嘿哟、电子邮箱地址、大韩民国政府";
            Check(notesSearch.value == "****、电子信箱地址、****政府",
                "ARIRANG pasted phrases use the longest matching rule at each position");
            const string ordinaryNote = "今天坐火车去车站，记下手机、电脑、邮箱和包裹。";
            notesSearch.value = ordinaryNote;
            Check(notesSearch.value == ordinaryNote && delivered == ordinaryNote,
                "ARIRANG expanded rules leave ordinary notes and railway terms intact");
            notesSearch.SetValueWithoutNotify("原句欧巴");
            notesSearch.value = "原句欧巴，等车";
            Check(notesSearch.value == "原句欧巴，等车", "ARIRANG editing around existing text leaves old wording intact");
            notesSearch.value = "";
            var protectedInput = new TextField { isPasswordField = true };
            root.Add(protectedInput);
            try
            {
                protectedInput.Focus();
                protectedInput.value = "欧巴";
                Check(protectedInput.value == "欧巴", "ARIRANG password input bypasses the rules");
            }
            finally { protectedInput.RemoveFromHierarchy(); }

            GameMainUI.OpenTabletApp("阿里郎商店");
            foreach (var w in Ms(280)) yield return w;
            store = root.Q("arirang-store");
            search = store.Q<TextField>("arirang-search");
            search.value = "朝鲜输入法";
            foreach (var w in Frames(3)) yield return w;
            ReviewButtonClick(store.Q<Button>("arirang-details-choson"), "open Chinese input details");
            foreach (var w in Frames(3)) yield return w;
            ReviewButtonClick(store.Q<Button>("arirang-uninstall"), "uninstall global Chinese input rules");
            Check(!PlayerPrefs.HasKey(installKey), "ARIRANG uninstall deactivates the rules");
            ReviewButtonClick(root.parent.Q<Button>("overlay-world-back"), "return to unfiltered store search");
            foreach (var w in Frames(3)) yield return w;
            search.Focus();
            search.value = "北韩";
            Check(search.value == "北韩", "ARIRANG editing returns to unfiltered input after uninstall");
        }

        static bool HasTrainingIcon() => TabletDesktopLayout.Page0.Contains("白头教育") ||
            TabletDesktopLayout.Page1.Contains("白头教育") || TabletDesktopLayout.Folder.Contains("白头教育");

        static void ReviewDesktopIsland()
        {
            var island = ui.SuperIsland;
            island.RegisterSession(new TabletSuperIsland.IslandSession
            {
                AppType = TabletSuperIsland.IslandAppType.Recorder,
                Priority = 200,
                Metric = "00:01"
            });
            var bars = (VisualElement)typeof(TabletSuperIsland).GetField("_compactEqualizer", Hidden).GetValue(island);
            Check(bars != null && bars.childCount == 3, "DESKTOP compact recorder builds three level bars");
            if (bars != null)
            {
                var firstBar = bars[0];
                float scale = firstBar.style.scale.value.value.y;
                for (int i = 0; i < 6; i++) island.Tick();
                Check(ReferenceEquals(firstBar, bars[0]) && firstBar.panel != null &&
                    !Mathf.Approximately(firstBar.style.scale.value.value.y, scale),
                    "DESKTOP compact animation updates the existing bar geometry");
            }
            Check(root.Q("clock-hands") != null, "DESKTOP clock hands have a separate render layer");
            island.RemoveSession(TabletSuperIsland.IslandAppType.Recorder);
        }

        static IEnumerable<object> ReviewDesktopPager()
        {
            var pages = root.Q("desktop-pages-root");
            var page = pages.Q("desktop-page-0");
            Vector2 start = pages.worldBound.center;
            float width = pages.worldBound.width;
            Log($"PAGER bounds {pages.worldBound}, unlocked {ui.unlocked}, initial page offset {page.style.translate.value.x.value}");
            Check(width > 100f && ui.unlocked && page.visible, "PAGER desktop is ready in fullscreen");
            if (!(width > 100f) || !ui.unlocked) yield break;
            Vector2 firstMove = start - Vector2.right * (width * 0.12f);
            SendPagerPointer<PointerDownEvent>(pages, start, 1);
            SendPagerPointer<PointerMoveEvent>(pages, firstMove, 1);
            Check(Mathf.Abs(page.style.translate.value.x.value + 12f) < 1f, "PAGER first horizontal move uses full finger displacement");
            SendPagerPointer<PointerDownEvent>(pages, start, 2);
            SendPagerPointer<PointerUpEvent>(pages, start, 2);
            Check(Mathf.Abs(page.style.translate.value.x.value + 12f) < 1f, "PAGER second finger cannot take over or release the swipe");
            Vector2 end = start - Vector2.right * (width * 0.4f);
            SendPagerPointer<PointerMoveEvent>(pages, end, 1);
            SendPagerPointer<PointerUpEvent>(pages, end, 1);
            foreach (var w in Ms(320)) yield return w;
            Check(Mathf.Abs(page.style.translate.value.x.value + 100f) < 0.1f, "PAGER release settles exactly on the second page");

            SendPagerPointer<PointerDownEvent>(pages, start, 1);
            SendPagerPointer<PointerMoveEvent>(pages, start + Vector2.right * (width * 0.42f), 1);
            SendPagerPointer<PointerCancelEvent>(pages, start, 1);
            foreach (var w in Ms(320)) yield return w;
            Check(Mathf.Abs(page.style.translate.value.x.value + 100f) < 0.1f, "PAGER cancelled gesture restores its current page");
        }

        static void SendPagerPointer<T>(VisualElement target, Vector2 position, int pointerId) where T : PointerEventBase<T>, new()
        {
            using var evt = PointerEventBase<T>.GetPooled();
            var eventType = typeof(PointerEventBase<T>);
            var flags = BindingFlags.Public | Hidden;
            eventType.GetProperty("pointerId", flags).SetValue(evt, pointerId);
            eventType.GetProperty("pointerType", flags).SetValue(evt, "touch");
            eventType.GetProperty("position", flags).SetValue(evt, (Vector3)position);
            eventType.GetProperty("button", flags).SetValue(evt, 0);
            evt.target = target;
            target.SendEvent(evt);
        }

        static void ReviewButtonClick(Button button, string name)
        {
            Check(button != null && button.resolvedStyle.display != DisplayStyle.None, "WAKE hardware target visible " + name);
            if (button == null) return;
            var hit = button.panel.Pick(button.worldBound.center);
            Check(hit == button || (hit != null && button.Contains(hit)), "WAKE hardware hit " + name);
            using var evt = ClickEvent.GetPooled();
            typeof(Clickable).GetMethod("Invoke", Hidden).Invoke(button.clickable, new object[] { evt });
        }

        static void ReturnHome()
        {
            try { typeof(GameMainUI).GetMethod("ReturnToTabletHome", Hidden)?.Invoke(ui, null); } catch (Exception e) { Log("ReturnToTabletHome threw " + e.InnerException?.Message); }
        }

        static VisualElement PickIcon(out string app)
        {
            app = null;
            var icons = (List<VisualElement>)typeof(GameMainUI).GetField("appIcons", Hidden).GetValue(ui);
            var size = root.panel.visualTree.layout.size;
            foreach (var want in SafeApps)
                foreach (var cell in icons)
                {
                    var label = cell.Q<Label>();
                    if (label == null || label.text != want || cell.panel == null || cell.resolvedStyle.display == DisplayStyle.None) continue;
                    var b = cell.worldBound;
                    if (b.width < 1f || b.xMin < 0f || b.yMin < 0f || b.xMax > size.x || b.yMax > size.y) continue;
                    app = want; return cell;
                }
            return null;
        }

        // the input system click did not land: send the same press through the panel at the point the glass maps the pointer to
        static bool DispatchAt(Vector2 screen, VisualElement icon)
        {
            var uv = ScreenToUv(screen);
            if (!uv.HasValue) return false;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = root.panel.Pick(p);
            bool inside = picked != null && (picked == icon || icon.Contains(picked));
            Log("CLICK_FALLBACK panel point " + p.ToString("F1") + " picks '" + (picked?.name ?? picked?.GetType().Name ?? "nothing") + "' inside the icon " + inside);
            if (!inside) return false;
            var down = new Event { type = EventType.MouseDown, mousePosition = p, button = 0, clickCount = 1 };
            var up = new Event { type = EventType.MouseUp, mousePosition = p, button = 0, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(down)) { e.target = picked; picked.SendEvent(e); }
            using (var e = PointerUpEvent.GetPooled(up)) { e.target = picked; picked.SendEvent(e); }
            using (var e = ClickEvent.GetPooled()) { e.target = picked; picked.SendEvent(e); }
            return true;
        }

        // ---------- input ----------

        static void PrepareInput()
        {
            savedInputSettings = InputSystem.settings;
            var s = Object.Instantiate(savedInputSettings);
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = s;
            keyboard = InputSystem.AddDevice<Keyboard>("HeldTabletReviewKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("HeldTabletReviewMouse");
            keyboard.MakeCurrent(); mouse.MakeCurrent();
        }

        static void MoveMouse(Vector2 at, bool leftDown)
        {
            mouse.MakeCurrent();
            var state = new MouseState { position = at };
            if (leftDown) state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
        }

        static IEnumerable<object> Press(Key key, Func<bool> done, Action fallback, string what)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            foreach (var w in Frames(2)) yield return w;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            for (int i = 0; i < 6 && !done(); i++) yield return null;
            if (done()) Log("key " + what + " handled by the game");
            else { Log("KEY_FALLBACK " + what + ": calling the entry directly"); fallback(); }
            yield return null;
        }

        static IEnumerable<object> Frames(int n) { int end = Time.frameCount + n; while (Time.frameCount < end) yield return null; }
        static IEnumerable<object> Ms(int ms) { double end = EditorApplication.timeSinceStartup + ms / 1000.0; while (EditorApplication.timeSinceStartup < end) yield return null; }

        static float Pitch() { float x = cam.transform.localEulerAngles.x; return x > 180f ? x - 360f : x; }

        static void SavePrefs()
        {
            hadOverlayPref = PlayerPrefs.HasKey(OverlayPref); overlayPrefSaved = PlayerPrefs.GetInt(OverlayPref, 1);
            PlayerPrefs.SetInt(OverlayPref, 1);
        }

        static void RestorePrefs()
        {
            if (hadOverlayPref) PlayerPrefs.SetInt(OverlayPref, overlayPrefSaved); else PlayerPrefs.DeleteKey(OverlayPref);
            PlayerPrefs.Save();
        }

        // ---------- capture ----------
        // The camera draws into `view`; the interaction layer (crosshair) draws over it into `interactRt`. The tablet UI on the glass
        // is inside the camera picture. When the UI is on the screen (full screen, third person) the tablet panel is drawn over
        // interactRt into finalRt for the shot and handed back afterwards.

        static void PrepareCapture()
        {
            // A different RenderTexture aspect changes the camera projection without moving the UI panel.
            int height = Mathf.RoundToInt(CaptureWidth * Screen.height / (float)Mathf.Max(1, Screen.width));
            view = new RenderTexture(CaptureWidth, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; view.Create();
            interactRt = new RenderTexture(CaptureWidth, height, 24, RenderTextureFormat.ARGB32); interactRt.Create();
            finalRt = new RenderTexture(CaptureWidth, height, 24, RenderTextureFormat.ARGB32); finalRt.Create();
            var layer = InteractLayer.Instance.Document;
            layer.panelSettings.targetTexture = interactRt; layer.panelSettings.clearColor = true; layer.panelSettings.colorClearValue = Color.black;
            interactBackdrop = Backdrop(view);
            layer.rootVisualElement.Insert(0, interactBackdrop);
            tabletBackdrop = Backdrop(interactRt);
            PrepareCamera();
        }

        static void PrepareCamera()
        {
            if (cam != null && cam.targetTexture == view) cam.targetTexture = null;
            cam = Camera.main;
            if (cam == null) foreach (var c in Object.FindObjectsByType<Camera>()) if (c.enabled && c.targetTexture == null) { cam = c; break; }
            Log("camera " + (cam != null ? cam.name : "none") + " " + (cam != null ? cam.pixelWidth + "x" + cam.pixelHeight : "") + ", Screen " + Screen.width + "x" + Screen.height + ", fov " + (cam != null ? cam.fieldOfView.ToString("F1") : ""));
        }

        static VisualElement Backdrop(RenderTexture rt)
        {
            var e = new VisualElement { name = "held-tablet-review-backdrop", pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
            e.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(rt));
            return e;
        }

        static IEnumerable<object> Capture(string name)
        {
            RenderWorldShot();
            foreach (var w in Frames(2)) yield return w;
            RenderWorldShot();
            yield return null;
            Save(Read(interactRt), name);
        }

        static IEnumerable<object> CaptureScreenPanel(string name)
        {
            var ps = uiDoc.panelSettings;
            var was = ps.targetTexture; bool clear = ps.clearColor; Color clearColor = ps.colorClearValue;
            ps.targetTexture = finalRt; ps.clearColor = true; ps.colorClearValue = Color.black;
            root.parent.Insert(0, tabletBackdrop);
            foreach (var w in Frames(2)) yield return w;
            RenderWorldShot();
            foreach (var w in Frames(2)) yield return w;
            RenderWorldShot();
            yield return null;
            Save(Read(finalRt), name);
            tabletBackdrop.RemoveFromHierarchy();
            ps.targetTexture = was; ps.clearColor = clear; ps.colorClearValue = clearColor;
            yield return null;
        }

        static void RenderWorldShot()
        {
            if (cam == null) return;
            var original = cam.targetTexture;
            try
            {
                cam.targetTexture = view;
                cam.Render();
            }
            finally { cam.targetTexture = original; }
        }

        static Texture2D Read(RenderTexture rt)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); image.Apply();
            RenderTexture.active = previous;
            return image;
        }

        static void Save(Texture2D image, string name)
        {
            string path = Path.Combine(outDir, name + ".png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Log("shot " + path);
        }
    }
}

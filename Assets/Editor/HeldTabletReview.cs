using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;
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
        const int W = 1920, H = 1080;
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
        }

        // one cab view: a before, b pull-out, c held + pointer over an icon, d finger down, e F full screen, f Tab put away
        static IEnumerable<object> RunView(string tag, bool full)
        {
            if (cam != Camera.main) PrepareCamera();
            ReturnHome();
            foreach (var w in Frames(10)) yield return w;
            float pitch0 = Pitch(), near0 = cam.nearClipPlane;
            Check(!HeldTablet.Held && !GameMainUI.OverlayActive, tag + " a nothing in the hands before Tab");
            Log(tag + " a camera local pitch " + pitch0.ToString("F2") + " near " + near0.ToString("F3"));
            foreach (var w in Capture(tag + "_a_before")) yield return w;

            // b: Tab, caught about 0.25 s into the pull-out
            double pressedAt = EditorApplication.timeSinceStartup;
            foreach (var w in Press(Key.Tab, () => GameMainUI.OverlayActive, HeldTablet.Raise, "Tab (raise)")) yield return w;
            while (EditorApplication.timeSinceStartup - pressedAt < .25) yield return null;
            float shownB = Shown(), pitchB = Pitch();
            Log(tag + " b at " + (EditorApplication.timeSinceStartup - pressedAt).ToString("F2") + " s: shown " + shownB.ToString("F2") + " pitch " + pitchB.ToString("F2"));
            Check(HeldTablet.Held && shownB > .05f && shownB < .98f, tag + " b part way out (shown " + shownB.ToString("F2") + ")");
            foreach (var w in Capture(tag + "_b_pullout")) yield return w;

            // c: held, pointer over a desktop icon on the glass
            while (EditorApplication.timeSinceStartup - pressedAt < 1.0) yield return null;
            float pitchC = Pitch();
            Check(HeldTablet.Held && Shown() >= .999f, tag + " c HeldTablet.Held, fully out (shown " + Shown().ToString("F2") + ")");
            Check(GameMainUI.OverlayActive && GameMainUI.OverlayWindowed, tag + " c overlay active, windowed");
            Check(GameMainUI.OverlayOnSurface, tag + " c GameMainUI.OverlayOnSurface");
            Check(pitchC > pitch0 + 1f, tag + " c looks down: pitch " + pitch0.ToString("F2") + " -> " + pitchC.ToString("F2") + " (+" + (pitchC - pitch0).ToString("F2") + ")");
            Log(tag + " c near plane " + cam.nearClipPlane.ToString("F3"));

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
            foreach (var w in Ms(450)) yield return w;
            Vector3 finger = FingerUv();
            Log(tag + " c finger uv " + finger.ToString("F3") + " pointer " + AimInput.Position.ToString("F1"));
            if (aimed) Check(((Vector2)finger - ScreenToUv(screen).Value).magnitude < .03f, tag + " c finger over the pointer");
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

            // e: F, full screen: the tablet goes down, the UI goes to the screen
            foreach (var w in Press(Key.F, () => !GameMainUI.OverlayWindowed, GameMainUI.ToggleOverlayMode, "F (full screen)")) yield return w;
            foreach (var w in Ms(900)) yield return w;
            float pitchE = Pitch();
            Check(GameMainUI.OverlayActive && !GameMainUI.OverlayWindowed, tag + " e full-screen overlay");
            Check(!HeldTablet.Held, tag + " e tablet put down in full screen");
            Check(!GameMainUI.OverlayOnSurface, tag + " e UI off the glass");
            Check(Mathf.Abs(pitchE - pitch0) < .05f, tag + " e pitch back " + pitchE.ToString("F2") + " (start " + pitch0.ToString("F2") + ")");
            foreach (var w in CaptureScreenPanel(tag + "_e_fullscreen")) yield return w;

            // back to the window: the tablet comes up again, then Tab puts it away
            foreach (var w in Press(Key.F, () => GameMainUI.OverlayWindowed, GameMainUI.ToggleOverlayMode, "F (window)")) yield return w;
            foreach (var w in Ms(1000)) yield return w;
            Check(HeldTablet.Held && GameMainUI.OverlayOnSurface, tag + " F again: in the hands and on the glass again");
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
            var size = root.panel.visualTree.layout.size;
            var p = new Vector2(uv.Value.x * size.x, (1f - uv.Value.y) * size.y);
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
            view = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; view.Create();
            interactRt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); interactRt.Create();
            finalRt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); finalRt.Create();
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
            if (cam != null) cam.targetTexture = view;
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
            if (cam != null) cam.Render();
            foreach (var w in Frames(2)) yield return w;
            if (cam != null) cam.Render();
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
            if (cam != null) cam.Render();
            foreach (var w in Frames(2)) yield return w;
            if (cam != null) cam.Render();
            yield return null;
            Save(Read(finalRt), name);
            tabletBackdrop.RemoveFromHierarchy();
            ps.targetTexture = was; ps.clearColor = clear; ps.colorClearValue = clearColor;
            yield return null;
        }

        static Texture2D Read(RenderTexture rt)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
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

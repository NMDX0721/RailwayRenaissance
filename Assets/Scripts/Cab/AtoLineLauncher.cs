using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using RailwayRenaissance.UI.Interact;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    // Opens the full 3D railway (ATO test line: cab, saloon, track, time-of-day) from the tablet's 驾驶台 app.
    // The scene is loaded additively so the tablet/VN state stays alive; the host scene's cameras and listeners are muted while
    // it runs and restored when the player returns. Returns false when the scene is not part of the build (caller falls back).
    public sealed class AtoLineLauncher : MonoBehaviour
    {
        public const string PrimarySceneName = "WufengCorridor_V1";
        public const string SceneName = "AtoLineClosedLoopGraded";
        public static string TargetSceneName => Application.CanStreamedLevelBeLoaded(PrimarySceneName) ? PrimarySceneName : SceneName;
        static AtoLineLauncher active;

        Action onClosed;
        Scene loaded;
        readonly List<Behaviour> muted = new List<Behaviour>();
        bool ready, closing, blocked;      // blocked: something else was open at the end of the last frame, and the Esc that shuts it is not ours
        InteractPanel menu;
        float runningScale = 1f;
        public static bool Running => active != null && active.ready;
        public static bool IsPaused => active != null && active.Paused;
        public bool Paused => menu != null;
        void OnDestroy() => Resume();
        void OnEnable() => SceneManager.sceneUnloaded += OnSceneUnloaded;
        void OnDisable() => SceneManager.sceneUnloaded -= OnSceneUnloaded;

        // Something else replaced the world with a single-scene load (e.g. replaying an episode from the tablet loads VN_Test).
        // The launcher outlives that load, so it would still report Running for a world that is gone and the 驾驶台 app could
        // never open it again. Let go here: no unload of our own, and no onClosed, since the tablet is not coming back to this screen.
        void OnSceneUnloaded(Scene scene)
        {
            if (!ready || closing || scene != loaded) return;
            closing = true;
            Resume();
            foreach (var b in muted) if (b != null) b.enabled = true;
            muted.Clear();
            if (active == this) active = null;
            Destroy(gameObject);
        }

        public static bool Available => Application.CanStreamedLevelBeLoaded(PrimarySceneName) || Application.CanStreamedLevelBeLoaded(SceneName);

        public static bool Open(Action onClosed)
        {
            if (active != null || !Available) return false;
            var go = new GameObject("AtoLineLauncher");
            DontDestroyOnLoad(go);
            active = go.AddComponent<AtoLineLauncher>();
            active.onClosed = onClosed;
            active.StartCoroutine(active.Load());
            return true;
        }

        IEnumerator Load()
        {
            // Mute the host scene's cameras and audio listeners first so nothing renders over the 3D scene.
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (cam.enabled && cam.targetTexture == null) { cam.enabled = false; muted.Add(cam); }
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.enabled) { l.enabled = false; muted.Add(l); }

            string target = TargetSceneName;
            var op = SceneManager.LoadSceneAsync(target, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;
            loaded = SceneManager.GetSceneByName(target);
            if (loaded.IsValid()) { SceneManager.SetActiveScene(loaded); AtoLineRoute.Prepare(loaded); }
            ready = true;
        }

        void LateUpdate()
        {
            if (!ready || closing) return;
            menu?.Refresh();
            blocked = AimInput.Suspended || CabGaugeZoom.Active || CabMouseSleep.Asleep;
        }

        void Update()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (!ready || closing || k == null) return;
            if (k.f10Key.wasPressedThisFrame) { Close(); return; }
            // Tab: call the tablet up over the world, or put it away. Not while the pause menu, a dialog, a reading page,
            // an instrument close-up, the mouse nest or a crash holds the screen; not while a text box on the tablet has the keys.
            if (k.tabKey.wasPressedThisFrame && !Paused)
            {
                if (global::GameMainUI.OverlayActive) { if (!global::GameMainUI.OverlayTyping) global::GameMainUI.HideOverlay(); }
                else if (!blocked && !AimInput.Suspended && !CabGaugeZoom.Active && !CabMouseSleep.Asleep && !CabDerailment.Active) HeldTablet.Raise();
                return;
            }
            if (!k.escapeKey.wasPressedThisFrame) return;
            if (Paused) Resume();
            else if (!blocked && !AimInput.Suspended && !CabGaugeZoom.Active && !CabMouseSleep.Asleep) Pause();
        }

        public void Pause()
        {
            if (menu != null) return;
            runningScale = Time.timeScale; Time.timeScale = 0f; AudioListener.pause = true;
            menu = new InteractPanel(PanelDock.Center, 520f, "已暂停");
            menu.Window(Resume, false);       // Esc is read here, so the press that opens the menu cannot also shut it
            menu.Chips(new InteractPanel.Chip("继续 · Esc", Resume), new InteractPanel.Chip("平板 · Tab", () => { Resume(); HeldTablet.Raise(); }), new InteractPanel.Chip("返回平板 · F10", Close)).style.justifyContent = UnityEngine.UIElements.Justify.Center;
            menu.Refresh();
        }

        public void Resume()
        {
            if (menu == null) return;
            menu.Remove(); menu = null; Time.timeScale = runningScale; AudioListener.pause = false;
        }

        public void Close()
        {
            if (closing) return;
            Resume();
            global::GameMainUI.HideOverlayImmediate();      // back to the tablet the old way: full screen, no window
            closing = true;
            StartCoroutine(Unload());
        }

        IEnumerator Unload()
        {
            if (loaded.IsValid())
            {
                var op = SceneManager.UnloadSceneAsync(loaded);
                while (op != null && !op.isDone) yield return null;
            }
            foreach (var b in muted) if (b != null) b.enabled = true;
            muted.Clear();
            var cb = onClosed; active = null;
            Destroy(gameObject);
            cb?.Invoke();
        }
    }
}

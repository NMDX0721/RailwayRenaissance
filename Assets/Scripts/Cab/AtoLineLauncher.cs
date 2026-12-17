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

            // A card with a bar over everything: the start-up is long, and a bar reads as work, not as a hang.
            RailwayRenaissance.World.WufengSite.Gentle = true;
            StageLoad.Set(0f, "载入场景");
            card = new LoadingCard("正在进入驾驶台");
            for (int i = 0; i < 3; i++) { card.Tick(Time.unscaledDeltaTime); yield return null; }

            StageLoad.Set(.02f, "读取角色手臂");
            // the first-person arms are read from disk on first use (1.7 s in one frame): read them here, behind the card
            var armsPath = CrewRoster.Of(0).body;
            if (!string.IsNullOrEmpty(armsPath))
            {
                var arms = Resources.LoadAsync<GameObject>(armsPath);
                while (!arms.isDone) yield return null;
                armsHeld = arms.asset as GameObject;
            }
            string target = TargetSceneName;
            var op = SceneManager.LoadSceneAsync(target, LoadSceneMode.Additive);
            while (op != null && !op.isDone) { StageLoad.Part(0f, .30f, op.progress / .9f); yield return null; }
            loaded = SceneManager.GetSceneByName(target);
            // the scene's own start-up (terrain, ground, grass) runs over several frames after it is loaded
            yield return null;
            while (RailwayRenaissance.World.WufengSite.Building) yield return null;
            if (loaded.IsValid())
            {
                SceneManager.SetActiveScene(loaded);
                StageLoad.Set(.82f, "整理线路");
                yield return null;
                AtoLineRoute.Prepare(loaded);
            }
            StageLoad.Set(.95f, "准备画面");
            for (int i = 0; i < 6; i++) yield return null;     // the first frames compile shaders: keep the card up through them
            StageLoad.Set(1f);
            yield return null;
            RailwayRenaissance.World.WufengSite.Gentle = false;
            card?.Remove(); card = null;
            ready = true;
        }

        LoadingCard card; GameObject armsHeld;

        void LateUpdate()
        {
            if (!ready || closing) return;
            menu?.Refresh();
            blocked = AimInput.Suspended || CabGaugeZoom.Active || CabMouseSleep.Asleep;
        }

        void Update()
        {
            card?.Tick(Time.unscaledDeltaTime);
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (!ready || closing || k == null || VNManager.WorldReadingActive) return;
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
            menu.Chips(new InteractPanel.Chip("继续 · Esc", Resume), new InteractPanel.Chip("拿出平板 · Tab", () => { Resume(); HeldTablet.Raise(); }), new InteractPanel.Chip("退出 3D 世界 · F10", Close)).style.justifyContent = UnityEngine.UIElements.Justify.Center;
            menu.Refresh();
        }

        public void Resume()
        {
            if (menu == null) return;
            menu.Remove(); menu = null; Time.timeScale = runningScale; AudioListener.pause = false;
        }

        public void Close()
        {
            if (closing || !ready) return;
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

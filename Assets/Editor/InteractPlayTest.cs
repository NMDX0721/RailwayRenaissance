using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

// Drives the interaction prompts with a virtual mouse and keyboard in play mode (the scene is not saved).
// Batch, WITHOUT -quit: -executeMethod InteractPlayTest.Run
[InitializeOnLoad]
public static class InteractPlayTest
{
    const string Key = "InteractPlayTest.Pending";
    static IEnumerator<bool> script; static double deadline;
    static Mouse mouse; static Keyboard keyboard; static Camera cam;
    static int failures, exceptions;

    static InteractPlayTest() { if (SessionState.GetBool(Key, false)) Start(); }

    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Start(); EditorApplication.isPlaying = true;
    }

    static void Start() { script = null; deadline = EditorApplication.timeSinceStartup + 240; EditorApplication.update -= Tick; EditorApplication.update += Tick; }

    static int last;
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("play test timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount == last || Time.frameCount < 30) return;
            last = Time.frameCount;
            if (script == null) script = Script();
            if (!script.MoveNext()) { Debug.Log("PLAYTEST finished, failures " + failures + ", exceptions " + exceptions); Finish(failures + exceptions == 0 ? 0 : 1); }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }

    static void Finish(int code) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Application.logMessageReceived -= Watch; EditorApplication.isPlaying = false; EditorApplication.Exit(code); }
    static void Watch(string text, string trace, LogType type) { if (type == LogType.Exception) { exceptions++; } }
    static void Check(string name, bool ok) { if (!ok) failures++; Debug.Log("PLAYTEST " + (ok ? "PASS " : "FAIL ") + name); }

    static void Point(Vector2 at, bool down) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, down)); }
    static void Keys(params UnityEngine.InputSystem.Key[] held) { InputSystem.QueueStateEvent(keyboard, new KeyboardState(held)); }

    static IEnumerable<bool> Wait(double seconds) { double end = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < end) yield return true; }
    static IEnumerable<bool> Frames(int n) { for (int i = 0; i < n; i++) yield return true; }

    static HoloAction Make(string word, HoloDirection direction, float hold = 0f, float limit = 0f, HoloHand hand = HoloHand.Either)
    {
        var go = new GameObject("Test_" + word); go.transform.position = cam.transform.position + cam.transform.forward * 1f;
        var a = go.AddComponent<HoloAction>(); a.word = word; a.direction = direction; a.holdSeconds = hold; a.timeLimit = limit; a.hand = hand; a.singleUse = true; a.recordId = "test." + word; return a;
    }

    // works one scene prompt with the virtual mouse: stand in front of it, point at it, make its movement
    static Transform riding;

    static IEnumerable<bool> Operate(HoloAction a, Vector3 eye)
    {
        cam.transform.SetParent(null); cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(a.transform.position - eye); cam.transform.SetParent(riding, true); Point(Vector2.zero, false);     // rides with the train
        foreach (var f in Frames(3)) yield return f;
        Vector2 centre = cam.WorldToScreenPoint(a.transform.position); Point(centre, false); mouse.MakeCurrent(); foreach (var f in Wait(.9)) yield return f;
        var to = a.transform.position - eye;
        var hits = Physics.RaycastAll(eye, to.normalized, to.magnitude - .05f, ~0, QueryTriggerInteraction.Collide).Where(h => !h.collider.transform.IsChildOf(a.transform) && !a.transform.IsChildOf(h.collider.transform)).Select(h => h.collider.name);
        Debug.Log($"PLAYTEST at {a.word}: dist {to.magnitude:F2}/{a.range} eye {eye} anchor {a.transform.position} screen {centre} of {Screen.width}x{Screen.height} usable {a.available == null || a.available()} ({a.lockReason}) focus {HoloAction.Focusing} blocked [{string.Join(",", hits)}]");
        float k = Mathf.Max(.5f, Screen.height / 1080f);
        if (a.direction == HoloDirection.Rotate || a.direction == HoloDirection.RotateBack)
        {
            float sign = a.direction == HoloDirection.Rotate ? -1f : 1f;
            Vector2 At(float d) => centre + new Vector2(Mathf.Cos(d * sign * Mathf.Deg2Rad), Mathf.Sin(d * sign * Mathf.Deg2Rad)) * 50f * k;
            Point(centre, true); foreach (var f in Frames(2)) yield return f;          // press on the prompt itself, then circle round it
            for (int d = 0; d <= 390; d += 30) { Point(At(d), true); foreach (var f in Frames(2)) yield return f; }
        }
        else
        {
            var way = a.direction == HoloDirection.Right ? Vector2.right : a.direction == HoloDirection.Left ? Vector2.left : a.direction == HoloDirection.Up ? Vector2.up : Vector2.down;
            Point(centre, true); foreach (var f in Frames(2)) yield return f; Point(centre + way * 150f * k, true); foreach (var f in Frames(3)) yield return f;
        }
        Point(centre, false); foreach (var f in Wait(1.4)) yield return f;
    }

    static IEnumerable<bool> Fittings()
    {
        InteractRecord.Clear();
        var motion = Object.FindAnyObjectByType<CabRailMotion>(); var body = motion != null ? motion.Vehicle : null; riding = body;
        Vector3 V(Vector3 p) => body != null ? body.TransformPoint(p) : p;
        var brake = Object.FindObjectsByType<CabHandbrakePrompt>(FindObjectsSortMode.None).OrderBy(l => l.transform.position.z).FirstOrDefault();
        Check("handbrake prompt present", brake != null && brake.action != null);
        if (brake != null)
        {
            var state = brake.state;
            var driver = state.GetComponent<CabSimulationDriver>(); bool driving = driver.enabled; driver.enabled = false;     // hold the train at a stand
            for (int i = 0; i < 2; i++)
            {
                state.CurrentSpeedKmh = 0f; state.SetThrottle(0);
                bool before = brake.Applied;
                foreach (var f in Operate(brake.action, V(new Vector3(.66f, 1.30f, .50f)))) yield return f;
                Check("handbrake " + (before ? "release" : "apply") + " by circling", brake.Applied != before);
            }
            driver.enabled = driving;
            Check("handbrake recorded", InteractRecord.Has("cab.parkingbrake.apply") && InteractRecord.Has("cab.parkingbrake.release"));
        }
        foreach (var (pivot, eye) in new[] { ("Hatch_Cabinet", new Vector3(-1.30f, 1.36f, .86f)), ("Hatch_Service", new Vector3(.84f, 1.10f, .28f)) })
        {
            var hatch = Object.FindObjectsByType<CabHatch>(FindObjectsSortMode.None).Where(h => h.name == pivot).OrderBy(h => h.transform.position.z).FirstOrDefault();
            Check(pivot + " present", hatch != null); if (hatch == null) continue;
            bool opened = false; var shut = hatch.transform.localRotation;
            for (int i = 0; i < hatch.steps.Length; i++)
            {
                int step = hatch.NextStep; var record = hatch.steps[step].record;
                foreach (var f in Operate(hatch.action, V(eye))) yield return f;
                Check(pivot + " step " + record, InteractRecord.Has(record) && hatch.NextStep != step);
                opened |= hatch.IsOpen && Quaternion.Angle(hatch.transform.localRotation, shut) > 90f;
            }
            Check(pivot + " swung open and shut again", opened && !hatch.IsOpen && Quaternion.Angle(hatch.transform.localRotation, shut) < 1f);
        }
    }

    static IEnumerable<bool> PanelAndStory()
    {
        // a panel chip pressed with the mouse, and the panel counted as covering the world
        {
            int pressed = 0; var panel = new InteractPanel(PanelDock.Center, 420f);
            var row = panel.Chips(new InteractPanel.Chip("测试按钮", () => pressed++));
            for (int i = 0; i < 40; i++) { panel.Refresh(); yield return true; }
            var chip = row[0]; var size = InteractLayer.Instance.Root.layout.size; var mid = chip.worldBound.center;
            var screen = new Vector2(mid.x / size.x * Screen.width, (1f - mid.y / size.y) * Screen.height);
            Check("panel covers its chip", InteractPanel.PointerOver(new Vector2(screen.x, Screen.height - screen.y)));
            // batch play mode has no focus, so UI Toolkit gets no device pointer: the press is sent to the element under the point instead
            var picked = InteractLayer.Instance.Root.panel.Pick(mid);
            Check("the chip is what lies under its point", picked != null && (picked == chip || chip.Contains(picked)));
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = mid, button = 0 })) { down.target = picked; picked?.SendEvent(down); }
            foreach (var f in Frames(3)) yield return f;
            Check("panel chip answers a press (once)", pressed == 1);
            panel.Remove(); Check("removed panel covers nothing", !InteractPanel.PointerOver(new Vector2(screen.x, Screen.height - screen.y)));
        }
        // the badge window: up it holds the world off, and both ways out work
        {
            var badgeHud = AtoHud.Instance; Check("HUD for the badge window", badgeHud != null && badgeHud.Badge != null);
            if (badgeHud != null)
            {
                badgeHud.Badge.OpenEditor(); foreach (var f in Frames(5)) yield return f; Check("badge window holds the world off", badgeHud.Badge.Editing && InteractPanel.ModalShown);
                var cross = InteractLayer.Instance.Root.Q("close"); Check("badge window has a close button", cross != null);
                if (cross != null) using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = cross.worldBound.center, button = 0 })) { down.target = cross; cross.SendEvent(down); }
                foreach (var f in Frames(3)) yield return f; Check("close button shuts the badge window", !badgeHud.Badge.Editing && !InteractPanel.ModalShown);
                badgeHud.Badge.OpenEditor(); foreach (var f in Frames(5)) yield return f;
                Keys(UnityEngine.InputSystem.Key.Escape); foreach (var f in Frames(4)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
                Check("Esc shuts the badge window", !badgeHud.Badge.Editing && !InteractPanel.ModalShown);
            }
        }
        // the record survives a restart of the game and goes into a save slot
        {
            string kept = PlayerPrefs.GetString(InteractRecord.Pref, ""); const int slot = 97; string slotKey = "SaveSlot_" + slot;
            Check("test save slot is free", !PlayerPrefs.HasKey(slotKey));
            InteractRecord.PersistOverride = true; InteractRecord.Clear(); InteractRecord.Add("t.persist"); InteractRecord.Forget();
            Check("record read back from storage", InteractRecord.Has("t.persist"));
            VNSaveSystem.SaveGameplayData(slot); InteractRecord.Clear(); InteractRecord.Forget(); Check("cleared record stays cleared", !InteractRecord.Has("t.persist"));
            Check("save slot loads", VNSaveSystem.LoadGameplayData(slot) && InteractRecord.Has("t.persist"));
            PlayerPrefs.DeleteKey(slotKey); PlayerPrefs.SetString(InteractRecord.Pref, kept); PlayerPrefs.Save(); InteractRecord.PersistOverride = null;
        }
        // the sample chapter, both ways through
        foreach (bool inspect in new[] { true, false })
        {
            InteractRecord.Clear(); var runner = new GameObject("Test_Story").AddComponent<TrainStoryRunner>();
            foreach (var f in Frames(3)) yield return f;
            Check("story starts at the cabinet", TrainStoryRunner.Current == TrainStoryRunner.Stage.OpenCabinet && (AtoHud.Instance == null || AtoHud.Instance.objectiveTitle.Contains("配电箱") && AtoHud.Instance.markerTarget != null));
            InteractRecord.Add(TrainStoryRunner.CabinetOpen); InteractRecord.Add(TrainStoryRunner.CabinetClose); foreach (var f in Frames(4)) yield return f;
            Check("story asks with a choice card", ChoiceCard.Open);
            Keys(inspect ? UnityEngine.InputSystem.Key.Digit1 : UnityEngine.InputSystem.Key.Digit2); foreach (var f in Frames(4)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
            Check("story takes the answer", !ChoiceCard.Open && InteractRecord.Has(inspect ? TrainStoryRunner.Check : TrainStoryRunner.Skip));
            if (inspect) { InteractRecord.Add(TrainStoryRunner.HatchOpen); InteractRecord.Add(TrainStoryRunner.HatchClose); }
            InteractRecord.Add(TrainStoryRunner.Release); foreach (var f in Frames(5)) yield return f;
            Check("story ending " + (inspect ? "checked" : "rushed"), InteractRecord.Has(inspect ? TrainStoryRunner.Checked : TrainStoryRunner.Rushed) && FlowChartView.Open);
            if (!inspect)
            {
                Keys(UnityEngine.InputSystem.Key.O); foreach (var f in Frames(4)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
                Check("O closes the chart", !FlowChartView.Open);
                InteractRecord.Add("t.other"); TrainStoryRunner.Restart(); Check("restart forgets this chapter only", TrainStoryRunner.Current == TrainStoryRunner.Stage.OpenCabinet && InteractRecord.Has("t.other"));
            }
            Object.Destroy(runner.gameObject); foreach (var f in Frames(3)) yield return f;
            Check("story cleans up", !FlowChartView.Open && !ChoiceCard.Open);
        }
        InteractRecord.Clear();
        var hud = AtoHud.Instance;
        if (hud != null) { hud.ReadLimit(); Check("speed limit from the route: " + hud.speedLimitKmh.ToString("F0") + " " + hud.nextLimit, new[] { 43, 65, 36 }.Contains(Mathf.RoundToInt(hud.speedLimitKmh))); }
        else Check("HUD present for the speed limit", false);
    }

    // the driving modes' rules on a make-believe cab
    static void AssistRules()
    {
        var a = new DrivingAssist(); var s = new CabSnapshot { key = true, parking = true, brake = 1, pipeKpa = 500f, mainKpa = 800f };
        Chore? Go(float seconds) { for (float t = 0f; t < seconds; t += .1f) { var job = a.Tick(s, .1f); if (job.HasValue) return job; } return null; }
        a.mode = DriveMode.Hardcore; Check("hardcore: nothing is done", Go(60f) == null);
        a.Reset(); a.mode = DriveMode.Assist; var first = Go(3f); Check("assist: the mice start with the master switch " + first, first == Chore.Master);
        s.master = true; a.MouseDid(Chore.Master, true); Check("assist: then the fuel pump", Go(3f) == Chore.FuelPump);
        s.pump = true; a.MouseDid(Chore.FuelPump, true); a.Tick(s, .1f); s.pump = false; a.Tick(s, .1f);
        Check("assist: an undone job is left alone", a.Held(Chore.FuelPump) && Go(5f) != Chore.FuelPump);
        a.Reset(); a.mode = DriveMode.Assist; s = new CabSnapshot { key = true, master = true, pump = true, started = true, running = true, forward = true, reverserSet = true, brake = 3, pipeKpa = 500f, mainKpa = 800f };
        Check("assist: the brake stays with the driver", Go(40f) == null);
        s.limitKmh = 40f; s.speedKmh = 52f; s.throttle = 4; s.brake = 1; Check("assist: power stays with the driver even over the limit", Go(20f) == null);
        a.Reset(); a.habits = new DrivingHabits(); a.mode = DriveMode.Learn; Check("learn: overspeed brakes after a wait " + a.Wait(Chore.SafeBrake), Go(20f) == Chore.CutPower);
        // the driver opens the pump three times: from then on it is the mice's
        for (int i = 0; i < 3; i++) { a.Reset(); s = new CabSnapshot { key = true, master = true }; Go(2f); s.pump = true; a.Tick(s, .1f); }
        Check("learn: three times and it is learned", a.IsLearned(Chore.FuelPump) && a.Wait(Chore.FuelPump) == 0f);
        Check("learn: an unfamiliar job waits", a.Wait(Chore.Master) >= DrivingAssist.Soonest);
        a.Reset(); s = new CabSnapshot { key = true }; var late = Go(8f); Check("learn: not at once", late == null); Check("learn: but when forgotten", Go(20f) == Chore.Master);
        a.Reset(); a.habits = new DrivingHabits(); for (int i = 0; i < 2; i++) { a.Reset(); a.mode = DriveMode.Learn; s = new CabSnapshot { key = true, master = true }; for (int k = 0; k < 140; k++) a.Tick(s, .1f); s.pump = true; a.Tick(s, .1f); }
        Check("learn: what is always left late is learned", a.IsLearned(Chore.FuelPump));
        a.Reset(); a.mode = DriveMode.Auto; s = new CabSnapshot(); Check("auto: from the key", Go(3f) == Chore.InsertKey);
        a.suspended = true; Check("auto: nothing once the driver takes over", Go(10f) == null);
    }

    // full automation on the real cab, from cold to a running automatic drive
    static void AutoRun()
    {
        var director = Object.FindAnyObjectByType<CabDrivingModeDirector>(); Check("driving mode director present", director != null); if (director == null) return;
        var driver = director.GetComponent<CabSimulationDriver>(); var state = director.GetComponent<CabEngineState>(); var ato = director.GetComponent<RailwayRenaissance.Cab.Research.CabAtoResearchDriver>();
        bool paused = driver.SimulationPaused; CabDrivingModeDirector.PersistOverride = false; driver.enabled = true; driver.SimulationPaused = false;
        // back to a cold locomotive at a stand, whatever the earlier checks left behind
        director.Assist.Reset(); director.Assist.mode = DriveMode.Hardcore; ato.TakeOver(); state.SetThrottle(0); state.SetBrakeNotch(BrakeNotch.Emergency);
        for (float e = 0f; e < 200f && Mathf.Abs(state.CurrentSpeedKmh) > .05f; e += .1f) driver.Advance(.1);
        state.StopEngine(); state.SetReverser(ReverserPosition.Neutral); state.SetBrakeNotch(BrakeNotch.Run); driver.ParkingBrake = true;
        foreach (var cab in Object.FindObjectsByType<CabStartupControls>(FindObjectsSortMode.None)) if (cab.KeyInserted) { cab.SetMaster(false); cab.RemoveKey(); }
        driver.Advance(2.0);
        var cold = director.Read(); Debug.Log("PLAYTEST cold: key " + cold.key + " run " + cold.running + " speed " + cold.speedKmh + " throttle " + cold.throttle + " reverser " + cold.reverserSet);
        director.Assist.Reset(); director.Mode = DriveMode.Auto; float t = 0f; string said = "";
        for (; t < 400f && !ato.Active; t += .1f) { driver.Advance(.1); director.Tick(.1f); if (director.LastNotice != said) { said = director.LastNotice; Debug.Log("PLAYTEST   " + t.ToString("F0") + " s " + said); } }
        var s = director.Read();
        Check("full auto reaches the automatic drive after " + t.ToString("F0") + " s: key " + s.key + " run " + s.running + " parking " + s.parking + " brake " + s.brake + " pipe " + s.pipeKpa.ToString("F0") + " main " + s.mainKpa.ToString("F0") + " cyl " + s.cylinderKpa.ToString("F0") + " speed " + s.speedKmh.ToString("F1") + " throttle " + s.throttle + " ind " + s.independent + " doors " + s.doorsOpen + " fwd " + s.forward + " | " + director.LastNotice + " | " + ato.Status, ato.Active);
        for (float e = 0f; e < 30f; e += .1f) { driver.Advance(.1); director.Tick(.1f); }
        Check("the train moves " + state.CurrentSpeedKmh.ToString("F0") + " km/h", state.CurrentSpeedKmh > 3f);
        RailwayRenaissance.Cab.Research.CabManualControlIntent.Notify(state);
        Check("a manual input hands the train back", director.Suspended && !ato.Active);
        director.Mode = DriveMode.Hardcore; driver.SimulationPaused = paused;
    }

    // the driving guide's rules on a make-believe cab: always the next thing actually needed
    static void TutorRules()
    {
        var tutor = new DriveTutor(); var t = new TutorSnapshot { cab = new CabSnapshot { parking = true, brake = 1, limitKmh = 65f }, distance = 600f };
        TutorStep Step() => tutor.Tick(t);
        Check("guide: a cold cab starts with the key", Step() == TutorStep.InsertKey);
        t.cab.key = true; t.cab.master = true; t.cab.reverserSet = true; t.cab.pump = true; Check("guide: reverser to neutral before starting", Step() == TutorStep.NeutralForStart);
        t.cab.reverserSet = false; t.cab.started = true; Check("guide: waits while cranking", Step() == TutorStep.Cranking);
        t.cab.running = true; t.cab.brake = 3; Check("guide: brake released before waiting for air", Step() == TutorStep.ReleaseBrake && tutor.Chapter == 1);
        t.cab.brake = 1; Check("guide: charging", Step() == TutorStep.Charging);
        t.cab.mainKpa = 700f; t.cab.pipeKpa = 500f; t.cab.doorsOpen = true; Check("guide: doors", Step() == TutorStep.CloseDoors && tutor.Chapter == 2);
        t.cab.doorsOpen = false; Check("guide: forward", Step() == TutorStep.Forward);
        t.cab.forward = t.cab.reverserSet = true; Check("guide: parking brake", Step() == TutorStep.ReleaseParking);
        t.cab.parking = false; Check("guide: first notch", Step() == TutorStep.Traction);
        t.cab.forward = false; Check("guide: an undone job is asked for again", Step() == TutorStep.Forward); t.cab.forward = true;
        t.cab.throttle = 3; t.cab.speedKmh = 12f; Check("guide: accelerate", Step() == TutorStep.Accelerate && tutor.Chapter == 3);
        t.cab.speedKmh = 40f; Check("guide: cruise", Step() == TutorStep.Cruise);
        t.cab.speedKmh = 72f; Check("guide: over the limit take power off", Step() == TutorStep.CutPower);
        t.cab.throttle = 0; t.cab.speedKmh = 70f; t.cab.brake = 2; Check("guide: keep the brake on while over", Step() == TutorStep.TooFast);
        t.cab.speedKmh = 63f; Check("guide: and until well under", Step() == TutorStep.TooFast);
        t.cab.speedKmh = 60f; Check("guide: then let it off", Step() == TutorStep.ReleaseBrake); t.cab.brake = 1; t.cab.throttle = 3;
        t.cab.speedKmh = 40f; t.distance = DriveTutor.BrakePoint(40f) - 2f; Check("guide: at the brake point cut power", Step() == TutorStep.CutPower && tutor.Why == TutorWhy.ForStop);
        t.cab.throttle = 0; Check("guide: then brake", Step() == TutorStep.Brake);
        t.cab.brake = 2; Check("guide: and wait", Step() == TutorStep.Stopping);
        t.cab.speedKmh = 0f; t.distance = 60f; Check("guide: stopped short, release and creep up", Step() == TutorStep.ReleaseBrake && tutor.Why == TutorWhy.StoppedShort);
        t.cab.brake = 1; Check("guide: one notch to creep", Step() == TutorStep.Traction);
        t.cab.brake = 2; t.distance = 6f; Check("guide: arrived, secure", Step() == TutorStep.Secure && tutor.Chapter == 4);
        t.cab.parking = true; Check("guide: neutral", Step() == TutorStep.Neutral);
        t.cab.forward = t.cab.reverserSet = false; Check("guide: stop the engine", Step() == TutorStep.StopEngine);
        t.cab.started = t.cab.running = false; Check("guide: master off", Step() == TutorStep.MasterOff);
        t.cab.master = false; Check("guide: take the key", Step() == TutorStep.RemoveKey);
        t.cab.key = false; Check("guide: done", Step() == TutorStep.Done); t.cab.key = true; Check("guide: stays done", Step() == TutorStep.Done);
    }

    // follow the guide on the real cab, doing nothing but what it points at, a second of thought before each move
    static void TutorRun()
    {
        var ctx = Object.FindAnyObjectByType<CabContextInteraction>(); Check("guide host present", ctx != null); if (ctx == null) return;
        var driver = ctx.GetComponent<CabSimulationDriver>(); var state = ctx.GetComponent<CabEngineState>(); var director = ctx.GetComponent<CabDrivingModeDirector>(); var ato = ctx.GetComponent<RailwayRenaissance.Cab.Research.CabAtoResearchDriver>();
        bool paused = driver.SimulationPaused; driver.enabled = true; driver.SimulationPaused = false; director.Assist.mode = DriveMode.Hardcore; ato.TakeOver();
        state.SetThrottle(0); state.SetBrakeNotch(BrakeNotch.Emergency);
        for (float e = 0f; e < 200f && Mathf.Abs(state.CurrentSpeedKmh) > .05f; e += .1f) driver.Advance(.1);
        state.StopEngine(); state.SetReverser(ReverserPosition.Neutral); state.SetBrakeNotch(BrakeNotch.Run); driver.ParkingBrake = true; CabDoorInterlock.CloseAll();
        foreach (var cab in Object.FindObjectsByType<CabStartupControls>(FindObjectsSortMode.None)) if (cab.KeyInserted) { cab.SetMaster(false); cab.RemoveKey(); }
        driver.Advance(30.0);
        // truly cold: no air anywhere and the fuel pump off
        var air = driver.Model.State; air.MainKpa = air.PipeKpa = air.AuxKpa = air.ControlKpa = air.TrainCylinderKpa = air.LocoCylinderKpa = 0.0; state.FuelPumpOn = false;
        driver.Model.State.StopPositionM = driver.Model.State.PositionM + 700.0; driver.Advance(.2);
        ctx.Tutor.Reset();
        var hud = AtoHud.Instance; float t = 0f, think = 0f, stoppedAt = float.NaN; TutorStep was = TutorStep.Done; bool noPart = false;
        for (; t < 1200f; t += .1f)
        {
            driver.Advance(.1); if (hud != null) hud.ReadLimit();
            var step = ctx.Tutor.Tick(ctx.ReadTutor());
            if (step != was) { Debug.Log($"PLAYTEST   guide {t:F0} s  {step} ({ctx.Tutor.Why}) speed {state.CurrentSpeedKmh:F1} stop {driver.Model.State.StopPositionM - driver.Model.State.PositionM:F0} m"); was = step; think = 0f; }
            if (ctx.Tutor.Arrived && float.IsNaN(stoppedAt)) stoppedAt = (float)(driver.Model.State.StopPositionM - driver.Model.State.PositionM);
            if (step == TutorStep.Done) break;
            think += .1f; if (think < 1f) continue; think = 0f;
            if (step == TutorStep.Cranking || step == TutorStep.Charging || step == TutorStep.CylinderRelease || step == TutorStep.Cruise || step == TutorStep.Stopping || DriveGuideView.Waiting(step, ctx.ReadTutor().cab)) continue;
            var part = DriveGuideView.Part(step, CabChangeover.ActiveEnd, state.transform.position);
            var method = typeof(CabContextInteraction).GetMethod("Preferred");
            bool second = (int)method.Invoke(ctx, null) == 1;
            if (part is CabStartupClickTarget s) s.Activate(second);
            else if (part is CabDrivingTarget d) d.Activate(second);
            else if (part is CabHandbrakePrompt b) b.target.Activate(step == TutorStep.ReleaseParking);
            else if (part is CabSideDoor door) door.Toggle();
            else if (!noPart) { noPart = true; Debug.Log("PLAYTEST   no part for " + step); }
        }
        Check("following the guide goes from cold to the key out again in " + t.ToString("F0") + " s (at " + ctx.Tutor.Step + ")", ctx.Tutor.Step == TutorStep.Done);
        Check("every step has a part to point at", !noPart);
        Check("the guided stop ends near the stop point: " + stoppedAt.ToString("F0") + " m to go", Mathf.Abs(stoppedAt) <= DriveTutor.StopWindow);
        ctx.Tutor.Reset(); driver.SimulationPaused = paused;
    }

    // walking pace: held or switched Shift, double tap for the sprint, stamina drain, running dry and coming back
    static void StrideRules()
    {
        var s = new Stride(); float t = 10f;
        void Go(bool pressed, bool held, float seconds, bool toggle, bool moving = true) { s.Step(pressed, held, moving, t, 0f, toggle); for (float e = 0f; e < seconds - 1e-4f; e += .1f) { t += .1f; s.Step(false, held, moving, t, .1f, toggle); } }
        Go(false, false, 1f, false); Check("walks without Shift", s.Gait == Gait.Walk && s.Stamina > .999f);
        Go(true, true, 2f, false); Check("held Shift runs", s.Gait == Gait.Run); float afterRun = 1f - s.Stamina; Check("running drains slowly " + afterRun.ToString("F3"), afterRun > .05f && afterRun < .12f);
        Go(false, false, .5f, false); Check("release walks again", s.Gait == Gait.Walk);
        t += 1f; Go(true, true, .1f, false); Go(false, false, .1f, false); float before = s.Stamina; Go(true, true, 2f, false);
        Check("double tap sprints", s.Gait == Gait.Sprint); Check("sprinting drains quickly " + (before - s.Stamina).ToString("F3"), before - s.Stamina > .25f);
        Go(false, true, 6f, false); Check("run dry falls back to walking", s.Exhausted && s.Gait == Gait.Walk);
        Go(false, false, 6f, false); Check("stamina comes back", !s.Exhausted && s.Stamina > .4f);
        s = new Stride(); t += 5f;
        Go(true, true, .1f, true); Go(false, false, 1f, true); Check("switch mode: one tap keeps running", s.Gait == Gait.Run);
        Go(true, true, .1f, true); Go(false, false, 1f, true); Check("switch mode: next tap walks", s.Gait == Gait.Walk);
        Go(true, true, .1f, true); Go(false, false, .1f, true); Go(true, true, .1f, true); Go(false, false, 1f, true); Check("switch mode: double tap sprints", s.Gait == Gait.Sprint);
        Go(true, true, .1f, true); Go(false, false, 1f, true); Check("switch mode: tap leaves the sprint", s.Gait == Gait.Walk);
        float rested = s.Stamina; Go(true, true, .1f, true); Go(false, false, 2f, true, false); Check("standing still costs nothing", s.Stamina >= rested);
    }

    // a combined action: each movement in turn, the second needing the other hand on Q; success only after the last
    static IEnumerable<bool> Combined()
    {
        cam.transform.SetParent(null); cam.transform.position = new Vector3(40f, 60f, 10f); cam.transform.rotation = Quaternion.identity; Point(Vector2.zero, false);
        var a = Make("组合", HoloDirection.None); a.steps = new List<HoloStep> { new HoloStep("解扣"), new HoloStep("提起", HoloDirection.Up, 0f, RailwayRenaissance.UI.Interact.PromptForm.Slide, true) };
        bool done = false; a.Succeeded += () => done = true; foreach (var f in Wait(.7)) yield return f;
        Vector2 at = cam.WorldToScreenPoint(a.transform.position); float k = Mathf.Max(.5f, Screen.height / 1080f);
        mouse.MakeCurrent(); Point(at, false); foreach (var f in Frames(3)) yield return f; Point(at, true); foreach (var f in Frames(3)) yield return f; Point(at, false); foreach (var f in Frames(3)) yield return f;
        Check("first step leads to the second", a.Step == 1 && !done && a.direction == HoloDirection.Up);
        IEnumerable<bool> Lift() { Point(at, true); foreach (var f in Frames(3)) yield return f; for (int i = 1; i <= 6; i++) { Point(at + Vector2.up * 30f * k * i, true); foreach (var f in Frames(2)) yield return f; } Point(at, false); foreach (var f in Frames(3)) yield return f; }
        foreach (var f in Lift()) yield return f; Check("without the steadying hand nothing happens", !done);
        keyboard.MakeCurrent(); Keys(UnityEngine.InputSystem.Key.Q); foreach (var f in Frames(3)) yield return f; mouse.MakeCurrent();
        foreach (var f in Lift()) yield return f; Check("both hands finish the action", done);
        keyboard.MakeCurrent(); Keys(); foreach (var f in Frames(2)) yield return f; Object.Destroy(a.gameObject); foreach (var f in Frames(2)) yield return f;
    }

    static IEnumerable<bool> DrawersAndArrows()
    {
        var first = new InteractPanel(PanelDock.TopRight, 300f, folded: "测试一", icon: RailwayRenaissance.UI.Interact.Icon.Sun);
        var second = new InteractPanel(PanelDock.TopRight, 300f, folded: "测试二", icon: RailwayRenaissance.UI.Interact.Icon.Moon);
        first.Open = true; second.Open = true; Check("only one drawer open", second.Open && !first.Open);
        first.Remove(); second.Remove();

        var body = riding; Vector3 V(Vector3 p) => body != null ? body.TransformPoint(p) : p;
        var grip = MouseGrip.All.Where(g => g != null && g.word == "升降").OrderBy(g => Vector3.Distance(g.Anchor, V(new Vector3(-.32f, .62f, .05f)))).FirstOrDefault();
        var input = Object.FindAnyObjectByType<MouseToyInput>();
        Check("ladder grip and input present", grip != null && input != null); if (grip == null || input == null) yield break;
        var eye = V(new Vector3(-1.05f, .98f, .86f)); cam.transform.SetParent(null); cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(grip.Anchor - eye); cam.transform.SetParent(body, true);
        Point(Vector2.zero, false); foreach (var f in Frames(3)) yield return f;
        Vector2 at = cam.WorldToScreenPoint(grip.Anchor); Point(at, false); mouse.MakeCurrent(); keyboard.MakeCurrent(); foreach (var f in Wait(.6)) yield return f;
        var pinned = typeof(MouseToyInput).GetField("pinned", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Keys(UnityEngine.InputSystem.Key.DownArrow); foreach (var f in Frames(3)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
        var down = pinned.GetValue(input) as MouseGrip; Check("down arrow picks another action " + (down != null ? down.word : "none"), down != null && down.word != grip.word);
        Keys(UnityEngine.InputSystem.Key.UpArrow); foreach (var f in Frames(3)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
        var up = pinned.GetValue(input) as MouseGrip; Check("up arrow goes back " + (up != null ? up.word : "none"), up != null && down != null && up.word != down.word);
        Point(Vector2.zero, false);
    }

    static IEnumerable<bool> CrosshairMode()
    {
        cam.transform.SetParent(null); cam.transform.position = new Vector3(40f, 60f, 10f); cam.transform.rotation = Quaternion.identity; Point(Vector2.zero, false);
        var aim = Object.FindAnyObjectByType<AimInput>(); Check("aim input present", aim != null); if (aim == null) yield break;
        keyboard.MakeCurrent();
        Keys(UnityEngine.InputSystem.Key.LeftCtrl); foreach (var f in Frames(3)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
        Check("Ctrl tap turns the crosshair on", AimInput.Crosshair && AimInput.Locked);
        Keys(UnityEngine.InputSystem.Key.LeftCtrl); foreach (var f in Frames(2)) yield return f; Keys(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.K); foreach (var f in Frames(2)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
        Check("Ctrl with another key does not switch", AimInput.Crosshair);
        Check("crosshair picks the middle", (AimInput.Position - AimInput.Centre).magnitude < 1f);
        ChoiceCard.Show("测试", new[] { new ChoiceOption { id = "t.aim", word = "好" } }, 0f, null); foreach (var f in Frames(3)) yield return f;
        Check("a choice brings the pointer back", !AimInput.Locked); ChoiceCard.Dismiss(); foreach (var f in Frames(3)) yield return f; Check("then the crosshair returns", AimInput.Locked);

        // drag and turn with mouse movement only
        float k = Mathf.Max(.5f, Screen.height / 1080f);
        void Move(Vector2 delta, bool down) => InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.zero, delta = delta }.WithButton(MouseButton.Left, down));
        foreach (var way in new[] { HoloDirection.Right, HoloDirection.Rotate })
        {
            var a = Make("aim" + way, way); bool done = false; a.Succeeded += () => done = true;
            mouse.MakeCurrent(); Move(Vector2.zero, false); foreach (var f in Wait(.6)) yield return f;
            Move(Vector2.zero, true); foreach (var f in Frames(3)) yield return f;
            if (way == HoloDirection.Right) { for (int i = 0; i < 6; i++) { Move(Vector2.right * 30f * k, true); foreach (var f in Frames(2)) yield return f; } }
            else
            {
                // the hand dot starts on the bead at twelve o'clock; walk it clockwise round the prompt
                Vector2 On(float d) => new Vector2(Mathf.Sin(d * Mathf.Deg2Rad), Mathf.Cos(d * Mathf.Deg2Rad)) * PromptView.Radius * k;
                for (int d = 30; d <= 390 && !done; d += 30) { Move(On(d) - On(d - 30), true); foreach (var f in Frames(2)) yield return f; }
            }
            Check("crosshair " + way + " by mouse movement", done); Move(Vector2.zero, false); foreach (var f in Frames(2)) yield return f; Object.Destroy(a.gameObject); foreach (var f in Frames(2)) yield return f;
        }
        keyboard.MakeCurrent(); Keys(UnityEngine.InputSystem.Key.RightCtrl); foreach (var f in Frames(3)) yield return f; Keys(); foreach (var f in Frames(3)) yield return f;
        Check("Ctrl tap back to the mouse", !AimInput.Crosshair && !AimInput.Locked);
    }

    static IEnumerator<bool> Script()
    {
        var settings = InputSystem.settings; var background = settings.backgroundBehavior; var routing = settings.editorInputBehaviorInPlayMode;   // put back below, never saved
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        mouse = InputSystem.AddDevice<Mouse>("TestMouse"); keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard"); mouse.MakeCurrent(); keyboard.MakeCurrent();
        Application.logMessageReceived += Watch;
        bool aim = AimInput.Crosshair; AimInput.Crosshair = false;       // the player's own setting is put back at the end
        // let the whole scene's own interaction layers run for a while first
        foreach (var f in Wait(3)) yield return f;
        Check("scene runs without exceptions", exceptions == 0);
        Check("HUD built", InteractLayer.Instance.Root.Q("hud") != null && InteractLayer.Instance.Root.Q("hud").childCount > 0);

        cam = Camera.main;
        foreach (var v in Object.FindObjectsByType<AtoCameraViews>(FindObjectsSortMode.None)) v.enabled = false;
        cam.transform.SetParent(null); cam.transform.position = new Vector3(40f, 60f, 10f); cam.transform.rotation = Quaternion.identity;
        Vector2 centre = Vector2.zero;
        IEnumerable<bool> Ready(HoloAction a)
        {
            foreach (var f in Frames(3)) yield return f;
            centre = cam.WorldToScreenPoint(a.transform.position); Point(centre, false); mouse.MakeCurrent(); keyboard.MakeCurrent();
            foreach (var f in Wait(.6)) yield return f;
        }

        {   // click
            var a = Make("click", HoloDirection.None); bool done = false; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            Point(centre, true); foreach (var f in Frames(3)) yield return f; Point(centre, false); foreach (var f in Frames(3)) yield return f;
            Check("click prompt", done); Check("success written to record", InteractRecord.Has("test.click")); Object.Destroy(a.gameObject);
        }
        {   // drag right; a drag the wrong way does nothing
            var a = Make("drag", HoloDirection.Right); bool done = false; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            float k = Mathf.Max(.5f, Screen.height / 1080f);
            Point(centre, true); foreach (var f in Frames(2)) yield return f; Point(centre + Vector2.left * 150f * k, true); foreach (var f in Frames(3)) yield return f;
            Check("wrong direction ignored", !done);
            Point(centre, false); foreach (var f in Frames(2)) yield return f; Point(centre, true); foreach (var f in Frames(2)) yield return f; Point(centre + Vector2.right * 150f * k, true); foreach (var f in Frames(3)) yield return f;
            Check("drag right prompt", done); Point(centre, false); Object.Destroy(a.gameObject);
        }
        {   // push and keep pushing; letting go early starts again
            var a = Make("sustain", HoloDirection.Up, .6f); bool done = false; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            float k = Mathf.Max(.5f, Screen.height / 1080f);
            Point(centre, true); foreach (var f in Frames(2)) yield return f; Point(centre + Vector2.up * 150f * k, true); foreach (var f in Wait(.25)) yield return f;
            Check("sustained force needs time", !done); Point(centre, false); foreach (var f in Frames(2)) yield return f;
            Point(centre, true); foreach (var f in Frames(2)) yield return f; Point(centre + Vector2.up * 150f * k, true); foreach (var f in Wait(1.0)) yield return f;
            Check("drag then keep pushing", done); Point(centre, false); Object.Destroy(a.gameObject);
        }
        foreach (var way in new[] { HoloDirection.Rotate, HoloDirection.RotateBack })
        {   // rotate: the wrong way round counts for nothing, the right way completes
            var a = Make(way.ToString(), way); bool done = false; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            float sign = way == HoloDirection.Rotate ? -1f : 1f;                 // screen angle grows counter-clockwise
            Vector2 At(float deg) => centre + new Vector2(Mathf.Cos(deg * sign * Mathf.Deg2Rad), Mathf.Sin(deg * sign * Mathf.Deg2Rad)) * 50f * Mathf.Max(.5f, Screen.height / 1080f);
            Point(centre, true); foreach (var f in Frames(2)) yield return f;
            for (int d = 0; d >= -390; d -= 30) { Point(At(d), true); foreach (var f in Frames(2)) yield return f; }
            Check(way + " wrong way ignored", !done);
            Point(centre, false); foreach (var f in Frames(2)) yield return f; Point(centre, true); foreach (var f in Frames(2)) yield return f;
            for (int d = 0; d <= 390 && !done; d += 30) { Point(At(d), true); foreach (var f in Frames(2)) yield return f; }
            Check(way + " prompt", done); Point(centre, false); Object.Destroy(a.gameObject);
        }
        {   // a hand prompt with a movement is a mouse prompt: a keyboard cannot drag
            var a = Make("handdrag", HoloDirection.Right, 0f, 0f, HoloHand.Left); bool done = false; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            float k = Mathf.Max(.5f, Screen.height / 1080f);
            Keys(UnityEngine.InputSystem.Key.Q); foreach (var f in Wait(.4)) yield return f; Check("key alone does not drag", !done); Keys(); foreach (var f in Frames(2)) yield return f;
            Point(centre, true); foreach (var f in Frames(2)) yield return f; Point(centre + Vector2.right * 150f * k, true); foreach (var f in Frames(3)) yield return f;
            Check("hand drag by mouse", done); Point(centre, false); Object.Destroy(a.gameObject);
        }
        {   // left hand: Q works it, the mouse button does not
            var a = Make("lefthand", HoloDirection.None, .4f, 0f, HoloHand.Left); bool done = false; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            Point(centre, true); foreach (var f in Wait(.7)) yield return f; Check("hand prompt ignores mouse button", !done); Point(centre, false); foreach (var f in Frames(2)) yield return f;
            Keys(UnityEngine.InputSystem.Key.Q); foreach (var f in Wait(.9)) yield return f; Check("left hand holds Q", done); Keys(); Object.Destroy(a.gameObject);
        }
        {   // time limit: only the state changes
            var a = Make("timeout", HoloDirection.None, 2f, .5f); bool failed = false, done = false; a.Failed += () => failed = true; a.Succeeded += () => done = true;
            foreach (var f in Ready(a)) yield return f;
            foreach (var f in Wait(.6)) yield return f; Check("timeout fires Failed only", failed && !done && Time.timeScale > 0f); Object.Destroy(a.gameObject);
        }
        Point(Vector2.zero, false);
        {   // choice card: number key, locked option, timeout
            var options = new[] { new ChoiceOption { id = "t.a", word = "安慰" }, new ChoiceOption { id = "t.b", word = "追问" }, new ChoiceOption { id = "t.c", word = "坦白", flag = "t_locked" } };
            ChoiceCard.FlagReader = flag => false;
            int got = -99; ChoiceCard.Show("测试", options, 0f, i => got = i); foreach (var f in Frames(5)) yield return f;
            Keys(UnityEngine.InputSystem.Key.Digit3); foreach (var f in Frames(4)) yield return f; Check("locked choice refused", got == -99 && ChoiceCard.Open); Keys(); foreach (var f in Frames(3)) yield return f;
            Keys(UnityEngine.InputSystem.Key.Digit2); foreach (var f in Frames(4)) yield return f; Check("number key picks", got == 1 && InteractRecord.Has("t.b") && !ChoiceCard.Open); Keys();
            got = -99; ChoiceCard.Show("测试", options, .5f, i => got = i); foreach (var f in Wait(.9)) yield return f; Check("choice timeout returns -1", got == -1 && !ChoiceCard.Open);
        }
        foreach (var f in Fittings()) yield return f;
        foreach (var f in PanelAndStory()) yield return f;
        AutoRun();
        StrideRules();
        AssistRules();
        TutorRules();
        TutorRun();
        foreach (var f in Combined()) yield return f;
        foreach (var f in DrawersAndArrows()) yield return f;
        foreach (var f in CrosshairMode()) yield return f;
        AimInput.Crosshair = aim;
        Check("no exceptions during test", exceptions == 0);
        InputSystem.RemoveDevice(mouse); InputSystem.RemoveDevice(keyboard); settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = routing;
    }
}

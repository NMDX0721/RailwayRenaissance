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
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Goes into the 3D railway the way the game does (an empty host scene, then the tablet's launcher), so nothing the editor adds when the
// line scene is played by hand is there to hide a gap. Nothing is saved.
// Batch, WITHOUT -quit: -executeMethod TabletEntryPlayTest.Run
[InitializeOnLoad]
public static class TabletEntryPlayTest
{
    const string Key = "TabletEntryPlayTest.Pending";
    static IEnumerator<bool> script; static double deadline; static int failures, exceptions, last;
    static Keyboard keyboard; static bool closed;

    static TabletEntryPlayTest() { if (SessionState.GetBool(Key, false)) Start(); }

    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Start(); EditorApplication.isPlaying = true;
    }

    static void Start() { script = null; deadline = EditorApplication.timeSinceStartup + 900; EditorApplication.update -= Tick; EditorApplication.update += Tick; }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("tablet entry test timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount == last || Time.frameCount < 10) return;
            last = Time.frameCount;
            if (script == null) { Application.logMessageReceived += Watch; script = Script(); }
            if (!script.MoveNext()) { Debug.Log("ENTRYTEST finished, failures " + failures + ", exceptions " + exceptions); Finish(failures + exceptions == 0 ? 0 : 1); }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }

    static void Finish(int code) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Application.logMessageReceived -= Watch; Time.timeScale = 1f; EditorApplication.isPlaying = false; EditorApplication.Exit(code); }
    static void Watch(string text, string trace, LogType type) { if (type == LogType.Exception) exceptions++; }
    static void Check(string name, bool ok) { if (!ok) failures++; Debug.Log("ENTRYTEST " + (ok ? "PASS " : "FAIL ") + name); }
    static IEnumerable<bool> Wait(double seconds) { double end = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < end) yield return true; }
    static IEnumerable<bool> Frames(int n) { for (int i = 0; i < n; i++) yield return true; }
    static void Hold(params Key[] held) { keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(held)); }
    static IEnumerable<bool> Tap(Key key) { Hold(key); foreach (var f in Frames(3)) yield return f; Hold(); foreach (var f in Frames(3)) yield return f; }

    // a real mouse on a prompt: aim at it, press, move by `drag` (pixels at 1080p) and let go; `held` runs while the button is down
    static Mouse hand;
    static void Point(Vector2 at, bool pressed) { hand.MakeCurrent(); InputSystem.QueueStateEvent(hand, new MouseState { position = at }.WithButton(MouseButton.Left, pressed)); }
    static IEnumerable<bool> Drag(Camera cam, HoloAction a, Func<Vector2> drag, Action held = null, double hold = 0)
    {
        Vector2 at = default;
        for (int i = 0; i < 3; i++) { at = cam.WorldToScreenPoint(a.transform.position); Point(at, false); foreach (var f in Wait(.35)) yield return f; }
        Debug.Log($"ENTRYTEST   {a.name} '{a.word}' enabled {a.enabled} at {at} eye {Vector3.Distance(cam.transform.position, a.transform.position):F2} focusing {HoloAction.Focusing} blocked by {Blocker(cam, a.transform)}");
        float k = Mathf.Max(.5f, Screen.height / 1080f); Vector2 by = drag != null ? drag() * k : Vector2.zero;
        Point(at, true); foreach (var f in Frames(4)) yield return f;
        Debug.Log($"ENTRYTEST   pressed: holding {a.Holding} focusing {HoloAction.Focusing} {Object.FindAnyObjectByType<CabSeatUse>()?.Aim} seated {Object.FindAnyObjectByType<AtoCameraViews>()?.Seated} locked {RailwayRenaissance.Cab.AimInput.Locked}");
        for (int i = 1; i <= 5; i++) { Point(at + by * (i / 5f), true); foreach (var f in Frames(2)) yield return f; }
        foreach (var f in Wait(Math.Max(.15, hold))) yield return f;
        held?.Invoke();
        Point(at + by, false); foreach (var f in Wait(.7)) yield return f;
    }
    // circles round a prompt, from the bead at twelve o'clock
    static IEnumerable<bool> Circle(Camera cam, HoloAction a, float way)
    {
        Vector2 centre = default; float r = 70f * Mathf.Max(.5f, Screen.height / 1080f);
        Vector2 On(float degrees) => centre + new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * r;
        for (int i = 0; i < 3; i++) { centre = cam.WorldToScreenPoint(a.transform.position); Point(centre, false); foreach (var f in Wait(.35)) yield return f; }
        Debug.Log($"ENTRYTEST   {a.name} '{a.word}' focusing {HoloAction.Focusing} blocked by {Blocker(cam, a.transform)}");
        Point(centre, true); foreach (var f in Frames(4)) yield return f;
        for (int i = 0; i <= 24; i++) { Point(On(90f + way * i * 15f), true); foreach (var f in Frames(2)) yield return f; }
        Point(On(90f), false); foreach (var f in Wait(.5)) yield return f;
    }
    static void Aim(Camera cam, Transform at) => cam.transform.rotation = Quaternion.LookRotation(at.position - cam.transform.position, Vector3.up);
    static void Shot(string name) => ScreenCapture.CaptureScreenshot("tools/ato_track/review/interact/b3_" + name + ".png");

    static string Blocker(Camera cam, Transform at)
    {
        var d = at.position - cam.transform.position;
        return string.Join(",", Physics.RaycastAll(cam.transform.position, d.normalized, d.magnitude - .05f, ~0, QueryTriggerInteraction.Collide).Select(h => h.collider.name));
    }

    static IEnumerator<bool> Script()
    {
        var settings = InputSystem.settings; var background = settings.backgroundBehavior; var routing = settings.editorInputBehaviorInPlayMode;   // put back below, never saved
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>("EntryKeyboard"); keyboard.MakeCurrent();
        var host = Camera.main;
        Check("launcher opens", AtoLineLauncher.Open(() => closed = true));
        for (int i = 0; i < 600 && !AtoLineLauncher.Running; i++) yield return true;
        foreach (var f in Wait(1.5)) yield return f;
        var launcher = Object.FindAnyObjectByType<AtoLineLauncher>(); var views = Object.FindAnyObjectByType<AtoCameraViews>(); var motion = Object.FindAnyObjectByType<CabRailMotion>(); var cam = Camera.main;
        Check("the camera views are there", views != null && views.enabled);
        Check("the line's anti-aliasing is on", Object.FindAnyObjectByType<AtoRenderQuality>() != null && cam != null && cam.GetUniversalAdditionalCameraData().antialiasing == AntialiasingMode.None);
        Check("the camera is not the host's", cam != null && cam != host);
        Check("the camera rides the body, on foot in the cab", motion != null && cam != null && cam.transform.parent == motion.Vehicle && views != null && views.Walking);
        Check("the train follows the graded line", motion != null && motion.Track.HasGrade);
        if (views == null || motion == null || cam == null || launcher == null) yield break;
        // a first visit opens the settings page: shut whatever is up first
        for (int i = 0; i < 4 && AimInput.Suspended; i++) { foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f; foreach (var f in Wait(.4)) yield return f; if (launcher.Paused) launcher.Resume(); }
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Digit1)) yield return f;
        Check("1 sits down at the desk", views.Driving);
        Hold(UnityEngine.InputSystem.Key.S); foreach (var f in Wait(1.1)) yield return f; Hold(); foreach (var f in Frames(3)) yield return f;
        Check($"S gets up and walks back ({cam.transform.localPosition.ToString("F2")})", views.Walking && cam.transform.localPosition.z > 1.2f);
        float floor = cam.transform.localPosition.y, top = floor;
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Space)) yield return f;
        for (double end = EditorApplication.timeSinceStartup + 1.0; EditorApplication.timeSinceStartup < end;) { top = Mathf.Max(top, cam.transform.localPosition.y); yield return true; }
        Check($"Space jumps ({floor:F2} up to {top:F2}) and lands", top > floor + .1f && Mathf.Abs(cam.transform.localPosition.y - floor) < .001f);
        var door = Object.FindObjectsByType<CabPassageDoor>(FindObjectsSortMode.None).OrderBy(d => motion.Vehicle.InverseTransformPoint(d.transform.position).z).FirstOrDefault();
        Check("the partition door shuts the way", door != null && !views.CanStand(0f, 1.95f));
        if (door != null) { door.Toggle(); foreach (var f in Wait(1.2)) yield return f; Check("it swings open and lets through", door.OpenFraction > .99f && views.CanStand(0f, 1.95f)); }
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Digit2)) yield return f;
        var from = cam.transform.localPosition;
        Hold(UnityEngine.InputSystem.Key.W); foreach (var f in Wait(.6)) yield return f; Hold(); foreach (var f in Frames(3)) yield return f;
        Check("the outside view flies", Vector3.Distance(from, cam.transform.localPosition) > .5f);
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Digit6)) yield return f;
        Check("6 goes to the saloon", views.Walking);
        var chairs = Object.FindAnyObjectByType<CabSeatUse>(); var chair = Object.FindObjectsByType<RotatingSeat>(FindObjectsSortMode.None).Where(s => s.GetComponentInChildren<Renderer>() != null).OrderBy(s => s.transform.position.sqrMagnitude).FirstOrDefault();
        Check("seats are found", chairs != null && chairs.Count > 0);
        if (chair != null && chairs != null)
        {
            Check("sitting down", chairs.Sit(chair) && views.Seated);
            float high = cam.transform.localPosition.y;
            Check($"the eye starts from standing ({high:F2})", views.Settling && high > 1.3f);
            foreach (var f in Wait(1.4)) yield return f;
            Check($"and settles into the seat ({cam.transform.localPosition.y:F2})", !views.Settling && Mathf.Abs(cam.transform.localPosition.y - 1.12f) < .01f);
            Debug.Log("ENTRYTEST   seated at " + cam.transform.localPosition.ToString("F2") + " looking " + cam.transform.localRotation.eulerAngles.y.ToString("F0"));
            foreach (var f in Tap(UnityEngine.InputSystem.Key.W)) yield return f; foreach (var f in Wait(1.0)) yield return f;
            Check("W stands up into the aisle", !views.Seated && Mathf.Abs(cam.transform.localPosition.x) < .2f);
            foreach (var f in Tap(UnityEngine.InputSystem.Key.Digit6)) yield return f;
        }
        var ears = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled);
        Check($"one ear is listening ({ears})", ears == 1);
        float z = cam.transform.localPosition.z;
        Hold(UnityEngine.InputSystem.Key.W); foreach (var f in Wait(1.0)) yield return f; Hold(); foreach (var f in Frames(3)) yield return f;
        Check($"W walks ({z:F2} -> {cam.transform.localPosition.z:F2})", cam.transform.localPosition.z > z + .3f);

        // fittings move over time and go with the hand
        var flap = Object.FindObjectsByType<CabFoldSeat>(FindObjectsSortMode.None).FirstOrDefault();
        if (flap != null)
        {
            float was = flap.OpenFraction; flap.Toggle(); foreach (var f in Frames(3)) yield return f;
            float mid = flap.OpenFraction; foreach (var f in Wait(1.5)) yield return f;
            Check($"the folding seat swings ({was:F2} -> {mid:F2} -> {flap.OpenFraction:F2})", Mathf.Abs(mid - was) < .9f && Mathf.Abs(flap.OpenFraction - (1f - was)) < .01f);
        }
        var bay = Object.FindObjectsByType<SaloonBinStow>(FindObjectsSortMode.None).FirstOrDefault(b => b.bags != null && b.bags.activeSelf && b.bags.transform.childCount > 0);
        Check("a bay with bags in it", bay != null);
        if (bay != null)
        {
            var rest = bay.bags.transform.localPosition;
            bay.Hand(.8f, true); var lifted = bay.bags.transform.localPosition; bay.Free(false); foreach (var f in Wait(1.2)) yield return f;
            Check("bags follow the hand and go back", lifted.y > rest.y + .02f && bay.bags.activeSelf && Vector3.Distance(bay.bags.transform.localPosition, rest) < .005f);
            bay.Toggle(); foreach (var f in Wait(.9)) yield return f; bool gone = !bay.bags.activeSelf;
            bay.Toggle(); foreach (var f in Wait(1.4)) yield return f;
            Check("taken down and put back", gone && bay.bags.activeSelf && Vector3.Distance(bay.bags.transform.localPosition, rest) < .005f);
        }
        var leaf = Object.FindObjectsByType<CabPassageDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d.isActiveAndEnabled && !d.WantsOpen);
        if (leaf != null)
        {
            leaf.Hand(1f, true); float pushed = leaf.OpenFraction; foreach (var f in Frames(3)) yield return f; bool stays = Mathf.Approximately(leaf.OpenFraction, pushed);
            leaf.Free(false); foreach (var f in Wait(1.0)) yield return f;
            Check($"a door goes with the push ({pushed:F2}) and falls shut", pushed > .5f && stays && leaf.OpenFraction < .01f);
        }
        var point = Object.FindObjectsByType<CabCrewCall>(FindObjectsSortMode.None).FirstOrDefault();
        Check("call points answer", point != null);
        if (point != null) { point.Ring(); foreach (var f in Wait(3.3)) yield return f; Check("the crew replies", point.Answered); foreach (var f in Wait(5)) yield return f; Check("and the call ends", !point.Calling); }
        Check($"fittings are heard ({CabFeel.Played})", CabFeel.Played > 4);

        // ---------------- saloon seats, blinds and what the crew brings
        for (double until = EditorApplication.timeSinceStartup + 12; EditorApplication.timeSinceStartup < until && CabCrewService.Busy;) { if (CabCrewService.Current.Asking) ChoiceCard.Dismiss(); yield return true; }
        bool crossed = AimInput.Crosshair; AimInput.Crosshair = false;
        hand = InputSystem.AddDevice<Mouse>("EntryMouse"); hand.MakeCurrent();
        System.IO.Directory.CreateDirectory("tools/ato_track/review/interact");
        var seats = Object.FindAnyObjectByType<SaloonSeatFittings>();
        int swivels = Object.FindObjectsByType<RotatingSeat>(FindObjectsSortMode.None).Count(s => s.GetComponentInChildren<MeshRenderer>() != null);   // the lobby copies keep empty ones
        Check($"seats are fitted ({seats?.Seats.Count} of {swivels}, trays {seats?.Seats.Count(s => s.tray != null)}, arms {seats?.Seats.Sum(s => s.arms.Count)}, blinds {seats?.Blinds.Count})",
              seats != null && seats.Fitted && swivels > 0 && seats.Seats.Count == swivels && seats.Seats.All(s => s.tray != null) && seats.Seats.Any(s => s.arms.Count > 0) && seats.Blinds.Count > 0);
        var car = motion.Vehicle;
        var mine = seats.Seats.OrderBy(s => Mathf.Abs(car.InverseTransformPoint(s.swivel.transform.position).z - 8.3f) + Mathf.Abs(car.InverseTransformPoint(s.swivel.transform.position).x + .6f)).First();
        var row = car.InverseTransformPoint(mine.swivel.transform.position);
        // standing behind the seat
        views.Show(5); foreach (var f in Frames(4)) yield return f;
        cam.transform.position = car.TransformPoint(new Vector3(row.x * .6f, 1.42f, row.z + .78f));
        var trayAct = Object.FindObjectsByType<HoloAction>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => a.name == "Holo_Action_Tray").First(a => (object)a.dial == mine.tray);
        Aim(cam, trayAct.transform); foreach (var f in Wait(.4)) yield return f; Aim(cam, trayAct.transform);
        Shot("tray_shut"); foreach (var f in Wait(.5)) yield return f;
        foreach (var f in Drag(cam, trayAct, () => mine.tray.Travel(cam) * 1.05f / Mathf.Max(.5f, Screen.height / 1080f))) yield return f;
        Debug.Log($"ENTRYTEST   tray after drag: level {mine.tray.Level} enabled {trayAct.enabled} holding {trayAct.Holding} dial same {(object)trayAct.dial == mine.tray} travel {mine.tray.Travel(cam).ToString("F0")}");
        foreach (var f in Wait(.6)) yield return f;
        var leafMesh = mine.leaf.GetComponentInChildren<MeshFilter>(); var laid = leafMesh.sharedMesh.vertices.Select(v => car.InverseTransformPoint(leafMesh.transform.TransformPoint(v))).ToArray();
        var lowered = new Vector3(laid.Average(v => v.x), laid.Average(v => v.y), laid.Average(v => v.z)); float thick = laid.Max(v => v.y) - laid.Min(v => v.y);
        Check($"the tray is dragged down and lies flat (level {mine.tray.Level}, middle {lowered.ToString("F2")}, height {thick:F3})", mine.tray.Level == 1f && Mathf.Abs(lowered.y - .68f) < .05f && thick < .06f);
        Aim(cam, mine.leaf); Shot("tray_open"); foreach (var f in Wait(.5)) yield return f;

        // the crew comes after a call and puts tea on it
        if (point != null) point.Ring();      // a fresh call: the earlier one was answered before the seats were tried
        Check("someone comes to ask", point != null);
        for (int i = 0; i < 700 && !ChoiceCard.Open; i++) { foreach (var f in Wait(.02)) yield return f; }
        Check("the crew asks what is wanted", ChoiceCard.Open && CabCrewService.Current != null && CabCrewService.Current.Asking);
        Shot("crew_ask"); foreach (var f in Wait(.5)) yield return f;
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Digit1)) yield return f; foreach (var f in Wait(2.6)) yield return f;
        var cup = Object.FindAnyObjectByType<CrewCup>();
        Check($"tea stands on the tray, and the number key did not change the view (view {views.Current})", cup != null && mine.tray.load == cup.transform && views.Current == 5 && Vector3.Distance(cup.transform.position, mine.tray.pivot.position) < .35f);
        Aim(cam, mine.leaf); Shot("tea"); foreach (var f in Wait(.5)) yield return f;
        if (cup != null) { cup.Drink(); foreach (var f in Wait(1.3)) yield return f; Check("drunk and gone", Object.FindAnyObjectByType<CrewCup>() == null && mine.tray.load == null); }
        foreach (var f in Wait(2.0)) yield return f;
        mine.tray.Set(0f); foreach (var f in Wait(.8)) yield return f;
        var cushion = seats.Seats.First(s => s != mine && s.cushion != null && Vector3.Distance(s.swivel.transform.position, mine.swivel.transform.position) < 1.3f).cushion;
        var blanket = CrewBlanket.Lay(cushion); cam.transform.position = car.TransformPoint(new Vector3(0f, 1.42f, car.InverseTransformPoint(cushion.bounds.center).z - .5f)); Aim(cam, blanket.transform);
        Shot("blanket"); foreach (var f in Wait(.6)) yield return f; Object.Destroy(blanket);

        // sitting: armrest, recline and blind from the window seat's row
        var sitter = Object.FindAnyObjectByType<CabSeatUse>();
        var aisleSeat = mine.arms.Count > 0 ? mine : seats.Seats.First(s => s.arms.Count > 0);
        sitter.Sit(aisleSeat.swivel); foreach (var f in Wait(1.4)) yield return f;
        var armAct = Object.FindObjectsByType<HoloAction>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => a.name == "Holo_Action_Armrest").First(a => aisleSeat.arms.Contains(a.dial as SeatHinge));
        var arm = (SeatHinge)armAct.dial; Aim(cam, armAct.transform); foreach (var f in Wait(.3)) yield return f; Aim(cam, armAct.transform);
        foreach (var f in Drag(cam, armAct, () => arm.Travel(cam) * 1.05f)) yield return f;
        var armPart = arm.pivot.GetComponentInChildren<Renderer>();
        Check($"the armrest lifts (level {arm.Level}, top {car.InverseTransformPoint(armPart.bounds.max).y:F2})", arm.Level == 1f && Mathf.Max(car.InverseTransformPoint(armPart.bounds.max).y, car.InverseTransformPoint(armPart.bounds.min).y) > .95f);
        Shot("armrest"); foreach (var f in Wait(.5)) yield return f; arm.Set(0f);
        var recline = Object.FindObjectsByType<HoloAction>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => a.name == "Holo_Action_Recline").First(a => (object)a.dial == aisleSeat.back);
        Aim(cam, recline.transform); foreach (var f in Wait(.3)) yield return f; Aim(cam, recline.transform);
        float eyeZ = car.InverseTransformPoint(cam.transform.position).z;
        foreach (var f in Drag(cam, recline, () => Vector2.down * 240f)) yield return f;
        float went = car.InverseTransformPoint(cam.transform.position).z - eyeZ;
        Check($"the back reclines and takes the sitter along (level {aisleSeat.back.Level:F2}, eye {went:F3})", aisleSeat.back.Level > .9f && went > .08f);
        aisleSeat.back.Set(0f); foreach (var f in Wait(1.0)) yield return f;
        var window = seats.Seats.Where(s => Mathf.Abs(car.InverseTransformPoint(s.swivel.transform.position).x) > .83f).OrderBy(s => (s.swivel.transform.position - mine.swivel.transform.position).sqrMagnitude).First();
        sitter.Sit(window.swivel); foreach (var f in Wait(1.4)) yield return f;
        var blindAct = Object.FindObjectsByType<HoloAction>(FindObjectsSortMode.None).Where(a => a.name == "Holo_Action_Blind").OrderBy(a => (a.transform.position - cam.transform.position).sqrMagnitude).First();
        var blind = (SaloonBlind)blindAct.dial; Aim(cam, blindAct.transform); foreach (var f in Wait(.3)) yield return f; Aim(cam, blindAct.transform);
        foreach (var f in Drag(cam, blindAct, () => Vector2.ClampMagnitude(blind.Travel(cam), 420f) * .6f)) yield return f;
        Check($"the blind comes down as far as it is drawn ({blind.Level:F2}, {Vector3.Distance(cam.transform.position, blind.Grip):F2} m)", blind.Level > .3f && blind.Level < .85f && Mathf.Abs(blind.Shown - blind.Level) < .02f);
        cam.transform.rotation = Quaternion.LookRotation(car.TransformDirection(new Vector3(Mathf.Sign(row.x) * 1f, .1f, .25f)), car.up);
        Shot("blind"); foreach (var f in Wait(.6)) yield return f; blind.Set(0f);

        // ---------------- a seat is sat in by drawing down on it with the mouse, not by a click
        views.Show(5); foreach (var f in Wait(.5)) yield return f;
        {
            var pad = mine.cushion; var spot = car.InverseTransformPoint(pad.bounds.center);
            cam.transform.position = car.TransformPoint(new Vector3(0f, 1.42f, spot.z - .35f));
            Vector2 at = default;
            for (int i = 0; i < 3; i++) { Aim(cam, pad.transform); cam.transform.rotation = Quaternion.LookRotation(pad.bounds.center - cam.transform.position, car.up); at = cam.WorldToScreenPoint(pad.bounds.center); Point(at, false); foreach (var f in Wait(.35)) yield return f; }
            float k = Mathf.Max(.5f, Screen.height / 1080f);
            Point(at, true); foreach (var f in Frames(4)) yield return f;
            Point(at, false); foreach (var f in Wait(.4)) yield return f;
            Check($"a click alone does not sit one down (seated {views.Seated})", !views.Seated);
            Point(at, true); foreach (var f in Frames(4)) yield return f;
            Debug.Log($"ENTRYTEST   seat pressed: {Object.FindAnyObjectByType<CabSeatUse>().Aim} focusing {HoloAction.Focusing} walking {views.Walking} suspended {RailwayRenaissance.Cab.AimInput.Suspended} at {at} screen {Screen.width}x{Screen.height} eye {cam.transform.localPosition.ToString("F2")}");
            for (int i = 1; i <= 8; i++) { Point(at + Vector2.down * (200f * k * i / 8f), true); foreach (var f in Frames(2)) yield return f; }
            Point(at + Vector2.down * 200f * k, false); foreach (var f in Wait(1.0)) yield return f;
            Check($"drawing down on a seat sits in it (seated {views.Seated}, focusing {HoloAction.Focusing})", views.Seated);
        }

        // ---------------- the desk: horn and wipers
        views.Show(0); foreach (var f in Wait(.5)) yield return f;
        var horn = Object.FindObjectsByType<CabHorn>(FindObjectsSortMode.None).OrderBy(h => (h.Button.transform.position - cam.transform.position).sqrMagnitude).FirstOrDefault();
        Check($"both desks have horn and wipers ({Object.FindObjectsByType<CabHorn>(FindObjectsSortMode.None).Length})", Object.FindObjectsByType<CabHorn>(FindObjectsSortMode.None).Length == 2 && horn != null);
        if (horn != null)
        {
            var look = cam.transform.rotation; Shot("desk"); foreach (var f in Wait(.5)) yield return f;
            bool blew = false; Aim(cam, horn.Button.transform);
            foreach (var f in Drag(cam, horn.Button, null, () => blew = horn.Sounding, .6)) yield return f;
            Check($"the desk button sounds while held and stops after ({blew}, {horn.Sounding})", blew && !horn.Sounding);
            blew = false; Aim(cam, horn.Cord.transform);
            foreach (var f in Drag(cam, horn.Cord, () => Vector2.down * 190f, () => { blew = horn.Sounding; Shot("cord"); }, .6)) yield return f;
            Check($"so does pulling the cord ({blew})", blew && !horn.Sounding);
            var wiper = horn.GetComponent<CabWiper>(); Aim(cam, wiper.Control.transform); Shot("knob"); foreach (var f in Wait(.5)) yield return f;
            foreach (var f in Drag(cam, wiper.Control, () => Vector2.right * 240f)) yield return f;
            float swung = 0f; for (int i = 0; i < 60; i++) { swung = Mathf.Max(swung, wiper.Angle); foreach (var f in Wait(.02)) yield return f; }
            cam.transform.rotation = look; Shot("wiping"); foreach (var f in Wait(.3)) yield return f;
            Check($"the knob sets the wipers going (mode {wiper.Mode}, sweep {swung:F0})", wiper.Mode == 2 && swung > 30f);
            wiper.Turn(0f); wiper.Settle(); foreach (var f in Wait(1.6)) yield return f;
            Check($"off, they park ({wiper.Angle:F1})", wiper.Mode == 0 && Mathf.Abs(wiper.Angle) < .1f);
        }
        InputSystem.RemoveDevice(hand); AimInput.Crosshair = crossed; views.Show(5); foreach (var f in Frames(4)) yield return f;

        // the fittings that are worked by hand
        var fitted = Object.FindAnyObjectByType<CabHandFittings>();
        Check("the hand fittings are fitted", fitted != null && fitted.Fitted);
        var actions = Object.FindObjectsByType<HoloAction>(FindObjectsSortMode.None);
        var doors = Object.FindObjectsByType<CabPassageDoor>(FindObjectsSortMode.None).Where(d => d.GetComponentsInChildren<Renderer>().Length > 0).ToArray();
        foreach (var d in doors) Debug.Log($"ENTRYTEST   door {d.name} prompts {string.Join("/", Object.FindObjectsByType<HoloAction>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => a.door == d).Select(a => a.name + ":" + a.enabled + ":" + a.gameObject.activeInHierarchy))} worked {d.GetComponent<CabWorkedByHand>() != null}");
        Check($"every partition door has its handle prompt ({doors.Length})", doors.Length > 0 && doors.All(d => actions.Count(a => a.enabled && a.door == d) == 1 && d.GetComponent<CabWorkedByHand>() != null));
        Check($"entry doors have handle prompts ({actions.Count(a => a.name == "Holo_Action_Entry_Hand")})", actions.Any(a => a.name == "Holo_Action_Entry_Hand"));
        Check("key and starter prompts", actions.Any(a => a.name == "Holo_Action_Key") && actions.Any(a => a.name == "Holo_Action_Start"));
        Check("taps, washroom doors and flushes are gestures", actions.Where(a => a.word == "水龙头").All(a => a.dial != null) && actions.Where(a => a.word == "洗手间门").All(a => a.dial != null) && actions.Where(a => a.word == "冲水").All(a => a.fireOnRelease));
        var tapAct = actions.Where(a => a.word == "水龙头").OrderBy(a => motion.Vehicle.InverseTransformPoint(a.transform.position).z).FirstOrDefault();
        if (tapAct != null)
        {
            // a real drag with a mouse: half way up leaves the water running at half
            var tap = (ToiletTap)tapAct.dial; tap.Snap(false);
            var mouse = InputSystem.AddDevice<Mouse>("EntryMouse"); mouse.MakeCurrent();
            bool crosshair = AimInput.Crosshair; AimInput.Crosshair = false;
            cam.transform.position = tapAct.transform.position + motion.Vehicle.TransformDirection(new Vector3(-.15f, .12f, .62f)); cam.transform.rotation = Quaternion.LookRotation(tapAct.transform.position - cam.transform.position, Vector3.up);
            void Point(Vector2 at, bool pressed) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, pressed)); }
            Vector2 at0 = cam.WorldToScreenPoint(tapAct.transform.position); float k = Mathf.Max(.5f, Screen.height / 1080f);
            Point(at0, false); foreach (var f in Wait(.5)) yield return f;
            at0 = cam.WorldToScreenPoint(tapAct.transform.position); Point(at0, false); foreach (var f in Wait(.5)) yield return f;
            Debug.Log($"ENTRYTEST   tap prompt at {at0} screen {Screen.width}x{Screen.height} pointer {AimInput.Position} eye {Vector3.Distance(cam.transform.position, tapAct.transform.position):F2} focusing {HoloAction.Focusing} suspended {AimInput.Suspended} mouse view {AtoCameraViews.AsMouse} blocked {Blocker(cam, tapAct.transform)}");
            Point(at0, true); foreach (var f in Frames(4)) yield return f;
            Point(at0 + Vector2.up * 95f * k, true); foreach (var f in Frames(6)) yield return f;
            float half = tap.Opening; bool holding = tapAct.Holding;
            Point(at0 + Vector2.up * 95f * k, false); foreach (var f in Wait(.5)) yield return f;
            Check($"dragging the tap half way leaves it half open ({holding}, {half:F2} then {tap.Opening:F2})", half > .3f && half < .75f && Mathf.Abs(tap.Opening - half) < .02f);
            tap.Snap(false); AimInput.Crosshair = crosshair; InputSystem.RemoveDevice(mouse); views.Show(5); foreach (var f in Frames(4)) yield return f;
        }

        if (tapAct != null)
        {
            var tap = (ToiletTap)tapAct.dial; var wash = Object.FindObjectsByType<ToiletHandwash>(FindObjectsSortMode.None).FirstOrDefault(w => w.tap == tap);
            Check($"each washroom has its washing sequence ({Object.FindObjectsByType<ToiletHandwash>(FindObjectsSortMode.None).Length})", wash != null);
            if (wash != null)
            {
                hand = InputSystem.AddDevice<Mouse>("EntryMouse2"); bool was = AimInput.Crosshair; AimInput.Crosshair = false;
                tap.Snap(false); cam.transform.position = tapAct.transform.position + motion.Vehicle.TransformDirection(new Vector3(-.15f, .35f, .55f)); Aim(cam, tapAct.transform);
                wash.soap.Squeeze(); foreach (var f in Wait(.5)) yield return f;
                Check($"soap starts it ({wash.Now})", wash.Now == ToiletHandwash.Stage.Rub && wash.Rubbing != null);
                if (wash.Rubbing != null)
                {
                    var rub = wash.Rubbing; Aim(cam, rub.transform); Shot("rub");
                    foreach (var f in Circle(cam, rub, -1f)) yield return f;
                    if (rub != null) foreach (var f in Circle(cam, rub, 1f)) yield return f;
                    Check($"two circles of rubbing ({wash.Now})", wash.Now == ToiletHandwash.Stage.Rinse);
                }
                tap.Turn(1f); foreach (var f in Wait(3.2)) yield return f;
                Check($"rinsing under the tap ({wash.Now})", wash.Now == ToiletHandwash.Stage.ShutOff);
                tap.Turn(0f); foreach (var f in Wait(.3)) yield return f;
                Check("shutting it off finishes", wash.Washed == 1 && InteractRecord.Has("washroom.hands"));
                Shot("washed"); foreach (var f in Wait(.5)) yield return f;
                AimInput.Crosshair = was; InputSystem.RemoveDevice(hand); views.Show(5); foreach (var f in Frames(4)) yield return f;
            }
        }

        // C changes over to the mouse and back, and the one left behind stays put
        var cards = Object.FindAnyObjectByType<CabCharacterSwitch>();
        Check("a card for each character", cards != null && cards.Cards == CrewRoster.All.Length);
        var stood = cam.transform.localPosition;
        foreach (var f in Tap(UnityEngine.InputSystem.Key.C)) yield return f; foreach (var f in Wait(.9)) yield return f;
        Check("C becomes the mouse", AtoCameraViews.AsMouse);
        var life = Object.FindAnyObjectByType<MouseLife>();
        Check($"food lies by the nests ({life?.Crumbs.Count})", life != null && life.Crumbs.Count >= 2);
        if (life != null && life.Crumbs.Count >= 2)
        {
            var home = cam.transform.position; var one = life.Crumbs[0];
            cam.transform.position = one.transform.position + motion.Vehicle.TransformDirection(new Vector3(.04f, .1f, .17f)); Aim(cam, one.transform);
            foreach (var f in Wait(.5)) yield return f; Shot("crumb"); foreach (var f in Wait(.5)) yield return f;
            one.Click(0); one.Click(0); one.Click(0); foreach (var f in Frames(3)) yield return f;
            Check("three bites and it is eaten", one.Gone);
            var two = life.Crumbs[1]; two.Click(1); foreach (var f in Wait(.4)) yield return f; bool carried = two.Carried;
            cam.transform.position = two.straw + motion.Vehicle.up * .08f; foreach (var f in Wait(.4)) yield return f;
            Check($"carried home and stored ({carried}, {life.Hidden})", carried && two.Gone && life.Hidden == 1);
            var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
            if (lamps != null)
            {
                cam.transform.position = home; foreach (var electrics in Object.FindObjectsByType<CabSimulationDriver>(FindObjectsSortMode.None)) electrics.enabled = false;      // the simulated electrics would take the supply away again
                for (int c = 0; c < 4; c++) lamps.SetCarLights(c, true); lamps.SetSupply(true, true); lamps.SetCabCeiling(false); Debug.Log($"ENTRYTEST   lighting rigs {Object.FindObjectsByType<CabInteriorLighting>(FindObjectsSortMode.None).Length}"); foreach (var f in Wait(.6)) yield return f; int before = life.Flinches; Debug.Log($"ENTRYTEST   dark light {life.Lamplight:F2}");
                lamps.SetCabCeiling(true); foreach (var f in Wait(.25)) yield return f; Shot("flinch"); foreach (var f in Wait(1.6)) yield return f;
                Debug.Log($"ENTRYTEST   flinch {before} -> {life.Flinches} light {life.Lamplight:F2} as mouse {AtoCameraViews.AsMouse} eye {cam.transform.localPosition.ToString("F2")}");
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.type != LightType.Directional && (l.transform.position - cam.transform.position).sqrMagnitude < 16f)) Debug.Log($"ENTRYTEST   lamp {l.name} on {l.isActiveAndEnabled} {l.intensity:F3} at {Vector3.Distance(l.transform.position, cam.transform.position):F1}");
                Debug.Log($"ENTRYTEST   ceiling {lamps.CabCeilingOn} rig enabled {lamps.isActiveAndEnabled}");
                var fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var all = (CabInteriorLighting.Fixture[])typeof(CabInteriorLighting).GetField("fixtures", fields).GetValue(lamps);
                foreach (var x in all.Where(x => x.circuit == InteriorLightCircuit.CabCeiling)) Debug.Log($"ENTRYTEST   fixture car {x.car} {(x.light != null ? x.light.name + " on " + x.light.isActiveAndEnabled + " " + x.light.intensity.ToString("F3") + " at " + Vector3.Distance(x.light.transform.position, cam.transform.position).ToString("F1") : "no light")} base {x.intensity} main {typeof(CabInteriorLighting).GetField("mainPower", fields).GetValue(lamps)} gain {typeof(CabInteriorLighting).GetField("lampGain", fields)?.GetValue(lamps)}");
                Check("a lamp coming on makes it screw up its eyes", life.Flinches > before);
            }
            cam.transform.position = home;
        }
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crew_mouse.png")); foreach (var f in Wait(.6)) yield return f;
        foreach (var f in Tap(UnityEngine.InputSystem.Key.C)) yield return f; foreach (var f in Wait(.9)) yield return f;
        Check($"C again is the crew member where they stood ({cam.transform.localPosition.ToString("F2")})", !AtoCameraViews.AsMouse && Vector3.Distance(cam.transform.localPosition, stood) < .02f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crew_human.png")); foreach (var f in Wait(.6)) yield return f;

        // shut whatever is up before trying the menu
        for (int i = 0; i < 4 && AimInput.Suspended; i++) { foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f; foreach (var f in Wait(.4)) yield return f; Debug.Log("ENTRYTEST   closing a page, paused " + launcher.Paused); }
        Check("nothing else is open, and shutting a page did not open the menu", !AimInput.Suspended && !launcher.Paused);
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f;
        Check("Esc pauses", launcher.Paused && Time.timeScale == 0f);
        z = cam.transform.localPosition.z;
        Hold(UnityEngine.InputSystem.Key.W); foreach (var f in Wait(.6)) yield return f; Hold(); foreach (var f in Frames(3)) yield return f;
        Check("no walking under the menu", Mathf.Abs(cam.transform.localPosition.z - z) < .01f);
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f;
        Check("Esc again goes on", !launcher.Paused && Time.timeScale == 1f);

        var hud = AtoHud.Instance;
        if (hud != null && hud.Badge != null)
        {
            hud.Badge.OpenEditor(); foreach (var f in Wait(.6)) yield return f;
            foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f; foreach (var f in Wait(.4)) yield return f;
            Check("Esc shuts the badge window without opening the menu", !launcher.Paused && !InteractPanel.ModalShown);
        }
        foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f;
        foreach (var f in Tap(UnityEngine.InputSystem.Key.F10)) yield return f;
        for (int i = 0; i < 600 && !closed; i++) yield return true;
        Check("F10 returns from the menu, time running again", closed && Time.timeScale == 1f && !SceneManager.GetSceneByName(AtoLineLauncher.SceneName).isLoaded);
        InputSystem.RemoveDevice(keyboard); settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = routing;
    }
}

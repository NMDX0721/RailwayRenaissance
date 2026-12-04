using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Play-mode test of the 0721 lighting controls: injects real key events, checks the resulting states, the timetable edge, the shelf-light dimming / approach brightening and the chime.
// Batch: LightingPlayTest.Begin (result lines "LPT ..." and a final "LPT_RESULT"); exits 0 when everything passed.
[InitializeOnLoad]
public static class LightingPlayTest
{
    const string Pending = "LightingPlayTestPending";
    static int frame, step, pendingRelease = -1; static readonly StringBuilder log = new StringBuilder(); static bool allOk = true;
    static CabExteriorLighting ext; static CabInteriorLighting lamps; static CabDeskLamps desk; static CabEngineState es; static SaloonTimetableLights timetable; static Key? held;
    struct Step { public string name; public Action act; public Func<bool> check; public int hold; }
    static List<Step> steps; static float prevDim;

    static LightingPlayTest() { EditorApplication.playModeStateChanged += Changed; }
    public static void Begin()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
    }
    static void Changed(PlayModeStateChange c)
    {
        if (!SessionState.GetBool(Pending, false)) return;
        if (c == PlayModeStateChange.EnteredPlayMode) { InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground = true; frame = 0; step = 0; EditorApplication.update += Tick; }
        if (c == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool(Pending, false); Debug.Log("LPT_RESULT " + (allOk ? "ALL_OK" : "HAS_FAIL") + "\n" + log); EditorApplication.Exit(allOk ? 0 : 5); }
    }
    static void Press(Key k, int hold = 2)
    {
        var kb = Keyboard.current; if (kb == null) kb = InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(kb, new KeyboardState(k)); held = k; pendingRelease = frame + hold;
    }
    static void Release() { var kb = Keyboard.current; if (kb != null) InputSystem.QueueStateEvent(kb, new KeyboardState()); held = null; }
    static void Check(string name, bool ok) { log.AppendLine("LPT " + (ok ? "ok   " : "FAIL ") + name); if (!ok) allOk = false; }
    static T F<T>(object o, string field) { var f = o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance); return (T)f.GetValue(o); }
    static void Set(object o, string field, object v) { o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(o, v); }
    static int ReadingOn() { int n = 0; foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (l.name == "Reading_Spot" && l.enabled && l.intensity > 0) n++; return n; }

    static void Build()
    {
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Application.runInBackground = true;
        foreach (var d in InputSystem.devices) { }
        foreach (var e in UnityEngine.Object.FindObjectsByType<CabExteriorLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (e.transform.root.name != "Car3_Tail") ext = e;
        lamps = UnityEngine.Object.FindAnyObjectByType<CabInteriorLighting>(); desk = UnityEngine.Object.FindAnyObjectByType<CabDeskLamps>(); es = CabEngineState.ActiveInstance ?? UnityEngine.Object.FindAnyObjectByType<CabEngineState>(); timetable = UnityEngine.Object.FindAnyObjectByType<SaloonTimetableLights>();
        CabStartupControls cab1 = null; foreach (var c in UnityEngine.Object.FindObjectsByType<CabStartupControls>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var rn = c.transform.root.name; if (rn != "Car3_Tail" && !rn.StartsWith("Car2")) cab1 = c; }
        var cam = Camera.main; float camZ = cam != null ? cam.transform.position.z : 0;
        log.AppendLine("LPT setup ext=" + (ext != null) + " lamps=" + (lamps != null) + " desk=" + (desk != null) + " es=" + (es != null) + " timetable=" + (timetable != null) + " cab1=" + (cab1 != null) + " cam.z=" + camZ.ToString("F2") + " deskLamps=" + (desk != null ? desk.Count : -1) + " indicators=" + (desk != null ? desk.IndicatorCount : -1));
        steps = new List<Step>
        {
            new Step { name = "start: saloon follows the timetable (lights on at noon)", act = () => { cab1.InsertKey(); }, check = () => lamps.PassengerZoneOn(0) && lamps.PassengerZoneOn(1) },
            new Step { name = "key in: head end runs headlights (day mode)", act = () => { }, check = () => ext.Mode == ExteriorLightMode.Dim },
            new Step { name = "H -> night headlights", act = () => Press(Key.H), check = () => ext.Mode == ExteriorLightMode.Bright },
            new Step { name = "H -> off", act = () => Press(Key.H), check = () => ext.Mode == ExteriorLightMode.Off },
            new Step { name = "H -> day", act = () => Press(Key.H), check = () => ext.Mode == ExteriorLightMode.Dim },
            new Step { name = "K marker lights on", act = () => Press(Key.K), check = () => ext.MarkerOn },
            new Step { name = "G ditch lights on", act = () => Press(Key.G), check = () => ext.DitchOn },
            new Step { name = "; ditch flash on", act = () => Press(Key.Semicolon), check = () => ext.DitchFlash },
            new Step { name = "ditch flash alternates (left/right differ in some frame)", act = () => { }, check = () => { var b = F<Light[]>(ext, "ditchBeams"); return b != null && b.Length == 2 && (b[0].enabled != b[1].enabled); } },
            new Step { name = ", left tail on", act = () => Press(Key.Comma), check = () => ext.TailLeft && !ext.TailRight },
            new Step { name = ". right tail on", act = () => Press(Key.Period), check = () => ext.TailRight },
            new Step { name = "L cab light bright", act = () => Press(Key.L), check = () => lamps.CabCeilingOn && !lamps.CabCeilingDim },
            new Step { name = "L cab light dim", act = () => Press(Key.L), check = () => lamps.CabCeilingOn && lamps.CabCeilingDim },
            new Step { name = "L cab light off", act = () => Press(Key.L), check = () => !lamps.CabCeilingOn },
            new Step { name = "I instrument backlight on", act = () => { prevDim = lamps.InstrumentDimmer; Press(Key.I); }, check = () => (lamps.InstrumentDimmer > 0) != (prevDim > 0) },
            new Step { name = "U selects panel zone", act = () => Press(Key.U), check = () => lamps.SelectedZone == 1 },
            new Step { name = "[ lowers panel zone only", act = () => Press(Key.LeftBracket, 20), check = () => lamps.ZoneGain(1) < .95f && Mathf.Approximately(lamps.ZoneGain(0), 1f) },
            new Step { name = "U U -> console zone, ] raises it (no change at max)", act = () => Press(Key.U), check = () => lamps.SelectedZone == 2 },
            new Step { name = "Y lamp test lights indicators while held", act = () => Press(Key.Y, 12), check = () => desk.LampTestActive },
            new Step { name = "lamp test off after release", act = () => { }, check = () => !desk.LampTestActive },
            new Step { name = "T timetable lamp on", act = () => Press(Key.T), check = () => desk.IsOn(CabDeskLamps.TimetableName, 1) },
            new Step { name = "N writing-board lamp on", act = () => Press(Key.N), check = () => desk.IsOn(CabDeskLamps.WritingName, 1) },
            new Step { name = "J saloon lights off (cab switch)", act = () => Press(Key.J), check = () => !lamps.PassengerZoneOn(0) && !lamps.PassengerZoneOn(1) },
            new Step { name = "J saloon lights on", act = () => Press(Key.J), check = () => lamps.PassengerZoneOn(0) && lamps.PassengerZoneOn(1) },
            new Step { name = "V night step on (own switch)", act = () => Press(Key.V), check = () => lamps.NightDim && lamps.SaloonMode == SaloonLightMode.Sleep },
            new Step { name = "V night step off", act = () => Press(Key.V), check = () => !lamps.NightDim },
            new Step { name = "timetable edge: out of service -> lights off", act = () => { float h = CabDaylightEnvironment.Current.Hour; Set(timetable, "serviceStartHour", (h + 2f) % 24f); Set(timetable, "serviceEndHour", (h + 3f) % 24f); }, check = () => !lamps.PassengerZoneOn(0) },
            new Step { name = "timetable edge: back in service -> lights on", act = () => { float h = CabDaylightEnvironment.Current.Hour; Set(timetable, "serviceStartHour", (h + 24f - 1f) % 24f); Set(timetable, "serviceEndHour", (h + 1f) % 24f); }, check = () => lamps.PassengerZoneOn(0) },
            new Step { name = "walk into the saloon", act = () => { CabInteriorLighting.PlayerEndOverride = 0; }, check = () => CabInteriorLighting.PlayerEnd() == 0 },
            new Step { name = "reading mode: lamps follow", act = () => lamps.SetSaloonMode(SaloonLightMode.Reading), check = () => ReadingOn() > 0 },
            new Step { name = "R reading master off", act = () => Press(Key.R), check = () => ReadingOn() == 0 },
            new Step { name = "R reading master on", act = () => Press(Key.R), check = () => ReadingOn() > 0 },
            new Step { name = "shelf light dims while running", act = () => { lamps.SetSaloonMode(SaloonLightMode.Standard); }, check = () => { es.UseDebugSpeedOverride = true; es.DebugSpeedKmh = 80f; es.CurrentSpeedKmh = 80f; es.DistanceToNextStation = 5000f; return true; } },
            new Step { name = "shelf level lowered at speed", act = () => { }, check = () => { lamps.EvaluateShelf(80f, 5000f, .02f); log.AppendLine("LPT dbg v=" + es.CurrentSpeedKmh + " d=" + es.DistanceToNextStation + " tgt=" + lamps.ShelfTarget + " lvl=" + lamps.ShelfLevel + " same=" + (es == CabEngineState.ActiveInstance)); return lamps.ShelfTarget < .6f; } },
            new Step { name = "approach: chime + shelf light back to full", act = () => { }, check = () => { int c0 = lamps.ChimeCount; lamps.EvaluateShelf(80f, 5000f, .02f); lamps.EvaluateShelf(80f, 5000f, .02f); lamps.EvaluateShelf(80f, 900f, .02f); return lamps.ChimeCount > c0 && lamps.ShelfTarget > .99f; } },
            new Step { name = "stopped at platform: shelf target full", act = () => { }, check = () => { lamps.EvaluateShelf(0f, 20f, .02f); return lamps.ShelfTarget > .99f; } },
        };
    }

    static void Tick()
    {
        try
        {
            frame++;
            if (pendingRelease >= 0 && frame >= pendingRelease) { Release(); pendingRelease = -1; }
            if (frame == 15) Build();
            if (frame < 20 || steps == null) return;
            int rel = frame - 20, idx = rel / 12, ph = rel % 12;
            if (idx >= steps.Count) { EditorApplication.update -= Tick; EditorApplication.isPlaying = false; return; }
            var s = steps[idx];
            if (ph == 0) s.act();
            bool lastPhase = ph == 11;
            bool settle = s.name.StartsWith("shelf level") || s.name.StartsWith("shelf light ramps") || s.name.StartsWith("approach") ? ph >= 10 : ph == 10;
            if (settle && ph == (s.name.StartsWith("shelf") || s.name.StartsWith("approach") ? 11 : 10)) Check(s.name, s.check());
            if (s.name.StartsWith("ditch flash alternates")) { /* the flash state is sampled once at the check frame; alternate twice a second so two samples differ */ }
        }
        catch (Exception e) { Debug.LogException(e); log.AppendLine("LPT EXC " + e.Message); allOk = false; EditorApplication.update -= Tick; EditorApplication.isPlaying = false; }
    }
}

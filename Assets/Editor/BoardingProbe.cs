using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RailwayRenaissance.Cab;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Temporary: climbs down and up through a side door in play (shots part way), then drives the mouse about and counts the frames it
// spends inside something. Nothing is saved.
// Batch, WITHOUT -quit: -executeMethod BoardingProbe.Run
[InitializeOnLoad]
public static class BoardingProbe
{
    const string Key = "BoardingProbe.Pending", Shots = "tools/ato_track/review/boarding/";
    static IEnumerator<bool> script; static double deadline; static int last; static Keyboard keyboard;

    static BoardingProbe() { if (SessionState.GetBool(Key, false)) Start(); }
    static bool onlyGangway { get => SessionState.GetBool(Key + ".Gangway", false); set => SessionState.SetBool(Key + ".Gangway", value); }
    public static void RunGangway() { onlyGangway = true; Run(); }
    public static void Run() { SessionState.SetBool(Key, true); EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); Start(); EditorApplication.isPlaying = true; }
    static void Start() { script = null; deadline = EditorApplication.timeSinceStartup + 500; EditorApplication.update -= Tick; EditorApplication.update += Tick; }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("probe timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount == last || Time.frameCount < 10) return;
            last = Time.frameCount;
            script ??= Script();
            if (!script.MoveNext()) { Log("finished"); Finish(0); }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Time.timeScale = 1f; EditorApplication.isPlaying = false; EditorApplication.Exit(code); }
    static void Log(string text) => Debug.Log("BOARD " + text);
    static IEnumerable<bool> Wait(double seconds) { double end = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < end) yield return true; }
    static void Hold(params Key[] held) { keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(held)); }
    static IEnumerable<bool> Tap(Key key) { Hold(key); foreach (var f in Wait(.12)) yield return f; Hold(); foreach (var f in Wait(.25)) yield return f; }
    // no game view in batch mode: the camera is drawn straight to a file (the screen-space panels are not in the picture)
    static IEnumerable<bool> Shot(string name) { AtoLightReview.Shoot(Camera.main, Shots + name + ".png"); yield return true; }

    static IEnumerator<bool> Script()
    {
        System.IO.Directory.CreateDirectory(Shots);
        var settings = InputSystem.settings;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>("ProbeKeyboard"); keyboard.MakeCurrent();
        AtoLineLauncher.Open(() => { });
        for (int i = 0; i < 600 && !AtoLineLauncher.Running; i++) yield return true;
        foreach (var f in Wait(2)) yield return f;
        var launcher = Object.FindAnyObjectByType<AtoLineLauncher>(); var views = Object.FindAnyObjectByType<AtoCameraViews>(); var motion = Object.FindAnyObjectByType<CabRailMotion>(); var cam = Camera.main;
        for (int i = 0; i < 4 && AimInput.Suspended; i++) { foreach (var f in Tap(UnityEngine.InputSystem.Key.Escape)) yield return f; if (launcher.Paused) launcher.Resume(); }
        void Noon()
        {
            Object.FindAnyObjectByType<CabDaylightEnvironment>()?.SetHour(12f);
            var sky = Object.FindAnyObjectByType<CorridorAtmosphereController>(); if (sky != null) { sky.AutoAdvance = false; sky.SetHour(12f); }
        }
        Noon();
        var bridge = Object.FindAnyObjectByType<WufengCorridorTrainBridge>(); var car = motion.Vehicle;
        const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;
        var down = typeof(WufengCorridorTrainBridge).GetMethod("ClimbDown", Own); var up = typeof(WufengCorridorTrainBridge).GetMethod("ClimbUp", Own);
        var feetField = typeof(WufengCorridorTrainBridge).GetField("avatarFeetPos", Own);
        views.Show(5); foreach (var f in Wait(.5)) yield return f;
        var doors = Object.FindObjectsByType<CabSideDoor>(FindObjectsSortMode.None).OrderBy(d => car.InverseTransformPoint(CorridorBoarding.Doorway(d)).z).ThenBy(d => car.InverseTransformPoint(CorridorBoarding.Doorway(d)).x).ToArray();
        foreach (var d in doors) Log($"door {d.name} at {car.InverseTransformPoint(CorridorBoarding.Doorway(d)).ToString("F2")} open {d.OpenFraction:F2}");
        if (onlyGangway && System.Environment.GetEnvironmentVariable("DRIVE_SCAN") == "info")
        {
            
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name.StartsWith("Car") || go.transform == motion.Vehicle.root)
                    Log($"INFO root {go.name} active {go.activeInHierarchy} follower {go.GetComponent<CabConsistFollower>() != null && go.GetComponent<CabConsistFollower>().enabled} at {motion.Vehicle.InverseTransformPoint(go.transform.position):F2}");
            foreach (Transform kid in motion.Vehicle.Cast<Transform>().Concat(Object.FindObjectsByType<CabConsistFollower>(FindObjectsSortMode.None).SelectMany(f => f.transform.Cast<Transform>())))
            {
                var rs = kid.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled).ToArray(); if (rs.Length == 0) continue;
                var u = rs[0].bounds; foreach (var r in rs) u.Encapsulate(r.bounds);
                var l = motion.Vehicle.InverseTransformPoint(u.center);
                if (rs.Length > 60 || u.size.x > 3.4f || u.size.y > 4.5f || u.size.z > 8f) Log($"INFO kid {kid.parent.name}/{kid.name} renderers {rs.Length} head-local c {l:F1} world size {u.size:F1}");
            }
            Log($"INFO vehicle at {motion.Vehicle.position:F2} euler {motion.Vehicle.eulerAngles:F1} rail {motion.Track.At(motion.Station, motion.TrackSeed).Position:F2} station {motion.Station:F1}");
            var roots = new System.Collections.Generic.List<Transform> { motion.Vehicle };
            roots.AddRange(Object.FindObjectsByType<CabConsistFollower>(FindObjectsSortMode.None).Select(f => f.transform));
            foreach (var root in roots)
            {
                var shown = root.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null).ToArray();
                var all = new Bounds(root.position, Vector3.zero); foreach (var r in shown) all.Encapsulate(r.bounds);
                Log($"INFO car {root.name} renderers {shown.Length} verts {shown.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount)} readable {shown.Count(r => r.GetComponent<MeshFilter>().sharedMesh.isReadable)} bounds c {root.InverseTransformPoint(all.center):F2} s {all.size:F2}");
                foreach (var g in shown.GroupBy(r => r.sharedMaterial != null ? r.sharedMaterial.name : "-").OrderByDescending(g => g.Count()))
                    Log($"INFO mat {root.name} | {g.Key} | {g.Count()} q{g.First().sharedMaterial?.renderQueue} e.g. {g.First().name} {g.First().bounds.size:F2}");
                foreach (var g in shown.Where(r => { var l = root.InverseTransformPoint(r.bounds.center); return Mathf.Abs(l.x) > 1.35f || l.y > 2.9f || l.y < -.1f; }).GroupBy(r => r.name).Take(80))
                    Log($"INFO outer {root.name} | {g.Key} | {g.Count()} size {g.First().bounds.size:F2} at {root.InverseTransformPoint(g.First().bounds.center):F2} readable {g.First().GetComponent<MeshFilter>().sharedMesh.isReadable}");
            }
            var rail = motion.Track.At(400, motion.TrackSeed).Position;
            foreach (var x in new[] { 0f, 1f, 1.8f, 2.5f, 3.2f, 4f, 5f, 6f, 8f, 11f, 15f })
                foreach (var side in new[] { -1f, 1f })
                {
                    var from = rail + new Vector3(x * side, 30f, 0f);
                    var hits = Physics.RaycastAll(from, Vector3.down, 80f).OrderBy(h => h.distance).Select(h => $"{h.collider.name}@{h.point.y - rail.y:F2}").Take(3);
                    // visual surface: lowest mesh triangle straight under the point
                    float best = -999f; string who = "";
                    foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                    {
                        var r = mf.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || mf.sharedMesh == null || !mf.sharedMesh.isReadable || roots.Any(c => mf.transform.IsChildOf(c))) continue;
                        var bb = r.bounds; if (from.x < bb.min.x || from.x > bb.max.x || from.z < bb.min.z || from.z > bb.max.z || bb.max.y > rail.y + 20f) continue;
                        var m = mf.transform.localToWorldMatrix; var v = mf.sharedMesh.vertices; var t = mf.sharedMesh.triangles;
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 p0 = m.MultiplyPoint3x4(v[t[i]]), p1 = m.MultiplyPoint3x4(v[t[i + 1]]), p2 = m.MultiplyPoint3x4(v[t[i + 2]]);
                            float d = (p1.z - p2.z) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.z - p2.z); if (Mathf.Abs(d) < 1e-6f) continue;
                            float a = ((p1.z - p2.z) * (from.x - p2.x) + (p2.x - p1.x) * (from.z - p2.z)) / d, c2 = ((p2.z - p0.z) * (from.x - p2.x) + (p0.x - p2.x) * (from.z - p2.z)) / d;
                            if (a < 0f || c2 < 0f || a + c2 > 1f) continue;
                            float y = a * p0.y + c2 * p1.y + (1f - a - c2) * p2.y; if (y > best) { best = y; who = mf.name; }
                        }
                    }
                    Log($"INFO ground x {x * side:F1} colliders [{string.Join(",", hits)}] mesh {who}@{best - rail.y:F2}");
                }
            yield break;
        }
        if (onlyGangway && System.Environment.GetEnvironmentVariable("DRIVE_SCAN") == "4")
        {
            // changing ends: shut the head cab down, take the key to the tail cab and start the engine from there
            var sim = Object.FindAnyObjectByType<CabSimulationDriver>(); var facade = sim.GetComponent<CabEngineState>();
            views.Show(0); foreach (var f in Wait(.8)) yield return f;
            var cabs = Object.FindObjectsByType<CabStartupControls>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var tail = cabs.First(c => c.transform.root.name == "Car3_Tail"); var head = cabs.First(c => c != tail && !c.transform.root.name.StartsWith("Car2"));
            facade.SetThrottle(0); facade.SetReverser(ReverserPosition.Neutral); facade.StopEngine(); sim.Advance(5);
            head.SetMaster(false); head.RemoveKey();
            Log($"CHANGE head key {head.KeyInserted} master {head.MasterEnabled} running {facade.IsEngineRunning} | {head.LastWarning}");
            bool key = tail.InsertKey(), master = tail.SetMaster(true); foreach (var f in Wait(.3)) yield return f;
            bool pump = tail.SetFuelPump(true), start = tail.TryStartEngine();
            for (int i = 0; i < 30 && !facade.IsEngineRunning; i++) { sim.Advance(1); yield return true; }
            Log($"CHANGE tail key {key} master {master} pump {pump} start {start} input master {sim.Input.Master} end {facade.DrivingEnd} running {facade.IsEngineRunning} rpm {sim.Model.State.Rpm:F0} | {tail.LastWarning}");
            try { CabSimulationDriver.ValidateCheckpoint(sim.CaptureCheckpoint()); Log("CHANGE new checkpoint accepted"); } catch (System.Exception e) { Log("CHANGE new checkpoint failed " + e.Message); }
            try
            {
                var old = JsonUtility.FromJson<RailwayRenaissance.Cab.Research.CabAtoResearchDriver.ResearchCheckpoint>(System.IO.File.ReadAllText("tools/compile/ato_v2_checkpoint_test.json"));
                CabSimulationDriver.ValidateCheckpoint(old.physics); Log("CHANGE old checkpoint accepted");
            }
            catch (System.Exception e) { Log("CHANGE old checkpoint failed " + e.Message); }
            yield break;
        }
        if (onlyGangway && System.Environment.GetEnvironmentVariable("DRIVE_SCAN") == "3")
        {
            // full automatic running on the corridor, through the driving-mode chores, to the next station
            var sim = Object.FindAnyObjectByType<CabSimulationDriver>(); var facade = sim.GetComponent<CabEngineState>();
            var ato = sim.GetComponent<RailwayRenaissance.Cab.Research.CabAtoResearchDriver>(); var director = sim.GetComponent<CabDrivingModeDirector>();
            views.Show(0); foreach (var f in Wait(.8)) yield return f;
            var kept = director.Mode; director.Mode = DriveMode.Auto; Time.timeScale = 4f;
            double until = EditorApplication.timeSinceStartup + 120;
            while (!ato.Active && EditorApplication.timeSinceStartup < until) yield return true;
            Log($"AUTO engaged {ato.Active} own route {facade.OnOwnRoute} position {sim.Model.State.PositionM:F0} | {ato.Status} | {facade.LastProcedureWarning}");
            double over = 0, mark = 0; int frames = 0; until = EditorApplication.timeSinceStartup + 240;
            while (ato.Active && !CabDerailment.Active && EditorApplication.timeSinceStartup < until)
            {
                sim.Advance(1); var s = sim.Model.State; var hud = AtoHud.Instance;
                if (hud != null && frames++ > 2) over = System.Math.Max(over, s.SpeedMps * 3.6 - hud.speedLimitKmh);
                if (s.PositionM >= mark) { mark += 500; Log($"AUTO at {s.PositionM:F0} m {s.SpeedMps * 3.6:F0} km/h limit {(hud != null ? hud.speedLimitKmh : 0f):F0} to station {facade.DistanceToNextStation:F0} {facade.NextStationName} | {ato.Status}"); }
                yield return true;
            }
            Log($"AUTO ended active {ato.Active} position {sim.Model.State.PositionM:F2} error {ato.SignedErrorMeters:F2} speed {sim.Model.State.SpeedMps:F2} most over {over:F1} km/h derailed {CabDerailment.Active} | {ato.Status}");
            director.Mode = kept; Time.timeScale = 1f;
            yield break;
        }
        if (onlyGangway && System.Environment.GetEnvironmentVariable("DRIVE_SCAN") == "2")
        {
            var sim = Object.FindAnyObjectByType<CabSimulationDriver>(); var facade = sim.GetComponent<CabEngineState>();
            views.Show(0); foreach (var f in Wait(.8)) yield return f;
            // slide: moving with the parking brake on
            double stop = EditorApplication.timeSinceStartup + 3;
            int slid = 0, frames = 0;
            sim.Model.State.PositionM = 300;
            while (EditorApplication.timeSinceStartup < stop) { sim.Model.State.SpeedMps = 6; frames++; if (CabRailDynamics.Sliding) slid++; yield return true; }
            Log($"DRIVE2 slide frames {slid}/{frames} flag {sim.Model.State.WheelsSliding} wheel slip {motion.WheelSlipDegrees:F0} car2 slack {CabRailDynamics.Slack(1):F3}");
            // damage switched off: cars leave the rails whole
            try { Log("DRIVE2 SIMCHECK " + JsonUtility.ToJson(NF5KSimulationReview.Validate())); } catch (System.Exception e) { Log("DRIVE2 SIMCHECK failed " + e.Message); }
            bool was = CabDerailment.DamageOn; CabDerailment.DamageOn = false;
            sim.Model.State.SpeedMps = 18; sim.Model.State.PositionM = 700;
            foreach (var f in Wait(.2)) yield return f;
            CabDerailment.Begin(views, true, 66f, 36f, 0f);
            while (!CabDerailment.Finished) yield return true;
            Log($"DRIVE2 damage off: {CabDerailment.Report}");
            Hold(UnityEngine.InputSystem.Key.R); foreach (var f in Wait(.15)) yield return f; Hold(); foreach (var f in Wait(.6)) yield return f;
            CabDerailment.DamageOn = was;
            // off the end of the line
            Log($"DRIVE2 range {motion.Track.RangeStart:F0}..{motion.Track.RangeEnd:F0} station {motion.Station:F0} position {sim.Model.State.PositionM:F0}");
            double end = sim.Model.State.PositionM + (motion.Track.RangeEnd - motion.Station) - 8;
            stop = EditorApplication.timeSinceStartup + 6; sim.Model.State.PositionM = end;
            while (!CabDerailment.Active && EditorApplication.timeSinceStartup < stop) { sim.Model.State.SpeedMps = 8; yield return true; }
            Log($"DRIVE2 end of line derailed {CabDerailment.Active} station {motion.Station:F0}");
            if (CabDerailment.Active)
            {
                while (CabDerailment.Active && CabDerailment.Elapsed < 8.5f) yield return true;
                AtoLightReview.Shoot(cam, Shots + "drive2_end.png");
                while (!CabDerailment.Finished) yield return true;
                Log($"DRIVE2 end report {CabDerailment.Report}");
                Hold(UnityEngine.InputSystem.Key.R); foreach (var f in Wait(.15)) yield return f; Hold(); foreach (var f in Wait(.6)) yield return f;
                Log($"DRIVE2 rewound active {CabDerailment.Active} station {motion.Station:F0}");
            }
            yield break;
        }
        if (onlyGangway && System.Environment.GetEnvironmentVariable("DRIVE_SCAN") == "1")
        {
            var sim = Object.FindAnyObjectByType<CabSimulationDriver>();
            // speeds as multiples of the limit posted there (CabOverspeed: derail from 1.45x, overturn from 1.7x)
            foreach (var (tag, position, ratio) in new[] { ("overturn", 760.0, 1.8f), ("derail", 780.0, 1.55f) })
            {
                views.Show(0); foreach (var f in Wait(.8)) yield return f;
                var body = motion.Vehicle; var before = body.position;
                sim.Model.State.PositionM = position; sim.Model.State.SpeedMps = 0; foreach (var f in Wait(.5)) yield return f;
                float speed = Mathf.Max(AtoHud.Instance.speedLimitKmh * ratio, AtoHud.Instance.speedLimitKmh + 20f);
                double until = EditorApplication.timeSinceStartup + 60, next = 0; var seen = OverspeedLevel.None; bool shotWarning = false;
                while (!CabDerailment.Active && EditorApplication.timeSinceStartup < until)
                {
                    sim.Model.State.SpeedMps = speed / 3.6;
                    if (sim.Model.State.PositionM > position + 120) sim.Model.State.PositionM = position;
                    if (CabOverspeed.Level != seen || EditorApplication.timeSinceStartup > next) { seen = CabOverspeed.Level; next = EditorApplication.timeSinceStartup + 1; Log($"DRIVE {tag} limit {AtoHud.Instance.speedLimitKmh:F0} speed {speed} level {seen} risk {CabOverspeed.Risk:F2}"); }
                    if (!shotWarning && CabOverspeed.Risk > .4f) { shotWarning = true; AtoLightReview.Shoot(cam, Shots + "drive_" + tag + "_warning.png"); }
                    yield return true;
                }
                Log($"DRIVE {tag} derailed {CabDerailment.Active} overturned {CabDerailment.Overturned}");
                // neither the get-off key nor the corridor's own calls may take anyone off the train during the crash
                sim.Model.State.SpeedMps = 0; foreach (var f in Wait(.4)) yield return f;
                Hold(UnityEngine.InputSystem.Key.X); foreach (var f in Wait(.15)) yield return f; Hold(); foreach (var f in Wait(.3)) yield return f;
                Log($"DRIVE {tag} during crash: after X walking {bridge.IsWorldWalking}, step off {bridge.StepOffTrain()}, step on {bridge.StepOnTrain(0)}");
                int n = 0;
                foreach (float at in new[] { .7f, 2.2f, 3.8f, 5.2f, 6.9f, 8.6f, 11f })
                {
                    while (CabDerailment.Active && !CabDerailment.Finished && CabDerailment.Elapsed < at) yield return true;
                    AtoLightReview.Shoot(cam, Shots + "drive_" + tag + "_" + (n++) + ".png");
                    Log($"DRIVE {tag} shot t {CabDerailment.Elapsed:F1} car up {body.up:F2} moved {(body.position - before).magnitude:F1} {CabDerailment.Report}");
                    yield return true;
                }
                while (CabDerailment.Active && !CabDerailment.Finished) yield return true;
                Hold(UnityEngine.InputSystem.Key.R); foreach (var f in Wait(.15)) yield return f; Hold(); foreach (var f in Wait(1)) yield return f;
                Log($"DRIVE {tag} rewound active {CabDerailment.Active} up {body.up:F3} position {sim.Model.State.PositionM:F0} speed {sim.Model.State.SpeedMps:F2} camera parent {(cam.transform.parent == body)} paused {sim.SimulationPaused}");
                foreach (var f in Shot("drive_" + tag + "_after")) yield return f;
            }
            yield break;
        }
        if (onlyGangway && System.Environment.GetEnvironmentVariable("GANG_SCAN") == "1")
        {
            // the wall faces a mouse way crosses at each mouse door, then a look at the player's hands
            var meshes = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.enabled && !r.name.StartsWith("Mouse_Gangway")).ToArray();
            foreach (var (tag, x, zFrom, zTo) in new[] { ("front", -.62f, 2.20f, 1.70f), ("rear", .62f, 58.35f, 58.90f) })
                foreach (float y in new[] { .06f, .12f })
                {
                    Vector3 from = car.TransformPoint(new Vector3(x, y, zFrom)), to = car.TransformPoint(new Vector3(x, y, zTo)); var dir = (to - from).normalized; float len = (to - from).magnitude;
                    foreach (var r in meshes)
                    {
                        if (!r.bounds.IntersectRay(new Ray(from, dir), out float near) || near > len) continue;
                        var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                        var v = mf.sharedMesh.vertices; var tri = mf.sharedMesh.triangles; var m = r.transform.localToWorldMatrix;
                        for (int i = 0; i < tri.Length; i += 3)
                        {
                            Vector3 a = m.MultiplyPoint3x4(v[tri[i]]), b = m.MultiplyPoint3x4(v[tri[i + 1]]), c = m.MultiplyPoint3x4(v[tri[i + 2]]);
                            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(dir, e2); float det = Vector3.Dot(e1, p); if (Mathf.Abs(det) < 1e-10f) continue;
                            var s = from - a; float u = Vector3.Dot(s, p) / det; if (u < 0f || u > 1f) continue; var q = Vector3.Cross(s, e1); float w = Vector3.Dot(dir, q) / det; if (w < 0f || u + w > 1f) continue;
                            float d = Vector3.Dot(e2, q) / det; if (d < 0f || d > len) continue;
                            Log($"FACE {tag} y {y} z {car.InverseTransformPoint(from + dir * d).z:F3} facing {car.InverseTransformDirection(Vector3.Cross(e1, e2).normalized).z:F2} {r.transform.parent?.name}/{r.name} mat {r.sharedMaterial?.name} queue {r.sharedMaterial?.renderQueue}");
                        }
                    }
                }
            // inside both mouse-door ways, step by step, looking each way
            views.Show(AtoCameraViews.MouseFirst + 2); foreach (var f in Wait(.5)) yield return f;
            foreach (var toy in Object.FindObjectsByType<MouseToggleToy>(FindObjectsSortMode.None)) if (toy.title == "鼠门") toy.on = true;
            foreach (var f in Wait(1.5)) yield return f;
            foreach (var (x, z0, z1) in new[] { (-.62f, 1.80f, 2.12f), (.62f, 58.48f, 58.78f) })
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                {
                    var box = new Bounds(car.TransformPoint(new Vector3(x, .11f, (z0 + z1) * .5f)), new Vector3(.12f, .14f, z1 - z0));
                    if (!r.enabled || !r.bounds.Intersects(box) || r.name.StartsWith("Mouse_Window")) continue;
                    var lo = car.InverseTransformPoint(r.bounds.min); var hi = car.InverseTransformPoint(r.bounds.max);
                    Log($"IN {r.transform.parent?.name}/{r.name} mat {r.sharedMaterial?.name} z {Mathf.Min(lo.z, hi.z):F3}..{Mathf.Max(lo.z, hi.z):F3} y {lo.y:F3}..{hi.y:F3} x {Mathf.Min(lo.x, hi.x):F2}..{Mathf.Max(lo.x, hi.x):F2}");
                }
            // the height the mouse's eye settles at: open aisle, a seat's legs, at a hole and in it
            foreach (var (tag, at) in new[] { ("aisle", new Vector3(0f, .12f, 9f)), ("underseat", new Vector3(-.75f, .12f, 9f)), ("underseat2", new Vector3(-.75f, .12f, 9.5f)), ("nearhole", new Vector3(-.62f, .12f, 2.25f)), ("inhole", new Vector3(-.62f, .12f, 1.98f)) })
            {
                cam.transform.localPosition = at; cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); foreach (var f in Wait(1.2)) yield return f;
                Log($"STAND {tag} asked {at:F2} eye {cam.transform.localPosition:F3}");
                if (tag == "aisle") foreach (var f in Shot("mouse_standing")) yield return f;
            }
            int col = 0;
            foreach (var (x, z, yaw) in new[] { (-.62f, 2.13f, 180f), (-.62f, 2.05f, 180f), (-.62f, 1.99f, 180f), (-.62f, 1.90f, 180f), (-.62f, 1.85f, 0f), (-.62f, 1.99f, 0f), (-.62f, 2.05f, 0f), (.62f, 58.55f, 0f), (.62f, 58.60f, 0f), (.62f, 58.67f, 0f), (.62f, 58.72f, 180f), (.62f, 58.58f, 180f) })
            {
                cam.transform.localPosition = new Vector3(x, .13f, z); cam.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); foreach (var f in Wait(.35)) yield return f;
                Log($"WAY {col} asked z {z} got {car.InverseTransformPoint(cam.transform.position):F3} inside {Object.FindObjectsByType<MouseWayInside>(FindObjectsSortMode.None).Any(w => w.Within(cam.transform.position))}");
                foreach (var f in Shot("gangway_way" + col)) yield return f; col++;
            }
            views.Show(0); foreach (var f in Wait(1.5)) yield return f;
            foreach (var f in Shot("hands_driving")) yield return f;
            views.Show(5); foreach (var f in Wait(.6)) yield return f;
            cam.transform.localPosition = new Vector3(0f, 1.42f, 12f); cam.transform.localRotation = Quaternion.Euler(18f, 0f, 0f); foreach (var f in Wait(.8)) yield return f;
            foreach (var f in Shot("hands_rest")) yield return f;
            // every gesture, held in front of the eye with a small marker where the thing would be
            var mark = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(mark.GetComponent<Collider>()); mark.transform.localScale = Vector3.one * .022f;
            foreach (var kind in new[] { "Press", "Flick", "Pinch", "Knob", "Grip", "Squeeze", "Palm", "Hook", "Hold", "Rub" })
            {
                var gesture = (RailwayRenaissance.Characters.HandGesture)System.Enum.Parse(typeof(RailwayRenaissance.Characters.HandGesture), kind);
                var at = cam.transform.TransformPoint(new Vector3(.06f, -.14f, .46f)); mark.transform.position = at;
                double until = EditorApplication.timeSinceStartup + .9;
                while (EditorApplication.timeSinceStartup < until) { CabHands.Hold(gesture, at, 0f, 1f, 1); if (kind == "Rub") CabHands.Hold(gesture, at, 0f, 1f, -1); yield return true; }
                AtoLightReview.Shoot(cam, Shots + "gesture_" + kind + ".png"); CabHands.Hold(gesture, at, 0f, 1f, 1); yield return true;
                var hand = cam.GetComponentsInChildren<Transform>(true).First(t => t.name == "RightHand");
                var index = cam.GetComponentsInChildren<Transform>(true).First(t => t.name == "RightHandIndex3");
                Log($"GESTURE {kind} thing (0.060, -0.140, 0.460) wrist {cam.transform.InverseTransformPoint(hand.position):F3} index {cam.transform.InverseTransformPoint(index.position):F3}");
                foreach (var f in Wait(.6)) yield return f;
            }
            Object.Destroy(mark);
            // the same rig reader on the other human models
            foreach (var path in new[] { "Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx", "Assets/Models/Characters/Protagonist/Protagonist.fbx" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (asset == null) { Log("RIG missing " + path); continue; }
                var one = Object.Instantiate(asset, new Vector3(0f, -50f, 0f), Quaternion.identity);
                var rig = RailwayRenaissance.Characters.HandRig.Bind(one);
                if (rig == null) Log("RIG failed " + path);
                else
                {
                    var arm = rig.Right; var goal = arm.upper.position + one.transform.forward * (arm.Length * .75f);
                    rig.Pose(arm, goal, one.transform.forward, Vector3.up, new[] { .3f, 0f, .9f, .9f, .9f }, new Vector3(1f, -1f, 0f));
                    Log($"RIG ok {path} arm {arm.Length:F3} fingers {string.Join(",", arm.fingers.Select(c => c.Length))} wrist miss {Vector3.Distance(arm.wrist.position, goal):F4} index ahead {Vector3.Dot(rig.Contact(arm, RailwayRenaissance.Characters.HandContact.IndexTip) - arm.wrist.position, one.transform.forward):F3}");
                }
                Object.Destroy(one);
            }
            // the mouse's paws: at rest, in a hop and at each kind of work
            views.Show(AtoCameraViews.MouseFirst); foreach (var f in Wait(.8)) yield return f;
            foreach (var f in Shot("paws_rest")) yield return f;
            cam.transform.localRotation = Quaternion.Euler(22f, cam.transform.localEulerAngles.y, 0f); foreach (var f in Wait(.5)) yield return f;
            foreach (var f in Shot("paws_down")) yield return f;
            Hold(UnityEngine.InputSystem.Key.Space); foreach (var f in Wait(.25)) yield return f; foreach (var f in Shot("paws_hop")) yield return f; Hold(); foreach (var f in Wait(1.2)) yield return f;
            var crumb = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(crumb.GetComponent<Collider>()); crumb.transform.localScale = new Vector3(.018f, .01f, .015f);
            foreach (MouseGesture kind in System.Enum.GetValues(typeof(MouseGesture)))
            {
                var at = cam.transform.TransformPoint(new Vector3(.01f, -.012f, .12f)); crumb.transform.position = at;
                double until = EditorApplication.timeSinceStartup + .8;
                while (EditorApplication.timeSinceStartup < until) { MousePaws.Work(at, kind, .6f, 4f); yield return true; }
                MousePaws.Work(at, kind, .6f, 4f); AtoLightReview.Shoot(cam, Shots + "paws_" + kind + ".png"); yield return true;
                foreach (var f in Wait(.3)) yield return f;
            }
            {
                var at = cam.transform.TransformPoint(new Vector3(0f, -.04f, .11f)); crumb.transform.position = at;
                double until = EditorApplication.timeSinceStartup + .6;
                while (EditorApplication.timeSinceStartup < until) { MousePaws.Carry(at); yield return true; }
                MousePaws.Carry(at); AtoLightReview.Shoot(cam, Shots + "paws_Carry.png"); yield return true;
                MousePaws.Nibble(at); foreach (var f in Wait(.55)) yield return f; foreach (var f in Shot("paws_Nibble")) yield return f;
            }
            Object.Destroy(crumb);
            yield break;
        }
        if (onlyGangway)
        {
            // through the low way between car 1 and car 2 and back, and up against the wall beside it
            views.Show(AtoCameraViews.MouseFirst + 2); foreach (var f in Wait(.5)) yield return f;
            foreach (var toy in Object.FindObjectsByType<MouseToggleToy>(FindObjectsSortMode.None)) if (toy.title == "鼠门") { toy.on = true; Log("opened mouse door at z " + car.InverseTransformPoint(toy.transform.position).z.ToString("F2")); }
            {   // a hop and a jetpack burst in the saloon: how high, and does it land
                var SP = UnityEngine.InputSystem.Key.Space; cam.transform.localPosition = new Vector3(0f, .13f, 30f); foreach (var f in Wait(.4)) yield return f;
                foreach (var (name, hold) in new[] { ("hop", .15), ("jetpack", 1.2) })
                {
                    float top = 0f; double until = EditorApplication.timeSinceStartup + hold; Hold(SP);
                    while (EditorApplication.timeSinceStartup < until) { top = Mathf.Max(top, cam.transform.localPosition.y); yield return true; }
                    Hold(); until = EditorApplication.timeSinceStartup + 2.5;
                    while (EditorApplication.timeSinceStartup < until) { top = Mathf.Max(top, cam.transform.localPosition.y); yield return true; }
                    Log("JUMP " + name + " top " + top.ToString("F2") + " end y " + cam.transform.localPosition.y.ToString("F2"));
                }
            }
            var W = UnityEngine.InputSystem.Key.W;
            foreach (var (name, x, z0, yaw) in new[] { ("car1 to car2", -.75f, 18.5f, 0f), ("car1 to car2, 9 cm off", -.66f, 18.5f, 0f), ("car2 to car1", -.75f, 20.8f, 180f), ("front door in to cab", -.62f, 2.6f, 180f), ("front door in, 9 cm off", -.53f, 2.6f, 180f), ("front cab to saloon", -.62f, 1.5f, 0f), ("rear door in to cab", .62f, 57.9f, 0f), ("rear door in, 9 cm off", .53f, 57.9f, 0f), ("rear cab to saloon", .62f, 58.95f, 180f), ("car2 to car3", .75f, 39.8f, 0f), ("car2 to car3, 9 cm off", .66f, 39.8f, 0f), ("car3 to car2", .75f, 42.3f, 180f), ("counter hole in", -.05f, 39.3f, 270f), ("rack hole in", 1.15f, 39.83f, 90f) }.Where(c => System.Environment.GetEnvironmentVariable("GANG_QUICK") != "1" || c.Item1.Contains("hole in")))
            {
                views.Show(AtoCameraViews.MouseFirst + 2); foreach (var f in Wait(.5)) yield return f;
                cam.transform.localPosition = new Vector3(x, .13f, z0); cam.transform.localRotation = Quaternion.Euler(0, yaw, 0); foreach (var f in Wait(.3)) yield return f;
                Log("gangway " + name + ": start yaw " + cam.transform.localEulerAngles.y.ToString("F0") + " " + cam.transform.localPosition.ToString("F2") + " in solid " + views.MouseInSolid(cam.transform.localPosition));
                int inside = 0; Hold(W); double until = EditorApplication.timeSinceStartup + 4.5;
                double nextLog = 0; while (EditorApplication.timeSinceStartup < until) { if (views.MouseInSolid(cam.transform.localPosition)) inside++; if (EditorApplication.timeSinceStartup > nextLog) { nextLog = EditorApplication.timeSinceStartup + .6; Log("   . " + cam.transform.localPosition.ToString("F3") + " view " + views.Current + " seated " + views.Seated); } yield return true; }
                Hold(); foreach (var f in Wait(.2)) yield return f;
                Log("gangway " + name + ": end yaw " + cam.transform.localEulerAngles.y.ToString("F0") + " " + cam.transform.localPosition.ToString("F3") + " inside-solid frames " + inside);
            }
            // shots down the ways from each end and from inside
            foreach (var (shot, p, look) in new[] { ("r_in1", new Vector3(.75f, .13f, 39.7f), new Vector3(.75f, .1f, 41.6f)), ("r_close", new Vector3(.75f, .10f, 40.2f), new Vector3(.75f, .09f, 41.2f)), ("r_in2", new Vector3(.75f, .13f, 42.2f), new Vector3(.75f, .1f, 40f)), ("r_mid", new Vector3(.75f, .13f, 40.95f), new Vector3(.75f, .1f, 41.6f)), ("r_midback", new Vector3(.75f, .13f, 40.95f), new Vector3(.75f, .1f, 40.2f)), ("in1", new Vector3(-.75f, .13f, 18.7f), new Vector3(-.75f, .1f, 21f)), ("mid", new Vector3(-.75f, .13f, 19.65f), new Vector3(-.75f, .1f, 21f)), ("in2", new Vector3(-.75f, .13f, 20.7f), new Vector3(-.75f, .1f, 18f)), ("midback", new Vector3(-.75f, .13f, 19.65f), new Vector3(-.75f, .1f, 18f)),
                ("door_saloon", new Vector3(-.62f, .13f, 2.5f), new Vector3(-.62f, .1f, 1.5f)), ("door_inside", new Vector3(-.62f, .12f, 2.0f), new Vector3(-.62f, .1f, 1.5f)), ("door_cabside", new Vector3(-.62f, .13f, 1.3f), new Vector3(-.62f, .08f, 2.2f)),
                ("rear_saloon", new Vector3(.62f, .13f, 57.8f), new Vector3(.62f, .1f, 59f)), ("rear_cabside", new Vector3(.62f, .13f, 59.5f), new Vector3(.62f, .08f, 58.4f)), ("in1_oblique", new Vector3(-.53f, .12f, 18.55f), new Vector3(-.75f, .09f, 19.3f)), ("in1_close", new Vector3(-.75f, .10f, 18.95f), new Vector3(-.75f, .09f, 20f)), ("door_cab_oblique", new Vector3(-.40f, .12f, 1.45f), new Vector3(-.62f, .09f, 2f)), ("rear_saloon_oblique", new Vector3(.40f, .12f, 57.75f), new Vector3(.62f, .09f, 58.5f)) })
            {
                cam.transform.localPosition = p; cam.transform.localRotation = Quaternion.LookRotation(look - p, Vector3.up); foreach (var f in Wait(.4)) yield return f;
                bool debug = shot == "mid" || shot == "midback"; var flags = cam.clearFlags; var back = cam.backgroundColor; if (debug) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.magenta; } foreach (var f in Shot("gangway_" + shot)) yield return f; cam.clearFlags = flags; cam.backgroundColor = back;
            }
            foreach (var nm in new[] { "Mouse_Hole_Counter", "Mouse_Hole_Rack" })
            {
                var h = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(t => t.name == nm); if (h == null) { Log("no " + nm); continue; }
                var face = MouseGangway.Facing(h); Log(nm + " at " + car.InverseTransformPoint(h.position).ToString("F3") + " facing " + face.ToString("F2"));
                foreach (var (tag, dist, lift) in new[] { ("far", .55f, .13f), ("near", .24f, .10f) })
                {
                    cam.transform.position = h.position + face * dist + Vector3.up * lift; cam.transform.rotation = Quaternion.LookRotation(h.position + Vector3.up * .09f - cam.transform.position, Vector3.up);
                    foreach (var f in Wait(.4)) yield return f; foreach (var f in Shot("gangway_" + nm.Replace("Mouse_Hole_", "hole_").ToLower() + "_" + tag)) yield return f;
                }
            }
            {
                var pm = new Vector3(-.75f, .13f, 19.65f); Log("near before " + cam.nearClipPlane); cam.transform.localPosition = pm; cam.transform.localRotation = Quaternion.LookRotation(new Vector3(-.75f, .1f, 21f) - pm, Vector3.up);
                var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
                var cards = all.Where(r => r.name.StartsWith("Mouse_Window")).ToList();
                var holes = all.Where(r => r.name.StartsWith("Hole_") && (r.transform.parent != null && (r.transform.parent.name.StartsWith("Mouse_Hole_Car"))) ).ToList();
                var tun = all.Where(r => r.name == "Mouse_Gangway_Tunnel" && r.transform.parent != null).ToList();
                foreach (var r in tun) { var mf = r.GetComponent<MeshFilter>().sharedMesh; var sb = ""; for (int k = 0; k < mf.subMeshCount; k++) sb += k + ":" + mf.GetSubMesh(k).indexCount / 3 + " "; Log("tunnel tris " + sb + " mats " + string.Join(",", r.sharedMaterials.Select(m => m.name + "/" + m.shader.name + "/q" + m.renderQueue))); }
                foreach (var r in tun) Log("tunnel renderer " + r.name + " parent " + r.transform.parent.name + " bounds " + r.bounds + " mats " + r.sharedMaterials.Length);
                foreach (var h in holes) Log("hole part " + h.transform.parent.name + "/" + h.name + " enabled " + h.enabled + " bounds " + h.bounds.center.ToString("F2") + " " + h.bounds.size.ToString("F2"));
                foreach (var (nm, dir) in new[] { ("up", new Vector3(0, .6f, 1f)), ("left", new Vector3(-1f, 0, 1f)), ("right", new Vector3(1f, 0, 1f)), ("down", new Vector3(0, -.6f, 1f)) })
                { cam.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up); foreach (var f in Wait(.3)) yield return f; Log("fov " + cam.fieldOfView + " near " + cam.nearClipPlane + " far " + cam.farClipPlane); foreach (var f in Shot("gangway_dbg_" + nm)) yield return f; }
                cam.transform.localRotation = Quaternion.LookRotation(new Vector3(-.75f, .1f, 21f) - pm, Vector3.up);
                foreach (var c in cards) c.enabled = false; foreach (var f in Shot("gangway_dbg_nocards")) yield return f;
                foreach (var h in holes) h.enabled = false; foreach (var f in Shot("gangway_dbg_nocards_noholes")) yield return f;
                foreach (var c in cards) c.enabled = true; foreach (var f in Shot("gangway_dbg_noholes")) yield return f;
                foreach (var h in holes) h.enabled = true;
                foreach (var (tag, o, dz) in new[] { ("c-side", new Vector3(.75f, .1f, 39.7f), 1f), ("d-side", new Vector3(.75f, .1f, 42.2f), -1f), ("b-side", new Vector3(-.75f, .1f, 21.2f), -1f), ("a-side", new Vector3(-.75f, .1f, 18.7f), 1f) })
                {
                    var rr = new Ray(car.TransformPoint(o), car.TransformDirection(new Vector3(0, 0, dz)));
                    foreach (var x in all.Where(r => r.enabled && r.gameObject.activeInHierarchy).Select(r => (r, ok: r.bounds.IntersectRay(rr, out float d), d)).Where(x => x.ok && x.d > 0 && x.d < 1.6f).OrderBy(x => x.d).Take(12))
                        Log("RAY2 " + tag + " " + x.d.ToString("F3") + " " + x.r.name + " (" + (x.r.transform.parent != null ? x.r.transform.parent.name : "-") + ") z " + car.InverseTransformPoint(x.r.bounds.center).z.ToString("F3"));
                }
                {
                    var ray = new Ray(cam.transform.position, cam.transform.forward + cam.transform.up * -.02f);
                    foreach (var r in all.Where(r => r.enabled && r.gameObject.activeInHierarchy).Select(r => (r, ok: r.bounds.IntersectRay(ray, out float d), d)).Where(x => x.ok).OrderBy(x => x.d).Take(14))
                        Log("RAY " + r.d.ToString("F3") + " " + r.r.name + " (" + (r.r.transform.parent != null ? r.r.transform.parent.name : "-") + ") q" + r.r.sharedMaterial.renderQueue + " " + r.r.sharedMaterial.shader.name);
                    foreach (var r in all.Where(r => r.name == "Rear_End_Wall")) r.enabled = false;
                    foreach (var f in Shot("gangway_dbg_nowall")) yield return f;
                    foreach (var r in all.Where(r => r.name == "Rear_End_Wall")) r.enabled = true;
                }
                var gal = tun.First(r => r.transform.parent.name == "Mouse_Holes_Thresholds"); gal.sharedMaterials[8].SetColor("_Color", Color.red);
                foreach (var f in Shot("gangway_dbg_redcap")) yield return f;
                var others = all.Where(r => r != gal && r.enabled).ToList(); foreach (var r in others) r.enabled = false;
                foreach (var f in Shot("gangway_dbg_only")) yield return f;
                foreach (var r in others) r.enabled = true;
            }
            yield break;
        }
        // the two doors of the first car's pair: one on each side of the train
        foreach (var door in doors.Take(2))
        {
            string tag = car.InverseTransformPoint(CorridorBoarding.Doorway(door)).x < 0f ? "left" : "right";
            var middle = CorridorBoarding.Doorway(door); var local = car.InverseTransformPoint(middle);
            cam.transform.localPosition = new Vector3(local.x - Mathf.Sign(local.x) * .9f, 1.42f, local.z); foreach (var f in Wait(.3)) yield return f;
            down.Invoke(bridge, new object[] { door });
            var boarding = bridge.GetComponent<CorridorBoarding>();
            Log($"{tag} down: boarding {bridge.IsBoarding} walking {bridge.IsWorldWalking}");
            double start = EditorApplication.timeSinceStartup; int shot = 0;
            while (bridge.IsBoarding && EditorApplication.timeSinceStartup - start < 20)
            {
                if (shot < 4 && boarding.Progress > new[] { .12f, .38f, .62f, .86f }[shot])
                {
                    var figure = Object.FindAnyObjectByType<CorridorProtagonist>();
                    var feet = figure != null ? string.Join(" ", figure.GetComponentsInChildren<Transform>().Where(t => t.name == "LeftFoot" || t.name == "RightFoot" || t.name == "Hips").Select(t => t.name + " " + car.InverseTransformPoint(t.position).ToString("F2"))) : "no figure";
                    Log($"{tag} down t {boarding.Progress:F2} cam {car.InverseTransformPoint(cam.transform.position).ToString("F2")} {feet}");
                    foreach (var f in Shot($"{tag}_down{shot}")) yield return f; shot++;
                }
                yield return true;
            }
            foreach (var f in Wait(.8)) yield return f;
            var stood = (Vector3)feetField.GetValue(bridge);
            Log($"{tag} down done: walking {bridge.IsWorldWalking} feet {car.InverseTransformPoint(stood).ToString("F2")} cam {car.InverseTransformPoint(cam.transform.position).ToString("F2")} door open {door.OpenFraction:F2} steps {door.transform.parent.GetComponentsInChildren<Transform>().Count(t => t.name == "Door_Steps")}");
            // turn round to see the steps
            var was = (cam.transform.position, cam.transform.rotation); var outward = car.right * Mathf.Sign(car.InverseTransformPoint(middle).x);
            var from = middle + outward * 3.2f + car.forward * 1.8f + Vector3.up * .4f; cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(middle - Vector3.up * 1.1f - from, Vector3.up));
            foreach (var f in Shot($"{tag}_steps")) yield return f;
            cam.transform.SetPositionAndRotation(was.Item1, was.Item2);
            up.Invoke(bridge, new object[] { door });
            start = EditorApplication.timeSinceStartup; shot = 0;
            while (bridge.IsBoarding && EditorApplication.timeSinceStartup - start < 20)
            {
                if (shot < 2 && boarding.Progress > new[] { .35f, .65f }[shot]) { Log($"{tag} up t {boarding.Progress:F2} cam {car.InverseTransformPoint(cam.transform.position).ToString("F2")}"); foreach (var f in Shot($"{tag}_up{shot}")) yield return f; shot++; }
                yield return true;
            }
            foreach (var f in Wait(.8)) yield return f;
            Log($"{tag} up done: walking {bridge.IsWorldWalking} view {views.Current} cam {cam.transform.localPosition.ToString("F2")} stands {views.CanStand(cam.transform.localPosition.x, cam.transform.localPosition.z)}");
            foreach (var f in Shot($"{tag}_up_end")) yield return f;
        }

        // ---- the mouse: where it starts, and a long wander
        for (int view = AtoCameraViews.MouseFirst; view < AtoCameraViews.MouseFirst + 6; view++)
        {
            views.Show(view); foreach (var f in Wait(.4)) yield return f;
            if (views.Current != view) break;
            var from = cam.transform.localPosition; int inside = 0, frames = 0; float far = 0f;
            Log($"mouse view {view} starts {from.ToString("F2")} in solid {views.MouseInSolid(from)}");
            foreach (var key in new[] { UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.A, UnityEngine.InputSystem.Key.S, UnityEngine.InputSystem.Key.D, UnityEngine.InputSystem.Key.Q })
            {
                var begin = cam.transform.localPosition; Hold(key);
                foreach (var f in Wait(0)) yield return f;
            foreach (var f in Wait(1.0)) { frames++; if (views.MouseInSolid(cam.transform.localPosition)) inside++; far = Mathf.Max(far, Vector3.Distance(from, cam.transform.localPosition)); yield return f; }
                Hold(); foreach (var f in Wait(.1)) yield return f;
                Log($"mouse view {view} {key}: moved {Vector3.Distance(begin, cam.transform.localPosition):F2} to {cam.transform.localPosition.ToString("F2")}");
            }
            Log($"mouse view {view} frames inside {inside}/{frames} farthest {far:F2}");
            foreach (var f in Shot($"mouse{view}")) yield return f;
        }
    }
}

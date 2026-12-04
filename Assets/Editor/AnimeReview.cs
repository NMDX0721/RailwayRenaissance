using System.Collections;
using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The train interior from the same cameras with the anime look off (baseline) and on, in play mode.
// Batch: -executeMethod AnimeReview.Run (no -quit).
public static class AnimeReview
{
    const string Flag = "AnimeReview.Run";
    static IEnumerator<bool> job; static double deadline;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/" + AtoLineLauncher.PrimarySceneName + ".unity", OpenSceneMode.Single);
        SessionState.SetBool(Flag, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        deadline = EditorApplication.timeSinceStartup + 600;
        EditorApplication.update += Step;
    }

    static void Step()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        job ??= Shots().GetEnumerator();
        bool more; try { more = job.MoveNext(); } catch (System.Exception e) { Debug.LogError("ANIME " + e); more = false; }
        if (more && EditorApplication.timeSinceStartup < deadline) return;
        EditorApplication.update -= Step; SessionState.SetBool(Flag, false); Debug.Log("ANIME done"); EditorApplication.Exit(0);
    }

    static IEnumerable<bool> Frames(double seconds) { double until = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < until) yield return true; }

    static IEnumerable<bool> Shots()
    {
        bool was = AnimeInterior.On;
        foreach (var f in Frames(5)) yield return f;
        var views = Object.FindAnyObjectByType<AtoCameraViews>(); var day = CabDaylightEnvironment.Current;
        var car = Object.FindAnyObjectByType<CabRailMotion>().Vehicle; var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        string dir = "tools/ato_track/review/anime"; Directory.CreateDirectory(dir);
        var shots = new (string name, Vector3 eye, Vector3 look, float fov)[]
        {
            ("cab", new Vector3(.65f, 1.42f, 1.15f), new Vector3(.35f, 1.0f, 0f), 68),
            ("cab_back", new Vector3(.1f, 1.5f, .5f), new Vector3(-.2f, 1.1f, 2f), 70),
            ("saloon", new Vector3(.1f, 1.42f, 3.0f), new Vector3(0f, 1.15f, 9f), 70),
            ("seats", new Vector3(.3f, 1.3f, 5.0f), new Vector3(-1.2f, .85f, 6.2f), 62),
            ("lobby", new Vector3(.1f, 1.42f, 16.0f), new Vector3(0f, 1.1f, 21f), 72),
        };
        views.Show(5);
        foreach (var (hour, label) in new[] { (10.5f, "day"), (16.75f, "dusk"), (22f, "night") })
        {
            day?.SetHour(hour);
            var sky = RailwayRenaissance.World.CorridorAtmosphereController.Current;
            if (sky != null) { sky.AutoAdvance = false; sky.SetHour(hour); }
            if (lamps != null && label == "night") { lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetCabPreset(1); }
            foreach (var s in shots)
                foreach (bool on in new[] { false, true })
                {
                    AnimeInterior.On = on;
                    var cam = Camera.main;
                    cam.transform.position = car.TransformPoint(s.eye); cam.transform.rotation = Quaternion.LookRotation(car.TransformPoint(s.look) - cam.transform.position, car.up); cam.fieldOfView = s.fov;
                    foreach (var f in Frames(1.0)) { cam.transform.position = car.TransformPoint(s.eye); cam.transform.rotation = Quaternion.LookRotation(car.TransformPoint(s.look) - cam.transform.position, car.up); cam.fieldOfView = s.fov; yield return f; }
                    if (on && s.name == "saloon" && AnimeInterior.Current != null) Debug.Log($"ANIME {label} beams {AnimeInterior.Current.Beams:F3} sun {(RenderSettings.sun != null ? RenderSettings.sun.name + " " + RenderSettings.sun.intensity : "none")}");
                    AtoLightReview.Shoot(cam, $"{dir}/{label}_{s.name}_{(on ? "anime" : "base")}.png");
                    yield return true;
                }
        }
        if (AnimeInterior.Current != null) Debug.Log($"ANIME repainted {AnimeInterior.Current.Repainted} materials, {AnimeInterior.Current.Panes} panes");
        AnimeInterior.On = false; foreach (var f in Frames(.5)) yield return f;       // hand every material back before leaving
        AnimeInterior.On = was;
    }
}

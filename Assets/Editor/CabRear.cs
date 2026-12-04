using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Rear half of the driver's cab (rear switch panel, saloon door dressing, cabinets, extinguisher, horn/phone/comm unit, monitors,
// folding seat, 0-series desk electronics). Separate from CabUpgrade.cs. Driver-cab-only: never touches saloon, washroom or exterior.
public static partial class CabRear
{
    const string Dir = "tools/ato_track/review/cabrear";

    static string GetPath(Transform t) { string n = t.name; int g = 0; while (t.parent != null && g++ < 8) { t = t.parent; n = t.name + "/" + n; } return n; }

    // Read-only: everything renderable in the rear half of the cab, with hierarchy path, so the new parts can be fitted to real wall planes.
    public static void Probe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds;
            if (b.center.z < 1.0f || b.center.z > 3.6f || Mathf.Abs(b.center.x) > 1.7f || b.center.y > 2.4f || b.size.magnitude > 5f) continue;
            sb.AppendLine(GetPath(r.transform) + " | c=" + b.center.ToString("F3") + " s=" + b.size.ToString("F3") + " | mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null") + " | layer=" + r.gameObject.layer);
        }
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Dir + "/rear_probe.txt", sb.ToString());
        foreach (var n in new[] { "CabInterior_Blockout", "MainConsoleStudy", "Driver_Seat_Pivot", "Assistant_Seat_Pivot" })
        {
            var g = GameObject.Find(n); if (g == null) { Debug.Log("REARPROBE missing " + n); continue; }
            Debug.Log("REARPROBE " + n + " pos=" + g.transform.position.ToString("F3") + " rot=" + g.transform.eulerAngles.ToString("F1") + " scale=" + g.transform.lossyScale.ToString("F3") + " layer=" + g.layer);
        }
        var d = Object.FindAnyObjectByType<CabPassageDoor>();
        if (d != null) Debug.Log("REARPROBE door " + GetPath(d.transform) + " pos=" + d.transform.position.ToString("F3") + " rot=" + d.transform.eulerAngles.ToString("F1"));
        var cam = Camera.main; if (cam != null) Debug.Log("REARPROBE cam " + cam.transform.position.ToString("F3") + " parent=" + (cam.transform.parent ? cam.transform.parent.name : "-"));
        EditorApplication.Exit(0);
    }

    public static void ConsoleProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds;
            if (b.center.z < -0.7f || b.center.z > 0.75f || b.center.x < -1.0f || b.center.x > 1.5f || b.center.y < 0.55f || b.center.y > 1.6f || b.size.magnitude > 2.5f) continue;
            sb.AppendLine(GetPath(r.transform) + " | c=" + b.center.ToString("F3") + " s=" + b.size.ToString("F3") + " | mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null"));
        }
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Dir + "/console_probe.txt", sb.ToString());
        EditorApplication.Exit(0);
    }

    // Same cameras for BEFORE and AFTER (day, lamps off; night, cab lamp preset 1). Names are fixed so make_compare can pair them.
    static readonly (string n, Vector3 p, Vector3 d, float fov)[] Views =
    {
        ("overview",   new Vector3(0.00f, 1.35f, 0.30f), new Vector3(0.00f, -0.03f, 1f), 88),
        ("from_seat",  new Vector3(0.65f, 1.45f, 1.00f), new Vector3(-0.20f, -0.10f, 1f), 100),
        ("panelA",     new Vector3(0.85f, 1.50f, 1.05f), new Vector3(0.00f, -0.12f, 1f), 62),
        ("panelA_low", new Vector3(1.00f, 1.20f, 1.00f), new Vector3(0.05f, -0.45f, 1f), 70),
        ("door",       new Vector3(0.00f, 1.40f, 1.00f), new Vector3(0.00f, -0.02f, 1f), 60),
        ("panelB",     new Vector3(-0.85f, 1.45f, 1.00f), new Vector3(0.00f, -0.05f, 1f), 66),
        ("panelB_low", new Vector3(-0.80f, 1.20f, 0.95f), new Vector3(0.00f, -0.40f, 1f), 70),
        ("top",        new Vector3(0.00f, 1.55f, 1.10f), new Vector3(0.00f, 0.55f, 1f), 85),
        ("desk",       new Vector3(0.55f, 1.40f, 0.85f), new Vector3(-0.10f, -0.55f, -1f), 68),
        ("desk_right", new Vector3(0.05f, 1.40f, 0.60f), new Vector3(0.45f, -0.55f, -1f), 62),
    };

    public static void ShotsBefore() { Directory.CreateDirectory(Dir); EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath); RunShots("before"); ConsoleProbe(); }
    public static void ShotsAfter() { Shots("after"); }
    static void Shots(string tag)
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        RunShots(tag);
        EditorApplication.Exit(0);
    }
    static void RunShots(string tag)
    {
        var cam = Camera.main; cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .03f;
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        day.UseSkyInstance(); AtoRenderQualityAccessPublic.Set(true);
        foreach (var night in new[] { false, true })
        {
            day.SetHour(night ? 22f : 12f); day.SetView(0);
            lamps.AllOff(); if (night) lamps.SetCabPreset(1);
            foreach (var v in Views)
            {
                cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.d); cam.fieldOfView = v.fov;
                AtoLightReview.Shoot(cam, Dir + "/" + tag + "_" + (night ? "night_" : "day_") + v.n + ".png");
            }
        }
        AtoRenderQualityAccessPublic.Set(false);
    }
}

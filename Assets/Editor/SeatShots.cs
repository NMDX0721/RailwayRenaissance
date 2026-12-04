using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Same-camera before/after close-ups of the driver seat (env SS_TAG = before|after). Writes tools/ato_track/review/cab/seat_<tag>_<day|night>_<view>.png
public static class SeatShots
{
    const string Dir = "tools/ato_track/review/cab";

    // view: name, camera offset in the seat pivot's local frame, look-at offset (pivot local), fov
    static readonly (string n, Vector3 cam, Vector3 look, float fov)[] Views =
    {
        ("head", new Vector3(.28f, 1.30f, -.42f), new Vector3(0f, 1.17f, .26f), 38),
        ("back", new Vector3(.20f, 1.05f, -.75f), new Vector3(0f, .80f, .24f), 45),
        ("arm", new Vector3(.62f, .95f, -.45f), new Vector3(.18f, .64f, .12f), 42),
        ("side", new Vector3(-1.10f, .60f, .0f), new Vector3(0f, .50f, 0f), 42),
        ("base", new Vector3(-.95f, .14f, .0f), new Vector3(0f, .14f, 0f), 40),
    };

    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(Dir);
        var tag = System.Environment.GetEnvironmentVariable("SS_TAG") ?? "shot";
        var cam = Camera.main; cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f;
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        var pivot = GameObject.Find("Driver_Seat_Pivot"); if (pivot == null) { Debug.Log("SEATSHOTS no pivot"); EditorApplication.Exit(1); return; }
        day.UseSkyInstance(); AtoRenderQualityAccessPublic.Set(true);
        foreach (var mode in new[] { "day", "night" })
        {
            if (mode == "day") { day.SetHour(12f); day.SetView(0); lamps.AllOff(); } else { day.SetHour(22f); lamps.AllOff(); lamps.SetCabPreset(2); }
            foreach (var v in Views)
            {
                cam.transform.position = pivot.transform.TransformPoint(v.cam);
                cam.transform.rotation = Quaternion.LookRotation(pivot.transform.TransformPoint(v.look) - cam.transform.position); cam.fieldOfView = v.fov;
                AtoLightReview.Shoot(cam, Dir + "/seat_" + tag + "_" + mode + "_" + v.n + ".png");
                Debug.Log("SEATSHOTS " + tag + " " + mode + " " + v.n + " cam=" + cam.transform.position.ToString("F2"));
            }
        }
        AtoRenderQualityAccessPublic.Set(false);
        EditorApplication.Exit(0);
    }
}

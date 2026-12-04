using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Extra renders for the car 2 / gangway / car 3 vestibule jobs. Batch: Car2ExtReview.Shoot (tag via env EXT_TAG, default "a")
public static class Car2ExtReview
{
    const string Dir = "tools/ato_track/review/car2counter";
    static Camera cam;
    static void S(string name, Vector3 p, Vector3 look, float fov) { cam.transform.position = p; cam.transform.rotation = Quaternion.LookRotation(look - p); cam.fieldOfView = fov; AtoLightReview.Shoot(cam, Dir + "/" + name + ".png"); }
    public static void Shoot()
    {
        string tag = System.Environment.GetEnvironmentVariable("EXT_TAG") ?? "a";
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        day.SetHour(12f); day.SetView(2); lamps.AllOff();
        S(tag + "_ext_car2_lower_edge", new Vector3(5.2f, .55f, 30f), new Vector3(-1.5f, .35f, 30f), 28);
        S(tag + "_ext_car2_lower_edge_close", new Vector3(3.2f, .45f, 24.9f), new Vector3(1.46f, .25f, 24.6f), 40);
        S(tag + "_ext_car2_lower_edge_close_b", new Vector3(3.2f, .45f, 36.8f), new Vector3(1.46f, .25f, 36.5f), 40);
        day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        var rlt = Object.FindAnyObjectByType<SaloonReadingLights>(); if (rlt != null) rlt.Refresh();
        var ag = Object.FindAnyObjectByType<SaloonAmbientGlow>(); if (ag != null) ag.Refresh();
        foreach (var d in Object.FindObjectsByType<GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.SnapOpen(true);
        S(tag + "_gangway_car2_rear_open", new Vector3(0f, 1.35f, 39.3f), new Vector3(0f, 1.0f, 41.3f), 62);
        S(tag + "_gangway_car2_rear_open_wide", new Vector3(.15f, 1.5f, 38.7f), new Vector3(0f, 1.0f, 41.4f), 75);
        S(tag + "_gangway_bellows_closeup", new Vector3(.55f, 1.3f, 40.4f), new Vector3(0f, 1.1f, 41.3f), 55);
        foreach (var d in Object.FindObjectsByType<GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.SnapOpen(false);
        S(tag + "_gangway_door_leaf_closed", new Vector3(.2f, 1.4f, 39.2f), new Vector3(0f, 1.1f, 40.5f), 60);
        // car 1 rear lobby (reference for the vestibule fix) and car 3's mirrored lobby
        S(tag + "_vestibule_car1_ref", new Vector3(0f, 1.4f, 17.4f), new Vector3(-1.4f, 1.0f, 17.6f), 70);
        S(tag + "_vestibule_car3_side", new Vector3(0f, 1.4f, 43.18f), new Vector3(-1.4f, 1.0f, 42.98f), 70);
        S(tag + "_vestibule_car3_side_R", new Vector3(0f, 1.4f, 43.18f), new Vector3(1.4f, 1.0f, 42.98f), 70);
        S(tag + "_vestibule_car1_ref_R", new Vector3(0f, 1.4f, 17.4f), new Vector3(1.4f, 1.0f, 17.6f), 70);
        EditorApplication.Exit(0);
    }
}

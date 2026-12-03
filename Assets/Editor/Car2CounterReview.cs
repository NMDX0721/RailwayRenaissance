using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Acceptance renders for the car 2 tail counter / mouse corner (night, saloon lights on). Batch: Car2CounterReview.Shoot
public static class Car2CounterReview
{
    const string Dir = "tools/ato_track/review/car2counter";
    static Camera cam;
    static void S(string name, Vector3 p, Vector3 look, float fov) { cam.transform.position = p; cam.transform.rotation = Quaternion.LookRotation(look - p); cam.fieldOfView = fov; AtoLightReview.Shoot(cam, Dir + "/" + name + ".png"); }
    static void Setup(bool night)
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        if (night) { day.SetHour(12f); day.SetView(2);  /* daytime backdrop (user preference), saloon lamps still on */ lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); }
        else { day.SetHour(12f); day.SetView(2); lamps.AllOff(); }
        var rlt = Object.FindAnyObjectByType<SaloonReadingLights>(); if (rlt != null) rlt.Refresh();
        var ag = Object.FindAnyObjectByType<SaloonAmbientGlow>(); if (ag != null) ag.Refresh();
        foreach (var d in Object.FindObjectsByType<GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.SnapOpen(false);
    }
    public static void Shoot()
    {
        Setup(true);
        S("1_counter_overview", new Vector3(.55f, 1.45f, 38.55f), new Vector3(-.85f, 1.0f, 39.85f), 70);
        S("2_from_saloon_toward_stall", new Vector3(.05f, 1.45f, 37.4f), new Vector3(-.6f, 1.1f, 40f), 62);
        S("3_counter_top_closeup", new Vector3(.15f, 1.45f, 39.35f), new Vector3(-.8f, 1.15f, 39.8f), 45);
        S("4_shelves_sign", new Vector3(-.15f, 1.55f, 39.0f), new Vector3(-1.1f, 1.65f, 39.9f), 50);
        S("5_fridge_and_base", new Vector3(.3f, .9f, 38.2f), new Vector3(-.8f, .5f, 39.3f), 55);
        S("6_luggage_rack", new Vector3(-.2f, 1.3f, 39.1f), new Vector3(1.1f, .55f, 39.5f), 65);
        S("7_mouse_corner_rack", new Vector3(.35f, .38f, 40.0f), new Vector3(1.2f, .12f, 39.2f), 60);
        S("8_mouse_wheel", new Vector3(.45f, .45f, 38.65f), new Vector3(1.2f, .2f, 39.65f), 55);
        S("9_mouse_counter_hole_flags", new Vector3(.15f, .3f, 38.7f), new Vector3(-.45f, .08f, 39.3f), 55);
        S("10_mouse_hole_threshold", new Vector3(-.1f, .35f, 39.2f), new Vector3(.62f, .08f, 40.44f), 55);
        S("11_stall_wide_dusk", new Vector3(1.0f, 1.7f, 38.4f), new Vector3(-.9f, .8f, 39.9f), 80);
        S("12_pendant_lighting_boundary", new Vector3(0f, 1.35f, 36.8f), new Vector3(-.2f, 1.7f, 40.2f), 75);
        S("13_souvenirs_fridge_top", new Vector3(.3f, 1.35f, 38.2f), new Vector3(-1.1f, .95f, 38.9f), 55);
        // flip sweep: the last seat row swivelled round against the fridge / rack
        float reach = 0f;
        foreach (var sw in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sw.name != "Seat_Swivel" || sw.position.z < 35.9f || sw.position.z > 37f) continue;
            var piv = sw.position;
            foreach (var r in sw.GetComponentsInChildren<Renderer>(true))
                for (int a = 0; a <= 180; a += 10)
                    foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                    {
                        var c = r.bounds.center + Vector3.Scale(r.bounds.extents, new Vector3(sx, sy, sz));
                        var q = piv + Quaternion.Euler(0, a, 0) * (c - piv); reach = Mathf.Max(reach, q.z);
                    }
        }
        Debug.Log("FLIP last-row seat sweep reaches z=" + reach.ToString("F2") + "; fridge starts z=" + (38.92f - .25f).ToString("F2") + ", luggage rack z=38.78 -> clearance " + (38.67f - reach).ToString("F2") + " m");
        foreach (var sw in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (sw.name == "Seat_Swivel" && sw.position.z > 35.9f && sw.position.z < 37f) sw.RotateAround(sw.position, Vector3.up, 180f);
        S("14_last_row_flipped_vs_fridge_rack", new Vector3(.5f, 1.45f, 38.55f), new Vector3(-.6f, .8f, 36.8f), 75);
        S("15_last_row_flipped_vs_rack_side", new Vector3(-.2f, 1.2f, 38.3f), new Vector3(1.0f, .6f, 37.0f), 75);
        EditorApplication.Exit(0);
    }

    // car 1 main cab mouse traces + the same spots in car 3's rotated copy (world = rotate 180 degrees about x=0, z=30.29)
    public static void ShootCab()
    {
        Setup(true);
        var lamps = Object.FindAnyObjectByType<CabInteriorLighting>(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { }
        var mirror = (System.Func<Vector3, Vector3>)(v => new Vector3(-v.x, v.y, 60.58f - v.z));
        var views = new (string n, Vector3 p, Vector3 l, float f)[]
        {
            ("c1_platform_ladder", new Vector3(-.95f, .75f, .85f), new Vector3(-.3f, .45f, .0f), 60),
            ("c2_gnaw_marks", new Vector3(.05f, .85f, .85f), new Vector3(-.07f, .67f, .32f), 38),
            ("c3_nest", new Vector3(-.55f, .85f, .55f), new Vector3(-.96f, .08f, -.30f), 60),
            ("c4_signal_flags", new Vector3(.05f, 1.1f, 1.0f), new Vector3(-.17f, .88f, .30f), 38),
            ("c5_mouse_door", new Vector3(-.05f, .55f, 3.25f), new Vector3(-.62f, .14f, 2.08f), 50),
            ("c6_mouse_door_close", new Vector3(-.35f, .35f, 2.75f), new Vector3(-.62f, .14f, 2.08f), 35),
            ("c7_cab_overview", new Vector3(.3f, 1.55f, 1.6f), new Vector3(-.5f, .55f, -.1f), 80),
        };
        foreach (var v in views) S(v.n, v.p, v.l, v.f);
        foreach (var v in views) S("car3_" + v.n, mirror(v.p), mirror(v.l), v.f);
        EditorApplication.Exit(0);
    }
}

using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 0721 acceptance shots: night cab (instrument light only), saloon fully lit, exterior headlights at night. Batch: LightingAcceptance.Shoot
public static class LightingAcceptance
{
    public static void Shoot()
    {
        string dir = "tools/ato_track/review/lighting0721"; Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true); day.SetHour(22f);
        // 1 night cab: every room light off, only the instrument backlight
        lamps.AllOff(); lamps.SetInstrumentDimmer(.55f);
        day.SetView(0); AtoLightReview.Shoot(cam, dir + "/1_cab_night_instruments_only.png");
        // 2 saloon fully lit
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        var ag = Object.FindAnyObjectByType<SaloonAmbientGlow>(); if (ag != null) ag.Refresh();
        cam.transform.position = new Vector3(.45f, 1.12f, 2.35f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.04f, -.02f, 1f)); cam.fieldOfView = 72;
        AtoLightReview.Shoot(cam, dir + "/2_saloon_all_on.png");
        // 3 exterior at night: night-mode headlights + marker lights
        lamps.AllOff();
        foreach (var ext in Object.FindObjectsByType<CabExteriorLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (ext.transform.root.name != "Car3_Tail") { ext.SetMode(ExteriorLightMode.Bright); ext.SetMarker(true); }
        cam.transform.position = new Vector3(.9f, 2.3f, -15f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.9f, -1.0f, 15f)); cam.fieldOfView = 50;
        AtoLightReview.Shoot(cam, dir + "/3_exterior_headlights_front.png");
        cam.transform.position = new Vector3(4f, 3.2f, -9f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-3.4f, -2.1f, 9f)); cam.fieldOfView = 55;
        AtoLightReview.Shoot(cam, dir + "/3a_exterior_headlights_front_high.png");
        cam.transform.position = new Vector3(5.5f, 1.9f, 2.5f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-5.5f, -.8f, -9f)); cam.fieldOfView = 70;
        AtoLightReview.Shoot(cam, dir + "/3_exterior_headlights_night.png");
        cam.transform.position = new Vector3(2.6f, 1.5f, -5.2f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-2.6f, .55f, 5.2f)); cam.fieldOfView = 40;
        AtoLightReview.Shoot(cam, dir + "/3b_exterior_nose_lamps.png");
        cam.transform.position = new Vector3(5.2f, 1.7f, 4.2f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-5.2f, -.35f, -1.2f)); cam.fieldOfView = 42;
        AtoLightReview.Shoot(cam, dir + "/3c_destination_board.png");
        cam.transform.position = new Vector3(-.2f, .95f, -2.2f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(1.05f, -.2f, 1.5f)); cam.fieldOfView = 26;
        AtoLightReview.Shoot(cam, dir + "/3d_lower_lamp_closeup.png");
        cam.transform.position = new Vector3(3.6f, 1.2f, 3.0f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-2.1f, -.22f, 0f)); cam.fieldOfView = 24;
        AtoLightReview.Shoot(cam, dir + "/3e_destination_board_closeup.png");
        cam.transform.position = new Vector3(7.5f, 1.4f, 4.5f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-4.5f, -.45f, -1.5f)); cam.fieldOfView = 30;
        AtoLightReview.Shoot(cam, dir + "/3f_destination_board_far.png");
        EditorApplication.Exit(0);
    }
}

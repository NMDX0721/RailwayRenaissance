using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Saloon / cab end-wall structures (rear pantry + cabinets + info screen + control panel + luggage rack, front end-wall tidy).
// Models: tools/cab/build_end_structures.py -> Assets/Models/Cab/Upgrade/EndStructures.fbx. Separate file from CabUpgrade / toilet scripts on purpose.
public static class EndStructures
{
    const string Dir = "tools/ato_track/review/ends";

    // Same cameras before / after (night, saloon lamps on).
    static readonly (string n, Vector3 p, Vector3 look, float fov)[] Views =
    {
        ("rear_wide", new Vector3(0f, 1.45f, 11.9f), new Vector3(-.35f, 1.30f, 15.9f), 62),
        ("rear_left_close", new Vector3(.35f, 1.50f, 13.3f), new Vector3(-1.05f, 1.40f, 15.55f), 55),
        ("rear_left_oblique", new Vector3(.20f, 1.55f, 14.6f), new Vector3(-1.15f, 1.50f, 15.60f), 62),
        ("vest_left_a", new Vector3(-.10f, 1.50f, 16.0f), new Vector3(-1.2f, 1.30f, 18.3f), 70),
        ("vault_strip", new Vector3(-.15f, 1.50f, 12.2f), new Vector3(.10f, 2.25f, 15.2f), 58),
        ("rack_end_l", new Vector3(.30f, 1.45f, 13.6f), new Vector3(-1.05f, 2.05f, 15.5f), 60),
        ("rack_end_r", new Vector3(-.30f, 1.45f, 13.6f), new Vector3(1.05f, 2.05f, 15.5f), 60),
        ("rack_in", new Vector3(.75f, 1.25f, 7.0f), new Vector3(-1.1f, 1.95f, 8.6f), 60),
        ("rack_in_r", new Vector3(-.75f, 1.25f, 7.0f), new Vector3(1.1f, 1.95f, 8.6f), 60),
        ("pantry_sign", new Vector3(-.15f, 1.35f, 17.60f), new Vector3(-1.4f, 1.0f, 18.70f), 55),
        ("corridor_long", new Vector3(-.30f, 1.45f, 15.2f), new Vector3(-.30f, 1.25f, 19.2f), 52),
        ("eave_a", new Vector3(-.45f, 1.55f, 16.2f), new Vector3(.55f, 2.15f, 17.6f), 55),
        ("eave_b", new Vector3(-.50f, 1.70f, 18.9f), new Vector3(.45f, 2.15f, 17.6f), 55),
        ("door_front", new Vector3(0f, 1.50f, 16.9f), new Vector3(0f, 1.15f, 19.2f), 46),
        ("door_oblique", new Vector3(-.62f, 1.55f, 17.6f), new Vector3(.05f, 1.05f, 19.2f), 52),
        ("door_sill", new Vector3(.25f, .85f, 18.2f), new Vector3(0f, .05f, 19.2f), 46),
        ("entry_r", new Vector3(.55f, 1.40f, 15.45f), new Vector3(-1.45f, 1.20f, 16.55f), 58),
        ("entry_l", new Vector3(-.55f, 1.40f, 15.45f), new Vector3(1.45f, 1.20f, 16.55f), 58),
        ("entry_front_r", new Vector3(.45f, 1.40f, 0.35f), new Vector3(-1.45f, 1.20f, 1.50f), 58),
        ("gang_in", new Vector3(0f, 1.45f, 17.4f), new Vector3(0f, 1.15f, 20.0f), 50),
        ("gang_bolt", new Vector3(.80f, 1.50f, 19.62f), new Vector3(.63f, 1.15f, 19.25f), 30),
        ("gang_lip", new Vector3(.30f, .45f, 19.75f), new Vector3(0f, .0f, 19.24f), 50),
        ("gang_mid", new Vector3(0f, 1.45f, 19.64f), new Vector3(0f, 1.30f, 22.60f), 62),
        ("gang_midback", new Vector3(0f, 1.40f, 19.64f), new Vector3(0f, 1.30f, 16.80f), 62),
        ("gang_floor", new Vector3(.35f, 1.10f, 18.7f), new Vector3(0f, .10f, 19.8f), 55),
        ("boiler_fix", new Vector3(-.30f, 1.30f, 17.75f), new Vector3(.32f, 1.30f, 18.73f), 45),
        ("seat_base", new Vector3(.05f, .40f, 2.15f), new Vector3(.62f, .22f, 2.88f), 55),
        ("seat_row", new Vector3(.05f, 1.25f, 1.75f), new Vector3(.85f, .60f, 2.95f), 60),
        ("boiler_close", new Vector3(-.30f, 1.45f, 17.05f), new Vector3(-1.40f, 1.45f, 17.98f), 55),
        ("vest_left_b", new Vector3(-.10f, 1.50f, 18.9f), new Vector3(-1.2f, 1.30f, 17.0f), 70),
        ("vest_door", new Vector3(-.10f, 1.50f, 16.1f), new Vector3(.9f, 1.15f, 17.9f), 62),
        ("wc_door", new Vector3(-.30f, 1.40f, 17.55f), new Vector3(.41f, 1.10f, 18.15f), 62),
        ("wc_door_handle", new Vector3(-.05f, 1.25f, 17.75f), new Vector3(.41f, 1.0f, 18.18f), 45),
        ("corner_a", new Vector3(-.60f, 1.45f, 15.7f), new Vector3(.25f, 1.55f, 17.7f), 50),
        ("corner_top", new Vector3(-.20f, 1.65f, 15.9f), new Vector3(.70f, 2.15f, 17.45f), 50),
        ("bay_corridor", new Vector3(-.55f, 1.40f, 17.75f), new Vector3(.29f, 1.30f, 18.60f), 55),
        ("bay_wide", new Vector3(-.60f, 1.55f, 17.20f), new Vector3(.30f, 1.20f, 18.80f), 60),
        ("bay_basin", new Vector3(-.40f, 1.20f, 18.20f), new Vector3(.29f, .85f, 18.90f), 55),
        ("sign_close", new Vector3(-.25f, 1.85f, 17.35f), new Vector3(.39f, 2.12f, 17.96f), 38),
        ("louvre", new Vector3(-.15f, .55f, 17.55f), new Vector3(.39f, .31f, 17.96f), 40),
        ("rack_L", new Vector3(.35f, 1.25f, 7.6f), new Vector3(-1.05f, 1.95f, 9.2f), 62),
        ("rack_R", new Vector3(-.35f, 1.25f, 7.6f), new Vector3(1.05f, 1.95f, 9.2f), 62),
        ("rack_high", new Vector3(-.55f, 1.65f, 6.0f), new Vector3(1.05f, 2.0f, 8.2f), 58),
        ("front_wide", new Vector3(0f, 1.45f, 6.4f), new Vector3(0f, 1.30f, 2.0f), 62),
        ("front_left_close", new Vector3(.35f, 1.50f, 4.1f), new Vector3(-1.05f, 1.40f, 2.05f), 55),
        ("front_right_close", new Vector3(-.35f, 1.50f, 4.1f), new Vector3(1.05f, 1.40f, 2.05f), 55),
    };

    internal static (Camera cam, CabDaylightEnvironment day, CabInteriorLighting lamps) Setup()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(Dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccessPublic.Set(true);
        day.SetHour(22f); day.SetView(1); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        var rlt = Object.FindAnyObjectByType<SaloonReadingLights>(); if (rlt != null) rlt.Refresh();
        return (cam, day, lamps);
    }

    static void Shoot(Camera cam, string tag)
    {
        foreach (var v in Views)
        {
            cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); cam.fieldOfView = v.fov;
            AtoLightReview.Shoot(cam, Dir + "/" + tag + "_" + v.n + ".png");
        }
    }

    public static void ShotsBefore() { var s = Setup(); Shoot(s.cam, "before"); AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0); }
    public static void ShotHide()
    {
        var s = Setup(); var names = new System.Collections.Generic.HashSet<string>((System.Environment.GetEnvironmentVariable("HIDE") ?? "").Split(','));
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (names.Contains(r.name)) r.enabled = false;
        var v = Views[2]; var vn = System.Environment.GetEnvironmentVariable("VIEW"); if (!string.IsNullOrEmpty(vn)) foreach (var vv in Views) if (vv.n == vn) v = vv; s.cam.transform.position = v.p; s.cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); s.cam.fieldOfView = v.fov;
        AtoLightReview.Shoot(s.cam, Dir + "/hide_test.png"); AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void DiagBoard()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var box = new Bounds(new Vector3(-1.2f, .6f, 18.4f), new Vector3(.8f, 1.2f, 1.0f));
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.bounds.Intersects(box) && r.bounds.size.x < 1.2f) Debug.Log("BOARD " + r.name + " parent=" + (r.transform.parent != null ? r.transform.parent.name : "-") + " c=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2"));
        EditorApplication.Exit(0);
    }
    static string HPath(Transform t) { var n = t.name; while (t.parent != null) { t = t.parent; n = t.name + "/" + n; } return n; }
    public static void ShotsGang()
    {
        var s = Setup();
        foreach (var d in Object.FindObjectsByType<RailwayRenaissance.Cab.GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.SnapOpen(System.Environment.GetEnvironmentVariable("GANG") != "closed");
        var stub = GameObject.Find("Gangway_Stub_Door") ?? GameObject.Find("Car2_Intermediate"); var link = Object.FindAnyObjectByType<RailwayRenaissance.Cab.GangwayLink>(FindObjectsInactive.Include);
        string tag = "gang";
        { string hide = System.Environment.GetEnvironmentVariable("HIDE"); if (!string.IsNullOrEmpty(hide)) { var hs = new System.Collections.Generic.HashSet<string>(hide.Split(',')); foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (hs.Contains(r.name) && r.GetComponentInParent<RailwayRenaissance.Cab.CabInteriorLighting>(true) != null && r.bounds.center.z > 18.9f && r.bounds.center.z < 19.5f) { r.enabled = false; Debug.Log("HID " + HPath(r.transform)); } tag = "gangh_" + hide.Replace(",", "+"); } }
        if (System.Environment.GetEnvironmentVariable("GANG") == "bend" && stub != null)
        {   // second car yawed 7 degrees and shifted sideways/up, as on a curve: the tunnel must bend and stay connected
            stub.transform.position += new Vector3(.22f, .03f, 0f); stub.transform.RotateAround(new Vector3(0f, 0f, 19.64f), Vector3.up, 7f); tag = "gangbend";
        }
        if (link != null) link.Pose();
        { var all = Object.FindObjectsByType<RailwayRenaissance.Cab.GangwayLink>(FindObjectsInactive.Include, FindObjectsSortMode.None); int act = 0; if (link != null) foreach (var r in link.rings) if (r != null && r.gameObject.activeSelf) act++; Debug.Log("GANGDIAG env=" + System.Environment.GetEnvironmentVariable("GANG") + " stubPos=" + (stub != null ? stub.transform.position.ToString("F2") : "-") + " links=" + all.Length + " stub=" + (stub != null) + " activeRings=" + act + " A=" + (link != null && link.endA != null ? link.endA.position.ToString("F2") : "-") + " B=" + (link != null && link.endB != null ? link.endB.position.ToString("F2") : "-") + " path=" + (link != null ? HPath(link.transform) : "-")); }
        
        foreach (var v in Views) if (v.n.StartsWith("gang_")) { s.cam.transform.position = v.p; s.cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); s.cam.fieldOfView = v.fov; if (link != null) link.Pose(); AtoLightReview.Shoot(s.cam, Dir + "/" + tag + "_" + v.n.Substring(5) + ".png"); }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void DiagDoor()
    {
        Setup();
        foreach (var d in Object.FindObjectsByType<RailwayRenaissance.Cab.GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (d.GetComponentInParent<RailwayRenaissance.Cab.CabInteriorLighting>(true) == null) continue;
            foreach (bool o in new[] { false, true })
            {
                d.SnapOpen(o);
                foreach (var r in d.leaf.GetComponentsInChildren<Renderer>(true)) Debug.Log("DOORDIAG open=" + o + " " + r.name + " c=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2"));
            }
            d.SnapOpen(true); Debug.Log("DOORDIAG offset=" + d.openOffset + " leafParent=" + HPath(d.leaf));
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(d.leaf)) continue;
                var b = r.bounds; if (b.max.z > 19.0f && b.min.z < 19.35f && b.min.x < -.3f && b.max.x > -1.7f && b.size.x < 3f && b.max.y > .1f && r.gameObject.activeInHierarchy) Debug.Log("DOORDIAG near " + HPath(r.transform) + " c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2"));
            }
        }
        EditorApplication.Exit(0);
    }
    public static void PickFloor()
    {
        var s = Setup();
        foreach (var d in Object.FindObjectsByType<RailwayRenaissance.Cab.GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.SnapOpen(true);
        var link = Object.FindAnyObjectByType<RailwayRenaissance.Cab.GangwayLink>(FindObjectsInactive.Include); if (link != null) link.Pose();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null && mf.GetComponent<Renderer>() != null && mf.GetComponent<Renderer>().enabled) { var b = mf.GetComponent<Renderer>().bounds; if (b.max.z > 17f && b.min.z < 21f && Mathf.Abs(b.center.x) < 2f) mf.gameObject.AddComponent<MeshCollider>(); }
        Physics.SyncTransforms();
        var pv = System.Environment.GetEnvironmentVariable("PICKVIEW") ?? "gang_floor"; if (pv == "lobby_c2_fwd") { s.cam.transform.position = new Vector3(0f, 1.5f, 20.7f); s.cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.3f, 25f) - new Vector3(0f, 1.5f, 20.7f)); s.cam.fieldOfView = 75f; } else { var v = System.Array.Find(Views, w => w.n == pv); s.cam.transform.position = v.p; s.cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); s.cam.fieldOfView = v.fov; }
        foreach (var px in System.Array.ConvertAll((System.Environment.GetEnvironmentVariable("PICKPX") ?? "200,300").Split(';'), q => new Vector2(float.Parse(q.Split(',')[0]), float.Parse(q.Split(',')[1]))))
        {
            var ray = s.cam.ViewportPointToRay(new Vector3(px.x / 1600f, 1f - px.y / 900f, 0));
            Debug.Log("PICK " + px + " -> " + (Physics.Raycast(ray, out var h, 20f) ? HPath(h.transform) + " pt=" + h.point.ToString("F2") + " n=" + h.normal.ToString("F2") : "none"));
        }
        EditorApplication.Exit(0);
    }
    public static void ShotsCutscene()
    {
        var s = Setup();
        foreach (var d in Object.FindObjectsByType<RailwayRenaissance.Cab.GangwayDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.SnapOpen(true);
        var fx = Object.FindAnyObjectByType<RailwayRenaissance.Cab.GangwayWormholeFX>(FindObjectsInactive.Include); var link = fx != null ? fx.link : null;
        if (fx == null) { Debug.LogError("CUTSCENE no FX"); EditorApplication.Exit(1); return; }
        s.cam.transform.SetParent(null); s.cam.transform.position = new Vector3(0f, 1.42f, 17.2f); s.cam.transform.rotation = Quaternion.LookRotation(new Vector3(.25f, -.05f, 1f)); s.cam.fieldOfView = 55f;
        fx.ForgetFov(); fx.Begin(s.cam);
        foreach (float t in new[] { 0f, 2f, 3.2f, 3.7f, 4.6f, 6f, 8f, 10f, 11.3f, 12.5f, 14f })
        {
            fx.EvaluateAt(Mathf.Min(t, 13.99f), s.cam); if (link != null) link.Pose();
            Debug.Log("CUTSCENE t=" + t + " level=" + fx.Level.ToString("F2") + " pos=" + s.cam.transform.position.ToString("F2") + " fov=" + s.cam.fieldOfView.ToString("F1"));
            AtoLightReview.Shoot(s.cam, Dir + "/cut_" + t.ToString("00.0", System.Globalization.CultureInfo.InvariantCulture) + ".png");
        }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void DiagPanel()
    {
        Setup();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.size.x > .7f && b.size.x < 1.6f && b.size.y > .15f && b.size.y < .6f && b.size.z < .35f && b.center.y > 1.7f && r.gameObject.activeInHierarchy)
                Debug.Log("PANEL " + HPath(r.transform) + " c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
        }
        EditorApplication.Exit(0);
    }
    public static void ShotsPanel()
    {
        var s = Setup(); string tag = System.Environment.GetEnvironmentVariable("PANELTAG") ?? "panel";
        s.cam.transform.SetParent(null);
        foreach (var (n, p, l, f) in new[] { ("a", new Vector3(0f, 1.55f, 7.2f), new Vector3(0f, 2.15f, 2.03f), 38f), ("b", new Vector3(.9f, 1.5f, 4.6f), new Vector3(0f, 2.2f, 2.03f), 45f), ("c", new Vector3(0f, 1.5f, 27.5f), new Vector3(0f, 2.15f, 23.36f), 42f) })
        { s.cam.transform.position = p; s.cam.transform.rotation = Quaternion.LookRotation(l - p); s.cam.fieldOfView = f; AtoLightReview.Shoot(s.cam, Dir + "/" + tag + "_" + n + ".png"); }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void DiagLobbyDiff()
    {
        Setup();
        foreach (var (tag, z0, z1) in new[] { ("C1", 15.8f, 19.25f), ("C2", 20.1f, 23.55f) })
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var b = r.bounds; if (!r.gameObject.activeInHierarchy || b.center.z < z0 || b.center.z > z1 || b.size.z > 4f) continue;
                bool car2 = HPath(r.transform).Contains("Car2_Intermediate"); if ((tag == "C2") != car2) continue;
                if (Mathf.Abs(b.center.x) < .7f && b.center.y < 2.0f) continue;
                string rel = (tag == "C1") ? b.center.z.ToString("F2") : (b.center.z - 21.30f).ToString("F2");
                Debug.Log("LOBBY " + tag + " " + r.name + " x=" + b.center.x.ToString("F2") + " y=" + b.center.y.ToString("F2") + " zrel=" + rel + " s=" + b.size.ToString("F2"));
            }
        EditorApplication.Exit(0);
    }
    public static void ShotsLobby()
    {
        var s = Setup(); string tag = System.Environment.GetEnvironmentVariable("LOBTAG") ?? "lobby";
        s.cam.transform.SetParent(null);
        foreach (var (n, p, l, f) in new[] {
            ("c2_left", new Vector3(0f, 1.5f, 21.3f), new Vector3(-1.4f, 1.3f, 22.6f), 80f), ("c2_right", new Vector3(0f, 1.5f, 21.3f), new Vector3(1.4f, 1.3f, 22.6f), 80f),
            ("c2_fwd", new Vector3(0f, 1.5f, 20.7f), new Vector3(0f, 1.3f, 25f), 75f), ("c2_back", new Vector3(0f, 1.5f, 24.5f), new Vector3(0f, 1.3f, 20.1f), 75f),
            ("c1_left", new Vector3(0f, 1.5f, 17.6f), new Vector3(-1.4f, 1.3f, 18.9f), 80f), ("c1_right", new Vector3(0f, 1.5f, 17.6f), new Vector3(1.4f, 1.3f, 18.9f), 80f) })
        { s.cam.transform.position = p; s.cam.transform.rotation = Quaternion.LookRotation(l - p); s.cam.fieldOfView = f; AtoLightReview.Shoot(s.cam, Dir + "/" + tag + "_" + n + ".png"); }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void DiagPartition()
    {
        Setup();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.name.StartsWith("Rear_Passenger_Partition") || r.name.StartsWith("Rear_Passenger_Door_Header"))
            {
                var m = r.sharedMaterial; Debug.Log("PART " + HPath(r.transform) + " mat=" + (m != null ? m.name + " sh=" + m.shader.name + " col=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-") : "null") + " b=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2") + " layer=" + r.gameObject.layer + " shadow=" + r.shadowCastingMode + " mesh=" + (r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.name + " nrm=" + r.GetComponent<MeshFilter>().sharedMesh.normals.Length + " tan=" + r.GetComponent<MeshFilter>().sharedMesh.tangents.Length + " n0=" + r.GetComponent<MeshFilter>().sharedMesh.normals[0].ToString("F2") : "-") + " scale=" + r.transform.lossyScale.ToString("F2"));
            }
        EditorApplication.Exit(0);
    }
    public static void DiagText()
    {
        Setup(); int n1 = 0, n2 = 0; string a = "", b = "";
        foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { if (!tm.text.Contains((char)10 + "") || !(tm.text.EndsWith("AB") || tm.text.EndsWith("CD"))) continue; if (HPath(tm.transform).Contains("Car2_Intermediate")) { n2++; if (b.Length < 60) b += tm.text.Replace((char)10 + "", "/") + " "; } else { n1++; if (a.Length < 60) a += tm.text.Replace((char)10 + "", "/") + " "; } }
        Debug.Log("SEATTXT car1=" + n1 + " [" + a + "] car2=" + n2 + " [" + b + "]");
        EditorApplication.Exit(0);
    }
    public static void DiagRoots()
    {
        Setup();
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            var rs = go.GetComponentsInChildren<Renderer>(true); var b = new Bounds(go.transform.position, Vector3.zero); bool any = false; foreach (var r in rs) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            int mb = 0; foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) mb++;
            Debug.Log("ROOT " + go.name + " children=" + go.transform.childCount + " rend=" + rs.Length + " mono=" + mb + " bz=[" + (any ? b.min.z.ToString("F1") + "," + b.max.z.ToString("F1") : "-") + "] bx=" + (any ? b.min.x.ToString("F1") + "," + b.max.x.ToString("F1") : "-") + " pos=" + go.transform.position.ToString("F1"));
        }
        var cb = GameObject.Find("CabInterior_Blockout");
        foreach (Transform c in cb.transform) { var rs = c.GetComponentsInChildren<Renderer>(true); var b = new Bounds(); bool any = false; foreach (var r in rs) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } int mb = c.GetComponentsInChildren<MonoBehaviour>(true).Length; Debug.Log("CB " + c.name + " rend=" + rs.Length + " mono=" + mb + " bz=[" + (any ? b.min.z.ToString("F1") + "," + b.max.z.ToString("F1") : "-") + "]"); }
        foreach (var c in cb.GetComponents<MonoBehaviour>()) Debug.Log("CBCOMP " + c.GetType().Name);
        EditorApplication.Exit(0);
    }
    public static void DiagMonos()
    {
        Setup(); var cb = GameObject.Find("CabInterior_Blockout"); var cnt = new System.Collections.Generic.SortedDictionary<string, int>();
        foreach (var m in cb.GetComponentsInChildren<MonoBehaviour>(true)) { string k = m == null ? "NULL" : m.GetType().Name; cnt[k] = cnt.TryGetValue(k, out var v) ? v + 1 : 1; }
        var sb = new System.Text.StringBuilder(); foreach (var kv in cnt) sb.Append(kv.Key + "=" + kv.Value + " "); Debug.Log("MONOS " + sb);
        EditorApplication.Exit(0);
    }
    public static void TestInterlock()
    {
        Setup(); var sb = new System.Text.StringBuilder(); bool ok = true;
        var doors = Object.FindObjectsByType<RailwayRenaissance.Cab.CabSideDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var es = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabEngineState>();
        sb.Append("doors=" + doors.Length + " "); foreach (var d0 in doors) RailwayRenaissance.Cab.CabDoorInterlock.Register(d0);   // OnEnable does not run in edit mode
        void Check(string n, bool c) { sb.Append(n + "=" + (c ? "ok" : "FAIL") + " "); if (!c) ok = false; }
        RailwayRenaissance.Cab.CabDoorInterlock.SpeedOverrideKmh = 0f;
        foreach (var d in doors) d.SetOpen(0);
        Check("closed_none_open", !RailwayRenaissance.Cab.CabDoorInterlock.AnySideDoorOpen);
        // a door is only registered while enabled in play; in edit mode the registry is filled by OnEnable of loaded objects
        doors[0].SetOpen(1f); Check("open_at_standstill", doors[0].OpenFraction > .99f);
        Check("open_door_seen", RailwayRenaissance.Cab.CabDoorInterlock.AnySideDoorOpen);
        Check("traction_blocked_door_open", RailwayRenaissance.Cab.CabDoorInterlock.TractionBlockReason != null);
        doors[0].SetOpen(0f);
        Check("closed_again", !RailwayRenaissance.Cab.CabDoorInterlock.AnySideDoorOpen && RailwayRenaissance.Cab.CabDoorInterlock.TractionBlockReason == null);
        RailwayRenaissance.Cab.CabDoorInterlock.SpeedOverrideKmh = 20f;
        doors[1].SetOpen(1f); Check("no_open_when_moving", doors[1].OpenFraction < .01f);
        Check("toggle_refused_when_moving", !doors[1].Toggle());
        RailwayRenaissance.Cab.CabDoorInterlock.SpeedOverrideKmh = 0f;
        Check("toggle_ok_standstill", doors[1].Toggle() && doors[1].OpenFraction > .99f);
        RailwayRenaissance.Cab.CabDoorInterlock.SpeedOverrideKmh = 20f;
        Check("close_allowed_when_moving", true); doors[1].SetOpen(0f); Check("closed_when_moving", doors[1].OpenFraction < .01f);
        RailwayRenaissance.Cab.CabDoorInterlock.SpeedOverrideKmh = -1f;
        Debug.Log("INTERLOCK " + sb + (ok ? "ALL_OK" : "HAS_FAIL")); EditorApplication.Exit(ok ? 0 : 5);
    }
    public static void TestChangeover()
    {
        Setup(); var sb = new System.Text.StringBuilder(); bool ok = true;
        void Check(string n, bool c) { sb.Append(n + "=" + (c ? "ok" : "FAIL") + " "); if (!c) ok = false; }
        var co = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabChangeover>(); Check("changeover_exists", co != null);
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        typeof(RailwayRenaissance.Cab.CabChangeover).GetProperty("Instance").GetSetMethod(true).Invoke(null, null == co ? null : new object[] { co });
        typeof(RailwayRenaissance.Cab.CabChangeover).GetMethod("Start", flags).Invoke(co, null);
        var ctrls = Object.FindObjectsByType<RailwayRenaissance.Cab.CabStartupControls>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        RailwayRenaissance.Cab.CabStartupControls c1 = null, c3 = null; foreach (var c in ctrls) { var rn = c.transform.root.name; if (rn == "Car3_Tail") c3 = c; else if (!rn.StartsWith("Car2")) c1 = c; }
        Check("two_cabs", c1 != null && c3 != null); sb.Append("ctrls=" + ctrls.Length + " "); foreach (var cc in ctrls) Debug.Log("CTRL " + HPath(cc.transform) + " z=" + cc.transform.position.z.ToString("F2"));
        var es = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabEngineState>();
        sb.Append("key1=" + c1.KeyInserted + " key3=" + c3.KeyInserted + " end=" + RailwayRenaissance.Cab.CabChangeover.ActiveEnd + " ");
        if (!c1.KeyInserted) c1.InsertKey();
        Check("start_end1", RailwayRenaissance.Cab.CabChangeover.ActiveEnd == 1 && !c3.KeyInserted);
        Check("key3_refused_while_key1_in", !c3.InsertKey() && !c3.KeyInserted);
        var t3 = new System.Collections.Generic.List<RailwayRenaissance.Cab.CabDrivingTarget>(); foreach (var t in Object.FindObjectsByType<RailwayRenaissance.Cab.CabDrivingTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.transform.root.name == "Car3_Tail") t3.Add(t);
        Check("tail_driving_targets", t3.Count >= 4);
        Check("tail_targets_locked_end1", !RailwayRenaissance.Cab.CabChangeover.Allows(3) && RailwayRenaissance.Cab.CabChangeover.Allows(1));
        Check("tail_throttle_refused", t3.Count > 0 && !t3.Find(t => t.Action == RailwayRenaissance.Cab.CabDrivingAction.Throttle).Activate());
        Check("remove_key1", c1.RemoveKey() && RailwayRenaissance.Cab.CabChangeover.ActiveEnd == 0);
        Check("insert_key3", c3.InsertKey() && RailwayRenaissance.Cab.CabChangeover.ActiveEnd == 3);
        Check("key1_refused_while_key3_in", !c1.InsertKey());
        Check("allow_flips", RailwayRenaissance.Cab.CabChangeover.Allows(3) && !RailwayRenaissance.Cab.CabChangeover.Allows(1));
        var lm = typeof(RailwayRenaissance.Cab.CabChangeover).GetMethod("LateUpdate", flags); lm.Invoke(co, null);
        var lights = Object.FindObjectsByType<RailwayRenaissance.Cab.CabExteriorLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        RailwayRenaissance.Cab.CabExteriorLighting fl = null, rl = null; foreach (var l in lights) { if (l.transform.root.name == "Car3_Tail") rl = l; else fl = l; }
        Check("two_light_controllers", fl != null && rl != null);
        Check("front_is_tail_when_end3_leads", fl.Mode == RailwayRenaissance.Cab.ExteriorLightMode.Tail);
        Check("driving_end3", es.DrivingEnd == 3);
        Check("reverser_label_flipped", es.GetReverserString() == "中立");
        Check("remove_key3", c3.RemoveKey() && RailwayRenaissance.Cab.CabChangeover.ActiveEnd == 0);
        lm.Invoke(co, null); Check("left_end_tail", rl.Mode == RailwayRenaissance.Cab.ExteriorLightMode.Tail);
        c1.InsertKey(); lm.Invoke(co, null); Check("back_to_end1_rear_tail", rl.Mode == RailwayRenaissance.Cab.ExteriorLightMode.Tail && es.DrivingEnd == 1);
        Debug.Log("CHANGEOVER " + sb + (ok ? "ALL_OK" : "HAS_FAIL")); EditorApplication.Exit(ok ? 0 : 5);
    }
    public static void DiagFrontEnd()
    {
        Setup();
        foreach (var (tag, z0, z1, off) in new[] { ("C1", 0.6f, 1.98f, 0f), ("C2", 21.9f, 23.28f, 21.3f) })
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var b = r.bounds; if (!r.gameObject.activeInHierarchy || b.center.z < z0 || b.center.z > z1 || b.size.z > 2.5f || b.size.x < .12f && b.size.y < .12f) continue;
                if ((tag == "C2") != HPath(r.transform).Contains("Car2_Intermediate")) continue;
                Debug.Log("FRONT " + tag + " " + r.name + " x=" + b.center.x.ToString("F2") + " y=" + b.center.y.ToString("F2") + " zrel=" + (b.center.z - off).ToString("F2") + " s=" + b.size.ToString("F2") + " p=" + (r.transform.parent != null ? r.transform.parent.name : "-"));
            }
        EditorApplication.Exit(0);
    }
    public static void DiagPlates()
    {
        Setup(); var sb = new System.Text.StringBuilder(); var seen = new System.Collections.Generic.HashSet<string>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = t.name; if (!(n.Contains("Plate") || n.Contains("Number") || n.Contains("Livery") || n.Contains("Emblem") || n.Contains("Logo"))) continue;
            if (n.StartsWith("Seat_Plate") || n.StartsWith("Row_Plate")) continue;
            string k = n + "@" + (t.parent != null ? t.parent.name : "");
            if (seen.Add(k)) sb.AppendLine("PLATE " + n + " parent=" + (t.parent != null ? t.parent.name : "-") + " pos=" + t.position.ToString("F2") + " tm=" + (t.GetComponent<TextMesh>() != null ? t.GetComponent<TextMesh>().text.Replace("\n", "|") : ""));
        }
        Debug.Log("PLATES\n" + sb); EditorApplication.Exit(0);
    }
    public static void SeatSweep()
    {
        var s = Setup(); var sb = new System.Text.StringBuilder();
        float worstX = 0f, worstZ = 0f; int n = 0;
        foreach (var rs in Object.FindObjectsByType<RailwayRenaissance.Cab.RotatingSeat>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rs.transform.position.z > 18f) continue;      // car 1 only (car 2 is a copy)
            var p = rs.transform.position; float rad = 0f, rz = 0f, rx = 0f;
            foreach (var mf in rs.GetComponentsInChildren<MeshFilter>(true))
            {   // real vertices, not bounds corners: the bounds of a part that sits at an angle overstate the sweep
                var vs = mf.sharedMesh != null ? mf.sharedMesh.vertices : new Vector3[0]; var m2w = mf.transform.localToWorldMatrix;
                foreach (var v in vs) { var w = m2w.MultiplyPoint3x4(v); float dx = w.x - p.x, dz = w.z - p.z; rad = Mathf.Max(rad, Mathf.Sqrt(dx * dx + dz * dz)); }
            }
            float reachX = Mathf.Abs(p.x) + rad; worstX = Mathf.Max(worstX, reachX); worstZ = Mathf.Max(worstZ, rad); n++;
            if (n <= 4) sb.AppendLine("SEATSWEEP " + rs.name + " pivot=" + p.ToString("F2") + " sweepRadius=" + rad.ToString("F3") + " reachX=" + reachX.ToString("F3"));
        }
        // window wall: innermost surface of the wall / sill / blind renderers at the window side
        float wall = 9f; foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (r.transform.position.z > 18f || r.bounds.size.y < .3f || r.bounds.center.y < .6f || r.bounds.center.y > 1.4f) continue; if (r.GetComponentInParent<RailwayRenaissance.Cab.RotatingSeat>() != null) continue; float inner = Mathf.Abs(r.bounds.center.x) - r.bounds.extents.x; if (Mathf.Abs(r.bounds.center.x) > 1.2f && r.bounds.extents.z > .3f) wall = Mathf.Min(wall, inner); }
        Debug.Log("SEATSWEEP seats=" + n + " worstReachX=" + worstX.ToString("F3") + " windowWallInnerX=" + wall.ToString("F3") + " clearance=" + (wall - worstX).ToString("F3") + " maxRadius=" + worstZ.ToString("F3") + " halfPitch=.550 " + sb);
        EditorApplication.Exit(0);
    }
    public static void ShotsSeat()
    {
        var s = Setup();
        bool flip = System.Environment.GetEnvironmentVariable("SEAT") == "flip";
        foreach (var r in Object.FindObjectsByType<RailwayRenaissance.Cab.RotatingSeat>(FindObjectsInactive.Include, FindObjectsSortMode.None)) r.Snap(flip);
        foreach (var v in Views) if (v.n.StartsWith("seat_")) { s.cam.transform.position = v.p; s.cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); s.cam.fieldOfView = v.fov; AtoLightReview.Shoot(s.cam, Dir + "/seat" + (flip ? "F" : "N") + "_" + v.n.Substring(5) + ".png"); }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void ShotsCar3()
    {
        var s = Setup();
        var views = new (string n, Vector3 p, Vector3 look, float fov)[] {
            ("out_side", new Vector3(7.5f, 2.4f, 51f), new Vector3(0f, 1.3f, 51f), 55),
            ("out_tail", new Vector3(6.5f, 2.2f, 64.5f), new Vector3(0f, 1.4f, 61f), 55),
            ("out_join", new Vector3(5.5f, 2.2f, 36f), new Vector3(0f, 1.4f, 42.5f), 55),
            ("cab_in", new Vector3(0f, 1.5f, 57.2f), new Vector3(0f, 1.3f, 60.5f), 70),
            ("in_back", new Vector3(0f, 1.45f, 44.2f), new Vector3(0f, 1.35f, 57f), 62),
            ("gap2", new Vector3(0f, 1.5f, 38.8f), new Vector3(0f, 1.2f, 42.5f), 60),
            ("cab_front", new Vector3(0f, 1.5f, 59.0f), new Vector3(0f, 1.35f, 61f), 75),
            ("cab_side", new Vector3(0.2f, 1.4f, 59.9f), new Vector3(-.9f, 1.0f, 59.2f), 75),
            ("numzoom", new Vector3(4.2f, 1.2f, 58.3f), new Vector3(1.47f, .65f, 58.33f), 40),
            ("lobby3", new Vector3(0f, 1.5f, 43.8f), new Vector3(0f, 1.15f, 41.3f), 60),
        };
        string only = System.Environment.GetEnvironmentVariable("C3VIEW");
        foreach (var v in views) { if (!string.IsNullOrEmpty(only) && v.n != only) continue; s.cam.transform.position = v.p; s.cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); s.cam.fieldOfView = v.fov; AtoLightReview.Shoot(s.cam, Dir + "/c3_" + v.n + ".png"); }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void ShotsCar2()
    {
        var s = Setup();
        var views = new (string n, Vector3 p, Vector3 look, float fov)[] {
            ("in_fwd", new Vector3(0f, 1.45f, 24.2f), new Vector3(0f, 1.35f, 38f), 62),
            ("in_back", new Vector3(0f, 1.45f, 38.0f), new Vector3(0f, 1.35f, 23.5f), 62),
            ("lobby_front", new Vector3(0f, 1.5f, 22.6f), new Vector3(0f, 1.15f, 20.2f), 60),
            ("lobby_rear", new Vector3(0f, 1.5f, 38.7f), new Vector3(0f, 1.15f, 40.9f), 60),
            ("out_side", new Vector3(7.5f, 2.4f, 30.5f), new Vector3(0f, 1.3f, 30.5f), 55),
            ("seat_row", new Vector3(.05f, 1.25f, 26.0f), new Vector3(.85f, .60f, 27.2f), 60),
            ("out_rearend", new Vector3(6.5f, 2.2f, 41.5f), new Vector3(0f, 1.4f, 38.5f), 55),
            ("out_frontend", new Vector3(6.5f, 2.2f, 19.0f), new Vector3(0f, 1.4f, 22.0f), 55),
            ("c1lobby_rear", new Vector3(0f, 1.5f, 17.4f), new Vector3(0f, 1.15f, 19.6f), 60),
            ("c1in_fwd", new Vector3(0f, 1.45f, 2.9f), new Vector3(0f, 1.35f, 16.7f), 62),
            ("lobby_side", new Vector3(-.2f, 1.5f, 37.2f), new Vector3(1.4f, 1.3f, 38.2f), 65),
        };
        string only = System.Environment.GetEnvironmentVariable("C2VIEW");
        foreach (var v in views) { if (!string.IsNullOrEmpty(only) && v.n != only) continue; s.cam.transform.position = v.p; s.cam.transform.rotation = Quaternion.LookRotation(v.look - v.p); s.cam.fieldOfView = v.fov; AtoLightReview.Shoot(s.cam, Dir + "/c2_" + v.n + ".png"); }
        AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0);
    }
    public static void ShotsAfter() { var s = Setup(); Shoot(s.cam, "after"); AtoRenderQualityAccessPublic.Set(false); EditorApplication.Exit(0); }


    // ---------------------------------------------------------------------------------------------------------------
    const string Up = "Assets/Models/Cab/Upgrade/";
    const string TexDir = "Assets/Art/Materials/Detail/ends/";
    const string Grp = "End_Structures_v1";

    static Material Mat(string n, Color c, float metal, float smooth, string tex = null, bool unlit = false)
    {
        string path = "Assets/Resources/Cab/" + n + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else if (m.shader != sh) m.shader = sh;
        m.SetColor("_BaseColor", c);
        if (!unlit) { m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); }
        if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + tex));
        EditorUtility.SetDirty(m); return m;
    }

    static Dictionary<string, Material> Materials()
    {
        foreach (var t in new[] { "end_info_screen.png", "end_control_panel.png" }) AssetDatabase.ImportAsset(TexDir + t);
        return new Dictionary<string, Material>
        {
            ["End_Laminate"] = Mat("End_Laminate", new Color(.82f, .80f, .72f), 0, .35f),
            ["End_LaminateDark"] = Mat("End_LaminateDark", new Color(.20f, .21f, .21f), 0, .3f),
            ["End_Steel"] = Mat("End_Steel", new Color(.66f, .67f, .67f), .85f, .55f),
            ["End_Alu"] = Mat("End_Alu", new Color(.78f, .79f, .80f), .9f, .6f),
            ["End_Rubber"] = Mat("End_Rubber", new Color(.02f, .02f, .02f), 0, .2f),
            ["End_PlasticBlack"] = Mat("End_PlasticBlack", new Color(.03f, .03f, .035f), 0, .45f),
            ["End_PlasticWhite"] = Mat("End_PlasticWhite", new Color(.80f, .80f, .76f), 0, .45f),
            ["End_Glass"] = Mat("End_Glass", new Color(.02f, .03f, .035f), 0, .85f),
            ["End_Net"] = Mat("End_Net", new Color(.05f, .05f, .055f), .3f, .4f),
            ["End_Counter"] = Mat("End_Counter", new Color(.56f, .57f, .56f), .7f, .55f),
            ["End_KettleSteel"] = Mat("End_KettleSteel", new Color(.72f, .73f, .73f), .9f, .7f),
            ["End_Cup"] = Mat("End_Cup", new Color(.92f, .92f, .90f), 0, .3f),
            ["End_CupRed"] = Mat("End_CupRed", new Color(.62f, .10f, .08f), 0, .3f),
            ["End_Screen"] = Mat("End_Screen", new Color(.95f, .95f, .95f), 0, 0, "end_info_screen.png", true),
            ["End_Label"] = Mat("End_Label", Color.white, 0, .3f, "end_control_panel.png"),
            ["End_LedGreen"] = Mat("End_LedGreen", new Color(.2f, 1f, .4f), 0, 0, null, true),
            ["End_LedAmber"] = Mat("End_LedAmber", new Color(1f, .62f, .15f), 0, 0, null, true),
            ["End_LedStrip"] = Mat("End_LedStrip", new Color(1f, .86f, .6f), 0, 0, null, true),
            ["End_Suitcase"] = Mat("End_Suitcase", new Color(.66f, .58f, .44f), 0, .5f),
            ["End_SuitcaseTrim"] = Mat("End_SuitcaseTrim", new Color(.04f, .04f, .045f), 0, .3f),
            ["End_Duffel"] = Mat("End_Duffel", new Color(.34f, .22f, .12f), 0, .15f),
            ["End_Backpack"] = Mat("End_Backpack", new Color(.18f, .21f, .12f), 0, .15f),
            ["End_MicroBody"] = Mat("End_MicroBody", new Color(.80f, .80f, .76f), 0, .5f),
            ["End_TeaBox"] = Mat("End_TeaBox", new Color(.12f, .36f, .22f), 0, .3f),
        };
    }

    // pos = point on the wall plane (local x = 0, floor level); yaw turns local +z (out of the wall) toward the room.
    static GameObject Inst(string fbx, string name, Transform parent, Vector3 pos, float yaw, int layer, Dictionary<string, Material> map)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Up + fbx);
        if (prefab == null) throw new System.InvalidOperationException("missing " + fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); go.name = name;
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = new Vector3(-1, 1, 1);   // authored frame has +x on the viewer's right; Unity is left-handed
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) if (ms[i] != null && map.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("ENDS material not mapped: " + (ms[i] ? ms[i].name : "null") + " on " + r.name);
            r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }

    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        var old = interior.transform.Find(Grp); if (old != null) Object.DestroyImmediate(old.gameObject);
        var g = new GameObject(Grp).transform; g.SetParent(interior.transform, false); g.gameObject.layer = interior.layer;
        int L = interior.layer; var map = Materials();
        // REAR, left wall of the vestibule behind the last seat row (inner liner face x -1.352 below y 1.04, blue upper wall face x -1.41 above).
        // local +z (out of the wall) = world +x  -> yaw 90; local +x = world -z.
        const float wl = -1.352f, wu = -1.41f;
        Inst("End_LuggageRack.fbx", "Rack", g, new Vector3(wu, 0, 17.97f), 90, L, map);
        Inst("End_Luggage.fbx", "Rack_Luggage", g, new Vector3(wu, 0, 17.97f), 90, L, map);
        Inst("End_Pantry.fbx", "Pantry", g, new Vector3(wl, 0, 18.76f), 90, L, map);
        Inst("End_WallCabinets.fbx", "Wall_Cabinets", g, new Vector3(wu, 0, 18.76f), 90, L, map);
        Inst("End_InfoScreen.fbx", "Info_Screen", g, new Vector3(wu, 0, 18.76f), 90, L, map);
        Inst("End_ControlPanel.fbx", "Control_Panel", g, new Vector3(wu, .08f, 18.76f - .30f), 90, L, map);
        // FRONT, cab end wall (faces +z): one cabinet over the extinguisher cabinet, same laminate / aluminium rail / LED strip as the rear.
        Inst("End_WallCabinet1.fbx", "Front_Wall_Cabinet", g, new Vector3(-1.04f, 0, 2.047f), 0, L, map);
        FixDoor();
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        Debug.Log("ENDS applied");
        var s = Setup(); Shoot(s.cam, "after"); AtoRenderQualityAccessPublic.Set(false);
        EditorApplication.Exit(0);
    }

    // Washroom door face: the flat inset panels read lighter than the textured blue leaf. Material colour only; geometry untouched.
    static void FixDoor()
    {
        var inset = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Toilet_Door_Inset.mat");
        if (inset != null) { inset.SetColor("_BaseColor", new Color(.040f, .105f, .24f)); inset.SetFloat("_Smoothness", .30f); inset.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(inset); }
    }

    public static void DoorProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var d = GameObject.Find("Toilet_Door"); if (d == null) { Debug.Log("DOORPROBE none"); EditorApplication.Exit(0); return; }
        foreach (var r in d.GetComponentsInChildren<Renderer>(true)) Debug.Log("DOORPROBE " + r.name + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null") + " c=" + r.bounds.center.ToString("F3") + " s=" + r.bounds.size.ToString("F3"));
        EditorApplication.Exit(0);
    }

    // Lists every renderer near the two saloon ends so the new structures can be placed around what is there.
    public static void Dump()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(Dir);
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; bool rear = b.center.z > 13.5f && b.center.z < 19.4f, front = b.center.z > 1.2f && b.center.z < 4.2f;
            if (!(rear || front) || b.center.y < .05f || b.center.y > 2.6f || b.size.magnitude > 5f || Mathf.Abs(b.center.x) > 1.6f) continue;
            string path = r.name; var pt = r.transform.parent; int d = 0; while (pt != null && d++ < 3) { path = pt.name + "/" + path; pt = pt.parent; }
            sb.AppendLine(path + " | en=" + (r.enabled && r.gameObject.activeInHierarchy) + " | c=" + b.center.ToString("F3") + " s=" + b.size.ToString("F3") + " | " + (r.sharedMaterial ? r.sharedMaterial.name : "null"));
        }
        File.WriteAllText(Dir + "/ends_dump.txt", sb.ToString());
        EditorApplication.Exit(0);
    }
}

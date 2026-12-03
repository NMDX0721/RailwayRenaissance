using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RailwayRenaissance.Cab;

// Batch matrix of cab lighting: daylight presets x cab lamp presets, at the driver's eye, one frame each.
static class AtoRenderQualityAccess { public static bool Set(bool on) => RailwayRenaissance.Cab.AtoRenderQuality.SetAmbientOcclusion(on); }

public static class AtoLightReview
{
    internal static void Shoot(Camera cam, string path)
    {
        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var prevActive = RenderTexture.active; cam.targetTexture = rt;
        for (int i = 0; i < 3; i++) cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        {   // brightness stats so "no black crush / no clipping" is a number, not just an impression
            var px = tex.GetPixels32(); double sum = 0; int dark = 0, clip = 0;
            foreach (var c in px) { float l = (.2126f * c.r + .7152f * c.g + .0722f * c.b) / 255f; sum += l; if (l < .03f) dark++; if (c.r > 250 && c.g > 250 && c.b > 250) clip++; }
            double far = 0, near = 0; int nf = 0, nn = 0;   // depth falloff: centre box (far end of the saloon) against the lower third (nearest surfaces)
            for (int y = 0; y < 900; y++) for (int x = 0; x < 1600; x++)
            {
                bool f = y >= 330 && y < 470 && x >= 680 && x < 920, n = y >= 600;
                if (!f && !n) continue; var c = px[y * 1600 + x]; float l = (.2126f * c.r + .7152f * c.g + .0722f * c.b) / 255f;
                if (f) { far += l; nf++; } else { near += l; nn++; }
            }
            Debug.Log("LIGHT_REVIEW falloff " + Path.GetFileNameWithoutExtension(path) + " far=" + (far / nf).ToString("F3") + " near=" + (near / nn).ToString("F3") + " ratio=" + ((far / nf) / (near / nn)).ToString("F2"));
            Debug.Log("LIGHT_REVIEW stat " + Path.GetFileNameWithoutExtension(path) + " mean=" + (sum / px.Length).ToString("F3") + " dark=" + (dark / (float)px.Length).ToString("F3") + " clip=" + (clip / (float)px.Length).ToString("F3"));
        }
        cam.targetTexture = null; RenderTexture.active = prevActive;
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }

    // Material pass: saloon and driver views at midday, dusk and night, to judge fabric / ceiling / floor / metal / glass response.
    public static void Material()
    {
        string dir = "tools/ato_track/review/material"; Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        foreach (var h in new[] { 11f, 18.3f, 22f })
            foreach (var v in new[] { 1, 0 })
            {
                day.SetHour(h); day.SetView(v); cam.fieldOfView = 70;
                lamps.AllOff(); bool dark = h > 17f; lamps.SetPassengerZone(0, dark); lamps.SetPassengerZone(1, dark); if (dark) lamps.SetCabPreset(1);
                Shoot(cam, dir + "/h" + h.ToString("00.0", System.Globalization.CultureInfo.InvariantCulture) + (v == 1 ? "_saloon" : "_driver") + ".png");
            }
        AtoRenderQualityAccess.Set(false);
        Debug.Log("LIGHT_REVIEW material done"); EditorApplication.Exit(0);
    }

    // One-off scene fix: move the saloon wash lights toward the camera side of each luminaire (and widen them) so seat backs under a lamp are lit.
    [MenuItem("Tools/Ato/Fix Saloon Wash Lights")]
    public static void FixBounceMenu() { ApplyBounce(); }
    public static void FixBounce() { ApplyBounce(); EditorApplication.Exit(0); }
    static void ApplyBounce()
    {
        var scene = EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath); int n = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.name == "Passenger_Local_Bounce_Approximation") { var p = l.transform.position; l.transform.position = new Vector3(p.x, 1.15f, p.z - .6f); l.range = 4.6f; EditorUtility.SetDirty(l); n++; }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("LIGHT_REVIEW bounce moved " + n);
    }

    // Diagnostic: what makes saloon seat backs dark? SSAO on/off x lamp fill 1x/3x, at night, lamps on.
    public static void FillMatrix()
    {
        string dir = "tools/ato_track/review/material"; Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>(); var fill = Object.FindAnyObjectByType<CabDiffuseFill>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance();
        day.SetHour(22f); day.SetView(1); cam.fieldOfView = 70; lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        foreach (var ao in new[] { false, true })
            foreach (var f in new[] { 1f, 3f })
            {
                AtoRenderQualityAccess.Set(ao); fill.SaloonLampFill = f; fill.Refresh();
                Shoot(cam, dir + "/fill_ao" + (ao ? "On" : "Off") + "_x" + f + ".png");
            }
        AtoRenderQualityAccess.Set(false); Debug.Log("LIGHT_REVIEW fill matrix done"); EditorApplication.Exit(0);
    }

    // Night saloon, lamps on, from two reference-like positions (eye level down the aisle; low looking up at ceiling and racks).
    internal static bool skipReopen; internal static bool readingMode;   // diagnostics that edit the open scene in memory (not saved) before shooting
    // Seat-back cushions get smoothed copies of their meshes (shared normals), so a hard crease on the cushion edge cannot show as a dark band.
    public static int SmoothCushions(bool persist = false)
    {
        int n = 0; var done = new System.Collections.Generic.Dictionary<Mesh, Mesh>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf.name != "Passenger_Back_Cushion" || mf.sharedMesh == null) continue;
            if (!done.TryGetValue(mf.sharedMesh, out var sm))
            {
                sm = Object.Instantiate(mf.sharedMesh); sm.name = mf.sharedMesh.name + "_smooth";
                var v = sm.vertices; var nn = new Vector3[v.Length]; var acc = new System.Collections.Generic.Dictionary<Vector3, Vector3>();
                var old = sm.normals; for (int i = 0; i < v.Length; i++) { acc.TryGetValue(v[i], out var s); acc[v[i]] = s + old[i]; }
                for (int i = 0; i < v.Length; i++) nn[i] = acc[v[i]].normalized;
                sm.normals = nn; sm.RecalculateTangents(); done[mf.sharedMesh] = sm;
                if (persist) { string ap = "Assets/Models/Cab/Passenger_Cushion_Smooth_" + done.Count + ".asset"; AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(sm, ap); }
            }
            mf.sharedMesh = sm; n++;
        }
        Debug.Log("LIGHT_REVIEW smoothed cushions " + n + " meshes " + done.Count); return n;
    }
    public static void ReviewSmooth() { EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath); SmoothCushions(); skipReopen = true; NightReview(); }

    // Read-only survey for the toilet-lengthening plan: z extents of the car body groups, end-wall fittings, display, vents, bogies, couplers. Changes nothing.
    public static void MeasureCar()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            var rs = root.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Debug.Log("MEASURE root " + root.name + " n=" + rs.Length + " z=" + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2") + " x=" + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2") + " y=" + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2"));
            foreach (Transform ch in root.transform)
            {
                var cr = ch.GetComponentsInChildren<Renderer>(true); if (cr.Length < 3) continue;
                var cb = cr[0].bounds; foreach (var r in cr) cb.Encapsulate(r.bounds);
                if (cb.size.z > 3f) Debug.Log("MEASURE   child " + root.name + "/" + ch.name + " n=" + cr.Length + " z=" + cb.min.z.ToString("F2") + ".." + cb.max.z.ToString("F2"));
            }
        }
        string[] keys = { "Display", "LED", "Info", "Vent", "Grille", "Bogie", "Coupler", "Buffer", "Handrail", "Pillar", "Window_Frame" };
        var seen = new System.Collections.Generic.Dictionary<string, (int n, float z0, float z1)>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var k in keys) if (t.name.Contains(k)) { var z = t.position.z; seen.TryGetValue(k, out var s); seen[k] = s.n == 0 ? (1, z, z) : (s.n + 1, Mathf.Min(s.z0, z), Mathf.Max(s.z1, z)); }
        foreach (var kv in seen) Debug.Log("MEASURE name~" + kv.Key + " n=" + kv.Value.n + " z=" + kv.Value.z0.ToString("F2") + ".." + kv.Value.z1.ToString("F2"));
        EditorApplication.Exit(0);
    }

    // Read-only: which renderers sit at the end-door information display (the new one and any older baked panel behind it).
    public static void WhoAtDisplay()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.min.z > 17.6f || b.max.z < 14.6f || b.size.x > 5f || b.size.z > 3f || b.min.y > 2.4f || b.max.y < 1.95f || b.min.x > .6f || b.max.x < -.6f) continue;
            string path = r.name; var t = r.transform.parent; int d = 0; while (t != null && d++ < 3) { path = t.name + "/" + path; t = t.parent; }
            Debug.Log("WHOAT " + path + " c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") + " active=" + r.gameObject.activeInHierarchy + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + " en=" + r.enabled + " act=" + r.gameObject.activeInHierarchy + " lay=" + r.gameObject.layer);
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var p = t.position; if (Mathf.Abs(p.x) > .7f || p.y < 1.9f || p.y > 2.5f || p.z < 14.6f || p.z > 17.6f) continue;
            string comps = ""; foreach (var c in t.GetComponents<Component>()) if (c != null) comps += c.GetType().Name + ",";
            Debug.Log("WHOAT_T " + t.name + " parent=" + (t.parent != null ? t.parent.name : "-") + " active=" + t.gameObject.activeInHierarchy + " pos=" + p.ToString("F2") + " comps=" + comps);
        }
        EditorApplication.Exit(0);
    }

    // Experiment (scene not saved): every TextMesh outside the end-door display switched off, to see whether the overlapping ghost text comes from another text object showing through.
    public static void DisplayOnly()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath); int off = 0;
        foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (tm.transform.parent == null || tm.transform.parent.name != "Info_Display") { tm.GetComponent<MeshRenderer>().enabled = false; off++; }
        Debug.Log("DISPLAYONLY off " + off);
        skipReopen = true; NightReview();
    }

    // Read-only: list what hangs on the +x side of both saloon end walls (the original model's extinguisher and manual rack live there).
    public static void ListOldEndGear()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; bool front = b.center.z > 1.9f && b.center.z < 2.4f, rear = b.center.z > 15.3f && b.center.z < 15.75f;
            if (!(front || rear) || b.center.x < .55f || b.center.x > 1.4f || b.center.y < .25f || b.center.y > 1.6f || b.size.x > 1f) continue;
            string path = r.name; var t = r.transform.parent; int d = 0; while (t != null && d++ < 3) { path = t.name + "/" + path; t = t.parent; }
            Debug.Log("OLDGEAR " + path + " c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
        }
        EditorApplication.Exit(0);
    }

    internal static bool noSsao, lampsOff, binsOpen;
    public static void ReviewBinsOpen() { binsOpen = true; skipReopen = false; NightReview(); }
    public static void ReviewReading() { readingMode = true; skipReopen = false; NightReview(); }
    public static void ReviewLampsOff() { lampsOff = true; skipReopen = false; NightReview(); }
    public static void ReviewNoSsao() { noSsao = true; NightReview(); }

    // Rebuild the saloon lighting/furniture from code, then run the night review (batch entry point).
    public static void Rebuild()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        AtoSaloonRelight.Apply();
        AtoRebuildFlow.AfterRelight();   // route screens, shared materials, verification: re-applied automatically after every rebuild
        NightReview();
    }

    public static void NightReview()
    {
        string dir = "tools/ato_track/review/night" + (lampsOff ? "/lampoff" : binsOpen ? "/binopen" : readingMode ? "/reading" : ""); Directory.CreateDirectory(dir);
        if (!skipReopen) EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(!noSsao);
        day.SetHour(22f); day.SetView(1); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        if (readingMode) lamps.SetSaloonMode(SaloonLightMode.Reading);
        foreach (var rlt in Object.FindObjectsByType<SaloonReadingLights>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (rlt != null) { rlt.Refresh(); if (lampsOff && rlt.spots != null) { for (int li = 0; li < rlt.spots.Length; li++) rlt.Toggle(li); rlt.Refresh(); } } }   // edit mode never runs LateUpdate: apply the mode's reading-light level explicitly
        Debug.Log("LIGHT_REVIEW mode=" + lamps.SaloonMode + " readingSpotsOn=" + System.Array.FindAll(Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None), l => l.name == "Reading_Spot" && l.enabled && l.intensity > 0).Length);
        { var ag = Object.FindAnyObjectByType<SaloonAmbientGlow>(); if (ag != null) ag.Refresh(); }
        // open shelf racks: no doors to open
        var cd = cam.GetUniversalAdditionalCameraData();
        Debug.Log("LIGHT_REVIEW post=" + cd.renderPostProcessing + " volMask=" + cd.volumeLayerMask.value + " hdr=" + cam.allowHDR + " volumes=" + Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Length);
        var shots = new (string n, Vector3 p, Vector3 d, float fov)[]
        {
            ("aisle", new Vector3(.45f, 1.12f, 2.35f), new Vector3(-.04f, -.02f, 1f), 72),
            ("low_up", new Vector3(0f, .95f, 3.0f), new Vector3(-.02f, .38f, 1f), 78),
            ("window_seats_l", new Vector3(.35f, 1.15f, 3.0f), new Vector3(-1f, -.12f, .45f), 70),
            ("window_seats_r", new Vector3(-.35f, 1.15f, 3.0f), new Vector3(1f, -.12f, .45f), 70),
            ("reading_pool", new Vector3(-.30f, 1.30f, 3.4f), new Vector3(1f, .12f, .85f), 70),
            ("reading_under", new Vector3(-.15f, 1.05f, 4.1f), new Vector3(1f, .5f, .15f), 75),
            ("end_close_a", new Vector3(.10f, 1.45f, 3.5f), new Vector3(-1.10f, -.35f, -1.4f), 48),
            ("end_close_c", new Vector3(-.10f, 1.30f, 3.3f), new Vector3(1.14f, -.12f, -1.25f), 50),
            ("end_close_b",new Vector3(.10f, 1.35f, 2.6f), new Vector3(-1.14f, -.25f, -.55f), 55),
            ("wall", new Vector3(-.25f, 1.25f, 5.5f), new Vector3(.85f, .05f, .5f), 70),
            ("tray", new Vector3(.1f, 1.0f, 4.75f), new Vector3(.5f, -.15f, -.5f), 60),
            ("display_close", new Vector3(0f, 1.55f, 13.4f), new Vector3(0f, .27f, 1f), 38),
            ("rear_end", new Vector3(0f, 1.3f, 12.5f), new Vector3(0f, .0f, 1f), 70),
            ("front_end", new Vector3(0f, 1.35f, 9.0f), new Vector3(0f, .0f, -1f), 70),
            ("head_front", new Vector3(.15f, 1.35f, 6.2f), new Vector3(.1f, -.12f, 1f), 50),
            ("lamp_close", new Vector3(-.35f, 1.25f, 5.4f), new Vector3(-.75f, -.35f, .75f), 55),
            ("bin_side", new Vector3(-.45f, 1.25f, 5.55f), new Vector3(1.4f, .75f, 0f), 65),
            ("lamp_aisle", new Vector3(.30f, 1.05f, 5.35f), new Vector3(-.65f, -.12f, .8f), 50),
            ("rack_edge", new Vector3(0f, 1.35f, 5.0f), new Vector3(.9f, .75f, 1f), 62),
            ("bin_across", new Vector3(-.75f, 1.2f, 5.0f), new Vector3(1f, .42f, .08f), 62),
            ("bin_strip_up", new Vector3(-.60f, 1.15f, 5.0f), new Vector3(1f, .80f, .08f), 60),
            ("bin_across_fwd", new Vector3(-.75f, 1.1f, 3.6f), new Vector3(1f, .38f, .75f), 70),
            ("lamp_soffit", new Vector3(-.15f, 1.15f, 4.5f), new Vector3(.9f, .55f, .55f), 50),
            ("bin_single_a", new Vector3(-.45f, 1.25f, 4.0f), new Vector3(1.4f, .7f, .9f), 62),
            ("bin_single_b", new Vector3(.15f, 1.55f, 5.0f), new Vector3(.9f, .45f, .0f), 70),
            ("bin_single_c", new Vector3(-.7f, 1.0f, 3.2f), new Vector3(1f, .55f, 1.0f), 62),
            ("bin_single_inside", new Vector3(.45f, 1.6f, 5.0f), new Vector3(.75f, .40f, .0f), 60),
            ("bin_next_bays", new Vector3(-.5f, 1.2f, 7.4f), new Vector3(1.0f, .55f, -1.0f), 70),
        };
        foreach (var s in shots)
        {
            cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov;
            Shoot(cam, dir + "/" + s.n + ".png");
        }
        {   // contact-shadow decals on / off, same cameras, same lighting
            var ao = GameObject.Find("Saloon_Contact_AO_v1");
            if (ao != null)
            {
                var aoShots = new (string n, Vector3 p, Vector3 d, float fov)[]
                {
                    ("ao_floor", new Vector3(0f, .55f, 4.2f), new Vector3(-.75f, -.45f, .55f), 62),
                    ("ao_wall", new Vector3(.2f, .8f, 6.0f), new Vector3(.9f, -.35f, .35f), 65),
                };
                foreach (var on in new[] { false, true })
                {
                    ao.SetActive(on);
                    foreach (var s in aoShots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov; Shoot(cam, dir + "/" + s.n + (on ? "_aoOn" : "_aoOff") + ".png"); }
                    cam.transform.position = shots[0].p; cam.transform.rotation = Quaternion.LookRotation(shots[0].d); cam.fieldOfView = shots[0].fov; Shoot(cam, dir + "/aisle_ao" + (on ? "On" : "Off") + ".png");
                }
                ao.SetActive(true);
            }
        }
        {   // under-bin fill lights off / on, same camera
            var rf = new System.Collections.Generic.List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (l.name.StartsWith("Saloon_Rack_Fill_")) rf.Add(l);
            foreach (var on in new[] { false, true })
            {
                var sv = new System.Collections.Generic.List<bool>(); foreach (var l in rf) { sv.Add(l.enabled); if (!on) l.enabled = false; }
                cam.transform.position = new Vector3(-.15f, 1.05f, 4.1f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(1f, .5f, .15f)); cam.fieldOfView = 75;
                Shoot(cam, dir + "/rack_fill" + (on ? "On" : "Off") + ".png");
                for (int i = 0; i < rf.Count; i++) rf[i].enabled = sv[i];
            }
        }
        var holo = Object.FindAnyObjectByType<RailwayRenaissance.Cab.SaloonHoloPanel>();
        if (holo != null)
        {
            var hp = holo.transform.position;
            cam.transform.position = hp + new Vector3(.12f, -.12f, hp.z < 8 ? 1.25f : -1.25f); cam.transform.rotation = Quaternion.LookRotation(hp - cam.transform.position); cam.fieldOfView = 55;
            holo.PreviewOpen(cam); Shoot(cam, dir + "/holo.png");
        }
        // open shelf racks: no doors
        cam.transform.position = new Vector3(-.1f, 1.3f, 4.0f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(.8f, .55f, .6f)); cam.fieldOfView = 70; Shoot(cam, dir + "/bins_open.png");
        //
        int ai = 0;
        foreach (var act in Object.FindObjectsByType<RailwayRenaissance.Cab.HoloAction>(FindObjectsSortMode.None))
        {
            var ap = act.transform.position; float side = ap.z < 8 ? 1f : -1f;
            bool endProp = act.word == "取灭火器" || act.word == "翻阅手册" || act.word == "呼叫乘务";
            cam.transform.position = endProp ? new Vector3(.30f, ap.y + .2f, ap.z) : new Vector3(.08f, ap.y + .3f, ap.z + side * .75f); cam.transform.rotation = Quaternion.LookRotation(ap - cam.transform.position); cam.fieldOfView = 50;   // end props: from the aisle at the wall's depth, clear of the first seat row
            act.PreviewOpen(cam); Shoot(cam, dir + "/holo_action_" + (ai++) + "_" + act.word + ".png");
        }
        AtoRenderQualityAccess.Set(false); Debug.Log("LIGHT_REVIEW night done"); EditorApplication.Exit(0);
    }

    public static void Batch()
    {
        Directory.CreateDirectory("tools/ato_track/review/light");
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main;
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>();
        var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        Debug.Log("LIGHT_REVIEW day=" + (day != null) + " lamps=" + (lamps != null));
        cam.transform.SetParent(null);
        cam.transform.position = new Vector3(0.65f, 1.38f, 0.78f);
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.05f, -.16f, -1.58f));
        cam.fieldOfView = 70; cam.farClipPlane = 3000;
        day.UseSkyInstance();
        var presets = new[] { CabDaylightEnvironment.DayPreset.Clear, CabDaylightEnvironment.DayPreset.LowSun, CabDaylightEnvironment.DayPreset.Dusk, CabDaylightEnvironment.DayPreset.Night };
        string[] lampNames = { "normal", "night", "service" };
        foreach (var p in presets)
            for (int l = 0; l < 3; l++)
            {
                day.Apply(p); lamps.SetCabPreset(l);
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                var prevActive = RenderTexture.active; cam.targetTexture = rt;
                for (int i = 0; i < 3; i++) cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                File.WriteAllBytes("tools/ato_track/review/light/" + p + "_" + lampNames[l] + ".png", tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
            }
        // Passenger saloon and exterior views: lamps on, headlights bright, one frame per daylight preset.
        var exterior = Object.FindAnyObjectByType<CabExteriorLighting>();
        if (exterior != null) exterior.SetMode(ExteriorLightMode.Bright);
        lamps.SetCabPreset(0); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        string[] viewNames = { "driver", "passenger", "exterior" };
        foreach (var p in presets)
            foreach (var v in new[] { 1, 2 })
            {
                day.Apply(p); day.SetView(v); cam.fieldOfView = v == 1 ? 70 : 55; cam.farClipPlane = 3000;
                bool dark = p == CabDaylightEnvironment.DayPreset.Dusk || p == CabDaylightEnvironment.DayPreset.Night;
                lamps.SetPassengerZone(0, dark); lamps.SetPassengerZone(1, dark);
                if (exterior != null) exterior.SetMode(dark ? ExteriorLightMode.Dim : ExteriorLightMode.Off);
                Shoot(cam, "tools/ato_track/review/light/" + p + "_" + viewNames[v] + ".png");
            }
        // Time-of-day sweep at the exterior and driver views (auto lamps off so only the clock is judged).
        Directory.CreateDirectory("tools/ato_track/review/light/time");
        lamps.AllOff(); if (exterior != null) exterior.SetMode(ExteriorLightMode.Off);
        foreach (var h in new[] { 5f, 6.3f, 8f, 12f, 16f, 18f, 18.7f, 19.5f, 21f, 0f })
        {
            day.SetHour(h);
            foreach (var v in new[] { 0, 2 })
            {
                day.SetView(v); cam.fieldOfView = v == 0 ? 70 : 55; cam.farClipPlane = 3000;
                Shoot(cam, "tools/ato_track/review/light/time/h" + h.ToString("00.0", System.Globalization.CultureInfo.InvariantCulture) + "_" + viewNames[v] + ".png");
            }
        }
        // Saloon in sunlight at several hours (lamps off): window patches should move across seats and floor.
        lamps.AllOff(); lamps.SetPassengerZone(0, false); lamps.SetPassengerZone(1, false);
        foreach (var h in new[] { 9f, 11f, 13f, 15f, 17f })
        {
            day.SetHour(h); day.SetView(1); cam.fieldOfView = 70;
            Shoot(cam, "tools/ato_track/review/light/time/saloon_" + h.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ".png");
        }
        // SSAO off/on comparison in the saloon at midday.
        day.SetHour(11f); day.SetView(1); cam.fieldOfView = 70;
        foreach (var on in new[] { false, true })
        {
            Debug.Log("LIGHT_REVIEW ao=" + on + " found=" + AtoRenderQualityAccess.Set(on));
            Shoot(cam, "tools/ato_track/review/light/time/saloon_ao_" + (on ? "on" : "off") + ".png");
        }
        AtoRenderQualityAccess.Set(false);
        Debug.Log("LIGHT_REVIEW done");
        EditorApplication.Exit(0);
    }
}

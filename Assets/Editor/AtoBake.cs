using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Baked lighting for AtoLineClosedLoopGraded.unity (the scene the night review and the game render; Toilet_Module_v1 exists only there).
// Run order after any rebuild of the saloon/washroom: AtoToiletModule.Build -> AtoLightReview.Rebuild -> AtoBake.Bake (the bake is the last step: Rebuild recreates objects and lights).
public static class AtoBake
{
    const string SettingsPath = "Assets/Settings/Lighting/AtoGradedBake.lighting";

    public static LightingSettings Settings(bool minimal)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Settings/Lighting")) AssetDatabase.CreateFolder("Assets/Settings", "Lighting");
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
        if (ls == null) { ls = new LightingSettings(); AssetDatabase.CreateAsset(ls, SettingsPath); }
        ls.bakedGI = true; ls.realtimeGI = false; ls.autoGenerate = false;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        ls.mixedBakeMode = MixedLightingMode.IndirectOnly;   // mixed lights keep their realtime direct light and shadows; only the bounce is baked
        ls.lightmapResolution = 20; ls.lightmapPadding = 2; ls.lightmapMaxSize = 2048; ls.lightmapCompression = LightmapCompression.None;
        ls.directionalityMode = LightmapsMode.NonDirectional;
        ls.filteringMode = LightingSettings.FilterMode.Auto;
        {   // OpenImageDenoise (any GPU); fall back to OptiX, then to the first non-None value. Names differ between Unity versions, so look them up.
            var names = System.Enum.GetNames(typeof(LightingSettings.DenoiserType)); Debug.Log("BAKE denoiser types: " + string.Join(",", names));
            string pick = null; foreach (var nm in names) if (nm.ToLower().Contains("openimage") || nm.ToLower().Contains("oidn")) pick = nm;
            if (pick == null) foreach (var nm in names) if (nm.ToLower().Contains("optix")) pick = nm;
            if (pick == null) foreach (var nm in names) if (nm != "None") { pick = nm; break; }
            if (pick != null) { var dv = (LightingSettings.DenoiserType)System.Enum.Parse(typeof(LightingSettings.DenoiserType), pick); ls.denoiserTypeDirect = dv; ls.denoiserTypeIndirect = dv; ls.denoiserTypeAO = dv; Debug.Log("BAKE denoiser: " + pick); }
        }
        ls.maxBounces = 5;
        ls.directSampleCount = minimal ? 32 : 384; ls.indirectSampleCount = minimal ? 128 : 1536; ls.environmentSampleCount = minimal ? 64 : 512;
        ls.ao = true; ls.aoMaxDistance = .5f; ls.aoExponentIndirect = 3f; ls.aoExponentDirect = 1f;
        EditorUtility.SetDirty(ls); AssetDatabase.SaveAssets();
        return ls;
    }

    static bool IsBuiltinPrimitive(Renderer r)
    {
        var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return false;
        string n = mf.sharedMesh.name; return n == "Cube" || n == "Sphere" || n == "Cylinder" || n == "Capsule" || n == "Plane" || n == "Quad";
    }

    static void MarkStatic(IEnumerable<Renderer> rs)
    {
        int n = 0;
        foreach (var r in rs)
        {
            if (r == null || !IsBuiltinPrimitive(r)) continue;
            var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, f); n++;
        }
        Debug.Log("BAKE static renderers: " + n);
    }

    // Smallest bake that proves the pipeline: the washroom cell's primitives are static, its lights are Mixed, everything else stays realtime.
    public static void MinimalTest()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var ls = Settings(true);
        Lightmapping.lightingSettings = ls;
        var tm = GameObject.Find("Toilet_Module_v1");
        if (tm == null) { Debug.LogError("BAKE: Toilet_Module_v1 not found"); EditorApplication.Exit(1); return; }
        MarkStatic(tm.GetComponentsInChildren<Renderer>(true));
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.name.StartsWith("Toilet_")) { l.lightmapBakeType = LightmapBakeType.Mixed; Debug.Log("BAKE mixed: " + l.name); }
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        bool ok = Lightmapping.Bake();
        Debug.Log("BAKE result ok=" + ok + " lightmaps=" + LightmapSettings.lightmaps.Length);
        foreach (var lm in LightmapSettings.lightmaps) Debug.Log("BAKE lightmap " + (lm.lightmapColor != null ? lm.lightmapColor.name + " " + lm.lightmapColor.width + "x" + lm.lightmapColor.height : "null"));
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        EditorApplication.Exit(ok && LightmapSettings.lightmaps.Length > 0 ? 0 : 3);
    }

    public static void Probe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var groups = new Dictionary<string, int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var c = r.bounds.center; if (c.z < 1.9f || c.z > 18.9f || Mathf.Abs(c.x) > 1.6f || c.y > 2.7f || c.y < -.1f) continue;
            if (r.bounds.size.z > 20f) continue;
            string path = AssetDatabase.GetAssetPath(mf.sharedMesh); string key = (string.IsNullOrEmpty(path) ? "(builtin/procedural)" : path) + " | " + mf.sharedMesh.name.Split('_')[0] + " uv2=" + (mf.sharedMesh.uv2.Length > 0) + " static=" + r.gameObject.isStatic;
            groups[key] = groups.TryGetValue(key, out var n) ? n + 1 : 1;
        }
        var keys = new List<string>(groups.Keys); keys.Sort();
        foreach (var k in keys) Debug.Log("BAKEPROBE " + groups[k] + "  " + k);
        EditorApplication.Exit(0);
    }

    // ---- full saloon + washroom bake ----------------------------------------------------------------------------------------------------------------
    static readonly string[] SkipNames = { "Glass", "Holo", "Frosted", "Mirror_Plane", "Dollop", "Stream", "Ripple", "Water", "Reading_Disc", "Reading_Spot", "Diffuser", "Emitter", "Display", "Extinguisher" };

    static bool Dynamic(Renderer r)
    {
        foreach (var k in SkipNames) if (r.name.Contains(k)) return true;
        if (r.GetComponentInParent<RailwayRenaissance.Cab.ToiletSlidingDoor>() != null || r.GetComponentInParent<RailwayRenaissance.Cab.ToiletTap>() != null
            || r.GetComponentInParent<RailwayRenaissance.Cab.ToiletSoap>() != null || r.GetComponentInParent<RailwayRenaissance.Cab.SaloonBinStow>() != null
            || r.GetComponentInParent<RailwayRenaissance.Cab.PlanarMirror>() != null || r.GetComponentInParent<RailwayRenaissance.Cab.HoloAction>() != null
            || r.GetComponentInParent<RailwayRenaissance.Cab.MouseToy>() != null || r.GetComponentInParent<RailwayRenaissance.Cab.CabHatch>() != null) return true;
        var m = r.sharedMaterial; if (m == null || m.renderQueue >= 3000) return true;
        return false;
    }

    static bool BakeMesh(Mesh m)
    {
        string path = AssetDatabase.GetAssetPath(m);
        if (path.StartsWith("Library")) return true;                                    // built-in primitives have lightmap UVs
        if (path.Contains("NF5KBodyMeshes/")) { string f = System.IO.Path.GetFileName(path); return f.StartsWith("Passenger_Rounded_") || f.StartsWith("Toilet_") && !f.Contains("Stream") || f == "Barrel_Roof.asset"; }
        return path.EndsWith(".fbx") || path.StartsWith("Assets/Models/Cab/Passenger");
    }

    static void EnsureSecondaryUV(Mesh m)
    {
        if (m == null || m.uv2.Length > 0) return;
        string path = AssetDatabase.GetAssetPath(m);
        if (path.EndsWith(".fbx")) return;   // handled by the importer flag
        Unwrapping.GenerateSecondaryUVSet(m); EditorUtility.SetDirty(m);
    }

    public static void PrepareFbxImporters()
    {
        foreach (var f in new[] { "SeatPair", "SaloonVault", "WindowBlind", "ToiletFixtures" })
        {
            string path = "Assets/Models/Cab/Passenger/" + f + ".fbx"; var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp != null && !imp.generateSecondaryUV) { imp.generateSecondaryUV = true; imp.SaveAndReimport(); Debug.Log("BAKE secondary UV on " + path); }
        }
    }

    // Marks what is baked: everything fixed inside the saloon/washroom volume. Returns the count. Moving, transparent and emitter parts stay realtime.
    public static int MarkSaloonStatic(float toiletScale)
    {
        int n = 0, skipped = 0; var seen = new HashSet<Mesh>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!(r is MeshRenderer)) continue;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var c = r.bounds.center; if (c.z < 1.9f || c.z > 18.9f || Mathf.Abs(c.x) > 1.6f || c.y > 2.7f || c.y < -.1f || r.bounds.size.z > 20f) continue;
            if (IsUnder(r.transform, "Toilet_Module_v1")) { GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) & ~(StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic)); skipped++; continue; }   // washroom stays realtime (baked indirect in a 1 x 1.8 m cell came out blotchy): lit by its realtime lights plus the cell fill
            if (Dynamic(r) || !BakeMesh(mf.sharedMesh)) { skipped++; continue; }
            if (seen.Add(mf.sharedMesh)) EnsureSecondaryUV(mf.sharedMesh);
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            var so = new SerializedObject(r); var sc = so.FindProperty("m_ScaleInLightmap"); if (sc != null) { bool toilet = r.GetComponentInParent<Transform>() != null && IsUnder(r.transform, "Toilet_Module_v1"); sc.floatValue = toilet ? toiletScale : 1f; so.ApplyModifiedProperties(); }
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("BAKE static=" + n + " skipped=" + skipped);
        return n;
    }

    static bool IsUnder(Transform t, string name) { for (; t != null; t = t.parent) if (t.name == name) return true; return false; }

    // Switchable saloon/washroom lights become Mixed: their direct light and bounce live in the lightmap (static parts no longer follow the circuit switches; dynamic parts and the fill lights stay realtime). Small reading spots and the fake-bounce fills stay realtime.
    public static void SetLightModes()
    {
        int mixed = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = l.name; bool bake = n.StartsWith("Saloon_Wide_Beam") || n.StartsWith("Saloon_Wall_Wash") || n.StartsWith("Saloon_Ceiling_Glow");
            bool toilet = n.StartsWith("Toilet_");   // washroom: Mixed, so the realtime light and shadows stay and the bounce is baked (strengthened to stand in for the old SH fill)
            // Every light that follows a switch/mode/day-night is Mixed (direct realtime so the switch dims it, indirect baked into the lightmap; a little baked base light stays when it is off). Nothing switchable is fully Baked.
            l.lightmapBakeType = bake ? LightmapBakeType.Mixed : LightmapBakeType.Realtime; if (bake) mixed++;
        }
        Debug.Log("BAKE mixed lights: " + mixed);
    }

    // Lights must be on at bake time (they are zero/disabled at rest). Reproduces the night review state: passenger zones on, reading lights off.
    static void LightsOnForBake()
    {
        var lamps = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabInteriorLighting>(); var day = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabDaylightEnvironment>();
        if (day != null) { day.UseSkyInstance(); day.SetHour(22f); day.SetView(1); }
        if (lamps != null) { lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); }
    }

    public static void BakeAo(bool ao, bool minimal, string tag)
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var ls = Settings(minimal); ls.ao = ao; EditorUtility.SetDirty(ls);
        Lightmapping.lightingSettings = ls;
        PrepareFbxImporters();
        MarkSaloonStatic(3f); SetLightModes(); LightsOnForBake();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        var t0 = System.DateTime.Now; bool ok = Lightmapping.Bake();
        Debug.Log("BAKE " + tag + " ok=" + ok + " lightmaps=" + LightmapSettings.lightmaps.Length + " minutes=" + (System.DateTime.Now - t0).TotalMinutes.ToString("F1"));
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }
    public static void BakeAoOff() { BakeAo(false, true, "aoOff"); EditorApplication.Exit(0); }
    public static void BakeAoOn() { BakeAo(true, true, "aoOn"); EditorApplication.Exit(0); }
    public static void BakeFull() { BakeAo(true, false, "full"); EditorApplication.Exit(0); }

    // Same cameras, each saloon light mode: the baked indirect stays, the direct light must follow the mode (washroom on the rear circuit).
    public static void ModeReview()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/modes"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetHour(22f); day.SetView(1);
        var shots = new (string n, Vector3 p, Vector3 d, float fov)[]
        {
            ("aisle", new Vector3(.45f, 1.12f, 2.35f), new Vector3(-.04f, -.02f, 1f), 72),
            ("rear_aisle", new Vector3(.2f, 1.2f, 12.5f), new Vector3(0f, 0f, 1f), 70),
            ("toilet", new Vector3(.58f, 1.75f, 17.64f), new Vector3(1.05f - .58f, 1.0f - 1.75f, 18.55f - 17.64f), 88),
        };
        foreach (var m in new[] { SaloonLightMode.Standard, SaloonLightMode.Reading, SaloonLightMode.Sleep, SaloonLightMode.Emergency })
        {
            lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(m);
            var rlt = Object.FindAnyObjectByType<SaloonReadingLights>(); if (rlt != null) rlt.Refresh();
            foreach (var s in shots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov; AtoLightReview.Shoot(cam, dir + "/" + m + "_" + s.n + ".png"); }
        }
        Debug.Log("MODE_REVIEW done"); EditorApplication.Exit(0);
    }

    public static void ToiletProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var lamps = Object.FindAnyObjectByType<CabInteriorLighting>(); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        var tl = GameObject.Find("Toilet_Light"); var c = tl != null ? tl.transform.position : Vector3.zero;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            float d = Vector3.Distance(l.transform.position, c); if (d > 4f || !l.enabled || l.intensity <= 0) continue;
            Debug.Log("TPROBE " + l.name + " type=" + l.type + " mode=" + l.lightmapBakeType + " int=" + l.intensity.ToString("F2") + " range=" + l.range + " spot=" + l.spotAngle + " dist=" + d.ToString("F2") + " pos=" + l.transform.position.ToString("F2") + " mask=" + l.cullingMask);
        }
        EditorApplication.Exit(0);
    }

    public static void CeilingProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/ceiling_probe"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetHour(22f); day.SetView(1);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        var vault = GameObject.Find("Saloon_Vault");
        if (vault != null) foreach (var r in vault.GetComponentsInChildren<Renderer>()) { var m = r.sharedMaterial; Debug.Log("CPROBE " + r.name + " mat=" + (m != null ? m.name + " col=" + m.GetColor("_BaseColor") + " emi=" + (m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-") : "null") + " layer=" + r.gameObject.layer); }
        cam.transform.position = new Vector3(0f, .95f, 3.0f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.02f, .38f, 1f)); cam.fieldOfView = 78;
        AtoLightReview.Shoot(cam, dir + "/all.png");
        if (vault != null)
            foreach (var key in new[] { "Emitter", "Channel", "Frame", "Shell" })
            {
                var saved = new List<(Renderer, bool)>();
                foreach (var r in vault.GetComponentsInChildren<Renderer>()) if (r.name.Contains(key)) { saved.Add((r, r.enabled)); r.enabled = false; }
                AtoLightReview.Shoot(cam, dir + "/no_" + key + ".png");
                foreach (var (r, e) in saved) r.enabled = e;
            }
        EditorApplication.Exit(0);
    }

    // Same cameras at night, noon and dusk: realtime sun + sky (the saved night lightmaps are never rebaked or overwritten; nothing is saved), saloon lamps dimmed by day.
    public static void DayDuskReview()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/daydusk"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1);
        var shots = new (string n, Vector3 p, Vector3 d, float fov)[]
        {
            ("toilet_window_inside", new Vector3(.62f, 1.50f, 18.35f), new Vector3(1.45f - .62f, .05f, 0f), 58),
            ("saloon_window", new Vector3(.25f, 1.20f, 5.0f), new Vector3(-1.0f, .02f, .12f), 62),
            ("aisle_panorama", new Vector3(.45f, 1.12f, 2.35f), new Vector3(-.04f, -.02f, 1f), 72),
        };
        foreach (var (tag, hour, bright) in new[] { ("night", 22f, 1f), ("noon", 12f, .35f), ("dusk", 18.4f, .65f) })
        {
            day.SetHour(hour); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetSaloonBrightness(bright);
            foreach (var s in shots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov; AtoLightReview.Shoot(cam, dir + "/" + s.n + "_" + tag + ".png"); }
        }
        Debug.Log("DAYDUSK done"); EditorApplication.Exit(0);
    }

    public static void BlueProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.center.z < 1.5f || b.center.z > 19f || b.min.y > .9f || b.size.z > 25f) continue;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue; var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                if (m.name.Contains("Blue") || (c.b > c.r + .25f && c.b > c.g + .08f))
                    Debug.Log("BLUEPROBE " + GetPath(r.transform) + " mat=" + m.name + " col=" + c + " min=" + b.min.ToString("F2") + " max=" + b.max.ToString("F2"));
            }
        }
        EditorApplication.Exit(0);
    }
    static string GetPath(Transform t) { string s = t.name; for (t = t.parent; t != null; t = t.parent) s = t.name + "/" + s; return s; }

    public static void BlueFloorProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/bluefloor"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetHour(22f); day.SetView(1);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        var shots = new (string n, Vector3 p, Vector3 d, float fov)[]
        {
            ("floor_aisle", new Vector3(.2f, .75f, 3.0f), new Vector3(-.9f, -.55f, 1f), 70),
            ("floor_wall", new Vector3(.3f, .9f, 6.0f), new Vector3(-1.1f, -.45f, .3f), 65),
            ("floor_wall_r", new Vector3(-.3f, .9f, 6.0f), new Vector3(1.1f, -.45f, .3f), 65),
            ("toilet_floor", new Vector3(.55f, 1.0f, 18.3f), new Vector3(.85f, -.75f, .15f), 75),
            ("toilet_floor2", new Vector3(.6f, .8f, 17.7f), new Vector3(.8f, -.5f, .9f), 75),
        };
        string[] names = { "Lower_Blue_Shell", "Shell_Lower_Blue_Shell_L", "Shell_Lower_Blue_Shell_R" };
        foreach (var s in shots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov; AtoLightReview.Shoot(cam, dir + "/" + s.n + "_before.png"); }
        var hidden = new List<Renderer>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (System.Array.IndexOf(names, r.name) >= 0) { r.enabled = false; hidden.Add(r); }
        Debug.Log("BLUEFLOOR hidden " + hidden.Count);
        foreach (var s in shots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov; AtoLightReview.Shoot(cam, dir + "/" + s.n + "_nolower.png"); }
        EditorApplication.Exit(0);
    }

    public static void AisleRatio()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/ratio"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetSaloonBrightness(1f);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (l.name.StartsWith("Saloon_Wide_Beam_")) Debug.Log("RBEAM " + l.name + " int=" + l.intensity.ToString("F2") + " mode=" + l.lightmapBakeType);
        var lk = System.Environment.GetEnvironmentVariable("LINER_K"); if (!string.IsNullOrEmpty(lk))
        {
            var lm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Interior_Ceiling_Liner.mat"); if (lm == null) Debug.Log("RATIO liner mat not found");
            else { var c = lm.GetColor("_BaseColor"); lm.SetColor("_BaseColor", c * float.Parse(lk)); Debug.Log("RATIO liner " + c + " -> " + lm.GetColor("_BaseColor")); }
        }
        cam.transform.position = new Vector3(.45f, 1.12f, 2.35f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.04f, -.02f, 1f)); cam.fieldOfView = 72;
        AtoLightReview.Shoot(cam, dir + "/aisle_" + System.Environment.GetEnvironmentVariable("RATIO_TAG") + ".png");
        EditorApplication.Exit(0);
    }

    public static void BlueWallProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.size.z > 3f || b.size.y < .25f || Mathf.Abs(b.center.x) > 1.6f || b.center.y < 0f) continue;
            if (b.center.z > 1.6f && b.center.z < 17.5f && b.size.x < 1.2f && b.size.y < 1.5f && Mathf.Abs(b.center.z - 9f) < 5.5f && false) continue;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !m.HasProperty("_BaseColor")) continue; var c = m.GetColor("_BaseColor");
                if (c.b > c.r + .12f && c.b > c.g + .05f)
                    Debug.Log("BLUEWALL " + GetPath(r.transform) + " mat=" + m.name + " col=" + c + " min=" + b.min.ToString("F2") + " max=" + b.max.ToString("F2"));
            }
        }
        EditorApplication.Exit(0);
    }

    public static void BlueWallShots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/bluewall"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        cam.transform.position = new Vector3(0f, 1.4f, 12.3f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -.03f, 1f)); cam.fieldOfView = 70;
        AtoLightReview.Shoot(cam, dir + "/before.png");
        var groups = new (string tag, string[] keys)[] { ("frontwall", new[] { "Front_Wall" }), ("vest", new[] { "Rear_Vestibule_End_Panel", "Rear_Vestibule_Front_Panel" }), ("upper", new[] { "Wall_Upper_" }), ("door", new[] { "Door_Leaf", "Rear_End_Wall" }) };
        foreach (var g in groups)
        {
            var hid = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) foreach (var k in g.keys) if (r.name.Contains(k)) { r.enabled = false; hid.Add(r); break; }
            Debug.Log("BLUEWALL hid " + g.tag + " " + hid.Count);
            AtoLightReview.Shoot(cam, dir + "/no_" + g.tag + ".png");
            foreach (var r in hid) r.enabled = true;
        }
        EditorApplication.Exit(0);
    }

    public static void WindowSeatProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var win = new List<string>(); var seat = new List<string>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds;
            if (r.name.StartsWith("Left_Passenger_Window_") && r.name.EndsWith("_Fill")) win.Add(b.center.z.ToString("F2") + " w=" + b.size.z.ToString("F2") + " y=" + b.min.y.ToString("F2") + "-" + b.max.y.ToString("F2"));
            if (r.name.Contains("Seat") && b.center.x > .2f && b.size.y > .4f && b.size.y < 1.6f && b.center.z > 2f && b.center.z < 16f) seat.Add(b.center.z.ToString("F2") + " " + GetPath(r.transform).Replace("CabInterior_Blockout/", ""));
        }
        win.Sort(); seat.Sort();
        Debug.Log("WSPROBE windows: " + string.Join(" | ", win));
        foreach (var s in seat) Debug.Log("WSPROBE seat " + s);
        EditorApplication.Exit(0);
    }

    public static void ReadingProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/reading"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>(); var rlt = Object.FindAnyObjectByType<SaloonReadingLights>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetHour(22f); day.SetView(1);
        Debug.Log("RPROBE spots=" + (rlt != null && rlt.spots != null ? rlt.spots.Length : -1) + " discs=" + (rlt != null && rlt.discs != null ? rlt.discs.Length : -1));
        if (rlt == null || rlt.spots == null || rlt.spots.Length == 0) { EditorApplication.Exit(0); return; }
        var s0 = rlt.spots[0]; var p0 = s0.transform.position; Debug.Log("RPROBE spot0 pos=" + p0.ToString("F2") + " dir=" + s0.transform.forward.ToString("F2") + " range=" + s0.range + " angle=" + s0.spotAngle + " base=" + rlt.spotIntensity);
        var d0 = rlt.discs != null && rlt.discs.Length > 0 ? rlt.discs[0] : null; if (d0 != null) Debug.Log("RPROBE disc0 pos=" + d0.bounds.center.ToString("F2") + " size=" + d0.bounds.size.ToString("F3") + " mat=" + d0.sharedMaterial.name);
        foreach (var m in new[] { SaloonLightMode.Standard, SaloonLightMode.Reading })
        {
            lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(m); rlt.Refresh();
            Debug.Log("RPROBE mode " + m + " spot0 enabled=" + s0.enabled + " int=" + s0.intensity.ToString("F2") + " disc emi=" + (d0 != null ? d0.sharedMaterial.GetColor("_EmissionColor").ToString() : "-"));
            var focus = d0 != null ? d0.bounds.center : p0;
            cam.transform.position = new Vector3(.3f, 1.1f, 3.8f); cam.transform.rotation = Quaternion.LookRotation(focus - cam.transform.position); cam.fieldOfView = 50;
            AtoLightReview.Shoot(cam, dir + "/" + m + "_lamp.png");
            cam.transform.position = new Vector3(focus.x > 0 ? -.35f : .35f, 1.15f, focus.z - .9f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(focus.x > 0 ? 1.2f : -1.2f, .55f, 1.0f)); cam.fieldOfView = 70;
            AtoLightReview.Shoot(cam, dir + "/" + m + "_seat.png");
        }
        EditorApplication.Exit(0);
    }

    public static void RatioSweep()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/ratio"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetSaloonBrightness(1f);
        cam.transform.position = new Vector3(.45f, 1.12f, 2.35f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.04f, -.02f, 1f)); cam.fieldOfView = 72;
        var all = new List<Light>(Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        var cfg = new (string tag, string key, int minK)[] { ("base", "", 99), ("nowash", "Wall_Wash", 0), ("nowash_far", "Wall_Wash", 2), ("nofill", "Seat_Fill", 0), ("nofill_far", "Seat_Fill", 2), ("noglow", "Ceiling_Glow", 0), ("norack", "Rack_Fill", 0), ("nobeam", "Wide_Beam", 0), ("nobeam_far", "Wide_Beam", 2) };
        foreach (var c in cfg)
        {
            var off = new List<Light>();
            foreach (var l in all)
            {
                if (c.key == "" || !l.name.Contains(c.key)) continue;
                int k = -1; foreach (var part in l.name.Split('_')) if (int.TryParse(part, out var v)) k = v; if (k < c.minK) continue;
                if (l.enabled) { l.enabled = false; off.Add(l); }
            }
            AtoLightReview.Shoot(cam, dir + "/sweep_" + c.tag + ".png"); Debug.Log("SWEEP " + c.tag + " off=" + off.Count);
            foreach (var l in off) l.enabled = true;
        }
        EditorApplication.Exit(0);
    }

    public static void BeamSweep()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/ratio"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetSaloonBrightness(1f);
        cam.transform.position = new Vector3(.45f, 1.12f, 2.35f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.04f, -.02f, 1f)); cam.fieldOfView = 72;
        var beams = new List<(Light l, float i0, int k)>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (l.name.StartsWith("Saloon_Wide_Beam_")) beams.Add((l, l.intensity, int.Parse(l.name.Substring("Saloon_Wide_Beam_".Length))));
        foreach (var (tag, maxK, f) in new[] { ("all_f70", 9, .7f), ("all_f50", 9, .5f), ("all_f35", 9, .35f), ("k0_f50", 0, .5f) })
        {
            foreach (var b in beams) b.l.intensity = b.i0 * (b.k <= maxK ? f : 1f);
            AtoLightReview.Shoot(cam, dir + "/beam_" + tag + ".png");
        }
        foreach (var b in beams) b.l.intensity = b.i0;
        EditorApplication.Exit(0);
    }

    public static void WindowBackProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds;
            if (r.name == "Passenger_Seat_Shell" && b.center.z > 2f && b.center.z < 16f) Debug.Log("WBP shell " + GetPath(r.transform).Split('/')[^2] + " cx=" + b.center.x.ToString("F2") + " cz=" + b.center.z.ToString("F3") + " sz=" + b.size.z.ToString("F2") + " sy=" + b.size.y.ToString("F2") + " ymin=" + b.min.y.ToString("F2") + " x=" + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2"));
            if (r.name.Contains("Passenger_Window_") && r.name.EndsWith("_Fill")) Debug.Log("WBP win " + r.name + " cz=" + b.center.z.ToString("F3") + " sz=" + b.size.z.ToString("F2"));
        }
        EditorApplication.Exit(0);
    }

    public static void NreProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var lamps = Object.FindAnyObjectByType<CabInteriorLighting>(); var fill = lamps.GetComponent<CabDiffuseFill>();
        // the failing state: a fixture still listed whose light component was destroyed (stale reference after a rebuild)
        var fx = lamps.Fixtures; int n = 0;
        for (int i = 0; i < fx.Length; i++) if (fx[i].light != null) { Object.DestroyImmediate(fx[i].light.gameObject); n++; if (n >= 2) break; }
        Debug.Log("NREPROBE destroyed lights=" + n);
        try { RenderSettings.ambientSkyColor = new Color(.2f, .25f, .4f); fill.Refresh(); lamps.SetSaloonMode(SaloonLightMode.Reading); fill.Refresh(); Debug.Log("NREPROBE refresh OK, no exception"); }
        catch (System.Exception e) { Debug.Log("NREPROBE EXCEPTION " + e.GetType().Name + " at " + e.StackTrace.Split((char)10)[0]); }
        EditorApplication.Exit(0);
    }

    public static void EndWallShots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/bluewall"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        cam.transform.position = new Vector3(.75f, 1.35f, 15.4f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(.2f, -.05f, 1f)); cam.fieldOfView = 55;
        AtoLightReview.Shoot(cam, dir + "/endwall_after_close.png");
        cam.transform.position = new Vector3(.2f, 1.2f, 14.0f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(.3f, -.02f, 1f)); cam.fieldOfView = 60;
        AtoLightReview.Shoot(cam, dir + "/endwall_after_wide.png");
        EditorApplication.Exit(0);
    }

    public static void FillSweep()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/ratio"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetSaloonBrightness(1f);
        cam.transform.position = new Vector3(.45f, 1.12f, 2.35f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.04f, -.02f, 1f)); cam.fieldOfView = 72;
        var items = new List<(Light l, float i0, int k, string kind)>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string kind = l.name.StartsWith("Saloon_Wide_Beam_") ? "beam" : l.name.StartsWith("Saloon_Seat_Fill_") ? "fill" : l.name.StartsWith("Saloon_Ceiling_Glow_") ? "glow" : l.name.StartsWith("Saloon_Wall_Wash_") ? "wash" : null;
            if (kind == null) continue; int k = -1; foreach (var part in l.name.Split('_')) if (int.TryParse(part, out var v)) k = v;
            items.Add((l, l.intensity, k, kind));
        }
        // (tag, beam k0 factor vs now, beam k>=1 factor vs now, fill k>=2 factor, fill k==1 factor)
        foreach (var (tag, b0, b1, f2, f1) in new[] { ("a_beamorig_fill1", 2.5f, 5.9f, 1f, 1f), ("b_b0orig_f2_50", 2.5f, 1f, .5f, 1f), ("c_b0orig_f2_30", 2.5f, 1f, .3f, 1f), ("d_b0orig_f2_30_f1_70", 2.5f, 1f, .3f, .7f), ("e_b0_x2_f2_20_f1_60", 2f, 1f, .2f, .6f) })
        {
            foreach (var it in items) { float f = 1f; if (it.kind == "beam") f = it.k == 0 ? b0 : b1; else if (it.kind == "fill") f = it.k >= 2 ? f2 : it.k == 1 ? f1 : 1f; it.l.intensity = it.i0 * f; }
            AtoLightReview.Shoot(cam, dir + "/fill_" + tag + ".png");
        }
        foreach (var it in items) it.l.intensity = it.i0;
        EditorApplication.Exit(0);
    }

    public static void ContinuityShots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/continuity"; System.IO.Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); day.SetView(1); day.SetHour(22f);
        lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
        var shots = new (string n, Vector3 p, Vector3 d, float fov)[]
        {
            ("front_left_up", new Vector3(.35f, 1.2f, 3.6f), new Vector3(-.75f, .55f, -1f), 62),
            ("front_right_up", new Vector3(-.35f, 1.2f, 3.6f), new Vector3(.75f, .55f, -1f), 62),
            ("rear_left_up", new Vector3(.35f, 1.2f, 14.6f), new Vector3(-.75f, .55f, 1f), 62),
            ("rear_right_up", new Vector3(-.35f, 1.2f, 14.6f), new Vector3(.75f, .55f, 1f), 62),
            ("front_wide", new Vector3(0f, 1.3f, 4.4f), new Vector3(0f, .12f, -1f), 78),
            ("rear_wide", new Vector3(0f, 1.3f, 13.8f), new Vector3(0f, .12f, 1f), 78),
        };
        foreach (var s in shots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.d); cam.fieldOfView = s.fov; AtoLightReview.Shoot(cam, dir + "/" + s.n + ".png"); }
        EditorApplication.Exit(0);
    }
}

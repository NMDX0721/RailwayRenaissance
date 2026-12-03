using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Interior exposure study. Batch: DaylightDiag.Run
// env DAY_MODE = "sources" (which light clips the tea corner at noon) or "times" (all views at noon / low sun / dusk / night); DAY_TAG names the output folder.
public static class DaylightDiag
{
    // The lower side wall sits closest to the washes and seat fills and read as pure white: give it its own slightly deeper warm liner.
    public static int DeepenLowerLiner()
    {
        const string path = "Assets/Resources/Cab/Passenger_Lower_Wainscot.mat";
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Warm_Liner.mat");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(src); m.SetColor("_BaseColor", new Color(.60f, .55f, .46f)); EditorUtility.SetDirty(m);
        int n = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!r.name.StartsWith("Passenger_Lower_Liner")) continue;
            var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && (ms[i] == src || ms[i] == m)) { ms[i] = m; n++; } r.sharedMaterials = ms;
        }
        return n;
    }

    // Rolls the blinds up in the saved scene. Batch: DaylightDiag.ApplyBlinds
    public static void ApplyBlinds()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Debug.Log("DAYDIAG blinds updated " + AtoSaloonCarpentry.RaiseSceneBlinds() + " lower liner " + DeepenLowerLiner());
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

// Which renderer / material is the wall below the windows. Batch: DaylightDiag.WallInfo
    public static void WallInfo()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (!(b.min.x < -1.3f && b.max.x > -1.5f && b.min.y < .7f && b.max.y > .6f && b.min.z < 29.5f && b.max.z > 29.5f)) continue;
            foreach (var m in r.sharedMaterials) if (m != null) Debug.Log("DAYDIAG wall " + r.name + " parent=" + r.transform.parent?.name + " mat=" + m.name + " " + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-") + " shader=" + m.shader.name + " emis=" + (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor").ToString() : "off") + " lm=" + r.lightmapIndex + " size=" + b.size + " asset=" + AssetDatabase.GetAssetPath(m));
        }
        EditorApplication.Exit(0);
    }

    public static void Run()
    {
        string mode = System.Environment.GetEnvironmentVariable("DAY_MODE") ?? "times";
        string Dir = "tools/ato_track/review/daylight/" + (System.Environment.GetEnvironmentVariable("DAY_TAG") ?? mode);
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        var views = new (string n, Vector3 p, Vector3 l, float f)[]
        {
            ("counter", new Vector3(.55f, 1.45f, 38.55f), new Vector3(-.85f, 1.0f, 39.85f), 70),
            ("pendants", new Vector3(.55f, 1.72f, 39.05f), new Vector3(-.62f, 1.88f, 39.75f), 60),
            ("saloon_tail", new Vector3(0f, 1.45f, 27f), new Vector3(0f, 1.2f, 40f), 62),
            ("saloon_side", new Vector3(.2f, 1.35f, 30f), new Vector3(-1.4f, 1.1f, 31f), 70),
            ("window_floor_L", new Vector3(.25f, 1.9f, 28.6f), new Vector3(-1.1f, .3f, 30.4f), 70),
            ("window_floor_R", new Vector3(-.25f, 1.9f, 28.6f), new Vector3(1.1f, .3f, 30.4f), 70),
            ("cab", new Vector3(.65f, 1.38f, .78f), new Vector3(.60f, 1.22f, -.8f), 65),
            ("exterior", new Vector3(8f, 2.2f, 30f), new Vector3(0f, 1.6f, 30f), 50),
        };
        void Setup(float hour)
        {
            day.SetHour(hour); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard);
            lamps.SetCabPreset(hour > 18f ? 1 : 0);
            Object.FindAnyObjectByType<SaloonReadingLights>()?.Refresh(); Object.FindAnyObjectByType<SaloonAmbientGlow>()?.Refresh();
            day.SetHour(hour);
        }
        void Shot(string name, (string n, Vector3 p, Vector3 l, float f) v)
        {
            cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.l - v.p); cam.fieldOfView = v.f;
            AtoLightReview.Shoot(cam, Dir + "/" + name + "_" + v.n + ".png");
        }
        if (mode == "sources")
        {
            var counter = views[0]; Setup(12f); Shot("all", views[1]);
            Light[] Under(string g) => Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => { for (var t = l.transform; t != null; t = t.parent) if (t.name == g) return true; return false; }).ToArray();
            Setup(12f);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.enabled && (l.transform.position - new Vector3(-.5f, 1.3f, 39.6f)).magnitude < l.range + .5f || l.type == LightType.Directional && l.enabled)
                    Debug.Log("DAYDIAG light " + l.name + " parent=" + (l.transform.parent ? l.transform.parent.name : "-") + " " + l.type + " I=" + l.intensity + " r=" + l.range);
            Shot("all", counter);
            foreach (var g in new[] { "Pendants", "Corner_Lamps", "Toilet_Module_v1" }) { Setup(12f); var ls = Under(g); foreach (var l in ls) l.enabled = false; Shot("no_" + g, counter); foreach (var l in ls) l.enabled = true; }
            Setup(12f); lamps.AllOff(); day.SetHour(12f); Shot("lamps_off", counter);
        }
        else if (mode == "shadow")
        {
            // does the sun reach the interior at all? same view with the sun on / off / on without shadows, and what the shadow rays hit
            var s0 = RenderSettings.sun;
            foreach (var (n, h) in new[] { ("noon", 12f), ("lowsun", 16.9f) })
            {
                Setup(h); lamps.AllOff(); day.SetHour(h);
                var v = views.First(x => x.n == "window_floor_L"); var w = views.First(x => x.n == "window_floor_R");
                Shot(n + "_on", v); Shot(n + "_on", w);
                s0.enabled = false; Shot(n + "_off", v); Shot(n + "_off", w); s0.enabled = true;
                var sh = s0.shadows; s0.shadows = LightShadows.None; Shot(n + "_noshadow", v); Shot(n + "_noshadow", w); s0.shadows = sh;
                var temp = new System.Collections.Generic.List<GameObject>();
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    var mf = r.GetComponent<MeshFilter>(); if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off || mf == null || mf.sharedMesh == null || r.bounds.max.z < 27f || r.bounds.min.z > 34f) continue;
                    var g = new GameObject(r.name + " [" + (r.sharedMaterial ? r.sharedMaterial.name : "-") + "]"); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); g.transform.localScale = r.transform.lossyScale; g.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; temp.Add(g);
                }
                Physics.SyncTransforms(); Physics.queriesHitBackfaces = true; var toSun = -s0.transform.forward; float side = Mathf.Sign(toSun.x);
                var count = new System.Collections.Generic.Dictionary<string, int>(); int open = 0, total = 0;
                for (float z = 28f; z <= 33f; z += .1f) for (float y = .95f; y <= 1.85f; y += .05f)
                {
                    var p0 = new Vector3(side * 1.25f, y, z); total++;
                    var hits = Physics.RaycastAll(p0, toSun, 8f).Where(q => temp.Contains(q.collider.gameObject)).OrderBy(q => q.distance).ToArray();
                    if (hits.Length == 0) open++; else { var k = hits[0].collider.name; count[k] = count.TryGetValue(k, out var c) ? c + 1 : 1; }
                }
                Debug.Log("DAYDIAG " + n + " toSun=" + toSun + " open=" + open + "/" + total + " shadowDistance=" + QualitySettings.shadowDistance + " rp=" + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.shadowDistance);
                foreach (var k in count.OrderByDescending(k => k.Value).Take(8)) Debug.Log("DAYDIAG   blocker " + k.Key + " x" + k.Value);
                foreach (var g in temp) Object.DestroyImmediate(g);
            }
        }
        else if (mode == "wall")
        {
            var v = views.First(x => x.n == "window_floor_L");
            Setup(23.5f); Shot("all", v);
            foreach (var key in new[] { "Wall_Wash", "Rack_Fill", "Seat_Fill", "Wide_Beam", "Ceiling_Glow" })
            {
                Setup(23.5f); var ls = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled && l.name.Contains(key)).ToArray();
                foreach (var l in ls) l.enabled = false; Debug.Log("DAYDIAG off " + key + " " + ls.Length + " Imax=" + (ls.Length > 0 ? ls.Max(l => l.intensity) : 0)); Shot("no" + key, v); foreach (var l in ls) l.enabled = true;
            }
            Setup(23.5f); lamps.AllOff(); day.SetHour(23.5f); Shot("lampsoff", v);
        }
        else if (mode == "sun")
        {
            // lamps off: only the sun and the sky light the interior, so window patches and any leak through walls show up
            foreach (var (n, h) in new[] { ("noon", 12f), ("lowsun", 16.9f), ("dusk", 18.35f) })
            {
                Setup(h); lamps.AllOff(); day.SetHour(h);
                foreach (var v in views.Where(v => v.n.StartsWith("window") || v.n == "counter" || v.n == "cab")) Shot(n, v);
            }
            Setup(12f); day.FakeWindowLightScale = 1f; Setup(12f); Shot("noon_fake1", views.First(v => v.n == "cab"));
        }
        else
        {
            foreach (var (n, h) in new[] { ("noon", 12f), ("lowsun", 16.9f), ("dusk", 18.35f), ("night", 23.5f) })
            {
                Setup(h);
                var sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.type == LightType.Directional && l.enabled);
                foreach (var l in sun) Debug.Log("DAYDIAG " + n + " directional " + l.name + " I=" + l.intensity.ToString("F2") + " dir=" + l.transform.forward + " shadows=" + l.shadows);
                foreach (var v in views) Shot(n, v);
            }
        }
        EditorApplication.Exit(0);
    }
}

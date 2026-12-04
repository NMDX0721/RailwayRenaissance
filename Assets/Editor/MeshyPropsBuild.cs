using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Props generated with Meshy (image-to-3D): material setup, size fitting and a neutral preview. Batch: MeshyPropsBuild.Preview
public static class MeshyPropsBuild
{
    const string Dir = "Assets/Models/Meshy/";
    static readonly Color Tone = new Color(.70f, .68f, .66f);   // the generated albedos glow under the rack lamps at full white

    internal static Material Mat(string folder, string file)
    {
        string tex = Dir + folder + "/" + file + "_base_color.png", path = Dir + folder + "/" + file + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Tone);
        m.SetFloat("_Smoothness", .12f); m.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(m);
        return m;
    }

    static Material Tinted(string folder, string file, Color c)
    {
        string path = Dir + folder + "/" + file + "_" + ColorUtility.ToHtmlStringRGB(c) + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Mat(folder, file)); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c * Tone); EditorUtility.SetDirty(m);
        return m;
    }

    static void Receive(List<Renderer> added)
    {
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>();
        if (fill != null) { fill.AddReceivers(added.ToArray()); EditorUtility.SetDirty(fill); }
    }

    // Swaps the box-shaped rack luggage (suitcases, duffels, totes) under `scope` for the Meshy models. The old boxes stay, with their renderers off. Idempotent.
    internal static int ReplaceBinBags(Transform scope = null)
    {
        var all = scope != null ? scope.GetComponentsInChildren<Transform>(true) : Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var old = new List<Transform>(); var stale = new List<GameObject>();
        foreach (var t in all)
        {
            if (t.name.StartsWith("Meshy_Bin_")) stale.Add(t.gameObject);
            else if (t.parent != null && t.parent.name == "Bags" && (t.name == "Bin_Suitcase" || t.name == "Bin_Suitcase_S" || t.name == "Bin_Suitcase_Handle" || t.name == "Bin_Duffel" || t.name == "Bin_Tote")) old.Add(t);
        }
        foreach (var s in stale) Object.DestroyImmediate(s);
        var tints = new Color?[] { null, new Color(.62f, .50f, .46f), new Color(.80f, .78f, .74f), new Color(.55f, .62f, .70f) };
        var added = new List<Renderer>(); int n = 0;
        foreach (var t in old)
        {
            var r = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>(); if (r == null || mf == null || mf.sharedMesh == null) continue;
            r.enabled = false; if (t.name == "Bin_Suitcase_Handle") continue;
            var mb = mf.sharedMesh.bounds; Vector3 c = t.TransformPoint(mb.center); float bottom = c.y - mb.extents.y * Mathf.Abs(t.lossyScale.y);
            float side = Mathf.Sign(c.x), aisleYaw = side > 0 ? -90f : 90f;   // local +z towards the aisle
            int seed = Mathf.Abs(Mathf.RoundToInt(c.z * 7f) + (side > 0 ? 1 : 0));
            float jitter = (seed % 5 - 2) * 1.5f;
            GameObject g;
            if (t.name == "Bin_Duffel") g = Spawn("DuffelBag", "DuffelBag", "Meshy_Bin_Duffel", null, new Vector3(side * 1.01f, bottom, c.z), aisleYaw + jitter, .50f);
            else if (t.name == "Bin_Tote") g = Spawn("Basket", "Basket", "Meshy_Bin_Basket", null, new Vector3(side * 1.01f, bottom, c.z), aisleYaw + jitter * 2f, .34f);
            else g = Spawn("Suitcase", "Suitcase", "Meshy_Bin_Suitcase", null, new Vector3(side * 1.07f, bottom, c.z), aisleYaw + jitter, t.name == "Bin_Suitcase_S" ? .46f : .60f, true, tints[seed % tints.Length]);
            if (g == null) continue;
            g.transform.SetParent(t.parent, true); n++; added.AddRange(g.GetComponentsInChildren<Renderer>(true));
        }
        Receive(added);
        return n;
    }

    // Batch: MeshyPropsBuild.Place
    public static void Place()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Debug.Log("MESHY bags " + ReplaceBinBags());
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("Meshy_Bin_"))
            {
                var rs = t.GetComponentsInChildren<Renderer>(true); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log("MESHY placed " + t.name + " " + t.root.name + " min=" + b.min.ToString("F2") + " max=" + b.max.ToString("F2") + " on=" + t.gameObject.activeInHierarchy);
            }
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
    }

    // Noon views of the props in the train. Batch: MeshyPropsBuild.Shots
    public static void Shots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/meshy"; Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .05f; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetCabPreset(0);
        Object.FindAnyObjectByType<SaloonReadingLights>()?.Refresh(); Object.FindAnyObjectByType<SaloonAmbientGlow>()?.Refresh(); day.SetHour(12f);
        var views = new (string n, Vector3 p, Vector3 l, float f)[]
        {
            ("rack_duffel", new Vector3(.40f, 1.55f, 34.3f), new Vector3(-1.0f, 1.98f, 36.0f), 58),
            ("rack_right", new Vector3(-.45f, 1.55f, 31.0f), new Vector3(1.05f, 1.98f, 33.2f), 62),
            ("rack_along", new Vector3(-.15f, 1.62f, 23.4f), new Vector3(.75f, 1.85f, 28.0f), 66),
            ("cab_nest", new Vector3(-.35f, .85f, .35f), new Vector3(-.96f, .05f, -.30f), 55),
            ("car2_nest", new Vector3(.35f, .85f, 38.25f), new Vector3(1.2f, .08f, 38.98f), 55),
        };
        foreach (var v in views)
        {
            cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.l - v.p); cam.fieldOfView = v.f;
            AtoLightReview.Shoot(cam, dir + "/" + v.n + ".png");
        }
        EditorApplication.Exit(0);
    }

    static Bounds WorldBounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>(true); var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // A holder whose origin is the bottom centre of the prop; the longest horizontal side equals `length` and runs along local x.
    internal static GameObject Spawn(string folder, string file, string name, Transform parent, Vector3 bottomWorld, float yaw, float length, bool flat = false, Color? tint = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + folder + "/" + file + ".fbx");
        if (pf == null) { Debug.LogError("MESHY missing " + folder + "/" + file); return null; }
        var holder = new GameObject(name); holder.layer = 30;
        var model = Object.Instantiate(pf, holder.transform); model.name = file;
        var b = WorldBounds(model);
        if (b.size.z > b.size.x) { model.transform.rotation = Quaternion.Euler(0, 90, 0) * model.transform.rotation; b = WorldBounds(model); }
        float s = length / b.size.x; model.transform.localScale *= s; model.transform.position *= s; b = WorldBounds(model);
        model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        if (flat)
        {   // lay it down on its back: the top (handle) turns to local +z
            model.transform.RotateAround(Vector3.zero, Vector3.right, 90f); b = WorldBounds(model);
            model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        }
        var mat = tint.HasValue ? Tinted(folder, file, tint.Value) : Mat(folder, file);
        foreach (var t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
        {
            var ms = new Material[r.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = mat;
            r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.On;
        }
        holder.transform.SetPositionAndRotation(bottomWorld, Quaternion.Euler(0, yaw, 0));
        if (parent != null) holder.transform.SetParent(parent, true);
        return holder;
    }

    public static void Preview()
    {
        AssetDatabase.Refresh();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .55f, .58f);
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(45, -30, 0);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * .6f;
        var fm = new Material(Shader.Find("Universal Render Pipeline/Lit")); fm.SetColor("_BaseColor", new Color(.55f, .55f, .55f)); fm.SetFloat("_Smoothness", .05f); floor.GetComponent<Renderer>().sharedMaterial = fm;
        var items = new[] { ("Suitcase", "Suitcase", .62f), ("DuffelBag", "DuffelBag", .60f), ("Basket", "Basket", .40f), ("MouseNest", "MeshyMouseNest", .30f) };
        float x = -1.05f;
        foreach (var (folder, file, len) in items)
        {
            var g = Spawn(folder, file, file, null, new Vector3(x, 0, 0), 0, len); if (g == null) continue; x += .70f;
            int tris = 0; foreach (var mf in g.GetComponentsInChildren<MeshFilter>()) tris += (int)mf.sharedMesh.triangles.Length / 3;
            Debug.Log("MESHY " + file + " size=" + WorldBounds(g).size.ToString("F3") + " tris=" + tris);
        }
        var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.75f, .78f, .82f); cam.fieldOfView = 34; cam.nearClipPlane = .05f;
        string dir = "tools/ato_track/review/meshy"; Directory.CreateDirectory(dir);
        cam.transform.position = new Vector3(0, 1.25f, -3.0f); cam.transform.LookAt(new Vector3(0, .12f, 0)); AtoLightReview.Shoot(cam, dir + "/preview_front.png");
        cam.transform.position = new Vector3(2.4f, 1.5f, 1.9f); cam.transform.LookAt(new Vector3(0, .1f, 0)); AtoLightReview.Shoot(cam, dir + "/preview_back.png");
        AssetDatabase.SaveAssets();
    }
}

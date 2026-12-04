using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The detailed mouse nest (tools/passenger/build_mouse_nest.py) in both cabs and the car-2 corner. Batch: MouseNestBuild.Apply, MouseNestBuild.Shots
public static class MouseNestBuild
{
    const string Dir = "Assets/Models/Cab/Mouse/", TexDir = Dir + "NestTextures/", MatDir = "Assets/Materials/Car2Counter/";

    static Material Mat(string key)
    {
        var (tex, c) = key switch
        {
            "straw_light" => ("nest_straw", new Color(.86f, .66f, .34f)),
            "straw_mid" => ("nest_straw", new Color(.70f, .49f, .22f)),
            "straw_dark" => ("nest_straw", new Color(.52f, .33f, .15f)),
            "straw_core" => ("nest_straw", new Color(.30f, .19f, .09f)),
            "twig" => ("nest_bark", new Color(.46f, .24f, .14f)),
            "wheat" => ("nest_straw", new Color(.88f, .70f, .36f)),
            "linen" => ("nest_linen", new Color(.80f, .78f, .74f)),
            "gingham" => ("nest_gingham", new Color(.82f, .82f, .82f)),
            _ => ("nest_straw", new Color(.86f, .78f, .62f)),   // torn paper
        };
        string path = MatDir + "Nest_Rich_" + key + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + tex + ".png")); m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", key.StartsWith("straw") || key == "wheat" ? .14f : .04f); m.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(m);
        return m;
    }

    // origin = bottom centre of the nest
    internal static GameObject Spawn(Transform parent, Vector3 pos, float yaw)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "MouseNestRich.fbx");
        if (pf == null) { Debug.LogError("NEST missing model"); return null; }
        var g = Object.Instantiate(pf); g.name = "Mouse_Nest";
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        var mats = new Dictionary<string, Material>();
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
        {
            int i = r.name.IndexOf("__"); if (i < 0) continue;
            string key = r.name.Substring(i + 2); int d = key.IndexOf('.'); if (d > 0) key = key.Substring(0, d);
            if (!mats.TryGetValue(key, out var m)) mats[key] = m = Mat(key);
            r.sharedMaterials = new[] { m }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        if (parent != null) g.transform.SetParent(parent, true);
        return g;
    }

    public static void Apply()
    {
        AssetDatabase.Refresh();
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var found = new List<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == "Mouse_Nest") found.Add(t);
        var added = new List<Renderer>();
        foreach (var t in found)
        {
            // the picture's front (+z of the model) faces into the room: tail cab is the head cab turned round
            var g = Spawn(null, t.position, t.position.z > 50f ? 205f : t.position.z > 30f ? -105f : 25f);
            if (g == null) return;
            g.transform.SetParent(t.parent, true); added.AddRange(g.GetComponentsInChildren<Renderer>(true));
            Object.DestroyImmediate(t.gameObject);
        }
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>();
        if (fill != null) { fill.AddReceivers(added.ToArray()); EditorUtility.SetDirty(fill); }
        int tris = 0; if (added.Count > 0) foreach (var mf in added[0].transform.parent.GetComponentsInChildren<MeshFilter>()) tris += mf.sharedMesh.triangles.Length / 3;
        Debug.Log("NEST replaced " + found.Count + " tris each " + tris);
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
    }

    // Noon close-ups. Batch: MouseNestBuild.Shots
    public static void Shots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/nest"; Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetCabPreset(0); day.SetHour(12f);
        var views = new (string n, Vector3 p, Vector3 l, float f)[]
        {
            ("cab_close", new Vector3(-.66f, .36f, -.02f), new Vector3(-.96f, .055f, -.30f), 42),
            ("cab_nest", new Vector3(-.35f, .85f, .35f), new Vector3(-.96f, .05f, -.30f), 55),
            ("car2_close", new Vector3(.82f, .40f, 38.72f), new Vector3(1.20f, .05f, 38.98f), 46),
            ("car2_corner", new Vector3(.35f, .85f, 38.25f), new Vector3(1.2f, .08f, 38.98f), 55),
        };
        foreach (var v in views)
        {
            cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.l - v.p); cam.fieldOfView = v.f;
            AtoLightReview.Shoot(cam, dir + "/" + v.n + ".png");
        }
        EditorApplication.Exit(0);
    }
}

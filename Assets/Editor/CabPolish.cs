using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using RailwayRenaissance.Cab;

// Driver's cab polish pass (docs/cab-polish-plan.md). Applied to the existing scene objects, idempotent; the cab generators stay untouched.
public static class CabPolish
{
    // Step 1: the two large black foreground boxes are the instrument hood lamps (housing + diffuser + retainers). Make them slim, tucked lamps.
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("Instrument_Hood_Light_") || t.parent == null || t.name.Contains("_Housing")) continue;
            if (Mathf.Abs(t.localScale.x - 1f) > .01f) continue;          // already polished
            t.localScale = new Vector3(.42f, .5f, .42f);
            t.position += new Vector3(0, -.015f, -.09f);
            Debug.Log("CABPOLISH hood lamp slimmed: " + t.name);
        }
        AddEmergencyButton();
        AddLabels();
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        Review();
    }

    // Step 2: red emergency-stop mushroom button with a bezel and a legend plate on the auxiliary control plate (as on the 0-series console, plan item 3).
    static void AddEmergencyButton()
    {
        var plate = GameObject.Find("Auxiliary_Control_Plate"); if (plate == null) return;
        var old = plate.transform.Find("Emergency_Stop_Button"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject("Emergency_Stop_Button").transform; root.SetParent(plate.transform, true);
        var b = plate.GetComponent<Renderer>().bounds;
        float zf = b.max.z + .004f;
        Material M(string n, Color c, float smooth)
        {
            string path = "Assets/Resources/Cab/" + n + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m); return m;
        }
        GameObject Part(PrimitiveType t, string n, Vector3 pos, Vector3 scale, Material m)
        {
            var o = GameObject.CreatePrimitive(t); o.name = n; o.transform.SetParent(root, true); o.transform.position = pos; o.transform.localScale = scale;
            o.transform.rotation = Quaternion.Euler(90, 0, 0); o.GetComponent<Renderer>().sharedMaterial = m; Object.DestroyImmediate(o.GetComponent<Collider>()); o.layer = plate.layer; return o;
        }
        var c0 = new Vector3(b.min.x + .075f, b.max.y - .07f, zf);
        Part(PrimitiveType.Cylinder, "Bezel", c0, new Vector3(.062f, .004f, .062f), M("Cab_Button_Bezel", new Color(.55f, .55f, .52f), .55f));
        Part(PrimitiveType.Cylinder, "Stem", c0 + new Vector3(0, 0, .008f), new Vector3(.034f, .008f, .034f), M("Cab_Button_Stem", new Color(.08f, .08f, .08f), .3f));
        Part(PrimitiveType.Sphere, "Mushroom", c0 + new Vector3(0, 0, .02f), new Vector3(.05f, .014f, .05f), M("Cab_Button_Red", new Color(.72f, .05f, .04f), .55f));
        var tag = GameObject.CreatePrimitive(PrimitiveType.Cube); tag.name = "Legend_Plate"; tag.transform.SetParent(root, true);
        tag.transform.position = c0 + new Vector3(0, -.05f, -.002f); tag.transform.localScale = new Vector3(.075f, .018f, .002f);
        tag.GetComponent<Renderer>().sharedMaterial = M("Cab_Button_Legend", new Color(.86f, .84f, .74f), .2f); Object.DestroyImmediate(tag.GetComponent<Collider>()); tag.layer = plate.layer;
        Debug.Log("CABPOLISH emergency button at " + c0);
    }

    // Step 3: pointer name tags (HoloLabelTarget + collider) on the main controls; one HoloLabelCursor in the scene.
    static void AddLabels()
    {
        if (Object.FindAnyObjectByType<RailwayRenaissance.Cab.HoloLabelCursor>() == null) new GameObject("Holo_Label_Cursor").AddComponent<RailwayRenaissance.Cab.HoloLabelCursor>();
        void Tag(string objName, string label, string hint)
        {
            var go = GameObject.Find(objName); if (go == null) { Debug.Log("CABPOLISH label target missing: " + objName); return; }
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var tgt = go.GetComponent<RailwayRenaissance.Cab.HoloLabelTarget>(); if (tgt == null) tgt = go.AddComponent<RailwayRenaissance.Cab.HoloLabelTarget>(); tgt.label = label; tgt.hint = hint;
            var bc = go.GetComponent<BoxCollider>(); if (bc == null) bc = go.AddComponent<BoxCollider>(); bc.isTrigger = false;
            bc.center = go.transform.InverseTransformPoint(b.center); var ls = go.transform.InverseTransformVector(b.size); bc.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
            Debug.Log("CABPOLISH label " + label + " on " + objName);
        }
        Tag("Brake_Valve_Photo_Study", "制动阀", "下压 = 制动");
        Tag("Controller_Handwheel_Study", "司控器", "旋转 = 牵引/惰行");
        Tag("Speedometer_Photo_Study", "速度表", "");
        Tag("Duplex_Air_Pressure_Gauge_Pair", "风压表", "总风缸 / 制动缸");
        Tag("PianoSwitches_10Gang", "开关组", "点击切换");
        Tag("StartupControlsWithoutKey", "启动控制", "");
        Tag("Emergency_Stop_Button", "紧急制动", "拍下");
        Tag("Radio_Receiver_Visual_Only", "无线电", "");
    }

    public static void Review()
    {
        string dir = "tools/ato_track/review/cab"; Directory.CreateDirectory(dir);
        var cam = Camera.main; cam.transform.SetParent(null);
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); if (day != null) { day.UseSkyInstance(); day.SetHour(12f); }
        cam.farClipPlane = 3000; cam.fieldOfView = 70;
        cam.transform.position = new Vector3(.65f, 1.38f, .78f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.05f, -.16f, -1.58f));
        AtoLightReview.Shoot(cam, dir + "/cab_driver.png");
        EditorApplication.Exit(0);
    }
}

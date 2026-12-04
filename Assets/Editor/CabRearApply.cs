using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Scene application of the rear-cab model (tools/cab/build_cab_rear.py -> CabRear.fbx). Idempotent; driver-cab only.
public static partial class CabRear
{
    const string RearFbx = "Assets/Models/Cab/Upgrade/CabRear.fbx";
    const string AtlasPath = "Assets/Textures/Cab/CabRear_Atlas.png";

    static Material Mat(string n, Color c, float metal, float smooth)
    {
        string path = "Assets/Resources/Cab/" + n + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m); return m;
    }

    static System.Collections.Generic.Dictionary<string, Material> Materials()
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
        if (imp != null) { imp.sRGBTexture = true; imp.mipmapEnabled = true; imp.anisoLevel = 8; imp.maxTextureSize = 4096; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.SaveAndReimport(); }
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        var d = new System.Collections.Generic.Dictionary<string, Material>
        {
            ["CabRear_Cream"] = Mat("CabRear_Cream", new Color(.84f, .78f, .60f), 0, .30f),
            ["CabRear_Alu"] = Mat("CabRear_Alu", new Color(.72f, .74f, .74f), .9f, .6f),
            ["CabRear_Grey"] = Mat("CabRear_Grey", new Color(.62f, .64f, .65f), 0, .4f),
            ["CabRear_Black"] = Mat("CabRear_Black", new Color(.03f, .03f, .035f), 0, .5f),
            ["CabRear_Rubber"] = Mat("CabRear_Rubber", new Color(.02f, .02f, .02f), 0, .2f),
            ["CabRear_Chrome"] = Mat("CabRear_Chrome", new Color(.80f, .81f, .82f), 1, .85f),
            ["CabRear_Beige"] = Mat("CabRear_Beige", new Color(.80f, .72f, .54f), 0, .4f),
            ["CabRear_LampGreen"] = Mat("CabRear_LampGreen", new Color(.12f, .75f, .25f), 0, .7f),
            ["CabRear_LampRed"] = Mat("CabRear_LampRed", new Color(.85f, .10f, .08f), 0, .7f),
            ["CabRear_LampAmber"] = Mat("CabRear_LampAmber", new Color(.95f, .62f, .10f), 0, .7f),
            ["CabRear_ExtRed"] = Mat("CabRear_ExtRed", new Color(.72f, .06f, .05f), 0, .6f),
            ["CabRear_Wire"] = Mat("CabRear_Wire", new Color(.10f, .10f, .11f), .6f, .4f),
            ["CabRear_BlindBlue"] = Mat("CabRear_BlindBlue", new Color(.14f, .20f, .46f), 0, .1f),
            ["CabRear_DeskGreen"] = Mat("CabRear_DeskGreen", new Color(.14f, .34f, .24f), 0, .35f),
            ["CabRear_Louver"] = Mat("CabRear_Louver", new Color(.45f, .47f, .46f), .5f, .4f),
            ["CabRear_Clear"] = Mat("CabRear_Clear", new Color(.80f, .90f, .92f, .22f), 0, .9f),
            ["CabRear_Atlas"] = Mat("CabRear_Atlas", Color.white, 0, .45f),
            ["CabRear_AtlasGlow"] = Mat("CabRear_AtlasGlow", Color.white, 0, .5f),
            ["CabSeat_Moquette"] = Mat("CabSeat_Moquette", new Color(.075f, .095f, .155f), 0, .08f),
            ["CabSeat_Shell"] = Mat("CabSeat_Shell", new Color(.05f, .055f, .055f), 0, .45f),
        };
        foreach (var k in new[] { "CabRear_Atlas", "CabRear_AtlasGlow" }) { d[k].SetTexture("_BaseMap", atlas); d[k].mainTexture = atlas; }
        var g = d["CabRear_AtlasGlow"]; g.EnableKeyword("_EMISSION"); g.SetTexture("_EmissionMap", atlas); g.SetColor("_EmissionColor", new Color(.85f, .85f, .85f)); g.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        foreach (var k in new[] { "CabRear_LampGreen", "CabRear_LampRed", "CabRear_LampAmber" })
        { var m = d[k]; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * .35f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        var c = d["CabRear_Clear"]; c.SetFloat("_Surface", 1); c.SetFloat("_Blend", 0); c.SetFloat("_SrcBlend", 5); c.SetFloat("_DstBlend", 10); c.SetFloat("_ZWrite", 0);
        c.SetOverrideTag("RenderType", "Transparent"); c.renderQueue = 3000; c.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); c.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        foreach (var m in d.Values) EditorUtility.SetDirty(m);
        return d;
    }

    static HoloAction Anchor(string n, Transform parent, Vector3 worldPos, string word, float range, UnityEngine.Events.UnityAction target, int layer)
    {
        var go = new GameObject(n); go.layer = layer; go.transform.SetParent(parent, false); go.transform.position = worldPos;
        var act = go.AddComponent<HoloAction>(); act.word = word; act.range = range;
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(act.onSuccess, target);
        return act;
    }

    static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    static void Label(Transform t, string label, string hint)
    {
        var tgt = t.GetComponent<HoloLabelTarget>(); if (tgt == null) tgt = t.gameObject.AddComponent<HoloLabelTarget>(); tgt.label = label; tgt.hint = hint;
        var b = BoundsOf(t); var bc = t.GetComponent<BoxCollider>(); if (bc == null) bc = t.gameObject.AddComponent<BoxCollider>(); bc.isTrigger = false;
        bc.center = t.InverseTransformPoint(b.center); var ls = t.InverseTransformVector(b.size); bc.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
    }

    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var map = Materials();
        var old = GameObject.Find("Cab_Rear"); if (old != null) Object.DestroyImmediate(old);
        // remove everything this tool added earlier (re-run safe), including door dressing parented to the door pivot
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && (t.name.StartsWith("CabRear_Group_") || t.name.StartsWith("Door__") || t.name.StartsWith("Switch__") || t.name.StartsWith("FoldSeat__"))) Object.DestroyImmediate(t.gameObject);
        var host = GameObject.Find("CabInterior_Blockout"); int layer = host.layer;
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(RearFbx); if (fbx == null) throw new System.InvalidOperationException("missing " + RearFbx);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, host.transform); inst.name = "Cab_Rear";
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) { if (ms[i] != null && map.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("CABREAR material not mapped: " + (ms[i] ? ms[i].name : "null") + " on " + r.name); }
            r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var oldBox = GameObject.Find("Rear_Electrical_Service_Panel"); if (oldBox != null) oldBox.SetActive(false);

        var doorPivot = GameObject.Find("Passenger_Passage_Door_Pivot");
        var groups = new System.Collections.Generic.Dictionary<string, Transform>();
        Transform Group(string g)
        {
            if (!groups.TryGetValue(g, out var gt))
            {
                var go = new GameObject("CabRear_Group_" + g); go.layer = layer; go.transform.SetParent(host.transform, false); gt = go.transform; groups[g] = gt;
            }
            return gt;
        }
        var meshes = new System.Collections.Generic.List<Transform>(); var pivots = new System.Collections.Generic.Dictionary<string, Vector3>();
        foreach (Transform c in inst.transform) { if (c.name.StartsWith("PIVOT__")) pivots[c.name.Substring(7)] = c.position; else meshes.Add(c); }
        foreach (var m in meshes)
        {
            int k = m.name.IndexOf("__"); string g = k > 0 ? m.name.Substring(0, k) : "Misc";
            m.SetParent(g == "Door" && doorPivot != null ? doorPivot.transform : Group(g), true);
        }
        Object.DestroyImmediate(inst);
        foreach (var kv in pivots) Debug.Log("CABREAR pivot " + kv.Key + " " + kv.Value.ToString("F3"));

        var lever = GameObject.Find("Switch__Lever_Cabin");
        var sw = new GameObject("CabRear_Group_Lever_Cabin"); sw.layer = layer; sw.transform.SetParent(Group("Switch"), false); sw.transform.position = pivots["Lever_Cabin"];
        lever.transform.SetParent(sw.transform, true);
        var swc = sw.AddComponent<CabRearSwitch>();
        Label(sw.transform, "室内灯", "点击切换");
        Anchor("Holo_Action_Rear_Cabin_Light", sw.transform, sw.transform.position + new Vector3(0, .02f, -.06f), "室内灯", 1.6f, swc.Toggle, layer);

        var pan = GameObject.Find("FoldSeat__Pan");
        var pv = new GameObject("CabRear_Group_FoldSeat_Pivot"); pv.layer = layer; pv.transform.SetParent(Group("FoldSeat"), false); pv.transform.position = pivots["FoldSeat"];
        pan.transform.SetParent(pv.transform, true);
        var fs = pv.AddComponent<CabFoldSeat>(); fs.SetOpen(0);
        Label(pv.transform, "折叠座椅", "点击展开/收起");
        Anchor("Holo_Action_Rear_Fold_Seat", pv.transform, new Vector3(pivots["FoldSeat"].x, 0.80f, 1.70f), "折叠座椅", 1.6f, fs.Toggle, layer);

        void L(string grp, string label, string hint) { var t = GameObject.Find("CabRear_Group_" + grp); if (t != null) Label(t.transform, label, hint); }
        L("Switch", "后壁开关盘", "室内灯 / 制动 / 非常"); L("CommUnit", "乘务员通话装置", "双手柄"); L("WallPhone", "壁挂电话", ""); L("WallHorn", "警笛喇叭", "");
        L("Extinguisher", "灭火器", ""); L("HangMon", "监视器", ""); L("RearMonitor", "后视显示器", ""); L("CabinetUpper", "设备柜", ""); L("CabinetLow", "设备柜", "");
        L("Atc", "ATC 显示器", ""); L("DrivePanel", "小型驾驶盘", ""); L("Desk", "电子控制盘", "电压表 / ATC 手柄 / 拨动开关");

        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        RunShots("after");
        EditorApplication.Exit(0);
    }

    // Not saved: fold seat unfolded, cabin lights switched off from the rear panel.
    public static void ExtraShots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var cam = Camera.main; cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .03f;
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        day.UseSkyInstance(); AtoRenderQualityAccessPublic.Set(true); day.SetHour(12f); day.SetView(0); lamps.AllOff();
        var fs = Object.FindAnyObjectByType<CabFoldSeat>(); fs.SetOpen(1);
        void S(string n, Vector3 p, Vector3 d, float fov) { cam.transform.position = p; cam.transform.rotation = Quaternion.LookRotation(d); cam.fieldOfView = fov; AtoLightReview.Shoot(cam, Dir + "/extra_" + n + ".png"); }
        S("foldseat_open", new Vector3(-0.30f, 1.40f, 0.75f), new Vector3(-0.45f, -0.45f, 1f), 70);
        S("foldseat_open_side", new Vector3(-0.30f, 1.15f, 1.35f), new Vector3(-0.55f, -0.25f, 0.45f), 70);
        fs.SetOpen(0);
        lamps.SetCabPreset(0); var sw = Object.FindAnyObjectByType<CabRearSwitch>(); sw.Toggle();
        Debug.Log("REARSWITCH ceiling after toggle=" + lamps.CabCeilingOn);
        S("switch_lamp_off", new Vector3(0.80f, 1.55f, 1.15f), new Vector3(0.10f, -0.15f, 1f), 55);
        sw.Toggle(); Debug.Log("REARSWITCH ceiling after 2nd toggle=" + lamps.CabCeilingOn);
        S("switch_lamp_on", new Vector3(0.80f, 1.55f, 1.15f), new Vector3(0.10f, -0.15f, 1f), 55);
        S("desk_electronics", new Vector3(0.12f, 1.30f, 0.45f), new Vector3(0.0f, -0.62f, -1f), 50);
        S("atc_close", new Vector3(0.80f, 1.40f, 0.35f), new Vector3(0.0f, -0.35f, -1f), 45);
        S("door_close", new Vector3(0.0f, 1.45f, 1.15f), new Vector3(0.0f, -0.05f, 1f), 45);
        S("extinguisher_close", new Vector3(1.05f, 1.45f, 1.20f), new Vector3(0.19f, -0.80f, 0.65f), 45);
        S("comm_close", new Vector3(1.05f, 1.55f, 1.25f), new Vector3(-0.25f, -0.62f, 0.55f), 45);
        S("phone_horn_close", new Vector3(0.95f, 1.60f, 1.15f), new Vector3(0.35f, 0.05f, 1f), 55);
        S("monitors_close", new Vector3(-0.60f, 1.55f, 1.10f), new Vector3(-0.15f, 0.30f, 1f), 50);
        AtoRenderQualityAccessPublic.Set(false);
        EditorApplication.Exit(0);
    }
}

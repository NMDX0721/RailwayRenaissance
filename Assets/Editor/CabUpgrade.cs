using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

// Driver's cab upgrade (docs/for-ai/cab-upgrade-plan.md). Driver-cab-only file; never touches the saloon objects.
public static class CabUpgrade
{
    const string Dir = "tools/ato_track/review/cab";

    public static void Dump()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.center.z > 1.9f || b.center.z < -1.2f || Mathf.Abs(b.center.x) > 1.6f || b.center.y < .2f || b.center.y > 2.4f) continue;
            if (b.size.magnitude > 4f) continue;
            sb.AppendLine(r.name + " | parent=" + (r.transform.parent ? r.transform.parent.name : "") + " | c=" + b.center.ToString("F3") + " s=" + b.size.ToString("F3") + " | mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null"));
        }
        File.WriteAllText(Dir + "/cab_dump.txt", sb.ToString());
        var l = Object.FindAnyObjectByType<CabInteriorLighting>();
        var sl = new StringBuilder();
        foreach (var f in l.Fixtures) if (f.circuit != InteriorLightCircuit.PassengerFront && f.circuit != InteriorLightCircuit.PassengerRear) sl.AppendLine(f.circuit + " " + f.light.name + " I=" + f.intensity + " col=" + f.light.color + " cct=" + f.light.useColorTemperature + "/" + f.light.colorTemperature);
        File.WriteAllText(Dir + "/cab_lights.txt", sl.ToString());
        EditorApplication.Exit(0);
    }

    const string SeatFbx = "Assets/Models/Cab/Upgrade/CabSeat.fbx";
    const string RailsFbx = "Assets/Models/Cab/Upgrade/CabSeatRails.fbx";
    const string FitFbx = "Assets/Models/Cab/Upgrade/CabFittings.fbx";
    const float StripIntensity = 1.4f;

    static Material Mat(string n, Color c, float metal, float smooth)
    {
        string path = "Assets/Resources/Cab/" + n + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m); return m;
    }

    static System.Collections.Generic.Dictionary<string, Material> Materials()
    {
        return new System.Collections.Generic.Dictionary<string, Material>
        {
            ["CabSeat_Moquette"] = SeatFabric.Setup(Mat("CabSeat_Moquette", new Color(.075f, .095f, .155f), 0, .08f), 1.1f, .08f),
            ["CabSeat_Bolster"] = SeatFabric.Setup(Mat("CabSeat_Bolster", new Color(.055f, .068f, .112f), 0, .08f), .9f, .08f),
            ["CabSeat_Piping"] = Mat("CabSeat_Piping", new Color(.04f, .045f, .065f), 0, .35f),
            ["CabSeat_Thread"] = Mat("CabSeat_Thread", new Color(.55f, .56f, .60f), 0, .3f),
            ["CabSeat_Shell"] = Mat("CabSeat_Shell", new Color(.05f, .055f, .055f), 0, .45f),
            ["CabSeat_Chrome"] = Mat("CabSeat_Chrome", new Color(.74f, .76f, .76f), .9f, .7f),
            ["CabSeat_Rubber"] = Mat("CabSeat_Rubber", new Color(.02f, .02f, .02f), 0, .25f),
            ["CabPhone_Housing"] = Mat("CabPhone_Housing", new Color(.62f, .58f, .46f), 0, .45f),
            ["CabPhone_Base"] = Mat("CabPhone_Base", new Color(.06f, .06f, .065f), 0, .45f),
            ["CabPhone_Brass"] = Mat("CabPhone_Brass", new Color(.62f, .50f, .24f), .55f, .55f),
            ["CabPhone_Handset"] = Mat("CabPhone_Handset", new Color(.035f, .035f, .04f), 0, .65f),
            ["CabPhone_Cord"] = Mat("CabPhone_Cord", new Color(.035f, .04f, .035f), 0, .35f),
            ["CabPhone_Key"] = Mat("CabPhone_Key", new Color(.74f, .71f, .60f), 0, .4f),
            ["CabVisor_Tint"] = Mat("CabVisor_Tint", new Color(.08f, .20f, .15f), 0, .75f),
            ["CabVisor_Frame"] = Mat("CabVisor_Frame", new Color(.10f, .13f, .12f), .4f, .45f),
        };
    }

    static GameObject Place(string fbxPath, string name, Transform parent, int layer, System.Collections.Generic.Dictionary<string, Material> map)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null) throw new System.InvalidOperationException("missing " + fbxPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx, parent); go.name = name;
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) if (ms[i] != null && map.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("CABUPGRADE material not mapped: " + (ms[i] ? ms[i].name : "null") + " on " + r.name);
            r.sharedMaterials = ms;
        }
        return go;
    }

    static void Remove(string objName) { var g = GameObject.Find(objName); if (g != null) Object.DestroyImmediate(g); }

    // Idempotent; re-run after any rebuild of the graded scene. Ends by rendering the "after" shots.
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var map = Materials();
        foreach (var n in new[] { "Cab_Seat_Driver", "Cab_Seat_Assistant", "Cab_Phone_Set", "Cab_Sun_Visor", "Cab_Visor_Strip_Light" }) Remove(n);

        // 1) seats: three boxes each -> Blender seat (model is centred on the pivot, which sits on the floor)
        foreach (var who in new[] { "Driver", "Assistant" })
        {
            var pivot = GameObject.Find(who + "_Seat_Pivot"); if (pivot == null) { Debug.LogWarning("CABUPGRADE no " + who + " seat pivot"); continue; }
            foreach (var part in new[] { "_Seat_Pedestal", "_Seat_Cushion", "_Seat_Back" }) Remove(who + part);
            var seat = Place(SeatFbx, "Cab_Seat_" + who, pivot.transform, pivot.layer, map);
            Debug.Log("CABUPGRADE seat " + who + " at " + seat.transform.position);
            AddSeatSlide(who, pivot, seat);
        }

        // 2) sun visor (replaces the black placeholder slab) and the 0-series style desk telephone, both authored in absolute cab coordinates
        var host = GameObject.Find("CabInterior_Blockout"); int hl = host != null ? host.layer : 0; var hp = host != null ? host.transform : null;
        Remove("Driver_Sun_Visor_Reserved");
        var fit = Place(FitFbx, "Cab_Fittings_Upgrade", hp, hl, map);
        fit.transform.position = Vector3.zero;
        PrefabUtility.UnpackPrefabInstance(fit, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);   // children are re-parented below
        var visorG = new GameObject("Cab_Sun_Visor").transform; var phoneG = new GameObject("Cab_Phone_Set").transform;
        visorG.SetParent(hp, false); phoneG.SetParent(hp, false); visorG.gameObject.layer = phoneG.gameObject.layer = hl;
        foreach (var t in fit.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Sun_Visor")) t.SetParent(visorG, true);
            else if (t.name.StartsWith("Phone_")) t.SetParent(phoneG, true);
        }
        Object.DestroyImmediate(fit);
        var tgt = phoneG.gameObject.AddComponent<HoloLabelTarget>(); tgt.label = "调度电话"; tgt.hint = "";
        var bc = phoneG.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(-.105f, .90f, .05f); bc.size = new Vector3(.14f, .16f, .16f);
        // The original rough black auxiliary handset (NF5KCabFittings: Handset_*) is replaced by this 0-series set, not kept beside it.
        foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (tr != null && tr.name.StartsWith("Handset_")) Object.DestroyImmediate(tr.gameObject);
        // Ceiling placeholder disc -> a flat air vent with slots.
        foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tr == null || tr.name != "Ceiling_Fan_Reserved") continue;
            var pos = tr.position; var par = tr.parent; var layer = tr.gameObject.layer; var trim = tr.GetComponent<Renderer>().sharedMaterial; Object.DestroyImmediate(tr.gameObject);
            var vent = GameObject.CreatePrimitive(PrimitiveType.Cube); vent.name = "Cab_Ceiling_Vent"; vent.transform.SetParent(par, true); vent.transform.position = new Vector3(pos.x, 2.036f, pos.z); vent.transform.localScale = new Vector3(.34f, .012f, .20f); vent.layer = layer;
            Object.DestroyImmediate(vent.GetComponent<Collider>()); vent.GetComponent<Renderer>().sharedMaterial = trim;
            var slot = Mat("Cab_Vent_Slot", new Color(.02f, .02f, .02f), 0, .2f);
            for (int i = -3; i <= 3; i++)
            {
                var sl = GameObject.CreatePrimitive(PrimitiveType.Cube); sl.name = "Cab_Ceiling_Vent_Slot"; sl.transform.SetParent(vent.transform.parent, true); sl.layer = layer; Object.DestroyImmediate(sl.GetComponent<Collider>());
                sl.transform.position = new Vector3(pos.x, 2.029f, pos.z + i * .026f); sl.transform.localScale = new Vector3(.28f, .004f, .010f); sl.GetComponent<Renderer>().sharedMaterial = slot;
            }
            Debug.Log("CABUPGRADE ceiling disc replaced by vent");
        }
        // Startup switch panel: it stood proud of the desk like a box; sink it so only the face plate (and its knobs) show above the laminate.
        foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (tr != null && (tr.name == "StartupControlsWithoutKey" || tr.name == "Startup_Panel_Isolation_Mount") && tr.parent != null && tr.parent.name == "MainConsoleStudy")
            {
                var key = "RECESS_" + tr.name; if (tr.GetComponent<RecessMarker>() != null) continue;
                tr.position += Vector3.down * .046f; tr.gameObject.AddComponent<RecessMarker>(); Debug.Log("CABUPGRADE recessed " + tr.name);
            }
        // Instrument hood lamps: the old mount was a free-standing post 18 cm in front of the panel (floated over the deck). Replace it with an arm that grows out of the panel top.
        FixHoodLampMounts();
        {   // cab floor and walls: the cloud-like look was a 1-tile peel/grain normal stretched over metres of cube face
            CabSharedMaterials.ApplyFinal();
        }
        var panelMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Cab/UnityMainConsole/Materials/Console_Black_Panel.mat");
        if (panelMat != null) { panelMat.SetFloat("_Smoothness", .16f); panelMat.SetFloat("_EnvironmentReflections", 0f); panelMat.SetFloat("_Metallic", 0f); panelMat.SetTexture("_BaseMap", null); panelMat.SetTexture("_BumpMap", null); panelMat.DisableKeyword("_NORMALMAP"); panelMat.SetColor("_BaseColor", new Color(.075f, .085f, .08f)); EditorUtility.SetDirty(panelMat); }   // blocky pastel smears were the low-res probe reflecting in this glossy black plate
        RefineEmergencyButton(Mat);
        var legendMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Cab_Button_Legend.mat");
        if (legendMat != null) { legendMat.SetColor("_BaseColor", new Color(.46f, .44f, .36f)); EditorUtility.SetDirty(legendMat); }   // was blown out to white under the night lamps
        // Desk top: the warm orange-pink laminate reads as pink under the 3800 K lamps. 0-series desks are pale green-grey.
        foreach (var g in AssetDatabase.FindAssets("Console_Brown_Phenolic t:Material"))
        {
            var dm = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (dm == null || dm.name != "Console_Brown_Phenolic") continue;
            dm.SetTexture("_BaseMap", null); dm.SetColor("_BaseColor", new Color(.20f, .27f, .22f)); EditorUtility.SetDirty(dm); Debug.Log("CABUPGRADE desk laminate -> pale green-grey");
        }

        // 3) lighting: every cab circuit at the shared 3800 K; visor strip light on the instrument circuit (follows the dimmer)
        var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        Debug.Log("CABUPGRADE pruned stale fixtures: " + lamps.PruneDestroyedFixtures());
        int recolored = 0;
        foreach (var f in lamps.Fixtures)
        {
            if (f.circuit == InteriorLightCircuit.PassengerFront || f.circuit == InteriorLightCircuit.PassengerRear) continue;
            foreach (var l in new[] { f.light, f.bounce, f.lowerBounce }) if (l != null) { CabLightPalette.Apply(l); recolored++; }
        }
        Debug.Log("CABUPGRADE cab lights set to " + CabLightPalette.Kelvin + " K: " + recolored);
        var fxs = lamps.Fixtures;
        for (int fi = 0; fi < fxs.Length; fi++)
        {   // review verdict: in the 'all lamps' (检修) preset the desk was the brightest thing in the cab (ceiling 7.5 / task 5)
            var f = fxs[fi];
            if (f.circuit == InteriorLightCircuit.CabCeiling) f.intensity = 5.0f;
            else if (f.circuit == InteriorLightCircuit.Task || f.circuit == InteriorLightCircuit.AssistantTask) f.intensity = 3.0f;
            fxs[fi] = f;
        }
        lamps.SetCabPreset(2);
        AddVisorStripLight(lamps, hl, hp);
        Object.FindAnyObjectByType<CabInteriorReflections>()?.InvalidateLampCache();

        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        RunShots("after");
        EditorApplication.Exit(0);
    }

    // Slim emissive strip under the visor's rolled edge plus a soft spot toward the desk and gauge faces: gives the desk a gentle wash instead of dead black.
    static void AddVisorStripLight(CabInteriorLighting lamps, int layer, Transform host)
    {
        var root = new GameObject("Cab_Visor_Strip_Light"); root.transform.SetParent(host, false); root.layer = layer;
        root.transform.position = new Vector3(.62f, 1.925f, -.43f);
        var diff = GameObject.CreatePrimitive(PrimitiveType.Cube); diff.name = "Cab_Visor_Strip_Diffuser"; diff.transform.SetParent(root.transform, false);
        diff.transform.localPosition = new Vector3(0, -.004f, 0); diff.transform.localScale = new Vector3(.50f, .008f, .018f); diff.layer = layer;
        Object.DestroyImmediate(diff.GetComponent<Collider>());
        var dm = Mat("Cab_Visor_Strip_Diffuser", new Color(.78f, .74f, .62f), 0, .25f);
        dm.EnableKeyword("_EMISSION"); dm.SetColor("_EmissionColor", Color.black); dm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        diff.GetComponent<Renderer>().sharedMaterial = dm; diff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var go = new GameObject("Interior_Beam"); go.transform.SetParent(root.transform, false); go.layer = layer;
        go.transform.localPosition = new Vector3(0, -.02f, .02f);
        go.transform.rotation = Quaternion.LookRotation((new Vector3(.45f, .90f, .02f) - go.transform.position).normalized);
        var l = go.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 78; l.innerSpotAngle = 38; l.range = 1.6f; l.intensity = 0; l.enabled = false;
        l.shadows = LightShadows.Soft; l.shadowBias = .003f; l.shadowNormalBias = .01f; l.renderMode = LightRenderMode.ForcePixel;
        CabLightPalette.Apply(l);
        lamps.AddFixtures(new[] { new CabInteriorLighting.Fixture { light = l, diffuser = diff.GetComponent<Renderer>(), circuit = InteriorLightCircuit.Instrument, intensity = StripIntensity } });
        EditorUtility.SetDirty(lamps);
    }

    static readonly (string n, Vector3 p, Vector3 d, float fov)[] Views =
    {
        ("driver", new Vector3(.65f, 1.38f, .78f), new Vector3(-.05f, -.16f, -1.58f), 70),
        ("desk_phone", new Vector3(.35f, 1.30f, .62f), new Vector3(-.45f, -.38f, -.60f), 55),
        ("seat_back", new Vector3(.10f, 1.30f, -.05f), new Vector3(.55f, -.55f, 1.0f), 62),
        ("visor_up", new Vector3(.65f, 1.30f, .60f), new Vector3(-.02f, .55f, -1.0f), 72),
    };

    public static void Probe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var n in new[] { "Cab_Phone_Set", "Cab_Sun_Visor", "Cab_Seat_Driver", "Cab_Fittings_Upgrade" })
        {
            var g = GameObject.Find(n); if (g == null) { Debug.Log("PROBE missing " + n); continue; }
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) Debug.Log("PROBE " + n + "/" + r.name + " c=" + r.bounds.center.ToString("F3") + " s=" + r.bounds.size.ToString("F3") + " active=" + r.gameObject.activeInHierarchy);
        }
        EditorApplication.Exit(0);
    }
    public static void Inventory()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var root = GameObject.Find("CabInterior_Blockout"); if (root == null) { Debug.Log("INV no root"); EditorApplication.Exit(0); return; }
        void Dump(Transform t, int depth)
        {
            foreach (Transform c in t)
            {
                int rc = c.GetComponentsInChildren<Renderer>(true).Length; var b = new Bounds(); bool has = false;
                foreach (var r in c.GetComponentsInChildren<Renderer>(true)) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
                if (rc > 0 || c.childCount > 0) Debug.Log("INV " + new string(' ', depth * 2) + c.name + " renderers=" + rc + (has ? " c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") : ""));
                if (depth < 1) Dump(c, depth + 1);
            }
        }
        Dump(root.transform, 0);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (l.transform.position.z < 3f && l.transform.position.z > -2f) Debug.Log("INVLIGHT " + l.name + " type=" + l.type + " pos=" + l.transform.position.ToString("F2"));
        EditorApplication.Exit(0);
    }
    public static void OverlapProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var s = GameObject.Find(System.Environment.GetEnvironmentVariable("OVL_NAME") ?? "StartupControlsWithoutKey"); if (s == null) { Debug.Log("OVL none"); EditorApplication.Exit(0); return; }
        var sr = s.GetComponentsInChildren<Renderer>(true); var b = sr[0].bounds; foreach (var r in sr) b.Encapsulate(r.bounds);
        Debug.Log("OVL startup bounds c=" + b.center.ToString("F3") + " s=" + b.size.ToString("F3") + " parent=" + s.transform.parent.name);
        foreach (var r in sr) Debug.Log("OVL own " + r.name + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null") + " c=" + r.bounds.center.ToString("F3") + " s=" + r.bounds.size.ToString("F3"));
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!r.transform.IsChildOf(s.transform) && r.bounds.Intersects(b) && r.bounds.size.magnitude < 6f)
                Debug.Log("OVL other " + r.transform.parent?.name + "/" + r.name + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "null") + " c=" + r.bounds.center.ToString("F3") + " s=" + r.bounds.size.ToString("F3"));
        EditorApplication.Exit(0);
    }
    // Fore/aft adjustment: the seat slides on two fixed floor rails; two pointer actions step it forward / back.
    static void AddSeatSlide(string who, GameObject pivot, GameObject seat)
    {
        foreach (var old in pivot.GetComponents<CabSeatSlide>()) Object.DestroyImmediate(old);
        foreach (var n in new[] { "Seat_Rail_L", "Seat_Rail_R", "Seat_Rails", "Holo_Action_Seat_Fwd", "Holo_Action_Seat_Back" }) { var o = pivot.transform.Find(who + "_" + n); if (o != null) Object.DestroyImmediate(o.gameObject); }
        var rs = seat.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var sl = pivot.AddComponent<CabSeatSlide>(); sl.seat = seat.transform; sl.baseLocal = seat.transform.localPosition; sl.position = .5f; sl.travel = .16f;
        // Fixed floor rail assembly (Blender CabSeatRails.fbx: floor plate, two rails, end stops, bolts, cover strips). Not part of the moving seat; sits on the floor at the pivot.
        { var old = pivot.transform.Find(who + "_Seat_Rails"); if (old != null) Object.DestroyImmediate(old.gameObject); }
        var rails = Place(RailsFbx, who + "_Seat_Rails", pivot.transform, pivot.layer, Materials());
        Debug.Log("CABUPGRADE seat rails " + who + " pivot y=" + pivot.transform.position.y.ToString("F3") + " rails y=" + rails.transform.position.y.ToString("F3"));
        void Anchor(string n, Vector3 world, string word, UnityEngine.Events.UnityAction a)
        {
            var go = new GameObject(who + "_" + n); go.layer = pivot.layer; go.transform.SetParent(pivot.transform, true); go.transform.position = world;
            var act = go.AddComponent<HoloAction>(); act.word = word; act.range = 1.5f; UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(act.onSuccess, a);
        }
        Anchor("Holo_Action_Seat_Fwd", new Vector3(b.center.x - .25f, pivot.transform.position.y + .30f, b.center.z - b.extents.z * .6f), "座椅前移", sl.Forward);
        Anchor("Holo_Action_Seat_Back", new Vector3(b.center.x + .25f, pivot.transform.position.y + .30f, b.center.z + b.extents.z * .6f), "座椅后移", sl.Backward);
        Debug.Log("CABUPGRADE seat slide " + who + " bounds " + b.center.ToString("F2") + " " + b.size.ToString("F2"));
    }
    // The emergency-stop button looked pasted on (big white bezel, blank white plate). Make it a flush mounting: dark bezel, yellow guard collar, a shallow red mushroom.
    static void RefineEmergencyButton(System.Func<string, Color, float, float, Material> mat)
    {
        var root = GameObject.Find("Emergency_Stop_Button"); if (root == null) return;
        var bezel = root.transform.Find("Bezel"); var stem = root.transform.Find("Stem"); var mush = root.transform.Find("Mushroom"); var plate = root.transform.Find("Legend_Plate");
        if (bezel == null || mush == null) return;
        if (plate != null) Object.DestroyImmediate(plate.gameObject);
        var old = root.transform.Find("Collar"); if (old != null) Object.DestroyImmediate(old.gameObject);
        Vector3 fwd = mush.position - bezel.position; fwd = fwd.sqrMagnitude > 1e-8f ? fwd.normalized : Vector3.forward;
        bezel.localScale = new Vector3(.046f, .0025f, .046f); bezel.GetComponent<Renderer>().sharedMaterial = mat("Cab_Button_Bezel_Dark", new Color(.10f, .10f, .11f), .3f, .6f);
        var collar = Object.Instantiate(bezel.gameObject, bezel.parent); collar.name = "Collar"; collar.transform.position = bezel.position + fwd * .004f; collar.transform.rotation = bezel.rotation;
        collar.transform.localScale = new Vector3(.039f, .0030f, .039f); collar.GetComponent<Renderer>().sharedMaterial = mat("Cab_Button_Collar_Yellow", new Color(.80f, .60f, .06f), .0f, .45f);
        if (stem != null) { stem.position = bezel.position + fwd * .007f; stem.localScale = new Vector3(.020f, .005f, .020f); }
        mush.position = bezel.position + fwd * .012f; mush.localScale = new Vector3(.032f, .0085f, .032f);
        mush.GetComponent<Renderer>().sharedMaterial = mat("Cab_Button_Red_Matte", new Color(.62f, .04f, .03f), .0f, .45f);
        Debug.Log("CABUPGRADE emergency button refined");
    }
    static void FixHoodLampMounts()
    {
        var panel = GameObject.Find("Removable_Instrument_Panel"); if (panel == null) { Debug.Log("CABUPGRADE hood mount: no panel"); return; }
        var pb = panel.GetComponent<Renderer>().bounds;
        Material mat = null; Transform parent = null;
        foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tr.name.StartsWith("Instrument_Lamp_Mount_")) { var r = tr.GetComponent<Renderer>(); if (r != null) mat = r.sharedMaterial; parent = tr.parent; Object.DestroyImmediate(tr.gameObject); }
        }
        foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (tr != null && tr.name.StartsWith("Hood_Arm_")) Object.DestroyImmediate(tr.gameObject);
        if (mat == null) { var m = GameObject.Find("Instrument_Hood_Light_0_Housing"); if (m != null) mat = m.GetComponent<Renderer>().sharedMaterial; }
        for (int i = 0; i < 2; i++)
        {
            var lamp = GameObject.Find("Instrument_Hood_Light_" + i); if (lamp == null) continue;
            if (parent == null) parent = lamp.transform.parent;
            Vector3 lp = lamp.transform.position; float x = lp.x, pz = pb.max.z - .016f;
            float top = pb.max.y;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var b = r.bounds; if (b.size.x > 1.8f || r.transform.IsChildOf(lamp.transform)) continue;
                if (b.min.x - .01f > x || b.max.x + .01f < x || b.min.z - .01f > pz || b.max.z + .01f < pz || b.max.y > lp.y - .03f || b.max.y < top) continue;
                if (b.max.y - b.min.y > .6f) continue; top = b.max.y;
            }
            float yTop = lp.y + .045f;                 // just over the lamp housing
            GameObject Box(string n, Vector3 c, Vector3 sz)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = "Hood_Arm_" + i + "_" + n; o.transform.SetParent(parent, true); o.transform.position = c; o.transform.localScale = sz;
                if (mat != null) o.GetComponent<Renderer>().sharedMaterial = mat; Object.DestroyImmediate(o.GetComponent<Collider>()); o.layer = lamp.layer; return o;
            }
            Box("Foot", new Vector3(x, top + .004f, pz), new Vector3(.06f, .008f, .04f));
            Box("Post", new Vector3(x, (top + yTop) * .5f, pz), new Vector3(.016f, yTop - top, .016f));
            float len = Mathf.Abs(lp.z - pz) + .016f;
            Box("Arm", new Vector3(x, yTop - .007f, (lp.z + pz) * .5f), new Vector3(.014f, .014f, len));
            Box("Clamp", new Vector3(x, yTop - .02f, lp.z), new Vector3(.03f, .03f, .03f));
            Debug.Log("CABUPGRADE hood arm " + i + " foot y=" + top.ToString("F3") + " lamp=" + lp.ToString("F3"));
        }
    }
    public static void CloseShots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(Dir);
        var tag = System.Environment.GetEnvironmentVariable("CS_TAG") ?? "cs";
        var cam = Camera.main; cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f;
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        day.UseSkyInstance(); AtoRenderQualityAccessPublic.Set(true); day.SetHour(12f); day.SetView(0); lamps.AllOff();
        void Shot(string name, string objName, Vector3 off, float fov, bool startsWith = false)
        {
            Transform t = null;
            if (startsWith) { foreach (var x in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name.StartsWith(objName) && !x.name.Contains("Housing")) { t = x; break; } }
            else { var g = GameObject.Find(objName); if (g) t = g.transform; }
            if (t == null) { Debug.Log("CLOSE missing " + objName); return; }
            var rs = t.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.one * .1f); foreach (var r in rs) b.Encapsulate(r.bounds);
            cam.transform.position = b.center + off; cam.transform.rotation = Quaternion.LookRotation(b.center - cam.transform.position); cam.fieldOfView = fov;
            Debug.Log("CLOSE " + name + " target=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
            AtoLightReview.Shoot(cam, Dir + "/" + tag + "_" + name + ".png");
        }
        Shot("brake_a", "Brake_Valve_Photo_Study", new Vector3(.25f, .30f, .55f), 40);
        Shot("brake_b", "Brake_Valve_Photo_Study", new Vector3(-.30f, .35f, .55f), 40);
        Shot("hood_l", "Instrument_Hood_Light_0", new Vector3(.30f, .15f, .50f), 40, true);
        Shot("hood_l2", "Instrument_Hood_Light_0", new Vector3(-.40f, .20f, .30f), 45, true);
        Shot("aux", "Auxiliary_Control_Plate", new Vector3(0f, .10f, .40f), 40);
        day.SetHour(22f); lamps.AllOff(); lamps.SetCabPreset(2);
        var hide = System.Environment.GetEnvironmentVariable("CS_HIDE"); if (!string.IsNullOrEmpty(hide)) foreach (var hn in hide.Split(',')) { var hg = GameObject.Find(hn); if (hg != null) { var hr = hg.GetComponent<Renderer>(); if (hr != null) hr.enabled = false; Debug.Log("CLOSE hid " + hn); } }
        Shot("aux_night_l", "Auxiliary_Control_Plate", new Vector3(-.30f, .12f, .28f), 40);
        Shot("aux_night_r", "Auxiliary_Control_Plate", new Vector3(.30f, .25f, .30f), 40);
        day.SetHour(12f); lamps.AllOff();
        var dp = GameObject.Find("Driver_Seat_Pivot"); var slide = dp != null ? dp.GetComponent<CabSeatSlide>() : null;
        if (slide != null)
        {
            slide.Set(0f); Shot("seat_aft", "Driver_Seat_Pivot", new Vector3(-1.3f, .4f, .2f), 45);
            slide.Set(.5f); Shot("seat_mid", "Driver_Seat_Pivot", new Vector3(-1.3f, .4f, .2f), 45);
            slide.Set(1f); Shot("seat_fwd", "Driver_Seat_Pivot", new Vector3(-1.3f, .4f, .2f), 45);
            slide.Set(.5f);
        }
        day.SetHour(22f);
        foreach (var pr in new[] { 0, 1 })
        {
            lamps.AllOff(); lamps.SetCabPreset(pr);
            foreach (var v in Views) { cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.d); cam.fieldOfView = v.fov; AtoLightReview.Shoot(cam, Dir + "/" + tag + "_preset" + pr + "_" + v.n + ".png"); }
        }
        AtoRenderQualityAccessPublic.Set(false);
        EditorApplication.Exit(0);
    }
    public static void PanelProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.center.y < .75f || b.center.y > 1.0f || Mathf.Abs(b.center.z) > .5f || b.center.x < -.2f || b.center.x > 1.1f || b.size.x > .9f) continue;
            Debug.Log("PANELPROBE " + GetPath(r.transform) + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + " c=" + b.center.ToString("F3") + " s=" + b.size.ToString("F3"));
        }
        EditorApplication.Exit(0);
    }
    static string GetPath(Transform t) { string n = t.name; while (t.parent != null && n.Length < 120) { t = t.parent; n = t.name + "/" + n; } return n; }
    public static void MatProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.center.z < -.45f || b.center.z > 1.95f || Mathf.Abs(b.center.x) > 1.5f || b.center.y < -.1f || b.center.y > 2.3f || b.size.magnitude > 6f) continue;
            foreach (var m in r.sharedMaterials) { if (m == null) continue; string key = m.name; if (!seen.Add(key)) continue;
                Debug.Log("MATPROBE " + m.name + " shader=" + m.shader.name + " base=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F2") : "-") + " map=" + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "none") + " bump=" + (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null ? m.GetTexture("_BumpMap").name : "none") + " on=" + r.name + " size=" + b.size.ToString("F2")); }
        }
        EditorApplication.Exit(0);
    }
    public static void DeskProbe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var m = r.sharedMaterial; if (m == null || r.bounds.size.x < .4f || r.bounds.center.y > 1.2f || r.bounds.center.y < .5f || Mathf.Abs(r.bounds.center.z) > 1.2f || Mathf.Abs(r.bounds.center.x) > 1.6f) continue;
            Debug.Log("DESKPROBE " + r.name + " mat=" + m.name + " shader=" + m.shader.name + " base=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-") + " tex=" + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) + " c=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2"));
        }
        EditorApplication.Exit(0);
    }
    public static void ShotsBefore() { Shots("before"); }
    public static void ShotsAfter() { Shots("after"); }

    static void Shots(string tag)
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        RunShots(tag);
        EditorApplication.Exit(0);
    }

    static void RunShots(string tag)
    {
        var cam = Camera.main; cam.transform.SetParent(null); cam.farClipPlane = 3000;
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        day.UseSkyInstance(); AtoRenderQualityAccessPublic.Set(true);
        foreach (var night in new[] { false, true })
        {
            day.SetHour(night ? 22f : 12f); day.SetView(0);
            lamps.AllOff(); if (night) lamps.SetCabPreset(2);
            foreach (var v in Views)
            {
                cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.d); cam.fieldOfView = v.fov;
                AtoLightReview.Shoot(cam, Dir + "/" + tag + "_" + (night ? "night_" : "day_") + v.n + ".png");
            }
        }
        AtoRenderQualityAccessPublic.Set(false);
    }
}
class RecessMarker : MonoBehaviour { }
static class AtoRenderQualityAccessPublic { public static bool Set(bool on) => RailwayRenaissance.Cab.AtoRenderQuality.SetAmbientOcclusion(on); }

using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Openable covers and action prompts for both cabs, added on top of the existing scene objects and safe to run again:
//   parking brake selector   prompt only (circle clockwise to apply, counter-clockwise to release)
//   distribution cabinet     the low rear cabinet gets an open carcass, breakers and wiring behind its existing door
//   service hatch            the pedestal beside the seat gets a recess behind its existing cover, with a quarter-turn latch
// The replaced solid bodies are only switched off. Batch: -executeMethod CabHatchBuild.Run
public static class CabHatchBuild
{
    const string MeshFolder = "Assets/Models/Cab/Upgrade/Hatches";
    const string Gen = "Hatch_Gen_";
    const int Layer = 30;

    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int brakes = 0, cabinets = 0, hatches = 0;
        foreach (var t in all.Where(x => x != null && x.name == "Parking_Brake_Selector").ToArray()) { Brake(t); brakes++; }
        foreach (var t in all.Where(x => x != null && x.name == "CabRear_Group_CabinetLow").ToArray())
            if (t.Find("CabinetLow__Door") != null || t.Find("Hatch_Cabinet/CabinetLow__Door") != null) { Cabinet(t); cabinets++; }
        foreach (var t in all.Where(x => x != null && x.name == "Cab_Service_Fittings").ToArray())
            if (t.Find("Selector_Service_Cover") != null || t.Find("Hatch_Service/Selector_Service_Cover") != null) { Service(t); hatches++; }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        Debug.Log("HATCHBUILD brakes " + brakes + " cabinets " + cabinets + " hatches " + hatches);
    }

    // what stands in front of the two covers (read only). Batch: -executeMethod CabHatchBuild.Probe
    public static void Probe()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var zones = new[] { ("cabinet", new Bounds(new Vector3(-1.10f, .55f, 1.38f), new Vector3(.55f, .9f, .42f))),
                            ("service", new Bounds(new Vector3(.68f, .36f, .75f), new Vector3(.40f, .40f, .22f))) };
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled) continue;
            foreach (var (n, z) in zones)
            {
                if (!r.bounds.Intersects(z) || r.bounds.size.magnitude > 3f) continue;
                var path = r.name; for (var p = r.transform.parent; p != null; p = p.parent) path = p.name + "/" + path;
                Debug.Log("HATCHPROBE " + n + " " + path + " c " + r.bounds.center.ToString("F2") + " s " + r.bounds.size.ToString("F2"));
            }
        }
    }

    static Material Mat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + name + ".mat");
        if (m == null) throw new System.Exception("missing material " + name);
        return m;
    }

    // ---------------------------------------------------------------- small parts, positions in the parent's own space
    static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 at, Vector3 size, Material mat, Quaternion? turn = null)
    {
        var g = GameObject.CreatePrimitive(type); g.name = Gen + name; Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localRotation = turn ?? Quaternion.identity; g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat; g.layer = Layer; return g;
    }
    static GameObject Box(Transform p, string n, float x, float y, float z, float sx, float sy, float sz, Material m) => Part(p, n, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), m);
    static GameObject Rod(Transform p, string n, Vector3 a, Vector3 b, float r, Material m) =>
        Part(p, n, PrimitiveType.Cylinder, (a + b) * .5f, new Vector3(r * 2f, Vector3.Distance(a, b) * .5f, r * 2f), m, Quaternion.FromToRotation(Vector3.up, (b - a).normalized));
    static GameObject Disc(Transform p, string n, Vector3 at, Vector3 normal, float r, float thick, Material m) => Rod(p, n, at - normal * thick * .5f, at + normal * thick * .5f, r, m);

    static void Text(Transform parent, string text, Vector3 at, Quaternion turn, float size, Color ink)
    {
        var g = new GameObject(Gen + "Text"); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localRotation = turn; g.layer = Layer;
        var t = g.AddComponent<TextMesh>(); t.text = text; t.font = Resources.Load<Font>("Fonts/MiSans-Semibold"); t.fontSize = 64; t.characterSize = size; t.anchor = TextAnchor.MiddleCenter; t.color = ink;
        g.GetComponent<MeshRenderer>().sharedMaterial = Mat("Cab_World_Label"); g.AddComponent<CabWorldLabel>();
    }

    static HoloAction Prompt(Transform parent, Vector3 world, float range)
    {
        var g = new GameObject(Gen + "Prompt"); g.layer = Layer; g.transform.position = world; g.transform.SetParent(parent, true);
        var a = g.AddComponent<HoloAction>(); a.range = range; return a;
    }

    // removes what an earlier run made and puts the original parts back where they were
    static void Revert(Transform owner, string pivotName)
    {
        var pivot = owner.Find(pivotName);
        if (pivot != null)
        {
            foreach (var c in pivot.Cast<Transform>().ToArray()) if (!c.name.StartsWith(Gen)) c.SetParent(owner, true);
            Object.DestroyImmediate(pivot.gameObject);
        }
        foreach (var c in owner.Cast<Transform>().ToArray()) if (c.name.StartsWith(Gen)) Object.DestroyImmediate(c.gameObject);
    }

    // ---------------------------------------------------------------- parking brake
    static void Brake(Transform lever)
    {
        foreach (var c in lever.Cast<Transform>().ToArray()) if (c.name.StartsWith(Gen)) Object.DestroyImmediate(c.gameObject);
        var target = lever.GetComponent<CabDrivingTarget>(); var so = new SerializedObject(target);
        var link = lever.GetComponent<CabHandbrakePrompt>(); if (link == null) link = lever.gameObject.AddComponent<CabHandbrakePrompt>();
        link.target = target; link.state = (CabEngineState)so.FindProperty("state").objectReferenceValue; link.cabEnd = so.FindProperty("cabEnd").intValue;
        link.action = Prompt(lever, lever.position + Vector3.up * .075f, 1.6f);
        link.action.word = "施加手刹"; link.action.direction = HoloDirection.Rotate;
        EditorUtility.SetDirty(link);
    }

    // ---------------------------------------------------------------- distribution cabinet (numbers match tools/cab/build_cab_rear.py)
    const float X = -1.14f, W = .32f, Y0 = .06f, Y1 = .96f, D = .24f, Back = 1.858f, Front = Back - D;

    static void Cabinet(Transform group)
    {
        Revert(group, "Hatch_Cabinet");
        float Y = (Y0 + Y1) * .5f, H = Y1 - Y0;
        var body = group.Find("CabinetLow__Body").GetComponent<MeshRenderer>(); body.enabled = false;
        Material cream = Mat("CabRear_Cream"), grey = Mat("CabRear_Grey"), black = Mat("CabRear_Black"), beige = Mat("CabRear_Beige"), chrome = Mat("CabRear_Chrome"),
                 red = Mat("CabRear_ExtRed"), blue = Mat("CabRear_BlindBlue"), wire = Mat("CabRear_Wire"), green = Mat("CabRear_LampGreen"), amber = Mat("CabRear_LampAmber");
        float mid = Back - D * .5f;
        // open carcass
        Box(group, "Back", X, Y, Back - .006f, W, H, .012f, cream);
        foreach (float s in new[] { -1f, 1f }) Box(group, "Side", X + s * (W * .5f - .006f), Y, mid, .012f, H, D, cream);
        Box(group, "Top", X, Y1 - .006f, mid, W, .012f, D, cream); Box(group, "Bottom", X, Y0 + .006f, mid, W, .012f, D, cream);
        Box(group, "Plinth", X, Y0 - .004f, mid, W + .01f, .012f, D + .01f, grey);
        foreach (float s in new[] { -1f, 1f }) Box(group, "Seal", X + s * (W * .5f - .016f), Y, Front + .004f, .006f, H - .036f, .004f, black);
        foreach (float y in new[] { Y0 + .018f, Y1 - .018f }) Box(group, "Seal", X, y, Front + .004f, W - .032f, .006f, .004f, black);
        // mounting plate, main switch and lamps
        const float Plate = 1.80f;
        Box(group, "Mount_Plate", X, Y, Plate, .28f, .84f, .004f, grey);
        Box(group, "Switch_Plate", X - .07f, .86f, Plate - .006f, .085f, .085f, .006f, amber);
        Disc(group, "Switch_Knob", new Vector3(X - .07f, .86f, Plate - .026f), Vector3.back, .027f, .032f, red);
        Box(group, "Switch_Grip", X - .07f, .86f, Plate - .047f, .012f, .062f, .012f, red);
        for (int i = 0; i < 3; i++)
        {
            Disc(group, "Lamp_Collar", new Vector3(X + .025f + i * .038f, .875f, Plate - .008f), Vector3.back, .013f, .008f, chrome);
            Part(group, "Lamp", PrimitiveType.Sphere, new Vector3(X + .025f + i * .038f, .875f, Plate - .014f), Vector3.one * .018f, i == 2 ? amber : green);
        }
        Text(group, "总开关", new Vector3(X - .07f, .802f, Plate - .004f), Quaternion.identity, .0022f, Color.black);
        Text(group, "输入  输出  告警", new Vector3(X + .063f, .843f, Plate - .004f), Quaternion.identity, .0016f, Color.black);
        // two rails of breakers
        string[][] names = { new[] { "照明", "暖风", "通风", "仪表", "电台", "备用" }, new[] { "头灯", "尾灯", "雨刮", "风泵", "插座", "备用" } };
        for (int r = 0; r < 2; r++)
        {
            float y = r == 0 ? .69f : .50f;
            Box(group, "Rail", X, y, Plate - .007f, .26f, .030f, .008f, chrome);
            for (int i = 0; i < 6; i++)
            {
                float x = X - .105f + i * .042f; bool off = i == 5;
                Box(group, "Breaker", x, y, Plate - .035f, .036f, .088f, .048f, beige);
                Box(group, "Breaker_Slot", x, y + .006f, Plate - .0605f, .018f, .038f, .003f, black);
                Box(group, "Breaker_Toggle", x, y + (off ? -.006f : .018f), Plate - .069f, .013f, .018f, .018f, black);
                Box(group, "Breaker_Tab", x, y - .030f, Plate - .0605f, .027f, .008f, .002f, off ? red : blue);
                Text(group, names[r][i], new Vector3(x, y - .062f, Plate - .004f), Quaternion.identity, .0017f, Color.black);
            }
        }
        // terminal strip with the loom leaving through the floor of the cabinet
        Box(group, "Rail", X, .31f, Plate - .007f, .26f, .022f, .008f, chrome);
        var colours = new[] { red, blue, wire, green };
        for (int i = 0; i < 10; i++)
        {
            float x = X - .108f + i * .024f;
            Box(group, "Terminal", x, .31f, Plate - .024f, .019f, .046f, .028f, i % 2 == 0 ? beige : cream);
            Disc(group, "Terminal_Screw", new Vector3(x, .322f, Plate - .039f), Vector3.back, .004f, .003f, chrome);
            var a = new Vector3(x, .287f, Plate - .024f); var b = new Vector3(x, .20f, Plate - .018f); var c = new Vector3(X + (i - 4.5f) * .006f, Y0 + .02f, Plate - .018f);
            Rod(group, "Wire", a, b, .0032f, colours[i % 4]); Rod(group, "Wire", b, c, .0032f, colours[i % 4]);
        }
        Box(group, "Gland", X, Y0 + .022f, Plate - .018f, .09f, .022f, .034f, black);
        Box(group, "Duct", X + .133f, .55f, Plate - .018f, .018f, .56f, .030f, black);
        Text(group, "配电箱 · 110 V", new Vector3(X, .41f, Plate - .004f), Quaternion.identity, .0022f, Color.black);

        // hinge on the right-hand edge: the door and everything fixed to it turns together
        var hinge = new Vector3(X + W * .5f + .0035f, Y, Front - .0125f);
        var pivot = new GameObject("Hatch_Cabinet") { layer = Layer }.transform; pivot.SetParent(group, false); pivot.localPosition = hinge;
        var hardware = group.Find("CabinetLow__Hardware").GetComponent<MeshRenderer>(); hardware.enabled = false;
        var source = hardware.GetComponent<MeshFilter>().sharedMesh;
        Split(group, pivot, hardware, source, X + W * .5f - .020f);
        foreach (var n in new[] { "CabinetLow__Door", "CabinetLow__Tag" }) group.Find(n).SetParent(pivot, true);
        // wiring card inside the door
        var card = new Vector3(X, .62f, Front + .0012f) - hinge;
        Box(pivot, "Card", card.x, card.y, card.z, .17f, .22f, .002f, cream);
        var faceIn = Quaternion.Euler(0, 180, 0);
        Text(pivot, "配电图", card + new Vector3(0, .085f, .0016f), faceIn, .0024f, Color.black);
        for (int i = 0; i < 6; i++) Box(pivot, "Card_Line", card.x - .01f, card.y + .05f - i * .024f, card.z + .0016f, .11f - (i % 3) * .018f, .002f, .0006f, black);

        var action = Prompt(group, group.TransformPoint(new Vector3(X - .115f, .60f, Front - .055f)), 1.7f);
        var hatch = pivot.gameObject.AddComponent<CabHatch>(); hatch.action = action; hatch.hinge = Vector3.up; hatch.openAngle = -95f;      // stops short of the assistant seat
        hatch.steps = new[]
        {
            new CabHatch.Step { word = "打开配电箱", gesture = HoloDirection.Right, open = true, record = "cab.cabinet.open" },
            new CabHatch.Step { word = "关上配电箱", gesture = HoloDirection.Left, open = false, record = "cab.cabinet.close" },
        };
        action.word = hatch.steps[0].word; action.direction = hatch.steps[0].gesture; action.recordId = hatch.steps[0].record;
        hatch.shutAnchor = action.transform.localPosition; hatch.openAnchor = group.InverseTransformPoint(group.TransformPoint(new Vector3(X, .24f, Front - .03f)));
        var label = group.GetComponent<HoloLabelTarget>(); if (label != null) { label.label = "配电箱"; EditorUtility.SetDirty(label); }
    }

    // the handle and screws belong to the door, the hinges stay with the carcass: sort the one hardware mesh by where each triangle lies
    static void Split(Transform group, Transform pivot, MeshRenderer original, Mesh source, float hingeFrom)
    {
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Models/Cab/Upgrade", "Hatches");
        var v = source.vertices; var n = source.normals; var uv = source.uv;
        foreach (bool door in new[] { true, false })
        {
            var map = new Dictionary<int, int>(); var pos = new List<Vector3>(); var nor = new List<Vector3>(); var tex = new List<Vector2>(); var subs = new List<List<int>>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var tris = source.GetTriangles(s); var keep = new List<int>();
                for (int i = 0; i < tris.Length; i += 3)
                {
                    bool atHinge = v[tris[i]].x > hingeFrom && v[tris[i + 1]].x > hingeFrom && v[tris[i + 2]].x > hingeFrom && Mathf.Abs(v[tris[i]].z - (Front - .0125f)) < .012f;
                    if (atHinge == door) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int old = tris[i + k];
                        if (!map.TryGetValue(old, out int now)) { map[old] = now = pos.Count; pos.Add(v[old]); nor.Add(n[old]); if (uv.Length == v.Length) tex.Add(uv[old]); }
                        keep.Add(now);
                    }
                }
                subs.Add(keep);
            }
            string name = "CabinetLow_Hardware_" + (door ? "Door" : "Frame"); string path = MeshFolder + "/" + name + ".asset";
            var mesh = new Mesh { name = name }; mesh.SetVertices(pos); mesh.SetNormals(nor); if (tex.Count == pos.Count) mesh.SetUVs(0, tex);
            mesh.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); saved = mesh; } else { EditorUtility.CopySerialized(mesh, saved); EditorUtility.SetDirty(saved); }
            var g = new GameObject(Gen + name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = Layer };
            g.transform.SetParent(group, false); g.GetComponent<MeshFilter>().sharedMesh = saved; g.GetComponent<MeshRenderer>().sharedMaterials = original.sharedMaterials;
            if (door) g.transform.SetParent(pivot, true);
            Debug.Log("HATCHBUILD split " + name + " verts " + pos.Count);
        }
    }

    // ---------------------------------------------------------------- service hatch in the selector pedestal
    // On the face towards the driving desk: the seat stands against the aisle face. Everything here is written in a frame centred on
    // the pedestal whose -X looks out of that face (the pedestal is 0.24 deep and 0.16 wide that way round).
    static void SetSize(Transform t, Vector3 size)
    {
        var b = t.GetComponent<MeshFilter>().sharedMesh.bounds.size; t.localScale = new Vector3(size.x / b.x, size.y / b.y, size.z / b.z);
    }

    static void Service(Transform fittings)
    {
        Revert(fittings, "Hatch_Service");
        var cover = fittings.Find("Selector_Service_Cover"); var inset = fittings.Find("Selector_Service_Inset");
        cover.localPosition = new Vector3(.905f, .35f, .75f); cover.localRotation = Quaternion.identity; SetSize(cover, new Vector3(.009f, .42f, .18f));
        inset.localPosition = new Vector3(.899f, .35f, .75f); inset.localRotation = Quaternion.identity; SetSize(inset, new Vector3(.005f, .405f, .165f));
        var pedestal = fittings.Find("Parking_Selector_Pedestal").GetComponent<MeshRenderer>(); pedestal.enabled = false;
        var enamel = pedestal.sharedMaterial;
        Material black = Mat("CabRear_Black"), grey = Mat("CabRear_Grey"), beige = Mat("CabRear_Beige"), chrome = Mat("CabRear_Chrome"), red = Mat("CabRear_ExtRed"), amber = Mat("CabRear_LampAmber");
        var turn = Quaternion.Euler(0, -90, 0); var centre = new Vector3(.99f, 0f, .75f);
        var frame = new GameObject(Gen + "Frame") { layer = Layer }.transform; frame.SetParent(fittings, false); frame.localPosition = centre; frame.localRotation = turn;
        // shell with a window y .14..0.56, z -.062..0.062 in the front face (x = -.12)
        Box(frame, "Ped_Back", .114f, .34f, 0f, .012f, .68f, .16f, enamel);
        foreach (float z in new[] { -.074f, .074f }) Box(frame, "Ped_Side", 0f, .34f, z, .228f, .68f, .012f, enamel);
        Box(frame, "Ped_Foot", -.006f, .07f, 0f, .228f, .14f, .136f, enamel); Box(frame, "Ped_Head", -.006f, .62f, 0f, .228f, .12f, .136f, enamel);
        foreach (float z in new[] { -.065f, .065f }) Box(frame, "Ped_Stile", -.114f, .35f, z, .012f, .42f, .006f, enamel);
        // inside: manual release valve on its pipes, a gauge and a terminal block
        Box(frame, "Bay_Back", .105f, .35f, 0f, .004f, .42f, .136f, grey);
        foreach (float z in new[] { -.048f, .048f }) { Rod(frame, "Pipe", new Vector3(.075f, .14f, z), new Vector3(.075f, .56f, z), .008f, chrome); foreach (float y in new[] { .20f, .50f }) Box(frame, "Pipe_Clip", .09f, y, z, .024f, .016f, .022f, black); }
        Rod(frame, "Cross_Pipe", new Vector3(.075f, .43f, -.048f), new Vector3(.075f, .43f, .048f), .008f, chrome);
        Disc(frame, "Valve_Boss", new Vector3(.01f, .43f, 0f), Vector3.left, .012f, .13f, chrome);
        Vector3 Rim(int k) { float a = k / 20f * Mathf.PI * 2f; return new Vector3(-.058f, .43f + Mathf.Sin(a) * .038f, Mathf.Cos(a) * .038f); }
        for (int i = 0; i < 20; i++) Rod(frame, "Valve_Rim", Rim(i), Rim(i + 1), .0052f, red);
        for (int i = 0; i < 3; i++) Rod(frame, "Valve_Spoke", new Vector3(-.05f, .43f, 0f), Rim(i * 7 + 5), .0034f, red);
        Disc(frame, "Gauge_Case", new Vector3(-.03f, .30f, 0f), Vector3.left, .033f, .03f, chrome);
        Disc(frame, "Gauge_Face", new Vector3(-.047f, .30f, 0f), Vector3.left, .028f, .004f, beige);
        Rod(frame, "Gauge_Needle", new Vector3(-.051f, .30f, 0f), new Vector3(-.051f, .317f, -.014f), .0016f, black);
        Rod(frame, "Gauge_Pipe", new Vector3(-.02f, .27f, 0f), new Vector3(.075f, .24f, -.048f), .005f, chrome);
        Box(frame, "Term_Base", -.02f, .195f, 0f, .014f, .052f, .096f, black);
        for (int i = 0; i < 5; i++) Box(frame, "Term", -.034f, .195f, -.036f + i * .018f, .018f, .040f, .013f, i % 2 == 0 ? beige : amber);
        var outward = Quaternion.Euler(0, 90, 0);           // readable looking along the frame's +X
        Text(frame, "手动缓解", new Vector3(-.055f, .505f, 0f), outward, .0021f, Color.black);

        var pivot = new GameObject("Hatch_Service") { layer = Layer }.transform; pivot.SetParent(fittings, false);
        var hinge = new Vector3(-.125f, .35f, -.07f);
        pivot.localPosition = centre + turn * hinge; pivot.localRotation = turn;
        Vector3 O(float x, float y, float z) => new Vector3(x, y, z) - hinge;
        foreach (var (part, x, size) in new[] { (cover, -.125f, new Vector3(.009f, .42f, .14f)), (inset, -.131f, new Vector3(.005f, .405f, .125f)) })
        { part.SetParent(pivot, false); part.localPosition = O(x, .35f, 0f); part.localRotation = Quaternion.identity; SetSize(part, size); }
        var latch = new GameObject(Gen + "Latch") { layer = Layer }.transform; latch.SetParent(pivot, false); latch.localPosition = O(-.138f, .43f, .040f);
        Disc(latch, "Latch_Plate", Vector3.zero, Vector3.left, .018f, .008f, chrome);
        Box(latch, "Latch_Bar", -.008f, 0f, 0f, .008f, .008f, .030f, black);
        foreach (float y in new[] { .17f, .53f }) Disc(pivot, "Cover_Screw", O(-.1345f, y, 0f), Vector3.left, .006f, .003f, chrome);
        Text(pivot, "检修盖板", O(-.1342f, .35f, 0f), outward, .0021f, Color.black);

        var action = Prompt(fittings, fittings.TransformPoint(centre + turn * new Vector3(-.155f, .43f, .040f)), 1.7f);
        var hatch = pivot.gameObject.AddComponent<CabHatch>(); hatch.action = action; hatch.hinge = Vector3.up; hatch.openAngle = -105f;
        hatch.latch = latch; hatch.latchAxis = Vector3.right; hatch.latchAngle = 90f;
        hatch.steps = new[]
        {
            new CabHatch.Step { word = "拧开锁扣", gesture = HoloDirection.RotateBack, open = false, unlatched = true, record = "cab.hatch.unlatch" },
            new CabHatch.Step { word = "拉开盖板", gesture = HoloDirection.Right, open = true, unlatched = true, record = "cab.hatch.open" },
            new CabHatch.Step { word = "合上盖板", gesture = HoloDirection.Left, open = false, unlatched = false, record = "cab.hatch.close" },
        };
        action.word = hatch.steps[0].word; action.direction = hatch.steps[0].gesture; action.recordId = hatch.steps[0].record;
        hatch.shutAnchor = action.transform.localPosition; hatch.openAnchor = centre + turn * new Vector3(-.155f, .22f, 0f);
    }
}

using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Car 1 main cab: four mouse traces (rolling siege-tower ladder, gnawed cover edge, lunch-break nest, signal flags) and the mouse door in the rear partition. Idempotent. Batch: CabMouseBuild.Run
// Lives under CabInterior_Blockout so Car3Build's 180-degree clone carries it to the tail cab.
public static class CabMouseBuild
{
    const string MatDir = "Assets/Materials/Car2Counter";
    const float FasciaZ = .3185f;
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(MatDir);
        Car2CounterBuild.font = Resources.Load<Font>("Fonts/SarasaMonoSC-Regular");
        Build();
        MouseToyBuild.Cab();
        BuildToilet();
        CopyToTail();
        RefreshFlags();
        MouseToyBuild.Train();
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    static bool Clear(Bounds region, Transform self)
    {
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(self)) continue;
            string n = r.name; if (n == "Floor" || n.StartsWith("Rear_Passenger_Partition") || n.Contains("Threshold") || n == "Barrel_Roof" || n == "Skirting_End" || n.StartsWith("AO_")) continue;   // skirting board and the AO decal are trim, not pipes or ducts
            if (r.bounds.center.z > 10f) continue;
            if (r.bounds.Intersects(region) && r.bounds.size.x < 2.5f) { Debug.Log("MOUSEDOOR blocked by " + r.name + " " + r.bounds); return false; }
        }
        return true;
    }

    static Material Mm(string n, Color c, float s, float m) { return Car2CounterBuild.M(n, c, s, m); }

    // the mouse toilet booth: car 1, against the washroom front wall (wall face z = 17.455), facing the saloon; sign lettering uses the depth-tested text shader
    static void BuildToilet()
    {
        var cab = GameObject.Find("CabInterior_Blockout").transform;
        var old = cab.Find("Mouse_Toilet"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var back = new Vector3(.80f, 0f, 17.455f); var turn = Quaternion.Euler(0, 180, 0);
        var wc = Car2CounterBuild.Inst("MouseToilet", "Mouse_Toilet", cab, back, turn, null, Car2CounterBuild.MouseDir).transform;
        Car2CounterBuild.Label(wc, "鼠厕", back + turn * new Vector3(-.045f, .272f, .2275f), Quaternion.identity, .0115f, new Color(.10f, .06f, .04f));
        AtoTextDepth.Apply();
        foreach (var tm in wc.GetComponentsInChildren<TextMesh>(true))
        {
            var c = tm.color; string path = MatDir + "/Text_" + ColorUtility.ToHtmlStringRGB(c) + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("RR/WorldText")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("RR/WorldText"); m.mainTexture = tm.font.material.mainTexture; m.SetColor("_Color", c); EditorUtility.SetDirty(m);
            tm.GetComponent<MeshRenderer>().sharedMaterial = m; var d = tm.GetComponent<WorldTextDepth>(); if (d != null) d.depthMaterial = m;
        }
        Receive(wc);
        MouseToyBuild.Toilet(wc);
    }

    // the tail cab carries the same traces, turned 180 degrees about the middle of the train
    static void CopyToTail()
    {
        var tail = GameObject.Find("Car3_Tail"); var head = GameObject.Find("CabInterior_Blockout").transform.Find("Cab_Mouse_Traces");
        if (tail == null || head == null) { Debug.LogWarning("CABMOUSE no tail cab to copy to"); return; }
        var old = tail.transform.Find("Cab_Mouse_Traces"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var g = Object.Instantiate(head.gameObject); g.name = "Cab_Mouse_Traces"; g.transform.SetParent(tail.transform, false);
        g.transform.SetPositionAndRotation(new Vector3(0f, 0f, 60.58f), Quaternion.Euler(0, 180, 0));
        Receive(g.transform);
    }

    // flags placed by other builders (car 2) hold the meshes of the previous model: put the new one in the same spot
    static void RefreshFlags()
    {
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || t.name != "Signal_Flags" || t.parent == null || t.parent.name == "Cab_Mouse_Traces") continue;
            var g = Car2CounterBuild.Inst("MouseFlags", "Signal_Flags", t.parent, t.position, t.rotation, null, Car2CounterBuild.MouseDir);
            Object.DestroyImmediate(t.gameObject); Receive(g.transform); n++;
        }
        Debug.Log("CABMOUSE refreshed flags " + n);
    }

    static void Receive(Transform group)
    {
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>(); if (fill == null) return;
        fill.AddReceivers(group.GetComponentsInChildren<Renderer>(true)); EditorUtility.SetDirty(fill);
    }

    static void Build()
    {
        var cab = GameObject.Find("CabInterior_Blockout").transform;
        var old = cab.Find("Cab_Mouse_Traces"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var g = new GameObject("Cab_Mouse_Traces"); g.layer = 30; g.transform.SetParent(cab, false);
        Car2CounterBuild.root = g.transform; var root = g.transform;
        var woodTex = Car2CounterBuild.Grain("Wood_Oak_Grain", new Color(.60f, .42f, .24f), new Color(.72f, .53f, .31f), 256, 256, 1f);
        Car2CounterBuild.S_wood = woodTex;
        Car2CounterBuild.S_dark = Car2CounterBuild.Grain("Wood_Dark_Grain", new Color(.19f, .115f, .07f), new Color(.30f, .19f, .11f), 256, 256, 1f);
        var steelDark = Mm("Urn_Steel_Dark", new Color(.28f, .29f, .3f), .35f, .8f);
        var clothRed = Mm("Cloth_Red", new Color(.75f, .12f, .08f), .02f, 0f); clothRed.SetFloat("_Cull", 0);
        var clothGreen = Mm("Cloth_Green", new Color(.14f, .55f, .24f), .02f, 0f); clothGreen.SetFloat("_Cull", 0);

        // ---- 1 rolling siege-tower ladder at the console's left end (console end face x = -0.205): four spoked wheels, nine treads, railed deck at y 0.60
        Car2CounterBuild.Inst("MouseTower", "Mouse_Work_Platform", root, new Vector3(-.326f, 0f, .108f), null, null, Car2CounterBuild.MouseDir);
        // ---- 2 gnawed lower edge of the console's service fascia (lower edge y ~ 0.665), paint crumbs on the floor below
        {
            var gm = Car2CounterBuild.Inst("MouseGnaw", "Gnaw_Marks", root, new Vector3(-.085f, .663f, FasciaZ), null, null, Car2CounterBuild.MouseDir).transform;
            var rnd = new System.Random(3); var chip = Car2CounterBuild.KeyMat("primer"); var raw = Car2CounterBuild.KeyMat("wood_raw");
            for (int i = 0; i < 22; i++)
            {
                var p = new Vector3(-.16f + (float)rnd.NextDouble() * .13f, .0015f, .33f + (float)rnd.NextDouble() * .09f);
                Car2CounterBuild.Box("Gnaw_Crumb_" + i, gm, p, new Vector3(.004f + (float)rnd.NextDouble() * .007f, .0022f, .003f + (float)rnd.NextDouble() * .004f), i % 3 == 0 ? raw : chip, Quaternion.Euler(0, (float)rnd.NextDouble() * 180f, 0), false);
            }
        }
        // ---- 3 lunch-break nest in the front-left footwell corner (clear of seat, console, doors): straw ball ~30 cm, cloth strips
        {
            MouseNestBuild.Spawn(root, new Vector3(-1.01f, 0f, -.35f), 25f);
        }
        // ---- 4 two small signal flags on the console deck's front-left corner; red = triangular pennant at the top, green = rectangular banner lower down
        Car2CounterBuild.Flags(root, new Vector3(-.17f, .835f, .30f), Quaternion.Euler(0, 180, 0), steelDark, clothRed, clothGreen, true);

        // ---- mouse door, rear partition (corridor side, z+ face): arched 28 x 20 cm frame, little door ajar, round handle, bare footprint plaque, worn doormat; no light
        {
            Vector3 pos = new Vector3(-.62f, 0f, 2.075f); Quaternion face = Quaternion.Euler(0, 180, 0); bool onPartition = true;
            if (!Clear(new Bounds(new Vector3(pos.x, .15f, 2.01f), new Vector3(.34f, .30f, .12f)), root))
            {
                pos = new Vector3(-.95f, 0f, 2.075f);
                if (!Clear(new Bounds(new Vector3(pos.x, .15f, 2.01f), new Vector3(.34f, .30f, .12f)), root)) { pos = new Vector3(-1.395f, 0f, 1.0f); face = Quaternion.Euler(0, -90, 0); onPartition = false; }
            }
            Debug.Log("MOUSEDOOR placed at " + pos + (onPartition ? " (rear partition)" : " (side wall fallback)"));
            var dg = Car2CounterBuild.Group("Mouse_Door", root);
            // a rounded timber backing (Blender model, arch-topped) bridges the skirting gap between the partition face (z 1.95) and the door surround
            if (onPartition) { var bk = Car2CounterBuild.Inst("MouseDoorBacking", "Door_Backing", dg, new Vector3(pos.x, 0f, pos.z - .004f), null, null, Car2CounterBuild.MouseDir); bk.transform.localScale = new Vector3(1f, 1f, pos.z - 1.95f - .004f); }
            // Blender model: rounded arch moulding, panelled leaf (ajar on its hinge), brass knob, strap hinges, paw plaque, coir doormat; local +z points into the room
            var dm = Car2CounterBuild.Inst("MouseDoor", "Mouse_Door_Model", dg, pos, face * Quaternion.Euler(0, 180, 0), null, Car2CounterBuild.MouseDir);
            var pivot = new GameObject("Leaf_Hinge"); pivot.layer = 30; pivot.transform.SetParent(dm.transform, false); pivot.transform.localPosition = new Vector3(.092f, 0f, .016f);
            foreach (var n in new[] { "Door_Leaf_Wood__leaf", "Door_Knob_Brass__brass", "Door_Hinge_Metal__metal" }) { var t = dm.transform.Find(n); if (t != null) t.SetParent(pivot.transform, true); }
            // studs, grooves and brass paw ride on the leaf; the studded arch and the standing lantern stay put
            var trim = Car2CounterBuild.Inst("MouseDoorTrim", "Mouse_Door_Trim", dg, pos, face * Quaternion.Euler(0, 180, 0),
                new System.Collections.Generic.Dictionary<string, Material> { { "lamp_glow", Car2CounterBuild.M("Mouse_Lantern_Glow", new Color(.95f, .70f, .36f), .3f, 0f, null, new Color(.42f, .24f, .08f)) } }, Car2CounterBuild.MouseDir).transform;
            foreach (var n in new[] { "Leaf_Studs__brass", "Leaf_Lines__wood_dark" }) { var t = trim.Find(n); if (t != null) t.SetParent(pivot.transform, true); else Debug.LogError("MOUSEDOOR missing " + n); }
            pivot.transform.Rotate(Vector3.up, 38f, Space.World);   // swing the leaf ajar about the hinge pin
        }
        Receive(root);
        Debug.Log("CABMOUSE renderers " + root.GetComponentsInChildren<Renderer>(true).Length);
    }
}

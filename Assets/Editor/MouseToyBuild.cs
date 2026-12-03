using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEngine;

// Turns the mouse fittings (and the tea stall) into things that can be handled: re-parents the model parts onto pivots, adds the toy
// components and the pointer grips, and bakes what the rolling ladder must not run into. Called from CabMouseBuild.Run.
public static class MouseToyBuild
{
    const float DoorOpen = 105f, DoorAjar = 38f;

    // ---------------------------------------------------------------- helpers
    static IEnumerable<Transform> Named(Transform root, string prefix) =>
        root.GetComponentsInChildren<Transform>(true).Where(t => t != root && t.name.StartsWith(prefix) && t.GetComponent<MeshRenderer>() != null).ToList();

    // a pivot at `at` (root space, root orientation) that takes over every mesh whose name starts with one of the prefixes
    static Transform Pivot(Transform root, string name, Vector3 at, params string[] prefixes)
    {
        var g = new GameObject(name); g.layer = 30; g.transform.SetParent(root, false); g.transform.localPosition = at;
        int n = 0;
        foreach (var p in prefixes) foreach (var t in Named(root, p)) { t.SetParent(g.transform, true); n++; Movable(t); }
        if (prefixes.Length > 0 && n == 0) Debug.LogError("MOUSETOY no mesh for " + string.Join(",", prefixes) + " under " + root.name);
        return g.transform;
    }

    static void Movable(Transform t)
    {
        GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        var r = t.GetComponent<MeshRenderer>(); if (r != null) r.lightmapIndex = -1;
    }

    // bounds of the meshes under `t`, in t's own space
    static Bounds Local(Transform t)
    {
        var b = new Bounds(); bool any = false;
        foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
        {
            var mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = t.InverseTransformPoint(f.transform.TransformPoint(corner));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    static MouseGrip Grip(Transform parent, MouseToy toy, int part, MouseGesture gesture, string word, Vector3 centre, Vector3 size)
    {
        var g = new GameObject("Grip_" + word); g.layer = 30; g.transform.SetParent(parent, false); g.transform.localPosition = centre;
        var box = g.AddComponent<BoxCollider>(); box.size = size;
        var grip = g.AddComponent<MouseGrip>(); grip.toy = toy; grip.part = part; grip.gesture = gesture; grip.word = word;
        return grip;
    }

    static MouseGrip GripAround(Transform t, MouseToy toy, int part, MouseGesture gesture, string word, float pad = .006f)
    {
        var b = Local(t); return Grip(t, toy, part, gesture, word, b.center, b.size + Vector3.one * pad);
    }

    static MouseToggleToy.Motion Still(Transform t) => new MouseToggleToy.Motion
    {
        target = t, positionOff = t.localPosition, positionOn = t.localPosition, rotationOff = t.localRotation, rotationOn = t.localRotation, scaleOff = t.localScale, scaleOn = t.localScale,
    };

    static Light Glow(Transform parent, string name, Vector3 at, float intensity, float range, Color colour)
    {
        var g = new GameObject(name); g.layer = 30; g.transform.SetParent(parent, false); g.transform.localPosition = at;
        var l = g.AddComponent<Light>(); l.type = LightType.Point; l.intensity = intensity; l.range = range; l.color = colour; l.shadows = LightShadows.None; l.cullingMask = ~0;
        return l;
    }

    static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    // ---------------------------------------------------------------- the head cab (copied to the tail cab afterwards, toys and all)
    public static void Cab()
    {
        var group = GameObject.Find("CabInterior_Blockout").transform.Find("Cab_Mouse_Traces");
        Cart(group.Find("Mouse_Work_Platform"));
        Door(Find(group, "Mouse_Door"));
        Flags(Find(group, "Signal_Flags"));
        Nest(Find(group, "Mouse_Nest"));
    }

    static void Cart(Transform root)
    {
        var cart = root.gameObject.AddComponent<MouseCartToy>();
        cart.dockPosition = root.localPosition; cart.dockYaw = cart.yaw = root.localEulerAngles.y;
        cart.upper = Pivot(root, "Upper", Vector3.zero, "Upper|"); cart.upperRest = Vector3.zero;
        cart.bell = Pivot(root, "Bell", new Vector3(-.105f, .566f, -.140f), "Bell|");
        cart.pennant = Pivot(root, "Pennant", new Vector3(.075f, .66f, .126f), "Pennant|");
        cart.bell.SetParent(cart.upper, true); cart.pennant.SetParent(cart.upper, true);
        cart.steps = Enumerable.Range(0, 9).Select(i => Pivot(root, "Step" + i, Vector3.zero, "Step" + i + "|")).ToArray(); cart.stepRest = new Vector3[9];
        cart.rails = Enumerable.Range(0, 3).Select(i => Pivot(root, "Rail" + i, Vector3.zero, "Rail" + i + "|")).ToArray(); cart.railRest = new Vector3[3];
        cart.stringer = Pivot(root, "Stringer", Vector3.zero, "Stringer|");
        cart.ropes = Enumerable.Range(0, 3).Select(i => Pivot(root, "Rope" + i, Vector3.zero, "Rope" + i + "|")).ToArray();
        var wheels = new List<Transform>(); int n = 0;
        foreach (float x in new[] { -.37f, 0f }) foreach (float z in new[] { -.172f, .172f }) { wheels.Add(Pivot(root, "Wheel" + n, new Vector3(x, .064f, z), "Wheel" + n + "|")); n++; }
        cart.wheels = wheels.ToArray();
        var handle = Pivot(root, "Handle", Vector3.zero, "Handle|"); Pivot(root, "Coil", Vector3.zero, "Coil|");
        cart.ApplyHeight();
        Grip(root, cart, MouseCartToy.Handle, MouseGesture.Pull, "拖着走", new Vector3(-.487f, .135f, 0f), new Vector3(.065f, .09f, .27f));
        Grip(root, cart, MouseCartToy.Body, MouseGesture.Turn, "转向", new Vector3(-.02f, .20f, 0f), new Vector3(.20f, .20f, .29f));
        Grip(root, cart, MouseCartToy.Body, MouseGesture.Turn, "转向", new Vector3(-.19f, .082f, 0f), new Vector3(.52f, .12f, .40f));
        Grip(cart.stringer, cart, MouseCartToy.Body, MouseGesture.Turn, "转向", new Vector3(.5f, .03f, 0f), new Vector3(.86f, .07f, .25f));
        Grip(cart.upper, cart, MouseCartToy.Deck, MouseGesture.Lift, "升降", new Vector3(-.01f, .62f, 0f), new Vector3(.23f, .13f, .30f));
        Grip(root, cart, MouseCartToy.Coil, MouseGesture.Hold, "收回原位", new Vector3(-.012f, .30f, .168f), new Vector3(.085f, .085f, .035f));
        Grip(cart.bell, cart, MouseCartToy.BellPart, MouseGesture.Shake, "摇铃", new Vector3(0f, -.034f, -.025f), new Vector3(.045f, .05f, .045f));
        var hb = Local(handle); Debug.Log("MOUSETOY cart handle meshes centred " + hb.center.ToString("F3") + " size " + hb.size.ToString("F3"));
    }

    static void Door(Transform door)
    {
        var model = Find(door, "Mouse_Door_Model"); var leaf = Find(model, "Leaf_Hinge");
        var toy = leaf.gameObject.AddComponent<MouseToggleToy>();
        var up = leaf.parent.InverseTransformDirection(Vector3.up);
        var m = Still(leaf); m.rotationOff = Quaternion.AngleAxis(-DoorAjar, up) * leaf.localRotation; m.rotationOn = Quaternion.AngleAxis(DoorOpen - DoorAjar, up) * leaf.localRotation;
        toy.motions = new[] { m }; toy.value = DoorAjar / DoorOpen; toy.stiffness = 70f; toy.damping = 11f;
        foreach (var t in leaf.GetComponentsInChildren<MeshRenderer>(true)) Movable(t.transform);
        var b = Local(leaf); toy.handle = new Vector3(b.min.x + .02f, b.center.y, b.max.z);
        GripAround(leaf, toy, 0, MouseGesture.Swing, "鼠门");

        var trim = Find(door, "Mouse_Door_Trim");
        var lamp = Pivot(trim, "Lamp", new Vector3(.185f, 0f, .030f), "Lamp|");
        var sw = lamp.gameObject.AddComponent<MouseToggleToy>();
        var glass = lamp.GetComponentsInChildren<MeshRenderer>().First(r => r.name.Contains("lamp_glow"));
        sw.on = true; sw.value = 1f; sw.swapRenderers = new Renderer[] { glass };
        sw.materialOn = glass.sharedMaterial; sw.materialOff = Car2CounterBuild.M("Mouse_Lantern_Off", new Color(.34f, .30f, .22f), .6f, 0f);
        sw.onlyWhenOn = new[] { Glow(lamp, "Lantern_Light", new Vector3(0f, .205f, .045f), .035f, .55f, new Color(1f, .72f, .38f)).gameObject };
        Grip(lamp, sw, 0, MouseGesture.Twist, "灯笼", new Vector3(0f, .205f, 0f), new Vector3(.065f, .10f, .065f));
    }

    static void Flags(Transform flags)
    {
        if (flags == null || flags.GetComponent<MouseWiggleToy>() != null) return;
        var toy = flags.gameObject.AddComponent<MouseWiggleToy>();
        var items = new List<MouseWiggleToy.Item>();
        int i = 0;
        foreach (var (name, x) in new[] { ("Red", -.026f), ("Green", .026f) })
        {
            var p = Pivot(flags, name, new Vector3(x, .02f, 0f), name + "|");
            items.Add(new MouseWiggleToy.Item { target = p, axis = Vector3.up, idleDegrees = 6f, kickDegrees = 42f, rest = p.localRotation, restPosition = p.localPosition, lift = new Vector3(0f, .035f, 0f) });
            if (name == "Red") Grip(p, toy, i, MouseGesture.Shake, "挥红旗", new Vector3(.055f, .19f, 0f), new Vector3(.12f, .09f, .045f));
            else Grip(p, toy, i, MouseGesture.Shake, "挥绿旗", new Vector3(.055f, .088f, 0f), new Vector3(.12f, .08f, .045f));
            i++;
        }
        toy.items = items.ToArray();
    }

    static void Nest(Transform nest)
    {
        if (nest == null || nest.GetComponent<MouseWiggleToy>() != null) return;
        var meshes = nest.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform).ToList();
        var body = new GameObject("Rustle"); body.layer = 30; body.transform.SetParent(nest, false);
        foreach (var t in meshes) { t.SetParent(body.transform, true); Movable(t); }
        var toy = nest.gameObject.AddComponent<MouseWiggleToy>();
        toy.items = new[] { new MouseWiggleToy.Item { target = body.transform, axis = Vector3.up, kickDegrees = 7f, squash = .14f, rest = Quaternion.identity, restPosition = Vector3.zero } };
        var b = Local(body.transform); Grip(nest, toy, 0, MouseGesture.Shake, "拨一拨窝", b.center, Vector3.Scale(b.size, new Vector3(.8f, .9f, .8f)));
    }

    // ---------------------------------------------------------------- the toilet booth (model frame: see build_mouse_kit.build_toilet)
    public static void Toilet(Transform wc)
    {
        const float cx = -.045f, W = .23f, D = .20f, Gather = 2.08f;
        var anchor = new Vector3(cx - .074f, .228f, D - .006f);
        var curtain = Pivot(wc, "Curtain", anchor, "Curtain|");
        var toy = curtain.gameObject.AddComponent<MouseToggleToy>();
        var motions = new List<MouseToggleToy.Motion>();
        var m = Still(curtain); m.scaleOn = new Vector3(Gather, 1f, 1f); motions.Add(m);
        for (int i = 0; i < 5; i++)
        {
            var at = new Vector3(cx - .068f + i * .017f, .228f, D - .006f);
            var ring = Pivot(wc, "Ring" + i, at, "Ring" + i + "|");
            var rm = Still(ring); rm.positionOn = anchor + new Vector3((at.x - anchor.x) * Gather, 0f, 0f); motions.Add(rm);
        }
        toy.motions = motions.ToArray(); toy.handle = new Vector3(.07f, -.09f, .008f);
        Grip(curtain, toy, 0, MouseGesture.Swing, "布帘", new Vector3(.037f, -.095f, .008f), new Vector3(.078f, .17f, .022f));

        float sx = cx + W * .5f + .062f;
        var stream = Pivot(wc, "Stream", Vector3.zero, "Stream|"); stream.gameObject.SetActive(false);
        var tap = new GameObject("Tap"); tap.layer = 30; tap.transform.SetParent(wc, false);
        var tt = tap.AddComponent<MouseToggleToy>(); tt.autoOffSeconds = 3f; tt.onlyWhenOn = new[] { stream.gameObject };
        Grip(tap.transform, tt, 0, MouseGesture.Twist, "水龙头", new Vector3(sx, .185f, .04f), new Vector3(.065f, .12f, .06f));

        float hx = cx + W * .5f - .020f;
        var roll = Pivot(wc, "Roll", new Vector3(hx - .017f, .128f, .135f), "Roll|");
        var sheet = Pivot(wc, "Sheet", new Vector3(hx - .017f, .128f, .152f), "Sheet|");
        var spin = new GameObject("Paper"); spin.layer = 30; spin.transform.SetParent(wc, false);
        var sp = spin.AddComponent<MouseSpinToy>(); sp.rotor = roll; sp.rest = roll.localRotation; sp.crank = false; sp.sheet = sheet; sp.friction = .85f;
        Grip(spin.transform, sp, 0, MouseGesture.PullDown, "扯纸", new Vector3(hx - .017f, .11f, .15f), new Vector3(.04f, .07f, .045f));
    }

    // ---------------------------------------------------------------- the rest of the train, input object, ladder obstacles
    public static void Train()
    {
        foreach (var t in All("Signal_Flags")) Flags(t);
        foreach (var t in All("Mouse_Nest")) Nest(t);
        foreach (var t in All("Mouse_Running_Wheel")) Wheel(t);
        var car2 = GameObject.Find("Car2_Intermediate");
        if (car2 != null)
        {
            var fridge = Find(car2.transform, "Fridge_Model"); if (fridge != null) Fridge(fridge);
            var counter = Find(car2.transform, "Counter_Model"); if (counter != null) Counter(counter);
        }
        foreach (var toy in Object.FindObjectsByType<MouseToy>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { toy.title = Title(toy); EditorUtility.SetDirty(toy); }
        var input = Object.FindAnyObjectByType<MouseToyInput>();
        if (input == null) new GameObject("Mouse_Toy_Input").AddComponent<MouseToyInput>();
        foreach (var cart in Object.FindObjectsByType<MouseCartToy>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Bake(cart);
    }

    static string Title(MouseToy toy)
    {
        if (toy is MouseCartToy) return "移动梯";
        switch (toy.name)
        {
            case "Leaf_Hinge": return "鼠门";
            case "Lamp": return "门口灯笼";
            case "Signal_Flags": return "信号旗";
            case "Mouse_Nest": return "鼠窝";
            case "Curtain": return "鼠厕布帘";
            case "Tap": return "洗手台";
            case "Paper": return "手纸卷";
            case "Spin": return "跑轮";
            case "Door": return "小冰箱";
            case "Cloth": return "储物柜帘";
            default: Debug.LogWarning("MOUSETOY no title for " + toy.name); return "鼠鼠设施";
        }
    }

    static List<Transform> All(string name) => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == name).ToList();

    static void Wheel(Transform wheel)
    {
        if (Find(wheel, "Spin") != null) return;
        var spin = Pivot(wheel, "Spin", new Vector3(0f, .23f, 0f), "Wheel_Rim", "Wheel_Rungs");
        var toy = spin.gameObject.AddComponent<MouseSpinToy>(); toy.rotor = spin; toy.rest = spin.localRotation; toy.friction = .45f;
        Grip(wheel, toy, 0, MouseGesture.Crank, "跑轮", new Vector3(0f, .23f, 0f), new Vector3(.15f, .43f, .43f));
    }

    static void Fridge(Transform fridge)
    {
        if (Find(fridge, "Door") != null) return;
        var parts = new[] { "Fridge_Door_Frame", "Fridge_Gasket", "Fridge_Glass_Door", "Fridge_Handle" };
        Bounds Of(string n) { var t = Named(fridge, n).First(); var holder = new GameObject("tmp").transform; holder.SetParent(fridge, false); var old = t.parent; t.SetParent(holder, true); var b = Local(holder); t.SetParent(old, true); Object.DestroyImmediate(holder.gameObject); return b; }
        var handle = Of("Fridge_Handle"); var glass = Of("Fridge_Glass_Door");
        float front = Mathf.Sign(glass.center.x);                                   // which way the glass faces
        float hingeSide = -handle.min.z > handle.max.z ? -1f : 1f;                  // the hinge barrels reach further out than the grip
        var door = Pivot(fridge, "Door", new Vector3(front * .258f, 0f, hingeSide * .24f), parts);
        var toy = door.gameObject.AddComponent<MouseToggleToy>();
        var m = Still(door); m.rotationOn = Quaternion.Euler(0f, 105f * Mathf.Sign(-hingeSide * front), 0f) * door.localRotation;
        toy.motions = new[] { m }; toy.handle = new Vector3(front * .03f, .44f, -hingeSide * .44f);
        toy.onlyWhenOn = new[] { Glow(fridge, "Fridge_Open_Light", new Vector3(front * .1f, .68f, 0f), .05f, .6f, new Color(.86f, .95f, 1f)).gameObject };
        toy.onlyWhenOn[0].SetActive(false);
        GripAround(door, toy, 0, MouseGesture.Swing, "小冰箱");
        Debug.Log("MOUSETOY fridge front " + front + " hinge side " + hingeSide);
    }

    // the curtain under the counter pulls aside to show the seed store behind it
    static void Counter(Transform old)
    {
        var parent = old.parent;
        if (Find(old, "Cloth") != null) return;
        var woodTex = Car2CounterBuild.Grain("Wood_Oak_Grain", new Color(.60f, .42f, .24f), new Color(.72f, .53f, .31f), 256, 256, 1f);
        Car2CounterBuild.S_wood = woodTex;
        Car2CounterBuild.S_dark = Car2CounterBuild.Grain("Wood_Dark_Grain", new Color(.19f, .115f, .07f), new Color(.30f, .19f, .11f), 256, 256, 1f);
        var model = Car2CounterBuild.Inst("Counter", "Counter_Model", parent, old.position, old.rotation).transform;   // the model with one part per curtain ring
        model.SetSiblingIndex(old.GetSiblingIndex()); Object.DestroyImmediate(old.gameObject);
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>(); if (fill != null) { fill.AddReceivers(model.GetComponentsInChildren<Renderer>(true)); EditorUtility.SetDirty(fill); }

        var holder = Pivot(model, "Measure", Vector3.zero, "Counter_Curtain__", "Counter_Curtain_Hem");
        var b = Local(holder); foreach (var t in holder.Cast<Transform>().ToList()) t.SetParent(model, true); Object.DestroyImmediate(holder.gameObject);
        var store = parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Seed_Jar_0");
        float storeZ = store != null ? model.InverseTransformPoint(store.position).z : -.3f;
        float end = Mathf.Abs(b.max.z - storeZ) > Mathf.Abs(b.min.z - storeZ) ? b.max.z : b.min.z;   // gather away from the jars
        const float Gathered = .24f;
        var anchor = new Vector3(0f, 0f, end);
        var cloth = Pivot(model, "Cloth", anchor, "Counter_Curtain__", "Counter_Curtain_Hem");
        var toy = cloth.gameObject.AddComponent<MouseToggleToy>();
        var motions = new List<MouseToggleToy.Motion>();
        var m = Still(cloth); m.scaleOn = new Vector3(1f, 1f, Gathered); motions.Add(m);
        for (int i = 0; i < 12; i++)
        {
            var rings = Named(model, "Ring" + i + "|").ToList(); if (rings.Count == 0) continue;
            var holderR = new GameObject("tmp").transform; holderR.SetParent(model, false); foreach (var t in rings) t.SetParent(holderR, true);
            var rb = Local(holderR); foreach (var t in rings) t.SetParent(model, true); Object.DestroyImmediate(holderR.gameObject);
            var ring = Pivot(model, "Ring" + i, rb.center, "Ring" + i + "|");
            var rm = Still(ring); rm.positionOn = new Vector3(rb.center.x, rb.center.y, end + (rb.center.z - end) * Gathered); motions.Add(rm);
        }
        toy.motions = motions.ToArray();
        float free = b.max.z + b.min.z - 2f * end;                                   // from the gathering end to the loose end
        toy.handle = new Vector3(b.max.x, .40f, free * .96f);
        Grip(cloth, toy, 0, MouseGesture.Swing, "柜帘", new Vector3(b.center.x, b.center.y, b.center.z - end), b.size + new Vector3(.01f, 0f, 0f));
        Debug.Log("MOUSETOY counter curtain z " + b.min.z.ToString("F3") + " .. " + b.max.z.ToString("F3") + " gathers at " + end.ToString("F3") + " store " + storeZ.ToString("F3"));
    }

    static void Bake(MouseCartToy cart)
    {
        var parent = cart.transform.parent;
        cart.area = Rect.MinMaxRect(-1.36f, -.50f, 1.30f, 1.88f);
        var region = new Bounds(new Vector3(0f, .5f, .7f), new Vector3(3.2f, .96f, 3.2f));       // parent space; y .02 .. .98
        var list = new List<Bounds>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled || r.transform.IsChildOf(cart.transform)) continue;
            string n = r.name; if (n == "Floor" || n.StartsWith("AO_") || n.StartsWith("Gnaw_Crumb") || n.StartsWith("Floor_")) continue;
            var w = r.bounds; var b = new Bounds(parent.InverseTransformPoint(w.center), Vector3.zero);
            for (int i = 0; i < 8; i++) b.Encapsulate(parent.InverseTransformPoint(w.center + Vector3.Scale(w.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            if (b.size.x >= 2.2f || b.size.z >= 2.2f || !b.Intersects(region) || b.max.y < .02f) continue;
            list.Add(b);
        }
        cart.obstacles = list.ToArray(); cart.ignore = new int[list.Count];
        int ignored = 0;
        for (int i = 0; i < list.Count; i++)
            for (int s = 0; s < MouseCartToy.SlabCount; s++)
                if (MouseCartToy.SlabHits(s, cart.dockPosition, cart.dockYaw, 0f, list[i])) { cart.ignore[i] |= 1 << s; ignored++; Debug.Log("MOUSETOY ladder slab " + s + " already touches box " + list[i].center.ToString("F2") + " " + list[i].size.ToString("F2")); }
        EditorUtility.SetDirty(cart);
        Debug.Log("MOUSETOY ladder obstacles " + list.Count + " ignored pairs " + ignored + " at " + cart.transform.position.ToString("F2"));
    }
}

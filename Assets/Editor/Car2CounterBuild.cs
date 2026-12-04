using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Car 2 tail: small-vendor tea counter (wall side opposite the gangway door's slide pocket), end luggage rack, goods, pendants, sign + the ground-level mouse corner. Idempotent. Batch: Car2CounterBuild.Run
public static class Car2CounterBuild
{
    const string MatDir = "Assets/Materials/Car2Counter";
    const string RootName = "Car2_Tail_Counter";
    internal static Transform root;
    internal static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    internal static Font font;

    // ---- counter frame: long axis along z, wall at x=-1.37, front faces +x (aisle). The gangway door leaf slides to +x, so the counter takes the -x wall.
    const float WallX = -1.37f, BackX = -.82f, FrontX = -.32f, Z0 = 39.18f, Z1 = 40.28f, H = 1.05f, TopT = .04f;

    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(MatDir);
        font = Resources.Load<Font>("Fonts/SarasaMonoSC-Regular");
        Build();
        AtoTextDepth.Apply();
        // the depth-tested text shader is fixed-function (colour from the material), so every ink colour gets its own material
        foreach (var tm in root.GetComponentsInChildren<TextMesh>(true))
        {
            var c = tm.color; string hex = ColorUtility.ToHtmlStringRGB(c); string path = MatDir + "/Text_" + hex + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("RR/WorldText")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("RR/WorldText"); m.mainTexture = tm.font.material.mainTexture; m.SetColor("_Color", c); EditorUtility.SetDirty(m);
            tm.GetComponent<MeshRenderer>().sharedMaterial = m; var d = tm.GetComponent<WorldTextDepth>(); if (d != null) d.depthMaterial = m;
        }
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        Debug.Log("COUNTER built, renderers " + root.GetComponentsInChildren<Renderer>(true).Length);
        EditorApplication.Exit(0);
    }

    // ------------------------------------------------------------------ helpers
    internal static Texture2D Grain(string name, Color a, Color b, int w, int h, float stretch)
    {
        string path = MatDir + "/" + name + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (t == null) { t = new Texture2D(w, h, TextureFormat.RGBA32, true); AssetDatabase.CreateAsset(t, path); }
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float n = Mathf.PerlinNoise(x * .03f, y * .55f * stretch) * .6f + Mathf.PerlinNoise(x * .11f + 9f, y * 1.7f * stretch) * .4f;
            float ring = Mathf.Sin((x * .13f + Mathf.PerlinNoise(x * .02f, y * .05f) * 7f)) * .5f + .5f;
            px[y * w + x] = Color.Lerp(a, b, Mathf.Clamp01(n * .55f + ring * .45f));
        }
        t.SetPixels(px); t.wrapMode = TextureWrapMode.Repeat; t.Apply(true); EditorUtility.SetDirty(t);
        return t;
    }

    internal static Material M(string name, Color c, float smooth = .15f, float metal = 0f, Texture2D tex = null, Color? emis = null, bool transparent = false)
    {
        if (mats.TryGetValue(name, out var cached)) return cached;
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white * (c.maxColorComponent > 0 ? 1f : 1f)); m.SetColor("_BaseColor", c); }
        if (emis.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emis.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
        if (transparent)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            m.SetShaderPassEnabled("ShadowCaster", false);
        }
        EditorUtility.SetDirty(m); mats[name] = m; return m;
    }

    internal static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null, bool shadows = true)
    {
        var g = GameObject.CreatePrimitive(t); g.name = name; g.layer = 30; g.transform.SetParent(parent != null ? parent : root, false);
        g.transform.position = pos; g.transform.rotation = rot ?? Quaternion.identity; g.transform.localScale = scale;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }
    internal static GameObject Box(string n, Transform p, Vector3 c, Vector3 s, Material m, Quaternion? rot = null, bool sh = true) => Prim(PrimitiveType.Cube, n, p, c, s, m, rot, sh);
    // cylinder with vertical axis: radius r, full height h, centre c
    internal static GameObject Cyl(string n, Transform p, Vector3 c, float r, float h, Material m, Quaternion? rot = null, bool sh = true) => Prim(PrimitiveType.Cylinder, n, p, c, new Vector3(r * 2, h * .5f, r * 2), m, rot, sh);
    internal static GameObject Sph(string n, Transform p, Vector3 c, Vector3 d, Material m, bool sh = true) => Prim(PrimitiveType.Sphere, n, p, c, d, m, null, sh);
    internal static Transform Group(string name, Transform parent) { var g = new GameObject(name); g.layer = 30; g.transform.SetParent(parent != null ? parent : root, false); return g.transform; }

    internal const string CounterDir = "Assets/Models/Cab/Counter/", MouseDir = "Assets/Models/Cab/Mouse/";
    internal static Texture2D S_wood, S_dark;

    // plain cloth with no emission (clears the keyword left on older versions of the material)
    static Material Matte(string name, Color c, float smooth, bool twoSided)
    {
        var m = M(name, c, smooth);
        m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        if (twoSided) m.SetFloat("_Cull", 0);
        return m;
    }

    // material for a Blender object-name key ("<Label>__<key>")
    internal static Material KeyMat(string key)
    {
        switch (key)
        {
            case "wood": return M("Counter_Oak", Color.white, .08f, 0f, S_wood);
            case "wood_mid": return M("Counter_Frame", new Color(.78f, .6f, .4f), .1f, 0f, S_wood);
            case "wood_light": return M("Counter_Pine", new Color(.7f, .58f, .42f), .08f, 0f, S_wood);
            case "wood_dark": return M("Counter_Top_Dark", Color.white, .22f, 0f, S_dark);
            case "leaf": return M("Mouse_Door_Leaf", new Color(.5f, .34f, .18f), .1f, 0f, S_wood);
            case "steel": return M("Urn_Steel", new Color(.78f, .79f, .8f), .62f, .9f);
            case "steel_dark": case "metal_dark": case "metal": return M("Urn_Steel_Dark", new Color(.28f, .29f, .3f), .35f, .8f);
            case "brass_dark": return M("Brass_Dark", new Color(.36f, .29f, .15f), .4f, .8f);
            case "lamp_glow": return M("Lamp_Glow", new Color(1f, .86f, .66f), .3f, 0f, null, new Color(.85f, .58f, .32f));
            case "brass": return M("Brass_Warm", new Color(.78f, .6f, .25f), .55f, .9f);
            case "glass": return M("Case_Glass", new Color(.82f, .92f, .95f, .12f), .92f, 0f, null, null, true);
            case "glass_jar": return M("Jar_Glass", new Color(.75f, .6f, .35f, .35f), .85f, 0f, null, null, true);
            case "white": return M("Fridge_Cream", new Color(.82f, .8f, .74f), .35f);
            case "ceramic": return M("Cup_Cream", new Color(.88f, .84f, .74f), .4f);
            case "cloth": case "cloth_linen": return M("Curtain_Linen", new Color(.55f, .44f, .33f), .02f);
            case "cloth_red": case "wrap": return M("Cloth_Red", new Color(.75f, .12f, .08f), .02f);
            case "cloth_green": return M("Cloth_Green", new Color(.14f, .55f, .24f), .02f);
            case "cloth_blue": return M("Cloth_Blue", new Color(.18f, .26f, .46f), .02f);
            case "paper": case "price_strip": return M("Paper_Note", new Color(.9f, .86f, .72f), .02f);
            case "tin": return M("Tin_Red", new Color(.6f, .15f, .1f), .5f, .5f);
            case "bento_wood": return M("Bento_Wood", new Color(.66f, .47f, .26f), .2f);
            case "bento_rice": return M("Bento_Content", new Color(.9f, .88f, .8f), .3f);
            case "bento_egg": return M("Bento_Egg", new Color(.92f, .78f, .28f), .3f);
            case "bento_fish": return M("Bento_Fish", new Color(.85f, .45f, .35f), .35f);
            case "bento_green": return M("Bento_Green", new Color(.25f, .5f, .2f), .3f);
            case "bento_plum": return M("Bento_Plum", new Color(.6f, .1f, .2f), .4f);
            case "jar_content": return M("Jar_Content", new Color(.55f, .32f, .12f), .3f);
            case "bottle": return M("Bottle_Green", new Color(.2f, .5f, .3f, .55f), .8f, 0f, null, null, true);
            case "pendant_glass": return M("Pendant_Frosted", new Color(1f, .86f, .66f), .3f, 0f, null, new Color(1.1f, .8f, .48f));
            case "cord": return M("Pendant_Cord", new Color(.08f, .06f, .05f), .2f);
            case "rack_steel": return M("Rack_Satin_Steel", new Color(.74f, .75f, .77f), .45f, .35f);
            case "plate_blank": return M("Plate_Blank", new Color(.86f, .84f, .78f), .3f);
            case "fridge_light": return M("Fridge_Inside", new Color(.9f, .9f, .85f), .2f, 0f, null, new Color(.35f, .38f, .36f));
            case "wheel_wood": return M("Wheel_Rim_Wood", new Color(.74f, .53f, .30f), .15f);
            case "paper_cup": return M("Paper_Cup", new Color(.9f, .88f, .82f), .1f);
            case "dark_print": return M("Print_Dark", new Color(.12f, .1f, .1f), .1f);
            case "dark": return M("Mouse_Hole_Dark", new Color(.012f, .01f, .01f), 0f);
            case "coir": return M("Mouse_Doormat", new Color(.45f, .3f, .18f), .02f);
            case "stripe": return M("Mat_Stripe", new Color(.55f, .18f, .12f), .02f);
            case "twig": return M("Nest_Twig", new Color(.36f, .26f, .15f), .05f);
            case "straw": return M("Straw", new Color(.78f, .64f, .28f), .05f);
            case "lining": return M("Nest_Lining", new Color(.7f, .62f, .48f), .02f);
            case "flag_red": return Matte("Flag_Red", new Color(.80f, .13f, .09f), .04f, true);
            case "flag_green": return Matte("Flag_Green", new Color(.14f, .56f, .24f), .04f, true);
            case "flag_white": return Matte("Flag_White", new Color(.86f, .83f, .74f), .04f, true);
            case "rope": return M("Mouse_Rope", new Color(.47f, .35f, .18f), .03f);
            case "roof_red": return M("Mouse_WC_Roof", new Color(.58f, .17f, .12f), .12f);
            case "shavings": return M("Mouse_WC_Shavings", new Color(.80f, .62f, .38f), .04f);
            case "water": return M("Mouse_WC_Water", new Color(.45f, .72f, .82f, .6f), .88f, 0f, null, null, true);
            case "soap": return M("Mouse_WC_Soap", new Color(.93f, .66f, .68f), .45f);
            case "cream": return M("Mouse_Cream_Cloth", new Color(.86f, .80f, .66f), .02f);
            case "primer": return M("Mouse_Gnaw_Primer", new Color(.66f, .62f, .50f), .08f);
            case "wood_raw": return M("Mouse_Gnaw_Wood", new Color(.22f, .13f, .07f), .03f, 0f, S_wood);
        }
        Debug.LogWarning("no material for key " + key); return null;
    }

    // instantiate a Blender-made FBX (objects named "<Label>__<materialKey>") at a world position; `over` replaces materials by key
    internal static GameObject Inst(string fbx, string name, Transform parent, Vector3 pos, Quaternion? rot = null, Dictionary<string, Material> over = null, string dir = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>((dir ?? CounterDir) + fbx + ".fbx");
        if (pf == null) { Debug.LogError("missing model " + fbx); return Group(name, parent).gameObject; }
        var g = Object.Instantiate(pf); g.name = name; g.transform.SetParent(parent != null ? parent : root, false);
        g.transform.position = pos; g.transform.rotation = rot ?? Quaternion.identity;
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
        {
            int i = r.name.IndexOf("__"); if (i < 0) continue;
            string key = r.name.Substring(i + 2); int d = key.IndexOf('.'); if (d > 0) key = key.Substring(0, d);
            Material m = (over != null && over.TryGetValue(key, out var om)) ? om : KeyMat(key); if (m != null) r.sharedMaterials = new[] { m };
            r.shadowCastingMode = (key == "glass" || key == "glass_jar" || key == "bottle" || key == "pendant_glass") ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
        }
        return g;
    }

    internal static GameObject Label(Transform parent, string s, Vector3 pos, Quaternion rot, float size, Color c)
    {
        var go = new GameObject("Text_" + s); go.layer = 30; go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = rot;
        var t = go.AddComponent<TextMesh>(); t.text = s; t.font = font; t.fontSize = 64; t.characterSize = size * .4f; t.anchor = TextAnchor.MiddleCenter; t.color = c;
        if (font != null) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    internal static Mesh FlagMesh(bool triangle, float w, float h)
    {
        var m = new Mesh { name = triangle ? "Flag_Tri" : "Flag_Rect" };
        if (triangle) { m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(w, h * .5f, 0), new Vector3(0, h, 0) }; m.triangles = new[] { 0, 2, 1, 0, 1, 2 }; m.uv = new[] { Vector2.zero, new Vector2(1, .5f), Vector2.up }; }
        else { m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(w, 0, 0), new Vector3(w, h, 0), new Vector3(0, h, 0) }; m.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; m.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }; }
        m.RecalculateNormals(); return m;
    }

    // pole + flag; the red one is a triangular pennant at the pole top, the green a rectangular banner lower down (mice can't tell the colours, shape and position carry the signal)
    internal static void Flags(Transform parent, Vector3 basePos, Quaternion yaw, Material pole, Material red, Material green, bool onSurface)
    {
        Inst("MouseFlags", "Signal_Flags", parent, basePos, yaw, null, MouseDir);
    }

    // arch-topped mouse hole (width x, total height h) on a wall/panel; facing = rotation whose -forward is the outward normal. pos is on the floor.
    internal static void ArchHole(string name, Transform parent, Vector3 pos, Quaternion facing, float w, float h, Material wood, Material dark, Material mat)
    {
        // dedicated Blender mouse-hole model (rounded moulding, recessed tunnel, coir mat); native 16 cm size, scaled only if another size is asked for
        var m = Inst("MouseHole", name, parent, pos, facing * Quaternion.Euler(0, 180, 0), null, MouseDir);
        if (Mathf.Abs(w - .16f) > .001f) m.transform.localScale = new Vector3(w / .16f, h / .17f, 1f);
    }

    // ------------------------------------------------------------------ build
    internal static void Build()
    {
        var car2 = GameObject.Find("Car2_Intermediate").transform;
        var old = GameObject.Find(RootName); if (old != null) Object.DestroyImmediate(old);
        var rg = new GameObject(RootName); rg.layer = 30; rg.transform.SetParent(car2, false); root = rg.transform;
        {   // matte black rubber gasket closing the ~7 cm gap between the body frame's lower edge (y 0.02) and the underframe (top at -0.065) on both sides; no bright steel
            var sg = Group("Body_Seal_Rubber", root); var rub = M("Car2_Seal_Rubber", new Color(.018f, .018f, .02f), .06f); const float z0 = 21.3f, z1 = 40.5f;
            foreach (int sd in new[] { -1, 1 })
            {
                Box("Seal_Strip_" + (sd < 0 ? "L" : "R"), sg, new Vector3(sd * 1.435f, -.0225f, (z0 + z1) * .5f), new Vector3(.04f, .085f, z1 - z0), rub, null, false);
                Cyl("Seal_Bulb_" + (sd < 0 ? "L" : "R"), sg, new Vector3(sd * 1.455f, -.045f, (z0 + z1) * .5f), .016f, z1 - z0, rub, Quaternion.Euler(90, 0, 0), false);
            }
        }
        // the old left-wall luggage rack + wall cabinet of the rear lobby give way to the stall
        foreach (var t in car2.GetComponentsInChildren<Transform>(true))
            if ((t.name == "Rack" || t.name == "Wall_Cabinets") && t.position.z > 38.5f && t.position.z < 40.6f && t.position.x < 0) t.gameObject.SetActive(false);

        var woodTex = Grain("Wood_Oak_Grain", new Color(.60f, .42f, .24f), new Color(.72f, .53f, .31f), 256, 256, 1f);
        var darkTex = Grain("Wood_Dark_Grain", new Color(.19f, .115f, .07f), new Color(.30f, .19f, .11f), 256, 256, 1f);
        S_wood = woodTex; S_dark = darkTex;
        var wood = M("Counter_Oak", Color.white, .08f, 0f, woodTex);
        var woodLight = M("Counter_Pine", new Color(.7f, .58f, .42f), .08f, 0f, woodTex);
        var woodDark = M("Counter_Top_Dark", Color.white, .22f, 0f, darkTex);
        var woodMid = M("Counter_Frame", new Color(.78f, .6f, .4f), .1f, 0f, woodTex);
        var steel = M("Urn_Steel", new Color(.78f, .79f, .8f), .62f, .9f);
        var steelDark = M("Urn_Steel_Dark", new Color(.28f, .29f, .3f), .35f, .8f);
        var glass = M("Case_Glass", new Color(.82f, .92f, .95f, .12f), .92f, 0f, null, null, true);
        var white = M("Fridge_Cream", new Color(.82f, .8f, .74f), .35f, 0f);
        var ceramic = M("Cup_Cream", new Color(.88f, .84f, .74f), .4f);
        var cloth = M("Curtain_Linen", new Color(.55f, .44f, .33f), .02f);
        var clothRed = M("Cloth_Red", new Color(.75f, .12f, .08f), .02f); clothRed.SetFloat("_Cull", 0);
        var clothGreen = M("Cloth_Green", new Color(.14f, .55f, .24f), .02f); clothGreen.SetFloat("_Cull", 0);
        var clothBlue = M("Cloth_Blue", new Color(.18f, .26f, .46f), .02f);
        var paper = M("Paper_Note", new Color(.9f, .86f, .72f), .02f);
        var tinRed = M("Tin_Red", new Color(.6f, .15f, .1f), .5f, .5f);
        var tinGreen = M("Tin_Green", new Color(.18f, .38f, .24f), .5f, .5f);
        var tinGold = M("Tin_Gold", new Color(.7f, .55f, .22f), .5f, .6f);
        var jarGlass = M("Jar_Glass", new Color(.75f, .6f, .35f, .35f), .85f, 0f, null, null, true);
        var amber = M("Jar_Content", new Color(.55f, .32f, .12f), .3f);
        var rubber = M("Counter_Rubber", new Color(.05f, .05f, .05f), .2f);
        var straw = M("Straw", new Color(.78f, .64f, .28f), .05f);
        var darkHole = M("Mouse_Hole_Dark", new Color(.012f, .01f, .01f), 0f);
        var mat = M("Mouse_Doormat", new Color(.45f, .3f, .18f), .02f);
        var bottleG = M("Bottle_Green", new Color(.2f, .5f, .3f, .55f), .8f, 0f, null, null, true);
        var bottleA = M("Bottle_Amber", new Color(.6f, .35f, .12f, .6f), .8f, 0f, null, null, true);
        var bento = M("Bento_Wood", new Color(.66f, .47f, .26f), .2f);
        var bentoRice = M("Bento_Content", new Color(.66f, .62f, .5f), .3f);
        var pendantGlass = M("Pendant_Frosted", new Color(1f, .86f, .66f), .3f, 0f, null, new Color(1.1f, .8f, .48f));
        var cord = M("Pendant_Cord", new Color(.08f, .06f, .05f), .2f);
        var fridgeLight = M("Fridge_Inside", new Color(.9f, .9f, .85f), .2f, 0f, null, new Color(.35f, .38f, .36f));

        // ---------------- 1 counter (Blender model: carcass, drawers, turned knobs, dark top, curtain rod with rings, pleated curtain)
        var cn = Group("Counter", root);
        float cl = Z1 - Z0, zc = (Z0 + Z1) * .5f, cdep = FrontX - BackX, cxc = (BackX + FrontX) * .5f;
        Inst("Counter", "Counter_Model", cn, new Vector3(cxc, 0f, zc));
        // ---------------- 12 inside the counter, at the tea-lady's feet: seed store for the big mice (jars + small wooden box)
        {
            var food = Group("Mouse_Food_Store", cn);
            Box("Store_Shelf", food, new Vector3(BackX + .18f, .10f, Z0 + .32f), new Vector3(.22f, .02f, .5f), wood);
            for (int i = 0; i < 3; i++) Inst("SnackJar", "Seed_Jar_" + i, food, new Vector3(BackX + .15f + (i % 2) * .07f, .11f, Z0 + .2f + i * .1f), Quaternion.Euler(0, i * 50, 0), new Dictionary<string, Material> { { "jar_content", straw } });
            Inst("ChangeBox", "Seed_Box", food, new Vector3(BackX + .2f, .11f, Z0 + .62f), Quaternion.Euler(0, 90, 0));
            // arch hole on the counter base (aisle face, south end) leading in
            ArchHole("Mouse_Hole_Counter", cn, new Vector3(FrontX + .014f, .0f, Z0 + .12f), Quaternion.Euler(0, -90, 0), .16f, .16f, woodMid, darkHole, mat);
            Flags(cn, new Vector3(FrontX + .09f, .0f, Z0 + .2f), Quaternion.Euler(0, -90, 0), steelDark, clothRed, clothGreen, false);
        }

        // ---------------- 2 display case (glass + wood frame) with bento boxes
        {
            var dc = Group("Display_Case", cn);
            float cz = Z0 + .06f + .35f, cx = FrontX - .185f, y0 = H;
            Inst("DisplayCase", "Case_Model", dc, new Vector3(cx, y0, cz));
            var lids = new[] { clothRed, clothGreen, clothBlue, cloth };
            for (int i = 0; i < 4; i++)
            {
                float zz = cz - .245f + i * .165f;
                Inst("BentoBox", "Bento_Box_" + i, dc, new Vector3(cx, y0 + .034f, zz), null, new Dictionary<string, Material> { { "wrap", lids[i] } });
                if (i < 3) Inst("BentoBox", "Bento_Box_Upper_" + i, dc, new Vector3(cx, y0 + .178f, zz + .02f), Quaternion.Euler(0, (i - 1) * 4, 0), new Dictionary<string, Material> { { "wrap", lids[(i + 2) % 4] } });
            }
        }

        // ---------------- 3 hot-water urn, stainless, at the door end of the counter top
        {
            var ur = Group("Boiler", cn);
            float bx = BackX + .20f, bz = Z1 - .17f;
            Inst("Urn", "Urn_Model", ur, new Vector3(bx, H, bz));
        }

        // ---------------- 10 small things on the counter top behind the case: paper cup stack, chopstick holder, change box
        {
            var sm = Group("Counter_Small_Items", cn);
            float sx = BackX + .08f;
            Inst("PaperCups", "Paper_Cups", sm, new Vector3(sx, H, Z0 + .34f));
            Inst("ChopstickHolder", "Chopstick_Holder", sm, new Vector3(sx, H, Z0 + .54f));
            Inst("ChangeBox", "Change_Box", sm, new Vector3(sx, H, Z0 + .76f));
            // 8 the "today's special" note stuck on the counter front, blank-price, swappable text
            var note = Group("Note_TodaySpecial", cn);
            Prim(PrimitiveType.Quad, "Note_Paper", note, new Vector3(FrontX + .0125f, .85f, Z0 + .95f), new Vector3(.15f, .10f, 1f), paper, Quaternion.Euler(0, -90, 5), false);
            Label(note, "今日特供", new Vector3(FrontX + .0135f, .875f, Z0 + .95f), Quaternion.Euler(0, -90, 5), .0085f, new Color(.45f, .05f, .03f));
            Label(note, "松桥年糕", new Vector3(FrontX + .0135f, .835f, Z0 + .95f), Quaternion.Euler(0, -90, 5), .0115f, new Color(.08f, .06f, .05f));
            Box("Note_Tape_L", note, new Vector3(FrontX + .014f, .902f, Z0 + .885f), new Vector3(.002f, .012f, .035f), M("Tape", new Color(.8f, .72f, .5f, .6f), .3f), Quaternion.Euler(30, 0, 0), false);
            Box("Note_Tape_R", note, new Vector3(FrontX + .014f, .902f, Z0 + 1.015f), new Vector3(.002f, .012f, .035f), M("Tape", new Color(.8f, .72f, .5f, .6f), .3f), Quaternion.Euler(-30, 0, 0), false);
        }

        // ---------------- 4 small fridge at the counter's south end, glass door to the aisle
        {
            var fr = Group("Fridge", root);
            float fx = WallX + .25f, fz = 38.92f;   // 0.5 x 0.5 plan, front at x = wall + 0.5
            Inst("Fridge", "Fridge_Model", fr, new Vector3(fx, 0f, fz));
            for (int i = 0; i < 7; i++)
            {
                int lvl = i < 4 ? 0 : 1; int k = i < 4 ? i : i - 4; float zz = fz - .15f + k * .1f; float yy = lvl == 0 ? .384f : .604f;
                Inst("Bottle", "Bottle_" + i, fr, new Vector3(fx + .1f, yy, zz), Quaternion.Euler(0, i * 50, 0), new Dictionary<string, Material> { { "bottle", i % 2 == 0 ? bottleG : bottleA } });
            }
        }

        {   // optional souvenirs on the fridge top: spinner postcard rack + ticket-bookmark box
            var sv = Group("Souvenirs", root); float fx = WallX + .25f, fz = 38.92f, ty = .87f;
            Inst("Souvenirs", "Souvenirs_Model", sv, new Vector3(fx - .05f, ty, fz - .12f));
        }
        // the lobby's own ceiling lights / strips / downlights are cut off at the last seat row: the stall is lit by its two frosted pendants only
        foreach (var t in car2.GetComponentsInChildren<Transform>(true))
        {
            if (t.position.z < 38.8f || t.position.z > 40.6f || t.IsChildOf(root)) continue;
            string n = t.name;
            if (n.StartsWith("Vestibule_Downlight_") || n.StartsWith("Vestibule_Strip_") || n.StartsWith("Vestibule_Light_") || n == "Passage_Light" || n == "Vestibule_Fill_Light" || n.StartsWith("Cab_Local_Bounce") || n.StartsWith("Floor_Reflected")) t.gameObject.SetActive(false);
        }
        // ---------------- 5 back wall: two wooden shelves with tea tins, snack jars, cups
        {
            var sh = Group("Back_Shelves", root);
            float shz = (Z0 + Z1) * .5f, sx = WallX + .115f;
            Inst("Shelves", "Shelves_Model", sh, new Vector3(WallX, 0f, shz));
            var tinMats = new[] { "Tin_Red", "Tin_Green", "Tin_Gold", "Tin_Green" };
            for (int i = 0; i < 4; i++) Inst("TeaTin", "Tea_Tin_" + i, sh, new Vector3(sx, 1.74f + .0125f, shz - .4f + i * .105f), null, new Dictionary<string, Material> { { "tin", mats[tinMats[i]] } });
            for (int i = 0; i < 3; i++) Inst("SnackJar", "Snack_Jar_" + i, sh, new Vector3(sx, 1.74f + .0125f, shz + .08f + i * .13f), Quaternion.Euler(0, i * 40, 0));
            for (int i = 0; i < 6; i++) Inst("TeaCup", "Cup_" + i, sh, new Vector3(sx + ((i % 2) - .5f) * .06f, 1.38f + .0125f, shz - .4f + i * .15f), Quaternion.Euler(0, 20 + i * 47, 0));
        }

        // ---------------- 6 two frosted warm pendants (3800 K) hung over the counter, joined to the rear saloon circuit
        var fixtures = new List<CabInteriorLighting.Fixture>();
        {
            var pg = Group("Pendants", root); int idx = 0;
            foreach (float pz in new[] { Z0 + .12f, Z1 - .16f })   // either side of the hanging sign, so the globes never cut through its board
            {
                float px = BackX + .22f, gy = 1.825f;   // rosette ends flush with the toilet-module ceiling (y 2.127)
                var g = Group("Pendant_" + idx, pg);
                var gm = Inst("Pendant", "Pendant_Model", g, new Vector3(px, gy, pz));
                var glob = gm.transform.Find("Pendant_Glass__pendant_glass").gameObject;
                var lo = new GameObject("Pendant_Light_" + idx); lo.layer = 30; lo.transform.SetParent(g, false); lo.transform.position = new Vector3(px, gy - .02f, pz);
                lo.transform.rotation = Quaternion.Euler(90, 0, 0); var l = lo.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 125f; l.innerSpotAngle = 70f; l.range = 2.0f; l.intensity = .5f; CabLightPalette.Apply(l); l.shadows = LightShadows.None; l.cullingMask = ~0;   // downward cone: lights the counter top, spills less on the back wall
                var f = new CabInteriorLighting.Fixture { light = l, diffuser = glob.GetComponent<Renderer>(), circuit = InteriorLightCircuit.PassengerRear, intensity = .5f, car = 2, extraGain = 1.0f };
                fixtures.Add(f); idx++;
            }
        }
        {   // lamp plan for the tea corner (every lamp is its own Blender model, all on the rear-saloon circuit, 3800 K):
            // 1) two frosted pendants over the counter (above) = key light; 2) under-shelf light bar washing the back shelves and cups;
            // 3) slim bar inside the display case roof so the bento read; 4) small wall sconce over the mouse corner on the rack side (3100 K, dim)
            var lg = Group("Corner_Lamps", root);
            float shz = (Z0 + Z1) * .5f;
            var sl = Inst("ShelfLamp", "Shelf_Lamp", lg, new Vector3(WallX + .18f, 1.7125f, shz));
            var slLights = new[] { shz - .28f, shz + .28f };
            foreach (float lz in slLights)
            {
                var lo = new GameObject("Shelf_Lamp_Light"); lo.layer = 30; lo.transform.SetParent(sl.transform, true); lo.transform.position = new Vector3(WallX + .20f, 1.68f, lz);
                var l = lo.AddComponent<Light>(); l.type = LightType.Point; l.range = .9f; l.intensity = .07f; CabLightPalette.Apply(l); l.shadows = LightShadows.None; l.cullingMask = ~0;
                fixtures.Add(new CabInteriorLighting.Fixture { light = l, diffuser = sl.transform.Find("ShelfLamp_Diffuser__lamp_glow").GetComponent<Renderer>(), circuit = InteriorLightCircuit.PassengerRear, intensity = .07f, car = 2 });
            }
            float ccz = Z0 + .06f + .35f, ccx = FrontX - .185f;
            var cl2 = Inst("CaseLamp", "Case_Lamp", lg, new Vector3(ccx, H + .283f, ccz));
            {
                var lo = new GameObject("Case_Lamp_Light"); lo.layer = 30; lo.transform.SetParent(cl2.transform, true); lo.transform.position = new Vector3(ccx, H + .265f, ccz);
                var l = lo.AddComponent<Light>(); l.type = LightType.Point; l.range = .7f; l.intensity = .06f; CabLightPalette.Apply(l); l.shadows = LightShadows.None; l.cullingMask = ~0;
                fixtures.Add(new CabInteriorLighting.Fixture { light = l, diffuser = cl2.transform.Find("CaseLamp_Diffuser__lamp_glow").GetComponent<Renderer>(), circuit = InteriorLightCircuit.PassengerRear, intensity = .06f, car = 2 });
            }
            var sc2 = Inst("Sconce", "Mouse_Corner_Sconce", lg, new Vector3(1.37f, 1.0f, 39.3f), Quaternion.Euler(0, 180, 0));
            {
                var lo = new GameObject("Mouse_Corner_Lamp"); lo.layer = 30; lo.transform.SetParent(sc2.transform, true); lo.transform.position = new Vector3(1.17f, 1.05f, 39.3f);
                var l = lo.AddComponent<Light>(); l.type = LightType.Point; l.range = 1.2f; l.intensity = .12f; CabLightPalette.Apply(l, 3100f); l.shadows = LightShadows.None; l.cullingMask = ~0;
                fixtures.Add(new CabInteriorLighting.Fixture { light = l, diffuser = sc2.transform.Find("Sconce_Shell__lamp_glow").GetComponent<Renderer>(), circuit = InteriorLightCircuit.PassengerRear, intensity = .12f, car = 2 });
            }
        }
        // ---------------- 7 hanging wooden sign
        {
            var sg = Group("Sign_Hanging", root); float sx = BackX + .22f, sz = (Z0 + Z1) * .5f - .02f, sy = 1.757f;
            Inst("Sign", "Sign_Model", sg, new Vector3(sx, sy, sz));
            Label(sg, "茶水 · 便当", new Vector3(sx + .0165f, sy, sz), Quaternion.Euler(0, -90, 0), .040f, new Color(.08f, .045f, .02f));
            Label(sg, "茶水 · 便当", new Vector3(sx - .0165f, sy, sz), Quaternion.Euler(0, 90, 0), .040f, new Color(.08f, .045f, .02f));
        }

        // ---------------- 9 end luggage rack on the +x wall (open crossbars + guard bar), number plate left blank; 12 mouse nest + running wheel underneath
        {
            var rk = Group("Luggage_Rack_End", root);
            float x0 = 1.37f - .45f, x1 = 1.37f, rz0 = 38.78f, rz1 = rz0 + 1.5f, rzc = (rz0 + rz1) * .5f, shelfY = .55f;
            Inst("LuggageRack", "Rack_Model", rk, new Vector3((x0 + x1) * .5f, 0f, rzc));
            // nest under the rack (Blender model: woven twig bowl, straw, lining, cloth strips), kept low in the far corner so luggage space is untouched
            float nx = x1 - .17f, nz = rz0 + .20f;
            MouseNestBuild.Spawn(rk, new Vector3(nx, 0f, nz), -105f);
            // running wheel: spoked rim with rungs on an A-frame stand (Blender model)
            float wx = x0 + .25f, wz = rz0 + .85f;
            Inst("RunningWheel", "Mouse_Running_Wheel", rk, new Vector3(wx, 0f, wz));
            ArchHole("Mouse_Hole_Rack", rk, new Vector3(x1 - .004f, 0f, rz1 - .45f), Quaternion.Euler(0, 90, 0), .16f, .16f, woodMid, darkHole, mat);
            Flags(rk, new Vector3(x1 - .30f, 0f, rz1 - .45f), Quaternion.Euler(0, 90, 0), steelDark, clothRed, clothGreen, false);
            // the corner read as a black hole on the dark floor: a straw floor mat and a warm strip under the shelf
            var weave = Grain("Mouse_Mat_Straw", new Color(.42f, .31f, .17f), new Color(.60f, .47f, .27f), 256, 256, 2.5f);
            var matStraw = M("Mouse_Corner_Mat", Color.white, .04f, 0f, weave);
            var edge = M("Mouse_Corner_Mat_Edge", new Color(.46f, .24f, .16f), .04f);
            float mx = x0 - .02f, mw = x1 - .02f - mx;
            Box("Corner_Mat", rk, new Vector3(mx + mw * .5f, .004f, rzc), new Vector3(mw, .008f, rz1 - rz0 - .04f), matStraw);
            foreach (float ez in new[] { rz0 + .035f, rz1 - .035f }) Box("Corner_Mat_Band", rk, new Vector3(mx + mw * .5f, .0085f, ez), new Vector3(mw, .003f, .03f), edge, null, false);
            Box("Corner_Mat_Band_Aisle", rk, new Vector3(mx + .015f, .0085f, rzc), new Vector3(.03f, .003f, rz1 - rz0 - .04f), edge, null, false);
            var strip = Box("Under_Shelf_Strip", rk, new Vector3(x1 - .035f, shelfY - .035f, rzc), new Vector3(.025f, .018f, rz1 - rz0 - .14f), KeyMat("lamp_glow"), null, false);
            int li = 0;
            foreach (float lz in new[] { rzc - .42f, rzc + .42f })
            {
                var lo = new GameObject("Under_Shelf_Light_" + li++); lo.layer = 30; lo.transform.SetParent(rk, false); lo.transform.position = new Vector3(x1 - .27f, shelfY - .09f, lz);
                var l = lo.AddComponent<Light>(); l.type = LightType.Point; l.range = .85f; l.intensity = .035f; CabLightPalette.Apply(l, 3500f); l.shadows = LightShadows.None; l.cullingMask = ~0;
                fixtures.Add(new CabInteriorLighting.Fixture { light = l, diffuser = strip.GetComponent<Renderer>(), circuit = InteriorLightCircuit.PassengerRear, intensity = .035f, car = 2 });
            }
        }
        // ---------------- 12 gangway-door threshold mouse holes at ground level (car 2 rear, car 2 front, car 1 rear)
        {
            var dg = Group("Mouse_Holes_Thresholds", root);
            var woodMid2 = M("Counter_Frame", new Color(.78f, .6f, .4f), .1f, 0f, woodTex);
            ArchHole("Mouse_Hole_Car2_Rear", dg, new Vector3(-.42f, 0f, 40.445f), Quaternion.identity, .16f, .16f, woodMid2, darkHole, mat);
            ArchHole("Mouse_Hole_Car2_Front", dg, new Vector3(-.62f, 0f, 20.15f), Quaternion.Euler(0, 180, 0), .16f, .16f, woodMid2, darkHole, mat);
            ArchHole("Mouse_Hole_Car1_Rear", dg, new Vector3(-.62f, 0f, 19.14f), Quaternion.identity, .16f, .16f, woodMid2, darkHole, mat);
        }

        // join the pendants to the rear-saloon circuit of the interior lighting (car id 2)
        var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        lighting.PruneDestroyedFixtures(); lighting.AddFixtures(fixtures.ToArray()); EditorUtility.SetDirty(lighting);
        // a diffuse-fill receiver set so the wood reads at night like the rest of the saloon
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>();
        if (fill != null && false) { var rc = new List<Renderer>(); foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.GetComponent<TextMesh>() == null && r.name != "Case_Glass_Front") rc.Add(r); fill.AddReceivers(rc.ToArray()); EditorUtility.SetDirty(fill); }
    }
}

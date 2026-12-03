using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Swaps the box-built saloon seats for the Blender seat pair (SeatPair.fbx) and the flat ceiling slabs for the Blender barrel vault
// (SaloonVault.fbx). Re-runnable: it deletes what it placed before. Called from AtoSaloonRelight.Apply.
public static class AtoSaloonCarpentry
{
    const string SeatsMarker = "Saloon_Seats_v2";
    static readonly HashSet<string> OldSeatParts = new HashSet<string>
    {
        "Passenger_Seat_Crossbeam","Passenger_Seat_Leg","Passenger_Seat_Foot","Seat_Anchor_Bolt","Passenger_Seat_Pan","Passenger_Seat_Cushion",
        "Passenger_Seat_Back","Passenger_Back_Cushion","Passenger_Headrest","Passenger_Closed_Tray","Passenger_Tray_Latch","Tray_Hinge",
        "Seat_Back_Support","Passenger_Arm_Support","Passenger_Armrest","Seatback_Grab_Top","Seatback_Grab_Anchor"
    };

    // The vault lining is only grazed by the beams, so a lit material read flat grey between the strips; like the luggage-rack linings it is an unlit cream.
    // flat unlit tone of the same cream as the vault: lets the rack cavity read as a box (ceiling lightest, back wall mid, floor darkest) without going grey
    static Material CreamTone(string name, float k)
    {
        string p = "Assets/Resources/Cab/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", new Color(.93f * k, .87f * k, .73f * k)); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m;
    }
    static Material SeatPlateMat(string texPath)
    {
        string mp = "Assets/Resources/Cab/SeatPlates/" + System.IO.Path.GetFileNameWithoutExtension(texPath) + ".mat";
        System.IO.Directory.CreateDirectory("Assets/Resources/Cab/SeatPlates");
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, mp); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath)); m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", .5f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; EditorUtility.SetDirty(m); return m;
    }
    static Material GreenGlow()
    {   // fluorescent green edge line: unlit and saturated so it stays vivid in the dark and in daylight alike
        string p = "Assets/Resources/Cab/Passenger_Fin_Glow_Unlit.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", new Color(.10f, .55f, .24f)); EditorUtility.SetDirty(m); return m;
    }
    static Material FinMat()
    {   // warm cream a little deeper than the arch centre, close to the arch shade where the fins stand
        string p = "Assets/Resources/Cab/Passenger_Bin_Fin.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", new Color(.99f, .94f, .82f)); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m;
    }
    static Material VaultUnlit()
    {
        const string p = "Assets/Resources/Cab/Passenger_Vault_Liner_Unlit.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        {   // the cream is graded across the arch itself (UV u = 0..1 over the arc): full at the middle, a warm deeper shade over the luggage racks and toward the walls. No extra layer.
            const string tp = "Assets/Art/Materials/Detail/ends/vault_grade.png";
            var tex = new Texture2D(256, 2, TextureFormat.RGBA32, false);
            for (int i = 0; i < 256; i++)
            {
                float x = Mathf.Abs(1.40f * Mathf.Sin(Mathf.PI * (i / 255f - .5f))); float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1.36f, x));
                var c = Color.Lerp(new Color(.93f, .87f, .73f), new Color(.66f, .52f, .34f), t * .85f);
                for (int y = 0; y < 2; y++) tex.SetPixel(i, y, c);
            }
            System.IO.File.WriteAllBytes(tp, tex.EncodeToPNG()); AssetDatabase.ImportAsset(tp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp); if (ti != null && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); m.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(m); return m;
        }
    }

    static Material Project(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + name + ".mat");

    static Material Make(string name, Color color, float smooth, float metal = 0)
    {
        var m = Project(name);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, "Assets/Resources/Cab/" + name + ".mat"); }
        m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); EditorUtility.SetDirty(m);
        return m;
    }

    static void Retarget(GameObject go, Dictionary<string, Material> map)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = 30;
            t.name = Regex.Replace(t.name, @"__\d+$", "");
        }
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
                if (ms[i] != null && map.TryGetValue(ms[i].name, out var m)) ms[i] = m; else Debug.LogWarning("CARPENTRY unmapped material " + (ms[i] != null ? ms[i].name : "null") + " on " + r.name);
            r.sharedMaterials = ms;
        }
    }

    // Printed tray advert (fictional in-world brands). Mirrored instances flip the texture back so the text reads correctly.
    static Material AdMaterial(string tex, string matName, bool mirrored)
    {
        var m = Make(matName + (mirrored ? "_M" : ""), Color.white, .25f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Materials/Detail/ads/" + tex + ".png"));
        m.SetTextureScale("_BaseMap", new Vector2(mirrored ? -1 : 1, 1)); m.SetTextureOffset("_BaseMap", new Vector2(mirrored ? 1 : 0, 0));
        EditorUtility.SetDirty(m); return m;
    }

    public static void ReplaceSeats()
    {
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/SeatPair.fbx");
        if (interior == null || prefab == null) { Debug.LogError("CARPENTRY seats: missing interior or SeatPair.fbx"); return; }
        var map = new Dictionary<string, Material>
        {
            ["Seat_Fabric"] = Project("Passenger_Woven_Teal"), ["Seat_Headrest"] = Project("Passenger_Headrest_Cover"),
            ["Seat_Shell"] = Project("Passenger_Seat_Enamel"), ["Seat_Steel"] = Project("Passenger_Satin_Steel"), ["Seat_Bracket"] = Make("Passenger_Bracket_Black", new Color(.035f, .036f, .04f), .38f, .3f), ["Seat_Wood"] = Project("Passenger_Armrest_HPL"),
            ["Tray_Body"] = Make("Passenger_Tray_Body", new Color(.50f, .49f, .44f), .30f), ["Tray_Label"] = Make("Passenger_Tray_Label", new Color(.72f, .71f, .66f), .22f),
            ["Tray_Net"] = Make("Passenger_Tray_Net", new Color(.05f, .05f, .05f), .2f),
            ["Tray_Info"] = Make("Passenger_Tray_Info", Color.white, .3f), ["Tray_Brand"] = Make("Passenger_Tray_Brand", Color.white, .3f), ["Seat_Sticker"] = Make("Passenger_Seat_Sticker", Color.white, .3f),
            ["Head_Print"] = Make("Passenger_Head_Print", Color.white, .1f), ["Mag_A"] = Make("Passenger_Mag_A", Color.white, .35f), ["Mag_B"] = Make("Passenger_Mag_B", Color.white, .35f),
        };
        var parent = interior.transform;
        var old = parent.Find(SeatsMarker); if (old != null) Object.DestroyImmediate(old.gameObject);
        var doomed = new List<GameObject>();
        foreach (Transform c in parent) if (OldSeatParts.Contains(c.name)) doomed.Add(c.gameObject);
        foreach (var d in doomed) Object.DestroyImmediate(d);
        var group = new GameObject(SeatsMarker).transform; group.SetParent(parent, false); group.gameObject.layer = 30;
        bool logged = false;
        foreach (int side in new[] { -1, 1 })
            for (int row = 0; row < 12; row++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                go.name = "Seat_Pair_" + (side > 0 ? "R" : "L") + row;
                go.transform.localPosition = new Vector3(0, 0, 2.85f + row * 1.1f); go.transform.localScale = new Vector3(-side, 1, 1);   // the FBX import mirrors x
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);   // children must be re-parentable
                {   // swivel units: each seat (its own index suffix) turns about its pedestal; the base stays fixed. Must run before Retarget strips the suffixes.
                    var sw = new Transform[2]; float[] swx = { .60f, 1.075f };   // pivot x is negated below: the FBX frame is x-mirrored
                    for (int si = 0; si < 2; si++) { var g = new GameObject("Seat_Swivel"); g.layer = 30; g.transform.SetParent(go.transform, false); g.transform.localPosition = new Vector3(-swx[si], 0f, 0f); g.AddComponent<RailwayRenaissance.Cab.RotatingSeat>(); sw[si] = g.transform; }
                    foreach (var t in new List<Transform>(go.GetComponentsInChildren<Transform>(true)))
                    {
                        if (t.parent != go.transform) continue;
                        var mm = Regex.Match(t.name, @"^(.*)__(\d+)$"); if (!mm.Success) continue;
                        string nm = mm.Groups[1].Value; int ix = int.Parse(mm.Groups[2].Value);
                        if (nm == "Passenger_Seat_Base") continue;
                        int si = nm == "Passenger_Armrest" ? (ix == 2 ? 1 : 0) : ix;
                        t.SetParent(sw[si], true);
                    }
                }
                Retarget(go, map);
                {   // Invisible trigger box around the pair: lets the hologram cards know a seat is in the way (and keeps the player controller free to walk).
                    Bounds sb = default; bool sany = false;
                    foreach (var rr in go.GetComponentsInChildren<Renderer>()) { if (!sany) { sb = rr.bounds; sany = true; } else sb.Encapsulate(rr.bounds); }
                    var occ = new GameObject("Seat_Occluder"); occ.layer = 30; occ.transform.SetParent(go.transform, true); occ.transform.position = sb.center; occ.transform.rotation = Quaternion.identity;
                    var bc = occ.AddComponent<BoxCollider>(); bc.isTrigger = true;
                    var ls = go.transform.lossyScale; bc.size = new Vector3(sb.size.x / Mathf.Abs(ls.x), sb.size.y / Mathf.Abs(ls.y), sb.size.z / Mathf.Abs(ls.z));
                }
                int trayIndex = 0;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r.name != "Passenger_Closed_Tray" && r.name != "Passenger_Headrest_Print") continue;
                    var ms = r.sharedMaterials;
                    for (int m = 0; m < ms.Length; m++)
                    {
                        int k = (row * 2 + trayIndex) * 3 + (side > 0 ? 1 : 0) + row; bool mir = side > 0;
                        if (ms[m] == map["Tray_Label"]) ms[m] = AdMaterial("tray_ad_" + (k % 8), "Passenger_Tray_Ad_" + (k % 8), mir);
                        else if (ms[m] == map["Tray_Info"]) ms[m] = AdMaterial("seat_info", "Passenger_Tray_Info", mir);
                        else if (ms[m] == map["Tray_Brand"]) ms[m] = AdMaterial("seat_brand_" + (k % 4), "Passenger_Tray_Brand_" + (k % 4), mir);
                        else if (ms[m] == map["Head_Print"]) ms[m] = AdMaterial("headcloth", "Passenger_Head_Print", mir);
                        else if (ms[m] == map["Mag_A"]) ms[m] = AdMaterial("mag_a_" + (k % 3), "Passenger_Mag_A_" + (k % 3), mir);
                        else if (ms[m] == map["Mag_B"]) ms[m] = AdMaterial("mag_b_" + ((k / 2) % 3), "Passenger_Mag_B_" + ((k / 2) % 3), mir);
                        else if (ms[m] == map["Seat_Sticker"]) ms[m] = AdMaterial("seat_sticker_" + ((k / 2) % 4), "Passenger_Seat_Sticker_" + ((k / 2) % 4), mir);
                    }
                    r.sharedMaterials = ms; trayIndex++;
                }
                if (!logged)
                {
                    logged = true;
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                        if (r.name == "Passenger_Closed_Tray" || r.name == "Passenger_Seat_Cushion" || r.name == "Passenger_Armrest")
                            Debug.Log("CARPENTRY check side=" + side + " " + r.name + " center=" + (r.bounds.center - parent.position) + " size=" + r.bounds.size);
                }
            }
        Debug.Log("CARPENTRY seats placed: removed " + doomed.Count + " old parts");
    }

    // Passenger-information display with an exit pictogram above each saloon end door; self-lit so it reads at night.
    public static void ReplaceEndFittings()
    {
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        if (interior == null) return;
        var old = interior.transform.Find("Saloon_End_Fittings_v1"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Saloon_End_Fittings_v1").transform; group.SetParent(interior.transform, false); group.gameObject.layer = 30;
        var screen = Make("Passenger_Info_Display", new Color(.02f, .02f, .025f), .6f);
        screen.SetTexture("_EmissionMap", null); screen.SetColor("_EmissionColor", Color.black); EditorUtility.SetDirty(screen);   // the old material carried a baked "WUFENG / Next stop" emission texture that ghosted behind the live text
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
        var housing = Project("Passenger_Satin_Steel");
        // Dynamic-font atlas: request every glyph the board will ever show at its one size, so a later atlas rebuild cannot leave stale glyphs overlapping (ghost text).
        if (font != null) font.RequestCharactersInTexture("下一站 Next Stop距离Dist.车速Speed雾峰分水岭茶山出口EXIT0123456789.kmh/ mWufengFenshuilingChashan", 100, FontStyle.Normal);
        foreach (var (z, dir) in new[] { (2.03f, 1f), (15.66f, -1f) })
        {
            var root = new GameObject("Info_Display").transform; root.SetParent(group, false);
            root.localPosition = new Vector3(0, 2.15f, z); root.localRotation = dir > 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = "Housing"; box.transform.SetParent(root, false);
            box.transform.localScale = new Vector3(1.0f, .21f, .05f); box.GetComponent<Renderer>().sharedMaterial = housing; Object.DestroyImmediate(box.GetComponent<Collider>());
            // two hanger rods up into the vault with a small clamp collar on the housing top: the board no longer floats
            foreach (float hx in new[] { -.38f, .38f })
            {
                var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rod.name = "Hanger_Rod"; rod.layer = 30; rod.transform.SetParent(root, false);
                rod.transform.localPosition = new Vector3(hx, .105f + .16f, .0f); rod.transform.localScale = new Vector3(.022f, .16f, .022f);
                rod.GetComponent<Renderer>().sharedMaterial = housing; rod.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(rod.GetComponent<Collider>());
                var col = GameObject.CreatePrimitive(PrimitiveType.Cube); col.name = "Hanger_Collar"; col.layer = 30; col.transform.SetParent(root, false);
                col.transform.localPosition = new Vector3(hx, .105f + .012f, 0f); col.transform.localScale = new Vector3(.07f, .024f, .05f);
                col.GetComponent<Renderer>().sharedMaterial = housing; col.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(col.GetComponent<Collider>());
            }
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name = "Screen"; quad.transform.SetParent(root, false);
            quad.transform.localPosition = new Vector3(0, 0, -.0255f); quad.transform.localScale = new Vector3(.95f, .18f, 1);
            quad.GetComponent<Renderer>().sharedMaterial = screen; Object.DestroyImmediate(quad.GetComponent<Collider>()); quad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // High-resolution glyphs (fontSize 160, sized through characterSize) so the text stays sharp at close range; z steps keep layers from fighting.
            TextMesh T(string n, string text, float x, float y, float h, Color c, TextAnchor anchor)
            {
                var o = new GameObject(n); o.transform.SetParent(root, false); o.transform.localPosition = new Vector3(x, y, -.0275f);
                var tm = o.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.fontSize = 100; tm.characterSize = h / 10f; tm.anchor = anchor; tm.color = c;
                o.GetComponent<MeshRenderer>().sharedMaterial = font.material; o.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return tm;
            }
            GameObject Panel(string n, Vector3 pos, Vector3 sc, Material m)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube); p.name = n; p.transform.SetParent(root, false); p.transform.localPosition = pos; p.transform.localScale = sc;
                p.GetComponent<Renderer>().sharedMaterial = m; p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(p.GetComponent<Collider>()); return p;
            }
            var amber = new Color(1f, .74f, .28f); var dim = new Color(.9f, .6f, .25f);
            var amberLine = Make("Passenger_Info_Amber", new Color(.5f, .32f, .1f), .2f); amberLine.EnableKeyword("_EMISSION"); amberLine.SetColor("_EmissionColor", new Color(1.2f, .75f, .25f));
            var exitPanel = Make("Passenger_Info_Exit", new Color(.1f, .55f, .28f), .2f); exitPanel.EnableKeyword("_EMISSION"); exitPanel.SetColor("_EmissionColor", new Color(.12f, 1.1f, .45f));
            // Three zones that cannot overlap: station block (x -.45..-.02), distance / speed block (x .03...28), exit panel (x .30...47). Each text is also fitted to its zone at run time.
            Panel("Rule_Top", new Vector3(-.235f, .050f, -.0262f), new Vector3(.43f, .003f, .002f), amberLine);   // thin amber rule under the header, like real passenger-information boards
            Panel("Divider", new Vector3(.0f, 0f, -.0262f), new Vector3(.003f, .14f, .002f), amberLine);
            Panel("Exit_Panel", new Vector3(.385f, 0f, -.0262f), new Vector3(.17f, .14f, .002f), exitPanel);
            var white = new Color(.95f, .9f, .75f); var dark = new Color(.02f, .1f, .05f);
            var lNext = T("Label", "", -.45f, .069f, .024f, dim, TextAnchor.MiddleLeft);
            var stCn = T("StationCn", "", -.45f, -.002f, .072f, amber, TextAnchor.MiddleLeft);
            var stEn = T("StationEn", "", -.45f, -.064f, .034f, white, TextAnchor.MiddleLeft);
            var lDist = T("LabelDistance", "", .03f, .070f, .020f, dim, TextAnchor.MiddleLeft);
            var dist = T("Distance", "", .03f, .036f, .044f, amber, TextAnchor.MiddleLeft);
            var lSpd = T("LabelSpeed", "", .03f, -.010f, .020f, dim, TextAnchor.MiddleLeft);
            var spd = T("Speed", "", .03f, -.050f, .042f, white, TextAnchor.MiddleLeft);
            var exCn = T("Exit", "", .385f, .020f, .06f, dark, TextAnchor.MiddleCenter);
            var exEn = T("ExitEn", "", .385f, -.036f, .026f, dark, TextAnchor.MiddleCenter);
            var info = root.gameObject.AddComponent<RailwayRenaissance.Cab.SaloonInfoDisplay>();
            info.labelNext = lNext; info.stationCn = stCn; info.stationEn = stEn; info.labelDistance = lDist; info.distance = dist; info.labelSpeed = lSpd; info.speed = spd; info.exitCn = exCn; info.exitEn = exEn;
            info.state = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabEngineState>(); info.Refresh();
        }
        foreach (var t in group.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
    }


    public static void RebuildHolo()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        AddHoloPanels();
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        AtoLightReview.NightReview();
    }

    // Proximity hologram nodes in the aisle (walk up and the control panel unfolds).
    public static void AddHoloPanels()
    {
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        if (interior == null) return;
        var old = interior.transform.Find("Saloon_Holo_v1"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Saloon_Holo_v1").transform; group.SetParent(interior.transform, false); group.gameObject.layer = 30;
        var steel = Project("Passenger_Satin_Steel");
        var dark = Make("Passenger_Switch_Rocker", new Color(.06f, .06f, .065f), .35f);
        var led = Make("Passenger_Switch_Led", new Color(.2f, .85f, 1f), .2f);
        if (Object.FindAnyObjectByType<RailwayRenaissance.Cab.AtoHud>() == null) { var hud = new GameObject("Ato_Hud"); hud.AddComponent<RailwayRenaissance.Cab.AtoHud>(); }
        var lighting = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabInteriorLighting>();
        if (lighting != null) { lighting.SetReviewControls(false); EditorUtility.SetDirty(lighting); }   // saloon lights answer only to the wall switches
        var passage = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabPassageDoor>();
        if (passage != null)
        {
            var d = new GameObject("Holo_Action_Door"); d.transform.SetParent(group, false); d.layer = 30;
            d.transform.position = passage.transform.position + new Vector3(0, .35f, .4f);
            var da = d.AddComponent<RailwayRenaissance.Cab.HoloAction>(); da.word = "推门"; da.direction = RailwayRenaissance.Cab.HoloDirection.Right; da.range = 2.8f; da.door = passage;
        }
        foreach (var (z, dir) in new[] { (2.045f, 1f), (15.63f, -1f) })
        {
            // Physical wall switch plate beside the end door: three rockers and a status LED. This is the only place the saloon lights can be controlled.
            float sx = 0.64f;
            GameObject Cube(string n, Vector3 pos, Vector3 sc, Material m)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube); c.name = n; c.transform.SetParent(group, false);
                c.transform.localPosition = pos; c.transform.localScale = sc; c.GetComponent<Renderer>().sharedMaterial = m; Object.DestroyImmediate(c.GetComponent<Collider>()); c.layer = 30; return c;
            }
            Cube("Light_Switch_Plate", new Vector3(sx, 1.25f, z + dir * .012f), new Vector3(.095f, .17f, .02f), steel);
            for (int i = 0; i < 3; i++) Cube("Light_Switch_Rocker", new Vector3(sx, 1.205f + i * .045f, z + dir * .027f), new Vector3(.05f, .028f, .014f), dark);
            Cube("Light_Switch_Led", new Vector3(sx, 1.315f, z + dir * .024f), new Vector3(.012f, .012f, .008f), led);
            var node = new GameObject("Holo_Node_LightSwitch"); node.transform.SetParent(group, false); node.layer = 30;
            node.transform.localPosition = new Vector3(1.05f, 1.74f, z + dir * .03f);   // screen sits flat on the end wall beside the switch plate
            var panel = node.AddComponent<RailwayRenaissance.Cab.SaloonHoloPanel>(); panel.openDistance = 1.7f; panel.nodeDistance = 4.5f;
            panel.wallMounted = true; panel.wallFacing = new Vector3(0, 0, dir);
            // SOS call point: hold to call (the card is the only way to press it)
            var sos = new GameObject("Holo_Action_SOS"); sos.transform.SetParent(group, false); sos.layer = 30;
            sos.transform.localPosition = new Vector3(.64f, .98f, z + dir * .12f);
            var act = sos.AddComponent<RailwayRenaissance.Cab.HoloAction>(); act.word = "呼叫乘务"; act.holdSeconds = .8f; act.timeLimit = 6f; act.range = 1.5f;
        }
    }

    // Wall furniture a real saloon has: seat-row number plates, ceiling air grilles, end-wall extinguisher / SOS point / route map.
    public static void AddCabinDetails()
    {
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        if (interior == null) return;
        var old = interior.transform.Find("Saloon_Details_v1"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Saloon_Details_v1").transform; group.SetParent(interior.transform, false);
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
        var plateMat = Make("Passenger_Seat_Number_Plate", new Color(.95f, .94f, .90f), .3f);
        var ink = Make("Passenger_Seat_Number_Ink", new Color(.08f, .08f, .09f), .3f);
        var grilleBase = Make("Passenger_Air_Grille", new Color(.93f, .87f, .73f), .25f);
        var slat = Project("Interior_Ceiling_Liner");
        var red = Make("Passenger_Safety_Red", new Color(.62f, .08f, .07f), .45f);
        var steel = Project("Passenger_Satin_Steel");
        GameObject Cube(string n, Transform p, Vector3 pos, Vector3 sc, Material m, Quaternion? rot = null)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n; o.transform.SetParent(p, false);
            o.transform.localPosition = pos; o.transform.localScale = sc; if (rot.HasValue) o.transform.localRotation = rot.Value;
            o.GetComponent<Renderer>().sharedMaterial = m; o.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(o.GetComponent<Collider>());
            return o;
        }
        TextMesh Label(Transform p, string text, Vector3 pos, float h, Color c, Quaternion rot)
        {
            var o = new GameObject("Text"); o.transform.SetParent(p, false); o.transform.localPosition = pos; o.transform.localRotation = rot;
            var tm = o.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.fontSize = 64; tm.characterSize = h / 6.4f; tm.anchor = TextAnchor.MiddleCenter; tm.color = c;
            o.GetComponent<MeshRenderer>().sharedMaterial = font.material; o.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return tm;
        }
        // Seat-row plates on the wall header above each window pair, and a grille between them on the ceiling shoulder.
        for (int row = 0; row < 12; row++)
        {
            float z = 2.85f + row * 1.1f;
            foreach (int side in new[] { -1, 1 })
            {
                var rot = Quaternion.Euler(0, side > 0 ? 90 : -90, 0);          // plate faces the aisle
                // On the window pillar just behind this row's window (pillars sit half a window pitch from the blind centres), not on the blind.
                float pz = 2.8f + row * 1.1f + .55f;
                Cube("Row_Plate", group, new Vector3(side * 1.385f, 1.50f, pz), new Vector3(.012f, .11f, .105f), plateMat);
                Label(group, "1-" + (row + 1) + "\n" + (side > 0 ? "AB" : "CD"), new Vector3(side * 1.377f, 1.50f, pz), .034f, new Color(.08f, .08f, .09f), rot);
            }
            if (row % 2 == 1)   // ceiling air grilles (kept)
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * .95f, y = 2.08f + .30f * Mathf.Sqrt(1 - (x / 1.40f) * (x / 1.40f)) - .006f;
                    var tilt = Quaternion.Euler(0, 0, -side * 11f);
                    Cube("Air_Grille", group, new Vector3(x, y, z + .55f), new Vector3(.10f, .008f, .46f), grilleBase, tilt);
                    for (int k = 0; k < 6; k++)
                        Cube("Air_Slat", group, new Vector3(x, y - .004f, z + .55f - .18f + k * .072f), new Vector3(.085f, .003f, .02f), slat, tilt);
                }
        }
        {   // Retro patterned runner: one texture across the 0.6 m width, repeating every 0.25 m along the car (RoundedBox UVs are 4 per metre).
            const string cp = "Assets/Art/Materials/Detail/aisle_carpet.png";
            AssetDatabase.ImportAsset(cp);
            var ct = AssetDatabase.LoadAssetAtPath<Texture2D>(cp);
            var carpet = Make("Passenger_Aisle_Carpet", new Color(.42f, .38f, .38f), .08f);
            if (ct != null) { carpet.SetTexture("_BaseMap", ct); carpet.SetTextureScale("_BaseMap", new Vector2(.4167f, 1f)); carpet.SetTextureOffset("_BaseMap", new Vector2(.5f, 0f)); EditorUtility.SetDirty(carpet); }
            foreach (var rr in interior.GetComponentsInChildren<Renderer>(true)) if (rr.name == "Passenger_Aisle_Runner") rr.sharedMaterial = carpet;
        }
        // Aisle runner edging: satin steel strips on both edges and a darker inner border, so the runner ends in a trim instead of a hard cut.
        foreach (int sd in new[] { -1, 1 })
        {
            Cube("Aisle_Edge_Strip", group, new Vector3(sd * .305f, .011f, 9.0f), new Vector3(.022f, .006f, 14.10f), steel);
            Cube("Aisle_Border", group, new Vector3(sd * .27f, .0095f, 9.0f), new Vector3(.05f, .003f, 14.10f), grilleBase);
        }
        foreach (float ez in new[] { 1.95f, 16.05f }) Cube("Aisle_End_Strip", group, new Vector3(0, .011f, ez), new Vector3(.63f, .006f, .022f), steel);
        // End walls: extinguisher, SOS call point, route map board (both ends).
        foreach (var (z, dir) in new[] { (2.045f, 1f), (15.63f, -1f) })
        {
            var rot = dir > 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 1.04f;
                if (side < 0)
                {
                    // The original NF5K extinguisher FX-01/FX-02 and manual pocket stay; only the cabinet frame/legend are built here.
                    // Equipment cabinet around it: dark back panel, satin frame, red legend plate above.
                    // A real cabinet box, 0.23 m deep: red-enamel body with the bottle set back inside, a hinged glass door with handle and lock, bottle straps.
                    var glass = Make("Passenger_Cabinet_Glass", new Color(.62f, .78f, .82f, .16f), .92f);
                    glass.SetFloat("_Surface", 1); glass.SetFloat("_Blend", 0); glass.SetFloat("_ZWrite", 0); glass.SetFloat("_SrcBlend", 5); glass.SetFloat("_DstBlend", 10);
                    glass.SetOverrideTag("RenderType", "Transparent"); glass.renderQueue = 3000; glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glass.EnableKeyword("_ALPHAPREMULTIPLY_ON"); EditorUtility.SetDirty(glass);
                    var strapBlack = Make("Passenger_Cabinet_Strap", new Color(.04f, .04f, .04f), .30f);
                    const float D = .235f;   // door plane depth from the wall
                    Cube("Cabinet_Back", group, new Vector3(x, 1.08f, z + dir * .008f), new Vector3(.30f, .56f, .012f), grilleBase);
                    foreach (int fx in new[] { -1, 1 }) Cube("Cabinet_Side", group, new Vector3(x + fx * .147f, 1.08f, z + dir * .115f), new Vector3(.012f, .54f, .23f), red);
                    foreach (int fy in new[] { -1, 1 }) Cube("Cabinet_Shelf", group, new Vector3(x, 1.08f + fy * .275f, z + dir * .115f), new Vector3(.30f, .012f, .23f), red);
                    foreach (int fx in new[] { -1, 1 }) Cube("Cabinet_Frame_Side", group, new Vector3(x + fx * .155f, 1.08f, z + dir * .115f), new Vector3(.018f, .58f, .23f), steel);
                    foreach (int fy in new[] { -1, 1 }) Cube("Cabinet_Frame_Rail", group, new Vector3(x, 1.08f + fy * .29f, z + dir * .115f), new Vector3(.33f, .018f, .23f), steel);
                    // door: steel frame around a glass pane
                    foreach (int fx in new[] { -1, 1 }) Cube("Cabinet_Door_Stile", group, new Vector3(x + fx * .133f, 1.08f, z + dir * D), new Vector3(.024f, .54f, .016f), steel);
                    foreach (int fy in new[] { -1, 1 }) Cube("Cabinet_Door_Rail", group, new Vector3(x, 1.08f + fy * .258f, z + dir * D), new Vector3(.29f, .024f, .016f), steel);
                    Cube("Cabinet_Door_Glass", group, new Vector3(x, 1.08f, z + dir * (D + .002f)), new Vector3(.262f, .492f, .004f), glass);
                    foreach (float hy in new[] { .86f, 1.30f })
                    {
                        var hg = GameObject.CreatePrimitive(PrimitiveType.Cylinder); hg.name = "Cabinet_Hinge"; hg.transform.SetParent(group, false);
                        hg.transform.localPosition = new Vector3(x - .150f, hy, z + dir * (D + .004f)); hg.transform.localScale = new Vector3(.016f, .045f, .016f);
                        hg.GetComponent<Renderer>().sharedMaterial = steel; Object.DestroyImmediate(hg.GetComponent<Collider>());
                    }
                    foreach (float hy in new[] { 1.02f, 1.20f }) Cube("Cabinet_Handle_Post", group, new Vector3(x + .118f, hy, z + dir * (D + .012f)), new Vector3(.012f, .012f, .018f), steel);
                    Cube("Cabinet_Handle", group, new Vector3(x + .118f, 1.11f, z + dir * (D + .022f)), new Vector3(.014f, .21f, .014f), steel);
                    Cube("Cabinet_Lock_Plate", group, new Vector3(x + .118f, .91f, z + dir * (D + .004f)), new Vector3(.032f, .044f, .008f), steel);
                    var lk = GameObject.CreatePrimitive(PrimitiveType.Cylinder); lk.name = "Cabinet_Lock_Keyhole"; lk.transform.SetParent(group, false);
                    lk.transform.localPosition = new Vector3(x + .118f, .91f, z + dir * (D + .0095f)); lk.transform.localRotation = Quaternion.Euler(90, 0, 0); lk.transform.localScale = new Vector3(.012f, .0012f, .012f);
                    lk.GetComponent<Renderer>().sharedMaterial = strapBlack; Object.DestroyImmediate(lk.GetComponent<Collider>());
                    Cube("Cabinet_Door_Label", group, new Vector3(x, .835f, z + dir * (D + .0025f)), new Vector3(.18f, .030f, .002f), red);
                    // two retaining straps around the bottle (bottle centre is .095 m off the wall), each with a steel buckle
                    foreach (float sy in new[] { .90f, 1.03f })
                    {
                        var st = GameObject.CreatePrimitive(PrimitiveType.Cylinder); st.name = "Extinguisher_Strap"; st.transform.SetParent(group, false);
                        st.transform.localPosition = new Vector3(x, sy, z + dir * .095f); st.transform.localScale = new Vector3(.126f, .011f, .126f);
                        st.GetComponent<Renderer>().sharedMaterial = strapBlack; Object.DestroyImmediate(st.GetComponent<Collider>());
                        Cube("Extinguisher_Strap_Buckle", group, new Vector3(x, sy, z + dir * (.095f + .064f)), new Vector3(.034f, .024f, .010f), steel);
                    }
                    // legend: the extinguisher's own identification plate and bilingual nameplate go on the wall above the frame
                }
                else
                {
                    Cube("Route_Map_Frame", group, new Vector3(x, 1.45f, z + dir * .012f), new Vector3(.42f, .30f, .018f), steel);
                    Cube("Route_Map", group, new Vector3(x, 1.45f, z + dir * .0225f), new Vector3(.40f, .28f, .004f), plateMat);
                    Label(group, "雾峰 — 分水岭 — 茶山", new Vector3(x, 1.45f, z + dir * .0245f), .035f, new Color(.1f, .25f, .45f), rot);
                    // Emergency call point: red plate in a steel guard frame, round push button, LED, speaker slits, bilingual label.
                    float sy = 1.16f;
                    Cube("SOS_Frame", group, new Vector3(x, sy, z + dir * .012f), new Vector3(.17f, .24f, .018f), steel);
                    Cube("SOS_Plate", group, new Vector3(x, sy, z + dir * .0225f), new Vector3(.15f, .22f, .005f), red);
                    var sb = GameObject.CreatePrimitive(PrimitiveType.Cylinder); sb.name = "SOS_Button"; sb.transform.SetParent(group, false);
                    sb.transform.localPosition = new Vector3(x, sy + .035f, z + dir * .031f); sb.transform.localRotation = Quaternion.Euler(90, 0, 0); sb.transform.localScale = new Vector3(.075f, .006f, .075f);
                    sb.GetComponent<Renderer>().sharedMaterial = plateMat; Object.DestroyImmediate(sb.GetComponent<Collider>());
                    Cube("SOS_Led", group, new Vector3(x + .05f, sy + .095f, z + dir * .026f), new Vector3(.014f, .014f, .004f), plateMat);
                    for (int k = 0; k < 4; k++) Cube("SOS_Slit", group, new Vector3(x, sy - .055f - k * .014f, z + dir * .026f), new Vector3(.08f, .004f, .003f), grilleBase);
                    Label(group, "SOS", new Vector3(x, sy + .035f, z + dir * .0345f), .03f, new Color(.62f, .08f, .07f), rot);
                    Label(group, "紧急呼叫", new Vector3(x, sy - .115f - .0f, z + dir * .0255f), .022f, Color.white, rot);
                }
            }
        }
        foreach (var t in group.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        foreach (var t in group.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        AddSkirting(group, steel, grilleBase);
    }

    // Baked-style contact shadows: soft dark decals on the floor under every seat pair and along the wall base, so seats and walls sit on the floor
    // instead of floating (the screen-space AO is too coarse for the thin seat legs). Generated textures, no lightmap bake needed.
    static Texture2D AoTexture(string path, bool edgeOnly)
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f), v = y / (n - 1f), a;
                if (edgeOnly) a = Mathf.Pow(1f - u, 2.2f);   // darkest at the wall (u = 0), fading across the floor
                else
                {
                    float dx = Mathf.Abs(u - .5f) * 2f, dy = Mathf.Abs(v - .5f) * 2f;   // soft box: flat core, feathered edge
                    float e = Mathf.Max(dx, dy); a = 1f - Mathf.SmoothStep(.45f, 1f, e);
                }
                tex.SetPixel(x, y, new Color(0, 0, 0, a));
            }
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material AoMaterial(string name, Texture2D tex, float strength)
    {
        string mp = "Assets/Resources/Cab/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, mp); }
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(.01f, .008f, .006f, strength));
        EditorUtility.SetDirty(m); return m;
    }

    // CPU ray-traced ambient occlusion for the floor: temporary mesh colliders on everything low enough to matter, cosine-weighted hemisphere
    // rays from each floor texel, occlusion falling off with hit distance. Result is an alpha map on one decal quad (a baked AO texture).
    static void BakeFloorAO(Transform group, Transform interior)
    {
        const float x0 = -1.39f, x1 = 1.39f, z0 = 2.04f, z1 = 15.63f, texel = .02f, reach = .55f; const int rays = 64;
        int w = Mathf.CeilToInt((x1 - x0) / texel), h = Mathf.CeilToInt((z1 - z0) / texel);
        var temp = new List<GameObject>(); int cols = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(group) || r.bounds.max.y < .035f || r.bounds.min.y > reach + .1f) continue;
            var b = r.bounds; if (b.max.x < x0 - .2f || b.min.x > x1 + .2f || b.max.z < z0 - .2f || b.min.z > z1 + .2f) continue;
            if (r.sharedMaterial != null && (r.sharedMaterial.name.Contains("Glass") || r.sharedMaterial.name.StartsWith("Passenger_AO"))) continue;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var go = new GameObject("tmp_aocol"); go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale; go.layer = 0;
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(go); cols++;
        }
        Physics.SyncTransforms();
        var rng = new System.Random(7); var dirs = new Vector3[rays];
        for (int i = 0; i < rays; i++) { float u1 = (float)rng.NextDouble(), u2 = (float)rng.NextDouble(); float rr = Mathf.Sqrt(u1), th = 2 * Mathf.PI * u2; dirs[i] = new Vector3(rr * Mathf.Cos(th), Mathf.Sqrt(1 - u1), rr * Mathf.Sin(th)); }
        var occ = new float[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var o = new Vector3(x0 + (i + .5f) * texel, .03f, z0 + (j + .5f) * texel); float sum = 0;
                foreach (var d in dirs) if (Physics.Raycast(o, d, out var hit, reach, ~0, QueryTriggerInteraction.Ignore)) sum += 1f - hit.distance / reach;
                occ[j * w + i] = sum / rays;
            }
        foreach (var g in temp) Object.DestroyImmediate(g);
        var blur = new float[w * h];   // 1-texel box blur to hide ray noise
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { float s = 0; int c = 0; for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) { int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= w || jj >= h) continue; s += occ[jj * w + ii]; c++; } blur[j * w + i] = s / c; }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false); float mx = 0, mean = 0;
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { float a = Mathf.Clamp01(Mathf.Pow(blur[j * w + i] * 3.2f, .85f)); mean += a; mx = Mathf.Max(mx, a); tex.SetPixel(i, j, new Color(0, 0, 0, a)); }
        tex.Apply(); const string path = "Assets/Art/Materials/Detail/ao_floor_baked.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex); AssetDatabase.ImportAsset(path);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.SaveAndReimport(); }
        var m = AoMaterial("Passenger_AO_Baked", AssetDatabase.LoadAssetAtPath<Texture2D>(path), .92f);
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "AO_Floor_Baked"; q.transform.SetParent(group, false); q.layer = 30;
        q.transform.position = new Vector3((x0 + x1) / 2, .013f, (z0 + z1) / 2); q.transform.rotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(x1 - x0, z1 - z0, 1);
        var qr = q.GetComponent<Renderer>(); qr.sharedMaterial = m; qr.shadowCastingMode = ShadowCastingMode.Off; qr.receiveShadows = false; Object.DestroyImmediate(q.GetComponent<Collider>());
        Debug.Log("CARPENTRY baked floor AO " + w + "x" + h + " colliders=" + cols + " rays=" + rays + " mean=" + (mean / (w * h)).ToString("F3") + " max=" + mx.ToString("F2"));
    }

    public static void AddContactAO()
    {
        var interior = GameObject.Find("Passenger_Interior_Fittings"); if (interior == null) return;
        var old = interior.transform.Find("Saloon_Contact_AO_v1"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Saloon_Contact_AO_v1").transform; group.SetParent(interior.transform, false); group.gameObject.layer = 30;
        var soft = AoMaterial("Passenger_AO_Soft", AoTexture("Assets/Art/Materials/Detail/ao_soft.png", false), .8f);
        var foot = AoMaterial("Passenger_AO_Foot", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Materials/Detail/ao_soft.png"), .95f);
        var edge = AoMaterial("Passenger_AO_Edge", AoTexture("Assets/Art/Materials/Detail/ao_edge.png", true), .75f);
        GameObject Quad(string n, Vector3 pos, Vector3 scale, Material m)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Quad); o.name = n; o.transform.SetParent(group, false); o.layer = 30;
            o.transform.position = pos; o.transform.rotation = Quaternion.Euler(90, 0, 0); o.transform.localScale = scale;
            var r = o.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; Object.DestroyImmediate(o.GetComponent<Collider>()); return o;
        }
        int pairs = 0;
        BakeFloorAO(group, interior.transform);   // real ray-traced AO over the whole saloon floor (replaces the hand-drawn per-seat decals)
        var seats = interior.transform.Find("Saloon_Seats_v2");
        if (seats != null && false)
            foreach (Transform pair in seats)
            {
                Bounds b = default; bool any = false;
                foreach (var r in pair.GetComponentsInChildren<Renderer>())
                    if (r.bounds.min.y < .30f) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }   // legs, pedestals and the lower frame only
                if (!any) continue;
                Quad("AO_Seat", new Vector3(b.center.x, .015f, b.center.z), new Vector3(b.size.x + .34f, b.size.z + .34f, 1), soft); pairs++;
                foreach (var r in pair.GetComponentsInChildren<Renderer>())   // tight dark blob around every foot plate: the actual contact points
                    if (r.bounds.min.y < .04f && r.bounds.size.y < .12f && r.bounds.size.x < .5f && r.bounds.size.z < .5f)
                        Quad("AO_Foot", new Vector3(r.bounds.center.x, .016f, r.bounds.center.z), new Vector3(r.bounds.size.x + .55f, r.bounds.size.z + .55f, 1), foot);
            }
        foreach (int s in new[] { -1, 1 })
            Quad("AO_Wall_Base", new Vector3(s * (1.39f - .24f), .014f, 9.0f), new Vector3(-s * .48f, 14.0f, 1), edge);
        Debug.Log("CARPENTRY contact AO decals: seat pairs=" + pairs);
    }

    // Skirting along the saloon walls and a kick plate on each end door: the wall meets the floor with a trim and a dark contact line.
    static void AddSkirting(Transform group, Material steel, Material dark)
    {
        var skirt = Make("Passenger_Skirting", new Color(.17f, .17f, .16f), .25f);
        GameObject C(string n, Vector3 pos, Vector3 sc, Material m)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n; o.transform.SetParent(group, false); o.layer = 30;
            o.transform.localPosition = pos; o.transform.localScale = sc; o.GetComponent<Renderer>().sharedMaterial = m; o.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(o.GetComponent<Collider>()); return o;
        }
        foreach (int s in new[] { -1, 1 })
        {
            C("Skirting_Side", new Vector3(s * 1.378f, .045f, 9.0f), new Vector3(.02f, .09f, 14.0f), skirt);
            C("Skirting_Side_Cap", new Vector3(s * 1.372f, .092f, 9.0f), new Vector3(.008f, .008f, 14.0f), steel);
        }
        foreach (float ez in new[] { 2.035f, 15.64f })
        {
            float d = ez < 9 ? 1f : -1f;
            foreach (int sx in new[] { -1, 1 }) C("Skirting_End", new Vector3(sx * .90f, .045f, ez + d * .015f), new Vector3(.96f, .09f, .03f), skirt);   // not across the door opening
        }
        {   // Rear end door (blue painted slab seen through the vestibule): handle, centre seam and kick plate on its saloon-facing side.
            var oldRear = new List<GameObject>();
            foreach (var tt in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (tt.name == "Rear_Door_Handle" || tt.name == "Rear_Door_Kick" || tt.name == "Rear_Door_Seam") oldRear.Add(tt.gameObject);
            foreach (var g in oldRear) Object.DestroyImmediate(g);
            int hits = 0;
            foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (rr.sharedMaterial == null || rr.sharedMaterial.name != "Interior_NF5_Blue_Exterior") continue;
                var b = rr.bounds;
                if (b.size.x < .5f || b.size.x > 1.1f || b.size.y < .8f || b.size.z > .2f || Mathf.Abs(b.center.x) > .5f || b.center.z < 15.7f || b.center.z > 17.8f + AtoToiletModule.AddedLength) continue;
                hits++; float face = b.min.z - .004f;   // saloon side of the rear door
                GameObject D(string n, Vector3 c, Vector3 sc, Material m)
                {
                    var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n; o.transform.SetParent(group, true); o.layer = 30;
                    o.transform.position = c; o.transform.localScale = sc; o.GetComponent<Renderer>().sharedMaterial = m; o.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(o.GetComponent<Collider>()); return o;
                }
                D("Rear_Door_Kick", new Vector3(b.center.x, b.min.y + .09f, face), new Vector3(b.size.x * .94f, .16f, .008f), steel);
                D("Rear_Door_Seam", new Vector3(b.center.x, b.center.y, face), new Vector3(.008f, b.size.y * .96f, .006f), dark);
                foreach (int hx in new[] { -1, 1 }) D("Rear_Door_Handle", new Vector3(b.center.x + hx * .05f, b.center.y - .02f, face - .02f), new Vector3(.02f, .24f, .03f), steel);
            }
            Debug.Log("CARPENTRY rear door trim on " + hits + " panel(s)");
        }
        // Door kick plates and push plates (end doors at z 1.91 and the matching rear door).
        var passage = GameObject.Find("Passenger_Passage_Door_Pivot");
        if (passage != null)
        {
            var oldTrim = new List<GameObject>();
            foreach (var tt in passage.GetComponentsInChildren<Transform>(true)) if (tt.name == "Door_Kick_Plate" || tt.name == "Door_Seam") oldTrim.Add(tt.gameObject);
            foreach (var g in oldTrim) Object.DestroyImmediate(g);
            foreach (var rr in passage.GetComponentsInChildren<Renderer>(true))
            {
                if (rr.name != "Passenger_Passage_Door_Lower") continue;
                var kb = GameObject.CreatePrimitive(PrimitiveType.Cube); kb.name = "Door_Kick_Plate"; kb.transform.SetParent(rr.transform.parent, false); kb.layer = 30;
                kb.transform.position = rr.bounds.center + new Vector3(0, -rr.bounds.extents.y + .09f, 0);
                kb.transform.localRotation = Quaternion.identity;
                kb.transform.localScale = new Vector3(rr.bounds.size.x * .94f, .16f, rr.bounds.size.z + .004f);
                kb.GetComponent<Renderer>().sharedMaterial = steel; kb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(kb.GetComponent<Collider>());
                // vertical seam stripes on the leaf (dark grooves) so it reads as a panelled door, not a flat slab
                foreach (float fx in new[] { -.27f, .27f })
                {
                    var sm = GameObject.CreatePrimitive(PrimitiveType.Cube); sm.name = "Door_Seam"; sm.transform.SetParent(rr.transform.parent, false); sm.layer = 30;
                    sm.transform.position = rr.bounds.center + new Vector3(rr.bounds.size.x * fx, .08f, 0);
                    sm.transform.localRotation = Quaternion.identity; sm.transform.localScale = new Vector3(.006f, rr.bounds.size.y * .7f, rr.bounds.size.z + .004f);
                    sm.GetComponent<Renderer>().sharedMaterial = dark; sm.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(sm.GetComponent<Collider>());
                }
            }
        }
    }


    // Closed overhead luggage bins (as on the Shinkansen): a hinged front door running the whole saloon, a ventilated underside,
    // door seams every window pitch. The old open rod racks and the bags on them are switched off, not deleted.
    public static readonly List<Renderer> BinStripsFront = new List<Renderer>(), BinStripsRear = new List<Renderer>();
    public static void ReplaceLuggageRacks()
    {
        BinStripsFront.Clear(); BinStripsRear.Clear();
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        if (interior == null) return;
        foreach (var r in interior.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            if (n.StartsWith("Luggage_Rack_") || n == "Rack_Anchor_Bolt" || n == "Canvas_Travel_Bag" || n == "Bag_Retaining_Straps" || n == "Bag_Handle") r.enabled = false;
        }
        var old = interior.transform.Find("Saloon_Luggage_Bins_v1"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Saloon_Luggage_Bins_v1").transform; group.SetParent(interior.transform, false);
        var panel = Make("Passenger_Bin_Panel", new Color(.60f, .58f, .53f), .30f);
        var inner = Make("Passenger_Bin_Inner", new Color(.16f, .15f, .13f), .20f);
        var seam = Make("Passenger_Bin_Seam", new Color(.20f, .19f, .17f), .20f);
        var grille = Make("Passenger_Air_Grille", new Color(.93f, .87f, .73f), .25f);
        var steel = Project("Passenger_Satin_Steel");
        var slatMat = Project("Interior_Ceiling_Liner");
        GameObject Cube(string n, Vector3 pos, Vector3 sc, Material m, Quaternion? rot = null)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n; o.transform.SetParent(group, false);
            o.transform.localPosition = pos; o.transform.localScale = sc; if (rot.HasValue) o.transform.localRotation = rot.Value;
            o.GetComponent<Renderer>().sharedMaterial = m; o.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(o.GetComponent<Collider>());
            return o;
        }
        const float z0 = 2.25f, z1 = 15.45f, len = z1 - z0, mid = (z0 + z1) / 2;
        panel.SetFloat("_Cull", 0f); EditorUtility.SetDirty(panel);   // the arc panels are single surfaces: draw both faces
        float Roof(float x) { return 2.08f + .30f * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / 1.40f) * (x / 1.40f))) - .004f; }
        // Door profile (side +1): from the rolled lower lip straight up, then curling inward along the barrel roof so the lip edge and the roof arc are one line.
        var p0 = new Vector2(.78f, 1.86f); var p2 = new Vector2(.66f, Roof(.66f) - .022f); var p1 = new Vector2(.80f, p2.y - .115f * .24f);
        var door = new List<Vector2>();
        for (int i = 0; i <= 12; i++) { float t = i / 12f; door.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2); }
        Mesh Ribbon(string name, List<Vector2> pts, int side, float za, float zb, float off)
        {
            var vs = new List<Vector3>(); var tr = new List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                var d = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized; var nrm = new Vector2(-d.y, d.x);
                var q = pts[i] + nrm * off;
                vs.Add(new Vector3(side * q.x, q.y, za)); vs.Add(new Vector3(side * q.x, q.y, zb));
            }
            for (int i = 0; i + 1 < pts.Count; i++) { int a = i * 2; tr.AddRange(side > 0 ? new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 } : new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            var m = new Mesh { name = name }; m.SetVertices(vs); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        GameObject MeshObj(string n, Mesh m, Material mat, Transform parent)
        {
            var o = new GameObject(n); o.transform.SetParent(parent, false); o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return o;
        }
        Mesh EndCap(int side)
        {
            var poly = new List<Vector2>(door);
            for (float x = .66f; x <= 1.381f; x += .01f) poly.Add(new Vector2(x, Roof(x) + .05f));   // top edge tucked just above the vault shell: its sawtooth polyline no longer z-fights the shell where they meet
            poly.Add(new Vector2(1.38f, 1.86f));
            var c = Vector2.zero; foreach (var p in poly) c += p; c /= poly.Count;
            var vs = new List<Vector3>(); var tr = new List<int>(); vs.Add(new Vector3(side * c.x, c.y, 0));
            foreach (var p in poly) vs.Add(new Vector3(side * p.x, p.y, 0));
            for (int i = 1; i < vs.Count; i++) { int j = i % (vs.Count - 1) + 1; tr.AddRange(new[] { 0, i, j }); }
            var m = new Mesh { name = "Bin_End" }; m.SetVertices(vs); m.SetTriangles(tr, 0); m.RecalculateNormals(); return m;
        }
        // Per-bay drop-down doors (12 per side, one per window pitch), each hinged along the lower lip and opened on its own. Behind each: a lined cavity with bay dividers,
        // and in some bays a suitcase or a duffel bag, so an opened bin reads as a luggage compartment, not an empty slot.
        var liner = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Bin_Liner_Unlit.mat");   // unlit: the Lit emission keyword is not serialised in these materials, and the open roof cavity must read as warm cream, not shell-blue
        if (liner == null) { liner = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(liner, "Assets/Resources/Cab/Passenger_Bin_Liner_Unlit.mat"); }
        liner.SetColor("_BaseColor", new Color(.93f, .87f, .73f)); liner.SetFloat("_Cull", 0f); EditorUtility.SetDirty(liner);
        var bagA = Make("Bin_Bag_Suitcase", new Color(.16f, .20f, .30f), .38f); var bagB = Make("Bin_Bag_Duffel", new Color(.32f, .23f, .16f), .22f); var strapM = Make("Bin_Bag_Strap", new Color(.05f, .05f, .05f), .30f);
        var divMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Bin_Divider_Unlit.mat");   // cream like the roof lining, unlit so the boards never go grey in the dim rack
        if (divMat == null) { divMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(divMat, "Assets/Resources/Cab/Passenger_Bin_Divider_Unlit.mat"); }
        divMat.SetColor("_BaseColor", new Color(.86f, .81f, .69f)); EditorUtility.SetDirty(divMat);
        const float bay = 1.1f;
        List<Vector2> FinLead()
        {   // leading edge of the fin, from the shelf lip (.88, 1.878) to the tip under the roof arc
            var l = new List<Vector2>(); var f0 = new Vector2(.78f, 1.878f); var f2 = new Vector2(.36f, Roof(.36f) + .03f); var f1 = new Vector2(.82f, 2.22f);
            for (int i = 0; i <= 18; i++) { float t = i / 18f; l.Add((1 - t) * (1 - t) * f0 + 2 * (1 - t) * t * f1 + t * t * f2); }
            return l;
        }
        void FinTrim(int side, float dz)
        {   // steel edge band wrapped round the leading edge, plus a small tip cap: reads as a finished panel edge, not a cut sheet
            var lead = FinLead(); var part = lead.GetRange(lead.Count * 11 / 18, lead.Count - lead.Count * 11 / 18); var tm = Ribbon("Bin_Fin_Trim", part, side, -.016f, .016f, .003f);   // only the upper part of the edge glows: shorter line, nearer the tip
            var o = MeshObj("Bin_Fin_Trim", tm, GreenGlow(), group); o.transform.localPosition = new Vector3(0, 0, dz);
            var tip = lead[lead.Count - 1]; var c = Cube("Bin_Fin_Tip", new Vector3(side * tip.x, tip.y, dz), new Vector3(.010f, .010f, .028f), GreenGlow()); 
        }
        Mesh Divider(int side)
        {   // bay divider: lower edge on the shelf, front edge along the rolled door curve, top edge on the barrel roof (ear-clipped: the outline is concave)
            var poly = new List<Vector2> { new Vector2(1.372f, 1.878f), new Vector2(.78f, 1.878f) };
            {   // shark fin: convex leading edge (steel-trimmed) from the shelf lip to a sharp tip under the roof arc, concave trailing edge back down to the window wall
                var lead = FinLead(); for (int i = 1; i < lead.Count; i++) poly.Add(lead[i]);
                var tip = lead[lead.Count - 1]; var e0 = new Vector2(1.372f, Roof(1.372f) - .02f); var e1 = new Vector2(.98f, 2.12f);
                for (int i = 1; i <= 24; i++) { float t = i / 24f; poly.Add((1 - t) * (1 - t) * tip + 2 * (1 - t) * t * e1 + t * t * e0); }
            }
                        float area = 0; for (int i = 0; i < poly.Count; i++) { var u = poly[i]; var w = poly[(i + 1) % poly.Count]; area += u.x * w.y - w.x * u.y; }
            var idx = new List<int>(); for (int i = 0; i < poly.Count; i++) idx.Add(i); if (area < 0) idx.Reverse();
            var tri = new List<int>(); int guard = 0;
            while (idx.Count > 3 && guard++ < 500)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count]; Vector2 A = poly[i0], B = poly[i1], C = poly[i2];
                    if ((B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x) <= 1e-6f) continue;
                    bool inside = false; foreach (int k in idx) { if (k == i0 || k == i1 || k == i2) continue; var Pp = poly[k];
                        float d1 = (B.x - A.x) * (Pp.y - A.y) - (B.y - A.y) * (Pp.x - A.x), d2 = (C.x - B.x) * (Pp.y - B.y) - (C.y - B.y) * (Pp.x - B.x), d3 = (A.x - C.x) * (Pp.y - C.y) - (A.y - C.y) * (Pp.x - C.x);
                        if (d1 >= 0 && d2 >= 0 && d3 >= 0) { inside = true; break; } }
                    if (inside) continue; tri.Add(i0); tri.Add(i1); tri.Add(i2); idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tri.Add(idx[0]); tri.Add(idx[1]); tri.Add(idx[2]); }
            // a solid 120 mm board: two caps (z -60 / +60 mm) and a wall along every outline edge, so the front edge and the top read from the aisle
            const float th = .026f; int n = poly.Count; var vs = new List<Vector3>(); var tr2 = new List<int>();
            foreach (var q in poly) vs.Add(new Vector3(side * q.x, q.y, -th));
            foreach (var q in poly) vs.Add(new Vector3(side * q.x, q.y, th));
            bool flip = side < 0;
            for (int i = 0; i < tri.Count; i += 3)
            {
                if (!flip) { tr2.Add(tri[i]); tr2.Add(tri[i + 1]); tr2.Add(tri[i + 2]); tr2.Add(n + tri[i]); tr2.Add(n + tri[i + 2]); tr2.Add(n + tri[i + 1]); }
                else { tr2.Add(tri[i]); tr2.Add(tri[i + 2]); tr2.Add(tri[i + 1]); tr2.Add(n + tri[i]); tr2.Add(n + tri[i + 1]); tr2.Add(n + tri[i + 2]); }
            }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; tr2.Add(i); tr2.Add(j); tr2.Add(n + j); tr2.Add(i); tr2.Add(n + j); tr2.Add(n + i); }
            var m = new Mesh { name = "Bin_Divider" }; m.SetVertices(vs); m.SetTriangles(tr2, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        // Luggage shapes: rounded boxes (superellipsoid corners), cached as assets so the scene stays light.
        Mesh RB(string name, float w, float h2, float d, float r)
        {
            string path = "Assets/Models/Cab/Passenger/" + name + ".asset"; var ex = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (ex != null) return ex;
            const int n = 10; var vs = new List<Vector3>(); var tr = new List<int>(); var hv = new Vector3(w, h2, d) / 2f;
            for (int face = 0; face < 6; face++)
            {
                int ax = face / 2, sg = face % 2 == 0 ? 1 : -1; int u = (ax + 1) % 3, v2 = (ax + 2) % 3; int b0 = vs.Count;
                for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++)
                {
                    var q = Vector3.zero; q[ax] = sg; q[u] = i / (float)n * 2f - 1f; q[v2] = j / (float)n * 2f - 1f;
                    var pos = Vector3.Scale(q, hv); var inner = new Vector3(Mathf.Clamp(pos.x, -(hv.x - r), hv.x - r), Mathf.Clamp(pos.y, -(hv.y - r), hv.y - r), Mathf.Clamp(pos.z, -(hv.z - r), hv.z - r));
                    var dir = pos - inner; vs.Add(dir.sqrMagnitude < 1e-8f ? pos : inner + dir.normalized * r);
                }
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                {
                    int a0 = b0 + i * (n + 1) + j, a1 = a0 + 1, c0 = a0 + n + 1, c1 = c0 + 1;
                    bool flip = (ax == 1) ^ (sg < 0); if (flip) { tr.AddRange(new[] { a0, a1, c0, a1, c1, c0 }); } else { tr.AddRange(new[] { a0, c0, a1, a1, c0, c1 }); }
                }
            }
            var m2 = new Mesh { name = name }; m2.SetVertices(vs); m2.SetTriangles(tr, 0); m2.RecalculateNormals(); m2.RecalculateBounds(); AssetDatabase.CreateAsset(m2, path); return m2;
        }
        var bagMesh = new Mesh[] { RB("BinBag_Suitcase", .62f, .23f, .38f, .05f), RB("BinBag_Duffel", .64f, .22f, .30f, .10f), RB("BinBag_Backpack", .30f, .36f, .22f, .06f), RB("BinBag_Tote", .26f, .28f, .22f, .05f),
            RB("BinBag_Coat", .46f, .10f, .30f, .045f), RB("BinBag_SuitcaseS", .46f, .19f, .32f, .045f), null, RB("BinBag_Handle", .14f, .035f, .02f, .01f) };
        var bagMat = new Material[] { Make("Bin_Shell_Navy", new Color(.10f, .15f, .30f), .55f), Make("Bin_Shell_Silver", new Color(.62f, .64f, .66f), .55f), Make("Bin_Shell_Red", new Color(.45f, .08f, .08f), .5f), Make("Bin_Shell_Black", new Color(.07f, .07f, .08f), .5f) };
        var coatM = Make("Bin_Coat_Wool", new Color(.30f, .30f, .33f), .08f); var toteM = Make("Bin_Tote_Canvas", new Color(.70f, .62f, .45f), .1f);
        foreach (var bm in bagMat) { bm.SetFloat("_Cull", 0f); EditorUtility.SetDirty(bm); } coatM.SetFloat("_Cull", 0f); toteM.SetFloat("_Cull", 0f); EditorUtility.SetDirty(coatM); EditorUtility.SetDirty(toteM);
        GameObject Bag(string n, Mesh mesh, Material mat, Vector3 pos, float yaw)
        {
            var o = new GameObject(n); o.transform.SetParent(group, false); o.transform.localPosition = pos; o.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            o.AddComponent<MeshFilter>().sharedMesh = mesh; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return o;
        }
        var bayCentres = new List<float>();
        var hinges = new Dictionary<int, Transform[]>();
        foreach (int side in new[] { -1, 1 })
        {
            string sd = side > 0 ? "R" : "L";
            Cube("Bin_Soffit", new Vector3(side * 1.08f, 1.855f, mid), new Vector3(.60f, .02f, len), CreamTone("Passenger_Bin_Soffit_Tone", .55f));   // darker underside: the shelf reads as a deep shadowed box
            Cube("Bin_Inner_Floor", new Vector3(side * 1.08f, 1.872f, mid), new Vector3(.58f, .012f, len - .04f), CreamTone("Passenger_Bin_Floor_Tone", .62f));   // dark rubber mat on the shelf
            {   var cav = new List<Vector2>(); for (float x = .66f; x <= 1.381f; x += .06f) cav.Add(new Vector2(x, Roof(x) - .05f));   // well below the vault shell: at .02 the two surfaces z-fought as a jagged wedge
                var cm = Ribbon("Bin_Inner_Roof", cav, side, z0 + .02f, z1 - .02f, 0f); AssetDatabase.CreateAsset(cm, "Assets/Models/Cab/Passenger/Bin_Inner_Roof_" + sd + ".asset");
                 }   // cavity roof sheet dropped: the unlit vault shell above already is the cream roof, and the sheet showed as a separate lighter fin with a jagged edge
            Cube("Bin_Inner_Back", new Vector3(side * 1.372f, 2.02f, mid), new Vector3(.012f, .30f, len - .04f), CreamTone("Passenger_Bin_Back_Tone", .70f));
            Cube("Bin_Back_Recess", new Vector3(side * 1.360f, 1.99f, mid), new Vector3(.010f, .26f, len - .06f), CreamTone("Passenger_Bin_Recess_Tone", .62f));   // set-in dark back board: depth behind the bags
            Cube("Bin_Lip", new Vector3(side * .78f, 1.857f, mid), new Vector3(.03f, .03f, len), steel);
            Cube("Bin_Edge_Board", new Vector3(side * .786f, 1.910f, mid), new Vector3(.016f, .07f, len), panel);   // solid edge board that keeps bags on the shelf
            for (int rr = 0; rr < 12; rr++)   // seat plate on the rack front: row number | seat letters with zh/en (textures from tools/cab/build_rack_labels.py)
            {
                string tp = "Assets/Art/Materials/Detail/ends/rack_labels/rack_" + (side > 0 ? "AB" : "CD") + "_" + (rr + 1) + ".png";
                var lm = SeatPlateMat(tp); var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Seat_Plate"; q.transform.SetParent(group, false);
                q.transform.localPosition = new Vector3(side * .7775f, 1.910f, z0 + (rr + .5f) * 1.1f); q.transform.localRotation = Quaternion.Euler(0, side > 0 ? 90 : -90, 0); q.transform.localScale = new Vector3(.30f, .052f, 1f);
                Object.DestroyImmediate(q.GetComponent<Collider>()); var qr = q.GetComponent<Renderer>(); qr.sharedMaterial = lm; qr.shadowCastingMode = ShadowCastingMode.Off;
            }
            Cube("Bin_Edge_Cap", new Vector3(side * .786f, 1.951f, mid), new Vector3(.026f, .012f, len), steel);
            Cube("Bin_Shelf_Bracket_Line", new Vector3(side * 1.08f, 1.841f, mid), new Vector3(.60f, .008f, len), seam);
            Cube("Bin_Sill_Strip", new Vector3(side * .805f, 1.880f, mid), new Vector3(.012f, .010f, len - .04f), steel);   // steel edge strip of the shelf, where bags slide over
            {   // soft LED strip under each bin, split front/rear so it follows the same two circuits as the ceiling strips
                var stripMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Downlight.mat");
                var stripCream = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Bin_Strip_Cream.mat");
                if (stripCream == null) { stripCream = new Material(stripMat); AssetDatabase.CreateAsset(stripCream, "Assets/Resources/Cab/Passenger_Bin_Strip_Cream.mat"); }
                stripCream.EnableKeyword("_EMISSION"); stripCream.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; stripCream.SetColor("_BaseColor", new Color(.95f, .90f, .76f)); stripCream.SetColor("_EmissionColor", new Color(.95f, .90f, .76f) * 2f); EditorUtility.SetDirty(stripCream);
                float[,] seg = { { z0 + .12f, 9.3f - .05f }, { 9.3f + .05f, z1 - .12f } };
                for (int h = 0; h < 2; h++)
                {
                    float sa = seg[h, 0], sb = seg[h, 1]; var so = Cube("Bin_Light_Strip", new Vector3(side * .768f, 1.832f, (sa + sb) / 2), new Vector3(.014f, .026f, sb - sa), stripCream);   // visible LED band right under the lip, on the front face of the shelf fascia
                    (h == 0 ? BinStripsFront : BinStripsRear).Add(so.GetComponent<Renderer>());
                    // inner strip: sits in the corner between the shelf and the back board (not across the opening), washing the back board and the luggage from below
                    var io = Cube("Bin_Light_Strip", new Vector3(side * 1.352f, 1.884f, (sa + sb) / 2), new Vector3(.034f, .010f, sb - sa), stripCream);
                    (h == 0 ? BinStripsFront : BinStripsRear).Add(io.GetComponent<Renderer>());
                }
            }
            foreach (float ez in new[] { z0, z1 }) { var em = Divider(side); var eo = MeshObj("Bin_End", em, FinMat(), group); eo.transform.localPosition = new Vector3(0, 0, ez); FinTrim(side, ez); }
            {   // one divider per seat bay, plus a curved hood band above the luggage that follows the door profile, with a steel trim on its lower edge
                var dm = Divider(side);   // every divider is the same fin as the end plates
                                for (int dvi = 2; dvi < 12; dvi += 2)   // one divider per two windows: two bays share one compartment
                {   // 3 cm slab (two faces + steel front edge), one per window pitch
                    float dz = z0 + dvi * 1.1f;
                    var dvo = MeshObj("Bin_Divider", dm, FinMat(), group); dvo.transform.localPosition = new Vector3(0, 0, dz); FinTrim(side, dz);
                                    }
                var hood = new List<Vector2>(); foreach (var q in door) if (false && q.y >= 2.12f) hood.Add(q);   // hood band removed: it read as a grey lid hiding the shelf; the rack is an open shelf up to the roof cavity   // hood starts higher: the open slot above the lip must stay tall enough to read as an open shelf
                if (hood.Count > 1)
                {
                    var hm = Ribbon("Bin_Hood", hood, side, z0, z1, .014f);   // offset outward so it covers the divider front edges (they z-fought with it) AssetDatabase.CreateAsset(hm, "Assets/Models/Cab/Passenger/Bin_Hood_" + sd + ".asset");
                    MeshObj("Bin_Hood", hm, Project("Interior_Ceiling_Liner"), group);   // same cream liner as the vault: it is the roof curling down, not a grey lid
                    Cube("Bin_Hood_Trim", new Vector3(side * hood[0].x, hood[0].y, mid), new Vector3(.022f, .018f, len), steel);
                }
            }
            var arr = new Transform[12]; hinges[side] = arr;
            for (int m = 0; m < 12; m++)
            {
                float zc = z0 + (m + .5f) * bay; if (side > 0) bayCentres.Add(zc);
                var stow = new GameObject("Bin_Stow_" + sd + "_" + m); stow.transform.SetParent(group, false);
                var bagsGo = new GameObject("Bags"); bagsGo.transform.SetParent(stow.transform, false);
                var stowC = stow.AddComponent<RailwayRenaissance.Cab.SaloonBinStow>(); stowC.bags = bagsGo; arr[m] = stow.transform;
                int c0 = group.childCount;
                Cube("Bin_Vent", new Vector3(side * 1.25f, 1.842f, zc - .04f), new Vector3(.19f, .004f, .13f), grille);
                for (int k = 0; k < 4; k++) Cube("Bin_Vent_Slat", new Vector3(side * 1.25f, 1.84f, zc - .04f - .045f + k * .03f), new Vector3(.17f, .003f, .012f), slatMat);
                int vents = group.childCount - c0;
                int pat = (m * 5 + (side > 0 ? 3 : 0) + (m / 4)) % 8; bool has = pat != 4;
                int c1 = group.childCount; float bx = side * 1.10f, fy = 1.878f;
                switch (pat)
                {
                    case 0: Bag("Bin_Suitcase", bagMesh[0], bagMat[m % 4], new Vector3(bx, fy + .115f, zc), side > 0 ? 90 : -90); Bag("Bin_Suitcase_Handle", bagMesh[7], strapM, new Vector3(side * .825f, fy + .15f, zc), 90); break;
                    case 1: Bag("Bin_Duffel", bagMesh[1], bagB, new Vector3(bx, fy + .105f, zc - .22f), side > 0 ? 90 : -90); Bag("Bin_Backpack", bagMesh[2], bagMat[(m + 1) % 4], new Vector3(bx + side * .02f, fy + .17f, zc + .32f), 8); break;
                    case 2: Bag("Bin_Suitcase_S", bagMesh[5], bagMat[(m + 2) % 4], new Vector3(bx, fy + .09f, zc - .27f), side > 0 ? 90 : -90); Bag("Bin_Suitcase_S", bagMesh[5], bagMat[(m + 3) % 4], new Vector3(bx, fy + .09f, zc + .27f), side > 0 ? 88 : -92); break;
                    case 3: Bag("Bin_Coat", bagMesh[4], coatM, new Vector3(bx, fy + .05f, zc - .1f), side > 0 ? 93 : -87); Bag("Bin_Tote", bagMesh[3], toteM, new Vector3(bx + side * .02f, fy + .13f, zc + .33f), -6); break;
                    case 5: Bag("Bin_Suitcase", bagMesh[0], bagMat[(m + 1) % 4], new Vector3(bx, fy + .115f, zc - .2f), side > 0 ? 90 : -90); Bag("Bin_Tote", bagMesh[3], toteM, new Vector3(bx, fy + .13f, zc + .38f), 12); break;
                    case 6: Bag("Bin_Duffel", bagMesh[1], bagB, new Vector3(bx, fy + .105f, zc), side > 0 ? 90 : -90); break;
                    default: Bag("Bin_Backpack", bagMesh[2], bagMat[(m + 2) % 4], new Vector3(bx, fy + .17f, zc - .05f), 4); Bag("Bin_Coat", bagMesh[4], coatM, new Vector3(bx, fy + .05f, zc + .30f), side > 0 ? 90 : -90); break;
                }
                while (group.childCount > c1) group.GetChild(c1).SetParent(bagsGo.transform, true);
                bagsGo.SetActive(has);
            }
        }
        // Reading lights: one gooseneck lamp per seat (window seat on the wall, aisle seat on the armrest post): small cylinder head, narrow spot, own hologram toggle.
        var discMat = Make("Passenger_Reading_Disc", new Color(.9f, .88f, .8f), .3f);
        discMat.EnableKeyword("_EMISSION"); discMat.SetColor("_EmissionColor", Color.black); discMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(discMat);
        var reading = new GameObject("Saloon_Reading_Lights"); reading.transform.SetParent(group, false); reading.layer = 30;
        var rl = reading.AddComponent<RailwayRenaissance.Cab.SaloonReadingLights>();
        var rSpots = new List<Light>(); var rDiscs = new List<Renderer>(); var rLeds = new List<Renderer>();
        void Seg(string n, Vector3 a, Vector3 b, float dia, Material m, Transform par)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); o.name = n; o.transform.SetParent(par, false);
            o.transform.localPosition = (a + b) / 2; o.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized); o.transform.localScale = new Vector3(dia, (b - a).magnitude / 2, dia);
            o.GetComponent<Renderer>().sharedMaterial = m; o.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(o.GetComponent<Collider>());
        }
        // One reading panel per seat bay and side, aligned on the seat row (z = row centre): a dark plate under the rack soffit carrying a lamp and, behind it, its own push
        // button for each of the two seats (aisle seat inboard, window seat outboard), like the per-seat module of an aircraft PSU. The vent moved outboard to its own spot.
        var plateMat = Make("Passenger_Reading_Plate", new Color(.10f, .10f, .10f), .35f);
        var btnMat = Make("Passenger_Reading_Button", new Color(.78f, .78f, .74f), .45f);
        foreach (int side in new[] { -1, 1 })
            for (int m = 0; m < 12; m++)
            {
                float zl = 2.84f + m * 1.1f;
                var panelGo = new GameObject("Reading_Panel"); panelGo.transform.SetParent(reading.transform, false); panelGo.layer = 30;
                var pl = GameObject.CreatePrimitive(PrimitiveType.Cube); pl.name = "Reading_Plate"; pl.transform.SetParent(panelGo.transform, false);
                pl.transform.localPosition = new Vector3(side * 1.00f, 1.8415f, zl); pl.transform.localScale = new Vector3(.19f, .006f, .125f);
                pl.GetComponent<Renderer>().sharedMaterial = plateMat; pl.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(pl.GetComponent<Collider>());
                foreach (bool window in new[] { true, false })
                {
                    float xs = side * (window ? 1.08f : .60f);
                    var lamp = new GameObject("Reading_Lamp"); lamp.transform.SetParent(panelGo.transform, false); lamp.layer = 30;
                    var head = new Vector3(side * (window ? 1.045f : .955f), 1.842f, zl - .025f);
                    var aim = new Vector3(xs, .60f, zl); var dir = (aim - head).normalized;
                    var hd = GameObject.CreatePrimitive(PrimitiveType.Cylinder); hd.name = "Lamp_Bezel"; hd.transform.SetParent(lamp.transform, false);
                    hd.transform.localPosition = head + Vector3.down * .0055f; hd.transform.localScale = new Vector3(.064f, .0055f, .064f);
                    hd.GetComponent<Renderer>().sharedMaterial = steel; hd.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(hd.GetComponent<Collider>());
                    var disc = GameObject.CreatePrimitive(PrimitiveType.Sphere); disc.name = "Reading_Disc"; disc.transform.SetParent(lamp.transform, false); disc.layer = 30;
                    disc.transform.localPosition = head + Vector3.down * .0075f; disc.transform.localScale = new Vector3(.046f, .026f, .046f);   // domed lens that stands proud of its bezel
                    var dr = disc.GetComponent<Renderer>(); dr.sharedMaterial = discMat; dr.shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(disc.GetComponent<Collider>()); rDiscs.Add(dr);
                    var lo = new GameObject("Reading_Spot"); lo.transform.SetParent(lamp.transform, false); lo.layer = 30;
                    lo.transform.localPosition = head + Vector3.down * .02f; lo.transform.localRotation = Quaternion.LookRotation(dir);
                    var ll = lo.AddComponent<Light>(); ll.type = LightType.Spot; ll.spotAngle = 70; ll.innerSpotAngle = 30; ll.range = 2.4f; RailwayRenaissance.Cab.CabLightPalette.Apply(ll);
                    ll.shadows = LightShadows.None; ll.intensity = 0; ll.enabled = false; ll.cullingMask = ~0; rSpots.Add(ll);
                    var lc = lamp.AddComponent<RailwayRenaissance.Cab.SaloonReadingLamp>(); lc.owner = rl; lc.index = rSpots.Count - 1;
                    // the button sits directly behind its lamp along the row, with a small light-symbol dot; pressing toggles that lamp only
                    var bp = new Vector3(head.x, 1.8395f, zl + .038f);
                    var bt = GameObject.CreatePrimitive(PrimitiveType.Cylinder); bt.name = "Reading_Button"; bt.transform.SetParent(lamp.transform, false); bt.layer = 30;
                    bt.transform.localPosition = bp + Vector3.down * .002f; bt.transform.localScale = new Vector3(.020f, .0035f, .020f);
                    bt.GetComponent<Renderer>().sharedMaterial = btnMat; bt.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(bt.GetComponent<Collider>());
                    var led = GameObject.CreatePrimitive(PrimitiveType.Cylinder); led.name = "Reading_Button_Led"; led.transform.SetParent(lamp.transform, false); led.layer = 30;
                    led.transform.localPosition = bp + Vector3.down * .0052f; led.transform.localScale = new Vector3(.009f, .0008f, .009f);
                    var lr = led.GetComponent<Renderer>(); lr.sharedMaterial = discMat; lr.shadowCastingMode = ShadowCastingMode.Off; Object.DestroyImmediate(led.GetComponent<Collider>()); rLeds.Add(lr);
                    var ha = new GameObject("Holo_Action_Lamp"); ha.transform.SetParent(lamp.transform, false); ha.layer = 30; ha.transform.localPosition = bp + Vector3.down * .10f;
                    var act = ha.AddComponent<RailwayRenaissance.Cab.HoloAction>(); act.word = "阅读灯"; act.range = 1.1f;
                    UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(act.onSuccess, lc.Toggle);
                }
            }
        rl.spotIntensity = 1.6f; rl.spots = rSpots.ToArray(); rl.discs = rDiscs.ToArray(); rl.leds = rLeds.ToArray(); rl.lighting = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabInteriorLighting>();
        // Ceiling strip switch (both passenger circuits together), two hologram cards under the roof.
        var sw = new GameObject("Saloon_Ceiling_Switch"); sw.transform.SetParent(group, false); var swc = sw.AddComponent<RailwayRenaissance.Cab.SaloonCeilingSwitch>(); swc.lighting = rl.lighting;
        foreach (float cz in new[] { 5.0f, 12.6f })
        {
            var go = new GameObject("Holo_Action_Ceiling"); go.transform.SetParent(sw.transform, false); go.transform.localPosition = new Vector3(0, 2.2f, cz);
            var act = go.AddComponent<RailwayRenaissance.Cab.HoloAction>(); act.word = "顶灯"; act.range = 2.4f;
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(act.onSuccess, swc.Toggle);
        }
        foreach (int side in new[] { -1, 1 })
            for (int m = 0; m < 12; m++)
            {
                var go = new GameObject("Holo_Action_Bin"); go.transform.SetParent(group, false);
                go.transform.localPosition = new Vector3(side * 1.0f, 1.80f, bayCentres[m]);
                var act = go.AddComponent<RailwayRenaissance.Cab.HoloAction>(); act.word = "行李"; act.direction = RailwayRenaissance.Cab.HoloDirection.Up; act.range = 1.5f;
                UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(act.onSuccess, hinges[side][m].GetComponent<RailwayRenaissance.Cab.SaloonBinStow>().Toggle);
            }
        MeshyPropsBuild.ReplaceBinBags(group);   // modelled suitcases, duffels and baskets in place of the plain boxes
        foreach (var t in group.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
    }

    // How far each blind is drawn (1 = fully). Mostly rolled up so daylight and the sun reach the seats; heights still vary.
    public static float BlindDrop(int side, int i)
    {
        float[] drop = { .16f, .30f, .46f, .22f, .38f, .14f, .27f, .46f, .19f, .34f, .24f, .42f };
        return drop[(i * 5 + (side > 0 ? 3 : 0)) % 12];
    }

    // Applies the current drop heights to every blind already in the scene (all cars), keeping its mirror sign. Idempotent.
    public static int RaiseSceneBlinds()
    {
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var m = System.Text.RegularExpressions.Regex.Match(t.name, @"^Blind_([LR])(\d+)");
            if (!m.Success) continue;
            var s = t.localScale; s.y = BlindDrop(m.Groups[1].Value == "R" ? 1 : -1, int.Parse(m.Groups[2].Value)); t.localScale = s; n++;
        }
        return n;
    }

    // Roller blinds on the 24 saloon windows, partly drawn at varied heights (WindowBlind.fbx).
    public static void ReplaceBlinds()
    {
        var interior = GameObject.Find("Passenger_Interior_Fittings");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/WindowBlind.fbx");
        if (interior == null || prefab == null) { Debug.LogError("CARPENTRY blinds: missing interior or WindowBlind.fbx"); return; }
        var map = new Dictionary<string, Material>
        {
            ["Blind_Fabric"] = Make("Passenger_Blind_Cloth", new Color(.86f, .83f, .74f), .10f), ["Blind_Cassette"] = Project("Passenger_Warm_Liner"), ["Seat_Steel"] = Project("Passenger_Satin_Steel"),
        };
        var old = interior.transform.Find("Saloon_Blinds_v1"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Saloon_Blinds_v1").transform; group.SetParent(interior.transform, false); group.gameObject.layer = 30;
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < 12; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                go.name = "Blind_" + (side > 0 ? "R" : "L") + i;
                go.transform.localPosition = new Vector3(0, 1.875f, 2.8f + i * 1.1f);
                go.transform.localScale = new Vector3(-side, BlindDrop(side, i), 1);
                Retarget(go, map);
            }
    }

    // Returns (front emitter, rear emitter) of the new vault, or nulls when the model is missing.
    public static (Renderer front, Renderer rear) ReplaceVault(Transform root, Material emitter)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/SaloonVault.fbx");
        if (prefab == null) { Debug.LogError("CARPENTRY vault: missing SaloonVault.fbx"); return (null, null); }
        int removed = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && (t.name.StartsWith("Passenger_Ceiling_Module_") || t.name == "Ceiling_Service_Trim")) { Object.DestroyImmediate(t.gameObject); removed++; }
        var map = new Dictionary<string, Material>
        {
            ["Vault_Liner"] = VaultUnlit(), ["Vault_Channel"] = VaultUnlit(),
            ["Vault_Frame"] = Project("Passenger_Satin_Steel"), ["Vault_Emitter"] = emitter,
        };
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        go.name = "Saloon_Vault"; go.transform.localPosition = Vector3.zero;
        Retarget(go, map);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            if (r.name.StartsWith("Saloon_Vault_Emitter")) r.shadowCastingMode = ShadowCastingMode.Off;
        Renderer f = null, b = null;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.name == "Saloon_Vault_Emitter_Front") f = r;
            if (r.name == "Saloon_Vault_Emitter_Rear") b = r;
            if (r.name == "Saloon_Vault_Shell") Debug.Log("CARPENTRY vault bounds " + r.bounds);
        }
        Debug.Log("CARPENTRY vault placed, removed old ceiling parts: " + removed);
        return (f, b);
    }
}

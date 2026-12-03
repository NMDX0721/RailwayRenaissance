using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The saloon rebuild order lives here, not in anyone's head.
//   Run()          : toilet module -> saloon relight (lights, racks, fixtures) -> post steps.   (batch: AtoRebuildFlow.Run)
//   AfterRelight() : the add-ons that AtoSaloonRelight.Apply wipes or never knew about (route-map screens, shared materials),
//                    then a hard check that they are really there. AtoLightReview.Rebuild calls it too, so no entry point can forget it.
public static class AtoRebuildFlow
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        CabSharedMaterials.ApplyFinal();
        AtoToiletModule.Build();                 // opens the scene itself and saves
        {   // car 2 is generated from car 1 (Car2Build) and carries same-named clones that the name lookups below would hit: remove it first, rebuild it after
            var c2 = GameObject.Find("Car2_Intermediate"); if (c2 != null) Object.DestroyImmediate(c2);
            var c3x = GameObject.Find("Car3_Tail"); if (c3x != null) Object.DestroyImmediate(c3x);
            var lamps = Object.FindAnyObjectByType<CabInteriorLighting>(); if (lamps != null) Debug.Log("REBUILD pruned fixtures: " + lamps.PruneDestroyedFixtures());
        }
        AtoSaloonRelight.Apply();
        bool ok = AfterRelight();
        EditorApplication.Exit(ok ? 0 : 4);
    }

    // the rear gangway door and its frame share the washroom door's palette: cream frame, brushed steel hardware, dark steel-grey seals (they were grey-green and near-black)
    public static void DiagBinStrips()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        var reg = new System.Collections.Generic.HashSet<Renderer>();
        foreach (var f in lighting.Fixtures) { if (f.diffuser != null) reg.Add(f.diffuser); if (f.extraEmitters != null) foreach (var e in f.extraEmitters) if (e != null) reg.Add(e); }
        int n = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name != "Bin_Light_Strip") continue; n++;
            var m = r.sharedMaterial; var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
            Debug.Log("BINDIAG " + n + " mat=" + (m ? m.name : "null") + " emissionKw=" + (m && m.IsKeywordEnabled("_EMISSION")) + " matEmis=" + (m ? m.GetColor("_EmissionColor").ToString() : "-") + " blockEmis=" + mpb.GetColor("_EmissionColor") + " registered=" + reg.Contains(r) + " enabled=" + r.enabled + " pos=" + r.bounds.center.ToString("F2") + " size=" + r.bounds.size.ToString("F3"));
        }
        Debug.Log("BINDIAG total " + n + " registeredFixtures=" + lighting.Fixtures.Length);
        EditorApplication.Exit(0);
    }

    static void RestyleRear()
    {
        void Set(string n, Color c, float m, float sm) { var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + n + ".mat"); if (mat == null) return; mat.SetColor("_BaseColor", c); mat.SetFloat("_Metallic", m); mat.SetFloat("_Smoothness", sm); EditorUtility.SetDirty(mat); }
        {   // one interior lining colour: ceiling, upper walls, posts, panels and the washroom/vestibule linings all take it (floor, seats, steel and trim stay as accents)
            var C = new Color(.78f, .74f, .65f);
            {   // the vault shell between the strips was only lit by the spots and read flat grey: a gentle emission floor keeps it the same cream as everywhere else
            var cm0 = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Interior_Ceiling_Liner.mat");
            if (cm0 != null) { cm0.EnableKeyword("_EMISSION"); cm0.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; cm0.SetColor("_EmissionColor", new Color(.26f, .24f, .20f)); EditorUtility.SetDirty(cm0); }
            var vm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Vault_Channel.mat");
            if (vm != null) { vm.EnableKeyword("_EMISSION"); vm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; vm.SetColor("_EmissionColor", new Color(.26f, .24f, .20f)); EditorUtility.SetDirty(vm); }
        }
            foreach (var n in new[] { "Interior_Ceiling_Liner", "Passenger_Warm_Liner", "Interior_Blockout_Wall", "Passenger_Bin_Panel", "Toilet_Cream_Smooth", "Toilet_Wall_Lower", "Toilet_Window_Bezel" }) Set(n, C, 0f, .20f);
            var um = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Bin_Liner_Unlit.mat"); if (um != null) { um.SetColor("_BaseColor", C * .85f); EditorUtility.SetDirty(um); }
        }
   // one ceiling colour from the saloon vault through the vestibule, a little lighter than before
        Set("Passage_Frame", new Color(.66f, .62f, .52f), 0f, .25f);
        Set("Passage_Hardware", new Color(.72f, .73f, .74f), 1f, .35f);
        Set("Passage_Seal", new Color(.20f, .21f, .22f), 0f, .30f);
        {   // emergency hammer case: dark navy plate -> safety-red enamel with a steel bezel and a white caption plate
            var panel = GameObject.Find("Rear_Vestibule_Safety_Panel");
            if (panel != null)
            {
                const string mp = "Assets/Resources/Cab/Safety_Panel_Red.mat";
                var rm = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (rm == null) { rm = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(rm, mp); }
                rm.SetColor("_BaseColor", new Color(.62f, .08f, .06f)); rm.SetFloat("_Smoothness", .45f); rm.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(rm);
                panel.GetComponent<Renderer>().sharedMaterial = rm;
                Material steelM = null; var head = GameObject.Find("Emergency_Hammer_Head"); if (head != null) steelM = head.GetComponent<Renderer>().sharedMaterial;
                foreach (var old in new System.Collections.Generic.List<GameObject>(GameObject.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))) if (old.name.StartsWith("Safety_Panel_Bezel")) Object.DestroyImmediate(old);
                var pt = panel.transform; var c = pt.position; float hy = .15f, hz = .12f, tb = .012f;
                void B(string n, Vector3 off, Vector3 sz) { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n; o.transform.SetParent(pt.parent, true); o.transform.position = c + off; o.transform.rotation = Quaternion.identity; o.transform.localScale = sz; o.layer = panel.layer; Object.DestroyImmediate(o.GetComponent<Collider>()); if (steelM != null) o.GetComponent<Renderer>().sharedMaterial = steelM; }
                B("Safety_Panel_Bezel_T", new Vector3(.016f, hy - tb / 2, 0), new Vector3(.010f, tb, hz * 2 + .02f));
                B("Safety_Panel_Bezel_B", new Vector3(.016f, -hy + tb / 2, 0), new Vector3(.010f, tb, hz * 2 + .02f));
                B("Safety_Panel_Bezel_L", new Vector3(.016f, 0, -hz + tb / 2), new Vector3(.010f, hy * 2, tb));
                B("Safety_Panel_Bezel_R", new Vector3(.016f, 0, hz - tb / 2), new Vector3(.010f, hy * 2, tb));
            }
        }
        AssetDatabase.SaveAssets();
    }

    // Boarding (side entry) doors in the style of the end-of-deck doors of the references: tall vertical grab bar on the inner face of the door near its leading edge,
    // a rounded steel bezel around the porthole on the inside, and a stainless sill strip with an orange safety line. Parts ride on the door pivot so they swing with it.
    static void RestyleEntryDoors()
    {
        Material Mat(string n, Color c, float sm, float me)
        {
            string path = "Assets/Resources/Cab/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", sm); m.SetFloat("_Metallic", me); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m;
        }
        var steel = Mat("Entry_Steel", new Color(.62f, .63f, .64f), .30f, .25f); var bezelM = Mat("Entry_Bezel", new Color(.34f, .35f, .37f), .12f, 0f); var orange = Mat("Entry_Orange", new Color(.95f, .34f, .05f), .45f, 0f);
        var pivots = new System.Collections.Generic.List<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Left_Rear_Entry_Pivot" || t.name == "Right_Rear_Entry_Pivot" || t.name == "Left_Door_Pivot" || t.name == "Right_Door_Pivot") pivots.Add(t);
        foreach (var old in new System.Collections.Generic.List<GameObject>(Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))) if (old.name.StartsWith("EntryRef_")) Object.DestroyImmediate(old);
        int n = 0;
        foreach (var pv in pivots)
        {
            int side = pv.name.StartsWith("Left") ? 1 : -1;
            Bounds lb = default; bool has = false; Bounds? win = null;
            foreach (var r in pv.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.Contains("Window")) win = r.bounds;
                if (r.name.Contains("Handle") || r.name.Contains("Latch")) continue;
                if (!has) { lb = r.bounds; has = true; } else lb.Encapsulate(r.bounds);
            }
            if (!has) continue;
            float zmin = lb.min.z, zmax = lb.max.z, zc = lb.center.z, w = zmax - zmin;
            float xin = side * 1.436f;
            GameObject Cyl(string nm, Vector3 wc, Vector3 sc, Quaternion rot)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); o.name = "EntryRef_" + nm; Object.DestroyImmediate(o.GetComponent<Collider>());
                o.transform.SetParent(pv, true); o.transform.position = wc; o.transform.rotation = rot; o.transform.localScale = sc; o.layer = pv.gameObject.layer; o.GetComponent<Renderer>().sharedMaterial = steel;
                o.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o;
            }
            GameObject Box(string nm, Vector3 wc, Vector3 sc, Material m)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = "EntryRef_" + nm; Object.DestroyImmediate(o.GetComponent<Collider>());
                o.transform.SetParent(pv, true); o.transform.position = wc; o.transform.rotation = Quaternion.identity; o.transform.localScale = sc; o.layer = pv.gameObject.layer; o.GetComponent<Renderer>().sharedMaterial = m;
                o.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o;
            }
            float gz = zmin + .11f, y0 = .62f, y1 = 1.62f;
            Cyl("GrabBar", new Vector3(side * 1.400f, (y0 + y1) / 2, gz), new Vector3(.026f, (y1 - y0) / 2, .026f), Quaternion.identity);
            foreach (float yy in new[] { y0 + .04f, y1 - .04f }) Cyl("GrabStandoff", new Vector3(side * 1.418f, yy, gz), new Vector3(.016f, .018f, .016f), Quaternion.Euler(0, 0, 90));
            float wy = win.HasValue ? win.Value.center.y : 1.50f, wz = win.HasValue ? win.Value.center.z : zc;
            float hz = (win.HasValue ? win.Value.size.z : .65f) / 2 + .012f, hy = (win.HasValue ? win.Value.size.y : .68f) / 2 + .012f;
            {
                const int seg = 8;
                Vector3[] Loop(float hzz, float hyy, float rr, float x)
                {
                    var l = new System.Collections.Generic.List<Vector3>();
                    foreach (var (sz, sy, a0) in new[] { (1, 1, 0f), (-1, 1, 90f), (-1, -1, 180f), (1, -1, 270f) })
                        for (int k = 0; k <= seg; k++) { float a = (a0 + 90f * k / seg) * Mathf.Deg2Rad; l.Add(new Vector3(x, wy + sy * (hyy - rr) + rr * Mathf.Sin(a), wz + sz * (hzz - rr) + rr * Mathf.Cos(a))); }
                    return l.ToArray();
                }
                float xa = xin, xb = side * 1.424f, pad = .035f, ro = .10f, ri = .085f;
                var oa = Loop(hz + pad, hy + pad, ro, xa); var ob = Loop(hz + pad, hy + pad, ro, xb); var ia = Loop(hz, hy, ri, xa); var ib = Loop(hz, hy, ri, xb);
                var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>();
                void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) { int b0 = verts.Count; verts.AddRange(new[] { p0, p1, p2, p3 }); tris.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3, b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 }); }
                int L = oa.Length;
                for (int i = 0; i < L; i++) { int j = (i + 1) % L; Quad(ob[i], ob[j], ib[j], ib[i]); Quad(oa[i], oa[j], ob[j], ob[i]); Quad(ia[i], ia[j], ib[j], ib[i]); }
                var mesh = new Mesh { name = "EntryRef_Bezel" }; mesh.SetVertices(verts.ConvertAll(v => pv.InverseTransformPoint(v))); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject("EntryRef_Bezel"); go.transform.SetParent(pv, false); go.layer = pv.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = bezelM; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var sill = Box("Sill_" + pv.name, new Vector3(side * 1.425f, .012f, zc), new Vector3(.07f, .024f, w * .98f), steel); sill.transform.SetParent(pv.parent, true);
            var line = Box("SillLine_" + pv.name, new Vector3(side * 1.400f, .0255f, zc), new Vector3(.014f, .003f, w * .94f), orange); line.transform.SetParent(pv.parent, true);
            n++;
        }
        Debug.Log("ENTRY_DOORS restyled " + n);
        EditorSceneManager.SaveOpenScenes();
    }

    // Gangway link rig for the rear door: a stub door of the (not yet built) next car, bellows rings, tread plates and bridge plate (tools/passenger/build_gangway_link.py).
    // The stub is the next car's door rotated 180 degrees about the middle of the gap; it goes away when the real second car exists.
    public const float GangGap = .80f;
    // smooth-shaded copy of a mesh (normals averaged over coincident vertices): the pleats read as soft folds, not hard louvre faces
    static Mesh SoftMesh(Mesh src)
    {
        if (src == null) return null;
        var m = Object.Instantiate(src); var v = m.vertices; var n = m.normals; var acc = new System.Collections.Generic.Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) { return new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f)); }
        for (int i = 0; i < v.Length; i++) { var k = Key(v[i]); acc[k] = acc.TryGetValue(k, out var a) ? a + n[i] : n[i]; }
        for (int i = 0; i < v.Length; i++) n[i] = acc[Key(v[i])].normalized;
        // one pass of Laplacian smoothing of the interior vertices (rim edges stay put, so rings still butt together): rounds the pleat crests
        {
            var tri = m.triangles; var nb = new System.Collections.Generic.Dictionary<Vector3Int, System.Collections.Generic.HashSet<Vector3Int>>(); var edgeCount = new System.Collections.Generic.Dictionary<(Vector3Int, Vector3Int), int>();
            for (int i = 0; i < tri.Length; i += 3) for (int e = 0; e < 3; e++)
            {
                var ka = Key(v[tri[i + e]]); var kb = Key(v[tri[i + (e + 1) % 3]]); if (ka == kb) continue;
                if (!nb.ContainsKey(ka)) nb[ka] = new System.Collections.Generic.HashSet<Vector3Int>(); if (!nb.ContainsKey(kb)) nb[kb] = new System.Collections.Generic.HashSet<Vector3Int>(); nb[ka].Add(kb); nb[kb].Add(ka);
                var ek = ka.x + ka.y * 7 + ka.z * 13 < kb.x + kb.y * 7 + kb.z * 13 ? (ka, kb) : (kb, ka); edgeCount[ek] = edgeCount.TryGetValue(ek, out var c0) ? c0 + 1 : 1;
            }
            var rim = new System.Collections.Generic.HashSet<Vector3Int>(); foreach (var kv in edgeCount) if (kv.Value == 1) { rim.Add(kv.Key.Item1); rim.Add(kv.Key.Item2); }
            var pos = new System.Collections.Generic.Dictionary<Vector3Int, Vector3>(); for (int i = 0; i < v.Length; i++) pos[Key(v[i])] = v[i];
            var np = new System.Collections.Generic.Dictionary<Vector3Int, Vector3>();
            foreach (var kv in pos) { if (rim.Contains(kv.Key) || !nb.ContainsKey(kv.Key)) { np[kv.Key] = kv.Value; continue; } Vector3 avg = Vector3.zero; foreach (var q in nb[kv.Key]) avg += pos[q]; avg /= nb[kv.Key].Count; np[kv.Key] = Vector3.Lerp(kv.Value, avg, .6f); }
            for (int i = 0; i < v.Length; i++) v[i] = np[Key(v[i])];
            m.vertices = v;
        }
        m.normals = n; m.name = "Bellows_Ring_Soft";
        const string path = "Assets/Models/Cab/Passenger/Bellows_Ring_Soft.asset";
        var ex = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (ex == null) { AssetDatabase.CreateAsset(m, path); return m; }
        EditorUtility.CopySerialized(m, ex); EditorUtility.SetDirty(ex); Object.DestroyImmediate(m); return ex;
    }

    public static void BuildGangwayLink()
    {
        foreach (var old in new System.Collections.Generic.List<GameObject>(Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)))
            if (old != null && (old.name.StartsWith("Gangway_Link_Rig") || old.name == "Gangway_Stub_Door")) Object.DestroyImmediate(old);
        // the early placeholder bellows (two side blocks and a top block) overlap the real bellows and hide its near wall: drop them (scene objects only)
        foreach (var old in new System.Collections.Generic.List<GameObject>(Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)))
            if (old != null && (old.name == "Rear_Gangway_Bellows" || old.name == "Rear_Gangway_Bellows_Top" || old.name == "Rear_Gangway_Plate")) Object.DestroyImmediate(old);
        GameObject door = null; foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == "Rear_Door_Parts" && t.GetComponentInParent<RailwayRenaissance.Cab.CabInteriorLighting>(true) != null) { door = t.gameObject; break; }   // car 1 only: car 2 carries clones of the same name
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/GangwayLink.fbx");
        if (door == null || fbx == null) { Debug.LogWarning("GANGWAY missing door or GangwayLink.fbx"); return; }
        Material Unlit(string n, Color c)
        {
            string path = "Assets/Resources/Cab/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); EditorUtility.SetDirty(m); return m;
        }
        var rubber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Gangway_Rubber_Lit.mat");
        if (rubber == null) { rubber = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(rubber, "Assets/Resources/Cab/Gangway_Rubber_Lit.mat"); }
        {   // pleat shading baked into a texture (v runs valley - crest - valley along each ring): dark folds, lit crests, so the rings read even when seen head-on
            const string tp = "Assets/Art/Materials/Detail/ends/gangway_pleat.png";
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) { float v = y / 63f, t = 1f - Mathf.Abs(2f * v - 1f); t = t * t * (3f - 2f * t); t = Mathf.Pow(t, 1.5f); float g = .74f + .26f * t;   /* softer pleat shading: gentle creases instead of hard louvre bands */ for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(g, g, g, 1f)); }
            System.IO.File.WriteAllBytes(tp, tex.EncodeToPNG()); Object.DestroyImmediate(tex); AssetDatabase.ImportAsset(tp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp); ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.sRGBTexture = true; ti.SaveAndReimport();
            rubber.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        }
        // unlit: the bellows used to pick up only the odd light (bright streaks and gaps); the baked pleat texture gives a complete, even look
        rubber.shader = Shader.Find("Universal Render Pipeline/Unlit"); rubber.SetColor("_BaseColor", new Color(.30f, .33f, .42f));
        rubber.SetColor("_BaseColor", new Color(.30f, .33f, .42f)); rubber.SetFloat("_Smoothness", .04f); rubber.SetFloat("_SpecularHighlights", 0f); rubber.SetFloat("_EnvironmentReflections", 0f); rubber.SetFloat("_Metallic", 0f); rubber.SetFloat("_Cull", 0f); EditorUtility.SetDirty(rubber);
        var steel = Unlit("Gangway_Steel", new Color(.27f, .285f, .31f));
        var brown = Unlit("Gangway_Brown", new Color(.42f, .30f, .18f)); var yellow = Unlit("Gangway_Yellow", new Color(.95f, .74f, .04f));
        void MakeLink(GameObject door, Transform door2, string rigName)
        {
        var parent = door.transform.parent; int layer = door.layer;
        float zFace = 19.24f, zm = zFace + GangGap / 2f;                           // outer face of the leaf, middle of the gap
        GameObject stub = null;
        if (door2 == null) { stub = Object.Instantiate(door, parent); stub.name = "Gangway_Stub_Door"; stub.transform.localPosition = new Vector3(0f, 0f, 2f * zm); stub.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); }
        var rig = new GameObject(rigName); rig.layer = layer; rig.transform.SetParent(parent, false);
        Transform End(string nm, Transform p) { var e = new GameObject(nm); e.layer = layer; e.transform.SetParent(p, false); e.transform.localPosition = new Vector3(0f, 0f, zFace); e.transform.localRotation = Quaternion.identity; return e.transform; }
        var endA = End("End_A", door.transform); endA.SetParent(rig.transform, true);
        var endB = End("End_B", door2 != null ? door2 : stub.transform); endB.SetParent(rig.transform, true);
        var inst = Object.Instantiate(fbx);
        Mesh MeshOf(string nm) { foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true)) if (mf.name == nm) return mf.sharedMesh; return null; }
        Transform Piece(string nm, Mesh m, Material mat)
        {
            var g = new GameObject(nm); g.layer = layer; g.transform.SetParent(rig.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g.transform;
        }
        var link = rig.AddComponent<RailwayRenaissance.Cab.GangwayLink>(); link.endA = endA; link.endB = endB;
        {   // one small downlight in the middle of the gap, high under the tunnel roof: a short-range soft spot, so it lights the gap and nothing beyond it
            var lg = new GameObject("Gangway_Lamp"); lg.layer = layer; lg.transform.SetParent(rig.transform, false); lg.transform.position = door.transform.TransformPoint(new Vector3(0f, 2.045f, zm)); lg.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var lt = lg.AddComponent<Light>(); lt.type = LightType.Spot; lt.spotAngle = 130f; lt.innerSpotAngle = 60f; lt.color = new Color(1f, .84f, .60f); lt.intensity = 1.1f; lt.range = 1.5f; lt.shadows = LightShadows.None; link.lamp = lt;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); disc.name = "Gangway_Downlight"; Object.DestroyImmediate(disc.GetComponent<Collider>()); disc.layer = layer; disc.transform.SetParent(rig.transform, false);
            disc.transform.position = door.transform.TransformPoint(new Vector3(0f, 2.075f, zm)); disc.transform.localScale = new Vector3(.12f, .004f, .12f);
            var dr = disc.GetComponent<Renderer>(); dr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Downlight.mat"); dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; link.lampDisc = dr;
        }
        var ringMesh = SoftMesh(MeshOf("Bellows_Ring")); link.rings = new Transform[24];
        for (int i = 0; i < link.rings.Length; i++) link.rings[i] = Piece("Bellows_Ring_" + i, ringMesh, rubber);
        { var kerbMesh = MeshOf("Bellows_Kerb"); foreach (var rt in link.rings) { var kg = new GameObject("Bellows_Kerb"); kg.layer = layer; kg.transform.SetParent(rt, false); kg.AddComponent<MeshFilter>().sharedMesh = kerbMesh; var kr = kg.AddComponent<MeshRenderer>(); kr.sharedMaterial = steel; kr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } }
        {   // wormhole light: a thin additive shell just inside every ring, plus a global post-processing volume whose weight GangwayWormholeFX drives
            var wsh = Shader.Find("RailwayRenaissance/GangwayWormhole");
            if (wsh == null) Debug.LogWarning("GANGWAY wormhole shader not found");
            else
            {
                const string wmp = "Assets/Resources/Cab/Gangway_Wormhole.mat"; var wm = AssetDatabase.LoadAssetAtPath<Material>(wmp);
                if (wm == null) { wm = new Material(wsh); AssetDatabase.CreateAsset(wm, wmp); } else wm.shader = wsh;
                EditorUtility.SetDirty(wm);
                link.glow = new Renderer[link.rings.Length];
                for (int i = 0; i < link.rings.Length; i++)
                {
                    var gg = new GameObject("Wormhole_Glow"); gg.layer = layer; gg.transform.SetParent(link.rings[i], false); gg.transform.localScale = new Vector3(.985f, .985f, 1f);
                    gg.AddComponent<MeshFilter>().sharedMesh = ringMesh; var gr = gg.AddComponent<MeshRenderer>(); gr.sharedMaterial = wm; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; gr.receiveShadows = false; gr.enabled = false; link.glow[i] = gr;   // off at rest: this additive shell only belongs to the jump cutscene (GangwayWormholeFX switches it on)
                }
            }
            const string vpath = "Assets/Settings/URP/NF5KWormholeVolume.asset";
            var vp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(vpath);
            if (vp == null) { vp = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); AssetDatabase.CreateAsset(vp, vpath); }
            T Ov<T>() where T : UnityEngine.Rendering.VolumeComponent { if (!vp.TryGet<T>(out var c)) { c = vp.Add<T>(); AssetDatabase.AddObjectToAsset(c, vp); } c.active = true; EditorUtility.SetDirty(c); return c; }
            var wb = Ov<UnityEngine.Rendering.Universal.Bloom>(); wb.threshold.Override(.7f); wb.intensity.Override(1.3f); wb.scatter.Override(.75f); wb.tint.Override(new Color(.72f, .86f, 1f));
            var wc = Ov<UnityEngine.Rendering.Universal.ChromaticAberration>(); wc.intensity.Override(.5f);
            var wl = Ov<UnityEngine.Rendering.Universal.LensDistortion>(); wl.intensity.Override(-.25f); wl.scale.Override(.95f);
            var wv = Ov<UnityEngine.Rendering.Universal.Vignette>(); wv.intensity.Override(.38f); wv.smoothness.Override(.7f); wv.color.Override(new Color(0f, .03f, .12f));
            var wa = Ov<UnityEngine.Rendering.Universal.ColorAdjustments>(); wa.colorFilter.Override(new Color(.82f, .92f, 1f)); wa.contrast.Override(12f); wa.saturation.Override(14f); wa.postExposure.Override(-1.3f);
            EditorUtility.SetDirty(vp);
            var vg = new GameObject("Gangway_Wormhole_Volume"); vg.layer = 30; vg.transform.SetParent(rig.transform, false);
            var vol = vg.AddComponent<UnityEngine.Rendering.Volume>(); vol.isGlobal = true; vol.priority = 20; vol.weight = 0f; vol.sharedProfile = vp;
            var fx = rig.AddComponent<RailwayRenaissance.Cab.GangwayWormholeFX>(); fx.link = link; fx.volume = vol;
            {   var csh = Shader.Find("RailwayRenaissance/GangwayCosmos");
                if (csh == null) Debug.LogWarning("GANGWAY cosmos shader not found");
                else { const string cmp = "Assets/Resources/Cab/Gangway_Cosmos.mat"; var cm = AssetDatabase.LoadAssetAtPath<Material>(cmp); if (cm == null) { cm = new Material(csh); AssetDatabase.CreateAsset(cm, cmp); } else cm.shader = csh; EditorUtility.SetDirty(cm); fx.cosmosMat = cm; }
            }
            {   // aim target for the interact key (CabContextInteraction): a box over the gap, so looking into the gangway and pressing the key fires one (cooldown-limited) pulse
                var tg = new GameObject("Wormhole_Trigger"); tg.layer = layer; tg.transform.SetParent(rig.transform, false);
                tg.transform.position = (endA.position + endB.position) * .5f + Vector3.up * 1.05f; tg.transform.rotation = Quaternion.LookRotation((endB.position - endA.position).normalized, Vector3.up);
                var bc = tg.AddComponent<BoxCollider>(); bc.size = new Vector3(.9f, 2.0f, Mathf.Max(.2f, (endB.position - endA.position).magnitude));
            }
        }
        link.shaded = new Renderer[link.rings.Length]; for (int i = 0; i < link.rings.Length; i++) link.shaded[i] = link.rings[i].GetComponent<Renderer>();
        foreach (var e in new[] { endA, endB })
        {   // steel mounting flange with bolts where the bellows meets each door frame
            var fg = new GameObject("Bellows_Frame"); fg.layer = layer; fg.transform.SetParent(e, false);
            fg.AddComponent<MeshFilter>().sharedMesh = MeshOf("Bridge_Frame");
            var fr = fg.AddComponent<MeshRenderer>(); fr.sharedMaterial = Unlit("Gangway_Flange", new Color(.40f, .37f, .33f));   /* was the near-black steel ring around the door opening */ fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bg = new GameObject("Bellows_Bolts"); bg.SetActive(false); bg.layer = layer; bg.transform.SetParent(e, false);
            bg.AddComponent<MeshFilter>().sharedMesh = MeshOf("Bridge_Bolts");
            var br = bg.AddComponent<MeshRenderer>(); br.sharedMaterial = Unlit("Gangway_Bolt", new Color(.72f, .74f, .78f)); br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        link.treadA = Piece("Tread_A", MeshOf("Bridge_Tread"), steel); link.treadB = Piece("Tread_B", MeshOf("Bridge_Tread"), steel);
        link.octagon = Piece("Bridge_Octagon", MeshOf("Bridge_Brown"), brown);
        var edge = new GameObject("Bridge_Edge"); edge.layer = layer; edge.transform.SetParent(link.octagon, false); edge.AddComponent<MeshFilter>().sharedMesh = MeshOf("Bridge_Yellow");
        var er = edge.AddComponent<MeshRenderer>(); er.sharedMaterial = yellow; er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(inst);
        link.Pose();
        Debug.Log("GANGWAY link built: rings " + link.rings.Length + " gap " + GangGap + " " + rigName);
        }
        Transform door2a = null; { var fl = GameObject.Find("Car2_FrontLobby"); if (fl != null) foreach (var t in fl.GetComponentsInChildren<Transform>(true)) if (t.name == "Rear_Door_Parts") { door2a = t; break; } }   // car 2's real front door, if car 2 exists
        MakeLink(door, door2a, "Gangway_Link_Rig");
        {   // second link: car 2 rear door <-> car 3 (tail car, car 1 turned about the vertical axis) rear door
            Transform d2 = null, d3 = null;
            var rl = GameObject.Find("Car2_RearLobby"); if (rl != null) foreach (var t in rl.GetComponentsInChildren<Transform>(true)) if (t.name == "Rear_Door_Parts") { d2 = t; break; }
            var c3 = GameObject.Find("Car3_Tail"); if (c3 != null) foreach (var t in c3.GetComponentsInChildren<Transform>(true)) if (t.name == "Rear_Door_Parts") { d3 = t; break; }
            if (d2 != null && d3 != null) MakeLink(d2.gameObject, d3, "Gangway_Link_Rig_2");
        }
        EditorSceneManager.SaveOpenScenes();
    }

    public static bool AfterRelight()
    {
        RestyleRear();
        RestyleEntryDoors();
        BuildGangwayLink();
        {   // the saloon-side rear wall lining takes the vestibule's cream so the corridor walls are one colour
            Material cm = null; foreach (var r0 in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r0.name == "Vestibule_Liner_Up_L") { cm = r0.sharedMaterial; break; }
            foreach (var r1 in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r1.name == "Passenger_Rear_End_Liner" && r1.transform.position.x < 0) Object.DestroyImmediate(r1.gameObject);   // the pantry-side lower lining now runs on from the vestibule (Vestibule_Liner_Low_L); this old dark box sat in front of it
            if (cm != null) foreach (var r0 in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r0.name == "Passenger_Rear_End_Liner" || r0.name == "Right_Rear_Entry_Inner_Lining" || r0.name == "Vestibule_Door_Reveal") r0.sharedMaterial = cm;
        }
        int screens = RouteMapScreen.ApplyInOpenScene(false);
        CabSharedMaterials.ApplyFinal();
        bool ok = CabSharedMaterials.Verify();

        int routeOk = 0; var rm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Saloon_RouteMap_Screen.mat");
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.name == "Route_Map" && r.sharedMaterial == rm) routeOk++;
        int total = 0; foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.name == "Route_Map") total++;

        int vest = 0, pantry = 0; var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        if (lighting != null && lighting.Fixtures != null)
            foreach (var f in lighting.Fixtures) if (f.light != null) { if (f.light.name.StartsWith("Vestibule_Light_")) vest++; }
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.name.StartsWith("Vestibule_Liner")) pantry++;
        Debug.Log("REBUILD_FLOW routeScreens " + routeOk + "/" + total + " vestibuleLights " + vest + " vestibuleLiners " + pantry + " sharedMats " + (ok ? "OK" : "DRIFT"));
        ok &= total > 0 && routeOk == total && vest >= 4 && pantry >= 5;
        if (!ok) Debug.LogError("REBUILD_FLOW verification failed");
        return ok;
    }

    // Diagnostic: lists every renderer in the rear end zone (z > 17.0) with its bounds, grouped by top-level name, for layout work.
    public static float zMin = 0f;
    public static void DiagDoorClear()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var door = GameObject.Find("Toilet_Door"); var sl = door != null ? door.GetComponent<RailwayRenaissance.Cab.ToiletSlidingDoor>() : null;
        var bay = GameObject.Find("Hot_Water_Bay"); var sb = new System.Text.StringBuilder();
        foreach (bool open in new[] { false, true })
        {
            if (sl != null) sl.SnapOpen(open);
            Physics.SyncTransforms();
            int hits = 0; Bounds? db = null;
            foreach (var d in door.GetComponentsInChildren<Renderer>(true))
            {
                db = db == null ? d.bounds : Encapsulate(db.Value, d.bounds);
                foreach (var b in bay.GetComponentsInChildren<Renderer>(true)) if (d.bounds.Intersects(b.bounds)) { hits++; sb.AppendLine("DOORCLEAR open=" + open + " " + d.name + " x " + d.bounds.min.x.ToString("F3") + ".." + d.bounds.max.x.ToString("F3") + " z " + d.bounds.min.z.ToString("F3") + ".." + d.bounds.max.z.ToString("F3") + " <> " + b.name + " x " + b.bounds.min.x.ToString("F3") + ".." + b.bounds.max.x.ToString("F3") + " z " + b.bounds.min.z.ToString("F3") + ".." + b.bounds.max.z.ToString("F3")); }
            }
            sb.AppendLine("DOORCLEAR open=" + open + " door bounds " + db.Value.min.ToString("F3") + " .. " + db.Value.max.ToString("F3") + " overlaps=" + hits);
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    static Bounds Encapsulate(Bounds a, Bounds b) { a.Encapsulate(b); return a; }
    public static void DiagLiner()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds; var ev = (System.Environment.GetEnvironmentVariable("DIAGPT") ?? "-1.37,.6,17.2,.08").Split(','); var pp = new Vector3(float.Parse(ev[0]), float.Parse(ev[1]), float.Parse(ev[2])); var bb = b; bb.Expand(float.Parse(ev[3])); if (!bb.Contains(pp)) continue;
            var m = r.sharedMaterial; sb.AppendLine("LINERDIAG " + r.name + " | " + (r.transform.parent != null ? r.transform.parent.name : "-") + " | mat " + (m != null ? m.name + " " + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "") : "null") + " emKw=" + (m != null && m.IsKeywordEnabled("_EMISSION")) + " emC=" + (m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-") + " shader=" + (m != null ? m.shader.name : "-") + " | x " + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2") + " y " + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2") + " z " + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2") + " active=" + r.gameObject.activeInHierarchy);
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    public static void DiagMats()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var d = new System.Collections.Generic.Dictionary<string, (Color c, int n, string ex, float area)>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.center.z < 1.9f || b.center.z > 19.3f || Mathf.Abs(b.center.x) > 1.5f || b.center.y < 0f || b.center.y > 2.6f || b.size.x > 3f) continue;
            var m = r.sharedMaterial; if (m == null) continue; var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.magenta;
            float area = b.size.x * b.size.y + b.size.y * b.size.z + b.size.x * b.size.z;
            d.TryGetValue(m.name, out var e); d[m.name] = (c, e.n + 1, e.ex ?? r.name, e.area + area);
        }
        var sb = new System.Text.StringBuilder();
        foreach (var kv in d) sb.AppendLine("MATDIAG " + kv.Key + " " + kv.Value.c + " n=" + kv.Value.n + " area=" + kv.Value.area.ToString("F1") + " e.g. " + kv.Value.ex);
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    public static void DiagTight()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; string par = r.transform.parent != null ? r.transform.parent.name : "-";
            bool bay = par == "Hot_Water_Bay", pantry = par == "Pantry" || par == "Wall_Cabinets" || par == "Rack" || par == "Rack_Luggage";
            bool door = r.name.StartsWith("Door_") && (par == "Toilet_Door" || par == "Toilet_Door_Parts");
            if (bay || pantry || door || r.name == "Partition_Header" || r.name.StartsWith("Cell_Floor") || r.name.StartsWith("Lining_")) sb.AppendLine("TIGHT " + r.name + " | " + par + " | x " + b.min.x.ToString("F3") + ".." + b.max.x.ToString("F3") + " y " + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2") + " z " + b.min.z.ToString("F3") + ".." + b.max.z.ToString("F3"));
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    public static void DiagEave()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new System.Text.StringBuilder();
        var box = new Bounds(new Vector3(-.95f, 2.2f, 15.0f), new Vector3(1.0f, .6f, 3.0f));
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (!b.Intersects(box)) continue;
            string par = r.transform.parent != null ? r.transform.parent.name : "-";
            var mf = r.GetComponent<MeshFilter>(); string mn = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-";
            sb.AppendLine("EAVE " + r.name + " | " + par + " | mesh " + mn + " | mat " + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + " | x " + b.min.x.ToString("F3") + ".." + b.max.x.ToString("F3") + " y " + b.min.y.ToString("F3") + ".." + b.max.y.ToString("F3") + " z " + b.min.z.ToString("F3") + ".." + b.max.z.ToString("F3"));
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    public static void DiagDoors()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; string n = r.name;
            if (b.center.z > 25f || b.center.z < -2f && !(n.Contains("Door") || n.Contains("Gangway"))) continue;
            if (!(n.Contains("Door") || n.Contains("Gangway") || n.Contains("Bellows") || n.Contains("Vestib") || n.Contains("Threshold") || n.Contains("Entry"))) continue;
            string par = r.transform.parent != null ? r.transform.parent.name : "-";
            sb.AppendLine("DOORS " + n + " | " + par + " | mat " + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + " | x " + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2") + " y " + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2") + " z " + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2"));
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    public static void DiagRoots()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new System.Text.StringBuilder();
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            int rc = go.GetComponentsInChildren<Renderer>(true).Length, lc = go.GetComponentsInChildren<Light>(true).Length;
            sb.AppendLine("ROOT " + go.name + " pos " + go.transform.position.ToString("F2") + " children " + go.transform.childCount + " renderers " + rc + " lights " + lc);
            if (go.name == "CabInterior_Blockout") foreach (Transform c in go.transform) if (c.GetComponentsInChildren<Renderer>(true).Length > 8 || c.GetComponentsInChildren<Light>(true).Length > 0) sb.AppendLine("   CH " + c.name + " pos " + c.localPosition.ToString("F2") + " rend " + c.GetComponentsInChildren<Renderer>(true).Length + " lights " + c.GetComponentsInChildren<Light>(true).Length + " comps " + string.Join(",", System.Array.ConvertAll(c.GetComponents<Component>(), x => x == null ? "null" : x.GetType().Name)));
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
    public static void DumpRearWide() { zMin = 14.5f; DumpRear(); }
    public static void DumpRear()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var sb = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var b = r.bounds; if (b.center.z < (zMin > 0 ? zMin : 16.9f) || b.size.x > 3f) continue;
            sb.AppendLine("REARDUMP " + r.name + " | " + (r.transform.parent != null ? r.transform.parent.name : "-") + " | x " + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2") + " y " + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2") + " z " + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2"));
        }
        Debug.Log(sb.ToString()); EditorApplication.Exit(0);
    }
}

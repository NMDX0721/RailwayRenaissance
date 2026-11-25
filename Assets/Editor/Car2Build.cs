using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the intermediate trailer (car 2) from car 1's saloon parts. Batch entry points: Car2Build.Build, Car2Build.Shots.
//   car 1 frame (z, metres):  cab 0..1.95 | saloon 1.95..16.05 | rear lobby 16.05..19.25 (side doors, washroom module, end door)
//   car 2 = front lobby (rear lobby turned 180 degrees)  +  saloon  +  rear lobby; no cab, no washroom, no pantry.
// Everything is cloned from car 1 (so seats, racks with seat plates, windows, vault, light strips stay one source of truth) and cut to z windows;
// meshes that cross a window edge are clipped (new mesh assets in Assets/Models/Cab/Car2Meshes).
public static class Car2Build
{
    public const float SalonA = 1.95f, SalonB = 16.05f, LobbyB = 19.30f;
    public const float Shift = 21.30f;                       // car 1 z -> car 2 world z for the saloon and the rear lobby
    public const float FrontPivotZ = 30.30f;                 // the rear lobby turned about this z (world) becomes the front lobby
    const string MeshDir = "Assets/Models/Cab/Car2Meshes";

    static readonly HashSet<string> KeepToilet = new HashSet<string>
    {
        "Barrel_Roof_Toilet", "Ceiling_Arch", "Floor", "Underframe_Continuation", "Roof_Seam_Cover", "Rear_Door_Parts", "Passage_Mat",
        "Vestibule_Liner_Low_L", "Vestibule_Liner_Up_L", "Vestibule_Liner_Rear_Low", "Vestibule_Liner_Rear_Up", "Vestibule_Liner_Rear_Vault", "Vestibule_Liner_Ceiling",
        "Vestibule_Downlight_C", "Vestibule_Downlight_D", "Vestibule_Downlight_F", "Vestibule_Strip_L", "Vestibule_Strip_R",
        "Gutter_Upstand_R", "Gutter_Upstand_L", "Rain_Rail_R", "Rain_Rail_L", "Wall_Upper_R", "Sill_Pinstripe_R", "Sill_Pinstripe_L", "Liner_Lower_L",
        "Shell_Blue_Belt_Shell_R", "Shell_Blue_Cant_Rail_R", "Shell_Cream_Roof_Edge_R", "Shell_Cream_Waist_Lower_R", "Shell_Cream_Waist_Upper_R",
        "Shell_Lower_Blue_Shell_R", "Shell_Red_Waist_Line_R", "Shell_Window_Sill_R",
        "Gutter_Downturned_End_L", "Gutter_Downturned_End_R", "Lining_Rear_Low", "Lining_Rear_Up",
        "Vestibule_Light_C", "Vestibule_Light_D", "Vestibule_Light_E", "Vestibule_Light_F", "Passage_Light", "Vestibule_Fill_Light",
    };
    static readonly string[] DropPrefix = { "Pantry_", "Panel_", "Screen_", "Luggage_", "Gangway_Link_Rig", "Gangway_Stub_Door", "Rear_Gangway_" };

    // ------------------------------------------------------------------ mesh clipping
    static Dictionary<string, Mesh> clipCache = new Dictionary<string, Mesh>();
    static int clipCount;

    struct CV { public Vector3 p, n; public Vector4 t; public Vector2 u0, u1; public Color c; public float z; }
    static CV Lerp(CV a, CV b, float f) => new CV { p = Vector3.Lerp(a.p, b.p, f), n = Vector3.Lerp(a.n, b.n, f).normalized, t = Vector4.Lerp(a.t, b.t, f), u0 = Vector2.Lerp(a.u0, b.u0, f), u1 = Vector2.Lerp(a.u1, b.u1, f), c = Color.Lerp(a.c, b.c, f), z = Mathf.Lerp(a.z, b.z, f) };

    static Mesh ClipZ(Mesh m, Matrix4x4 l2w, float z0, float z1)
    {
        string key = m.GetHashCode() + "_" + z0.ToString("F3") + "_" + z1.ToString("F3") + "_" + l2w.GetColumn(3).ToString("F3") + l2w.GetRow(2).ToString("F4");
        if (clipCache.TryGetValue(key, out var hit)) return hit;
        var pos = new List<Vector3>(); m.GetVertices(pos);
        var nor = new List<Vector3>(); m.GetNormals(nor);
        var tan = new List<Vector4>(); m.GetTangents(tan);
        var uv0 = new List<Vector2>(); m.GetUVs(0, uv0);
        var uv1 = new List<Vector2>(); m.GetUVs(1, uv1);
        var col = new List<Color>(); m.GetColors(col);
        bool hn = nor.Count == pos.Count, ht = tan.Count == pos.Count, h0 = uv0.Count == pos.Count, h1 = uv1.Count == pos.Count, hc = col.Count == pos.Count;
        var V = new CV[pos.Count];
        for (int i = 0; i < pos.Count; i++) V[i] = new CV { p = pos[i], n = hn ? nor[i] : Vector3.up, t = ht ? tan[i] : Vector4.zero, u0 = h0 ? uv0[i] : Vector2.zero, u1 = h1 ? uv1[i] : Vector2.zero, c = hc ? col[i] : Color.white, z = l2w.MultiplyPoint3x4(pos[i]).z };
        var outV = new List<CV>(); var subs = new List<List<int>>();
        for (int s = 0; s < m.subMeshCount; s++)
        {
            var idx = new List<int>(); m.GetTriangles(idx, s); var oi = new List<int>();
            for (int t = 0; t < idx.Count; t += 3)
            {
                var poly = new List<CV> { V[idx[t]], V[idx[t + 1]], V[idx[t + 2]] };
                for (int pass = 0; pass < 2 && poly.Count >= 3; pass++)
                {
                    float bound = pass == 0 ? z0 : z1; bool keepGreater = pass == 0; var res = new List<CV>();
                    for (int i = 0; i < poly.Count; i++)
                    {
                        var cur = poly[i]; var nxt = poly[(i + 1) % poly.Count];
                        bool inC = keepGreater ? cur.z >= bound : cur.z <= bound, inN = keepGreater ? nxt.z >= bound : nxt.z <= bound;
                        if (inC) res.Add(cur);
                        if (inC != inN) res.Add(Lerp(cur, nxt, (bound - cur.z) / (nxt.z - cur.z)));
                    }
                    poly = res;
                }
                if (poly.Count < 3) continue;
                int b0 = outV.Count; outV.AddRange(poly);
                for (int i = 1; i + 1 < poly.Count; i++) { oi.Add(b0); oi.Add(b0 + i); oi.Add(b0 + i + 1); }
            }
            subs.Add(oi);
        }
        var r = new Mesh { name = m.name + "_c2_" + (clipCount++) };
        r.indexFormat = outV.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        r.SetVertices(outV.ConvertAll(v => v.p)); r.SetNormals(outV.ConvertAll(v => v.n));
        if (ht) r.SetTangents(outV.ConvertAll(v => v.t)); if (h0) r.SetUVs(0, outV.ConvertAll(v => v.u0)); if (h1) r.SetUVs(1, outV.ConvertAll(v => v.u1)); if (hc) r.SetColors(outV.ConvertAll(v => v.c));
        r.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) r.SetTriangles(subs[s], s);
        r.RecalculateBounds();
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Models/Cab", "Car2Meshes");
        AssetDatabase.CreateAsset(r, MeshDir + "/" + r.name + ".asset");
        clipCache[key] = r; return r;
    }

    // ------------------------------------------------------------------ cloning
    static void UnpackAll(GameObject root)
    {
        for (int guard = 0; guard < 400; guard++)
        {
            GameObject pr = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) { pr = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject); break; }
            if (pr == null) return;
            PrefabUtility.UnpackPrefabInstance(pr, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
    }
    static bool Dropped(Transform t, Transform cloneRoot)
    {
        for (var x = t; x != null && x != cloneRoot; x = x.parent)
        {
            foreach (var p in DropPrefix) if (x.name.StartsWith(p)) return true;
            if (x.name.StartsWith("Powered_Bogie_")) return true;     // bogies are placed whole, below
            if (x.name == "Toilet_Module_v1") return false;
            if (x.parent != null && x.parent.name == "Toilet_Module_v1") return !KeepToilet.Contains(x.name);
        }
        return false;
    }
    static Bounds RB(Renderer r) => r.bounds;

    // Builds one window clone of car 1: window [w0,w1) in car-1 z. Returns the clone root (still in car-1 pose) and the original->clone transform map.
    static GameObject MakeWindow(GameObject src, string name, float w0, float w1, Dictionary<Transform, Transform> map, StringBuilder log)
    {
        var clone = Object.Instantiate(src); clone.name = name; UnpackAll(clone);
        var sT = new List<Transform>(src.GetComponentsInChildren<Transform>(true)); var cT = new List<Transform>(clone.GetComponentsInChildren<Transform>(true));
        if (sT.Count == cT.Count) for (int i = 0; i < sT.Count; i++) map[sT[i]] = cT[i];
        else log.AppendLine("WARN transform count mismatch " + sT.Count + " vs " + cT.Count);
        int kept = 0, gone = 0, clipped = 0;
        foreach (var r in new List<Renderer>(clone.GetComponentsInChildren<Renderer>(true)))
        {
            if (r == null) continue;
            var go = r.gameObject; bool drop = Dropped(go.transform, clone.transform); var b = RB(r);
            float lo = b.min.z, hi = b.max.z, ext = hi - lo, c = (lo + hi) * .5f;
            bool inside = lo >= w0 - .02f && hi <= w1 + .02f;
            if (!drop && !inside)
            {
                if (hi <= w0 + .001f || lo >= w1 - .001f) drop = true;
                else if (ext <= .6f) drop = !(c >= w0 && c < w1);
                else
                {
                    var mf = go.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) { mf.sharedMesh = ClipZ(mf.sharedMesh, go.transform.localToWorldMatrix, w0, w1); clipped++; }
                    else drop = true;
                }
            }
            if (drop) { gone++; KillRenderer(go); } else kept++;
        }
        foreach (var l in new List<Light>(clone.GetComponentsInChildren<Light>(true)))
        {
            if (l == null) continue;
            float z = l.transform.position.z; bool drop = Dropped(l.transform, clone.transform) || !(z >= w0 && z < w1);
            if (drop) Object.DestroyImmediate(l);
        }
        foreach (var col in new List<Collider>(clone.GetComponentsInChildren<Collider>(true)))
        {
            if (col == null) continue;
            var b = col.bounds; float c = b.center.z; bool drop = Dropped(col.transform, clone.transform) || !(c >= w0 && c < w1);
            if (drop && col.GetComponent<Renderer>() == null) Object.DestroyImmediate(col); else if (drop) Object.DestroyImmediate(col);
        }
        if (name == "Car2_RearLobby") AddLeftSide(clone, log);
        log.AppendLine("WINDOW " + name + " [" + w0 + "," + w1 + ") kept " + kept + " dropped " + gone + " clipped " + clipped);
        Prune(clone.transform);
        return clone;
    }
    // The washroom side of the module had a window; its left-hand shell and liner pieces were dropped. Turn the (window-less) right-hand pieces 180 degrees about the module's vertical axis to close that side.
    static void AddLeftSide(GameObject clone, StringBuilder log)
    {
        var tm = clone.transform.Find("Toilet_Module_v1"); if (tm == null) { log.AppendLine("WARN no Toilet_Module_v1 in lobby clone"); return; }
        var pivot = new Vector3(0f, 0f, 18.35f); int n = 0;
        foreach (var t in new List<Transform>(tm.GetComponentsInChildren<Transform>(true)))
        {
            if (t.parent != tm) continue;
            bool pick = (t.name.StartsWith("Shell_") && t.name.EndsWith("_R")) || t.name == "Wall_Upper_R" || t.name == "Vestibule_Liner_Low_L" || t.name == "Vestibule_Liner_Up_L";
            if (!pick) continue;
            var dup = Object.Instantiate(t.gameObject, tm); dup.name = t.name + "_Turned";
            var mf = dup.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null && t.name.StartsWith("Vestibule_Liner")) mf.sharedMesh = ClipZ(mf.sharedMesh, dup.transform.localToWorldMatrix, 17.5f, 19.2f);
            dup.transform.RotateAround(pivot, Vector3.up, 180f); n++;
        }
        log.AppendLine("left side pieces turned: " + n);
    }
    static void KillRenderer(GameObject go)
    {
        if (go == null) return;
        if (go.transform.childCount == 0 && go.GetComponents<Component>().Length <= 4) { Object.DestroyImmediate(go); return; }
        var r = go.GetComponent<Renderer>(); var mf = go.GetComponent<MeshFilter>(); if (r != null) Object.DestroyImmediate(r); if (mf != null) Object.DestroyImmediate(mf);
        var c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
    }
    // removes GameObjects that ended up with nothing useful (no renderer, light, collider, behaviour or children)
    static void Prune(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) Prune(t.GetChild(i));
        if (t.parent == null || t.childCount > 0) return;
        foreach (var c in t.GetComponents<Component>()) if (!(c is Transform)) return;
        Object.DestroyImmediate(t.gameObject);
    }

    static void PairUp(Transform a, Transform b, Dictionary<Transform, Transform> map)
    {
        map[a] = b; int n = Mathf.Min(a.childCount, b.childCount);
        if (a.childCount != b.childCount) Debug.LogWarning("CAR2 pairing mismatch at " + a.name);
        for (int i = 0; i < n; i++) PairUp(a.GetChild(i), b.GetChild(i), map);
    }
    static Dictionary<Transform, Transform> Compose(Dictionary<Transform, Transform> srcToRl, Dictionary<Transform, Transform> rlToFl)
    { var r = new Dictionary<Transform, Transform>(); foreach (var kv in srcToRl) if (kv.Value != null && rlToFl.TryGetValue(kv.Value, out var f)) r[kv.Key] = f; return r; }
    static T M<T>(Dictionary<Transform, Transform> m, T o) where T : Component
    {
        if (o == null) return null;
        if (!m.TryGetValue(o.transform, out var t) || t == null) return null;
        return t.GetComponent<T>();
    }
    static T[] MA<T>(Dictionary<Transform, Transform> m, T[] a) where T : Component
    { if (a == null) return null; var l = new List<T>(); foreach (var o in a) { var c = M(m, o); if (c != null) l.Add(c); } return l.ToArray(); }

    public static void Build()
    {
        var log = new StringBuilder();
        try { BuildInner(log); } catch (System.Exception e) { log.AppendLine("EXC " + e); Debug.Log(log.ToString()); EditorApplication.Exit(3); return; }
        Debug.Log(log.ToString()); EditorApplication.Exit(0);
    }

    static void BuildInner(StringBuilder log)
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var old = GameObject.Find("Car2_Intermediate"); if (old != null) Object.DestroyImmediate(old);
        var src = GameObject.Find("CabInterior_Blockout");
        src.GetComponent<CabInteriorLighting>().PruneDestroyedFixtures();   // fixtures of a previous car 2 build
        var car2 = new GameObject("Car2_Intermediate");
        var mapS = new Dictionary<Transform, Transform>(); var mapR = new Dictionary<Transform, Transform>();
        var sal = MakeWindow(src, "Car2_Saloon", SalonA, SalonB, mapS, log);
        var rl = MakeWindow(src, "Car2_RearLobby", SalonB, LobbyB, mapR, log);
        foreach (var go in new[] { sal, rl }) { foreach (var c in go.GetComponents<Component>()) if (!(c is Transform)) Object.DestroyImmediate(c); go.transform.SetParent(car2.transform, false); go.transform.position = new Vector3(0, 0, Shift); }
        // front lobby = copy of the rear lobby turned 180 degrees about the vertical axis through (0,*,FrontPivotZ)
        var fl = Object.Instantiate(rl, car2.transform); fl.name = "Car2_FrontLobby"; UnpackAll(fl);
        fl.transform.position = new Vector3(0, 0, Shift); fl.transform.rotation = Quaternion.identity;
        fl.transform.RotateAround(new Vector3(0, 0, FrontPivotZ), Vector3.up, 180f);
        var mapF = new Dictionary<Transform, Transform>(); PairUp(rl.transform, fl.transform, mapF);
        // the saloon's front end: car 1 hangs the TV, cabinets and info board on the cab-rear partition, which the saloon window (starts at 1.95) cuts off. Copy the partition panels and
        // the door header (the passage between lobby and saloon stays open) so those fittings have a wall behind them.
        foreach (var t in src.GetComponentsInChildren<Transform>(true))
            if ((t.name == "Rear_Passenger_Partition" || t.name == "Rear_Passenger_Door_Header") && t.GetComponent<Renderer>() != null)
            {
                var pc = Object.Instantiate(t.gameObject); pc.name = t.name + "_Car2"; pc.transform.SetParent(car2.transform, true); pc.transform.position += new Vector3(0, 0, Shift); pc.layer = 30; { var pr = pc.GetComponent<Renderer>(); var pm = new Material(pr.sharedMaterial); pm.name = "Partition_Lobby_Lit"; pm.EnableKeyword("_EMISSION"); pm.SetColor("_EmissionColor", new Color(.26f, .23f, .17f)); pm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; pr.sharedMaterial = pm; }
                log.AppendLine("PARTITION cloned " + t.name + " at z " + pc.transform.position.z.ToString("F2"));
            }
        {   // the partition faces the front lobby and gets no light there (it read as a black slab): one soft warm wash from the lobby ceiling
            var wl = new GameObject("Lobby_Wall_Wash"); wl.layer = 30; wl.transform.SetParent(car2.transform, true); wl.transform.position = new Vector3(0f, 1.6f, 21.45f);
            var lt = wl.AddComponent<Light>(); lt.type = LightType.Point; lt.color = new Color(1f, .84f, .62f); lt.intensity = 2.0f; lt.range = 4.0f; lt.shadows = LightShadows.None;
        }
        foreach (var t in new List<Transform>(car2.GetComponentsInChildren<Transform>(true))) if (t != null && t.name == "MainConsoleStudy") Object.DestroyImmediate(t.gameObject);   // the clones kept the console's scripts (no renderers): car 2 has no cab
        foreach (var tm in car2.GetComponentsInChildren<TextMesh>(true)) if (tm.text.StartsWith("1-")) tm.text = "2-" + tm.text.Substring(2);   // seat-row plates read car-row
        // bogies: copies of car 1's rear bogie, 4.54 m from each end (as on car 1)
        var rear = src.transform.Find("Running_Gear/Powered_Bogie_14.7");
        if (rear != null)
        {
            var bb = new Bounds(rear.position, Vector3.zero); foreach (var r in rear.GetComponentsInChildren<Renderer>(true)) bb.Encapsulate(r.bounds);
            foreach (float zc in new[] { 24.58f, 36.00f })
            {
                var g = Object.Instantiate(rear.gameObject, car2.transform); g.name = "Car2_Bogie_" + zc.ToString("F1"); UnpackAll(g);
                g.transform.position = rear.position + new Vector3(0, 0, zc - bb.center.z); g.transform.rotation = rear.rotation;
            }
        }
        // lights, light strips and diffuse-fill receivers of the clones join the car's controllers (car id 2)
        var lighting = src.GetComponent<CabInteriorLighting>(); var fill = src.GetComponent<CabDiffuseFill>();
        int fx = 0;
        foreach (var map in new[] { mapS, mapR, null })
        {
            Dictionary<Transform, Transform> m = map ?? Compose(mapR, mapF);
            var list = new List<CabInteriorLighting.Fixture>();
            foreach (var f0 in lighting.Fixtures)
            {
                var f = f0; f.light = M(m, f0.light); f.bounce = M(m, f0.bounce); f.lowerBounce = M(m, f0.lowerBounce); f.diffuser = M(m, f0.diffuser);
                f.seatFillLights = MA(m, f0.seatFillLights); f.glowLights = MA(m, f0.glowLights); f.extraEmitters = MA(m, f0.extraEmitters); f.car = 2;
                bool any = f.light != null || f.diffuser != null || (f.extraEmitters != null && f.extraEmitters.Length > 0) || (f.glowLights != null && f.glowLights.Length > 0);
                if (any) list.Add(f);
            }
            lighting.AddFixtures(list.ToArray()); fx += list.Count;
            if (fill != null) { var rc = new List<Renderer>(); foreach (var arr in new[] { fill.Receivers, fill.CellReceivers }) if (arr != null) foreach (var r0 in arr) { var r1 = M(m, r0); if (r1 != null && !rc.Contains(r1)) rc.Add(r1); } fill.AddReceivers(rc.ToArray()); }
        }
        foreach (var l in src.GetComponentsInChildren<Light>(true)) if (l.transform.position.z > 16.05f && l.transform.position.z < 19.3f) { bool inFx = false; foreach (var f0 in lighting.Fixtures) if (f0.light == l || f0.bounce == l || f0.lowerBounce == l || (f0.glowLights != null && System.Array.IndexOf(f0.glowLights, l) >= 0) || (f0.seatFillLights != null && System.Array.IndexOf(f0.seatFillLights, l) >= 0)) inFx = true; log.AppendLine("LOBBYLIGHT " + l.name + " z " + l.transform.position.z.ToString("F2") + " int " + l.intensity + " en " + l.enabled + " fixture " + inFx); }
        log.AppendLine("fixtures added " + fx + " total " + lighting.Fixtures.Length);
        Debug.Log("CAR2 renderers " + car2.GetComponentsInChildren<Renderer>(true).Length + " lights " + car2.GetComponentsInChildren<Light>(true).Length);
        {   // car number "2" on both body sides, mid-car, same lettering colour as the NF-5K mark (the livery font has no digit 2, so it is five bars)
            Material numMat = null; foreach (var r in car2.GetComponentsInChildren<Renderer>(true)) if (r.name == "Side_Number") { numMat = r.sharedMaterial; break; }
            var quads = new (float x0, float y0, float x1, float y1)[] { (0f, 0f, .68f, .17f), (0f, 0f, .17f, .58f), (0f, .42f, .68f, .58f), (.51f, .42f, .68f, 1f), (0f, .83f, .68f, 1f) };
            var vs = new List<Vector3>(); var ts = new List<int>();
            foreach (var q in quads) { int b0 = vs.Count; vs.Add(new Vector3(q.x0 - .34f, q.y0 - .5f)); vs.Add(new Vector3(q.x1 - .34f, q.y0 - .5f)); vs.Add(new Vector3(q.x1 - .34f, q.y1 - .5f)); vs.Add(new Vector3(q.x0 - .34f, q.y1 - .5f)); ts.AddRange(new[] { b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 }); }
            const string mp = "Assets/Models/Cab/Car2Meshes/Car_Number_2.asset"; var nm = AssetDatabase.LoadAssetAtPath<Mesh>(mp); if (nm == null) { nm = new Mesh(); AssetDatabase.CreateAsset(nm, mp); } else nm.Clear();
            nm.SetVertices(vs); nm.SetTriangles(ts, 0); nm.RecalculateNormals(); nm.RecalculateBounds(); EditorUtility.SetDirty(nm);
            foreach (int side in new[] { -1, 1 })
            {
                var g = new GameObject("Car_Number_2"); g.transform.SetParent(car2.transform, false); g.transform.position = new Vector3(side * 1.47f, .65f, (SalonA + SalonB) / 2f + Shift);
                g.transform.rotation = side > 0 ? Quaternion.Euler(0, -90, 0) : Quaternion.Euler(0, 90, 0); g.transform.localScale = Vector3.one * .26f;
                g.AddComponent<MeshFilter>().sharedMesh = nm; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = numMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        foreach (var t in car2.GetComponentsInChildren<Transform>(true)) if (t != null && (t.name == "Gangway_Link_Rig" || t.name == "Gangway_Stub_Door")) Object.DestroyImmediate(t.gameObject);   // clones of car 1's rig / stub
        AtoRebuildFlow.BuildGangwayLink();    // real link: car 1 rear door <-> car 2 front door
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }
}

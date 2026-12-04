using System.Collections.Generic;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the tail driving trailer (car 3): a whole copy of car 1 (cab, saloon, rear lobby with washroom) turned 180 degrees about the vertical axis, so its cab is the far end
// of the train and its gangway door faces car 2. Batch entry point: Car3Build.Build (run after AtoRebuildFlow.Run and Car2Build.Build).
//   world z of a car 1 point z  ->  60.58 - z   (car 1 gangway face 19.24 -> 41.34 = car 2 rear face 40.54 + 0.80 gap), x -> -x.
// The copy is decorative where it would otherwise duplicate singletons: cab controls, simulation drivers, interaction hub and the light controllers are stripped; its lights and
// fill receivers join car 1's controllers (car id 3), as car 2's do.
public static class Car3Build
{
    public const float PivotZ = 30.29f;   // 2 * PivotZ = 60.58

    // behaviours that own a singleton / global role (the head car already has them); everything else of the cab stays live and is rebound to the head car's engine state
    static readonly HashSet<string> Strip = new HashSet<string>
    {
        "AtoTrackVibration", "CabAtoResearchDriver", "CabContextInteraction", "CabDiffuseFill", "CabEngineState", "CabInteriorLighting", "CabInteriorReflections", "CabSimulationDriver",
        "CabStartupPointer", "GangwayLink", "GangwayWormholeFX", "PlanarMirror", "Volume", "SaloonCeilingSwitch", "HoloAction", "HoloLabelTarget", "CabChangeover", "CabConsistFollower", "SakuraGlow", "SaloonAmbientGlow", "SaloonTimetableLights", "CabDeskLamps",
    };

    public static void Build()
    {
        var log = new StringBuilder();
        try { BuildInner(log); } catch (System.Exception e) { log.AppendLine("EXC " + e); Debug.Log(log.ToString()); EditorApplication.Exit(3); return; }
        Debug.Log(log.ToString()); EditorApplication.Exit(0);
    }

    static void PairUp(Transform a, Transform b, Dictionary<Transform, Transform> map)
    {
        map[a] = b; int n = Mathf.Min(a.childCount, b.childCount);
        if (a.childCount != b.childCount) Debug.LogWarning("CAR3 pairing mismatch at " + a.name);
        for (int i = 0; i < n; i++) PairUp(a.GetChild(i), b.GetChild(i), map);
    }
    static T M<T>(Dictionary<Transform, Transform> m, T o) where T : Component
    {
        if (o == null) return null;
        if (!m.TryGetValue(o.transform, out var t) || t == null) return null;
        return t.GetComponent<T>();
    }
    static T[] MA<T>(Dictionary<Transform, Transform> m, T[] a) where T : Component
    { if (a == null) return null; var l = new List<T>(); foreach (var o in a) { var c = M(m, o); if (c != null) l.Add(c); } return l.ToArray(); }

    static void BuildInner(StringBuilder log)
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var old = GameObject.Find("Car3_Tail"); if (old != null) Object.DestroyImmediate(old);
        var src = GameObject.Find("CabInterior_Blockout");
        var lighting = src.GetComponent<CabInteriorLighting>(); var fill = src.GetComponent<CabDiffuseFill>();
        lighting.PruneDestroyedFixtures();   // fixtures of a previous car 3 build

        var clone = Object.Instantiate(src); clone.name = "Car3_Tail";
        for (int guard = 0; guard < 400; guard++)
        {
            GameObject pr = null;
            foreach (var t in clone.GetComponentsInChildren<Transform>(true)) if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) { pr = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject); break; }
            if (pr == null) break;
            PrefabUtility.UnpackPrefabInstance(pr, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        var map = new Dictionary<Transform, Transform>(); PairUp(src.transform, clone.transform, map);

        // the car 1 gangway pieces (rig / stub) are not part of this car
        foreach (var t in new List<Transform>(clone.GetComponentsInChildren<Transform>(true))) if (t != null && (t.name.StartsWith("Gangway_Link_Rig") || t.name == "Gangway_Stub_Door")) Object.DestroyImmediate(t.gameObject);

        // lights and diffuse-fill receivers join the car's controllers (car id 3), mapped before the clone's own controllers go
        var list = new List<CabInteriorLighting.Fixture>();
        foreach (var f0 in lighting.Fixtures)
        {
            var f = f0; f.light = M(map, f0.light); f.bounce = M(map, f0.bounce); f.lowerBounce = M(map, f0.lowerBounce); f.diffuser = M(map, f0.diffuser);
            f.seatFillLights = MA(map, f0.seatFillLights); f.glowLights = MA(map, f0.glowLights); f.extraEmitters = MA(map, f0.extraEmitters); f.car = 3;
            bool any = f.light != null || f.diffuser != null || (f.extraEmitters != null && f.extraEmitters.Length > 0) || (f.glowLights != null && f.glowLights.Length > 0);
            if (any) list.Add(f);
        }
        lighting.AddFixtures(list.ToArray());
        if (fill != null) { var rc = new List<Renderer>(); foreach (var arr in new[] { fill.Receivers, fill.CellReceivers }) if (arr != null) foreach (var r0 in arr) { var r1 = M(map, r0); if (r1 != null && !rc.Contains(r1)) rc.Add(r1); } fill.AddReceivers(rc.ToArray()); }

        // rebind: serialized references of the kept scripts that point at the clone's own root controllers (about to be stripped) go to the head car's controllers
        var inv = new Dictionary<Transform, Transform>(); foreach (var kv in map) inv[kv.Value] = kv.Key;
        int rebound = 0;
        foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || Strip.Contains(mb.GetType().Name)) continue;
            var so = new SerializedObject(mb); var it = so.GetIterator(); bool dirty = false;
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                var c = it.objectReferenceValue as Component; if (c == null || !Strip.Contains(c.GetType().Name) || !inv.TryGetValue(c.transform, out var o)) continue;
                var target = o.GetComponent(c.GetType()); it.objectReferenceValue = target; dirty = true; rebound++;
            }
            if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
        }
        log.AppendLine("CAR3 rebound " + rebound + " references");
        // the tail nose lights: a second exterior-lighting controller (no engine link, no review panel), driven by CabChangeover
        var rearLights = clone.GetComponent<CabExteriorLighting>();
        if (rearLights != null) { var so = new SerializedObject(rearLights); so.FindProperty("engineState").objectReferenceValue = null; so.FindProperty("reviewControls").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        foreach (var t in clone.GetComponentsInChildren<CabDrivingTarget>(true)) t.SetCabEnd(3);
        foreach (var c in clone.GetComponentsInChildren<CabStartupControls>(true)) c.PrepareInactive();
        // head car side: the changeover coordinator
        var co = src.GetComponent<CabChangeover>(); if (co == null) co = src.AddComponent<CabChangeover>();
        co.Bind(src.GetComponent<CabEngineState>(), src.GetComponent<CabExteriorLighting>(), rearLights);
        EditorUtility.SetDirty(co);
        foreach (var n in new[] { "Car2_Intermediate" }) { var g = GameObject.Find(n); if (g != null && g.GetComponent<CabConsistFollower>() == null) g.AddComponent<CabConsistFollower>(); }
        // strip the controllers / cab logic (several passes: components may depend on each other)
        int stripped = 0;
        for (int pass = 0; pass < 4; pass++)
            foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && Strip.Contains(mb.GetType().Name)) { try { Object.DestroyImmediate(mb); stripped++; } catch { } }
        clone.AddComponent<CabConsistFollower>();   // after the strip, which would take it off again
        log.AppendLine("CAR3 stripped " + stripped + " behaviours; fixtures " + list.Count);

        // turn the whole car 180 degrees about the vertical axis through (0, *, PivotZ)
        clone.transform.position = Vector3.zero; clone.transform.rotation = Quaternion.identity;
        clone.transform.RotateAround(new Vector3(0f, 0f, PivotZ), Vector3.up, 180f);

        foreach (var tm in clone.GetComponentsInChildren<TextMesh>(true)) if (tm.text.StartsWith("1-")) tm.text = "3-" + tm.text.Substring(2);   // seat-row plates read car-row
        // the car number on the sides: car 1's number is cloned, drop it
        int nums = 0;
        foreach (var r in new List<Renderer>(clone.GetComponentsInChildren<Renderer>(true))) if (r != null && r.name == "Side_Number") { log.AppendLine("SIDENUM " + r.transform.position.ToString("F2") + " parent " + r.transform.parent.name); nums++; }
        log.AppendLine("CAR3 Side_Number renderers " + nums);

        AtoRebuildFlow.BuildGangwayLink();    // links 1-2 and 2-3
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        var bb = new Bounds(clone.transform.position, Vector3.zero); bool first = true; foreach (var r in clone.GetComponentsInChildren<Renderer>(true)) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
        log.AppendLine("CAR3 bounds z " + bb.min.z.ToString("F2") + " .. " + bb.max.z.ToString("F2") + " lights " + clone.GetComponentsInChildren<Light>(true).Length);

        // the copy loses its action prompts with the stripped behaviours: put the handbrake, cabinet and hatch prompts back on both cabs
        CabHatchBuild.Run();      // reopens and saves the scene itself; safe to run again
        log.AppendLine("CAR3 cab hatches and prompts rebuilt");
    }
}

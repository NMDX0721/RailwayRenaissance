using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 0721 lighting checklist: builds the ambient vent glow strips, adds the ambient-glow component, and the exterior destination indicator beside the doors. Idempotent. Batch: LightingChecklistBuild.Apply
public static class LightingChecklistBuild
{
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        const string mpath = "Assets/Resources/Cab/Passenger_Vent_Glow.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(mpath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mpath); }
        mat.SetColor("_BaseColor", new Color(.2f, .12f, .07f)); mat.SetFloat("_Smoothness", .2f); mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; mat.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(mat);

        foreach (var g in new List<Renderer>(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))) if (g.name == "Vent_Ambient_Glow") Object.DestroyImmediate(g.gameObject);
        int n = 0;
        foreach (var slat in new List<Renderer>(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)))
        {
            if (slat.name != "Bin_Vent_Slat") continue;
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = "Vent_Ambient_Glow"; o.transform.SetParent(slat.transform.parent, false);
            o.transform.localPosition = slat.transform.localPosition + new Vector3(0, -.0035f, 0); o.transform.localRotation = slat.transform.localRotation; o.transform.localScale = new Vector3(slat.transform.localScale.x * .96f, .0015f, slat.transform.localScale.z * 1.5f);
            o.GetComponent<Renderer>().sharedMaterial = mat; o.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Object.DestroyImmediate(o.GetComponent<Collider>()); o.layer = slat.gameObject.layer; n++;
        }
        // exterior destination boards: one LED display per side with the NF-5K badge and the next station (see DestBoardBuild)
        DestBoardBuild.Run();
        // the nose lamp emitters had been swapped to the shared satin rail material (no _EMISSION keyword), so they never glowed: give them their own emissive material back
        var emat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Headlamp_Emitter.mat"); int fixedEmitters = 0;
        if (emat != null)
            foreach (var ext in Object.FindObjectsByType<CabExteriorLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(ext); var arr = so.FindProperty("emitters");
                for (int i = 0; i < arr.arraySize; i++) { var r = arr.GetArrayElementAtIndex(i).objectReferenceValue as Renderer; if (r != null && r.sharedMaterial != emat) { r.sharedMaterial = emat; EditorUtility.SetDirty(r); fixedEmitters++; } }
            }
        Debug.Log("CHECKLIST emitters re-materialed " + fixedEmitters);
        var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        if (lighting != null && lighting.GetComponent<SaloonAmbientGlow>() == null) lighting.gameObject.AddComponent<SaloonAmbientGlow>();
        if (lighting != null && lighting.GetComponent<SaloonAmbientGlow>() != null) { var gso = new SerializedObject(lighting.GetComponent<SaloonAmbientGlow>()); gso.FindProperty("color").colorValue = new Color(1f, .42f, .16f); gso.FindProperty("strength").floatValue = .22f; gso.ApplyModifiedPropertiesWithoutUndo(); }
        Extras(lighting, emat);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
        Debug.Log("CHECKLIST vent glow strips " + n);
        EditorApplication.Exit(0);
    }

    // timetable-following saloon lights, instrument zones + dial backlight, cab desk lamps (timetable / writing board), ditch lights on the head nose. Idempotent.
    static void Extras(CabInteriorLighting lighting, Material emitterMat)
    {
        if (lighting == null) return;
        if (lighting.GetComponent<SaloonTimetableLights>() == null) lighting.gameObject.AddComponent<SaloonTimetableLights>();
        if (lighting.GetComponent<CabDeskLamps>() == null) lighting.gameObject.AddComponent<CabDeskLamps>();
        // instrument zones: console / panel (hood light 0 = console, hood light 1 and the visor strip = panel)
        var fx = lighting.Fixtures; int zoned = 0;
        for (int i = 0; i < fx.Length; i++)
        {
            if (fx[i].circuit != InteriorLightCircuit.Instrument || fx[i].diffuser == null) continue;
            fx[i].zone = fx[i].diffuser.name.Contains("Hood_Light_0") ? 0 : 1; zoned++;
        }
        EditorUtility.SetDirty(lighting);
        // dial faces: emissive keyword on their (shared) materials + register the renderers for the third zone
        var dials = new List<Renderer>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool cab = r.bounds.center.z < 2.6f || r.bounds.center.z > 58f; if (!cab) continue;
            if (!(r.name == "Dial_Face" || r.name.EndsWith("_Dial"))) continue;
            var m = r.sharedMaterial; if (m == null) continue;
            m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; m.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(m); dials.Add(r);
        }
        lighting.SetDialRenderers(dials.ToArray());
        // desk lamps + ditch lights belong to car 1 (car 3 gets them from its clone)
        var root = GameObject.Find("CabInterior_Blockout"); var lampMat = emitterMat;
        foreach (var o in new List<Transform>(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)))
            if (o != null && o.position.z < 10f && (o.name == "Timetable_Lamp" || o.name == "Writing_Lamp" || o.name.StartsWith("Ditch_Lamp_"))) Object.DestroyImmediate(o.gameObject);
        int layer = root != null ? root.layer : 0;
        foreach (var (name, z) in new[] { ("Timetable_Lamp", -.075f), ("Writing_Lamp", .04f) })
        {
            var g = new GameObject(name); g.layer = layer; g.transform.SetParent(root.transform, false); g.transform.position = new Vector3(-.98f, 1.02f, z);
            var head = GameObject.CreatePrimitive(PrimitiveType.Cylinder); head.name = name + "_Head"; head.transform.SetParent(g.transform, false); head.layer = layer;
            head.transform.localScale = new Vector3(.05f, .012f, .05f); head.transform.localPosition = Vector3.zero; Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = lampMat; head.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var arm = GameObject.CreatePrimitive(PrimitiveType.Cylinder); arm.name = name + "_Arm"; arm.transform.SetParent(g.transform, false); arm.layer = layer;
            arm.transform.localScale = new Vector3(.01f, .05f, .01f); arm.transform.localPosition = new Vector3(-.06f, .045f, 0); arm.transform.localRotation = Quaternion.Euler(0, 0, 30); Object.DestroyImmediate(arm.GetComponent<Collider>());
            arm.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Headlamp_Rubber.mat") ?? lampMat;
            var lo = new GameObject(name + "_Light"); lo.layer = layer; lo.transform.SetParent(g.transform, false); lo.transform.localPosition = new Vector3(0, -.01f, 0);
            lo.transform.rotation = Quaternion.LookRotation(new Vector3(-.12f, -1f, 0f).normalized, Vector3.right);
            var l = lo.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 85; l.innerSpotAngle = 40; l.range = 1.3f; l.intensity = 0; l.enabled = false; l.color = new Color(1f, .82f, .58f); l.shadows = LightShadows.None; l.cullingMask = ~0;
        }
        // ditch lights: two low lamps on the head nose
        var ext = root != null ? root.GetComponent<CabExteriorLighting>() : null; var dl = new List<Light>(); var de = new List<Renderer>();
        foreach (int side in new[] { -1, 1 })
        {
            var g = new GameObject("Ditch_Lamp_" + (side < 0 ? "L" : "R")); g.layer = layer; g.transform.SetParent(root.transform, false); g.transform.position = new Vector3(side * .52f, .52f, -.775f);
            var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder); lens.name = "Ditch_Lens"; lens.transform.SetParent(g.transform, false); lens.layer = layer;
            lens.transform.localScale = new Vector3(.09f, .012f, .09f); lens.transform.localRotation = Quaternion.Euler(90, 0, 0); Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.GetComponent<Renderer>().sharedMaterial = lampMat; lens.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lo = new GameObject("Ditch_Light"); lo.layer = layer; lo.transform.SetParent(g.transform, false); lo.transform.localPosition = new Vector3(0, 0, -.03f);
            lo.transform.rotation = Quaternion.LookRotation(new Vector3(side * .1f, -.32f, -1f).normalized);
            var l = lo.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 70; l.innerSpotAngle = 30; l.range = 45; l.intensity = 0; l.enabled = false; l.shadows = LightShadows.None; l.cullingMask = ~0;
            dl.Add(l); de.Add(lens.GetComponent<Renderer>());
        }
        if (ext != null) { ext.SetDitchLights(dl.ToArray(), de.ToArray()); EditorUtility.SetDirty(ext); }
        Debug.Log("CHECKLIST extras zoned=" + zoned + " dials=" + dials.Count + " ditch=" + dl.Count);
    }
}

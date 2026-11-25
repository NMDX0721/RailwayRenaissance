using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RailwayRenaissance.Cab;

// Targeted brightness lift for the night saloon (seats, luggage bins, walls) without re-running the full relight. Batch: CabinLift.Apply
public static class CabinLift
{
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/URP/NF5KLightingVolume.asset");
        if (profile != null && profile.TryGet<ColorAdjustments>(out var ca)) { ca.postExposure.Override(-.05f); EditorUtility.SetDirty(profile); }
        var tm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Woven_Teal.mat");
        if (tm != null) { tm.SetColor("_EmissionColor", new Color(.075f, .21f, .20f)); EditorUtility.SetDirty(tm); }
        foreach (var kv in new[] { ("Passenger_Bin_Inner", new Color(.34f, .31f, .27f), new Color(.075f, .068f, .058f)), ("Passenger_Bin_Seam", new Color(.34f, .32f, .28f), new Color(.06f, .055f, .05f)), ("Passenger_Bin_Panel", new Color(.66f, .63f, .57f), new Color(.08f, .075f, .065f)) })
        {
            var bm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + kv.Item1 + ".mat");
            if (bm == null) { Debug.Log("LIFT missing " + kv.Item1); continue; }
            bm.SetColor("_BaseColor", kv.Item2); bm.EnableKeyword("_EMISSION"); bm.SetColor("_EmissionColor", kv.Item3); bm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(bm);
        }
        int n = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l.name.StartsWith("Saloon_Rack_Fill_")) { l.range = 2.8f; l.color = new Color(1f, .93f, .82f) * .6f; n++; }
            else if (l.name.StartsWith("Saloon_Wall_Wash_")) { l.range = 3.2f; n++; }
            else if (l.name.StartsWith("Saloon_Seat_Fill_")) { l.range *= 1.25f; n++; }
            EditorUtility.SetDirty(l);
        }
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>(); if (fill != null) { fill.SaloonLampFill = 2.4f; EditorUtility.SetDirty(fill); }
        var lighting = Object.FindAnyObjectByType<CabInteriorLighting>();
        var fx = lighting.Fixtures; for (int i = 0; i < fx.Length; i++) { fx[i].glowIntensity *= 1.8f; fx[i].bounceIntensity *= 1.8f; fx[i].lowerBounceIntensity *= 1.8f; }
        lighting.Configure(lighting.GetComponentInChildren<CabEngineState>(), fx);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes();
        Debug.Log("LIFT lights touched " + n);
        EditorApplication.Exit(0);
    }
}

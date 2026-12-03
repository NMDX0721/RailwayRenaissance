using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Gives the cab displays their own screen material, makes the ATC display live, and moves the instrument hood lamp that stood
// in front of it out to the side. Safe to run again. Batch: -executeMethod CabScreenApply.Run -quit
public static class CabScreenApply
{
    const string MaterialPath = "Assets/Resources/Cab/CabRear_Screen.mat";
    const float Clear = .075f;      // gap left between the screen's edge and the lamp

    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/CabRear_AtlasGlow.mat");
        var shader = Shader.Find("RailwayRenaissance/CabScreen");
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, MaterialPath); }
        material.shader = shader; material.SetTexture("_BaseMap", glow.GetTexture("_BaseMap")); EditorUtility.SetDirty(material);

        int screens = 0, lamps = 0;
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (renderer.name != "Atc__Screen" && renderer.name != "HangMon__Screen" && renderer.name != "RearMonitor__Screen") continue;
            var materials = renderer.sharedMaterials;
            int index = System.Array.FindIndex(materials, m => m == glow || m == material); if (index < 0) continue;
            materials[index] = material; renderer.sharedMaterials = materials; screens++;
            // the face's own rectangle in the atlas, read from the mesh
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh; var uv = mesh.uv; var used = mesh.GetTriangles(index);
            var min = used.Aggregate(Vector2.one, (a, i) => Vector2.Min(a, uv[i])); var max = used.Aggregate(Vector2.zero, (a, i) => Vector2.Max(a, uv[i]));
            var rect = new Vector4(min.x, min.y, max.x - min.x, max.y - min.y);
            var block = new MaterialPropertyBlock(); block.SetVector("_Rect", rect); renderer.SetPropertyBlock(block, index);
            Debug.Log("SCREENAPPLY " + renderer.name + " rect " + rect.ToString("F4"));
            if (renderer.name != "Atc__Screen") continue;
            var live = renderer.GetComponent<CabAtcDisplay>() ?? renderer.gameObject.AddComponent<CabAtcDisplay>();
            live.faceRect = rect; live.materialIndex = index; EditorUtility.SetDirty(live);
            lamps += MoveLamp(renderer);
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        Debug.Log("SCREENAPPLY screens " + screens + " lamps moved " + lamps);
    }

    static int MoveLamp(Renderer screen)
    {
        var vehicle = screen.transform.parent.parent;       // vehicle / CabRear_Group_Atc / Atc__Screen
        var lamp = vehicle.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Instrument_Hood_Light_1"); if (lamp == null) return 0;
        var centre = vehicle.InverseTransformPoint(screen.bounds.center);
        var at = vehicle.InverseTransformPoint(lamp.position);
        float half = screen.bounds.extents.x + .045f + Clear, offset = at.x - centre.x;
        if (Mathf.Abs(offset) >= half - .002f) return 0;                                 // already clear
        float side = offset >= 0f ? 1f : -1f, shift = centre.x + side * half - at.x;
        var world = vehicle.TransformVector(new Vector3(shift, 0f, 0f));
        var parts = lamp.parent.Cast<Transform>().Where(t => t == lamp || t.name.StartsWith("Hood_Arm_1_") || t.name.StartsWith("Instrument_Lamp_Mount_1")).ToArray();
        foreach (var part in parts) { part.position += world; EditorUtility.SetDirty(part); }
        Debug.Log("SCREENAPPLY lamp in " + vehicle.name + " moved " + shift.ToString("F3") + " with " + string.Join(",", parts.Select(p => p.name)));
        return 1;
    }
}

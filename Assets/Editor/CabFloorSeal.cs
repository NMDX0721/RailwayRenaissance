using System.Collections.Generic;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Closes the ~5 cm slot between the cab floor edge (x = +-1.40) and the lower shell (x = +-1.45, starting at y .02) in both cabs: a flat strip plus a low kick skirting. Idempotent. Batch: CabFloorSeal.Run
public static class CabFloorSeal
{
    const string MatPath = "Assets/Materials/ATO/Cab_Floor_Seal.mat";

    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Debug.Log("CABSEAL cabs " + Apply());
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
    }

    internal static int Apply()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, MatPath); }
        mat.SetColor("_BaseColor", new Color(.07f, .07f, .075f)); mat.SetFloat("_Smoothness", .15f); EditorUtility.SetDirty(mat);
        var floors = new List<MeshRenderer>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.name == "Floor" && Mathf.Abs(r.bounds.size.z - 2.4f) < .05f && r.bounds.size.x > 2.7f) floors.Add(r);
        var added = new List<Renderer>();
        foreach (var f in floors)
        {
            var parent = f.transform.parent;
            var old = parent.Find("Floor_Edge_Seal"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Floor_Edge_Seal"); group.layer = 30; group.transform.SetParent(parent, false);
            var b = f.bounds; float inward = b.center.z < 30f ? 1f : -1f;   // +1 head cab (nose towards -z), -1 tail cab
            float nose = inward > 0 ? b.min.z : b.max.z, back = inward > 0 ? b.max.z : b.min.z;
            float z0 = nose + inward * .30f, zc = (z0 + back) * .5f, len = Mathf.Abs(back - z0);   // stop short of the rounded nose corners
            foreach (int s in new[] { -1, 1 })
            {
                void Part(string n, float x, float y, Vector3 size)
                {
                    var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = n + (s > 0 ? "_R" : "_L"); o.layer = 30;
                    Object.DestroyImmediate(o.GetComponent<Collider>());
                    o.transform.position = new Vector3(b.center.x + s * x, y, zc); o.transform.localScale = size; o.transform.SetParent(group.transform, true);
                    var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; added.Add(r);
                }
                Part("Seal_Strip", 1.43f, b.max.y - .012f, new Vector3(.08f, .02f, len));
                Part("Seal_Skirting", 1.4525f, b.max.y + .012f, new Vector3(.025f, .05f, len));
            }
        }
        var fill = Object.FindAnyObjectByType<CabDiffuseFill>();
        if (fill != null) { fill.AddReceivers(added.ToArray()); EditorUtility.SetDirty(fill); }
        return floors.Count;
    }
}

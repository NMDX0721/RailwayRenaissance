using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Replaces the plain white wall plates (Route_Map) at the saloon ends with a lit line-diagram display, and removes the broken TextMesh label that sat on them.
public static class RouteMapScreen
{
    const string TexPath = "Assets/Textures/Passenger/RouteMap_Screen.png", MatPath = "Assets/Resources/Cab/Saloon_RouteMap_Screen.mat";

    public static void Apply() { ApplyInOpenScene(true); EditorApplication.Exit(0); }

    public static int ApplyInOpenScene(bool reopen)
    {
        AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceUpdate);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, MatPath); }
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", .6f); m.SetFloat("_Metallic", 0f);
        m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", Color.white * .9f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(m);
        var scene = reopen ? EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath) : EditorSceneManager.GetActiveScene();
        int n = 0, t = 0; var kill = new System.Collections.Generic.List<GameObject>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (r.name != "Route_Map") continue;
            r.sharedMaterial = m; n++; var par = r.transform.parent;
            if (par != null) foreach (var tm in par.GetComponentsInChildren<TextMesh>(true)) if (tm.text.Contains("分水岭") && !kill.Contains(tm.gameObject)) kill.Add(tm.gameObject);
        }
        foreach (var g in kill) { Object.DestroyImmediate(g); t++; }
        Debug.Log("ROUTEMAP screens " + n + " labels removed " + t);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        return n;
    }
}

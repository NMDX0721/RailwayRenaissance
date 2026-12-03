using UnityEditor;
using UnityEngine;

// Door-leaf white panel toned down (material asset); the bellows/flange changes live in AtoRebuildFlow.BuildGangwayLink and apply when Car3Build / Car2Build rebuild the links. Batch: GangwayFix.Run
public static class GangwayFix
{
    public static void Run()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Rear_Door_White.mat");
        if (m != null) { m.SetColor("_BaseColor", new Color(.50f, .51f, .50f)); m.SetFloat("_Smoothness", .20f); EditorUtility.SetDirty(m); }
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}

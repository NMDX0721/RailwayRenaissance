
using System;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class MouseCrewPracticeAssets
{
    const string Source="Assets/Prefabs/World/SongqiaoRadio/WF_Songqiao_BroadcastCorner.prefab";
    const string Target="Assets/Resources/World/MouseCrew/PracticeRadio.prefab";

    [MenuItem("Railway/Characters/Mouse crew/Build isolated practice radio")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode first.");
        var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if(!src||!src.transform.Find("Oversized_button"))
            throw new InvalidOperationException("The exact Songqiao radio button marker is missing.");
        var detached=Object.Instantiate(src);
        try
        {
            detached.name="PracticeRadio";
            foreach(var col in detached.GetComponentsInChildren<Collider>(true))col.enabled=false;
            if(detached.GetComponentsInChildren<MonoBehaviour>(true).Length!=0 ||
                detached.GetComponentsInChildren<AudioSource>(true).Length!=0 ||
                detached.GetComponentsInChildren<Light>(true).Length!=0)
                throw new InvalidOperationException("Only the isolated radio's meshes and materials can be used.");
            if(!PrefabUtility.SaveAsPrefabAsset(detached,Target))
                throw new InvalidOperationException("Radio copy was not written.");
        }
        finally {Object.DestroyImmediate(detached);}
    }
}


#if UNITY_EDITOR
using System;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEditor;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace RailwayRenaissance.AkariHairReview
{
    public static class AkariFHCombinedMenu
    {
        const string Item="Railway/Characters/Akari/FH front and rear hair physics (Play only)";
        const string Both="Assets/Developer/CharacterReview/AkariHairTogether/";
        const string F1="Assets/Developer/CharacterReview/AkariFringeF1/";
        const string Source="Assets/Models/Characters/Akari/Akari_Meshy.fbx";
        static AkariFHCombinedOptIn lease;
        [MenuItem(Item,true)]
        static bool Eligible()
        {
            UnityEditor.Menu.SetChecked(Item,lease&&lease.Active);
            return EditorApplication.isPlaying&&Obj.FindObjectsByType<AkariDispatcherMotion>(FindObjectsInactive.Exclude).Length==1;
        }
        [MenuItem(Item,false,131)]
        public static void Toggle()
        {
            if(!Eligible())throw new InvalidOperationException("Use original Akari inspection entry in Play mode.");
            if(lease&&lease.Active){lease.Stop();Obj.Destroy(lease);lease=null;UnityEditor.Menu.SetChecked(Item,false);return;}
            if(lease){Obj.Destroy(lease);lease=null;}
            var actor=Obj.FindAnyObjectByType<AkariDispatcherMotion>();
            if(!actor||!actor.Actor)throw new InvalidOperationException("Missing original Akari inspection actor.");
            var raw=actor.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if(!asset||raw.Length!=1||!raw[0].enabled||
              raw[0].sharedMesh!=asset.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single().sharedMesh)
                throw new InvalidOperationException("Turn off F1, H1 or wardrobe preview first; combined option expects the original inspection renderer.");
            TextAsset Load(string k)=>AssetDatabase.LoadAssetAtPath<TextAsset>(k);
            lease=actor.gameObject.AddComponent<AkariFHCombinedOptIn>();lease.hideFlags=HideFlags.DontSave;
            try
            {
                lease.StartLease(actor,raw[0],Load(Both+"AkariFH_NativePartition.bytes"),Load(Both+"AkariFH_NativeRearSeam.bytes"),
                     Load(F1+"F1Ownership.bytes"),Load(F1+"F1Seams.bytes"),Load(F1+"F1Weights.bytes"));
                UnityEditor.Menu.SetChecked(Item,true);
            }
            catch{lease.Stop();Obj.Destroy(lease);lease=null;UnityEditor.Menu.SetChecked(Item,false);throw;}
        }
        [InitializeOnLoadMethod] static void Cleanup()=>EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.ExitingPlayMode)return;
            if(lease)lease.Stop();lease=null;UnityEditor.Menu.SetChecked(Item,false);
        };
    }
}
#endif

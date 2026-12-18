#if UNITY_EDITOR
using System;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEditor;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace RailwayRenaissance.AkariHairReview
{
    public static class AkariH1OptInMenu
    {
        const string Menu="Railway/Characters/Akari/H1 rear hair physics (Play only)";
        const string Source="Assets/Developer/CharacterReview/AkariRearHairH1/Akari_RearHair_H1.fbx";
        const string Original="Assets/Models/Characters/Akari/Akari_Meshy.fbx";
        static AkariH1OptInLease lease;
        [MenuItem(Menu,true)]
        static bool CanToggle()=>EditorApplication.isPlaying&&
            Obj.FindObjectsByType<AkariDispatcherMotion>(FindObjectsInactive.Exclude).Length==1;
        [MenuItem(Menu,false,129)]
        public static void Toggle()
        {
            if(!CanToggle())throw new InvalidOperationException("Enter Play mode and use the original Akari station inspection entry first.");
            if(lease)
            {
                // Disable before Destroy so a rapid toggle still releases the spring/material this frame.
                lease.StopLease();Obj.Destroy(lease);lease=null;UnityEditor.Menu.SetChecked(Menu,false);return;
            }
            var actor=Obj.FindAnyObjectByType<AkariDispatcherMotion>();
            if(!actor||!actor.Actor)throw new InvalidOperationException("No live Akari review actor.");
            var renderers=actor.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            var candidate=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if(!source||!candidate||renderers.Length!=1||!renderers[0].enabled||
                renderers[0].sharedMesh!=source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single().sharedMesh)
                throw new InvalidOperationException("H1 needs the original review mesh. Exit any wardrobe or other hair review first.");
            lease=actor.gameObject.AddComponent<AkariH1OptInLease>();lease.hideFlags=HideFlags.DontSave;
            try{lease.StartLease(actor,renderers[0],candidate);UnityEditor.Menu.SetChecked(Menu,true);}
            catch{lease.StopLease();Obj.Destroy(lease);lease=null;UnityEditor.Menu.SetChecked(Menu,false);throw;}
        }
        [InitializeOnLoadMethod]
        static void TrackPlayExit()
        {
            EditorApplication.playModeStateChanged += state=>{
                if(state!=PlayModeStateChange.ExitingPlayMode)return;
                if(lease)lease.StopLease();
                lease=null;UnityEditor.Menu.SetChecked(Menu,false);
            };
        }
    }
}
#endif

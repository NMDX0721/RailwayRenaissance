#if UNITY_EDITOR
using System;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEditor;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace RailwayRenaissance.AkariHairReview
{
    // Adjacent to the existing H1 option. Each optional mode independently demands the original
    // intact R10 actor, so neither F1 nor H1 can acquire the other's active renderer.
    public static class AkariF1OptInMenu
    {
        const string Item="Railway/Characters/Akari/F1 fringe physics (Play only)";
        const string Dir="Assets/Developer/CharacterReview/AkariFringeF1/";
        const string Original="Assets/Models/Characters/Akari/Akari_Meshy.fbx";
        static AkariF1OptInLease lease;
        [MenuItem(Item,true)]
        static bool CanToggle()
        {
            UnityEditor.Menu.SetChecked(Item,lease&&lease.Active);
            return EditorApplication.isPlaying&&Obj.FindObjectsByType<AkariDispatcherMotion>(FindObjectsInactive.Exclude).Length==1;
        }
        [MenuItem(Item,false,130)]
        public static void Toggle()
        {
            if(!CanToggle())throw new InvalidOperationException("Open the original Akari station inspector in Play first.");
            if(lease&&lease.Active){lease.Stop();Obj.Destroy(lease);lease=null;UnityEditor.Menu.SetChecked(Item,false);return;}
            if(lease){Obj.Destroy(lease);lease=null;}
            var root=Obj.FindAnyObjectByType<AkariDispatcherMotion>();
            if(!root||!root.Actor)throw new InvalidOperationException("Original station Akari missing.");
            if(root.GetComponents<MonoBehaviour>().Any(m=>m&&m.GetType().Name=="AkariH1OptInLease"&&m.isActiveAndEnabled))
                throw new InvalidOperationException("Please turn off the existing H1 rear hair preview before opening F1.");
            var now=root.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var baseModel=AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            if(!baseModel||now.Length!=1||!now[0].enabled||now[0].sharedMesh!=baseModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single().sharedMesh)
                throw new InvalidOperationException("F1 is inspection-only and mutually exclusive with H1 or wardrobe previews.");
            var owner=AssetDatabase.LoadAssetAtPath<TextAsset>(Dir+"F1Ownership.bytes");
            var seam=AssetDatabase.LoadAssetAtPath<TextAsset>(Dir+"F1Seams.bytes");
            var weights=AssetDatabase.LoadAssetAtPath<TextAsset>(Dir+"F1Weights.bytes");
            lease=root.gameObject.AddComponent<AkariF1OptInLease>();lease.hideFlags=HideFlags.DontSave;
            try{lease.StartLease(root,now[0],owner,seam,weights);UnityEditor.Menu.SetChecked(Item,true);}
            catch{lease.Stop();Obj.Destroy(lease);lease=null;UnityEditor.Menu.SetChecked(Item,false);throw;}
        }
        [InitializeOnLoadMethod]
        static void Cleanup()=>EditorApplication.playModeStateChanged += state=>{
            if(state!=PlayModeStateChange.ExitingPlayMode)return;
            if(lease)lease.Stop();lease=null;UnityEditor.Menu.SetChecked(Item,false);
        };
    }
}
#endif

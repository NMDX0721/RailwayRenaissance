#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEngine;

namespace RailwayRenaissance.AkariHairReview
{
    [DefaultExecutionOrder(3100)]
    public sealed class AkariH1OptInLease : MonoBehaviour
    {
        SkinnedMeshRenderer original;
        AkariDispatcherMotion actor;
        Material r10;
        readonly List<SkinnedMeshRenderer> parts=new List<SkinnedMeshRenderer>(2);
        MaterialPropertyBlock r10Block;
        AkariH1OptInRearMotion tail;
        bool ownsOriginal;
        bool installed;
        public bool Active=>installed;

        public void StartLease(AkariDispatcherMotion root,SkinnedMeshRenderer raw, GameObject verifiedModel)
        {
            if(installed||!root||!root.Actor||!raw||!raw.enabled||!verifiedModel)throw new InvalidOperationException("Fresh original Akari inspection instance required");
            actor=root;original=raw;r10=raw.sharedMaterial;
            var animator=root.Actor;
            var spring=animator.GetComponent<CharacterSpringBone>();
            if(!spring||!spring.enabled||spring.ChainCount!=1||!r10||r10.shader.name!="Hidden/RailwayRenaissance/AkariBlinkForeheadPreview"
               ||!raw.TryGetComponent<AkariBlinkPreview>(out var eye)||!eye.ForeheadReady||raw.sharedMesh.vertexCount!=183681)
                throw new InvalidOperationException("Unmodified R7/R10 preview and its single original rear spring required");
            var names=new[]{"Akari_HeadBodyAndFixedHair","Akari_RearHair_DynamicLayer"};
            var expected=new[]{270761,17239};
            var split=verifiedModel.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bones=raw.bones.ToDictionary(b=>b.name);
            try
            {
                if(split.Length!=2)throw new InvalidOperationException("H1 package requires both exact layers");
                for(int i=0;i<names.Length;i++)
                {
                    var src=split.Single(x=>x.name==names[i]);var mesh=src.sharedMesh;
                    if(mesh.subMeshCount!=1||mesh.GetIndexCount(0)!=expected[i]*3||mesh.blendShapeCount!=0||
                       Vector3.Distance(src.transform.localScale,raw.transform.localScale)>.0001f||
                       Vector3.Distance(src.transform.localPosition,raw.transform.localPosition)>.0001f||
                       Quaternion.Angle(src.transform.localRotation,raw.transform.localRotation)>.025f)
                        throw new InvalidOperationException("H1 import signature differs");
                    var go=new GameObject(names[i]+" [H1 opt-in only]"){hideFlags=HideFlags.DontSave,layer=raw.gameObject.layer};
                    var sm=go.AddComponent<SkinnedMeshRenderer>();parts.Add(sm);sm.enabled=false;
                    go.transform.SetParent(raw.transform.parent,false);
                    go.transform.SetLocalPositionAndRotation(raw.transform.localPosition,raw.transform.localRotation);
                    go.transform.localScale=raw.transform.localScale;
                    sm.sharedMesh=mesh;sm.sharedMaterial=r10;sm.bones=src.bones.Select(b=>bones[b.name]).ToArray();
                    sm.rootBone=bones[src.rootBone.name];sm.localBounds=raw.localBounds;
                    sm.updateWhenOffscreen=i==0&&raw.updateWhenOffscreen;
                    sm.quality=SkinQuality.Bone4;sm.shadowCastingMode=raw.shadowCastingMode;sm.receiveShadows=raw.receiveShadows;
                }
                r10Block=new MaterialPropertyBlock();MirrorEyelids();
                tail=gameObject.AddComponent<AkariH1OptInRearMotion>();
                tail.Bind(animator,root.transform,spring);
                ownsOriginal=true;raw.enabled=false;
                foreach(var p in parts)p.enabled=true;
                installed=true;
            }
            catch { StopLease(); throw; }
        }
        void MirrorEyelids()
        {
            original.GetPropertyBlock(r10Block);
            foreach(var point in parts)
            {
                point.SetPropertyBlock(r10Block);
                point.SetPropertyBlock(r10Block,0);
            }
        }
        void LateUpdate()
        {
            if(!installed)return;
            if(!actor||!actor.Actor||!original||original.enabled||original.sharedMaterial!=r10||
               actor.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s!=original&&!parts.Contains(s)))
            {
                // Do not keep fighting another preview system.
                // If a foreign candidate is actively replacing the body's renderer, it owns visibility now.
                if(actor&&actor.Actor&&actor.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Any(s=>s!=original&&!parts.Contains(s)&&s.enabled))ownsOriginal=false;
                StopLease();
                return;
            }
            MirrorEyelids();
        }
        public void StopLease()
        {
            installed=false;
            if(tail){tail.enabled=false;Destroy(tail);tail=null;}
            foreach(var p in parts)if(p){p.enabled=false;Destroy(p.gameObject);}
            parts.Clear();
            if(ownsOriginal&&original)original.enabled=true;
            ownsOriginal=false;
        }
        void OnDisable(){StopLease();}
        void OnDestroy(){StopLease();}
    }
}
#endif

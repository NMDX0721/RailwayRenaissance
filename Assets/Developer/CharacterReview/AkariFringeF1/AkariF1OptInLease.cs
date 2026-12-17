#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using RailwayRenaissance.Characters;

namespace RailwayRenaissance.AkariHairReview
{
    [DefaultExecutionOrder(3120)]
    public sealed class AkariF1OptInLease : MonoBehaviour
    {
        AkariDispatcherMotion actor;
        SkinnedMeshRenderer source;
        Material original;
        MaterialPropertyBlock r10Block;
        AkariF1ForelockInertia motion;
        AkariF1NativeBoneTransfer transfer;
        readonly List<SkinnedMeshRenderer> layers=new List<SkinnedMeshRenderer>(2);
        readonly List<Mesh> owned=new List<Mesh>(3);
        bool ownsVisibility,active;
        public bool Active=>active;
        static string Hash(byte[] data)
        {
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        static string IndexHash(int[] i)
        {
            byte[] b=new byte[i.Length*4];Buffer.BlockCopy(i,0,b,0,b.Length);return Hash(b);
        }
        public void StartLease(AkariDispatcherMotion root,SkinnedMeshRenderer raw,TextAsset owner,TextAsset seam,TextAsset weights)
        {
            if(!root||!raw||!raw.enabled||!root.Actor||active||!owner||!seam||!weights)throw new Exception("Original inspection actor required.");
            actor=root;source=raw;original=source.sharedMaterial;
            var skin=source.sharedMesh;
            if(!skin||skin.vertexCount!=183681||skin.blendShapeCount!=0||skin.subMeshCount!=1)
                throw new Exception("F1 original native inspection mesh topology mismatch (must be one submesh without morphs).");
            if(!original||original.shader.name!="Hidden/RailwayRenaissance/AkariBlinkForeheadPreview")
                throw new Exception("F1 original renderer is not the inspected R10 shader instance.");
            if(!source.TryGetComponent<AkariBlinkPreview>(out var blink)||!blink.ForeheadReady)
                throw new Exception("F1 original renderer has no compatible R7/R10 bridge.");
            // Query the actual Editor-side buffer access used by Staged01. The unmodified
            // imported FBX has Read/Write disabled for player builds; do not flip its importer.
            int[] indices;
            try
            {
                using var view=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(skin);
                if(view.Length!=1||view[0].vertexCount!=183681||view[0].subMeshCount!=1)
                    throw new Exception("Editor inspection returned an unexpected native mesh view.");
                indices=skin.GetIndices(0);
                if(indices.Length!=864000)throw new Exception("Editor inspection did not return original triangle indices.");
                Debug.Log($"AKARI_F1_OPTIN_EDITOR_SOURCE_VIEW vertexCount={view[0].vertexCount} indices={indices.Length} playerReadable={skin.isReadable}");
            }
            catch(Exception ex){throw new InvalidOperationException("This Unity Editor session could not inspect the original native buffer; original renderer left untouched.",ex);}
            byte[] labels=owner.bytes, seams=seam.bytes, w=weights.bytes;
            if(IndexHash(indices)!="89554D0235458E79CB40D4F56E1367E8143A6793FDA64869ECC6FC990AEA2709"||
               Hash(labels)!="72BE9EB9172FDF91A1B82918384C04625F74186EBE71DFEC29BF7EE9427A3A2C"||
               Hash(seams)!="66B2FB203D9B47E004F8BB9DEAEF0B310C7645BED27316614543FE71B0764F94"||
               labels.Length!=288000||seams.Length!=1450*4)
                throw new Exception("F1 native import identity or exact partition changed.");
            var seamIds=new int[1450];Buffer.BlockCopy(seams,0,seamIds,0,seams.Length);
            var si=new HashSet<int>(seamIds);
            if(si.Count!=1450)throw new Exception("Missing native seam anchors");
            try
            {
                var fixedIdx=new List<int>(191852*3);var fringeIdx=new List<int>(96148*3);
                for(int i=0;i<labels.Length;i++)
                {
                    var list=labels[i]==1?fringeIdx:fixedIdx;
                    list.Add(indices[i*3]);list.Add(indices[i*3+1]);list.Add(indices[i*3+2]);
                }
                if(fixedIdx.Count!=191852*3||fringeIdx.Count!=96148*3)throw new Exception("Invalid F1 two-layer partition.");
                var body=AkariF1CompactStreams.Pack(skin,fixedIdx,"F1 stable shape [review]");owned.Add(body.Mesh);
                var front=AkariF1CompactStreams.Pack(skin,fringeIdx,"F1 compressed precursor [review]");owned.Add(front.Mesh);
                if(seamIds.Count(i=>body.NewForOld[i]>=0&&front.NewForOld[i]>=0)!=971)throw new Exception("Wrong actual shared seam topology.");
                transfer=AkariF1NativeBoneTransfer.Build(w,source,front,si);owned.Add(transfer.Mesh);
                if(front.Mesh){Destroy(front.Mesh);owned.Remove(front.Mesh);} // release reconstruction intermediate on same frame
                Mesh[] meshes={body.Mesh,transfer.Mesh};
                for(int i=0;i<2;i++)
                {
                    var o=new GameObject(i==0?"F1 fixed body [optional review]":"F1 live fringe [optional review]"){hideFlags=HideFlags.DontSave,layer=source.gameObject.layer};
                    var tr=o.transform;tr.SetParent(source.transform.parent,false);
                    tr.SetLocalPositionAndRotation(source.transform.localPosition,source.transform.localRotation);
                    tr.localScale=source.transform.localScale;
                    var sm=o.AddComponent<SkinnedMeshRenderer>();layers.Add(sm);sm.enabled=false;
                    sm.sharedMesh=meshes[i];sm.sharedMaterial=original;
                    sm.bones=i==0?source.bones:source.bones.Concat(transfer.Added).ToArray();
                    sm.rootBone=source.rootBone;sm.localBounds=source.localBounds;
                    sm.updateWhenOffscreen=source.updateWhenOffscreen;
                    sm.quality=source.quality;sm.receiveShadows=source.receiveShadows;sm.shadowCastingMode=source.shadowCastingMode;
                }
                r10Block=new MaterialPropertyBlock();Mirror();
                motion=gameObject.AddComponent<AkariF1ForelockInertia>();
                var head=actor.Actor.GetBoneTransform(HumanBodyBones.Head);
                if(!motion)throw new Exception("F1 runtime spring could not be attached.");
                motion.Bind(transfer.Added,head,actor.transform,transfer.AngleDegrees);
                ownsVisibility=true;source.enabled=false;
                foreach(var s in layers)s.enabled=true;
                active=true;
            }
            catch{Stop();throw;}
        }
        void Mirror()
        {
            source.GetPropertyBlock(r10Block);
            foreach(var sm in layers){sm.SetPropertyBlock(r10Block);sm.SetPropertyBlock(r10Block,0);}
        }
        void LateUpdate()
        {
            if(!active)return;
            if(!actor||!actor.Actor||!source){Stop();return;}
            var extra=actor.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r!=source&&!layers.Contains(r)).ToArray();
            if(source.enabled||source.sharedMaterial!=original||extra.Length!=0)
            {
                if(extra.Any(r=>r.enabled))ownsVisibility=false;
                Stop();return;
            }
            Mirror();
        }
        public void Stop()
        {
            active=false;
            if(motion){motion.enabled=false;Destroy(motion);motion=null;}
            foreach(var s in layers)if(s){s.enabled=false;Destroy(s.gameObject);}
            layers.Clear();
            if(transfer!=null)foreach(var j in transfer.Added)if(j)Destroy(j.gameObject);
            transfer=null;
            foreach(var m in owned)if(m)Destroy(m);
            owned.Clear();
            if(ownsVisibility&&source)source.enabled=true;
            ownsVisibility=false;
        }
        void OnDisable()=>Stop();
        void OnDestroy()=>Stop();
    }
}
#endif

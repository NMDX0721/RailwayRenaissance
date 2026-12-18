#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using RailwayRenaissance.Characters;
using UnityEngine;
using UnityEditor;

namespace RailwayRenaissance.AkariHairReview
{
    // A single lease owns all three replacement renderers. Neither independent menu
    // is invoked: use the same tested solvers and leave both independent options intact.
    [DefaultExecutionOrder(3130)]
    public sealed class AkariFHCombinedOptIn : MonoBehaviour
    {
        public SkinnedMeshRenderer Original {get;private set;}
        public SkinnedMeshRenderer[] Layer {get;private set;}
        public AkariF1ForelockInertia FrontMotion {get;private set;}
        public AkariH1OptInRearMotion RearMotion {get;private set;}
        public AkariF1NativeBoneTransfer Transfer {get;private set;}
        public int[][] NativeVertexOrder {get;private set;}
        public int[][] LocalForNative {get;private set;}
        public int[] FrontCommon {get;private set;}
        public int[] RearCommon {get;private set;}
        public bool Active {get;private set;}
        Material originalMaterial;
        MaterialPropertyBlock block;
        AkariDispatcherMotion actor;
        readonly List<SkinnedMeshRenderer> staged=new List<SkinnedMeshRenderer>(3);
        readonly List<Mesh> ownedMeshes=new List<Mesh>(4);
        bool ownsVisibility;
        static string Hash(byte[] a)
        {
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(a)).Replace("-","");
        }
        static string Hash(int[] v){byte[] b=new byte[4*v.Length];Buffer.BlockCopy(v,0,b,0,b.Length);return Hash(b);}
        static byte[] Exact(TextAsset t,string sha,int len)
        {
            if(!t)throw new Exception("Missing combined review data.");
            byte[] b=t.bytes;if(b.Length!=len||Hash(b)!=sha)throw new Exception("Combined review data integrity failed "+t.name);
            return b;
        }
        public void StartLease(AkariDispatcherMotion root,SkinnedMeshRenderer source,TextAsset partition,TextAsset rearSeams,
             TextAsset provenF1Owner,TextAsset f1Seams,TextAsset f1Weights)
        {
            if(Active||!root||!root.Actor||!source||!source.enabled)throw new Exception("Original R10 Akari actor required.");
            actor=root;Original=source;originalMaterial=source.sharedMaterial;
            var skin=source.sharedMesh;
            var a=root.Actor;
            var spring=a.GetComponent<CharacterSpringBone>();
            if(!skin||skin.vertexCount!=183681||skin.blendShapeCount!=0||skin.subMeshCount!=1||
                !spring||!spring.enabled||spring.ChainCount!=1||!originalMaterial||
                originalMaterial.shader.name!="Hidden/RailwayRenaissance/AkariBlinkForeheadPreview"||
                !source.TryGetComponent<AkariBlinkPreview>(out var blinking)||!blinking.ForeheadReady)
                throw new InvalidOperationException("Use the intact original R7/R10 station inspector before enabling the combined preview.");
            using(var rd=MeshUtility.AcquireReadOnlyMeshData(skin))
                if(rd.Length!=1||rd[0].vertexCount!=183681||rd[0].subMeshCount!=1)throw new Exception("Editor sees different native original mesh.");
            var ix=skin.GetIndices(0);
            if(ix.Length!=864000||Hash(ix)!="89554D0235458E79CB40D4F56E1367E8143A6793FDA64869ECC6FC990AEA2709")throw new Exception("Canonical native triangle order changed.");
            byte[] lab=Exact(partition,"8CC81D03DA74F99FE3DA48058BCEE66B0807FEEF088D209A99A3BE6340DCA892",288000);
            byte[] front=Exact(provenF1Owner,"72BE9EB9172FDF91A1B82918384C04625F74186EBE71DFEC29BF7EE9427A3A2C",288000);
            byte[] frontRaw=Exact(f1Seams,"66B2FB203D9B47E004F8BB9DEAEF0B310C7645BED27316614543FE71B0764F94",1450*4);
            byte[] rearRaw=Exact(rearSeams,"D1C6FB95A522E725B98BD36CA14963CF994E13BEEAA1F39A7116A7F1CC8757E6",416*8);
            var nativeFrontGuard=new int[1450];Buffer.BlockCopy(frontRaw,0,nativeFrontGuard,0,frontRaw.Length);
            var nativeRearGuard=new int[832];Buffer.BlockCopy(rearRaw,0,nativeRearGuard,0,rearRaw.Length);
            var idRear=Enumerable.Range(0,416).Select(k=>nativeRearGuard[2*k]).ToArray();
            var tri=new[]{new List<int>(174613*3),new List<int>(96148*3),new List<int>(17239*3)};
            for(int i=0;i<lab.Length;i++)
            {
                var v=lab[i];if(v>2||((v==1)!=(front[i]==1)))throw new Exception("Combined ownership differs from verified F1.");
                var l=tri[v];int u=3*i;l.Add(ix[u]);l.Add(ix[u+1]);l.Add(ix[u+2]);
            }
            int[] nv={107813,58475,18780};int[] ts={174613,96148,17239};
            try
            {
                var z=new AkariF1CompactStreams.Result[3];
                for(int i=0;i<3;i++)
                {
                    if(tri[i].Count!=ts[i]*3)throw new Exception("Wrong combined face count");
                    z[i]=AkariF1CompactStreams.Pack(skin,tri[i],"F/H compact review "+i);
                    ownedMeshes.Add(z[i].Mesh);
                    if(z[i].Mesh.vertexCount!=nv[i]||!z[i].RawSkinPreserved)
                        throw new Exception("Combined compact streams not exact.");
                }
                NativeVertexOrder=z.Select(v=>v.OldForNew).ToArray();
                LocalForNative=z.Select(v=>v.NewForOld).ToArray();
                FrontCommon=NativeVertexOrder[0].Intersect(NativeVertexOrder[1]).ToArray();
                RearCommon=NativeVertexOrder[0].Intersect(NativeVertexOrder[2]).ToArray();
                if(FrontCommon.Length!=971||FrontCommon.Except(nativeFrontGuard).Any()||RearCommon.Length!=416||
                   !RearCommon.SequenceEqual(idRear)||NativeVertexOrder[1].Intersect(NativeVertexOrder[2]).Any())
                    throw new Exception("F/H shared base edge protection failed.");
                var rootBones=Original.bones;
                var rearIds=new HashSet<int>(rootBones.Select((t,i)=>(t,i)).Where(x=>x.t.name.StartsWith("Hair_Back_C_0")).Select(x=>x.i));
                if(rearIds.Count!=3)throw new Exception("Original H1 three bones missing");
                var bw=skin.boneWeights;
                foreach(int j in RearCommon)
                {
                    var w=bw[j];
                    if((rearIds.Contains(w.boneIndex0)&&w.weight0>0)||(rearIds.Contains(w.boneIndex1)&&w.weight1>0)||
                       (rearIds.Contains(w.boneIndex2)&&w.weight2>0)||(rearIds.Contains(w.boneIndex3)&&w.weight3>0))
                        throw new Exception("Tail seam not uniquely owned by fixed body weights.");
                }
                Transfer=AkariF1NativeBoneTransfer.Build(f1Weights.bytes,source,z[1],new HashSet<int>(nativeFrontGuard.Concat(idRear)));
                ownedMeshes.Add(Transfer.Mesh);
                Destroy(z[1].Mesh);ownedMeshes.Remove(z[1].Mesh);z[1].Mesh=Transfer.Mesh;
                for(int i=0;i<3;i++)
                {
                    var o=new GameObject(new[]{"FH fixed original body","FH F1 fringe","FH H1 lower rear"}[i]){hideFlags=HideFlags.DontSave,layer=source.gameObject.layer};
                    var t=o.transform;t.SetParent(source.transform.parent,false);
                    t.SetLocalPositionAndRotation(source.transform.localPosition,source.transform.localRotation);t.localScale=source.transform.localScale;
                    var s=o.AddComponent<SkinnedMeshRenderer>();staged.Add(s);s.enabled=false;
                    s.sharedMesh=z[i].Mesh;s.sharedMaterial=originalMaterial;
                    s.bones=i==1?rootBones.Concat(Transfer.Added).ToArray():rootBones;
                    s.rootBone=source.rootBone;s.localBounds=source.localBounds;
                    s.updateWhenOffscreen=i==0&&source.updateWhenOffscreen;
                    s.quality=source.quality;s.shadowCastingMode=source.shadowCastingMode;s.receiveShadows=source.receiveShadows;
                }
                Layer=staged.ToArray();block=new MaterialPropertyBlock();MirrorR7();
                FrontMotion=gameObject.AddComponent<AkariF1ForelockInertia>();
                RearMotion=gameObject.AddComponent<AkariH1OptInRearMotion>();
                if(!FrontMotion||!RearMotion)throw new Exception("Both runtime spring components are required.");
                FrontMotion.Bind(Transfer.Added,a.GetBoneTransform(HumanBodyBones.Head),root.transform,Transfer.AngleDegrees);
                RearMotion.Bind(a,root.transform,spring);
                ownsVisibility=true;source.enabled=false;foreach(var s in staged)s.enabled=true;
                Active=true;
                Debug.Log("AKARI_FH_COMBINED_LIVE faces=174613/96148/17239 single R7/R10/Animator original lower-rear weights; front/rear 971/416 fixed shared vertices; dynamic selectors disjoint");
            }
            catch{Stop();throw;}
        }
        public void MirrorR7()
        {
            if(!Original||block==null)return;
            Original.GetPropertyBlock(block);
            foreach(var s in staged){s.SetPropertyBlock(block);s.SetPropertyBlock(block,0);}
        }
        void LateUpdate()
        {
            if(!Active)return;
            if(!actor||!actor.Actor||!Original){Stop();return;}
            var extra=actor.Actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x=>x!=Original&&!staged.Contains(x)).ToArray();
            if(Original.enabled||Original.sharedMaterial!=originalMaterial||extra.Length>0)
            {
                if(extra.Any(x=>x.enabled))ownsVisibility=false;
                Stop();return;
            }
            MirrorR7();
        }
        public void Stop()
        {
            Active=false;
            if(FrontMotion){FrontMotion.enabled=false;Destroy(FrontMotion);FrontMotion=null;}
            if(RearMotion){RearMotion.enabled=false;Destroy(RearMotion);RearMotion=null;}
            foreach(var s in staged)if(s){s.enabled=false;Destroy(s.gameObject);}
            staged.Clear();
            if(Transfer!=null)foreach(var j in Transfer.Added)if(j)Destroy(j.gameObject);
            Transfer=null;
            foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);
            ownedMeshes.Clear();
            if(ownsVisibility&&Original)Original.enabled=true;
            ownsVisibility=false;
        }
        void OnDisable()=>Stop();
        void OnDestroy()=>Stop();
    }
}
#endif

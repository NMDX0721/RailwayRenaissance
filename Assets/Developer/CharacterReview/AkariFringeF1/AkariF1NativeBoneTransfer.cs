#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.AkariHairReview
{
    public sealed class AkariF1NativeBoneTransfer
    {
        public readonly Transform[] Added;
        public readonly Vector3[] PivotsRaw;
        public readonly int[] Affected;
        public readonly float AngleDegrees;
        public readonly Mesh Mesh;
        public readonly Matrix4x4 CanonicalToRaw;
        AkariF1NativeBoneTransfer(Transform[] bones,Vector3[] pivots,int[] ids,float angle, Mesh mesh, Matrix4x4 canonicalToRaw)
        {Added=bones;PivotsRaw=pivots;Affected=ids;AngleDegrees=angle;Mesh=mesh;CanonicalToRaw=canonicalToRaw;}
        static Vector3 V(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static byte[] B(string path)=>File.ReadAllBytes(path);
        static string Sha(byte[] bytes)=>BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(bytes)).Replace("-","");
        static Matrix4x4 FitRaw(Vector3[] meter,Vector3[] raw)
        {
            var m=Vector3.zero;var r=Vector3.zero;int training=0;
            for(int j=0;j<meter.Length;j++)if(j%4!=0){m+=meter[j];r+=raw[j];training++;}
            m/=training;r/=training;
            Matrix4x4 cov=Matrix4x4.zero,cross=Matrix4x4.zero;
            for(int j=0;j<meter.Length;j++)
            {
                if(j%4==0)continue; // every fourth point independently evaluates the fitted frame
                var u=meter[j]-m;var v=raw[j]-r;
                for(int row=0;row<3;row++)for(int col=0;col<3;col++)
                {cov[row,col]+=u[row]*u[col];cross[row,col]+=v[row]*u[col];}
            }
            cov[3,3]=cross[3,3]=1;
            if(cov.determinant<.001f)throw new Exception("Poor 256-point calibration conditioning.");
            var s=cross*cov.inverse;
            // Canonical already carries the Blender-to-Unity handedness conversion.
            // A second reflection is not physically an acceptable import transform.
            if(s.determinant<=0f)throw new Exception("Reflected raw basis differs from validated source canonical.");
            var axis=new[]{(Vector3)s.GetColumn(0),(Vector3)s.GetColumn(1),(Vector3)s.GetColumn(2)};
            var gains=axis.Select(x=>x.magnitude).ToArray();
            if(gains.Any(x=>x<.005f||x>.02f)||gains.Max()/gains.Min()>1.001f)
                throw new Exception($"Raw coordinate basis not an isotropic import: {gains[0]:F8}/{gains[1]:F8}/{gains[2]:F8}");
            if(Mathf.Abs(Vector3.Dot(axis[0].normalized,axis[1].normalized))>.001f||
               Mathf.Abs(Vector3.Dot(axis[0].normalized,axis[2].normalized))>.001f||
               Mathf.Abs(Vector3.Dot(axis[1].normalized,axis[2].normalized))>.001f)
                throw new Exception("Raw basis is a shear or unstable import.");
            var t=r-s.MultiplyVector(m);
            s.SetColumn(3,new Vector4(t.x,t.y,t.z,1));
            float error=0,holdout=0;
            for(int j=0;j<meter.Length;j++)
            {
                float d=(s.MultiplyPoint3x4(meter[j])-raw[j]).magnitude/gains[0]*1000f;
                if(j%4==0)holdout=Mathf.Max(holdout,d);
                else error=Mathf.Max(error,d);
            }
            if(Mathf.Max(error,holdout)>.1f)throw new Exception($"Similarity fit exceeds predeclared meter guard train {error:F6} mm holdout {holdout:F6} mm");
            Debug.Log($"AKARI_F1_NATIVE_UNIT canonical 192fit+64holdout similarity positive basis scaleRawPerMeter={gains[0]:F8} verifiedFitMm={error:F6} holdoutMm={holdout:F6} axes={axis[0].normalized},{axis[1].normalized},{axis[2].normalized}");
            return s;
        }

        // Preserve raw vertex records (including R7/R10 UV/tangent channels). Modify only the
        // two skin attributes of explicitly verified source-head-only records. No SetBoneWeights.
        static void Write(NativeArray<byte> bytes,int at,int count,uint u)
        {for(int k=0;k<count;k++)bytes[at+k]=(byte)(u>>(8*k));}
        static int Width(VertexAttributeFormat f)=>f switch {
            VertexAttributeFormat.Float32 or VertexAttributeFormat.UInt32=>4,
            VertexAttributeFormat.UNorm16 or VertexAttributeFormat.UInt16=>2,
            VertexAttributeFormat.UNorm8 or VertexAttributeFormat.UInt8=>1,
            _=>throw new Exception("Unsupported packed skin format "+f)};
        static void SetPacket(NativeArray<byte> bytes,int at,VertexAttributeFormat f,Vector4 values,bool integer)
        {
            int n=Width(f);
            if(integer && f!=VertexAttributeFormat.UInt32 && f!=VertexAttributeFormat.UInt16 && f!=VertexAttributeFormat.UInt8)
                throw new Exception("Not a proven integer skin index format.");
            if(!integer&&f!=VertexAttributeFormat.Float32&&f!=VertexAttributeFormat.UNorm16&&f!=VertexAttributeFormat.UNorm8)
                throw new Exception("Not a proven normalized skin weight format.");
            int sum=0,cap=n==1?255:65535;
            for(int i=0;i<4;i++)
            {
                uint bits;
                if(integer)bits=(uint)values[i];
                else if(f==VertexAttributeFormat.Float32)bits=unchecked((uint)BitConverter.SingleToInt32Bits(values[i]));
                else{int q=i==3?cap-sum:Mathf.RoundToInt(values[i]*cap);if(q<0||q>cap)throw new Exception("Bad packed normalized sum");sum+=q;bits=(uint)q;}
                Write(bytes,at+i*n,n,bits);
            }
        }
        public static AkariF1NativeBoneTransfer Build(byte[] raw,SkinnedMeshRenderer original,AkariF1CompactStreams.Result front,ISet<int> fixedOriginalIds)
        {

            if(Sha(raw)!="94F99235C0F3B9B36B8314DC72ACB5E042CF6DA77759F03F66E74A0E3D359253")throw new Exception("F1 native selected bone plan changed");
            using var read=new BinaryReader(new MemoryStream(raw,false));
            if(read.ReadInt32()!=671802||read.ReadInt32()!=42419||read.ReadInt32()!=256)throw new Exception("F1 weights/anchor count mismatch");
            var angle=read.ReadSingle()*Mathf.Rad2Deg;
            if(angle<.64f||angle>.65f)throw new Exception("F1 angular budget changed");
            var pivots=new[]{V(read),V(read),V(read)};
            var canonical=original.sharedMesh.vertices;
            var m=new Vector3[256];var r=new Vector3[256];
            for(int i=0;i<256;i++){int j=read.ReadInt32();m[i]=V(read);r[i]=canonical[j];}
            var fitted=FitRaw(m,r);
            var metricWorld=original.transform.localToWorldMatrix*fitted;
            var gains=new[]{metricWorld.MultiplyVector(Vector3.right).magnitude,metricWorld.MultiplyVector(Vector3.up).magnitude,metricWorld.MultiplyVector(Vector3.forward).magnitude};
            if(gains.Any(d=>Mathf.Abs(d-1f)>.001f)||metricWorld.determinant<=0f)
                throw new Exception("World basis disagrees with metered 1.61m canonical source.");
            Debug.Log($"AKARI_F1_NATIVE_WORLD metered anchor frame basis {gains[0]:F8}/{gains[1]:F8}/{gains[2]:F8}");
            for(int i=0;i<3;i++)pivots[i]=fitted.MultiplyPoint3x4(pivots[i]);
            var compact=front.Mesh;
            if(compact.vertexCount!=58475||compact.bindposes.Length!=25||!front.RawSkinPreserved)
                throw new Exception("F1 raw compact skin did not qualify.");
            var head=original.GetComponentInParent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            int headID=Array.IndexOf(original.bones,head);
            if(headID<0)throw new Exception("F1 original live Head binding missing.");
            var edit=new SortedDictionary<int,Vector4>();
            for(int j=0;j<42419;j++)
            {
                int old=read.ReadInt32();
                if(fixedOriginalIds.Contains(old)||front.NewForOld[old]<0)throw new Exception("Selected spring weight would touch a fixed/seam vertex");
                Vector3 w=V(read);float sum=w.x+w.y+w.z;
                if(w.x<0||w.y<0||w.z<0||sum>.531f||sum<=0f||new[]{w.x,w.y,w.z}.Count(x=>x>0f)>2)throw new Exception("Out of audited weight envelope");
                edit.Add(front.NewForOld[old],new Vector4(1-sum,w.x,w.y,w.z));
            }
            if(read.BaseStream.Position!=raw.Length)throw new Exception("Trailing F1 native weight data");
            var joints=new Transform[3];
            var bind=compact.bindposes;
            var headSkin=head.localToWorldMatrix*bind[headID];
            var bp=bind.Concat(new Matrix4x4[3]).ToArray();
            var sourceSkin=compact.boneWeights;
            var outMesh=new Mesh{name="Akari F1 compact weighted fringe [QA only]"};
            var sd=Mesh.AcquireReadOnlyMeshData(compact);var wd=Mesh.AllocateWritableMeshData(1);bool disposed=false;
            try
            {
                for(int j=0;j<3;j++)
                {
                    joints[j]=new GameObject("F1 Forelock spring QA "+j).transform;
                    joints[j].SetParent(head,false);
                    // N is the new child's local pivot relative to the *existing* head bone.
                    // Bind(N) = N^-1 * Bind(head); avoid deriving bind from two scene matrices
                    // transformed through the centimetre-based importer and world origin.
                    Vector3 childPivot=bind[headID].MultiplyPoint3x4(pivots[j]);
                    joints[j].SetLocalPositionAndRotation(childPivot,Quaternion.identity);
                    joints[j].localScale=Vector3.one;
                    var parentToChildLocal=Matrix4x4.Translate(-childPivot);
                    bp[25+j]=parentToChildLocal*bind[headID];
                    var neutral=joints[j].localToWorldMatrix*bp[25+j];
                    var explicitWorld=joints[j].localToWorldMatrix*(joints[j].worldToLocalMatrix*head.localToWorldMatrix*bind[headID]);
                    // Use 64 independent model samples transformed to world millimetres.
                    // The old probe compared unnormalised matrix coefficients whose scale
                    // differs 100x between the source mesh and the Head space.
                    float maxError=0,formulaDelta=0;
                    for(int k=0;k<r.Length;k+=4)
                    {
                        var a=headSkin.MultiplyPoint3x4(r[k]);var b=neutral.MultiplyPoint3x4(r[k]);
                        maxError=Mathf.Max(maxError,Vector3.Distance(a,b)*1000f);
                        formulaDelta=Mathf.Max(formulaDelta,Vector3.Distance(b,explicitWorld.MultiplyPoint3x4(r[k]))*1000f);
                    }
                    float pivotErr=Vector3.Distance(headSkin.MultiplyPoint3x4(pivots[j]),joints[j].position)*1000f;
                    Debug.Log($"AKARI_F1_BONED_BIND bone={j} neutral64MaxWorldMm={maxError:F7} actualPivotWorldMm={pivotErr:F7} directFormulaDeltaMm={formulaDelta:F7} authoredPivotLocal={childPivot}");
                    if(Mathf.Max(maxError,pivotErr,formulaDelta)>.02f)throw new Exception("New joint bind changes original Head skin in physical metres.");
                }
                var src=sd[0];var dst=wd[0];
                dst.SetVertexBufferParams(src.vertexCount,compact.GetVertexAttributes());
                for(int i=0;i<src.vertexBufferCount;i++)NativeArray<byte>.Copy(src.GetVertexData<byte>(i),dst.GetVertexData<byte>(i));
                var wi=VertexAttribute.BlendWeight;var ii=VertexAttribute.BlendIndices;
                int wStream=compact.GetVertexAttributeStream(wi),iStream=compact.GetVertexAttributeStream(ii);
                int wOffset=compact.GetVertexAttributeOffset(wi), iOffset=compact.GetVertexAttributeOffset(ii);
                var wFmt=compact.GetVertexAttributeFormat(wi);var iFmt=compact.GetVertexAttributeFormat(ii);
                if(compact.GetVertexAttributeDimension(wi)!=4||compact.GetVertexAttributeDimension(ii)!=4)throw new Exception("F1 non-four-channel skin format");
                foreach(var p in edit)
                {
                    var old=sourceSkin[p.Key];
                    if(old.boneIndex0!=headID||Mathf.Abs(old.weight0-1)>.000001f||old.weight1+old.weight2+old.weight3>.000001f)
                        throw new Exception("Source support is not pure Head after Unity import at "+p.Key);
                    SetPacket(dst.GetVertexData<byte>(wStream),p.Key*dst.GetVertexBufferStride(wStream)+wOffset,wFmt,p.Value,false);
                    SetPacket(dst.GetVertexData<byte>(iStream),p.Key*dst.GetVertexBufferStride(iStream)+iOffset,iFmt,
                        new Vector4(headID,25,26,27),true);
                }
                int corners=checked((int)compact.GetIndexCount(0));
                dst.SetIndexBufferParams(corners,IndexFormat.UInt16);
                NativeArray<ushort>.Copy(src.GetIndexData<ushort>(),dst.GetIndexData<ushort>());
                dst.subMeshCount=1;dst.SetSubMesh(0,compact.GetSubMesh(0),MeshUpdateFlags.DontRecalculateBounds);
                Mesh.ApplyAndDisposeWritableMeshData(wd,outMesh);disposed=true;outMesh.bindposes=bp;outMesh.bounds=compact.bounds;
                var final=outMesh.boneWeights;
                for(int i=0;i<final.Length;i++)
                {
                    if(!edit.TryGetValue(i,out var expected))
                    {
                        if(!sourceSkin[i].Equals(final[i]))throw new Exception("An untargeted original bone record changed.");
                    }
                    else
                    {
                        var x=final[i];var ids=new[]{x.boneIndex0,x.boneIndex1,x.boneIndex2,x.boneIndex3};
                        var weights=new[]{x.weight0,x.weight1,x.weight2,x.weight3};
                        Vector4 found=Vector4.zero;
                        int[] planned={headID,25,26,27};
                        for(int j=0;j<4;j++)if(weights[j]>0f){int k=Array.IndexOf(planned,ids[j]);if(k<0)throw new Exception("Wrong target bone"); found[k]+=weights[j];}
                        float error=0;
                        for(int j=0;j<4;j++)error=Mathf.Max(error,Mathf.Abs(found[j]-expected[j]));
                        if(error>1.1f/65535f)throw new Exception("Authored bone weights differ after reading packed surface "+error);
                    }
                }
                return new AkariF1NativeBoneTransfer(joints,pivots,edit.Keys.ToArray(),angle,outMesh,fitted);
            }
            catch{foreach(var j in joints)if(j)UnityEngine.Object.Destroy(j.gameObject);UnityEngine.Object.Destroy(outMesh);throw;}
            finally{sd.Dispose();if(!disposed)wd.Dispose();}
        }
    }
}

#endif

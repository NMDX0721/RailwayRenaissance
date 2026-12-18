#if UNITY_EDITOR

using System;
using System.Linq;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.AkariHairReview
{
    // E-only candidate: pack original renderer vertex records by active index.
    // Keeps file/import/material state out of the builder; never mutates its source.
    public static class AkariF1CompactStreams
    {
        public sealed class Result
        {
            public Mesh Mesh;
            public int[] OldForNew;
            public int[] NewForOld;
            public long ActiveVertexBytes;
            public long IndexBytes;
            public bool RawSkinPreserved;
            public float WeightQuantizationMax;
        }

        public static Result Pack(Mesh source,List<int> triangles,string name)
        {
            if(!source || triangles==null || triangles.Count<3 || triangles.Count%3!=0 ||
               source.blendShapeCount!=0 || source.subMeshCount!=1)
                throw new ArgumentException("F1 expects one original zero-morph geometry.");
            int[] indexMap=new int[source.vertexCount];Array.Fill(indexMap,-1);
            int[] old=triangles.Distinct().OrderBy(x=>x).ToArray();
            for(int i=0;i<old.Length;i++)
            {
                if(old[i]<0||old[i]>=source.vertexCount)throw new Exception("Bad original index");
                indexMap[old[i]]=i;
            }
            var result=new Mesh{name=name};
            var srcData=Mesh.AcquireReadOnlyMeshData(source);
            var writeData=Mesh.AllocateWritableMeshData(1);
            bool writeDisposed=false;
            bool ok=false;
            long vertexBytes=0, indexBytes=0;
            try
            {
                var src=srcData[0];var dst=writeData[0];
                dst.SetVertexBufferParams(old.Length,source.GetVertexAttributes());
                if(dst.vertexBufferCount!=src.vertexBufferCount)throw new Exception("F1 rebuilt stream layout changed");
                for(int j=0;j<src.vertexBufferCount;j++)
                {
                    int stride=src.GetVertexBufferStride(j);
                    if(dst.GetVertexBufferStride(j)!=stride)throw new Exception("F1 original packed stream stride differs");
                    var a=src.GetVertexData<byte>(j);var b=dst.GetVertexData<byte>(j);
                    vertexBytes+=(long)stride*old.Length;
                    for(int n=0;n<old.Length;n++)NativeArray<byte>.Copy(a,old[n]*stride,b,n*stride,stride);
                }
                bool use16=old.Length<=65535;
                int count=triangles.Count;
                dst.SetIndexBufferParams(count,use16?IndexFormat.UInt16:IndexFormat.UInt32);
                indexBytes=(long)count*(use16?2:4);
                if(use16)
                {
                    var buff=dst.GetIndexData<ushort>();
                    for(int i=0;i<count;i++)buff[i]=(ushort)indexMap[triangles[i]];
                }
                else
                {
                    var buff=dst.GetIndexData<uint>();
                    for(int i=0;i<count;i++)buff[i]=(uint)indexMap[triangles[i]];
                }
                dst.subMeshCount=1;
                dst.SetSubMesh(0,new SubMeshDescriptor(0,count,MeshTopology.Triangles){
                  baseVertex=0,firstVertex=0,vertexCount=old.Length,bounds=source.bounds
                },MeshUpdateFlags.DontRecalculateBounds);
                Mesh.ApplyAndDisposeWritableMeshData(writeData,result);writeDisposed=true;
                result.bindposes=source.bindposes;
                result.bounds=source.bounds;
                // Try retaining the copied raw skin stream without asking Unity to requantize.
                // Some Unity import layouts keep a separate skin metadata buffer, which a plain
                // MeshData copy may not recreate. In that case use SetBoneWeights and admit only
                // one normalized 16-bit code step, with a complete same-bone membership test.
                var raw=Skin(source,result,old);
                bool exact=raw.SameBoneSet && raw.MaxDiff<=1e-7f;
                if(!exact)CopyWeights(source,result,old);
                var final=Skin(source,result,old);
                Debug.Log($"AKARI_F1_COMPACT_SKIN {name} rawBoneSet={raw.SameBoneSet} rawWeightMax={raw.MaxDiff:F9} fallback={!exact} finalBoneSet={final.SameBoneSet} finalMax={final.MaxDiff:F9} finalSumMax={final.MaxSumDiff:F9} reorder={final.Reordered} firstDifference={final.FirstDifference}");
                const float lsb=1f/65535f+1e-7f;
                if(!final.SameBoneSet || final.MaxDiff>(exact?1e-7f:lsb) || final.MaxSumDiff>lsb*2f)
                    throw new Exception("F1 compact skin membership/precision failed, no candidate applied: "+final.FirstDifference);
                Verify(source,result,old);
                ok=true;
                return new Result{Mesh=result,OldForNew=old,NewForOld=indexMap,ActiveVertexBytes=vertexBytes,IndexBytes=indexBytes,RawSkinPreserved=exact,WeightQuantizationMax=final.MaxDiff};
            }
            finally
            {
                srcData.Dispose();
                if(!writeDisposed)writeData.Dispose();
                if(!ok)UnityEngine.Object.DestroyImmediate(result);
            }
        }

        static int[] Offsets(NativeArray<byte> a)
        {
            var x=new int[a.Length+1];
            for(int i=0;i<a.Length;i++)x[i+1]=x[i]+a[i];
            return x;
        }
        static void CopyWeights(Mesh source,Mesh dst,int[] ids)
        {
            // GetBonesPerVertex/GetAllBoneWeights expose read-only host-owned views.
            var sourceCounts=source.GetBonesPerVertex();var sourceAll=source.GetAllBoneWeights();
            if(sourceCounts.Length!=source.vertexCount)throw new Exception("No native skin weights on source");
            var pos=Offsets(sourceCounts);
            int num=ids.Sum(i=>(int)sourceCounts[i]);
            var counts=new NativeArray<byte>(ids.Length,Allocator.Temp);
            var weights=new NativeArray<BoneWeight1>(num,Allocator.Temp);
            try
            {
            int off=0;
            for(int n=0;n<ids.Length;n++)
            {
                int j=ids[n];counts[n]=sourceCounts[j];
                for(int c=pos[j];c<pos[j+1];c++)weights[off++]=sourceAll[c];
            }
            if(off!=num)throw new Exception("Skin weight compact overflow.");
            dst.SetBoneWeights(counts,weights);
            } finally { weights.Dispose(); counts.Dispose(); }
        }
        static void Verify(Mesh source,Mesh dst,int[] ids)
        {
            using var a=Mesh.AcquireReadOnlyMeshData(source);
            using var b=Mesh.AcquireReadOnlyMeshData(dst);
            var src=a[0];var dstData=b[0];
            foreach(var attr in source.GetVertexAttributes())
            {
                // Bone channels have their exact semantic test below (stored backend layout can vary).
                if(attr.attribute==VertexAttribute.BlendIndices||attr.attribute==VertexAttribute.BlendWeight)continue;
                int s=src.GetVertexAttributeStream(attr.attribute),d=dstData.GetVertexAttributeStream(attr.attribute);
                int vStride=src.GetVertexBufferStride(s),dStride=dstData.GetVertexBufferStride(d);
                int va=src.GetVertexAttributeOffset(attr.attribute),da=dstData.GetVertexAttributeOffset(attr.attribute);
                var fmt=src.GetVertexAttributeFormat(attr.attribute);
                if(fmt!=dstData.GetVertexAttributeFormat(attr.attribute)||
                  src.GetVertexAttributeDimension(attr.attribute)!=dstData.GetVertexAttributeDimension(attr.attribute))
                    throw new Exception("F1 original vertex storage changed: "+attr.attribute);
                int size=Bytes(fmt)*src.GetVertexAttributeDimension(attr.attribute);
                var x=src.GetVertexData<byte>(s);var y=dstData.GetVertexData<byte>(d);
                for(int j=0;j<ids.Length;j++)
                    for(int t=0;t<size;t++)
                        if(x[ids[j]*vStride+va+t]!=y[j*dStride+da+t])
                            throw new Exception("F1 altered vertex channel "+attr.attribute+" at source "+ids[j]);
            }
        }
        struct SkinResult
        {
            public bool SameBoneSet;
            public float MaxDiff,MaxSumDiff;
            public int Reordered;
            public string FirstDifference;
        }
        static SkinResult Skin(Mesh source,Mesh dst,int[] ids)
        {
            var r=new SkinResult{SameBoneSet=true,FirstDifference="none"};
            var oldCounts=source.GetBonesPerVertex();var oldWeights=source.GetAllBoneWeights();
            var nowCounts=dst.GetBonesPerVertex();var nowWeights=dst.GetAllBoneWeights();
            if(nowCounts.Length!=ids.Length||oldCounts.Length!=source.vertexCount)
                return new SkinResult{FirstDifference=$"bone stream lengths original {oldCounts.Length}, split {nowCounts.Length}"};
            var oldAt=Offsets(oldCounts);var nowAt=Offsets(nowCounts);
            for(int j=0;j<ids.Length;j++)
            {
                int old=ids[j];
                if(nowCounts[j]!=oldCounts[old])
                    return new SkinResult{FirstDifference=$"source {old} bone count {oldCounts[old]} to {nowCounts[j]}"};
                float sumOld=0,sumNow=0;bool reordered=false;
                for(int c=0;c<oldCounts[old];c++)
                {
                    var o=oldWeights[oldAt[old]+c];bool found=false;
                    sumOld+=o.weight;sumNow+=nowWeights[nowAt[j]+c].weight;
                    for(int k=0;k<nowCounts[j];k++)
                    {
                        var n=nowWeights[nowAt[j]+k];
                        if(o.boneIndex!=n.boneIndex)continue;
                        float delta=Mathf.Abs(o.weight-n.weight);
                        r.MaxDiff=Mathf.Max(r.MaxDiff,delta);
                        if(delta>1e-7f && r.FirstDifference=="none")
                            r.FirstDifference=$"source {old} joint {o.boneIndex} old={o.weight:R} new={n.weight:R} abs={delta:R}";
                        reordered|=k!=c;found=true;break;
                    }
                    if(!found)return new SkinResult{FirstDifference=$"source {old} missing original bone ID {o.boneIndex}"};
                }
                if(reordered)r.Reordered++;
                r.MaxSumDiff=Mathf.Max(r.MaxSumDiff,Mathf.Abs(sumOld-sumNow));
            }
            return r;
        }
        static int Bytes(VertexAttributeFormat f)
        {
            switch(f)
            {
                case VertexAttributeFormat.Float32:
                case VertexAttributeFormat.UInt32:
                case VertexAttributeFormat.SInt32:return 4;
                case VertexAttributeFormat.Float16:
                case VertexAttributeFormat.UNorm16:
                case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.UInt16:
                case VertexAttributeFormat.SInt16:return 2;
                case VertexAttributeFormat.UNorm8:
                case VertexAttributeFormat.SNorm8:
                case VertexAttributeFormat.UInt8:
                case VertexAttributeFormat.SInt8:return 1;
                default:throw new ArgumentException("Unknown vertex format "+f);
            }
        }
    }
}


#endif

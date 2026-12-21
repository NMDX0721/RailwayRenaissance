using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Refine the original skin at import. Work on coincident seam vertices
    // together without changing the texture islands, skeleton or clip bindings.
    sealed class TuanziSurfaceImport : AssetPostprocessor
    {
        const string Source = "Assets/Models/Meshy/Tuanzi/Tuanzi.fbx";

        void OnPostprocessModel(GameObject model)
        {
            if (assetPath != Source) return;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = skin.sharedMesh;
            var p = mesh.vertices;
            var normals = mesh.normals;
            var weights = mesh.boneWeights;
            var bones = skin.bones;
            var triangles = mesh.triangles;
            var weld = new Dictionary<Vector3,int>();
            var root = new int[p.Length];
            var ring = new List<int>[p.Length];
            var axis = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                if (!weld.TryGetValue(p[i], out int id))
                {
                    weld.Add(p[i], id = i);
                    ring[i] = new List<int>(6);
                }
                root[i] = id;
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = root[triangles[i]], b = root[triangles[i+1]], c = root[triangles[i+2]];
                if (a == b || b == c || a == c) continue;
                var area = Vector3.Cross(p[b]-p[a], p[c]-p[a]);
                Connect(a,b,c,area);
                Connect(b,c,a,area);
                Connect(c,a,b,area);
            }
            void Connect(int a, int b, int c, Vector3 area)
            {
                if (!ring[a].Contains(b)) ring[a].Add(b);
                if (!ring[a].Contains(c)) ring[a].Add(c);
                axis[a] += area;
            }

            // The source is authored at a different scale from the 240 mm prefab.
            var size = mesh.bounds.size;
            float mm = Mathf.Max(size.x, size.y, size.z) / 240;
            var original = (Vector3[])p.Clone();
            var next = new Vector3[p.Length];
            var movable = new bool[p.Length];
            foreach (int i in weld.Values)
            {
                float length = axis[i].magnitude;
                axis[i] = length > 0 ? axis[i]/length : normals[i];
                string bone = bones[weights[i].boneIndex0].name;
                movable[i] = bone.Contains("Spine") || bone.Contains("Shoulder") ||
                    bone.Contains("Hips") || bone.Contains("Leg") || bone.Contains("Arm");
            }

            // Relax shallow dents along the surface normal only. Stop at fur
            // tips, the ear notch, whiskers and other high-curvature edges.
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (int i in weld.Values)
                {
                    Vector3 offset = default;
                    float amount = 0;
                    foreach (int j in ring[i])
                    {
                        float w = Mathf.InverseLerp(.72f, .98f, Vector3.Dot(axis[i],axis[j]));
                        offset += (p[j] - p[i]) * w;
                        amount += w;
                    }
                    float step = amount > 2 ? .56f * Vector3.Dot(offset,axis[i])/amount : 0;
                    float cap = mm * (movable[i] ? .48f : .18f);
                    next[i] = original[i] + axis[i] * Mathf.Clamp(
                        Vector3.Dot(p[i]-original[i],axis[i]) + step, -cap, cap);
                }
                (p,next) = (next,p);
            }

            // Blend skin influences along connected triangles only. Never
            // project a folded arm onto the belly or the tail onto the leg.
            var output = new BoneWeight[p.Length];
            var sums = new float[bones.Length];
            for (int pass = 0; pass < 5; pass++)
            {
                foreach (int i in weld.Values)
                {
                    if (!movable[i] || ring[i].Count == 0) { output[i] = weights[i]; continue; }
                    System.Array.Clear(sums,0,sums.Length);
                    Accumulate(weights[i], .36f);
                    foreach (int j in ring[i]) Accumulate(weights[j], .64f/ring[i].Count);
                    int a = Largest(), b = Largest(), c = Largest(), d = Largest();
                    float total = -(sums[a]+sums[b]+sums[c]+sums[d]);
                    if (total <= 0) { output[i] = weights[i]; continue; }
                    output[i] = new BoneWeight {
                        boneIndex0 = a, weight0 = -sums[a]/total,
                        boneIndex1 = b, weight1 = -sums[b]/total,
                        boneIndex2 = c, weight2 = -sums[c]/total,
                        boneIndex3 = d, weight3 = -sums[d]/total
                    };
                }
                (weights,output) = (output,weights);
            }
            void Accumulate(BoneWeight w, float f)
            {
                sums[w.boneIndex0] += f*w.weight0;
                sums[w.boneIndex1] += f*w.weight1;
                sums[w.boneIndex2] += f*w.weight2;
                sums[w.boneIndex3] += f*w.weight3;
            }
            int Largest()
            {
                int best = 0;
                for (int j = 1; j < sums.Length; j++)
                    if (sums[j] > sums[best]) best = j;
                sums[best] = -sums[best];
                return best;
            }

            float peak = 0;
            foreach (int i in weld.Values)
            {
                peak = Mathf.Max(peak, Vector3.Distance(p[i],original[i]));
                Vector3 n = axis[i] * 2;
                foreach (int j in ring[i])
                    n += axis[j] * Mathf.InverseLerp(.72f,.97f,Vector3.Dot(axis[i],axis[j]));
                next[i] = n.normalized;
            }
            for (int i = 0; i < p.Length; i++)
            {
                int id = root[i];
                p[i] = p[id];
                weights[i] = weights[id];
                var n = next[id];
                float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.91f,Vector3.Dot(normals[i],n)));
                normals[i] = Vector3.Lerp(normals[i],n,blend).normalized;
            }
            mesh.vertices = p;
            mesh.normals = normals;
            mesh.boneWeights = weights;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Debug.Log($"TUANZI_SURFACE vertices={p.Length} welded={weld.Count} maxShift={peak/mm:F3}mm");
        }
    }
}

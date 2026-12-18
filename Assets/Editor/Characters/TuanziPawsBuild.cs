using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Characters;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TuanziPawsBuild
{
    const string Path = "Assets/Resources/World/TuanziPaws.asset";

    [MenuItem("RailwayRenaissance/Characters/Build Tuanzi Paws")]
    public static void Build()
    {
        var prefab = Resources.Load<GameObject>("World/Tuanzi");
        var model = Object.Instantiate(prefab);
        try
        {
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var set = AssetDatabase.LoadAssetAtPath<PawSet>(Path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<PawSet>();
                AssetDatabase.CreateAsset(set, Path);
            }
            set.material = skin.sharedMaterial;
            set.originalLeft = Extract(skin, set, "Left");
            set.originalRight = Extract(skin, set, "Right");
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(model); }
    }

    static PawSet.OriginalArm Extract(SkinnedMeshRenderer skin, PawSet set, string side)
    {
        Mesh source = skin.sharedMesh;
        Transform[] bones = skin.bones;
        int Bone(string part) => Array.FindIndex(bones, t => t.name == "mixamorig:" + side + part);
        int upper = Bone("Arm"), fore = Bone("ForeArm"), hand = Bone("Hand");
        if (upper < 0 || fore < 0 || hand < 0) throw new InvalidOperationException("Missing arm chain " + side);
        Vector3 shoulder = bones[upper].position, elbow = bones[fore].position, wrist = bones[hand].position;
        Vector3 front = (wrist - elbow).normalized;
        Matrix4x4 armSpace = Matrix4x4.TRS(wrist, Quaternion.LookRotation(front, Vector3.up), Vector3.one).inverse;
        Vector3 shoulderRest = armSpace.MultiplyPoint3x4(shoulder);
        Vector3 elbowRest = armSpace.MultiplyPoint3x4(elbow);

        var sourceWeights = source.boneWeights;
        var sourcePositions = source.vertices;
        var sourceNormals = source.normals;
        var sourceUv = source.uv;
        var poses = source.bindposes.Select((bind, i) => bones[i].localToWorldMatrix * bind).ToArray();
        var localWeights = new BoneWeight[source.vertexCount];
        var mask = new float[source.vertexCount];
        for (int i = 0; i < source.vertexCount; i++)
        {
            var w = sourceWeights[i];
            float a = Influence(w, upper), b = Influence(w, fore), c = Influence(w, hand);
            float total = a + b + c;
            mask[i] = total;
            if (total <= 0f) localWeights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            else
                localWeights[i] = new BoneWeight { boneIndex0 = 0, weight0 = a / total,
                    boneIndex1 = 1, weight1 = b / total, boneIndex2 = 2, weight2 = c / total };
        }

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var weights = new List<BoneWeight>();
        var triangles = new List<int>();
        var map = new Dictionary<int, int>();
        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            int[] indices = source.GetTriangles(sub);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                // Keep the arm surface, excluding the source torso skins shared with the shoulder.
                if (Mathf.Min(mask[a], Mathf.Min(mask[b], mask[c])) < .34f ||
                    Mathf.Max(mask[a], Mathf.Max(mask[b], mask[c])) < .67f) continue;
                Add(a);
                Add(b);
                Add(c);
            }
        }

        int sourceCount = vertices.Count;
        SmoothArmSurface(vertices, normals, triangles);
        triangles = SubdivideSurface(vertices, normals, uv, weights, triangles);
        SmoothArmSurface(vertices, normals, triangles);
        var mesh = new Mesh { name = "OriginalPaw_" + side,
            indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.boneWeights = weights.Select(SortedWeights).ToArray();
        Quaternion upperRest = Quaternion.LookRotation(elbowRest - shoulderRest, Vector3.up);
        Quaternion foreRest = Quaternion.LookRotation(-elbowRest, Vector3.up);
        mesh.bindposes = new[] { Frame(shoulderRest, elbowRest).inverse, Frame(elbowRest, Vector3.zero).inverse,
            Matrix4x4.identity, Matrix4x4.TRS(elbowRest, Quaternion.Slerp(upperRest, foreRest, .5f), Vector3.one).inverse };
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        float tip = vertices.Where((_, i) => weights[i].weight2 > .70f).Max(p => p.z);
        if (tip < .010f || tip > .045f) throw new InvalidOperationException($"Unexpected {side} wrist-to-tip length {tip}");
        AddGripBlend(mesh, vertices, weights, tip, side == "Left" ? -1f : 1f);
        var existing = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<Mesh>().FirstOrDefault(m => m.name == mesh.name);
        if (existing == null) AssetDatabase.AddObjectToAsset(mesh, set);
        else
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            mesh = existing;
        }

        float upperLength = Vector3.Distance(shoulder, elbow), lowerLength = Vector3.Distance(elbow, wrist);
        Debug.Log($"TUANZI_ORIGINAL_PAW {side} upper={upperLength:F4}m forearm={lowerLength:F4}m wristToTip={tip:F4}m verts={sourceCount}->{vertices.Count}");
        return new PawSet.OriginalArm { mesh = mesh, upper = upperLength, forearm = lowerLength, tip = tip };

        void Add(int sourceIndex)
        {
            if (!map.TryGetValue(sourceIndex, out int resultIndex))
            {
                resultIndex = vertices.Count;
                map.Add(sourceIndex, resultIndex);
                var w = sourceWeights[sourceIndex];
                Vector3 p = sourcePositions[sourceIndex], n = sourceNormals[sourceIndex];
                Matrix4x4 p0 = poses[w.boneIndex0], p1 = poses[w.boneIndex1], p2 = poses[w.boneIndex2], p3 = poses[w.boneIndex3];
                vertices.Add(armSpace.MultiplyPoint3x4(p0.MultiplyPoint3x4(p) * w.weight0 +
                    p1.MultiplyPoint3x4(p) * w.weight1 + p2.MultiplyPoint3x4(p) * w.weight2 + p3.MultiplyPoint3x4(p) * w.weight3));
                normals.Add(armSpace.MultiplyVector(p0.MultiplyVector(n) * w.weight0 +
                    p1.MultiplyVector(n) * w.weight1 + p2.MultiplyVector(n) * w.weight2 + p3.MultiplyVector(n) * w.weight3).normalized);
                uv.Add(sourceUv[sourceIndex]);
                BoneWeight influence = localWeights[sourceIndex];
                Vector3 local = vertices[resultIndex];
                Vector3 limbAxis = -shoulderRest.normalized;
                float elbowDistance = Vector3.Dot(local - elbowRest, limbAxis);
                float wristDistance = local.z;
                float elbowBlend = JointFalloff(elbowDistance, .008f);
                float wristBlend = JointFalloff(wristDistance, .006f);
                float limb = influence.weight0 + influence.weight1;
                if (limb > .0001f)
                {
                    float towardForearm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.006f, .006f, elbowDistance));
                    influence.weight1 = Mathf.Lerp(influence.weight1, limb * towardForearm, elbowBlend);
                    influence.weight0 = limb - influence.weight1;
                }
                float toHand = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.004f, .005f, wristDistance));
                float forearmHand = influence.weight1 + influence.weight2;
                influence.weight2 = Mathf.Lerp(influence.weight2, forearmHand * toHand, wristBlend);
                influence.weight1 = forearmHand - influence.weight2;
                // A joint frame between the upper arm and forearm carries the elbow's cross section.
                float centre = JointFalloff(elbowDistance, .010f) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Min(influence.weight0, influence.weight1) * 2f);
                influence.boneIndex3 = 3;
                influence.weight3 = (influence.weight0 + influence.weight1) * centre;
                influence.weight0 *= 1f - centre;
                influence.weight1 *= 1f - centre;
                weights.Add(influence);
            }
            triangles.Add(resultIndex);
        }
    }

    static void SmoothArmSurface(List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        const float weld = 100000f;
        var groups = new Dictionary<Vector3Int, int>();
        var slots = new int[vertices.Count];
        var representative = new List<Vector3>();
        var adjacent = new List<HashSet<int>>();
        for (int i = 0; i < vertices.Count; i++)
        {
            var key = Vector3Int.RoundToInt(vertices[i] * weld);
            if (!groups.TryGetValue(key, out int slot))
            {
                slot = groups.Count;
                groups.Add(key, slot);
                representative.Add(vertices[i]);
                adjacent.Add(new HashSet<int>());
            }
            slots[i] = slot;
        }

        for (int i = 0; i < triangles.Count; i += 3)
        {
            int a = slots[triangles[i]], b = slots[triangles[i + 1]], c = slots[triangles[i + 2]];
            if (a == b || b == c || c == a) continue;
            adjacent[a].Add(b); adjacent[a].Add(c);
            adjacent[b].Add(a); adjacent[b].Add(c);
            adjacent[c].Add(a); adjacent[c].Add(b);
        }
        for (int i = 0; i < vertices.Count; i++)
        {
            float arm = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.006f, .001f, vertices[i].z));
            if (arm <= 0f || adjacent[slots[i]].Count < 3) continue;
            Vector3 centre = Vector3.zero;
            foreach (int neighbor in adjacent[slots[i]]) centre += representative[neighbor];
            centre /= adjacent[slots[i]].Count;
            vertices[i] += Vector3.ClampMagnitude(centre - representative[slots[i]], .0014f) * (.40f * arm);
        }

        var smooth = new Vector3[groups.Count];
        for (int i = 0; i < triangles.Count; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            smooth[slots[a]] += face;
            smooth[slots[b]] += face;
            smooth[slots[c]] += face;
        }
        for (int i = 0; i < vertices.Count; i++)
        {
            float arm = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.006f, .002f, vertices[i].z));
            if (smooth[slots[i]].sqrMagnitude > 0f)
                normals[i] = Vector3.Slerp(normals[i], smooth[slots[i]].normalized, .30f * arm);
        }
    }

    static List<int> SubdivideSurface(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv,
        List<BoneWeight> weights, List<int> triangles)
    {
        var edges = new Dictionary<(int, int), int>();
        var result = new List<int>(triangles.Count * 4);
        for (int i = 0; i < triangles.Count; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            result.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
        }
        return result;

        int Mid(int a, int b)
        {
            var edge = a < b ? (a, b) : (b, a);
            if (edges.TryGetValue(edge, out int index)) return index;
            index = vertices.Count;
            edges.Add(edge, index);
            // Use exact edge midpoints so UV seams remain joined. Round the existing vertices in the welded pass.
            vertices.Add((vertices[a] + vertices[b]) * .5f);
            normals.Add((normals[a] + normals[b]).normalized);
            uv.Add((uv[a] + uv[b]) * .5f);
            var wa = weights[a];
            var wb = weights[b];
            weights.Add(new BoneWeight
            {
                boneIndex0 = 0, boneIndex1 = 1, boneIndex2 = 2, boneIndex3 = 3,
                weight0 = (wa.weight0 + wb.weight0) * .5f,
                weight1 = (wa.weight1 + wb.weight1) * .5f,
                weight2 = (wa.weight2 + wb.weight2) * .5f,
                weight3 = (wa.weight3 + wb.weight3) * .5f
            });
            return index;
        }
    }

    static BoneWeight SortedWeights(BoneWeight w)
    {
        (int index, float weight) a = (0, w.weight0), b = (1, w.weight1), c = (2, w.weight2), d = (3, w.weight3);
        if (a.weight < b.weight) (a, b) = (b, a);
        if (c.weight < d.weight) (c, d) = (d, c);
        if (a.weight < c.weight) (a, c) = (c, a);
        if (b.weight < d.weight) (b, d) = (d, b);
        if (b.weight < c.weight) (b, c) = (c, b);
        return new BoneWeight { boneIndex0 = a.index, weight0 = a.weight, boneIndex1 = b.index, weight1 = b.weight,
            boneIndex2 = c.index, weight2 = c.weight, boneIndex3 = d.index, weight3 = d.weight };
    }

    static float JointFalloff(float distance, float radius) =>
        .70f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * .45f, radius, Mathf.Abs(distance))));

    static float Influence(BoneWeight w, int bone) =>
        (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f) +
        (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);

    static Matrix4x4 Frame(Vector3 origin, Vector3 distal) =>
        Matrix4x4.TRS(origin, Quaternion.LookRotation(distal - origin, Vector3.up), Vector3.one);

    static void AddGripBlend(Mesh mesh, List<Vector3> vertices, List<BoneWeight> weights, float length, float side)
    {
        var grip = new Vector3[vertices.Count];
        var pinch = new Vector3[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 p = vertices[i];
            float distal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(length * .43f, length, p.z)) * weights[i].weight2;
            grip[i] = new Vector3(-p.x * .22f, -length * .31f, -length * .18f) * distal;
            float inner = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(length * .54f, -length * .16f, p.x * side));
            pinch[i] = new Vector3(-p.x * .38f, -length * .23f, -length * .12f) * (distal * inner);
        }
        mesh.AddBlendShapeFrame("Wrap", 100f, grip, null, null);
        mesh.AddBlendShapeFrame("Pinch", 100f, pinch, null, null);
    }
}

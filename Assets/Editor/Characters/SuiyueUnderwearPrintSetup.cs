using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// Builds the optional underwear print: copies the front underwear triangles of Suiyue_Body into a
    /// separate skinned mesh (same bones/weights), lifts it ~0.6 mm, planar-projects UVs for the print
    /// texture, and adds a disabled child renderer + SuiyueUnderwearPrint toggle to Suiyue_Base.prefab.
    /// Menu: Tools/Suiyue/Build Underwear Print. Batch: -executeMethod ...SuiyueUnderwearPrintSetup.Run
    /// </summary>
    public static class SuiyueUnderwearPrintSetup
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string AlbedoPath = "Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png";
        const string PrintTexPath = "Assets/Models/Characters/Suiyue/Textures/Suiyue_UnderwearPrint.png";
        const string MeshPath = "Assets/Models/Characters/Suiyue/Suiyue_UnderwearPrint.asset";
        const string MatPath = "Assets/Models/Characters/Suiyue/Materials/Suiyue_UnderwearPrint.mat";
        const string ObjName = "Suiyue_UnderwearPrint";

        // print rectangle on the front of the pants, metres (width x height, image is 2:1), top edge below the waistband
        const float PrintWidth = 0.04f, PrintHeight = 0.02f, TopBelowPanelTop = 0.033f, Lift = 0.0022f;

        [MenuItem("Tools/Suiyue/Build Underwear Print")]
        public static void Run()
        {
            var args = System.Environment.GetCommandLineArgs();
            float w = PrintWidth, dz = 0f;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-upWidth") w = float.Parse(args[i + 1]);
                if (args[i] == "-upDown") dz = float.Parse(args[i + 1]);
            }
            float h = w * 0.5f;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PrintTexPath);
            if (tex == null) { Debug.LogError("[UnderwearPrint] missing " + PrintTexPath); Exit(1); return; }
            var ti = (TextureImporter)AssetImporter.GetAtPath(PrintTexPath);
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                SkinnedMeshRenderer body = null;
                foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.name == "Suiyue_Body") body = s;
                if (body == null) throw new System.Exception("Suiyue_Body not found");
                var old = root.transform.Find(ObjName);
                if (old == null) foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == ObjName) old = t;
                if (old) Object.DestroyImmediate(old.gameObject);

                var src = body.sharedMesh;
                var bt = body.transform;
                var verts = src.vertices; var nrm = src.normals; var uv = src.uv; var cols = src.colors;
                var bw = src.boneWeights; var bind = src.bindposes;
                var tris = src.GetTriangles(0);

                var albedoTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                albedoTex.LoadImage(File.ReadAllBytes(AlbedoPath));
                int W = albedoTex.width, H = albedoTex.height;
                var px = albedoTex.GetPixels32();

                Transform hips = null;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "mixamorig:Hips") hips = t;
                if (hips == null) throw new System.Exception("Hips not found");
                Vector3 hipsLocal = root.transform.InverseTransformPoint(hips.position);
                float hy = hipsLocal.y;

                // 1. underwear triangles: pale grey texel, in the pelvis height band, facing forward (+z of the character)
                var sel = new List<int>();
                var cenR = new List<Vector3>();
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    Vector3 pa = root.transform.InverseTransformPoint(bt.TransformPoint(verts[a]));
                    Vector3 pb = root.transform.InverseTransformPoint(bt.TransformPoint(verts[b]));
                    Vector3 pc = root.transform.InverseTransformPoint(bt.TransformPoint(verts[c]));
                    Vector3 cen = (pa + pb + pc) / 3f;
                    if (cen.y < hy - 0.10f || cen.y > hy + 0.17f || Mathf.Abs(cen.x) > 0.25f) continue;
                    Vector3 n = Vector3.Cross(pb - pa, pc - pa).normalized;
                    if (n.z < -0.5f || cen.z < hipsLocal.z - 0.02f) continue;
                    Vector2 cu = (uv[a] + uv[b] + uv[c]) / 3f;
                    var col = px[Mathf.Clamp((int)(cu.y * H), 0, H - 1) * W + Mathf.Clamp((int)(cu.x * W), 0, W - 1)];
                    int mx = Mathf.Max(col.r, Mathf.Max(col.g, col.b)), mn = Mathf.Min(col.r, Mathf.Min(col.g, col.b));
                    // every front-facing triangle in the pelvis band is a candidate for the print rectangle (it lies fully on the panel);
                    // only the pale-grey ones (underwear) are used to find the panel's top edge
                    sel.Add(t);
                    if (mx > 150 && (mx - mn) / (float)mx < 0.12f) cenR.Add(cen);
                }
                if (sel.Count == 0 || cenR.Count == 0) throw new System.Exception("no underwear triangles selected");

                // 2. print rectangle: centred on x=0, top edge a bit below the highest panel centre
                float ztop = float.MinValue;
                foreach (var c in cenR) if (Mathf.Abs(c.x) < 0.02f && c.y > ztop) ztop = c.y;
                float cy = ztop - TopBelowPanelTop - h * 0.5f - dz;
                Debug.Log($"[UnderwearPrint] hipsY={hy:F3} front tris={sel.Count} panelTopY={ztop:F3} rect centreY={cy:F3} w={w} h={h}");

                // 3. build decal mesh (only triangles whose centre falls inside the rectangle)
                var map = new Dictionary<int, int>();
                var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>();
                var nc = new List<Color>(); var nbw = new List<BoneWeight>(); var ntri = new List<int>();
                float lift = Lift * (src.bounds.size.y / 1.7f);
                // the Meshy surface is noisy at the millimetre scale, so lift along the character's forward axis instead of the noisy vertex normals
                Vector3 liftDir = bt.InverseTransformDirection(root.transform.TransformDirection(Vector3.forward)).normalized;
                // the Meshy body keeps a skin layer under the underwear: keep only the outermost (most forward) surface per 3 mm cell
                var front = new Dictionary<long, float>();
                long Cell(Vector3 q) => ((long)Mathf.FloorToInt(q.x / 0.003f) << 32) ^ (uint)Mathf.FloorToInt(q.y / 0.003f);
                Vector3 TriCen(int t) => (root.transform.InverseTransformPoint(bt.TransformPoint(verts[tris[t]])) + root.transform.InverseTransformPoint(bt.TransformPoint(verts[tris[t + 1]])) + root.transform.InverseTransformPoint(bt.TransformPoint(verts[tris[t + 2]]))) / 3f;
                foreach (int t in sel)
                {
                    Vector3 q = TriCen(t);
                    if (Mathf.Abs(q.x) > w * 0.5f + 0.010f || Mathf.Abs(q.y - cy) > h * 0.5f + 0.010f) continue;
                    long key = Cell(q);
                    if (!front.TryGetValue(key, out float zz) || q.z > zz) front[key] = q.z;
                }
                foreach (int t in sel.ToArray())
                {
                    Vector3 cen = (root.transform.InverseTransformPoint(bt.TransformPoint(verts[tris[t]])) + root.transform.InverseTransformPoint(bt.TransformPoint(verts[tris[t + 1]])) + root.transform.InverseTransformPoint(bt.TransformPoint(verts[tris[t + 2]]))) / 3f;
                    if (Mathf.Abs(cen.x) > w * 0.5f + 0.0065f || Mathf.Abs(cen.y - cy) > h * 0.5f + 0.0065f) continue; // a margin so border triangles are included (the transparent texture border trims the shape)
                    if (!front.TryGetValue(Cell(cen), out float fz) || cen.z < fz - 0.007f) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        if (!map.TryGetValue(vi, out int ni))
                        {
                            ni = nv.Count; map[vi] = ni;
                            Vector3 pr = root.transform.InverseTransformPoint(bt.TransformPoint(verts[vi]));
                            nv.Add(verts[vi] + liftDir * lift);
                            nn.Add(nrm[vi]);
                            nuv.Add(new Vector2((96f + (-pr.x / w + 0.5f) * 1024f) / 1216f, (96f + ((pr.y - cy) / h + 0.5f) * 512f) / 704f)); // texture = print + 96 px halo border (25.6 px/mm), so triangles spilling past the rectangle only show glow
                            nc.Add(cols.Length == verts.Length ? cols[vi] : new Color(0, 0, 0, 1));
                            nbw.Add(bw[vi]);
                        }
                        ntri.Add(ni);
                    }
                }
                if (ntri.Count == 0) throw new System.Exception("rectangle caught no triangles");

                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                bool isNew = mesh == null; if (isNew) mesh = new Mesh();
                mesh.Clear();
                mesh.name = ObjName;
                mesh.indexFormat = nv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(nv); mesh.SetNormals(nn); mesh.SetUVs(0, nuv); mesh.SetColors(nc);
                mesh.SetTriangles(ntri, 0);
                mesh.boneWeights = nbw.ToArray(); mesh.bindposes = bind;
                // tangents from source (copy by map)
                var st = src.tangents; if (st.Length == verts.Length) { var tg = new Vector4[nv.Count]; foreach (var kv in map) tg[kv.Value] = st[kv.Key]; mesh.tangents = tg; }
                mesh.RecalculateBounds();
                if (isNew) AssetDatabase.CreateAsset(mesh, MeshPath); else EditorUtility.SetDirty(mesh);

                // material: self-lit glow shader (print texture with halo border), not the lit toon body shader
                var glowShader = Shader.Find("RailwayRenaissance/UnderwearGlow");
                if (glowShader == null) throw new System.Exception("shader RailwayRenaissance/UnderwearGlow not found");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
                if (mat == null) { mat = new Material(glowShader); AssetDatabase.CreateAsset(mat, MatPath); }
                mat.shader = glowShader;
                mat.SetTexture("_BaseMap", tex); mat.SetFloat("_Intensity", 1.2f);
                EditorUtility.SetDirty(mat);

                // renderer as sibling of the body, same bones, off by default
                var go = new GameObject(ObjName);
                go.transform.SetParent(bt.parent, false);
                go.transform.localPosition = bt.localPosition; go.transform.localRotation = bt.localRotation; go.transform.localScale = bt.localScale;
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh; smr.bones = body.bones; smr.rootBone = body.rootBone; smr.sharedMaterial = mat;
                smr.localBounds = body.localBounds; smr.updateWhenOffscreen = body.updateWhenOffscreen;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; smr.receiveShadows = false;
                smr.enabled = false;

                var tog = root.GetComponent<SuiyueUnderwearPrint>() ?? root.AddComponent<SuiyueUnderwearPrint>();
                var so = new SerializedObject(tog);
                so.FindProperty("printRenderer").objectReferenceValue = smr;
                so.FindProperty("visible").boolValue = false;
                so.FindProperty("dayIntensity").floatValue = 1.2f; so.FindProperty("nightIntensity").floatValue = 1.35f;
                so.FindProperty("dayHaloGain").floatValue = 1f; so.FindProperty("nightHaloGain").floatValue = 3f; so.FindProperty("nightOverride").floatValue = -1f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[UnderwearPrint] done: {nv.Count} verts, {ntri.Count / 3} tris");
            }
            catch (System.Exception e) { Debug.LogError("[UnderwearPrint] " + e); PrefabUtility.UnloadPrefabContents(root); Exit(1); return; }
            PrefabUtility.UnloadPrefabContents(root);
            Exit(0);
        }

        static void Exit(int code) { if (Application.isBatchMode) EditorApplication.Exit(code); }
    }
}

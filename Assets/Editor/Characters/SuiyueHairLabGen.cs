using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // EXPERIMENTAL hair rebuild (P1): a continuous hair cap + procedurally generated main locks (wide thin arc-section strips,
    // tapered, rooted into the cap, following a flow field) + the original bow. Never touches the official FBX / prefab / materials.
    public static class SuiyueHairLabGen
    {
        public const string BasePrefab = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        public const string Fbx = "Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx";
        public const string Dir = "Assets/Models/Characters/Suiyue/Experimental";
        public const string MeshPath = Dir + "/Suiyue_HairLab_V12.asset";
        public const string MatPath = Dir + "/Suiyue_HairLab_V12.mat";
        public const string ReviewMatPath = Dir + "/Suiyue_HairLab_V12_Review.mat";
        public const string ZonesPath = Dir + "/Suiyue_HairLab_V12_Zones.asset";
        public const string ReviewPrefabPath = "Assets/Prefabs/Characters/Experimental/Suiyue_HairLab_V12_Review.prefab";
        public const string TexPath = Dir + "/Textures/Suiyue_HairLab_Strand.png";
        public const string PrefabPath = "Assets/Prefabs/Characters/Experimental/Suiyue_HairLab_V12.prefab";
        public static readonly Vector3 R = new Vector3(0.083f, 0.105f, 0.097f);

        // ---- profile tables (head frame: +z front, +x side, y up; angles are |azimuth| in degrees) ----
        static readonly float[] ProfA = { 0, 20, 40, 52, 61, 70, 80, 92, 108, 120, 140, 180 };
        // cap lower edge (the hairline): forehead, sideburn in front of the ear, above the ear, behind the ear, nape
        static readonly float[] EdgeYs = { 0.066f, 0.050f, 0.044f, 0.034f, 0.030f, 0.040f, 0.044f, 0.054f, 0.054f, -0.014f, -0.062f, -0.072f };
        // where the long locks end
        static readonly float[] EndYs = { 0.0f, 0.0f, 0.0f, 0.0f, -0.07f, -0.07f, 0.02f, -0.13f, -0.27f, -0.33f, -0.385f, -0.40f };
        // outer radius (horizontal) of the long locks' lobe
        static readonly float[] RoutS = { 0.13f, 0.13f, 0.13f, 0.13f, 0.12f, 0.12f, 0.13f, 0.17f, 0.20f, 0.23f, 0.25f, 0.255f };

        static float Prof(float[] ys, float a)
        {
            a = Mathf.Abs(a);
            for (int i = 0; i < ProfA.Length - 1; i++)
                if (a <= ProfA[i + 1]) { float t = (a - ProfA[i]) / (ProfA[i + 1] - ProfA[i]); t = t * t * (3 - 2 * t); return Mathf.Lerp(ys[i], ys[i + 1], t); }
            return ys[ys.Length - 1];
        }
        public static float EdgeY(float a) => Prof(EdgeYs, a);
        const float PartPhi = 4f;                                              // weak off-centre part (towards +x)
        public static float CapEdge(float phi) => EdgeY(Mathf.Abs(phi - PartPhi * (1f - S(40f, 80f, Mathf.Abs(phi)))));
        static float S(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        public static Vector3 Ell(float phiDeg, float thDeg, float k)
        {
            float p = phiDeg * Mathf.Deg2Rad, t = thDeg * Mathf.Deg2Rad;
            return new Vector3(R.x * k * Mathf.Cos(t) * Mathf.Sin(p), R.y * k * Mathf.Sin(t), R.z * k * Mathf.Cos(t) * Mathf.Cos(p));
        }
        static float ThetaOfY(float y, float k) => Mathf.Asin(Mathf.Clamp(y / (R.y * k), -0.99f, 0.99f)) * Mathf.Rad2Deg;

        // ---- scene context ----
        public sealed class Ctx
        {
            public GameObject go; public Vector3 C; public SkinnedMeshRenderer hair, body; public Transform head;
            public Matrix4x4 w2l; public float[,] kmap; public const int NP = 90, NT = 48;   // 4 deg bins; theta from -48..+144? see Bin()
        }
        const int BP = 90; const int BT = 40;        // phi bins of 4 deg (-180..180), theta bins of 4 deg (-40..120)
        static void Bin(float phi, float th, out int bp, out int bt) { bp = Mathf.FloorToInt((phi + 180f) / 4f); bt = Mathf.FloorToInt((th + 40f) / 4f); }

        public static float[,] BuildSkinK(GameObject go, Vector3 C, SkinnedMeshRenderer body)
        {
            var bm = new Mesh(); bm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; body.BakeMesh(bm);
            var bv = bm.vertices; var bl = Matrix4x4.TRS(body.transform.position, body.transform.rotation, Vector3.one);
            var km = new float[BP, BT];
            foreach (var p0 in bv)
            {
                var p = go.transform.InverseTransformVector(bl.MultiplyPoint3x4(p0) - C);
                var q = new Vector3(p.x / R.x, p.y / R.y, p.z / R.z); float rr = q.magnitude;
                if (rr < 0.75f || rr > 1.8f) continue;
                var u = q / rr; float phi = Mathf.Atan2(u.x, u.z) * Mathf.Rad2Deg, th = Mathf.Asin(Mathf.Clamp(u.y, -1, 1)) * Mathf.Rad2Deg;
                if (th < -40f || th >= 120f) continue;
                Bin(phi, th, out int bp, out int bt); bp = Mathf.Clamp(bp, 0, BP - 1); bt = Mathf.Clamp(bt, 0, BT - 1);
                km[bp, bt] = Mathf.Max(km[bp, bt], rr);
            }
            Object.DestroyImmediate(bm);
            // 3x3 max, then two box blurs (wrap in phi) so the cap never dips into a bin that had no skin sample
            km = Filter(km, true); km = Filter(km, false); km = Filter(km, false);
            return km;
        }
        static float[,] Filter(float[,] a, bool max)
        {
            var o = new float[BP, BT];
            for (int i = 0; i < BP; i++) for (int j = 0; j < BT; j++)
            {
                float m = 0, s = 0; int n = 0;
                for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
                {
                    int ii = (i + di + BP) % BP, jj = Mathf.Clamp(j + dj, 0, BT - 1); float v = a[ii, jj];
                    m = Mathf.Max(m, v); s += v; n++;
                }
                o[i, j] = max ? m : s / n;
            }
            return o;
        }
        public static float SkinK(float[,] km, float phi, float th)
        {
            float fp = (phi + 180f) / 4f - 0.5f, ft = (th + 40f) / 4f - 0.5f;
            int i0 = Mathf.FloorToInt(fp), j0 = Mathf.FloorToInt(ft); float tp = fp - i0, tt = ft - j0;
            float Get(int i, int j) => km[((i % BP) + BP) % BP, Mathf.Clamp(j, 0, BT - 1)];
            return Mathf.Lerp(Mathf.Lerp(Get(i0, j0), Get(i0 + 1, j0), tp), Mathf.Lerp(Get(i0, j0 + 1), Get(i0 + 1, j0 + 1), tp), tt);
        }
        static float CapK(float[,] km, float phi, float th) => Mathf.Max(1.07f, SkinK(km, phi, th) * 1.06f + 0.016f);

        // ---- geometry builder ----
        sealed class Builder
        {
            public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> capT = new List<int>(); public List<int> lockT = new List<int>();
            public List<int> lockId = new List<int>(); public List<int> kind = new List<int>(); public int curKind;
        }

        public static void Run()
        {
            System.IO.Directory.CreateDirectory(Dir + "/Textures");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try { Generate(go); }
            finally { Object.DestroyImmediate(go); }
            EditorApplication.Exit(0);
        }

        static void Generate(GameObject go)
        {
            var sb = new StringBuilder("HAIRLAB_GEN\n");
            var an = go.GetComponentInChildren<Animator>(); var head = an.GetBoneTransform(HumanBodyBones.Head);
            Vector3 C = head.position + Vector3.up * 0.075f;
            var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Body");
            var orig = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Mesh>().First(m => m.name == "Suiyue_Hair");
            int headIdx = System.Array.IndexOf(hair.bones, head);
            sb.AppendLine($"head bone index {headIdx}");
            var w2l = hair.transform.worldToLocalMatrix;
            var km = BuildSkinK(go, C, body);

            // ---- strand texture + material (copy of the hair material, own texture, no bump) ----
            var tex = new Texture2D(2, 2); tex.LoadImage(System.IO.File.ReadAllBytes("Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Hair_Albedo.png"));
            var ouv = orig.uv; var ov = orig.vertices;
            // red (bow) texels
            var isRed = new bool[ov.Length]; Color avg = Color.black; int na = 0;
            for (int i = 0; i < ov.Length; i++)
            {
                var c = tex.GetPixelBilinear(ouv[i].x, ouv[i].y);
                isRed[i] = c.r > 0.40f && c.r > 2.2f * Mathf.Max(c.g, c.b);
                if (!isRed[i] && (i % 7 == 0)) { avg += c; na++; }
            }
            avg /= Mathf.Max(1, na); avg.a = 1;
            sb.AppendLine($"avg hair colour {avg}");

            var b = new Builder();
            var rng = new System.Random(20261209);
            float Rnd() => (float)rng.NextDouble();

            // ---- cap ----
            const int NPHI = 192, NROW = 22;
            int capBase = 0;
            var capIdx = new int[NPHI, NROW + 1];
            for (int i = 0; i < NPHI; i++)
            {
                float phi = -180f + 360f * i / NPHI;
                float yEdge = CapEdge(phi) - 0.004f;
                float th0 = ThetaOfY(yEdge, 1.07f);
                for (int it = 0; it < 4; it++) th0 = ThetaOfY(yEdge, CapK(km, phi, th0));     // k varies with the skin, so solve for the angle that lands exactly on the target height
                for (int j = 0; j <= NROW; j++)
                {
                    float th = Mathf.Lerp(th0, 90f, (float)j / NROW);
                    if (j == NROW) { th = 90f; }
                    if (j == NROW && i > 0) { capIdx[i, j] = capIdx[0, j]; continue; }
                    float k = CapK(km, phi, Mathf.Min(th, 119f));
                    capIdx[i, j] = b.v.Count;
                    b.v.Add(Ell(phi, th, k));
                    b.uv.Add(new Vector2(0.22f + 0.56f * Mathf.Repeat((phi + 180f) / 10f, 1f), (float)j / NROW * 0.6f)); b.kind.Add(1);
                }
            }
            for (int i = 0; i < NPHI; i++)
            {
                int i2 = (i + 1) % NPHI;
                for (int j = 0; j < NROW; j++)
                {
                    int a0 = capIdx[i, j], a1 = capIdx[i2, j], c0 = capIdx[i, j + 1], c1 = capIdx[i2, j + 1];
                    // outward-facing winding: verified below by test on the first quad
                    AddTri(b.capT, a0, a1, c0); if (c0 != c1) AddTri(b.capT, a1, c1, c0);
                }
            }
            FixWinding(b, b.capT, C);
            int capVerts = b.v.Count;

            // ---- locks ----
            int lockCount = 0;
            // bow knot (centroid of the bow vertices) in head-frame directions
            Vector3 knot = Vector3.zero; int nk = 0;
            for (int i = 0; i < ov.Length; i++) if (isRed[i]) { knot += go.transform.InverseTransformVector(hair.transform.localToWorldMatrix.MultiplyPoint3x4(ov[i]) - C); nk++; }
            knot /= Mathf.Max(1, nk);
            Vector3 knotDir = new Vector3(knot.x, knot.y, knot.z).normalized;
            sb.AppendLine($"bow centroid (head frame) {knot} dir {knotDir}");
            BuildEnvelope(go, hair, ov, isRed, C, sb);
            // long locks (behind the ear and the back): three radial layers driven by the ORIGINAL back-hair envelope
            float step = 7.5f;
            for (int layer = 0; layer < 3; layer++)
                for (int sign = -1; sign <= 1; sign += 2)
                    for (float aa = 106f + layer * step / 3f; aa <= 180.01f; aa += step)
                    {
                        if (sign < 0 && aa >= 179f) continue;
                        b.curKind = 2 + layer;
                        MakeLong(b, km, C, sign * aa, layer, step, ref lockCount);
                    }
            // half-up: crown sweeps converging on the knot, then the released bundle under the bow
            b.curKind = 5;
            for (int sign = -1; sign <= 1; sign += 2)
                for (int n = 0; n < 4; n++)
                    MakeSweep(b, km, C, sign * (78f + n * 20f), n, knotDir, sign * (0.10f + n * 0.10f), ref lockCount);
            b.curKind = 6;
            for (int i = 0; i < 9; i++) MakeRelease(b, C, knot, i, 9, ref lockCount);
            // centre-part framing locks: from the part line, over the forehead top, past the temple and down in front of the ear
            // A2: front face zones -- main bang clumps (asymmetric), ear-front side groups, loose transition strands
            // A3: volume first -- wide soft main bang clumps (tilting to -x), shorter +x clumps, interleaved secondary locks, few fine strands
            b.curKind = 11;
            for (int k = 0; k < 7; k++) MakeFlow(b, km, C, PartPhi + 180f + (k - 3) * 9f, 76f, PartPhi + (k - 3) * 10f, 66f, k, ref lockCount);
            b.curKind = 7;
            for (int k = 0; k < 4; k++) MakeBang(b, km, C, PartPhi - 3f * k, PartPhi - 20f - 9f * k, 0.100f - 0.002f * k, new[] { 0.040f, 0.030f, 0.024f, 0.030f }[k], k, 0.054f - 0.004f * k, 0.40f, 0.009f + 0.003f * k, 0.70f, ref lockCount);
            for (int k = 0; k < 3; k++) MakeBang(b, km, C, PartPhi + 3f * k, PartPhi + 8f + 11f * k, 0.100f - 0.002f * k, new[] { 0.052f, 0.040f, 0.034f }[k], k + 4, 0.048f - 0.004f * k, 0.40f, 0.009f + 0.003f * k, 0.70f, ref lockCount);
            b.curKind = 10;
            float[] secEnd = { -20f, -32f, -42f, 14f, 26f, 38f }; float[] secTip = { 0.027f, 0.031f, 0.037f, 0.042f, 0.038f, 0.036f };
            for (int k = 0; k < 6; k++) MakeBang(b, km, C, PartPhi + (k < 3 ? -0.6f : 0.6f) * (k % 3 + 1), PartPhi + secEnd[k], 0.100f, secTip[k], k + 8, 0.030f, 0.35f, 0.019f + 0.002f * k, 0.78f, ref lockCount);
            b.curKind = 9;
            MakeBang(b, km, C, PartPhi + 3f, PartPhi + 9f, 0.100f, 0.020f, 20, 0.009f, 0.3f, 0.026f, 0.6f, ref lockCount);
            MakeBang(b, km, C, PartPhi - 3f, PartPhi - 12f, 0.100f, 0.022f, 21, 0.009f, 0.3f, 0.027f, 0.6f, ref lockCount);
            MakeBang(b, km, C, PartPhi - 5f, PartPhi - 24f, 0.100f, 0.024f, 22, 0.009f, 0.3f, 0.028f, 0.6f, ref lockCount);
            MakeBang(b, km, C, PartPhi + 6f, PartPhi + 20f, 0.100f, 0.030f, 23, 0.009f, 0.3f, 0.029f, 0.6f, ref lockCount);
            b.curKind = 8;
            for (int sign = -1; sign <= 1; sign += 2)
                for (int k = 0; k < 3; k++) MakeSide2(b, km, C, sign, k, ref lockCount);
            FixLockWinding(b, C);

            // ---- assemble the lab mesh ----
            var mesh = new Mesh { name = "Suiyue_HairLab_V12", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            // bow: original triangles whose three vertices are red-texel vertices
            var remap = new Dictionary<int, int>(); var bowV = new List<int>(); var bowT = new List<int>();
            var otri = orig.GetTriangles(0);
            if (orig.subMeshCount > 1) sb.AppendLine($"WARNING orig submeshes {orig.subMeshCount}");
            for (int t = 0; t < otri.Length; t += 3)
                if ((isRed[otri[t]] ? 1 : 0) + (isRed[otri[t + 1]] ? 1 : 0) + (isRed[otri[t + 2]] ? 1 : 0) >= 2)
                    for (int q = 0; q < 3; q++)
                    {
                        if (!remap.TryGetValue(otri[t + q], out int ni)) { ni = bowV.Count; remap[otri[t + q]] = ni; bowV.Add(otri[t + q]); }
                        bowT.Add(ni);
                    }
            int nBow = bowV.Count, nNew = b.v.Count;
            var vv = new List<Vector3>(); var nn = new List<Vector3>(); var uu = new List<Vector2>(); var cc = new List<Color>(); var tt = new List<Vector4>();
            var oNor = orig.normals; var oTan = orig.tangents; var oCol = orig.colors; var oBW = orig.boneWeights;
            var bw = new List<BoneWeight>();
            foreach (var i in bowV) { vv.Add(ov[i]); nn.Add(oNor[i]); uu.Add(ouv[i]); tt.Add(oTan.Length > 0 ? oTan[i] : new Vector4(1, 0, 0, 1)); cc.Add(oCol.Length > 0 ? oCol[i] : new Color(0, 1, 0, 1)); bw.Add(oBW[i]); }
            // new geometry: computed in the head frame, converted to mesh space; normals recalculated on a temporary mesh
            var tmp = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var newLocal = b.v.Select(p => w2l.MultiplyPoint3x4(C + p)).ToArray();
            tmp.vertices = newLocal; tmp.uv = b.uv.ToArray();
            tmp.subMeshCount = 2; tmp.SetTriangles(b.capT, 0); tmp.SetTriangles(b.lockT, 1);
            tmp.RecalculateNormals(); tmp.RecalculateTangents();
            var tn = tmp.normals; var tta = tmp.tangents;
            for (int i = 0; i < capVerts; i++) { var q = b.v[i]; var gn = new Vector3(q.x / (R.x * R.x), q.y / (R.y * R.y), q.z / (R.z * R.z)).normalized; tn[i] = w2l.MultiplyVector(gn).normalized; }
            for (int i = 0; i < nNew; i++)
            {
                vv.Add(newLocal[i]); nn.Add(tn[i]); uu.Add(b.uv[i]); tt.Add(tta[i]); cc.Add(new Color(0, 1, 0, 1));
                bw.Add(new BoneWeight { boneIndex0 = headIdx, weight0 = 1f });
            }
            mesh.SetVertices(vv); mesh.SetNormals(nn); mesh.SetUVs(0, uu); mesh.SetColors(cc); mesh.SetTangents(tt);
            mesh.boneWeights = bw.ToArray(); mesh.bindposes = orig.bindposes;
            mesh.subMeshCount = 3;
            mesh.SetTriangles(bowT, 0);
            mesh.SetTriangles(b.capT.Select(i => i + nBow).ToList(), 1);
            mesh.SetTriangles(b.lockT.Select(i => i + nBow).ToList(), 2);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(tmp);
            AssetDatabase.CreateAsset(mesh, MeshPath);

            // ---- strand texture ----
            MakeStrandTexture(new Color(0.30f, 0.21f, 0.31f, 1f));   // placeholder dark violet near the original brightness; real material work is P2
            AssetDatabase.ImportAsset(TexPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexPath); ti.sRGBTexture = true; ti.wrapModeU = TextureWrapMode.Clamp; ti.wrapModeV = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.SaveAndReimport();
            var origMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Characters/Suiyue/Materials/Suiyue_Hair.mat");
            var mat = new Material(origMat) { name = "Suiyue_HairLab_V12" };
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath));
            if (mat.HasProperty("_HairSatin")) mat.SetFloat("_HairSatin", 0.30f); if (mat.HasProperty("_HairSpecIntensity")) mat.SetFloat("_HairSpecIntensity", 0.22f); if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 0.10f);
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0f);
            AssetDatabase.CreateAsset(mat, MatPath);

            // ---- lab prefab: variant of the base prefab, hair mesh + materials swapped ----
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab));
            var smr = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            smr.sharedMesh = mesh;
            smr.sharedMaterials = new[] { origMat, mat, mat };
            smr.localBounds = new Bounds(new Vector3(0, -0.2f, 0), new Vector3(1.2f, 1.2f, 1.2f));
            System.IO.Directory.CreateDirectory("Assets/Prefabs/Characters/Experimental");
            PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            Object.DestroyImmediate(inst);
            // review prefab: neutral Lit dark-violet material (readable, moderate specular), independent of the toon shader
            {
                var rm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Suiyue_HairLab_V12_Review" };
                rm.SetColor("_BaseColor", new Color(0.22f, 0.15f, 0.27f, 1f)); rm.SetFloat("_Smoothness", 0.38f); rm.SetFloat("_Metallic", 0f); rm.SetFloat("_Cull", 0f);
                AssetDatabase.CreateAsset(rm, ReviewMatPath);
                var inst2 = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab));
                var smr2 = inst2.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
                smr2.sharedMesh = mesh; smr2.sharedMaterials = new[] { rm, rm, rm };
                smr2.localBounds = new Bounds(new Vector3(0, -0.2f, 0), new Vector3(1.2f, 1.2f, 1.2f));
                PrefabUtility.SaveAsPrefabAsset(inst2, ReviewPrefabPath); Object.DestroyImmediate(inst2);
            }
            // zone-colour mesh (same vertices / triangles, vertex colour per structural kind)
            {
                Color[] kc = { new Color(.9f, .15f, .15f), new Color(.55f, .55f, .6f), new Color(.2f, .45f, .95f), new Color(.1f, .75f, .85f), new Color(.15f, .85f, .45f), new Color(.95f, .8f, .1f), new Color(.95f, .5f, .1f), new Color(.85f, .2f, .85f), new Color(.6f, .35f, .1f), new Color(.1f, .1f, .1f), new Color(.95f, .6f, .75f) }; Color[] kcOld = { new Color(.9f, .15f, .15f), new Color(.55f, .55f, .6f), new Color(.2f, .45f, .95f), new Color(.1f, .75f, .85f), new Color(.15f, .85f, .45f), new Color(.95f, .8f, .1f), new Color(.95f, .5f, .1f), new Color(.85f, .2f, .85f) };
                var zc = new List<Color>(); for (int i = 0; i < nBow; i++) zc.Add(kc[0]); for (int i = 0; i < nNew; i++) zc.Add(kc[Mathf.Clamp(b.kind[i], 0, 10)]);
                var zm = new Mesh { name = "Suiyue_HairLab_V12_Zones", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                zm.SetVertices(vv); zm.SetNormals(nn); zm.SetColors(zc); zm.subMeshCount = 3;
                zm.SetTriangles(bowT, 0); zm.SetTriangles(b.capT.Select(i => i + nBow).ToList(), 1); zm.SetTriangles(b.lockT.Select(i => i + nBow).ToList(), 2);
                AssetDatabase.CreateAsset(zm, ZonesPath);
            }
            AssetDatabase.SaveAssets();
            System.IO.File.WriteAllLines("Library/SuiyueHairLab/flow_v12.txt", flowLog); flowLog.Clear();
            Diagnose(b, km, C, sb);

            sb.AppendLine($"bow verts={nBow} tris={bowT.Count / 3}");
            sb.AppendLine($"cap verts={capVerts} tris={b.capT.Count / 3}");
            sb.AppendLine($"locks={lockCount} verts={nNew - capVerts} tris={b.lockT.Count / 3}");
            sb.AppendLine($"TOTAL verts={mesh.vertexCount} tris={(bowT.Count + b.capT.Count + b.lockT.Count) / 3} (original: {ov.Length} verts / {orig.triangles.Length / 3} tris)");
            Debug.Log(sb.ToString());
        }

        static void AddTri(List<int> l, int a, int b, int c) { l.Add(a); l.Add(b); l.Add(c); }

        static void FixWinding(Builder b, List<int> tris, Vector3 C)
        {
            // flip each triangle so its geometric normal faces away from the head centre
            for (int t = 0; t < tris.Count; t += 3)
            {
                var p0 = b.v[tris[t]]; var p1 = b.v[tris[t + 1]]; var p2 = b.v[tris[t + 2]];
                var n = Vector3.Cross(p1 - p0, p2 - p0); var c = (p0 + p1 + p2) / 3f;
                if (Vector3.Dot(n, c) < 0) { int x = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = x; }
            }
        }
        static void FixLockWinding(Builder b, Vector3 C) => FixWinding(b, b.lockT, C);

        // ---- centreline helpers ----
        static List<Vector3> CatmullResample(List<Vector3> pts, int rows)
        {
            // dense Catmull-Rom, then arc-length resample
            var dense = new List<Vector3>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var p0 = pts[Mathf.Max(0, i - 1)]; var p1 = pts[i]; var p2 = pts[i + 1]; var p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                for (int s = 0; s < 12; s++)
                {
                    float t = s / 12f, t2 = t * t, t3 = t2 * t;
                    dense.Add(0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            dense.Add(pts[pts.Count - 1]);
            var len = new float[dense.Count]; for (int i = 1; i < dense.Count; i++) len[i] = len[i - 1] + Vector3.Distance(dense[i], dense[i - 1]);
            var res = new List<Vector3>(); int k = 0;
            for (int r = 0; r <= rows; r++)
            {
                float target = len[len.Length - 1] * r / rows;
                while (k < len.Length - 2 && len[k + 1] < target) k++;
                float seg = len[k + 1] - len[k]; float t = seg > 1e-6f ? (target - len[k]) / seg : 0f;
                res.Add(Vector3.Lerp(dense[k], dense[k + 1], t));
            }
            return res;
        }

        static int lockSerial; static readonly List<string> flowLog = new List<string>();
        // 5-column arc strip along a centreline. widthFn(s) gives the full width at s in 0..1.
        static void EmitStrip(Builder b, List<Vector3> cl, System.Func<float, float> widthFn, float sag, float vRepeat, Vector3 C)
        {
            flowLog.Add(b.curKind + ":" + string.Join(" ", cl.Select(q => $"{q.x:F4},{q.y:F4},{q.z:F4}")));
            const int NC = 5;
            int rows = cl.Count; int baseIdx = b.v.Count;
            for (int j = 0; j < rows; j++)
            {
                float s = (float)j / (rows - 1);
                var P = cl[j];
                var T = (cl[Mathf.Min(rows - 1, j + 1)] - cl[Mathf.Max(0, j - 1)]).normalized;
                // outward reference: radial from the head centre on top of the head, horizontal radial below the equator (hanging hair)
                var rad = P - C; var hor = new Vector3(P.x, 0f, P.z); if (hor.sqrMagnitude < 1e-6f) hor = rad;
                float hw = S(0.03f, -0.03f, P.y);
                var outw = Vector3.Lerp(rad.normalized, hor.normalized, hw).normalized;
                outw = (outw - T * Vector3.Dot(outw, T)).normalized;     // make it perpendicular to the strand direction
                var B = Vector3.Cross(T, outw).normalized;              // across the strip
                var N = outw;                                           // outward normal of the strip
                float w = widthFn(s);
                for (int c = 0; c < NC; c++)
                {
                    float x = (float)c / (NC - 1) * 2f - 1f;           // -1..1
                    b.v.Add(P + B * (x * w * 0.5f) + N * (sag * w * (1f - x * x)));
                    b.uv.Add(new Vector2((float)c / (NC - 1), s * vRepeat));
                    b.lockId.Add(lockSerial); b.kind.Add(b.curKind);
                }
            }
            for (int j = 0; j < rows - 1; j++)
                for (int c = 0; c < NC - 1; c++)
                {
                    int a = baseIdx + j * NC + c, bb = a + 1, cc = a + NC, dd = cc + 1;
                    AddTri(b.lockT, a, bb, cc); AddTri(b.lockT, bb, dd, cc);
                }
            lockSerial++;
        }

        // Long locks: leave the head at the equator and hang along a smooth lobe. Fully deterministic: neighbouring locks share
        // phase (coherent waves), layers are ordered radially (no random jitter), so strips never cross or z-fight.
        static void MakeLong(Builder b, float[,] km, Vector3 C, float phi, int layer, float stepDeg, ref int count, bool tail = false)
        {
            float a = Mathf.Abs(phi);
            float yEnd = EnvLow(phi) + 0.06f - 0.032f * layer + 0.016f * Mathf.Sin(a * 0.31f + layer * 1.3f);
            float off = 0.007f + layer * 0.0065f;                                              // layer 0 innermost .. 2 outermost
            float thLeave = -4f;
            float thR = layer == 2 ? 62f : layer == 1 ? 44f : 24f;
            var pts = new List<Vector3>();
            pts.Add(Ell(phi, thR, CapK(km, phi, thR) - 0.04f));
            int nm = 4;
            for (int i = 0; i <= nm; i++)
            {
                float th = Mathf.Lerp(thR, thLeave, (float)i / nm);
                pts.Add(Ell(phi, th, CapK(km, phi, th) + off / R.y));
            }
            var edgeP = pts[pts.Count - 1]; float rEdge = new Vector2(edgeP.x, edgeP.z).magnitude; float yL = edgeP.y;
            yEnd = Mathf.Min(yEnd, yL - 0.12f);
            float scale = 0.80f + 0.10f * layer;
            float waveA = 0.010f, waveL = 0.20f + 0.03f * Mathf.Sin(a * 0.2f), ph0 = phi * 0.035f + layer * 0.9f;
            int nd = 8;
            for (int q = 1; q <= nd; q++)
            {
                float t = (float)q / nd; float y = Mathf.Lerp(yL, yEnd, t);
                float depth = yL - y;
                float target = Mathf.Max(rEdge + 0.004f, EnvR(phi, y) * scale);
                float rh = rEdge + (target - rEdge) * Mathf.Sin(Mathf.Pow(t, 0.75f) * Mathf.PI * 0.5f);
                rh *= 1f - 0.04f * S(0.85f, 1f, t);
                float env = S(0f, 0.3f, t);
                float dAng = waveA * Mathf.Sin(depth / waveL * 6.283f + ph0) * env / Mathf.Max(0.05f, rh) * Mathf.Rad2Deg;
                float dR = 0.35f * waveA * Mathf.Cos(depth / waveL * 6.283f + ph0) * env;
                float ph = (phi + dAng) * Mathf.Deg2Rad; float rr = rh + dR;
                pts.Add(new Vector3(rr * Mathf.Sin(ph), y, rr * Mathf.Cos(ph)));
            }
            var cl = CatmullResample(pts, 44);
            float ang = stepDeg * Mathf.Deg2Rad * 1.35f;
            EmitStrip(b, cl, s =>
            {
                int j = Mathf.Clamp(Mathf.RoundToInt(s * (cl.Count - 1)), 0, cl.Count - 1);
                float rh = Mathf.Max(0.06f, new Vector2(cl[j].x, cl[j].z).magnitude);
                float w = Mathf.Clamp(rh * ang, 0.022f, 0.056f);
                return w * RoundTip(s, 0.93f) * (1f + 0.10f * Mathf.Sin(s * Mathf.PI));
            }, 0.06f, 3f, C);
            count++;
        }

        // Sweep locks (half-up gathering): great-circle paths over the skull from the hairline zone to the bow knot, ordered
        // side by side so they converge without crossing. Starts exactly on the surface and rises, so there is no kinked root.
        static void MakeSweep(Builder b, float[,] km, Vector3 C, float phi0, int n, Vector3 knotDir, float lateral, ref int count)
        {
            float a0 = Mathf.Abs(phi0);
            float th0 = 70f - n * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(th0 * Mathf.Deg2Rad) * Mathf.Sin(phi0 * Mathf.Deg2Rad), Mathf.Sin(th0 * Mathf.Deg2Rad), Mathf.Cos(th0 * Mathf.Deg2Rad) * Mathf.Cos(phi0 * Mathf.Deg2Rad));
            Vector3 qk = new Vector3(knotDir.x / R.x, knotDir.y / R.y, knotDir.z / R.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, qk).normalized;
            Vector3 dk = (qk + side * lateral).normalized;
            var pts = new List<Vector3>(); int ns = 16;
            for (int i = 0; i <= ns; i++)
            {
                float t = (float)i / ns; float sm = t * t * (3 - 2 * t);
                Vector3 d = Vector3.Slerp(d0, dk, sm).normalized;
                float phi = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, th = Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg;
                float off = -0.004f + (0.014f + (n * 2 + (phi0 > 0 ? 1 : 0)) * 0.0028f) * S(0f, 0.25f, t);
                pts.Add(Ell(phi, th, CapK(km, phi, th) + off / R.y));
            }
            var cl = CatmullResample(pts, 36);
            EmitStrip(b, cl, s => 0.030f * (1f + 0.25f * Mathf.Sin(s * Mathf.PI)) * (1f - 0.92f * Mathf.Pow(S(0.82f, 1f, s), 1.2f)), 0.10f, 2f, C);
            count++;
        }

        // Released bundle: starts under the bow knot, fans out and falls over the back lobe (outermost layer). The bow becomes the tie.
        static void MakeRelease(Builder b, Vector3 C, Vector3 knot, int i, int n, ref int count)
        {
            float phiK = Mathf.Atan2(knot.x, knot.z) * Mathf.Rad2Deg; float r0 = new Vector2(knot.x, knot.z).magnitude;
            float f = (i - (n - 1) * 0.5f);
            float phiEnd = phiK + f * 7.5f;
            float yEnd = EnvLow(phiEnd) + 0.07f + 0.03f * Mathf.Sin(i * 1.9f);
            
            var pts = new List<Vector3>();
            pts.Add(new Vector3(knot.x, knot.y, knot.z));
            int nd = 8;
            for (int q = 1; q <= nd; q++)
            {
                float t = (float)q / nd;
                float y = Mathf.Lerp(knot.y, yEnd, t);
                float phi = Mathf.Lerp(phiK, phiEnd, Mathf.Pow(t, 0.8f));
                float rOutT = EnvR(Mathf.Lerp(phiK, phiEnd, t), y) * 0.95f; float rh = Mathf.Lerp(r0, rOutT, Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI * 0.5f));
                float dAng = 0.02f * Mathf.Sin((knot.y - y) / 0.19f * 6.283f + i * 0.7f) * S(0f, 0.3f, t) / Mathf.Max(0.05f, rh) * Mathf.Rad2Deg;
                float ph = (phi + dAng) * Mathf.Deg2Rad;
                pts.Add(new Vector3(rh * Mathf.Sin(ph), y, rh * Mathf.Cos(ph)));
            }
            var cl = CatmullResample(pts, 40);
            EmitStrip(b, cl, s => 0.040f * (1f + 0.12f * Mathf.Sin(s * Mathf.PI)) * RoundTip(s, 0.92f), 0.10f, 3f, C);
            count++;
        }

        // Soft hairline: short tapered tips of varying length along the cap edge, so the hairline reads as layered strands, not a cut.
        static void MakeFringe(Builder b, float[,] km, Vector3 C, float phi, int idx, ref int count)
        {
            float a = Mathf.Abs(phi);
            float h = Mathf.Abs((Mathf.Sin(idx * 12.9898f) * 43758.5453f) % 1f);
            float L = 0.008f + 0.016f * h + (a > 54f ? 0.012f : 0f);
            float yE = EdgeY(a);
            var pts = new List<Vector3>(); int ns = 4;
            for (int i = 0; i <= ns; i++)
            {
                float t = (float)i / ns; float y = Mathf.Lerp(yE + 0.012f, yE - L, t);
                float k = 1.1f, th = 0f; for (int it = 0; it < 4; it++) { th = ThetaOfY(y, k); k = CapK(km, phi, th); }
                float off = (i == 0 ? -0.002f : 0.0035f + 0.002f * Mathf.Sin(t * Mathf.PI));
                // slight sideways drift so neighbouring tips do not line up
                pts.Add(Ell(phi + Mathf.Sin(idx * 2.3f) * 1.2f * t, th, k + off / R.y));
            }
            var cl = CatmullResample(pts, 10);
            EmitStrip(b, cl, s => 0.0135f * (1f - 0.93f * Mathf.Pow(S(0.35f, 1f, s), 1.1f)), 0.10f, 1f, C);
            count++;
        }

        // Designed side locks in front of the ear: root at the temple, down the cheek with a gentle forward-then-back S, staggered lengths.
        static void MakeSide(Builder b, float[,] km, Vector3 C, float sign, int n, ref int count)
        {
            float phiR = 56f + n * 5.5f; float a = phiR;
            float thE = ThetaOfY(EdgeY(a), 1.07f);
            float yEnd = -0.115f - n * 0.065f;
            var pts = new List<Vector3>();
            float phiS = sign * phiR;
            pts.Add(Ell(phiS, thE + 32f, CapK(km, phiS, thE + 32f) - 0.03f));
            for (int i = 0; i <= 3; i++)
            {
                float th = Mathf.Lerp(thE + 28f, thE, i / 3f);
                pts.Add(Ell(phiS, th, CapK(km, phiS, th) + (0.007f + n * 0.004f) / R.y));
            }
            var last = pts[pts.Count - 1]; float rE = new Vector2(last.x, last.z).magnitude;
            int nd = 6;
            for (int q = 1; q <= nd; q++)
            {
                float t = (float)q / nd; float y = Mathf.Lerp(last.y, yEnd, t);
                float ang = (a + 13f * t - 7f * Mathf.Sin(t * Mathf.PI * 1.25f)) * Mathf.Deg2Rad;
                float rr = Mathf.Max(rE, 0.094f) + 0.012f * Mathf.Sin(t * Mathf.PI) + 0.005f * n;
                pts.Add(new Vector3(sign * rr * Mathf.Sin(ang), y, rr * Mathf.Cos(ang)));
            }
            var cl = CatmullResample(pts, 34);
            float w0 = 0.027f - n * 0.003f;
            EmitStrip(b, cl, s => w0 * (1f + 0.25f * Mathf.Sin(s * Mathf.PI)) * (1f - 0.94f * Mathf.Pow(S(0.55f, 1f, s), 1.3f)), 0.12f, 2f, C);
            count++;
        }


        // ---- ORIGINAL back-hair envelope (constraint extracted from the unmodified FBX hair mesh) ----
        const int EP = 60, EYN = 20; const float EY0 = -0.46f, EYS = 0.03f;     // phi 6deg bins, y bins of 3 cm from -0.46
        static float[,] envR = new float[EP, EYN]; static float[] envLow = new float[EP];
        static void BuildEnvelope(GameObject go, SkinnedMeshRenderer hair, Vector3[] ov, bool[] isRed, Vector3 C, StringBuilder sb)
        {
            var lists = new List<float>[EP, EYN]; var ys = new List<float>[EP];
            for (int i = 0; i < EP; i++) { ys[i] = new List<float>(); for (int j = 0; j < EYN; j++) lists[i, j] = new List<float>(); }
            var l2w = hair.transform.localToWorldMatrix;
            for (int k = 0; k < ov.Length; k++)
            {
                if (isRed[k]) continue;
                var p = go.transform.InverseTransformVector(l2w.MultiplyPoint3x4(ov[k]) - C);
                float rh = new Vector2(p.x, p.z).magnitude; if (rh < 0.09f) continue;
                float phi = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; int bi = Mathf.Clamp(Mathf.FloorToInt((phi + 180f) / 6f), 0, EP - 1);
                ys[bi].Add(p.y); int bj = Mathf.FloorToInt((p.y - EY0) / EYS); if (bj >= 0 && bj < EYN) lists[bi, bj].Add(rh);
            }
            var raw = new float[EP, EYN];
            for (int i = 0; i < EP; i++) for (int j = 0; j < EYN; j++) { var l = lists[i, j]; if (l.Count >= 4) { l.Sort(); raw[i, j] = l[Mathf.Min(l.Count - 1, (int)(l.Count * 0.75f))]; } }
            // fill gaps along y (linear between valid bins, hold at the ends), then blur over phi
            for (int i = 0; i < EP; i++)
            {
                int first = -1, last = -1; for (int j = 0; j < EYN; j++) if (raw[i, j] > 0) { if (first < 0) first = j; last = j; }
                if (first < 0) continue;
                for (int j = 0; j < EYN; j++) if (raw[i, j] <= 0)
                {
                    if (j < first) raw[i, j] = raw[i, first]; else if (j > last) raw[i, j] = raw[i, last];
                    else { int a = j; while (raw[i, a] <= 0) a--; int c = j; while (raw[i, c] <= 0) c++; raw[i, j] = Mathf.Lerp(raw[i, a], raw[i, c], (float)(j - a) / (c - a)); }
                }
            }
            for (int i = 0; i < EP; i++) for (int j = 0; j < EYN; j++) envR[i, j] = (raw[(i + EP - 1) % EP, j] + 2 * raw[i, j] + raw[(i + 1) % EP, j]) * 0.25f;
            var low = new float[EP];
            for (int i = 0; i < EP; i++) { var l = ys[i]; if (l.Count >= 25) { l.Sort(); low[i] = l[Mathf.Min(l.Count - 1, 2)]; } else low[i] = 99f; }
            for (int i = 0; i < EP; i++) { float s = 0; int n = 0; for (int d = -1; d <= 1; d++) { float v = low[(i + d + EP) % EP]; if (v < 50f) { s += v; n++; } } envLow[i] = n > 0 ? s / n : -0.2f; }
            var t = new StringBuilder("envelope lowest y by azimuth: ");
            for (int i = 0; i < EP; i += 3) t.Append($"{-180 + i * 6 + 3}:{envLow[i]:F2}/{envR[i, 4]:F2} ");
            sb.AppendLine(t.ToString());
        }
        static float EnvLow(float phi) { float f = (phi + 180f) / 6f - 0.5f; int i0 = Mathf.FloorToInt(f); float t = f - i0; return Mathf.Lerp(envLow[((i0 % EP) + EP) % EP], envLow[(((i0 + 1) % EP) + EP) % EP], t); }
        static float EnvR(float phi, float y)
        {
            float f = (phi + 180f) / 6f - 0.5f, g = Mathf.Clamp((y - EY0) / EYS - 0.5f, 0f, EYN - 1.001f);
            int i0 = Mathf.FloorToInt(f), j0 = Mathf.FloorToInt(g); float tp = f - i0, tg = g - j0;
            int ia = ((i0 % EP) + EP) % EP, ib = (((i0 + 1) % EP) + EP) % EP;
            return Mathf.Lerp(Mathf.Lerp(envR[ia, j0], envR[ib, j0], tp), Mathf.Lerp(envR[ia, j0 + 1], envR[ib, j0 + 1], tp), tg);
        }
        // rounded (elliptical) tip: full width until t0, then an elliptical close that never goes to a needle
        static float RoundTip(float s, float t0)
        {
            if (s <= t0) return 1f;
            float u = (s - t0) / (1f - t0); return Mathf.Max(0.10f, Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)));
        }

        // Centre-part framing lock: root on the part line, over the forehead top, past the temple, then falling in front of the ear.
        // Point on the skull/skin shell at azimuth phi (signed) and height y, lifted by off (m). Whole strand is a smooth function of (phi, y).
        static Vector3 ShellPoint(float[,] km, float phi, float y, float off, float grow)
        {
            float k = 1.1f, th = 0f;
            for (int it = 0; it < 5; it++) { th = ThetaOfY(y, k); k = CapK(km, phi, Mathf.Clamp(th, -39f, 119f)) + off / R.y; }
            return Ell(phi, th, k * (1f + grow));
        }
        static void MakePart(Builder b, float[,] km, Vector3 C, float sign, int n, ref int count)
        {
            float a0 = 1.2f + 1.7f * n; float y0 = 0.100f - 0.003f * n;
            float aS = 46f + 1.5f * n; float tS = 0.55f;                       // reaches the temple at t=tS, then falls
            float aT = 57f + 5.2f * n; float yEnd = -0.11f - 0.050f * n;
            float p = 0.8f + 0.5f * n; float curlPh = n * 1.7f;
            var pts = new List<Vector3>(); int N = 26; float ySurfEnd = 0f;
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N; float a, y;
                if (t <= tS)
                {
                    float u = t / tS; a = Mathf.Lerp(a0, aS, S(0f, 1f, Mathf.Pow(u, 0.92f)));
                    float yE = EdgeY(a);
                    y = yE + 0.016f * S(0f, 0.2f, u) + (y0 - yE - 0.016f) * Mathf.Pow(1f - u, p);
                    ySurfEnd = y;
                }
                else
                {
                    float u = (t - tS) / (1f - tS);
                    a = Mathf.Lerp(aS, aT, S(0f, 0.4f, u)) + 4.5f * Mathf.Sin(u * Mathf.PI * 1.6f + curlPh) * S(0.1f, 0.5f, u);
                    y = Mathf.Lerp(ySurfEnd, yEnd, S(0f, 1f, u * 0.9f + 0.1f * u * u));
                }
                float off = -0.012f + (0.018f + 0.0038f * n) * S(0f, 0.22f, t);
                float grow = (t > tS ? 0.18f * S(0f, 1f, (t - tS) / (1f - tS)) : 0f);
                pts.Add(ShellPoint(km, sign * a, y, off, grow));
            }
            var cl = CatmullResample(pts, 52);
            float w0 = 0.027f - 0.001f * n;
            EmitStrip(b, cl, s => w0 * (1f + 0.12f * Mathf.Sin(s * Mathf.PI)) * RoundTip(s, 0.84f), 0.08f, 2f, C);
            count++;
        }


        // Bang clump: from the part, diagonally across the forehead, ending in a soft pointed tip above the eye line.
        static void MakeBang(Builder b, float[,] km, Vector3 C, float phi0, float phiEnd, float y0, float yTip, int k, float width, float sag, float offMax, float tipT, ref int count)
        {
            var pts = new List<Vector3>(); int N = 14;
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N;
                float phi = Mathf.Lerp(phi0, phiEnd, S(0f, 1f, Mathf.Pow(t, 0.85f))) + Mathf.Sign(phiEnd - phi0) * 2.5f * Mathf.Sin(t * Mathf.PI * 1.3f + k * 1.3f) * S(0.2f, 0.6f, t);
                float y = Mathf.Lerp(y0, yTip, S(0f, 1f, Mathf.Pow(t, 0.8f)));
                float off = -0.012f + (offMax + 0.012f) * S(0f, 0.5f, t);
                pts.Add(ShellPoint(km, phi, y, off, 0f));
            }
            var cl = CatmullResample(pts, 28);
            EmitStrip(b, cl, s => width * (1f + 0.12f * Mathf.Sin(s * Mathf.PI)) * RoundTip(s, tipT), sag, 2f, C);
            count++;
        }

        // Ear-front side group: roots tucked under the bangs at the temple, then a soft S-wave down the cheek to a thin tip.
        static void MakeSide2(Builder b, float[,] km, Vector3 C, float sign, int k, ref int count)
        {
            float a0 = 30f + 8f * k, aT = 48f + 10f * k, yEnd = -0.14f - 0.095f * k;
            var pts = new List<Vector3>(); int N = 30;
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N;
                float a = Mathf.Lerp(a0, aT, S(0f, 0.55f, t)) + 4f * Mathf.Sin(t * Mathf.PI * 1.7f + k * 1.9f) * S(0.25f, 0.6f, t);
                float y = Mathf.Lerp(0.088f, yEnd, S(0f, 1f, Mathf.Pow(t, 0.85f)));
                float off = -0.012f + (0.016f + 0.004f * k) * S(0f, 0.3f, t);
                float grow = 0.05f * S(0.4f, 1f, t);
                pts.Add(ShellPoint(km, sign * a, y, off, grow));
            }
            var cl = CatmullResample(pts, 50);
            float w0 = 0.017f - 0.001f * k;
            EmitStrip(b, cl, s => w0 * (1f + 0.15f * Mathf.Sin(s * Mathf.PI)) * Mathf.Lerp(1f, 0.30f, S(0.65f, 1f, s)), 0.55f, 2f, C);
            count++;
        }


        // Crown flow strip: combed from behind the crown, over the top and forward into the bangs (continuous top-to-forehead flow).
        static void MakeFlow(Builder b, float[,] km, Vector3 C, float phiS, float thS, float phiE, float thE, int k, ref int count)
        {
            Vector3 D(float ph, float th) => new Vector3(Mathf.Cos(th * Mathf.Deg2Rad) * Mathf.Sin(ph * Mathf.Deg2Rad), Mathf.Sin(th * Mathf.Deg2Rad), Mathf.Cos(th * Mathf.Deg2Rad) * Mathf.Cos(ph * Mathf.Deg2Rad));
            Vector3 d0 = D(phiS, thS), d1 = D(phiE, thE);
            var pts = new List<Vector3>(); int N = 16;
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N; Vector3 d = Vector3.Slerp(d0, d1, S(0f, 1f, t)).normalized;
                float ph = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, th = Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg;
                float off = -0.010f + (0.0045f + 0.0012f * (k % 3) + 0.010f) * S(0f, 0.3f, t);
                pts.Add(Ell(ph, th, CapK(km, ph, th) + off / R.y));
            }
            // continue down the forehead wall so the flow lands in the bang roots (no gap between crown and forehead hair)
            for (int q = 1; q <= 6; q++) pts.Add(ShellPoint(km, phiE, Mathf.Lerp(0.104f, 0.082f, q / 6f), 0.0055f + 0.0012f * (k % 3), 0f));
            var cl = CatmullResample(pts, 36);
            EmitStrip(b, cl, s => 0.050f * (1f + 0.10f * Mathf.Sin(s * Mathf.PI)) * RoundTip(s, 0.90f), 0.35f, 2f, C);
            count++;
        }

        // ---- diagnostics ----
        static void Diagnose(Builder b, float[,] km, Vector3 C, StringBuilder sb)
        {
            // 1) near-coincident vertices belonging to different locks (z-fight / interpenetration proxy)
            var grid = new Dictionary<long, List<int>>(); int nLockV = b.lockId.Count; int capV = b.v.Count - nLockV; int hits = 0; const float cell = 0.003f;
            long Key(int x, int y, int z) => ((long)(x + 4096) << 40) ^ ((long)(y + 4096) << 20) ^ (long)(z + 4096);
            for (int i = 0; i < nLockV; i++)
            {
                var p = b.v[capV + i]; int cx = Mathf.FloorToInt(p.x / cell), cy = Mathf.FloorToInt(p.y / cell), cz = Mathf.FloorToInt(p.z / cell);
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++)
                    if (grid.TryGetValue(Key(cx + dx, cy + dy, cz + dz), out var l))
                        foreach (var j in l) if (b.lockId[j] != b.lockId[i] && (b.v[capV + j] - p).sqrMagnitude < 0.0012f * 0.0012f) hits++;
                var kk = Key(cx, cy, cz); if (!grid.TryGetValue(kk, out var lst)) grid[kk] = lst = new List<int>(); lst.Add(i);
            }
            sb.AppendLine($"DIAG near-coincident vertex pairs between different locks (<1.2mm): {hits}");
            // 2) strip twist: max angle between consecutive row normals; 3) root embedding vs cap; 4) tip widths
            int rowsPer = 0; { int id0 = b.lockId[0]; while (rowsPer < nLockV && b.lockId[rowsPer] == id0) rowsPer++; }
            int nStrips = 0, twisted = 0; float maxTw = 0f, minTip = 1e9f, sumTip = 0f; int unembedded = 0;
            int nv = nLockV; int pos = 0;
            while (pos < nv)
            {
                int id = b.lockId[pos]; int end = pos; while (end < nv && b.lockId[end] == id) end++;
                int rows = (end - pos) / 5; float stripMax = 0f;
                Vector3 prevN = Vector3.zero;
                for (int r = 0; r < (int)(rows * 0.88f); r++)
                {
                    var a = b.v[capV + pos + r * 5]; var c = b.v[capV + pos + r * 5 + 4]; var m = b.v[capV + pos + r * 5 + 2];
                    var tdir = r + 1 < rows ? b.v[capV + pos + (r + 1) * 5 + 2] - m : m - b.v[capV + pos + (r - 1) * 5 + 2];
                    var nrm = Vector3.Cross(c - a, tdir).normalized;
                    if (r > 0 && prevN != Vector3.zero) stripMax = Mathf.Max(stripMax, Vector3.Angle(prevN, nrm));
                    prevN = nrm;
                }
                float tipW = Vector3.Distance(b.v[capV + pos + (rows - 1) * 5], b.v[capV + pos + (rows - 1) * 5 + 4]);
                minTip = Mathf.Min(minTip, tipW); sumTip += tipW; nStrips++; maxTw = Mathf.Max(maxTw, stripMax); if (stripMax > 25f) twisted++;
                var root = b.v[capV + pos + 2]; float phi = Mathf.Atan2(root.x, root.z) * Mathf.Rad2Deg, th = Mathf.Asin(Mathf.Clamp(root.y / root.magnitude, -1, 1)) * Mathf.Rad2Deg;
                var qq = new Vector3(root.x / R.x, root.y / R.y, root.z / R.z).magnitude; if (qq > CapK(km, phi, Mathf.Min(th, 119f)) - 0.005f) unembedded++;
                pos = end;
            }
            sb.AppendLine($"DIAG strips={nStrips} max row-to-row normal flip={maxTw:F1}deg strips over 25deg={twisted} tip width min={minTip * 1000f:F1}mm mean={sumTip / Mathf.Max(1, nStrips) * 1000f:F1}mm roots NOT sunk into cap={unembedded}");
        }

        static void MakeStrandTexture(Color avg)
        {
            const int W = 64, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W, v = (float)y / H;
                    float n = 0.5f + 0.5f * Mathf.Sin(u * 6.283f * 7f + Mathf.Sin(v * 6.283f * 2f) * 0.8f);
                    n = 0.5f * n + 0.5f * (0.5f + 0.5f * Mathf.Sin(u * 6.283f * 17f + v * 3f));
                    float k = Mathf.Lerp(0.82f, 1.12f, n) * Mathf.Lerp(1.05f, 0.9f, v) * Mathf.Lerp(0.5f, 1f, 1f - Mathf.SmoothStep(0.36f, 0.5f, Mathf.Abs(u - 0.5f)));
                    t.SetPixel(x, y, new Color(Mathf.Clamp01(avg.r * k), Mathf.Clamp01(avg.g * k), Mathf.Clamp01(avg.b * k), 1f));
                }
            t.Apply();
            System.IO.File.WriteAllBytes(TexPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }
    }
}

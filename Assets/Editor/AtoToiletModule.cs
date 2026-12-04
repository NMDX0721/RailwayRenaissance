using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using RailwayRenaissance.Cab;

// Single-compartment toilet module at the rear end of the passenger car, built by LENGTHENING the car behind the old rear end wall (z 17.5).
// The new segment z 17.5 .. 17.5 + AddedLength holds: roof / ceiling / floor / side walls / underframe continuation, a toilet cell on the +x side only,
// and an open through-passage (x -0.49 .. +0.49) to the gangway door, which moves back with the rear end wall.
// Bogies, the roof mesh asset Barrel_Roof and every saloon part stay untouched. Build() is idempotent: it unshifts the moved end pieces, deletes
// the previous Toilet_Module_v1 group and rebuilds it.
public static class AtoToiletModule
{
    public const float AddedLength = 1.70f;
    const string GroupName = "Toilet_Module_v1";
    const float OldEnd = 17.5f;
    const string MeshFolder = "Assets/Models/Cab/NF5KBodyMeshes";
    const string ReviewDir = "tools/ato_track/review/toilet";

    // cell interior faces (car space)
    const float PartX = 0.41f;        // partition centre (x .39 .. .43), the passage stays clear for x < .39
    const float CellX0 = 0.43f, CellX1 = 1.35f;
    const float CellZ0 = 17.565f;     // front lining face
    static float CellZ1 => OldEnd + AddedLength - 0.065f;   // rear lining face (end wall inner face at +L - .045, lining .02)

    static readonly HashSet<string> EndShell = new HashSet<string>
    {
        "Rear_End_Wall", "Rear_Curved_Roof_Cap", "Rear_Gangway_Door", "Rear_Door_Window_Stile", "Rear_Door_Window_Header", "Rear_Door_Window_Painted_Spandrel",
        "Rear_Door_Window_Metal_Press_Lip", "Rear_Door_Window_Frame", "Rear_Door_Window_Recess_Return", "Rear_Door_Window_Inner_Finishing_Lip", "Rear_Door_Window_Fill",
        "Rear_Gangway_Bellows", "Rear_Gangway_Bellows_Top", "Rear_Gangway_Plate"
    };

    static Transform car, G;

    // ------------------------------------------------------------------ helpers
    static Material M(string n)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + n + ".mat");
        if (m == null) Debug.LogError("TOILET missing material " + n);
        return m;
    }

    // ---- rounded-rectangle window meshes (plane normal along +-x, local u = z, v = y) ----
    static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 want)
    {
        int i = v.Count; if (Vector3.Dot(Vector3.Cross(b - a, c - a), want) < 0) { var tmp = b; b = c; c = tmp; }
        v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }
    static List<Vector2> RoundedOutline(float hz, float hy, float r, float grow)
    {
        var pts = new List<Vector2>(); const int seg = 8; hz += grow; hy += grow; r += grow;
        for (int k = 0; k < 4; k++)
        {
            float sz = (k == 0 || k == 3) ? 1 : -1, sy = k < 2 ? 1 : -1;
            var ctr = new Vector2(sz * (hz - r), sy * (hy - r)); float a0 = (k == 0 ? 0 : k == 1 ? 90 : k == 2 ? 180 : 270) * Mathf.Deg2Rad;
            for (int i = 0; i <= seg; i++) { float a = a0 + i * (Mathf.PI / 2) / seg; pts.Add(ctr + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
        }
        return pts;
    }
    static Mesh SaveMesh(string name, List<Vector3> v, List<int> t)
    {
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        { float z0 = float.MaxValue, z1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue; foreach (var q in v) { z0 = Mathf.Min(z0, q.z); z1 = Mathf.Max(z1, q.z); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y); } var uv = new List<Vector2>(); foreach (var q in v) uv.Add(new Vector2((q.z - z0) / Mathf.Max(1e-4f, z1 - z0), (q.y - y0) / Mathf.Max(1e-4f, y1 - y0))); m.SetUVs(0, uv); }
        string path = MeshFolder + "/" + name + ".asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); return m;
    }
    static Vector3 P(float x, Vector2 q) => new Vector3(x, q.y, q.x);   // (u,v) -> local (x, y=v, z=u)
    static Mesh RoundedPlane(string name, float hz, float hy, float r, float nx)
    {
        var o = RoundedOutline(hz, hy, r, 0f); var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < o.Count; i++) Tri(v, t, P(0, Vector2.zero), P(0, o[i]), P(0, o[(i + 1) % o.Count]), new Vector3(nx, 0, 0));
        return SaveMesh(name, v, t);
    }
    static Mesh RoundedRingBoth(string name, float hz, float hy, float r, float w)
    {
        var a = RoundedOutline(hz, hy, r, 0f); var b = RoundedOutline(hz, hy, r, w); var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < a.Count; i++)
        {
            int j = (i + 1) % a.Count;
            Tri(v, t, P(0, a[i]), P(0, b[i]), P(0, b[j]), Vector3.left); Tri(v, t, P(0, a[i]), P(0, b[j]), P(0, a[j]), Vector3.left);
        }
        return SaveMesh(name, v, t);
    }
    static Mesh RoundedRing(string name, float hz, float hy, float r, float w)
    {
        var a = RoundedOutline(hz, hy, r, 0f); var b = RoundedOutline(hz, hy, r, w); var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < a.Count; i++)
        {
            int j = (i + 1) % a.Count;
            Tri(v, t, P(0, a[i]), P(0, b[i]), P(0, b[j]), Vector3.right); Tri(v, t, P(0, a[i]), P(0, b[j]), P(0, a[j]), Vector3.right);
        }
        return SaveMesh(name, v, t);
    }
    // The four triangular-ish pieces between the rectangular wall opening and the rounded outline, as prisms from xIn to xOut (relative to the object).
    static Mesh CornerFills(string name, float hz, float hy, float r, float xIn, float xOut)
    {
        var v = new List<Vector3>(); var t = new List<int>(); const int seg = 8;
        for (int k = 0; k < 4; k++)
        {
            float sz = (k == 0 || k == 3) ? 1 : -1, sy = k < 2 ? 1 : -1; var corner = new Vector2(sz * hz, sy * hy);
            var ctr = new Vector2(sz * (hz - r), sy * (hy - r)); float a0 = (k == 0 ? 0 : k == 1 ? 90 : k == 2 ? 180 : 270) * Mathf.Deg2Rad;
            var arc = new List<Vector2>(); for (int i = 0; i <= seg; i++) { float a = a0 + i * (Mathf.PI / 2) / seg; arc.Add(ctr + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            for (int i = 0; i < seg; i++)
            {
                Tri(v, t, P(xIn, corner), P(xIn, arc[i]), P(xIn, arc[i + 1]), Vector3.left);       // room-side face
                Tri(v, t, P(xOut, corner), P(xOut, arc[i]), P(xOut, arc[i + 1]), Vector3.right);   // outside face
                var toHole = new Vector3(0, ctr.y - (arc[i].y + arc[i + 1].y) / 2, ctr.x - (arc[i].x + arc[i + 1].x) / 2);   // reveal faces the opening
                Tri(v, t, P(xIn, arc[i]), P(xOut, arc[i]), P(xOut, arc[i + 1]), toHole); Tri(v, t, P(xIn, arc[i]), P(xOut, arc[i + 1]), P(xIn, arc[i + 1]), toHole);
            }
        }
        return SaveMesh(name, v, t);
    }
    static GameObject AddMeshObj(string n, Mesh m, Material mat, Vector3 pos)
    {
        var o = new GameObject(n); o.layer = 30; o.transform.SetParent(G, false); o.transform.localPosition = pos; o.AddComponent<MeshFilter>().sharedMesh = m;
        var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return o;
    }

    // Water: very dark teal, near-mirror smooth, with a faint ripple normal map so the highlight breaks up like a moving surface.
    static Material WaterMat()
    {
        const string tp = "Assets/Resources/Cab/Toilet_Water_Normal.png";
        var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
        {
            float u = x / 128f * Mathf.PI * 2f, v = y / 128f * Mathf.PI * 2f;
            float dx = Mathf.Cos(u * 3f + Mathf.Sin(v * 2f)) * .5f + Mathf.Cos(u * 5f + v * 3f) * .25f, dy = Mathf.Cos(v * 3f + Mathf.Sin(u * 2f)) * .5f + Mathf.Cos(v * 5f - u * 3f) * .25f;
            var n = new Vector3(-dx * .35f, -dy * .35f, 1f).normalized;
            tex.SetPixel(x, y, new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1f));
        }
        File.WriteAllBytes(tp, tex.EncodeToPNG()); AssetDatabase.ImportAsset(tp);
        var imp = AssetImporter.GetAtPath(tp) as TextureImporter; if (imp != null) { imp.textureType = TextureImporterType.NormalMap; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
        var m = MakeMat("Toilet_Water", new Color(.55f, .78f, .84f, .38f), .94f, 0f);   // clear, slightly green water: transparent so the bowl floor shows through
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10);
        m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); m.SetFloat("_BumpScale", .22f); m.SetTextureScale("_BumpMap", new Vector2(2, 2)); m.EnableKeyword("_NORMALMAP");
        var ws = Shader.Find("RR/ToiletWater");
        if (ws != null) { m.shader = ws; m.SetColor("_Shallow", new Color(.46f, .74f, .80f)); m.SetColor("_Deep", new Color(.06f, .24f, .30f)); m.SetFloat("_Opacity", .30f); m.SetFloat("_Gloss", .45f); m.SetFloat("_Visible", 1f); m.SetFloat("_RippleAmp", .05f); m.SetFloat("_RippleScale", 48f); m.renderQueue = 3000; }
        else Debug.LogWarning("TOILET RR/ToiletWater shader not found; water keeps the URP Lit fallback");
        m.SetFloat("_SpecularHighlights", 1f); EditorUtility.SetDirty(m); return m;
    }

    // Lighting-independent glow for the frosted window pane (night light from the corridor outside, so it must never go black).
    static Material UnlitMat(string name, Color c)
    {
        string path = "Assets/Resources/Cab/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); EditorUtility.SetDirty(m); return m;
    }

    static Material MirrorMat()
    {
        const string path = "Assets/Resources/Cab/Toilet_Mirror_Planar.mat";
        var sh = Shader.Find("RR/PlanarMirror"); var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
        m.SetColor("_Tint", new Color(.86f, .93f, .95f)); m.SetColor("_Fallback", new Color(.16f, .19f, .20f)); m.SetFloat("_Strength", 1f);
        EditorUtility.SetDirty(m); return m;
    }

    // The Blender water cap in the bowl mesh stays in the model but is drawn invisible: the live surface is a runtime disc (flush animation, slosh).
    static Material WaterHiddenMat()
    {
        var src = WaterMat(); const string path = "Assets/Resources/Cab/Toilet_Water_Cap_Hidden.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); } else m.CopyPropertiesFromMaterial(src);
        m.shader = src.shader; m.SetFloat("_Visible", 0f); EditorUtility.SetDirty(m); return m;
    }

    // Unit superellipse disc in the xz plane (normal +y), scaled by the owner to the basin / bowl radii.
    static Mesh DiscMesh()
    {
        const string path = MeshFolder + "/Toilet_Water_Disc.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } else m.Clear();
        const int n = 64, rings = 8; var v = new List<Vector3> { Vector3.zero }; var t = new List<int>();   // concentric rings so the flush shader can dip a funnel into the surface
        for (int r = 1; r <= rings; r++) for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n, c = Mathf.Cos(a), s2 = Mathf.Sin(a), k = r / (float)rings; v.Add(new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / 2.4f) * k, 0f, Mathf.Sign(s2) * Mathf.Pow(Mathf.Abs(s2), 2f / 2.4f) * k)); }
        for (int i = 0; i < n; i++) { t.Add(0); t.Add(1 + (i + 1) % n); t.Add(1 + i); }
        for (int r = 1; r < rings; r++) for (int i = 0; i < n; i++)
        {
            int a0 = 1 + (r - 1) * n + i, a1 = 1 + (r - 1) * n + (i + 1) % n, b0 = 1 + r * n + i, b1 = 1 + r * n + (i + 1) % n;
            t.Add(a0); t.Add(a1); t.Add(b1); t.Add(a0); t.Add(b1); t.Add(b0);
        }
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); EditorUtility.SetDirty(m); return m;
    }

    static GameObject WaterDisc(string n, Material mat, Vector3 pos)
    {
        var o = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); o.layer = 30; o.transform.SetParent(G, false); o.transform.localPosition = pos;
        o.GetComponent<MeshFilter>().sharedMesh = DiscMesh(); var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return o;
    }

    // Anti-slip washroom floor tile: 30 cm warm-grey tiles with grout lines and a speckle, tiled over the cell.
    static Material FloorTileMat()
    {
        const string tp = "Assets/Resources/Cab/Toilet_Floor_Tile.png";
        var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true); var rnd = new System.Random(7);
        for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
        {
            float g = (float)rnd.NextDouble(); float sp = (g > .93f ? .06f : g < .06f ? -.05f : 0f) + (float)(rnd.NextDouble() - .5) * .025f;
            int ex = Mathf.Min(x, 255 - x), ey = Mathf.Min(y, 255 - y), e = Mathf.Min(ex, ey);
            Color c = new Color(.44f, .43f, .40f) + new Color(sp, sp, sp);
            if (e < 3) c = new Color(.16f, .16f, .15f); else if (e < 6) c *= .88f;
            tex.SetPixel(x, y, c);
        }
        File.WriteAllBytes(tp, tex.EncodeToPNG()); AssetDatabase.ImportAsset(tp);
        var imp = AssetImporter.GetAtPath(tp) as TextureImporter; if (imp != null) { imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.SaveAndReimport(); }
        var m = MakeMat("Toilet_Floor", Color.white, .32f, 0f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); m.SetTextureScale("_BaseMap", new Vector2(3f, 5f)); EditorUtility.SetDirty(m); return m;
    }

    // Revolve a (r, y) profile pair list around the y axis. Front faces point to the right of the travel direction (r to the right, y up).
    static Mesh LatheMesh(string name, float[] prof, int seg = 40)
    {
        int n = prof.Length / 2; var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < n; i++) for (int j = 0; j < seg; j++) { float a = j * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * prof[i * 2], prof[i * 2 + 1], Mathf.Sin(a) * prof[i * 2])); }
        for (int i = 0; i < n - 1; i++) for (int j = 0; j < seg; j++)
        {
            int j1 = (j + 1) % seg, a0 = i * seg + j, a1 = i * seg + j1, b0 = (i + 1) * seg + j, b1 = (i + 1) * seg + j1;
            t.Add(a0); t.Add(b0); t.Add(b1); t.Add(a0); t.Add(b1); t.Add(a1);
        }
        string path = MeshFolder + "/" + name + ".asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } else m.Clear();
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); EditorUtility.SetDirty(m); return m;
    }

    // ---- rubbish meshes ----
    static float VNoise(Vector3 p, int seed)
    {
        float H(int x, int y, int z) { unchecked { uint h = (uint)(x * 73856093 ^ y * 19349663 ^ z * 83492791 ^ seed * 40503); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; return (h & 0xffff) / 65535f; } }
        int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z); float fx = p.x - xi, fy = p.y - yi, fz = p.z - zi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(H(xi, yi, zi), H(xi + 1, yi, zi), fx), L(H(xi, yi + 1, zi), H(xi + 1, yi + 1, zi), fx), fy), L(L(H(xi, yi, zi + 1), H(xi + 1, yi, zi + 1), fx), L(H(xi, yi + 1, zi + 1), H(xi + 1, yi + 1, zi + 1), fx), fy), fz);
    }
    // Crumpled paper: low-poly sphere pushed in and out by ridged noise, flat shaded so every crease catches light. About 3 cm radius.
    static Mesh CrumpleMesh(string name, int seed, float soft, int seg)
    {
        int rings = seg - 2; var pts = new Vector3[(rings + 1) * seg]; const float R = .030f;
        for (int i = 0; i <= rings; i++) for (int j = 0; j < seg; j++)
        {
            float th = Mathf.PI * i / rings, ph = Mathf.PI * 2f * j / seg; var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
            float n1 = VNoise(d * 2.1f + Vector3.one * 7.3f, seed), n2 = VNoise(d * 4.3f, seed + 9); float ridge = 1f - Mathf.Abs(n1 * 2f - 1f) * 1.6f;
            float rr = R * (1f + (n1 - .5f) * 2f * soft + (ridge - .5f) * soft * .9f + (n2 - .5f) * soft * .6f);
            pts[i * seg + j] = d * rr;
        }
        var v = new List<Vector3>(); var t = new List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 c) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(k); t.Add(k + 2); t.Add(k + 1); }
        for (int i = 0; i < rings; i++) for (int j = 0; j < seg; j++)
        {
            int j1 = (j + 1) % seg; var a = pts[i * seg + j]; var b = pts[i * seg + j1]; var c = pts[(i + 1) * seg + j]; var e = pts[(i + 1) * seg + j1];
            if (i > 0) Tri(a, b, c); if (i < rings - 1) Tri(b, e, c);
        }
        return SaveTrashMesh(name, v, t);
    }
    static Mesh SaveTrashMesh(string name, List<Vector3> v, List<int> t)
    {
        string path = MeshFolder + "/" + name + ".asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } else m.Clear();
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); EditorUtility.SetDirty(m); return m;
    }
    // Paper cup: tapered, rolled lip, open top, 9 cm tall, pivot at mid-height so it tumbles naturally.
    static Mesh CupMesh() => LatheMesh("Trash_Paper_Cup", new[] { 0f, -.045f, .024f, -.045f, .0325f, .040f, .0365f, .046f, .0335f, .049f, .0305f, .043f, .022f, -.040f, 0f, -.040f }, 28);
    // Drinks can: chamfered ends and a recessed top, 11.5 cm tall.
    static Mesh CanMesh() => LatheMesh("Trash_Can", new[] { 0f, -.057f, .024f, -.057f, .0295f, -.050f, .033f, -.046f, .033f, .046f, .0295f, .052f, .028f, .056f, .021f, .054f, .021f, .0575f, 0f, .0575f }, 28);
    // Snack wrapper: a thin crinkled sheet, 9 x 6 cm, double sided.
    static Mesh WrapperMesh()
    {
        const int nx = 9, nz = 6; var v = new List<Vector3>(); var t = new List<int>();
        Vector3 P(int i, int j) { float x = (i / (float)(nx - 1) - .5f) * .09f, z = (j / (float)(nz - 1) - .5f) * .06f; float y = .006f * Mathf.Sin(i * 1.7f + j * .9f) + .004f * Mathf.Sin(j * 2.3f - i * .6f) + .072f * Mathf.Abs(x) - .004f; return new Vector3(x, y, z); }
        for (int i = 0; i < nx - 1; i++) for (int j = 0; j < nz - 1; j++)
        {
            Vector3 a = P(i, j), b = P(i + 1, j), c = P(i, j + 1), d = P(i + 1, j + 1);
            int k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
        }
        return SaveTrashMesh("Trash_Wrapper", v, t);
    }

    // Spilt water on the floor: same water shader and tint, but calmer and with a ragged, soft rim (no clean ellipse).
    static Material PuddleMat(Material src)
    {
        const string path = "Assets/Resources/Cab/Toilet_Puddle.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); } else m.CopyPropertiesFromMaterial(src);
        m.shader = src.shader; m.SetFloat("_Opacity", .26f); m.SetFloat("_RippleAmp", .012f); m.SetFloat("_RippleScale", 30f); m.SetFloat("_EdgeSoft", 1f); m.SetFloat("_Gloss", .6f);
        EditorUtility.SetDirty(m); return m;
    }

    // Flat superellipse ring (xz plane) of given half-axes and width: limescale line on the basin wall.
    static Mesh SuperRingMesh(string name, float rx, float rz, float w)
    {
        const int n = 64; var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n, c = Mathf.Cos(a), s2 = Mathf.Sin(a); float px = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / 3f), pz = Mathf.Sign(s2) * Mathf.Pow(Mathf.Abs(s2), 2f / 3f);
            v.Add(new Vector3(px * (rx + w), 0, pz * (rz + w))); v.Add(new Vector3(px * (rx - w), 0, pz * (rz - w)));
        }
        for (int i = 0; i < n; i++) { int a0 = i * 2, a1 = i * 2 + 1, b0 = ((i + 1) % n) * 2, b1 = ((i + 1) % n) * 2 + 1; t.Add(a0); t.Add(b1); t.Add(a1); t.Add(a0); t.Add(b0); t.Add(b1); }
        if (Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).y < 0f) for (int k = 0; k < t.Count; k += 3) { int tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp; }   // face up
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static Mesh StreamMesh()
    {   // two crossed vertical strips from y 0 down to y -1, u across, v along
        const string path = MeshFolder + "/Toilet_Tap_Stream.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } else m.Clear();
        float w = .0045f;
        m.SetVertices(new[] { new Vector3(-w, 0, 0), new Vector3(w, 0, 0), new Vector3(-w, -1, 0), new Vector3(w, -1, 0), new Vector3(0, 0, -w), new Vector3(0, 0, w), new Vector3(0, -1, -w), new Vector3(0, -1, w) });
        m.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
        m.SetTriangles(new[] { 0, 1, 3, 0, 3, 2, 4, 5, 7, 4, 7, 6 }, 0); m.RecalculateNormals(); m.RecalculateBounds(); EditorUtility.SetDirty(m); return m;
    }

    static Material FlowMat(string name, float rings, Color c)
    {
        string path = "Assets/Resources/Cab/" + name + ".mat"; var sh = Shader.Find("RR/WaterStream");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
        m.SetFloat("_Rings", rings); m.SetColor("_Color", c); EditorUtility.SetDirty(m); return m;
    }

    static HoloAction Anchor(string n, Transform parent, Vector3 localPos, string word, float range, UnityEngine.Events.UnityAction target)
    {
        var go = new GameObject(n); go.layer = 30; go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
        var act = go.AddComponent<HoloAction>(); act.word = word; act.range = range;
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(act.onSuccess, target);
        return act;
    }

    // Same colour as the source material but plain (no maps, no grain): used for the washroom walls so they read clean.
    static Material SmoothCopy(Material src, string name)
    {
        var c = src != null && src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
        var m = MakeMat(name, c, .30f, 0f);
        m.SetTexture("_BaseMap", null); m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); m.mainTextureScale = Vector2.one; EditorUtility.SetDirty(m); return m;
    }

    // Door-header sign face: texture from tools/passenger/build_toilet_sign.py, double-sided, with a little emission so it stays legible at night.
    static Material SignFaceMat()
    {
        const string tp = "Assets/Textures/Passenger/Toilet_Sign.png"; AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
        var ti = AssetImporter.GetAtPath(tp) as TextureImporter; if (ti != null) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.filterMode = FilterMode.Trilinear; ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport(); }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        var m = MakeMat("Toilet_Sign_Face", Color.white, .35f, 0f, new Color(.62f, .62f, .62f));
        m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m;
    }

    static Material MakeMat(string name, Color c, float smooth, float metal, Color? emission = null)
    {
        string path = "Assets/Resources/Cab/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        EditorUtility.SetDirty(m); return m;
    }

    static GameObject Prim(PrimitiveType t, string name, Vector3 c, Vector3 s, Material m, bool shadow = false, Quaternion? rot = null, Transform parent = null)
    {
        var o = GameObject.CreatePrimitive(t); o.name = name; o.layer = 30; o.transform.SetParent(parent != null ? parent : G, false);
        o.transform.localPosition = c; o.transform.localScale = s; if (rot.HasValue) o.transform.localRotation = rot.Value;
        var r = o.GetComponent<Renderer>(); r.sharedMaterial = m; if (!shadow) r.shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(o.GetComponent<Collider>());
        return o;
    }
    static GameObject Box(string n, Vector3 c, Vector3 s, Material m, bool shadow = false, Quaternion? rot = null, Transform parent = null) => Prim(PrimitiveType.Cube, n, c, s, m, shadow, rot, parent);
    // box from min/max corners
    static GameObject BoxMM(string n, Vector3 mn, Vector3 mx, Material m, bool shadow = false, Transform parent = null) => Box(n, (mn + mx) / 2, mx - mn, m, shadow, null, parent);
    // vertical elliptical cylinder: footprint dx x dz, total height h
    static GameObject Cyl(string n, Vector3 c, float dx, float h, float dz, Material m, Quaternion? rot = null, Transform parent = null) => Prim(PrimitiveType.Cylinder, n, c, new Vector3(dx, h / 2, dz), m, false, rot, parent);

    // GUI/Text Shader ignores depth (the WC sign showed through the roof at grazing angles): same shader with ZTest LEqual.
    static Material DepthTestedText(Font font)
    {
        const string path = "Assets/Resources/Cab/Toilet_Label_Text.mat";
        var sh = Shader.Find("RR/WorldText"); if (sh == null) return font.material;
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
        m.mainTexture = font.material.mainTexture; EditorUtility.SetDirty(m); return m;
    }

    static TextMesh Label(string text, Vector3 pos, float h, Color col, Quaternion rot, Font font, Transform parent = null)
    {
        var o = new GameObject("Text"); o.layer = 30; o.transform.SetParent(parent != null ? parent : G, false); o.transform.localPosition = pos; o.transform.localRotation = rot;
        var tm = o.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.fontSize = 64; tm.characterSize = h / 6.4f; tm.anchor = TextAnchor.MiddleCenter; tm.color = col;
        var mr = o.GetComponent<MeshRenderer>(); mr.sharedMaterial = DepthTestedText(font); mr.shadowCastingMode = ShadowCastingMode.Off;
        return tm;
    }

    // The existing body bands are UV-less meshes (flat paint, no texture grain). A cube without UVs / tangents lets the new shell pieces read the same.
    static Mesh NoUvCube()
    {
        const string path = MeshFolder + "/Toilet_NoUV_Cube.asset";
        var src = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } else m.Clear();
        m.name = "Toilet_NoUV_Cube"; m.SetVertices(src.vertices); m.SetNormals(src.normals); m.SetTriangles(src.triangles, 0); m.RecalculateBounds(); EditorUtility.SetDirty(m);
        return m;
    }
    static GameObject BoxFlat(string n, Vector3 c, Vector3 s, Material m, Mesh flat)
    {
        var o = Box(n, c, s, m, true); o.GetComponent<MeshFilter>().sharedMesh = flat; return o;
    }

    // Planar coating UV that NF5KIndustrialFinish.Coating gave the old Barrel_Roof / Lower_Blue_Shell / Blue_Belt_Shell (car root space, root is identity).
    static Vector2 CoatUv(Vector3 p, bool roof) => new Vector2((p.z + p.x * .30f + 1.5f) / 20f, roof ? p.x / 2.9f + .5f : Mathf.Clamp01(p.y / 1.14f));

    // Axis-aligned box with its positions baked in car space (object stays at identity) and the same coating UV the old body bands carry.
    static GameObject CoatedBox(string name, Vector3 mn, Vector3 mx, Material m)
    {
        var src = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var sv = src.vertices; var c = (mn + mx) / 2; var sz = mx - mn;
        var v = new List<Vector3>(); var uv = new List<Vector2>();
        foreach (var p in sv) { var q = c + new Vector3(p.x * sz.x, p.y * sz.y, p.z * sz.z); v.Add(q); uv.Add(CoatUv(q, false)); }
        var mesh = SaveMesh("Toilet_Coat_" + name, v, new List<int>(src.triangles), new List<Vector3>(src.normals), uv);
        return MeshObj(name, mesh, m);
    }

    static Mesh SaveMesh(string name, List<Vector3> v, List<int> t, List<Vector3> n, List<Vector2> uv = null)
    {
        string path = MeshFolder + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); } else mesh.Clear();
        mesh.name = name; mesh.SetVertices(v); mesh.SetTriangles(t, 0); if (uv != null) mesh.SetUVs(0, uv);
        if (n != null) mesh.SetNormals(n); else mesh.RecalculateNormals();
        mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); return mesh;
    }

    static GameObject MeshObj(string name, Mesh mesh, Material mat, bool shadow = true)
    {
        var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); o.layer = 30; o.transform.SetParent(G, false);
        o.GetComponent<MeshFilter>().sharedMesh = mesh; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; if (!shadow) r.shadowCastingMode = ShadowCastingMode.Off;
        return o;
    }

    // inner ceiling arch height at x (same profile the saloon vault uses)
    static float Arch(float x) => 2.08f + .30f * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / 1.40f) * (x / 1.40f)));

    // ------------------------------------------------------------------ moved end pieces
    static List<Transform> EndPieces()
    {
        var list = new List<Transform>();
        foreach (Transform c in car) if (EndShell.Contains(c.name)) list.Add(c);
        var pif = car.Find("Integrated_Passenger_Bay_Blockout/Passenger_Interior_Fittings");
        if (pif != null)
            foreach (var t in pif.GetComponentsInChildren<Transform>(true))
                if (t.name == "Rear_Door_Kick" || t.name == "Rear_Door_Handle" || t.name == "Rear_Door_Seam" || (t.name == "Threshold_Wear_Strip" && t.position.z > 17f)) list.Add(t);
        return list;
    }

    static float CurrentShift()
    {
        foreach (Transform c in car) if (c.name == "Rear_End_Wall") return c.position.z - OldEnd;
        return 0f;
    }

    static void ShiftEnd(float dz)
    {
        if (Mathf.Abs(dz) < 1e-5f) return;
        foreach (var t in EndPieces()) { var p = t.position; t.position = new Vector3(p.x, p.y, p.z + dz); }
    }

    // ------------------------------------------------------------------ build
    [MenuItem("Tools/Ato/Build Toilet Module")]
    public static void BuildMenu() { Build(); }

    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        BuildInOpenScene();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("TOILET build done, added length " + AddedLength);
    }

    static void BuildInOpenScene()
    {
        var carGo = GameObject.Find("CabInterior_Blockout"); if (carGo == null) { Debug.LogError("TOILET car root not found"); return; }
        car = carGo.transform;
        var old = car.Find(GroupName); if (old != null) Object.DestroyImmediate(old.gameObject);
        ShiftEnd(-CurrentShift());   // undo an earlier build's move, so a rebuild always starts from the original end position

        // reference materials, read from the existing shell so the new segment shares them
        Material FromChild(string path) { var t = car.Find(path); return t != null ? t.GetComponent<Renderer>().sharedMaterial : null; }
        var matRoof = FromChild("Roof/Barrel_Roof"); var matUpper = FromChild("Right_Rear_Vestibule_End_Panel");
        var matUnderframe = FromChild("Running_Gear/Continuous_Underframe");
        var blue = M("Interior_NF5_Blue_Exterior"); var cream = M("Interior_NF5_Cream_Exterior"); var steel = M("Passenger_Satin_Steel");
        var liner = M("Passenger_Warm_Liner"); var ceilMat = M("Interior_Ceiling_Liner"); var floorMat = M("Interior_Blockout_Floor"); var rubber = M("Passenger_Rubber_Floor");
        cream = SmoothCopy(cream, "Toilet_Cream_Smooth"); liner = cream;   /* one wall colour everywhere: lower and upper lining are the same cream */   // washroom walls: same colour, no grain normal/noise
        var grille = M("Passenger_Air_Grille"); var plate = M("Passenger_Seat_Number_Plate"); var red = M("Passenger_Safety_Red"); var downlight = M("Passenger_Downlight_Core");
        var seals = M("Rubber_Window_Seals");
        var porcelain = MakeMat("Toilet_Porcelain", new Color(.90f, .90f, .87f), .75f, 0f);
        var mirror = MirrorMat();
        var frosted = MakeMat("Toilet_Frosted_Glass", new Color(.86f, .88f, .84f), .12f, 0f, new Color(.62f, .62f, .56f));
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
        if (font != null) font.RequestCharactersInTexture("洗手间WC", 64, FontStyle.Normal);

        G = new GameObject(GroupName).transform; G.SetParent(car, false); G.gameObject.layer = 30;
        G.gameObject.AddComponent<RailwayRenaissance.Cab.ToiletWaterSlosh>();
        float Z0 = OldEnd, Z1 = OldEnd + AddedLength, L = AddedLength, ZM = Z0 + L / 2;

        // 1. move the rear end wall, gangway door, bellows, plate, roof cap and the door fittings back by L
        ShiftEnd(L);

        // 2. side shell: same bands and materials as the existing body, flush with its x = +-1.45 skin
        var bands = new (string n, float y0, float y1)[] { ("Lower_Blue_Shell", .02f, .28f), ("Cream_Waist_Lower", .28f, .35f), ("Red_Waist_Line", .35f, .38f), ("Cream_Waist_Upper", .38f, .42f),
            ("Blue_Belt_Shell", .42f, 1.08f), ("Window_Sill", 1.08f, 1.14f), ("Blue_Cant_Rail", 1.92f, 2.03f), ("Cream_Roof_Edge", 2.03f, 2.10f) };
        var flat = NoUvCube();
        foreach (int s in new[] { -1, 1 })
        {
            string sd = s > 0 ? "_L" : "_R";
            foreach (var b in bands)
            {
                var bm = FromChild(b.n);
                if (bm.name == "Body_Painted_Steel")   // Lower_Blue_Shell / Blue_Belt_Shell: coated bands, need the same planar UV
                    CoatedBox("Shell_" + b.n + sd, new Vector3(Mathf.Min(s * 1.44f, s * 1.45f), b.y0, Z0), new Vector3(Mathf.Max(s * 1.44f, s * 1.45f), b.y1, Z1), bm);
                else BoxFlat("Shell_" + b.n + sd, new Vector3(s * 1.445f, (b.y0 + b.y1) / 2, ZM), new Vector3(.01f, b.y1 - b.y0, L), bm, flat);
            }
            BoxFlat("Sill_Pinstripe" + sd, new Vector3(s * 1.453f, 1.11f, ZM), new Vector3(.004f, .035f, L), cream, flat);
            if (s > 0) Box("Liner_Lower" + sd, new Vector3(s * 1.37f, .52f, ZM), new Vector3(.035f, 1.04f, L), s > 0 ? cream : liner);   // inside lining, as in the old vestibule
            // continuation of the rain gutter along the roof edge
            var gm = M("Detail_Rain_Gutter_Enamel");
            float g0 = 17.17f, gl = Z1 - g0;   // the old rain rail ends at z 17.17; the continuation starts exactly there
            Box("Rain_Rail" + sd, new Vector3(s * 1.482f, 2.018f, g0 + gl / 2), new Vector3(.035f, .018f, gl), gm);
            Box("Gutter_Upstand" + sd, new Vector3(s * 1.468f, 2.036f, g0 + gl / 2), new Vector3(.008f, .034f, gl), gm);
            Box("Gutter_Downturned_End" + sd, new Vector3(s * 1.493f, 1.999f, Z1 - .06f), new Vector3(.018f, .024f, .018f), gm);
        }
        {   // Roof seam cover strap: a raised, slightly darker satin band across the roof at the old/new joint, so the joint reads as a deliberate seam, not a flat tone step.
            var sm = MakeMat("Toilet_Roof_Seam", new Color(.26f, .29f, .30f), .38f, .40f); sm.SetFloat("_Cull", 0f); EditorUtility.SetDirty(sm);
            var vs = new System.Collections.Generic.List<Vector3>(); var tr = new System.Collections.Generic.List<int>(); const int n = 48;
            for (int i = 0; i <= n; i++)
            {
                float x = -1.43f + 2.86f * i / n, y = 2.10f + .384f * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / 1.45f) * (x / 1.45f)));
                vs.Add(new Vector3(x, y + .022f, OldEnd - .06f)); vs.Add(new Vector3(x, y + .022f, OldEnd + .06f)); vs.Add(new Vector3(x, y - .012f, OldEnd - .06f)); vs.Add(new Vector3(x, y - .012f, OldEnd + .06f));
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 4, b = a + 4;
                tr.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });          // top
                tr.AddRange(new[] { a + 2, a, b, a + 2, b, b + 2 });          // fore side
                tr.AddRange(new[] { a + 1, a + 3, b + 3, a + 1, b + 3, b + 1 }); // aft side
            }
            var mesh = new Mesh { name = "Toilet_Roof_Seam_Cover" }; mesh.SetVertices(vs); mesh.SetTriangles(tr, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string mp = MeshFolder + "/Toilet_Roof_Seam_Cover.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            var so = new GameObject("Roof_Seam_Cover"); so.layer = 30; so.transform.SetParent(G, false); so.AddComponent<MeshFilter>().sharedMesh = mesh;
            var sr = so.AddComponent<MeshRenderer>(); sr.sharedMaterial = sm; sr.shadowCastingMode = ShadowCastingMode.Off;
        }
        // upper side wall (x +-1.45, 0.08 thick, y 1.13 .. 1.93). -x side solid. +x side has the small frosted window of the toilet.
        Box("Wall_Upper_R", new Vector3(-1.45f, 1.53f, ZM), new Vector3(.08f, .80f, L), matUpper, true);
        float wz = Z0 + .85f, ww = .50f, wy = 1.55f, wh = .44f;   // window opening centre z, width, centre y, height
        BoxMM("Wall_Upper_L_Below", new Vector3(1.41f, 1.13f, Z0), new Vector3(1.49f, wy - wh / 2, Z1), matUpper, true);
        BoxMM("Wall_Upper_L_Above", new Vector3(1.41f, wy + wh / 2, Z0), new Vector3(1.49f, 1.93f, Z1), matUpper, true);
        BoxMM("Wall_Upper_L_Fore", new Vector3(1.41f, wy - wh / 2, Z0), new Vector3(1.49f, wy + wh / 2, wz - ww / 2), matUpper, true);
        BoxMM("Wall_Upper_L_Aft", new Vector3(1.41f, wy - wh / 2, wz + ww / 2), new Vector3(1.49f, wy + wh / 2, Z1), matUpper, true);
        {   // Rounded-rectangle window, ordinary two-way glass (one-way mirror dropped by request): a transparent pane faces the room (culled from outside), an opaque dark mirror pane faces the outside (culled from inside).
            float hz = ww / 2, hy = wh / 2, rr = .085f;
            var glassIn = MakeMat("Toilet_Window_Glass_In", new Color(.16f, .21f, .25f, .22f), .98f, 0f);
            glassIn.SetFloat("_Surface", 1); glassIn.SetFloat("_Blend", 0); glassIn.SetFloat("_ZWrite", 0); glassIn.SetFloat("_SrcBlend", 5); glassIn.SetFloat("_DstBlend", 10);
            glassIn.SetFloat("_Cull", 0); glassIn.SetOverrideTag("RenderType", "Transparent"); glassIn.renderQueue = 3000; glassIn.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); EditorUtility.SetDirty(glassIn);
            AddMeshObj("Window_Glass_In", RoundedPlane("Toilet_Window_Glass_In", hz, hy, rr, -1f), glassIn, new Vector3(1.436f, wy, wz));
            {   // room-side rounded bezel: covers the sharp corners of the rectangular wall opening so the window reads as a rounded shape from inside too
                var bezel = MakeMat("Toilet_Window_Bezel", new Color(.80f, .76f, .66f), .38f, 0f);
                AddMeshObj("Window_Bezel_In", RoundedRingBoth("Toilet_Window_Bezel_In", hz, hy, rr, .055f), bezel, new Vector3(1.381f, wy, wz));
                // faint diagonal sheen on the glass so it reads as glass: a soft bright band with a few reflections
                string tp = "Assets/Resources/Cab/Toilet_Window_Sheen.png";
                if (!System.IO.File.Exists(tp))
                {
                    var tx = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                    for (int yy = 0; yy < 128; yy++) for (int xx = 0; xx < 128; xx++)
                    {
                        float d = (xx + yy) / 256f; float b1 = Mathf.Exp(-Mathf.Pow((d - .38f) / .05f, 2)), b2 = Mathf.Exp(-Mathf.Pow((d - .52f) / .02f, 2)) * .7f, b3 = Mathf.Exp(-Mathf.Pow((d - .66f) / .08f, 2)) * .35f;
                        tx.SetPixel(xx, yy, new Color(1, 1, 1, Mathf.Clamp01(b1 * .55f + b2 * .5f + b3 * .3f)));
                    }
                    System.IO.File.WriteAllBytes(tp, tx.EncodeToPNG()); AssetDatabase.ImportAsset(tp);
                }
                var sheen = UnlitMat("Toilet_Window_Sheen", Color.white);
                sheen.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
                sheen.SetFloat("_Surface", 1); sheen.SetFloat("_Blend", 0); sheen.SetFloat("_ZWrite", 0); sheen.SetFloat("_SrcBlend", 5); sheen.SetFloat("_DstBlend", 10);
                sheen.SetFloat("_Cull", 0); sheen.SetOverrideTag("RenderType", "Transparent"); sheen.renderQueue = 3001; sheen.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); sheen.SetColor("_BaseColor", new Color(.85f, .92f, 1f, .20f)); EditorUtility.SetDirty(sheen);
                AddMeshObj("Window_Glass_Sheen", RoundedPlane("Toilet_Window_Sheen", hz, hy, rr, -1f), sheen, new Vector3(1.433f, wy, wz));
            }
            AddMeshObj("Window_Frame_Ring", RoundedRing("Toilet_Window_Frame_Ring", hz, hy, rr, .034f), seals, new Vector3(1.4968f, wy, wz));
            AddMeshObj("Window_Corner_Fill", CornerFills("Toilet_Window_Corner_Fill", hz, hy, rr, 1.41f - 1.4968f, 1.49f - 1.4968f), matUpper, new Vector3(1.4968f, wy, wz));
            // The outside of the wall pieces beside the opening takes the car body blue (matUpper's outer face read as a lighter patch from outside); the ring hides the seam.
            var bodyBlue = M("Interior_NF5_Blue_Exterior");
            BoxMM("Window_Ext_Fore", new Vector3(1.4900f, wy - wh / 2, Z0), new Vector3(1.4925f, wy + wh / 2, wz - hz), bodyBlue);
            BoxMM("Window_Ext_Aft", new Vector3(1.4900f, wy - wh / 2, wz + hz), new Vector3(1.4925f, wy + wh / 2, Z1), bodyBlue);
            // A few distant lights on the dark landscape, seen through the window at night (world objects, not part of the car).
            var oldNl = GameObject.Find("Night_Distant_Lights"); if (oldNl != null) Object.DestroyImmediate(oldNl);
            var nl = new GameObject("Night_Distant_Lights");
            var warm = UnlitMat("Night_Distant_Light_Warm", new Color(1f, .78f, .45f) * 2.2f); var cool = UnlitMat("Night_Distant_Light_Cool", new Color(.85f, .92f, 1f) * 1.8f);
            var pts = new (float dx, float dy, float dz, float sz, int w)[] { (140, 3.0f, -52, .55f, 1), (155, 3.2f, -46, .45f, 1), (210, 6.0f, 18, .8f, 1), (230, 5.5f, 26, .6f, 0), (120, 2.2f, 60, .5f, 1), (300, 9.0f, -90, 1.0f, 1), (185, 4.0f, 74, .6f, 0) };
            foreach (var q in pts)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere); sp.name = "Distant_Light"; Object.DestroyImmediate(sp.GetComponent<Collider>());
                sp.transform.SetParent(nl.transform, false); sp.transform.position = car.TransformPoint(new Vector3(1.5f, 0, 0)) + new Vector3(q.dx, q.dy - 1.55f + 1.55f, q.dz + 0); sp.transform.localScale = Vector3.one * q.sz;
                var rr2 = sp.GetComponent<Renderer>(); rr2.sharedMaterial = q.w == 1 ? warm : cool; rr2.shadowCastingMode = ShadowCastingMode.Off; rr2.receiveShadows = false;
            }
        }

        // 3. roof: new segment cut at the old seam. Same cross-section ring, same normals as the old mesh's end ring, own mesh asset (Barrel_Roof is not touched).
        {
            var mf = car.Find("Roof/Barrel_Roof").GetComponent<MeshFilter>(); var om = mf.sharedMesh; var ov = om.vertices; var on = om.normals;
            int n = 33; var v = new List<Vector3>(); var nr = new List<Vector3>(); var t = new List<int>(); var uvs = new List<Vector2>(); var ouv = om.uv; float uvErr = 0;
            float posErr = 0, nrmErr = 0;
            for (int half = 0; half < 2; half++)
                for (int i = 0; i < n; i++)
                {
                    int src = half * 66 + i * 2 + 1;   // the old end ring (z = 17.5) of the outer / reverse copy
                    var p = ov[src]; if (Mathf.Abs(p.z - OldEnd) > 1e-4f) Debug.LogError("TOILET roof ring z " + p.z);
                    v.Add(new Vector3(p.x, p.y, Z0)); v.Add(new Vector3(p.x, p.y, Z1)); nr.Add(on[src]); nr.Add(on[src]);
                    uvs.Add(CoatUv(new Vector3(p.x, p.y, Z0), true)); uvs.Add(CoatUv(new Vector3(p.x, p.y, Z1), true));
                    uvErr = Mathf.Max(uvErr, Vector2.Distance(ouv[src], uvs[uvs.Count - 2]));
                }
            for (int i = 0; i < n - 1; i++) { int a = i * 2, b = i * 2 + 1, c = i * 2 + 3, d = i * 2 + 2; t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
            int off = n * 2, cnt = t.Count;
            for (int k = 0; k < cnt; k += 3) { t.Add(t[k] + off); t.Add(t[k + 2] + off); t.Add(t[k + 1] + off); }
            var mesh = SaveMesh("Toilet_Barrel_Roof", v, t, nr, uvs);
            MeshObj("Barrel_Roof_Toilet", mesh, matRoof);
            // seam check: new start ring against the old end ring (positions and normals) read back from the saved meshes
            var nv = mesh.vertices; var nn = mesh.normals;
            for (int half = 0; half < 2; half++)
                for (int i = 0; i < n; i++)
                {
                    int src = half * 66 + i * 2 + 1, dst = half * 66 + i * 2;
                    posErr = Mathf.Max(posErr, Vector2.Distance(new Vector2(ov[src].x, ov[src].y), new Vector2(nv[dst].x, nv[dst].y)), Mathf.Abs(ov[src].z - nv[dst].z));
                    nrmErr = Mathf.Max(nrmErr, Vector3.Distance(on[src], nn[dst]));
                }
            Debug.Log("TOILET roof seam: ring verts " + n + " max position delta " + posErr.ToString("F6") + " max normal delta " + nrmErr.ToString("F6") + " max UV delta (old end ring vs new start ring) " + uvErr.ToString("F6") + " (new start ring == old end ring)");
        }

        // 4. ceiling arch inside (same liner as the saloon vault, continues from the vault end z 17.46), plus the fill above the toilet front wall
        {
            float cz0 = 17.46f; var v = new List<Vector3>(); var t = new List<int>(); var pts = new List<Vector2>();
            pts.Add(new Vector2(-1.41f, 1.99f));
            for (int i = 0; i <= 32; i++) { float a = -Mathf.PI / 2 + Mathf.PI * i / 32; pts.Add(new Vector2(1.40f * Mathf.Sin(a), 2.08f + .30f * Mathf.Cos(a))); }
            pts.Add(new Vector2(1.41f, 1.99f));
            foreach (var p in pts) { v.Add(new Vector3(p.x, p.y, cz0)); v.Add(new Vector3(p.x, p.y, Z1)); }
            for (int i = 0; i < pts.Count - 1; i++) { int a = i * 2, b = i * 2 + 1, c = i * 2 + 3, d = i * 2 + 2; t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); }
            MeshObj("Ceiling_Arch", SaveMesh("Toilet_Ceiling_Arch", v, t, null), ceilMat, false);

            var fv = new List<Vector3>(); var ft = new List<int>(); int steps = 24; float fx0 = .51f, fx1 = 1.45f, fy = 2.12f;   // starts at the corner arc end: from .39 the plane poked out of the arc as a vertical sliver
            for (int i = 0; i <= steps; i++) { float x = Mathf.Lerp(fx0, fx1, i / (float)steps); fv.Add(new Vector3(x, 2.0f, Z0 - .0448f)); fv.Add(new Vector3(x, Mathf.Max(fy, Arch(x)), Z0 - .0448f)); }   // on the wall face (just behind it): the area above the wall top under the ogee is the wall continuing up, not a second plane
            for (int i = 0; i < steps; i++) { int a = i * 2, b = i * 2 + 1, c = i * 2 + 3, d = i * 2 + 2; ft.Add(a); ft.Add(b); ft.Add(c); ft.Add(a); ft.Add(c); ft.Add(d); }
            int fo = fv.Count, fc = ft.Count; fv.AddRange(fv.GetRange(0, fo));
            for (int k = 0; k < fc; k += 3) { ft.Add(ft[k] + fo); ft.Add(ft[k + 2] + fo); ft.Add(ft[k + 1] + fo); }
            MeshObj("Front_Wall_Arch_Fill", SaveMesh("Toilet_Front_Arch_Fill", fv, ft, null), cream, false);   // wall colour: under the ogee overhang it is the wall continuing up, not a dark ceiling-grey wedge

        }

        // 5. floor, passage mat, underframe continuation
        Box("Floor", new Vector3(0, -.045f, ZM), new Vector3(2.8f, .09f, L), floorMat, true);
        BoxMM("Passage_Mat", new Vector3(-1.30f, 0f, 17.275f), new Vector3(.39f, .010f, Z1 - .05f), rubber);
        BoxMM("Cell_Floor_Mat", new Vector3(CellX0, 0f, Z0 + .045f), new Vector3(CellX1, .010f, Z1 - .045f), FloorTileMat());
        {   // washroom floor details: skirting on the two solid walls, a floor drain between basin and toilet, a swing-lid waste bin by the window wall
            var skirt = MakeMat("Toilet_Skirting", new Color(.30f, .31f, .31f), .35f, .2f);
            BoxMM("Cell_Skirting_Window", new Vector3(CellX1 - .014f, .005f, Z0 + .045f), new Vector3(CellX1, .085f, Z1 - .045f), skirt);
            BoxMM("Cell_Skirting_Rear", new Vector3(CellX0, .005f, Z1 - .059f), new Vector3(CellX1, .085f, Z1 - .045f), skirt);
            var chrome = MakeMat("Toilet_Chrome", new Color(.86f, .88f, .89f), .72f, .65f); var dark = MakeMat("Toilet_Dark_Slot", new Color(.03f, .03f, .035f), .3f, 0f);
            {   // floor drain: square stainless frame, dark moat, nine linear grate bars, centre cross-rib, four corner screws (flush with the tile, like a train/shower channel drain)
                var steelD = MakeMat("Toilet_Drain_Steel", new Color(.46f, .47f, .48f), .5f, .15f);
                var dg = new GameObject("Floor_Drain"); dg.layer = 30; dg.transform.SetParent(G, false); dg.transform.localPosition = new Vector3(0f, .0055f, 0f);   // the floor mat top is at y .010
                const float hs = .085f;
                Box("Drain_Moat", new Vector3(.89f, .0053f, 18.20f), new Vector3(hs * 2 - .020f, .0012f, hs * 2 - .020f), dark, false, null, dg.transform);
                Box("Drain_Frame_N", new Vector3(.89f, .0072f, 18.20f + hs - .008f), new Vector3(hs * 2, .0038f, .016f), steelD, false, null, dg.transform);
                Box("Drain_Frame_S", new Vector3(.89f, .0072f, 18.20f - hs + .008f), new Vector3(hs * 2, .0038f, .016f), steelD, false, null, dg.transform);
                Box("Drain_Frame_E", new Vector3(.89f + hs - .008f, .0072f, 18.20f), new Vector3(.016f, .0038f, hs * 2 - .032f), steelD, false, null, dg.transform);
                Box("Drain_Frame_W", new Vector3(.89f - hs + .008f, .0072f, 18.20f), new Vector3(.016f, .0038f, hs * 2 - .032f), steelD, false, null, dg.transform);
                for (int i = -4; i <= 4; i++) Box("Drain_Bar", new Vector3(.89f + i * .0165f, .0072f, 18.20f), new Vector3(.0085f, .0034f, hs * 2 - .030f), steelD, false, null, dg.transform);
                Box("Drain_Cross_Rib", new Vector3(.89f, .0062f, 18.20f), new Vector3(hs * 2 - .032f, .0020f, .008f), steelD, false, null, dg.transform);
                foreach (var (sx, sz) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                    Cyl("Drain_Corner_Screw", new Vector3(.89f + sx * (hs - .008f), .0097f, 18.20f + sz * (hs - .008f)), .008f, .0014f, .008f, dark, null, dg.transform);
            }
            var bin = MakeMat("Toilet_Bin", new Color(.90f, .87f, .80f), .30f, 0f); var binPlastic = MakeMat("Toilet_Bin_Lid", new Color(.12f, .12f, .13f), .4f, 0f);
            const float bx = 1.235f, bz = 18.24f;
            var binGo = new GameObject("Waste_Bin"); binGo.layer = 30; binGo.transform.SetParent(G, false); binGo.transform.localPosition = new Vector3(bx, 0f, bz);
            var bagMat = MakeMat("Toilet_Bin_Bag", new Color(.07f, .07f, .08f), .45f, 0f);
            MeshObj("Waste_Bin_Shell", LatheMesh("Toilet_Bin_Shell", new[] { 0f, 0f, .098f, 0f, .101f, .015f, .100f, .285f, .103f, .300f, .098f, .304f, .093f, .300f, .092f, .030f, 0f, .030f }), bin, false).transform.SetParent(binGo.transform, false);
            MeshObj("Waste_Bin_Bag", LatheMesh("Toilet_Bin_Bag", new[] { .109f, .270f, .109f, .306f, .098f, .314f, .088f, .302f, .088f, .040f, 0f, .040f }), bagMat, false).transform.SetParent(binGo.transform, false);
            Cyl("Waste_Bin_Foot", new Vector3(bx, .010f, bz), .205f, .020f, .205f, binPlastic);
            var mPaper = MakeMat("Toilet_Trash_Paper", new Color(.92f, .91f, .86f), .15f, 0f); var mKraft = MakeMat("Toilet_Trash_Kraft", new Color(.56f, .43f, .28f), .15f, 0f);
            var mCan = MakeMat("Toilet_Trash_Can", new Color(.70f, .72f, .75f), .5f, .35f); var mTissue = MakeMat("Toilet_Trash_Tissue", new Color(.95f, .86f, .80f), .1f, 0f);
            var mCup = MakeMat("Toilet_Trash_Cup", new Color(.94f, .94f, .92f), .3f, 0f); var mWrap = MakeMat("Toilet_Trash_Wrapper", new Color(.78f, .18f, .12f), .4f, 0f);
            Mesh mBallA = CrumpleMesh("Trash_Paper_Ball_A", 3, .22f, 12), mBallB = CrumpleMesh("Trash_Paper_Ball_B", 11, .26f, 12), mWad = CrumpleMesh("Trash_Tissue_Wad", 5, .12f, 10), mCupM = CupMesh(), mCanM = CanMesh(), mWrapM = WrapperMesh();
            var pcs = new Transform[28];
            for (int i = 0; i < pcs.Length; i++)
            {   // kinds: 0 paper ball A, 1 paper ball B, 2 kraft ball, 3 tissue wad, 4 can, 5 cup, 6 snack wrapper
                int kind = i % 7;
                Mesh pm = kind == 0 || kind == 2 ? mBallA : kind == 1 ? mBallB : kind == 3 ? mWad : kind == 4 ? mCanM : kind == 5 ? mCupM : mWrapM;
                Material pmat = kind == 0 || kind == 1 ? mPaper : kind == 2 ? mKraft : kind == 3 ? mTissue : kind == 4 ? mCan : kind == 5 ? mCup : mWrap;
                var pr = new GameObject("Trash_" + i, typeof(MeshFilter), typeof(MeshRenderer)); pr.layer = 30; pr.transform.SetParent(binGo.transform, false);
                pr.GetComponent<MeshFilter>().sharedMesh = pm; var prr = pr.GetComponent<MeshRenderer>(); prr.sharedMaterial = pmat; prr.shadowCastingMode = ShadowCastingMode.Off;
                float sc = kind <= 2 ? .85f + .35f * ((i * 37) % 10) / 10f : 1f; pr.transform.localScale = Vector3.one * (kind <= 3 ? sc * 1.05f : .9f); pcs[i] = pr.transform;
            }
            var binS = binGo.AddComponent<ToiletBin>(); binS.pieces = pcs; binS.SetCount(0);   // a clean washroom leaves the depot; passengers (or a missed clean) fill it
            // litter life-cycle: floor pieces a passenger may leave behind, a manager that rolls the clean-up crew on each departure
            var lit = G.gameObject.AddComponent<WashroomLitter>(); lit.bin = binS;
            var spots = new[] { new Vector3(.58f, 0, 18.34f), new Vector3(.74f, 0, 17.92f), new Vector3(1.13f, 0, 18.05f), new Vector3(.62f, 0, 18.60f), new Vector3(1.12f, 0, 18.36f) };
            var fps = new LitterPiece[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                var src = pcs[(i * 3 + 1) % pcs.Length]; var fp = new GameObject("Litter_Floor_" + i, typeof(MeshFilter), typeof(MeshRenderer)); fp.layer = 30; fp.transform.SetParent(G, false);
                fp.GetComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh; var fr = fp.GetComponent<MeshRenderer>(); fr.sharedMaterial = src.GetComponent<MeshRenderer>().sharedMaterial; fr.shadowCastingMode = ShadowCastingMode.Off;
                fp.transform.localScale = src.localScale; fp.transform.localPosition = new Vector3(spots[i].x, .034f, spots[i].z); fp.transform.localRotation = Quaternion.Euler(i * 70f, i * 130f, i * 40f);
                var lp = fp.AddComponent<LitterPiece>(); lp.owner = lit; fps[i] = lp; fp.SetActive(false);
                Anchor("Holo_Action_Litter_" + i, fp.transform, new Vector3(0, .10f, 0), "捡起垃圾", 1.2f, lp.Pick);
            }
            lit.floorPieces = fps;
            Anchor("Holo_Action_Bin_Throw", G, new Vector3(bx - .02f, .46f, bz), "丢垃圾", 1.4f, lit.ThrowOne);
            Anchor("Holo_Action_Bin_Empty", G, new Vector3(bx - .02f, .56f, bz), "倒垃圾", 1.4f, binS.Empty);
            Anchor("Holo_Action_Call_Cleaner", G, new Vector3(.37f, 1.30f, 17.66f), "呼叫保洁", 1.5f, lit.CallCleaner);
        }
        BoxMM("Threshold_Strip_Cell", new Vector3(.37f, 0f, 17.60f), new Vector3(.45f, .014f, 18.32f), steel);
        {
            var uf = car.Find("Running_Gear/Continuous_Underframe"); var umesh = uf.GetComponent<MeshFilter>().sharedMesh;
            float fullLen = umesh.bounds.size.z * uf.localScale.z, seg = L + .005f;
            var o = new GameObject("Underframe_Continuation", typeof(MeshFilter), typeof(MeshRenderer)); o.layer = 30; o.transform.SetParent(G, false);
            o.GetComponent<MeshFilter>().sharedMesh = umesh; o.GetComponent<MeshRenderer>().sharedMaterial = matUnderframe;
            o.transform.localScale = new Vector3(uf.localScale.x, uf.localScale.y, seg / umesh.bounds.size.z); o.transform.localPosition = new Vector3(uf.localPosition.x, uf.localPosition.y, Z0 + seg / 2);
            Debug.Log("TOILET underframe mesh length " + fullLen.ToString("F3") + " continuation " + seg.ToString("F3"));
        }

        // 6. toilet front wall (the old +x end wall piece stays as the front of the cell; the moved one is now its rear wall), partition with door, cell lining
        // The old blue end-wall core is gone from the saloon side: warm liner below, cream above (the same finish as the door partition), not bare exterior-blue paint.
        BoxMM("Front_Wall_Low", new Vector3(.51f, 0f, Z0 - .045f), new Vector3(1.45f, 1.06f, Z0 + .045f), liner, true);
        BoxMM("Front_Wall_Up", new Vector3(.51f, 1.06f, Z0 - .045f), new Vector3(1.45f, 2.12f, Z0 + .045f), cream, true);
        // ---- rear corner and cell shell: modelled in Blender (tools/passenger/build_rear_corner.py), already positioned in car space
        {
            var rc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/RearCorner.fbx");
            if (rc == null) Debug.LogError("TOILET missing RearCorner.fbx");
            else
            {
                var rcMap = new Dictionary<string, Material> { ["Corner_Liner"] = liner, ["Corner_Cream"] = cream, ["Corner_Ceiling"] = ceilMat };
                var ro = (GameObject)PrefabUtility.InstantiatePrefab(rc, G); ro.name = "Rear_Corner"; ro.transform.localPosition = Vector3.zero; ro.transform.localRotation = Quaternion.identity;
                foreach (var tt in ro.GetComponentsInChildren<Transform>(true)) tt.gameObject.layer = 30;
                foreach (var r in ro.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] != null && rcMap.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("TOILET corner material not mapped: " + (ms[i] != null ? ms[i].name : "null"));
                    r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }
        float dz0 = 17.60f, dz1 = 18.32f;   // door opening
        BoxMM("Partition_Stub_Low", new Vector3(.39f, 0f, 17.575f), new Vector3(.43f, 1.06f, dz0), liner, true);
        BoxMM("Partition_Stub_Up", new Vector3(.39f, 1.06f, 17.575f), new Vector3(.43f, 2.40f, dz0), cream, true);
        BoxMM("Partition_Rear_Low", new Vector3(.39f, 0f, dz1), new Vector3(.43f, 1.06f, CellZ1 + .02f), liner, true);
        BoxMM("Partition_Rear_Up", new Vector3(.39f, 1.06f, dz1), new Vector3(.43f, 2.40f, CellZ1 + .02f), cream, true);
        BoxMM("Partition_Header", new Vector3(.39f, 2.00f, dz0), new Vector3(.43f, 2.40f, dz1), cream, true);
        float lz = (CellZ0 + CellZ1) / 2, lzl = CellZ1 - CellZ0, lx = (CellX0 + CellX1) / 2, lxl = CellX1 - CellX0;
        var cellLow = MakeMat("Toilet_Wall_Lower", new Color(.66f, .62f, .54f), .30f, 0f);
        Box("Lining_Front_Low", new Vector3(lx, .53f, CellZ0 - .01f), new Vector3(lxl, 1.06f, .02f), cellLow);
        Box("Lining_Front_Up", new Vector3(lx, 1.59f, CellZ0 - .01f), new Vector3(lxl, 1.06f, .02f), cream);
        Box("Lining_Rear_Low", new Vector3(lx, .53f, CellZ1 + .01f), new Vector3(lxl, 1.06f, .02f), cellLow);
        Box("Lining_Rear_Up", new Vector3(lx, 1.59f, CellZ1 + .01f), new Vector3(lxl, 1.06f, .02f), cream);
        Box("Lining_Side_Low", new Vector3(1.37f, .53f, lz), new Vector3(.035f, 1.06f, lzl), cellLow);
        // upper side lining with the window opening
        {
            float x0 = 1.385f, x1 = 1.405f, y0 = 1.06f, y1 = 2.02f;
            BoxMM("Lining_Side_Below", new Vector3(x0, y0, CellZ0), new Vector3(x1, wy - wh / 2, CellZ1), cream);
            BoxMM("Lining_Side_Above", new Vector3(x0, wy + wh / 2, CellZ0), new Vector3(x1, y1, CellZ1), cream);
            BoxMM("Lining_Side_Fore", new Vector3(x0, wy - wh / 2, CellZ0), new Vector3(x1, wy + wh / 2, wz - ww / 2), cream);
            BoxMM("Lining_Side_Aft", new Vector3(x0, wy - wh / 2, wz + ww / 2), new Vector3(x1, wy + wh / 2, CellZ1), cream);
        }

        // 7. sliding door (closed in the saved scene; the review slides it open to see inside)
        var door = new GameObject("Toilet_Door").transform; door.SetParent(G, false); door.gameObject.layer = 30;
        float dc = (dz0 + dz1) / 2;
        Box("Door_Louvre_Back", new Vector3(PartX - .019f, .31f, dc), new Vector3(.006f, .20f, .50f), grille, false, null, door);
        // real louvre: blades are tilted about their own long axis (z) so they slope down toward the aisle, inside a flat frame; the old ones were rotated in the door plane and read as diagonal strips
        for (int k = 0; k < 6; k++) Box("Door_Louvre_Slat", new Vector3(PartX - .021f, .225f + k * .034f, dc), new Vector3(.030f, .005f, .47f), cream, false, Quaternion.Euler(0, 0, 38), door);
        Box("Door_Louvre_Frame_Top", new Vector3(PartX - .018f, .415f, dc), new Vector3(.020f, .014f, .52f), cream, false, null, door);
        Box("Door_Louvre_Frame_Bot", new Vector3(PartX - .018f, .205f, dc), new Vector3(.020f, .014f, .52f), cream, false, null, door);
        Box("Door_Louvre_Frame_L", new Vector3(PartX - .018f, .31f, dc - .253f), new Vector3(.020f, .224f, .014f), cream, false, null, door);
        Box("Door_Louvre_Frame_R", new Vector3(PartX - .018f, .31f, dc + .253f), new Vector3(.020f, .224f, .014f), cream, false, null, door);
        // occupancy indicator now lives on the header sign (right side of Toilet_Sign.png)
        Box("Door_Edge_Seal", new Vector3(PartX, 1.0f, dz1 - .012f), new Vector3(.030f, 1.90f, .014f), seals, false, null, door);
        {   // leaf, steel parts, frosted oval light, indicator housing and the header sign: modelled in Blender (tools/passenger/build_toilet_door.py), already in car space
            var dfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/ToiletDoor.fbx");
            if (dfx == null) Debug.LogError("TOILET missing ToiletDoor.fbx");
            else
            {
                var dMap = new Dictionary<string, Material>
                {
                    ["Door_Blue"] = blue, ["Door_Steel"] = steel, ["Sign_Steel"] = steel,
                    ["Door_Glass"] = MakeMat("Toilet_Door_Frost", new Color(.40f, .48f, .50f), .25f, 0f), ["Door_Dark"] = MakeMat("Toilet_Door_Dark", new Color(.03f, .035f, .045f), .35f, 0f),
                    ["Sign_Plate"] = MakeMat("Toilet_Sign_Plate", new Color(.035f, .045f, .075f), .40f, 0f), ["Sign_Face"] = SignFaceMat(),
                };
                var dgo = Object.Instantiate(dfx, G);   // plain clone (not a prefab instance): the parts are re-parented under the sliding door dgo.name = "Toilet_Door_Parts"; dgo.transform.localPosition = Vector3.zero; dgo.transform.localRotation = Quaternion.identity;
                foreach (var tt in dgo.GetComponentsInChildren<Transform>(true)) tt.gameObject.layer = 30;
                var kids = new List<Transform>(); foreach (Transform ch in dgo.transform) kids.Add(ch);
                foreach (var ch in kids)
                {
                    ch.SetParent(ch.name.StartsWith("Sign_") ? G : door, true);
                    var r = ch.GetComponent<Renderer>(); if (r == null) continue;
                    var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && dMap.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("TOILET door material not mapped: " + (ms[i] != null ? ms[i].name : "null"));
                    r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.On;
                }
                Object.DestroyImmediate(dgo);
            }
        }
        {   // corridor-side service pillar (curved wall panel carrying the hot-water boiler, extinguisher cabinet, name plate, corner basin and vent): Blender, tools/passenger/build_hot_water_bay.py
            var bfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/HotWaterBay.fbx");
            if (bfx == null) Debug.LogError("TOILET missing HotWaterBay.fbx");
            else
            {
                var bMap = new Dictionary<string, Material>
                {
                    ["Bay_Liner"] = liner, ["Bay_Cream"] = cream, ["Bay_Steel"] = steel,
                    ["Bay_Dark"] = MakeMat("Bay_Dark", new Color(.03f, .035f, .04f), .35f, 0f), ["Bay_Ext_Red"] = MakeMat("Bay_Ext_Red", new Color(.62f, .06f, .05f), .45f, 0f),
                    ["Bay_Ext_Green"] = MakeMat("Bay_Ext_Green", new Color(.10f, .45f, .22f), .45f, 0f), ["Bay_Button_Red"] = MakeMat("Bay_Button_Red", new Color(.80f, .08f, .06f), .40f, 0f),
                    ["Bay_Button_Green"] = MakeMat("Bay_Button_Green", new Color(.12f, .38f, .85f), .40f, 0f), ["Bay_Led_Amber"] = MakeMat("Bay_Led_Amber", new Color(1f, .62f, .15f), .30f, 0f, new Color(1f, .55f, .1f) * 1.2f),
                    ["Bay_Porcelain"] = MakeMat("Bay_Porcelain", new Color(.88f, .88f, .86f), .65f, 0f),
                };
                var bgo = Object.Instantiate(bfx, G); bgo.name = "Hot_Water_Bay"; bgo.transform.localPosition = Vector3.zero; bgo.transform.localRotation = Quaternion.identity;
                foreach (var tt in bgo.GetComponentsInChildren<Transform>(true)) tt.gameObject.layer = 30;
                foreach (var r in bgo.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && bMap.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("TOILET bay material not mapped: " + (ms[i] != null ? ms[i].name : "null"));
                    r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.On;
                }
                if (font != null)
                {   // name plate on the pillar: 灭火器 / FIRE EXTINGUISHER
                    Label("开水", new Vector3(.2930f, 1.530f, 18.793f), .016f, new Color(1f, .72f, .25f), Quaternion.Euler(0, 90, 0), font);
                    Label("温水", new Vector3(.2930f, 1.530f, 18.673f), .016f, new Color(1f, .72f, .25f), Quaternion.Euler(0, 90, 0), font);
                    Label("100°C", new Vector3(.2930f, 1.484f, 18.733f), .018f, new Color(1f, .72f, .25f), Quaternion.Euler(0, 90, 0), font);
                }
            }
        }
        Box("Door_Track", new Vector3(PartX - .016f, 2.022f, (dz0 + 18.30f) / 2), new Vector3(.022f, .020f, 18.30f - dz0), cream);   // visible rail only over the passage; it used to run on behind the service pillar and poke out of it
        Box("Door_Track_Rear", new Vector3(PartX + .004f, 2.022f, (18.30f + CellZ1) / 2), new Vector3(.020f, .020f, CellZ1 - 18.30f), cream);
        {   // the door slides open and shut; an action anchor at the handle on each side
            var sd = door.gameObject.AddComponent<ToiletSlidingDoor>();
            Anchor("Holo_Action_Door_Passage", door, new Vector3(PartX - .07f, 1.08f, dz1 - .12f), "洗手间门", 1.5f, sd.Toggle);
            Anchor("Holo_Action_Door_Cell", door, new Vector3(PartX + .08f, 1.08f, dz1 - .12f), "洗手间门", 1.5f, sd.Toggle);
        }

        // 8. fittings: toilet bowl and cistern, wash basin, tap, mirror, paper roll, grab rail, ventilation grille, ceiling light
        {
            Transform fxT2 = null;
            float bx = .89f, SXm = .89f;
            // Fixtures are modelled part by part in Blender (tools/passenger/build_toilet_fixtures.py), already positioned in car space.
            var fx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/ToiletFixtures.fbx");
            if (fx == null) Debug.LogError("TOILET missing ToiletFixtures.fbx");
            else
            {
                var map = new Dictionary<string, Material>
                {
                    ["Toilet_Porcelain"] = porcelain, ["Toilet_Seat_Plastic"] = MakeMat("Toilet_Seat_Plastic", new Color(.66f, .66f, .63f), .55f, 0f),
                    ["Toilet_Steel"] = steel, ["Toilet_Chrome"] = MakeMat("Toilet_Chrome", new Color(.86f, .88f, .89f), .72f, .65f),
                    ["Toilet_Water"] = WaterHiddenMat(), ["Toilet_Mirror"] = mirror, ["Toilet_Dark"] = grille,
                    ["Toilet_Plate"] = plate, ["Toilet_Paper"] = MakeMat("Toilet_Paper", new Color(.93f, .92f, .88f), .08f, 0f),
                    ["Toilet_Cardboard"] = MakeMat("Toilet_Cardboard", new Color(.55f, .42f, .28f), .1f, 0f), ["Toilet_Diffuser"] = downlight,
                    ["Toilet_Rubber"] = MakeMat("Toilet_Rubber", new Color(.06f, .06f, .06f), .2f, 0f),
                };
                var fo = (GameObject)PrefabUtility.InstantiatePrefab(fx, G); fo.name = "Toilet_Fixtures"; fo.transform.localPosition = Vector3.zero; fo.transform.localRotation = Quaternion.identity;
                foreach (var r in fo.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] != null && map.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("TOILET fixture material not mapped: " + (ms[i] != null ? ms[i].name : "null") + " on " + r.name);
                    r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            {   // interactions and live parts: mirror reflection, tap and soap
                float tx = .89f, tz = CellZ0 + .072f, sz = CellZ0 + .006f;
                var fxT = G.Find("Toilet_Fixtures"); fxT2 = fxT;
                Transform FxPart(string pn) { if (fxT == null) return null; foreach (var t in fxT.GetComponentsInChildren<Transform>(true)) if (t.name == pn) return t; return null; }
                var mirT = FxPart("Mirror");
                if (mirT != null)
                {
                    var mp = new GameObject("Mirror_Plane"); mp.layer = 30; mp.transform.SetParent(G, false); mp.transform.localPosition = new Vector3(tx, 1.50f, CellZ0 + .004f);
                    var pm = mp.AddComponent<PlanarMirror>(); pm.plane = mp.transform; pm.glass = mirT.GetComponent<Renderer>();
                }
                // tap: lever on a pivot at its base, a crossed-strip water stream from the aerator, a ripple on the basin floor
                var tapGo = new GameObject("Toilet_Tap"); tapGo.layer = 30; tapGo.transform.SetParent(G, false);
                var tap = tapGo.AddComponent<ToiletTap>();
                var lev = FxPart("Basin_Tap_Lever");
                var piv = new GameObject("Tap_Lever_Pivot"); piv.layer = 30; piv.transform.SetParent(G, false); piv.transform.localPosition = new Vector3(tx + .012f, .925f, tz);
                if (lev != null) lev.SetParent(piv.transform, true);
                tap.lever = piv.transform; tap.leverAngle = 38f;
                var st = new GameObject("Tap_Stream", typeof(MeshFilter), typeof(MeshRenderer)); st.layer = 30; st.transform.SetParent(G, false); st.transform.localPosition = new Vector3(tx, .905f, tz + .125f);
                st.GetComponent<MeshFilter>().sharedMesh = StreamMesh(); var sr2 = st.GetComponent<MeshRenderer>(); sr2.sharedMaterial = FlowMat("Toilet_Water_Stream", 0f, new Color(.80f, .92f, .98f, .70f)); sr2.shadowCastingMode = ShadowCastingMode.Off;
                var rp = GameObject.CreatePrimitive(PrimitiveType.Quad); rp.name = "Tap_Ripple"; Object.DestroyImmediate(rp.GetComponent<Collider>()); rp.layer = 30; rp.transform.SetParent(G, false);
                rp.transform.localPosition = new Vector3(tx, .760f, tz + .125f); rp.transform.localRotation = Quaternion.Euler(90, 0, 0); rp.transform.localScale = Vector3.one * .085f;
                var rr2 = rp.GetComponent<MeshRenderer>(); rr2.sharedMaterial = FlowMat("Toilet_Water_Ripple", 1f, new Color(.85f, .95f, 1f, .55f)); rr2.shadowCastingMode = ShadowCastingMode.Off;
                tap.stream = st.transform; tap.streamLength = .145f; tap.ripple = rp.transform; st.SetActive(false); rp.SetActive(false);
                Anchor("Holo_Action_Tap", G, new Vector3(tx + .06f, 1.02f, tz + .02f), "水龙头", 1.4f, tap.Toggle);
                // soap dispenser: pump head presses down, a dollop falls into the basin
                var soapGo = new GameObject("Toilet_Soap"); soapGo.layer = 30; soapGo.transform.SetParent(G, false);
                var soap = soapGo.AddComponent<ToiletSoap>(); soap.pump = FxPart("Soap_Pump"); soap.tip = new Vector3(1.26f, 1.250f, sz + .098f); soap.landY = .79f; soap.drift = new Vector3(-1.0f, 0f, 0f);
                var dol = GameObject.CreatePrimitive(PrimitiveType.Sphere); dol.name = "Soap_Dollop"; Object.DestroyImmediate(dol.GetComponent<Collider>()); dol.layer = 30; dol.transform.SetParent(G, false);
                var dr = dol.GetComponent<MeshRenderer>(); dr.sharedMaterial = MakeMat("Toilet_Soap", new Color(.92f, .88f, .66f), .85f, 0f); dr.shadowCastingMode = ShadowCastingMode.Off; soap.dollop = dol.transform; dol.SetActive(false);
                Anchor("Holo_Action_Soap", G, new Vector3(1.26f, 1.31f, sz + .07f), "洗手液", 1.3f, soap.Squeeze);

                {   // live water: bowl surface (flush cycle) and basin pool (tap, drain, stopper, overflow)
                    var wm = WaterMat();
                    var bowl = WaterDisc("Bowl_Water", wm, new Vector3(.89f, .290f, 18.703f));
                    var flush = G.gameObject.AddComponent<ToiletBowlFlush>(); flush.surface = bowl.transform; flush.surfaceRenderer = bowl.GetComponent<Renderer>(); flush.centre = new Vector3(.89f, .290f, 18.703f);
                    Anchor("Holo_Action_Flush", G, new Vector3(.89f, 1.02f, 18.93f), "冲水", 1.5f, flush.Flush);
                    var pool = WaterDisc("Basin_Water", wm, new Vector3(.89f, .745f, 17.747f)); pool.SetActive(false);
                    var puddle = WaterDisc("Basin_Puddle", PuddleMat(wm), new Vector3(.89f, .0125f, 17.93f)); puddle.SetActive(false);
                    var plugGo = new GameObject("Basin_Plug"); plugGo.layer = 30; plugGo.transform.SetParent(G, false); plugGo.transform.localPosition = new Vector3(.89f, .775f, 17.747f);
                    var plugChrome = MakeMat("Toilet_Chrome", new Color(.86f, .88f, .89f), .72f, .65f); var plugRubber = MakeMat("Toilet_Rubber", new Color(.06f, .06f, .06f), .2f, 0f);
                    Cyl("Plug_Seal", new Vector3(0, -.0035f, 0), .069f, .004f, .069f, plugRubber, null, plugGo.transform);   // pop-up stopper: chrome disc on a rubber ring, sleeve below, it rides up on a short stem when open
                    Cyl("Plug_Cap", new Vector3(0, .0015f, 0), .065f, .004f, .065f, plugChrome, null, plugGo.transform);
                    Cyl("Plug_Stem", new Vector3(0, -.014f, 0), .009f, .028f, .009f, plugChrome, null, plugGo.transform);
                    // lift rod behind the tap (as on a real basin mixer): pull up to close the drain, push down to open it
                    var rodGo = new GameObject("Basin_Lift_Rod"); rodGo.layer = 30; rodGo.transform.SetParent(G, false); rodGo.transform.localPosition = new Vector3(.89f, .93f, CellZ0 + .105f);
                    Cyl("Rod_Shaft", new Vector3(0, .035f, 0), .0045f, .07f, .0045f, plugChrome, null, rodGo.transform);
                    Prim(PrimitiveType.Sphere, "Rod_Knob", new Vector3(0, .074f, 0), new Vector3(.020f, .014f, .020f), plugChrome, false, null, rodGo.transform);
                    Cyl("Rod_Collar", new Vector3(0, -.002f, 0), .012f, .008f, .012f, plugChrome, null, rodGo.transform);
                    // signs of use: a limescale line where the water usually stands, droplets on the rim and splashback, a smear of soap by the tap
                    var scaleMat = MakeMat("Toilet_Scale", new Color(.80f, .77f, .68f), .15f, 0f); var dropMat = MakeMat("Toilet_Droplet", new Color(.80f, .90f, .94f), .95f, 0f);
                    var scaleRing = MeshObj("Basin_Scale_Ring", SuperRingMesh("Basin_Scale_Ring", .160f, .124f, .0045f), scaleMat, false); scaleRing.transform.SetParent(G, false); scaleRing.transform.localPosition = new Vector3(.89f, .790f, 17.747f);
                    for (int di = 0; di < 14; di++)
                    {
                        float ang = (di * 137.5f + 20f) * Mathf.Deg2Rad, rr = (di % 3 == 0) ? .219f : (di % 3 == 1 ? .190f : .225f);
                        float dx = .89f + Mathf.Sign(Mathf.Cos(ang)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang)), .67f) * (rr), dz = 17.747f + Mathf.Sign(Mathf.Sin(ang)) * Mathf.Pow(Mathf.Abs(Mathf.Sin(ang)), .67f) * (rr * .78f);
                        float sz2 = .004f + .003f * ((di * 37) % 5) / 4f;
                        var dp = Prim(PrimitiveType.Sphere, "Basin_Droplet_" + di, new Vector3(dx, .8675f, dz), new Vector3(sz2, sz2 * .45f, sz2), dropMat, false, null, G); dp.layer = 30;
                    }
                    for (int di = 0; di < 6; di++)
                    {   // runs on the splashback
                        float dxs = .89f - .17f + di * .068f + ((di * 53) % 7) * .002f, dys = .905f + ((di * 29) % 5) * .007f;
                        var dp = Prim(PrimitiveType.Sphere, "Splashback_Droplet_" + di, new Vector3(dxs, dys, CellZ0 + .0255f), new Vector3(.0045f, .008f + .004f * (di % 3), .002f), dropMat, false, null, G); dp.layer = 30;
                    }
                    var smear = Prim(PrimitiveType.Sphere, "Soap_Smear", new Vector3(.89f + .105f, .8668f, 17.747f - .085f), new Vector3(.030f, .0015f, .018f), MakeMat("Toilet_Soap_Smear", new Color(.93f, .91f, .80f), .5f, 0f), false, null, G); smear.layer = 30;
                    var ovf = new GameObject("Basin_Overflow", typeof(MeshFilter), typeof(MeshRenderer)); ovf.layer = 30; ovf.transform.SetParent(G, false); ovf.transform.localPosition = new Vector3(.89f, .866f, 17.90f);
                    ovf.GetComponent<MeshFilter>().sharedMesh = StreamMesh(); var ovr = ovf.GetComponent<MeshRenderer>(); ovr.sharedMaterial = FlowMat("Toilet_Water_Stream", 0f, new Color(.80f, .92f, .98f, .70f)); ovr.shadowCastingMode = ShadowCastingMode.Off; ovf.SetActive(false);
                    var bw = G.gameObject.AddComponent<ToiletBasinWater>(); bw.tap = tap; bw.surface = pool.transform; bw.surfaceRenderer = pool.GetComponent<Renderer>(); bw.plug = plugGo.transform; bw.rod = rodGo.transform; bw.rodDownY = .93f; bw.rodUpY = .975f;
                    bw.overflow = ovf.transform; bw.puddle = puddle.transform; bw.puddleRenderer = puddle.GetComponent<Renderer>();
                    Anchor("Holo_Action_Plug", G, new Vector3(.89f, 1.04f, CellZ0 + .105f), "提拉杆", 1.3f, bw.TogglePlug);
                    flush.SnapIdle(); bw.Refresh();
                }
            }
            if (fxT2 != null)
            {   // two ceiling lights, one over the basin half and one over the toilet half, instead of one spot in the middle
                var cl = fxT2.Find("Ceiling_Light"); var cd = fxT2.Find("Ceiling_Light_Diffuser");
                if (cl != null && cd != null)
                {
                    cl.localPosition += new Vector3(0, 0, -.40f); cd.localPosition += new Vector3(0, 0, -.40f);
                    var cl2 = Object.Instantiate(cl.gameObject, fxT2); cl2.name = "Ceiling_Light"; cl2.transform.localPosition += new Vector3(0, 0, .80f);
                    var cd2 = Object.Instantiate(cd.gameObject, fxT2); cd2.name = "Ceiling_Light_Diffuser_2"; cd2.transform.localPosition += new Vector3(0, 0, .80f);
                }
            }
            // (The bowl now carries its own smooth underwater wall and trap from Blender; the separate dish that used to sit here caused concentric steps under the water.)
            float cz = (CellZ0 + CellZ1) / 2, ly = Arch(bx);
            // main light: a wide downward spot just under the ceiling (a point light near the side walls burned the upper lining out)
            var lo = new GameObject("Toilet_Light"); lo.layer = 30; lo.transform.SetParent(G, false); lo.transform.localPosition = new Vector3(bx, 2.22f, cz);
            lo.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var l = lo.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 105; l.innerSpotAngle = 40; l.range = 3.2f; l.intensity = 1.0f; RailwayRenaissance.Cab.CabLightPalette.Apply(l); l.shadows = LightShadows.None; l.cullingMask = ~0;
            // vanity light: a warm bar over the mirror washing the face height and the basin
            Box("Mirror_Light_Bar", new Vector3(SXm, 1.88f, CellZ0 + .028f), new Vector3(.34f, .018f, .045f), steel);
            Box("Mirror_Light_Lens", new Vector3(SXm, 1.869f, CellZ0 + .028f), new Vector3(.31f, .004f, .036f), downlight);
            var mo = new GameObject("Toilet_Mirror_Light"); mo.layer = 30; mo.transform.SetParent(G, false); mo.transform.localPosition = new Vector3(SXm, 1.86f, CellZ0 + .10f);
            mo.transform.localRotation = Quaternion.LookRotation(new Vector3(-.30f, -.60f, .74f));
            var ml = mo.AddComponent<Light>(); ml.type = LightType.Spot; ml.spotAngle = 62; ml.innerSpotAngle = 22; ml.range = 1.6f; ml.intensity = .45f; RailwayRenaissance.Cab.CabLightPalette.Apply(ml); ml.shadows = LightShadows.None; ml.cullingMask = ~0;
            // the open passage and the new vestibule floor get one soft light of their own
            var vo = new GameObject("Passage_Light"); vo.layer = 30; vo.transform.SetParent(G, false); vo.transform.localPosition = new Vector3(0f, 2.22f, Z0 + 1.0f); vo.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var vl = vo.AddComponent<Light>(); vl.type = LightType.Spot; vl.spotAngle = 100; vl.innerSpotAngle = 40; vl.range = 3.0f; vl.intensity = .9f; RailwayRenaissance.Cab.CabLightPalette.Apply(vl); vl.shadows = LightShadows.None; vl.cullingMask = ~0;
            // the pantry-side wall and the rear end wall were bare exterior blue paint on the inside (near black at night): line them like the rest of the interior
            BoxMM("Vestibule_Liner_Up_L", new Vector3(-1.410f, 1.06f, 17.00f), new Vector3(-1.398f, 2.06f, 19.15f), cream, false);
            BoxMM("Vestibule_Liner_Low_L", new Vector3(-1.410f, 0f, 16.97f), new Vector3(-1.398f, 1.06f, 19.15f), cream, false);
            BoxMM("Vestibule_Liner_Up_R", new Vector3(1.398f, 1.06f, 17.00f), new Vector3(1.410f, 2.06f, Z0 - .05f), cream, false);
            BoxMM("Vestibule_Liner_Rear_Up", new Vector3(-1.40f, 1.06f, 19.140f), new Vector3(-.49f, 2.06f, 19.152f), cream, false);
            {   // ceiling lining over the vestibule between the saloon and the washroom module: the old end-of-car vault was bare black shell at night
                const int nx = 28; var cv = new List<Vector3>(); var ct = new List<int>(); float cz0 = 17.40f, cz1 = Z0 - .03f;   /* starts where the saloon vault shell ends (17.46): overlapping it z-fought as jagged wedges */
                for (int k = 0; k <= nx; k++) { float xx = -1.40f + 2.80f * k / nx; float yy = Arch(xx) - .003f; cv.Add(new Vector3(xx, yy, cz0)); cv.Add(new Vector3(xx, yy, cz1)); }
                for (int k = 0; k < nx; k++) { int a = k * 2; ct.Add(a); ct.Add(a + 3); ct.Add(a + 1); ct.Add(a); ct.Add(a + 2); ct.Add(a + 3); }
                var cm = new Mesh { name = "Vestibule_Liner_Ceiling" }; cm.SetVertices(cv); cm.SetTriangles(ct, 0); cm.RecalculateNormals(); cm.RecalculateBounds();
                MeshObj("Vestibule_Liner_Ceiling", cm, ceilMat, false);
            }
            {   // rear end wall above the lining up into the vault: it was bare black shell at night (the end wall read as a separate, unfinished structure)
                const int ns = 28; var vv = new List<Vector3>(); var tt2 = new List<int>();
                for (int k = 0; k <= ns; k++)
                {
                    float xx = -1.40f + 2.80f * k / ns; float yb = xx > -.49f && xx < .49f ? 2.10f : 2.06f;
                    vv.Add(new Vector3(xx, yb, Z0 + 1.649f)); vv.Add(new Vector3(xx, Arch(xx) - .003f, Z0 + 1.649f));
                }
                for (int k = 0; k < ns; k++) { int a = k * 2; tt2.Add(a); tt2.Add(a + 1); tt2.Add(a + 3); tt2.Add(a); tt2.Add(a + 3); tt2.Add(a + 2); }
                var rm = new Mesh { name = "Vestibule_Liner_Rear_Vault" }; rm.SetVertices(vv); rm.SetTriangles(tt2, 0); rm.RecalculateNormals(); rm.RecalculateBounds();
                MeshObj("Vestibule_Liner_Rear_Vault", rm, ceilMat, false);
            }
            BoxMM("Vestibule_Liner_Rear_Low", new Vector3(-1.40f, 0f, 19.140f), new Vector3(-.49f, 1.06f, 19.152f), cream, false);
            // vestibule / pantry corridor beside the toilet: three more downlights so the pantry side and the passage are not black at night
            foreach (var (vx, vz, nm) in new[] { (-.30f, Z0 + 1.50f, "C"), (-.30f, Z0 + .30f, "D"), (.95f, Z0 - .75f, "E"), (-.30f, Z0 + 0.90f, "F") })
            {
                float ly2 = Arch(vx) - .004f;   // flush with the vault (recessed look); lights sit in the passage centre, away from the curved service pillar that they used to burn out
                if (nm == "E") Box("Vestibule_Downlight_" + nm, new Vector3(vx, ly2, vz), new Vector3(.15f, .012f, .15f), downlight);
                else { var rd = Prim(PrimitiveType.Cylinder, "Vestibule_Downlight_" + nm, new Vector3(vx, ly2 - .002f, vz), new Vector3(.11f, .004f, .11f), downlight, false, null, null); }   // small round recessed downlights down the passage centre
                var wo = new GameObject("Vestibule_Light_" + nm); wo.layer = 30; wo.transform.SetParent(G, false); wo.transform.localPosition = new Vector3(vx, ly2 - .03f, vz); wo.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var wl = wo.AddComponent<Light>(); wl.type = LightType.Spot; wl.spotAngle = 95; wl.innerSpotAngle = 35; wl.range = 3.0f; wl.intensity = .9f; RailwayRenaissance.Cab.CabLightPalette.Apply(wl); wl.shadows = LightShadows.None; wl.cullingMask = ~0;
            }
        }

        {   // rear gangway door: the old blue slab / black jambs / window stack are replaced by one arched double leaf in the washroom-door language (tools/passenger/build_rear_door.py)
            var oldDoor = new HashSet<string> { "Rear_Gangway_Door", "Rear_Door_Window_Stile", "Rear_Door_Window_Header", "Rear_Door_Window_Painted_Spandrel", "Rear_Door_Window_Metal_Press_Lip", "Rear_Door_Window_Frame",
                "Rear_Door_Window_Recess_Return", "Rear_Door_Window_Inner_Finishing_Lip", "Rear_Door_Window_Fill", "Rear_Door_Window", "Rear_Door_Kick", "Rear_Door_Handle", "Rear_Door_Seam" };
            var kill = new List<GameObject>();
            foreach (var tt in car.GetComponentsInChildren<Transform>(true)) if (oldDoor.Contains(tt.name)) kill.Add(tt.gameObject);
            foreach (var go in kill) if (go != null) Object.DestroyImmediate(go);
            var rfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Cab/Passenger/RearDoor.fbx");
            if (rfx == null) Debug.LogError("TOILET missing RearDoor.fbx");
            else
            {
                var rMap = new Dictionary<string, Material>
                {
                    ["Door_Blue"] = MakeMat("Rear_Door_White", new Color(.50f, .51f, .50f), .20f, 0f), ["Door_Steel"] = steel, ["Door_Frame"] = cream, ["Door_Dark"] = MakeMat("Toilet_Door_Dark", new Color(.03f, .035f, .045f), .35f, 0f),
                    ["Door_Glass"] = MakeMat("Rear_Door_Glass", new Color(.24f, .29f, .31f), .70f, 0f),
                    ["Door_Orange"] = MakeMat("Rear_Door_Orange", new Color(.95f, .34f, .05f), .45f, 0f), ["Door_Brown"] = MakeMat("Rear_Door_Brown", new Color(.42f, .30f, .18f), .70f, 0f), ["Door_Yellow"] = MakeMat("Rear_Door_Yellow", new Color(.95f, .74f, .04f), .50f, 0f),
                };
                var rgo = Object.Instantiate(rfx, G); rgo.name = "Rear_Door_Parts"; rgo.transform.localPosition = Vector3.zero; rgo.transform.localRotation = Quaternion.identity;
                foreach (var tt in rgo.GetComponentsInChildren<Transform>(true)) tt.gameObject.layer = 30;
                foreach (var r in rgo.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && rMap.TryGetValue(ms[i].name, out var mm)) ms[i] = mm; else Debug.LogWarning("TOILET rear door material not mapped: " + (ms[i] != null ? ms[i].name : "null"));
                    r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.Off;
                }
                {   // the leaf parts ride on one group that the sliding door script moves; frame, header, sill and nosing stay fixed
                    var grp = new GameObject("Door_Leaf_Group"); grp.layer = 30; grp.transform.SetParent(rgo.transform, false);
                    var names = new HashSet<string> { "Door_Leaf", "Door_LeafSteel", "Door_Dark", "Door_Glass" };
                    foreach (var tt in new List<Transform>(rgo.GetComponentsInChildren<Transform>(true))) if (names.Contains(tt.name)) tt.SetParent(grp.transform, true);
                    var gd = rgo.AddComponent<RailwayRenaissance.Cab.GangwayDoor>(); gd.leaf = grp.transform; gd.frameLocal = new Vector3(0f, 0f, 19.14f);
                }
            }
        }

        {   // two continuous cove strips along the vault of the passage (Shinkansen style), cream; they follow the vault curve and run with the downlights on the rear circuit
            foreach (float sx in new[] { -.64f, .04f })
            {
                float yy = Arch(sx) - .006f, slope = Mathf.Atan(-.30f * sx / (1.40f * 1.40f * Mathf.Sqrt(1f - (sx / 1.40f) * (sx / 1.40f)))) * Mathf.Rad2Deg;
                var sg = Box("Vestibule_Strip_" + (sx < 0 ? "L" : "R"), new Vector3(sx, yy, 18.35f), new Vector3(.05f, .010f, 1.50f), downlight, false, Quaternion.Euler(0, 0, slope));
            }
        }
        {   // soft warm fill under the vault so the cove around the service pillar and the ceiling beside it are not left brown/dark
            var fo = new GameObject("Vestibule_Fill_Light"); fo.layer = 30; fo.transform.SetParent(G, false); fo.transform.localPosition = new Vector3(-.15f, 1.45f, 18.15f);
            var fl = fo.AddComponent<Light>(); fl.type = LightType.Point; fl.range = 3.2f; fl.intensity = .22f; RailwayRenaissance.Cab.CabLightPalette.Apply(fl); fl.shadows = LightShadows.None; fl.cullingMask = ~0;
        }
        foreach (var tt in G.GetComponentsInChildren<Transform>(true)) tt.gameObject.layer = 30;
        Debug.Log("TOILET group built: " + G.GetComponentsInChildren<Renderer>(true).Length + " renderers, end moved by " + L);
    }

    // ------------------------------------------------------------------ review
    static (Camera cam, CabDaylightEnvironment day, CabInteriorLighting lamps) ReviewSetup(bool dayTime)
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Directory.CreateDirectory(ReviewDir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        SetLighting(day, lamps, dayTime);
        return (cam, day, lamps);
    }

    static void SetLighting(CabDaylightEnvironment day, CabInteriorLighting lamps, bool dayTime)
    {
        if (dayTime) { day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, false); lamps.SetPassengerZone(1, false); }
        else { day.SetHour(22f); day.SetView(1); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); }
        var rlt = Object.FindAnyObjectByType<SaloonReadingLights>(); if (rlt != null) rlt.Refresh();
    }

    static void ShootAt(Camera cam, string name, Vector3 p, Vector3 look, float fov, string prefix)
    {
        cam.transform.position = p; cam.transform.rotation = Quaternion.LookRotation(look - p); cam.fieldOfView = fov;
        AtoLightReview.Shoot(cam, ReviewDir + "/" + prefix + name + ".png");
    }

    public static void WaterShots()
    {
        string prefix = System.Environment.GetEnvironmentVariable("WATER_TAG") ?? "w";
        var (cam, day, lamps) = ReviewSetup(false);
        var tapC = Object.FindAnyObjectByType<ToiletTap>();
        ShootAt(cam, "bowl", new Vector3(.94f, 1.05f, 18.30f), new Vector3(.94f, .30f, 18.70f), 50, prefix + "_");
        ShootAt(cam, "bowl_low", new Vector3(.66f, 1.25f, 17.80f), new Vector3(.94f, .33f, 18.62f), 45, prefix + "_");
        if (tapC != null) tapC.Snap(true);
        ShootAt(cam, "basin", new Vector3(.80f, 1.30f, 18.05f), new Vector3(1.05f, .85f, 17.80f), 50, prefix + "_");
        if (tapC != null) tapC.Snap(false);
        var sl = Object.FindAnyObjectByType<ToiletWaterSlosh>();
        if (sl != null)
        {
            for (int i = 0; i < 14; i++) { sl.manualKick = new Vector2(0f, 9f); sl.SendMessage("LateUpdate"); }
            ShootAt(cam, "bowl_slosh", new Vector3(.94f, 1.05f, 18.30f), new Vector3(.94f, .30f, 18.70f), 50, prefix + "_");
            ShootAt(cam, "bowl_low_slosh", new Vector3(.66f, 1.25f, 17.80f), new Vector3(.94f, .33f, 18.62f), 45, prefix + "_");
        }
        AtoRenderQualityAccess.Set(false);
        Debug.Log("WATER shots done slosh=" + (sl != null)); EditorApplication.Exit(0);
    }

    // flush cycle frames and basin states (editor-time, no Play): WATER_TAG prefixes the files
    public static void FlushShots()
    {
        string prefix = System.Environment.GetEnvironmentVariable("WATER_TAG") ?? "f";
        var (cam, day, lamps) = ReviewSetup(false);
        var fl = Object.FindAnyObjectByType<ToiletBowlFlush>(); var bw = Object.FindAnyObjectByType<ToiletBasinWater>(); var tapC = Object.FindAnyObjectByType<ToiletTap>();
        var lt = Object.FindAnyObjectByType<WashroomLitter>();
        if (lt != null)
        {   // litter states: clean departure, a missed clean (bin heaped + floor litter)
            lt.CleanNow(); ShootAt(cam, "litter_clean", new Vector3(.62f, 1.6f, 17.75f), new Vector3(1.0f, .0f, 18.5f), 70, prefix + "_");
            lt.bin.SetCount(14); foreach (var fpp in lt.floorPieces) fpp.Show();
            ShootAt(cam, "litter_missed", new Vector3(.62f, 1.6f, 17.75f), new Vector3(1.0f, .0f, 18.5f), 70, prefix + "_");
            ShootAt(cam, "litter_bin_missed", new Vector3(1.0f, .85f, 18.05f), new Vector3(1.235f, .22f, 18.24f), 50, prefix + "_");
            lt.CleanNow();
        }
        ShootAt(cam, "floor_wide", new Vector3(.62f, 1.6f, 17.75f), new Vector3(1.0f, .0f, 18.5f), 70, prefix + "_");
        ShootAt(cam, "bin_top", new Vector3(1.0f, .85f, 18.05f), new Vector3(1.235f, .22f, 18.24f), 50, prefix + "_");
        ShootAt(cam, "drain_close", new Vector3(.86f, .45f, 18.0f), new Vector3(.89f, .01f, 18.20f), 30, prefix + "_");
        ShootAt(cam, "floor_bin", new Vector3(.70f, 1.0f, 17.95f), new Vector3(1.22f, .15f, 18.3f), 55, prefix + "_");
        ShootAt(cam, "bin_close_a", new Vector3(1.02f, .62f, 18.10f), new Vector3(1.235f, .22f, 18.24f), 38, prefix + "_");
        ShootAt(cam, "bin_close_b", new Vector3(.90f, .30f, 18.24f), new Vector3(1.235f, .20f, 18.24f), 40, prefix + "_");
        float[] ts = { 0f, .6f, 1.2f, 2.0f, 2.8f, 3.6f, 4.3f, 5.2f, 6.6f, 8.6f };
        if (fl != null) foreach (float t in ts) { fl.SnapAt(t); ShootAt(cam, "flush_" + t.ToString("0.0"), new Vector3(.94f, 1.05f, 18.30f), new Vector3(.94f, .26f, 18.70f), 46, prefix + "_"); }
        if (fl != null) fl.SnapIdle();
        if (bw != null && tapC != null)
        {
            Vector3 p = new Vector3(.80f, 1.30f, 18.05f), l = new Vector3(1.05f, .83f, 17.78f);
            tapC.Snap(true);
            bw.SetState(.0f, false, 0f); ShootAt(cam, "basin_empty_tap", p, l, 50, prefix + "_");
            bw.SetState(.25f, false, 0f); ShootAt(cam, "basin_pool", p, l, 50, prefix + "_");
            bw.SetState(.9f, true, 0f); ShootAt(cam, "basin_plugged_full", p, l, 50, prefix + "_");
            bw.SetState(1f, true, .7f); ShootAt(cam, "basin_overflow", p, l, 50, prefix + "_");
            ShootAt(cam, "puddle_spill", new Vector3(.45f, 1.30f, 18.05f), new Vector3(.95f, .0f, 18.10f), 62, prefix + "_");
            bw.SetState(1f, true, .7f); ShootAt(cam, "puddle_reach", new Vector3(.45f, 1.30f, 18.05f), new Vector3(.95f, .0f, 18.10f), 62, prefix + "_");
            tapC.Snap(false); bw.SetState(0f, false, .25f); ShootAt(cam, "puddle_draining", new Vector3(.45f, 1.30f, 18.05f), new Vector3(.95f, .0f, 18.10f), 62, prefix + "_"); tapC.Snap(true);
            tapC.Snap(false); bw.SetState(.4f, false, 0f); ShootAt(cam, "basin_draining", p, l, 50, prefix + "_");
            bw.SetState(0f, false, 0f);
        }
        AtoRenderQualityAccess.Set(false);
        Debug.Log("FLUSH shots done"); EditorApplication.Exit(0);
    }

    // toilet review: outside rear 3/4 views, inside toward the rear end with the open passage, toilet interior with the door slid open, roof seam
    public static void Review()
    {
        var (cam, day, lamps) = ReviewSetup(true);
        ShootAt(cam, "ext_rear_34_right", new Vector3(5.4f, 2.3f, 24.8f), new Vector3(0f, 1.2f, 17.6f), 52, "");
        ShootAt(cam, "ext_rear_34_left", new Vector3(-5.4f, 2.3f, 24.8f), new Vector3(0f, 1.2f, 17.6f), 52, "");
        ShootAt(cam, "ext_side_right", new Vector3(7.5f, 1.7f, 12.0f), new Vector3(0f, 1.3f, 16.5f), 55, "");
        ShootAt(cam, "ext_rear_square", new Vector3(0.2f, 1.6f, 27.0f), new Vector3(0f, 1.3f, 19.2f), 50, "");
        ShootAt(cam, "roof_seam_top", new Vector3(4.6f, 4.4f, 13.4f), new Vector3(0f, 2.3f, 17.5f), 42, "");
        ShootAt(cam, "roof_seam_oblique", new Vector3(2.9f, 2.9f, 15.2f), new Vector3(0f, 2.3f, 17.4f), 44, "");
        ShootAt(cam, "roof_seam_close", new Vector3(3.0f, 3.3f, 17.5f), new Vector3(0f, 2.35f, 17.5f), 34, "");
        day.SetHour(8.2f);
        ShootAt(cam, "roof_seam_grazing", new Vector3(-4.8f, 3.3f, 15.5f), new Vector3(0f, 2.3f, 17.5f), 40, "");
        ShootAt(cam, "roof_seam_grazing_right", new Vector3(4.8f, 3.3f, 15.5f), new Vector3(0f, 2.3f, 17.5f), 40, "");
        day.SetHour(12f);
        ShootAt(cam, "ext_underside", new Vector3(3.4f, -.4f, 21.8f), new Vector3(0f, -.1f, 17.6f), 55, "");
        ShootAt(cam, "window_day_inside", new Vector3(.85f, 1.45f, 18.35f), new Vector3(1.45f, 1.55f, 18.35f), 60, "");
        SetLighting(day, lamps, false);
        ShootAt(cam, "in_rear_toward_door", new Vector3(-.40f, 1.50f, 16.05f), new Vector3(.35f, 1.25f, 19.0f), 72, "");
        ShootAt(cam, "in_through_passage", new Vector3(-.05f, 1.45f, 15.9f), new Vector3(0f, 1.25f, 19.2f), 55, "");
        ShootAt(cam, "in_ceiling_seam", new Vector3(0f, 1.35f, 16.6f), new Vector3(0f, 2.3f, 17.6f), 75, "");
        ShootAt(cam, "in_vestibule_side", new Vector3(-.95f, 1.5f, 17.0f), new Vector3(.5f, 1.1f, 18.5f), 70, "");
        var door = GameObject.Find("Toilet_Door"); var slider = door != null ? door.GetComponent<ToiletSlidingDoor>() : null;
        if (slider != null) slider.SnapOpen(true);
        ShootAt(cam, "toilet_interior_door_open", new Vector3(-.30f, 1.50f, 17.75f), new Vector3(1.0f, .95f, 18.65f), 66, "");
        ShootAt(cam, "toilet_ceiling_light", new Vector3(.60f, 1.45f, 17.70f), new Vector3(.94f, 2.22f, 18.40f), 62, "");
        ShootAt(cam, "toilet_wide", new Vector3(.58f, 1.75f, 17.64f), new Vector3(1.05f, 1.0f, 18.55f), 88, "");
        ShootAt(cam, "toilet_bowl", new Vector3(.66f, 1.55f, 17.72f), new Vector3(1.0f, .50f, 19.0f), 62, "");
        ShootAt(cam, "toilet_basin_mirror", new Vector3(.72f, 1.50f, 18.75f), new Vector3(1.05f, 1.15f, 17.55f), 62, "");
        ShootAt(cam, "toilet_window_night", new Vector3(.80f, 1.45f, 18.0f), new Vector3(1.45f, 1.55f, 18.4f), 60, "");
        ShootAt(cam, "window_inside", new Vector3(.62f, 1.50f, 18.35f), new Vector3(1.45f, 1.55f, 18.35f), 58, "");
        ShootAt(cam, "window_outside", new Vector3(3.3f, 1.55f, 18.2f), new Vector3(1.45f, 1.55f, 18.35f), 42, "");
        ShootAt(cam, "window_close", new Vector3(1.02f, 1.53f, 18.12f), new Vector3(1.45f, 1.55f, 18.35f), 40, "");
        var tapC = Object.FindAnyObjectByType<ToiletTap>(); if (tapC != null) tapC.Snap(true);
        ShootAt(cam, "toilet_tap_on", new Vector3(.80f, 1.30f, 18.05f), new Vector3(1.05f, .85f, 17.80f), 50, "");
        ShootAt(cam, "toilet_tap_close", new Vector3(.95f, 1.10f, 17.95f), new Vector3(1.05f, .86f, 17.76f), 40, "");
        if (tapC != null) tapC.Snap(false);
        ShootAt(cam, "toilet_plan", new Vector3(.89f, 2.16f, 18.35f), new Vector3(.89f, 0f, 18.351f), 62, "");
        ShootAt(cam, "toilet_water_bowl", new Vector3(.94f, 1.05f, 18.30f), new Vector3(.94f, .30f, 18.70f), 50, "");
        if (slider != null) slider.SnapOpen(false);
        AtoRenderQualityAccess.Set(false);
        Debug.Log("TOILET review shots done");
        EditorApplication.Exit(0);
    }

    // before / after evidence that the accepted saloon parts did not move: bounds of every renderer outside the toilet group + the saloon night cameras
    static readonly (string n, Vector3 p, Vector3 d, float fov)[] AcceptedShots =
    {
        ("aisle", new Vector3(.45f, 1.12f, 2.35f), new Vector3(-.04f, -.02f, 1f), 72),
        ("low_up", new Vector3(0f, .95f, 3.0f), new Vector3(-.02f, .38f, 1f), 78),
        ("reading_pool", new Vector3(-.30f, 1.30f, 3.4f), new Vector3(1f, .12f, .85f), 70),
        ("end_close_a", new Vector3(.10f, 1.45f, 3.5f), new Vector3(-1.10f, -.35f, -1.4f), 48),
        ("wall", new Vector3(-.25f, 1.25f, 5.5f), new Vector3(.85f, .05f, .5f), 70),
        ("tray", new Vector3(.1f, 1.0f, 4.75f), new Vector3(.5f, -.15f, -.5f), 60),
        ("display_close", new Vector3(0f, 1.55f, 13.4f), new Vector3(0f, .27f, 1f), 38),
        ("rear_end", new Vector3(0f, 1.3f, 12.5f), new Vector3(0f, .0f, 1f), 70),
        ("front_end", new Vector3(0f, 1.35f, 9.0f), new Vector3(0f, .0f, -1f), 70),
        ("head_front", new Vector3(.15f, 1.35f, 6.2f), new Vector3(.1f, -.12f, 1f), 50),
        ("win_right_rows", new Vector3(-.2f, 1.45f, 10.0f), new Vector3(1f, .1f, .2f), 60),
        ("bin_pillar_left", new Vector3(.2f, 1.45f, 13.0f), new Vector3(-1f, .35f, .1f), 60),
        ("vestibule_view", new Vector3(0f, 1.4f, 15.0f), new Vector3(0f, -.02f, 1f), 70),
    };

    static void Capture(string tag)
    {
        var (cam, day, lamps) = ReviewSetup(false);
        var lines = new List<string>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var t = r.transform; bool inToilet = false; for (var q = t; q != null; q = q.parent) if (q.name == GroupName) { inToilet = true; break; }
            if (inToilet) continue;
            string path = r.name; var pt = r.transform.parent; int d = 0; while (pt != null && d++ < 8) { path = pt.name + "/" + path; pt = pt.parent; }
            var b = r.bounds; lines.Add(path + "|" + r.gameObject.activeInHierarchy + "|c=" + b.center.ToString("F3") + "|s=" + b.size.ToString("F3"));
        }
        lines.Sort(System.StringComparer.Ordinal);
        File.WriteAllLines(ReviewDir + "/snapshot_" + tag + ".txt", lines);
        foreach (var s in AcceptedShots) ShootAt(cam, s.n, s.p, s.p + s.d, s.fov, tag + "_");
        AtoRenderQualityAccess.Set(false);
        Debug.Log("TOILET capture " + tag + " renderers=" + lines.Count);
        EditorApplication.Exit(0);
    }
    public static void ProbeFixtures()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/AtoLineClosedLoopGraded.unity");
        var fo = GameObject.Find("Toilet_Fixtures");
        foreach (var n in new[] { "Toilet_Light", "Toilet_Mirror_Light", "Passage_Light" }) { var go = GameObject.Find(n); var li = go != null ? go.GetComponent<Light>() : null; Debug.Log("FIXPROBE " + n + " found=" + (go != null) + (li != null ? " en=" + li.enabled + " int=" + li.intensity + " type=" + li.type + " pos=" + go.transform.position + " fwd=" + go.transform.forward : "")); }
        var lt = Object.FindAnyObjectByType<CabInteriorLighting>();
        if (lt != null) foreach (var f in lt.Fixtures) if (f.light != null && (f.light.name.StartsWith("Toilet") || f.light.name.StartsWith("Passage"))) Debug.Log("FIXPROBE fixture " + f.light.name + " circuit=" + f.circuit + " diffuser=" + (f.diffuser != null ? f.diffuser.name : "null") + " extra=" + (f.extraEmitters != null ? f.extraEmitters.Length : 0));
        Debug.Log("FIXPROBE found=" + (fo != null));
        if (fo == null) return;
        foreach (var r in fo.GetComponentsInChildren<Renderer>(true)) Debug.Log("FIXPROBE " + r.name + " center=" + r.bounds.center.ToString("F2") + " size=" + r.bounds.size.ToString("F2") + " mat=" + r.sharedMaterial.name);
        Debug.Log("FIXPROBE root pos=" + fo.transform.position + " rot=" + fo.transform.rotation.eulerAngles + " scale=" + fo.transform.lossyScale);
    }

    public static void ProbeLights()
    {
        var (cam, day, lamps) = ReviewSetup(true);
        SetLighting(day, lamps, false);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            if (l.enabled && l.gameObject.activeInHierarchy && Vector3.Distance(l.transform.position, new Vector3(1f, 1.5f, 18.3f)) < 5f)
                Debug.Log("LIGHTPROBE " + l.name + " type=" + l.type + " int=" + l.intensity.ToString("F2") + " range=" + l.range + " pos=" + l.transform.position.ToString("F2") + " parent=" + (l.transform.parent != null ? l.transform.parent.name : "-"));
    }

    public static void ProbeRoof()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/AtoLineClosedLoopGraded.unity");
        var tmp = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
        {
            if (mf.sharedMesh == null || mf.name == "Roof_Seam_Cover") continue;
            var b = mf.GetComponent<Renderer>() != null ? mf.GetComponent<Renderer>().bounds : default;
            if (b.size == Vector3.zero || b.min.y < 1.5f || b.max.y < 2.2f || b.size.x < 2.5f) continue;
            if (mf.GetComponent<MeshCollider>() == null) { var mc = mf.gameObject.AddComponent<MeshCollider>(); tmp.Add(mc); }
        }
        Physics.SyncTransforms();
        foreach (float z in new[] { 17.45f, 17.55f })
            for (float x = -1.4f; x <= 1.401f; x += .35f)
                if (Physics.Raycast(new Vector3(x, 4f, z), Vector3.down, out var h, 4f)) Debug.Log("ROOFPROBE z=" + z + " x=" + x.ToString("0.00") + " y=" + h.point.y.ToString("0.000") + " " + h.collider.name);
        foreach (var mc in tmp) Object.DestroyImmediate(mc);
    }

    public static void CaptureBefore() { Capture("before"); }
    public static void CaptureAfter() { Capture("after"); }
}

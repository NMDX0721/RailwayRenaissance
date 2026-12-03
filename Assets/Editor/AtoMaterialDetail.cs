using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Procedural surface detail for the cab / saloon materials: tileable normal maps (cloth weave, brushed metal, orange peel,
// rubber grain, ceiling panel seams) plus per-material smoothness/metallic retuning. Idempotent: run again to regenerate.
public static class AtoMaterialDetail
{
    const string TexDir = "Assets/Art/Materials/Detail";
    const int N = 256;

    static float Hash(int x, int y, int seed) { unchecked { int h = x * 374761393 + y * 668265263 + seed * 1442695041; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

    // Tileable value noise at the given integer lattice period.
    static float Noise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int xa = ((x0 % period) + period) % period, xb = (xa + 1) % period, ya = ((y0 % period) + period) % period, yb = (ya + 1) % period;
        float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    static float Fbm(float u, float v, int basePeriod, int seed, int octaves = 4)
    {
        float s = 0, amp = .5f, norm = 0; int p = basePeriod;
        for (int i = 0; i < octaves; i++) { s += Noise(u, v, p, seed + i * 17) * amp; norm += amp; amp *= .5f; p *= 2; }
        return s / norm;
    }

    static float Weave(float u, float v)   // plain weave: over/under threads at 16 per tile
    {
        const int t = 16; float x = u * t, y = v * t; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy; bool warpOver = ((ix + iy) & 1) == 0;
        float warp = Mathf.Sin(fx * Mathf.PI), weft = Mathf.Sin(fy * Mathf.PI);
        return (warpOver ? warp * .8f + weft * .25f : weft * .8f + warp * .25f) + Fbm(u, v, 24, 3, 2) * .15f;
    }
    static float Brushed(float u, float v) => Fbm(u * 1f, v * 1f, 2, 5, 1) * .1f + Noise(u, v * 1f, 1, 1) * 0 + Streak(u, v);
    static float Streak(float u, float v)   // fine scratches running along u
    {
        float s = 0; for (int i = 0; i < 3; i++) { int rows = 96 << i; s += Noise(u * 1f, v, 1, 7) * 0 + Noise(u * 0 + v, u * 0 + v, rows, 11 + i) * (1f / (1 + i)); }
        return s * .55f + Fbm(u, v, 3, 9, 2) * .1f;
    }
    static float Peel(float u, float v) => Fbm(u, v, 32, 21, 3);
    static float Grain(float u, float v) => Fbm(u, v, 64, 33, 3) * .7f + Fbm(u, v, 6, 41, 2) * .5f;   // rubber: fine grain + wear patches
    // Pebbled leather: jittered cell grid (tileable), each cell a domed pebble with dark creases between, plus soft broad wrinkles.
    static float Leather(float u, float v)
    {
        const int cells = 20; float x = u * cells, y = v * cells; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float best = 9, second = 9;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = ix + dx, cy = iy + dy; int wx = ((cx % cells) + cells) % cells, wy = ((cy % cells) + cells) % cells;
                float px = cx + .15f + Hash(wx, wy, 61) * .7f, py = cy + .15f + Hash(wx, wy, 67) * .7f;
                float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                if (d < best) { second = best; best = d; } else if (d < second) second = d;
            }
        float crease = Mathf.SmoothStep(0f, .35f, second - best);       // 0 on cell borders, 1 inside a pebble
        float dome = 1f - Mathf.Clamp01(best / .75f);
        return crease * .8f + dome * .25f + Fbm(u, v, 5, 71, 3) * .55f;
    }
    static float CeilingPanel(float u, float v)   // 4 x 4 panels with a shallow V seam and a faint dimple pattern
    {
        float fu = (u * 4f) % 1f, fv = (v * 4f) % 1f;
        float edge = Mathf.Min(Mathf.Min(fu, 1 - fu), Mathf.Min(fv, 1 - fv));
        float seam = 1f - Mathf.SmoothStep(0, .035f, edge);
        return Fbm(u, v, 160, 51, 2) * .05f + seam * 0f;   // fine paint grain only; the earlier coarse noise read as water stains
    }

    static float Studs(float u, float v)   // coin-stud rubber flooring: round domes on an 8 x 8 grid, flat between
    {
        float fu = (u * 8f) % 1f - .5f, fv = (v * 8f) % 1f - .5f; float r = Mathf.Sqrt(fu * fu + fv * fv);
        return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01((r - .26f) / .08f)) * .6f + Fbm(u, v, 128, 61, 2) * .03f;
    }
    public static Texture2D FloorStudsNormal() => BuildNormal("detail_cabfloor_studs_n", Studs, 3.2f);

    static Texture2D BuildNormal(string name, System.Func<float, float, float> height, float strength)
    {
        var h = new float[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) h[y * N + x] = height((x + .5f) / N, (y + .5f) / N);
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float l = h[y * N + (x + N - 1) % N], r = h[y * N + (x + 1) % N], d = h[((y + N - 1) % N) * N + x], u = h[((y + 1) % N) * N + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * N + x] = new Color32((byte)((n.x * .5f + .5f) * 255), (byte)((n.y * .5f + .5f) * 255), (byte)((n.z * .5f + .5f) * 255), 255);
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.SetPixels32(px); tex.Apply();
        string path = TexDir + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.NormalMap; imp.mipmapEnabled = true; imp.anisoLevel = 16;
        imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Trilinear; imp.maxTextureSize = 512;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D BuildMoquette()
    {
        const int M = 512; var px = new Color32[M * M];   // 512 px = 64 distinct dash rows per tile, so the pattern repeats half as often
        for (int y = 0; y < M; y++)
            for (int x = 0; x < M; x++)
            {
                float u = (x + .5f) / M, v = (y + .5f) / M;
                float weave = .5f + .5f * Mathf.Sin(u * M * Mathf.PI / 2f) * Mathf.Sin(v * M * Mathf.PI / 2f);   // thread grid
                float grain = Fbm(u, v, 64, 83, 2);
                // ground teal
                var c = new Color(.075f, .34f, .35f);
                // rows of short dashes: each 8px row has a pseudo-random dash start/length
                int row = y / 8; int col = (int)((u * M + Hash(row, 3, 91) * 97f) % M);
                float h = Hash(row, 5, 97); float len = 10 + h * 26;
                float within = (x + Hash(row, 7, 101) * M) % 64f;
                bool dash = within < len && (y % 8) >= 2 && (y % 8) <= 5 && h > .35f;
                if (dash) c = Color.Lerp(new Color(.11f, .41f, .41f), new Color(.15f, .50f, .47f), Hash(row, (int)(within / 8), 103));
                else if (h < .18f && (y % 8) >= 3 && (y % 8) <= 4) c = new Color(.055f, .26f, .29f);
                float lum = .95f + .04f * weave + .03f * grain;
                px[y * M + x] = new Color32((byte)Mathf.Clamp(c.r * lum * 255f * .95f, 0, 255), (byte)Mathf.Clamp(c.g * lum * 255f * .95f, 0, 255), (byte)Mathf.Clamp(c.b * lum * 255f * .95f, 0, 255), 255);
            }
        var tex = new Texture2D(M, M, TextureFormat.RGBA32, false); tex.SetPixels32(px); tex.Apply();
        string path = TexDir + "/detail_seat_moquette_a.png";
        File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Default; imp.sRGBTexture = true; imp.mipmapEnabled = true; imp.anisoLevel = 16;
        imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Trilinear; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    struct Spec { public string mat, tex; public float bump, smooth, metal; public bool setMetal; }
    static Spec S(string mat, string tex, float bump, float smooth, float metal = -1) => new Spec { mat = mat, tex = tex, bump = bump, smooth = smooth, metal = metal, setMetal = metal >= 0 };

    [MenuItem("Tools/Ato/Apply Material Detail")]
    public static void Apply()
    {
        Directory.CreateDirectory(TexDir); AssetDatabase.Refresh();
        var tex = new Dictionary<string, Texture2D>
        {
            ["weave"] = BuildNormal("detail_weave_n", Weave, 2.2f),
            ["brushed"] = BuildNormal("detail_brushed_n", Brushed, 1.6f),
            ["peel"] = BuildNormal("detail_peel_n", Peel, 1.1f),
            ["grain"] = BuildNormal("detail_rubber_n", Grain, 2.4f),
            ["leather"] = BuildNormal("detail_leather_n", Leather, 3.0f),
            ["ceiling"] = BuildNormal("detail_ceiling_n", CeilingPanel, 5.5f),
        };
        var specs = new[]
        {
            // saloon
            S("Passenger_Woven_Teal", "weave", .12f, .12f, 0f),
            S("Passenger_Seat_Enamel", "peel", .2f, .20f, 0f),
            S("Interior_Ceiling_Liner", "ceiling", .4f, .30f, 0f),
            S("Passenger_Rubber_Floor", "grain", .4f, .30f, 0f),
            S("Passenger_Satin_Steel", "brushed", .12f, .40f, .72f),
            S("Passenger_Warm_Liner", "peel", .25f, .26f, 0f),
            S("Passenger_Armrest_HPL", "peel", .4f, .45f, 0f),
            S("Passenger_Canvas_Luggage", "weave", .35f, .08f, 0f),
            // cab / exterior
            S("Cab_Service_Satin_Enamel", "peel", .5f, .42f),
            S("Body_Painted_Steel", "peel", .45f, .5f),
            S("Detail_Satin_Handle_Steel", "brushed", .8f, .5f),
            S("Service_Fitting_Steel", "brushed", .7f, .45f),
            S("Interior_NF5_Hardware", "brushed", .7f, .5f),
            S("Interior_Blockout_Seat", "leather", .8f, .38f, 0f),
        };
        int done = 0;
        foreach (var s in specs)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + s.mat + ".mat");
            if (m == null) { Debug.LogWarning("MATDETAIL missing " + s.mat); continue; }
            m.SetTexture("_BumpMap", tex[s.tex]); m.SetFloat("_BumpScale", s.bump); m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", s.smooth); if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", s.smooth);
            if (s.setMetal) { m.SetFloat("_Metallic", s.metal); }
            m.SetFloat("_SpecularHighlights", 1f); m.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(m); done++;
        }
        // Seats: patterned moquette (teal ground, short horizontal dashes, as on the reference night-train seats).
        var teal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Passenger_Woven_Teal.mat");
        if (teal != null)
        {
            var moq = BuildMoquette();
            teal.SetTexture("_BaseMap", moq); teal.SetTexture("_MainTex", moq);
            teal.SetColor("_BaseColor", Color.white); teal.SetColor("_Color", Color.white);
            teal.SetTextureScale("_BaseMap", new Vector2(1, 1)); EditorUtility.SetDirty(teal);
        }
        // Rails: smoothness 1 on a 5 cm strip sparkles and crawls at distance; pull it back to polished steel.
        var rail = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ATO/Track_Rail_Steel.mat");
        if (rail != null) { rail.SetFloat("_Smoothness", .72f); rail.SetFloat("_Metallic", .85f); EditorUtility.SetDirty(rail); }
        // Smoothness-only pass: these already carry normal maps, but a flat 0.65 made every paint and metal look alike.
        var tune = new (string name, float smooth, float bump)[]
        {
            ("Interior_NF5_Blue_Exterior", .42f, .45f), ("Interior_NF5_Cream_Exterior", .40f, .45f), ("Interior_NF5_Red_Stripe", .40f, .45f),
            ("Console_Black_Panel", .42f, -1), ("Console_Olive_Painted_Steel", .40f, -1), ("Console_Brown_Phenolic", .30f, -1), ("Warm_Ivory_Phenolic", .30f, -1),
            ("Black_Painted_Steel", .38f, -1), ("Gauge_BlackPaint", .40f, -1), ("Final_Aged_Grip", .25f, -1), ("Final_Aged_Housing", .35f, -1), ("Final_Aged_Plate", .35f, -1),
            ("Instrument_OldPaint", .35f, -1), ("Pressure_OldBlackPaint", .40f, -1), ("Reference_WornBlack", .40f, -1),
            ("Controller_Steel", .55f, -1), ("Worn_Edge_Steel", .45f, -1), ("Reference_OldSteel", .50f, -1), ("Reference_CastSilver", .60f, -1),
        };
        foreach (var t in tune)
        {
            var guid = AssetDatabase.FindAssets("t:Material " + t.name).FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == t.name);
            if (guid == null) { Debug.LogWarning("MATDETAIL missing " + t.name); continue; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            m.SetFloat("_Smoothness", t.smooth); if (t.bump >= 0) m.SetFloat("_BumpScale", t.bump); EditorUtility.SetDirty(m);
        }
        // Glass: soft reflection; lamp specular dots turned off (they read as stickers on the window).
        foreach (var g in new[] { "Interior_Blockout_Glass", "Passage_Glass" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/" + g + ".mat");
            if (m == null) continue; m.SetFloat("_Smoothness", .6f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");   // no hard round lamp highlights on the glass m.SetFloat("_EnvironmentReflections", 1f); EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("MATDETAIL applied " + done + "/" + specs.Length);
    }

    public static void Batch() { Apply(); EditorApplication.Exit(0); }
}

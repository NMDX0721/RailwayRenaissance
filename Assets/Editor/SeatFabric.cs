using System.IO;
using UnityEditor;
using UnityEngine;

// Cab seat velour: a procedurally generated woven normal map (fine plain weave with pile fuzz) assigned to the seat fabric materials.
// The seat model is box-UV projected at 0.14 m per tile, so one 256 px tile carries 16 threads of ~9 mm.
public static class SeatFabric
{
    const string Path = "Assets/Art/Materials/Detail/detail_cabseat_velour_n.png";
    const int N = 256;

    static float Hash(int x, int y, int seed) { unchecked { int h = x * 374761393 + y * 668265263 + seed * 1442695041; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

    static float Height(int x, int y)
    {
        float u = (x + .5f) / N, v = (y + .5f) / N;
        const int t = 16; float fx = u * t - Mathf.Floor(u * t), fy = v * t - Mathf.Floor(v * t); int ix = Mathf.FloorToInt(u * t), iy = Mathf.FloorToInt(v * t);
        bool warp = ((ix + iy) & 1) == 0; float a = Mathf.Sin(fx * Mathf.PI), b = Mathf.Sin(fy * Mathf.PI);
        float weave = warp ? a * .75f + b * .25f : b * .75f + a * .25f;
        float fuzz = Hash(x, y, 7) * .45f + Hash(x / 2, y / 2, 11) * .25f;     // pile fibres
        return weave + fuzz;
    }

    static Texture2D Build()
    {
        Directory.CreateDirectory("Assets/Art/Materials/Detail");
        var h = new float[N * N]; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) h[y * N + x] = Height(x, y);
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float l = h[y * N + (x + N - 1) % N], r = h[y * N + (x + 1) % N], d = h[((y + N - 1) % N) * N + x], u = h[((y + 1) % N) * N + x];
                var n = new Vector3((l - r) * 1.6f, (d - u) * 1.6f, 1f).normalized;
                px[y * N + x] = new Color32((byte)((n.x * .5f + .5f) * 255), (byte)((n.y * .5f + .5f) * 255), (byte)((n.z * .5f + .5f) * 255), 255);
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.SetPixels32(px); tex.Apply();
        File.WriteAllBytes(Path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(Path);
        imp.textureType = TextureImporterType.NormalMap; imp.mipmapEnabled = true; imp.anisoLevel = 16;
        imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Trilinear; imp.maxTextureSize = 512; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
    }

    // Called from CabUpgrade.Materials(): adds the weave normal map and matte fabric smoothness to a seat fabric material.
    public static Material Setup(Material m, float bump, float smooth)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Path); if (tex == null) tex = Build();
        m.SetTexture("_BumpMap", tex); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 1f);
        EditorUtility.SetDirty(m); return m;
    }
}

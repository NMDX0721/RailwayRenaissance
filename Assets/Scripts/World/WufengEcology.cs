using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 地表与植被共用的生态分布。大尺度（每 8 米一格）三个量分开控制：覆盖（有没有植物）、湿度（决定长什么：
    /// 湿处茂草，干处耐旱短草）、冲刷裸露（只有重度冲刷、薄土和岩石露头才基本无植被）。
    /// 栽种读数组，地形着色器读同一份贴图。小尺度（0.25 米一格，随视点滚动）：草丛根部、树石接触阴影、腐殖落叶，
    /// 由实际栽下的位置盖印。
    /// </summary>
    public static class WufengEcology
    {
        public struct Site { public float cover, moist, worn; }

        const float Step = 8f;
        static Vector3[] values;                 // x 覆盖 y 湿度 z 冲刷
        static int width, height;
        static Vector2 origin;
        static Texture2D map;

        public static bool Ready => values != null;

        public static void Build(IReadOnlyList<CorridorTerrainStreamer.TileEntry> tiles)
        {
            Clear();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var tile in tiles)
            {
                if (tile.terrain == null) continue;
                var p = tile.terrain.transform.position;
                var size = tile.terrain.terrainData.size;
                min = Vector2.Min(min, new Vector2(p.x, p.z));
                max = Vector2.Max(max, new Vector2(p.x + size.x, p.z + size.z));
            }
            if (min.x >= max.x) return;
            origin = min;
            width = Mathf.Min(2048, Mathf.CeilToInt((max.x - min.x) / Step));
            height = Mathf.Min(2048, Mathf.CeilToInt((max.y - min.y) / Step));

            var ground = new float[width * height];
            var steep = new float[width * height];
            foreach (var tile in tiles)
            {
                var t = tile.terrain;
                if (t == null) continue;
                var data = t.terrainData;
                var p = t.transform.position;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - min.x) / Step)), x1 = Mathf.Min(width, Mathf.CeilToInt((p.x + data.size.x - min.x) / Step));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((p.z - min.y) / Step)), z1 = Mathf.Min(height, Mathf.CeilToInt((p.z + data.size.z - min.y) / Step));
                for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                {
                    float u = Mathf.Clamp01((min.x + (x + 0.5f) * Step - p.x) / data.size.x), v = Mathf.Clamp01((min.y + (z + 0.5f) * Step - p.z) / data.size.z);
                    ground[z * width + x] = data.GetInterpolatedHeight(u, v) + p.y;
                    steep[z * width + x] = data.GetSteepness(u, v);
                }
            }

            // 汇水：从高到低，每格把自己的水交给最低的邻格
            var order = new int[ground.Length];
            var keys = new float[ground.Length];
            var water = new float[ground.Length];
            for (int i = 0; i < order.Length; i++) { order[i] = i; keys[i] = -ground[i]; water[i] = 1f; }
            System.Array.Sort(keys, order);
            foreach (int i in order)
            {
                int x = i % width, z = i / width, to = -1;
                float drop = 0f;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= height) continue;
                    float d = (ground[i] - ground[nz * width + nx]) / (dx != 0 && dz != 0 ? 1.414f : 1f);
                    if (d > drop) { drop = d; to = nz * width + nx; }
                }
                if (to >= 0) water[to] += water[i];
            }

            float At(int x, int z) => ground[Mathf.Clamp(z, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];
            float Hollow(int x, int z, int r) => (At(x - r, z) + At(x + r, z) + At(x, z - r) + At(x, z + r)) * 0.25f - At(x, z);

            values = new Vector3[ground.Length];
            var pixels = new Color32[ground.Length];
            for (int z = 0; z < height; z++)
            for (int x = 0; x < width; x++)
            {
                int i = z * width + x;
                float wx = min.x + (x + 0.5f) * Step, wz = min.y + (z + 0.5f) * Step;
                float flow = Mathf.Clamp01(Mathf.Log(water[i], 2f) / 8f);
                float hollow = Hollow(x, z, 1) * 0.55f + Hollow(x, z, 4) * 0.12f;
                float moist = Mathf.Clamp01(0.42f + Mathf.Clamp(hollow, -0.35f, 0.35f) + (flow - 0.25f) * 0.55f
                    + (Mathf.PerlinNoise(wx / 140f + 7.3f, wz / 140f + 19.1f) - 0.5f) * 0.7f - Mathf.InverseLerp(12f, 40f, steep[i]) * 0.18f);
                float patch = Mathf.PerlinNoise(wx / 88f + 103.7f, wz / 88f + 51.3f) * 0.62f + Mathf.PerlinNoise(wx / 31f + 11.9f, wz / 31f + 87.7f) * 0.38f;
                float worn = Mathf.Clamp01(Mathf.InverseLerp(20f, 43f, steep[i]) * (0.50f + flow * 0.7f - Mathf.Min(0f, hollow)) + Mathf.Max(0f, flow - 0.60f) * 0.8f);
                // 干和陡本身不等于裸土：湿度对覆盖只有很小影响，只有很陡或冲刷重的地方才秃
                float cover = Mathf.Clamp01(0.82f + (patch - 0.48f) * 1.5f + (moist - 0.45f) * 0.18f
                    - Mathf.InverseLerp(33f, 52f, steep[i]) * 0.25f - Mathf.Max(0f, worn - 0.55f) * 0.6f);
                values[i] = new Vector3(cover, moist, worn);
                pixels[i] = new Color(cover, moist, worn, 1f);
            }

            map = new Texture2D(width, height, TextureFormat.RGBA32, false, true) { name = "Wufeng_Ecology", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            map.SetPixels32(pixels);
            map.Apply(false, true);
            Shader.SetGlobalTexture("_WufengEcoMap", map);
            Shader.SetGlobalVector("_WufengEcoRect", new Vector4(min.x, min.y, 1f / (width * Step), 1f / (height * Step)));
            Shader.SetGlobalFloat("_WufengEcoOn", 1f);
            Contact.Create();
            Debug.Log($"WUFENG_ECOLOGY cells={width}x{height} ms={clock.ElapsedMilliseconds}");
        }

        public static void Clear()
        {
            values = null;
            Shader.SetGlobalFloat("_WufengEcoOn", 0f);
            if (map != null) Object.Destroy(map);
            map = null;
            Contact.Destroy();
        }

        public static Site At(float x, float z)
        {
            if (values == null) return new Site { cover = 0.5f, moist = 0.5f };
            float gx = Mathf.Clamp((x - origin.x) / Step - 0.5f, 0f, width - 1.001f), gz = Mathf.Clamp((z - origin.y) / Step - 0.5f, 0f, height - 1.001f);
            int ix = (int)gx, iz = (int)gz, i = iz * width + ix;
            var v = Vector3.Lerp(Vector3.Lerp(values[i], values[i + 1], gx - ix), Vector3.Lerp(values[i + width], values[i + width + 1], gx - ix), gz - iz);
            return new Site { cover = v.x, moist = v.y, worn = v.z };
        }

        /// <summary>视点周围的接触贴图：256 米见方、按世界坐标循环寻址，每个 8 米栽种格写自己那一块。</summary>
        public static class Contact
        {
            public const float Cell = 8f;
            const float Texel = 0.25f;
            const int Size = 1024, Block = 32;       // Block = Cell / Texel
            static Texture2D sheet, stamp;
            static readonly Color32[] block = new Color32[Block * Block];
            static float x0, z0;

            internal static void Create()
            {
                sheet = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true) { name = "Wufeng_Contact", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                sheet.SetPixels32(new Color32[Size * Size]);
                sheet.Apply(false, false);
                stamp = new Texture2D(Block, Block, TextureFormat.RGBA32, false, true) { name = "Wufeng_Contact_Block" };
                Shader.SetGlobalTexture("_WufengContactMap", sheet);
                Shader.SetGlobalFloat("_WufengContactScale", 1f / (Size * Texel));
            }

            internal static void Destroy()
            {
                if (sheet != null) Object.Destroy(sheet);
                if (stamp != null) Object.Destroy(stamp);
                sheet = stamp = null;
            }

            public static void Begin(Vector2Int cell)
            {
                x0 = cell.x * Cell;
                z0 = cell.y * Cell;
                System.Array.Clear(block, 0, block.Length);
            }

            /// <summary>在 (x, z) 盖一个软圆：collar 草根、shade 接触阴影、humus 腐殖。超出本格的部分略去。</summary>
            public static void Dab(float x, float z, float radius, float collar, float shade, float humus)
            {
                int ax = Mathf.Max(0, Mathf.FloorToInt((x - radius - x0) / Texel)), bx = Mathf.Min(Block - 1, Mathf.FloorToInt((x + radius - x0) / Texel));
                int az = Mathf.Max(0, Mathf.FloorToInt((z - radius - z0) / Texel)), bz = Mathf.Min(Block - 1, Mathf.FloorToInt((z + radius - z0) / Texel));
                for (int j = az; j <= bz; j++)
                for (int i = ax; i <= bx; i++)
                {
                    float dx = x0 + (i + 0.5f) * Texel - x, dz = z0 + (j + 0.5f) * Texel - z;
                    float q = 1f - Mathf.Sqrt(dx * dx + dz * dz) / radius;
                    if (q <= 0f) continue;
                    float k = Mathf.SmoothStep(0f, 1f, q * 1.7f) * 255f;
                    ref var c = ref block[j * Block + i];
                    c.r = (byte)Mathf.Max(c.r, k * collar);
                    c.g = (byte)Mathf.Max(c.g, k * shade);
                    c.b = (byte)Mathf.Max(c.b, k * humus);
                }
            }

            public static void End(Vector2Int cell)
            {
                if (sheet == null) return;
                stamp.SetPixels32(block);
                stamp.Apply(false, false);
                int blocks = Size / Block;
                int dx = ((cell.x % blocks) + blocks) % blocks * Block, dz = ((cell.y % blocks) + blocks) % blocks * Block;
                Graphics.CopyTexture(stamp, 0, 0, 0, 0, Block, Block, sheet, 0, 0, dx, dz);
            }
        }
    }
}

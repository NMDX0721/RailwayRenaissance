using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 场景占位图与地形起伏，植被和地上物都按它避让（不穿模）：
    /// 轨道、道路、站台、房屋、挡墙等记入 1 米格；离这些足够远的地面在运行时复制出的地形数据上做高低起伏
    /// （工程里的 TerrainData 文件不改，碰撞体一起换）。
    /// </summary>
    public static class WufengSite
    {
        static readonly HashSet<Vector2Int> solid = new();
        static readonly HashSet<Vector2Int> trunks = new();
        static readonly HashSet<Vector2Int> tea = new();          // 茶垄石埂：别的东西避开，茶丛本身可以压上去
        static HashSet<Vector2Int> marking;
        static CorridorTerrainStreamer streamer;
        static readonly List<TerrainData> clones = new();

        public static int SolidCells => solid.Count;
        public static float LargestLift { get; private set; }

        /// <summary>旧版棱角岩石与旧灌木、茶丛：开新画面时由圆润模型替换。</summary>
        public static bool IsOldRock(string name)
            => name.StartsWith("Outcrop_", System.StringComparison.Ordinal)
               || name.StartsWith("K2100_RockOutcrop_", System.StringComparison.Ordinal)
               || name.StartsWith("K5200_CreekBoulder_", System.StringComparison.Ordinal)
               || name.StartsWith("K3500_GullyStone_", System.StringComparison.Ordinal)
               || name.StartsWith("CheckStone_", System.StringComparison.Ordinal);       // 冲沟口三块剧情石（原是压扁的基本球体）

        public static bool IsOldPlant(Renderer r)
        {
            // 合批物体名 = 组名_材质名；茶垄只收叶子，石埂保留
            string n = r.name;
            return n.StartsWith("Forest_Shrubs", System.StringComparison.Ordinal)
                   || n.StartsWith("Wildflower", System.StringComparison.Ordinal)
                   || n.StartsWith("Tea_Terraces_Combined", System.StringComparison.Ordinal) && n.Contains("Tea_Foliage");
        }

        /// <summary>从平板启动 3D 线路时置位：初始化分到多帧里做并上报进度，窗口不会整段无响应。</summary>
        public static bool Gentle;
        /// <summary>分帧准备还没做完。</summary>
        public static bool Building { get; private set; }
        public static void MarkBuilding() => Building = true;     // 场景一加载完就置位，免得启动器在第一帧之前误以为已做完

        public static void Prepare(Scene scene)
        {
            var steps = Steps(scene, false);
            while (steps.MoveNext()) { }
        }

        // 同一套步骤：slice 为真时每步之间让出一帧，栅格化放到后台线程并上报进度（占整条进度的 30%~80%）
        public static IEnumerator Steps(Scene scene, bool slice)
        {
            Building = true;
            try
            {
                solid.Clear();
                trunks.Clear();
                tea.Clear();
                marking = solid;
                clones.Clear();
                pieces.Clear();
                puddles.Clear();
                LargestLift = 0f;
                streamer = null;
                foreach (var root in scene.GetRootGameObjects())
                    if (streamer == null) streamer = root.GetComponentInChildren<CorridorTerrainStreamer>(true);
                if (streamer == null) yield break;

                StageLoad.Set(.30f, "铺设轨道占位");
                WufengStationStreet.Install(scene);
#if UNITY_EDITOR
                VillageDraft.WufengVillageRoute.Install(scene);
#endif
                MarkTrack();
                if (slice) yield return null;
                StageLoad.Set(.33f, "记录建筑与地物");
                var moving = new List<Transform>();
                foreach (var root in scene.GetRootGameObjects())
                    MarkStructures(root.transform, moving);
                if (slice) yield return null;
                ReadGrounds();
                if (slice)
                {
                    var task = Task.Run(MarkPieces);
                    while (!task.IsCompleted) { StageLoad.Part(.38f, .62f, marked / (float)Mathf.Max(1, markTotal)); yield return null; }
                    if (task.IsFaulted) throw task.Exception;
                }
                else MarkPieces();
                StageLoad.Set(.62f, "整理地形起伏");
                if (WufengAnimeInterior.On)
                {
                    var raise = Raise(moving, slice);
                    while (raise.MoveNext()) yield return null;
                }
                StageLoad.Set(.74f, "布置水洼");
                foreach (var root in scene.GetRootGameObjects())
                    if (root.TryGetComponent<WufengStationStreet>(out var street)) street.Grade(streamer);
                Pour();
                if (slice) yield return null;
                StageLoad.Set(.77f, "分布生态");
                WufengEcology.Build(streamer.Tiles);              // 起伏之后的地形：栽种与地表材质共用
                StageLoad.Set(.80f);
            }
            finally { Building = false; }
        }

        public static Terrain TileAt(float x, float z)
        {
            if (streamer == null) return null;
            foreach (var tile in streamer.Tiles)
            {
                var t = tile.terrain;
                if (t == null) continue;
                var p = t.transform.position;
                var size = t.terrainData.size;
                if (x >= p.x && x <= p.x + size.x && z >= p.z && z <= p.z + size.z) return t;
            }
            return null;
        }

        static float Ground(Vector3 at)
        {
            var t = TileAt(at.x, at.z);
            return t == null ? at.y : t.SampleHeight(at) + t.transform.position.y;
        }

        static Vector2Int Key(float x, float z) => new(Mathf.FloorToInt(x), Mathf.FloorToInt(z));

        /// <summary>该点 radius 米内没有任何建筑、轨道、道路；树干另按 0.6 米避开。</summary>
        public static bool Clear(float x, float z, float radius, bool overTea = false)
        {
            int r = Mathf.CeilToInt(radius);
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                var key = Key(x + dx, z + dz);
                float cx = Mathf.Clamp(x, key.x, key.x + 1f) - x, cz = Mathf.Clamp(z, key.y, key.y + 1f) - z;
                float d = cx * cx + cz * cz;
                if (d <= radius * radius && (solid.Contains(key) || !overTea && tea.Contains(key))) return false;
                if (d <= 0.36f && trunks.Contains(key)) return false;
            }
            return true;
        }

        static void Mark(Vector3 at, float radius)
        {
            int r = Mathf.CeilToInt(radius);
            for (int z = -r; z <= r; z++)
            for (int x = -r; x <= r; x++)
            {
                var key = Key(at.x + x, at.z + z);
                float dx = key.x + 0.5f - at.x, dz = key.y + 0.5f - at.z;
                if (dx * dx + dz * dz <= radius * radius + 0.5f) solid.Add(key);
            }
        }

        static void MarkTrack()
        {
            var alignment = Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null) return;
            for (double s = -120.0; s <= 8200.0; s += 0.8) Mark(alignment.SampleAt(s).Position, 3.5f);
            foreach (var siding in alignment.Sidings)
                for (double s = siding.startS; s <= siding.endS; s += 0.8) Mark(alignment.SampleSidingAt(siding, s).Position, 3.0f);
        }

        static void MarkStructures(Transform node, List<Transform> moving)
        {
            string name = node.name;
            if (IsOldRock(name)) return;                       // 要换掉的旧石头不占位
            if (name == "Meshy_LushTree_Forest" || name == "Meshy_Broadleaf_Forest")
            {
                foreach (Transform tree in node) { trunks.Add(Key(tree.position.x, tree.position.z)); moving.Add(tree); }
                return;
            }
            var renderer = node.GetComponent<MeshRenderer>();
            var filter = node.GetComponent<MeshFilter>();
            if (renderer != null && filter != null && filter.sharedMesh != null && renderer.enabled
                && !IsOldPlant(renderer) && name != "Meadow_Grass_Tufts")
            {
                marking = name.StartsWith("Tea_Terraces_Combined", System.StringComparison.Ordinal) ? tea : solid;
                MarkMesh(renderer.bounds, filter.sharedMesh, node.localToWorldMatrix);
                marking = solid;
            }
            foreach (Transform child in node) MarkStructures(child, moving);
        }

        // 只记贴近地面的部分：架空电线、屋顶不占地。
        // 栅格化是纯计算，量很大（几百万个取样点），所以网格与地形高度在主线程读出来，分给各核心并行记格。
        sealed class Piece
        {
            public Vector3[] v; public int[] tris; public int from, to;      // 一段三角形；tris 为空时记顶点
            public Matrix4x4 toWorld; public Bounds box; public Vector3Int steps; public bool intoTea;
        }
        static readonly List<Piece> pieces = new();
        static (Vector3 at, Vector3 size, int res, float[,] h)[] grounds;
        const int Chunk = 1500;

        static void MarkMesh(Bounds b, Mesh mesh, Matrix4x4 toWorld)
        {
            bool intoTea = marking == tea;
            if (mesh.isReadable && Mathf.Max(b.size.x, b.size.z) > 6f)
            {
                var v = mesh.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = toWorld.MultiplyPoint3x4(v[i]);
                var tris = mesh.triangles;
                bool dense = tris.Length > 600000;
                int count = dense ? v.Length : tris.Length / 3;
                for (int from = 0; from < count; from += Chunk)
                    pieces.Add(new Piece { v = v, tris = dense ? null : tris, from = from, to = Mathf.Min(from + Chunk, count), intoTea = intoTea });
                return;
            }
            if (Mathf.Max(b.size.x, b.size.z) > 60f || b.min.y - Ground(b.center) > 3f) return;
            // 其余按模型自身朝向的包围盒表面记，斜放的墙段不再按外接大方框占地
            var box = mesh.bounds;
            var steps = new Vector3Int(Steps(toWorld, Vector3.right * box.size.x), Steps(toWorld, Vector3.up * box.size.y), Steps(toWorld, Vector3.forward * box.size.z));
            pieces.Add(new Piece { box = box, toWorld = toWorld, steps = steps, intoTea = intoTea });
        }

        static int Steps(Matrix4x4 m, Vector3 edge) => Mathf.Clamp(Mathf.CeilToInt(m.MultiplyVector(edge).magnitude / 0.7f), 1, 90);

        // 地形高度的线程安全读法（高度图双线性插值）
        static bool NearGroundAny(Vector3 p)
        {
            foreach (var (at, size, res, h) in grounds)
            {
                if (p.x < at.x || p.x > at.x + size.x || p.z < at.z || p.z > at.z + size.z) continue;
                float fx = (p.x - at.x) / size.x * (res - 1), fz = (p.z - at.z) / size.z * (res - 1);
                int x = Math.Min((int)fx, res - 2), z = Math.Min((int)fz, res - 2); fx -= x; fz -= z;
                float low = h[z, x] + (h[z, x + 1] - h[z, x]) * fx, high = h[z + 1, x] + (h[z + 1, x + 1] - h[z + 1, x]) * fx;
                float g = at.y + (low + (high - low) * fz) * size.y;
                return p.y - g < 3f && p.y - g > -0.25f;          // 埋在土里的基础不占地面
            }
            return true;
        }

        // 已记过的格子不用再看地面
        static void MarkPoint(HashSet<Vector2Int> into, Vector3 p)
        {
            var key = Key(p.x, p.z);
            if (!into.Contains(key) && NearGroundAny(p)) into.Add(key);
        }

        static void Walk(Piece piece, HashSet<Vector2Int> into)
        {
            var v = piece.v;
            if (v != null && piece.tris == null) { for (int i = piece.from; i < piece.to; i++) MarkPoint(into, v[i]); return; }
            if (v != null)
            {
                var tris = piece.tris;
                for (int i = piece.from * 3; i < piece.to * 3; i += 3)
                {
                    Vector3 a = v[tris[i]], bb = v[tris[i + 1]], c = v[tris[i + 2]];
                    float longest = Mathf.Max((bb - a).magnitude, (c - a).magnitude, (c - bb).magnitude);
                    int n = Mathf.Clamp(Mathf.CeilToInt(longest / 0.8f), 1, 40);
                    for (int u = 0; u <= n; u++)
                    for (int w = 0; w <= n - u; w++)
                        MarkPoint(into, a + (bb - a) * (u / (float)n) + (c - a) * (w / (float)n));
                }
                return;
            }
            var box = piece.box; var steps = piece.steps;
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3, w = (axis + 2) % 3;
                for (int side = 0; side <= 1; side++)
                for (int i = 0; i <= steps[u]; i++)
                for (int j = 0; j <= steps[w]; j++)
                {
                    var f = Vector3.zero;
                    f[axis] = side;
                    f[u] = i / (float)steps[u];
                    f[w] = j / (float)steps[w];
                    MarkPoint(into, piece.toWorld.MultiplyPoint3x4(box.min + Vector3.Scale(box.size, f)));
                }
            }
        }

        static int marked, markTotal;

        static void ReadGrounds()
        {
            var read = new List<(Vector3, Vector3, int, float[,])>();
            foreach (var tile in streamer.Tiles)
            {
                var t = tile.terrain;
                if (t == null) continue;
                var data = t.terrainData; int res = data.heightmapResolution;
                read.Add((t.transform.position, data.size, res, data.GetHeights(0, 0, res, res)));
            }
            grounds = read.ToArray();
        }

        // 纯计算部分：不碰 Unity 对象，可以放在后台线程
        static void MarkPieces()
        {
            marked = 0; markTotal = pieces.Count;
            var gate = new object();
            Parallel.ForEach(Partitioner.Create(0, pieces.Count, 1),
                () => (solid: new HashSet<Vector2Int>(), tea: new HashSet<Vector2Int>()),
                (range, _, mine) =>
                {
                    for (int i = range.Item1; i < range.Item2; i++) { Walk(pieces[i], pieces[i].intoTea ? mine.tea : mine.solid); System.Threading.Interlocked.Increment(ref marked); }
                    return mine;
                },
                mine => { lock (gate) { solid.UnionWith(mine.solid); tea.UnionWith(mine.tea); } });
            pieces.Clear();
            grounds = null;
        }

        // ---------------------------------------------------------------- 水洼：只放在够平、够空的地方
        static readonly List<Vector4> puddles = new();            // x、z、半径、种子
        static readonly Vector4[] shown = new Vector4[24];
        static readonly List<Vector4> close = new();
        public static int PuddleCount => puddles.Count;

        static void Pour()
        {
            var alignment = Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null) return;
            var random = new System.Random(20261204);
            float Next() => (float)random.NextDouble();
            for (double s = 0.0; s <= 8150.0; s += 3.0)
            {
                var here = alignment.SampleAt(s);
                float lat = (Next() < 0.5f ? -1f : 1f) * Mathf.Lerp(4f, 24f, Next()), radius = Mathf.Lerp(0.6f, 1.9f, Next() * Next());
                var at = here.Position + here.Right * lat;
                var terrain = TileAt(at.x, at.z);
                if (terrain == null || !Clear(at.x, at.z, radius + 0.3f)) continue;
                float y = terrain.SampleHeight(at) + terrain.transform.position.y, off = 0f;
                for (int k = 0; k < 6; k++)
                {
                    var rim = at + Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * radius;
                    off = Mathf.Max(off, Mathf.Abs(terrain.SampleHeight(rim) + terrain.transform.position.y - y));
                }
                if (off > 0.07f + 0.07f * radius || WufengGrassField.Covered(at.x, y, at.z)) continue;
                bool apart = true;
                foreach (var o in puddles)
                    if ((new Vector2(o.x - at.x, o.y - at.z)).sqrMagnitude < 36f) { apart = false; break; }
                if (apart) puddles.Add(new Vector4(at.x, at.z, radius, Next() * 50f));
            }
        }

        /// <summary>该点在水里（含水边 margin 米）。</summary>
        public static bool Wet(float x, float z, float margin)
        {
            if (!WufengAnimeInterior.On) return false;
            foreach (var p in puddles)
            {
                float dx = p.x - x, dz = p.y - z, r = p.z + margin;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        /// <summary>把视点附近的水洼交给地形着色器（若实时浅水物理已启用，则由其接管）。</summary>
        public static void ShowPuddles(Vector3 eye)
        {
            if (CorridorSurfaceWaterSim.Current != null && CorridorSurfaceWaterSim.Current.isActiveAndEnabled)
            {
                Shader.SetGlobalFloat("_WufengPuddleCount", 0f);
                return;
            }
            close.Clear();
            foreach (var p in puddles)
                if (Mathf.Abs(p.x - eye.x) < 90f && Mathf.Abs(p.y - eye.z) < 90f) close.Add(p);
            close.Sort((a, b) => new Vector2(a.x - eye.x, a.y - eye.z).sqrMagnitude.CompareTo(new Vector2(b.x - eye.x, b.y - eye.z).sqrMagnitude));
            for (int i = 0; i < shown.Length; i++) shown[i] = i < close.Count ? close[i] : Vector4.zero;
            Shader.SetGlobalVectorArray("_WufengPuddles", shown);
            Shader.SetGlobalFloat("_WufengPuddleCount", Mathf.Min(close.Count, shown.Length));
        }

        /// <summary>离占位处的距离决定起伏幅度：4 米内不动，11 米外全幅。</summary>
        static IEnumerator Raise(List<Transform> moving, bool slice)
        {
            const float Coarse = 4f;
            const int Reach = 3;
            var near = new Dictionary<Vector2Int, float>();
            var seen = new HashSet<Vector2Int>();
            var all = new HashSet<Vector2Int>(solid);
            all.UnionWith(tea);
            foreach (var cell in all)
            {
                var c = new Vector2Int(Mathf.FloorToInt(cell.x / Coarse), Mathf.FloorToInt(cell.y / Coarse));
                if (!seen.Add(c)) continue;
                for (int z = -Reach; z <= Reach; z++)
                for (int x = -Reach; x <= Reach; x++)
                {
                    var key = new Vector2Int(c.x + x, c.y + z);
                    float d = Mathf.Sqrt(x * x + z * z) * Coarse;
                    if (!near.TryGetValue(key, out float was) || d < was) near[key] = d;
                }
            }

            float Fade(float x, float z)
            {
                // 双线性取距离，避免台阶
                float gx = x / Coarse - 0.5f, gz = z / Coarse - 0.5f;
                int ix = Mathf.FloorToInt(gx), iz = Mathf.FloorToInt(gz);
                float At(int a, int c) => near.TryGetValue(new Vector2Int(a, c), out float d) ? d : (Reach + 1) * Coarse;
                float d0 = Mathf.Lerp(At(ix, iz), At(ix + 1, iz), gx - ix), d1 = Mathf.Lerp(At(ix, iz + 1), At(ix + 1, iz + 1), gx - ix);
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 12f, Mathf.Lerp(d0, d1, gz - iz)));
            }

            float Lift(float x, float z)
            {
                float fade = Fade(x, z);
                if (fade <= 0f) return 0f;
                float broad = Mathf.PerlinNoise(x / 19f + 311.7f, z / 19f + 127.3f) - 0.48f;
                float small = Mathf.PerlinNoise(x / 8.3f + 57.1f, z / 8.3f + 733.9f) - 0.48f;
                float ridge = 0.5f - Mathf.Abs(Mathf.PerlinNoise(x / 12.5f + 9.9f, z / 12.5f + 44.4f) - 0.5f) * 2f;
                return (broad * 2.0f + small * 0.8f + Mathf.Max(0f, ridge) * 0.35f) * fade;
            }

            if (slice) yield return null;
            foreach (var tile in streamer.Tiles)
            {
                var terrain = tile.terrain;
                if (terrain == null) continue;
                if (slice) yield return null;
                var data = Object.Instantiate(terrain.terrainData);
                data.name = terrain.terrainData.name + " (uneven)";
                var origin = terrain.transform.position;
                int res = data.heightmapResolution;
                var heights = data.GetHeights(0, 0, res, res);
                for (int z = 0; z < res; z++)
                {
                    float wz = origin.z + z * data.size.z / (res - 1);
                    for (int x = 0; x < res; x++)
                    {
                        float lift = Lift(origin.x + x * data.size.x / (res - 1), wz);
                        if (lift == 0f) continue;
                        heights[z, x] = Mathf.Clamp01(heights[z, x] + lift / data.size.y);
                        LargestLift = Mathf.Max(LargestLift, Mathf.Abs(lift));
                    }
                }
                data.SetHeights(0, 0, heights);
                clones.Add(data);
                terrain.terrainData = data;
                var collider = terrain.GetComponent<TerrainCollider>();
                if (collider != null) collider.terrainData = data;
            }

            foreach (var tree in moving)
                tree.position += Vector3.up * Lift(tree.position.x, tree.position.z);
        }
    }
}

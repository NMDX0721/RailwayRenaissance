using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 镜头周围的实体地面植被：泥土地面上按群落成片栽种建好的模型（长草、短草、耐旱草、阔叶杂草、抽穗草、野花：
    /// Resources/Vegetation/WF_Grass_Kit，build_wufeng_grass.py；碎石、土块、落叶仍用 WF_Veg_Kit），实例化绘制、随风摆动。
    /// 只长在草地与坡土地层上，避开轨道、土路，以及站台、房屋等非地形碰撞体。不改 TerrainData。
    /// 场景载入后自动挂到地形管理对象上。
    /// </summary>
    public sealed class WufengGrassField : MonoBehaviour
    {
        const string MaterialPath = "Shaders/AnimeGrass", KitPath = "Vegetation/WF_Veg_Kit";
        const string MeadowPath = "Shaders/AnimeMeadow", GrassKitPath = "Vegetation/WF_Grass_Kit";
        const float Cell = 8f, Spacing = 0.32f, NearRange = 8f, MidRange = 22f, FarRange = 80f, KeepRange = 110f;
        const int FarEvery = 3, Lods = 3;

        enum Kind { Tussock, Mat, Broadleaf, Clover, Seedhead, Straw, Daisy, Pebbles, Clods, Fallen }

        sealed class Model                       // 一种模型的一个变体
        {
            public readonly Mesh[] mesh = new Mesh[Lods];
            public string key;                   // 种类_变体，评审换网格用
            public Matrix4x4 node = Matrix4x4.identity;
            public MaterialPropertyBlock stone;  // 非空：石子，按旧模型走岩石材质
            public bool meadow;                  // 草本套件的模型，用草甸材质
        }

        const int BatchMax = 1023;
        sealed class Pool                        // 一种（模型，细节层级）这一帧要画的全部矩阵
        {
            public Matrix4x4[] data = new Matrix4x4[256];
            public int count;
            public void Add(Matrix4x4[] more)
            {
                if (count + more.Length > data.Length) System.Array.Resize(ref data, Mathf.NextPowerOfTwo(count + more.Length));
                System.Array.Copy(more, 0, data, count, more.Length);
                count += more.Length;
            }
        }
        Pool[] pools;
        readonly Plane[] planes = new Plane[6];

        sealed class Patch
        {
            public Bounds bounds;
            public Sub[] subs;                   // 一格再分四块，细节层级按每一块的距离定，不按整格
        }

        sealed class Sub
        {
            public Bounds bounds;
            public Matrix4x4[][] all, far;       // 按模型序号
            public int[] used;                   // 有实例的模型序号
        }

        readonly List<Model> models = new();
        readonly List<int>[] byKind = new List<int>[10];
        readonly List<(Terrain terrain, float distance)> oldDetails = new();     // 旧版地形细节草，开新植被时收起
        readonly Dictionary<Vector2Int, Patch> patches = new();
        WufengGroundScatter litter;
        readonly List<Vector2Int> wanted = new(), stale = new();
        Material material, rock, meadow;              // 小石子用岩石统一材质，草本用草甸材质
        CorridorTerrainStreamer streamer;
        Vector3 filledAt = new(float.MaxValue, 0f, 0f);
        int filledFrame = -1;
        readonly List<Renderer> oldTufts = new();     // 旧版大叶草丛批次：太粗，开新草时收起
        bool tuftsHidden;

        // 评审用：上一次绘制的批次数与提交耗时；可关掉受阴影来单独量阴影开销
        public int DrawCalls { get; private set; }
        public double SubmitMs { get; private set; }
        public bool ReceiveShadows { get; set; } = true;
        public static int ForceLod = -1;          // 评审用：>=0 时所有块都按这一级画

        public int Cells => patches.Count;
        public int Clumps { get; private set; }
        public int Models => models.Count;
        public int OldTufts => oldTufts.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (WufengSite.Gentle)
            {
                // from the tablet: the same steps over several frames, with a bar on screen
                var host = new GameObject("WufengSiteBuilder");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
                host.AddComponent<SiteBuilder>().Begin(scene);
                return;
            }
            WufengSite.Prepare(scene);                       // 占位图与地形起伏：先于所有栽种
            Plant(scene);
        }

        static void Plant(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var s in root.GetComponentsInChildren<CorridorTerrainStreamer>(true))
                {
                    if (s.GetComponent<WufengGroundScatter>() == null) s.gameObject.AddComponent<WufengGroundScatter>();
                    if (s.GetComponent<WufengGrassField>() == null) s.gameObject.AddComponent<WufengGrassField>();
                }
        }

        sealed class SiteBuilder : MonoBehaviour
        {
            public void Begin(Scene scene) { WufengSite.MarkBuilding(); StartCoroutine(Run(scene)); }
            System.Collections.IEnumerator Run(Scene scene)
            {
                yield return null;                           // the card is drawn once before the work starts
                var steps = WufengSite.Steps(scene, true);
                while (steps.MoveNext()) yield return null;
                if (scene.isLoaded) Plant(scene);
                Destroy(gameObject);
            }
        }

        void OnEnable()
        {
            streamer = GetComponent<CorridorTerrainStreamer>();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        void Start()
        {
            material = Resources.Load<Material>(MaterialPath);
            rock = Resources.Load<Material>("Shaders/AnimeRock");
            meadow = Resources.Load<Material>(MeadowPath);
            if (material == null || material.shader == null || !material.shader.isSupported) { enabled = false; return; }
            if (!LoadKit()) { enabled = false; return; }
            foreach (var tile in streamer.Tiles)
                if (tile.terrain != null) oldDetails.Add((tile.terrain, tile.terrain.detailObjectDistance));
            litter = GetComponent<WufengGroundScatter>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Meadow_Grass_Tufts" && r.enabled) oldTufts.Add(r);
            ShowOld(false);
        }

        bool LoadKit()
        {
            var kit = Resources.Load<GameObject>(KitPath);
            if (kit == null) return false;
            for (int k = 0; k < byKind.Length; k++) byKind[k] = new List<int>();
            var found = new SortedDictionary<string, Model>(System.StringComparer.Ordinal);
            var filters = new List<MeshFilter>(kit.GetComponentsInChildren<MeshFilter>(true));
            var grasses = Resources.Load<GameObject>(GrassKitPath);
            var grassNames = new HashSet<MeshFilter>();
            if (grasses != null && meadow != null && meadow.shader != null && meadow.shader.isSupported)
            {
                var fresh = grasses.GetComponentsInChildren<MeshFilter>(true);
                var replaced = new HashSet<string>();
                foreach (var f in fresh) replaced.Add(f.name.Split('_')[1]);
                filters.RemoveAll(f => f.name.Split('_').Length == 4 && replaced.Contains(f.name.Split('_')[1]));
                filters.AddRange(fresh);
                grassNames.UnionWith(fresh);
            }
            foreach (var filter in filters)
            {
                var part = filter.name.Split('_');               // VEG_kind_variant_Ln
                if (part.Length != 4 || filter.sharedMesh == null) continue;
                if (!System.Enum.TryParse(part[1], true, out Kind _)) continue;      // 石块、土包等归 WufengGroundScatter
                string key = part[1] + "_" + part[2];
                if (!found.TryGetValue(key, out var model)) found[key] = model = new Model { key = key };
                int lod = Mathf.Clamp(part[3][1] - '0', 0, Lods - 1);
                model.mesh[lod] = filter.sharedMesh;
                model.meadow = grassNames.Contains(filter);
                if (lod == 0) model.node = filter.transform.localToWorldMatrix;
            }
            foreach (var pair in found)
            {
                if (pair.Value.mesh[0] == null || !System.Enum.TryParse(pair.Key.Split('_')[0], true, out Kind kind)) continue;
                if (kind == Kind.Pebbles)
                {
                    pair.Value.stone = new MaterialPropertyBlock();
                    pair.Value.stone.SetFloat("_Legacy", 0.016f / pair.Value.node.GetColumn(0).magnitude);
                }
                byKind[(int)kind].Add(models.Count);
                models.Add(pair.Value);
            }
            foreach (var list in byKind)
                if (list.Count == 0) return false;
            return true;
        }

        void LateUpdate() => ShowOld(!WufengAnimeInterior.On);

        void ShowOld(bool show)
        {
            if (tuftsHidden == !show) return;
            tuftsHidden = !show;
            foreach (var r in oldTufts)
                if (r != null) r.enabled = show;
            foreach (var (terrain, distance) in oldDetails)
                if (terrain != null) terrain.detailObjectDistance = show ? distance : 0f;
        }

        void OnDestroy() => ShowOld(true);

        void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (global::GameMainUI.OverlayWorldCovered) return;
            if (material == null || models.Count == 0 || cam.cameraType != CameraType.Game || !WufengAnimeInterior.On) return;
            if (cam == Camera.main) { Fill(cam.transform.position); WufengSite.ShowPuddles(cam.transform.position); }

            var eye = cam.transform.position;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            int calls = 0;
            var settings = new RenderParams(material) { camera = cam, receiveShadows = ReceiveShadows, shadowCastingMode = ShadowCastingMode.Off };
            // 先把看得见的小块按（模型，细节层级）收进同一批，再一批一批画：绘制批次从上千降到一两百
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            if (pools == null || pools.Length != models.Count * Lods)
            {
                pools = new Pool[models.Count * Lods];
                for (int i = 0; i < pools.Length; i++) pools[i] = new Pool();
            }
            foreach (var pool in pools) pool.count = 0;
            foreach (var patch in patches.Values)
            {
                if (patch.bounds.SqrDistance(eye) > FarRange * FarRange || !GeometryUtility.TestPlanesAABB(planes, patch.bounds)) continue;
                foreach (var sub in patch.subs)
                {
                    float d = Mathf.Sqrt(sub.bounds.SqrDistance(eye));
                    if (d > FarRange || !GeometryUtility.TestPlanesAABB(planes, sub.bounds)) continue;
                    int lod = ForceLod >= 0 ? ForceLod : d < NearRange ? 0 : d < MidRange ? 1 : 2;
                    foreach (int i in sub.used)
                    {
                        var matrices = lod == 2 ? sub.far[i] : sub.all[i];
                        if (matrices.Length > 0 && models[i].mesh[lod] != null) pools[i * Lods + lod].Add(matrices);
                    }
                }
            }
            settings.worldBounds = new Bounds(eye, Vector3.one * (FarRange * 2f + 8f));
            for (int i = 0; i < models.Count; i++)
            for (int lod = 0; lod < Lods; lod++)
            {
                var pool = pools[i * Lods + lod];
                if (pool.count == 0) continue;
                bool stone = models[i].stone != null && rock != null;
                settings.material = stone ? rock : models[i].meadow ? meadow : material;
                settings.matProps = stone ? models[i].stone : null;
                for (int at = 0; at < pool.count; at += BatchMax)
                {
                    Graphics.RenderMeshInstanced(settings, models[i].mesh[lod], 0, pool.data, Mathf.Min(BatchMax, pool.count - at), at);
                    calls++;
                }
            }
            DrawCalls = calls;
            SubmitMs = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        // 视点跳远（切机位）时一次补齐，平时每帧只补几格
        void Fill(Vector3 eye)
        {
            bool jumped = (eye - filledAt).sqrMagnitude > 16f * 16f;
            if (!jumped && filledFrame == Time.frameCount) return;
            filledFrame = Time.frameCount;
            filledAt = eye;

            wanted.Clear();
            int reach = Mathf.CeilToInt(FarRange / Cell);
            int cx = Mathf.FloorToInt(eye.x / Cell), cz = Mathf.FloorToInt(eye.z / Cell);
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                var key = new Vector2Int(cx + x, cz + z);
                var mid = new Vector2((key.x + 0.5f) * Cell - eye.x, (key.y + 0.5f) * Cell - eye.z);
                if (mid.magnitude < FarRange + Cell && !patches.ContainsKey(key)) wanted.Add(key);
            }
            wanted.Sort((a, b) => Away(a, eye).CompareTo(Away(b, eye)));
            int budget = jumped ? wanted.Count : Mathf.Min(3, wanted.Count);
            for (int i = 0; i < budget; i++) patches[wanted[i]] = Sow(wanted[i]);

            stale.Clear();
            foreach (var key in patches.Keys)
                if (Away(key, eye) > KeepRange * KeepRange) stale.Add(key);
            foreach (var key in stale) patches.Remove(key);
        }

        static float Away(Vector2Int key, Vector3 eye)
        {
            float x = (key.x + 0.5f) * Cell - eye.x, z = (key.y + 0.5f) * Cell - eye.z;
            return x * x + z * z;
        }

        Patch Sow(Vector2Int key)
        {
            var near = new List<Matrix4x4>[models.Count];
            var far = new List<Matrix4x4>[models.Count];
            for (int i = 0; i < models.Count; i++) { near[i] = new List<Matrix4x4>(); far[i] = new List<Matrix4x4>(); }

            float x0 = key.x * Cell, z0 = key.y * Cell;
            float low = float.MaxValue, high = float.MinValue;
            var random = new System.Random(unchecked(key.x * 73856093 ^ key.y * 19349663));
            float Next() => (float)random.NextDouble();
            var covered = new Dictionary<Vector2Int, bool>();
            WufengEcology.Contact.Begin(key);
            if (litter != null) litter.Stamp(key);                      // 树、石、灌木脚下的接触阴影与腐殖

            Terrain terrain = WufengSite.TileAt(x0 + Cell * 0.5f, z0 + Cell * 0.5f);
            if (terrain != null)
            {
                var data = terrain.terrainData;
                var origin = terrain.transform.position;
                int res = data.alphamapResolution;
                int ax = Mathf.Clamp(Mathf.FloorToInt((x0 - origin.x) / data.size.x * res), 0, res - 1);
                int az = Mathf.Clamp(Mathf.FloorToInt((z0 - origin.z) / data.size.z * res), 0, res - 1);
                int aw = Mathf.Min(res - ax, Mathf.CeilToInt(Cell / data.size.x * res) + 2);
                int ah = Mathf.Min(res - az, Mathf.CeilToInt(Cell / data.size.z * res) + 2);
                var layers = data.GetAlphamaps(ax, az, aw, ah);

                int steps = Mathf.RoundToInt(Cell / Spacing), count = 0;
                float step = Cell / steps;
                for (int iz = 0; iz < steps; iz++)
                for (int ix = 0; ix < steps; ix++)
                {
                    float x = x0 + (ix + Next() * 1.3f - 0.15f) * step, z = z0 + (iz + Next() * 1.3f - 0.15f) * step;
                    float yaw = Next() * 360f, size = Next(), pick = Next(), thin = Next();
                    if (!WufengSite.Clear(x, z, 0.15f) || (litter != null && litter.Blocked(x, z, 0.06f))) continue;

                    float u = (x - origin.x) / data.size.x, v = (z - origin.z) / data.size.z;
                    if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                    int sx = Mathf.Clamp(Mathf.FloorToInt(u * res) - ax, 0, aw - 1);
                    int sz = Mathf.Clamp(Mathf.FloorToInt(v * res) - az, 0, ah - 1);
                    float green = layers[sz, sx, 0] + layers[sz, sx, 1] * 0.8f;
                    float stony = layers[sz, sx, 2];
                    float steep = data.GetSteepness(u, v);
                    if (steep > 55f || layers[sz, sx, 3] > 0.85f) continue;

                    // 成片生长：整片的疏密随生态分布，片内再分草团与空地；泥土上是实体的石子、土块和枯草
                    var site = WufengEcology.At(x, z);
                    float zones = Mathf.PerlinNoise(x * 0.21f + 11.3f, z * 0.21f + 47.9f) * 0.68f
                                  + Mathf.PerlinNoise(x * 0.63f + 3.7f, z * 0.63f + 19.1f) * 0.32f;
                    float cover = site.cover + (zones - 0.48f) * 2.1f - site.worn * 0.12f;
                    bool ringed = litter != null && litter.Ringed(x, z);          // 石脚一圈草
                    bool grows = (green >= 0.45f || stony >= 0.5f && thin <= 0.45f) && steep <= 46f && cover >= 0.34f
                                 && layers[sz, sx, 3] <= 0.6f && WufengSite.Clear(x, z, 0.3f);
                    // 墙根、路基边：潮气留得住，杂草长得高
                    bool footing = layers[sz, sx, 3] <= 0.6f && !WufengSite.Clear(x, z, 1.1f) && WufengSite.Clear(x, z, 0.28f)
                                   && Mathf.PerlinNoise(x * 0.31f + 88f, z * 0.31f + 61f) > 0.46f;
                    Kind kind;
                    float lift = 1f;
                    if (footing && thin < 0.42f)
                    {
                        kind = pick < 0.34f ? Kind.Tussock : pick < 0.62f ? Kind.Broadleaf : pick < 0.74f ? Kind.Seedhead
                            : pick < 0.84f ? Kind.Daisy : pick < 0.93f ? Kind.Clover : Kind.Pebbles;
                        if (kind != Kind.Pebbles) lift = kind == Kind.Broadleaf ? 1.7f : 1.3f;
                    }
                    else if (ringed && layers[sz, sx, 3] <= 0.6f && thin < 0.62f)
                    {
                        kind = pick < 0.40f ? Kind.Tussock : pick < 0.62f ? Kind.Mat : pick < 0.78f ? Kind.Broadleaf : pick < 0.88f ? Kind.Straw : pick < 0.94f ? Kind.Daisy : Kind.Pebbles;
                        lift = 0.85f;
                    }
                    else if (!grows)
                    {
                        if (thin > 0.30f + site.worn * 0.25f) continue;
                        kind = pick < 0.52f ? Kind.Pebbles : pick < 0.55f ? Kind.Clods : pick < 0.68f ? Kind.Straw : pick < 0.72f ? Kind.Fallen : pick < 0.89f ? Kind.Mat : Kind.Tussock;
                        if (kind == Kind.Mat || kind == Kind.Tussock) lift = 0.68f;           // 裸土上零星的小苗
                        if (kind == Kind.Clods && !WufengSite.Clear(x, z, 0.5f)) kind = Kind.Pebbles;
                        if (layers[sz, sx, 3] > 0.6f) kind = Kind.Pebbles;
                    }
                    else
                    {
                        float lush = Mathf.InverseLerp(0.34f, 1.02f, cover);
                        // 草丛成团：团心高密，团缘一圈矮草与三叶草，再往外渐渐露土
                        float knot = Mathf.PerlinNoise(x * 0.85f + 19.7f, z * 0.85f + 3.3f) * 0.65f + Mathf.PerlinNoise(x * 2.3f + 7.1f, z * 2.3f + 41.9f) * 0.35f;
                        if (thin > Mathf.Lerp(0.24f, 1f, lush) || knot < 0.30f && thin > 0.50f + knot) continue;
                        lift = Mathf.Lerp(0.62f, 1.18f, lush);                 // 稀处是矮小的新苗，密处长高
                        float weeds = Mathf.PerlinNoise(x * 0.37f + 71f, z * 0.37f + 13f);
                        float tall = Mathf.PerlinNoise(x * 0.13f + 5f, z * 0.13f + 91f);
                        float bloom = Mathf.PerlinNoise(x * 0.09f + 2.1f, z * 0.09f + 77f);
                        weeds += (site.moist - 0.5f) * 0.35f;
                        float dry = Mathf.InverseLerp(0.55f, 0.25f, site.moist);
                        lift *= Mathf.Lerp(1f, 0.74f, dry);                    // 干处是耐旱短草
                        if (weeds > 0.64f && pick < 0.55f) kind = pick < 0.28f ? Kind.Clover : Kind.Broadleaf;
                        else if (bloom > 0.53f && pick > 0.77f && Mathf.PerlinNoise(x * 0.8f + 5.5f, z * 0.8f + 23.1f) > 0.40f) kind = Kind.Daisy;      // 花成小簇
                        else if (tall > 0.58f && pick < 0.20f) kind = Kind.Seedhead;
                        else if (pick > Mathf.Lerp(0.95f, 0.76f, dry)) kind = Kind.Straw;
                        else if (pick > 0.90f) kind = Kind.Pebbles;
                        else kind = pick % 0.1f < Mathf.Lerp(0.02f, 0.078f, Mathf.InverseLerp(0.40f, 0.66f, knot)) ? Kind.Tussock : Kind.Mat;
                        if (kind == Kind.Mat && knot < 0.50f && pick > 0.5f) kind = Kind.Clover;                // 团缘：贴地的小叶
                        if (kind == Kind.Tussock) lift *= Mathf.Lerp(0.80f, 1.12f, Mathf.InverseLerp(0.44f, 0.70f, knot));
                    }

                    float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
                    var spot = new Vector2Int(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(z * 2f));
                    if (!covered.TryGetValue(spot, out bool shut)) covered[spot] = shut = Covered(x, y, z);
                    if (shut) continue;
                    if (WufengSite.Wet(x, z, kind == Kind.Pebbles ? -0.15f : 0.12f)) continue;     // 石子可以压在水边

                    var list = byKind[(int)kind];
                    int model = list[Mathf.Min(list.Count - 1, (int)(Next() * list.Count))];
                    float swell = Mathf.PerlinNoise(x * 0.11f + 31.7f, z * 0.11f + 5.3f);
                    float width = Mathf.Lerp(0.72f, 1.28f, size) * (kind == Kind.Fallen ? 0.6f : 1f);
                    float height = width * Mathf.Lerp(0.70f, 1.30f, swell) * lift;
                    var lean = Quaternion.Euler((Next() - 0.5f) * 12f, 0f, (Next() - 0.5f) * 12f);
                    var at = new Vector3(x, y - 0.012f, z);
                    if (models[model].meadow && kind != Kind.Daisy && kind != Kind.Clover)        // 一片地的草顺着一个大方向长
                        yaw = Mathf.PerlinNoise(x * 0.06f + 3.1f, z * 0.06f + 9.7f) * 720f + (yaw - 180f) * 0.45f;
                    var turn = lean * Quaternion.Euler(0f, yaw, 0f);
                    near[model].Add(Matrix4x4.TRS(at, turn, new Vector3(width, height, width)) * models[model].node);
                    if (kind != Kind.Pebbles && kind != Kind.Clods && kind != Kind.Fallen && count++ % FarEvery == 0)
                        far[model].Add(Matrix4x4.TRS(at, turn, new Vector3(width * 1.3f, height * 1.1f, width * 1.3f)) * models[model].node);
                    // 根部周围的地面跟着变：薄土、草屑与暗影
                    if (kind != Kind.Pebbles && kind != Kind.Clods && kind != Kind.Fallen)
                        WufengEcology.Contact.Dab(x, z, (kind == Kind.Tussock || kind == Kind.Broadleaf ? 0.40f : 0.30f) * width,
                            Mathf.Clamp01(0.30f + height * 0.4f), 0.30f * Mathf.Clamp01(height), 0f);
                    low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                    Clumps++;
                }
            }
            WufengEcology.Contact.End(key);

            if (low > high) { low = high = 0f; }
            var patch = new Patch
            {
                bounds = new Bounds(new Vector3(x0 + Cell * 0.5f, (low + high) * 0.5f + 0.35f, z0 + Cell * 0.5f),
                    new Vector3(Cell + 1f, high - low + 1.4f, Cell + 1f)),
                subs = new Sub[4],
            };
            float half = Cell * 0.5f;
            for (int q = 0; q < 4; q++)
            {
                var sub = new Sub { all = new Matrix4x4[models.Count][], far = new Matrix4x4[models.Count][] };
                var used = new List<int>();
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < models.Count; i++)
                {
                    sub.all[i] = Quarter(near[i], q, x0 + half, z0 + half, ref lo, ref hi);
                    sub.far[i] = Quarter(far[i], q, x0 + half, z0 + half, ref lo, ref hi);
                    if (sub.all[i].Length > 0) used.Add(i);
                }
                sub.used = used.ToArray();
                if (lo > hi) { lo = hi = (low + high) * 0.5f; }
                sub.bounds = new Bounds(new Vector3(x0 + (q % 2 + 0.5f) * half, (lo + hi) * 0.5f + 0.35f, z0 + (q / 2 + 0.5f) * half),
                    new Vector3(half + 1f, hi - lo + 1.4f, half + 1f));
                patch.subs[q] = sub;
            }
            return patch;
        }

        // 一格里落在第 q 块（0..3，x 方向优先）的实例；顺带量出这一块的高低
        static Matrix4x4[] Quarter(List<Matrix4x4> all, int q, float midX, float midZ, ref float lo, ref float hi)
        {
            var part = new List<Matrix4x4>();
            foreach (var m in all)
            {
                if (((m.m03 >= midX ? 1 : 0) | (m.m23 >= midZ ? 2 : 0)) != q) continue;
                part.Add(m); lo = Mathf.Min(lo, m.m13); hi = Mathf.Max(hi, m.m13);
            }
            return part.ToArray();
        }

        // 上方有别的实体（站台、地板、斜坡、石块）压着地面时不长草
        internal static bool Covered(float x, float y, float z)
            => Physics.Raycast(new Vector3(x, y + 30f, z), Vector3.down, out var hit, 30.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
               && hit.collider is not TerrainCollider && hit.collider.name != WufengGroundScatter.ColliderName && hit.point.y > y - 0.05f && hit.point.y < y + 3f;
    }
}

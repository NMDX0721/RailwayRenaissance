using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 地上的实体物与乔木（WF_Veg_Kit）：石块、土坷垃、灌木、枯灌丛、枯枝、树桩，成片的阔叶乔木，
    /// 以及接替旧方块模型的圆润岩块和茶丛。彼此、与建筑轨道之间都按占位避让；石块、树干、灌木、树桩
    /// 在人身边挂碰撞体。由 WufengGrassField 一并挂载；开关同 "StationAnime"。
    /// </summary>
    public sealed class WufengGroundScatter : MonoBehaviour
    {
        const int Lods = 3;
        public const string ColliderName = "WufengScatterCollider";

        enum Kind { Boulder, Clods, Shrub, Deadbush, Branch, Stump, Tree, Teabush }
        static readonly float[] Reach = { 260f, 55f, 240f, 150f, 80f, 130f, 750f, 450f };
        static readonly float[] Radius = { 0.62f, 0.5f, 0.75f, 0.6f, 0.9f, 0.4f, 3.0f, 0.65f };   // 缩放 1 时的占地半径

        sealed class Model
        {
            public Kind kind;
            public readonly Mesh[] mesh = new Mesh[Lods];
            public Matrix4x4 node = Matrix4x4.identity;
            public MaterialPropertyBlock block;
            public char form;                                    // 岩块形态：r 圆润、a 棱角、s 薄片岩、l 层岩、m 苔藓
        }

        struct Thing
        {
            public Kind kind;
            public Vector3 at;
            public float scale;
            public bool flat;                                    // 薄片岩：踩得上去，不挂碰撞体
        }

        sealed class Patch
        {
            public Bounds bounds;
            public Matrix4x4[][] items;
            public List<Thing> solids;
        }

        sealed class Layer
        {
            public float cell, range, spacing, near, mid;
            public bool forest;
            public readonly Dictionary<Vector2Int, Patch> patches = new();
        }

        readonly List<Model> models = new();
        readonly List<int>[] byKind = new List<int>[8];
        readonly Layer litter = new() { cell = 24f, range = 260f, spacing = 2.3f, near = 17f, mid = 70f };
        readonly Layer forest = new() { cell = 48f, range = 750f, spacing = 5.2f, near = 30f, mid = 120f, forest = true };
        readonly List<Patch> fixedPatches = new();
        readonly List<Thing> fixedSolids = new();
        readonly Dictionary<Vector2Int, List<Matrix4x4>[]> gathering = new();
        readonly List<Renderer> oldOnes = new();
        readonly List<Vector2Int> wanted = new(), stale = new();
        readonly List<CapsuleCollider> colliders = new();
        Material material, rock, shrubMaterial;
        bool rockKit, shrubKit, shrubR1;
        // 评审用开关（仅编辑器写入，运行时恒为默认）：逐项排查灌木渲染异常
        public static bool DbgNoCast, DbgNoRecv;
        public static int DbgLod = -1;
        // 灌木：新套件（WF_Shrub_Kit）按实例逐株选细节级、跨块合批绘制，近处的阴影用低一级的网格
        const float ShrubNear = 18f, ShrubMid = 65f, ShrubCull = 6f;
        readonly Dictionary<char, List<int>> shrubForms = new();
        readonly List<int> shrubModels = new();
        List<Matrix4x4>[] shrubPool;
        readonly Bounds[] shrubBounds = new Bounds[64 * 3];
        readonly bool[] shrubUsed = new bool[64 * 3];
        readonly Plane[] shrubPlanes = new Plane[6];
        readonly Matrix4x4[] shrubBuffer = new Matrix4x4[1023];
        public int ShrubInstances { get; private set; }
        public long ShrubTriangles { get; private set; }
        public int ShrubCalls { get; private set; }
        public int ShrubShadowCalls { get; private set; }
        public long ShrubShadowTriangles { get; private set; }
        public readonly int[] ShrubLod = new int[3];
        public readonly long[] ShrubLodTriangles = new long[3];
        public bool ShrubKit => shrubKit;
        Transform colliderRoot;
        Vector3 filledAt = new(float.MaxValue, 0f, 0f), collidedAt = new(float.MaxValue, 0f, 0f);
        int filledFrame = -1;
        bool oldHidden, planted;
        WufengTreeR6 treeR6;                                 // 冻结乔木 tree_frozen_v1（R6.1）；缺资源或 TREE_R6=0 时为 null，退回旧乔木
        public WufengTreeR6 TreeR6 => treeR6;

        public int Models => models.Count;
        public static int ReviewHide = -1;                 // 评审用：>=0 时不画这一类（Kind 的序号），量它的整帧开销
        public int Things { get; private set; }
        public int Trees { get; private set; }
        public int ReplacedRocks { get; private set; }
        public int TeaBushes { get; private set; }

        public const string RockForms = "raslm";
        /// <summary>累计摆放的岩块数，按 RockForms 的顺序。</summary>
        public int[] Rocks { get; } = new int[5];
        readonly Dictionary<char, List<int>> rockForms = new();

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            ShowOld(true);
        }

        void Start()
        {
            material = Resources.Load<Material>("Shaders/AnimeGrass");
            rock = Resources.Load<Material>("Shaders/AnimeRock");           // 岩块用岩石统一材质，其余用植被材质
            shrubMaterial = Resources.Load<Material>("Shaders/AnimeShrub");   // 灌木用自己的叶材质；缺了就沿用旧灌木
            if (material == null || !LoadKit()) { models.Clear(); enabled = false; return; }
            colliderRoot = new GameObject("Wufeng_Scatter_Colliders").transform;
            colliderRoot.SetParent(transform, false);
            ReplaceRocks();
            PlantTea();
            FlushFixed();
            var r6 = new WufengTreeR6(); if (r6.Load()) { treeR6 = r6; r6.ApplyMeshyFixed(); }
            planted = true;
            ShowOld(!WufengAnimeInterior.On);
        }

        bool LoadKit()
        {
            var kit = Resources.Load<GameObject>("Vegetation/WF_Veg_Kit");
            if (kit == null) return false;
            for (int k = 0; k < byKind.Length; k++) byKind[k] = new List<int>();
            var found = new SortedDictionary<string, Model>(System.StringComparer.Ordinal);
            // 岩块单独成套（tools/world_assets/build_wufeng_rocks.py）：用它的网格，植被套件里的旧岩块不再读取
            var rocks = rock != null ? Resources.Load<GameObject>("Vegetation/WF_Rock_Round") : null;
            var filters = new List<MeshFilter>(kit.GetComponentsInChildren<MeshFilter>(true));
            rockKit = rocks != null;
            if (rockKit)
            {
                filters.RemoveAll(f => f.name.StartsWith("VEG_boulder_", System.StringComparison.Ordinal));
                filters.AddRange(rocks.GetComponentsInChildren<MeshFilter>(true));
                var more = Resources.Load<GameObject>("Vegetation/WF_Rock_Game");        // 棱角岩、片岩、苔藓岩
                if (more != null) filters.AddRange(more.GetComponentsInChildren<MeshFilter>(true));
            }
            var shrubs = shrubMaterial != null && shrubMaterial.shader != null && shrubMaterial.shader.isSupported ? Resources.Load<GameObject>("Vegetation/WF_Shrub_Kit") : null;
#if UNITY_EDITOR
            // 评审对照（仅编辑器）：SHRUB_OLD=1 回到最初的球形灌木；SHRUB_KIT=R1 换成第一阶段的灌木套件，布局与第二阶段完全相同
            if (System.Environment.GetEnvironmentVariable("SHRUB_OLD") == "1") shrubs = null;
            foreach (var tok in (System.Environment.GetEnvironmentVariable("SHRUB_DBG") ?? "").Split(','))
            {
                if (tok == "nocast") DbgNoCast = true;
                else if (tok == "norecv") DbgNoRecv = true;
                else if (tok.StartsWith("lod") && tok.Length == 4) DbgLod = tok[3] - '0';
            }
            Shader.SetGlobalFloat("_ShrubDebug", (System.Environment.GetEnvironmentVariable("SHRUB_DBG") ?? "").Contains("notrans") ? 1f : 0f);
            var kitTag = System.Environment.GetEnvironmentVariable("SHRUB_KIT");
            if (kitTag == "R1" || kitTag == "R2")                // R2 = 第三轮之前的存档，同样用相同布局对照
            {
                shrubMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Editor/ReviewBaselines/AnimeShrub_" + kitTag + ".mat");
                shrubs = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Editor/ReviewBaselines/WF_Shrub_Kit_" + kitTag + ".fbx");
                shrubR1 = kitTag == "R1";
            }
#endif
            shrubKit = shrubs != null;
            if (shrubKit)
            {                                                    // 灌木单独成套（tools/world_assets/build_wufeng_shrub.py）：旧套件里的球形灌木不再读取
                filters.RemoveAll(f => f.name.StartsWith("VEG_shrub_", System.StringComparison.Ordinal));
                filters.AddRange(shrubs.GetComponentsInChildren<MeshFilter>(true));
            }
            foreach (var filter in filters)
            {
                var part = filter.name.Split('_');               // VEG_kind_variant_Ln
                if (part.Length != 4 || filter.sharedMesh == null || !System.Enum.TryParse(part[1], true, out Kind kind)) continue;
                string key = part[1] + "_" + part[2];
                if (!found.TryGetValue(key, out var model)) found[key] = model = new Model { kind = kind };
                char tag = part[2][0];                           // 层岩（s3、s4）单列：大块时只用它，不用放大的薄片
                model.form = char.IsDigit(tag) ? 'r' : tag == 's' && part[2][1] >= '3' ? 'l' : tag;
                int lod = Mathf.Clamp(part[3][1] - '0', 0, Lods - 1);
                model.mesh[lod] = filter.sharedMesh;
                if (lod == 0) model.node = filter.transform.localToWorldMatrix;
            }
            foreach (var model in found.Values)
            {
                if (model.mesh[0] == null) continue;
                model.block = new MaterialPropertyBlock();
                model.block.SetFloat("_Reach", Reach[(int)model.kind]);
                byKind[(int)model.kind].Add(models.Count);
                if (model.kind == Kind.Shrub && shrubKit)
                {
                    if (!shrubForms.TryGetValue(model.form, out var same)) shrubForms[model.form] = same = new List<int>();
                    same.Add(models.Count);
                    shrubModels.Add(models.Count);
                }
                if (model.kind == Kind.Boulder)
                {
                    if (!rockForms.TryGetValue(model.form, out var same)) rockForms[model.form] = same = new List<int>();
                    same.Add(models.Count);
                }
                models.Add(model);
            }
            foreach (var list in byKind)
                if (list.Count == 0) return false;
            shrubPool = new List<Matrix4x4>[models.Count * 3];
            for (int i = 0; i < shrubPool.Length; i++) shrubPool[i] = new List<Matrix4x4>();
            return true;
        }

        // 岩块形态按生态分配，位置和数量与只用圆润岩时完全相同：大约圆润 55%、棱角 20%（陡坡冲刷处更多）、
        // 片岩与层岩 15%、苔藓岩 10%（湿处多、干处少）
        int PickRock(float which, float steep, float moist, float worn, float scale)
        {
            float moss = Mathf.Lerp(0.03f, 0.20f, Mathf.InverseLerp(0.25f, 0.60f, moist));
            float angular = 0.18f + (steep > 22f || worn > 0.35f ? 0.12f : 0f);
            const float Slab = 0.15f;
            char form = which < moss ? 'm' : which < moss + angular ? 'a' : which < moss + angular + Slab ? 's' : 'r';
            float from = form == 'm' ? 0f : form == 'a' ? moss : form == 's' ? moss + angular : moss + angular + Slab;
            float span = form == 'm' ? moss : form == 'a' ? angular : form == 's' ? Slab : 1f - from;
            if (form == 's' && (scale > 1.6f || (which - from) / span > 0.65f)) form = 'l';
            if (!rockForms.TryGetValue(form, out var list)) list = byKind[(int)Kind.Boulder];
            float rest = Mathf.Repeat((which - from) / span * 7.31f, 1f);
            return list[Mathf.Min(list.Count - 1, (int)(rest * list.Count))];
        }

        // 灌木形态按生态分配（位置与数量不变）：湿润密丛处多密生型，干燥、被冲刷的坡面多匍匐与疏枝，开花型只是少数
        int PickShrub(float which, float moist, float thicket, float worn, out float formScale)
        {
            // 基准占比：匍匐 25%、开展 35%、密生 25%、疏枝 10%、开花 5%；随湿度、灌丛密度与荒瘠程度小幅浮动
            float flower = 0.045f + Mathf.Max(0f, moist - 0.55f) * 0.04f;
            float dense = Mathf.Lerp(0.19f, 0.31f, Mathf.InverseLerp(0.45f, 0.75f, thicket + (moist - 0.5f) * 0.3f));
            float dry = Mathf.Clamp01(worn * 1.5f + (0.45f - moist) * 1.2f);
            float creep = Mathf.Lerp(0.21f, 0.29f, dry), sparse = Mathf.Lerp(0.08f, 0.13f, dry);
            float open = Mathf.Max(0.20f, 1f - flower - dense - creep - sparse);
            float sum = flower + dense + creep + sparse + open, r = which * sum;
            char form = (r -= creep) < 0f ? 'c' : (r -= open) < 0f ? 'o' : (r -= dense) < 0f ? 'd' : (r -= sparse) < 0f ? 'g' : 'f';
            formScale = shrubR1 ? (form == 'c' ? 1.15f : form == 'g' ? 0.72f : form == 'd' ? 1.05f : 1f) : (form == 'c' ? 1.0f : form == 'g' ? 0.9f : form == 'd' ? 1.0f : 0.95f);
            if (!shrubForms.TryGetValue(form, out var list)) list = shrubModels;
            float rest = Mathf.Repeat(which * 37.7f, 1f);
            return list[Mathf.Min(list.Count - 1, (int)(rest * list.Count))];
        }

        void ShowOld(bool show)
        {
            if (oldHidden == !show) return;
            oldHidden = !show;
            foreach (var r in oldOnes)
                if (r != null) r.enabled = show;
        }

        void LateUpdate()
        {
            bool on = WufengAnimeInterior.On;
            ShowOld(!on);
            colliderRoot.gameObject.SetActive(on);
            var cam = Camera.main;
            if (on && cam != null) Collide(cam.transform.position);
        }

        // ---------------------------------------------------------------- 固定物：旧石头换新、茶垄
        void PlaceFixed(int model, Vector3 at, Quaternion turn, float scale)
        {
            var key = new Vector2Int(Mathf.FloorToInt(at.x / 32f), Mathf.FloorToInt(at.z / 32f));
            if (!gathering.TryGetValue(key, out var lists))
            {
                gathering[key] = lists = new List<Matrix4x4>[models.Count];
                for (int i = 0; i < models.Count; i++) lists[i] = new List<Matrix4x4>();
            }
            lists[model].Add(Matrix4x4.TRS(at, turn, Vector3.one * scale) * models[model].node);
        }

        void FlushFixed()
        {
            foreach (var lists in gathering.Values)
            {
                var items = new Matrix4x4[models.Count][];
                var box = new Bounds();
                bool any = false;
                for (int i = 0; i < models.Count; i++)
                {
                    items[i] = lists[i].ToArray();
                    foreach (var m in items[i])
                    {
                        var at = (Vector3)m.GetColumn(3);
                        if (!any) { box = new Bounds(at, Vector3.zero); any = true; }
                        else box.Encapsulate(at);
                    }
                }
                box.Expand(10f);
                fixedPatches.Add(new Patch { bounds = box, items = items });
            }
            gathering.Clear();
        }

        // 棱角的旧岩块整块收起；原处离建筑轨道够远的，换成半埋的圆润岩块
        void ReplaceRocks()
        {
            int n = 0;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!WufengSite.IsOldRock(t.name)) continue;
                    var renderers = t.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0) continue;
                    var b = renderers[0].bounds;
                    foreach (var r in renderers)
                    {
                        b.Encapsulate(r.bounds);
                        if (r.enabled) oldOnes.Add(r);
                    }
                    foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = !WufengAnimeInterior.On;
                    n++;
                    float scale = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) / Radius[0], 0.5f, 3.6f);
                    var at = b.center;
                    var terrain = WufengSite.TileAt(at.x, at.z);
                    if (terrain == null) continue;
                    bool story = t.name.StartsWith("CheckStone_", System.StringComparison.Ordinal);   // 剧情石块按原位照放
                    while (!story && scale > 0.45f && !WufengSite.Clear(at.x, at.z, Radius[0] * scale * 1.2f)) scale *= 0.7f;
                    if (!story && scale <= 0.45f) continue;                      // 挤在挡墙、轨道边上的不再放
                    // 取脚下最低点，埋进去一截，陡坡上也不悬空
                    float low = float.MaxValue;
                    for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++)
                    {
                        var p = at + new Vector3(x, 0f, z) * (0.36f * scale);
                        low = Mathf.Min(low, terrain.SampleHeight(p) + terrain.transform.position.y);
                    }
                    var site = WufengEcology.At(at.x, at.z);
                    float which = Mathf.Repeat(n * 0.618034f, 1f);
                    int model = story || !rockKit ? byKind[(int)Kind.Boulder][n % 3]       // 剧情石保持圆润
                        : PickRock(which, 0f, site.moist, site.worn, scale);
                    char form = models[model].form;
                    at.y = low - (form == 's' || form == 'l' ? 0.01f : 0.06f) * scale;
                    PlaceFixed(model, at, Quaternion.Euler(0f, n * 67f, 0f), scale);
                    fixedSolids.Add(new Thing { kind = Kind.Boulder, at = at, scale = scale, flat = form == 's' });
                    if (rockKit) Rocks[RockForms.IndexOf(form)]++;
                    ReplacedRocks++;
                }
        }

        // 与场景构建时同一套茶垄走位，换成圆顶茶丛
        void PlantTea()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (WufengSite.IsOldPlant(r) && r.enabled) oldOnes.Add(r);

            var alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null) return;
            int n = 0;
            foreach (var (from, to, tiers) in new[] { (1950.0, 2320.0, 3), (6850.0, 7250.0, 3), (7880.0, 8140.0, 4) })
                for (double s = from; s <= to; s += 7.8)
                {
                    var here = alignment.SampleAt(s);
                    var forward = new Vector3(here.Forward.x, 0f, here.Forward.z).normalized;
                    for (int t = 0; t < tiers; t++)
                    {
                        float lat = (from > 7800 ? 15.5f : 11.5f) + t * 4.2f;
                        var at = here.Position + here.Right * lat;
                        var terrain = WufengSite.TileAt(at.x, at.z);
                        if (terrain == null) continue;
                        float Height(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;
                        bool free = true;
                        for (float along = -3.4f; along <= 3.4f; along += 1.7f)
                        {
                            var p = at + forward * along;
                            if (!WufengSite.Clear(p.x, p.z, 0.3f, true) || WufengGrassField.Covered(p.x, Height(p), p.z)) free = false;
                        }
                        if (!free) continue;
                        float front = Height(at - forward * 3.8f), back = Height(at + forward * 3.8f);
                        at.y = Mathf.Min(Height(at), (front + back) * 0.5f) - 0.14f;
                        var turn = Quaternion.LookRotation(new Vector3(forward.x, (back - front) / 7.6f, forward.z), Vector3.up);
                        var bushes = byKind[(int)Kind.Teabush];
                        PlaceFixed(bushes[n++ % bushes.Count], at, turn, 1f);
                        TeaBushes++;
                    }
                }
        }

        // ---------------------------------------------------------------- 绘制与补格
        void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (global::GameMainUI.OverlayWorldCovered) return;
            if (!planted || cam.cameraType != CameraType.Game || !WufengAnimeInterior.On) return;
            if (cam == Camera.main) Fill(cam.transform.position);

            var eye = cam.transform.position;
            var settings = new RenderParams(material) { camera = cam, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
            bool cullOffscreen = global::GameMainUI.OverlayActive;
            if (cullOffscreen) GeometryUtility.CalculateFrustumPlanes(cam, shrubPlanes);
            foreach (var patch in litter.patches.Values) DrawPatch(ref settings, patch, eye, litter.near, litter.mid, cullOffscreen);
            foreach (var patch in forest.patches.Values) DrawPatch(ref settings, patch, eye, forest.near, forest.mid, cullOffscreen);
            foreach (var patch in fixedPatches) DrawPatch(ref settings, patch, eye, 25f, 85f, cullOffscreen);
            DrawShrubs(cam, eye);
            if (treeR6 != null && treeR6.Active) DrawTreesR6(cam);
        }

        void DrawTreesR6(Camera cam)
        {
            treeR6.Begin(cam);
            foreach (var patch in forest.patches.Values) AddTreesR6(cam, patch);
            foreach (var patch in fixedPatches) AddTreesR6(cam, patch);
            treeR6.End(cam);
        }

        void AddTreesR6(Camera cam, Patch patch)
        {
            for (int i = 0; i < models.Count; i++)
                if (models[i].kind == Kind.Tree && patch.items[i].Length > 0) treeR6.Add(cam, patch.bounds, patch.items[i], models[i].node.inverse);
        }

        void DrawPatch(ref RenderParams settings, Patch patch, Vector3 eye, float near, float mid, bool cullOffscreen)
        {
            float d = Mathf.Sqrt(patch.bounds.SqrDistance(eye));
            int lod = d < near ? 0 : d < mid ? 1 : 2;
            bool offscreen = cullOffscreen && !GeometryUtility.TestPlanesAABB(shrubPlanes, patch.bounds);
            settings.worldBounds = patch.bounds;
            for (int i = 0; i < models.Count; i++)
            {
                var matrices = patch.items[i];
                if (matrices.Length == 0 || d > Reach[(int)models[i].kind] || (int)models[i].kind == ReviewHide) continue;
                if (treeR6 != null && treeR6.Active && models[i].kind == Kind.Tree) continue;     // 乔木改由 WufengTreeR6 绘制
                if (shrubKit && models[i].kind == Kind.Shrub) continue;        // 新灌木另走跨块合批
                var mesh = models[i].mesh[lod] != null ? models[i].mesh[lod] : models[i].mesh[0];
                var kind = models[i].kind;
                bool castsShadow = lod < 2 && (kind == Kind.Tree || kind == Kind.Shrub || kind == Kind.Teabush || kind == Kind.Boulder);
                if (offscreen && !castsShadow) continue;
                settings.matProps = models[i].block;
                settings.material = kind == Kind.Boulder && rockKit ? rock : material;
                settings.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                Graphics.RenderMeshInstanced(settings, mesh, 0, matrices);
            }
        }

        void Gather(Patch patch, Vector3 eye, Plane[] planes)
        {
            var box = patch.bounds;
            box.Expand(2f * ShrubCull);                          // 块外的灌木的影子也可能落进画面
            if (!GeometryUtility.TestPlanesAABB(planes, box)) return;
            foreach (int m in shrubModels)
            {
                var items = patch.items[m];
                for (int k = 0; k < items.Length; k++)
                {
                    var mat = items[k];
                    var p = new Vector3(mat.m03, mat.m13, mat.m23);
                    float d = Vector3.Distance(p, eye);
                    if (d > Reach[(int)Kind.Shrub]) continue;
                    bool seen = true;
                    for (int q = 0; q < 6; q++)
                        if (shrubPlanes[q].GetDistanceToPoint(p) < -ShrubCull) { seen = false; break; }
                    if (!seen) continue;
                    int lod = DbgLod >= 0 ? DbgLod : d < ShrubNear ? 0 : d < ShrubMid ? 1 : 2, slot = m * 3 + lod;
                    shrubPool[slot].Add(mat);
                    var one = new Bounds(p + Vector3.up * 0.8f, new Vector3(5f, 4f, 5f));
                    if (!shrubUsed[slot]) { shrubUsed[slot] = true; shrubBounds[slot] = one; } else shrubBounds[slot].Encapsulate(one);
                }
            }
        }

        // 灌木：逐株按到相机的距离选细节级，所有块合在一起按（模型，细节级）成批；
        // 细节 0、1 投影（用自己的网格，换低一级网格会让真身被更大的叶片遮暗），远处（细节 2）不投影
        void DrawShrubs(Camera cam, Vector3 eye)
        {
            if (!shrubKit || ReviewHide == (int)Kind.Shrub) return;
            GeometryUtility.CalculateFrustumPlanes(cam, shrubPlanes);
            foreach (var list in shrubPool) list.Clear();
            System.Array.Clear(shrubUsed, 0, shrubUsed.Length);
            foreach (var patch in litter.patches.Values) Gather(patch, eye, shrubPlanes);
            foreach (var patch in forest.patches.Values) Gather(patch, eye, shrubPlanes);
            foreach (var patch in fixedPatches) Gather(patch, eye, shrubPlanes);

            ShrubInstances = 0; ShrubTriangles = 0; ShrubCalls = 0; ShrubShadowCalls = 0; ShrubShadowTriangles = 0;
            System.Array.Clear(ShrubLod, 0, 3); System.Array.Clear(ShrubLodTriangles, 0, 3);
            var settings = new RenderParams(shrubMaterial) { camera = cam, receiveShadows = !DbgNoRecv, shadowCastingMode = ShadowCastingMode.Off };
            foreach (int m in shrubModels)
                for (int lod = 0; lod < 3; lod++)
                {
                    var list = shrubPool[m * 3 + lod];
                    if (list.Count == 0) continue;
                    var mesh = models[m].mesh[lod] != null ? models[m].mesh[lod] : models[m].mesh[0];
                    settings.worldBounds = shrubBounds[m * 3 + lod];
                    settings.matProps = models[m].block;
                    int tris = (int)(mesh.GetIndexCount(0) / 3);
                    ShrubInstances += list.Count; ShrubTriangles += (long)tris * list.Count;
                    ShrubLod[lod] += list.Count; ShrubLodTriangles[lod] += (long)tris * list.Count;
                    for (int at = 0; at < list.Count; at += 1023)
                    {
                        int n = Mathf.Min(1023, list.Count - at);
                        list.CopyTo(at, shrubBuffer, 0, n);
                        settings.shadowCastingMode = lod < 2 && !DbgNoCast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        Graphics.RenderMeshInstanced(settings, mesh, 0, shrubBuffer, n);
                        ShrubCalls++;
                        if (lod < 2) { ShrubShadowCalls++; ShrubShadowTriangles += (long)tris * n; }
                    }
                }
        }

        // 视点跳远（切机位）时一次补齐，平时每帧只补几格
        void Fill(Vector3 eye)
        {
            bool jumped = (eye - filledAt).sqrMagnitude > 40f * 40f;
            if (!jumped && filledFrame == Time.frameCount) return;
            filledFrame = Time.frameCount;
            filledAt = eye;
            Fill(forest, eye, jumped ? int.MaxValue : 1);
            Fill(litter, eye, jumped ? int.MaxValue : 2);
        }

        void Fill(Layer layer, Vector3 eye, int budget)
        {
            wanted.Clear();
            int reach = Mathf.CeilToInt(layer.range / layer.cell);
            int cx = Mathf.FloorToInt(eye.x / layer.cell), cz = Mathf.FloorToInt(eye.z / layer.cell);
            float far = layer.range + layer.cell;
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                var key = new Vector2Int(cx + x, cz + z);
                if (Away(layer, key, eye) < far * far && !layer.patches.ContainsKey(key)) wanted.Add(key);
            }
            wanted.Sort((a, b) => Away(layer, a, eye).CompareTo(Away(layer, b, eye)));
            for (int i = 0; i < wanted.Count && i < budget; i++) PatchAt(layer, wanted[i]);

            float keep = layer.range + layer.cell * 3f;
            stale.Clear();
            foreach (var key in layer.patches.Keys)
                if (Away(layer, key, eye) > keep * keep) stale.Add(key);
            foreach (var key in stale) layer.patches.Remove(key);
        }

        static float Away(Layer layer, Vector2Int key, Vector3 eye)
        {
            float x = (key.x + 0.5f) * layer.cell - eye.x, z = (key.y + 0.5f) * layer.cell - eye.z;
            return x * x + z * z;
        }

        Patch PatchAt(Layer layer, Vector2Int key)
        {
            if (!layer.patches.TryGetValue(key, out var patch))
                layer.patches[key] = patch = Scatter(layer, key);
            return patch;
        }

        /// <summary>把这个 8 米格附近的树、石、灌木、树桩盖到接触贴图上。</summary>
        public void Stamp(Vector2Int cell)
        {
            if (!planted) return;
            const float Reach = 5f;                                    // 最大的树冠落叶圈
            float x0 = cell.x * WufengEcology.Contact.Cell - Reach, z0 = cell.y * WufengEcology.Contact.Cell - Reach;
            float span = WufengEcology.Contact.Cell + Reach * 2f;
            foreach (var layer in new[] { forest, litter })
                for (int z = Mathf.FloorToInt(z0 / layer.cell); z <= Mathf.FloorToInt((z0 + span) / layer.cell); z++)
                for (int x = Mathf.FloorToInt(x0 / layer.cell); x <= Mathf.FloorToInt((x0 + span) / layer.cell); x++)
                    foreach (var t in PatchAt(layer, new Vector2Int(x, z)).solids) Stamp(t);
            foreach (var t in fixedSolids) Stamp(t);
        }

        static void Stamp(in Thing t)
        {
            float x = t.at.x, z = t.at.z, s = t.scale;
            switch (t.kind)
            {
                case Kind.Tree:
                    WufengEcology.Contact.Dab(x, z, Mathf.Min(5f, 3.2f * s), 0f, 0f, 0.95f);
                    WufengEcology.Contact.Dab(x, z, 0.85f * s, 0.5f, 0.85f, 1f);
                    break;
                case Kind.Shrub:
                    WufengEcology.Contact.Dab(x, z, 1.25f * s, 0.3f, 0f, 0.65f);
                    WufengEcology.Contact.Dab(x, z, 0.72f * s, 0f, 0.55f, 0.75f);
                    break;
                case Kind.Boulder:
                    WufengEcology.Contact.Dab(x, z, Mathf.Min(4.5f, 1.05f * s), 0.4f, 0f, 0.2f);
                    WufengEcology.Contact.Dab(x, z, 0.70f * s, 0f, 0.78f, 0f);
                    break;
                case Kind.Stump:
                    WufengEcology.Contact.Dab(x, z, 1.0f * s, 0.2f, 0f, 0.8f);
                    WufengEcology.Contact.Dab(x, z, 0.42f * s, 0f, 0.8f, 0f);
                    break;
            }
        }

        /// <summary>该点紧挨着石块外缘（石脚长草的那一圈）。</summary>
        public bool Ringed(float x, float z)
        {
            if (!planted) return false;
            var key = new Vector2Int(Mathf.FloorToInt(x / litter.cell), Mathf.FloorToInt(z / litter.cell));
            return Rim(PatchAt(litter, key).solids, x, z) || Rim(fixedSolids, x, z);
        }

        static bool Rim(List<Thing> things, float x, float z)
        {
            foreach (var t in things)
            {
                if (t.kind != Kind.Boulder) continue;
                float dx = t.at.x - x, dz = t.at.z - z, d = Mathf.Sqrt(dx * dx + dz * dz) - 0.50f * t.scale;
                if (d > 0f && d < 0.18f + 0.22f * t.scale) return true;
            }
            return false;
        }

        /// <summary>该点 radius 米内有石块、树干、树桩或灌木根（草不从它们里面长出来）。</summary>
        public bool Blocked(float x, float z, float radius)
        {
            if (!planted) return false;
            return Hits(forest, x, z, radius) || Hits(litter, x, z, radius) || Hits(fixedSolids, x, z, radius);
        }

        bool Hits(Layer layer, float x, float z, float radius)
        {
            var key = new Vector2Int(Mathf.FloorToInt(x / layer.cell), Mathf.FloorToInt(z / layer.cell));
            return Hits(PatchAt(layer, key).solids, x, z, radius);
        }

        static bool Hits(List<Thing> things, float x, float z, float radius)
        {
            foreach (var t in things)
            {
                float body = (t.kind == Kind.Boulder ? 0.48f : t.kind == Kind.Tree ? 0.34f : 0.16f) * t.scale;
                float dx = t.at.x - x, dz = t.at.z - z, r = body + radius;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        Patch Scatter(Layer layer, Vector2Int key)
        {
            var lists = new List<Matrix4x4>[models.Count];
            for (int i = 0; i < models.Count; i++) lists[i] = new List<Matrix4x4>();
            var solids = new List<Thing>();
            var taken = new List<Vector3>();                           // x、z、半径：同格内互不相叠
            float x0 = key.x * layer.cell, z0 = key.y * layer.cell;
            float low = float.MaxValue, high = float.MinValue;
            var random = new System.Random(unchecked(key.x * 19349663 ^ key.y * 83492791 ^ (layer.forest ? 7919 : 0)));
            float Next() => (float)random.NextDouble();

            // 地上物避开树干：先把本格覆盖到的乔木格种好
            var trunks = new List<Thing>();
            if (!layer.forest)
                for (int z = 0; z <= 1; z++)
                for (int x = 0; x <= 1; x++)
                {
                    var under = new Vector2Int(Mathf.FloorToInt((x0 + x * layer.cell) / forest.cell), Mathf.FloorToInt((z0 + z * layer.cell) / forest.cell));
                    trunks.AddRange(PatchAt(forest, under).solids);
                }

            int steps = Mathf.RoundToInt(layer.cell / layer.spacing);
            float step = layer.cell / steps;
            for (int iz = 0; iz < steps; iz++)
            for (int ix = 0; ix < steps; ix++)
            {
                float x = x0 + (ix + Next()) * step, z = z0 + (iz + Next()) * step;
                float yaw = Next() * 360f, size = Next(), pick = Next(), thin = Next(), which = Next();
                var site = WufengEcology.At(x, z);
                var terrain = WufengSite.TileAt(x, z);
                if (terrain == null) continue;
                var data = terrain.terrainData;
                var origin = terrain.transform.position;
                float u = (x - origin.x) / data.size.x, v = (z - origin.z) / data.size.z;

                Kind kind;
                float scale, thicketV = 0.5f;
                if (layer.forest)
                {
                    float stand = Mathf.PerlinNoise(x * 0.016f + 5.3f, z * 0.016f + 71.9f) * 0.75f
                                  + Mathf.PerlinNoise(x * 0.055f + 41f, z * 0.055f + 8f) * 0.25f
                                  + Mathf.Max(0f, site.moist - 0.5f) * 0.10f;     // 湿润处林子更密；原有林位不减
                    bool inStand = stand > 0.50f && pick < Mathf.Lerp(0.35f, 0.95f, Mathf.InverseLerp(0.50f, 0.66f, stand));
                    if (!inStand && thin > 0.012f) continue;
                    kind = Kind.Tree;
                    scale = Mathf.Lerp(0.55f, 1.35f, size) * (inStand ? 1f : 1.1f);
                }
                else
                {
                    float thicket = Mathf.PerlinNoise(x * 0.045f + 17.1f, z * 0.045f + 3.3f);
                    float rubble = Mathf.PerlinNoise(x * 0.06f + 61.7f, z * 0.06f + 29.9f);
                    thicket += Mathf.Max(-0.05f, (site.moist - 0.5f) * 0.45f) + (site.cover - 0.5f) * 0.10f;     // 灌丛聚在汇水的低处，干坡仍有稀灌丛
                    thicketV = thicket;
                    rubble += site.worn * 0.14f;                                              // 冲刷过的坡面露石头
                    if (thicket > 0.50f && pick < Mathf.Lerp(0.30f, 0.95f, Mathf.InverseLerp(0.50f, 0.74f, thicket))) kind = Kind.Shrub;
                    else if (rubble > 0.62f && pick < 0.55f) kind = Kind.Boulder;
                    else if (thin < 0.04f && site.moist > 0.28f) kind = Kind.Shrub;           // 零星独株
                    else if (thin < 0.075f) kind = Kind.Boulder;
                    else if (thin < 0.13f) kind = Kind.Clods;
                    else if (thin < 0.148f) kind = Kind.Deadbush;
                    else if (thin < 0.164f) kind = Kind.Branch;
                    else if (thin < 0.174f) kind = Kind.Stump;
                    else if (thin < 0.1775f) kind = Kind.Boulder;          // 少数大岩石
                    else continue;
                    scale = kind == Kind.Shrub ? Mathf.Lerp(0.55f, 1.55f, size) : Mathf.Lerp(0.6f, 1.45f, size * size);
                    if (kind == Kind.Boulder && pick < 0.06f) scale *= 1.9f;
                    if (kind == Kind.Boulder && thin >= 0.174f && thin < 0.1775f) scale = Mathf.Lerp(3.2f, 5.6f, size);
                }

                int shrubModel = -1;
                float formVisual = 1f;
                if (kind == Kind.Shrub && shrubKit)
                {
                    shrubModel = PickShrub(which, site.moist, thicketV, site.worn, out formVisual);   // 形态大小只影响画出来的尺寸，不改变占位与数量
                }
                float steep = data.GetSteepness(u, v);
                if (steep > (layer.forest ? 40f : 50f)) continue;
                int res = data.alphamapResolution;
                var weights = data.GetAlphamaps(Mathf.Clamp((int)(u * res), 0, res - 1), Mathf.Clamp((int)(v * res), 0, res - 1), 1, 1);
                if (weights[0, 0, 3] > 0.3f) continue;                     // 道砟与场地

                // 与建筑、轨道、道路不相交
                float radius = Radius[(int)kind] * scale;
                if (!WufengSite.Clear(x, z, kind == Kind.Tree ? radius + 1.5f : radius) || WufengSite.Wet(x, z, Footprint(kind, radius))) continue;

                // 彼此不相叠（树冠之间允许搭接）
                float own = kind == Kind.Tree ? radius * 0.55f : radius;
                bool crowded = false;
                foreach (var o in taken)
                {
                    float dx = o.x - x, dz = o.y - z, r = o.z + own;
                    if (dx * dx + dz * dz < r * r) { crowded = true; break; }
                }
                if (crowded || !layer.forest && (Hits(trunks, x, z, radius) || Hits(fixedSolids, x, z, radius))) continue;

                float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
                if (WufengGrassField.Covered(x, y, z)) continue;

                var list = byKind[(int)kind];
                int model = kind == Kind.Boulder && rockKit ? PickRock(which, steep, site.moist, site.worn, scale)
                    : shrubModel >= 0 ? shrubModel : list[Mathf.Min(list.Count - 1, (int)(which * list.Count))];
                char form = models[model].form;
                bool plate = form == 's' || form == 'l';

                var normal = data.GetInterpolatedNormal(u, v);
                float follow = kind == Kind.Clods || kind == Kind.Branch || plate ? 1f : form == 'a' || form == 'm' ? 0.9f
                    : kind == Kind.Boulder ? 0.7f : kind == Kind.Tree ? 0f : 0.2f;
                var tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, follow));
                // 陡坡上往下埋一点，根部不露空
                float slope = Mathf.Tan(steep * Mathf.Deg2Rad);
                // 棱角岩、片岩的模型原点就是地面线，只轻轻压一点，免得薄片整块埋掉
                float sink = kind == Kind.Boulder ? (form == 'r' ? 0.10f : plate ? 0.01f : 0.03f) * scale : kind == Kind.Tree ? 0.30f * scale * slope
                    : kind == Kind.Shrub || kind == Kind.Stump || kind == Kind.Deadbush ? 0.10f * scale * slope : 0.015f;
                var at = new Vector3(x, y - sink, z);
                if (kind == Kind.Boulder)                                      // 按脚下一圈的地面压低，坡面起伏处不悬空
                {
                    float gap = 0f, ring = 0.34f * scale;
                    foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    {
                        var p = at + tilt * (side * ring);
                        gap = Mathf.Max(gap, p.y - (terrain.SampleHeight(p) + origin.y));
                    }
                    at.y -= Mathf.Min(gap, (plate ? 0.07f : 0.18f) * scale);
                }

                float vis = shrubModel >= 0 ? formVisual : 1f;
                var stretch = Vector3.one * scale * vis;
                if (shrubModel >= 0)                               // 同一形态的每一株长得不一样：高矮胖瘦不同，左右镜像
                {
                    float f1 = Mathf.Repeat(pick * 7.31f, 1f), f2 = Mathf.Repeat(size * 5.17f + which, 1f), f3 = Mathf.Repeat(which * 11.7f, 1f);
                    stretch = new Vector3(scale * vis * Mathf.Lerp(0.86f, 1.16f, f1) * (Mathf.Repeat(pick * 13.1f, 1f) > 0.5f ? -1f : 1f), scale * vis * Mathf.Lerp(0.84f, 1.22f, f2), scale * vis * Mathf.Lerp(0.86f, 1.16f, f3));
                }
                var placed = Matrix4x4.TRS(at, tilt * Quaternion.Euler(0f, yaw, 0f), stretch) * models[model].node;
                if (kind == Kind.Tree)                             // 乔木位置覆盖表（净空整治）：只移动最终矩阵与碰撞占位，随机序列不变
                {
                    var before = (Vector3)placed.GetColumn(3);
                    if (WufengTreeOverrides.Apply(ref placed)) at += (Vector3)placed.GetColumn(3) - before;
                }
                lists[model].Add(placed);
                taken.Add(new Vector3(x, z, own));
                if (kind == Kind.Boulder || kind == Kind.Tree || kind == Kind.Stump || kind == Kind.Shrub)
                    solids.Add(new Thing { kind = kind, at = at, scale = scale, flat = form == 's' });
                if (kind == Kind.Boulder && rockKit) Rocks[RockForms.IndexOf(form)]++;
                low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                Things++;
                if (kind == Kind.Tree) Trees++;
            }

            if (low > high) { low = high = 0f; }
            float tall = layer.forest ? 11f : 4f, pad = layer.forest ? 12f : 5f;
            var patch = new Patch
            {
                bounds = new Bounds(new Vector3(x0 + layer.cell * 0.5f, (low + high + tall) * 0.5f - 1f, z0 + layer.cell * 0.5f),
                    new Vector3(layer.cell + pad, high - low + tall + 2f, layer.cell + pad)),
                items = new Matrix4x4[models.Count][],
                solids = solids,
            };
            for (int i = 0; i < models.Count; i++) patch.items[i] = lists[i].ToArray();
            return patch;
        }

        static float Footprint(Kind kind, float radius) => kind == Kind.Tree ? 0.5f : radius * 0.5f;

        // ---------------------------------------------------------------- 身边的碰撞体
        void Collide(Vector3 eye)
        {
            if ((eye - collidedAt).sqrMagnitude < 9f) return;
            collidedAt = eye;
            int used = 0;

            void Add(in Thing t)
            {
                float dx = t.at.x - eye.x, dz = t.at.z - eye.z;
                if (t.flat || dx * dx + dz * dz > 30f * 30f) return;
                if (used == colliders.Count)
                {
                    var go = new GameObject(ColliderName);
                    go.transform.SetParent(colliderRoot, false);
                    colliders.Add(go.AddComponent<CapsuleCollider>());
                }
                var c = colliders[used++];
                float radius, height, lift;
                switch (t.kind)
                {
                    case Kind.Boulder: radius = 0.45f; height = 0.9f; lift = 0.14f; break;
                    case Kind.Tree: radius = 0.27f; height = 4f; lift = 2f; break;
                    case Kind.Stump: radius = 0.22f; height = 0.44f; lift = 0.14f; break;
                    default: radius = 0.22f; height = 1.0f; lift = 0.5f; break;
                }
                c.transform.position = t.at + Vector3.up * (lift * t.scale);
                c.radius = radius * t.scale;
                c.height = height * t.scale;
                c.enabled = true;
            }

            foreach (var layer in new[] { litter, forest })
                foreach (var pair in layer.patches)
                {
                    float limit = 30f + layer.cell;
                    if (Away(layer, pair.Key, eye) > limit * limit) continue;
                    foreach (var t in pair.Value.solids) Add(t);
                }
            foreach (var t in fixedSolids) Add(t);
            for (int i = used; i < colliders.Count; i++) colliders[i].enabled = false;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 组装 1:1 真实尺度 8.32 km（雾1 雾峰村 K0 -> 雾2 茶山 K8）3D 铁路走廊场景：
    /// 10 块 2 km x 2 km 流式 Terrain + 超高竖曲线轨道 + Blender 3D 站房与全线工务/排水/标志体系 + 物理溪流/大气/后处理。
    /// </summary>
    public static class WufengCorridorBuilder
    {
        public const string ScenePath = "Assets/Scenes/WufengCorridor_V1.unity";
        public const string ModelDir = "Assets/Models/World/";
        public const string TerrainAssetDir = "Assets/Models/World/Terrain_8km/";
        public const string PostFxPath = "Assets/Materials/World/Wufeng_Corridor_PostFX.asset";

        [Serializable]
        sealed class AlignmentMeta
        {
            public float tileSizeM;
            public int tileHeightRes;
            public int tileSplatRes;
            public float baseY;
            public float heightScale;
            public List<TileMeta> activeTiles;
        }

        [Serializable]
        sealed class TileMeta
        {
            public int tx;
            public int tz;
            public float originX;
            public float originZ;
            public float size;
        }

        [MenuItem("RailwayRenaissance/World/Build Wufeng Corridor V1")]
        public static void BuildMenu()
        {
            BuildScene(saveScene: true);
        }

        public static GameObject SpawnWorldAsset(
            string fbxName,
            Transform parent,
            string instanceName,
            Vector3 worldPos,
            Quaternion worldRot,
            Dictionary<string, Material> matLookup,
            bool castShadows = true,
            bool addBoxCollider = false,
            WorldHazardKind hazardKind = WorldHazardKind.SolidStructure,
            float breakImpulseN = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}{fbxName}.fbx");
            if (prefab == null)
                throw new InvalidOperationException($"Missing Blender world FBX asset: {ModelDir}{fbxName}.fbx");

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = instanceName;
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            WufengWorldMaterials.ApplyWorldMaterials(go, matLookup);

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            if (addBoxCollider)
            {
                var bounds = new Bounds(worldPos, Vector3.zero);
                bool hasB = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasB) { bounds = r.bounds; hasB = true; }
                    else bounds.Encapsulate(r.bounds);
                }
                if (hasB)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = go.transform.InverseTransformPoint(bounds.center);
                    Vector3 ext = bounds.size;
                    bc.size = new Vector3(Mathf.Max(0.25f, ext.x), Mathf.Max(0.25f, ext.y), Mathf.Max(0.25f, ext.z));
                    var hz = go.AddComponent<WorldHazardCollider>();
                    hz.kind = hazardKind;
                    hz.breakImpulseN = breakImpulseN;
                }
            }

            return go;
        }

        public static float SampleTerrainHeight(Vector3 worldPos)
        {
            var streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
            if (streamer != null && streamer.TrySampleHeight(worldPos, out float h))
                return h;
            foreach (var t in Terrain.activeTerrains)
            {
                Vector3 tp = t.transform.position;
                Vector3 sz = t.terrainData.size;
                if (worldPos.x >= tp.x && worldPos.x <= tp.x + sz.x && worldPos.z >= tp.z && worldPos.z <= tp.z + sz.z)
                    return t.SampleHeight(worldPos) + tp.y;
            }
            return RailwayCorridorAlignment.RailDatum - 0.65f;
        }

        public static float SampleTerrainSlopeDeg(Vector3 worldPos)
        {
            const float d = 1.5f;
            float hx0 = SampleTerrainHeight(worldPos + new Vector3(-d, 0f, 0f));
            float hx1 = SampleTerrainHeight(worldPos + new Vector3(d, 0f, 0f));
            float hz0 = SampleTerrainHeight(worldPos + new Vector3(0f, 0f, -d));
            float hz1 = SampleTerrainHeight(worldPos + new Vector3(0f, 0f, d));
            float gx = (hx1 - hx0) / (2f * d);
            float gz = (hz1 - hz0) / (2f * d);
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        public static void BuildScene(bool saveScene = true)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            WufengWorldMaterials.ConfigureWorldModelImporters();
            var worldMats = WufengWorldMaterials.EnsureAll();
            var matLookup = WufengWorldMaterials.BuildMaterialLookup(worldMats);

            var trackMats = new CorridorTrackMeshGenerator.TrackMaterials
            {
                railSteel = worldMats.trackRail,
                sleeperConcrete = worldMats.trackSleeper,
                fastenerSteel = worldMats.trackFastener,
                rubberPad = worldMats.trackPad,
                ballast = worldMats.trackBallast,
            };

            var root = new GameObject("Wufeng_Corridor_Root");
            var alignment = root.AddComponent<RailwayCorridorAlignment>();
            alignment.ConfigureWufengCorridor();

            BuildMultiTileTerrain(root.transform, worldMats);
            CorridorTrackMeshGenerator.BuildAllTracks(root.transform, alignment, trackMats);
            BuildCanonEngineeringWorks(root.transform, alignment, worldMats, matLookup);
            BuildTelegraphPolesAndMarkers(root.transform, alignment, worldMats, matLookup);
            BuildForestAndTeaTerraces(root.transform, alignment, matLookup);
            BuildStylizedMeadowAndFlowers(root.transform, alignment, worldMats);
            SpawnCuttingRockOutcrops(root.transform, alignment, matLookup);
            WufengStationBuilder.BuildAll(root.transform, alignment, worldMats, matLookup);

            ConfigureLightingAndCamera(root.transform, alignment, worldMats);
            MergeTrainFromAtoScene(scene, root.transform, worldMats);
            EnsureSceneInBuildSettings(ScenePath);

            if (saveScene)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"WUFENG_CORRIDOR_BUILT span={alignment.RangeStart}..{alignment.RangeEnd} scene={ScenePath}");
        }

        // ------------------------------------------------------------------ 10 块 2 km x 2 km 流式 Terrain
        static void BuildMultiTileTerrain(Transform parent, WufengWorldMaterials.Bundle mats)
        {
            string metaPath = Path.Combine(TerrainAssetDir, "Wufeng_8km_Alignment.json");
            if (!File.Exists(metaPath))
                throw new FileNotFoundException($"Missing 8km terrain meta JSON: {metaPath}");

            var meta = JsonUtility.FromJson<AlignmentMeta>(File.ReadAllText(metaPath));
            var layers = WufengWorldMaterials.EnsureTerrainLayers();
            var terrainMat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { name = "Wufeng_URP_Terrain_Lit" };
            var detailProtos = BuildSolid3DGrassPrototypes(mats.terrainGrass3D);

            var terRoot = new GameObject("Corridor_Terrain_Root");
            terRoot.transform.SetParent(parent, false);
            var streamer = terRoot.AddComponent<CorridorTerrainStreamer>();
            var entries = new List<CorridorTerrainStreamer.TileEntry>();

            int hRes = meta.tileHeightRes;
            int sRes = meta.tileSplatRes;
            float tileSize = meta.tileSizeM;
            float hScale = meta.heightScale;

            foreach (var tm in meta.activeTiles)
            {
                string rawPath = Path.Combine(TerrainAssetDir, $"Tile_{tm.tx}_{tm.tz}_DEM.raw");
                string splatPath = Path.Combine(TerrainAssetDir, $"Tile_{tm.tx}_{tm.tz}_Splat.png");
                byte[] rawBytes = File.ReadAllBytes(rawPath);
                if (rawBytes.Length != hRes * hRes * 2)
                    throw new InvalidDataException($"Unexpected DEM size in {rawPath}: {rawBytes.Length}");

                float[,] heights = new float[hRes, hRes];
                for (int iz = 0; iz < hRes; iz++)
                for (int ix = 0; ix < hRes; ix++)
                {
                    int idx = (iz * hRes + ix) * 2;
                    ushort v = (ushort)(rawBytes[idx] | (rawBytes[idx + 1] << 8));
                    heights[iz, ix] = v / 65535f;
                }

                var splatTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                ImageConversion.LoadImage(splatTex, File.ReadAllBytes(splatPath));
                var px = splatTex.GetPixels32();
                float[,,] alphamaps = new float[sRes, sRes, 4];
                for (int iz = 0; iz < sRes; iz++)
                {
                    // Pillow row 0 (top of PNG) = iz=0; Unity Texture2D.GetPixels32 row 0 = bottom of PNG
                    int texRow = (sRes - 1) - iz;
                    for (int ix = 0; ix < sRes; ix++)
                    {
                        Color32 c = px[texRow * sRes + ix];
                        float r = c.r, g = c.g, b = c.b, a = c.a;
                        float sum = Mathf.Max(1e-4f, r + g + b + a);
                        alphamaps[iz, ix, 0] = r / sum;
                        alphamaps[iz, ix, 1] = g / sum;
                        alphamaps[iz, ix, 2] = b / sum;
                        alphamaps[iz, ix, 3] = a / sum;
                    }
                }
                UnityEngine.Object.DestroyImmediate(splatTex);

                string tdPath = $"{TerrainAssetDir}TerrainData_Tile_{tm.tx}_{tm.tz}.asset";
                var td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
                if (td == null)
                {
                    td = new TerrainData();
                    AssetDatabase.CreateAsset(td, tdPath);
                }
                td.heightmapResolution = hRes;
                td.size = new Vector3(tileSize, hScale, tileSize);
                td.SetHeights(0, 0, heights);
                td.terrainLayers = layers;
                td.alphamapResolution = sRes;
                td.SetAlphamaps(0, 0, alphamaps);
                if (detailProtos != null && detailProtos.Length > 0)
                    PopulateSolid3DGrassDetails(td, detailProtos, alphamaps, sRes);
                EditorUtility.SetDirty(td);

                var go = Terrain.CreateTerrainGameObject(td);
                go.name = $"Terrain_Tile_{tm.tx}_{tm.tz}";
                go.transform.SetParent(terRoot.transform, false);
                go.transform.position = new Vector3(tm.originX, meta.baseY, tm.originZ);

                var ter = go.GetComponent<Terrain>();
                ter.materialTemplate = terrainMat;
                ter.drawInstanced = true;
                ter.allowAutoConnect = true;
                ter.groupingID = 0;
                ter.heightmapPixelError = 4f;
                ter.shadowCastingMode = ShadowCastingMode.Off;
                ter.detailObjectDistance = 180f;
                ter.detailObjectDensity = 1.0f;

                var hz = go.AddComponent<WorldHazardCollider>();
                hz.kind = WorldHazardKind.TerrainEmbankment;

                entries.Add(new CorridorTerrainStreamer.TileEntry { tx = tm.tx, tz = tm.tz, tileSizeM = tileSize, terrain = ter });
            }

            streamer.SetTiles(entries);
            AssetDatabase.SaveAssets();
        }

        static DetailPrototype[] BuildSolid3DGrassPrototypes(Material grassMat)
        {
            if (grassMat == null) return null;
            var specs = new[]
            {
                (fbx: "WF_Grass_Cluster_3D", prefab: "WF_Grass_3D_Instanced", minW: 0.85f, maxW: 1.45f, minH: 0.85f, maxH: 1.35f),
                (fbx: "WF_Grass_Cluster_Tall_3D", prefab: "WF_Grass_Tall_3D_Instanced", minW: 0.90f, maxW: 1.50f, minH: 0.95f, maxH: 1.55f),
            };
            var list = new List<DetailPrototype>();
            foreach (var sp in specs)
            {
                var fbxGo = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}{sp.fbx}.fbx");
                var mesh = fbxGo != null ? fbxGo.GetComponentInChildren<MeshFilter>(true)?.sharedMesh : null;
                if (mesh == null) continue;

                string prefabPath = $"{ModelDir}{sp.prefab}.prefab";
                var temp = new GameObject(sp.prefab);
                temp.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = temp.AddComponent<MeshRenderer>();
                int subCount = Mathf.Max(1, mesh.subMeshCount);
                var mats = new Material[subCount];
                for (int i = 0; i < subCount; i++) mats[i] = grassMat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                UnityEngine.Object.DestroyImmediate(temp);
                if (prefab == null) continue;

                list.Add(new DetailPrototype
                {
                    prototype = prefab,
                    usePrototypeMesh = true,
                    renderMode = DetailRenderMode.VertexLit,
                    useInstancing = true,
                    alignToGround = 0.35f,
                    minWidth = sp.minW,
                    maxWidth = sp.maxW,
                    minHeight = sp.minH,
                    maxHeight = sp.maxH,
                    healthyColor = new Color(0.95f, 1.00f, 0.92f),
                    dryColor = new Color(0.84f, 0.86f, 0.66f),
                    noiseSpread = 0.15f,
                    holeEdgePadding = 0f,
                });
            }
            return list.ToArray();
        }

        static void PopulateSolid3DGrassDetails(TerrainData td, DetailPrototype[] protos, float[,,] alphamaps, int sRes)
        {
            const int dRes = 256;
            td.SetDetailResolution(dRes, 16);
            td.detailPrototypes = protos;

            var layer0 = new int[dRes, dRes];
            var layer1 = new int[dRes, dRes];
            for (int iz = 0; iz < dRes; iz++)
            {
                float v = (iz + 0.5f) / dRes;
                int sz = Mathf.Clamp(Mathf.FloorToInt(v * sRes), 0, sRes - 1);
                for (int ix = 0; ix < dRes; ix++)
                {
                    float u = (ix + 0.5f) / dRes;
                    int sx = Mathf.Clamp(Mathf.FloorToInt(u * sRes), 0, sRes - 1);

                    float gravel = alphamaps[sz, sx, 3];
                    float rock = alphamaps[sz, sx, 2];
                    if (gravel > 0.22f || rock > 0.45f) continue;
                    if (td.GetSteepness(u, v) > 35f) continue;

                    float grassW = alphamaps[sz, sx, 0];
                    float teaW = alphamaps[sz, sx, 1];
                    int c0 = Mathf.RoundToInt(Mathf.Clamp01(grassW * 0.95f + teaW * 0.45f) * 7f);
                    int c1 = Mathf.RoundToInt(Mathf.Clamp01(grassW * 0.75f) * 4f);
                    layer0[iz, ix] = c0;
                    if (protos.Length > 1) layer1[iz, ix] = c1;
                }
            }
            td.SetDetailLayer(0, 0, 0, layer0);
            if (protos.Length > 1)
                td.SetDetailLayer(0, 0, 1, layer1);
        }

        // ------------------------------------------------------------------ 8.32 km 全线工务/排水/标志细节
        static void BuildCanonEngineeringWorks(Transform parent, RailwayCorridorAlignment alignment, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var civRoot = new GameObject("Lineside_Civil_Engineering");
            civRoot.transform.SetParent(parent, false);

            // 1. K2+100 欠超高弯道 (s = 1890..2350): 限速 45、曲线要素牌、解除限速、内侧挡土墙与框格护坡
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_Speed45", 1845.0, +2.65f, "Sign_Speed45_K1+845", faceForwardApproach: true);
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_CurveK2100", 1890.0, +2.65f, "Sign_Curve_K2+100", faceForwardApproach: true);
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_SpeedEnd", 2420.0, +2.65f, "Sign_SpeedEnd_K2+420", faceForwardApproach: true);

            for (double s = 1915.0; s <= 2335.0; s += 10.0)
            {
                var smp = alignment.SampleAt(s);
                Quaternion rot = Quaternion.LookRotation(-new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized, Vector3.up);
                Vector3 wallPos = smp.Position + smp.Right * 4.55f;
                wallPos.y = Mathf.Min(smp.Position.y - 0.50f, SampleTerrainHeight(wallPos) - 0.12f);
                SpawnWorldAsset("WF_Retaining_Wall_10m", civRoot.transform, $"K2_RetainingWall_{(int)s}", wallPos, rot, matLookup, true, true, WorldHazardKind.RetainingWall);

                if (((int)Math.Round(s)) % 20 == 5)
                {
                    Vector3 toe = smp.Position + smp.Right * 5.85f;
                    float hToe = SampleTerrainHeight(toe);
                    float hTop = SampleTerrainHeight(toe + smp.Right * 4.5f);
                    if (hTop - hToe >= 1.85f)
                    {
                        toe.y = hToe - 0.15f;
                        SpawnWorldAsset("WF_Lattice_Slope_10m", civRoot.transform, $"K2_LatticeSlope_{(int)s}", toe, rot, matLookup, true, false);
                    }
                }
            }

            // 2. K3+500 渗水冲沟 + 村道平交道口 + 三块压沟石 + 前后鸣笛标
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_Whistle", 3250.0, +2.65f, "Sign_Whistle_K3+250", true);
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_Whistle", 3750.0, -2.65f, "Sign_Whistle_K3+750", false);
            BuildRuralCrossing(civRoot.transform, alignment, 3500.0, "K3500_Gully_Crossing", mats, matLookup, isGullySite: true);

            // 3. K5+200 接头病害 + 现浇水泥箱涵 + 地形贴合动态山涧溪流 + 溪石 + 滑坡挡墙 + 道班房 + 轨料架
            var sCul = alignment.SampleAt(alignment.CulvertS);
            Quaternion rotCul = Quaternion.LookRotation(-new Vector3(sCul.Forward.x, 0f, sCul.Forward.z).normalized, Vector3.up);
            SpawnWorldAsset("WF_Cement_Culvert", civRoot.transform, "K5200_Cement_Culvert", sCul.Position, rotCul, matLookup, true, true, WorldHazardKind.CulvertWall);

            var creekPts = new List<(Vector3 pos, float halfWidth, float turb)>();
            for (float u = 96f; u >= -88f; u -= 2.0f) // +96m(上游+Right) 流向 -88m(下游-Right)
            {
                float bend = 55f * Mathf.Sin(u * 0.0055f) * SmoothStep01(45f, 180f, Mathf.Abs(u));
                Vector3 xz = sCul.Position + sCul.Right * u + sCul.Forward * bend;
                float culvertBedY = Mathf.Lerp(sCul.Position.y - 3.24f, sCul.Position.y - 3.02f, Mathf.InverseLerp(-8f, 8f, u));
                float terBedY = SampleTerrainHeight(xz) + 0.24f;
                float inCul = 1f - SmoothStep01(5.0f, 14.0f, Mathf.Abs(u));
                xz.y = Mathf.Lerp(terBedY, culvertBedY, inCul);
                float hw = Mathf.Lerp(2.30f, 1.55f, inCul);
                float turb = (Mathf.Abs(u) > 4.5f && Mathf.Abs(u) < 12.0f) ? 0.94f : (Mathf.Abs(u + 16f) < 4.5f ? 0.88f : 0.40f);
                creekPts.Add((xz, hw, turb));
            }
            BuildCreekStreamRibbon(civRoot.transform, "K5200_Culvert_Stream", creekPts, mats.creekWater);

            foreach (var (uBoulder, latF, scB) in new[] { (11f, 0.7f, 0.45f), (-11f, 0.85f, 0.52f), (-18f, -0.75f, 0.58f), (-27f, 0.90f, 0.48f) })
            {
                float bend = 55f * Mathf.Sin(uBoulder * 0.0055f) * SmoothStep01(45f, 180f, Mathf.Abs(uBoulder));
                Vector3 bp = sCul.Position + sCul.Right * uBoulder + sCul.Forward * (bend + latF);
                bp.y = SampleTerrainHeight(bp) + 0.08f;
                var bGo = SpawnWorldAsset("WF_Rock_Outcrop_A", civRoot.transform, $"K5200_CreekBoulder_{(int)uBoulder}",
                    bp, Quaternion.Euler(0f, uBoulder * 23f, 0f), matLookup, true, false);
                bGo.transform.localScale = Vector3.one * scB;
            }

            // K2+100 与 K3+500 上坡路堑趾部 3D 露头岩体
            for (double s = 1875.0; s <= 2335.0; s += 38.0)
            {
                var sR = alignment.SampleAt(s);
                Vector3 rp = sR.Position + sR.Right * 6.8f;
                rp.y = SampleTerrainHeight(rp) - 0.35f;
                string rockAsset = ((int)(s / 38.0) % 2 == 0) ? "WF_Rock_Outcrop_A" : "WF_Rock_Outcrop_B";
                Quaternion rRot = Quaternion.Euler(0f, (float)((s * 0.7) % 360.0), 0f);
                var rockGo = SpawnWorldAsset(rockAsset, civRoot.transform, $"K2100_RockOutcrop_{(int)s}", rp, rRot, matLookup, true, false);
                rockGo.transform.localScale = new Vector3(1.1f, 0.85f, 1.0f);
            }

            for (double s = 5115.0; s <= 5175.0; s += 10.0)
            {
                var smp = alignment.SampleAt(s);
                Quaternion rW = Quaternion.LookRotation(-new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized, Vector3.up);
                SpawnWorldAsset("WF_Retaining_Wall_10m", civRoot.transform, $"K5_LandslideWall_{(int)s}", smp.Position + smp.Right * 3.35f + Vector3.up * (-0.50f), rW, matLookup, true, true, WorldHazardKind.RetainingWall);
            }

            var sHut = alignment.SampleAt(5236.0);
            Vector3 hutPos = sHut.Position + sHut.Right * (-7.8f);
            hutPos.y = SampleTerrainHeight(hutPos);
            Quaternion rotHut = Quaternion.LookRotation(-new Vector3(sHut.Forward.x, 0f, sHut.Forward.z).normalized, Vector3.up) * Quaternion.Euler(0f, 180f, 0f);
            SpawnWorldAsset("WF_Track_Gang_Hut", civRoot.transform, "K5236_Track_Gang_Hut", hutPos, rotHut, matLookup, true, true, WorldHazardKind.SolidStructure);

            var sRack = alignment.SampleAt(5260.0);
            Vector3 rackPos = sRack.Position + sRack.Right * (-4.8f);
            rackPos.y = sRack.Position.y - 0.52f;
            Quaternion rotRack = Quaternion.LookRotation(-new Vector3(sRack.Forward.x, 0f, sRack.Forward.z).normalized, Vector3.up);
            SpawnWorldAsset("WF_Rail_Storage_Rack", civRoot.transform, "K5260_Rail_Storage_Rack", rackPos, rotRack, matLookup, true, true, WorldHazardKind.SolidStructure);

            // 4. K6+000 +12‰ 浅坡顶无守进山便道道口 + 坡度标 + 鸣笛标
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_GradeUp12", 5520.0, +2.65f, "Sign_GradeUp12_K5+520", true);
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_Whistle", 5750.0, +2.65f, "Sign_Whistle_K5+750", true);
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_Whistle", 6250.0, -2.65f, "Sign_Whistle_K6+250", false);

            var s6k = alignment.SampleAt(alignment.CrossingCrestS);
            Quaternion rot6k = Quaternion.LookRotation(-new Vector3(s6k.Forward.x, 0f, s6k.Forward.z).normalized, Vector3.up);
            SpawnWorldAsset("WF_Crossing_Unguarded", civRoot.transform, "K6000_Crest_Crossing", s6k.Position, rot6k, matLookup, true, false);
            BuildTerrainConformingRoadRibbon(civRoot.transform, "K6000_Firewood_Road", s6k, 28f, 3.6f, mats.dirtRoad);

            // 5. K6+860 坡度标 +7‰ 与道岔扳道器/警冲标
            SpawnSignAt(alignment, civRoot.transform, matLookup, "WF_Wayside_Sign_GradeUp7", 6820.0, +2.65f, "Sign_GradeUp7_K6+820", true);

            foreach (var siding in alignment.Sidings)
            {
                foreach (double swS in siding.deadEndAtEnd ? new[] { siding.startS } : new[] { siding.startS, siding.endS })
                {
                    var sw = alignment.SampleAt(swS);
                    Quaternion rSw = Quaternion.LookRotation(-new Vector3(sw.Forward.x, 0f, sw.Forward.z).normalized, Vector3.up);
                    float sgn = siding.lateralOffset >= 0 ? 1f : -1f;
                    SpawnWorldAsset("WF_Switch_Stand_Weighted", civRoot.transform, $"SwitchStand_{siding.id}_{(int)swS}",
                        sw.Position + sw.Right * (sgn * 2.15f), rSw, matLookup, true, false);
                    // 警冲标：岔后两股线间净距 ~3.8m 处
                    var fS = alignment.SampleAt(swS + (swS == siding.startS ? 22.0 : -22.0));
                    Quaternion rF = Quaternion.LookRotation(-new Vector3(fS.Forward.x, 0f, fS.Forward.z).normalized, Vector3.up);
                    SpawnWorldAsset("WF_Fouling_Marker", civRoot.transform, $"FoulingMarker_{siding.id}_{(int)swS}",
                        fS.Position + fS.Right * (sgn * 2.0f) + Vector3.up * (-0.12f), rF, matLookup, true, false);
                }
            }
        }

        static void SpawnSignAt(
            RailwayCorridorAlignment align, Transform parent, Dictionary<string, Material> lookup,
            string fbxName, double s, float lat, string name, bool faceForwardApproach)
        {
            var smp = align.SampleAt(s);
            Vector3 pos = smp.Position + smp.Right * lat;
            pos.y = smp.Position.y - 0.50f;
            Quaternion rot = Quaternion.LookRotation(-new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized, Vector3.up);
            if (!faceForwardApproach) rot *= Quaternion.Euler(0f, 180f, 0f);
            SpawnWorldAsset(fbxName, parent, name, pos, rot, lookup, true, true, WorldHazardKind.BreakableSign, 1800f);
        }

        static void BuildRuralCrossing(Transform parent, RailwayCorridorAlignment align, double s, string name, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> lookup, bool isGullySite)
        {
            var smp = align.SampleAt(s);
            Quaternion rot = Quaternion.LookRotation(-new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized, Vector3.up);
            BuildTerrainConformingRoadRibbon(parent, name + "_Road", smp, 24f, 4.2f, mats.dirtRoad);

            SpawnWorldAsset("WF_Crossing_Unguarded", parent, name + "_Deck", smp.Position, rot, lookup, true, false);

            if (isGullySite)
            {
                // 三块压在冲沟口防止泥水冲上路基的大石块（还原 05 巡线情节）
                Vector3 mouthBase = smp.Position + smp.Right * 4.8f + smp.Forward * 6.0f;
                for (int i = 0; i < 3; i++)
                {
                    var st = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    st.name = $"CheckStone_{i}";
                    st.transform.SetParent(parent, false);
                    Vector3 sp = mouthBase + smp.Forward * ((i - 1) * 0.72f) + smp.Right * ((i % 2) * 0.35f);
                    sp.y = SampleTerrainHeight(sp) + 0.28f;
                    st.transform.position = sp;
                    st.transform.rotation = Quaternion.Euler(14f * i, 37f * i, 9f * i);
                    st.transform.localScale = new Vector3(0.85f, 0.52f, 0.72f);
                    st.GetComponent<Renderer>().sharedMaterial = mats.rockGorge;
                    UnityEngine.Object.DestroyImmediate(st.GetComponent<Collider>());
                }
                var gullyPts = new List<(Vector3 pos, float halfWidth, float turb)>();
                for (float u = 34f; u >= 4.0f; u -= 1.6f)
                {
                    float bendG = 1.45f * Mathf.Sin(u * 0.24f) + 0.55f * Mathf.Cos(u * 0.51f);
                    Vector3 gp = smp.Position + smp.Right * u + smp.Forward * (6.0f + bendG);
                    gp.y = SampleTerrainHeight(gp) + 0.14f;
                    float hwG = Mathf.Lerp(0.42f, 0.88f, Mathf.InverseLerp(34f, 4.0f, u));
                    float turbG = u < 9.5f ? 0.94f : 0.48f;
                    gullyPts.Add((gp, hwG, turbG));
                }
                BuildCreekStreamRibbon(parent, "K3500_Seepage_Ditch", gullyPts, mats.creekWater);

                float[] stoneUs = { 10f, 16f, 22f, 28f };
                for (int k = 0; k < stoneUs.Length; k++)
                {
                    float su = stoneUs[k];
                    float bendG = 1.45f * Mathf.Sin(su * 0.24f) + 0.55f * Mathf.Cos(su * 0.51f);
                    float bankOff = (k % 2 == 0) ? 0.55f : -0.55f;
                    Vector3 gsPos = smp.Position + smp.Right * su + smp.Forward * (6.0f + bendG + bankOff);
                    gsPos.y = SampleTerrainHeight(gsPos) - 0.04f;
                    string rockAsset = (k % 2 == 0) ? "WF_Rock_Outcrop_A" : "WF_Rock_Outcrop_B";
                    var gsGo = SpawnWorldAsset(rockAsset, parent, $"K3500_GullyStone_{k}",
                        gsPos, Quaternion.Euler(0f, su * 19f, 0f), lookup, true, false);
                    gsGo.transform.localScale = Vector3.one * (0.22f + k * 0.02f);
                }
            }
        }

        static void BuildTerrainConformingRoadRibbon(Transform parent, string name, CorridorTrackSample smp, float halfLength, float roadWidth, Material mat)
        {
            const int segments = 26;
            const int rows = segments + 1;
            Vector3 flatRight = new Vector3(smp.Right.x, 0f, smp.Right.z).normalized;
            Vector3 flatWidthDir = Vector3.Cross(Vector3.up, flatRight).normalized;
            float halfW = roadWidth * 0.5f;

            var verts = new Vector3[rows * 2];
            var uvs = new Vector2[rows * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i < rows; i++)
            {
                float frac = i / (float)segments;
                float lat = Mathf.Lerp(-halfLength, halfLength, frac);
                float blendTrack = 1f - SmoothStep01(2.3f, 6.2f, Mathf.Abs(lat));
                float uDist = lat + halfLength;

                for (int side = 0; side < 2; side++)
                {
                    float wOff = (side == 0) ? -halfW : halfW;
                    Vector3 p = smp.Position + flatRight * lat + flatWidthDir * wOff;
                    float terY = SampleTerrainHeight(p) + 0.06f;
                    float deckY = smp.Position.y - 0.12f;
                    p.y = Mathf.Lerp(terY, deckY, blendTrack);
                    int idx = i * 2 + side;
                    verts[idx] = p;
                    uvs[idx] = new Vector2(uDist * 0.35f, side);
                }
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int a0 = i * 2, a1 = a0 + 1;
                int b0 = (i + 1) * 2, b1 = b0 + 1;
                tris[ti++] = a0; tris[ti++] = b0; tris[ti++] = b1;
                tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = a1;
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void BuildCreekStreamRibbon(Transform parent, string name, List<(Vector3 pos, float halfWidth, float turb)> path, Material waterMat)
        {
            if (path.Count < 2) return;
            const int colsCount = 5;
            float[] depthProfile = { 0.0f, 0.72f, 1.0f, 0.72f, 0.0f };
            int n = path.Count;
            var verts = new Vector3[n * colsCount];
            var norms = new Vector3[n * colsCount];
            var tangs = new Vector4[n * colsCount];
            var uvs = new Vector2[n * colsCount];
            var cols = new Color[n * colsCount];
            var tris = new int[(n - 1) * (colsCount - 1) * 6];

            float distAcc = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 pPrev = path[Mathf.Max(0, i - 1)].pos;
                Vector3 pNext = path[Mathf.Min(n - 1, i + 1)].pos;
                Vector3 flowDir = pNext - pPrev;
                if (i > 0) distAcc += Vector3.Distance(path[i].pos, path[i - 1].pos);
                flowDir.y = 0f;
                if (flowDir.sqrMagnitude < 1e-6f) flowDir = Vector3.forward;
                flowDir.Normalize();
                Vector3 bankRight = Vector3.Cross(Vector3.up, flowDir).normalized;

                float hw = path[i].halfWidth;
                float turb = path[i].turb;
                for (int j = 0; j < colsCount; j++)
                {
                    float frac = j / (float)(colsCount - 1);
                    float lat = (frac * 2f - 1f) * hw;
                    int idx = i * colsCount + j;
                    verts[idx] = path[i].pos + bankRight * lat;
                    norms[idx] = Vector3.up;
                    tangs[idx] = new Vector4(flowDir.x, 0f, flowDir.z, 1f);
                    uvs[idx] = new Vector2(distAcc, frac);
                    cols[idx] = new Color(turb, depthProfile[j], 0f, 1f);
                }
            }

            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            {
                for (int j = 0; j < colsCount - 1; j++)
                {
                    int a0 = i * colsCount + j, a1 = a0 + 1;
                    int b0 = (i + 1) * colsCount + j, b1 = b0 + 1;
                    tris[ti++] = a0; tris[ti++] = b0; tris[ti++] = b1;
                    tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = a1;
                }
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTangents(tangs);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<CorridorCreekWater>().Bind(waterMat);
        }

        // ------------------------------------------------------------------ 木质通信电杆 + 公里/半公里标
        static void BuildTelegraphPolesAndMarkers(Transform parent, RailwayCorridorAlignment alignment, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var propRoot = new GameObject("Lineside_Telegraph_And_Markers");
            propRoot.transform.SetParent(parent, false);

            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
            Vector3 prevA = Vector3.zero, prevB = Vector3.zero;
            bool hasPrev = false;

            for (double s = -60; s <= 8140; s += 80)
            {
                if (Math.Abs(s - alignment.CulvertS) < 35.0) { hasPrev = false; continue; }
                var smp = alignment.SampleAt(s);
                float lat = (s >= -75 && s <= 155) ? -8.6f : (s >= 7915 && s <= 8105 ? -8.2f : -4.6f);
                Vector3 poleBase = smp.Position + smp.Right * lat;
                poleBase.y = SampleTerrainHeight(poleBase) - 0.15f;

                Vector3 flatFwd = new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized;
                Quaternion rot = Quaternion.LookRotation(-flatFwd, Vector3.up);
                SpawnWorldAsset("WF_Prop_TelegraphPole", propRoot.transform, $"Telegraph_Pole_{(int)s}", poleBase, rot, matLookup, true, true, WorldHazardKind.BreakablePole, 1400f);

                Vector3 wireA = poleBase + smp.Right * (-0.56f) + Vector3.up * 5.98f;
                Vector3 wireB = poleBase + smp.Right * 0.56f + Vector3.up * 5.98f;
                if (hasPrev)
                {
                    AddSagWire(propRoot.transform, prevA, wireA, mats.steelDark);
                    AddSagWire(propRoot.transform, prevB, wireB, mats.steelDark);
                }
                prevA = wireA;
                prevB = wireB;
                hasPrev = true;
            }

            // 公里/半公里水泥里程标（0.5 km .. 8.0 km）
            for (int s = 500; s <= 8000; s += 500)
            {
                if (s == 8000 || Math.Abs(s - alignment.CulvertS) < 25) continue;
                var smp = alignment.SampleAt(s);
                Vector3 mp = smp.Position + smp.Right * 2.45f;
                mp.y = smp.Position.y - 0.55f;
                Vector3 flatFwd = new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized;
                SpawnWorldAsset("WF_Km_Post", propRoot.transform, $"KM_Post_{s}", mp, Quaternion.LookRotation(-flatFwd, Vector3.up), matLookup, true, false);
                if (font != null)
                {
                    var txtObj = new GameObject($"KM_Text_{s}");
                    txtObj.transform.SetParent(propRoot.transform, false);
                    txtObj.transform.position = mp + flatFwd * (-0.08f) + Vector3.up * 0.85f;
                    txtObj.transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
                    var tm = txtObj.AddComponent<TextMesh>();
                    tm.font = font;
                    tm.text = $"K{s / 1000}+{s % 1000 / 100}";
                    tm.fontSize = 44;
                    tm.characterSize = 0.020f;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.color = Color.black;
                    var mr = txtObj.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = font.material;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static void AddSagWire(Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            const int segs = 3;
            Vector3 p0 = a;
            for (int k = 1; k <= segs; k++)
            {
                float t = k / (float)segs;
                float sag = 4f * t * (1f - t) * 0.34f;
                Vector3 p1 = Vector3.Lerp(a, b, t) + Vector3.down * sag;
                Vector3 d = p1 - p0;
                float len = d.magnitude;
                if (len > 0.01f)
                {
                    var seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    seg.name = "Telegraph_Wire";
                    seg.transform.SetParent(parent, false);
                    seg.transform.position = (p0 + p1) * 0.5f;
                    seg.transform.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
                    seg.transform.localScale = new Vector3(0.018f, len * 0.5f, 0.018f);
                    var r = seg.GetComponent<Renderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    UnityEngine.Object.DestroyImmediate(seg.GetComponent<Collider>());
                }
                p0 = p1;
            }
        }

        // ------------------------------------------------------------------ 组合多变体 Blender 林木、灌木与沿等高线茶垄（严控 8.32 km 帧率与净空）
        static void BuildForestAndTeaTerraces(Transform parent, RailwayCorridorAlignment alignment, Dictionary<string, Material> matLookup)
        {
            var forestRoot = new GameObject("Corridor_Forest_And_Tea");
            forestRoot.transform.SetParent(parent, false);

            GameObject[] pineModels =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Pine_A.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Pine.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Pine_B.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Pine.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Pine_C.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Pine.fbx"),
            };
            GameObject[] leafModels =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Broadleaf_A.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Broadleaf.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Broadleaf_B.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Broadleaf.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Broadleaf_C.fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tree_Broadleaf.fbx"),
            };
            GameObject[] shrubModels =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Shrub_A.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Shrub_B.fbx"),
            };
            var teaModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}WF_Tea_Row_8m.fbx");

            var pineBatch = new List<(Matrix4x4 xform, GameObject model)>();
            var leafBatch = new List<(Matrix4x4 xform, GameObject model)>();
            var shrubBatch = new List<(Matrix4x4 xform, GameObject model)>();
            var teaBatch = new List<(Matrix4x4 xform, GameObject model)>();

            var rnd = new System.Random(20261129);
            for (double s = -80; s <= 8120; s += 26)
            {
                for (int k = 0; k < 6; k++)
                {
                    float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                    float lat = side * (12.5f + (float)rnd.NextDouble() * 78f);

                    // 严格避让雾峰站、茶山站、道口、K5+200 涵洞溪谷和护坡茶垄带
                    if (s >= -85 && s <= 215 && Mathf.Abs(lat) < 32f) continue;
                    if (s >= 7890 && s <= 8120 && Mathf.Abs(lat) < 36f) continue;
                    if (Math.Abs(s - alignment.CulvertS) < 28 && Mathf.Abs(lat) < 22f) continue;
                    if (Math.Abs(s - alignment.CrossingGullyS) < 25 && Mathf.Abs(lat) < 18f) continue;

                    double ss = s + (rnd.NextDouble() - 0.5) * 24.0;
                    var s2 = alignment.SampleAt(ss);
                    Vector3 xz = s2.Position + s2.Right * lat;
                    if (SampleTerrainSlopeDeg(xz) > 29f) continue;
                    float gy = SampleTerrainHeight(xz) - 0.18f;
                    Vector3 rootP = new Vector3(xz.x, gy, xz.z);
                    float sxz = 0.80f + (float)rnd.NextDouble() * 0.65f;
                    float sy = sxz * (0.86f + (float)rnd.NextDouble() * 0.32f);
                    float tiltX = ((float)rnd.NextDouble() - 0.5f) * 9f;
                    float tiltZ = ((float)rnd.NextDouble() - 0.5f) * 9f;
                    Quaternion q = Quaternion.Euler(tiltX, (float)rnd.NextDouble() * 360f, tiltZ);
                    var mtx = Matrix4x4.TRS(rootP, q, new Vector3(sxz, sy, sxz));

                    bool isPine = ss > 2600 ? rnd.NextDouble() < 0.72 : rnd.NextDouble() < 0.52;
                    if (isPine)
                        pineBatch.Add((mtx, pineModels[rnd.Next(pineModels.Length)]));
                    else
                        leafBatch.Add((mtx, leafModels[rnd.Next(leafModels.Length)]));

                    // 在树根旁与路堤边坡自然簇生过渡灌木
                    if (rnd.NextDouble() < 0.65)
                    {
                        int shCount = 1 + rnd.Next(2);
                        for (int sb = 0; sb < shCount; sb++)
                        {
                            float sAng = (float)(rnd.NextDouble() * Math.PI * 2.0);
                            float sDist = 1.1f + (float)rnd.NextDouble() * 2.4f;
                            Vector3 sp = rootP + new Vector3(Mathf.Cos(sAng) * sDist, 0f, Mathf.Sin(sAng) * sDist);
                            sp.y = SampleTerrainHeight(sp) - 0.10f;
                            float shSc = 0.75f + (float)rnd.NextDouble() * 0.65f;
                            Quaternion sq = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                            var sm = shrubModels[rnd.Next(shrubModels.Length)];
                            if (sm != null) shrubBatch.Add((Matrix4x4.TRS(sp, sq, new Vector3(shSc, shSc * 0.9f, shSc)), sm));
                        }
                    }
                }
            }

            // 站点与线路两侧近景灌木带
            foreach (double s in new[] { -65.0, -40.0, 45.0, 95.0, 145.0, 3480.0, 3520.0, 5180.0, 5220.0, 7925.0, 7970.0, 8045.0, 8085.0 })
            {
                var smp = alignment.SampleAt(s);
                for (int k = 0; k < 5; k++)
                {
                    float side = k % 2 == 0 ? -1f : 1f;
                    float lat = side * (9.5f + (float)rnd.NextDouble() * 14f);
                    if (s >= -62 && s <= 62 && side > 0 && Mathf.Abs(lat) < 16f) continue;
                    if (s >= 7945 && s <= 8055 && side > 0 && Mathf.Abs(lat) < 16f) continue;
                    Vector3 sp = smp.Position + smp.Right * lat + smp.Forward * (((float)rnd.NextDouble() - 0.5f) * 14f);
                    if (SampleTerrainSlopeDeg(sp) > 26f) continue;
                    sp.y = SampleTerrainHeight(sp) - 0.10f;
                    float shSc = 0.8f + (float)rnd.NextDouble() * 0.6f;
                    var sm = shrubModels[rnd.Next(shrubModels.Length)];
                    if (sm != null) shrubBatch.Add((Matrix4x4.TRS(sp, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f), Vector3.one * shSc), sm));
                }
            }

            // 沿 K2+000..K2+800、K6+600..K8+150 上坡面铺设层叠茶垄
            foreach (var (sA, sB, tiers) in new[] { (1950.0, 2320.0, 3), (6850.0, 7250.0, 3), (7880.0, 8140.0, 4) })
            {
                for (double s = sA; s <= sB; s += 7.8)
                {
                    var smp = alignment.SampleAt(s);
                    Vector3 flatFwd = new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized;
                    Quaternion rot = Quaternion.LookRotation(-flatFwd, Vector3.up);
                    for (int t = 0; t < tiers; t++)
                    {
                        float lat = (sA > 7800 ? 15.5f : 11.5f) + t * 4.2f;
                        Vector3 p = smp.Position + smp.Right * lat;
                        p.y = SampleTerrainHeight(p) - 0.18f;
                        teaBatch.Add((Matrix4x4.TRS(p, rot, Vector3.one), teaModel));
                    }
                }
            }

            var meshyLushLods = LoadMeshyLodMeshes("WF_Meshy_Lush_Tree");
            var lushMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_Meshy_LushTree.mat");
            if (meshyLushLods.Length > 0 && lushMat != null)
            {
                var ltRoot = new GameObject("Meshy_LushTree_Forest");
                ltRoot.transform.SetParent(forestRoot.transform, false);
                float[] thresholds = meshyLushLods.Length == 3 ? new[] { 0.18f, 0.06f, 0.01f } : new[] { 0.06f, 0.01f };
                foreach (var (xf, _) in pineBatch)
                {
                    SpawnMeshyLodInstance(ltRoot.transform, "Lush_Tree", xf.GetColumn(3), xf.rotation, xf.lossyScale,
                        meshyLushLods, thresholds, lushMat, castShadowLod0: true);
                }
            }
            else
            {
                EmitCombinedModelBatches(forestRoot.transform, "Forest_Pines", pineBatch, matLookup, true);
            }

            var meshyBroadleafLods = LoadMeshyLodMeshes("WF_Meshy_Broadleaf_Tree");
            var broadleafMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_Meshy_Broadleaf.mat");
            if (meshyBroadleafLods.Length > 0 && broadleafMat != null)
            {
                var blRoot = new GameObject("Meshy_Broadleaf_Forest");
                blRoot.transform.SetParent(forestRoot.transform, false);
                float[] thresholds = meshyBroadleafLods.Length == 3 ? new[] { 0.18f, 0.06f, 0.01f } : new[] { 0.06f, 0.01f };
                foreach (var (xf, _) in leafBatch)
                {
                    SpawnMeshyLodInstance(blRoot.transform, "Broadleaf_Tree", xf.GetColumn(3), xf.rotation, xf.lossyScale,
                        meshyBroadleafLods, thresholds, broadleafMat, castShadowLod0: true);
                }
            }
            else
            {
                EmitCombinedModelBatches(forestRoot.transform, "Forest_Broadleaf", leafBatch, matLookup, true);
            }

            EmitCombinedModelBatches(forestRoot.transform, "Forest_Shrubs", shrubBatch, matLookup, true);
            EmitCombinedModelBatches(forestRoot.transform, "Tea_Terraces_Combined", teaBatch, matLookup, true);
        }

        static void EmitCombinedModelBatches(Transform parent, string groupName, List<(Matrix4x4 xform, GameObject model)> items, Dictionary<string, Material> matLookup, bool shadows)
        {
            if (items.Count == 0) return;
            var byMat = new Dictionary<Material, List<CombineInstance>>();

            foreach (var (xf, model) in items)
            {
                if (model == null) continue;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<Renderer>();
                    var mesh = mf.sharedMesh;
                    if (mr == null || mesh == null) continue;
                    var srcMats = mr.sharedMaterials;
                    Matrix4x4 fullM = xf * mf.transform.localToWorldMatrix;

                    for (int sub = 0; sub < Math.Min(mesh.subMeshCount, srcMats.Length); sub++)
                    {
                        string key = WufengWorldMaterials.CleanSlotName(srcMats[sub] != null ? srcMats[sub].name : "");
                        if (!matLookup.TryGetValue(key, out var targetMat)) continue;
                        if (!byMat.TryGetValue(targetMat, out var list))
                        {
                            list = new List<CombineInstance>();
                            byMat[targetMat] = list;
                        }
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = fullM });
                    }
                }
            }

            foreach (var kv in byMat)
            {
                // 若顶点数过多可自动分块
                var combined = new Mesh { name = $"{groupName}_{kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                combined.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject($"{groupName}_{kv.Key.name}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = combined;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        static void ConfigureLightingAndCamera(Transform root, RailwayCorridorAlignment alignment, WufengWorldMaterials.Bundle mats)
        {
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;

            var sunObj = GameObject.Find("Directional Light") ?? new GameObject("Directional Light");
            var sun = sunObj.GetComponent<Light>() ?? sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;

            // Global URP Post-Processing Volume (ACES Filmic Tonemapping + Soft Warm Bloom + Color/WB Calibration)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostFxPath);
            }
            if (!profile.TryGet<Tonemapping>(out var tonemap)) tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.22f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1.0f, 0.96f, 0.92f));

            if (!profile.TryGet<ColorAdjustments>(out var colAdj)) colAdj = profile.Add<ColorAdjustments>(true);
            colAdj.postExposure.Override(-0.18f);
            colAdj.contrast.Override(7f);
            colAdj.saturation.Override(4f);

            if (!profile.TryGet<WhiteBalance>(out var wb)) wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);
            wb.tint.Override(2f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var atmosObj = new GameObject("Corridor_Atmosphere");
            atmosObj.transform.SetParent(root, false);
            var vol = atmosObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;

            var cam = Camera.main ?? new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.farClipPlane = 3200f;
            cam.nearClipPlane = 0.06f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            var urp = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;

            var atmos = atmosObj.AddComponent<CorridorAtmosphereController>();
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                if (l.name == "Warm_PointLight")
                    atmos.RegisterWarmLamp(l, l.intensity);
            }
            atmos.Configure(sun, cam, mats.animeSky, vol);
            atmos.SetHour(9.5f);

            foreach (var cw in root.GetComponentsInChildren<CorridorCreekWater>(true))
                cw.SyncAtmosphere();

            float top = RailwayCorridorAlignment.RailDatum + alignment.Stations[0].platformHeightAboveRail;
            cam.transform.SetPositionAndRotation(new Vector3(-4.2f, top + 2.3f, RailwayCorridorAlignment.ZOrigin + 24f),
                Quaternion.LookRotation(new Vector3(7.4f, top + 1.8f, RailwayCorridorAlignment.ZOrigin + 0.5f) - new Vector3(-4.2f, top + 2.3f, RailwayCorridorAlignment.ZOrigin + 24f)));

            if (cam.GetComponent<CorridorFreeWalkPreview>() == null)
                cam.gameObject.AddComponent<CorridorFreeWalkPreview>();
        }

        static void MergeTrainFromAtoScene(Scene targetScene, Transform corridorRoot, WufengWorldMaterials.Bundle mats)
        {
            const string atoPath = "Assets/Scenes/AtoLineClosedLoopGraded.unity";
            if (!File.Exists(atoPath))
                throw new FileNotFoundException($"Missing ATO train scene for merge: {atoPath}");

            var atoScene = EditorSceneManager.OpenScene(atoPath, OpenSceneMode.Additive);
            string[] moveNames =
            {
                "CabInterior_Blockout",
                "Car2_Intermediate",
                "Car3_Tail",
                "Rail_Motion_Controller",
                "Driver_View_Camera",
                "Ato_Hud",
                "Holo_Label_Cursor",
                "Mouse_Toy_Input",
                "Industrial_Review_Fill",
                "Interior_Review_Key",
            };

            var roots = atoScene.GetRootGameObjects();
            var toMove = new HashSet<string>(moveNames);
            GameObject railMotionGo = null;
            Camera driverCam = null;

            foreach (var go in roots)
            {
                if (!toMove.Contains(go.name)) continue;
                SceneManager.MoveGameObjectToScene(go, targetScene);
                if (go.name == "Rail_Motion_Controller") railMotionGo = go;
                if (go.name == "Driver_View_Camera") driverCam = go.GetComponent<Camera>();
            }
            EditorSceneManager.CloseScene(atoScene, true);

            if (railMotionGo == null)
                throw new InvalidOperationException("Failed to import Rail_Motion_Controller from AtoLineClosedLoopGraded");
            if (railMotionGo.GetComponent<WufengCorridorTrainBridge>() == null)
                railMotionGo.AddComponent<WufengCorridorTrainBridge>();

            if (driverCam != null)
            {
                foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (c != driverCam && c.gameObject.scene == targetScene)
                        UnityEngine.Object.DestroyImmediate(c.gameObject);
                }

                driverCam.tag = "MainCamera";
                driverCam.farClipPlane = 3500f;
                driverCam.nearClipPlane = 0.06f;
                driverCam.allowHDR = true;
                driverCam.clearFlags = CameraClearFlags.Skybox;
                var urp = driverCam.GetComponent<UniversalAdditionalCameraData>() ?? driverCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                urp.antialiasingQuality = AntialiasingQuality.High;

                var atmos = corridorRoot.GetComponentInChildren<CorridorAtmosphereController>(true);
                var vol = corridorRoot.GetComponentInChildren<Volume>(true);
                var sun = GameObject.Find("Directional Light")?.GetComponent<Light>();
                if (atmos != null && sun != null)
                {
                    atmos.Configure(sun, driverCam, mats.animeSky, vol);
                    atmos.SetHour(9.5f);
                }
            }
        }

        static void EnsureSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int idx = list.FindIndex(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                if (list[idx].enabled) return;
                list[idx].enabled = true;
            }
            else
            {
                list.Add(new EditorBuildSettingsScene(scenePath, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ------------------------------------------------------------------ 纯 3D 风格化草叶、立体油菜花与五瓣野花合批（零贴图、纯顶点色建模）
        static void BuildStylizedMeadowAndFlowers(Transform parent, RailwayCorridorAlignment alignment, WufengWorldMaterials.Bundle mats)
        {
            var root = new GameObject("Stylized_Meadow_And_Flowers");
            root.transform.SetParent(parent, false);

            var grassVerts = new List<Vector3>(); var grassNorms = new List<Vector3>(); var grassUvs = new List<Vector2>(); var grassCols = new List<Color>(); var grassTris = new List<int>();
            var rapeVerts = new List<Vector3>(); var rapeNorms = new List<Vector3>(); var rapeUvs = new List<Vector2>(); var rapeCols = new List<Color>(); var rapeTris = new List<int>();
            var flowerVerts = new List<Vector3>(); var flowerNorms = new List<Vector3>(); var flowerUvs = new List<Vector2>(); var flowerCols = new List<Color>(); var flowerTris = new List<int>();

            void Add3DBlade(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> col, List<int> t,
                Vector3 rootPos, Vector3 outDir, float height, float baseHalfW, float arch, Color cRoot, Color cTip)
            {
                Vector3 side = Vector3.Cross(Vector3.up, outDir).normalized;
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                Vector3 pMid = rootPos + outDir * (arch * 0.40f) + Vector3.up * (height * 0.55f);
                Vector3 pTip = rootPos + outDir * arch + Vector3.up * height;
                Vector3 norm = (Vector3.up * 0.72f + outDir * 0.28f).normalized;
                Color cMid = Color.Lerp(cRoot, cTip, 0.55f);

                int i = v.Count;
                v.Add(rootPos - side * baseHalfW); v.Add(rootPos + side * baseHalfW);
                v.Add(pMid + side * (baseHalfW * 0.55f)); v.Add(pMid - side * (baseHalfW * 0.55f));
                v.Add(pTip);

                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f));
                uv.Add(new Vector2(1f, 0.55f)); uv.Add(new Vector2(0f, 0.55f));
                uv.Add(new Vector2(0.5f, 1f));

                col.Add(cRoot); col.Add(cRoot); col.Add(cMid); col.Add(cMid); col.Add(cTip);
                for (int k = 0; k < 5; k++) n.Add(norm);

                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
                t.Add(i + 3); t.Add(i + 2); t.Add(i + 4);
            }

            void Add3DBudCluster(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> col, List<int> t,
                Vector3 center, float rad, float swayY, Color c)
            {
                int i = v.Count;
                v.Add(center + Vector3.up * rad);
                v.Add(center + Vector3.down * (rad * 0.85f));
                v.Add(center + Vector3.right * rad);
                v.Add(center + Vector3.forward * rad);
                v.Add(center + Vector3.left * rad);
                v.Add(center + Vector3.back * rad);

                n.Add(Vector3.up); n.Add(Vector3.down);
                n.Add((Vector3.right + Vector3.up * 0.4f).normalized);
                n.Add((Vector3.forward + Vector3.up * 0.4f).normalized);
                n.Add((Vector3.left + Vector3.up * 0.4f).normalized);
                n.Add((Vector3.back + Vector3.up * 0.4f).normalized);

                for (int k = 0; k < 6; k++)
                {
                    uv.Add(new Vector2(0.5f, swayY));
                    col.Add(k == 0 ? Color.Lerp(c, Color.white, 0.25f) : c);
                }

                for (int s = 0; s < 4; s++)
                {
                    int a = i + 2 + s;
                    int b = i + 2 + ((s + 1) % 4);
                    t.Add(i); t.Add(a); t.Add(b);
                    t.Add(i + 1); t.Add(b); t.Add(a);
                }
            }

            void Add3DGrassClump(Vector3 basePos, System.Random r)
            {
                Color cRoot = Color.Lerp(new Color(0.14f, 0.34f, 0.18f), new Color(0.22f, 0.40f, 0.20f), (float)r.NextDouble());
                Color cTip = Color.Lerp(new Color(0.38f, 0.78f, 0.30f), new Color(0.64f, 0.88f, 0.38f), (float)r.NextDouble());
                float baseYaw = (float)r.NextDouble() * 360f;
                for (int b = 0; b < 9; b++)
                {
                    float ang = (baseYaw + b * 40f + ((float)r.NextDouble() - 0.5f) * 26f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 offset = dir * (0.04f + (float)r.NextDouble() * 0.22f);
                    float h = 0.32f + (float)r.NextDouble() * 0.36f;
                    Add3DBlade(grassVerts, grassNorms, grassUvs, grassCols, grassTris,
                        basePos + offset, dir, h, 0.048f, 0.12f + (float)r.NextDouble() * 0.18f, cRoot, cTip);
                }
            }

            void Add3DRapeseedClump(Vector3 basePos, System.Random r)
            {
                Color cStemRoot = new Color(0.18f, 0.46f, 0.24f);
                Color cStemTip = new Color(0.36f, 0.72f, 0.30f);
                float baseYaw = (float)r.NextDouble() * 360f;

                for (int l = 0; l < 4; l++)
                {
                    float ang = (baseYaw + l * 90f + (float)r.NextDouble() * 30f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Add3DBlade(rapeVerts, rapeNorms, rapeUvs, rapeCols, rapeTris,
                        basePos + dir * 0.06f, dir, 0.24f + (float)r.NextDouble() * 0.12f, 0.055f, 0.16f, cStemRoot, cStemTip);
                }

                for (int s = 0; s < 3; s++)
                {
                    float ang = (baseYaw + s * 120f + 25f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 root = basePos + dir * (0.05f + (float)r.NextDouble() * 0.10f);
                    float h = 0.54f + (float)r.NextDouble() * 0.28f;
                    float arch = 0.10f + (float)r.NextDouble() * 0.12f;
                    Add3DBlade(rapeVerts, rapeNorms, rapeUvs, rapeCols, rapeTris,
                        root, dir, h, 0.024f, arch, cStemRoot, cStemTip);

                    Vector3 tip = root + dir * arch + Vector3.up * h;
                    Color gold = Color.Lerp(new Color(1.00f, 0.84f, 0.12f), new Color(1.00f, 0.96f, 0.38f), (float)r.NextDouble());
                    Add3DBudCluster(rapeVerts, rapeNorms, rapeUvs, rapeCols, rapeTris, tip, 0.095f, 1.0f, gold);
                    Add3DBudCluster(rapeVerts, rapeNorms, rapeUvs, rapeCols, rapeTris, tip + dir * 0.06f - Vector3.up * 0.07f, 0.070f, 0.90f, gold);
                    Add3DBudCluster(rapeVerts, rapeNorms, rapeUvs, rapeCols, rapeTris, tip - dir * 0.05f - Vector3.up * 0.11f, 0.065f, 0.84f, gold);
                }
            }

            void Add3DWildflowerClump(Vector3 basePos, System.Random r)
            {
                Color cStemRoot = new Color(0.18f, 0.45f, 0.28f);
                Color cStemTip = new Color(0.38f, 0.78f, 0.36f);
                Color[] petalChoices =
                {
                    new Color(0.98f, 0.98f, 0.95f),
                    new Color(0.56f, 0.82f, 1.00f),
                    new Color(1.00f, 0.68f, 0.84f),
                };
                Color petalCol = petalChoices[r.Next(petalChoices.Length)];
                float baseYaw = (float)r.NextDouble() * 360f;

                for (int b = 0; b < 4; b++)
                {
                    float ang = (baseYaw + b * 90f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Add3DBlade(flowerVerts, flowerNorms, flowerUvs, flowerCols, flowerTris,
                        basePos + dir * 0.05f, dir, 0.22f + (float)r.NextDouble() * 0.14f, 0.030f, 0.12f, cStemRoot, cStemTip);
                }

                for (int s = 0; s < 3; s++)
                {
                    float ang = (baseYaw + s * 120f + 18f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 root = basePos + dir * 0.06f;
                    float h = 0.34f + (float)r.NextDouble() * 0.20f;
                    float arch = 0.08f + (float)r.NextDouble() * 0.08f;
                    Add3DBlade(flowerVerts, flowerNorms, flowerUvs, flowerCols, flowerTris,
                        root, dir, h, 0.016f, arch, cStemRoot, cStemTip);

                    Vector3 head = root + dir * arch + Vector3.up * h;
                    Add3DBudCluster(flowerVerts, flowerNorms, flowerUvs, flowerCols, flowerTris,
                        head + Vector3.up * 0.015f, 0.032f, 1.0f, new Color(1.00f, 0.84f, 0.22f));
                    for (int p = 0; p < 5; p++)
                    {
                        float pa = (p * 72f + s * 25f) * Mathf.Deg2Rad;
                        Vector3 pDir = new Vector3(Mathf.Cos(pa), 0.18f, Mathf.Sin(pa)).normalized;
                        Add3DBlade(flowerVerts, flowerNorms, flowerUvs, flowerCols, flowerTris,
                            head, pDir, 0.035f, 0.022f, 0.068f, petalCol, Color.Lerp(petalCol, Color.white, 0.25f));
                    }
                }
            }

            var canolaLods = LoadMeshyLodMeshes("WF_Meshy_Canola_Bush");
            var canolaRoot = new GameObject("Meshy_Canola_Field");
            canolaRoot.transform.SetParent(root.transform, false);
            float[] canolaThresholds = canolaLods.Length >= 2 ? new[] { 0.10f, 0.015f } : new[] { 0.015f };

            var rng = new System.Random(20261201);
            var bands = new (double s0, double s1, double step, float minLat, float maxLat, int perRow)[]
            {
                (-75.0, 210.0, 1.9, 3.6f, 44.0f, 18),
                (3435.0, 3565.0, 2.6, 4.0f, 34.0f, 10),
                (5135.0, 5265.0, 2.6, 4.0f, 34.0f, 10),
                (7910.0, 8095.0, 2.1, 3.6f, 38.0f, 14),
            };

            foreach (var band in bands)
            {
                for (double s = band.s0; s <= band.s1; s += band.step)
                {
                    var smp = alignment.SampleAt(s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int k = 0; k < band.perRow; k++)
                        {
                            float latAbs = Mathf.Lerp(band.minLat, band.maxLat, (float)rng.NextDouble());
                            if (s >= -62.0 && s <= 62.0 && side > 0 && latAbs < 15.5f) continue;
                            if (s >= -68.0 && s <= 150.0 && side < 0 && latAbs < 8.5f) continue;
                            if (s >= 7945.0 && s <= 8055.0 && side > 0 && latAbs < 15.0f) continue;
                            if (s >= 7915.0 && s <= 8105.0 && side < 0 && latAbs < 7.8f) continue;

                            float fwdJitter = ((float)rng.NextDouble() - 0.5f) * (float)band.step;
                            Vector3 p = smp.Position + smp.Right * (side * latAbs) + smp.Forward * fwdJitter;
                            float slopeDeg = SampleTerrainSlopeDeg(p);
                            if (slopeDeg > 33f) continue;
                            p.y = SampleTerrainHeight(p) - 0.04f;

                            if (s < 170.0 && latAbs > 15.0f && side < 0 && slopeDeg <= 24f)
                            {
                                if (canolaLods.Length > 0 && mats.meshyCanola != null)
                                {
                                    // GPU-instanced + LODGroup Meshy 3D 油菜花丛（零场景 YAML 网格膨胀）
                                    if (k % 2 == 0)
                                    {
                                        float tiltX = ((float)rng.NextDouble() - 0.5f) * 10f;
                                        float tiltZ = ((float)rng.NextDouble() - 0.5f) * 10f;
                                        float scxz = 0.72f + (float)rng.NextDouble() * 0.42f;
                                        float scy = 0.78f + (float)rng.NextDouble() * 0.36f;
                                        SpawnMeshyLodInstance(canolaRoot.transform, "Canola_Bush",
                                            p - Vector3.up * 0.03f, Quaternion.Euler(tiltX, (float)rng.NextDouble() * 360f, tiltZ),
                                            new Vector3(scxz, scy, scxz), canolaLods, canolaThresholds, mats.meshyCanola, castShadowLod0: false);
                                    }
                                }
                                else
                                {
                                    for (int cl = 0; cl < 3; cl++)
                                    {
                                        Vector3 cp = p + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.15f, 0f, ((float)rng.NextDouble() - 0.5f) * 1.15f);
                                        cp.y = SampleTerrainHeight(cp) - 0.04f;
                                        Add3DRapeseedClump(cp, rng);
                                    }
                                }
                            }
                            else if (latAbs < 10.5f && rng.NextDouble() < 0.42)
                            {
                                for (int cl = 0; cl < 2; cl++)
                                {
                                    Vector3 cp = p + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.75f, 0f, ((float)rng.NextDouble() - 0.5f) * 0.75f);
                                    cp.y = SampleTerrainHeight(cp) - 0.04f;
                                    Add3DWildflowerClump(cp, rng);
                                }
                            }
                            else
                            {
                                int subCount = latAbs < 18f ? 3 : 2;
                                for (int gc = 0; gc < subCount; gc++)
                                {
                                    Vector3 gp = p + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.95f, 0f, ((float)rng.NextDouble() - 0.5f) * 0.95f);
                                    gp.y = SampleTerrainHeight(gp) - 0.04f;
                                    Add3DGrassClump(gp, rng);
                                }
                            }
                        }
                    }
                }
            }

            void EmitBatch(string name, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris, Material mat)
            {
                if (verts.Count == 0) return;
                var m = new Mesh { name = name + "_Mesh", indexFormat = IndexFormat.UInt32 };
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.SetColors(cols);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            EmitBatch("Meadow_Grass_Tufts", grassVerts, grassNorms, grassUvs, grassCols, grassTris, mats.meadowGrass);
            EmitBatch("Rapeseed_Gold_Fields", rapeVerts, rapeNorms, rapeUvs, rapeCols, rapeTris, mats.rapeseedGold);
            EmitBatch("Wildflower_Clusters", flowerVerts, flowerNorms, flowerUvs, flowerCols, flowerTris, mats.wildflowerMix);
        }

        static void SpawnCuttingRockOutcrops(Transform parent, RailwayCorridorAlignment alignment, Dictionary<string, Material> matLookup)
        {
            var rockRoot = new GameObject("Cutting_Rock_Outcrops");
            rockRoot.transform.SetParent(parent, false);
            var rng = new System.Random(20261203);

            var segments = new (double s0, double s1, double step)[]
            {
                (50.0, 260.0, 14.0),
                (2000.0, 2250.0, 16.0),
                (5120.0, 5280.0, 15.0),
            };

            foreach (var seg in segments)
            {
                for (double s = seg.s0; s <= seg.s1; s += seg.step)
                {
                    var smp = alignment.SampleAt(s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            float lat = side * (16f + (float)rng.NextDouble() * 34f);
                            Vector3 p = smp.Position + smp.Right * lat + smp.Forward * (((float)rng.NextDouble() - 0.5f) * 8f);
                            if (SampleTerrainSlopeDeg(p) < 21f) continue;

                            p.y = SampleTerrainHeight(p) - 0.45f;
                            string asset = (rng.NextDouble() < 0.55) ? "WF_Rock_Outcrop_A" : "WF_Rock_Outcrop_B";
                            Quaternion rot = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 14f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 14f);
                            var go = SpawnWorldAsset(asset, rockRoot.transform, $"Outcrop_{(int)s}_{side}_{k}", p, rot, matLookup, true, false);
                            if (go != null)
                            {
                                float sx = 1.15f + (float)rng.NextDouble() * 1.35f;
                                float sy = 0.85f + (float)rng.NextDouble() * 1.10f;
                                go.transform.localScale = new Vector3(sx, sy, sx * (0.85f + (float)rng.NextDouble() * 0.3f));
                            }
                        }
                    }
                }
            }
        }

        public static Mesh[] LoadMeshyLodMeshes(string fbxStem)
        {
            var list = new List<Mesh>();
            foreach (string tag in new[] { "_LOD0", "_LOD1", "_LOD2" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}MeshyFoliage/{fbxStem}{tag}.fbx");
                var m = go != null ? go.GetComponentInChildren<MeshFilter>(true)?.sharedMesh : null;
                if (m != null) list.Add(m);
            }
            if (list.Count == 0)
            {
                var fallback = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}MeshyFoliage/{fbxStem}.fbx");
                var m = fallback != null ? fallback.GetComponentInChildren<MeshFilter>(true)?.sharedMesh : null;
                if (m != null) list.Add(m);
            }
            return list.ToArray();
        }

        public static GameObject SpawnMeshyLodInstance(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale,
            Mesh[] lodMeshes, float[] lodThresholds, Material mat, bool castShadowLod0)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, rot);
            root.transform.localScale = scale;

            int count = Mathf.Min(lodMeshes.Length, lodThresholds.Length);
            var lods = new LOD[count];
            for (int i = 0; i < count; i++)
            {
                var child = new GameObject($"LOD{i}");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = lodMeshes[i];
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = (i == 0 && castShadowLod0) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                lods[i] = new LOD(lodThresholds[i], new Renderer[] { mr });
            }

            var group = root.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            group.SetLODs(lods);
            group.RecalculateBounds();
            return root;
        }
    }
}

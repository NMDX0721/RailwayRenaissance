using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 雾峰线 1:1 (8.32 km) 专属 PBR 材质、烘焙正典站牌/工务标贴图、4 层 TerrainLayer 与 FBX 材质映射中心。
    /// 绝不修改 Assets/Materials/ATO/。
    /// </summary>
    public static class WufengWorldMaterials
    {
        public const string TexDir = "Assets/Models/World/Textures/";
        public const string MeshyTexDir = "Assets/Textures/World/MeshyFoliage/";
        public const string MatDir = "Assets/Materials/World/";
        public const string LayerDir = "Assets/Materials/World/TerrainLayers/";

        public sealed class Bundle
        {
            public Material timberDark, fieldStoneA, fieldStoneB, fieldStoneC, roofTileA, roofTileB, roofTileC, tinPatch, mossPatch, paintBlue, paintBlueDark, lampGreen, mortar, paverA, paverB, paverC;   // station area parts (station_area.py)
            public Material extPlaster, stoneTrim, extGlass;
            public Material plasterWall;
            public Material jiangnanTile;
            public Material terracottaTile;
            public Material brickMasonry;
            public Material stoneBlock;
            public Material graniteMasonry;
            public Material platformConcrete;
            public Material tactileYellow;
            public Material timberWarm;
            public Material steelDark;
            public Material enamelBlue;
            public Material whitePaint;
            public Material redSignal;
            public Material greenSignal;
            public Material amberSignal;
            public Material lampWarm;
            public Material windowLit;
            public Material grassSlope;
            public Material teaFoliage;
            public Material teaFoliageDark;
            public Material rockGorge;
            public Material asphaltVillage;
            public Material dirtRoad;
            public Material waterStream;
            public Material sakuraPetal;
            public Material sakuraDeep;
            public Material pineNeedle;
            public Material broadleaf;
            public Material broadleafDark;
            public Material bark;
            public Material bambooBasket;
            public Material tunnelVoid;
            public Material trackRail;
            public Material trackSleeper;
            public Material trackFastener;
            public Material trackPad;
            public Material trackBallast;
            public Material creekWater;
            public Material animeSky;
            public Material meadowGrass;
            public Material rapeseedGold;
            public Material wildflowerMix;
            public Material meshyCanola;
            public Material meshySakura;
            public Material meshyBroadleaf;
            public Material meshyLushTree;
            public Material terrainGrass3D;
            public Material signWufeng;
            public Material signChashan;
            public Material signWufengWall;
            public Material timetable;
            public Material clockFace;
            public Material signWhistle;
            public Material signSpeed45;
            public Material signSpeedEnd;
            public Material signGradeUp12;
            public Material signGradeUp7;
            public Material signCurveK2100;
        }

        public static Bundle EnsureAll(bool forceRebuildTextures = false)
        {
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(LayerDir);

            // 导入并配置 Python 烘焙贴图与建筑 PBR 贴图
            ConfigureWorldTextures();

            EnsurePlasterTextures(forceRebuildTextures);
            EnsureTileTextures(forceRebuildTextures);
            EnsureMasonryTextures(forceRebuildTextures);
            EnsureConcreteTextures(forceRebuildTextures);
            EnsureTactileTextures(forceRebuildTextures);
            EnsureWoodTextures(forceRebuildTextures);
            EnsureTerrainTextures(forceRebuildTextures);

            var b = new Bundle
            {
                timberDark = LitSolid("Wufeng_TimberDark", new Color(0.27f, 0.16f, 0.10f), 0f, 0.14f),
                fieldStoneA = Grained(LitSolid("Wufeng_FieldStoneA", new Color(0.76f, 0.52f, 0.36f), 0f, 0.10f), 1.4f, 2.2f),
                fieldStoneB = Grained(LitSolid("Wufeng_FieldStoneB", new Color(0.62f, 0.41f, 0.30f), 0f, 0.10f), 1.4f, 2.2f),
                fieldStoneC = Grained(LitSolid("Wufeng_FieldStoneC", new Color(0.90f, 0.64f, 0.43f), 0f, 0.10f), 1.4f, 2.2f),
                roofTileA = LitSolid("Wufeng_RoofTileA", new Color(0.62f, 0.31f, 0.21f), 0f, 0.20f),
                roofTileB = LitSolid("Wufeng_RoofTileB", new Color(0.48f, 0.22f, 0.16f), 0f, 0.18f),
                roofTileC = LitSolid("Wufeng_RoofTileC", new Color(0.70f, 0.40f, 0.26f), 0f, 0.20f),
                tinPatch = LitSolid("Wufeng_TinPatch", new Color(0.50f, 0.48f, 0.45f), 0f, 0.32f),
                mossPatch = LitSolid("Wufeng_MossPatch", new Color(0.48f, 0.42f, 0.18f), 0f, 0.08f),
                paintBlue = LitSolid("Wufeng_PaintBlue", new Color(0.27f, 0.42f, 0.58f), 0f, 0.22f),
                paintBlueDark = LitSolid("Wufeng_PaintBlueDark", new Color(0.18f, 0.29f, 0.43f), 0f, 0.22f),
                lampGreen = LitSolid("Wufeng_LampGreen", new Color(0.13f, 0.28f, 0.23f), 0f, 0.30f),
                mortar = LitSolid("Wufeng_Mortar", new Color(0.34f, 0.28f, 0.24f), 0f, 0.06f),
                paverA = LitSolid("Wufeng_PaverA", new Color(0.50f, 0.42f, 0.38f), 0f, 0.10f),
                paverB = LitSolid("Wufeng_PaverB", new Color(0.43f, 0.36f, 0.35f), 0f, 0.10f),
                paverC = LitSolid("Wufeng_PaverC", new Color(0.56f, 0.47f, 0.40f), 0f, 0.10f),
                extPlaster = Grained(LitSolid("Wufeng_ExtPlaster", new Color(1.00f, 0.76f, 0.54f), 0f, 0.08f), 0.9f, 1.6f),
                stoneTrim = LitSolid("Wufeng_StoneTrim", new Color(0.82f, 0.58f, 0.40f), 0f, 0.12f),
                extGlass = Emissive("Wufeng_ExtGlass", new Color(0.62f, 0.38f, 0.16f), new Color(0.78f, 0.42f, 0.10f), 0.55f),
                plasterWall = LitTex("Wufeng_Plaster_Wall", "plaster", Color.white, 0f, 0.16f, 0.45f, Vector2.one * 1.5f),
                jiangnanTile = LitTex("Wufeng_Jiangnan_Tile", "tile", new Color(0.95f, 0.96f, 0.98f), 0f, 0.28f, 0.9f, new Vector2(2f, 2f)),
                terracottaTile = LitTex("Wufeng_Terracotta_Tile", "terracotta", Color.white, 0f, 0.24f, 1.1f, new Vector2(1.4f, 1.4f)),
                brickMasonry = LitTex("Wufeng_Brick_Masonry", "brick", Color.white, 0f, 0.10f, 1.0f, new Vector2(1.2f, 1.2f)),
                stoneBlock = LitTex("Wufeng_Stone_Block", "stone_block", Color.white, 0f, 0.11f, 1.05f, new Vector2(1.1f, 1.1f)),
                graniteMasonry = LitTex("Wufeng_Granite_Masonry", "masonry", Color.white, 0f, 0.20f, 0.85f, new Vector2(1.2f, 1.2f)),
                platformConcrete = LitTex("Wufeng_Platform_Concrete", "concrete", new Color(0.84f, 0.84f, 0.82f), 0f, 0.34f, 0.60f, new Vector2(1.2f, 1.2f)),
                tactileYellow = LitTex("Wufeng_Tactile_Yellow", "tactile", new Color(0.98f, 0.84f, 0.20f), 0f, 0.25f, 0.85f, new Vector2(1f, 2f)),
                timberWarm = LitTex("Wufeng_Timber_Warm", "wood", Color.white, 0f, 0.30f, 0.6f, Vector2.one * 1.2f),
                steelDark = LitSolid("Wufeng_Steel_Dark", new Color(0.20f, 0.23f, 0.27f), 0.72f, 0.46f),
                enamelBlue = LitSolid("Wufeng_Enamel_Blue", new Color(0.08f, 0.23f, 0.44f), 0.12f, 0.62f),
                whitePaint = LitSolid("Wufeng_White_Paint", new Color(0.92f, 0.91f, 0.87f), 0f, 0.25f),
                redSignal = Emissive("Wufeng_Red_Signal", new Color(0.78f, 0.11f, 0.09f), new Color(1.0f, 0.18f, 0.12f) * 2.1f, 0.65f),
                greenSignal = Emissive("Wufeng_Green_Signal", new Color(0.10f, 0.62f, 0.28f), new Color(0.16f, 1.0f, 0.42f) * 2.1f, 0.65f),
                amberSignal = Emissive("Wufeng_Amber_Signal", new Color(0.90f, 0.56f, 0.10f), new Color(1.0f, 0.66f, 0.15f) * 2.0f, 0.6f),
                lampWarm = Emissive("Wufeng_Lamp_Warm", new Color(1.0f, 0.90f, 0.70f), new Color(1.0f, 0.80f, 0.48f) * 2.6f, 0.4f),
                windowLit = Emissive("Wufeng_Window_Lit", new Color(0.24f, 0.28f, 0.30f), new Color(1.0f, 0.72f, 0.38f) * 0.72f, 0.82f),
                grassSlope = LitTex("Wufeng_Grass_Slope", "grass", new Color(1.05f, 1.12f, 0.96f), 0f, 0.08f, 0.55f, Vector2.one * 0.08f),
                teaFoliage = AnimeFoliageMat("Wufeng_Tea_Foliage", new Color(0.28f, 0.68f, 0.32f), new Color(0.12f, 0.32f, 0.28f), new Color(0.66f, 0.94f, 0.52f), 0.025f),
                teaFoliageDark = AnimeFoliageMat("Wufeng_Tea_Foliage_Dark", new Color(0.18f, 0.52f, 0.26f), new Color(0.08f, 0.24f, 0.24f), new Color(0.48f, 0.82f, 0.46f), 0.020f),
                rockGorge = LitTex("Wufeng_Rock_Gorge", "rock", new Color(0.82f, 0.82f, 0.84f), 0f, 0.16f, 0.95f, new Vector2(0.25f, 0.25f)),
                asphaltVillage = LitTex("Wufeng_Asphalt_Village", "concrete", new Color(0.32f, 0.33f, 0.34f), 0f, 0.14f, 0.5f, new Vector2(1f, 1f)),
                dirtRoad = LitTex("Wufeng_Dirt_Road", "ballast", new Color(0.66f, 0.58f, 0.48f), 0f, 0.06f, 0.75f, new Vector2(0.55f, 0.55f)),
                waterStream = WaterMat("Wufeng_Water_Stream"),
                sakuraPetal = AnimeFoliageMat("Wufeng_Sakura_Petal", new Color(1.00f, 0.78f, 0.86f), new Color(0.66f, 0.44f, 0.62f), new Color(1.00f, 0.92f, 0.95f), 0.045f),
                sakuraDeep = AnimeFoliageMat("Wufeng_Sakura_Deep", new Color(0.96f, 0.62f, 0.76f), new Color(0.56f, 0.34f, 0.54f), new Color(1.00f, 0.85f, 0.90f), 0.045f),
                pineNeedle = AnimeFoliageMat("Wufeng_Pine_Needle", new Color(0.18f, 0.62f, 0.44f), new Color(0.09f, 0.28f, 0.34f), new Color(0.52f, 0.92f, 0.72f), 0.040f),
                broadleaf = AnimeFoliageMat("Wufeng_Broadleaf", new Color(0.26f, 0.76f, 0.46f), new Color(0.12f, 0.36f, 0.38f), new Color(0.68f, 0.98f, 0.64f), 0.050f),
                broadleafDark = AnimeFoliageMat("Wufeng_Broadleaf_Dark", new Color(0.14f, 0.56f, 0.46f), new Color(0.08f, 0.25f, 0.34f), new Color(0.42f, 0.86f, 0.76f), 0.045f),
                bark = LitTex("Wufeng_Bark", "wood", new Color(0.55f, 0.48f, 0.42f), 0f, 0.08f, 0.9f, new Vector2(2f, 3f)),
                bambooBasket = LitTex("Wufeng_Bamboo_Basket", "wood", new Color(1.15f, 0.95f, 0.65f), 0f, 0.18f, 0.65f, new Vector2(2.5f, 2.5f)),
                tunnelVoid = LitSolid("Wufeng_Tunnel_Void", new Color(0.02f, 0.02f, 0.025f), 0f, 0.02f),
                trackRail = LitTex("Wufeng_Track_Rail", "rail", new Color(0.88f, 0.89f, 0.92f), 0.76f, 0.54f, 0.42f, new Vector2(1.0f, 0.4f)),
                trackSleeper = LitTex("Wufeng_Track_Sleeper", "sleeper", new Color(0.82f, 0.81f, 0.78f), 0f, 0.12f, 0.78f, new Vector2(1.0f, 1.0f)),
                trackFastener = LitSolid("Wufeng_Track_Fastener", new Color(0.24f, 0.25f, 0.28f), 0.72f, 0.36f),
                trackPad = LitSolid("Wufeng_Track_Pad", new Color(0.14f, 0.14f, 0.15f), 0.0f, 0.20f),
                trackBallast = LitTex("Wufeng_Track_Ballast", "ballast", new Color(0.80f, 0.78f, 0.74f), 0f, 0.08f, 1.25f, new Vector2(0.85f, 0.85f)),
                creekWater = CreekWaterMat("Wufeng_Creek_Water"),
                animeSky = AnimeSkyMat("Wufeng_Anime_Sky"),
                meadowGrass = AnimeFoliageMat("Wufeng_Meadow_Grass", new Color(0.98f, 1.00f, 0.94f), new Color(0.46f, 0.64f, 0.64f), new Color(0.84f, 1.00f, 0.66f), 0.085f, useVertexColor: true),
                rapeseedGold = AnimeFoliageMat("Wufeng_Rapeseed_Gold", new Color(1.00f, 1.00f, 0.96f), new Color(0.58f, 0.64f, 0.56f), new Color(1.00f, 0.98f, 0.72f), 0.075f, useVertexColor: true),
                wildflowerMix = AnimeFoliageMat("Wufeng_Wildflower_Mix", new Color(1.00f, 1.00f, 1.00f), new Color(0.52f, 0.60f, 0.68f), new Color(1.00f, 0.95f, 1.00f), 0.075f, useVertexColor: true),
                meshyCanola = MeshyFoliageMat("Wufeng_Meshy_Canola", "wf_meshy_canola_albedo.png", "wf_meshy_canola_normal.png", new Color(1.06f, 1.05f, 0.96f), 0.14f),
                meshySakura = MeshyFoliageMat("Wufeng_Meshy_Sakura", "wf_meshy_sakura_albedo.png", "wf_meshy_sakura_normal.png", new Color(1.06f, 1.03f, 1.04f), 0.14f),
                meshyBroadleaf = MeshyFoliageMat("Wufeng_Meshy_Broadleaf", "wf_meshy_broadleaf_albedo.png", "wf_meshy_broadleaf_normal.png", new Color(1.04f, 1.06f, 0.98f), 0.14f),
                meshyLushTree = MeshyFoliageMat("Wufeng_Meshy_LushTree", "wf_meshy_lushtree_albedo.png", "wf_meshy_lushtree_normal.png", new Color(1.03f, 1.05f, 0.99f), 0.14f),
                terrainGrass3D = AnimeFoliageMat("Wufeng_Terrain_Grass3D", new Color(0.46f, 0.72f, 0.28f), new Color(0.22f, 0.46f, 0.36f), new Color(0.80f, 0.95f, 0.50f), 0.060f),
                signWufeng = UnlitSignTex("Wufeng_Sign_Wufeng", "wf_sign_wufeng.png", 0.18f),
                signChashan = UnlitSignTex("Wufeng_Sign_Chashan", "wf_sign_chashan.png", 0.18f),
                signWufengWall = UnlitSignTex("Wufeng_Sign_Wufeng_Wall", "wf_sign_wufeng_wall.png", 0.14f),
                timetable = UnlitSignTex("Wufeng_Timetable", "wf_timetable.png", 0.16f),
                clockFace = UnlitSignTex("Wufeng_Clock_Face", "wf_clock_face.png", 0.22f),
                signWhistle = UnlitSignTex("Wufeng_Sign_Whistle", "wf_sign_whistle.png", 0.18f),
                signSpeed45 = UnlitSignTex("Wufeng_Sign_Speed45", "wf_sign_speed45.png", 0.18f),
                signSpeedEnd = UnlitSignTex("Wufeng_Sign_SpeedEnd", "wf_sign_speed_end.png", 0.18f),
                signGradeUp12 = UnlitSignTex("Wufeng_Sign_GradeUp12", "wf_sign_grade_up12.png", 0.18f),
                signGradeUp7 = UnlitSignTex("Wufeng_Sign_GradeUp7", "wf_sign_grade_up7.png", 0.18f),
                signCurveK2100 = UnlitSignTex("Wufeng_Sign_CurveK2100", "wf_sign_curve_k2100.png", 0.18f),
            };

            AssetDatabase.SaveAssets();
            return b;
        }

        public static Dictionary<string, Material> BuildMaterialLookup(Bundle b) => new(StringComparer.OrdinalIgnoreCase)
        {
            ["Mat_TimberDark"] = b.timberDark,
            ["Mat_FieldStoneA"] = b.fieldStoneA,
            ["Mat_FieldStoneB"] = b.fieldStoneB,
            ["Mat_FieldStoneC"] = b.fieldStoneC,
            ["Mat_RoofTileA"] = b.roofTileA,
            ["Mat_RoofTileB"] = b.roofTileB,
            ["Mat_RoofTileC"] = b.roofTileC,
            ["Mat_TinPatch"] = b.tinPatch,
            ["Mat_MossPatch"] = b.mossPatch,
            ["Mat_PaintBlue"] = b.paintBlue,
            ["Mat_PaintBlueDark"] = b.paintBlueDark,
            ["Mat_LampGreen"] = b.lampGreen,
            ["Mat_Mortar"] = b.mortar,
            ["Mat_PaverA"] = b.paverA,
            ["Mat_PaverB"] = b.paverB,
            ["Mat_PaverC"] = b.paverC,
            ["Mat_ExtPlaster"] = b.extPlaster,
            ["Mat_StoneTrim"] = b.stoneTrim,
            ["Mat_ExtGlass"] = b.extGlass,
            ["Mat_Granite"] = b.graniteMasonry,
            ["Mat_Plaster"] = b.plasterWall,
            ["Mat_Tile"] = b.jiangnanTile,
            ["Mat_Terracotta"] = b.terracottaTile,
            ["Mat_Brick"] = b.brickMasonry,
            ["Mat_StoneBlock"] = b.stoneBlock,
            ["Mat_Timber"] = b.timberWarm,
            ["Mat_Steel"] = b.steelDark,
            ["Mat_Concrete"] = b.platformConcrete,
            ["Mat_Tactile"] = b.tactileYellow,
            ["Mat_EnamelBlue"] = b.enamelBlue,
            ["Mat_WhitePaint"] = b.whitePaint,
            ["Mat_RedSignal"] = b.redSignal,
            ["Mat_GreenSignal"] = b.greenSignal,
            ["Mat_AmberSignal"] = b.amberSignal,
            ["Mat_LampWarm"] = b.lampWarm,
            ["Mat_WindowLit"] = b.windowLit,
            ["Mat_Bark"] = b.bark,
            ["Mat_SakuraLight"] = b.sakuraPetal,
            ["Mat_SakuraDeep"] = b.sakuraDeep,
            ["Mat_Pine"] = b.pineNeedle,
            ["Mat_Broadleaf"] = b.broadleaf,
            ["Mat_BroadleafDark"] = b.broadleafDark,
            ["Mat_Tea"] = b.teaFoliage,
            ["Mat_TeaDark"] = b.teaFoliageDark,
            ["Mat_Bamboo"] = b.bambooBasket,
            ["Mat_TunnelVoid"] = b.tunnelVoid,
            ["Mat_RockGorge"] = b.rockGorge,
            ["Mat_SignWufeng"] = b.signWufeng,
            ["Mat_SignChashan"] = b.signChashan,
            ["Mat_SignWufengWall"] = b.signWufengWall,
            ["Mat_Timetable"] = b.timetable,
            ["Mat_ClockFace"] = b.clockFace,
            ["Mat_SignWhistle"] = b.signWhistle,
            ["Mat_SignSpeed45"] = b.signSpeed45,
            ["Mat_SignSpeedEnd"] = b.signSpeedEnd,
            ["Mat_SignGradeUp12"] = b.signGradeUp12,
            ["Mat_SignGradeUp7"] = b.signGradeUp7,
            ["Mat_SignCurveK2100"] = b.signCurveK2100,
        };

        public static string CleanSlotName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return string.Empty;
            string s = rawName.Replace(" (Instance)", "").Trim();
            int dot = s.LastIndexOf('.');
            if (dot > 0 && int.TryParse(s[(dot + 1)..], out _))
                s = s[..dot];
            return s;
        }

        public static void ApplyWorldMaterials(GameObject instance, Dictionary<string, Material> lookup)
        {
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = CleanSlotName(mats[i] != null ? mats[i].name : string.Empty);
                    if (!lookup.TryGetValue(key, out var mapped) || mapped == null)
                        throw new InvalidOperationException($"Unmapped Blender material slot '{key}' on {instance.name}/{r.name}");
                    mats[i] = mapped;
                }
                r.sharedMaterials = mats;
            }
        }

        public static void ConfigureWorldModelImporters()
        {
            string[] readableTargets =
            {
                "WF_Tree_Pine.fbx", "WF_Tree_Pine_A.fbx", "WF_Tree_Pine_B.fbx", "WF_Tree_Pine_C.fbx",
                "WF_Tree_Broadleaf.fbx", "WF_Tree_Broadleaf_A.fbx", "WF_Tree_Broadleaf_B.fbx", "WF_Tree_Broadleaf_C.fbx",
                "WF_Shrub_A.fbx", "WF_Shrub_B.fbx", "WF_Tea_Row_8m.fbx"
            };
            foreach (string f in Directory.GetFiles("Assets/Models/World", "WF_*.fbx"))
            {
                string normPath = f.Replace('\\', '/');
                AssetDatabase.ImportAsset(normPath, ImportAssetOptions.Default);
                if (AssetImporter.GetAtPath(normPath) is not ModelImporter imp) continue;
                bool needReadable = Array.Exists(readableTargets, t => normPath.EndsWith(t, StringComparison.OrdinalIgnoreCase));
                bool dirty = false;
                if (needReadable && !imp.isReadable) { imp.isReadable = true; dirty = true; }
                if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    dirty = true;
                }
                if (imp.meshCompression != ModelImporterMeshCompression.Off) { imp.meshCompression = ModelImporterMeshCompression.Off; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        /// <summary>地形画风材质放在 Resources 里（带实例化），打包时着色器及其实例化变体不会被裁掉。</summary>
        static void EnsureAnimeTerrainMaterial()
        {
            EnsureAnimeRockMaterial();
            const string path = "Assets/Resources/Shaders/AnimeTerrain.mat";
            var shader = Shader.Find("RailwayRenaissance/AnimeTerrain");
            if (shader == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);

            const string grassPath = "Assets/Resources/Shaders/AnimeGrass.mat";
            var grass = Shader.Find("RailwayRenaissance/AnimeGrass");
            if (grass == null) return;
            var g = AssetDatabase.LoadAssetAtPath<Material>(grassPath);
            if (g == null) { g = new Material(grass); AssetDatabase.CreateAsset(g, grassPath); }
            else if (g.shader != grass) g.shader = grass;
            g.enableInstancing = true;
            EditorUtility.SetDirty(g);
        }

        /// <summary>岩石统一材质：同样放在 Resources 里带实例化。</summary>
        public static void EnsureAnimeRockMaterial()
        {
            const string path = "Assets/Resources/Shaders/AnimeRock.mat";
            var shader = Shader.Find("RailwayRenaissance/AnimeRock");
            if (shader == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
        }

        public static TerrainLayer[] EnsureTerrainLayers()
        {
            EnsureAnimeTerrainMaterial();
            return new[]
            {
                BuildLayer("TL_Grass_Meadow", $"{TexDir}wf_grass_base.png", $"{TexDir}wf_grass_nrm.png", new Vector2(9f, 9f), 1.55f, 0.02f),
                BuildLayer("TL_Tea_Hill_Loam", $"{TexDir}wf_tea_base.png", $"{TexDir}wf_tea_nrm.png", new Vector2(8f, 8f), 1.45f, 0.02f),
                BuildLayer("TL_Gorge_Rock", $"{TexDir}wf_rock_base.png", $"{TexDir}wf_rock_nrm.png", new Vector2(9f, 9f), 2.20f, 0.05f),
                BuildLayer("TL_River_Gravel", $"{TexDir}wf_ballast_base.png", $"{TexDir}wf_ballast_nrm.png", new Vector2(6f, 6f), 1.25f, 0.06f),
            };
        }

        static TerrainLayer BuildLayer(string name, string diffPath, string nrmPath, Vector2 tileSize, float nrmScale, float smooth)
        {
            string path = $"{LayerDir}{name}.terrainlayer";
            var tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (tl == null) { tl = new TerrainLayer(); AssetDatabase.CreateAsset(tl, path); }
            tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
            tl.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            tl.normalScale = nrmScale;
            tl.tileSize = tileSize;
            tl.metallic = 0f;
            tl.smoothness = smooth;
            tl.specular = Color.black;
            EditorUtility.SetDirty(tl);
            return tl;
        }

        static void ConfigureWorldTextures()
        {
            string[] clamp1024 = { "wf_sign_wufeng.png", "wf_sign_chashan.png", "wf_sign_wufeng_wall.png", "wf_timetable.png", "wf_clock_face.png",
                                   "wf_sign_whistle.png", "wf_sign_speed45.png", "wf_sign_speed_end.png", "wf_sign_grade_up12.png", "wf_sign_grade_up7.png", "wf_sign_curve_k2100.png" };
            foreach (string fn in clamp1024)
                ImportAndConfig(TexDir + fn, srgb: true, normal: false, clamp: true, maxSz: 1024);

            string[] repCol = { "wf_brick_base.png", "wf_terracotta_base.png", "wf_stone_block_base.png", "wf_ballast_base.png", "wf_sleeper_base.png", "wf_rail_base.png" };
            foreach (string fn in repCol)
                ImportAndConfig(TexDir + fn, srgb: true, normal: false, clamp: false, maxSz: 512);

            string[] repNrm = { "wf_brick_nrm.png", "wf_terracotta_nrm.png", "wf_stone_block_nrm.png", "wf_ballast_nrm.png", "wf_sleeper_nrm.png", "wf_rail_nrm.png", "wf_water_nrm.png" };
            foreach (string fn in repNrm)
                ImportAndConfig(TexDir + fn, srgb: false, normal: true, clamp: false, maxSz: 512);

            ImportAndConfig(MeshyTexDir + "wf_meshy_canola_albedo.png", srgb: true, normal: false, clamp: false, maxSz: 4096);
            ImportAndConfig(MeshyTexDir + "wf_meshy_canola_normal.png", srgb: false, normal: true, clamp: false, maxSz: 2048);
            ImportAndConfig(MeshyTexDir + "wf_meshy_sakura_albedo.png", srgb: true, normal: false, clamp: false, maxSz: 4096);
            ImportAndConfig(MeshyTexDir + "wf_meshy_sakura_normal.png", srgb: false, normal: true, clamp: false, maxSz: 2048);
            ImportAndConfig(MeshyTexDir + "wf_meshy_broadleaf_albedo.png", srgb: true, normal: false, clamp: false, maxSz: 4096);
            ImportAndConfig(MeshyTexDir + "wf_meshy_broadleaf_normal.png", srgb: false, normal: true, clamp: false, maxSz: 2048);
        }

        static void ImportAndConfig(string path, bool srgb, bool normal, bool clamp, int maxSz)
        {
            if (!File.Exists(path)) return;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.Default);
            if (AssetImporter.GetAtPath(path) is not TextureImporter imp) return;
            var targetType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var targetWrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (imp.textureType != targetType || imp.sRGBTexture != srgb || imp.wrapMode != targetWrap ||
                imp.maxTextureSize != maxSz || imp.anisoLevel != 16 || imp.filterMode != FilterMode.Trilinear ||
                Mathf.Abs(imp.mipMapBias) > 0.02f)
            {
                imp.textureType = targetType;
                imp.sRGBTexture = srgb;
                imp.wrapMode = targetWrap;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 16;
                imp.mipMapBias = 0f;
                imp.maxTextureSize = maxSz;
                imp.SaveAndReimport();
            }
        }

        static Material LitSolid(string name, Color color, float metallic, float smoothness)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Emissive(string name, Color baseCol, Color emission, float smoothness)
        {
            var m = LitSolid(name, baseCol, 0.05f, smoothness);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material WaterMat(string name)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", new Color(0.11f, 0.28f, 0.30f));
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}wf_water_nrm.png");
            m.SetTexture("_BumpMap", nrm);
            m.SetTextureScale("_BumpMap", new Vector2(14f, 4f));
            m.SetFloat("_BumpScale", 0.55f);
            m.SetFloat("_Metallic", 0.08f);
            m.SetFloat("_Smoothness", 0.90f);
            if (nrm != null) m.EnableKeyword("_NORMALMAP");
            m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material AnimeSkyMat(string name)
        {
            string path = MatDir + name + ".mat";
            var shader = Shader.Find("Railway/World/AnimeSky") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            m.SetFloat("_CloudCoverage", 0.48f);
            m.SetFloat("_CloudSpeed", 0.015f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MeshyFoliageMat(string name, string albedoFile, string normalFile, Color tint, float smoothness)
        {
            string path = MatDir + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(MeshyTexDir + albedoFile);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(MeshyTexDir + normalFile);
            m.SetTexture("_BaseMap", alb);
            m.SetTexture("_BumpMap", nrm);
            m.SetFloat("_BumpScale", 0.65f);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", 0.0f);
            m.SetFloat("_Smoothness", smoothness);
            if (nrm != null) m.EnableKeyword("_NORMALMAP");
            m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material AnimeFoliageMat(string name, Color lit, Color shadow, Color rim, float windAmp, bool useVertexColor = false)
        {
            string path = MatDir + name + ".mat";
            var shader = Shader.Find("Railway/World/AnimeFoliage") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            m.SetFloat("_UseVertexColor", useVertexColor ? 1f : 0f);
            m.SetColor("_BaseColor", lit);
            m.SetColor("_ShadowColor", shadow);
            m.SetColor("_RimColor", rim);
            m.SetFloat("_WindSpeed", 1.6f);
            m.SetFloat("_WindAmp", windAmp);
            m.SetFloat("_CelThreshold", 0.15f);
            m.SetFloat("_CelSoftness", 0.28f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material CreekWaterMat(string name)
        {
            string path = MatDir + name + ".mat";
            var shader = Shader.Find("Railway/World/CreekWater") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}wf_water_nrm.png");
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", nrm);
            if (m.HasProperty("_ShallowColor")) m.SetColor("_ShallowColor", new Color(0.16f, 0.42f, 0.40f, 0.62f));
            if (m.HasProperty("_DeepColor")) m.SetColor("_DeepColor", new Color(0.05f, 0.19f, 0.22f, 0.88f));
            if (m.HasProperty("_SkyReflectColor")) m.SetColor("_SkyReflectColor", new Color(0.56f, 0.72f, 0.90f, 1.0f));
            if (m.HasProperty("_FoamColor")) m.SetColor("_FoamColor", new Color(0.92f, 0.96f, 0.98f, 0.90f));
            if (m.HasProperty("_FlowSpeed")) m.SetFloat("_FlowSpeed", 1.15f);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.95f);
            if (m.HasProperty("_WaveAmp")) m.SetFloat("_WaveAmp", 0.022f);
            if (m.HasProperty("_SpecularPower")) m.SetFloat("_SpecularPower", 190f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material UnlitSignTex(string name, string fileName, float smoothness)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var col = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + fileName);
            m.SetTexture("_BaseMap", col);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            m.DisableKeyword("_EMISSION");
            m.SetFloat("_Metallic", 0.08f);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // 纯色材质只加一层表面颗粒（借用灰泥法线），不带受潮渐变的底图
        static Material Grained(Material m, float bumpScale, float tiling)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}wf_plaster_nrm.png"));
            m.SetTextureScale("_BaseMap", Vector2.one * tiling);
            m.SetFloat("_BumpScale", bumpScale);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material LitTex(string name, string stem, Color tint, float metallic, float smoothness, float bumpScale, Vector2 tiling)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var col = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}wf_{stem}_base.png");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}wf_{stem}_nrm.png");
            m.SetTexture("_BaseMap", col);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", nrm);
            m.SetTextureScale("_BumpMap", tiling);
            m.SetFloat("_BumpScale", bumpScale);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.EnableKeyword("_NORMALMAP");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- Legacy Procedural Texture Generators for grass/tea/rock/masonry/concrete/wood/plaster/tile ----
        static void EnsurePlasterTextures(bool force)
        {
            const int N = 256;
            if (!force && File.Exists(TexDir + "wf_plaster_base.png")) return;
            var h = new float[N * N]; var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float n = TileFbm(u * 6f, v * 6f, 6f, 11);
                float damp = Mathf.Clamp01(1f - v * 3.2f) * 0.25f;
                h[y * N + x] = n * 0.7f + Hash2(x, y, 17) * 0.12f;
                col[y * N + x] = Color.Lerp(new Color(0.91f, 0.86f, 0.76f) * (0.93f + 0.12f * n), new Color(0.56f, 0.54f, 0.46f), damp);
            }
            SavePair("plaster", N, col, h, 2.2f);
        }

        static void EnsureTileTextures(bool force)
        {
            const int N = 256;
            if (!force && File.Exists(TexDir + "wf_tile_base.png")) return;
            var h = new float[N * N]; var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float wave = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 16f);
                float row = Mathf.Repeat(v * 8f, 1f);
                h[y * N + x] = wave * 0.55f + (1f - row) * 0.35f;
                col[y * N + x] = Color.Lerp(new Color(0.18f, 0.20f, 0.23f), new Color(0.32f, 0.34f, 0.38f), wave) * (row < 0.12f ? 0.78f : 1.03f);
            }
            SavePair("tile", N, col, h, 4.5f);
        }

        static void EnsureMasonryTextures(bool force)
        {
            const int N = 256;
            if (!force && File.Exists(TexDir + "wf_masonry_base.png")) return;
            var h = new float[N * N]; var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                int ry = Mathf.FloorToInt(v * 6) % 6;
                float uSc = Mathf.Repeat(u + (ry % 2 == 1 ? 0.125f : 0f), 1f) * 4;
                int rx = Mathf.FloorToInt(uSc) % 4;
                float fu = uSc - Mathf.Floor(uSc), fv = v * 6 - Mathf.Floor(v * 6);
                bool mortar = fu < 0.06f || fu > 0.94f || fv < 0.09f || fv > 0.91f;
                float n = TileFbm(u * 8f, v * 8f, 8f, 53);
                h[y * N + x] = mortar ? 0.15f : 0.65f + 0.2f * n;
                col[y * N + x] = mortar ? new Color(0.38f, 0.37f, 0.35f) : Color.Lerp(new Color(0.50f, 0.49f, 0.46f), new Color(0.65f, 0.62f, 0.56f), Hash2(rx, ry, 71)) * (0.85f + 0.25f * n);
            }
            SavePair("masonry", N, col, h, 4.0f);
        }

        static void EnsureConcreteTextures(bool force)
        {
            const int N = 256;
            if (!force && File.Exists(TexDir + "wf_concrete_base.png")) return;
            var h = new float[N * N]; var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                bool seam = Mathf.Repeat(u * 2f, 1f) < 0.025f || Mathf.Repeat(v * 2f, 1f) < 0.025f;
                float n = TileFbm(u * 8f, v * 8f, 8f, 83);
                h[y * N + x] = seam ? 0.15f : 0.55f + 0.3f * n;
                col[y * N + x] = new Color(0.60f, 0.59f, 0.56f) * (0.88f + 0.22f * n) * (seam ? 0.68f : 1f);
            }
            SavePair("concrete", N, col, h, 2.5f);
        }

        static void EnsureTactileTextures(bool force)
        {
            const int N = 256;
            if (!force && File.Exists(TexDir + "wf_tactile_base.png")) return;
            var h = new float[N * N]; var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float fu = Mathf.Repeat(x / (float)N * 8f, 1f) - 0.5f, fv = Mathf.Repeat(y / (float)N * 8f, 1f) - 0.5f;
                float dome = Mathf.Clamp01(1f - Mathf.Sqrt(fu * fu + fv * fv) / 0.32f);
                h[y * N + x] = 0.25f + 0.75f * Mathf.Sqrt(dome);
                col[y * N + x] = Color.Lerp(new Color(0.84f, 0.84f, 0.82f), Color.white, dome);
            }
            SavePair("tactile", N, col, h, 4.5f);
        }

        static void EnsureWoodTextures(bool force)
        {
            const int N = 256;
            if (!force && File.Exists(TexDir + "wf_wood_base.png")) return;
            var h = new float[N * N]; var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float hv = (Mathf.Sin(u * 48f + TileFbm(u * 4f, v * 4f, 4f, 109) * 8f) * 0.5f + 0.5f) * 0.6f + TileFbm(u * 6f, v * 6f, 6f, 113) * 0.4f;
                h[y * N + x] = hv;
                col[y * N + x] = Color.Lerp(new Color(0.28f, 0.17f, 0.10f), new Color(0.46f, 0.30f, 0.18f), hv);
            }
            SavePair("wood", N, col, h, 2.8f);
        }

        static bool NeedsTerrainUpgrade(string path, int targetSize)
        {
            if (!File.Exists(path)) return true;
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return existing == null || existing.width < targetSize;
        }

        static void EnsureTerrainTextures(bool force)
        {
            const int N = 512;
            if (force || NeedsTerrainUpgrade(TexDir + "wf_grass_base.png", N))
            {
                var h = new float[N * N]; var col = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float macro = TileFbm(u * 5f, v * 5f, 5f, 131);
                    float mid = TileFbm(u * 14f, v * 14f, 14f, 139);
                    float blade = TileFbm(u * 44f, v * 14f, 44f, 143);
                    float soil = Mathf.Clamp01((0.36f - macro) * 2.8f);
                    float hv = macro * 0.45f + mid * 0.30f + blade * 0.20f + Hash2(x, y, 137) * 0.08f;
                    h[y * N + x] = hv;
                    Color lush = Color.Lerp(new Color(0.16f, 0.28f, 0.12f), new Color(0.36f, 0.48f, 0.20f), mid * 0.6f + blade * 0.4f);
                    Color dry = new Color(0.31f, 0.34f, 0.18f);
                    Color c = Color.Lerp(lush, dry, soil * 0.55f);
                    col[y * N + x] = c * (0.86f + blade * 0.28f);
                }
                SavePair("grass", N, col, h, 4.0f);
            }
            if (force || NeedsTerrainUpgrade(TexDir + "wf_tea_base.png", N))
            {
                var h = new float[N * N]; var col = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float macro = TileFbm(u * 8f, v * 8f, 8f, 149);
                    float litter = TileFbm(u * 28f, v * 28f, 28f, 157);
                    float hv = macro * 0.55f + litter * 0.35f + Hash2(x, y, 151) * 0.10f;
                    h[y * N + x] = hv;
                    Color c = Color.Lerp(new Color(0.18f, 0.27f, 0.13f), new Color(0.37f, 0.44f, 0.22f), hv);
                    col[y * N + x] = c * (0.88f + litter * 0.24f);
                }
                SavePair("tea", N, col, h, 4.5f);
            }
            if (force || NeedsTerrainUpgrade(TexDir + "wf_rock_base.png", N))
            {
                var h = new float[N * N]; var col = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float strata = TileFbm(u * 4f + v * 2f, v * 14f, 14f, 163);
                    float crack = TileFbm(u * 18f, v * 18f, 18f, 173);
                    float moss = Mathf.Clamp01((TileFbm(u * 7f, v * 7f, 7f, 181) - 0.54f) * 3.0f);
                    float hv = strata * 0.52f + crack * 0.40f + Hash2(x, y, 179) * 0.08f;
                    h[y * N + x] = hv;
                    Color rockC = Color.Lerp(new Color(0.20f, 0.20f, 0.19f), new Color(0.47f, 0.45f, 0.41f), hv);
                    col[y * N + x] = Color.Lerp(rockC, new Color(0.24f, 0.33f, 0.18f), moss * 0.48f);
                }
                SavePair("rock", N, col, h, 7.0f);
            }
        }

        static void SavePair(string stem, int N, Color[] albedo, float[] height, float normalStrength)
        {
            string colPath = $"{TexDir}wf_{stem}_base.png";
            string nrmPath = $"{TexDir}wf_{stem}_nrm.png";
            var texCol = new Texture2D(N, N, TextureFormat.RGB24, false, linear: true);
            texCol.SetPixels(albedo); texCol.Apply();
            File.WriteAllBytes(colPath, texCol.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texCol);

            var nrmPixels = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float hl = height[y * N + ((x - 1 + N) % N)], hr = height[y * N + ((x + 1) % N)];
                float hd = height[((y - 1 + N) % N) * N + x], hu = height[((y + 1) % N) * N + x];
                Vector3 n = new Vector3((hl - hr) * normalStrength, (hd - hu) * normalStrength, 1f).normalized;
                nrmPixels[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            var texNrm = new Texture2D(N, N, TextureFormat.RGBA32, false, linear: true);
            texNrm.SetPixels(nrmPixels); texNrm.Apply();
            File.WriteAllBytes(nrmPath, texNrm.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texNrm);

            ImportAndConfig(colPath, srgb: true, normal: false, clamp: false, maxSz: 1024);
            ImportAndConfig(nrmPath, srgb: false, normal: true, clamp: false, maxSz: 1024);
        }

        static float Hash2(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
            }
        }

        static float TileValueNoise(float x, float y, float period, int seed)
        {
            int p = Mathf.Max(1, Mathf.RoundToInt(period));
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float u = fx * fx * (3f - 2f * fx), v = fy * fy * (3f - 2f * fy);
            int x0 = ((ix % p) + p) % p, y0 = ((iy % p) + p) % p;
            int x1 = (x0 + 1) % p, y1 = (y0 + 1) % p;
            return Mathf.Lerp(Mathf.Lerp(Hash2(x0, y0, seed), Hash2(x1, y0, seed), u), Mathf.Lerp(Hash2(x0, y1, seed), Hash2(x1, y1, seed), u), v);
        }

        static float TileFbm(float x, float y, float period, int seed)
        {
            float sum = 0f, amp = 0.55f, norm = 0f;
            for (int o = 0; o < 3; o++) { sum += amp * TileValueNoise(x, y, period, seed + o * 19); norm += amp; x *= 2f; y *= 2f; period *= 2f; amp *= 0.5f; }
            return sum / norm;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// Configures Suiyue's Meshy body and hair, Humanoid animation, prefab and Play Mode review.
    /// Batch entrypoint: RailwayRenaissance.Characters.EditorTools.SuiyueImportSetup.BuildAndReview
    /// </summary>
    [InitializeOnLoad]
    public static class SuiyueImportSetup
    {
        const float RunningCycleSeconds = 0.72f;
        const string PendingReviewKey = "SuiyueImportSetup.PendingReview";
        const string WorldReviewKey = "SuiyueImportSetup.PendingWorldReview";
        const string WufengScenePath = "Assets/Scenes/WufengCorridor_V1.unity";
        const string RootDir = "Assets/Models/Characters/Suiyue";
        const string TexDir = RootDir + "/Textures";
        const string MatDir = RootDir + "/Materials";
        const string PrefabDir = "Assets/Prefabs/Characters";
        const string ReviewDir = "Library/SuiyueMeshy20261205/UnityReview";

        const string AlbedoPath = TexDir + "/Suiyue_Meshy_Body_Albedo.png";
        const string HairAlbedoPath = TexDir + "/Suiyue_Meshy_Hair_Albedo.png";
        const string HairNormalPath = TexDir + "/Suiyue_Meshy_Hair_Normal.png";
        const string NormalPath = TexDir + "/Suiyue_Meshy_Body_Normal.png";
        const string EyeAlbedoPath = TexDir + "/Suiyue_Eye_Albedo.png";
        const string EyeBasePath = TexDir + "/Suiyue_Eye_Base.png";
        const string EyeIrisPath = TexDir + "/Suiyue_Eye_Iris.png";

        const string BaseFbxPath = RootDir + "/Suiyue_Meshy_Base.fbx";
        const string AnimLibFbxPath = RootDir + "/Suiyue_Anim_Library.fbx";
        const string LocomotionFbxPath = RootDir + "/Suiyue_Meshy_Locomotion.fbx";
        const string ToonMatPath = MatDir + "/Suiyue_Toon.mat";
        const string HairMatPath = MatDir + "/Suiyue_Hair.mat";
        const string EyeMatPath = MatDir + "/Suiyue_Eye.mat";
        const string NailMatPath = MatDir + "/Suiyue_Nail_Plate.mat";
        const string NailEdgeMatPath = MatDir + "/Suiyue_Nail_Free_Edge.mat";
        const string LitMatPath = MatDir + "/Suiyue_Lit.mat";
        const string ControllerPath = RootDir + "/Suiyue_Animator.controller";
        const string PrefabPath = PrefabDir + "/Suiyue_Base.prefab";

        static int playStep;
        static GameObject playSuiyue;
        static Camera playCam;
        static SkinnedMeshRenderer playSmr;
        static Animator playAnim;
        static Dictionary<Transform, Quaternion> hairWindBaseline;
        static int hairWindFrame;
        static float hairWindMaxDelta;
        static string runClearanceReport;
        static int capturedRunFrames;
        static int runWarmupFrames;
        static int runStopFrames;
        static bool sawRunIkBlend;
        static float chestSpringMax;
        static float gluteSpringMax;
        static float crownWindMax;
        static float crownRunMax;
        static float fringeWindMax;
        static float fringeRunMax;
        static float fringeSagMax;
        static float idleFingerFlex;
        static float waveFingerFlex;
        static float runFingerFlex;
        static float sharedIndexFlex;
        static float sharedMiddleFlex;
        static float sharedMiddleLead;
        static Vector3[] openHandSkin;
        static int handSkinMoved;
        static float handSkinMax;
        static float activeBlinkMax;
        static float activeSmileMax;
        static int facialReviewFrames;
        static int gravityReviewFrame;
        static Dictionary<string, Vector3> zeroGravityTips;
        static float gravitySagMax;
        static string gravitySagChain;
        static readonly string[] GravityChains =
        {
            "Hair_Crown_L", "Hair_Crown_R", "Hair_Front_L", "Hair_Front_R",
            "Hair_Fringe_L", "Hair_Fringe_R",
            "Hair_Back_LL", "Hair_Back_L", "Hair_Back_C", "Hair_Back_R", "Hair_Back_RR",
        };
        static float runHairMotionMaxDelta;
        static float initialRunCycle;

        static SuiyueImportSetup()
        {
            if (SessionState.GetBool(PendingReviewKey, false))
            {
                EditorApplication.update += PlayReviewTick;
            }
            if (SessionState.GetBool(WorldReviewKey, false))
            {
                EditorApplication.update += PlayWorldReviewTick;
            }
        }

        [MenuItem("Tools/RailwayRenaissance/Characters/Place Suiyue In Wufeng Scene")]
        public static void PlaceInWufengScene()
        {
            var scene = EditorSceneManager.OpenScene(WufengScenePath, OpenSceneMode.Single);
            var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null)
                throw new InvalidOperationException("RailwayCorridorAlignment not found in " + WufengScenePath);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new FileNotFoundException("Missing prefab: " + PrefabPath);

            var existing = GameObject.Find("Suiyue_WorldNPC");
            if (existing != null &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(existing) == PrefabPath)
            {
                Debug.Log($"[SuiyueImportSetup] Existing prefab instance found in {WufengScenePath}.");
                return;
            }
            if (existing != null)
                throw new InvalidOperationException("Suiyue_WorldNPC already exists with a different prefab link.");

            var sample = alignment.SampleAt(14.0);
            float platHeight = alignment.Stations != null && alignment.Stations.Count > 0
                ? alignment.Stations[0].platformHeightAboveRail
                : 0.55f;
            Vector3 pos = sample.Position + sample.Right * 3.85f;
            pos.y = RailwayCorridorAlignment.RailDatum + platHeight;
            Quaternion rot = Quaternion.LookRotation(-sample.Right, Vector3.up);

            var npc = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            npc.name = "Suiyue_WorldNPC";
            npc.transform.SetPositionAndRotation(pos, rot);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SuiyueImportSetup] Placed Suiyue_WorldNPC at {pos} in {WufengScenePath}");
        }

        public static void PlaceAndReviewInWufengScene()
        {
            try
            {
                PlaceInWufengScene();
                SessionState.SetBool(WorldReviewKey, true);
                playStep = 0;
                EditorApplication.update -= PlayWorldReviewTick;
                EditorApplication.update += PlayWorldReviewTick;
                Debug.Log("[SuiyueImportSetup] Entering Play Mode in WufengCorridor_V1...");
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception ex)
            {
                SessionState.SetBool(WorldReviewKey, false);
                Debug.LogError("[SuiyueImportSetup] PlaceAndReviewInWufengScene FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        static void PlayWorldReviewTick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                playStep++;
                if (playStep < 6) return;

                var npc = GameObject.Find("Suiyue_WorldNPC");
                if (npc == null) throw new InvalidOperationException("Suiyue_WorldNPC not found in Play Mode");

                var camGo = new GameObject("SuiyueWorldReviewCam");
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 400f;
                cam.allowMSAA = true;
                var uac = camGo.AddComponent<UniversalAdditionalCameraData>();
                uac.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                uac.antialiasingQuality = AntialiasingQuality.High;
                uac.renderPostProcessing = true;

                Vector3 p = npc.transform.position;
                Vector3 fwd = npc.transform.forward;
                Vector3 right = npc.transform.right;

                Directory.CreateDirectory(ReviewDir);
                Shoot(cam, "15_world_wufeng_platform.png", p + fwd * 2.45f + right * 0.85f + Vector3.up * 1.05f, p + Vector3.up * 0.88f, 38f);
                Shoot(cam, "16_world_wufeng_closeup.png", p + fwd * 1.35f + right * 0.42f + Vector3.up * 1.35f, p + Vector3.up * 1.24f, 34f);

                SessionState.SetBool(WorldReviewKey, false);
                EditorApplication.update -= PlayWorldReviewTick;
                Debug.Log("[SuiyueImportSetup] PlaceAndReviewInWufengScene succeeded.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                SessionState.SetBool(WorldReviewKey, false);
                EditorApplication.update -= PlayWorldReviewTick;
                Debug.LogError("[SuiyueImportSetup] PlayWorldReviewTick FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/RailwayRenaissance/Characters/Build Suiyue Base Prefab")]
        public static void BuildMenu()
        {
            BuildAll();
            Debug.Log("[SuiyueImportSetup] BuildMenu completed.");
        }

        public static void BuildAndReview()
        {
            try
            {
                BuildAll();
                SetupReviewScene();
                SessionState.SetBool(PendingReviewKey, true);
                playStep = 0;
                EditorApplication.update -= PlayReviewTick;
                EditorApplication.update += PlayReviewTick;
                Debug.Log("[SuiyueImportSetup] BuildAll done, entering Play Mode...");
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception ex)
            {
                SessionState.SetBool(PendingReviewKey, false);
                Debug.LogError("[SuiyueImportSetup] BuildAndReview FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildAll()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextures();
            var avatar = ConfigureBaseFbx();
            ConfigureAnimFbx(AnimLibFbxPath);
            ConfigureAnimFbx(LocomotionFbxPath);
            var (toonMat, hairMat, nailMat, nailEdgeMat) = CreateOrUpdateMaterials();
            var controller = CreateOrUpdateAnimatorController();
            var layers = controller.layers;
            if (!layers[0].iKPass)
            {
                layers[0].iKPass = true;
                controller.layers = layers;
                EditorUtility.SetDirty(controller);
            }
            CreateOrUpdatePrefab(toonMat, hairMat, nailMat, nailEdgeMat, controller, avatar);
            ConfigureUrpAntiAliasing();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void ConfigureUrpAntiAliasing()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/URP/URPAsset.asset");
            if (urp != null && urp.msaaSampleCount != 4)
            {
                urp.msaaSampleCount = 4;
                EditorUtility.SetDirty(urp);
            }
        }

        static void ConfigureTextures()
        {
            SetTextureImport(AlbedoPath, isNormal: false, isSrgb: true, pcMaxSize: 4096, androidMaxSize: 2048);
            SetTextureImport(HairAlbedoPath, isNormal: false, isSrgb: true, pcMaxSize: 4096, androidMaxSize: 2048);
            SetTextureImport(HairNormalPath, isNormal: true, isSrgb: false, pcMaxSize: 4096, androidMaxSize: 1024);
            SetTextureImport(NormalPath, isNormal: true, isSrgb: false, pcMaxSize: 4096, androidMaxSize: 1024);
            SetTextureImport(EyeAlbedoPath, isNormal: false, isSrgb: true, pcMaxSize: 2048, androidMaxSize: 1024);
            SetTextureImport(EyeBasePath, isNormal: false, isSrgb: true, pcMaxSize: 2048, androidMaxSize: 1024);
            SetTextureImport(EyeIrisPath, isNormal: false, isSrgb: true, pcMaxSize: 2048, androidMaxSize: 1024);
            {
                var irisImp = AssetImporter.GetAtPath(EyeIrisPath) as TextureImporter;
                if (irisImp != null)
                {
                    irisImp.alphaIsTransparency = true;
                    irisImp.wrapMode = TextureWrapMode.Clamp;
                    irisImp.SaveAndReimport();
                }
            }
        }

        static void SetTextureImport(string path, bool isNormal, bool isSrgb, int pcMaxSize, int androidMaxSize)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) throw new FileNotFoundException("Missing texture: " + path);

            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = isSrgb;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.maxTextureSize = pcMaxSize;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;

            var android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = androidMaxSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);

            imp.SaveAndReimport();
        }

        static Avatar ConfigureBaseFbx()
        {
            var imp = AssetImporter.GetAtPath(BaseFbxPath) as ModelImporter;
            if (imp == null) throw new FileNotFoundException("Missing base FBX: " + BaseFbxPath);

            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importBlendShapes = true;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importBlendShapeNormals = ModelImporterNormals.None; // crumpled blink-seam normals made rim/spec streaks
            imp.importTangents = ModelImporterTangents.Import;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.isReadable = false;

            imp.SaveAndReimport();
            if (EnsureFingerMappings(imp))
                imp.SaveAndReimport();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(BaseFbxPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                throw new InvalidOperationException(
                    $"Suiyue_Base Humanoid Avatar invalid! avatar={avatar}, isValid={avatar?.isValid}, isHuman={avatar?.isHuman}");
            }
            return avatar;
        }

        static bool EnsureFingerMappings(ModelImporter imp)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(imp.assetPath);
            if (root == null) return false;

            var byName = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                byName[t.name] = t;

            if (!byName.ContainsKey("mixamorig:LeftHandThumb1"))
                return false;

            var hd = imp.humanDescription;
            var skelList = hd.skeleton != null ? hd.skeleton.ToList() : new List<SkeletonBone>();
            var skelNames = new HashSet<string>(skelList.Select(s => s.name));

            var existing = new Dictionary<string, HumanBone>();
            if (hd.human != null)
            {
                foreach (var hb in hd.human)
                    existing[hb.humanName] = hb;
            }

            var fingerNames = new[] { "Thumb", "Index", "Middle", "Ring", "Little" };
            var mixamoNames = new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            var segNames = new[] { "Proximal", "Intermediate", "Distal" };

            bool changed = false;
            foreach (var side in new[] { "Left", "Right" })
            {
                for (int fi = 0; fi < fingerNames.Length; fi++)
                {
                    for (int si = 0; si < segNames.Length; si++)
                    {
                        string humanName = $"{side} {fingerNames[fi]} {segNames[si]}";
                        string boneName = $"mixamorig:{side}Hand{mixamoNames[fi]}{si + 1}";
                        if (!byName.TryGetValue(boneName, out var tr)) continue;

                        if (!skelNames.Contains(boneName))
                        {
                            skelList.Add(new SkeletonBone
                            {
                                name = tr.name,
                                position = tr.localPosition,
                                rotation = tr.localRotation,
                                scale = tr.localScale
                            });
                            skelNames.Add(boneName);
                            changed = true;
                        }

                        if (!existing.TryGetValue(humanName, out var cur) || cur.boneName != boneName)
                        {
                            existing[humanName] = new HumanBone
                            {
                                humanName = humanName,
                                boneName = boneName,
                                limit = new HumanLimit { useDefaultValues = true }
                            };
                            changed = true;
                        }
                    }
                }
            }

            if (!changed) return false;
            hd.skeleton = skelList.ToArray();
            hd.human = existing.Values.ToArray();
            imp.humanDescription = hd;
            return true;
        }

        static string NormalizeClipName(string raw)
        {
            if (raw.Contains("Idle_LookAround", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Idle_LookAround";
            if (raw.Contains("Sit_Idle", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Sit_Idle";
            if (raw.Contains("Idle", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Idle";
            if (raw.Contains("Walk", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Walk";
            if (raw.Contains("Run", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Run";
            if (raw.Contains("Wave", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Wave";
            if (raw.Contains("Talk", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Talk";
            if (raw.Contains("Jump", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Jump";
            if (raw.Contains("Inspect", StringComparison.OrdinalIgnoreCase)) return "Suiyue_Inspect";
            return raw;
        }

        static void ConfigureAnimFbx(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) throw new FileNotFoundException("Missing anim FBX: " + fbxPath);

            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.sourceAvatar = null;
            imp.importAnimation = true;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;

            if (imp.defaultClipAnimations == null || imp.defaultClipAnimations.Length == 0)
            {
                imp.SaveAndReimport();
            }
            if (EnsureFingerMappings(imp))
                imp.SaveAndReimport();

            var defaults = imp.defaultClipAnimations;
            var clips = new ModelImporterClipAnimation[defaults.Length];
            for (int i = 0; i < defaults.Length; i++)
            {
                var c = defaults[i];
                c.name = NormalizeClipName(c.name);
                bool isOneShot = c.name == "Suiyue_Jump";

                c.loopTime = !isOneShot;
                c.loopPose = !isOneShot;
                c.lockRootRotation = true;
                c.lockRootHeightY = !isOneShot;
                c.lockRootPositionXZ = false;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                clips[i] = c;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }

        static (Material toon, Material hair, Material nail, Material nailEdge) CreateOrUpdateMaterials()
        {
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            var hairAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(HairAlbedoPath);
            var hairNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(HairNormalPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);

            var toonShader = Shader.Find("RailwayRenaissance/AnimeToon");
            if (toonShader == null) throw new InvalidOperationException("Shader not found: RailwayRenaissance/AnimeToon");

            Material BuildToonMat(string matPath, Texture2D baseTex, Texture2D bumpTex, Color hairShadow, float hairSpec, float normalScale = 0.85f)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(toonShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = toonShader;
                }
                mat.SetTexture("_BaseMap", baseTex != null ? baseTex : albedo);
                mat.SetColor("_BaseColor", new Color(0.98f, 0.96f, 0.95f, 1f));
                mat.SetTexture("_BumpMap", bumpTex != null ? bumpTex : normal);
                mat.SetFloat("_NormalScale", normalScale);
                mat.SetTexture("_MaskMap", null);
                mat.SetFloat("_SmoothnessScale", 0.35f);
                mat.SetColor("_ShadowColor", new Color(0.93f, 0.88f, 0.88f, 1f));
                mat.SetColor("_HairShadowColor", hairShadow);
                mat.SetFloat("_ShadowThreshold", 0.36f);
                mat.SetFloat("_ShadowSmooth", 0.20f);
                mat.SetFloat("_AmbientFloor", 0.28f);
                mat.SetFloat("_FaceNormalScale", 0.12f);
                mat.SetFloat("_FaceShadowSoft", 0.65f);
                mat.SetFloat("_FaceShadowFloor", 0.88f);
                mat.SetFloat("_SssIntensity", 0.035f);
                mat.SetFloat("_SpecIntensity", 0.20f);
                mat.SetFloat("_HairSpecIntensity", hairSpec);
                mat.SetFloat("_RimIntensity", 0.22f);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            var toon = BuildToonMat(ToonMatPath, albedo, normal, new Color(0.56f, 0.50f, 0.62f, 1f), 0.42f, 0.85f);
            var hair = BuildToonMat(
                HairMatPath,
                hairAlbedo,
                hairNormal,
                new Color(0.38f, 0.30f, 0.46f, 1f),
                0.50f,
                0.10f);
            hair.SetFloat("_HairAnisoTightness", 13f);
            hair.SetFloat("_HairSatin", .88f);
            hair.SetFloat("_ShadowSmooth", .24f);

            Material BuildNailMat(string path, Color tint)
            {
                var mat = BuildToonMat(path, null, null, Color.white, 0f, 0f);
                mat.SetTexture("_BaseMap", null);
                mat.SetTexture("_BumpMap", null);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_RimIntensity", .08f);
                return mat;
            }

            // Eyeballs: own 1024x512 texture (iris redrawn at ~10 px/mm), second slot of Suiyue_Body.
            var eyeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(EyeAlbedoPath);
            if (eyeTex != null)
            {
                var eye = BuildToonMat(EyeMatPath, eyeTex, null, Color.white, 0f, 0f);
                eye.SetTexture("_BaseMap", eyeTex);
                eye.SetTexture("_BumpMap", null);
                eye.SetColor("_BaseColor", Color.white);
                eye.SetFloat("_SpecIntensity", 0f);
                eye.SetFloat("_SmoothnessScale", 0f);
                eye.SetFloat("_RimIntensity", 0f);
                eye.SetFloat("_SssIntensity", 0f);
                var eyeBase = AssetDatabase.LoadAssetAtPath<Texture2D>(EyeBasePath);
                var eyeIris = AssetDatabase.LoadAssetAtPath<Texture2D>(EyeIrisPath);
                if (eyeBase != null && eyeIris != null)
                {
                    eye.SetTexture("_BaseMap", eyeBase);
                    eye.SetTexture("_IrisMap", eyeIris);
                    eye.SetFloat("_UseIris", 1f);
                }
                EditorUtility.SetDirty(eye);
            }

            var nail = BuildNailMat(NailMatPath, new Color32(219, 170, 163, 255));
            var nailEdge = BuildNailMat(NailEdgeMatPath, new Color32(234, 203, 194, 255));

            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader != null)
            {
                var lit = AssetDatabase.LoadAssetAtPath<Material>(LitMatPath);
                if (lit == null)
                {
                    lit = new Material(litShader);
                    AssetDatabase.CreateAsset(lit, LitMatPath);
                }
                else
                {
                    lit.shader = litShader;
                }
                lit.SetTexture("_BaseMap", albedo);
                lit.SetColor("_BaseColor", Color.white);
                lit.SetTexture("_BumpMap", normal);
                lit.SetFloat("_BumpScale", 0.85f);
                lit.SetTexture("_MetallicGlossMap", null);
                lit.SetFloat("_Smoothness", 0.35f);
                EditorUtility.SetDirty(lit);
            }

            return (toon, hair, nail, nailEdge);
        }

        static Dictionary<string, AnimationClip> LoadClips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var p in new[] { AnimLibFbxPath, LocomotionFbxPath })
            {
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                {
                    if (!c.name.StartsWith("__preview__", StringComparison.Ordinal))
                        clips[c.name] = c;
                }
            }
            foreach (var name in new[] { "Suiyue_Walk", "Suiyue_Run" })
            {
                if (!clips.TryGetValue(name, out var clip) || AssetDatabase.GetAssetPath(clip) != LocomotionFbxPath ||
                    !clip.humanMotion || Mathf.Abs(clip.frameRate - 60f) > 0.01f)
                    throw new InvalidOperationException($"Missing 60 fps Humanoid locomotion clip: {name}");
            }
            // This authored gait has a much smaller knee excursion and clear support phases.
            clips["Suiyue_Run"] = AssetDatabase.LoadAllAssetsAtPath(AnimLibFbxPath)
                .OfType<AnimationClip>().Single(clip => clip.name == "Suiyue_Run" && clip.humanMotion);
            return clips;
        }

        static AnimatorController CreateOrUpdateAnimatorController()
        {
            var clips = LoadClips();
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null)
            {
                var states = existing.layers[0].stateMachine.states;
                foreach (var child in states)
                {
                    if (clips.TryGetValue("Suiyue_" + child.state.name, out var clip))
                    {
                        child.state.motion = clip;
                        if (child.state.name == "Run")
                            child.state.speed = clip.length / RunningCycleSeconds;
                        EditorUtility.SetDirty(child.state);
                    }
                }
                if (states.Any(child => child.state.name == "Walk" && child.state.motion == clips["Suiyue_Walk"]) &&
                    states.Any(child => child.state.name == "Run" && child.state.motion == clips["Suiyue_Run"]))
                    return existing;
                throw new InvalidOperationException("Suiyue controller is missing the Walk or Run state.");
            }

            AnimationClip ClipOrFallback(string name, AnimationClip fallback = null)
                => clips.TryGetValue(name, out var c) ? c : fallback;

            var idleClip = ClipOrFallback("Suiyue_Idle");
            var lookClip = ClipOrFallback("Suiyue_Idle_LookAround", idleClip);
            var walkClip = ClipOrFallback("Suiyue_Walk", idleClip);
            var runClip = ClipOrFallback("Suiyue_Run", walkClip);
            var waveClip = ClipOrFallback("Suiyue_Wave", idleClip);
            var talkClip = ClipOrFallback("Suiyue_Talk", idleClip);
            var sitClip = ClipOrFallback("Suiyue_Sit_Idle", idleClip);
            var jumpClip = ClipOrFallback("Suiyue_Jump", idleClip);
            var inspectClip = ClipOrFallback("Suiyue_Inspect", idleClip);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsSitting", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsTalking", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Inspect", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var idle = sm.AddState("Idle"); idle.motion = idleClip; sm.defaultState = idle;
            var look = sm.AddState("Idle_LookAround"); look.motion = lookClip;
            var walk = sm.AddState("Walk"); walk.motion = walkClip;
            var run = sm.AddState("Run"); run.motion = runClip; run.speed = runClip.length / RunningCycleSeconds;
            var wave = sm.AddState("Wave"); wave.motion = waveClip;
            var talk = sm.AddState("Talk"); talk.motion = talkClip;
            var sit = sm.AddState("Sit_Idle"); sit.motion = sitClip;
            var jump = sm.AddState("Jump"); jump.motion = jumpClip;
            var inspect = sm.AddState("Inspect"); inspect.motion = inspectClip;

            // Locomotion
            var tIdleWalk = idle.AddTransition(walk); tIdleWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"); tIdleWalk.hasExitTime = false; tIdleWalk.duration = 0.15f;
            var tWalkIdle = walk.AddTransition(idle); tWalkIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"); tWalkIdle.hasExitTime = false; tWalkIdle.duration = 0.2f;
            var tWalkRun = walk.AddTransition(run); tWalkRun.AddCondition(AnimatorConditionMode.Greater, 3.5f, "Speed"); tWalkRun.hasExitTime = false; tWalkRun.duration = 0.15f;
            var tRunWalk = run.AddTransition(walk); tRunWalk.AddCondition(AnimatorConditionMode.Less, 3.5f, "Speed"); tRunWalk.hasExitTime = false; tRunWalk.duration = 0.15f;

            // Idle <-> LookAround
            var tIdleLook = idle.AddTransition(look); tIdleLook.hasExitTime = true; tIdleLook.exitTime = 2.0f; tIdleLook.duration = 0.25f;
            var tLookIdle = look.AddTransition(idle); tLookIdle.hasExitTime = true; tLookIdle.exitTime = 1.0f; tLookIdle.duration = 0.25f;
            var tLookWalk = look.AddTransition(walk); tLookWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"); tLookWalk.hasExitTime = false; tLookWalk.duration = 0.12f;

            // Sit
            var tIdleSit = idle.AddTransition(sit); tIdleSit.AddCondition(AnimatorConditionMode.If, 0f, "IsSitting"); tIdleSit.hasExitTime = false; tIdleSit.duration = 0.25f;
            var tSitIdle = sit.AddTransition(idle); tSitIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSitting"); tSitIdle.hasExitTime = false; tSitIdle.duration = 0.25f;

            // Talk
            var tIdleTalk = idle.AddTransition(talk); tIdleTalk.AddCondition(AnimatorConditionMode.If, 0f, "IsTalking"); tIdleTalk.hasExitTime = false; tIdleTalk.duration = 0.2f;
            var tTalkIdle = talk.AddTransition(idle); tTalkIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsTalking"); tTalkIdle.hasExitTime = false; tTalkIdle.duration = 0.2f;

            // Wave / Inspect / Jump triggers
            var tAnyWave = sm.AddAnyStateTransition(wave); tAnyWave.AddCondition(AnimatorConditionMode.If, 0f, "Wave"); tAnyWave.duration = 0.15f;
            var tWaveIdle = wave.AddTransition(idle); tWaveIdle.hasExitTime = true; tWaveIdle.exitTime = 0.95f; tWaveIdle.duration = 0.2f;

            var tAnyInspect = sm.AddAnyStateTransition(inspect); tAnyInspect.AddCondition(AnimatorConditionMode.If, 0f, "Inspect"); tAnyInspect.duration = 0.15f;
            var tInspectIdle = inspect.AddTransition(idle); tInspectIdle.hasExitTime = true; tInspectIdle.exitTime = 0.95f; tInspectIdle.duration = 0.2f;

            var tAnyJump = sm.AddAnyStateTransition(jump); tAnyJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump"); tAnyJump.duration = 0.08f;
            var tJumpIdle = jump.AddTransition(idle); tJumpIdle.hasExitTime = true; tJumpIdle.exitTime = 0.92f; tJumpIdle.duration = 0.15f;

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static void CreateOrUpdatePrefab(Material toonMat, Material hairMat, Material nailMat, Material nailEdgeMat,
            AnimatorController controller, Avatar avatar)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BaseFbxPath);
            if (fbx == null) throw new InvalidOperationException("Failed to load " + BaseFbxPath);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = "Suiyue_Base";

            try
            {
                var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                SkinnedMeshRenderer primarySmr = null;
                foreach (var smr in smrs)
                {
                    if (smr.name == "Suiyue_Body")
                        primarySmr = smr;

                    if (smr.name == "Suiyue_Nails")
                    {
                        if (smr.sharedMesh == null || smr.sharedMesh.subMeshCount != 2 || smr.bones.Length == 0)
                            throw new InvalidOperationException("Fingernail mesh needs a skinned plate and free edge.");
                        smr.sharedMaterials = new[] { nailMat, nailEdgeMat };
                        smr.shadowCastingMode = ShadowCastingMode.Off;
                        continue;
                    }

                    var targetMat = smr.name.Contains("Hair", StringComparison.OrdinalIgnoreCase) && hairMat != null
                        ? hairMat
                        : toonMat;
                    var mats = new Material[Mathf.Max(1, smr.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = targetMat;
                    if (smr.name == "Suiyue_Body" && mats.Length > 1)
                    {
                        var eyeMat = AssetDatabase.LoadAssetAtPath<Material>(EyeMatPath);
                        if (eyeMat != null) mats[1] = eyeMat;
                    }
                    smr.sharedMaterials = mats;
                    smr.updateWhenOffscreen = false;
                    smr.skinnedMotionVectors = true;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    if (smr.sharedMesh != null)
                    {
                        for (int b = 0; b < smr.sharedMesh.blendShapeCount; b++)
                            smr.SetBlendShapeWeight(b, 0f);
                    }
                }

                var oldLod = inst.GetComponent<LODGroup>();
                if (oldLod != null) UnityEngine.Object.DestroyImmediate(oldLod);

                var anim = inst.GetComponent<Animator>();
                if (anim == null) anim = inst.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;

                var cap = inst.GetComponent<CapsuleCollider>();
                if (cap == null) cap = inst.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.825f, 0f);
                cap.height = 1.65f;
                cap.radius = 0.22f;

                if (primarySmr == null)
                    throw new InvalidOperationException("Missing skinned mesh Suiyue_Body.");
                var face = inst.GetComponent<SuiyueFaceController>();
                if (face == null) face = inst.AddComponent<SuiyueFaceController>();
                face.BindMesh(primarySmr);
                face.enabled = primarySmr.sharedMesh.GetBlendShapeIndex("Blink") >= 0;
                if (face.enabled) face.EnableIdleExpressionMotion();

                if (anim.GetBoneTransform(HumanBodyBones.LeftLittleDistal) != null &&
                    anim.GetBoneTransform(HumanBodyBones.RightLittleDistal) != null)
                    inst.AddComponent<SuiyueHandPose>();

                if (primarySmr.sharedMesh.GetBlendShapeIndex("Knee_Flex_Left") >= 0)
                    inst.AddComponent<SuiyueLegPoseCorrection>().Bind(primarySmr);

                var spring = inst.GetComponent<CharacterSpringBone>();
                if (spring == null) spring = inst.AddComponent<CharacterSpringBone>();
                spring.AutoSetupChains();
                if (spring.ChainCount == 0)
                    UnityEngine.Object.DestroyImmediate(spring);
                else if (spring.ChainCount != 7 && spring.ChainCount != 9 && spring.ChainCount != GravityChains.Length)
                    throw new InvalidOperationException($"Unexpected number of Suiyue hair spring chains: {spring.ChainCount}.");
                else
                {
                    spring.ConfigureBackHairArmClearance(0.025f);
                    var hair = smrs.Single(renderer => renderer.name == "Suiyue_Hair");
                    spring.ConfigureBackHairSweep(hair);
                    spring.ConfigureHairSag(.005f, .012f, .022f, .010f);
                    ConfigureBodySprings(inst, spring);
                }
                cap.height = 1.70f;
                cap.center = Vector3.up * (cap.height * 0.5f);

                PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        static void ConfigureBodySprings(GameObject instance, CharacterSpringBone spring)
        {
            var nodes = instance.GetComponentsInChildren<Transform>();
            var names = new[] { "Chest_L", "Chest_R", "Glute_L", "Glute_R" };
            var springs = new List<CharacterSpringBone.BreastSpring>(names.Length);
            foreach (string name in names)
            {
                var node = nodes.SingleOrDefault(t => t.name == name);
                if (node == null) continue;
                bool rear = name.StartsWith("Glute_", StringComparison.Ordinal);
                springs.Add(new CharacterSpringBone.BreastSpring
                {
                    name = name,
                    bone = node,
                    stiffness = rear ? 185f : 156f,
                    damping = rear ? 22f : 20f,
                    inertiaScale = rear ? 0.50f : 0.61f,
                    gravitySag = rear ? 0.0004f : 0.0009f,
                    maxAngleDeg = rear ? 3.4f : 4.7f,
                    maxWorldOffset = rear ? 0.0026f : 0.0036f,
                    accelerationResponse = rear ? 16f : 19f,
                    facesBackward = rear,
                });
            }
            if (springs.Count == 0) return;
            if (springs.Count != names.Length)
                throw new InvalidOperationException("Suiyue requires a complete set of chest and glute spring bones.");
            spring.ConfigureBodySprings(springs.ToArray());
        }

        static void SetupReviewScene()
        {
            Directory.CreateDirectory(ReviewDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);

            var sunGo = new GameObject("KeySun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(32f, 155f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.28f;
            fill.color = new Color(0.84f, 0.90f, 1.0f);
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(20f, -45f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMat.SetColor("_BaseColor", new Color(0.76f, 0.74f, 0.72f));
            floorMat.SetFloat("_Smoothness", 0.08f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var suiyue = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            suiyue.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var camGo = new GameObject("ReviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.92f, 0.92f, 0.94f, 1f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.allowMSAA = true;
            var uac = camGo.AddComponent<UniversalAdditionalCameraData>();
            uac.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            uac.antialiasingQuality = AntialiasingQuality.High;
            uac.renderPostProcessing = true;
        }

        static void PlayReviewTick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (playSuiyue == null)
                {
                    playCam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
                    playAnim = UnityEngine.Object.FindAnyObjectByType<Animator>();
                    playSuiyue = playAnim != null ? playAnim.gameObject : null;
                    if (playSuiyue != null)
                    {
                        foreach (var smr in playSuiyue.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            if (smr.name == "Suiyue_Body")
                            {
                                playSmr = smr;
                                break;
                            }
                            if (playSmr == null) playSmr = smr;
                        }
                    }
                    if (playSuiyue == null || playCam == null) return;
                    if (playSmr != null)
                    {
                        playSmr.updateWhenOffscreen = true;
                        playSmr.forceMatrixRecalculationPerRender = true;
                    }

                    // Pause auto-blink/emotion lerp during deterministic review capture
                    var face = playSuiyue.GetComponent<SuiyueFaceController>();
                    if (face != null) face.enabled = false;
                }

                void ResetBS()
                {
                    if (playSmr == null || playSmr.sharedMesh == null) return;
                    for (int i = 0; i < playSmr.sharedMesh.blendShapeCount; i++) playSmr.SetBlendShapeWeight(i, 0f);
                }
                void SetBS(string n, float v)
                {
                    if (playSmr == null || playSmr.sharedMesh == null) return;
                    int idx = playSmr.sharedMesh.GetBlendShapeIndex(n);
                    if (idx >= 0) playSmr.SetBlendShapeWeight(idx, v);
                }

                playStep++;
                switch (playStep)
                {
                    case 2:
                        idleFingerFlex = FingerFlex(HumanBodyBones.RightIndexProximal);
                        if (idleFingerFlex >= 0f) ShootHand("33_hand_rest.png");
                        Shoot(playCam, "01_front_full.png", new Vector3(0f, 0.89f, 3.02f), new Vector3(0f, 0.89f, 0f), 38f);
                        Shoot(playCam, "02_side_right.png", new Vector3(3.02f, 0.89f, 0f), new Vector3(0f, 0.89f, 0f), 38f);
                        Shoot(playCam, "03_back_full.png", new Vector3(0f, 0.89f, -3.02f), new Vector3(0f, 0.89f, 0f), 38f);
                        ShootFace("04_face_closeup.png");
                        Shoot(playCam, "21_full_three_quarter.png", new Vector3(1.60f, 0.97f, 2.56f), new Vector3(0f, 0.89f, 0f), 38f);
                        Shoot(playCam, "17_hair_fit_front.png", new Vector3(0.34f, 1.57f, 1.12f), new Vector3(0f, 1.52f, 0f), 29f);
                        Shoot(playCam, "18_hair_fit_rear.png", new Vector3(0.35f, 1.62f, -1.12f), new Vector3(0f, 1.52f, 0f), 29f);
                        Shoot(playCam, "19_garment_edges.png", new Vector3(0.10f, 1.18f, 1.48f), new Vector3(0f, 1.04f, 0f), 32f);
                        Shoot(playCam, "23_ear_fit.png", new Vector3(0.87f, 1.52f, 0.54f), new Vector3(0f, 1.52f, 0f), 22f);
                        Shoot(playCam, "26_ear_three_quarter.png", new Vector3(0.61f, 1.56f, 0.85f), new Vector3(0f, 1.535f, 0f), 23f);
                        Shoot(playCam, "27_hair_satin.png", new Vector3(0.53f, 1.70f, 0.78f), new Vector3(0f, 1.61f, 0f), 25f);
                        ResetBS(); SetBS("Eye_Smile", 44f); SetBS("Mouth_Smile", 66f); SetBS("Brow_Up", 8f);
                        break;
                    case 4:
                        if (playSmr != null && playSmr.sharedMesh.GetBlendShapeIndex("Eye_Smile") >= 0)
                            ShootFace("07_face_smile.png");
                        ResetBS(); SetBS("Blink", 100f); SetBS("Mouth_Smile", 30f);
                        break;
                    case 6:
                        if (playSmr != null && playSmr.sharedMesh.GetBlendShapeIndex("Blink") >= 0)
                            ShootFace("08_face_blink.png");
                        ResetBS(); SetBS("Eye_Wide", 85f); SetBS("Brow_Up", 85f); SetBS("Mouth_O", 85f);
                        break;
                    case 8:
                        if (playSmr != null && playSmr.sharedMesh.GetBlendShapeIndex("Eye_Wide") >= 0)
                            ShootFace("09_face_surprised.png");
                        ResetBS();
                        playAnim.Play("Wave", 0, 0.33f);
                        playAnim.Update(0f);
                        break;
                    case 10:
                        waveFingerFlex = FingerFlex(HumanBodyBones.RightIndexProximal);
                        if (waveFingerFlex >= 0f) ShootHand("34_hand_wave.png");
                        Shoot(playCam, "10_pose_wave.png", new Vector3(0.65f, 0.92f, 2.35f), new Vector3(0f, 0.84f, 0f), 38f);
                        playAnim.Play("Sit_Idle", 0, 0.25f);
                        playAnim.Update(0f);
                        break;
                    case 12:
                        Shoot(playCam, "11_pose_sit.png", new Vector3(1.65f, 0.80f, 1.85f), new Vector3(0f, 0.55f, 0f), 38f);
                        playAnim.SetFloat("Speed", 1.4f);
                        playAnim.Play("Walk", 0, 0.35f);
                        playAnim.Update(0f);
                        break;
                    case 14:
                        Shoot(playCam, "05_walk_pose.png", new Vector3(1.55f, 0.95f, 2.15f), new Vector3(0f, 0.84f, 0f), 38f);
                        playAnim.SetFloat("Speed", 4.4f);
                        playAnim.Play("Run", 0, 0.35f);
                        playAnim.Update(0f);
                        break;
                    case 16:
                        Shoot(playCam, "06_run_pose.png", new Vector3(1.55f, 0.95f, 2.15f), new Vector3(0f, 0.84f, 0f), 38f);
                        CompareRunHairClearance();
                        playAnim.SetFloat("Speed", 0f);
                        playAnim.Play("Idle", 0, 0.25f);
                        playAnim.Update(0f);
                        ResetBS(); SetBS("Eye_Smile", 30f); SetBS("Mouth_Smile", 45f);
                        // 12: Morning Sun (warm clear morning 3/4 key)
                        var sun = GameObject.Find("KeySun")?.GetComponent<Light>();
                        var fill = GameObject.Find("FillLight")?.GetComponent<Light>();
                        if (sun != null) { sun.intensity = 1.25f; sun.color = new Color(1.0f, 0.95f, 0.86f); sun.transform.rotation = Quaternion.Euler(28f, 142f, 0f); }
                        if (fill != null) { fill.intensity = 0.32f; fill.color = new Color(0.80f, 0.90f, 1.0f); }
                        RenderSettings.ambientSkyColor = new Color(0.72f, 0.82f, 0.96f);
                        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.60f, 0.60f);
                        RenderSettings.ambientGroundColor = new Color(0.42f, 0.36f, 0.34f);
                        playCam.backgroundColor = new Color(0.84f, 0.90f, 0.96f, 1f);
                        break;
                    case 18:
                        Shoot(playCam, "12_light_morning_sun.png", new Vector3(0.48f, 1.32f, 1.45f), new Vector3(0f, 1.24f, 0f), 34f);
                        Shoot(playCam, "24_ear_soft_light.png", new Vector3(0.87f, 1.52f, 0.54f), new Vector3(0f, 1.52f, 0f), 22f);
                        // 13: Golden Hour Side-Rim
                        var sun13 = GameObject.Find("KeySun")?.GetComponent<Light>();
                        var fill13 = GameObject.Find("FillLight")?.GetComponent<Light>();
                        if (sun13 != null) { sun13.intensity = 1.40f; sun13.color = new Color(1.0f, 0.76f, 0.54f); sun13.transform.rotation = Quaternion.Euler(16f, 48f, 0f); }
                        if (fill13 != null) { fill13.intensity = 0.35f; fill13.color = new Color(0.70f, 0.78f, 0.96f); fill13.transform.rotation = Quaternion.Euler(18f, 165f, 0f); }
                        RenderSettings.ambientSkyColor = new Color(0.52f, 0.60f, 0.82f);
                        RenderSettings.ambientEquatorColor = new Color(0.54f, 0.48f, 0.52f);
                        playCam.backgroundColor = new Color(0.68f, 0.64f, 0.72f, 1f);
                        break;
                    case 20:
                        Shoot(playCam, "13_light_golden_hour.png", new Vector3(0.48f, 1.32f, 1.45f), new Vector3(0f, 1.24f, 0f), 34f);
                        // 14: Cabin Warm Tungsten Lamp + Soft Window Fill
                        var sun14 = GameObject.Find("KeySun")?.GetComponent<Light>();
                        var fill14 = GameObject.Find("FillLight")?.GetComponent<Light>();
                        if (sun14 != null) { sun14.intensity = 0.45f; sun14.color = new Color(0.84f, 0.90f, 1.0f); sun14.transform.rotation = Quaternion.Euler(24f, 155f, 0f); }
                        if (fill14 != null) { fill14.intensity = 0.16f; }
                        var lampGo = new GameObject("CabinWarmLamp");
                        var lamp = lampGo.AddComponent<Light>();
                        lamp.type = LightType.Point;
                        lamp.range = 6f;
                        lamp.intensity = 1.65f;
                        lamp.color = new Color(1.0f, 0.80f, 0.54f);
                        lampGo.transform.position = new Vector3(-1.15f, 1.60f, 1.15f);
                        RenderSettings.ambientSkyColor = new Color(0.42f, 0.46f, 0.54f);
                        playCam.backgroundColor = new Color(0.32f, 0.30f, 0.34f, 1f);
                        break;
                    case 22:
                        Shoot(playCam, "14_light_cabin_warm.png", new Vector3(0.48f, 1.32f, 1.45f), new Vector3(0f, 1.24f, 0f), 34f);
                        var spring = playSuiyue.GetComponent<CharacterSpringBone>();
                        if (spring == null)
                        {
                            FinishReview(0f);
                            break;
                        }
                        playAnim.speed = 0f;
                        hairWindBaseline = playSuiyue.GetComponentsInChildren<Transform>()
                            .Where(bone => bone.name.StartsWith("Hair_", StringComparison.Ordinal))
                            .ToDictionary(bone => bone, bone => bone.localRotation);
                        hairWindFrame = 0;
                        hairWindMaxDelta = 0f;
                        capturedRunFrames = 0;
                        runWarmupFrames = 0;
                        runStopFrames = -1;
                        facialReviewFrames = -1;
                        gravityReviewFrame = -1;
                        gravitySagMax = 0f;
                        gravitySagChain = "";
                        sawRunIkBlend = false;
                        chestSpringMax = gluteSpringMax = 0f;
                        crownWindMax = crownRunMax = activeBlinkMax = activeSmileMax = 0f;
                        fringeWindMax = fringeRunMax = fringeSagMax = 0f;
                        runHairMotionMaxDelta = 0f;
                        Time.captureFramerate = 30;
                        Directory.CreateDirectory(Path.Combine(ReviewDir, "hair_motion"));
                        Directory.CreateDirectory(Path.Combine(ReviewDir, "run_motion"));
                        spring.SetWind(new Vector3(4f, 0f, 1f));
                        break;
                    default:
                        if (playStep < 23 || hairWindBaseline == null)
                            break;
                        if (gravityReviewFrame >= 0)
                        {
                            var gravitySpring = playSuiyue.GetComponent<CharacterSpringBone>();
                            gravityReviewFrame++;
                            if (gravityReviewFrame == 34)
                            {
                                zeroGravityTips = SampleHairTips(gravitySpring);
                                ShootGravity("28_hair_gravity_off.png");
                                ShootFace("30_fringe_gravity_off.png");
                                gravitySpring.SetHairGravityScale(1f);
                            }
                            if (gravityReviewFrame < 68) break;
                            if (gravityReviewFrame > 68)
                            {
                                if (gravityReviewFrame == 80)
                                {
                                    openHandSkin = BakeSkin();
                                    ShootHand("37_hand_open_test.png", captureOpenViews: true);
                                    playSuiyue.GetComponent<SuiyueHandPose>().SetHandPose(false, SharedHandPose.MiddleFinger, 1f);
                                }
                                if (gravityReviewFrame < 100) break;
                                sharedIndexFlex = FingerFlex(HumanBodyBones.RightIndexProximal);
                                sharedMiddleFlex = FingerFlex(HumanBodyBones.RightMiddleProximal);
                                var middleTip = FingerTip(HumanBodyBones.RightMiddleDistal);
                                var extension = (middleTip - playAnim.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position).normalized;
                                var tips = new[] { HumanBodyBones.RightIndexDistal, HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleDistal }
                                    .Select(digit => Vector3.Dot(middleTip - FingerTip(digit), extension)).ToArray();
                                sharedMiddleLead = tips.Min();
                                var posed = BakeSkin();
                                ShootHand("36_hand_shared_middle_finger.png", captureSide: true);
                                int webShape = playSmr.sharedMesh.GetBlendShapeIndex("Middle_Web_Right");
                                if (webShape >= 0 && playSmr.GetBlendShapeWeight(webShape) < 90f)
                                    throw new InvalidOperationException("Middle-finger web corrective did not reach the gesture weight.");
                                var wrist = playAnim.GetBoneTransform(HumanBodyBones.RightHand).position;
                                handSkinMoved = 0;
                                handSkinMax = 0f;
                                for (int i = 0; i < posed.Length; i++)
                                {
                                    if ((openHandSkin[i] - wrist).sqrMagnitude > .04f) continue;
                                    float movement = (posed[i] - openHandSkin[i]).magnitude;
                                    if (movement > .002f) handSkinMoved++;
                                    handSkinMax = Mathf.Max(handSkinMax, movement);
                                }
                                if (sharedIndexFlex < 60f || sharedMiddleFlex > 10f || sharedMiddleLead < .015f || runFingerFlex <= waveFingerFlex + 12f || handSkinMoved < 300)
                                {
                                    var indexBone = playAnim.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
                                    throw new InvalidOperationException($"Unexpected hand poses: idle={idleFingerFlex:F1}, run={runFingerFlex:F1}, wave={waveFingerFlex:F1}, index={sharedIndexFlex:F1}, middle={sharedMiddleFlex:F1}, middle leads={string.Join(", ", tips.Select(tip => tip.ToString("F4")))} m, moved skin={handSkinMoved}, skinned joints={playSmr.bones.Length}, index bound={Array.IndexOf(playSmr.bones, indexBone)}, max movement={posed.Zip(openHandSkin, (a, b) => (a - b).magnitude).Max():F4} m, nearest hand surface={openHandSkin.Min(vertex => (vertex - wrist).magnitude):F4} m.");
                                }
                                FinishReview(hairWindMaxDelta);
                                break;
                            }
                            foreach (var pair in SampleHairTips(gravitySpring))
                            {
                                float sag = Vector3.Dot(pair.Value - zeroGravityTips[pair.Key], Physics.gravity.normalized);
                                if (pair.Key.StartsWith("Hair_Fringe_", StringComparison.Ordinal))
                                    fringeSagMax = Mathf.Max(fringeSagMax, sag);
                                if (sag <= gravitySagMax) continue;
                                gravitySagMax = sag;
                                gravitySagChain = pair.Key;
                            }
                            if (!float.IsFinite(gravitySagMax) || gravitySagMax < .0006f || gravitySagMax > .045f)
                                throw new InvalidOperationException($"Hair gravity did not produce small downward settling: {gravitySagMax:F4} m.");
                            ShootGravity("29_hair_gravity_on.png");
                            ShootFace("31_fringe_gravity_on.png");
                            if (gravitySpring.ChainCount == GravityChains.Length &&
                                (!float.IsFinite(fringeSagMax) || fringeSagMax < .00005f || fringeSagMax > .012f))
                                throw new InvalidOperationException($"Fringe did not settle under gravity: {fringeSagMax:F5} m.");
                            var handPose = playSuiyue.GetComponent<SuiyueHandPose>();
                            if (handPose != null)
                            {
                                playAnim.Play("Wave", 0, .33f);
                                playAnim.Update(0f);
                            }
                            else FinishReview(hairWindMaxDelta);
                            break;
                        }
                        if (facialReviewFrames >= 0)
                        {
                            var activeFace = playSuiyue.GetComponent<SuiyueFaceController>();
                            var faceMesh = playSmr.sharedMesh;
                            activeBlinkMax = Mathf.Max(activeBlinkMax, playSmr.GetBlendShapeWeight(faceMesh.GetBlendShapeIndex("Blink")));
                            activeSmileMax = Mathf.Max(activeSmileMax, playSmr.GetBlendShapeWeight(faceMesh.GetBlendShapeIndex("Mouth_Smile")));
                            ShootFace($"face_motion/{facialReviewFrames:D2}.png");
                            if (++facialReviewFrames == 8) activeFace.SetEmotion(SuiyueEmotion.Happy);
                            if (facialReviewFrames < 29) break;
                            if (activeBlinkMax < 82f || activeSmileMax < 55f || activeSmileMax > 69f ||
                                playSmr.GetBlendShapeWeight(faceMesh.GetBlendShapeIndex("Blink")) > 1f)
                                throw new InvalidOperationException("The face controller did not blink, reopen and reach the smile.");
                            ShootFace("25_runtime_smile.png");
                            var gravitySpring = playSuiyue.GetComponent<CharacterSpringBone>();
                            playAnim.speed = 0f;
                            gravitySpring.SetWind(Vector3.zero, 0f);
                            gravitySpring.SetHairGravityScale(0f);
                            gravityReviewFrame = 0;
                            break;
                        }
                        if (runStopFrames >= 0)
                        {
                            var legs = playSuiyue.GetComponent<SuiyueLegPoseCorrection>();
                            if (legs != null && legs.RunIkWeight > 0.02f && legs.RunIkWeight < 0.98f)
                                sawRunIkBlend = true;
                            RecordBodySpringMotion();
                            Shoot(playCam, $"run_stop/{runStopFrames:D2}.png",
                                new Vector3(1.52f, 0.92f, 2.44f), new Vector3(0f, 0.90f, 0f), 38f);
                            if (++runStopFrames < 13) break;
                            if (legs != null && (!sawRunIkBlend || legs.RunIkWeight > 0.001f))
                                throw new InvalidOperationException("The running IK did not blend out after stopping.");
                            var bodySprings = playSuiyue.GetComponent<CharacterSpringBone>();
                            if (bodySprings.BreastCount == 4 &&
                                (chestSpringMax < 0.0001f || chestSpringMax > 0.00361f
                                 || gluteSpringMax < 0.0001f || gluteSpringMax > 0.00261f))
                                throw new InvalidOperationException("Body spring motion was missing or exceeded its configured bound.");
                            if (bodySprings.ChainCount >= 9 &&
                                (!float.IsFinite(crownWindMax) || crownWindMax < 0.4f ||
                                 !float.IsFinite(crownRunMax) || crownRunMax < 0.4f))
                                throw new InvalidOperationException("Crown spring bones did not respond to wind and running.");
                            if (bodySprings.ChainCount == GravityChains.Length &&
                                (!float.IsFinite(fringeWindMax) || fringeWindMax < .4f ||
                                 !float.IsFinite(fringeRunMax) || fringeRunMax < .4f))
                                throw new InvalidOperationException("Fringe spring bones did not respond to wind and running.");
                            var face = playSuiyue.GetComponent<SuiyueFaceController>();
                            if (face != null && playSmr != null && playSmr.sharedMesh.GetBlendShapeIndex("Blink") >= 0)
                            {
                                Directory.CreateDirectory(Path.Combine(ReviewDir, "face_motion"));
                                facialReviewFrames = 0;
                                ResetBS();
                                face.enabled = true;
                                face.SetEmotion(SuiyueEmotion.Neutral);
                                face.BlinkOnce();
                            }
                            else FinishReview(hairWindMaxDelta);
                            break;
                        }
                        if (hairWindFrame == 20)
                        {
                            if (runWarmupFrames++ < 12) break;
                            var cycle = playAnim.GetCurrentAnimatorStateInfo(0).normalizedTime;
                            if (capturedRunFrames == 0)
                            {
                                runFingerFlex = FingerFlex(HumanBodyBones.RightIndexProximal);
                                if (runFingerFlex >= 0f) ShootHand("35_hand_run.png");
                                initialRunCycle = cycle;
                                foreach (var bone in hairWindBaseline.Keys.ToArray())
                                    hairWindBaseline[bone] = bone.localRotation;
                            }
                            runHairMotionMaxDelta = Mathf.Max(runHairMotionMaxDelta,
                                hairWindBaseline.Max(bone => Quaternion.Angle(bone.Value, bone.Key.localRotation)));
                            crownRunMax = Mathf.Max(crownRunMax, HairAngleDelta("Hair_Crown_"));
                            float fringeAngle = HairAngleDelta("Hair_Fringe_");
                            if (fringeAngle > fringeRunMax)
                            {
                                fringeRunMax = fringeAngle;
                                var head = playAnim.GetBoneTransform(HumanBodyBones.Head).position;
                                Shoot(playCam, "32_fringe_running.png", head + new Vector3(.31f, .10f, .91f),
                                    head + new Vector3(0f, .08f, 0f), 24f);
                            }
                            RecordBodySpringMotion();
                            Shoot(playCam, $"run_motion/{capturedRunFrames:D2}.png",
                                new Vector3(1.52f, 0.92f, 2.44f), new Vector3(0f, 0.90f, 0f), 38f);
                            if (++capturedRunFrames < 24) break;
                            if (cycle - initialRunCycle < 1f || runHairMotionMaxDelta < 0.5f)
                                throw new InvalidOperationException("The running review did not capture a full cycle with hair movement.");
                            var contacts = playSuiyue.GetComponent<SuiyueLegPoseCorrection>();
                            if (contacts != null && contacts.RunningContactsSampled == 0)
                                throw new InvalidOperationException("The running review did not sample a planted foot.");
                            Directory.CreateDirectory(Path.Combine(ReviewDir, "run_stop"));
                            runStopFrames = 0;
                            playAnim.SetFloat("Speed", 0f);
                            playAnim.CrossFadeInFixedTime("Idle", 0.23f, 0);
                            break;
                        }
                        hairWindMaxDelta = Mathf.Max(hairWindMaxDelta,
                            hairWindBaseline.Max(bone => Quaternion.Angle(bone.Value, bone.Key.localRotation)));
                        crownWindMax = Mathf.Max(crownWindMax, HairAngleDelta("Hair_Crown_"));
                        fringeWindMax = Mathf.Max(fringeWindMax, HairAngleDelta("Hair_Fringe_"));
                        Shoot(playCam, $"hair_motion/{hairWindFrame:D2}.png",
                            new Vector3(0.59f, 1.67f, -1.08f), new Vector3(0f, 1.56f, 0f), 31f);
                        if (++hairWindFrame == 10)
                            playSuiyue.GetComponent<CharacterSpringBone>().SetWind(new Vector3(-4f, 0f, 1f));
                        if (hairWindFrame < 20)
                            break;
                        if (!float.IsFinite(hairWindMaxDelta) || hairWindMaxDelta < 0.5f)
                            throw new InvalidOperationException($"Hair spring chains did not respond to wind: {hairWindMaxDelta:F2} degrees.");
                        Shoot(playCam, "20_hair_wind.png", new Vector3(0.38f, 1.45f, -1.20f), new Vector3(0f, 1.39f, 0f), 31f);
                        playSuiyue.GetComponent<CharacterSpringBone>().SetWind(Vector3.zero);
                        playAnim.speed = 1f;
                        playAnim.SetFloat("Speed", 4.4f);
                        playAnim.Play("Run", 0, 0.1f);
                        playAnim.Update(0f);
                        playCam.backgroundColor = new Color(0.88f, 0.88f, 0.92f);
                        var runSun = GameObject.Find("KeySun")?.GetComponent<Light>();
                        if (runSun != null)
                        {
                            runSun.intensity = 1.1f;
                            runSun.color = new Color(1.0f, 0.96f, 0.90f);
                            runSun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
                        }
                        break;
                }

                void FinishReview(float windAngle)
                {
                        Time.captureFramerate = 0;
                        var clips = LoadClips().Values.OrderBy(c => c.name).ToList();
                        WriteReport(playSuiyue, clips, windAngle);
                        hairWindBaseline = null;
                        SessionState.SetBool(PendingReviewKey, false);
                        EditorApplication.update -= PlayReviewTick;
                        Debug.Log("[SuiyueImportSetup] BuildAndReview Play Mode shots succeeded.");
                        EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                SessionState.SetBool(PendingReviewKey, false);
                EditorApplication.update -= PlayReviewTick;
                Debug.LogError("[SuiyueImportSetup] PlayReviewTick FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        static void ShootFace(string filename)
            => Shoot(playCam, filename, new Vector3(0.065f, 1.55f, 0.96f), new Vector3(0f, 1.525f, 0f), 23f);

        static float FingerFlex(HumanBodyBones proximal)
        {
            var a = playAnim.GetBoneTransform(proximal);
            var b = playAnim.GetBoneTransform(proximal + 1);
            var c = playAnim.GetBoneTransform(proximal + 2);
            return a != null && b != null && c != null ? Vector3.Angle(b.position - a.position, c.position - b.position) : -1f;
        }

        static Vector3[] BakeSkin()
        {
            var mesh = new Mesh();
            try
            {
                playSmr.BakeMesh(mesh, useScale: true);
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = playSmr.transform.TransformPoint(vertices[i]);
                return vertices;
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        static Vector3 FingerTip(HumanBodyBones distal)
        {
            var tip = playAnim.GetBoneTransform(distal).position;
            return tip + (tip - playAnim.GetBoneTransform(distal - 1).position) * .72f;
        }

        static void ShootHand(string filename, bool captureSide = false, bool captureOpenViews = false)
        {
            var wrist = playAnim.GetBoneTransform(HumanBodyBones.RightHand).position;
            var index = playAnim.GetBoneTransform(HumanBodyBones.RightIndexProximal).position;
            var little = playAnim.GetBoneTransform(HumanBodyBones.RightLittleProximal).position;
            var across = (index - little).normalized;
            var forward = ((index + little) * .5f - wrist).normalized;
            var normal = Vector3.Cross(forward, across).normalized;
            var handPose = playSuiyue.GetComponent<SuiyueHandPose>();
            if (handPose != null && handPose.TryGetHandBack(false, out var back)) normal = back;
            else if (Vector3.Dot(normal, wrist - playAnim.transform.position) < 0f) normal = -normal;
            Vector3 nailEdge = across;
            if (handPose != null && handPose.TryGetMiddleNailNormal(false, out var nailNormal))
            {
                var distal = playAnim.GetBoneTransform(HumanBodyBones.RightMiddleDistal).position;
                var intermediate = playAnim.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate).position;
                nailEdge = Vector3.Cross(nailNormal, distal - intermediate).normalized;
                if (Vector3.Dot(nailEdge, across) < 0f) nailEdge = -nailEdge;
            }
            var target = wrist + forward * .080f;
            var preview = new GameObject("Baked hand review") { layer = playSmr.gameObject.layer };
            preview.transform.SetParent(playSmr.transform, false);
            var frozenSkin = new Mesh();
            bool previouslyHidden = playSmr.forceRenderingOff;
            try
            {
                playSmr.BakeMesh(frozenSkin, useScale: true);
                preview.AddComponent<MeshFilter>().sharedMesh = frozenSkin;
                preview.AddComponent<MeshRenderer>().sharedMaterials = playSmr.sharedMaterials;
                playSmr.forceRenderingOff = true;
                Shoot(playCam, filename, target + .52f * normal, target, 27f, forward);
                if (captureSide)
                {
                    Shoot(playCam, "38_hand_shared_middle_side.png", target + .52f * nailEdge, target, 27f, forward, .125f);
                    Shoot(playCam, "41_hand_shared_middle_palm.png", target - .52f * normal, target, 27f, forward);
                    Shoot(playCam, "42_hand_shared_middle_little_side.png", target - .52f * across, target, 27f, forward);
                    Shoot(playCam, "43_hand_shared_middle_oblique.png", target + .19f * normal + .48f * across, target, 27f, forward);
                }
                if (captureOpenViews)
                {
                    Shoot(playCam, "39_hand_open_palm.png", target - .52f * normal, target, 27f, forward);
                    Shoot(playCam, "40_hand_open_side.png", target + .52f * nailEdge, target, 27f, forward, .125f);
                }
            }
            finally
            {
                playSmr.forceRenderingOff = previouslyHidden;
                UnityEngine.Object.DestroyImmediate(preview);
                UnityEngine.Object.DestroyImmediate(frozenSkin);
            }
        }

        static void ShootGravity(string filename)
            => Shoot(playCam, filename, new Vector3(.63f, 1.50f, -1.34f), new Vector3(0f, 1.39f, 0f), 34f);

        static Dictionary<string, Vector3> SampleHairTips(CharacterSpringBone spring)
        {
            var samples = new Dictionary<string, Vector3>(GravityChains.Length);
            foreach (var name in GravityChains)
            {
                if (spring.TryGetHairChainTip(name, out var tip)) samples.Add(name, tip);
            }
            return samples;
        }

        static float HairAngleDelta(string prefix)
        {
            float max = 0f;
            foreach (var bone in hairWindBaseline)
            {
                if (bone.Key.name.StartsWith(prefix, StringComparison.Ordinal))
                    max = Mathf.Max(max, Quaternion.Angle(bone.Value, bone.Key.localRotation));
            }
            return max;
        }

        static void RecordBodySpringMotion()
        {
            var spring = playSuiyue.GetComponent<CharacterSpringBone>();
            if (spring == null) return;
            foreach (string side in new[] { "L", "R" })
            {
                if (spring.TryGetBodySpringOffset("Chest_" + side, out float chest))
                    chestSpringMax = Mathf.Max(chestSpringMax, chest);
                if (spring.TryGetBodySpringOffset("Glute_" + side, out float glute))
                    gluteSpringMax = Mathf.Max(gluteSpringMax, glute);
            }
        }

        static void CompareRunHairClearance()
        {
            var hair = playAnim.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Single(renderer => renderer.name == "Suiyue_Hair");
            int left = hair.sharedMesh.GetBlendShapeIndex("Hair_ArmSweep_Left");
            int right = hair.sharedMesh.GetBlendShapeIndex("Hair_ArmSweep_Right");
            if (left < 0 || right < 0) return;

            var bones = new[]
            {
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.043f),
                (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.043f),
                (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.035f),
                (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.035f),
            };
            var capsules = bones.Select(pair =>
            {
                var start = playAnim.GetBoneTransform(pair.Item1).position;
                var end = playAnim.GetBoneTransform(pair.Item2).position;
                var axis = end - start;
                return (start, axis, axis.sqrMagnitude, radiusSq: pair.Item3 * pair.Item3);
            }).ToArray();
            var baked = new Mesh();
            int CountInsideArms()
            {
                hair.BakeMesh(baked);
                var count = 0;
                foreach (var vertex in baked.vertices)
                {
                    var p = hair.transform.TransformPoint(vertex);
                    foreach (var (start, axis, axisSq, radiusSq) in capsules)
                    {
                        float t = Mathf.Clamp01(Vector3.Dot(p - start, axis) / axisSq);
                        if ((p - (start + axis * t)).sqrMagnitude >= radiusSq) continue;
                        count++;
                        break;
                    }
                }
                return count;
            }

            float leftWeight = hair.GetBlendShapeWeight(left);
            float rightWeight = hair.GetBlendShapeWeight(right);
            try
            {
                int corrected = CountInsideArms();
                hair.SetBlendShapeWeight(left, 0f);
                hair.SetBlendShapeWeight(right, 0f);
                int original = CountInsideArms();
                runClearanceReport = $"Run hair vertices inside arm proxy capsules: {original} → {corrected} | sweep L/R: {leftWeight:F1}/{rightWeight:F1}";
            }
            finally
            {
                hair.SetBlendShapeWeight(left, leftWeight);
                hair.SetBlendShapeWeight(right, rightWeight);
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        static void Shoot(Camera cam, string fileName, Vector3 pos, Vector3 lookAt, float fov, Vector3? up = null,
            float? orthographicSize = null)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, up ?? Vector3.up);
            cam.fieldOfView = fov;

            int w = 900, h = 1200;
            var hiDesc = new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 4,
                useMipMap = false,
                autoGenerateMips = false,
            };
            var hiResRt = RenderTexture.GetTemporary(hiDesc);
            var outRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            bool prevOrthographic = cam.orthographic;
            float prevSize = cam.orthographicSize;
            try
            {
                if (orthographicSize.HasValue)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = orthographicSize.Value;
                }
                cam.targetTexture = hiResRt;
                cam.Render();
                Graphics.Blit(hiResRt, outRt);
                RenderTexture.active = outRt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(ReviewDir, fileName), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                cam.orthographic = prevOrthographic;
                cam.orthographicSize = prevSize;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(hiResRt);
                RenderTexture.ReleaseTemporary(outRt);
            }
        }

        static void WriteReport(GameObject suiyue, List<AnimationClip> clips, float windAngle)
        {
            var lines = new List<string>();
            var anim = suiyue.GetComponent<Animator>();
            var spring = suiyue.GetComponent<CharacterSpringBone>();
            lines.Add($"Prefab: {PrefabPath}");
            lines.Add($"Avatar: {anim?.avatar?.name} | valid={anim?.avatar?.isValid} | human={anim?.avatar?.isHuman}");
            lines.Add($"Scale: {suiyue.transform.lossyScale.ToString("F3")}");
            lines.Add($"SpringBoneChains: {spring?.ChainCount ?? 0} | BodySprings: {spring?.BreastCount ?? 0}");
            lines.Add($"BodySpringOffsetMaxMm: chest={1000f * chestSpringMax:F2} | glute={1000f * gluteSpringMax:F2}");
            lines.Add($"RunIkBlendOutObserved: {sawRunIkBlend}");
            lines.Add($"WindResponseMaxLocalRotationDeg: {windAngle:F2}");
            lines.Add($"CrownMaxLocalRotationDeg: wind={crownWindMax:F2} | running={crownRunMax:F2}");
            lines.Add($"FringeMaxLocalRotationDeg: wind={fringeWindMax:F2} | running={fringeRunMax:F2}");
            lines.Add($"FringeGravityDownwardTipMaxMm: {1000f * fringeSagMax:F2}");
            lines.Add($"RuntimeFaceBlinkMax: {activeBlinkMax:F1} | RuntimeFaceSmileMax: {activeSmileMax:F1}");
            lines.Add($"RestGravityDownwardTipMaxMm: {1000f * gravitySagMax:F2} | Chain: {gravitySagChain}");
            lines.Add($"RunningWithoutExternalWindMaxLocalHairRotationDeg: {runHairMotionMaxDelta:F2}");
            if (!string.IsNullOrEmpty(runClearanceReport)) lines.Add(runClearanceReport);
            var legs = suiyue.GetComponent<SuiyueLegPoseCorrection>();
            if (legs != null)
                lines.Add($"SampledKneeFlexionDeg: {legs.MaxSampledKneeFlexion:F1} | RunningContacts: {legs.RunningContactsSampled} | MaxBallGroundGapM: {legs.MaxRunningContactGap:F4}");
            int mappedFingers = 0;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                for (int hb = (int)HumanBodyBones.LeftThumbProximal; hb <= (int)HumanBodyBones.RightLittleDistal; hb++)
                {
                    if (anim.GetBoneTransform((HumanBodyBones)hb) != null) mappedFingers++;
                }
            }
            lines.Add($"HumanoidFingerBonesMapped: {mappedFingers}/30");
            lines.Add($"FingerFlexDeg: idle={idleFingerFlex:F1} | run={runFingerFlex:F1} | wave={waveFingerFlex:F1} | shared index={sharedIndexFlex:F1} | shared middle={sharedMiddleFlex:F1}");
            lines.Add($"MiddleFingerLeadMm: {sharedMiddleLead * 1000f:F1}");
            lines.Add($"HandSkinChange: vertices over 2 mm={handSkinMoved} | max mm={1000f * handSkinMax:F2}");

            var smrs = suiyue.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in smrs)
            {
                int tris = smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0;
                int verts = smr.sharedMesh != null ? smr.sharedMesh.vertexCount : 0;
                int bsCount = smr.sharedMesh != null ? smr.sharedMesh.blendShapeCount : 0;
                var bsNames = new List<string>();
                for (int i = 0; i < bsCount; i++) bsNames.Add(smr.sharedMesh.GetBlendShapeName(i));
                lines.Add($"Mesh {smr.name}: verts={verts}, tris={tris}, blendShapes={bsCount} [{string.Join(", ", bsNames)}]");
            }
            foreach (var c in clips)
            {
                lines.Add($"Clip: {c.name} | length={c.length:F3}s | fps={c.frameRate} | loop={c.isLooping} | humanMotion={c.humanMotion}");
            }
            File.WriteAllLines(Path.Combine(ReviewDir, "report.txt"), lines);
        }
    }
}

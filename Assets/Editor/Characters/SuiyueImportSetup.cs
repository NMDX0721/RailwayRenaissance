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
    /// Configures Suiyue_Base textures, Humanoid FBX import (with 16 BlendShapes & 15 SpringBones),
    /// 9-clip 60fps AnimatorController, Prefab, and headless visual review renders.
    /// Batch entrypoint: RailwayRenaissance.Characters.EditorTools.SuiyueImportSetup.BuildAndReview
    /// </summary>
    [InitializeOnLoad]
    public static class SuiyueImportSetup
    {
        const string PendingReviewKey = "SuiyueImportSetup.PendingReview";
        const string WorldReviewKey = "SuiyueImportSetup.PendingWorldReview";
        const string WufengScenePath = "Assets/Scenes/WufengCorridor_V1.unity";
        const string RootDir = "Assets/Models/Characters/Suiyue";
        const string TexDir = RootDir + "/Textures";
        const string MatDir = RootDir + "/Materials";
        const string PrefabDir = "Assets/Prefabs/Characters";
        const string ReviewDir = "tools/character_assets/review/suiyue_v1";

        const string AlbedoPath = TexDir + "/Suiyue_Albedo.png";
        const string HairAlbedoPath = TexDir + "/Suiyue_Hair_Albedo.png";
        const string HairV2AlbedoPath = TexDir + "/Suiyue_Hair_V2_Albedo.png";
        const string HairV2NormalPath = TexDir + "/Suiyue_Hair_V2_Normal.png";
        const string NormalPath = TexDir + "/Suiyue_Normal.png";
        const string MaskMapPath = TexDir + "/Suiyue_MaskMap.png";

        const string BaseFbxPath = RootDir + "/Suiyue_Base.fbx";
        const string AnimFbxPath = RootDir + "/Suiyue_Anim_Mixamo.fbx";
        const string AnimLibFbxPath = RootDir + "/Suiyue_Anim_Library.fbx";
        const string ToonMatPath = MatDir + "/Suiyue_Toon.mat";
        const string HairMatPath = MatDir + "/Suiyue_Hair.mat";
        const string LitMatPath = MatDir + "/Suiyue_Lit.mat";
        const string ControllerPath = RootDir + "/Suiyue_Animator.controller";
        const string PrefabPath = PrefabDir + "/Suiyue_Base.prefab";

        static int playStep;
        static GameObject playSuiyue;
        static Camera playCam;
        static SkinnedMeshRenderer playSmr;
        static Animator playAnim;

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

            var existing = GameObject.Find("Suiyue_WorldNPC");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new FileNotFoundException("Missing prefab: " + PrefabPath);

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
            var (toonMat, hairMat) = CreateOrUpdateMaterials();
            var controller = CreateOrUpdateAnimatorController();
            CreateOrUpdatePrefab(toonMat, hairMat, controller, avatar);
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
            SetTextureImport(AlbedoPath, isNormal: false, isSrgb: true, pcMaxSize: 8192, androidMaxSize: 2048);
            SetTextureImport(HairAlbedoPath, isNormal: false, isSrgb: true, pcMaxSize: 8192, androidMaxSize: 2048);
            SetTextureImport(HairV2AlbedoPath, isNormal: false, isSrgb: true, pcMaxSize: 4096, androidMaxSize: 2048);
            SetTextureImport(HairV2NormalPath, isNormal: true, isSrgb: false, pcMaxSize: 4096, androidMaxSize: 1024);
            SetTextureImport(NormalPath, isNormal: true, isSrgb: false, pcMaxSize: 4096, androidMaxSize: 1024);
            SetTextureImport(MaskMapPath, isNormal: false, isSrgb: false, pcMaxSize: 4096, androidMaxSize: 1024);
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

        static (Material toon, Material hair) CreateOrUpdateMaterials()
        {
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            var hairAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(HairAlbedoPath);
            var hairV2Albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(HairV2AlbedoPath);
            var hairV2Normal = AssetDatabase.LoadAssetAtPath<Texture2D>(HairV2NormalPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskMapPath);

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
                mat.SetTexture("_MaskMap", mask);
                mat.SetFloat("_SmoothnessScale", 0.35f);
                mat.SetColor("_ShadowColor", new Color(0.92f, 0.84f, 0.86f, 1f));
                mat.SetColor("_HairShadowColor", hairShadow);
                mat.SetFloat("_ShadowThreshold", 0.36f);
                mat.SetFloat("_ShadowSmooth", 0.14f);
                mat.SetFloat("_AmbientFloor", 0.28f);
                mat.SetFloat("_FaceNormalScale", 0.12f);
                mat.SetFloat("_FaceShadowSoft", 0.65f);
                mat.SetFloat("_SssIntensity", 0.14f);
                mat.SetFloat("_SpecIntensity", 0.20f);
                mat.SetFloat("_HairSpecIntensity", hairSpec);
                mat.SetFloat("_RimIntensity", 0.22f);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            var toon = BuildToonMat(ToonMatPath, albedo, normal, new Color(0.56f, 0.50f, 0.62f, 1f), 0.42f, 0.85f);
            var hair = BuildToonMat(
                HairMatPath,
                hairV2Albedo != null ? hairV2Albedo : hairAlbedo,
                hairV2Normal != null ? hairV2Normal : normal,
                new Color(0.38f, 0.30f, 0.46f, 1f),
                0.36f,
                0.65f);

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
                lit.SetTexture("_MetallicGlossMap", mask);
                lit.SetFloat("_Smoothness", 0.35f);
                EditorUtility.SetDirty(lit);
            }

            return (toon, hair);
        }

        static AnimatorController CreateOrUpdateAnimatorController()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var p in new[] { AnimLibFbxPath })
            {
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                {
                    if (!c.name.StartsWith("__preview__", StringComparison.Ordinal))
                        clips[c.name] = c;
                }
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
            var run = sm.AddState("Run"); run.motion = runClip;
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

        static void CreateOrUpdatePrefab(Material toonMat, Material hairMat, AnimatorController controller, Avatar avatar)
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
                    if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                        primarySmr = smr;
                    else if (primarySmr == null)
                        primarySmr = smr;

                    var targetMat = smr.name.Contains("Hair", StringComparison.OrdinalIgnoreCase) && hairMat != null
                        ? hairMat
                        : toonMat;
                    var mats = new Material[Mathf.Max(1, smr.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = targetMat;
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

                var face = inst.GetComponent<SuiyueFaceController>();
                if (face == null) face = inst.AddComponent<SuiyueFaceController>();
                face.BindMesh(primarySmr);

                var spring = inst.GetComponent<CharacterSpringBone>();
                if (spring == null) spring = inst.AddComponent<CharacterSpringBone>();
                spring.AutoSetupChains();

                PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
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
                            if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                            {
                                playSmr = smr;
                                break;
                            }
                            if (playSmr == null) playSmr = smr;
                        }
                    }
                    if (playSuiyue == null || playCam == null) return;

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
                        Shoot(playCam, "01_front_full.png", new Vector3(0f, 0.88f, 2.55f), new Vector3(0f, 0.84f, 0f), 38f);
                        Shoot(playCam, "02_side_right.png", new Vector3(2.55f, 0.88f, 0f), new Vector3(0f, 0.84f, 0f), 38f);
                        Shoot(playCam, "03_back_full.png", new Vector3(0f, 0.88f, -2.55f), new Vector3(0f, 0.84f, 0f), 38f);
                        Shoot(playCam, "04_face_closeup.png", new Vector3(0.06f, 1.46f, 0.68f), new Vector3(0f, 1.43f, 0f), 30f);
                        ResetBS(); SetBS("Eye_Smile", 80f); SetBS("Mouth_Smile", 85f); SetBS("Brow_Up", 25f);
                        break;
                    case 4:
                        Shoot(playCam, "07_face_smile.png", new Vector3(0.06f, 1.46f, 0.68f), new Vector3(0f, 1.43f, 0f), 30f);
                        ResetBS(); SetBS("Blink", 100f); SetBS("Mouth_Smile", 30f);
                        break;
                    case 6:
                        Shoot(playCam, "08_face_blink.png", new Vector3(0.06f, 1.46f, 0.68f), new Vector3(0f, 1.43f, 0f), 30f);
                        ResetBS(); SetBS("Eye_Wide", 85f); SetBS("Brow_Up", 85f); SetBS("Mouth_O", 85f);
                        break;
                    case 8:
                        Shoot(playCam, "09_face_surprised.png", new Vector3(0.06f, 1.46f, 0.68f), new Vector3(0f, 1.43f, 0f), 30f);
                        ResetBS();
                        playAnim.Play("Wave", 0, 0.33f);
                        playAnim.Update(0f);
                        break;
                    case 10:
                        Shoot(playCam, "10_pose_wave.png", new Vector3(0.65f, 0.92f, 2.35f), new Vector3(0f, 0.84f, 0f), 38f);
                        playAnim.Play("Sit_Idle", 0, 0.25f);
                        playAnim.Update(0f);
                        break;
                    case 12:
                        Shoot(playCam, "11_pose_sit.png", new Vector3(1.65f, 0.80f, 1.85f), new Vector3(0f, 0.55f, 0f), 38f);
                        playAnim.Play("Walk", 0, 0.35f);
                        playAnim.Update(0f);
                        break;
                    case 14:
                        Shoot(playCam, "05_walk_pose.png", new Vector3(1.55f, 0.95f, 2.15f), new Vector3(0f, 0.84f, 0f), 38f);
                        playAnim.Play("Run", 0, 0.35f);
                        playAnim.Update(0f);
                        break;
                    case 16:
                        Shoot(playCam, "06_run_pose.png", new Vector3(1.55f, 0.95f, 2.15f), new Vector3(0f, 0.84f, 0f), 38f);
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
                        var clips = new List<AnimationClip>();
                        foreach (var p in new[] { AnimLibFbxPath })
                        {
                            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                                if (!c.name.StartsWith("__preview__", StringComparison.Ordinal)) clips.Add(c);
                        }
                        clips = clips.OrderBy(c => c.name).ToList();
                        WriteReport(playSuiyue, clips);
                        SessionState.SetBool(PendingReviewKey, false);
                        EditorApplication.update -= PlayReviewTick;
                        Debug.Log("[SuiyueImportSetup] BuildAndReview Play Mode shots succeeded.");
                        EditorApplication.Exit(0);
                        break;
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

        static void Shoot(Camera cam, string fileName, Vector3 pos, Vector3 lookAt, float fov)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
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
            try
            {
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
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(hiResRt);
                RenderTexture.ReleaseTemporary(outRt);
            }
        }

        static void WriteReport(GameObject suiyue, List<AnimationClip> clips)
        {
            var lines = new List<string>();
            var anim = suiyue.GetComponent<Animator>();
            var spring = suiyue.GetComponent<CharacterSpringBone>();
            lines.Add($"Prefab: {PrefabPath}");
            lines.Add($"Avatar: {anim?.avatar?.name} | valid={anim?.avatar?.isValid} | human={anim?.avatar?.isHuman}");
            lines.Add($"Scale: {suiyue.transform.lossyScale.ToString("F3")}");
            lines.Add($"SpringBoneChains: {spring?.ChainCount ?? 0} | BreastSprings: {spring?.BreastCount ?? 0}");
            int mappedFingers = 0;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                for (int hb = (int)HumanBodyBones.LeftThumbProximal; hb <= (int)HumanBodyBones.RightLittleDistal; hb++)
                {
                    if (anim.GetBoneTransform((HumanBodyBones)hb) != null) mappedFingers++;
                }
            }
            lines.Add($"HumanoidFingerBonesMapped: {mappedFingers}/30");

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

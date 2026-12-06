using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    [InitializeOnLoad]
    public static class ProtagonistImportSetup
    {
        const string Root = "Assets/Models/Characters/Protagonist/";
        const string Prefab = "Assets/Resources/World/Protagonist.prefab";
        const string ReviewKey = "Wufeng.Protagonist.Pending";
        const string Scene = "Assets/Scenes/WufengCorridor_V1.unity";
        static double deadline;
        static Transform[] springBones;
        static Quaternion[] springRest;
        static float[] springMax;
        static Vector3 bellyRest;
        static float bellyTravel;
        static float bellySettleTime;
        static int springFrames, lastSpringFrame;
        static SkinnedMeshRenderer reviewSkin;
        static Transform reviewFinger;
        static Quaternion fingerRest;
        static float fingerMotion;
        static CorridorProtagonist expressionPlayer;
        static int expressionShot, expressionFrame;
        static Vector3[] neutralHandPose;
        static Vector3 gestureStartWrist;
        static Quaternion gestureStartThenar;
        static int gestureTurnFrames;
        static int handRecordingStartFrame = -1, lastHandRecordingFrame = -1;
        static bool gesturePoseReviewed;
        static int handRecordingIntersectionFrames;
        static int palmReviewSide = -1;
        static float palmReviewStart = -1f;
        static float liveBraceStart = -1f, gestureStart = -1f;
        static int liveBraceFrame;

        static ProtagonistImportSetup()
        {
            if (SessionState.GetBool(ReviewKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 90;
                EditorApplication.update += Review;
            }
        }

        [MenuItem("Railway Renaissance/Characters/Build Protagonist")]
        public static void Build()
        {
            ImportModel("Protagonist", false);
            var walk = ImportModel("Protagonist_Walk", true);
            var run = ImportModel("Protagonist_Run", true);
            var material = GetMaterial();
            var handMaterial = GetHandMaterial(material);
            var nailMaterial = GetNailMaterial(handMaterial);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Protagonist.fbx");
            var container = new GameObject("林彪悍 · 操控角色 1");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container.transform);
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                CheckBindings(model.transform, walk);
                CheckBindings(model.transform, run);
                animator.runtimeAnimatorController = BuildController(model.transform, walk, run);
                ConfigureSprings(model.transform, container);

                var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                Require(renderers.Length > 0, "Player model has no skinned mesh");
                var face = renderers.FirstOrDefault(renderer =>
                    renderer.sharedMesh.GetBlendShapeIndex("Smile") >= 0 &&
                    renderer.sharedMesh.GetBlendShapeIndex("Focus") >= 0 &&
                    renderer.sharedMesh.GetBlendShapeIndex("Squeeze") >= 0);
                Require(face != null, "Protagonist facial shapes are missing");
                Require(face.sharedMesh.subMeshCount == 3, "Protagonist hand or nail material region is missing");
                int[] regions = Enumerable.Range(0, 3).OrderByDescending(i => face.sharedMesh.GetIndexCount(i)).ToArray();
                var characterMaterials = new Material[3];
                characterMaterials[regions[0]] = material;
                characterMaterials[regions[1]] = handMaterial;
                characterMaterials[regions[2]] = nailMaterial;
                Bounds bounds = default;
                bool hasGeometry = false;
                foreach (var renderer in renderers)
                {
                    renderer.sharedMaterials = renderer == face ? characterMaterials :
                        renderer.sharedMaterials.Select(_ => material).ToArray();
                    for (int shape = 0; shape < renderer.sharedMesh.blendShapeCount; shape++)
                        renderer.SetBlendShapeWeight(shape, 0f);
                    foreach (Vector3 vertex in renderer.sharedMesh.vertices)
                    {
                        Vector3 world = renderer.transform.TransformPoint(vertex);
                        if (!hasGeometry)
                        {
                            bounds = new Bounds(world, Vector3.zero);
                            hasGeometry = true;
                        }
                        else bounds.Encapsulate(world);
                    }
                }
                Require(bounds.size.y > 0.001f, "Player model has no height");
                float scale = 1.70f / bounds.size.y;
                model.transform.localScale *= scale;
                var soleCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                var pivot = model.transform.localPosition;
                model.transform.localPosition = (pivot - soleCenter) * scale;

                container.AddComponent<CorridorProtagonist>().Configure(animator, face);
                if (!AssetDatabase.IsValidFolder("Assets/Resources/World"))
                    AssetDatabase.CreateFolder("Assets/Resources", "World");
                PrefabUtility.SaveAsPrefabAsset(container, Prefab, out bool saved);
                Require(saved, "Player prefab save failed");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(container);
            }
            AssetDatabase.SaveAssets();
        }

        static void CheckBindings(Transform model, AnimationClip clip)
        {
            var paths = AnimationUtility.GetCurveBindings(clip)
                .Where(binding => binding.type == typeof(Transform) && !string.IsNullOrEmpty(binding.path))
                .Select(binding => binding.path).Distinct().ToArray();
            int matched = paths.Count(path => model.Find(path) != null);
            Require(clip.length > .3f && clip.length < 2f,
                $"{clip.name} must contain a single stride cycle, got {clip.length:F2}s");
            Require(matched >= 12, $"{clip.name} has insufficient bone bindings: {matched}/{paths.Length}. " +
                $"Clip: {paths.FirstOrDefault()}; Model: {string.Join(", ", model.GetComponentsInChildren<Transform>().Take(6).Select(t => AnimationUtility.CalculateTransformPath(t, model)))}");
        }

        static void ConfigureSprings(Transform model, GameObject container)
        {
            var nodes = model.GetComponentsInChildren<Transform>();
            CharacterSpringBone.BreastSpring Region(string name, float stiffness, float damping, float inertia, float angle, float offset)
            {
                return new CharacterSpringBone.BreastSpring
                {
                    name = name,
                    bone = nodes.Single(t => t.name == name),
                    stiffness = stiffness,
                    damping = damping,
                    inertiaScale = inertia,
                    gravitySag = .0015f,
                    maxAngleDeg = angle,
                    maxLocalOffset = offset,
                    facesBackward = name.StartsWith("Glute_", StringComparison.Ordinal)
                };
            }
            var belly = Region("Belly", 106, 15, .79f, 7.5f, .009f);
            belly.maxWorldOffset = .007f;
            belly.accelerationResponse = 18f;
            container.AddComponent<CharacterSpringBone>().ConfigureBodySprings(
                Region("Chest_L", 160, 17, .63f, 6, .007f),
                Region("Chest_R", 160, 17, .63f, 6, .007f),
                belly,
                Region("Glute_L", 174, 18, .59f, 5, .006f),
                Region("Glute_R", 174, 18, .59f, 5, .006f));
        }

        static AnimationClip ImportModel(string name, bool animation)
        {
            string path = Root + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.preserveHierarchy = true;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = animation;
            importer.importBlendShapes = !animation;
            if (!animation) importer.importNormals = ModelImporterNormals.Import;
            importer.isReadable = !animation;
            importer.importBlendShapeDeformPercent = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            if (animation)
            {
                var clip = importer.defaultClipAnimations.Single();
                clip.name = name.EndsWith("_Walk", StringComparison.Ordinal) ? "Walk" : "Run";
                clip.loopTime = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                importer.clipAnimations = new[] { clip };
            }
            importer.SaveAndReimport();
            return animation
                ? AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(clip => !clip.name.StartsWith("__preview__"))
                : null;
        }

        static Material GetMaterial()
        {
            string path = Root + "Protagonist.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", ImportTexture("Albedo", true, false, 4096, 2048));
            material.SetTexture("_BumpMap", ImportTexture("Normal", false, true, 2048, 1024));
            material.SetTexture("_MetallicGlossMap", ImportTexture("MetalSmooth", false, false, 2048, 1024));
            material.SetFloat("_Smoothness", .23f);
            material.SetFloat("_BumpScale", .27f);
            material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
            material.SetColor("_EmissionColor", new Color(.24f, .19f, .16f));
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            material.EnableKeyword("_EMISSION");
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GetHandMaterial(Material atlas)
        {
            string path = Root + "ProtagonistHands.mat";
            var skin = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (skin == null)
            {
                skin = new Material(atlas);
                AssetDatabase.CreateAsset(skin, path);
            }
            skin.CopyPropertiesFromMaterial(atlas);
            skin.SetTexture("_BaseMap", null);
            skin.SetFloat("_Metallic", 0f);
            skin.SetFloat("_Smoothness", .095f);
            skin.SetFloat("_BumpScale", .18f);
            skin.SetFloat("_SpecularHighlights", 0f);
            skin.SetFloat("_EnvironmentReflections", 0f);
            skin.SetColor("_BaseColor", new Color(.64f, .50f, .41f));
            skin.SetColor("_EmissionColor", Color.black);
            skin.DisableKeyword("_METALLICSPECGLOSSMAP");
            skin.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            skin.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(skin);
            return skin;
        }

        static Material GetNailMaterial(Material skin)
        {
            string path = Root + "ProtagonistNails.mat";
            var nail = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (nail == null)
            {
                nail = new Material(skin);
                AssetDatabase.CreateAsset(nail, path);
            }
            nail.CopyPropertiesFromMaterial(skin);
            nail.SetTexture("_BumpMap", null);
            nail.DisableKeyword("_NORMALMAP");
            nail.SetColor("_BaseColor", new Color(.77f, .62f, .58f));
            nail.SetFloat("_Smoothness", .29f);
            nail.SetFloat("_SpecularHighlights", 1f);
            nail.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(nail);
            return nail;
        }


        static Texture2D ImportTexture(string name, bool srgb, bool normal, int desktop, int mobile)
        {
            string path = Root + "Textures/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = desktop;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = mobile;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static AnimatorController BuildController(Transform model, AnimationClip walk, AnimationClip run)
        {
            const string sharedMotionsPath = "Assets/Resources/World/SharedCharacterMotions.asset";
            if (AssetDatabase.LoadAssetAtPath<WorldCharacterMotionLibrary>(sharedMotionsPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<WorldCharacterMotionLibrary>(), sharedMotionsPath);
            var idle = BuildPose(model, "Idle");
            var airborne = BuildPose(model, "Airborne");
            var landing = BuildPose(model, "Landing");
            var squeeze = BuildPose(model, "Squeeze");
            string pathController = Root + "Protagonist.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(pathController)
                ?? AnimatorController.CreateAnimatorControllerAtPath(pathController);
            var machine = controller.layers[0].stateMachine;
            foreach (var child in machine.states) machine.RemoveState(child.state);
            foreach (var transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
            if (!controller.parameters.Any(p => p.name == "Gait"))
                controller.AddParameter("Gait", AnimatorControllerParameterType.Int);
            if (!controller.parameters.Any(p => p.name == "Pace"))
                controller.AddParameter("Pace", AnimatorControllerParameterType.Float);
            var states = Enum.GetNames(typeof(CorridorProtagonist.MotionState)).Select(name => machine.AddState(name)).ToArray();
            machine.defaultState = states[0];
            states[0].motion = idle;
            states[1].motion = walk;
            states[2].motion = run;
            states[3].motion = airborne;
            states[4].motion = landing;
            states[5].motion = squeeze;
            states[6].motion = walk;  // The runtime joint layer supplies the forward push.
            states[7].motion = run;
            states[8].motion = walk;
            states[9].motion = walk;
            states[10].motion = idle;
            states[11].motion = landing;
            states[12].motion = idle;
            states[13].motion = idle;
            foreach (int index in new[] { 1, 2, 5, 6, 7, 8, 9 })
            {
                states[index].speedParameter = "Pace";
                states[index].speedParameterActive = true;
            }
            for (int i = 0; i < states.Length; i++)
            {
                var transition = machine.AddAnyStateTransition(states[i]);
                transition.canTransitionToSelf = false;
                transition.hasExitTime = false;
                transition.hasFixedDuration = true;
                transition.duration = i is 3 or 4 or 11 or 12 or 13 ? .06f : .12f;
                transition.AddCondition(AnimatorConditionMode.Equals, i, "Gait");
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static AnimationClip BuildPose(Transform model, string name)
        {
            string posePath = Root + "Protagonist_" + name + ".anim";
            var pose = AssetDatabase.LoadAssetAtPath<AnimationClip>(posePath);
            if (pose == null)
            {
                pose = new AnimationClip { frameRate = 30 };
                AssetDatabase.CreateAsset(pose, posePath);
            }
            pose.ClearCurves();
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                if (t == model || t.name.StartsWith("Chest_", StringComparison.Ordinal) ||
                    t.name == "Belly" || t.name.StartsWith("Glute_", StringComparison.Ordinal)) continue;
                string path = AnimationUtility.CalculateTransformPath(t, model);
                Vector3 p = t.localPosition;
                Quaternion q = t.localRotation;
                bool landing = name == "Landing";
                bool narrow = name == "Squeeze";
                float tilt = name == "Airborne" || landing ? t.name switch
                {
                    "LeftUpLeg" or "RightUpLeg" => -15,
                    "LeftLeg" or "RightLeg" => landing ? 29 : 27,
                    "LeftFoot" or "RightFoot" => landing ? -10 : -8,
                    _ => 0
                } : 0;
                if (tilt != 0)
                    q *= Quaternion.AngleAxis(tilt, t.InverseTransformDirection(model.right));
                if (landing && t.name == "Hips")
                    p -= t.parent.InverseTransformVector(model.up * .065f);
                void Constant(string property, float value) =>
                    pose.SetCurve(path, typeof(Transform), property, AnimationCurve.Constant(0, 1, value));
                Constant("localPosition.x", p.x);
                Constant("localPosition.y", p.y);
                Constant("localPosition.z", p.z);
                Constant("localRotation.x", q.x);
                Constant("localRotation.y", q.y);
                Constant("localRotation.z", q.z);
                Constant("localRotation.w", q.w);
                if (narrow && (t.name is "LeftUpLeg" or "RightUpLeg" or "LeftLeg" or "RightLeg" or "LeftFoot" or "RightFoot"))
                {
                    bool left = t.name.StartsWith("Left", StringComparison.Ordinal);
                    var liftAxis = t.InverseTransformDirection(model.right);
                    var sideAxis = t.InverseTransformDirection(model.forward);
                    var keys = new Quaternion[5];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        float phase = i * Mathf.PI / 2f;
                        float lift = Mathf.Max(0f, Mathf.Sin(phase) * (left ? 1f : -1f));
                        float step = Mathf.Cos(phase) * (left ? 1f : -1f);
                        keys[i] = t.name.EndsWith("UpLeg", StringComparison.Ordinal)
                            ? q * Quaternion.AngleAxis(7f * step, sideAxis) * Quaternion.AngleAxis(-6f * lift, liftAxis)
                            : q * Quaternion.AngleAxis((t.name.EndsWith("Foot", StringComparison.Ordinal) ? -5f : 12f) * lift, liftAxis);
                    }
                    for (int component = 0; component < 4; component++)
                    {
                        int axis = component;
                        pose.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[axis],
                            new AnimationCurve(keys.Select((key, index) => new Keyframe(index * .25f, key[axis])).ToArray()));
                    }
                }
            }
            var settings = AnimationUtility.GetAnimationClipSettings(pose);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(pose, settings);
            pose.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(pose);
            return pose;
        }

        public static void BuildAndReview()
        {
            try
            {
                Build();
                EditorSceneManager.OpenScene(Scene);
                SessionState.SetBool(ReviewKey, true);
                deadline = EditorApplication.timeSinceStartup + 90;
                EditorApplication.update += Review;
                EditorApplication.isPlaying = true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        static void Review()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Player review timed out");
                if (!EditorApplication.isPlaying || Time.frameCount < 8) return;
                var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                Require(bridge != null, "Corridor bridge missing");
                if (expressionPlayer != null)
                {
                    if (palmReviewSide >= 0) ReviewOpenPalms(bridge);
                    else if (liveBraceFrame >= 3) ReviewGesture(bridge);
                    else if (liveBraceStart >= 0f) ReviewLiveBrace();
                    else ReviewExpressionShots(bridge);
                    return;
                }
                if (springBones != null)
                {
                    ReviewSprings(bridge);
                    return;
                }
                CheckBodyClearance();
                CheckHealthRules();
                Require(bridge.StepOffTrain(), "Could not step off into first person");
                ReviewFirstPerson(bridge);
                Vector3 eye = Camera.main.transform.position;
                var views = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.AtoCameraViews>();
                Require(bridge.SetThirdPerson(true), $"Could not select third person in slot 1 (view {views?.Current})");
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                var player = UnityEngine.Object.FindAnyObjectByType<CorridorProtagonist>();
                Require(player != null && Vector3.Distance(eye, Camera.main.transform.position) > .8f,
                    $"Third-person body or camera offset missing at {eye}");
                CheckMotionVariants(player.transform);
                var skin = player.GetComponentInChildren<SkinnedMeshRenderer>();
                int fingers = skin.bones.Count(b => b.name.Contains("Hand") && b.name.Any(char.IsDigit));
                Require(fingers == 30 && player.GetComponent<CharacterSpringBone>().BreastCount == 5,
                    $"Finger or body spring bones missing ({fingers} fingers)");
                var animator = player.GetComponentInChildren<Animator>();
                animator.Update(.01f);
                MeasureSoleClearance(player.transform, skin, "IDLE");
                CheckWaistSeam(player.transform, skin, "standing");
                CaptureWaist(player.transform, skin, "protagonist_hem_standing.png");
                Require(skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("Squeeze")) == 0f,
                    "Idle started with squeeze geometry enabled");
                CapturePlayer(player.transform, "polish_idle.png");
                CaptureHands(player.transform, skin);
                CheckIdleSway(player, animator, skin);
                CheckExpressions(skin);
                CheckSqueezeShape(player.transform, skin);
                Vector3 reviewSpawn = player.transform.position;
                CheckTraversal(bridge, player, animator, skin);
                StagePlatformMotion(bridge, reviewSpawn);
                Vector2 alongPlatform = Vector2.up;
                Vector3 feet = player.transform.position;
                var foot = skin.bones.Single(t => t.name == "LeftFoot");
                Quaternion startFoot = foot.localRotation;

                for (int frame = 0; frame < 16 && (frame < 5 ||
                    animator.GetInteger("Gait") != (int)CorridorProtagonist.MotionState.Walk); frame++)
                    bridge.WalkWorld(alongPlatform, false, false, .04f);
                Play(animator, "Walk");
                player.ApplyPose(.04f);
                CaptureEvaluatedAction(player.transform, skin, "polish_walk.png");
                Require(Vector3.Distance(feet, player.transform.position) > .08f &&
                    Quaternion.Angle(startFoot, foot.localRotation) > 1f, "Walk did not move player and foot");

                for (int frame = 0; frame < 18 && animator.GetInteger("Gait") != 2; frame++)
                {
                    bridge.WalkWorld(alongPlatform, true, false, .04f);
                    animator.Update(.04f);
                }
                Debug.Log($"WUFENG_PROTAGONIST_RUN_APPROACH gait={animator.GetInteger("Gait")} visible={player.gameObject.activeSelf} at={player.transform.position:F3}");
                Play(animator, "Run");
                CheckRunningStride(player.transform, animator, skin);
                player.ApplyPose(.04f);
                CaptureEvaluatedAction(player.transform, skin, "polish_run.png");
                Vector3 beforeStop = player.transform.position;
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                float coast = Vector3.Distance(beforeStop, player.transform.position);
                Require(coast > .02f && coast < .30f, $"Unexpected braking travel {coast:F3} m");
                animator.Update(.04f);
                player.ApplyPose(.04f);
                CaptureEvaluatedAction(player.transform, skin, "polish_brake.png");
                for (int frame = 0; frame < 14; frame++) bridge.WalkWorld(Vector2.zero, false, false, .04f);
                Vector3 stopped = player.transform.position;
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                Require(Vector3.Distance(stopped, player.transform.position) < .002f, "Protagonist did not settle to a stop");
                Debug.Log($"WUFENG_PROTAGONIST_INERTIA_OK firstBrakeStep={coast:F3}m");
                feet = player.transform.position;
                bridge.WalkWorld(Vector2.zero, false, true, .04f);
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                Play(animator, "Airborne");
                player.ApplyPose(.04f);
                CaptureEvaluatedAction(player.transform, skin, "polish_jump.png");
                Require(player.transform.position.y > feet.y + .03f, "Jump did not raise the player");
                bool landed = false;
                for (int i = 0; i < 30; i++)
                {
                    bridge.WalkWorld(Vector2.zero, false, false, .04f);
                    if (animator.GetInteger("Gait") != 4 || landed) continue;
                    Play(animator, "Landing");
                    player.ApplyPose(.04f);
                    MeasureSoleClearance(player.transform, skin, "LANDING");
                    CaptureEvaluatedAction(player.transform, skin, "polish_landing.png");
                    landed = true;
                }
                Require(landed, "Ground contact skipped its landing animation");
                Play(animator, "Idle");
                CheckExhaustion(bridge, player, animator, skin, alongPlatform);

                bridge.SetMouseScale(true);
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                Require(!player.gameObject.activeSelf && bridge.CurrentEyeHeight < .25f, "Five-mouse view still shows the human model");
                bridge.SetMouseScale(false);
                Require(bridge.StepOnTrain(0) && !bridge.IsWorldWalking && !player.gameObject.activeSelf,
                    "Could not return to the driver view");
                Require(bridge.StepOffTrain() && player.gameObject.activeSelf, "Could not restore third person after boarding");
                springBones = new[] { "Chest_L", "Chest_R", "Belly", "Glute_L", "Glute_R" }
                    .Select(name => skin.bones.Single(bone => bone.name == name)).ToArray();
                springRest = springBones.Select(bone => bone.localRotation).ToArray();
                springMax = new float[springBones.Length];
                bellyRest = springBones[2].localPosition;
                lastSpringFrame = Time.frameCount;
                reviewSkin = skin;
                reviewFinger = skin.bones.Single(bone => bone.name == "LeftHandIndex1");
                fingerRest = reviewFinger.localRotation;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        static void CheckMotionVariants(Transform origin)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var sample = UnityEngine.Object.Instantiate(prefab, origin.position, origin.rotation);
            try
            {
                var actor = sample.GetComponent<CorridorProtagonist>();
                var animator = sample.GetComponentInChildren<Animator>();
                var skin = sample.GetComponentInChildren<SkinnedMeshRenderer>();
                Vector3 forward = origin.forward;
                void Expect(CorridorProtagonist.MotionState state) =>
                    Require(animator.GetInteger("Gait") == (int)state, $"New motion state {state} did not trigger");
                actor.Present(origin.position, forward, false, true, false, .04f, forward * .3f, 0f, moveIntent: forward);
                Expect(CorridorProtagonist.MotionState.Start);
                actor.Present(origin.position, forward, true, true, false, .18f, forward * 4.4f, 0f,
                    moveIntent: forward, fastSprint: true);
                Expect(CorridorProtagonist.MotionState.Sprint);
                Play(animator, "Sprint");
                animator.Play("Sprint", 0, .25f);
                animator.Update(0f);
                var toe = skin.bones.Single(bone => bone.name == "RightToeBase");
                var elbow = skin.bones.Single(bone => bone.name == "LeftForeArm");
                Quaternion toeBefore = toe.localRotation, elbowBefore = elbow.localRotation;
                actor.ApplyPose(.04f);
                Require(Quaternion.Angle(toeBefore, toe.localRotation) > 1f &&
                    Quaternion.Angle(elbowBefore, elbow.localRotation) > 1f, "Sprint joint layer did not drive forearm and toe");
                actor.Present(origin.position, forward, true, true, false, .04f, forward * 3.2f, 0f, moveIntent: origin.right);
                Expect(CorridorProtagonist.MotionState.Pivot);
                actor.Present(origin.position, forward, false, true, false, .04f, forward * 2f, 0f);
                Expect(CorridorProtagonist.MotionState.Brake);
                actor.Present(origin.position, forward, false, false, false, .04f, Vector3.zero, 0f);
                actor.Present(origin.position, forward, false, true, false, .04f, Vector3.zero, 11f);
                Expect(CorridorProtagonist.MotionState.HardLanding);
                Debug.Log("WUFENG_PROTAGONIST_VARIANTS_OK start sprint pivot brake hardLanding forearm toe");
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
        }

        static void CheckHealthRules()
        {
            var vitals = new RailwayRenaissance.Cab.CrewVitals.Condition(.8f, 1f);
            vitals.Tick(1f);
            Require(vitals.Vitality == 1f, "Fed character lost health");
            vitals.SpendFastRun(2f);
            Require(Mathf.Abs(vitals.Vitality - .93f) < .0001f && vitals.Satiety < .711f, "Sprint did not charge both resources");
            var hungry = new RailwayRenaissance.Cab.CrewVitals.Condition(.15f, 1f);
            hungry.Tick(10f);
            Require(Mathf.Abs(hungry.Vitality - .97f) < .0001f, "Hunger did not consume health");
            hungry.Eat(.5f);
            hungry.Tick(10f);
            Require(Mathf.Abs(hungry.Vitality - .97f) < .0001f, "Eating did not stop hunger damage");
            hungry.Land(4.2f);
            Require(Mathf.Abs(hungry.Vitality - .97f) < .0001f, "Ordinary jump caused fall damage");
            hungry.Land(12f);
            Require(hungry.Vitality < .8f && hungry.Vitality > .5f, "Ordinary hard fall did not consume health");
            hungry.Land(100f);
            Require(hungry.Vitality == RailwayRenaissance.Cab.CrewVitals.MinimumVitality, "Fall did not leave minimum health");
            var stride = new RailwayRenaissance.Cab.Stride();
            stride.Step(true, true, true, 100f, 30f, false);
            stride.Step(false, true, true, 101f, 3f, false, true);
            Require(stride.Exhausted && stride.Stamina == 0f, "Stamina recovered during overexertion");
            Debug.Log("WUFENG_PROTAGONIST_HEALTH_RULES_OK");
        }

        static void CheckIdleSway(CorridorProtagonist player, Animator animator, SkinnedMeshRenderer skin)
        {
            var hips = skin.bones.Single(bone => bone.name == "Hips");
            float min = 0f, max = 0f;
            Vector3 feet = player.transform.position;
            for (int i = 0; i < 16; i++)
            {
                animator.Update(.25f);
                player.ApplyPose(.25f);
                float lateral = Vector3.Dot(hips.position - feet, player.transform.right);
                min = Mathf.Min(min, lateral);
                max = Mathf.Max(max, lateral);
                CaptureEvaluatedAction(player.transform, skin, $"protagonist_idle_sway_{i:D2}.png");
            }
            Require(max - min > .035f && Vector3.Distance(player.transform.position, feet) < .002f,
                "Idle did not transfer weight while keeping its position");
            MeasureSoleClearance(player.transform, skin, "IDLE_SWAY");
            Debug.Log($"WUFENG_PROTAGONIST_IDLE_SWAY_OK hipTravel={(max-min)*100f:F1}cm");
        }

        static void CheckExhaustion(WufengCorridorTrainBridge bridge, CorridorProtagonist player, Animator animator,
            SkinnedMeshRenderer skin, Vector2 direction)
        {
            var stride = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.AtoCameraViews>().stride;
            var breath = bridge.GetComponent<CorridorBreathing>();
            stride.Step(false, false, false, 100f, 12f, false);
            stride.Step(true, true, true, 101f, 19.2f, false);
            Require(stride.Stamina is > .19f and < .21f && !stride.Exhausted, "Low-stamina fixture was not ready");
            Vector3 before = player.transform.position;
            for (int i = 0; i < 10; i++)
            {
                before = player.transform.position;
                bridge.WalkWorld(direction, false, false, .04f);
            }
            float slowed = Vector3.Distance(before, player.transform.position) / .04f;
            Require(slowed > .65f && slowed < CorridorProtagonist.WalkSpeed * .94f, $"Low-stamina walk was {slowed:F2}m/s");

            stride.Step(false, true, true, 102f, 6f, false);
            Require(stride.Exhausted && stride.Stamina == 0, "Exhaustion fixture was not ready");
            before = player.transform.position;
            int priorBreaths = breath.AudibleBreaths;
            float lowLift = 1f, highLift = -1f;
            for (int i = 0; i < 35; i++)
            {
                bridge.WalkWorld(direction, true, true, .04f);
                animator.Update(.04f);
                player.ApplyPose(.04f);
                lowLift = Mathf.Min(lowLift, breath.Lift);
                highLift = Mathf.Max(highLift, breath.Lift);
            }
            var audio = bridge.GetComponents<AudioSource>().FirstOrDefault(source =>
                source.clip != null && source.clip.name.StartsWith("Protagonist ", StringComparison.Ordinal));
            Require(breath.Effort > .8f && breath.AudibleBreaths > priorBreaths && highLift - lowLift > .55f &&
                audio != null && audio.clip != null && audio.clip.samples > 5000,
                "Stationary exertion did not animate and trigger breathing audio");
            Require(Vector3.Distance(before, player.transform.position) < .005f &&
                animator.GetInteger("Gait") == (int)CorridorProtagonist.MotionState.CatchBreath,
                "Exhausted protagonist moved or jumped");
            Require(!bridge.StepOnTrain(0), "Exhausted protagonist skipped recovery by boarding");
            for (int i = 0; i < 12; i++)
            {
                bridge.WalkWorld(Vector2.zero, false, false, .07f);
                animator.Update(.07f);
                player.ApplyPose(.07f);
                CaptureEvaluatedAction(player.transform, skin, $"protagonist_exhausted_{i:D2}.png");
                if (i is 1 or 5 or 9) CheckBracedPose(player.transform, skin);
                if (i == 5)
                {
                    MeasureSoleClearance(player.transform, skin, "EXHAUSTED");
                    Vector3 focus = player.transform.position + player.transform.up * .72f + player.transform.forward * .22f;
                    Vector3 side = player.transform.right * .80f;
                    Vector3 front = player.transform.forward * .84f;
                    CaptureEvaluatedAction(player.transform, skin, "protagonist_brace_hands_near.png",
                        (focus + side + front + player.transform.up * .18f, focus));
                    CaptureEvaluatedAction(player.transform, skin, "protagonist_brace_hands_far.png",
                        (focus - side + front + player.transform.up * .18f, focus));
                }
            }
            priorBreaths = breath.AudibleBreaths;
            Require(bridge.SetThirdPerson(false), "Could not switch to first person during recovery");
            for (int i = 0; i < 25; i++) bridge.WalkWorld(direction, true, true, .04f);
            Require(player.gameObject.activeSelf && !bridge.IsThirdPerson && breath.AudibleBreaths > priorBreaths,
                "Breathing audio did not persist in first person");
            Require(bridge.SetThirdPerson(true) && player.gameObject.activeSelf, "Could not re-show the exhausted protagonist");

            stride.Step(false, false, true, 103f, 1.45f, false);
            stride.Step(false, false, true, 104f, .04f, false);
            bridge.WalkWorld(direction, false, false, .04f);
            Require(stride.Exhausted && Vector3.Distance(before, player.transform.position) < .005f, "Exhaustion released prematurely");
            stride.Step(false, false, true, 105f, .80f, false);
            stride.Step(false, false, true, 106f, .04f, false);
            for (int i = 0; i < 6; i++) bridge.WalkWorld(direction, false, false, .04f);
            Require(!stride.Exhausted && Vector3.Distance(before, player.transform.position) > .04f, "Movement did not resume after recovery");
            float released = stride.Stamina;
            stride.Step(false, false, false, 107f, 12f, false);
            for (int i = 0; i < 180; i++) bridge.WalkWorld(Vector2.zero, false, false, .04f);
            Require(breath.Effort < .20f, "Breathing did not settle after exertion ended");
            Debug.Log($"WUFENG_PROTAGONIST_EXHAUSTION_OK lowWalk={slowed:F2}m/s forcedStill=true recovery={released:F2}");
        }

        static void CheckBracedPose(Transform player, SkinnedMeshRenderer skin)
        {
            Transform Bone(string name) => skin.bones.Single(bone => bone.name == name);
            float lean = Vector3.Dot(Bone("Head").position - Bone("Hips").position, player.forward);
            Require(lean > .07f, $"Head did not come forward in the recovery pose: {lean:F3}m");

            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                var posed = baked.vertices;
                var triangles = baked.triangles;
                var weights = skin.sharedMesh.boneWeights;
                string[] names = skin.bones.Select(bone => bone.name).ToArray();
                for (int i = 0; i < posed.Length; i++)
                    posed[i] = skin.transform.position + skin.transform.rotation * posed[i];

                foreach (string side in new[] { "Left", "Right" })
                {
                    var wrist = Bone(side + "Hand");
                    var finger = Bone(side + "HandMiddle3");
                    var center = Vector3.Lerp(wrist.position, finger.position, .48f);
                    var palm = posed.Where((point, i) => (point - center).sqrMagnitude < .003f &&
                        names[weights[i].boneIndex0].StartsWith(side + "Hand", StringComparison.Ordinal)).ToArray();
                    int thighBone = Array.IndexOf(names, side + "UpLeg"), shinBone = Array.IndexOf(names, side + "Leg");
                    var thigh = posed.Where((point, i) => (point - center).sqrMagnitude < .028f &&
                        (weights[i].boneIndex0 == thighBone || weights[i].boneIndex0 == shinBone)).ToArray();
                    Require(palm.Length > 20 && thigh.Length > 50, $"{side} palm or thigh surface was missing");
                    float closest = float.PositiveInfinity;
                    for (int i = 0; i < palm.Length; i += 4)
                        foreach (var point in thigh)
                            closest = Mathf.Min(closest, (palm[i] - point).sqrMagnitude);
                    float gap = Mathf.Sqrt(closest);
                    Require(gap < .028f, $"{side} palm is floating {gap:F3}m from the trousers");
                    Debug.Log($"WUFENG_PROTAGONIST_BRACE_OK {side} palmToTrousers={gap*1000f:F1}mm headLead={lean:F3}m");
                    CheckBracePenetration(player, posed, triangles, weights, names, side, thighBone, shinBone, center);
                }
            }
            finally { UnityEngine.Object.Destroy(baked); }
        }

        static void CheckBracePenetration(Transform player, Vector3[] posed, int[] triangles, BoneWeight[] weights,
            string[] names, string side, int thigh, int shin, Vector3 palmCenter)
        {
            var bodyFaces = new System.Collections.Generic.List<int>();
            bool Leg(int index) => weights[index].boneIndex0 == thigh || weights[index].boneIndex0 == shin;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if ((!Leg(a) && !Leg(b)) || (!Leg(a) && !Leg(c)) || (!Leg(b) && !Leg(c))) continue;
                if ((posed[a] - palmCenter).sqrMagnitude > .08f) continue;
                bodyFaces.Add(a); bodyFaces.Add(b); bodyFaces.Add(c);
            }
            var patch = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var probe = new GameObject("Trouser surface probe");
            try
            {
                patch.vertices = posed;
                patch.SetTriangles(bodyFaces, 0);
                var collider = probe.AddComponent<MeshCollider>();
                collider.sharedMesh = patch;
                Physics.SyncTransforms();
                float penetration = 0f;
                Vector3 worst = default;
                int tested = 0;
                for (int i = 0; i < posed.Length; i++)
                {
                    if (!names[weights[i].boneIndex0].StartsWith(side + "Hand", StringComparison.Ordinal)) continue;
                    Vector3 point = posed[i];
                    var ray = new Ray(point + player.forward * .24f, -player.forward);
                    if (!collider.Raycast(ray, out var contact, .45f)) continue;
                    tested++;
                    if (.24f - contact.distance <= penetration) continue;
                    penetration = .24f - contact.distance;
                    worst = player.InverseTransformPoint(point);
                }
                Require(tested > 25, $"Signed contact probe missed the {side} palm");
                Debug.Log($"WUFENG_PROTAGONIST_BRACE_SIGNED {side} depth={penetration*1000f:F1}mm samples={tested} point={worst:F3}");
                Require(penetration < .001f, $"{side} hand penetrated the trousers by {penetration*1000f:F1}mm");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
                UnityEngine.Object.DestroyImmediate(patch);
            }
        }

        static void CheckWaistSeam(Transform player, SkinnedMeshRenderer skin, string stance)
        {
            var source = skin.sharedMesh.vertices;
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                var posed = baked.vertices;
                var points = new System.Collections.Generic.Dictionary<Vector3Int, Vector3>();
                var bindToActor = player.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                int coincident = 0;
                float gap = 0f;
                for (int i = 0; i < source.Length; i++)
                {
                    Vector3 bind = bindToActor.MultiplyPoint3x4(source[i]);
                    if (Mathf.Abs(bind.x) > .19f || bind.z < .17f || bind.y < .85f || bind.y > .975f) continue;
                    var key = Vector3Int.RoundToInt(bind * 50000f);
                    if (!points.TryGetValue(key, out var first))
                    {
                        points.Add(key, posed[i]);
                        continue;
                    }
                    coincident++;
                    gap = Mathf.Max(gap, Vector3.Distance(first, posed[i]));
                }
                Require(coincident > 100 && gap < .002f,
                    $"{stance} hem seam opened by {gap * 1000f:F1}mm across {coincident} twins");
                Debug.Log($"WUFENG_PROTAGONIST_HEM_OK {stance} seamGap={gap * 1000f:F2}mm sharedPoints={coincident}");
            }
            finally { UnityEngine.Object.Destroy(baked); }
        }

        static void CaptureWaist(Transform actor, SkinnedMeshRenderer skin, string filename)
        {
            Vector3 focus = actor.position + actor.up * .88f + actor.forward * .19f;
            Vector3 eye = focus + actor.forward * .65f + actor.right * .33f + actor.up * .14f;
            CaptureEvaluatedAction(actor, skin, filename, (eye, focus));
        }

        static void CheckTraversal(WufengCorridorTrainBridge bridge, CorridorProtagonist player,
            Animator animator, SkinnedMeshRenderer skin)
        {
            Vector3 reviewSpawn = player.transform.position;
            foreach (var kind in new[] { WorldTraversalKind.Vault, WorldTraversalKind.Climb })
            {
                StagePlatformMotion(bridge, reviewSpawn);
                Vector3 start = player.transform.position;
                Vector3 forward = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                float height = kind == WorldTraversalKind.Vault ? .64f : 1.02f;
                float depth = kind == WorldTraversalKind.Vault ? .19f : 1.06f;
                var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                try
                {
                    obstacle.name = $"Traversal review {kind}";
                    obstacle.transform.SetPositionAndRotation(start + forward * (.70f + depth * .5f) +
                        Vector3.up * (height * .5f), Quaternion.LookRotation(forward));
                    obstacle.transform.localScale = new Vector3(1.2f, height, depth);
                    Physics.SyncTransforms();
                    Require(WorldTraversal.TryPlan(start, forward, player.Motions, out var planned) &&
                        planned.Kind == kind, $"Could not plan the {kind} fixture at {start:F2}");
                    var bootSamples = kind == WorldTraversalKind.Climb ? FindBootContactVertices(player.transform, skin) : null;
                    bridge.WalkWorld(Vector2.up, false, true, .04f);
                    Require(bridge.ActiveTraversal == kind, $"Space action did not start {kind}");
                    string state = kind.ToString();
                    Transform wrist = skin.bones.Single(bone => bone.name == "RightHand");
                    float bestHandReach = float.PositiveInfinity;
                    var leftLeg = bootSamples == null ? default : FindClimbLeg(skin, "Left");
                    var rightLeg = bootSamples == null ? default : FindClimbLeg(skin, "Right");
                    for (int i = 1; i < 40 && bridge.ActiveTraversal != WorldTraversalKind.None; i++)
                    {
                        animator.Update(.04f);
                        player.ApplyPose(.04f);
                        float phase = .04f * i / planned.Duration;
                        if (phase >= .15f && phase <= .36f)
                        {
                            Vector3 contact = planned.Edge + planned.Forward * .075f + player.transform.right * player.Motions.palmSpacing;
                            bestHandReach = Mathf.Min(bestHandReach, Vector3.Distance(wrist.position, contact));
                        }
                        if (i == Mathf.RoundToInt(planned.Duration * .26f / .04f))
                        {
                            Require(bridge.SetThirdPerson(false), $"Could not view {kind} in first person");
                            player.ApplyPose(.04f);
                            CaptureFirstPerson(player.transform, $"protagonist_first_person_{state.ToLowerInvariant()}.png");
                            Require(bridge.SetThirdPerson(true), $"Could not restore third person during {kind}");
                        }
                        if (i == Mathf.RoundToInt(planned.Duration * .26f / .04f) ||
                            i == Mathf.RoundToInt(planned.Duration * (kind == WorldTraversalKind.Climb ? .78f : .67f) / .04f))
                        {
                            Require(animator.GetCurrentAnimatorStateInfo(0).IsName(state), $"Animator did not enter {kind}");
                            Vector3 focus = player.transform.position + Vector3.up * .83f + forward * .22f;
                            CaptureEvaluatedAction(player.transform, skin, $"protagonist_{state.ToLowerInvariant()}_{i:D2}.png",
                                (focus + player.transform.right * 1.84f + forward * .94f + Vector3.up * .29f, focus));
                        }
                        if (bootSamples != null && i >= 19)
                        {
                            CheckClimbBootContact(skin, bootSamples, obstacle.transform, planned.End.y, i);
                            CheckClimbJointPose(i, leftLeg, rightLeg);
                            if (i is 24 or 26)
                                CaptureClimbKnee(player.transform, skin, rightLeg.knee.position, i);
                        }
                        if (bootSamples != null && (i == 24 || i == 26 || i == 31 || i == 32))
                        {
                            Vector3 focus = planned.End + Vector3.up * .21f - forward * .13f;
                            CaptureEvaluatedAction(player.transform, skin, $"protagonist_boots_climb_{i:D2}.png",
                                (focus + player.transform.right * .99f + forward * .56f + Vector3.up * .25f, focus));
                        }
                        bridge.WalkWorld(Vector2.zero, false, false, .04f);
                    }
                    Require(bridge.ActiveTraversal == WorldTraversalKind.None &&
                        Vector3.Distance(player.transform.position, planned.End) < .045f &&
                        CorridorBodyClearance.CanStand(planned.End), $"{kind} did not reach its clear destination");
                    if (bootSamples != null)
                    {
                        animator.Update(.04f);
                        player.ApplyPose(.04f);
                        CheckClimbBootContact(skin, bootSamples, obstacle.transform, planned.End.y, 33);
                    }
                    Require(bestHandReach < .20f, $"{kind} hand missed contact by {bestHandReach:F2}m");
                    Debug.Log($"WUFENG_PROTAGONIST_TRAVERSAL_OK {kind} hand={bestHandReach:F2}m travel={Vector3.Distance(start, planned.End):F2}m");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(obstacle);
                    Physics.SyncTransforms();
                }
            }
        }

        static (Transform hip, Transform knee, Transform ankle, Quaternion rest) FindClimbLeg(
            SkinnedMeshRenderer skin, string side)
        {
            Transform Bone(string name) => skin.bones.Single(bone => bone.name == side + name);
            var ankle = Bone("Foot");
            var knee = Bone("Leg");
            return (Bone("UpLeg"), knee, ankle, Quaternion.Inverse(knee.rotation) * ankle.rotation);
        }

        static void CheckClimbJointPose(int frame,
            (Transform hip, Transform knee, Transform ankle, Quaternion rest) left,
            (Transform hip, Transform knee, Transform ankle, Quaternion rest) right)
        {
            (float knee, float ankle) Angles((Transform hip, Transform knee, Transform ankle, Quaternion rest) leg)
            {
                float knee = Vector3.Angle(leg.knee.position - leg.hip.position, leg.ankle.position - leg.knee.position);
                float ankle = Quaternion.Angle(leg.rest, Quaternion.Inverse(leg.knee.rotation) * leg.ankle.rotation);
                return (knee, ankle);
            }
            var l = Angles(left);
            var r = Angles(right);
            Debug.Log($"WUFENG_CLIMB_JOINTS frame={frame} leftKnee={l.knee:F1} leftAnkle={l.ankle:F1} " +
                $"rightKnee={r.knee:F1} rightAnkle={r.ankle:F1}");
            Require(Mathf.Max(l.ankle, r.ankle) <= 55f, $"Climb ankle folds past the authored range in frame {frame}");
            Require(Mathf.Max(l.knee, r.knee) <= 119f, $"Climb knee folds too far in frame {frame}");
        }

        static void CaptureClimbKnee(Transform actor, SkinnedMeshRenderer skin, Vector3 knee, int frame)
        {
            Vector3 focus = knee - actor.up * .045f;
            var shot = (focus + actor.right * .90f + actor.forward * .42f + actor.up * .10f, focus);
            CaptureEvaluatedAction(actor, skin, $"protagonist_climb_knee_{frame:D2}.png", shot);
            if (frame != 26) return;

            Mesh source = skin.sharedMesh;
            int left = source.GetBlendShapeIndex("LeftKneeVolume");
            int right = source.GetBlendShapeIndex("RightKneeVolume");
            Require(left >= 0 && right >= 0, "Knee cloth corrections were not imported");
            float leftWeight = skin.GetBlendShapeWeight(left);
            float rightWeight = skin.GetBlendShapeWeight(right);
            Require(rightWeight > 45f, "The bent right knee has no cloth correction");
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                Vector3[] corrected = baked.vertices;
                skin.SetBlendShapeWeight(left, 0f);
                skin.SetBlendShapeWeight(right, 0f);
                skin.BakeMesh(baked);
                Vector3[] uncorrected = baked.vertices;
                float movement = corrected.Select((point, index) => (point - uncorrected[index]).sqrMagnitude).Max();
                Require(movement > .002f * .002f, "Knee cloth correction did not change the baked mesh");
                Debug.Log($"WUFENG_KNEE_CLOTH_OK weight={rightWeight:F1} surfaceChange={Mathf.Sqrt(movement)*1000f:F1}mm");
                CaptureEvaluatedAction(actor, skin, "protagonist_climb_knee_control.png", shot);
            }
            finally
            {
                skin.SetBlendShapeWeight(left, leftWeight);
                skin.SetBlendShapeWeight(right, rightWeight);
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        static int[][] FindBootContactVertices(Transform actor, SkinnedMeshRenderer skin)
        {
            var pose = new Mesh();
            try
            {
                skin.BakeMesh(pose);
                var groups = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
                var vertices = pose.vertices;
                Vector3 leftAnkle = actor.InverseTransformPoint(skin.bones.Single(b => b.name == "LeftFoot").position);
                Vector3 rightAnkle = actor.InverseTransformPoint(skin.bones.Single(b => b.name == "RightFoot").position);
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 point = actor.InverseTransformPoint(skin.transform.position + skin.transform.rotation * vertices[i]);
                    if (point.y < -.04f || point.y > .037f) continue;
                    bool left = (point.x - leftAnkle.x) * (point.x - leftAnkle.x) <
                        (point.x - rightAnkle.x) * (point.x - rightAnkle.x);
                    Vector3 ankle = left ? leftAnkle : rightAnkle;
                    float along = point.z - ankle.z;
                    if (along < -.045f || along > .035f)
                        groups[(left ? 0 : 2) + (along > 0f ? 1 : 0)].Add(i);
                }
                Require(groups.All(group => group.Count >= 20), "Missing heel or forefoot vertices in climb review");
                return groups.Select(group => group.ToArray()).ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(pose); }
        }

        static void CheckClimbBootContact(SkinnedMeshRenderer skin, int[][] samples, Transform obstacle, float top, int frame)
        {
            var pose = new Mesh();
            try
            {
                skin.BakeMesh(pose);
                Vector3[] vertices = pose.vertices;
                Vector3 Position(int index) => skin.transform.position + skin.transform.rotation * vertices[index];
                bool OverTop(Vector3 point)
                {
                    Vector3 local = obstacle.InverseTransformPoint(point);
                    return Mathf.Abs(local.x) < .495f && Mathf.Abs(local.z) < .495f;
                }
                float deepest = samples.SelectMany(group => group).Select(Position).Where(OverTop)
                    .Select(point => point.y - top).DefaultIfEmpty(0f).Min();
                Require(deepest >= -.010f, $"A boot penetrated the climb surface by {-deepest * 1000f:F1}mm in frame {frame}");
                if (frame != 26 && frame < 31) return;
                float[] gaps = samples.Select(group => group.Min(index => Position(index).y - top)).ToArray();
                Debug.Log($"WUFENG_CLIMB_BOOT frame={frame} leftHeel={gaps[0]*1000f:F1} leftToe={gaps[1]*1000f:F1} " +
                    $"rightHeel={gaps[2]*1000f:F1} rightToe={gaps[3]*1000f:F1}");
                Require(Mathf.Abs(gaps[0]) < .014f && Mathf.Abs(gaps[1]) < .014f,
                    $"The lead shoe is not flat on the ledge in frame {frame}");
                if (frame >= 32)
                    Require(Mathf.Abs(gaps[2]) < .014f && Mathf.Abs(gaps[3]) < .014f,
                        "The trailing shoe is not flat on the ledge");
            }
            finally { UnityEngine.Object.DestroyImmediate(pose); }
        }

        static void StagePlatformMotion(WufengCorridorTrainBridge bridge, Vector3 spawn)
        {
            var vehicle = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabRailMotion>().Vehicle;
            Vector3 side = vehicle.right * Mathf.Sign(Vector3.Dot(spawn - vehicle.position, vehicle.right));
            Vector3 along = vehicle.forward;
            foreach (float lateral in new[] { 1.6f, 2.1f, 2.7f, 1.25f })
            for (int i = -4; i <= 4; i++)
            {
                Vector3 position = spawn + side * lateral + along * (i * 4f);
                if (!Physics.Raycast(position + Vector3.up * .20f, Vector3.down, out var hit, .45f,
                    ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .85f) continue;
                position.y = hit.point.y;
                Vector3 tested = CorridorBodyClearance.Move(position, along * 3f, true, false, out bool narrow);
                if (narrow || tested.magnitude < 2.98f) continue;
                Camera.main.transform.rotation = Quaternion.LookRotation(along);
                Require(bridge.StepOffTrain(position - side * 1.15f), "Could not stage exterior motion");
                Require(bridge.SetThirdPerson(true), "Could not stage motion in third person");
                var actor = UnityEngine.Object.FindAnyObjectByType<CorridorProtagonist>();
                if (actor != null && Vector3.Distance(actor.transform.position, position) < .27f)
                    return;
            }
            throw new InvalidOperationException("No unobstructed standing route found on the review platform");
        }

        static void ReviewSprings(WufengCorridorTrainBridge bridge)
        {
            if (lastSpringFrame == Time.frameCount) return;
            lastSpringFrame = Time.frameCount;
            fingerMotion = Mathf.Max(fingerMotion, Quaternion.Angle(fingerRest, reviewFinger.localRotation));
            for (int i = 0; i < springBones.Length; i++)
                springMax[i] = Mathf.Max(springMax[i], Quaternion.Angle(springRest[i], springBones[i].localRotation));
            var belly = springBones[2];
            float offset = belly.parent.TransformVector(belly.localPosition - bellyRest).magnitude;
            bellyTravel = Mathf.Max(bellyTravel, offset);
            ++springFrames;
            if (springFrames == 21) bellySettleTime = Time.time + 1.5f;
            if (springFrames <= 21 || Time.time < bellySettleTime)
            {
                bridge.WalkWorld(springFrames < 9 ? Vector2.up : Vector2.zero, springFrames < 5, false, .02f);
                return;
            }
            string angles = string.Join(", ", springMax.Select(angle => angle.ToString("F2")));
            Require(springMax.All(angle => angle > .04f),
                $"Body spring did not respond: angles={angles}, timeScale={Time.timeScale}, dt={Time.deltaTime}, active={springBones[0].gameObject.activeInHierarchy}");
            int smile = reviewSkin.sharedMesh.GetBlendShapeIndex("Smile");
            int focus = reviewSkin.sharedMesh.GetBlendShapeIndex("Focus");
            Require(reviewSkin.GetBlendShapeWeight(smile) > 0 && reviewSkin.GetBlendShapeWeight(focus) > 0 && fingerMotion > .5f,
                "Face or hand posing did not respond");
            Debug.Log("WUFENG_PROTAGONIST_FACE_HAND_OK fingerAngle=" + fingerMotion.ToString("F2"));
            Debug.Log("WUFENG_PROTAGONIST_SPRINGS_OK angles=" + angles);
            Require(bellyTravel > .0004f && bellyTravel <= .0071f && offset < bellyTravel * .65f,
                $"Belly spring response or settling was invalid: peak={bellyTravel:F5}m final={offset:F5}m");
            Debug.Log($"WUFENG_PROTAGONIST_BELLY_OK peak={bellyTravel*1000f:F2}mm settled={offset*1000f:F2}mm");
            expressionPlayer = reviewSkin.GetComponentInParent<CorridorProtagonist>();
            expressionPlayer.enabled = false;
            expressionPlayer.GetComponentInChildren<Animator>().enabled = false;
            expressionPlayer.GetComponent<CharacterSpringBone>().enabled = false;
            reviewSkin.updateWhenOffscreen = true;
            reviewSkin.SetBlendShapeWeight(smile, 0);
            reviewSkin.SetBlendShapeWeight(focus, 0);
            expressionFrame = Time.frameCount;
        }

        static void Play(Animator animator, string state)
        {
            for (int i = 0; i < 10; i++) animator.Update(.03f);
            Require(animator.GetCurrentAnimatorStateInfo(0).IsName(state), $"Animator did not enter {state}");
        }

        static void CaptureHands(Transform player, SkinnedMeshRenderer skin)
        {
            foreach (string side in new[] { "Left", "Right" })
            {
                var wrist = skin.bones.Single(bone => bone.name == side + "Hand");
                var middle = skin.bones.Single(bone => bone.name == side + "HandMiddle3");
                var point = Vector3.Lerp(wrist.position, middle.position, .62f);
                var lateral = Mathf.Sign(Vector3.Dot(point - player.position, player.right));
                var view = point + player.right * (.34f * lateral) + player.forward * .28f + player.up * .03f;
                CapturePlayer(player, $"polish_hand_{side.ToLowerInvariant()}.png", shot: (view, point));
            }
        }

        static void CaptureAction(Transform player, string filename)
        {
            CapturePlayer(player, filename, shot: (player.TransformPoint(new Vector3(1.65f, 1.16f, 2.15f)),
                player.position + Vector3.up * .83f));
        }

        static void CheckRunningStride(Transform player, Animator animator, SkinnedMeshRenderer skin)
        {
            Transform Bone(string name) => skin.bones.Single(bone => bone.name == name);
            var left = Bone("LeftFoot");
            var right = Bone("RightFoot");
            var leftHand = Bone("LeftHand");
            var rightHand = Bone("RightHand");
            float strideMin = 0f, strideMax = 0f, swingMin = 0f, swingMax = 0f;
            animator.Play("Run", 0, 0f);
            animator.Update(0f);
            float step = animator.GetCurrentAnimatorClipInfo(0)[0].clip.length /
                (12f * animator.GetFloat("Pace"));
            for (int phase = 0; phase < 12; phase++)
            {
                float stride = Vector3.Dot(left.position - right.position, player.forward);
                float swing = Vector3.Dot(leftHand.position - rightHand.position, player.forward);
                strideMin = Mathf.Min(strideMin, stride);
                strideMax = Mathf.Max(strideMax, stride);
                swingMin = Mathf.Min(swingMin, swing);
                swingMax = Mathf.Max(swingMax, swing);
                CaptureEvaluatedAction(player, skin, $"protagonist_run_stride_{phase:D2}.png");
                animator.Update(step);
            }
            Require(animator.GetCurrentAnimatorStateInfo(0).normalizedTime > .9f, "Run clock did not advance through a full cycle");
            Require(strideMin < -.17f && strideMax > .17f && swingMin < -.15f && swingMax > .15f,
                $"Run has no alternating stride and arm swing: feet {strideMin:F3}..{strideMax:F3}, arms {swingMin:F3}..{swingMax:F3}");
            Debug.Log($"WUFENG_PROTAGONIST_RUN_STRIDE_OK feet={strideMin:F3}..{strideMax:F3}m arms={swingMin:F3}..{swingMax:F3}m");
            animator.Play("Run", 0, 2f / 12f);
            animator.Update(0);
        }

        static void CaptureEvaluatedAction(Transform player, SkinnedMeshRenderer skin, string filename,
            (Vector3 eye, Vector3 focus)? shot = null, Vector3? frameUp = null)
        {
            var baked = new Mesh();
            var frame = new GameObject("Motion review frame") { layer = skin.gameObject.layer };
            try
            {
                skin.BakeMesh(baked);
                frame.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                frame.AddComponent<MeshFilter>().sharedMesh = baked;
                frame.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                skin.enabled = false;
                if (shot.HasValue) CapturePlayer(player, filename, shot: shot, frameUp: frameUp);
                else CaptureAction(player, filename);
                if (filename == "protagonist_middle_finger_front.png")
                {
                    var renderer = frame.GetComponent<MeshRenderer>();
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => mat).ToArray();
                    CapturePlayer(player, "hand_unlit_white.png", shot: shot);
                    mat.SetTexture("_BaseMap", skin.sharedMaterial.GetTexture("_BaseMap"));
                    CapturePlayer(player, "hand_albedo_only.png", shot: shot);
                    UnityEngine.Object.DestroyImmediate(mat);
                }
            }
            finally
            {
                skin.enabled = true;
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        static void MeasureSoleClearance(Transform player, SkinnedMeshRenderer skin, string pose)
        {
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                Bounds world = default;
                bool first = true;
                Vector3 sole = default;
                foreach (Vector3 vertex in baked.vertices)
                {
                    Vector3 point = skin.transform.position + skin.transform.rotation * vertex;
                    if (first || point.y < sole.y) sole = point;
                    if (first) world = new Bounds(point, Vector3.zero);
                    else world.Encapsulate(point);
                    first = false;
                }
                Require(world.size.y > 1.3f && world.size.y < 1.9f,
                    $"{pose} sole measurement used an invalid mesh scale: {world.size.y:F3}m");
                Require(Physics.Raycast(sole + Vector3.up * .35f, Vector3.down, out var hit, .70f,
                    ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .65f, $"{pose} sole has no walkable surface");
                float ground = hit.point.y;
                Require(Mathf.Abs(sole.y - ground) <= .025f, $"{pose} boot is {sole.y - ground:F3}m from the station platform");
                Debug.Log($"WUFENG_PROTAGONIST_{pose}_SOLE offsetFromGround={sole.y - ground:F3}m " +
                    $"offsetFromAnchor={sole.y - player.position.y:F3}m meshHeight={world.size.y:F3}m");
            }
            finally { UnityEngine.Object.Destroy(baked); }
        }

        static void CapturePlayer(Transform player, string filename = "wufeng_protagonist_play.png", bool close = false,
            (Vector3 eye, Vector3 focus)? shot = null, Vector3? frameUp = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            var target = RenderTexture.GetTemporary(1200, 800, 24);
            var image = new Texture2D(1200, 800, TextureFormat.RGB24, false);
            try
            {
                Vector3 eye = shot?.eye ?? player.TransformPoint(close ? new Vector3(.055f, 1.57f, .47f) : new Vector3(.85f, 1.28f, 2.55f));
                Vector3 focus = shot?.focus ?? player.position + Vector3.up * (close ? 1.55f : .90f);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye, frameUp ?? Vector3.up));
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(Path.Combine("Library/ProtagonistConcept20261201", filename), image.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
            }
        }

        static void CaptureFirstPerson(Transform player, string filename)
        {
            var view = Camera.main.transform;
            CapturePlayer(player, filename, shot: (view.position, view.position + view.forward));
        }

        static void ReviewFirstPerson(WufengCorridorTrainBridge bridge)
        {
            var player = UnityEngine.Object.FindAnyObjectByType<CorridorProtagonist>();
            Require(player != null && !bridge.IsThirdPerson, "First person did not present the protagonist");
            var skin = player.GetComponentInChildren<SkinnedMeshRenderer>();
            var animator = player.GetComponentInChildren<Animator>();
            Require(skin.sharedMesh.name.EndsWith(" (first person)", StringComparison.Ordinal),
                "First-person body mesh did not exclude the head");
            bool InView(string joint)
            {
                var bone = skin.bones.Single(candidate => candidate.name == joint);
                var point = Camera.main.WorldToViewportPoint(bone.position);
                Debug.Log($"WUFENG_FIRST_PERSON_VIEW {joint} {point:F3}");
                return point.z > Camera.main.nearClipPlane && point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f;
            }
            bridge.SetWalkPitch(48f);
            animator.Update(.04f);
            player.ApplyPose(.04f);
            CaptureFirstPerson(player.transform, "protagonist_first_person_hands.png");
            bool right = InView("RightHandMiddle1"), left = InView("LeftHandMiddle1");
            bridge.SetWalkPitch(72f);
            animator.Update(.04f);
            player.ApplyPose(.04f);
            CaptureFirstPerson(player.transform, "protagonist_first_person_boots.png");
            bool leftBoot = InView("LeftToeBase"), rightBoot = InView("RightToeBase");
            Require(right && left, "Hands outside first-person viewport");
            Require(leftBoot && rightBoot, "Boots outside first-person viewport");
            bridge.SetWalkPitch(0f);
            Debug.Log("WUFENG_FIRST_PERSON_BODY_OK handsPitch=48 bootsPitch=72");
        }

        static void ReviewExpressionShots(WufengCorridorTrainBridge bridge)
        {
            if (Time.frameCount - expressionFrame < 3) return;
            expressionFrame = Time.frameCount;
            int smile = reviewSkin.sharedMesh.GetBlendShapeIndex("Smile");
            int focus = reviewSkin.sharedMesh.GetBlendShapeIndex("Focus");
            if (expressionShot == 0)
            {
                CapturePlayer(expressionPlayer.transform, "face_neutral.png", true);
                reviewSkin.SetBlendShapeWeight(smile, 100);
            }
            else if (expressionShot == 1)
            {
                CapturePlayer(expressionPlayer.transform, "face_smile.png", true);
                reviewSkin.SetBlendShapeWeight(smile, 0);
                reviewSkin.SetBlendShapeWeight(focus, 100);
            }
            else
            {
                CapturePlayer(expressionPlayer.transform, "face_focus.png", true);
                reviewSkin.SetBlendShapeWeight(focus, 0f);
                expressionPlayer.GetComponentInChildren<Animator>().enabled = true;
                expressionPlayer.GetComponent<CharacterSpringBone>().enabled = true;
                expressionPlayer.enabled = true;
                var stride = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.AtoCameraViews>().stride;
                stride.Step(true, true, true, 200f, 30f, false);
                Require(stride.Exhausted, "Live recovery fixture did not exhaust stamina");
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                liveBraceStart = Time.time;
            }
            expressionShot++;
        }

        static void ReviewLiveBrace()
        {
            float elapsed = Time.time - liveBraceStart;
            if (liveBraceFrame >= 3 || elapsed < .75f + liveBraceFrame * .21f) return;
            var actor = expressionPlayer.transform;
            var animator = expressionPlayer.GetComponentInChildren<Animator>();
            Require(animator.GetCurrentAnimatorStateInfo(0).IsName("CatchBreath"), "Live player left the recovery animation early");
            CheckBracedPose(actor, reviewSkin);
            CheckWaistSeam(actor, reviewSkin, $"live-brace-{liveBraceFrame}");
            Vector3 focus = actor.position + actor.up * .87f + actor.forward * .20f;
            Vector3 eye = focus + actor.right * .62f + actor.forward * .89f + actor.up * .23f;
            CapturePlayer(actor, $"protagonist_live_chest_{liveBraceFrame:D2}.png", shot: (eye, focus));
            if (liveBraceFrame == 1)
            {
                CaptureWaist(actor, reviewSkin, "protagonist_hem_braced.png");
                foreach (string sideName in new[] { "Left", "Right" })
                {
                    var wrist = reviewSkin.bones.Single(bone => bone.name == sideName + "Hand");
                    var middle = reviewSkin.bones.Single(bone => bone.name == sideName + "HandMiddle3");
                    Vector3 point = Vector3.Lerp(wrist.position, middle.position, .65f);
                    Vector3 view = point + actor.forward * .30f + actor.up * .055f;
                    CaptureEvaluatedAction(actor, reviewSkin, $"protagonist_fingers_braced_{sideName.ToLowerInvariant()}.png",
                        (view, point));
                }
            }
            if (++liveBraceFrame < 3) return;
            Debug.Log("WUFENG_PROTAGONIST_LIVE_BRACE_OK");
        }

        static void ReviewGesture(WufengCorridorTrainBridge bridge)
        {
            if (gestureStart < 0f)
            {
                var stride = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.AtoCameraViews>().stride;
                stride.Step(false, false, false, Time.unscaledTime, 12f, false);
                stride.Step(false, false, false, Time.unscaledTime, .04f, false);
                bridge.WalkWorld(Vector2.zero, false, false, .04f);
                if (bridge.TryShowMiddleFinger())
                {
                    gestureStart = Time.time;
                    if (Environment.GetCommandLineArgs().Contains("-recordHandReview"))
                    {
                        Time.captureFramerate = 24;
                        handRecordingStartFrame = Time.frameCount;
                        deadline += 45;
                        Directory.CreateDirectory("Library/ProtagonistConcept20261201/hand_recording");
                    }
                    gestureStartWrist = reviewSkin.bones.Single(bone => bone.name == "RightHand").position;
                    gestureStartThenar = reviewSkin.bones.Single(bone => bone.name == "RightThenar").localRotation;
                    var neutral = new Mesh();
                    reviewSkin.BakeMesh(neutral);
                    neutralHandPose = neutral.vertices;
                    UnityEngine.Object.DestroyImmediate(neutral);
                }
                return;
            }
            float elapsed = Time.time - gestureStart;
            var actor = expressionPlayer.transform;
            Transform Bone(string name) => reviewSkin.bones.Single(bone => bone.name == name);
            Vector3 wrist = Bone("RightHand").position;
            Vector3 middleRoot = Bone("RightHandMiddle1").position;
            Vector3 middle = Bone("RightHandMiddle3").position;
            if (handRecordingStartFrame >= 0 && lastHandRecordingFrame != Time.frameCount)
            {
                lastHandRecordingFrame = Time.frameCount;
                float holdSeconds = WorldCharacterMotionLibrary.Shared.gestureSeconds;
                if (elapsed < .55f || elapsed > holdSeconds)
                    AuditGestureIntersections($"motion-{Time.frameCount - handRecordingStartFrame:D2}");
                Vector3 videoFocus = actor.TransformPoint(new Vector3(.23f, 1.33f, .20f));
                CapturePlayer(actor, $"hand_recording/{Time.frameCount - handRecordingStartFrame:D4}.png",
                    shot: (videoFocus + actor.forward * 1.10f + actor.right * .40f + actor.up * .12f, videoFocus));
            }
            if (gesturePoseReviewed)
            {
                if (elapsed < WorldCharacterMotionLibrary.Shared.gestureSeconds + .44f) return;
                Time.captureFramerate = 0;
                Require(handRecordingIntersectionFrames == 0, $"Folded finger intersections in {handRecordingIntersectionFrames} recorded samples");
                palmReviewSide = 0;
                return;
            }
            if (gestureTurnFrames < 2 && elapsed >= .29f + gestureTurnFrames * .15f)
            {
                gestureTurnFrames++;
                Vector3 turnFocus = Vector3.Lerp(Bone("RightForeArm").position, middle, .67f);
                CaptureEvaluatedAction(actor, reviewSkin, $"protagonist_middle_finger_turn_{gestureTurnFrames}.png",
                    (turnFocus + actor.forward * .67f + actor.right * .37f + actor.up * .08f, turnFocus));
                Vector3 forearm = wrist - Bone("RightForeArm").position;
                float wristBend = Vector3.Angle(forearm, middleRoot - wrist);
                Require(wristBend < 72f, $"Gesture wrist kinked to {wristBend:F1} degrees during the turn");
                float wristLift = Vector3.Dot(wrist - gestureStartWrist, actor.up);
                if (gestureTurnFrames == 2)
                    Require(wristLift > .13f, "Gesture forearm did not start lifting in time");
                Debug.Log($"WUFENG_PROTAGONIST_HAND_TURN time={elapsed:F2}s wristBend={wristBend:F1} wristLift={wristLift:F2}m");
                LogHandStretch(reviewSkin, wrist, $"turn-{gestureTurnFrames}");
                AuditGestureIntersections($"turn-{gestureTurnFrames}");
            }
            if (elapsed < .82f) return;
            float thenarAngle = Quaternion.Angle(gestureStartThenar, Bone("RightThenar").localRotation);
            Require(thenarAngle > 1f && thenarAngle < 20f, "Thumb pad helper did not follow the gesture");
            Debug.Log($"WUFENG_THENAR_OK rightRotation={thenarAngle:F1}");
            AuditGestureIntersections("held");
            Require(Vector3.Dot(middle - wrist, actor.up) > .085f, "Gesture middle finger is too low");
            Require(Vector3.Dot((middle - middleRoot).normalized, actor.up) > .86f, "Gesture middle finger is not upright");
            Vector3 middleSecond = Bone("RightHandMiddle2").position;
            float middleFlexion = Vector3.Angle(middleSecond - middleRoot, middle - middleSecond);
            Debug.Log($"WUFENG_GESTURE_MIDDLE_PIP {middleFlexion:F1}deg");
            Require(middleFlexion < 8f, "The extended middle finger still bows at its proximal joint");
            foreach (string digit in new[] { "Index", "Ring", "Pinky" })
            {
                Vector3 first = Bone($"RightHand{digit}1").position;
                Vector3 second = Bone($"RightHand{digit}2").position;
                Vector3 third = Bone($"RightHand{digit}3").position;
                float curl = Vector3.Angle(second - first, third - second);
                Debug.Log($"WUFENG_MIDDLE_FINGER_SUPPORT_DIGIT {digit} curl={curl:F1}");
                Require(curl > (digit == "Index" ? 65f : 48f), $"Gesture {digit} failed to curl");
                Require(curl < 121f, $"Gesture {digit} exceeds the authored flexion range");
                Require(Vector3.Dot(middle - third, actor.up) > .037f, $"Gesture {digit} obscures the middle finger");
            }
            Vector3 Tip(string digit)
            {
                Vector3 end = Bone($"RightHand{digit}3").position;
                return end + (end - Bone($"RightHand{digit}2").position) * .74f;
            }
            float indexDrop = Vector3.Dot(Tip("Middle") - Tip("Index"), actor.up);
            Require(indexDrop > .045f, "The folded index is not visibly below the extended middle finger");
            Vector3 thumbBase = Bone("RightHandThumb2").position;
            Vector3 indexBase = Bone("RightHandIndex2").position, indexJoint = Bone("RightHandIndex3").position;
            float fingerGap = Mathf.Min(
                WorldCharacterMotionLibrary.HandSegmentGap(thumbBase, Tip("Thumb"), indexBase, indexJoint),
                WorldCharacterMotionLibrary.HandSegmentGap(thumbBase, Tip("Thumb"), indexJoint, Tip("Index")));
            Debug.Log($"WUFENG_MIDDLE_FINGER_THUMB_CLEARANCE {fingerGap * 1000f:F1}mm");
            LogHandStretch(reviewSkin, wrist, "held");
            Vector3 focus = Vector3.Lerp(wrist, middle, .55f);
            CheckFingerFlex(actor, reviewSkin, (focus + actor.forward * .48f + actor.right * .06f + actor.up * .035f, focus));
            CaptureEvaluatedAction(actor, reviewSkin, "protagonist_middle_finger_front.png",
                (focus + actor.forward * .48f + actor.right * .06f + actor.up * .035f, focus));
            CaptureEvaluatedAction(actor, reviewSkin, "protagonist_middle_finger_side.png",
                (focus + actor.right * .41f + actor.forward * .24f + actor.up * .045f, focus));
            CaptureEvaluatedAction(actor, reviewSkin, "protagonist_middle_finger_thumb_side.png",
                (focus - actor.right * .34f + actor.forward * .28f + actor.up * .025f, focus));
            Vector3 palmAcross = Bone("RightHandIndex1").position - Bone("RightHandPinky1").position;
            Vector3 palmNormal = Vector3.Cross(middleRoot - wrist, palmAcross).normalized;
            if (Vector3.Dot(palmNormal, actor.forward) > 0f) palmNormal = -palmNormal;
            Vector3 palmFocus = Vector3.Lerp(wrist, middle, .53f);
            CaptureEvaluatedAction(actor, reviewSkin, "protagonist_middle_finger_palm.png",
                (palmFocus + palmNormal * .38f + actor.right * .13f + actor.up * .05f, palmFocus));
            CaptureEvaluatedAction(actor, reviewSkin, "protagonist_middle_finger_palm_straight.png",
                (palmFocus + palmNormal * .37f, palmFocus), middle - wrist);
            Vector3 wristFocus = wrist + (middleRoot - wrist) * .10f;
            CaptureEvaluatedAction(actor, reviewSkin, "protagonist_fist_wrist_oblique.png",
                (wristFocus + palmNormal * .21f + actor.right * .10f, wristFocus), middle - wrist);
            CheckThumbBundleSurface(reviewSkin);
            CapturePlayer(actor, "protagonist_middle_finger_scene.png", shot:
                (actor.position + actor.forward * 2.5f + actor.right * .39f + actor.up * 1.48f,
                 actor.position + actor.up * 1.23f));
            Debug.Log("WUFENG_PROTAGONIST_MIDDLE_FINGER_OK");
            gesturePoseReviewed = true;
            if (handRecordingStartFrame < 0) palmReviewSide = 0;
        }

        static void CheckThumbBundleSurface(SkinnedMeshRenderer skin)
        {
            Mesh pose = new Mesh();
            try
            {
                skin.BakeMesh(pose);
                var vertices = pose.vertices;
                var weights = skin.sharedMesh.boneWeights;
                var bones = skin.bones.Select(bone => bone.name).ToArray();
                var thumb = new List<Vector3>();
                var index = new List<Vector3>();
                var bundle = new List<Vector3>();
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight weight = weights[i];
                    string joint = bones[weight.boneIndex0];
                    if (joint == "RightHandThumb3" && weight.weight0 >= .80f) thumb.Add(vertices[i]);
                    if (joint == "RightHandIndex2" && weight.weight0 >= .75f) index.Add(vertices[i]);
                    if ((joint is "RightHandIndex2" or "RightHandRing2") && weight.weight0 >= .68f) bundle.Add(vertices[i]);
                }
                Require(thumb.Count > 50 && index.Count > 50, "Thumb and index surface samples are missing");
                Transform Joint(string name) => skin.bones.Single(bone => bone.name == name);
                Quaternion toBaked = Quaternion.Inverse(skin.transform.rotation);
                Vector3 JointPosition(string name) => toBaked * (Joint(name).position - skin.transform.position);
                Vector3 indexRoot = JointPosition("RightHandIndex1");
                Vector3 indexMiddle = JointPosition("RightHandIndex2");
                Vector3 indexDistal = JointPosition("RightHandIndex3");
                Vector3 indexAxis = (indexDistal - indexMiddle).normalized;
                Vector3 indexDorsal = Vector3.ProjectOnPlane(indexMiddle - indexRoot, indexAxis).normalized;
                Vector3 indexCenter = Vector3.Lerp(indexMiddle, indexDistal, .53f);
                var dorsal = index.Where(sample => Vector3.Dot(sample - indexCenter, indexDorsal) > .001f).ToArray();
                Require(dorsal.Length > 8, "The index dorsal contact patch is missing");
                float nearest = float.PositiveInfinity;
                foreach (Vector3 a in thumb)
                foreach (Vector3 b in dorsal)
                    nearest = Mathf.Min(nearest, (a - b).sqrMagnitude);
                float gap = Mathf.Sqrt(nearest);
                Debug.Log($"WUFENG_MIDDLE_FINGER_SURFACE_GAP {gap * 1000f:F2}mm thumb={thumb.Count} dorsalIndex={dorsal.Length}");
                Require(bundle.Count > 70, "The closed finger bundle surface samples are missing");
                float bundleGapSquared = float.PositiveInfinity;
                foreach (Vector3 a in thumb)
                foreach (Vector3 b in bundle)
                    bundleGapSquared = Mathf.Min(bundleGapSquared, (a - b).sqrMagnitude);
                float bundleGap = Mathf.Sqrt(bundleGapSquared);
                Debug.Log($"WUFENG_MIDDLE_FINGER_BUNDLE_GAP {bundleGap * 1000f:F2}mm");
                Require(bundleGap < .0055f, "The thumb pad is too far above the folded finger bundle");
                Vector3 tipPivot = JointPosition("RightHandThumb3");
                Vector3 acrossPalm = (JointPosition("RightHandPinky1") - indexRoot).normalized;
                Vector3 padCenter = thumb.Aggregate(Vector3.zero, (sum, sample) => sum + sample) / thumb.Count;
                float across = Vector3.Dot((padCenter - tipPivot).normalized, acrossPalm);
                float overlap = Vector3.Dot(padCenter - indexCenter, acrossPalm);
                Debug.Log($"WUFENG_THUMB_ACROSS_PALM dot={across:F3} pastIndexCenter={overlap * 1000f:F1}mm");
                Require(across > .82f && overlap > .001f, "The distal thumb has not crossed the index midline");
                MeasureThumbSection(skin, pose);
            }
            finally { UnityEngine.Object.DestroyImmediate(pose); }
        }

        static void MeasureThumbSection(SkinnedMeshRenderer skin, Mesh pose)
        {
            Transform thumb2 = skin.bones.Single(bone => bone.name == "RightHandThumb2");
            Transform thumb3 = skin.bones.Single(bone => bone.name == "RightHandThumb3");
            Quaternion worldToBaked = Quaternion.Inverse(skin.transform.rotation);
            Vector3 start = worldToBaked * (thumb2.position - skin.transform.position);
            Vector3 end = worldToBaked * (thumb3.position - skin.transform.position);
            Vector3 axis = (end - start).normalized;
            Vector3 across = Vector3.Cross(axis, worldToBaked * Vector3.up).normalized;
            Vector3 depth = Vector3.Cross(axis, across);
            Vector3 center = Vector3.Lerp(start, end, .55f);
            var vertices = pose.vertices;
            var weights = skin.sharedMesh.boneWeights;
            var triangles = skin.sharedMesh.triangles;
            var boneNames = skin.bones.Select(bone => bone.name).ToArray();
            bool Thumb(int index) => boneNames[weights[index].boneIndex0].StartsWith("RightHandThumb", StringComparison.Ordinal);
            var section = new List<Vector3>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (!Thumb(triangles[i]) || !Thumb(triangles[i + 1]) || !Thumb(triangles[i + 2])) continue;
                for (int j = 0; j < 3; j++)
                {
                    Vector3 a = vertices[triangles[i + j]], b = vertices[triangles[i + (j + 1) % 3]];
                    float from = Vector3.Dot(a - center, axis), to = Vector3.Dot(b - center, axis);
                    if (from * to >= 0f) continue;
                    section.Add(Vector3.Lerp(a, b, from / (from - to)) - center);
                }
            }
            Require(section.Count > 8, "Thumb shaft cross section was not sampled");
            float narrow = float.PositiveInfinity, wide = 0f;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 12f;
                Vector3 direction = across * Mathf.Cos(angle) + depth * Mathf.Sin(angle);
                float width = section.Max(point => Vector3.Dot(point, direction)) -
                    section.Min(point => Vector3.Dot(point, direction));
                narrow = Mathf.Min(narrow, width);
                wide = Mathf.Max(wide, width);
            }
            Debug.Log($"WUFENG_THUMB_CROSS_SECTION narrow={narrow * 1000f:F1}mm wide={wide * 1000f:F1}mm ratio={narrow / wide:F2}");
            Require(narrow >= wide * .84f, "The posed thumb shaft is still flattened");
        }

        static void AuditGestureIntersections(string phase)
        {
            int crossings = CountFoldedFingerIntersections(reviewSkin, phase);
            if (handRecordingStartFrame >= 0)
                handRecordingIntersectionFrames += crossings == 0 ? 0 : 1;
            else
                Require(crossings == 0, $"Folded finger or palm triangles intersect at {phase}");
        }

        static int CountFoldedFingerIntersections(SkinnedMeshRenderer skin, string phase)
        {
            var posed = new Mesh();
            try
            {
                skin.BakeMesh(posed);
                var vertices = posed.vertices;
                var weights = skin.sharedMesh.boneWeights;
                var triangles = skin.sharedMesh.triangles;
                string[] digits = { "Thumb", "Index", "Middle", "Ring", "Pinky", "Palm" };
                var digitForBone = skin.bones.Select(bone => bone.name is "RightHand" or "RightThenar" ? 5 : Array.FindIndex(digits,
                    digit => bone.name.StartsWith("RightHand" + digit, StringComparison.Ordinal))).ToArray();
                int Digit(int index)
                {
                    BoneWeight w = weights[index];
                    int digit = digitForBone[w.boneIndex0];
                    if (digit < 0) return -1;
                    float coverage = w.weight0;
                    if (digitForBone[w.boneIndex1] == digit) coverage += w.weight1;
                    if (digitForBone[w.boneIndex2] == digit) coverage += w.weight2;
                    if (digitForBone[w.boneIndex3] == digit) coverage += w.weight3;
                    return coverage >= .72f ? digit : -1;
                }
                var faces = digits.Select(_ => new List<(Vector3 a, Vector3 b, Vector3 c, Bounds bounds)>()).ToArray();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int digit = Digit(a);
                    if (digit < 0 || digit != Digit(b) || digit != Digit(c)) continue;
                    var bounds = new Bounds(vertices[a], Vector3.zero);
                    bounds.Encapsulate(vertices[b]);
                    bounds.Encapsulate(vertices[c]);
                    faces[digit].Add((vertices[a], vertices[b], vertices[c], bounds));
                }

                bool Crosses(Vector3 start, Vector3 end, Vector3 a, Vector3 b, Vector3 c)
                {
                    Vector3 edge = end - start, ab = b - a, ac = c - a;
                    Vector3 p = Vector3.Cross(edge, ac);
                    float determinant = Vector3.Dot(ab, p);
                    if (Mathf.Abs(determinant) < 1e-11f) return false;
                    Vector3 offset = start - a, q = Vector3.Cross(offset, ab);
                    float u = Vector3.Dot(offset, p) / determinant;
                    float v = Vector3.Dot(edge, q) / determinant;
                    float t = Vector3.Dot(ac, q) / determinant;
                    return u > .001f && v > .001f && u + v < .999f && t > .001f && t < .999f;
                }

                int crossings = 0;
                for (int i = 0; i < digits.Length; i++)
                for (int j = i + 1; j < digits.Length; j++)
                {
                    int count = 0;
                    foreach (var first in faces[i])
                    foreach (var second in faces[j])
                    {
                        if (!first.bounds.Intersects(second.bounds)) continue;
                        if (Crosses(first.a, first.b, second.a, second.b, second.c) ||
                            Crosses(first.b, first.c, second.a, second.b, second.c) ||
                            Crosses(first.c, first.a, second.a, second.b, second.c) ||
                            Crosses(second.a, second.b, first.a, first.b, first.c) ||
                            Crosses(second.b, second.c, first.a, first.b, first.c) ||
                            Crosses(second.c, second.a, first.a, first.b, first.c)) count++;
                    }
                    if (count == 0) continue;
                    Debug.Log($"WUFENG_FINGER_TRIANGLE_CROSSING {digits[i]}-{digits[j]} pairs={count}");
                    crossings += count;
                }
                Debug.Log($"WUFENG_FINGER_TRIANGLE_AUDIT {phase} {string.Join(",", faces.Select(digit => digit.Count))} crossings={crossings}");
                return crossings;
            }
            finally { UnityEngine.Object.DestroyImmediate(posed); }
        }

        static void ReviewOpenPalms(WufengCorridorTrainBridge bridge)
        {
            bool left = palmReviewSide == 1;
            if (palmReviewStart < 0f)
            {
                if (bridge.TryShowOpenPalm(left)) palmReviewStart = Time.time;
                return;
            }
            if (Time.time - palmReviewStart < .75f) return;
            string hand = left ? "Left" : "Right";
            string label = hand.ToLowerInvariant();
            string[] digits = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            Transform Bone(string name) => reviewSkin.bones.Single(bone => bone.name == name);
            Transform wrist = Bone(hand + "Hand");
            Require(Bone(hand + "Thenar").parent == wrist, $"{hand} thenar bone must follow its wrist");
            var fingers = digits.Select(digit => Enumerable.Range(1, 3)
                .Select(joint => Bone($"{hand}Hand{digit}{joint}")).ToArray()).ToArray();
            var tips = new Vector3[5];
            for (int digit = 0; digit < fingers.Length; digit++)
            {
                var chain = fingers[digit];
                Vector3 proximal = chain[1].position - chain[0].position;
                Vector3 distal = chain[2].position - chain[1].position;
                Require(proximal.magnitude > .012f && distal.magnitude > .008f,
                    $"Open {hand} palm {digits[digit]} has a collapsed bone");
                Require(Vector3.Angle(proximal, distal) < 34f, $"Open {hand} palm {digits[digit]} remains curled");
                tips[digit] = chain[2].position + distal * .74f;
            }
            float narrowest = Enumerable.Range(0, tips.Length - 1).Min(index => Vector3.Distance(tips[index], tips[index + 1]));
            Require(narrowest > .018f, $"Open {hand} palm adjacent fingertip guides overlap");

            var actor = expressionPlayer.transform;
            Vector3 focus = Vector3.Lerp(wrist.position, tips[2], .53f);
            Vector3 forward = actor.forward;
            Vector3 lateral = actor.right * (left ? -1f : 1f);
            Vector3 frontEye = focus + forward * .40f + lateral * .15f + actor.up * .02f;
            Vector3 backEye = focus - forward * .39f + lateral * .19f + actor.up * .035f;
            CaptureEvaluatedAction(actor, reviewSkin, $"protagonist_open_palm_{label}.png", (frontEye, focus));
            CaptureEvaluatedAction(actor, reviewSkin, $"protagonist_open_hand_back_{label}.png", (backEye, focus));
            CapturePalmBones(actor, reviewSkin, wrist.position, fingers, tips, label, (frontEye, focus));
            Debug.Log($"WUFENG_OPEN_PALM_OK {hand} fingers={fingers.Length} joints=15 minimumTipGuideGap={narrowest*1000f:F1}mm");

            if (!left)
            {
                palmReviewSide = 1;
                palmReviewStart = -1f;
                return;
            }
            ReviewInteractionHandPoses(actor, fingers, (frontEye, focus), (backEye, focus));
            Debug.Log("WUFENG_PROTAGONIST_PLAY_OK");
            Finish(0);
        }

        static void ReviewInteractionHandPoses(Transform actor, Transform[][] fingers,
            (Vector3 eye, Vector3 focus) palmShot, (Vector3 eye, Vector3 focus) backShot)
        {
            float Bend(int digit) => Vector3.Angle(fingers[digit][1].position - fingers[digit][0].position,
                fingers[digit][2].position - fingers[digit][1].position);
            try
            {
                foreach (var pose in new[] { SharedHandPose.PowerGrip, SharedHandPose.ButtonPress,
                    SharedHandPose.Pinch, SharedHandPose.ToggleGrip })
                {
                    expressionPlayer.SetInteractionHandPose(true, pose, 1f);
                    expressionPlayer.ApplyPose(0f);
                    float index = Bend(1), middle = Bend(2);
                    for (int digit = 1; digit < fingers.Length; digit++)
                        Require(Bend(digit) < 89f, $"{pose} overfolds digit {digit}");
                    Require(middle > 20f, $"{pose} does not flex the middle finger");
                    if (pose == SharedHandPose.ButtonPress)
                        Require(index < 25f && index + 20f < middle, "Button press should extend the index independently");
                    if (pose == SharedHandPose.PowerGrip)
                        Require(index > 35f, "Power grip does not close the index finger");
                    CaptureEvaluatedAction(actor, reviewSkin, $"protagonist_hand_pose_{pose}_palm.png", palmShot);
                    CaptureEvaluatedAction(actor, reviewSkin, $"protagonist_hand_pose_{pose}_back.png", backShot);
                    Debug.Log($"WUFENG_INTERACTION_HAND_OK {pose} index={index:F1} middle={middle:F1}");
                }
            }
            finally { expressionPlayer.SetInteractionHandPose(true, SharedHandPose.Relaxed, 0f); }
        }

        static void CapturePalmBones(Transform actor, SkinnedMeshRenderer skin, Vector3 wrist, Transform[][] fingers,
            Vector3[] tips, string label, (Vector3 eye, Vector3 focus) shot)
        {
            var overlay = new GameObject("Open palm joint overlay") { layer = skin.gameObject.layer };
            var material = new Material(Shader.Find("Hidden/Internal-Colored")) { renderQueue = 4000 };
            material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            material.SetInt("_ZWrite", 0);
            Color[] colors = { new(1f, .63f, .31f), new(.52f, 1f, .57f), new(.37f, .82f, 1f),
                new(1f, .57f, .78f), new(.90f, .88f, .42f) };
            try
            {
                for (int digit = 0; digit < fingers.Length; digit++)
                {
                    var line = new GameObject($"Finger {digit + 1}") { layer = skin.gameObject.layer };
                    line.transform.SetParent(overlay.transform);
                    var renderer = line.AddComponent<LineRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.startColor = renderer.endColor = colors[digit];
                    renderer.startWidth = renderer.endWidth = .0026f;
                    Vector3[] joints = new[] { wrist }.Concat(fingers[digit].Select(bone => bone.position))
                        .Append(tips[digit]).ToArray();
                    renderer.positionCount = joints.Length;
                    renderer.SetPositions(joints);
                }
                CaptureEvaluatedAction(actor, skin, $"protagonist_open_hand_bones_{label}.png", shot);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(overlay);
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        static void CheckFingerFlex(Transform actor, SkinnedMeshRenderer skin, (Vector3 eye, Vector3 focus) shot)
        {
            var mesh = skin.sharedMesh;
            int[] shapes = Enumerable.Range(0, mesh.blendShapeCount)
                .Where(index => mesh.GetBlendShapeName(index).EndsWith("Flex", StringComparison.Ordinal)).ToArray();
            Require(shapes.Length == 28, $"Expected finger and knuckle volume corrections, imported {shapes.Length}");
            int palmCup = mesh.GetBlendShapeIndex("RightPalmCup");
            Require(palmCup >= 0 && skin.GetBlendShapeWeight(palmCup) > 50f, "The palm did not cup during the held gesture");
            int middleSupport = mesh.GetBlendShapeIndex("RightMiddleRootSupport");
            Require(middleSupport >= 0 && skin.GetBlendShapeWeight(middleSupport) > 50f,
                "The extended middle finger is missing its root volume correction");
            int wristCorrection = mesh.GetBlendShapeIndex("RightGestureWrist");
            Require(wristCorrection >= 0 && skin.GetBlendShapeWeight(wristCorrection) > 70f,
                "The raised wrist is missing its local heel correction");
            var amounts = shapes.Select(skin.GetBlendShapeWeight).ToArray();
            foreach (string digit in new[] { "Index", "Ring", "Pinky" })
            for (int joint = 1; joint <= 2; joint++)
                Require(skin.GetBlendShapeWeight(mesh.GetBlendShapeIndex($"RightHand{digit}{joint}Flex")) > 15f,
                    $"The folded {digit} has no active finger volume correction");
            var snapshot = new Mesh();
            try
            {
                skin.BakeMesh(snapshot);
                Vector3[] corrected = snapshot.vertices;
                foreach (int shape in shapes) skin.SetBlendShapeWeight(shape, 0f);
                skin.BakeMesh(snapshot);
                Vector3[] linear = snapshot.vertices;
                float largest = corrected.Select((point, index) => (point - linear[index]).sqrMagnitude).Max();
                Require(largest > .00035f * .00035f, "Finger volume shapes did not change the baked game mesh");
                Debug.Log($"WUFENG_FINGER_FLEX_OK shapes={shapes.Length} relief={Mathf.Sqrt(largest)*1000f:F2}mm");
                CaptureEvaluatedAction(actor, skin, "finger_linear_skin_control.png", shot);
            }
            finally
            {
                for (int i = 0; i < shapes.Length; i++) skin.SetBlendShapeWeight(shapes[i], amounts[i]);
                UnityEngine.Object.DestroyImmediate(snapshot);
            }
        }

        static void LogHandStretch(SkinnedMeshRenderer skin, Vector3 wrist, string phase)
        {
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                Vector3[] from = neutralHandPose, to = mesh.vertices;
                var rest = skin.sharedMesh.vertices;
                var weights = skin.sharedMesh.boneWeights;
                var triangles = skin.sharedMesh.triangles;
                var edges = new Dictionary<(int, int), float>();
                for (int i = 0; i < triangles.Length; i += 3)
                for (int j = 0; j < 3; j++)
                {
                    int a = triangles[i + j], b = triangles[i + (j + 1) % 3];
                    if (a > b) (a, b) = (b, a);
                    float oldLength = Vector3.Distance(from[a], from[b]);
                    float length = Vector3.Distance(to[a], to[b]);
                    if (oldLength < .00025f || length < .007f || length / oldLength < 1.8f ||
                        (skin.transform.position + skin.transform.rotation * to[a] - wrist).sqrMagnitude > .035f) continue;
                    edges.TryAdd((a, b), length);
                }
                Debug.Log($"FINGER_STRETCH count={edges.Count} bakedScale={skin.transform.lossyScale} thumb={skin.bones.Single(b => b.name == "RightHandThumb3").position} wrist={wrist}");
                bool Digit(int index) => skin.bones[weights[index].boneIndex0].name.StartsWith("RightHand",
                    StringComparison.Ordinal) && skin.bones[weights[index].boneIndex0].name != "RightHand";
                string FingerName(int index)
                {
                    var name = skin.bones[weights[index].boneIndex0].name;
                    return Digit(index) ? name[..^1] : "";
                }
                float bridge = edges.Where(edge => Digit(edge.Key.Item1) && Digit(edge.Key.Item2) &&
                        FingerName(edge.Key.Item1) != FingerName(edge.Key.Item2))
                    .Select(edge => edge.Value).DefaultIfEmpty(0f).Max();
                Debug.Log($"WUFENG_FINGER_WEB_STRETCH {phase} longest={bridge*1000f:F1}mm");
                Require(bridge <= .026f, $"Adjacent finger skin stretches too far in the {phase} pose");
                var fingerEdges = edges.Where(edge => Digit(edge.Key.Item1) || Digit(edge.Key.Item2))
                    .OrderByDescending(edge => edge.Value).Take(5);
                foreach (var edge in fingerEdges.Concat(edges.OrderByDescending(e => e.Value).Take(5)))
                {
                    (int a, int b) = edge.Key;
                    string Weights(int i) => $"{skin.bones[weights[i].boneIndex0].name}:{weights[i].weight0:F2} " +
                        $"{skin.bones[weights[i].boneIndex1].name}:{weights[i].weight1:F2}";
                    Debug.Log($"FINGER_STRETCH {edge.Value:F3} {rest[a].ToString("F4")} {Weights(a)} → {rest[b].ToString("F4")} {Weights(b)}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        static void CheckExpressions(SkinnedMeshRenderer skin)
        {
            int smile = skin.sharedMesh.GetBlendShapeIndex("Smile");
            int focus = skin.sharedMesh.GetBlendShapeIndex("Focus");
            float oldSmile = skin.GetBlendShapeWeight(smile), oldFocus = skin.GetBlendShapeWeight(focus);
            var baked = new Mesh();
            try
            {
                skin.SetBlendShapeWeight(smile, 0);
                skin.SetBlendShapeWeight(focus, 0);
                skin.BakeMesh(baked);
                Vector3[] neutral = baked.vertices;
                skin.SetBlendShapeWeight(smile, 100);
                skin.BakeMesh(baked);
                CheckBakedExpression(neutral, baked.vertices, "Smile");
                skin.SetBlendShapeWeight(smile, 0);
                skin.SetBlendShapeWeight(focus, 100);
                skin.BakeMesh(baked);
                CheckBakedExpression(neutral, baked.vertices, "Focus");
            }
            finally
            {
                skin.SetBlendShapeWeight(smile, oldSmile);
                skin.SetBlendShapeWeight(focus, oldFocus);
                UnityEngine.Object.Destroy(baked);
            }
        }

        static void CheckBakedExpression(Vector3[] neutral, Vector3[] expression, string name)
        {
            int changed = 0;
            for (int i = 0; i < neutral.Length; i++)
                if ((neutral[i] - expression[i]).sqrMagnitude > 1e-10f) changed++;
            Require(changed >= 100, $"{name} did not deform the rendered mesh");
            Debug.Log($"WUFENG_PROTAGONIST_EXPRESSION_BAKE {name} vertices={changed}");
        }

        static void CheckBodyClearance()
        {
            Vector3 room = new Vector3(200, 200, 200);
            void RunGap(float gap, bool expectsCrossing, bool expectsSqueeze)
            {
                var walls = new GameObject("Passage verification");
                walls.transform.position = room;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var wall = new GameObject("Wall");
                    wall.transform.SetParent(walls.transform, false);
                    wall.transform.localPosition = new Vector3(sign * (gap * .5f + 1.5f), .95f, 0);
                    wall.AddComponent<BoxCollider>().size = new Vector3(3f, 1.9f, 2f);
                }
                Physics.SyncTransforms();
                try
                {
                    Vector3 feet = room - Vector3.forward * 1.45f;
                    bool squeezed = false, everSqueezed = false, heldStill = false;
                    for (int i = 0; i < 110; i++)
                    {
                        Vector3 step = CorridorBodyClearance.Move(feet, Vector3.forward * .12f, true, squeezed, out squeezed);
                        feet += step;
                        everSqueezed |= squeezed;
                        if (squeezed && !heldStill && Mathf.Abs(feet.z - room.z) < .4f)
                        {
                            CorridorBodyClearance.Move(feet, Vector3.zero, true, squeezed, out bool stillCompressed);
                            Require(stillCompressed, "Stopped avatar expanded inside the gap");
                            heldStill = true;
                        }
                        if (feet.z > room.z + 1.45f) break;
                    }
                    Require((feet.z > room.z + 1.4f) == expectsCrossing && everSqueezed == expectsSqueeze &&
                        heldStill == expectsSqueeze,
                        $"Unexpected outcome for passage {gap:F2} m: offset={feet - room}, squeezed={everSqueezed}, held={heldStill}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(walls);
                }
            }
            RunGap(.95f, true, false);
            RunGap(.65f, true, true);
            RunGap(.48f, false, false);
            Debug.Log("WUFENG_PROTAGONIST_CLEARANCE_OK wide=.95 squeezed=.65 blocked=.48");
        }

        static void CheckSqueezeShape(Transform player, SkinnedMeshRenderer skin)
        {
            int index = skin.sharedMesh.GetBlendShapeIndex("Squeeze");
            var mesh = new Mesh();
            float oldWeight = skin.GetBlendShapeWeight(index);
            float TorsoWidth(float weight)
            {
                skin.SetBlendShapeWeight(index, weight);
                skin.BakeMesh(mesh);
                Vector3[] points = mesh.vertices;
                Quaternion toPlayer = Quaternion.Inverse(player.rotation) * skin.transform.rotation;
                for (int i = 0; i < points.Length; i++) points[i] = toPlayer * points[i];
                float feet = points.Min(p => p.y), height = points.Max(p => p.y) - feet;
                Require(height > .001f, "Baked character has no height");
                float left = float.PositiveInfinity, right = float.NegativeInfinity;
                foreach (Vector3 point in points)
                {
                    float normalizedY = (point.y - feet) / height;
                    if (normalizedY < .51f || normalizedY > .765f) continue;
                    float across = weight > 0f ? point.z : point.x;
                    left = Mathf.Min(left, across);
                    right = Mathf.Max(right, across);
                }
                return (right - left) * 1.70f / height;
            }
            try
            {
                float full = TorsoWidth(0f), narrow = TorsoWidth(100f);
                Require(narrow < .65f && full - narrow > .12f, $"Insufficient sideways clearance: {full:F3} -> {narrow:F3} m");
                Debug.Log($"WUFENG_PROTAGONIST_SQUEEZE_MESH_OK standingWidth={full:F3}m sidewaysDepth={narrow:F3}m");
            }
            finally
            {
                skin.SetBlendShapeWeight(index, oldWeight);
                UnityEngine.Object.Destroy(mesh);
            }
        }

        static void Finish(int code)
        {
            SessionState.EraseBool(ReviewKey);
            EditorApplication.update -= Review;
            EditorApplication.Exit(code);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

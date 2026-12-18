using System;
using System.IO;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Characters;
using RailwayRenaissance.UI.Interact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace RailwayRenaissance.World.EditorTools
{
    [InitializeOnLoad]
    public static class WorldActionWheelReview
    {
        const string Pending = "WorldActionWheelReview.Pending";
        const string ArtifactDir = "Library/WorldActionWheelReview";
        static WufengCorridorTrainBridge bridge;
        static Keyboard keyboard;
        static Mouse mouse;
        static int step, frame = -1, readyFrame;
        static float zoom;
        static double deadline;
        static SuiyueFaceController actor;
        static XingningHands hands;
        static InputSettings savedInputSettings;
        static bool crosshair;

        static WorldActionWheelReview()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            deadline = EditorApplication.timeSinceStartup + 110;
            EditorApplication.update += Tick;
        }

        public static void Batch()
        {
            Directory.CreateDirectory(ArtifactDir);
            EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException($"Action wheel review step {step}");
                if (!EditorApplication.isPlaying || Time.frameCount < 8 || Time.frameCount <= readyFrame || frame == Time.frameCount) return;
                frame = Time.frameCount;
                switch (step++)
                {
                    case 0:
                        savedInputSettings = InputSystem.settings;
                        var input = UnityEngine.Object.Instantiate(savedInputSettings);
                        input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        InputSystem.settings = input;
                        crosshair = AimInput.Crosshair;
                        AimInput.Crosshair = false;
                        keyboard = InputSystem.AddDevice<Keyboard>();
                        mouse = InputSystem.AddDevice<Mouse>();
                        keyboard.MakeCurrent();
                        mouse.MakeCurrent();
                        UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>()?.Show(0);
                        bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                        Require(bridge != null && bridge.StepOffTrain(), "Cannot enter the walking scene");
                        bridge.SetMouseScale(false);
                        Require(bridge.SetThirdPerson(true), "Cannot enter third person");
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Suiyue_Base.prefab");
                        actor = UnityEngine.Object.Instantiate(prefab, bridge.PlayerFeetPosition + Vector3.right, Quaternion.identity)
                            .GetComponent<SuiyueFaceController>();
                        readyFrame = frame + 8;
                        break;
                    case 1:
                        Require(bridge.WalkingProtagonist != null && !InteractPanel.ModalShown, "Walking protagonist or a free interaction layer is unavailable");
                        zoom = bridge.ThirdPersonDistance;
                        keyboard.MakeCurrent();
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.K));
                        readyFrame = frame + 2;
                        break;
                    case 2:
                        Require(InteractPanel.ModalShown && Element("world-action-sector-0").enabledInHierarchy, "K did not open the wheel");
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        mouse.MakeCurrent();
                        InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, -120f) });
                        readyFrame = frame + 2;
                        break;
                    case 3:
                        Require(Element("world-action-confirm").tooltip == "左手伸掌", "Wheel did not advance one item");
                        Require(Mathf.Approximately(zoom, bridge.ThirdPersonDistance), "Wheel leaked into camera zoom");
                        ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "wheel.png"));
                        keyboard.MakeCurrent();
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                        readyFrame = frame + 2;
                        break;
                    case 4:
                        Require(!InteractPanel.ModalShown, "Enter did not close the action wheel");
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        readyFrame = frame + 4;
                        break;
                    case 5:
                        Require(bridge.WalkingProtagonist != null && !InteractPanel.ModalShown, "World actions unavailable before clicking launcher");
                        Press("world-action-open");
                        break;
                    case 6:
                        Require(InteractPanel.ModalShown, "Screen launcher did not open the wheel");
                        Press("world-action-target");
                        break;
                    case 7:
                        Require((Element("world-action-sector-1") as Button)?.text == "浅笑", "Screen target selector did not switch to Suiyue");
                        Press("world-action-sector-1");
                        readyFrame = frame + 12;
                        break;
                    case 8:
                        var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                        int smile = skin.sharedMesh.GetBlendShapeIndex("Mouth_Smile");
                        Require(!InteractPanel.ModalShown && smile >= 0 && skin.GetBlendShapeWeight(smile) > 10f,
                            "Clicked sector did not close the wheel and drive Suiyue's smile");
                        var star = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Xingning.prefab");
                        hands = UnityEngine.Object.Instantiate(star, bridge.PlayerFeetPosition + Vector3.left, Quaternion.identity)
                            .GetComponent<XingningHands>();
                        readyFrame = frame + 8;
                        break;
                    case 9:
                        Press("world-action-open");
                        break;
                    case 10:
                        Press("world-action-xingning");
                        break;
                    case 11:
                        Require((Element("world-action-sector-2") as Button)?.text == "竖中指", "Missing Xingning gesture");
                        Press("world-action-sector-2");
                        readyFrame = frame + 26;
                        break;
                    case 12:
                        var wrist = hands.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand);
                        float Tip(string d) => wrist.Find($"XN_Right_{d}_0/XN_Right_{d}_1/XN_Right_{d}_2/XN_Right_{d}_3").position.y;
                        Require(!InteractPanel.ModalShown && Tip("Middle")>Tip("Index")+.035f && Tip("Middle")>Tip("Ring")+.035f,
                            "Xingning did not perform the selected gesture");
                        Finish("WORLD_ACTION_WHEEL_OK keyboard scroll camera-isolation enter ui-button ui-sector Suiyue-smile Xingning-middle", 0);
                        break;
                }
            }
            catch (Exception ex) { Finish($"WORLD_ACTION_WHEEL_FAILED step={step - 1}: {ex}", 1); }
        }

        static VisualElement Element(string name) => InteractLayer.Instance.Root.Q(name)
            ?? throw new InvalidOperationException($"Missing wheel element {name}");

        static void Press(string name)
        {
            var element = Element(name);
            var center = element.worldBound.center;
            var picked = element.panel.Pick(center);
            Require(picked != null && (picked == element || element.Contains(picked)), $"Screen hit test missed {name}: {picked?.name}");
            using var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = center, button = 0 });
            Require(down.button == 0, $"Invalid left button in pointer event for {name}: {down.button}");
            down.target = picked;
            picked.SendEvent(down);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        static void Finish(string message, int exit)
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.update -= Tick;
            if (savedInputSettings != null)
            {
                AimInput.Crosshair = crosshair;
                InputSystem.settings = savedInputSettings;
            }
            File.WriteAllText(Path.Combine(ArtifactDir, "report.txt"), message);
            if (exit == 0) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(exit);
        }
    }
}

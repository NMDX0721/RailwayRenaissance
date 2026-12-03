using System;
using System.Linq;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RailwayRenaissance.Cab;

[InitializeOnLoad]
public static class TuanziRigPlayReview
{
    const string Pending = "TuanziRigPlayReview.Pending";
    const string VisualPending = "TuanziRigPlayReview.VisualPending";
    const string VisualDir = "Library/TuanziVisualReview";
    static double deadline;
    static int visualFrame;
    static Vector3 visualOrigin;
    static float peakSpeed, peakHeight;
    static WufengCorridorTrainBridge visualBridge;
    static CorridorMouseAvatar visualMouse;

    public static void VisualBatch()
    {
        SessionState.SetBool(VisualPending, true);
        Batch();
    }
    static TuanziRigPlayReview()
    {
        if (SessionState.GetBool(Pending, false)) Arm();
    }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        SessionState.SetBool(Pending, true);
        Arm();
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        deadline = EditorApplication.timeSinceStartup + 180;
        EditorApplication.update -= Check;
        EditorApplication.update += Check;
    }

    static void Check()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
            if (!Application.isPlaying || Time.frameCount < 8) return;
            if (SessionState.GetBool(VisualPending, false))
            {
                CheckVisual();
                return;
            }
            var bridge = UnityEngine.Object.FindFirstObjectByType<WufengCorridorTrainBridge>();
            if (!bridge || !bridge.StepOffTrain()) throw new Exception("Corridor exit unavailable");
            bridge.SetMouseScale(true);
            bridge.SetThirdPerson(true);
            var mouse = UnityEngine.Object.FindFirstObjectByType<CorridorMouseAvatar>();
            if (!mouse) throw new Exception("Missing active corridor mouse");
            var skin = mouse.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (string clip in new[] { mouse.walking, mouse.running })
            {
                mouse.rig.Play(clip);
                var state = mouse.rig[clip];
                state.normalizedTime = .1f;
                mouse.rig.Sample();
                var start = skin.bones.Select(b => b.localRotation).ToArray();
                state.normalizedTime = .37f;
                mouse.rig.Sample();
                if (!skin.bones.Where((b,i) => Quaternion.Angle(start[i], b.localRotation) > 1f).Any())
                    throw new Exception("Static skeleton in " + clip);
            }
            bridge.WalkWorld(Vector2.zero, false, true, .02f);
            if (mouse.transform.localScale.y < 1.02f) throw new Exception("Missing takeoff stretch");
            bool landed = false;
            for (int i = 0; i < 200; ++i)
            {
                bridge.WalkWorld(Vector2.zero, false, false, .02f);
                if (mouse.transform.localScale.y < .95f) { landed = true; break; }
            }
            if (!landed) throw new Exception("Missing landing compression");
            for (int i = 0; i < 12; ++i) bridge.WalkWorld(Vector2.zero, false, false, .02f);
            if (Mathf.Abs(mouse.transform.localScale.y - 1f) > .01f) throw new Exception("Landing failed to settle");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Capture(Camera.main, "Library/tuanzi-corridor-play.png", 1280, 720);
            }
            Debug.Log("TUANZI_JUMP_LANDING_OK");
            bridge.SetThirdPerson(false);
            if (mouse.gameObject.activeSelf) throw new Exception("Mouse visible in first person");
            Debug.Log("TUANZI_CORRIDOR_PLAY_OK");
            Finish(0);
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }

    static void CheckVisual()
    {
        if (!visualMouse)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new Exception("Visual review requires graphics");
            visualBridge = UnityEngine.Object.FindFirstObjectByType<WufengCorridorTrainBridge>();
            if (!visualBridge) throw new Exception("Missing corridor bridge");
            System.IO.Directory.CreateDirectory(VisualDir);
            CaptureCab();
            if (!visualBridge.StepOffTrain()) throw new Exception("Corridor exit unavailable");
            visualBridge.SetMouseScale(true);
            visualBridge.SetThirdPerson(true);
            visualBridge.ThirdPersonDistance = .72f;
            visualMouse = UnityEngine.Object.FindFirstObjectByType<CorridorMouseAvatar>();
            if (!visualMouse) throw new Exception("Missing active corridor mouse");
            Capture(Camera.main, VisualDir + "/game-camera.png", 1280, 720);
            visualOrigin = visualMouse.transform.position;
            visualBridge.enabled = false; // Only the review feeds the game movement method.
        }

        const float dt = .02f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 before = visualMouse.transform.position;
            bool moving = visualFrame >= 3 && visualFrame < 18;
            bool running = visualFrame >= 12 && moving;
            visualBridge.WalkWorld(moving ? Vector2.up : Vector2.zero, running, visualFrame == 18 && i == 0, dt);
            var rig = visualMouse.rig;
            foreach (AnimationState state in rig)
                if (state.enabled) state.time += state.speed * dt;
            visualMouse.RestorePose();
            rig.Sample();
            peakSpeed = Mathf.Max(peakSpeed, Vector3.ProjectOnPlane(visualMouse.transform.position - before, Vector3.up).magnitude / dt);
            peakHeight = Mathf.Max(peakHeight, visualMouse.transform.position.y - visualOrigin.y);
        }

        var cam = Camera.main;
        Vector3 original = cam.transform.position;
        Quaternion rotation = cam.transform.rotation;
        var actor = visualMouse.transform;
        Vector3 focus = actor.position + Vector3.up * .12f;
        Vector3 position = focus + actor.right * -.46f + actor.forward * .26f + Vector3.up * .11f;
        try
        {
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
            visualMouse.ApplyPose();
            Capture(cam, $"{VisualDir}/frame-{visualFrame++:D3}.png", 720, 480);
        }
        finally { cam.transform.SetPositionAndRotation(original, rotation); }

        if (visualFrame < 31) return;
        if (peakSpeed < CorridorMouseAvatar.RunSpeed * .85f || peakHeight < .08f)
            throw new Exception($"Missing visual motion. Speed={peakSpeed:F2} rise={peakHeight:F2}");
        Debug.Log($"TUANZI_VISUAL_OK frames={visualFrame} speed={peakSpeed:F2} rise={peakHeight:F2}");
        VerifyTraversals();
        Finish(0);
    }

    static void VerifyTraversals()
    {
        var fixtures = new GameObject("Tuanzi review fixtures");
        try
        {
            Vector3 platform = visualMouse.transform.position + Vector3.up * 2f;
            Box("Floor", platform - Vector3.up * .05f, new Vector3(6f, .1f, 6f), Quaternion.identity);
            foreach (var kind in new[] { WorldTraversalKind.Vault, WorldTraversalKind.Climb })
            {
                Physics.SyncTransforms();
                if (!visualBridge.StepOffTrain(platform + Vector3.up * .1f))
                    throw new Exception("Unable to enter traversal fixture");
                visualBridge.SetMouseScale(true);
                visualBridge.SetThirdPerson(true);
                Transform actor = visualMouse.transform;
                Vector3 start = actor.position;
                float height = kind == WorldTraversalKind.Vault ? .095f : .17f;
                float depth = kind == WorldTraversalKind.Vault ? .06f : .28f;
                var obstacle = Box(kind.ToString(), start + actor.forward * (.12f + depth * .5f) +
                    Vector3.up * (height * .5f), new Vector3(.4f, height, depth), actor.rotation);
                Physics.SyncTransforms();
                visualBridge.WalkWorld(Vector2.up, false, true, .02f);
                if (visualBridge.ActiveTraversal != kind) throw new Exception("Could not start mouse " + kind);
                for (int i = 1; i <= 70 && visualBridge.ActiveTraversal != WorldTraversalKind.None; i++)
                {
                    visualBridge.WalkWorld(Vector2.zero, false, false, .02f);
                    if (i != 13 && i != 24) continue;
                    visualMouse.RestorePose();
                    visualMouse.rig.Sample();
                    visualMouse.ApplyPose();
                    var cam = Camera.main;
                    Vector3 focus = actor.position + Vector3.up * .12f;
                    Vector3 eye = focus - actor.right * .45f + actor.forward * .09f + Vector3.up * .11f;
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
                    Capture(cam, $"{VisualDir}/{kind.ToString().ToLowerInvariant()}-{i}.png", 720, 480);
                }
                float expectedHeight = kind == WorldTraversalKind.Climb ? height : 0f;
                if (visualBridge.ActiveTraversal != WorldTraversalKind.None ||
                    Vector3.Dot(actor.position - start, actor.forward) < .16f ||
                    Mathf.Abs(actor.position.y - start.y - expectedHeight) > .012f)
                    throw new Exception("Mouse did not reach the intended " + kind + " landing");
                obstacle.SetActive(false);
                Debug.Log($"TUANZI_TRAVERSAL_OK {kind} obstacle={height:F3}m feetRise={actor.position.y-start.y:F3}m");
            }
        }
        finally { UnityEngine.Object.Destroy(fixtures); }

        GameObject Box(string name, Vector3 center, Vector3 size, Quaternion rotation)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(fixtures.transform);
            box.transform.SetPositionAndRotation(center, rotation);
            box.transform.localScale = size;
            return box;
        }
    }

    static void CaptureCab()
    {
        var views = UnityEngine.Object.FindFirstObjectByType<AtoCameraViews>();
        if (!views) throw new Exception("Missing train mouse views");
        var cam = Camera.main;
        int original = views.Current;
        var prefab = Resources.Load<GameObject>("World/Tuanzi");
        var comparison = UnityEngine.Object.Instantiate(prefab);
        try
        {
            views.Show(AtoCameraViews.MouseFirst + 1);
            var door = UnityEngine.Object.FindObjectsByType<MouseToggleToy>()
                .Where(toy => toy.title == " Û√≈")
                .OrderBy(toy => Vector3.Distance(toy.transform.position, cam.transform.position)).First();
            var car = cam.transform.parent;
            comparison.transform.SetPositionAndRotation(car.TransformPoint(new Vector3(-.37f, 0f, 2.22f)), car.rotation);
            door.Set(false);
            for (int i = 0; i < 60; i++) door.Step(.02f);
            Capture(cam, VisualDir + "/cab-door-closed.png", 960, 640);
            door.Set(true);
            for (int i = 0; i < 60; i++) door.Step(.02f);
            if (door.value < .95f) throw new Exception("Mouse door did not open");
            Capture(cam, VisualDir + "/cab-door-open.png", 960, 640);

            views.Show(AtoCameraViews.MouseFirst + 2);
            comparison.transform.SetPositionAndRotation(car.TransformPoint(new Vector3(.57f, 0f, 17.12f)), car.rotation);
            var curtain = UnityEngine.Object.FindObjectsByType<MouseToggleToy>().First(toy => toy.title == " Û≤ﬁ≤º¡±");
            curtain.Set(true);
            for (int i = 0; i < 60; i++) curtain.Step(.02f);
            if (curtain.value < .95f) throw new Exception("Mouse toilet curtain did not open");
            Capture(cam, VisualDir + "/cab-toilet.png", 960, 640);

            var hole = UnityEngine.Object.FindObjectsByType<Transform>()
                .First(t => t.name == "Mouse_Hole_Counter");
            Vector3 face = MouseGangway.Facing(hole);
            Vector3 across = Vector3.Cross(Vector3.up, face);
            comparison.transform.SetPositionAndRotation(hole.position + face * .17f + across * .19f,
                Quaternion.LookRotation(face));
            Vector3 focus = hole.position + Vector3.up * .12f + across * .075f;
            cam.transform.position = focus + face * .50f + across * .10f + Vector3.up * .12f;
            cam.transform.rotation = Quaternion.LookRotation(focus - cam.transform.position);
            Capture(cam, VisualDir + "/cab-mouse-hole.png", 960, 640);
            Debug.Log("TUANZI_CAB_INSPECT_OK door and curtain opened; mouse hole captured");
        }
        finally
        {
            comparison.SetActive(false);
            UnityEngine.Object.Destroy(comparison);
            views.Show(original);
        }
    }

    static void Capture(Camera cam, string path, int width, int height)
    {
        var target = RenderTexture.GetTemporary(width, height, 24);
        var previous = cam.targetTexture;
        var active = RenderTexture.active;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = target;
            cam.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = previous;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(image);
        }
    }

    static void Finish(int code)
    {
        SessionState.EraseBool(VisualPending);
        SessionState.EraseBool(Pending);
        EditorApplication.update -= Check;
        EditorApplication.Exit(code);
    }
}

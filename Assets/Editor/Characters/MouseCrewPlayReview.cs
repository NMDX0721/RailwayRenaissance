using System;
using System.IO;
using System.Linq;
using RailwayRenaissance.Characters;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Batch-only integration check. Pass -executeMethod MouseCrewPlayReview.Batch
/// -mouseCrewOut <directory> without -quit. No scene or preference is saved.
/// </summary>
[InitializeOnLoad]
public static class MouseCrewPlayReview
{
    const string Pending = "MouseCrew.PlayReview";
    const float Dt = .02f;
    const int Steps = 120;
    static string output;
    static double deadline;
    static int index, count, failures;
    static WufengCorridorTrainBridge bridge;
    static CorridorMouseAvatar avatar;
    static MouseCrewSkin actor;
    static SkinnedMeshRenderer skin;
    static Mesh sample;
    static Vector3 start;
    static Quaternion cameraAtStart;
    static float minGround, maxWalkGap, peakHeight, vmax, maxSlide, slideSumSq, minTail;
    static int slides;
    static int[] bottoms, tail;
    static Vector3[] previous;
    static bool plantedL, plantedR, negativeX;

    static MouseCrewPlayReview()
    {
        if (Application.isBatchMode && SessionState.GetBool(Pending, false)) Arm();
    }

    public static void Batch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run from a batch editor only.");
        MouseCrewImport.Build();
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        SessionState.SetBool(Pending, true);
        Arm();
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        var args = Environment.GetCommandLineArgs();
        var k = Array.IndexOf(args, "-mouseCrewOut");
        output = k >= 0 ? args[k + 1] : "Library/MouseCrewReview";
        Directory.CreateDirectory(output);
        deadline = EditorApplication.timeSinceStartup + 360;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Mouse crew");
            if (!Application.isPlaying || Time.frameCount < 8) return;
            if (!bridge)
            {
                bridge = Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                if (!bridge) throw new Exception("Missing corridor bridge");
                bridge.enabled = false;
                sample = new Mesh();
                cameraAtStart = Camera.main.transform.rotation;
                index = count = 0;
            }

            if (count == 0) Begin();
            for (int n = 0; n < 2; n++) Step();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (count == 12) Capture($"{actor.appearance}-game", true);
                if (count == 24) Capture($"{actor.appearance}-portrait", false, 1320, 880);
                Capture($"step-{index * Steps / 2 + count / 2 - 1:D3}", false);
            }
            if (count < Steps) return;
            Debug.Log($"CREW_MEASURE {actor.appearance} vMax={vmax:F4} jump={peakHeight:F4}m floorMin={minGround * 1000:F3}mm walkGapMax={maxWalkGap * 1000:F3}mm tailMin={minTail * 1000:F3}mm slideMax={maxSlide * 1000:F3}mm rms={Mathf.Sqrt(slideSumSq/Mathf.Max(1,slides)) * 1000:F3}mm pairs={slides}");
            if (slides < 10 || minGround < -.001f || maxWalkGap > .001f || peakHeight < .08f || vmax < .78f ||
                maxSlide > .001f || minTail < -.001f)
                { failures++; Debug.LogError($"{actor.appearance}: failed motion gate."); }
            CheckPaving();
            bridge.SetThirdPerson(false);
            if (avatar.gameObject.activeSelf) throw new Exception("Avatar visible in first person");
            bridge.SetThirdPerson(true);
            if (avatar.Appearance != actor.appearance || !actor.gameObject.activeInHierarchy)
                throw new Exception("Lost skin after camera switch");
            if (!avatar.TrySelectAppearance(MouseCrewLook.Tuanzi) || !avatar.rig.gameObject.activeSelf)
                throw new Exception("Default skin unavailable");
            bridge.WalkWorld(Vector2.zero, false, false, Dt);
            if (!avatar.rig.isPlaying || avatar.GetComponentsInChildren<SkinnedMeshRenderer>().Length != 1)
                throw new Exception("Default rig failed to resume");
            count = 0;
            if (++index < 4) return;
            if (failures > 0) throw new Exception($"{failures} crew motion check(s) failed.");
            Debug.Log("CREW_CORRIDOR_PLAY_OK roles=4 switches=4 default=Tuanzi");
            End(0);
        }
        catch (Exception ex) { Debug.LogException(ex); End(1); }
    }

    static void Begin()
    {
        Camera.main.transform.rotation = cameraAtStart;
        if (!bridge.StepOffTrain()) throw new Exception("Cannot leave train");
        bridge.SetMouseScale(true);
        bridge.SetThirdPerson(true);
        bridge.ThirdPersonDistance = .68f;
        avatar = Object.FindAnyObjectByType<CorridorMouseAvatar>();
        if (!avatar || avatar.Appearance != MouseCrewLook.Tuanzi)
            throw new Exception("Expected Tuanzi by default");
        if (!avatar.TrySelectAppearance((MouseCrewLook)(index + 1))) throw new Exception("Skin unavailable");
        actor = avatar.GetComponentInChildren<MouseCrewSkin>();
        skin = avatar.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
        start = avatar.transform.position;
        negativeX = avatar.transform.InverseTransformPoint(actor.GetComponentsInChildren<Transform>().Single(t => t.name == "LeftFoot").position).x < 0f;
        var v = MouseCrewImport.Vertices(skin, sample);
        bottoms = Enumerable.Range(0,v.Length).Where(i => v[i].y - actor.transform.position.y < .0015f).ToArray();
        // Restrict the rear probe to the low, rear tip, outside the footprint of the torso.
        tail = Enumerable.Range(0,v.Length).Where(i =>
        {
            Vector3 p = actor.transform.InverseTransformPoint(v[i]);
            return p.y < .073f && p.z < -.038f;
        }).ToArray();
        float offset = actor.transform.position.y - start.y;
        if (Mathf.Abs(offset - .020f) > .0004f) throw new Exception($"Unexpected coping lift {offset:F5}");
        float overall = v.Max(p => p.y)-actor.transform.position.y;
        Debug.Log($"CREW_BEGIN {actor.appearance} origin={start:F4} crown={actor.CrownHeight:F4} full={overall:F4} samples={bottoms.Length} rear={tail.Length} scale={skin.transform.lossyScale}");
        if (actor.CrownHeight < .1795f || actor.CrownHeight > .2205f ||
            overall <= actor.CrownHeight || overall-actor.CrownHeight > .060f || bottoms.Length < 2 || tail.Length == 0)
            throw new Exception("Invalid rig bounds");
        previous = null;
        maxSlide = slideSumSq = peakHeight = vmax = maxWalkGap = 0f;
        minGround = minTail = 1f;
        slides = 0;
    }

    static void Step()
    {
        var initial = avatar.transform.position;
        bool moving = count >= 10 && count < 82;
        bool sprint = count >= 54 && moving;
        bridge.WalkWorld(moving ? Vector2.up : Vector2.zero, sprint, count == 86, Dt);
        if (!actor.gameObject.activeInHierarchy) throw new Exception("Third person body hidden");
        Vector3 root = avatar.transform.position;
        vmax = Mathf.Max(vmax, Vector3.ProjectOnPlane(root-initial, Vector3.up).magnitude / Dt);
        peakHeight = Mathf.Max(peakHeight, root.y-start.y);
        var v = MouseCrewImport.Vertices(skin, sample);
        float visual = actor.transform.position.y;
        float floor = float.MaxValue;
        foreach (var point in v) floor = Mathf.Min(floor, point.y-visual);
        foreach (var i in tail) minTail = Mathf.Min(minTail, v[i].y-visual);
        minGround = Mathf.Min(minGround, floor);
        if (count >= 16 && count < 54) maxWalkGap = Mathf.Max(maxWalkGap, floor);
        // Compare actual contact patch vertices in world XZ, not just ankle markers.
        if (previous != null && moving)
        {
            foreach (int i in bottoms)
            {
                bool left = (avatar.transform.InverseTransformPoint(v[i]).x < 0f) == negativeX;
                if (!(left ? plantedL && actor.LeftPlanted : plantedR && actor.RightPlanted)) continue;
                if (v[i].y - visual > .0016f) continue;
                var d = v[i]-previous[i];
                float shift = Mathf.Sqrt(d.x*d.x + d.z*d.z);
                maxSlide = Mathf.Max(maxSlide, shift);
                slideSumSq += shift * shift;
                slides++;
            }
        }
        previous = v;
        plantedL = actor.LeftPlanted; plantedR = actor.RightPlanted;
        count++;
    }

    static void CheckPaving()
    {
        // StepOffTrain adds a 1.15 m lateral doorway clearance on the current platform.
        // Position on each deck material, not a custom floor or a moved mesh.
        foreach (bool tactile in new[] { true, false })
        {
            Camera.main.transform.rotation = cameraAtStart;
            var point = start + Vector3.right * (tactile ? -.87f : .19f);
            if (!bridge.StepOffTrain(point)) throw new Exception("Deck test failed to step off");
            bridge.SetMouseScale(true);
            bridge.SetThirdPerson(true);
            for (int i = 0; i < 14; ++i) bridge.WalkWorld(Vector2.up, false, false, Dt);
            Vector3 motor = avatar.transform.position;
            float target = tactile ? .014f : -.004f;
            float actual = MouseCrewImport.Vertices(skin, sample).Min(p => p.y) - motor.y;
            Debug.Log($"CREW_DECK {actor.appearance} root={motor:F4} sample={actual*1000:F3}mm target={target*1000:F3}mm");
            if (Mathf.Abs(actual - target) > .0005f) failures++;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Capture(actor.appearance + (tactile ? "-strip" : "-paving"), false, 1200, 800);
        }
    }

    static void Capture(string label, bool game, int width = 816, int height = 544)
    {
        var cam = Camera.main;
        var oldPos = cam.transform.position;
        var oldRot = cam.transform.rotation;
        float oldFov = cam.fieldOfView;
        var target = RenderTexture.GetTemporary(width, height, 24);
        var original = cam.targetTexture;
        var active = RenderTexture.active;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            if (!game)
            {
                var body = avatar.transform;
                Vector3 focus = actor.transform.position + Vector3.up * (actor.CrownHeight*.59f);
                Vector3 pos = focus + body.right * Mathf.Lerp(-.17f, -.37f, count / (float)Steps)
                    + body.forward * .391f + Vector3.up * .064f;
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos));
                cam.fieldOfView = 40f;
            }
            cam.targetTexture = target;
            cam.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0,0,width,height),0,0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(output,label + ".jpg"), image.EncodeToJPG(95));
        }
        finally
        {
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
            cam.fieldOfView = oldFov;
            cam.targetTexture = original;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
        }
    }

    static void End(int code)
    {
        SessionState.EraseBool(Pending);
        EditorApplication.update -= Tick;
        if (sample) Object.DestroyImmediate(sample);
        EditorApplication.Exit(code);
    }
}



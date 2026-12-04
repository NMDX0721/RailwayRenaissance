using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Live2D.Cubism.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

[InitializeOnLoad]
public static class VNSuiyueJourneyReview
{
    private const string Pending = "VNSuiyueJourneyReview.Pending";
    private static string Output => Path.Combine("Library/SuiyueJourneyReview", AtlasSize.ToString());
    private static int AtlasSize => Environment.GetCommandLineArgs().Contains("-suiyueAtlas2048") ? 2048 : 4096;
    private const string Journey = "prologue_03_journey";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static VNManager vn;
    private static CharacterSpriteManager sprites;
    private static VNVoicePlayer voice;
    private static AudioClip fixture;
    private static VNSuiyuePortrait portrait;
    private static RenderTexture presentation;
    private static PanelSettings panel;
    private static PanelSettings originalPanel;
    private static UIDocument document;
    private static double next, deadline;
    private static int step;
    private static bool blink;
    private static VNSuiyueCubismRenderFeature feature;
    private static int originalToggle;
    private static byte[] worried, speaking, muted;
    private static readonly string[] ExpressionReview =
        { "normal", "smile", "gentle", "serious", "worried", "curious", "smug", "happy", "calm", "excited", "surprise", "wink", "normal" };
    private static int expressionIndex = -1;
    private static int expressionStartFrame;
    private static Vector4 neutralExpression;
    private static bool waitingForWorryRest;
    private static Vector3[] neutralHeadVertices;
    private static Vector3 neutralJacketVertex;

    static VNSuiyueJourneyReview()
    {
        if (SessionState.GetBool(Pending, false))
        {
            deadline = EditorApplication.timeSinceStartup + 65;
            EditorApplication.update += Update;
        }
    }

    public static void Batch()
    {
        VNSuiyueJourneySetup.Prepare(AtlasSize);
        Directory.CreateDirectory(Output);
        SessionState.SetInt(Pending + ".prior", PlayerPrefs.GetInt(VNSuiyuePortrait.EnableKey, -1));
        SessionState.SetBool(Pending, true);
        EditorSceneManager.OpenScene("Assets/Scenes/VN_Test.unity");
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static object Get(string field) => typeof(VNManager).GetField(field, Hidden).GetValue(vn);
    private static void Set(string field, object value) => typeof(VNManager).GetField(field, Hidden).SetValue(vn, value);

    private static void Call(string method, params object[] args)
    {
        typeof(VNManager).GetMethod(method, Hidden, null, args.Select(arg => arg.GetType()).ToArray(), null)
            .Invoke(vn, args);
    }

    private static void Show(string id, int scene, int line)
    {
        var script = new JSONParser().LoadScript(id);
        Require(script != null, "Missing script " + id);
        Set("currentScript", script);
        Set("currentScriptName", id);
        Set("isScriptRunning", true);
        Call("OnBacklogEntryClicked", scene, line, false);
    }

    private static byte[] Capture(RenderTexture rt, string label)
    {
        if (rt == portrait.Target)
        {
            var liveModel = portrait.GetComponent<CubismModel>();
            liveModel.ForceUpdateNow();
            var mouthMesh = liveModel.Drawables.First(drawable => drawable.Id == "mouth_closed");
            Debug.Log($"VN_SUIYUE_CAPTURE {label} frame={Time.frameCount} shape={Read("ParamMouthForm")} vertex={mouthMesh.VertexPositions[0].ToString("F5")}");
            portrait.GetComponentInChildren<Camera>().Render();
        }
        var old = RenderTexture.active;
        var cpu = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = rt;
            cpu.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            var image = cpu.GetPixels32();
            if (rt == portrait.Target)
                Require(image.Any(p => p.a >= 230) && image.Any(p => p.a == 0), "Portrait alpha or visible model missing");
            var png = cpu.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(Output, label + ".png"), png);
            return png;
        }
        finally
        {
            RenderTexture.active = old;
            UnityEngine.Object.Destroy(cpu);
        }
    }

    private static float Read(string id) =>
        portrait.GetComponent<CubismModel>().Parameters.First(parameter => parameter.Id == id).Value;

    private static byte[] CaptureFace(string label)
    {
        var camera = portrait.GetComponentInChildren<Camera>();
        var position = camera.transform.position;
        float size = camera.orthographicSize;
        var target = camera.targetTexture;
        var closeUp = new RenderTexture(1200, 900, 24, RenderTextureFormat.ARGB32);
        // Frame the face directly in camera space using the full portrait's pixel coordinates.
        var faceCenter = new Vector2(329f / 720f, 188f / 1080f);
        float verticalSpan = 2f * size;
        try
        {
            Require(closeUp.Create(), "Could not allocate the face capture texture");
            camera.targetTexture = closeUp;
            camera.aspect = 1200f / 900f;
            camera.transform.position = position + new Vector3(
                (faceCenter.x - .5f) * verticalSpan * target.width / target.height,
                (.5f - faceCenter.y) * verticalSpan, 0f);
            camera.orthographicSize = size * (135f / 1080f);
            portrait.GetComponent<CubismModel>().ForceUpdateNow();
            camera.Render();
            return Capture(closeUp, label);
        }
        finally
        {
            camera.targetTexture = target;
            camera.ResetAspect();
            camera.transform.position = position;
            camera.orthographicSize = size;
            closeUp.Release();
            UnityEngine.Object.Destroy(closeUp);
        }
    }

    private static string ExpressionDetails()
    {
        var key = typeof(VNSuiyuePortrait).GetField("expressionKey", Hidden).GetValue(portrait);
        var p = portrait.GetComponent<CubismModel>().Parameters.First(parameter => parameter.Id == "ParamMouthForm");
        return $"key={key} mouthForm={p.Value} min={p.MinimumValue} max={p.MaximumValue}";
    }

    private static void RequirePng(string name = null)
    {
        foreach (var slot in new[] { "slotLeft", "slotCenter", "slotRight" })
        {
            var element = (VisualElement)typeof(CharacterSpriteManager).GetField(slot, Hidden).GetValue(sprites);
            var texture = element.style.backgroundImage.value.texture;
            if (texture != null && (name == null || texture.name == name)) return;
        }
        throw new InvalidOperationException("Expected PNG in VN portrait slot: " + name);
    }

    private static void Update()
    {
        if (EditorApplication.timeSinceStartup > deadline) { Finish("Timeout"); return; }
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
        try
        {
            if (expressionIndex >= 0)
            {
                CaptureReviewedExpression();
                return;
            }
            if (step != 9 && step != 14) Debug.Log("VN_SUIYUE_REVIEW_STAGE " + step);
            next = EditorApplication.timeSinceStartup + .45;
            switch (step)
            {
                case 0:
                    originalToggle = SessionState.GetInt(Pending + ".prior", -1);
                    PlayerPrefs.SetInt(VNSuiyuePortrait.EnableKey, 1);
                    vn = VNManager.Instance;
                    Require(vn != null, "VN_Test has no VNManager");
                    Set("VN_ReplayInjected", true);
                    vn.enabled = false;
                    sprites = (CharacterSpriteManager)Get("characterSpriteManager");
                    if (sprites == null) Call("SetupCanvas");
                    sprites = (CharacterSpriteManager)Get("characterSpriteManager");
                    voice = (VNVoicePlayer)Get("lineVoice");
                    document = (UIDocument)Get("uiDoc");
                    originalPanel = document.panelSettings;
                    panel = UnityEngine.Object.Instantiate(originalPanel);
                    document.panelSettings = panel;
                    document.rootVisualElement.style.width = 1422.2222f;
                    document.rootVisualElement.style.height = 800;
                    document.rootVisualElement.Q("resume-dialog")?.RemoveFromHierarchy();
                    panel.clearColor = true;
                    panel.colorClearValue = Color.black;
                    presentation = new RenderTexture(2560, 1440, 24);
                    presentation.Create();
                    panel.targetTexture = presentation;
                    Call("StartBookmarkScript", Journey, 1, 29);
                    ((DialogueBox)Get("dialogueBox")).SkipTyping();
                    break;
                case 1:
                    portrait = sprites.GetComponentInChildren<VNSuiyuePortrait>();
                    Require(portrait != null, "Journey fell back to a PNG");
                    Require(Read("ParamMouthForm") < -.4f, "Worried expression was not restored. " + ExpressionDetails());
                    worried = Capture(portrait.Target, "worried");
                    CaptureFace("face_worried_1200x900");
                    Capture(presentation, "journey_2560x1440");
                    Call("OnBacklogEntryClicked", 3, 69, false);
                    ((DialogueBox)Get("dialogueBox")).SkipTyping();
                    break;
                case 2:
                    portrait = sprites.GetComponentInChildren<VNSuiyuePortrait>();
                    Require(portrait != null, "Tease replay did not show Suiyue");
                    Require(Read("ParamMouthForm") > .5f, "Tease replay did not restore smug. " + ExpressionDetails());
                    Require(!worried.SequenceEqual(Capture(portrait.Target, "smug")), "Expressions rendered identical");
                    Capture(presentation, "journey_smug_2560x1440");
                    fixture = AudioClip.Create("Suiyue QA tone", 44100 * 3, 1, 44100, false);
                    var samples = new float[fixture.samples];
                    for (int i = 0; i < samples.Length; i++)
                        if (i < 44100 || i >= 2 * 44100)
                            samples[i] = .2f * Mathf.Sin(2f * Mathf.PI * 220f * i / 44100f);
                    fixture.SetData(samples, 0);
                    typeof(VNVoicePlayer).GetProperty("Speaker").GetSetMethod(true).Invoke(voice, new object[] { "岁月" });
                    voice.PlaybackSource.clip = fixture;
                    voice.Replay();
                    voice.PlaybackSource.volume = 1;
                    break;
                case 3:
                    Require(Read("ParamMouthOpenY") > .15f, "Local AudioSource did not open the mouth");
                    speaking = Capture(portrait.Target, "qa_audio_open");
                    voice.PlaybackSource.mute = true;
                    break;
                case 4:
                    Require(Read("ParamMouthOpenY") == 0f, "Mute did not close the mouth");
                    muted = Capture(portrait.Target, "qa_audio_muted");
                    Require(!speaking.SequenceEqual(muted), "Mouth param changed without a visible change");
                    voice.PlaybackSource.mute = false;
                    voice.Replay();
                    voice.Pause(true);
                    break;
                case 5:
                    Require(Read("ParamMouthOpenY") == 0f, "Pause did not close the mouth");
                    voice.Replay();
                    voice.PlaybackSource.volume = 1;
                    voice.PlaybackSource.time = 1.15f;
                    break;
                case 6:
                    Require(voice.IsAudible && Read("ParamMouthOpenY") < .025f, "An in-line silence did not settle to closed");
                    voice.PlaybackSource.time = 2.1f;
                    typeof(VNVoicePlayer).GetProperty("Speaker").GetSetMethod(true).Invoke(voice, new object[] { "嘉颖徐" });
                    break;
                case 7:
                    Require(voice.IsAudible && Read("ParamMouthOpenY") == 0f, "Another speaker opened Suiyue's mouth");
                    typeof(VNVoicePlayer).GetProperty("Speaker").GetSetMethod(true).Invoke(voice, new object[] { "岁月" });
                    voice.PlaybackSource.time = 2.95f;
                    break;
                case 8:
                    Require(!voice.IsPlaying && Read("ParamMouthOpenY") == 0f, "Audio completion did not close the mouth");
                    voice.Clear();
                    break;
                case 9:
                    Require(Read("ParamMouthOpenY") == 0f, "Missing audio did not close the mouth");
                    if (!blink && Read("ParamEyeLOpen") < .12f && Read("ParamEyeROpen") < .12f)
                    {
                        blink = true;
                        Capture(portrait.Target, "blink_closed");
                        CaptureFace("face_blink_1200x900");
                    }
                    if (!blink || Read("ParamEyeLOpen") < .62f || Read("ParamEyeROpen") < .62f)
                    {
                        next = 0;
                        return;
                    }
                    Call("LoadFromSave", new VNSaveData { scriptName = Journey, sceneIndex = 1, dialogueIndex = 29 });
                    break;
                case 10:
                    portrait = sprites.GetComponentInChildren<VNSuiyuePortrait>();
                    Require(portrait != null && Read("ParamMouthForm") < -.4f, "Save did not restore worried Live2D");
                    Capture(portrait.Target, "save_restored");
                    var releasedTarget = portrait.Target;
                    Call("StartBookmarkScript", "prologue_02_day0", 1, 15);
                    Require(!releasedTarget.IsCreated(), "Leaving Journey retained the render texture");
                    break;
                case 11:
                    Require(sprites.GetComponentInChildren<VNSuiyuePortrait>() == null, "Journey model leaked into day 0");
                    RequirePng("normal_no_pad");
                    Capture(presentation, "before_tablet_png");
                    var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/URP/UniversalRenderer.asset");
                    Require(renderer.TryGetRendererFeature(out feature), "Suiyue renderer feature missing");
                    feature.SetActive(false);
                    Show(Journey, 1, 29);
                    break;
                case 12:
                    Require(sprites.GetComponentInChildren<VNSuiyuePortrait>() == null, "Model initialized without its renderer");
                    RequirePng();
                    feature.SetActive(true);
                    PlayerPrefs.DeleteKey(VNSuiyuePortrait.EnableKey);
                    Show(Journey, 1, 29);
                    break;
                case 13:
                    Require(sprites.GetComponentInChildren<VNSuiyuePortrait>() == null, "Off switch did not fall back to PNG");
                    RequirePng();
                    Capture(presentation, "journey_png_fallback");
                    PlayerPrefs.SetInt(VNSuiyuePortrait.EnableKey, 1);
                    vn.StartScript(Journey);
                    break;
                case 14:
                    if ((bool)Get("episodeCardActive")) return;
                    Require((string)Get("currentScriptName") == Journey, "Normal chapter entry did not load Journey");
                    Call("OnBacklogEntryClicked", 1, 28, false);
                    portrait = sprites.GetComponentInChildren<VNSuiyuePortrait>();
                    Require(portrait != null, "Journey portrait missing before next dialogue");
                    vn.NextDialogue();
                    Require(portrait == sprites.GetComponentInChildren<VNSuiyuePortrait>(), "NextDialogue recreated the Suiyue portrait");
                    ((DialogueBox)Get("dialogueBox")).SkipTyping();
                    break;
                case 15:
                    Require((int)Get("currentDialogueIndex") == 29 && Read("ParamMouthForm") < -.4f,
                        "Normal forward playback did not reach the seatbelt expression");
                    Capture(presentation, "journey_forward_2560x1440");
                    if (Environment.GetCommandLineArgs().Contains("-suiyueExpressions"))
                    {
                        SelectReviewedExpression(0);
                        return;
                    }
                    Finish(null);
                    return;
            }
            step++;
        }
        catch (Exception error) { Finish(error.ToString()); }
    }

    private static void SelectReviewedExpression(int index)
    {
        expressionIndex = index;
        var key = ExpressionReview[index];
        portrait.SetExpression(key);
        expressionStartFrame = Time.frameCount;
        next = EditorApplication.timeSinceStartup + (key is "excited" or "wink" or "worried" ? .16 : .48);
    }

    private static void CaptureReviewedExpression()
    {
        if (Time.frameCount <= expressionStartFrame || (float)typeof(VNSuiyuePortrait)
                .GetField("blinkStarted", Hidden).GetValue(portrait) >= 0f)
            return;
        var key = ExpressionReview[expressionIndex];
        if (waitingForWorryRest)
        {
            Require(Read("ParamWorryReaction") == 0f && Read("ParamMouthOpenY") == 0f,
                "Worried reaction did not settle to the closed mouth.");
            CaptureFace("worried_settled_1200x900");
            waitingForWorryRest = false;
            SelectReviewedExpression(expressionIndex + 1);
            return;
        }
        var expression = new Vector4(Read("ParamBrowLY"), Read("ParamBrowRY"),
            Read("ParamMouthForm"), Read("ParamEyeBallX"));
        var drawables = portrait.GetComponent<CubismModel>().Drawables;
        var headVertices = drawables.First(drawable => drawable.Id == "face_base_visible").VertexPositions;
        var jacketVertex = drawables.First(drawable => drawable.Id == "jacket_torso").VertexPositions[0];
        if (expressionIndex == 0)
        {
            neutralExpression = expression;
            neutralHeadVertices = headVertices.Select(vertex => (Vector3)vertex).ToArray();
            neutralJacketVertex = jacketVertex;
        }
        var headDisplacement = headVertices.Select((vertex, index) =>
            Vector3.Distance(vertex, neutralHeadVertices[index])).Max();
        if (key == "calm" || expressionIndex == ExpressionReview.Length - 1)
        {
            Require(Vector4.Distance(expression, neutralExpression) < .03f, "Neutral expression did not restore after switching.");
            Require(Read("ParamExpressionMouth") == 0f && Read("ParamEyeLOpen") > .90f &&
                    Read("ParamEyeROpen") > .90f, "The mouth silhouette or eyelids did not return to neutral.");
            Require(Read("ParamSeriousBrow") < .03f && Read("ParamWorryReaction") == 0f &&
                    Read("ParamJourneySurprise") < .03f,
                "The expression modifiers did not return to neutral.");
            Require(Mathf.Abs(Read("ParamJourneyHeadPose")) < .02f &&
                    headDisplacement < .0008f,
                "The head did not return to its neutral position.");
        }
        Require(Vector3.Distance(jacketVertex, neutralJacketVertex) < .0001f,
            "The face expression moved the jacket.");
        if (key is "worried" or "smug")
            Require(Mathf.Abs(Read("ParamJourneyHeadPose")) > .60f &&
                    headDisplacement > .0006f,
                "The head motion did not change the actual face mesh.");
        if (key == "serious")
            Require(Read("ParamSeriousBrow") > .95f, "Serious brow pinch did not apply.");
        if (key == "worried")
            Require(Read("ParamWorryReaction") > .99f && Read("ParamMouthOpenY") == 0f,
                "Worried reaction did not render independently from speech.");
        if (key == "wink")
            Require(Read("ParamEyeLOpen") < .10f && Read("ParamEyeROpen") > .68f, "Wink did not close only one eye.");
        if (key == "surprise")
            Require(Read("ParamJourneySurprise") > .95f && Read("ParamJourneyStartledEyes") > .95f &&
                    Read("ParamJourneyHeadLift") > .95f &&
                    Read("ParamExpressionMouth") == 7f &&
                    Read("ParamMouthOpenY") == 0f, "Surprise features did not activate independently of speech.");
        Debug.Log($"VN_SUIYUE_EXPRESSION {key} {expression.ToString("F3")} " +
                  $"silhouette={Read("ParamExpressionMouth")} eyes={Read("ParamEyeLOpen"):F3}/{Read("ParamEyeROpen"):F3} " +
                  $"head={Read("ParamJourneyHeadPose"):F3} shift={headDisplacement:F5} surprise={Read("ParamJourneySurprise"):F3}");
        var image = CaptureFace($"expression_{expressionIndex:D2}_{key}_1200x900");
        if (key == "surprise")
        {
            RequireVisibleReactionMouth(image, "Surprise", 2200);
            RequireStartledGeometry();
        }
        if (key == "worried")
        {
            RequireVisibleReactionMouth(image, "Worried", 150);
            waitingForWorryRest = true;
            next = EditorApplication.timeSinceStartup + .56;
            return;
        }
        if (expressionIndex == ExpressionReview.Length - 1) Finish(null);
        else SelectReviewedExpression(expressionIndex + 1);
    }

    private static void RequireStartledGeometry()
    {
        var model = portrait.GetComponent<CubismModel>();
        var parameter = model.Parameters.First(p => p.Id == "ParamJourneyStartledEyes");
        var eyes = model.Drawables.Where(d => d.Id is "eye_R_sclera" or "eye_L_sclera").ToArray();
        Require(eyes.Length == 2, "Both sclera meshes are required.");
        float Height(CubismDrawable eye) => eye.VertexPositions.Max(v => v.y) - eye.VertexPositions.Min(v => v.y);
        float Width(CubismDrawable eye) => eye.VertexPositions.Max(v => v.x) - eye.VertexPositions.Min(v => v.x);
        var startled = eyes.Select(Height).ToArray();
        var startledWidths = eyes.Select(Width).ToArray();
        var saved = parameter.Value;
        try
        {
            parameter.Value = 0f;
            model.ForceUpdateNow();
            for (int i = 0; i < eyes.Length; i++)
            {
                Require(startled[i] - Height(eyes[i]) > .002f, $"Startled eye key did not open {eyes[i].Id}.");
                Require(startledWidths[i] - Width(eyes[i]) > .0005f, $"Startled eye key did not widen {eyes[i].Id}.");
            }
        }
        finally
        {
            parameter.Value = saved;
            model.ForceUpdateNow();
        }
        var pitch = model.Parameters.First(p => p.Id == "ParamJourneyHeadLift");
        var nose = model.Drawables.First(drawable => drawable.Id == "nose");
        float raised = nose.VertexPositions.Average(v => v.y);
        float pitchValue = pitch.Value;
        try
        {
            pitch.Value = 0f;
            model.ForceUpdateNow();
            Require(raised - nose.VertexPositions.Average(v => v.y) > .002f,
                "Head lift did not move the nose upward.");
        }
        finally
        {
            pitch.Value = pitchValue;
            model.ForceUpdateNow();
        }
    }

    private static void RequireVisibleReactionMouth(byte[] png, string expression, int minimumPixels)
    {
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Require(image.LoadImage(png), $"Could not read the {expression} expression screenshot.");
            var pixels = image.GetPixels32();
            int cavityPixels = 0;
            for (int y = 210; y < 390; y++)
            for (int x = 520; x < 690; x++)
            {
                var color = pixels[y * image.width + x];
                if (color.a > 220 && color.g < 155 && color.r - color.g > 55) cavityPixels++;
            }
            Require(cavityPixels > minimumPixels, $"{expression} mouth has only {cavityPixels} visible cavity pixels.");
        }
        finally
        {
            UnityEngine.Object.Destroy(image);
        }
    }

    private static void Finish(string error)
    {
        EditorApplication.update -= Update;
        if (feature != null) feature.SetActive(true);
        SessionState.SetBool(Pending, false);
        if (originalToggle < 0) PlayerPrefs.DeleteKey(VNSuiyuePortrait.EnableKey);
        else PlayerPrefs.SetInt(VNSuiyuePortrait.EnableKey, originalToggle);
        if (fixture != null) UnityEngine.Object.Destroy(fixture);
        if (presentation != null)
        {
            presentation.Release();
            UnityEngine.Object.Destroy(presentation);
        }
        if (document != null && originalPanel != null) document.panelSettings = originalPanel;
        if (panel != null) UnityEngine.Object.Destroy(panel);
        if (error == null) Debug.Log("VN_SUIYUE_JOURNEY_PLAY_OK");
        else Debug.LogError("VN_SUIYUE_JOURNEY_PLAY_FAILED: " + error);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}

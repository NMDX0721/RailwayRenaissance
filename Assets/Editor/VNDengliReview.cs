using System;
using System.Collections.Generic;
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
public static class VNDengliReview
{
    private const string Pending = "VNDengliReview.Pending";
    private const string OutputDir = "Library/DengliLive2DReview/unity_play_review";
    private const string ScriptTeam = "prologue_06_team";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static VNManager vn;
    private static CharacterSpriteManager sprites;
    private static VNVoicePlayer voice;
    private static AudioClip fixture;
    private static VNDengliPortrait portrait;
    private static RenderTexture presentation;
    private static PanelSettings panel;
    private static PanelSettings originalPanel;
    private static UIDocument document;
    private static double next, deadline;
    private static int step;
    private static int priorEnable, priorAb;
    private static readonly List<string> logLines = new();

    static VNDengliReview()
    {
        if (SessionState.GetBool(Pending, false))
        {
            deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update += Update;
        }
    }

    public static void Batch()
    {
        VNDengliPreviewSetup.Prepare(importAb: true);
        Directory.CreateDirectory(OutputDir);
        SessionState.SetInt(Pending + ".priorEn", PlayerPrefs.GetInt(VNDengliPortrait.EnableKey, -1));
        SessionState.SetInt(Pending + ".priorAb", PlayerPrefs.GetInt(VNDengliPortrait.AbCandidateKey, -1));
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
        typeof(VNManager).GetMethod(method, Hidden, null, args.Select(a => a.GetType()).ToArray(), null)
            .Invoke(vn, args);
    }

    private static float Read(string id)
    {
        var p = portrait.GetComponent<CubismModel>().Parameters.FirstOrDefault(x => x.Id == id);
        Require(p != null, "Missing parameter " + id);
        return p.Value;
    }

    private static byte[] CaptureRT(RenderTexture rt, string label)
    {
        if (rt == portrait?.Target)
        {
            portrait.GetComponent<CubismModel>().ForceUpdateNow();
            portrait.GetComponentInChildren<Camera>().Render();
        }
        var old = RenderTexture.active;
        var cpu = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = rt;
            cpu.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            var pixels = cpu.GetPixels32();
            if (rt == portrait?.Target)
                Require(pixels.Any(p => p.a >= 230) && pixels.Any(p => p.a == 0), "Dengli portrait alpha or mesh missing at " + label);
            var png = cpu.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(OutputDir, label + ".png"), png);
            return png;
        }
        finally
        {
            RenderTexture.active = old;
            UnityEngine.Object.Destroy(cpu);
        }
    }

    private static byte[] CaptureFace(string label)
    {
        var camera = portrait.GetComponentInChildren<Camera>();
        var pos = camera.transform.position;
        float size = camera.orthographicSize;
        var target = camera.targetTexture;
        var closeUp = new RenderTexture(1200, 900, 24, RenderTextureFormat.ARGB32);
        var faceCenter = new Vector2(0.50f, 0.16f);
        float verticalSpan = 2f * size;
        try
        {
            Require(closeUp.Create(), "Could not allocate face closeUp RT");
            camera.targetTexture = closeUp;
            camera.aspect = 1200f / 900f;
            camera.transform.position = pos + new Vector3(
                (faceCenter.x - .5f) * verticalSpan * target.width / target.height,
                (.5f - faceCenter.y) * verticalSpan, 0f);
            camera.orthographicSize = size * 0.20f;
            portrait.GetComponent<CubismModel>().ForceUpdateNow();
            camera.Render();
            return CaptureRT(closeUp, label);
        }
        finally
        {
            camera.targetTexture = target;
            camera.ResetAspect();
            camera.transform.position = pos;
            camera.orthographicSize = size;
            closeUp.Release();
            UnityEngine.Object.Destroy(closeUp);
        }
    }

    private static void RequirePngAkari()
    {
        foreach (var slotName in new[] { "slotLeft", "slotCenter", "slotRight" })
        {
            var el = (VisualElement)typeof(CharacterSpriteManager).GetField(slotName, Hidden).GetValue(sprites);
            var tex = el.style.backgroundImage.value.texture;
            if (tex != null && tex.name == "akari_normal") return;
        }
        throw new InvalidOperationException("Expected static akari_normal PNG fallback.");
    }

    private static VisualElement FindActiveAkariSlot()
    {
        foreach (var slotName in new[] { "slotLeft", "slotCenter", "slotRight" })
        {
            var el = (VisualElement)typeof(CharacterSpriteManager).GetField(slotName, Hidden).GetValue(sprites);
            if (el.style.display == DisplayStyle.Flex && el.style.backgroundImage.value.renderTexture == portrait.Target)
                return el;
        }
        return null;
    }

    private static void Log(string msg)
    {
        logLines.Add(msg);
        Debug.Log("[VNDengliReview] " + msg);
    }

    private static void Update()
    {
        if (EditorApplication.timeSinceStartup > deadline) { Finish("Timeout at step " + step); return; }
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
        try
        {
            next = EditorApplication.timeSinceStartup + 0.35;
            switch (step)
            {
                case 0:
                    priorEnable = SessionState.GetInt(Pending + ".priorEn", -1);
                    priorAb = SessionState.GetInt(Pending + ".priorAb", -1);
                    PlayerPrefs.SetInt(VNDengliPortrait.EnableKey, 1);
                    PlayerPrefs.DeleteKey(VNDengliPortrait.AbCandidateKey);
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

                    // Load prologue_06_team and move directly to an Akari line
                    var s6 = new JSONParser().LoadScript(ScriptTeam);
                    Require(s6 != null, "Missing " + ScriptTeam);
                    Set("currentScript", s6);
                    Set("currentScriptName", ScriptTeam);
                    Set("isScriptRunning", true);
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "normal", "浅川灯里");
                    ((DialogueBox)Get("dialogueBox"))?.SkipTyping();
                    break;

                case 1:
                {
                    portrait = sprites.GetComponentInChildren<VNDengliPortrait>();
                    Require(portrait != null, "Dengli failed to instantiate and fell back to PNG");
                    var drawables = portrait.Model.Drawables;
                    bool hasImage3 = drawables.Any(d => d.Id == "ArtMeshImage_3");
                    var akariSlot = FindActiveAkariSlot();
                    Require(akariSlot != null, "Akari UI slot missing RenderTexture");
                    Log($"BASE_MOC drawables={drawables.Length} hasArtMeshImage3={hasImage3} rt={portrait.Target.width}x{portrait.Target.height} slotLayout={akariSlot.resolvedStyle.width:F1}x{akariSlot.resolvedStyle.height:F1} gameView=2560x1440");
                    Require(drawables.Length == 50 && hasImage3, $"Unexpected base MOC drawableCount={drawables.Length} hasImage3={hasImage3}");

                    CaptureRT(portrait.Target, "base_01_normal");
                    CaptureRT(presentation, "vn_base_normal_2560x1440");

                    // Check pure blink keeps brows frozen
                    portrait.SetIdleTimeForReview(2.90f);
                    next = EditorApplication.timeSinceStartup + 0.05;
                    break;
                }

                case 2:
                {
                    float browLOpen = Read("ParamBrowLY"), browROpen = Read("ParamBrowRY");
                    portrait.SetIdleTimeForReview(3.07f); // peak closed in 2.917..3.250
                    portrait.OnLateUpdate();
                    float eyeLClosed = Read("ParamEyeLOpen"), eyeRClosed = Read("ParamEyeROpen");
                    float browLClosed = Read("ParamBrowLY"), browRClosed = Read("ParamBrowRY");
                    Require(eyeLClosed < 0.25f && eyeRClosed < 0.25f, $"Blink did not close eyes at t=3.07: L={eyeLClosed} R={eyeRClosed}");
                    Require(Mathf.Abs(browLClosed - browLOpen) < 0.0001f && Mathf.Abs(browRClosed - browROpen) < 0.0001f,
                        $"Blink moved eyebrows! dL={browLClosed - browLOpen} dR={browRClosed - browROpen}");
                    CaptureRT(portrait.Target, "base_02_blink_closed");
                    CaptureFace("face_base_blink_closed_1200x900");
                    portrait.SetIdleTimeForReview(3.35f);
                    portrait.OnLateUpdate();
                    Require(Read("ParamEyeLOpen") > 0.85f && Read("ParamEyeROpen") > 0.85f, "Eyes did not reopen after blink");
                    portrait.SetIdleTimeForReview(null);
                    Log($"BLINK_OK eyeClosed={eyeLClosed:F3}/{eyeRClosed:F3} browDelta=0");

                    // Switch expression -> smile
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "smile", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.40;
                    break;
                }

                case 3:
                    Require(Read("ParamMouthForm") > 0.28f, "Smile expression did not apply MouthForm=" + Read("ParamMouthForm"));
                    CaptureRT(portrait.Target, "base_03_smile");
                    CaptureFace("face_base_smile_1200x900");
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "serious", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.40;
                    break;

                case 4:
                    Require(Read("ParamMouthForm") < -0.15f && Read("ParamBrowLY") < -0.15f, "Serious expression failed");
                    CaptureRT(portrait.Target, "base_04_serious");
                    CaptureFace("face_base_serious_1200x900");
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "excited", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.40;
                    break;

                case 5:
                    Require(Read("ParamBrowLY") > 0.20f && Read("ParamMouthForm") > 0.20f, "Response/Excited expression failed");
                    CaptureRT(portrait.Target, "base_05_response_excited");
                    CaptureFace("face_base_response_1200x900");
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "worried", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.40;
                    break;

                case 6:
                    Require(Read("ParamBrowLAngle") < -0.15f, "Worried expression failed");
                    CaptureFace("face_base_worried_1200x900");
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "normal", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.45;
                    break;

                case 7:
                    Require(Mathf.Abs(Read("ParamMouthForm")) < 0.02f && Mathf.Abs(Read("ParamBrowLY")) < 0.02f, "Did not settle back to normal");
                    // Test normal voice lip sync + mute/speaker gating
                    fixture = AudioClip.Create("Akari QA tone", 44100 * 2, 1, 44100, false);
                    var s = new float[fixture.samples];
                    for (int i = 0; i < s.Length; i++) s[i] = 0.25f * Mathf.Sin(2f * Mathf.PI * 240f * i / 44100f);
                    fixture.SetData(s, 0);
                    typeof(VNVoicePlayer).GetProperty("Speaker").GetSetMethod(true).Invoke(voice, new object[] { "浅川灯里" });
                    voice.PlaybackSource.clip = fixture;
                    voice.Replay();
                    voice.PlaybackSource.volume = 1f;
                    next = EditorApplication.timeSinceStartup + 0.30;
                    break;

                case 8:
                    Require(Read("ParamMouthOpenY") > 0.15f, "Voice lip sync did not open mouth");
                    voice.PlaybackSource.mute = true;
                    next = EditorApplication.timeSinceStartup + 0.08;
                    break;

                case 9:
                    Require(Read("ParamMouthOpenY") == 0f, "Mute did not close mouth");
                    voice.PlaybackSource.mute = false;
                    typeof(VNVoicePlayer).GetProperty("Speaker").GetSetMethod(true).Invoke(voice, new object[] { "老陈" });
                    next = EditorApplication.timeSinceStartup + 0.08;
                    break;

                case 10:
                    Require(Read("ParamMouthOpenY") == 0f, "Other speaker opened Akari mouth");
                    voice.Clear();

                    // Test off-switch PNG fallback
                    PlayerPrefs.DeleteKey(VNDengliPortrait.EnableKey);
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "normal", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.15;
                    break;

                case 11:
                    Require(sprites.GetComponentInChildren<VNDengliPortrait>() == null, "Off switch did not release VNDengliPortrait");
                    RequirePngAkari();
                    CaptureRT(presentation, "vn_base_png_fallback_2560x1440");
                    Log("BASE_PNG_FALLBACK_OK");

                    // ===== Phase B: A/B Candidate Speech-Shape Verification (Notion 425ab0e3) =====
                    PlayerPrefs.SetInt(VNDengliPortrait.EnableKey, 1);
                    PlayerPrefs.SetInt(VNDengliPortrait.AbCandidateKey, 1);
                    sprites.UpdateDisplay(new[] { new CharacterEntry { name = "浅川灯里", pos = "center" } }, "normal", "浅川灯里");
                    next = EditorApplication.timeSinceStartup + 0.25;
                    break;

                case 12:
                {
                    portrait = sprites.GetComponentInChildren<VNDengliPortrait>();
                    Require(portrait != null && portrait.IsUsingAbModel, "A/B candidate model dengli_ab did not load");
                    var speechShapeParam = portrait.GetParameter("ParamDengliSpeechShape");
                    Require(speechShapeParam != null && Mathf.Approximately(speechShapeParam.MinimumValue, -1f) && Mathf.Approximately(speechShapeParam.MaximumValue, 1f),
                        "ParamDengliSpeechShape missing or wrong range on dengli_ab");
                    var akariSlot = FindActiveAkariSlot();
                    Log($"AB_MOC drawables={portrait.Model.Drawables.Length} SpeechShape=[{speechShapeParam.MinimumValue},{speechShapeParam.MaximumValue}] slotLayout={akariSlot?.resolvedStyle.width:F1}x{akariSlot?.resolvedStyle.height:F1}");

                    // Bind shared WAV audio clip & check 0.14 / 0.145 / 0.15 transition gate directly
                    var wav = Resources.Load<AudioClip>("VNPortraits/DengliAB/speech_ab");
                    Require(wav != null, "Missing VNPortraits/DengliAB/speech_ab.wav");
                    typeof(VNVoicePlayer).GetProperty("Speaker").GetSetMethod(true).Invoke(voice, new object[] { "浅川灯里" });
                    voice.PlaybackSource.clip = wav;
                    voice.Replay();
                    voice.PlaybackSource.volume = 1f;
                    voice.Pause(true);

                    // Run Mode A and Mode B over key timestamps with identical ParamMouthForm = 0.14f
                    float[] keyTimes = { 0.00f, 0.42f, 0.78f, 1.25f, 1.95f, 2.06f, 2.40f, 3.20f };
                    string[] keyTags = { "t000_silence", "t042_spread_max", "t078_yi", "t125_comma_pause", "t195_bu_close", "t206_bu_round_max", "t240_round", "t320_end" };

                    for (int k = 0; k < keyTimes.Length; k++)
                    {
                        float t = keyTimes[k];
                        portrait.SetSpeechMotionOverride("VNPortraits/DengliAB/dengli_ab.A.motion3", 0.14f);
                        portrait.SetManualSpeechTime(t);
                        portrait.OnLateUpdate();
                        float openA = Read("ParamMouthOpenY"), shapeA = Read("ParamDengliSpeechShape");
                        var pngA = CaptureRT(portrait.Target, $"ab_A_{keyTags[k]}");
                        CaptureFace($"ab_face_A_{keyTags[k]}_1200x900");

                        portrait.SetSpeechMotionOverride("VNPortraits/DengliAB/dengli_ab.B.motion3", 0.14f);
                        portrait.SetManualSpeechTime(t);
                        portrait.OnLateUpdate();
                        float openB = Read("ParamMouthOpenY"), shapeB = Read("ParamDengliSpeechShape");
                        var pngB = CaptureRT(portrait.Target, $"ab_B_{keyTags[k]}");
                        CaptureFace($"ab_face_B_{keyTags[k]}_1200x900");

                        Require(Mathf.Abs(openA - openB) < 0.0005f, $"Open curve mismatch A vs B at t={t}: {openA} vs {openB}");
                        Require(Mathf.Abs(shapeA) < 0.0001f, $"Mode A SpeechShape non-zero at t={t}: {shapeA}");
                        if (k == 0 || k == 3 || k == keyTimes.Length - 1)
                            Require(openB < 0.001f, $"Expected closed pause at {keyTags[k]} got openB={openB}");
                        Log($"AB_SAMPLE {keyTags[k]} t={t:F2} open={openB:F4} shapeA={shapeA:F4} shapeB={shapeB:F4} pixelDiff={!pngA.SequenceEqual(pngB)}");
                    }

                    // Spot-check open thresholds 0.14, 0.145, 0.15 for legacy lip ghosting
                    portrait.ClearSpeechMotionOverride();
                    foreach (float gateOpen in new[] { 0.14f, 0.145f, 0.15f })
                    {
                        portrait.GetParameter("ParamMouthForm").Value = 0.14f;
                        portrait.GetParameter("ParamMouthOpenY").Value = gateOpen;
                        portrait.GetParameter("ParamDengliSpeechShape").Value = 0f;
                        portrait.Model.ForceUpdateNow();
                        string tag = $"gate_open_{gateOpen:F3}".Replace('.', '_');
                        CaptureRT(portrait.Target, tag);
                        CaptureFace("face_" + tag + "_1200x900");
                    }
                    CaptureRT(presentation, "vn_ab_b_2560x1440");

                    File.WriteAllLines(Path.Combine(OutputDir, "report.txt"), logLines);
                    Finish(null);
                    return;
                }
            }
            step++;
        }
        catch (Exception error)
        {
            Finish(error.ToString());
        }
    }

    private static void Finish(string error)
    {
        EditorApplication.update -= Update;
        SessionState.SetBool(Pending, false);
        if (priorEnable < 0) PlayerPrefs.DeleteKey(VNDengliPortrait.EnableKey);
        else PlayerPrefs.SetInt(VNDengliPortrait.EnableKey, priorEnable);
        if (priorAb < 0) PlayerPrefs.DeleteKey(VNDengliPortrait.AbCandidateKey);
        else PlayerPrefs.SetInt(VNDengliPortrait.AbCandidateKey, priorAb);

        if (fixture != null) UnityEngine.Object.Destroy(fixture);
        if (presentation != null)
        {
            presentation.Release();
            UnityEngine.Object.Destroy(presentation);
        }
        if (document != null && originalPanel != null) document.panelSettings = originalPanel;
        if (panel != null) UnityEngine.Object.Destroy(panel);

        if (error == null) Debug.Log("VN_DENGLI_PLAY_OK");
        else Debug.LogError("VN_DENGLI_PLAY_FAILED: " + error);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}

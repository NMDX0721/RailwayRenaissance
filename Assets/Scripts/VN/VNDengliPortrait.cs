using System;
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.Motion;
using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Framework.MouthMovement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 浅川灯里（akari / Dengli）Live2D 开发预览控制器：
/// 驱动 6.4s 待机呼吸与眨眼、4 套作者调校表情（映射 16 种 VN 情绪）、语音口型，以及 A/B 音素唇形测试曲线。
/// 仅在开发构建且显式开启 <see cref="EnableKey"/> 时生效；发布版与默认状态自动回退静态 PNG。
/// </summary>
public sealed class VNDengliPortrait : MonoBehaviour, ICubismUpdatable
{
    public const string EnableKey = "VNDengliLive2DPreview";
    public const string AbCandidateKey = "VNDengliLive2DAbCandidate";
    public const string BaseFolder = "VNPortraits/Dengli";
    public const string AbFolder = "VNPortraits/DengliAB";
    public const string PrefabResource = BaseFolder + "/dengli";
    public const string AbPrefabResource = AbFolder + "/dengli_ab";

    public static bool UseAbCandidate => Debug.isDebugBuild && PlayerPrefs.GetInt(AbCandidateKey) == 1;
    public static bool Enabled => Debug.isDebugBuild && PlayerPrefs.GetInt(EnableKey) == 1;

    public RenderTexture Target { get; private set; }
    public CubismModel Model => model;
    public bool IsUsingAbModel { get; private set; }
    public bool HasUpdateController { get; set; }
    public bool NeedsUpdateOnEditing => false;
    // 在 CubismPhysicsController (800) 之前写入头部与呼吸参数，使物理链自然带动呆毛/发丝/丝带。
    public int ExecutionOrder => CubismUpdateExecutionOrder.CubismPhysicsController - 1;

    [Serializable] private sealed class Exp3Json { public Exp3Param[] Parameters; }
    [Serializable] private sealed class Exp3Param { public string Id; public float Value; public string Blend; }
    [Serializable] private sealed class Motion3Json { public Motion3Meta Meta; public Motion3Curve[] Curves; }
    [Serializable] private sealed class Motion3Meta { public float Duration; public float Fps; public bool Loop; }
    [Serializable] private sealed class Motion3Curve { public string Target; public string Id; public float[] Segments; }

    private sealed class MotionClipData
    {
        public float Duration;
        public bool Loop;
        public readonly Dictionary<string, float[]> ParameterCurves = new();
    }

    private sealed class ExpPreset
    {
        public readonly Dictionary<string, float> Additive = new();
    }

    private readonly float[] samples = new float[256];
    private readonly Dictionary<string, CubismParameter> parameters = new();
    private readonly Dictionary<string, float> defaultValues = new();
    private readonly Dictionary<string, float> currentExpValues = new();
    private readonly Dictionary<string, float> targetExpValues = new();
    private readonly Dictionary<string, ExpPreset> expPresets = new();

    private CubismModel model;
    private Camera portraitCamera;
    private VNVoicePlayer voice;
    private MotionClipData idleClip;
    private MotionClipData speechOverrideClip;
    private float? speechOverrideTime;
    private float? idleOverrideTime;
    private float? fixedMouthFormOverride;

    private string expressionKey;
    private float idleTime;
    private float mouth;
    private float winkStarted = -1f;
    private float surprisePopUntil;
    private float worryPopUntil;

    private static readonly string[] ResettableExprIds =
    {
        "ParamBrowLY", "ParamBrowRY", "ParamBrowLAngle", "ParamBrowRAngle",
        "ParamBrowLForm", "ParamBrowRForm", "ParamMouthForm",
        "ParamEyeLSmile", "ParamEyeRSmile", "ParamEyeLForm", "ParamEyeRForm",
        "ParamEyeBallX", "ParamEyeBallY", "ParamCheek", "ParamGloom"
    };

    public static VNDengliPortrait TryCreate(Transform owner, VNVoicePlayer voice)
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset) return null;
        bool wantAb = UseAbCandidate;
        string folder = wantAb ? AbFolder : BaseFolder;
        string prefabPath = wantAb ? AbPrefabResource : PrefabResource;
        var prefab = Resources.Load<GameObject>(prefabPath);
        if (prefab == null && wantAb)
        {
            wantAb = false;
            folder = BaseFolder;
            prefab = Resources.Load<GameObject>(PrefabResource);
        }
        if (prefab == null) return null;

        VNDengliPortrait portrait = null;
        GameObject instance = null;
        try
        {
            instance = Instantiate(prefab, owner);
            instance.name = wantAb ? "VN Dengli AB Live2D" : "VN Dengli Live2D";
            // 与岁月的 (10000, 0, 0) 错开，防止同场多立绘相机互穿。
            instance.transform.position = new Vector3(12000f, 0f, 0f);

            foreach (var animator in instance.GetComponentsInChildren<Animator>()) animator.enabled = false;
            if (instance.TryGetComponent<CubismParameterStore>(out var parameterStore)) parameterStore.enabled = false;
            if (instance.TryGetComponent<CubismFadeController>(out var fadeCtrl)) fadeCtrl.enabled = false;
            if (instance.TryGetComponent<CubismExpressionController>(out var expCtrl)) expCtrl.enabled = false;
            if (instance.TryGetComponent<CubismEyeBlinkController>(out var blinkCtrl)) blinkCtrl.enabled = false;
            if (instance.TryGetComponent<CubismMouthController>(out var mouthCtrl)) mouthCtrl.enabled = false;

            portrait = instance.AddComponent<VNDengliPortrait>();
            portrait.IsUsingAbModel = wantAb;
            portrait.Initialize(voice, folder, wantAb);
            return portrait;
        }
        catch (Exception error)
        {
            Debug.LogWarning("[VN Live2D] Dengli fell back to PNG: " + error.Message);
            if (portrait != null) portrait.Release();
            else if (instance != null) Destroy(instance);
            return null;
        }
    }

    private void Initialize(VNVoicePlayer speaker, string folder, bool isAb)
    {
        model = GetComponent<CubismModel>();
        if (model == null || model.Parameters == null) throw new InvalidOperationException("Invalid Cubism prefab.");
        foreach (var p in model.Parameters)
        {
            parameters[p.Id] = p;
            defaultValues[p.Id] = p.DefaultValue;
        }
        foreach (var id in ResettableExprIds)
        {
            currentExpValues[id] = 0f;
            targetExpValues[id] = 0f;
        }
        foreach (var id in new[] { "ParamEyeLOpen", "ParamEyeROpen", "ParamMouthOpenY" })
            if (!parameters.ContainsKey(id)) throw new InvalidOperationException("Missing parameter " + id);

        voice = speaker;
        string idlePath = isAb ? folder + "/dengli_ab.idle.motion3" : folder + "/dengli.idle.motion3";
        idleClip = LoadMotion(idlePath);
        LoadExpressions(folder);

        var cameraObject = new GameObject("VN Dengli Camera");
        cameraObject.transform.SetParent(transform, false);
        var marker = cameraObject.AddComponent<VNDengliPortraitCamera>();
        portraitCamera = cameraObject.AddComponent<Camera>();
        portraitCamera.enabled = false;
        portraitCamera.cullingMask = 0;
        portraitCamera.clearFlags = CameraClearFlags.SolidColor;
        portraitCamera.backgroundColor = Color.clear;
        portraitCamera.allowHDR = false;
        portraitCamera.allowMSAA = false;
        portraitCamera.orthographic = true;
        portraitCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        var bounds = new Bounds();
        bool hasVertex = false;
        foreach (var drawable in model.Drawables)
        {
            foreach (var vertex in drawable.VertexPositions)
            {
                var position = drawable.transform.TransformPoint(vertex);
                if (hasVertex) bounds.Encapsulate(position);
                else
                {
                    bounds = new Bounds(position, Vector3.zero);
                    hasVertex = true;
                }
            }
        }
        if (bounds.size.y <= 0f) throw new InvalidOperationException("Empty Cubism drawables.");
        portraitCamera.transform.position = new Vector3(bounds.center.x, bounds.center.y, bounds.center.z - 10f);
        portraitCamera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x * 1.5f) * 1.07f;
        Target = new RenderTexture(720, 1080, 24, RenderTextureFormat.ARGB32) { name = "VN Dengli portrait" };
        if (!Target.Create()) throw new InvalidOperationException("Could not allocate the portrait render texture.");
        portraitCamera.targetTexture = Target;

        var controller = GetComponent<CubismUpdateController>();
        if (controller != null)
        {
            HasUpdateController = true;
            controller.Refresh();
        }
        portraitCamera.Render();
        if (!marker.HasRenderPass) throw new InvalidOperationException("Cubism URP render feature is missing.");
        portraitCamera.enabled = true;
    }

    private void LoadExpressions(string folder)
    {
        foreach (var name in new[] { "neutral", "warm", "focus", "response" })
        {
            var preset = new ExpPreset();
            var asset = Resources.Load<TextAsset>($"{folder}/dengli.{name}.exp3")
                     ?? Resources.Load<TextAsset>($"{BaseFolder}/dengli.{name}.exp3");
            if (asset != null)
            {
                var data = JsonUtility.FromJson<Exp3Json>(asset.text);
                if (data?.Parameters != null)
                    foreach (var p in data.Parameters)
                        if (!string.IsNullOrEmpty(p.Id)) preset.Additive[p.Id] = p.Value;
            }
            expPresets[name] = preset;
        }
    }

    private static MotionClipData LoadMotion(string resourcePath)
    {
        var asset = Resources.Load<TextAsset>(resourcePath);
        if (asset == null) return null;
        var parsed = JsonUtility.FromJson<Motion3Json>(asset.text);
        if (parsed?.Meta == null || parsed.Curves == null) return null;
        var clip = new MotionClipData
        {
            Duration = Mathf.Max(0.001f, parsed.Meta.Duration),
            Loop = parsed.Meta.Loop
        };
        foreach (var c in parsed.Curves)
            if (c != null && c.Target == "Parameter" && !string.IsNullOrEmpty(c.Id) && c.Segments != null && c.Segments.Length >= 2)
                clip.ParameterCurves[c.Id] = c.Segments;
        return clip;
    }

    public void SetExpression(string key)
    {
        string normalized = string.IsNullOrEmpty(key) ? "normal" : key;
        if (normalized == expressionKey) return;
        bool firstExpression = expressionKey == null;
        expressionKey = normalized;

        foreach (var id in ResettableExprIds) targetExpValues[id] = 0f;

        string presetName = normalized switch
        {
            "smile" or "happy" or "gentle" or "wink" or "smug" => "warm",
            "excited" or "proud" or "curious" or "surprise" or "shocked" => "response",
            "serious" or "worried" or "sad" or "angry" => "focus",
            _ => "neutral"
        };
        if (expPresets.TryGetValue(presetName, out var preset))
            foreach (var kv in preset.Additive)
                targetExpValues[kv.Key] = kv.Value;

        switch (normalized)
        {
            case "excited":
            case "proud":
                targetExpValues["ParamEyeLSmile"] += 0.10f;
                targetExpValues["ParamEyeRSmile"] += 0.10f;
                targetExpValues["ParamMouthForm"] += 0.14f;
                targetExpValues["ParamCheek"] += 0.25f;
                break;
            case "curious":
                targetExpValues["ParamEyeBallX"] += 0.14f;
                targetExpValues["ParamBrowRY"] -= 0.08f;
                break;
            case "worried":
                targetExpValues["ParamBrowLY"] = 0.22f;
                targetExpValues["ParamBrowRY"] = 0.20f;
                targetExpValues["ParamBrowLAngle"] = -0.22f;
                targetExpValues["ParamBrowRAngle"] = -0.22f;
                targetExpValues["ParamMouthForm"] = -0.35f;
                worryPopUntil = Time.unscaledTime + 0.45f;
                break;
            case "sad":
                targetExpValues["ParamBrowLY"] = 0.10f;
                targetExpValues["ParamBrowRY"] = 0.10f;
                targetExpValues["ParamBrowLAngle"] = -0.25f;
                targetExpValues["ParamBrowRAngle"] = -0.25f;
                targetExpValues["ParamMouthForm"] = -0.40f;
                targetExpValues["ParamGloom"] = 0.35f;
                break;
            case "angry":
                targetExpValues["ParamBrowLY"] = -0.35f;
                targetExpValues["ParamBrowRY"] = -0.35f;
                targetExpValues["ParamBrowLAngle"] = -0.30f;
                targetExpValues["ParamBrowRAngle"] = -0.30f;
                targetExpValues["ParamMouthForm"] = -0.45f;
                break;
            case "surprise":
            case "shocked":
                targetExpValues["ParamBrowLY"] = 0.48f;
                targetExpValues["ParamBrowRY"] = 0.46f;
                targetExpValues["ParamMouthForm"] = 0.05f;
                surprisePopUntil = Time.unscaledTime + 0.45f;
                break;
            case "smug":
                targetExpValues["ParamEyeBallX"] = -0.15f;
                targetExpValues["ParamBrowLAngle"] = 0.12f;
                break;
            case "bored":
                targetExpValues["ParamBrowLY"] = -0.08f;
                targetExpValues["ParamBrowRY"] = -0.08f;
                break;
            case "wink":
                winkStarted = Time.unscaledTime;
                break;
        }

        if (normalized != "wink") winkStarted = -1f;
        if (firstExpression)
        {
            foreach (var id in ResettableExprIds) currentExpValues[id] = targetExpValues[id];
            ApplyCurrentParameters(Time.unscaledDeltaTime);
        }
    }

    public void SetSpeechMotionOverride(string motionResourcePath, float? fixedMouthForm = null)
    {
        speechOverrideClip = string.IsNullOrEmpty(motionResourcePath) ? null : LoadMotion(motionResourcePath);
        fixedMouthFormOverride = fixedMouthForm;
    }

    public void SetManualSpeechTime(float? seconds) => speechOverrideTime = seconds;

    public void SetIdleTimeForReview(float? seconds)
    {
        idleOverrideTime = seconds;
        if (seconds.HasValue) idleTime = seconds.Value;
    }

    public void ClearSpeechMotionOverride()
    {
        speechOverrideClip = null;
        speechOverrideTime = null;
        fixedMouthFormOverride = null;
    }

    public CubismParameter GetParameter(string id) => parameters.TryGetValue(id, out var p) ? p : null;

    private void LateUpdate()
    {
        if (!HasUpdateController) OnLateUpdate();
    }

    public void OnLateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        if (!idleOverrideTime.HasValue) idleTime += Mathf.Min(dt, 0.1f);
        ApplyCurrentParameters(dt);
        if (!HasUpdateController) model.ForceUpdateNow();
    }

    private void ApplyCurrentParameters(float dt)
    {
        float blend = dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f;
        foreach (var id in ResettableExprIds)
            currentExpValues[id] = Mathf.Lerp(currentExpValues[id], targetExpValues[id], blend);

        // 1. 写入 6.4s 待机呼吸、头身微晃与眨眼曲线（不含眉毛，确保眨眼不牵动眉毛）。
        float tIdle = idleOverrideTime ?? idleTime;
        float sampleT = idleClip != null ? (tIdle % idleClip.Duration) : 0f;
        SetBaseOrMotion("ParamBreath", sampleT);
        SetBaseOrMotion("ParamAngleX", sampleT);
        SetBaseOrMotion("ParamAngleY", sampleT);
        SetBaseOrMotion("ParamAngleZ", sampleT);
        SetBaseOrMotion("ParamBodyAngleZ", sampleT);

        float eyeL = EvaluateIdleOrDefault("ParamEyeLOpen", sampleT);
        float eyeR = EvaluateIdleOrDefault("ParamEyeROpen", sampleT);

        // 情绪轻微调整眼开度，仅在未处于眨眼低谷时按乘数缩放，不改变眨眼零点。
        float eyeBias = expressionKey switch
        {
            "surprise" or "shocked" => 1f,
            "worried" when Time.unscaledTime < worryPopUntil => 1f,
            "bored" => 0.85f,
            _ => 1f
        };
        float wink = 1f;
        if (winkStarted >= 0f)
        {
            float elapsed = Time.unscaledTime - winkStarted;
            if (elapsed >= 0.52f) winkStarted = -1f;
            else wink = 1f - Mathf.Min(Mathf.Clamp01(elapsed / 0.09f), Mathf.Clamp01((0.52f - elapsed) / 0.17f));
        }
        Set("ParamEyeLOpen", eyeL * eyeBias * wink);
        Set("ParamEyeROpen", eyeR * eyeBias);

        // 2. 写入叠加表情参数
        foreach (var id in ResettableExprIds)
        {
            float baseVal = defaultValues.TryGetValue(id, out var dv) ? dv : 0f;
            Set(id, baseVal + currentExpValues[id]);
        }

        // 3. 写入口型：若启用 A/B 测试曲线则按音轨时钟精确写 ParamMouthOpenY + ParamDengliSpeechShape；否则按 RMS 语音门控。
        if (speechOverrideClip != null)
        {
            float tSpeech = speechOverrideTime ?? ((voice != null && voice.IsPlaying && voice.PlaybackSource != null)
                ? voice.PlaybackSource.time
                : 0f);
            float openVal = EvaluateClip(speechOverrideClip, "ParamMouthOpenY", tSpeech, 0f);
            float shapeVal = EvaluateClip(speechOverrideClip, "ParamDengliSpeechShape", tSpeech, 0f);
            Set("ParamMouthOpenY", openVal);
            Set("ParamDengliSpeechShape", shapeVal);
            if (fixedMouthFormOverride.HasValue) Set("ParamMouthForm", fixedMouthFormOverride.Value);
        }
        else
        {
            bool speaking = voice != null && voice.IsAudible && IsAkariSpeaker(voice.Speaker);
            if (speaking)
            {
                voice.PlaybackSource.GetOutputData(samples, 0);
                float energy = 0f;
                foreach (float sample in samples) energy += sample * sample;
                float strength = Mathf.Clamp01((Mathf.Sqrt(energy / samples.Length) - 0.012f) * 7f);
                mouth = Mathf.Lerp(mouth, strength, dt > 0f ? 1f - Mathf.Exp(-26f * dt) : 1f);
            }
            else mouth = 0f;
            Set("ParamMouthOpenY", mouth);
            Set("ParamDengliSpeechShape", 0f);
        }
    }

    private static bool IsAkariSpeaker(string speaker) =>
        speaker == "浅川灯里" || speaker == "灯里" || speaker == "akari" || speaker == "Asakawa Akari";

    private void SetBaseOrMotion(string id, float time) => Set(id, EvaluateIdleOrDefault(id, time));

    private float EvaluateIdleOrDefault(string id, float time)
    {
        float def = defaultValues.TryGetValue(id, out var v) ? v : 0f;
        return idleClip != null ? EvaluateClip(idleClip, id, time, def) : def;
    }

    private static float EvaluateClip(MotionClipData clip, string id, float time, float fallback)
    {
        if (clip == null || !clip.ParameterCurves.TryGetValue(id, out var segs) || segs.Length < 2) return fallback;
        float t = clip.Loop ? Mathf.Repeat(time, clip.Duration) : Mathf.Clamp(time, 0f, clip.Duration);
        float t0 = segs[0], v0 = segs[1];
        if (t <= t0) return v0;
        int i = 2;
        while (i < segs.Length)
        {
            int segType = Mathf.RoundToInt(segs[i]);
            if (segType == 1 && i + 6 < segs.Length)
            {
                float ct1 = segs[i + 1], cv1 = segs[i + 2];
                float ct2 = segs[i + 3], cv2 = segs[i + 4];
                float t1 = segs[i + 5], v1 = segs[i + 6];
                if (t <= t1 || i + 7 >= segs.Length)
                {
                    float u = t1 > t0 ? Mathf.Clamp01((t - t0) / (t1 - t0)) : 1f;
                    float omt = 1f - u;
                    return omt * omt * omt * v0 + 3f * omt * omt * u * cv1 + 3f * omt * u * u * cv2 + u * u * u * v1;
                }
                t0 = t1; v0 = v1; i += 7;
            }
            else if (i + 2 < segs.Length)
            {
                float t1 = segs[i + 1], v1 = segs[i + 2];
                if (t <= t1 || i + 3 >= segs.Length)
                {
                    if (segType == 2) return v0;
                    if (segType == 3) return v1;
                    float u = t1 > t0 ? Mathf.Clamp01((t - t0) / (t1 - t0)) : 1f;
                    return Mathf.Lerp(v0, v1, u);
                }
                t0 = t1; v0 = v1; i += 3;
            }
            else break;
        }
        return v0;
    }

    private void Set(string id, float value)
    {
        if (parameters.TryGetValue(id, out var p))
            p.Value = Mathf.Clamp(value, p.MinimumValue, p.MaximumValue);
    }

    public void Release()
    {
        gameObject.SetActive(false);
        ReleaseTarget();
        Destroy(gameObject);
    }

    private void OnDestroy() => ReleaseTarget();

    private void ReleaseTarget()
    {
        if (portraitCamera != null) portraitCamera.targetTexture = null;
        if (Target == null) return;
        Target.Release();
        Destroy(Target);
        Target = null;
    }
}

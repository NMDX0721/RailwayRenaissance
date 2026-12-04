using System;
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class VNSuiyuePortrait : MonoBehaviour, ICubismUpdatable
{
    public const string EnableKey = "VNSuiyueLive2DPreview";
    public const string PrefabResource = "VNPortraits/Suiyue/suiyue";
    public static bool Enabled => Debug.isDebugBuild && PlayerPrefs.GetInt(EnableKey) == 1;
    public RenderTexture Target { get; private set; }
    public bool HasUpdateController { get; set; }
    public bool NeedsUpdateOnEditing => false;
    public int ExecutionOrder => CubismUpdateExecutionOrder.CubismRenderController - 1;

    private readonly float[] samples = new float[256];
    private readonly Dictionary<string, CubismParameter> parameters = new();
    private CubismModel model;
    private Camera portraitCamera;
    private VNVoicePlayer voice;
    private Vector4 expression, desiredExpression;
    private string expressionKey;
    private float nextBlink;
    private float blinkStarted = -1;
    private float mouth;
    private float excitedUntil;
    private float worryReactionUntil;
    private float seriousBrow;
    private float headPose;
    private float startledEyes;
    private float headLift;
    private float winkStarted = -1f;
    private Vector2 restingEyes = new(.94f, .95f);
    private int mouthSilhouette;

    public static VNSuiyuePortrait TryCreate(Transform owner, VNVoicePlayer voice)
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset) return null;
        var prefab = Resources.Load<GameObject>(PrefabResource);
        if (prefab == null) return null;
        VNSuiyuePortrait portrait = null;
        GameObject instance = null;
        try
        {
            instance = Instantiate(prefab, owner);
            instance.name = "VN Suiyue Live2D";
            instance.transform.position = new Vector3(10000f, 0f, 0f);
            foreach (var animator in instance.GetComponentsInChildren<Animator>()) animator.enabled = false;
            if (instance.TryGetComponent<CubismParameterStore>(out var parameterStore))
                parameterStore.enabled = false;
            portrait = instance.AddComponent<VNSuiyuePortrait>();
            portrait.Initialize(voice);
            return portrait;
        }
        catch (Exception error)
        {
            Debug.LogWarning("[VN Live2D] Suiyue fell back to PNG: " + error.Message);
            if (portrait != null) portrait.Release();
            else if (instance != null) Destroy(instance);
            return null;
        }
    }

    private void Initialize(VNVoicePlayer speaker)
    {
        model = GetComponent<CubismModel>();
        if (model == null || model.Parameters == null) throw new InvalidOperationException("Invalid Cubism prefab.");
        foreach (var p in model.Parameters) parameters.Add(p.Id, p);
        foreach (var id in new[] { "ParamEyeLOpen", "ParamEyeROpen", "ParamMouthOpenY" })
            if (!parameters.ContainsKey(id)) throw new InvalidOperationException("Missing parameter " + id);
        voice = speaker;
        nextBlink = Time.unscaledTime + 2.7f;
        var cameraObject = new GameObject("VN Suiyue Camera");
        cameraObject.transform.SetParent(transform, false);
        var marker = cameraObject.AddComponent<VNSuiyuePortraitCamera>();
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
        Target = new RenderTexture(720, 1080, 24, RenderTextureFormat.ARGB32) { name = "VN Suiyue portrait" };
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

    public void SetExpression(string key)
    {
        if (key == expressionKey) return;
        bool firstExpression = expressionKey == null;
        expressionKey = key;
        // Left brow, right brow, mouth shape, and horizontal gaze.
        desiredExpression = key switch
        {
            "smile" or "happy" or "excited" or "wink" => new Vector4(.32f, .30f, .48f, 0f),
            "gentle" => new Vector4(-.16f, -.18f, .22f, -.06f),
            "serious" => new Vector4(-.45f, -.41f, -.48f, 0f),
            "worried" => new Vector4(.52f, .44f, -.57f, -.02f),
            "curious" => new Vector4(.56f, .08f, .06f, .13f),
            "smug" => new Vector4(.41f, -.10f, .72f, -.23f),
            "surprise" => new Vector4(.24f, .21f, .05f, 0f),
            _ => new Vector4(0f, 0f, 0f, -.04f)
        };
        mouthSilhouette = key switch
        {
            "smile" or "happy" or "excited" or "wink" => 1,
            "gentle" => 2,
            "serious" => 3,
            "worried" => 4,
            "curious" => 5,
            "smug" => 6,
            "surprise" => 7,
            _ => 0
        };
        excitedUntil = key == "excited" ? Time.unscaledTime + .38f : 0f;
        worryReactionUntil = key == "worried" ? Time.unscaledTime + .52f : 0f;
        winkStarted = key == "wink" ? Time.unscaledTime : -1f;
        if (firstExpression)
        {
            expression = desiredExpression;
            ApplyExpression(0f);
        }
    }

    private void LateUpdate()
    {
        if (!HasUpdateController) OnLateUpdate();
    }

    public void OnLateUpdate()
    {
        float now = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        float blend = 1f - Mathf.Exp(-16f * dt);
        expression = Vector4.Lerp(expression, desiredExpression, blend);
        seriousBrow = Mathf.Lerp(seriousBrow, expressionKey == "serious" ? 1f : 0f, blend);
        float headGoal = expressionKey switch
        {
            "worried" => -1f,
            "smug" => 1f,
            "curious" => .38f,
            "serious" => -.40f,
            "surprise" => -.30f,
            _ => 0f
        };
        headPose = Mathf.Lerp(headPose, headGoal, 1f - Mathf.Exp(-11f * dt));
        Vector2 eyeGoal = expressionKey switch
        {
            "worried" => new Vector2(.99f, 1f),
            "surprise" => Vector2.one,
            "smile" or "happy" or "excited" or "wink" => new Vector2(.89f, .87f),
            "gentle" => new Vector2(.92f, .90f),
            "serious" => new Vector2(.84f, .87f),
            "curious" => new Vector2(.99f, .88f),
            "smug" => new Vector2(.77f, .85f),
            _ => new Vector2(.94f, .95f)
        };
        restingEyes = Vector2.Lerp(restingEyes, eyeGoal, blend);
        float lift = Mathf.Clamp01((excitedUntil - now) / .38f) * .5f;
        ApplyExpression(lift);
        if (now >= nextBlink && blinkStarted < 0f) blinkStarted = now;
        float eye = 1f;
        if (blinkStarted >= 0f)
        {
            float elapsed = now - blinkStarted;
            if (elapsed >= .19f)
            {
                blinkStarted = -1f;
                nextBlink = now + UnityEngine.Random.Range(2.8f, 5.0f);
            }
            else eye = elapsed < .08f ? 1f - elapsed / .08f : Mathf.Clamp01((elapsed - .095f) / .095f);
        }
        float wink = 1f;
        if (winkStarted >= 0f)
        {
            float elapsed = now - winkStarted;
            if (elapsed >= .52f) winkStarted = -1f;
            else wink = 1f - Mathf.Min(Mathf.Clamp01(elapsed / .09f), Mathf.Clamp01((.52f - elapsed) / .17f));
        }
        Set("ParamEyeLOpen", eye * restingEyes.x * wink);
        Set("ParamEyeROpen", eye * restingEyes.y);
        bool speaking = voice != null && voice.IsAudible && (voice.Speaker == "岁月" || voice.Speaker == "suiyue");
        bool worryReaction = !speaking && now < worryReactionUntil;
        Set("ParamWorryReaction", worryReaction ? 1f : 0f);
        float startledTarget = expressionKey == "surprise" ? 1f : worryReaction ? .65f : 0f;
        startledEyes = Mathf.Lerp(startledEyes, startledTarget, blend);
        Set("ParamJourneyStartledEyes", startledEyes);
        float liftTarget = expressionKey == "surprise" ? 1f : worryReaction ? .46f : 0f;
        headLift = Mathf.Lerp(headLift, liftTarget, blend);
        Set("ParamJourneyHeadLift", headLift);
        Set("ParamEyeBallY", .10f * headLift);
        if (speaking)
        {
            voice.PlaybackSource.GetOutputData(samples, 0);
            float energy = 0f;
            foreach (float sample in samples) energy += sample * sample;
            float strength = Mathf.Clamp01((Mathf.Sqrt(energy / samples.Length) - .012f) * 7f);
            mouth = Mathf.Lerp(mouth, strength, 1f - Mathf.Exp(-26f * dt));
        }
        else mouth = 0f;
        Set("ParamMouthOpenY", mouth);
        // Complete before the portrait camera needs this frame's eye and mouth drawables.
        model.ForceUpdateNow();
    }

    private void ApplyExpression(float browLift)
    {
        Set("ParamBrowLY", expression.x + browLift);
        Set("ParamBrowRY", expression.y + browLift);
        Set("ParamMouthForm", expression.z);
        Set("ParamEyeBallX", expression.w);
        Set("ParamExpressionMouth", mouthSilhouette);
        Set("ParamSeriousBrow", seriousBrow);
        Set("ParamJourneyHeadPose", headPose);
        Set("ParamJourneySurprise", expressionKey == "surprise" ? 1f : 0f);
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

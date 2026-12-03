using System;
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.MouthMovement;
using UnityEngine;

// Project-owned adapter. Cubism vendor code remains unchanged.
public sealed class VNLive2DModelBridge : MonoBehaviour, ICubismUpdatable
{
    public string CharacterId;
    public AudioSource VoiceSource;
    public bool SpeechEnabled;
    public bool IdleMotion = true;
    public float MouthGain = 7;
    public float MouthOpening { get; private set; }
    public int AudioSamplesRead { get; private set; }
    public bool HasUpdateController { get; set; }
    public bool NeedsUpdateOnEditing => false;
    public int ExecutionOrder => CubismUpdateExecutionOrder.CubismMouthController - 1;

    private readonly float[] samples = new float[256];
    private readonly Dictionary<string, CubismParameter> parameters = new Dictionary<string, CubismParameter>();
    private readonly Dictionary<string, int> expressions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private Animator animator;
    private CubismMouthController mouth;
    private CubismExpressionController expression;
    private CubismExpressionList sourceExpressions, ownedExpressions;
    private CubismExpressionData ownedNormal;

    public void Initialize()
    {
        parameters.Clear(); expressions.Clear();
        animator = GetComponent<Animator>();
        var model = GetComponent<CubismModel>();
        if (model == null) throw new InvalidOperationException("A real CubismModel is required");
        foreach (var parameter in model.Parameters) parameters[parameter.Id] = parameter;
        mouth = GetComponent<CubismMouthController>();
        if (mouth == null) mouth = gameObject.AddComponent<CubismMouthController>();
        if (parameters.TryGetValue("ParamMouthOpenY", out var target) && target.GetComponent<CubismMouthParameter>() == null)
            target.gameObject.AddComponent<CubismMouthParameter>();
        mouth.BlendMode = CubismParameterBlendMode.Override;
        mouth.Refresh();
        expression = GetComponent<CubismExpressionController>();
        var objects = expression != null ? expression.ExpressionsList?.CubismExpressionObjects : null;
        if (objects != null)
            for (int i = 0; i < objects.Length; i++)
                if (objects[i] != null)
                {
                    string name = objects[i].name;
                    expressions[name] = i;
                    if (name.EndsWith(".exp3", StringComparison.OrdinalIgnoreCase))
                        expressions[name.Substring(0, name.Length - 5)] = i;
                }
        if (expression != null && objects != null && !expressions.ContainsKey("normal"))
        {
            // Some official samples have no neutral exp3. Supply an explicit
            // default expression rather than relying on index -1 to clear it.
            // Clone per instance; never mutate the shared model asset.
            sourceExpressions = expression.ExpressionsList;
            ownedExpressions = Instantiate(sourceExpressions);
            ownedNormal = ScriptableObject.CreateInstance<CubismExpressionData>();
            ownedNormal.name = "normal"; ownedNormal.Type = "Live2D Expression";
            ownedNormal.FadeInTime = .25f; ownedNormal.FadeOutTime = .25f;
            var values = new List<CubismExpressionData.SerializableExpressionParameter>();
            var ids = new HashSet<string>();
            foreach (var data in objects)
                if (data != null && data.Parameters != null)
                    foreach (var item in data.Parameters)
                        if (ids.Add(item.Id) && parameters.TryGetValue(item.Id, out var p))
                            values.Add(new CubismExpressionData.SerializableExpressionParameter
                            {Id=item.Id, Value=p.DefaultValue, Blend=CubismParameterBlendMode.Override});
            ownedNormal.Parameters = values.ToArray();
            var list = new CubismExpressionData[objects.Length + 1];
            Array.Copy(objects, list, objects.Length); list[objects.Length] = ownedNormal;
            ownedExpressions.CubismExpressionObjects = list;
            expression.ExpressionsList = ownedExpressions; expressions["normal"] = objects.Length;
        }
        var baseline = GetComponent<VNLive2DBasePose>();
        if (baseline == null) baseline = gameObject.AddComponent<VNLive2DBasePose>();
        baseline.Initialize(model, animator);
        var updates = GetComponent<CubismUpdateController>();
        HasUpdateController = updates != null;
        if (updates != null) updates.Refresh();
        CloseMouth();
    }

    private void Start() => Initialize();
    private void LateUpdate() { if (!HasUpdateController) OnLateUpdate(); }

    public bool SetExpression(string name)
    {
        if (expression == null) return false;
        if (string.IsNullOrEmpty(name)) name = "normal";
        if (!expressions.TryGetValue(name, out int index)) return false;
        expression.CurrentExpressionIndex = index;
        return true;
    }

    public bool HasParameter(string id) => parameters.ContainsKey(id);
    public float ReadParameter(string id) => parameters.TryGetValue(id, out var p) ? p.Value : float.NaN;
    public bool SetParameter(string id, float value)
    {
        if (!parameters.TryGetValue(id, out var p)) return false;
        p.Value = Mathf.Clamp(value, p.MinimumValue, p.MaximumValue);
        return true;
    }

    public void OnLateUpdate()
    {
        if (!Application.isPlaying) return;
        if (IdleMotion)
        {
            SetParameter("ParamAngleX", Mathf.Sin(Time.unscaledTime * .6f) * 2);
            SetParameter("ParamBreath", .5f + .5f * Mathf.Sin(Time.unscaledTime * 1.3f));
        }
        bool audible = SpeechEnabled && VoiceSource != null && VoiceSource.clip != null &&
            VoiceSource.isPlaying && !VoiceSource.mute && VoiceSource.volume > .0001f &&
            !AudioListener.pause && AudioListener.volume > .0001f;
        if (!audible) { CloseMouth(); return; }
        VoiceSource.GetOutputData(samples, 0);
        AudioSamplesRead++;
        float energy = 0;
        for (int i = 0; i < samples.Length; i++) energy += samples[i] * samples[i];
        float target = Mathf.Clamp01(Mathf.Sqrt(energy / samples.Length) * MouthGain);
        MouthOpening = Mathf.Lerp(MouthOpening, target, 1 - Mathf.Exp(-24 * Time.unscaledDeltaTime));
        if (mouth != null) mouth.MouthOpening = MouthOpening;
    }

    public void CloseMouth()
    {
        MouthOpening = 0;
        if (mouth != null) mouth.MouthOpening = 0;
        SetParameter("ParamMouthOpenY", 0);
    }

    private void OnDisable() => CloseMouth();
    private void OnDestroy()
    {
        if (expression != null && ownedExpressions != null) expression.ExpressionsList = sourceExpressions;
        if (ownedExpressions != null) Destroy(ownedExpressions);
        if (ownedNormal != null) Destroy(ownedNormal);
    }
}

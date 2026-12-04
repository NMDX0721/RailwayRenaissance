using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using UnityEngine;

// Only used when no Animator supplies the baseline. Runs after Fade restores
// its cache but before ParameterStore saves and Expression/Blink are applied.
public sealed class VNLive2DBasePose : MonoBehaviour, ICubismUpdatable
{
    private CubismModel model;
    private Animator animator;
    public bool HasUpdateController { get; set; }
    public bool NeedsUpdateOnEditing => false;
    public int ExecutionOrder => CubismUpdateExecutionOrder.CubismParameterStoreSaveParameters - 1;
    public void Initialize(CubismModel value, Animator animation)
    {
        model = value;
        animator = animation;
        HasUpdateController = GetComponent<CubismUpdateController>() != null;
    }
    public void OnLateUpdate()
    {
        if (!Application.isPlaying || model == null || (animator != null && animator.isActiveAndEnabled)) return;
        foreach (var parameter in model.Parameters) parameter.Value = parameter.DefaultValue;
    }
    private void LateUpdate() { if (!HasUpdateController) OnLateUpdate(); }
}

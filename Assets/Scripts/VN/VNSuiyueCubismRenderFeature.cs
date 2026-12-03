using Live2D.Cubism.Rendering.URP;
using UnityEngine.Rendering.Universal;

public sealed class VNSuiyueCubismRenderFeature : CubismRenderPassFeature
{
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.camera.TryGetComponent<IVNPortraitCamera>(out var portrait))
        {
            portrait.HasRenderPass = true;
            // R6.1's batched path retained the first portrait mesh after expression changes.
            EnableBatching = false;
            base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}

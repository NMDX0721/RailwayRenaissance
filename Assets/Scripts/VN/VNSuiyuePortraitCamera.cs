using UnityEngine;

public interface IVNPortraitCamera
{
    bool HasRenderPass { get; set; }
}

public sealed class VNSuiyuePortraitCamera : MonoBehaviour, IVNPortraitCamera
{
    public bool HasRenderPass { get; set; }
}

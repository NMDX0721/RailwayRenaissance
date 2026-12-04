using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.VN.Mavatar
{
    /// <summary>
    /// Unified runtime portrait driver interface shared by `.mavatar` layered/mesh avatars
    /// and future Live2D Cubism upgrades.
    /// </summary>
    public interface IAvatarPortraitDriver : IDisposable
    {
        VisualElement RootView { get; }
        void SetExpression(string expressionKey);
        void SetVoiceAmplitude(float amplitude01);
        void SetOverlay(string overlayName, bool active);
        void ClearOverlays();
        void SetGaze(Vector2 normalizedGaze);
    }
}

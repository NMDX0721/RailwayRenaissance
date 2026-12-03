using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>VN 模块 UI Toolkit 共享样式与防穿透交互辅助。</summary>
internal static class VNUIHelpers
{
    public static void SetBorder(VisualElement element, float width, Color color)
    {
        element.style.borderTopWidth = width;
        element.style.borderRightWidth = width;
        element.style.borderBottomWidth = width;
        element.style.borderLeftWidth = width;
        SetBorderColor(element, color);
    }

    public static void SetBorderColor(VisualElement element, Color color)
    {
        element.style.borderTopColor = color;
        element.style.borderRightColor = color;
        element.style.borderBottomColor = color;
        element.style.borderLeftColor = color;
    }

    public static void SetRadius(VisualElement element, float radius)
    {
        element.style.borderTopLeftRadius = radius;
        element.style.borderTopRightRadius = radius;
        element.style.borderBottomLeftRadius = radius;
        element.style.borderBottomRightRadius = radius;
    }

    public static void BlockAdvanceOnPointerAndClick(VisualElement element, Action onBlocked = null)
    {
        element.RegisterCallback<PointerDownEvent>(e =>
        {
            e.StopImmediatePropagation();
            onBlocked?.Invoke();
        });
        element.RegisterCallback<ClickEvent>(e =>
        {
            e.StopImmediatePropagation();
            onBlocked?.Invoke();
        });
    }
}

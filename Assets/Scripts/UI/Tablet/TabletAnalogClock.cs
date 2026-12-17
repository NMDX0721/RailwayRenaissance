using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet
{
    /// <summary>
    /// 桌面模拟时钟小组件：静态刻度与每秒更新的指针分别绘制。
    /// 数字 12/3/6/9 等由外层标签负责（字体渲染比矢量路径清晰）。
    /// </summary>
    public sealed class TabletAnalogClock : VisualElement
    {
        private static readonly Color Tick = new Color(0.30f, 0.30f, 0.34f, 0.75f);
        private static readonly Color Hand = new Color(0.12f, 0.12f, 0.15f, 1f);
        private static readonly Color Second = new Color(0.86f, 0.22f, 0.20f, 1f);

        public TabletAnalogClock(Func<bool> isOnScreen)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += DrawTicks;

            var hands = new VisualElement { name = "clock-hands", pickingMode = PickingMode.Ignore };
            hands.style.position = Position.Absolute;
            hands.style.left = 0; hands.style.top = 0; hands.style.right = 0; hands.style.bottom = 0;
            hands.generateVisualContent += context => DrawHands(context, hands.contentRect);
            Add(hands);
            hands.schedule.Execute(() =>
            {
                if (isOnScreen()) hands.MarkDirtyRepaint();
            }).Every(1000);
        }

        private static Vector2 Polar(Vector2 c, float angleDeg, float radius)
        {
            float a = (angleDeg - 90f) * Mathf.Deg2Rad;
            return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        private void DrawTicks(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var p = mgc.painter2D;
            Vector2 c = r.center;
            float radius = Mathf.Min(r.width, r.height) * 0.5f - 6f;

            p.lineCap = LineCap.Round;
            p.strokeColor = Tick;
            for (int group = 0; group < 2; group++)
            {
                bool major = group == 0;
                float inner = radius - (major ? 5f : 2.5f);
                p.lineWidth = major ? 1.6f : 0.9f;
                p.BeginPath();
                for (int i = 0; i < 60; i++)
                {
                    if ((i % 5 == 0) != major) continue;
                    p.MoveTo(Polar(c, i * 6f, inner));
                    p.LineTo(Polar(c, i * 6f, radius));
                }
                p.Stroke();
            }
        }

        private static void DrawHands(MeshGenerationContext mgc, Rect rect)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            Vector2 c = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f - 6f;

            DateTime t = DateTime.Now;
            float sec = t.Second;
            float min = t.Minute + sec / 60f;
            float hour = (t.Hour % 12) + min / 60f;

            DrawHand(p, c, hour * 30f, radius * 0.50f, 3.6f, Hand);
            DrawHand(p, c, min * 6f, radius * 0.74f, 2.6f, Hand);

            p.strokeColor = Second;
            p.lineWidth = 1.3f;
            p.BeginPath();
            p.MoveTo(Polar(c, sec * 6f + 180f, radius * 0.16f));
            p.LineTo(Polar(c, sec * 6f, radius * 0.84f));
            p.Stroke();

            p.fillColor = Second;
            p.BeginPath();
            p.Arc(c, 3.2f, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();
        }

        private static void DrawHand(Painter2D p, Vector2 c, float angleDeg, float length, float width, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(Polar(c, angleDeg + 180f, length * 0.12f));
            p.LineTo(Polar(c, angleDeg, length));
            p.Stroke();
        }
    }
}

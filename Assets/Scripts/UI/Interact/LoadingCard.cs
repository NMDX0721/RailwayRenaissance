using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

// How far a long start-up has got, and what it is doing now: written by the work, read by the card on screen.
public static class StageLoad
{
    public static float Fraction { get; private set; }
    public static string Label { get; private set; } = "";
    public static void Set(float fraction, string label = null) { Fraction = Mathf.Clamp01(fraction); if (label != null) Label = label; }
    // a part of the bar for a stage that reports its own 0..1
    public static void Part(float from, float to, float done) => Set(Mathf.Max(Fraction, Mathf.Lerp(from, to, Mathf.Clamp01(done))));
}

namespace RailwayRenaissance.UI.Interact
{
    // A full-screen card with a line of light that fills as the line loads, so a long wait reads as work in progress rather than a hang.
    // The owner calls Tick() every frame.
    public sealed class LoadingCard
    {
        readonly VisualElement sheet, track; readonly Label stage, percent;
        float shown;
        public bool Alive => sheet != null && sheet.panel != null;

        public LoadingCard(string title)
        {
            sheet = InteractLayer.Sheet("loading", InteractLayer.Chart + 20);
            sheet.Clear(); sheet.pickingMode = PickingMode.Position; sheet.style.backgroundColor = new Color(.05f, .08f, .19f, 1f);
            sheet.style.alignItems = Align.Center; sheet.style.justifyContent = Justify.Center;
            sheet.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            var icon = InteractIcon.Make(Icon.Cab, 72f, T.Accent); icon.style.marginBottom = 18f; sheet.Add(icon);
            var name = T.Label(title, T.Big - 8, T.Text, true); name.style.marginBottom = 26f; sheet.Add(name);
            track = T.Box(); track.style.width = 640f; track.style.height = 30f; sheet.Add(track);
            track.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float w = track.layout.width, x = Mathf.Lerp(10f, w - 10f, shown);
                T.Beam(p, new Vector2(10f, 15f), new Vector2(w - 10f, 15f), 3f, 3f, T.Fade(T.Text, .22f), T.Fade(T.Text, .22f));
                T.Beam(p, new Vector2(10f, 15f), new Vector2(x, 15f), 4f, 4f, T.Accent2, T.Accent);
                var at = new Vector2(x, 15f); T.Glow(p, at, 11f, T.Accent, .9f); T.Disc(p, at, 7.5f, T.Text); T.Disc(p, at, 3.4f, T.Accent);
            };
            var row = T.Row(); row.style.width = 640f; row.style.justifyContent = Justify.SpaceBetween; row.style.marginTop = 6f; sheet.Add(row);
            stage = T.Label("", T.Body, T.TextSoft); row.Add(stage);
            percent = T.Label("0%", T.Body, T.Accent, true); row.Add(percent);
        }

        public void Tick(float dt)
        {
            if (!Alive) return;
            float target = Mathf.Max(shown, StageLoad.Fraction);
            shown = Mathf.MoveTowards(shown, target, Mathf.Max(.25f, (target - shown) * 3f) * dt);
            if (stage.text != StageLoad.Label) stage.text = StageLoad.Label;
            var value = Mathf.RoundToInt(shown * 100f) + "%"; if (percent.text != value) percent.text = value;
            track.MarkDirtyRepaint();
        }

        public void Remove() { if (sheet != null) { sheet.RemoveFromHierarchy(); } }
    }
}

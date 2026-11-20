using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// Stage style "Pendolo" (摆线): a left-aligned column of lines to the right of a big thin-line wheel (MusicStagePendoloGear). The line being
    /// sung sits a little below the middle, largest and brightest; earlier lines rise away above, coming lines wait below, smaller and dimmer.
    /// On a line change the column scrolls on an under-damped spring (a small overshoot, like a weight), and the wheel turns with it. Independent
    /// implementation of the behaviour.
    /// </summary>
    public sealed class MusicStagePendolo : IStageStyle
    {
        sealed class ArcGlyph
        {
            public VisualElement box; public Label label;
            public float offset;            // distance along the arc from the middle of its line, in pixels
            public float start;
        }

        sealed class ArcLine
        {
            public int index; public float width, centre; public List<ArcGlyph> glyphs = new List<ArcGlyph>();
        }

        const int Behind = 2, Ahead = 3;                       // lines kept on the arc around the current one

        readonly VisualElement root = new VisualElement(), wheel = new VisualElement();
        readonly MusicStagePendoloGear gear = new MusicStagePendoloGear();
        readonly Label translation = new Label { enableRichText = false };
        readonly List<ArcLine> lines = new List<ArcLine>();
        MusicTimedDocument shownDocument; int shownCentre = -9; float shownScale, shownWidth, shownHeight; bool shownEstimate, shownCalm; StageTuning shownTuning;
        float swing, swingVelocity; bool swingKnown;
        float radius, areaHeight, pitch, gearRadius, lineUnit, colWidth, activeTilt; Vector2 wheelC, activeStart;

        public string Id => "pendolo";
        public string Title => "摆线";
        public bool OwnsSubtitles => true;
        public VisualElement Root => root;

        public MusicStagePendolo()
        {
            root.AddToClassList("music-stage-pendolo"); root.pickingMode = PickingMode.Ignore;
            wheel.AddToClassList("music-stage-pendolo-wheel"); wheel.pickingMode = PickingMode.Ignore;
            translation.AddToClassList("music-stage-pendolo-translation"); translation.pickingMode = PickingMode.Ignore;
            gear.style.position = Position.Absolute; gear.style.display = DisplayStyle.None;
            root.Add(gear); root.Add(wheel); root.Add(translation);
        }

        public void Invalidate() { shownDocument = null; shownCentre = -3; }

        static float Advance(string text, float size)
        {
            float total = 0;
            foreach (char ch in text) total += (ch >= 0x2E80 ? 1f : ch == (char)32 || ch == (char)160 ? .6f : .64f) * size;
            return Mathf.Max(size * .35f, total);
        }

        public void Tick(in StageContext c)
        {
            var frame = root.parent ?? root;
            float width = float.IsNaN(frame.resolvedStyle.width) ? 0 : frame.resolvedStyle.width, height = float.IsNaN(frame.resolvedStyle.height) ? 0 : frame.resolvedStyle.height;
            root.style.height = Mathf.Max(260f, (height < 120 ? 460f : height) * .78f);
            root.style.marginLeft = -48f; root.style.marginRight = -48f;       // the stage's lyric layer pads 48 px each side; the machine runs full width
            int centre = c.active;
            if (!ReferenceEquals(c.document, shownDocument) || centre != shownCentre || Mathf.Abs(c.fontScale - shownScale) > .01f || Mathf.Abs(width - shownWidth) > 24f ||
                Mathf.Abs(height - shownHeight) > 40f || c.estimate != shownEstimate || c.calm != shownCalm || !c.tuning.Equals(shownTuning))
                Rebuild(c, width, height);

            float dt = Mathf.Clamp(c.dt, 0, 1f / 20f);
            // The arc swings to bring the current line to the bottom. Under-damped, so it overshoots a little and settles: a weight, not a slide.
            float target = TargetFor(centre);
            if (!swingKnown || c.calm || Mathf.Abs(target - swing) > pitch * 4.5f) { swing = target; swingVelocity = 0; swingKnown = true; }
            else StageWord.Spring(ref swing, ref swingVelocity, target, dt, 46f, c.tuning.intensity == 0 ? 11f : c.tuning.intensity == 2 ? 3.6f : 6.2f);

            if (gear.style.display == DisplayStyle.Flex)
            {
                float turns = swing / gearRadius * .8f / (2f * Mathf.PI) + (c.calm ? 0f : (float)c.clock * 1.5f / 360f);
                float speedTurns = c.calm ? 0f : 1.5f / 360f + (swingVelocity / gearRadius * .8f / (2f * Mathf.PI));
                gear.Drive(c.accent, 1f, turns * 360f, speedTurns, (float)c.clock);
            }
            Color baseColor = new Color(.93f, .9f, .8f, .6f), sungColor = Color.Lerp(Color.white, c.accent, .5f);
            activeStart = Vector2.zero; activeTilt = 0f;

            foreach (var line in lines)
            {
                var data = c.document.lines[line.index];
                bool upcoming = line.index > centre;
                float dist = line.centre - swing;                    // pixels below the current line's resting place
                float lineGap = Mathf.Abs(dist), span = pitch;
                float focus = Mathf.Clamp01(1f - lineGap / span);
                float scale = Mathf.Lerp(.6f, 1.12f, focus);
                // The lines stand on a circle round the wheel: each starts on it and tilts with the radius it leaves along (a little less than the radius's own angle).
                float extra = dist > 0 ? Mathf.Min(dist, pitch) / pitch * lineUnit * .95f : 0f;
                float dy = (areaHeight * .22f) + dist + extra;
                float ry = Mathf.Clamp(dy, -radius * .96f, radius * .96f);
                float arcAngle = Mathf.Asin(Mathf.Clamp(ry / radius, -1f, 1f));
                float tilt = arcAngle > 0 ? arcAngle * (.55f + .5f * arcAngle) : arcAngle * .3f;      // steepest at the bottom, flat near the wheel's level, a little upward above
                float lx = wheelC.x + Mathf.Sqrt(Mathf.Max(radius * radius - ry * ry, radius * radius * .16f)), ly = wheelC.y + dy;
                float curv = (tilt >= 0 ? 1f : -.3f) / (radius * 2.0f);      // each line also curves: its heading eases toward flat along its length
                if (Mathf.Abs(curv) < 1e-6f) curv = 1e-6f;
                if (focus > .5f && line.index == centre) { activeStart = new Vector2(lx, ly); activeTilt = tilt; }
                float edge = Mathf.Clamp01((areaHeight * 1.0f - ly) / (pitch * .9f)) * Mathf.Clamp01((ly + pitch * .2f) / (pitch * 1.2f));
                foreach (var g in line.glyphs)
                {
                    float along = (g.offset + line.width * .5f) * scale;
                    float heading = tilt - along * curv;
                    float x = lx + (Mathf.Sin(tilt) - Mathf.Sin(heading)) / curv, y = ly + (Mathf.Cos(heading) - Mathf.Cos(tilt)) / curv;
                    float opacity = Mathf.Lerp(.3f, 1f, focus) * edge;
                    if (upcoming) opacity *= .5f + .5f * Mathf.Clamp01((float)((c.clock - (data.start - 1.2)) / 1.2));
                    bool sung = c.clock >= g.start;
                    g.box.style.opacity = c.calm ? Mathf.Clamp01(opacity * 1.15f) : opacity;
                    g.box.style.translate = new Translate(x, y);
                    g.box.style.rotate = new Rotate(new Angle(heading * Mathf.Rad2Deg, AngleUnit.Degree));
                    g.box.style.scale = new Scale(new Vector3(scale, scale, 1));
                    g.label.style.color = sung ? Color.Lerp(baseColor, sungColor, .7f + .3f * focus) : baseColor;
                    g.label.style.textShadow = sung && focus > .5f
                        ? new TextShadow { offset = Vector2.zero, blurRadius = 12f * focus + 4f * c.high, color = new Color(c.accent.r, c.accent.g, c.accent.b, .7f * focus) }
                        : new TextShadow { offset = Vector2.zero, blurRadius = 0, color = Color.clear };
                }
            }

            bool hasTranslation = c.showTranslation && centre >= 0 && centre < c.document.lines.Count && !string.IsNullOrEmpty(c.document.lines[centre].translation);
            translation.style.display = hasTranslation ? DisplayStyle.Flex : DisplayStyle.None;
            translation.style.left = activeStart.x; translation.style.top = activeStart.y + lineUnit * 1.05f; translation.style.right = StyleKeyword.Auto; translation.style.bottom = StyleKeyword.Auto;
            translation.style.width = colWidth; translation.style.unityTextAlign = TextAnchor.UpperLeft; translation.style.transformOrigin = new TransformOrigin(0, 0);
            translation.style.rotate = new Rotate(new Angle(activeTilt * Mathf.Rad2Deg, AngleUnit.Degree));
            if (hasTranslation && translation.text != c.document.lines[centre].translation) { translation.text = c.document.lines[centre].translation; StageFonts.Apply(translation); }
        }

        // Where on the arc the swing rests for a given current line: that line's middle. Before the first line, just short of it.
        float TargetFor(int centre)
        {
            foreach (var line in lines) if (line.index == centre) return line.centre;
            if (lines.Count == 0) return 0;
            if (centre < lines[0].index) return lines[0].centre - pitch * .5f;
            return lines[lines.Count - 1].centre;
        }

        void Rebuild(in StageContext c, float width, float height)
        {
            shownWidth = width; shownHeight = height; shownDocument = c.document; shownCentre = c.active; shownScale = c.fontScale; shownEstimate = c.estimate; shownCalm = c.calm; shownTuning = c.tuning;
            wheel.Clear(); lines.Clear();
            var document = c.document; if (document == null || document.lines.Count == 0) return;
            float stageWidth = width < 120 ? 760f : width, stageHeight = height < 120 ? 460f : height; areaHeight = Mathf.Max(260f, stageHeight * .78f);
            float glyphSize = Mathf.Clamp(areaHeight * .06f, 22f, 44f) * c.fontScale;
            // Folia-style column: left-aligned lines to the right of the big wheel, the current one a little below the middle.
            wheelC = new Vector2(stageWidth * .02f, areaHeight * .52f); radius = areaHeight * .46f * 1.3f; float colW = stageWidth * .40f; colWidth = colW;
            // The machine fills the stage behind the lyrics (the big wheel on the left, the escapement, balance, cam, rack and pendulum around it).
            gearRadius = areaHeight * .37f;
            gear.style.left = 0; gear.style.top = 0; gear.style.width = stageWidth; gear.style.height = areaHeight; gear.style.display = DisplayStyle.Flex;

            int centre = Mathf.Max(-1, c.active);
            // Measure first, at one unit of type size, so that the current line can be shrunk to fit the stage in one step.
            var picked = new List<(int index, LyricGlyphSet set, float unit)>();
            float widest = 0;
            for (int index = centre - Behind; index <= centre + Ahead; index++)
            {
                if (index < 0 || index >= document.lines.Count) continue;
                var data = document.lines[index]; if (string.IsNullOrWhiteSpace(data.text)) continue;
                double nextStart = index + 1 < document.lines.Count ? document.lines[index + 1].start : double.PositiveInfinity;
                var glyphs = MusicLyricUnits.Timeline(data, nextStart, c.estimate, out _);
                if (glyphs.Count == 0) glyphs.Add(new LyricGlyph { text = data.text, start = data.start, end = double.IsInfinity(nextStart) ? data.start + 4 : nextStart });
                float unit = 0; foreach (var g in glyphs) unit += Advance(g.text.Replace(' ', ' '), 1f);
                picked.Add((index, new LyricGlyphSet { glyphs = glyphs }, unit));
                if (index == centre) widest = Mathf.Max(widest, unit);
            }
            if (widest > 0) glyphSize = Mathf.Min(glyphSize, colW / (widest * 1.12f));
            glyphSize = Mathf.Max(glyphSize, 16f);

            lineUnit = glyphSize; pitch = glyphSize * 2.7f; float gap = pitch, cursor = 0;
            foreach (var entry in picked)
            {
                var line = new ArcLine { index = entry.index, width = entry.unit * glyphSize };
                cursor += lines.Count == 0 ? 0f : gap;
                line.centre = cursor;
                float at = -line.width * .5f;
                foreach (var g in entry.set.glyphs)
                {
                    string text = g.text.Replace(' ', ' ');
                    float advance = Advance(text, glyphSize);
                    var glyph = new ArcGlyph { offset = at + advance * .5f, start = (float)g.start };
                    glyph.box = new VisualElement { pickingMode = PickingMode.Ignore }; glyph.box.AddToClassList("music-stage-pendolo-glyph");
                    glyph.box.style.height = glyphSize * 1.5f; glyph.box.style.top = -glyphSize * .75f;
                    glyph.label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false }; glyph.label.AddToClassList("music-stage-pendolo-char"); glyph.label.style.fontSize = glyphSize; StageFonts.Apply(glyph.label);
                    glyph.box.Add(glyph.label); wheel.Add(glyph.box); line.glyphs.Add(glyph);
                    at += advance;
                }
                lines.Add(line);
            }
        }

        sealed class LyricGlyphSet { public List<LyricGlyph> glyphs; }
    }
}

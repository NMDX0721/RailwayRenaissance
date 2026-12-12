using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// Stage style "Interlock" (联锁; Folia calls its counterpart Pendolo): the lyrics stand on a ring round a big wheel whose centre is at the left edge of the stage. The line being sung is at the
    /// ring's horizontal, larger and brighter; earlier lines hang up the ring, coming ones wait down it, each smaller, dimmer and tilted along the ring (a third
    /// of its angle). A line starts on the ring and runs to the right; long lines wrap, and every line carries its translation right under it. When the line
    /// changes the whole ring turns one step on an under-damped spring, so the next line comes up from below, overshoots a little and settles; a line fades out
    /// as it leaves the ring's visible arc. The wheel (MusicStageInterlockGear) turns with the ring. Independent implementation of the behaviour.
    /// </summary>
    public sealed class MusicStageInterlock : IStageStyle, IStageInteractive
    {
        sealed class PGlyph
        {
            public VisualElement box; public Label label;
            public float lx, ly;            // centre of the glyph from the line's anchor, in text units (x along the line, y across it, 0 at the middle of the block)
            public float start, end, adv, pad;
            public VisualElement fullClip, softClip; public Label fullLabel, softLabel;     // the sung layers of the active line, revealed left to right
        }

        sealed class PLine
        {
            public int index; public bool active, chorus, isChorus; public float angle, trW, trH, trX, trY, haloW, haloH, haloX; public VisualElement[] halo;
            public List<PGlyph> glyphs = new List<PGlyph>(); public Label translation; public VisualElement[] marker; public float markerX, markerY;
        }

        const float StepDegrees = 100f / 8f, VisibleArc = 110f, EdgeFade = 28f;         // ring angle between neighbours; where lines vanish
        const float ActiveFont = 28f, IdleFont = 22f, ActiveScale = 1.25f;               // css px at a 720 px high stage

        readonly VisualElement root = new VisualElement(), wheel = new VisualElement();
        readonly MusicStageInterlockGear gear = new MusicStageInterlockGear();
        readonly List<PLine> lines = new List<PLine>();
        readonly Dictionary<int, float> previousAngles = new Dictionary<int, float>();
        MusicTimedDocument shownDocument; int shownCentre = -9; float shownScale, shownWidth, shownHeight; bool shownEstimate, shownCalm, shownTranslation; StageTuning shownTuning;
        float rot, rotVelocity, wheelOffset, spin, spinVel; int lastActive = -1;
        // Manual scrolling and click-to-seek, after Folia: the wheel moves an anchor line, the ring follows it and goes back to the playing line 2.5 s after the last
        // input; the chorus lines carry a marker dot only while the anchor is away from the playing line.
        const float ScrollIdleReset = 2.5f, ScrollStep = 90f;
        int manualAnchor = -1, pendingSeek = -1, shownActive = -9, lineCount, prevActive = -1; float prevFade; float wheelAccumulator, lastInput, markerBlend, now;
        public System.Action<int> SeekLine { get; set; }
        float areaHeight, ringR, glyphSize, wrapUnits, unitPx; Vector2 wheelC;

        public string Id => "interlock";
        public string Title => "联锁";
        public bool OwnsSubtitles => true;
        public VisualElement Root => root;

        public MusicStageInterlock()
        {
            root.AddToClassList("music-stage-interlock"); root.pickingMode = PickingMode.Position;
            root.RegisterCallback<WheelEvent>(OnWheel);
            root.RegisterCallback<ClickEvent>(OnClick);
            wheel.AddToClassList("music-stage-interlock-wheel"); wheel.pickingMode = PickingMode.Ignore;
            gear.style.position = Position.Absolute; gear.style.display = DisplayStyle.None;
            root.Add(gear); root.Add(wheel);
        }

        public void Invalidate() { shownDocument = null; shownCentre = -3; }

        void OnWheel(WheelEvent e)
        {
            e.StopPropagation();
            if (lineCount == 0) return;
            float dy = e.delta.y * 30f;       // one wheel notch reads about 3 here; Folia's browser delta is about 100 per notch
            if (dy * wheelAccumulator < 0f) wheelAccumulator = 0f;
            wheelAccumulator += dy; lastInput = now;
            int steps = Mathf.Clamp((int)(wheelAccumulator / ScrollStep), -5, 5);
            if (steps == 0) return;
            wheelAccumulator = 0f;
            int from = manualAnchor >= 0 ? manualAnchor : Mathf.Max(0, shownActive);
            manualAnchor = Mathf.Clamp(from + steps, 0, lineCount - 1); pendingSeek = -1;
        }

        // The line whose ring angle is nearest to the pointer's angle round the wheel centre; only the lyric band outside the sheet counts.
        void OnClick(ClickEvent e)
        {
            if (SeekLine == null || lines.Count == 0) return;
            var local = wheel.WorldToLocal(e.position) - wheelC;
            if (local.x < 0f || local.magnitude < ringR * .75f) return;
            float pointer = Mathf.Atan2(local.y, local.x), best = float.MaxValue; PLine hit = null;
            foreach (var line in lines)
            {
                float diff = Mathf.Abs(line.angle + rot - pointer);
                if (diff < best) { best = diff; hit = line; }
            }
            if (hit == null || best > StepDegrees * Mathf.Deg2Rad * .75f) return;
            e.StopPropagation();
            if (hit.index == shownActive) { pendingSeek = -1; manualAnchor = -1; }
            else { pendingSeek = hit.index; manualAnchor = hit.index; }
            wheelAccumulator = 0f; lastInput = now;
            SeekLine(hit.index);
        }

        static bool Readable(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (char ch in text) if (char.IsLetterOrDigit(ch)) return true;
            return false;
        }

        static float Advance(string text, float size)
        {
            float total = 0;
            foreach (char ch in text) total += CharWidth(ch) * size;
            return Mathf.Max(size * .35f, total);
        }

        // Rough widths of a proportional face, in ems: one width for every Latin letter left the letters of a word spaced unevenly ("littl e") on the ring.
        static float CharWidth(char ch)
        {
            if (ch >= 0x2E80) return 1f;
            if (ch == (char)32 || ch == (char)160) return .3f;
            if ("iljtfrI.,:;'!|()[]".IndexOf(ch) >= 0) return .34f;
            if ("mwMW".IndexOf(ch) >= 0) return .86f;
            if (char.IsUpper(ch) || char.IsDigit(ch)) return .64f;
            return .55f;
        }

        static bool BreaksAnywhere(string text) { foreach (char ch in text) if (ch < 0x2E80 && char.IsLetterOrDigit(ch)) return false; return true; }

        static int WrapRows(string text, float size, float maxWidth)
        {
            int rows = 1; float x = 0;
            foreach (char ch in text) { float a = Advance(ch.ToString(), size); if (x + a > maxWidth && x > 0) { rows++; x = 0; } x += a; }
            return rows;
        }

        public void Tick(in StageContext c)
        {
            var frame = root.parent ?? root;
            float width = float.IsNaN(frame.resolvedStyle.width) ? 0 : frame.resolvedStyle.width, height = float.IsNaN(frame.resolvedStyle.height) ? 0 : frame.resolvedStyle.height;
            root.style.height = Mathf.Max(260f, (height < 120 ? 460f : height) * .78f);
            root.style.marginLeft = -48f; root.style.marginRight = -48f;       // the stage's lyric layer pads 48 px each side; the machine runs full width
            now = Time.unscaledTime; lineCount = c.document?.lines.Count ?? 0;
            // a seek has landed, or the wheel has been idle: the ring goes back to the playing line
            if (pendingSeek >= 0 && c.active == pendingSeek) { pendingSeek = -1; manualAnchor = -1; }
            if (manualAnchor >= 0 && pendingSeek < 0 && now - lastInput > ScrollIdleReset) manualAnchor = -1;
            if (manualAnchor >= lineCount) manualAnchor = -1;
            // Between two lines nothing is active; the ring stays on the line that was sung last (Folia's fallback anchor) and only before the first line does it rest at the start.
            int fallback = -1;
            if (c.active < 0 && c.document != null) for (int i = 0; i < lineCount; i++) if (c.document.lines[i].start <= c.clock) fallback = i;
            int centre = manualAnchor >= 0 ? manualAnchor : c.active >= 0 ? c.active : fallback;
            markerBlend = Mathf.MoveTowards(markerBlend, manualAnchor >= 0 ? 1f : 0f, Mathf.Clamp(c.dt, 0f, .1f) / .25f);
            // the line that has just ended keeps its sung colour for a moment and fades back, instead of switching at once
            if (c.active != shownActive && shownActive >= 0 && ReferenceEquals(c.document, shownDocument) && !c.calm) { prevActive = shownActive; prevFade = 1f; }
            // a line change winds the wheel up: an extra turn rate that dies away in about half a second (the mechanism speeds up as the line is taken)
            if (centre != shownCentre && shownCentre >= 0 && centre >= 0 && ReferenceEquals(c.document, shownDocument) && !c.calm) spinVel = Mathf.Min(spinVel + 260f, 420f);
            if (!ReferenceEquals(c.document, shownDocument) || centre != shownCentre || c.active != shownActive || Mathf.Abs(c.fontScale - shownScale) > .01f || Mathf.Abs(width - shownWidth) > 24f ||
                Mathf.Abs(height - shownHeight) > 40f || c.estimate != shownEstimate || c.calm != shownCalm || c.showTranslation != shownTranslation || !c.tuning.Equals(shownTuning))
                Rebuild(c, centre, width, height);

            // The ring's turn: a spring toward rest. Stiffness 360, damping 20, mass .8 (a tenth of overshoot, then still); calm settles without overshoot.
            float dt = Mathf.Clamp(c.dt, 0, 1f / 20f);
            if (prevFade > 0f) { prevFade = Mathf.Max(0f, prevFade - dt / .5f); if (prevFade <= 0f) prevActive = -1; }
            float k = c.tuning.intensity == 0 ? 260f : c.tuning.intensity == 2 ? 470f : 360f, d = c.tuning.intensity == 0 ? 27f : c.tuning.intensity == 2 ? 19f : 23f;
            if (c.calm) { rot = 0; rotVelocity = 0; }
            else
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 240f)); float h = dt / steps;
                for (int i = 0; i < steps; i++) { rotVelocity += (-k * rot - d * rotVelocity) / .8f * h; rot += rotVelocity * h; }
            }

            spin += spinVel * dt; spinVel *= Mathf.Exp(-dt / .55f); if (c.calm) { spinVel = 0f; }
            if (gear.style.display == DisplayStyle.Flex)
            {
                float degrees = rot * Mathf.Rad2Deg + wheelOffset + spin;      // the slow advance between lines now comes from the escapement's beats (the sheet adds it), not from a smooth turn      // the wheel turns with the ring; wheelOffset carries what each line change moved it by
                gear.Drive(c.accent, 1f, degrees, c.calm ? 0f : 1.5f / 360f + rotVelocity / (2f * Mathf.PI) + spinVel / 360f, (float)c.clock, c.low, c.dt <= 0f, !c.calm);
            }
            Color baseColor = new Color(.93f, .9f, .8f, .7f), sungColor = Color.Lerp(Color.white, c.accent, .5f), trColor = new Color(.78f, .82f, .68f, 1f);
            float stepRad = StepDegrees * Mathf.Deg2Rad;

            foreach (var line in lines)
            {
                var data = c.document.lines[line.index];
                float theta = line.angle + rot, deg = Mathf.Abs(theta) * Mathf.Rad2Deg, dist = Mathf.Abs(theta) / stepRad;
                float edge = deg >= VisibleArc ? 0f : Mathf.Min(1f, (VisibleArc - deg) / EdgeFade);
                bool shown = edge > .003f;
                foreach (var g in line.glyphs) g.box.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (line.halo != null) foreach (var h in line.halo) h.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (line.translation != null) line.translation.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown && line.marker != null) foreach (var m in line.marker) m.style.display = DisplayStyle.None;
                if (!shown) continue;
                float focus = Mathf.Clamp01(1f - dist);
                // Sizes: the active line is 28 px at 1.25x, the others 22 px at up to .08 less per step (never below .7), expressed against the 28 px glyphs.
                float idleScale = IdleFont / ActiveFont * Mathf.Max(.7f, 1f - .08f * dist), scale = Mathf.Lerp(idleScale, ActiveScale, focus);
                float alpha = Mathf.Max(.12f, Mathf.Pow(Mathf.Max(0f, Mathf.Cos(theta * .75f)), 2.5f) * (1f - .18f * dist)) * edge;
                if (line.index > c.active && c.active >= 0) alpha *= .75f + .25f * Mathf.Clamp01((float)((c.clock - (data.start - 1.2)) / 1.2));
                if (c.calm) alpha = Mathf.Min(1f, alpha * 1.15f);
                var anchor = wheelC + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * ringR;
                float tilt = .35f * theta, ca = Mathf.Cos(tilt), sa = Mathf.Sin(tilt), tiltDeg = tilt * Mathf.Rad2Deg;
                foreach (var g in line.glyphs)
                {
                    float x = anchor.x + scale * (ca * g.lx - sa * g.ly), y = anchor.y + scale * (sa * g.lx + ca * g.ly);
                    g.box.style.opacity = Mathf.Clamp01(alpha);
                    g.box.style.translate = new Translate(x, y);
                    g.box.style.rotate = new Rotate(new Angle(tiltDeg, AngleUnit.Degree));
                    g.box.style.scale = new Scale(new Vector3(scale, scale, 1));
                    bool fading = !line.active && line.index == prevActive && prevFade > 0f && g.fullClip != null;
                    if (!line.active && !fading) { g.label.style.color = new Color(baseColor.r, baseColor.g, baseColor.b, .75f); continue; }
                    // Folia: the unsung text is the primary colour at .52; the sung text is the primary mixed toward the accent (.32, .58 in a chorus), wiped in from the
                    // left across each character in step with its timing, with a soft edge. Only a chorus line being sung glows.
                    g.label.style.color = new Color(baseColor.r, baseColor.g, baseColor.b, fading ? Mathf.Lerp(.75f, .52f, prevFade) : .52f);
                    float p = fading ? 1f : Mathf.Clamp01((float)((c.clock - g.start) / Mathf.Max(.001f, g.end - g.start)));
                    bool on = fading || c.clock >= g.start && focus > .02f;
                    g.fullClip.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; g.softClip.style.display = on && p < 1f ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!on) continue;
                    var fill = Color.Lerp(baseColor, c.accent, line.chorus ? .58f : .32f); fill.a = fading ? prevFade : 1f;
                    float reveal = 70f - g.adv * .5f + p * g.adv, soft = Mathf.Min(Mathf.Clamp(.42f * glyphSize, 8f * unitPx, 16f * unitPx), g.adv * .6f);
                    g.fullClip.style.width = g.pad + reveal; g.softClip.style.width = g.pad + Mathf.Min(140f, reveal + soft);
                    g.fullLabel.style.color = fill; g.softLabel.style.color = new Color(fill.r, fill.g, fill.b, .42f);
                    float glow = line.chorus ? glyphSize * .3f * (c.tuning.intensity == 0 ? .72f : c.tuning.intensity == 2 ? 1.42f : 1f) : 0f;
                    g.fullLabel.style.textShadow = glow > 0f ? new TextShadow { offset = Vector2.zero, blurRadius = glow, color = new Color(fill.r, fill.g, fill.b, .72f) } : new TextShadow { offset = Vector2.zero, blurRadius = 0, color = Color.clear };
                }
                if (line.halo != null)
                {   // Folia: a chorus line being sung sits on a soft accent halo and is a touch larger (1.012 calm, 1.026 normal, 1.045 chaotic)
                    float haloScale = c.tuning.intensity == 0 ? 1.012f : c.tuning.intensity == 2 ? 1.045f : 1.026f, haloAlpha = c.tuning.intensity == 0 ? .22f : c.tuning.intensity == 2 ? .5f : .34f;
                    float cxh = line.haloX, hx = anchor.x + scale * haloScale * (ca * cxh), hy = anchor.y + scale * haloScale * (sa * cxh);
                    for (int hk = 0; hk < line.halo.Length; hk++)
                    {
                        float grow = 1f + .38f * hk, w = line.haloW * grow, h = line.haloH * grow;
                        var e = line.halo[hk]; e.style.width = w; e.style.height = h; e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = Mathf.Min(w, h) * .5f;
                        e.style.translate = new Translate(hx - w * .5f, hy - h * .5f); e.style.rotate = new Rotate(new Angle(tiltDeg, AngleUnit.Degree)); e.style.scale = new Scale(new Vector3(scale, scale, 1));
                        e.style.backgroundColor = new Color(c.accent.r, c.accent.g, c.accent.b, Mathf.Clamp01(alpha) * .14f * haloAlpha * (hk == 0 ? 1.3f : .5f));
                    }
                    foreach (var g in line.glyphs) g.box.style.scale = new Scale(new Vector3(scale * haloScale, scale * haloScale, 1));
                }
                if (line.translation != null)
                {
                    float cx = line.trX + line.trW * .5f, cy = line.trY + line.trH * .5f;
                    float x = anchor.x + scale * (ca * cx - sa * cy), y = anchor.y + scale * (sa * cx + ca * cy);
                    line.translation.style.opacity = Mathf.Clamp01(alpha * Mathf.Lerp(.28f, 1f, focus));
                    line.translation.style.translate = new Translate(x - line.trW * .5f, y - line.trH * .5f);
                    line.translation.style.rotate = new Rotate(new Angle(tiltDeg, AngleUnit.Degree));
                    line.translation.style.scale = new Scale(new Vector3(scale, scale, 1));
                    line.translation.style.color = Color.Lerp(new Color(trColor.r, trColor.g, trColor.b, .75f), trColor, focus);
                }
                if (line.marker != null)
                {
                    bool on = markerBlend > .01f;
                    float mx = anchor.x + scale * (ca * line.markerX - sa * line.markerY), my = anchor.y + scale * (sa * line.markerX + ca * line.markerY);
                    for (int mk = 0; mk < line.marker.Length; mk++)
                    {
                        var e = line.marker[mk]; e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; if (!on) continue;
                        float size = mk == 0 ? 1.09f * glyphSize : .42f * glyphSize;
                        e.style.translate = new Translate(mx - size * .5f, my - size * .5f); e.style.scale = new Scale(new Vector3(scale, scale, 1));
                        e.style.backgroundColor = new Color(c.accent.r, c.accent.g, c.accent.b, Mathf.Clamp01(alpha) * markerBlend * (mk == 0 ? .22f : 1f));
                    }
                }
            }
        }

        void Rebuild(in StageContext c, int centre, float width, float height)
        {
            // Remember where every line stood on the ring, so a change of line carries on from where the new line was and the spring runs the rest of the way.
            int previousCentre = shownCentre;
            shownWidth = width; shownHeight = height; shownDocument = c.document; shownCentre = centre; shownActive = c.active; shownScale = c.fontScale; shownEstimate = c.estimate; shownCalm = c.calm; shownTranslation = c.showTranslation; shownTuning = c.tuning;
            wheel.Clear(); lines.Clear();
            var document = c.document; if (document == null || document.lines.Count == 0) { previousAngles.Clear(); return; }
            float stageWidth = width < 120 ? 760f : width, stageHeight = height < 120 ? 460f : height; areaHeight = Mathf.Max(260f, stageHeight * .78f);
            unitPx = stageHeight / 720f * .97f;                                      // the reference sizes are css px at 720 px high
            wheelC = new Vector2(stageWidth * .02f, areaHeight * .52f); ringR = areaHeight * .46f * 1.28f;
            glyphSize = ActiveFont * unitPx * c.fontScale;                    // one unit of type: the 28 px font; every line is this size, scaled
            wrapUnits = Mathf.Max(160f * unitPx, stageWidth * .39f) / ActiveScale;
            // the line being sung starts on the ring and must end short of the right-hand column of the sheet (it starts at 70 % of the stage), with a small gap
            float roomToColumn = stageWidth * .70f - 20f - (wheelC.x + ringR);
            if (roomToColumn > 160f * unitPx) wrapUnits = Mathf.Min(wrapUnits, roomToColumn / ActiveScale);
            // the sheet spans the whole stage, so nothing is cut at the edge of the lyric area
            gear.style.left = 0; gear.style.top = -(stageHeight - areaHeight) * .5f; gear.style.width = stageWidth; gear.style.height = stageHeight; gear.style.display = DisplayStyle.Flex;

            int active = centre >= 0 ? centre : 0, first = Mathf.Max(0, active - 8), last = Mathf.Min(document.lines.Count - 1, active + 8);
            // Block heights at the active size (the active line is the tallest), then the angles: neighbours are a step apart, wider where the blocks are tall.
            var heights = new Dictionary<int, float>(); float trUnit = 16f * unitPx * c.fontScale;
            for (int i = first; i <= last; i++)
            {
                var d = document.lines[i]; string text = string.IsNullOrWhiteSpace(d.text) ? "" : d.text.Replace(' ', ' ');
                float h = WrapRows(text, glyphSize, wrapUnits) * 1.2f * glyphSize;
                if (c.showTranslation && Readable(d.translation) && Readable(d.text)) h += .25f * trUnit + WrapRows(d.translation, trUnit, wrapUnits) * 1.45f * trUnit;
                heights[i] = h * ActiveScale;
            }
            var angles = new Dictionary<int, float>(); float margin = 22f * unitPx;
            angles[active] = 0f;
            for (int i = active + 1; i <= last; i++) angles[i] = angles[i - 1] + Mathf.Max(StepDegrees * Mathf.Deg2Rad, (heights[i - 1] + heights[i]) * .5f / ringR + margin / ringR);
            for (int i = active - 1; i >= first; i--) angles[i] = angles[i + 1] - Mathf.Max(StepDegrees * Mathf.Deg2Rad, (heights[i + 1] + heights[i]) * .5f / ringR + margin / ringR);
            if (centre < 0) foreach (int i in new List<int>(angles.Keys)) angles[i] += StepDegrees * Mathf.Deg2Rad * .5f;     // before the first line: just short of it

            // continue the spring from the new line's old place; a jump of many lines snaps.
            if (previousCentre >= -1 && centre >= 0 && centre != previousCentre && previousAngles.TryGetValue(centre, out float was) && Mathf.Abs(was + rot) < 1.6f) { rot += was; wheelOffset -= was * Mathf.Rad2Deg; }
            else if (centre != previousCentre) { rot = 0; rotVelocity = 0; if (previousCentre >= 0 && centre >= 0) wheelOffset -= (centre - previousCentre) * StepDegrees; }
            lastActive = centre;
            previousAngles.Clear(); foreach (var kv in angles) previousAngles[kv.Key] = kv.Value;

            for (int i = first; i <= last; i++)
            {
                var d = document.lines[i]; if (string.IsNullOrWhiteSpace(d.text)) continue;
                float a = angles[i]; if (Mathf.Abs(a) > (VisibleArc + 25f) * Mathf.Deg2Rad) continue;
                double nextStart = i + 1 < document.lines.Count ? document.lines[i + 1].start : double.PositiveInfinity;
                var glyphs = MusicLyricUnits.Timeline(d, nextStart, c.estimate, out _);
                if (glyphs.Count == 0) glyphs.Add(new LyricGlyph { text = d.text, start = d.start, end = double.IsInfinity(nextStart) ? d.start + 4 : nextStart });
                var line = new PLine { index = i, angle = a, active = c.active == i, chorus = c.active == i && document.IsChorus(i), isChorus = document.IsChorus(i) };
                var rowOf = new List<int>(); var xs = new List<float>(); float x = 0; int row = 0;
                // A glyph is a character, and the last one of a word carries the word's space ("s "). A centred label ignores a trailing space, so the
                // character is drawn alone and placed by its own width while the space only moves the pen. Rows break between words, not inside one: a
                // Latin word stays whole when it fits on a row of its own (CJK may break after any character); a space that would end a row is dropped.
                for (int k = 0; k < glyphs.Count; k++)
                {
                    string body = glyphs[k].text.TrimEnd(); bool trailing = body.Length < glyphs[k].text.Length;
                    float bodyAdv = body.Length == 0 ? 0f : Advance(body, glyphSize), adv = bodyAdv + (trailing ? CharWidth(' ') * glyphSize : 0f);
                    float need = bodyAdv;
                    bool latin = body.Length > 0 && !BreaksAnywhere(body);
                    bool wordStart = latin && (k == 0 || glyphs[k - 1].text.Length > glyphs[k - 1].text.TrimEnd().Length || BreaksAnywhere(glyphs[k - 1].text.TrimEnd()));
                    if (wordStart)
                    {
                        float word = 0;
                        for (int j = k; j < glyphs.Count; j++)
                        {
                            string b = glyphs[j].text.TrimEnd(); if (b.Length == 0 || BreaksAnywhere(b)) break;
                            word += Advance(b, glyphSize); if (b.Length < glyphs[j].text.Length) break;
                        }
                        if (word <= wrapUnits) need = word;
                    }
                    if (x + need > wrapUnits && x > 0) { row++; x = 0; }
                    rowOf.Add(row); xs.Add(x + bodyAdv * .5f); x += adv;
                }
                float lyricH = (row + 1) * 1.2f * glyphSize, trH = 0; string tr = c.showTranslation && Readable(d.translation) && Readable(d.text) ? d.translation : null; int trRows = 0;
                if (!string.IsNullOrEmpty(tr)) { trRows = WrapRows(tr, trUnit, wrapUnits); trH = .25f * trUnit + trRows * 1.45f * trUnit; }
                float top = -(lyricH + trH) * .5f;
                if (line.chorus)
                {
                    float maxX = 0f; for (int k = 0; k < glyphs.Count; k++) maxX = Mathf.Max(maxX, xs[k] + Advance(glyphs[k].text.TrimEnd(), glyphSize) * .5f);
                    line.haloW = maxX + 2.2f * glyphSize; line.haloH = lyricH + trH + 1.4f * glyphSize; line.haloX = maxX * .5f; line.halo = new VisualElement[3];
                    for (int k = 2; k >= 0; k--) { var h = new VisualElement { pickingMode = PickingMode.Ignore }; h.style.position = Position.Absolute; h.style.left = 0; h.style.top = 0; wheel.Add(h); line.halo[k] = h; }
                }
                if (line.isChorus)
                {   // Folia: a dot .42 em wide, .95 em left of the line, in the accent colour with a soft glow, shown only while scrolling by hand
                    line.marker = new VisualElement[2]; float dotSize = .42f * glyphSize;
                    for (int k = 0; k < 2; k++)
                    {
                        float size = k == 0 ? dotSize * 2.6f : dotSize; var e = new VisualElement { pickingMode = PickingMode.Ignore };
                        e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.width = size; e.style.height = size; e.style.display = DisplayStyle.None;
                        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = size * .5f;
                        wheel.Add(e); line.marker[k] = e;
                    }
                    line.markerX = -.74f * glyphSize; line.markerY = top + .73f * glyphSize;
                }
                for (int k = 0; k < glyphs.Count; k++)
                {
                    var g = glyphs[k]; string text = g.text.TrimEnd(); if (text.Length == 0) text = g.text;
                    var glyph = new PGlyph { lx = xs[k], ly = top + (rowOf[k] + .5f) * 1.2f * glyphSize, start = (float)g.start, end = (float)g.end, adv = Advance(text, glyphSize) };
                    glyph.box = new VisualElement { pickingMode = PickingMode.Ignore }; glyph.box.AddToClassList("music-stage-interlock-glyph");
                    glyph.box.style.height = glyphSize * 1.4f; glyph.box.style.top = -glyphSize * .7f;
                    glyph.label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false }; glyph.label.AddToClassList("music-stage-interlock-char"); glyph.label.style.fontSize = glyphSize; StageFonts.Apply(glyph.label);
                    glyph.box.Add(glyph.label); wheel.Add(glyph.box); line.glyphs.Add(glyph);
                    if (line.active || i == prevActive)
                    {
                        glyph.pad = Mathf.Ceil(glyphSize * .5f); float boxH = glyphSize * 1.4f;
                        VisualElement Layer(out Label label)
                        {
                            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                            clip.style.position = Position.Absolute; clip.style.left = -glyph.pad; clip.style.top = -glyph.pad; clip.style.height = boxH + 2f * glyph.pad; clip.style.width = 0; clip.style.overflow = Overflow.Hidden; clip.style.display = DisplayStyle.None;
                            label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false }; label.AddToClassList("music-stage-interlock-char"); label.style.fontSize = glyphSize; StageFonts.Apply(label);
                            label.style.position = Position.Absolute; label.style.left = glyph.pad; label.style.top = glyph.pad; label.style.width = 140f; label.style.height = boxH;
                            clip.Add(label); glyph.box.Add(clip); return clip;
                        }
                        glyph.softClip = Layer(out glyph.softLabel); glyph.fullClip = Layer(out glyph.fullLabel);
                    }
                }
                if (trRows > 0)
                {
                    var label = new Label(tr) { pickingMode = PickingMode.Ignore, enableRichText = false };
                    label.AddToClassList("music-stage-interlock-translation");
                    var s = label.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = StyleKeyword.Auto; s.bottom = StyleKeyword.Auto;
                    s.fontSize = trUnit; s.width = wrapUnits; s.height = trRows * 1.45f * trUnit; s.unityTextAlign = TextAnchor.UpperLeft; s.whiteSpace = WhiteSpace.Normal;
                    StageFonts.Apply(label); wheel.Add(label);
                    line.translation = label; line.trW = wrapUnits; line.trH = trRows * 1.45f * trUnit; line.trX = 0; line.trY = top + lyricH + .25f * trUnit;
                }
                lines.Add(line);
            }
        }
    }
}

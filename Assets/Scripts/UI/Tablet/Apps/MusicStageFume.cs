using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// Stage style "Fume" (烟), after the behaviour of Folia's article style; independent implementation. Every lyric line is set on one big sheet of paper, in columns and in a
    /// shuffled (not chronological) order: most lines are body text that fills the shortest column, a few (repeated or comfortable ones) are hero lines that take two columns
    /// and larger type. A camera looks at the sheet. It rests on the line being sung, follows the character being sung along the line, and flies to the next line with a short pull-back
    /// when the next line is far away. The sung part of a line is bright, the rest dim; a pale block marks the character being sung; lines already sung stay a little brighter than
    /// lines to come. Click a line to play from it. Nothing is random at run time: the page layout is seeded from the lyrics, so a redraw does not shuffle it.
    /// </summary>
    public sealed class MusicStageFume : IStageStyle, IStageInteractive
    {
        sealed class Block
        {
            public int index; public bool hero, chorus; public float x, y, w, h, font, textW, lineH;
            public VisualElement holder, sungClip; public Label text, sung, translation;
            public List<LyricGlyph> glyphs; public float[] cumulative; public float totalAdvance; public bool shown = true; public float shownPass = -1f;
        }

        readonly VisualElement root = new VisualElement(), world = new VisualElement(), cursor = new VisualElement();
        readonly List<Block> blocks = new List<Block>(); readonly Dictionary<int, Block> byLine = new Dictionary<int, Block>();
        MusicTimedDocument shownDocument; float shownWidth, shownHeight, shownScale; bool shownEstimate, shownTranslation, shownCalm; int shownCentre = -2;
        float viewW = 760f, viewH = 420f, unit = 1f;
        // the camera: where it looks (world px), how close, and the pull-back of a long flight
        float camX, camY, camS = 1f, retargetAt = -10f, flightDuration = .5f, flightDistance; bool camPlaced; int cameraBlock = -1;
        int activeBlock = -1;
        public Action<int> SeekLine { get; set; }

        public string Id => "fume";
        public string Title => "烟";
        public bool OwnsSubtitles => true;
        public VisualElement Root => root;

        public MusicStageFume()
        {
            root.AddToClassList("music-stage-fume"); root.pickingMode = PickingMode.Position; root.RegisterCallback<ClickEvent>(OnClick);
            world.pickingMode = PickingMode.Ignore; world.style.position = Position.Absolute; world.style.left = 0; world.style.top = 0; world.style.width = 1; world.style.height = 1;
            world.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(0));
            cursor.pickingMode = PickingMode.Ignore; cursor.style.position = Position.Absolute; cursor.style.display = DisplayStyle.None;
            root.Add(world);
        }

        public void Invalidate() { shownDocument = null; shownCentre = -3; }

        static float Seeded(string key, int salt) { uint h = 2166136261u + (uint)salt * 16777619u; foreach (char ch in key) h = (h ^ ch) * 16777619u; return (h & 0xFFFFFF) / (float)0x1000000; }
        static bool Readable(string text) { if (string.IsNullOrEmpty(text)) return false; foreach (char ch in text) if (char.IsLetterOrDigit(ch)) return true; return false; }
        static float AdvanceOf(char ch) => ch >= 0x2E80 ? 1f : ch == ' ' || ch == ' ' ? .32f : char.IsUpper(ch) ? .68f : .58f;
        static float Advance(string text) { float total = 0; foreach (char ch in text) total += AdvanceOf(ch); return Mathf.Max(.35f, total); }
        static string Normalize(string text) { var s = new System.Text.StringBuilder(); foreach (char c in text ?? "") if (char.IsLetterOrDigit(c)) s.Append(char.ToLowerInvariant(c)); return s.ToString(); }

        // ---- the sheet: every line is a block, placed by column
        void Layout(in StageContext c, float width, float height)
        {
            foreach (var b in blocks) b.holder?.RemoveFromHierarchy();
            blocks.Clear(); byLine.Clear(); world.Clear(); cursor.style.display = DisplayStyle.None; activeBlock = -1;
            var document = c.document; if (document == null) return;
            viewW = width < 120 ? 760f : width; viewH = height < 120 ? 420f : height; unit = viewH / 720f * 3.4f;      // world units: the body type on the sheet is about the size it is read at
            const int columns = 3; float colW = 340f * unit, gap = 40f * unit, heroW = colW * 2f + gap;
            var counts = new Dictionary<string, int>(); foreach (var l in document.lines) { var k = Normalize(l.text); if (k.Length >= 4) counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1; }
            var order = new List<int>(); for (int i = 0; i < document.lines.Count; i++) if (Readable(document.lines[i].text)) order.Add(i);
            order.Sort((a, b) => Seeded(document.lines[a].text, a).CompareTo(Seeded(document.lines[b].text, b)));
            // the hero that is always there: the comfortable line nearest the middle of the song
            int forced = -1; float best = -1f;
            for (int o = 0; o < order.Count; o++) { int g = Normalize(document.lines[order[o]].text).Length; if (g < 6 || g > 22) continue; float s = 1f - Mathf.Abs(order[o] - document.lines.Count / 2f) / Mathf.Max(1, document.lines.Count); if (s > best) { best = s; forced = order[o]; } }
            var heights = new float[columns];
            foreach (int index in order)
            {
                var line = document.lines[index]; string text = line.text.Trim(); string key = Normalize(text); int graphemes = key.Length;
                bool chorus = key.Length >= 4 && counts.TryGetValue(key, out int times) && times >= 2;
                bool hero = index == forced || (chorus && graphemes <= 24 && Seeded(text, 77) < .55f) || (graphemes >= 5 && graphemes <= 20 && Seeded(text, 91) < .12f);
                float bw = hero ? heroW : colW, adv = Advance(text);
                float font = hero ? Mathf.Clamp(bw / adv, 24f * unit, 54f * unit) : Mathf.Clamp(bw / adv, 14f * unit, 28f * unit);
                font *= Mathf.Clamp(c.fontScale, .7f, 1.4f);
                bool tr = c.showTranslation && Readable(line.translation); float lineH = font * (hero ? 1.02f : 1.06f);
                var b = new Block { index = index, hero = hero, chorus = chorus, w = bw, font = font, lineH = lineH, textW = Mathf.Min(bw * 1.02f, adv * font * .98f) };
                b.h = lineH + (tr ? font * .52f * 1.25f + font * .12f : 0f);
                float gapAfter = hero ? Mathf.Max(lineH * .2f, 6f * unit) : Mathf.Max(lineH * .08f, 2f * unit);
                if (hero)
                {
                    int startColumn = 0; float bestHeight = float.MaxValue;
                    for (int s = 0; s <= columns - 2; s++) { float covered = Mathf.Max(heights[s], heights[s + 1]); if (covered < bestHeight) { bestHeight = covered; startColumn = s; } }
                    b.x = startColumn * (colW + gap); b.y = bestHeight; heights[startColumn] = heights[startColumn + 1] = b.y + b.h + gapAfter;
                }
                else
                {
                    int target = 0; for (int k2 = 1; k2 < columns; k2++) if (heights[k2] < heights[target]) target = k2;
                    b.x = target * (colW + gap); b.y = heights[target]; heights[target] = b.y + b.h + gapAfter;
                }
                // elements
                b.holder = new VisualElement { pickingMode = PickingMode.Ignore }; var hs = b.holder.style; hs.position = Position.Absolute; hs.left = b.x; hs.top = b.y; hs.width = b.w; hs.height = b.h;
                b.text = NewLabel(text, font); b.text.style.height = lineH; b.holder.Add(b.text);
                if (tr)
                {
                    b.translation = NewLabel(line.translation.Replace('\n', ' '), font * .52f); b.translation.style.top = lineH + font * .06f; b.translation.style.height = font * .52f * 1.25f; b.translation.style.display = DisplayStyle.Flex;
                    b.holder.Add(b.translation);
                }
                world.Add(b.holder); blocks.Add(b); byLine[index] = b;
            }
            world.Add(cursor);
            camPlaced = false; cameraBlock = -1;
        }

        static Label NewLabel(string text, float size)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false }; l.AddToClassList("music-stage-fume-text");
            var s = l.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.fontSize = size; s.whiteSpace = WhiteSpace.NoWrap; s.unityTextAlign = TextAnchor.MiddleLeft; s.width = StyleKeyword.Auto;
            StageFonts.Apply(l); return l;
        }

        // the sung layer is made when a line first becomes the one being sung
        void EnsureSung(Block b, in StageContext c)
        {
            if (b.sungClip != null) return;
            var data = c.document.lines[b.index]; double next = b.index + 1 < c.document.lines.Count ? c.document.lines[b.index + 1].start : double.PositiveInfinity;
            b.glyphs = MusicLyricUnits.Timeline(data, next, c.estimate, out _);
            if (b.glyphs.Count == 0) b.glyphs.Add(new LyricGlyph { text = data.text, start = data.start, end = double.IsInfinity(data.end) ? data.start + 3 : data.end });
            b.cumulative = new float[b.glyphs.Count + 1]; float total = 0;
            for (int i = 0; i < b.glyphs.Count; i++) { b.cumulative[i] = total; total += Advance(b.glyphs[i].text ?? ""); }
            b.cumulative[b.glyphs.Count] = total; b.totalAdvance = Mathf.Max(.01f, total);
            b.sungClip = new VisualElement { pickingMode = PickingMode.Ignore };
            var cs = b.sungClip.style; cs.position = Position.Absolute; cs.left = 0; cs.top = 0; cs.height = b.lineH; cs.width = 0; cs.overflow = Overflow.Hidden;
            b.sung = NewLabel(data.text.Trim(), b.font); b.sung.style.height = b.lineH; b.sungClip.Add(b.sung);
            b.holder.Insert(1, b.sungClip);
        }

        // ---- per frame
        public void Tick(in StageContext c)
        {
            var frame = root.parent ?? root;
            float width = float.IsNaN(frame.resolvedStyle.width) ? 0 : frame.resolvedStyle.width, height = float.IsNaN(frame.resolvedStyle.height) ? 0 : frame.resolvedStyle.height;
            root.style.height = height < 120 ? 460f : height; root.style.marginLeft = -48f; root.style.marginRight = -48f;
            float areaW = width < 120 ? 760f : width + 96f;
            if (!ReferenceEquals(c.document, shownDocument) || Mathf.Abs(areaW - shownWidth) > 24f || Mathf.Abs(height - shownHeight) > 40f || Mathf.Abs(c.fontScale - shownScale) > .01f ||
                c.estimate != shownEstimate || c.showTranslation != shownTranslation || c.calm != shownCalm)
            {
                shownDocument = c.document; shownWidth = areaW; shownHeight = height; shownScale = c.fontScale; shownEstimate = c.estimate; shownTranslation = c.showTranslation; shownCalm = c.calm;
                Layout(c, areaW, height);
            }
            if (blocks.Count == 0) return;
            float dt = Mathf.Clamp(c.dt, 0f, 1f / 20f), now = Time.realtimeSinceStartup;

            // the line the camera rests on: the one being sung, between lines the last one sung, before the first the first
            int centre = c.active;
            if (centre < 0) { for (int i = 0; i < c.document.lines.Count; i++) if (c.document.lines[i].start <= c.clock && byLine.ContainsKey(i)) centre = i; }
            if (centre < 0 || !byLine.ContainsKey(centre)) { foreach (var b0 in blocks) { centre = b0.index; break; } }
            if (!byLine.TryGetValue(centre, out var block)) return;
            EnsureSung(block, c);
            if (cameraBlock != centre)
            {
                if (camPlaced)
                {   // a line change: a quick retarget, and a pull-back when the next line is far from here
                    retargetAt = now; var from = new Vector2(camX, camY); var to = new Vector2(block.x + block.w * .5f, block.y + block.h * .5f);
                    flightDistance = Vector2.Distance(from, to) * camS / viewH; flightDuration = Mathf.Lerp(.5f, 1.1f, Mathf.Clamp01((flightDistance - .6f) / 2f));
                }
                cameraBlock = centre; activeBlock = centre;
            }

            // where in the line the sung character is, and the pale block over it
            var data = c.document.lines[centre]; float frac = 0f, cursorStart = 0f, cursorEnd = 0f; bool singing = false;
            if (block.glyphs != null)
            {
                int g = -1; for (int i = 0; i < block.glyphs.Count; i++) if (c.clock >= block.glyphs[i].start) g = i;
                if (g >= 0)
                {
                    var gl = block.glyphs[g]; float p = Mathf.Clamp01((float)((c.clock - gl.start) / Math.Max(.05, gl.end - gl.start)));
                    float a0 = block.cumulative[g] / block.totalAdvance, a1 = block.cumulative[g + 1] / block.totalAdvance;
                    frac = Mathf.Lerp(a0, a1, p); cursorStart = a0; cursorEnd = a1; singing = c.clock <= gl.end + .15 && c.active == centre;
                    if (c.clock > gl.end && g == block.glyphs.Count - 1) frac = 1f;
                }
            }
            float lineW = block.textW;
            block.sungClip.style.width = Mathf.Max(0f, frac * lineW);
            block.sung.style.color = Color.Lerp(Color.white, c.accent, .22f);
            if (singing && !c.calm)
            {
                cursor.style.display = DisplayStyle.Flex; cursor.style.left = block.x + cursorStart * lineW; cursor.style.top = block.y + block.lineH * .08f;
                cursor.style.width = Mathf.Max(block.font * .5f, (cursorEnd - cursorStart) * lineW); cursor.style.height = block.lineH * .84f;
                cursor.style.backgroundColor = new Color(.92f, .95f, 1f, .26f + .06f * Mathf.Sin(now * 9f));
            }
            else cursor.style.display = DisplayStyle.None;

            // the camera: closer for small type so the line you read is always about the same size on screen; centred when the line fits, following the character when not
            float targetScale = Mathf.Clamp((block.hero ? .13f : .10f) * viewH / block.font, .55f, 1.7f);
            float visible = viewW / targetScale, textWorld = lineW;
            float tx = textWorld <= visible * .86f ? block.x + textWorld * .5f : Mathf.Clamp(block.x + frac * textWorld, block.x + visible * .32f, block.x + textWorld - visible * .38f);
            float ty = block.y + block.lineH * .5f + (block.translation != null ? block.font * .22f : 0f);
            if (!camPlaced || c.calm) { camX = tx; camY = ty; camS = targetScale; camPlaced = true; }
            else
            {
                float since = now - retargetAt, boost = Mathf.Exp(-since / .7f);
                float rate = Mathf.Lerp(5.4f, 12.8f, boost);
                camX = Mathf.Lerp(camX, tx, 1f - Mathf.Exp(-dt * rate)); camY = Mathf.Lerp(camY, ty, 1f - Mathf.Exp(-dt * rate));
                camS = Mathf.Lerp(camS, targetScale, 1f - Mathf.Exp(-dt * 3.6f));
            }
            // a long flight pulls back in the middle and settles
            float bridge = 0f; { float t = Mathf.Clamp01((now - retargetAt) / flightDuration); if (!c.calm && t < 1f) bridge = Mathf.Sin(t * Mathf.PI) * Mathf.Clamp01((flightDistance - .5f) / 1.2f) * .42f; }
            float s = camS * (1f - bridge);
            float floatX = c.calm ? 0f : Mathf.Sin(now * .7f) * 3f / Mathf.Max(.3f, s), floatY = c.calm ? 0f : Mathf.Cos(now * .53f) * 2.4f / Mathf.Max(.3f, s);
            world.style.translate = new Translate(viewW * .5f - (camX + floatX) * s, viewH * .5f - (camY + floatY) * s);
            world.style.scale = new Scale(new Vector3(s, s, 1f));

            // type: sung lines a little brighter than lines to come; the line being sung brightest; blocks far outside the view are not drawn
            float left = camX - viewW * .5f / s - 200f, right = camX + viewW * .5f / s + 200f, top = camY - viewH * .5f / s - 200f, bottom = camY + viewH * .5f / s + 200f;
            Color unsungColor = new Color(.93f, .93f, .9f), activeColor = Color.Lerp(Color.white, c.accent, .15f), trColor = new Color(.78f, .82f, .68f);
            foreach (var b in blocks)
            {
                bool inView = b.x + b.w >= left && b.x <= right && b.y + b.h >= top && b.y <= bottom;
                if (inView != b.shown) { b.holder.style.display = inView ? DisplayStyle.Flex : DisplayStyle.None; b.shown = inView; }
                if (!inView) continue;
                float pass = b.index == centre ? 2f : b.index < centre ? 1f : 0f;
                if (!Mathf.Approximately(pass, b.shownPass) || pass == 2f)
                {
                    b.shownPass = pass; float a = pass == 2f ? .62f : pass == 1f ? .42f : .26f;
                    b.text.style.color = new Color(unsungColor.r, unsungColor.g, unsungColor.b, a * (b.hero ? 1.15f : 1f));
                    if (b.translation != null) b.translation.style.color = new Color(trColor.r, trColor.g, trColor.b, pass == 2f ? .95f : .38f);
                }
            }
        }

        void OnClick(ClickEvent e)
        {
            if (SeekLine == null || blocks.Count == 0) return;
            float s = camS; var p = e.localPosition; float wx = (p.x - viewW * .5f) / s + camX, wy = (p.y - viewH * .5f) / s + camY;
            Block hit = null; float bestDist = float.MaxValue;
            foreach (var b in blocks)
            {
                if (wx < b.x - b.font * .3f || wx > b.x + b.w + b.font * .3f || wy < b.y - b.font * .3f || wy > b.y + b.h + b.font * .3f) continue;
                float d = Mathf.Abs(wy - (b.y + b.h * .5f)); if (d < bestDist) { bestDist = d; hit = b; }
            }
            if (hit != null) SeekLine(hit.index);
        }
    }
}

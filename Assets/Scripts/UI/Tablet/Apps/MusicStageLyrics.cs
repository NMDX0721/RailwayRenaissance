using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// Stage host. It owns what every stage style shares, the way Folia's visualizer shell does: the previous and upcoming line and the
    /// translation around the stage. The lyric animation itself belongs to the selected <see cref="IStageStyle"/>, which only sees the
    /// per-frame <see cref="StageContext"/> (audio clock, line, tuning, audio bands).
    /// </summary>
    public sealed class MusicStageLyrics : VisualElement
    {
        readonly Label previous = new Label { enableRichText = false }, upcoming = new Label { enableRichText = false }, translation = new Label { enableRichText = false };
        IStageStyle stageStyle, leaving;
        float handover = 1; bool lastCalm;   // 0..1 progress of the cross-fade between two styles; 1 when none is running
        const float HandoverSeconds = .5f;
        MusicTimedDocument shownDocument; int shownLine = -2, shownRecent = -2; bool shownTranslation;

        public string StyleId => stageStyle?.Id;
        /// <summary>Set by the lyric view: seek the player to a line (a click on a line in an interactive style).</summary>
        public System.Action<int> LineSeek;

        public MusicStageLyrics()
        {
            AddToClassList("music-stage-lyrics");
            var face = StageFonts.Lyric(); if (face != null) style.unityFontDefinition = new FontDefinition { font = face };
            previous.AddToClassList("music-stage-previous"); upcoming.AddToClassList("music-stage-upcoming"); translation.AddToClassList("music-stage-translation");
            foreach (var label in new[] { previous, upcoming, translation }) label.pickingMode = PickingMode.Ignore;
            Select(StageStyles.Default);
        }

        /// <summary>Switch the stage look. The line is rebuilt in the new style on the next Tick.</summary>
        public void Select(string id)
        {
            id = StageStyles.Canonical(id); if (!StageStyles.Has(id)) id = StageStyles.Default;
            if (stageStyle != null && stageStyle.Id == id) return;
            // The old style stays on stage, frozen, and dissolves while the new one grows in; reduced motion cuts instead.
            EndHandover();
            var old = stageStyle;
            stageStyle = StageStyles.Create(id);
            if (stageStyle is IStageInteractive interactive) interactive.SeekLine = index => LineSeek?.Invoke(index);
            Clear();
            Add(previous); Add(stageStyle.Root); Add(translation); Add(upcoming);
            if (old != null && !lastCalm)
            {
                leaving = old; handover = 0;
                var root = leaving.Root; root.style.position = Position.Absolute; root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0; root.pickingMode = PickingMode.Ignore;
                Insert(IndexOf(stageStyle.Root), root);
                ApplyHandover();
            }
            shownDocument = null;   // the subtitle layer is refreshed on the next Tick, which also applies OwnsSubtitles
        }

        void EndHandover()
        {
            if (leaving != null) leaving.Root.RemoveFromHierarchy();
            leaving = null; handover = 1;
            if (stageStyle != null) { stageStyle.Root.style.opacity = StyleKeyword.Null; stageStyle.Root.style.scale = new StyleScale(StyleKeyword.Null); }
        }

        void ApplyHandover()
        {
            float t = handover * handover * (3 - 2 * handover);
            stageStyle.Root.style.opacity = t; stageStyle.Root.style.scale = new Scale(new Vector3(.96f + .04f * t, .96f + .04f * t, 1));
            if (leaving != null) { leaving.Root.style.opacity = 1 - t; leaving.Root.style.scale = new Scale(new Vector3(1 + .05f * t, 1 + .05f * t, 1)); }
        }

        /// <summary>Settings changed: rebuild the current line.</summary>
        public void Invalidate() => stageStyle?.Invalidate();

        public void Tick(MusicTimedDocument document, int active, double clock, float dt, bool calm, bool estimate, float fontScale,
            Color accent, float energy, bool showTranslation, StageTuning tuning, float low, float mid, float high, string title = null, float chorusLevel = 0)
        {
            lastCalm = calm;
            if (leaving != null)
            {
                handover = calm ? 1 : Mathf.Min(1, handover + dt / HandoverSeconds);
                if (handover >= 1) EndHandover(); else ApplyHandover();
            }
            // Folia keeps the last line's translation up through the small gaps between lines (its "recent completed line"); so do we.
            int recent = RecentCompleted(document, active, clock);
            if (!ReferenceEquals(document, shownDocument) || active != shownLine || recent != shownRecent || showTranslation != shownTranslation) RefreshSubtitles(document, active, recent, showTranslation);
            stageStyle.Tick(new StageContext
            {
                document = document, active = active, clock = clock, dt = dt, calm = calm, estimate = estimate, showTranslation = showTranslation,
                fontScale = fontScale, energy = Mathf.Clamp01(energy + chorusLevel * .2f), low = low, mid = mid, high = Mathf.Clamp01(high + chorusLevel * .45f), accent = accent, tuning = tuning, title = title
            });
        }

        // Only the last line that has ended counts, and only while no line is active (Folia: getRecentCompletedLine).
        static int RecentCompleted(MusicTimedDocument document, int active, double clock)
        {
            if (document == null || active >= 0) return -1;
            for (int i = document.lines.Count - 1; i >= 0; i--) if (clock > document.lines[i].end && !double.IsInfinity(document.lines[i].end)) return i;
            return -1;
        }

        // Marker lines ("//", "●●●", dashes) are timing placeholders, never text to show: a row needs at least one letter or digit in any script.
        static bool Readable(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (char c in text) if (char.IsLetterOrDigit(c)) return true;
            return false;
        }

        void RefreshSubtitles(MusicTimedDocument document, int active, int recent, bool showTranslation)
        {
            shownDocument = document; shownLine = active; shownRecent = recent; shownTranslation = showTranslation;
            // Some styles draw their own neighbouring lines and translation; the shared layer stays out of their way.
            var own = stageStyle.OwnsSubtitles ? DisplayStyle.None : DisplayStyle.Flex;
            previous.style.display = own; upcoming.style.display = own;
            if (stageStyle.OwnsSubtitles) { translation.style.display = DisplayStyle.None; return; }
            string Plain(int index) => document != null && index >= 0 && index < document.lines.Count ? document.lines[index].text : "";
            previous.text = Plain(active - 1);
            // Folia: the bottom subtitle is the translation of the active line, or of the line that just ended; the next line is only previewed there
            // when there is no translation to show.
            string subtitle = "";
            if (showTranslation && document != null)
            {
                int at = active >= 0 ? active : recent;
                if (at >= 0 && at < document.lines.Count && Readable(document.lines[at].translation) && Readable(document.lines[at].text)) subtitle = document.lines[at].translation;
            }
            string next = Plain(active < 0 ? 0 : active + 1);
            bool hasTranslation = subtitle.Length > 0;
            bool changed = translation.text != subtitle;
            translation.text = subtitle; translation.style.display = hasTranslation ? DisplayStyle.Flex : DisplayStyle.None;
            upcoming.text = Readable(next) ? next : ""; upcoming.style.display = !hasTranslation && upcoming.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (changed && hasTranslation) FadeIn(translation);
            if (!hasTranslation && upcoming.style.display.value == DisplayStyle.Flex && changed) FadeIn(upcoming);
            StageFonts.Apply(previous); StageFonts.Apply(upcoming); StageFonts.Apply(translation);
        }

        // A new subtitle slides up and fades in over 240 ms, like Folia's overlay.
        static void FadeIn(VisualElement label)
        {
            label.AddToClassList("music-sub-out");
            label.schedule.Execute(() => label.RemoveFromClassList("music-sub-out")).StartingIn(30);
        }
    }
}

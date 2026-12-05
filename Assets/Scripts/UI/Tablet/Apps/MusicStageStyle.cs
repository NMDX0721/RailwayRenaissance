using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>The per-style tunables Folia's classic style exposes; saved with the music library.</summary>
    public struct StageTuning
    {
        public int intensity;          // 0 calm, 1 normal, 2 chaotic: how wildly words are scattered
        public bool rotation;          // words tilt while waiting / after being sung
        public float breathing;        // 0..2 multiplier on the whole-line float
        public float spacing;          // 0..2 multiplier on the measured gap between words
        public bool legacyLayout;      // use the source words as they are, without semantic grouping

        public static StageTuning FromState(MusicLibraryState state) => new StageTuning
        {
            intensity = Mathf.Clamp(state.stageIntensity, 0, 2), rotation = state.stageRotation,
            breathing = Mathf.Clamp(state.stageBreathing, 0, 2), spacing = Mathf.Clamp(state.stageSpacing, 0, 2),
            legacyLayout = state.stageLegacyLayout
        };
    }

    /// <summary>Everything a stage style needs for one frame. Styles never read the player themselves, so they all follow the same clock.</summary>
    public struct StageContext
    {
        public MusicTimedDocument document;
        public int active;
        public double clock;
        public float dt;
        public bool calm, estimate, showTranslation;
        public float fontScale, energy, low, mid, high;
        public string title;
        public Color accent;
        public StageTuning tuning;
    }

    /// <summary>One lyric stage look (Folia calls these visualizer styles). The host owns the shared subtitle layer around it.</summary>
    public interface IStageStyle
    {
        string Id { get; }
        string Title { get; }
        /// <summary>True when the style draws its own previous / next line and translation, so the host hides its shared subtitle layer.</summary>
        bool OwnsSubtitles { get; }
        /// <summary>The element the host places on stage.</summary>
        VisualElement Root { get; }
        void Tick(in StageContext context);
        /// <summary>Drop the built line so the next Tick rebuilds it (settings changed, track changed).</summary>
        void Invalidate();
    }

    /// <summary>A style that takes input of its own: it asks the host to seek to a lyric line when the line is clicked.</summary>
    public interface IStageInteractive { System.Action<int> SeekLine { get; set; } }

    /// <summary>
    /// Lyric text uses the project's pixel font, set once on the lyric area. The pixel font has no Hangul, so a label that contains Korean takes
    /// the Sarasa font instead, as the lyric list does.
    /// </summary>
    public static class StageFonts
    {
        static Font hangul;

        public static Font Pixel() => RailwayRenaissance.UI.Tablet.TabletFonts.Pixel();

        /// <summary>The face of the lyrics themselves: a clean outline font (the pixel face turns kana and kanji into blocks at stage sizes).</summary>
        public static Font Lyric() => RailwayRenaissance.UI.Tablet.TabletFonts.UiBold();

        public static bool HasHangul(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value) if ((c >= '가' && c <= '힯') || (c >= 'ᄀ' && c <= 'ᇿ') || (c >= '㄰' && c <= '㆏')) return true;
            return false;
        }

        public static void Apply(Label label)
        {
            if (!HasHangul(label.text)) { label.style.unityFontDefinition = StyleKeyword.Null; return; }
            if (hangul == null) hangul = Resources.Load<Font>("Fonts/SarasaMonoSC-Regular");
            if (hangul != null) label.style.unityFontDefinition = new FontDefinition { font = hangul };
        }
    }

    public static class StageStyles
    {
        sealed class Entry { public string id, title; public Func<IStageStyle> create; public bool hidden; }
        static readonly List<Entry> entries = new List<Entry>
        {
            new Entry { id = "luminous", title = "流光", create = () => new MusicStageLuminous() },
            new Entry { id = "partita", title = "云阶", create = () => new MusicStagePartita() },
            new Entry { id = "tilt", title = "倾斜", create = () => new MusicStageTilt() },
            new Entry { id = "claddagh", title = "回环", create = () => new MusicStageCladdagh() },
            new Entry { id = "cadenza", title = "心象", create = () => new MusicStageCadenza() },
            new Entry { id = "cappella", title = "清唱", create = () => new MusicStageCappella() },
            new Entry { id = "interlock", title = "联锁", create = () => new MusicStageInterlock() },
            new Entry { id = "fume", title = "烟", create = () => new MusicStageFume() },
            new Entry { id = "still", title = "静读", create = () => new MusicStageStill(), hidden = true }
        };

        // "Still" is the same look as the plain 静读 lyric mode, so it is not offered twice: it stays creatable for old saves but is not listed.
        static readonly List<Entry> shown = entries.FindAll(e => !e.hidden);
        public const string Default = "luminous";
        public static int Count => shown.Count;
        public static string IdAt(int index) => shown[Mathf.Clamp(index, 0, shown.Count - 1)].id;
        /// <summary>Old ids a save may still hold, and the style that took each over ("pendolo" was renamed to "interlock" on 2026-12-05).</summary>
        public static string Canonical(string id) => id == "pendolo" ? "interlock" : id;
        public static int IndexOf(string id) { id = Canonical(id); return shown.FindIndex(e => e.id == id); }
        public static string Next(string id) { id = Canonical(id); int at = IndexOf(id); return shown[(at + 1) % shown.Count].id; }
        public static string TitleOf(string id) { id = Canonical(id); foreach (var e in entries) if (e.id == id) return e.title; return entries[0].title; }
        public static bool Has(string id) { id = Canonical(id); foreach (var e in entries) if (e.id == id) return true; return false; }
        public static IStageStyle Create(string id)
        {
            id = Canonical(id);
            foreach (var e in entries) if (e.id == id) return e.create();
            return entries[0].create();
        }
    }
}

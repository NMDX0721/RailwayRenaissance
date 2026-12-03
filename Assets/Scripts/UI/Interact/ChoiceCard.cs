using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.UI.Interact
{
    [Serializable]
    public sealed class ChoiceOption
    {
        public string id = "";        // written to the record when picked
        public string word = "";      // the attitude, two to four characters
        public string flag = "";      // story flag that must be true ("" = always open)
        public string lockReason = "";
    }

    // What the player has chosen or done, by id. Flow charts and later conditions read it. It is kept between sessions in PlayerPrefs and
    // copied into the numbered save slots by the save system.
    public static class InteractRecord
    {
        public const string Pref = "Interact.Records.v1";
        static readonly HashSet<string> done = new HashSet<string>();
        static bool loaded;
        public static event Action<string> Added;
        // batch runs (tests, reviews) leave the player's record alone unless they ask for persistence
        public static bool? PersistOverride;
        static bool Persist => PersistOverride ?? !Application.isBatchMode;

        static void Ensure()
        {
            if (loaded) return; loaded = true;
            if (Persist) foreach (var id in PlayerPrefs.GetString(Pref, "").Split('\n')) if (id.Length > 0) done.Add(id);
        }
        static void Write() { if (!Persist) return; PlayerPrefs.SetString(Pref, string.Join("\n", done)); PlayerPrefs.Save(); }

        public static void Add(string id) { Ensure(); if (!string.IsNullOrEmpty(id) && done.Add(id)) { Write(); Added?.Invoke(id); } }
        public static bool Has(string id) { Ensure(); return done.Contains(id); }
        public static IReadOnlyCollection<string> All { get { Ensure(); return done; } }
        public static void Load(IEnumerable<string> ids)
        {
            loaded = true; var next = ids != null ? new List<string>(ids) : new List<string>();      // copy first: the source may be this very set
            done.Clear(); foreach (var i in next) done.Add(i); Write();
        }
        public static void Clear() { loaded = true; done.Clear(); Write(); }
        // drop the copy in memory so that the next read comes from storage
        public static void Forget() { loaded = false; done.Clear(); }
    }

    // Two to four attitude words beside the speaker with a countdown bar. Number keys, click or touch. Running out is itself an answer:
    // onPick gets -1 and the scene goes on.
    public sealed class ChoiceCard : MonoBehaviour
    {
        // how locked options read the story flags; set once by whoever owns them
        public static Func<string, bool> FlagReader = flag => VNManager.Instance != null && VNManager.Instance.GetVariable(flag);

        static ChoiceCard current;
        VisualElement panel, bar; float share = 1f; readonly List<(VisualElement row, bool open, ChoiceOption option)> rows = new List<(VisualElement, bool, ChoiceOption)>();
        float seconds, left; Action<int> picked; int hot = -1; float age; readonly Spring[] lean = new Spring[4];
        public static bool Open => current != null;
        public static int AnsweredFrame { get; private set; } = -1;   // the key that answered is not also a view key

        public static ChoiceCard Show(string speaker, IReadOnlyList<ChoiceOption> options, float limitSeconds, Action<int> onPick)
        {
            Dismiss();
            current = new GameObject("Choice_Card").AddComponent<ChoiceCard>();
            current.Build(speaker, options, limitSeconds, onPick); return current;
        }

        public static void Dismiss()
        {
            if (current == null) return;
            current.panel?.RemoveFromHierarchy();
            if (Application.isPlaying) Destroy(current.gameObject); else DestroyImmediate(current.gameObject);
            current = null;
        }

        void Build(string speaker, IReadOnlyList<ChoiceOption> options, float limit, Action<int> onPick)
        {
            seconds = left = limit; picked = onPick;
            var sheet = InteractLayer.Sheet("choices", InteractLayer.Choices);
            panel = T.Absolute(); panel.style.left = Length.Percent(7f); panel.style.top = Length.Percent(30f); panel.style.width = 560f; panel.style.alignItems = Align.FlexEnd; sheet.Add(panel);
            if (!string.IsNullOrEmpty(speaker))
            {
                var s = T.Box(); s.style.alignItems = Align.FlexEnd; s.style.marginBottom = 18f; panel.Add(s);
                s.Add(T.Label(speaker, T.Body + 2, T.Accent, true)); var under = T.Streak(150f, 3f, true); under.style.marginTop = 4f; s.Add(under);
            }
            for (int i = 0; i < Mathf.Min(4, options.Count); i++)
            {
                var o = options[i]; bool open = string.IsNullOrEmpty(o.flag) || FlagReader(o.flag);
                var row = T.Row(); row.style.marginBottom = 14f; row.style.minHeight = 66f; row.style.minWidth = 360f; row.style.justifyContent = Justify.FlexEnd;
                row.style.marginRight = i * 30f; row.pickingMode = PickingMode.Position;          // the words cascade, one step further in each
                row.generateVisualContent += ctx =>
                {
                    if (!(row.userData is bool on) || !on) return;
                    float w = row.layout.width, h = row.layout.height;
                    T.Beam(ctx.painter2D, new Vector2(w - 62f, h - 4f), new Vector2(w * .06f, h - 4f), 4.5f, 1f, T.Accent, T.Fade(T.Accent2, 0f)); T.Node(ctx.painter2D, new Vector2(w - 62f, h - 4f), 3.4f, T.Accent);
                };
                var words = T.Box(); words.style.alignItems = Align.FlexEnd; row.Add(words);
                words.Add(T.Label(o.word, 40, open ? T.Text : T.TextMute, true));
                if (!open && !string.IsNullOrEmpty(o.lockReason)) words.Add(T.Label(o.lockReason, T.Small, T.TextMute));
                var key = T.Box(); key.style.width = 46f; key.style.height = 46f; key.style.marginLeft = 22f; key.style.alignItems = Align.Center; key.style.justifyContent = Justify.Center;
                key.generateVisualContent += ctx =>
                {
                    var c = new Vector2(23f, 23f); bool on = row.userData is bool v && v;
                    if (!open) { for (int a = 0; a < 10; a++) T.Ring(ctx.painter2D, c, 20f, T.TextMute, 2f, a * 36f, a * 36f + 20f); return; }
                    if (on) { T.Glow(ctx.painter2D, c, 20f, T.Accent, 1f); T.Orbit(ctx.painter2D, c, 28f, T.Accent2, -40f); }
                    T.Ring(ctx.painter2D, c, 20f, on ? T.Accent : T.Fade(T.Text, .75f), on ? 3.5f : 2f);
                };
                if (open) key.Add(T.Label((i + 1).ToString(), T.Title - 2, T.Text, true)); else key.Add(InteractGlyph.Make(InteractGesture.Lock, 20f, T.TextMute));
                row.Add(key);
                int index = i;
                row.RegisterCallback<PointerEnterEvent>(_ => Hover(index));
                row.RegisterCallback<PointerDownEvent>(_ => Pick(index));
                panel.Add(row); rows.Add((row, open, o));
            }
            Animate(0f, InteractEase.Instant);
            if (limit > 0f)
            {
                // a line of light that burns in from both ends
                bar = T.Box(); bar.style.width = 400f; bar.style.height = 12f; bar.style.marginTop = 6f; panel.Add(bar);
                bar.generateVisualContent += ctx =>
                {
                    var p = ctx.painter2D; var c = new Vector2(200f, 6f); float half = 200f * Mathf.Clamp01(share);
                    var colour = share < .3f ? T.Urgent : T.Text;
                    T.Poly(p, new[] { new Vector2(0f, 6f), new Vector2(400f, 6f) }, T.Fade(T.Text, .18f), 1.5f);
                    if (half > 1f) { T.Poly(p, new[] { c - new Vector2(half, 0), c + new Vector2(half, 0) }, colour, 4f); T.Glow(p, c - new Vector2(half, 0), 5f, colour, 1f); T.Glow(p, c + new Vector2(half, 0), 5f, colour, 1f); }
                };
            }
        }

        public void Hover(int index)
        {
            if (panel == null) return;
            hot = index;
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].row.userData = i == hot && rows[i].open; rows[i].row.MarkDirtyRepaint(); foreach (var part in rows[i].row.Children()) part.MarkDirtyRepaint();
            }
            Animate(0f, !isActiveAndEnabled);
        }

        // the words fly in one after another; the one under the pointer leans out and grows on a spring
        void Animate(float dt, bool still)
        {
            age += dt;
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i == hot && rows[i].open; var row = rows[i].row;
                lean[i].Step(on ? 1f : 0f, still ? 0f : Mathf.Max(dt, 1e-4f), 4f, .52f);
                float t = still ? 1f : InteractEase.Stagger(age, i, .07f, .42f);
                row.style.opacity = t;
                row.style.translate = new Translate((1f - InteractEase.Back(t)) * -120f - 20f * lean[i].value, 0f);
                row.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(50f));
                row.style.scale = new Scale(Vector2.one * (1f + .08f * lean[i].value));
                if (on) foreach (var part in row.Children()) part.MarkDirtyRepaint();
            }
        }

        // after an answer the card does not vanish: the chosen word swells and drifts off, the others fall back
        void Leave(int chosen)
        {
            var ghost = panel; panel = null; if (ghost == null) return;
            if (InteractEase.Instant || !Application.isPlaying) { ghost.RemoveFromHierarchy(); return; }
            var list = new List<VisualElement>(); foreach (var r in rows) { r.row.pickingMode = PickingMode.Ignore; list.Add(r.row); }
            float start = Time.realtimeSinceStartup;
            ghost.schedule.Execute(() =>
            {
                float t = (Time.realtimeSinceStartup - start) / .55f;
                if (t >= 1f) { ghost.RemoveFromHierarchy(); return; }
                float e = InteractEase.Out(t);
                for (int i = 0; i < list.Count; i++)
                {
                    bool mine = i == chosen;
                    list[i].style.opacity = mine ? 1f - t * t * t : Mathf.Max(0f, 1f - t * 2.6f);
                    list[i].style.translate = new Translate(mine ? -20f - 46f * e : -70f * e, 0f);
                    list[i].style.scale = new Scale(Vector2.one * (mine ? 1.08f + .22f * e : 1f - .12f * e));
                }
                for (int i = 0; i < ghost.childCount; i++) { var child = ghost[i]; if (!list.Contains(child)) child.style.opacity = Mathf.Max(0f, 1f - t * 3f); }
            }).Every(16).Until(() => ghost.panel == null);
        }

        // review captures: show the clock part way down
        public void SetRemaining(float part) { left = seconds * part; share = part; bar?.MarkDirtyRepaint(); }

        public void Pick(int index)
        {
            if (panel == null) return;
            if (index >= 0 && (index >= rows.Count || !rows[index].open)) return;
            if (index >= 0) InteractRecord.Add(rows[index].option.id);
            AnsweredFrame = Time.frameCount; var done = picked; Leave(index); Dismiss(); done?.Invoke(index);
        }

        void Update()
        {
            Animate(Mathf.Min(Time.unscaledDeltaTime, .05f), InteractEase.Instant);
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) { Pick(0); return; }
                if (keys.digit2Key.wasPressedThisFrame) { Pick(1); return; }
                if (keys.digit3Key.wasPressedThisFrame) { Pick(2); return; }
                if (keys.digit4Key.wasPressedThisFrame) { Pick(3); return; }
            }
            if (seconds <= 0f) return;
            left -= Time.unscaledDeltaTime;
            share = Mathf.Clamp01(left / seconds); bar?.MarkDirtyRepaint();
            if (left <= 0f) Pick(-1);
        }
    }
}

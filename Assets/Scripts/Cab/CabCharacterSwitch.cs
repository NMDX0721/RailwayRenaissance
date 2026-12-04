using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // The bottom left corner: a card of glass with a face for everyone who can be played. The one being played stands larger inside a
    // ring of light; under each face a bead shows what they are doing. Click a card, or press C, to change over: the picture dips for
    // a moment and comes back through the other pair of eyes, where they were last left.
    public sealed class CabCharacterSwitch : MonoBehaviour
    {
        const float Big = 112f, Small = 82f, Face = 40f, Bead = 34f, Out = .16f, In = .32f;

        sealed class Card
        {
            public CrewRole role; public VisualElement box, face, rim, bead; public CrewPortrait portrait; public Label name;
            public float grow; public Icon shown;
        }

        readonly List<Card> cards = new List<Card>();
        AtoCameraViews views; VisualElement sheet, row, veil; CrewRole wanted, playing; float dip = -1f, named;
        public bool Hovered { get; private set; }
        public int Cards => cards.Count;

        void Start() => views = GetComponent<AtoCameraViews>();

        void Build()
        {
            if (sheet != null && sheet.panel != null && row.parent == sheet) return;
            sheet = InteractLayer.Sheet("characters", InteractLayer.Hud); sheet.Clear(); cards.Clear(); playing = null;
            row = T.Row(); row.style.position = Position.Absolute; row.style.left = 28f; row.style.bottom = 40f; row.style.alignItems = Align.FlexEnd; sheet.Add(row);
            row.pickingMode = PickingMode.Position;
            row.RegisterCallback<PointerEnterEvent>(_ => Hovered = true);
            row.RegisterCallback<PointerLeaveEvent>(_ => Hovered = false);
            foreach (var role in CrewRoster.All)
            {
                if (!role.unlocked()) continue;
                if (cards.Count > 0) row.Add(Link());
                var card = new Card { role = role };
                card.box = InteractGlass.Dress(T.Box(), 24f, 1f, true, 6f); card.box.pickingMode = PickingMode.Position; card.box.style.flexShrink = 0; row.Add(card.box);
                card.face = T.Absolute(); card.face.style.right = StyleKeyword.Auto; card.face.style.bottom = StyleKeyword.Auto; card.face.style.width = Face * 2f; card.face.style.height = Face * 2f; card.box.Add(card.face);
                var made = role.face(Face); card.portrait = made as CrewPortrait; card.face.Add(made);
                card.rim = T.Fill(); card.box.Add(card.rim); var mine = card;
                card.rim.generateVisualContent += ctx => Rim(ctx.painter2D, mine);
                card.bead = T.Absolute(); card.bead.style.right = StyleKeyword.Auto; card.bead.style.width = Bead; card.bead.style.height = Bead; card.bead.style.bottom = -Bead * .5f; card.box.Add(card.bead);
                card.bead.generateVisualContent += ctx => Mark(ctx.painter2D, mine);
                string name = gameObject.scene.name == AtoLineLauncher.PrimarySceneName && role == CrewRoster.All[0] ? "林彪悍" : role.name;
                card.name = T.Label(name, T.Small, T.Text, true); card.name.style.position = Position.Absolute; card.name.style.left = -20f; card.name.style.right = -20f; card.name.style.top = -28f; card.name.style.unityTextAlign = TextAnchor.MiddleCenter; card.box.Add(card.name);
                card.box.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); Request(mine.role); });
                InteractPanel.Pressable(card.box);
                cards.Add(card);
            }
            veil = T.Fill(); veil.pickingMode = PickingMode.Ignore; veil.style.display = DisplayStyle.None; sheet.Insert(0, veil);
        }

        // the bead between two cards: two arrows chasing each other round the key that does the same
        VisualElement Link()
        {
            var link = T.Box(); link.style.width = 44f; link.style.height = 44f; link.style.marginLeft = -3f; link.style.marginRight = -3f; link.style.marginBottom = Small * .5f - 22f; link.style.flexShrink = 0;
            link.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(22f, 22f); p.lineCap = LineCap.Round; p.strokeColor = T.Fade(T.Text, .8f); p.lineWidth = 2f;
                for (int i = 0; i < 2; i++)
                {
                    float from = -150f + i * 180f, to = from + 118f;
                    p.BeginPath(); p.Arc(c, 17f, from, to); p.Stroke();
                    float a = to * Mathf.Deg2Rad; var tip = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 17f;
                    var along = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)); var across = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    p.fillColor = T.Fade(T.Text, .9f); p.BeginPath(); p.MoveTo(tip + along * 6f); p.LineTo(tip + across * 4f); p.LineTo(tip - across * 4f); p.ClosePath(); p.Fill();
                }
            };
            var key = T.Label("C", T.Small, T.Accent, true); key.style.position = Position.Absolute; key.style.left = 0; key.style.right = 0; key.style.top = 11f; key.style.unityTextAlign = TextAnchor.MiddleCenter; link.Add(key);
            return link;
        }

        static void Rim(Painter2D p, Card card)
        {
            if (card.grow <= .02f) return;
            float size = Mathf.Lerp(Small, Big, card.grow);
            void Frame(float inset, Color colour, float width)
            {
                float r = 24f - inset, a = inset, b = size - inset;
                p.strokeColor = colour; p.lineWidth = width; p.BeginPath(); p.MoveTo(new Vector2(a + r, a));
                p.ArcTo(new Vector2(b, a), new Vector2(b, b), r); p.ArcTo(new Vector2(b, b), new Vector2(a, b), r);
                p.ArcTo(new Vector2(a, b), new Vector2(a, a), r); p.ArcTo(new Vector2(a, a), new Vector2(b, a), r); p.ClosePath(); p.Stroke();
            }
            Frame(1f, T.Fade(T.Accent, .22f * card.grow), 7f); Frame(1.5f, T.Fade(T.Accent, card.grow), 2.4f);
        }

        void Mark(Painter2D p, Card card)
        {
            var c = Vector2.one * Bead * .5f; bool on = card.role == playing;
            if (on) T.Glow(p, c, Bead * .5f, T.Accent, .8f);
            T.Disc(p, c, Bead * .45f, on ? T.Accent : T.Fade(T.Text, .78f));
            InteractIcon.Draw(p, c, Bead * .27f, card.shown, T.Edge, 2f);
        }

        // true while nothing else holds the screen
        bool Free => views != null && views.enabled && !views.WorldWalkSuspended && !ChoiceCard.Open && !FlowChartView.Open && !InteractPanel.ModalShown && !GangwayWormholeFX.CameraLocked;

        public void Request(CrewRole role)
        {
            if (!Free || CabGaugeZoom.Active || dip >= 0f || role == null || role.Owns(views.Current)) return;
            wanted = role; dip = 0f;
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && views != null && keys.cKey.wasPressedThisFrame) Request(CrewRoster.After(CrewRoster.Of(views.Current)));
        }

        void LateUpdate()
        {
            if (views == null || !Application.isPlaying) return;
            Build();
            bool show = Free || dip >= 0f;
            row.style.display = show ? DisplayStyle.Flex : DisplayStyle.None; if (!show) Hovered = false;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (dip >= 0f)
            {
                float before = dip; dip += dt;
                if (before < Out && dip >= Out) views.Switch(wanted);
                float a = dip < Out ? dip / Out : 1f - Mathf.Clamp01((dip - Out) / In);
                veil.style.display = DisplayStyle.Flex; veil.style.backgroundColor = new Color(.02f, .03f, .08f, Mathf.SmoothStep(0f, 1f, a));
                if (dip >= Out + In) { dip = -1f; veil.style.display = DisplayStyle.None; }
            }
            var now = CrewRoster.Of(views.Current);
            if (now != playing) { playing = now; named = Time.unscaledTime + 2.4f; foreach (var card in cards) card.bead.MarkDirtyRepaint(); }
            foreach (var card in cards)
            {
                bool on = card.role == playing;
                card.grow = Mathf.MoveTowards(card.grow, on ? 1f : 0f, dt * 6f);
                Lay(card, on && (Time.unscaledTime < named || Hovered) || !on && Hovered);
            }
        }

        void Lay(Card card, bool naming)
        {
            float size = Mathf.Lerp(Small, Big, Mathf.SmoothStep(0f, 1f, card.grow));
            card.box.style.width = size; card.box.style.height = size;
            card.face.style.left = size * .5f - Face; card.face.style.top = size * .5f - Face;
            card.face.style.scale = new Scale(Vector2.one * (size / Big * 1.08f)); card.face.style.opacity = Mathf.Lerp(.62f, 1f, card.grow);
            card.bead.style.left = size * .5f - Bead * .5f;
            card.name.style.opacity = naming ? 1f : 0f;
            card.bead.style.display = card.role == playing ? DisplayStyle.Flex : DisplayStyle.None;     // only the one being played is doing anything to report
            var doing = card.role.doing(views);
            if (doing != card.shown) { card.shown = doing; card.bead.MarkDirtyRepaint(); }
            card.portrait?.Sync();
            card.rim.MarkDirtyRepaint(); card.bead.MarkDirtyRepaint();
        }

        // review captures: the cards as they stand while this view's character is being played
        public void Preview(int view)
        {
            if (views == null) views = GetComponent<AtoCameraViews>();
            Build(); playing = CrewRoster.Of(view);
            foreach (var card in cards) { card.grow = card.role == playing ? 1f : 0f; Lay(card, card.role == playing); }
        }

        void OnDisable() { sheet?.Clear(); sheet = null; cards.Clear(); dip = -1f; Hovered = false; }
    }
}

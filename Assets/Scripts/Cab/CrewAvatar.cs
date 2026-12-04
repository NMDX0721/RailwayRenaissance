using System.Collections.Generic;
using System.Globalization;
using System.Text;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.UI.Tablet.Account;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // The face on the work badge: the tablet account's avatar (its own picture or preset), one of the ready sketches, or one the player draws.
    public static class CrewAvatar
    {
        public const int Conductor = 0, Spectacles = 1, Mouse = 2, Drawn = 3, Account = 4;
        const string KindKey = "Crew.Avatar.Kind.v1", StrokeKey = "Crew.Avatar.Strokes.v1";
        static List<List<Vector2>> strokes;
        static CrewAvatar() => AccountService.Changed += () => Version++;
        public static int Version { get; private set; }

        // the account's avatar unless the player has chosen a sketch; without an account, the conductor
        public static int Kind
        {
            get { int k = PlayerPrefs.GetInt(KindKey, Account); return k == Account && !AccountService.IsRegistered ? Conductor : k; }
            set { PlayerPrefs.SetInt(KindKey, value); PlayerPrefs.Save(); Version++; }
        }

        // the player's own sketch, points in -1..1 across the round frame
        public static List<List<Vector2>> Strokes
        {
            get
            {
                if (strokes != null) return strokes;
                strokes = new List<List<Vector2>>();
                foreach (var line in PlayerPrefs.GetString(StrokeKey, "").Split(';'))
                {
                    var points = new List<Vector2>();
                    foreach (var pair in line.Split(' '))
                    {
                        var xy = pair.Split(',');
                        if (xy.Length == 2 && float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) points.Add(new Vector2(x, y));
                    }
                    if (points.Count > 0) strokes.Add(points);
                }
                return strokes;
            }
        }

        public static void SaveStrokes()
        {
            var text = new StringBuilder();
            foreach (var line in Strokes)
            {
                foreach (var p in line) text.Append(p.x.ToString("F3", CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("F3", CultureInfo.InvariantCulture)).Append(' ');
                text.Append(';');
            }
            PlayerPrefs.SetString(StrokeKey, text.ToString()); PlayerPrefs.Save(); Version++;
        }
    }

    // a round portrait of whatever CrewAvatar holds
    public sealed class CrewPortrait : VisualElement
    {
        static readonly Color Paper = new Color(.95f, .97f, 1f, .96f), Ink = new Color(.10f, .16f, .32f, 1f);
        readonly float radius; readonly VisualElement account; int version = -1, shownKind = -1;
        readonly int? always; readonly Color paper;       // a character's own face, whatever the badge shows
        int Kind => always ?? CrewAvatar.Kind;

        public CrewPortrait(float radius, int? kind = null, Color? ground = null)
        {
            always = kind; paper = ground ?? Paper;
            this.radius = radius; pickingMode = PickingMode.Ignore; style.position = Position.Absolute; style.width = radius * 2f; style.height = radius * 2f;
            generateVisualContent += Paint;
            account = new VisualElement { pickingMode = PickingMode.Ignore }; Add(account);
            Sync();
        }

        public void Sync()
        {
            int kind = Kind;
            if (version == CrewAvatar.Version && shownKind == kind) return;
            version = CrewAvatar.Version; shownKind = kind;
            account.style.display = kind == CrewAvatar.Account ? DisplayStyle.Flex : DisplayStyle.None;
            if (kind == CrewAvatar.Account)
            {
                TabletAvatar.Decorate(account, AccountService.Profile, radius * 2f);
                // the round corners already shape the disc and the picture; clipping on top of them shows as a bare white circle in the built game
                account.style.overflow = Overflow.Visible;
            }
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = Vector2.one * radius; int kind = Kind;
            if (kind == CrewAvatar.Account) return;
            T.Disc(p, c, radius, paper);
            float pen = Mathf.Max(1.6f, radius * .05f);
            Vector2 At(float x, float y) => c + new Vector2(x, y) * radius;
            void Line(params float[] xy)
            {
                p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.strokeColor = Ink; p.lineWidth = pen; p.BeginPath(); p.MoveTo(At(xy[0], xy[1]));
                for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(At(xy[i], xy[i + 1]));
                p.Stroke();
            }
            void Round(float x, float y, float r, float from = 0f, float to = 360f)
            {
                p.lineCap = LineCap.Round; p.strokeColor = Ink; p.lineWidth = pen; p.BeginPath(); p.Arc(At(x, y), r * radius, from, to); p.Stroke();
            }
            void Dot(float x, float y, float r) => T.Disc(p, At(x, y), r * radius, Ink);

            if (kind == CrewAvatar.Drawn)
            {
                var drawn = CrewAvatar.Strokes;
                if (drawn.Count == 0) { Line(-.22f, .22f, .26f, -.26f, .36f, -.16f, -.12f, .32f, -.28f, .38f, -.22f, .22f); return; }     // a waiting pencil
                foreach (var s in drawn)
                {
                    if (s.Count == 1) { Dot(s[0].x, s[0].y, .035f); continue; }
                    p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.strokeColor = Ink; p.lineWidth = pen; p.BeginPath(); p.MoveTo(At(s[0].x, s[0].y));
                    for (int i = 1; i < s.Count; i++) p.LineTo(At(s[i].x, s[i].y));
                    p.Stroke();
                }
                return;
            }
            if (kind == CrewAvatar.Mouse)
            {
                Round(-.40f, -.34f, .26f, 100f, 350f); Round(.40f, -.34f, .26f, 190f, 440f); Round(0f, .10f, .44f);
                Dot(-.17f, .02f, .055f); Dot(.17f, .02f, .055f); Dot(0f, .24f, .075f);
                Line(-.18f, .26f, -.62f, .18f); Line(-.18f, .33f, -.60f, .40f); Line(.18f, .26f, .62f, .18f); Line(.18f, .33f, .60f, .40f);
                Round(0f, .30f, .10f, 30f, 150f);
                return;
            }
            // head and shoulders shared by the two people
            Round(0f, -.02f, .40f, kind == CrewAvatar.Conductor ? -10f : 0f, kind == CrewAvatar.Conductor ? 190f : 360f);
            Line(-.62f, .76f, -.46f, .52f, -.18f, .42f); Line(.62f, .76f, .46f, .52f, .18f, .42f); Line(-.18f, .42f, 0f, .60f, .18f, .42f);
            Round(0f, .12f, .15f, 35f, 145f);
            if (kind == CrewAvatar.Conductor)
            {
                Line(-.44f, -.16f, -.40f, -.46f, -.22f, -.60f, .22f, -.60f, .40f, -.46f, .44f, -.16f, -.44f, -.16f);
                Line(-.42f, -.30f, .42f, -.30f); Line(-.50f, -.12f, .50f, -.12f); Dot(0f, -.45f, .07f);
                Dot(-.15f, .02f, .05f); Dot(.15f, .02f, .05f);
            }
            else
            {
                Line(-.40f, -.05f, -.34f, -.36f, -.10f, -.46f, .02f, -.30f, .10f, -.46f, .34f, -.36f, .40f, -.05f);
                Round(-.17f, -.02f, .13f); Round(.17f, -.02f, .13f); Line(-.04f, -.04f, .04f, -.04f); Dot(-.17f, -.02f, .035f); Dot(.17f, -.02f, .035f);
            }
        }
    }
}

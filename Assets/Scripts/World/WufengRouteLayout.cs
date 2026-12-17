#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace RailwayRenaissance.World.VillageDraft
{
    // Pure S/R/Y topology, independent of Unity. Run review/LayoutProof.cs against the control sheet.
    public static class WufengRouteLayout
    {
        public readonly struct Point
        {
            public readonly float S, R, Y;
            public Point(float s, float r, float y) { S = s; R = r; Y = y; }
        }

        public readonly struct Section
        {
            public readonly Point C;
            public readonly float Width;
            public Section(float s, float r, float y, float width)
            {
                C = new Point(s, r, y);
                Width = width;
            }
            public Point Inside => new Point(C.S, C.R - Width * .5f, C.Y);
            public Point Outside => new Point(C.S, C.R + Width * .5f, C.Y);
        }

        // A is an existing route, not a new deck. S starts at the last existing stair.
        // No V (vehicle) rows are constructed. Elevations are absolute, not added to the rail.
        public static readonly Section[] Approach =
        {
            new Section(9.0f, 6.1f, -0.811222f, 3.07f), // A01 月台侧巷起点
            new Section(9.0f, 13.5f, -0.801222f, 3.07f), // A02 侧巷末端
            new Section(9.0f, 17.0f, -0.809222f, 4.4f), // A03 上站前街
            new Section(12.75f, 17.0f, -0.809222f, 2.0f), // A04 实训间外转弯
            new Section(12.75f, 19.2f, -0.783222f, 2.0f), // A05 坡顶前
            new Section(12.75f, 20.4f, -0.783222f, 2.0f), // A06 上平台
            new Section(14.5f, 20.4f, -0.783222f, 2.0f), // A07 坡顶起点
        };
        public static readonly Section[] Path =
        {
            new Section(14.5f, 20.4f, -0.783222f, 2.0f), // P01 缓坡起点
            new Section(32.0f, 20.4f, -1.44f, 2.0f), // P02 坡脚
            new Section(35.0f, 20.4f, -1.44f, 2.0f), // P03 合流台出口
            new Section(48.0f, 18.8f, -1.605f, 2.0f), // P04 院落入口前
            new Section(70.0f, 18.8f, -1.61f, 2.0f), // P05 近村节点
            new Section(95.0f, 18.6f, -1.63f, 2.0f), // P06 谷段中点
            new Section(120.0f, 18.8f, -1.58f, 2.0f), // P07 谷段出口
            new Section(145.0f, 19.1f, -1.52f, 2.0f), // P08 分流提醒
            new Section(165.0f, 19.7f, -1.42f, 2.0f), // P09 绕宅起点
            new Section(182.3f, 19.7f, -1.381222f, 2.0f), // P10 村道近边
        };
        public static readonly Section[] Stairs =
        {
            new Section(17.5f, 17.0f, -1.531222f, 4.4f), // S01 原阶梯末级
            new Section(19.5f, 17.0f, -1.531222f, 4.4f), // S02 阶下停步台
            new Section(25.0f, 17.0f, -1.49f, 2.0f), // S03 收窄后
            new Section(32.0f, 17.0f, -1.44f, 2.0f), // S04 与缓坡合流
        };
        public static readonly (string name, float s)[] Docks =
        {
            ("WF_Dock_H01", 67f), ("WF_Dock_H02", 87f), ("WF_Dock_V01", 102f),
            ("WF_Dock_H03", 118f), ("WF_Dock_T01", 138f)
        };

        // Maintain the specified transverse clearance perpendicular to the path, even at the short diagonal.
        static float SlopeR(int i) => (Path[i + 1].C.R - Path[i].C.R) / (Path[i + 1].C.S - Path[i].C.S);
        static Section Cross(int i)
        {
            var p = Path[i];
            float slope = Math.Max(i == 0 ? 0f : Math.Abs(SlopeR(i - 1)),
                                   i + 1 == Path.Length ? 0f : Math.Abs(SlopeR(i)));
            return new Section(p.C.S, p.C.R, p.C.Y, p.Width * (float)Math.Sqrt(1.0 + slope * slope));
        }

        static float Blend(float a, float b, float f) => a + (b - a) * f;
        public static Section At(float s)
        {
            if (!(s >= Path[0].C.S && s <= Path[Path.Length - 1].C.S))
                throw new ArgumentOutOfRangeException(nameof(s));
            for (int i = 1; i < Path.Length; i++)
            {
                var b = Cross(i);
                if (s > b.C.S) continue;
                if (s == b.C.S) return b;
                var a = Cross(i - 1);
                float f = (s - a.C.S) / (b.C.S - a.C.S);
                return new Section(s, Blend(a.C.R, b.C.R, f), Blend(a.C.Y, b.C.Y, f), Blend(a.Width, b.Width, f));
            }
            throw new InvalidOperationException("Invalid route section ordering.");
        }

        public sealed class Deck
        {
            public readonly List<Point> Vertices = new List<Point>();
            public readonly List<int> Indices = new List<int>();
            readonly Dictionary<(float, float, float), int> ids = new Dictionary<(float, float, float), int>();
            // Only single-use edges remain. The render-only skirt must not form ridges inside the deck.
            public readonly HashSet<(int from, int to)> Boundary = new HashSet<(int, int)>();
            int Vertex(Point p)
            {
                var k = (p.S, p.R, p.Y);
                if (ids.TryGetValue(k, out int i)) return i;
                ids.Add(k, Vertices.Count);
                Vertices.Add(p);
                return Vertices.Count - 1;
            }
            void Edge(int a, int b)
            {
                if (!Boundary.Remove((b, a)) && !Boundary.Add((a, b)))
                    throw new InvalidOperationException("Duplicated deck edge.");
            }
            void Triangle(int a, int b, int c)
            {
                Indices.Add(a); Indices.Add(b); Indices.Add(c);
                Edge(a, b); Edge(b, c); Edge(c, a);
            }
            public void Strip(Section a, Section b)
            {
                int i = Vertex(a.Inside), j = Vertex(a.Outside), k = Vertex(b.Outside), l = Vertex(b.Inside);
                Triangle(i, j, k);
                Triangle(i, k, l);
            }
            public void Landing(Point center, params Point[] rim)
            {
                int c = Vertex(center);
                for (int i = 0; i < rim.Length; ++i)
                    Triangle(c, Vertex(rim[i]), Vertex(rim[(i + 1) % rim.Length]));
            }
            // Local overlays only at the three curb crossings. Never rebuild the existing street.
            public void Lip(float s, float r0, float y0, float r1, float y1)
            {
                int i = Vertex(new Point(s - 1f, r0, y0)), j = Vertex(new Point(s - 1f, r1, y1));
                int k = Vertex(new Point(s + 1f, r1, y1)), l = Vertex(new Point(s + 1f, r0, y0));
                Triangle(i, j, k);
                Triangle(i, k, l);
            }
        }

        public static Deck Build()
        {
            var deck = new Deck();
            var upper = Cross(0);
            float y = upper.C.Y;
            var seam = new Point(14.5f, 20.46f, y);
            // A06 fills only the missing return behind the outside sidewalk. Split the common edge at R20.46.
            deck.Landing(new Point(13f, 21f, y),
                new Point(11.6f, 20.46f, y), new Point(11.6f, 21.6f, y), new Point(14.5f, 21.6f, y),
                upper.Outside, seam);
            var rampEnd = Cross(1);
            var start = At(15.5f);
            deck.Landing(At(15f).C, upper.Inside, seam, upper.Outside, start.Outside, start.Inside);
            deck.Strip(start, rampEnd);

            for (int i = 1; i < Stairs.Length; ++i) deck.Strip(Stairs[i - 1], Stairs[i]);
            var lower = Stairs[Stairs.Length - 1];
            var exit = Cross(2);
            // One common platform, not a pair of overlapping stair and slope colliders.
            deck.Landing(new Point(33.5f, 18.7f, exit.C.Y),
                lower.Inside, lower.Outside, rampEnd.Inside, rampEnd.Outside, exit.Outside, exit.Inside,
                new Point(exit.C.S, lower.Inside.R, exit.C.Y));
            for (int i = 3; i < Path.Length; ++i) deck.Strip(Cross(i - 1), Cross(i));

            // PaverA (+2 mm) to PaverB (+28 mm) is higher than the mouse's 22.1 mm allowance.
            // The small 2 mm bias at the low end prevents coplanar flicker; the high end meets the curb.
            deck.Lip(9f, 13f, Approach[1].C.Y + .002f, 13.54f, y);
            deck.Lip(9f, 14.8f, y, 15.5f, Approach[2].C.Y + .002f);
            deck.Lip(12.75f, 18.5f, Approach[3].C.Y + .002f, 19.2f, y);
            return deck;
        }
    }
}
#endif

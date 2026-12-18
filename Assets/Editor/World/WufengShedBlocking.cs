// PR #34 (d0c225d), EP01 vehicle-bay rehearsal. Editor only; deliberately no Unity or save dependencies.
using System;
using System.Collections.Generic;

namespace RailwayRenaissance.World.EditorTools
{
    internal static class WufengShedBlocking
    {
        // Shed-local metres. NF-5K proxy faces +Z. Only the body envelope, not fittings, is measured.
        internal const float Floor = .22f, Nose = 2f, Tail = Nose - 18.15f, HalfCar = 1.45f;
        internal const float Stand = .38f, Squeeze = .29f, Skin = .012f;
        internal const float Radius = .42f, HeightTolerance = .2f;
        internal const float HalfDeck = 3.30f, MinZ = -17.55f, MaxZ = 9.05f;
        internal const float LaneX = -1.7875f;
        internal readonly struct Pt
        {
            public readonly float X, Z;
            public Pt(float x, float z) { X = x; Z = z; }
            public float Distance(Pt p) => (float)Math.Sqrt((X - p.X) * (X - p.X) + (Z - p.Z) * (Z - p.Z));
            public Pt Towards(Pt p, float d)
            {
                float span = Distance(p);
                if (d >= span || span < .00001f) return p;
                return new Pt(X + (p.X - X) * d / span, Z + (p.Z - Z) * d / span);
            }
        }

        // Conservative, axis-aligned footprints; the three drums are bounded as squares.
        internal readonly struct Block
        {
            public readonly string Id;
            public readonly float X, Z, W, L, Height;
            public Block(string id, float x, float z, float w, float l, float h)
            { Id = id; X = x; Z = z; W = w; L = l; Height = h; }
            public float Distance(Pt p)
            {
                float dx = Math.Max(Math.Abs(p.X - X) - W / 2, 0);
                float dz = Math.Max(Math.Abs(p.Z - Z) - L / 2, 0);
                return (float)Math.Sqrt(dx * dx + dz * dz);
            }
        }

        internal static readonly Block[] Obstacles =
        {
            new Block("NF5K_BodyEnvelope", 0, (Nose+Tail)/2, HalfCar*2, Nose-Tail, 3.45f),
            new Block("Shed_Wall", -3.30f, 0, .36f, 18, 4.74f),
            new Block("Shed_Workbench", -2.55f, -2.40f, .85f, 3.40f, .72f),
            new Block("Shed_Drum1", -2.55f, 3.40f, .58f, .58f, .90f),
            new Block("Shed_Drum2", -2.55f, 4.20f, .58f, .58f, .90f),
            new Block("Shed_Drum3", -1.85f, 3.80f, .58f, .58f, .90f),
            new Block("Shed_Post1", 3.12f, -8.20f, .42f, .42f, 4.75f),
            new Block("Shed_Post2", 3.12f, -2.75f, .42f, .42f, 4.75f),
            new Block("Shed_Post3", 3.12f,  2.75f, .42f, .42f, 4.75f),
            new Block("Shed_Post4", 3.12f,  8.20f, .42f, .42f, 4.75f),
            new Block("Bin", -2.78f, -4.65f, .40f, .40f, .52f),
            new Block("Zhang_Mark", 1.10f, 3.56f, .46f, .46f, 1.70f),
            new Block("Xingning_Mark", -2.85f, -5.75f, .42f, .42f, 1.52f)
        };

        internal static float Clearance(Pt p)
        {
            float d = Math.Min(HalfDeck - Math.Abs(p.X), Math.Min(p.Z - MinZ, MaxZ - p.Z));
            foreach (var b in Obstacles) d = Math.Min(d, b.Distance(p));
            return d;
        }

        internal enum Beat { Zhang, Box, NoseCheck, Axles, FirstCall, Hood, ReturnBox, ThreeCalls, RepeatLap, Brake, Signature }
        internal sealed class Cue
        {
            public readonly Beat Id;
            public readonly string Title, Note;
            public readonly Pt[] Path;
            public Pt Goal => Path[Path.Length - 1];
            public Cue(Beat id, string title, string note, params Pt[] path)
            { Id = id; Title = title; Note = note; Path = path; }
        }

        internal static readonly Pt Entry = new Pt(2.16f, 8.55f);
        static readonly Pt FrontL = new Pt(-2.32f, 2.65f), FrontR = new Pt(2.16f, 2.65f);
        static readonly Pt Desk = new Pt(-2.32f, -.13f), In = new Pt(LaneX, 2.65f), Out = new Pt(LaneX, -4.93f);
        static readonly Pt Left = new Pt(-2.13f, -6.22f), Axles = new Pt(-2.13f, -13.00f);
        static readonly Pt TailL = new Pt(-2.13f, -16.90f), TailR = new Pt(2.16f, -16.90f);
        static readonly Pt Cab = new Pt(2.16f, .34f);
        internal static readonly Cue[] Sequence =
        {
            new Cue(Beat.Zhang, "与张工交谈", "张工在车头前。开始谈话后仍可中断，收尾才前进。", FrontR, new Pt(1.10f, 2.65f)),
            new Cue(Beat.Box, "把纸盒搁在工具台上", "团子、豆包在盒中。星柠给它们起名，张工翻开交接班簿。", FrontL, Desk),
            new Cue(Beat.NoseCheck, "先检查车头", "纸盒盖上抹布。从车头排障器开始检查。", FrontL, new Pt(0, 2.65f)),
            new Cue(Beat.Axles, "沿左侧检查走行部", "工作台与车身间须侧身。星柠检查砂管。", In, Out, Left, Axles),
            new Cue(Beat.FirstCall, "回驾驶室，起机前先喊", "驾驶室外代位。先喊一声，机罩内传出动静；不操作真实车辆。", TailL, TailR, Cab),
            new Cue(Beat.Hood, "循声找到豆包", "豆包抱着沾油棉纱，张工伸手把它接出来。", new Pt(2.16f, -3.70f)),
            new Cue(Beat.ReturnBox, "张工把豆包送回纸盒", "玩家留在机罩边。张工拿扳手压盒，棉纱入桶，提出以后每趟都喊三遍、看一圈。", new Pt(2.16f, -3.70f)),
            new Cue(Beat.ThreeCalls, "重新喊三遍", "按三次确认，再绕车一圈。这里不触发起机。", Cab),
            new Cue(Beat.RepeatLap, "复查一圈再回驾驶室", "经车头、左侧走行部、外伸车尾，回到驾驶室。", FrontR, In, Out, Left, Axles, TailL, TailR, Cab),
            new Cue(Beat.Brake, "制动试验", "玩家留在驾驶室外代位；张工在下面检查闸瓦。未接驾驶模拟。", Cab),
            new Cue(Beat.Signature, "团子让开，张工签名", "驾驶台的发车前检查记录，不是工具台的交接班簿。豆包留在车库。", new Pt(2.16f, .75f))
        };

        internal static Pt ZhangAt(Beat beat)
        {
            switch (beat)
            {
                case Beat.Hood: return new Pt(2.16f,-4.52f);
                case Beat.ReturnBox: return Desk;
                case Beat.Brake: return new Pt(2.16f,-5.95f);
                case Beat.Signature: return new Pt(2.71f,1.42f);
                default: return new Pt(1.10f,3.56f);
            }
        }

        // Pure rehearsal model. A step is gated by reaching every waypoint, then by explicit confirmation.
        internal sealed class Run
        {
            public int Index { get; private set; }
            public int Waypoint { get; private set; }
            public int Calls { get; private set; }
            public bool Talking { get; private set; }
            public Pt Feet { get; private set; } = Entry;
            public bool Done => Index >= Sequence.Length;
            public Cue Current => Done ? null : Sequence[Index];
            public bool Arrived => !Done && Waypoint == Current.Path.Length;
            public bool At(Beat id) => !Done && Current.Id == id;
            public bool Passed(Beat id) => Index > (int)id;
            public bool Near(Pt p, float y) => !Done && Math.Abs(y - Floor) <= HeightTolerance && p.Distance(Current.Goal) <= Radius;

            public void CancelTalk() { Talking = false; }
            public void Walk(float metres)
            {
                if (Done || Arrived || !(metres > 0f) || float.IsInfinity(metres)) return;
                while (metres > 0 && !Arrived)
                {
                    Pt target = Current.Path[Waypoint];
                    float gap = Feet.Distance(target);
                    Feet = Feet.Towards(target, metres);
                    if (gap > metres && gap >= .00001f) break;
                    metres -= gap;
                    Waypoint++;
                }
            }
            public bool Confirm(Pt p, float y)
            {
                if (!Arrived || !Near(p, y)) { CancelTalk(); return false; }
                if (At(Beat.Zhang) && !Talking) { Talking = true; return true; }
                if (At(Beat.ThreeCalls) && ++Calls < 3) return true;
                CancelTalk(); Index++; Waypoint = 0;
                if (!Done && Current.Path.Length == 1 && Feet.Distance(Current.Goal) < .00001f) Waypoint = 1;
                return true;
            }
        }

        // Midpoint spacing <= 1 cm, with a 5 mm Lipschitz reserve to cover the gaps between samples.
        internal static string Audit(out float length, out float narrow, out float minRadius)
        {
            Pt from = Entry;
            length = narrow = 0; minRadius = float.MaxValue;
            for (int i = 0; i < Sequence.Length; i++)
            {
                var cue = Sequence[i];
                if ((int)cue.Id != i || cue.Path.Length == 0) return "演出顺序与状态编号不一致。";
                foreach (var to in cue.Path)
                {
                    float span = from.Distance(to);
                    int count = Math.Max(1, (int)Math.Ceiling(span / .01f));
                    Pt actor = ZhangAt(cue.Id);
                    var footprint = new Block("Zhang_Temporary",actor.X,actor.Z,.46f,.46f,1.7f);
                    for (int s = 0; s < count; s++)
                    {
                        Pt p = from.Towards(to, span * ((s + .5f) / count));
                        float d = Math.Min(Clearance(p), footprint.Distance(p));
                        minRadius = Math.Min(minRadius, d);
                        if (d < Squeeze + Skin + .005f) return $"{cue.Title}：净空不足，x={p.X:F3}, z={p.Z:F3}, 半径={d:F3}。";
                        if (d < Stand + Skin) narrow += span / count;
                    }
                    length += span; from = to;
                }
            }
            return null;
        }
    }
}

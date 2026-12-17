using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// A reusable writer for the camera's short detail window. Every support is referenced to the existing
    /// 625 mm sleeper lattice; no global Random state, tree of individual fastener objects or new physics.
    /// </summary>
    internal sealed class WufengRailMesh
    {
        const double Pitch = .625;
        internal const float FineLeft=-32, FineRight=35, Feather=7;
        const float Span = (float)(RailwayCorridorAlignment.RailCenterSpan * .5);
        readonly List<Vector3> v = new(28000), n = new(28000);
        readonly List<Color32> tint = new(28000);
        readonly List<int> t = new(83000);
        readonly Vector3[] points = new Vector3[10];
        readonly Vector3[] rim = new Vector3[6];
        public struct Counts { public int clips, joints, rocks, tufts, fittings, tris; }
        Counts counts;
        uint seed;
        float Rand()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed >> 8) / 16777216f;
        }

        // RGB uses the scene palette. Alpha labels the material family: stone, iron or stems (opaque draw).
        static Color32 ColorOf(float r, float g, float b, float k, float type = 0)
            => (Color32)new Color(r * k, g * k, b * k, type);

        static bool Reserved(RailwayCorridorAlignment a, double s)
        {
            if (Math.Abs(s-a.CrossingWufengS) < 7.5 || Math.Abs(s-a.CrossingGullyS) < 7.5 ||
                Math.Abs(s-a.CrossingCrestS) < 7.5 || Math.Abs(s-a.CulvertS) < 15.5) return true;
            for (int j = 0; j < a.Sidings.Count; j++)
            {
                var p = a.Sidings[j];
                if (s > p.startS - 1 && s < p.startS + p.leadLength + 1) return true;
                if (!p.deadEndAtEnd && s > p.endS - p.leadLength - 1 && s < p.endS + 1) return true;
            }
            return false;
        }

        static float StationWeight(double s, double center)
        {
            if (double.IsNaN(center)) return 0;
            float d=(float)(s-center);
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(FineLeft,FineLeft+Feather,d))*
                   (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(FineRight-Feather,FineRight,d)));
        }

        public Counts Build(RailwayCorridorAlignment line, double begin, double end, Mesh dst, double stationCenter) 
        {
            v.Clear(); n.Clear(); t.Clear(); tint.Clear(); counts = default;
            for (int j = (int)Math.Ceiling(begin / Pitch); j * Pitch < end; j++)
            {
                double s = j * Pitch;
                if (Reserved(line, s)) continue;
                var main = line.SampleAt(s);
                seed = unchecked((uint)(j * 128633 + 196601));
                float stationWeight=StationWeight(s,stationCenter);
                Fasten(main, j % 40 == 0, stationWeight);
                bool siding = false;
                for (int k = 0; k < line.Sidings.Count; k++)
                {
                    var p = line.Sidings[k];
                    if (s <= p.startS + p.leadLength || s >= p.endS - (p.deadEndAtEnd ? 1.0 : p.leadLength)) continue;
                    Fasten(line.SampleSidingAt(p, s), false, 0);
                    siding = true;
                }
                if (Math.Abs(s-line.SignalWufengS)<3.5 || Math.Abs(s-line.SignalChashanS)<3.5) continue;
                // A handful of larger chips break the flatness between sleepers. No pieces near the flangeway.
                if (s + Pitch < end && Rand() < .76f)
                {
                    int count = 1 + (int)(4*Rand());
                    float across = (Rand()-.5f)*.77f;
                    for (int i=0; i<count; ++i)
                    {
                        var p = main.Position + main.BankedRight*(across+(Rand()-.5f)*.2f)
                                              + main.Forward*(.196f + .232f*Rand());
                        if (Surface(p, out var hit) && hit.collider is MeshCollider) Chip(hit.point,hit.normal,main.Forward,false,.68f);
                    }
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    // Maintain the station passenger edge, the turnout and the service lane between tracks.
                    if (siding && side < 0) continue;
                    bool platform = false;
                    for (int k = 0; k < line.Stations.Count; k++)
                    {
                        var p = line.Stations[k];
                        if (side * p.lateralSign > 0 && s >= p.startS-5 && s <= p.endS+5) platform = true;
                    }
                    if (!platform) Dress(main, side);
                }
                if (stationWeight > .006f && s+Pitch < end)
                    FineGrit(main,stationWeight);
            }
            dst.Clear();
            var format = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            if (dst.indexFormat != format) dst.indexFormat = format;
            dst.SetVertices(v); dst.SetNormals(n); dst.SetColors(tint);
            dst.SetTriangles(t, 0, true);
            counts.tris = t.Count / 3;
            return counts;
        }

        int Put(Vector3 p, Vector3 normal, Color32 col)
        {
            int i = v.Count; v.Add(p); n.Add(normal); tint.Add(col); return i;
        }

        void Tri(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }
        void Quad(int a, int b, int c, int d) { Tri(a,b,c); Tri(a,c,d); }

        // A plated spring wraps the existing shoulder. The projecting tips bear on the sloped rail foot;
        // the dark original pad and steel keepers remain visible underneath, including at the far LOD.
        static readonly Vector3[] Spring =
        {
            new(.052f,-.145f,-.027f), new(.054f,-.137f,-.063f), new(.079f,-.123f,-.081f),
            new(.120f,-.119f,-.074f), new(.157f,-.142f,-.041f), new(.159f,-.144f,.020f),
            new(.137f,-.119f,.062f), new(.096f,-.114f,.078f), new(.060f,-.130f,.066f),
            new(.052f,-.145f,.027f)
        };
        static readonly Vector2[] Pentagon = Polygon(5), Hex = Polygon(6);
        static Vector2[] Polygon(int n)
        {
            var list = new Vector2[n];
            for (int i=0; i<n; i++) list[i] = new Vector2(Mathf.Cos(Mathf.PI*2*i/n), Mathf.Sin(Mathf.PI*2*i/n));
            return list;
        }

        void Fasten(CorridorTrackSample sm, bool joint, float stationWeight)
        {
            var u = sm.BankedUp;
            var f = sm.Forward;
            for (int side = -1; side <= 1; side += 2)
            {
                var zero = sm.Position + sm.BankedRight * (Span * side);
                for (int face = -1; face <= 1; face += 2)
                {
                    var x = sm.BankedRight * face;
                    float age = .77f + .50f * Rand();
                    var spring = ColorOf(.226f,.165f,.126f,age,.55f);
                    var cap = ColorOf(.32f,.294f,.268f,age,.55f);
                    if (stationWeight>.001f)
                    {
                        spring=Color32.Lerp(spring,ColorOf(.183f,.162f,.140f,age,.54f),stationWeight);
                        cap=Color32.Lerp(cap,ColorOf(.244f,.225f,.192f,age,.55f),stationWeight);
                    }
                    for (int a = 0; a < points.Length; a++)
                        points[a] = zero + x * Spring[a].x + u * Spring[a].y + f * Spring[a].z;
                    Tube(u, spring);
                    var seat=zero+x*.116f-u*.145f;
                    Bolt(seat,u,x,f,.0315f,.027f,cap);
                    if (stationWeight > .49f)
                    {
                        // Visible ring belongs below the real hex head and meets the native keeper.
                        Washer(seat-u*.006f,u,x,f,.0365f,.0195f,ColorOf(.135f,.120f,.107f,age,.55f));
                        counts.fittings++;
                    }
                    counts.clips++;
                    if (!joint) continue;
                    bool rebuiltFace=stationWeight > .49f;
                    if (rebuiltFace)
                    {
                        FishCover(zero+x*.030f-u*.095f,x,u,f,age,ColorOf(.163f,.136f,.111f,age,.55f));
                        counts.fittings++;
                    }
                    for (int b = -3; b <= 3; b++)
                    {
                        if (b == 0) continue;
                        var stem=zero+x*(rebuiltFace?.0384f:.030f)-u*.095f+f*(.094f*b);
                        if(rebuiltFace)
                        {
                            // The turned shoulder seats 0.6 mm into the .039 m plate face;
                            // retain real relief and a visible nut, not a row of printed dots.
                            Washer(stem,x,u,f,.0250f,.014f,ColorOf(.197f,.168f,.141f,age,.55f));
                            Bolt(stem+x*.0065f,x,u,f,.0175f,.015f,cap);
                        }
                        else Bolt(stem,x,u,f,.020f,.014f,cap);
                    }
                    counts.joints++;
                }
            }
        }

        void Tube(Vector3 up, Color32 col)
        {
            const int sides = 5;
            for (int k=0; k<points.Length; ++k)
            {
                var axis = (points[Math.Min(k+1, points.Length-1)] - points[Math.Max(k-1,0)]).normalized;
                var x = Vector3.Cross(axis,up).normalized;
                var y = Vector3.Cross(x,axis);
                int start = v.Count;
                foreach (var a in Pentagon)
                {
                    var normal = x * a.x + y * a.y;
                    Put(points[k] + normal * .0091f, normal, col);
                }
                if (k == 0) continue;
                for (int j = 0; j < sides; ++j)
                {
                    int a = start+j, b = start+(j+1)%sides;
                    Quad(a - sides, b - sides, b, a);
                }
            }
        }

        void Bolt(Vector3 at, Vector3 axis, Vector3 a, Vector3 b, float radius, float depth, Color32 cap)
        {
            int start = v.Count;
            foreach (var off in Hex)
            {
                var d = a * off.x + b * off.y;
                Put(at + d * radius, d, cap);
                Put(at + d * (radius*.86f) + axis * depth, (d*.34f+axis).normalized,cap);
            }
            for(int i=0; i<6; ++i)
            {
                int a0 = start + i*2, a1 = start + (i+1)%6*2;
                Quad(a0,a1,a1+1,a0+1);
                if (i > 0 && i < 5) Tri(start+1,a0+1,a1+1);
            }
        }

        void Washer(Vector3 at,Vector3 up,Vector3 x,Vector3 f,float outside,float inner,Color32 iron)
        {
            int start=v.Count;
            foreach(var h in Hex)
            {
                var dir=x*h.x+f*h.y;
                Put(at+dir*outside,dir,iron);
                Put(at+dir*(outside*.97f)+up*.008f,up,iron);
                Put(at+dir*inner+up*.008f,up,iron);
            }
            for(int k=0;k<6;k++)
            {
                int a=start+3*k,b=start+3*((k+1)%6);
                Quad(a,b,b+1,a+1);
                Quad(a+1,b+1,b+2,a+2);
            }
        }

        void FishCover(Vector3 at,Vector3 normal,Vector3 u,Vector3 f,float age,Color32 top)
        {
            // Art cap on the outside of the original splice plates. The entire cover stays
            // below the rail head and shares the original row of six modeled bolts.
            var edge=ColorOf(.156f,.130f,.109f,age,.55f);
            int first=v.Count;
            const float l=.324f,h=.029f,b=.021f;
            Vector2[] edgeXY={
                new(-l,-h+b*.46f), new(-l+b,-h), new(l-b,-h), new(l,-h+b*.46f),
                new(l,h-b*.46f), new(l-b,h), new(-l+b,h), new(-l,h-b*.46f)
            };
            foreach(var xy in edgeXY) Put(at+f*xy.x+u*xy.y,normal,edge);
            foreach(var xy in edgeXY)
                Put(at+f*(xy.x*.975f)+u*(xy.y*.84f)+normal*.009f,normal,top);
            for(int k=0;k<8;k++)
            {
                int a=first+k,c=first+(k+1)%8;
                Quad(a,c,c+8,a+8);
                if(k>=1 && k<7) Tri(first+8,a+8,c+8);
            }
        }

        void FineGrit(CorridorTrackSample s,float weight)
        {
            // Small chips between seats. Keep the rail feet, platform nib and walk lane bare.
            var f=s.Forward;
            var x=s.BankedRight;
            int density=2+(int)(Rand()*6*weight);
            for(int i=0;i<density;i++)
            {
                float r=i<2 ? ((Rand()-.5f)*.72f) : (-1.27f-Rand()*.47f);
                float forward=.204f+Rand()*.226f;
                var p=s.Position+x*r+f*forward;
                if (Surface(p,out var hit) && hit.collider is MeshCollider &&
                    hit.collider.name=="Ballast")
                {
                    // Existing chip, one per four seats; opt-in vertex motion only.
                    bool accent=i==0 && ((int)Math.Round(s.s/Pitch)&3)==2;
                    Chip(hit.point,hit.normal,f,r<-1.65f,.39f+Rand()*.34f*weight,accent);
                }
            }
        }

        void Dress(CorridorTrackSample s, int side)
        {
            // Concentrate broken chips in fans of different lengths and tuft the cuts behind them, not on the crown.
            var x = s.BankedRight * side;
            var f = s.Forward;
            float drifts = Mathf.PerlinNoise((float)s.s * .31f + 85, side * 13.74f + 23);
            float growth = Mathf.PerlinNoise((float)s.s * .118f + 30, side * 3.73f + 17);
            int rate = 3 + (int)(drifts * drifts * 31);
            for (int i = 0; i < rate; i++)
            {
                float at = i < 3 ? 1.34f + .40f * Rand() : 1.61f + 1.00f * Rand();
                var p = s.Position + x*at + f*((Rand()-.5f) * .62f);
                if (!Surface(p, out var hit)) continue;
                Chip(hit.point, hit.normal, f, at > 2.18f);
            }
            if (growth + Rand()*.42f < .54f) return;
            int patches = 1 + (int)(Rand() * 3);
            for (int p=0; p<patches; p++)
            {
                float offset = p == 0 ? 1.82f + Rand()*.45f : 2.05f + Rand()*1.19f;
                var aim = s.Position + x*offset + f*((Rand()-.5f)*.52f);
                if (Surface(aim, out var hit)) Tuft(hit.point, x, f, growth);
            }
        }

        static bool Surface(Vector3 p, out RaycastHit hit)
        {
            // Use the loaded slope/soil, not an assumed flat section. Skip buildings, walk surfaces and rolling stock.
            if (!Physics.Raycast(p + Vector3.up*.27f, Vector3.down, out hit, 1.55f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < .50f || hit.point.y > p.y-.14f) return false;
            return hit.collider is TerrainCollider || (hit.collider is MeshCollider && hit.collider.name=="Ballast");
        }

        void Chip(Vector3 p, Vector3 up, Vector3 f, bool soil, float size = 1f, bool accent=false)
        {
            float scale = (.022f + Rand()*.034f)*size;
            var x = Vector3.Cross(up, f).normalized;
            var z = Vector3.Cross(x, up);
            float phase = Rand()*Mathf.PI*2;
            var a = x*Mathf.Cos(phase) + z*Mathf.Sin(phase);
            var b = Vector3.Cross(a,up);
            const int sides = 5;
            float tone = .72f+Rand()*.72f;
            var col = (Rand() < .23f || soil) ? ColorOf(.328f,.289f,.235f,tone) : ColorOf(.257f,.26f,.271f,tone);
            if(accent)col.a=25; // not shine or alpha-opacity: a micro-motion tag only
            var ridge = p + (b * (Rand()-.5f)*.38f + up * (.26f+Rand()*.39f)) * scale;
            var left = ridge - a * (.31f*scale);
            var right = ridge + a * (.38f*scale) + up*((Rand()-.5f)*.22f*scale);
            for (int i=0; i<sides; ++i)
            {
                var theta = (i + Rand()*.26f)*Mathf.PI*2/sides;
                rim[i] = p + (a*Mathf.Cos(theta) + b*(Mathf.Sin(theta)*.74f))*(scale*(.74f+Rand()*.35f)) - up*(scale*.22f);
            }
            for (int i=0; i<sides; ++i)
            {
                Facet(rim[i],rim[(i+1)%sides],i == 0 || i == 4 ? right : left,up,col);
            }
            Facet(rim[1],right,left,up,col);
            Facet(rim[4],left,right,up,col);
            counts.rocks++;
        }

        void Facet(Vector3 l, Vector3 r, Vector3 top, Vector3 up, Color32 col)
        {
            Vector3 norm = Vector3.Cross(r-l,top-l).normalized;
            if (Vector3.Dot(norm, up) < 0) norm = -norm;
            int start = Put(l,norm,col); Put(r,norm,col); Put(top,norm,col);
            Tri(start,start+1,start+2);
        }

        void Tuft(Vector3 p, Vector3 x, Vector3 f, float fertility)
        {
            float high = .095f + Rand()*.185f;
            int blades = 6 + (int)(Rand()*7);
            bool dry = Rand() > fertility + .26f;
            for (int b = 0; b < blades; ++b)
            {
                float angle = Rand()*Mathf.PI*2;
                var d = x*Mathf.Cos(angle) + f*Mathf.Sin(angle);
                var side = Vector3.Cross(d,Vector3.up);
                var foot = p + d * (Rand()*.046f) - Vector3.up*.043f;
                float h = high*(.61f+.58f*Rand());
                float tilt = .21f + Rand()*.72f;
                var bend = foot + Vector3.up * (h*.70f) + d * (h*tilt*.38f);
                var tip = foot + Vector3.up*h + d*(h*tilt);
                var w = side*(.003f + Rand()*.0065f);
                var tend = (Vector3.up - d*.6f).normalized;
                var c1 = dry ? ColorOf(.266f,.17f,.086f,1,1) : ColorOf(.098f,.131f,.053f,1,1);
                var c2 = dry ? ColorOf(.52f,.405f,.195f,1,1) : ColorOf(.267f,.361f,.103f,1,1);
                var c3 = dry ? ColorOf(.74f,.582f,.32f,1,1) : ColorOf(.41f,.45f,.179f,1,1);
                int j = Put(foot-w,tend,c1);
                Put(foot+w,tend,c1); Put(bend+w*.79f,tend,c2); Put(bend-w*.79f,tend,c2); Put(tip,tend,c3);
                Quad(j,j+1,j+2,j+3); Tri(j+3,j+2,j+4);
            }
            counts.tufts++;
        }
    }
}

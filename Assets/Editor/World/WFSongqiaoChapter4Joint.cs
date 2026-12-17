
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World.EditorTools
{
    public static partial class WFSongqiaoChapter4Preview
    {
        sealed partial class Draft
        {
            const int PathStart = Join + 7;
            const float WalkIn = 2.58f, WalkEdge = 3.105f, DrainEdge = 3.30f;
            const string JointRail = "Songqiao_Rail_Lighting";
            const string JointTie = "Songqiao_Tie_Lighting";
            const string JointBed = "Songqiao_Bed_Lighting";
            const string JointFastener = "Songqiao_Clips_Lighting";
            const string JointMasonry = "Songqiao_Weathered_Masonry";
            const string JointDrain = "Songqiao_Drain_Lighting";
            const double JointPitch = .625;

            readonly List<TrackPiece> trackPreview = new();
            readonly List<MeshCollider> servicePreview = new();

            sealed class TrackPiece
            {
                public int start, end;
                public MeshFilter rails, sleepers, bed;
            }

            static float WalkHeight(double s) => Formation + .59f * (float)Ramp(s, PathStart, West + 9);
            static float SlotDepth(double s) => .16f * (float)Ramp(s, PathStart, PathStart + 5);
            static float Toe(int s) => Trench - (Trench - Inner) * (float)Ramp(s, West - 6, West);
            static float BankBack(int s, float fieldHigh, float toeY)
            {
                // A weathered slope shoulder supports the wing-wall cap. Its thickness is
                // sculpted only on the new retaining profile, not on the original DEM.
                float recess = .02f + (float)Math.Sin(s * .82f) * .055f;
                float width = Mathf.Max(0, Shoulder(s, 1) - Wing);
                return Mathf.Max(toeY + .013f, fieldHigh - .065f - (1.05f + recess) * width);
            }

            static readonly Vector4[] TieShoulders =
            {
                new(-1.25f, -.206f, -.352f, .084f),
                new(-.96f, -.180f, -.358f, .104f),
                new(-.54f, -.182f, -.358f, .102f),
                new(0f, -.214f, -.354f, .086f),
                new(.54f, -.182f, -.358f, .102f),
                new(.96f, -.180f, -.358f, .104f),
                new(1.25f, -.206f, -.352f, .084f)
            };

            // Piecewise concrete profile, based on the existing V1 concrete sleeper stations.
            // Sink each bottom in ballast; never use an intersecting second top sheet to show ties.
            static Vector2 SleeperUv(Vector3 p, Frame a, float t)
            {
                Vector3 delta = p - a.p;
                return new Vector2(.65f * (Vector3.Dot(delta, a.r) + 1.25f), t + .72f * Vector3.Dot(delta, a.f));
            }

            void NfTie(Surface mesh, Frame f, double s)
            {
                for (int i = 1; i < TieShoulders.Length; ++i)
                {
                    Vector4 a = TieShoulders[i - 1], b = TieShoulders[i];
                    Vector3 al = f.At(a.x, a.y) - f.f * a.w, ar = f.At(a.x, a.y) + f.f * a.w,
                        bl = f.At(b.x, b.y) - f.f * b.w, br = f.At(b.x, b.y) + f.f * b.w;
                    Vector3 als = f.At(a.x, a.z) - f.f * (a.w + .041f), ars = f.At(a.x, a.z) + f.f * (a.w + .041f),
                        bls = f.At(b.x, b.z) - f.f * (b.w + .041f), brs = f.At(b.x, b.z) + f.f * (b.w + .041f);
                    float phase = (float)((Math.Round(s / JointPitch) * .173) % 1.0);
                    JoistFace(mesh, f, s, al, ar, br, bl, Vector3.up, phase);
                    JoistFace(mesh, f, s, al, als, bls, bl, -f.f, phase + .16f);
                    JoistFace(mesh, f, s, ar, ars, brs, br, f.f, phase + .16f);
                    if (i == 1) JoistFace(mesh, f, s, al, ar, ars, als, -f.r, phase + .3f);
                    if (i == TieShoulders.Length - 1) JoistFace(mesh, f, s, bl, br, brs, bls, f.r, phase + .3f);
                }
            }

            static Vector4 ShadeLocal(Frame a, double s, Vector3 p)
            {
                Vector3 d = p - a.p;
                return Exposure(s + Vector3.Dot(d, a.f), Vector3.Dot(d, a.r), d.y);
            }

            void JoistFace(Surface mesh, Frame f, double s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float u)
            {
                mesh.SetFace(a,b,c,d,n,SleeperUv(a,f,u),SleeperUv(b,f,u),SleeperUv(c,f,u),SleeperUv(d,f,u));
                mesh.Paint(ShadeLocal(f,s,a),ShadeLocal(f,s,b),ShadeLocal(f,s,c),ShadeLocal(f,s,d));
            }

            static float BallastShoulder(int s)
            {
                return .035f * Mathf.Sin(s * .39f) + .018f * Mathf.Sin(s * .92f);
            }

            static readonly Vector2[] TrackBallastProfile =
            {
                new(-3.22f,-1.35f), new(-1.94f,-.270f), new(-1.70f,-.238f),
                new(-.54f,-.249f), new(.54f,-.249f), new(1.70f,-.238f),
                new(1.94f,-.270f), new(3.22f,-1.35f)
            };

            void JointBallast(Surface mesh, Frame a, Frame b, int s)
            {
                for (int i = 1; i < TrackBallastProfile.Length; ++i)
                {
                    Vector2 x = TrackBallastProfile[i - 1], y = TrackBallastProfile[i];
                    Vector3 a0 = a.At(x.x + (Mathf.Abs(x.x) < 1.8f ? 0 : Mathf.Sign(x.x)*BallastShoulder(s)),x.y),
                        a1 = a.At(y.x + (Mathf.Abs(y.x) < 1.8f ? 0 : Mathf.Sign(y.x)*BallastShoulder(s)),y.y),
                        b0 = b.At(x.x + (Mathf.Abs(x.x) < 1.8f ? 0 : Mathf.Sign(x.x)*BallastShoulder(s+1)),x.y),
                        b1 = b.At(y.x + (Mathf.Abs(y.x) < 1.8f ? 0 : Mathf.Sign(y.x)*BallastShoulder(s+1)),y.y);
                    mesh.SetFace(a0,a1,b1,b0,Vector3.up,new Vector2(x.x,s*.45f),new Vector2(y.x,s*.45f),
                        new Vector2(y.x,(s+1)*.45f),new Vector2(x.x,(s+1)*.45f));
                    mesh.Paint(ShadeLocal(a,s,a0),ShadeLocal(a,s,a1),ShadeLocal(b,s+1,b1),ShadeLocal(b,s+1,b0));
                }
            }

            void ClipBlock(Surface mesh, Frame f, double s, float x, float w)
            {
                Vector3 a = f.At(x-w,-.173f)-f.f*.055f, b = f.At(x+w,-.173f)-f.f*.055f,
                    c = f.At(x+w,-.173f)+f.f*.055f, d = f.At(x-w,-.173f)+f.f*.055f;
                Vector3 lift = Vector3.up*.023f;
                JoistFace(mesh,f,s,a+lift,b+lift,c+lift,d+lift,Vector3.up,.3f);
                JoistFace(mesh,f,s,a,b,b+lift,a+lift,-f.f,.3f);
                JoistFace(mesh,f,s,c,d,d+lift,c+lift,f.f,.3f);
                JoistFace(mesh,f,s,b,c,c+lift,b+lift,f.r,.3f);
                JoistFace(mesh,f,s,d,a,a+lift,d+lift,-f.r,.3f);
            }

            MeshFilter MountTrackSurface(Transform group, string name, Surface mesh, string material, bool solid = false)
            {
                PutMesh(group, name, mesh, material, solid);
                return group.GetChild(group.childCount-1).GetComponent<MeshFilter>();
            }

            void ContinuousPreviewTrack(Transform stage)
            {
                LocalMaterial(JointRail,"Track_Rail","Track_Rail",.28f);
                LocalMaterial(JointTie,"Track_Sleeper","Track_Sleeper",.15f);
                LocalMaterial(JointBed,"Track_Ballast","Track_Ballast",.09f);
                Color tieTone = Mat(JointTie).GetColor("_BaseColor");
                Color bedTone = Mat(JointBed).GetColor("_BaseColor");
                Mat(JointTie).SetColor("_BaseColor", new Color(tieTone.r*1.13f,tieTone.g*1.13f,tieTone.b*1.13f,tieTone.a));
                Mat(JointBed).SetColor("_BaseColor", new Color(bedTone.r*.96f,bedTone.g*.96f,bedTone.b*.96f,bedTone.a));
                LocalMaterial(JointFastener,"Track_Fastener","Track_Fastener",.26f);
                const float cx = (float)RailwayCorridorAlignment.RailCenterSpan / 2;
                // One track, no negative duplicate and no topology/material boundary at the portal.
                const int chunk = 96;
                for (int start = StubStart; start < targetEnd; start += chunk)
                {
                    int end = Math.Min(start + chunk, targetEnd);
                    var group = Node(stage,$"Continuous_K{start}_K{end}");
                    var rail = new Surface();
                    var bed = new Surface();
                    var ties = new Surface();
                    var clips = new Surface();
                    for (int s = start; s < end; ++s)
                    {
                        Frame a = Section(s), b = Section(s+1);
                        int seed = rail.Count;
                        Rail(rail,a,b,-cx);
                        Rail(rail,a,b,cx);
                        rail.PaintFrom(seed,point => ShadeLocal(a,s,point));
                        JointBallast(bed,a,b,s);
                        if(s >= Join)
                        {
                            Vector3 h = b.p - a.p;
                            distance += new Vector2(h.x,h.z).magnitude;
                        }
                    }
                    for(double s = JointPitch*Math.Ceiling(start/JointPitch); s < end; s+=JointPitch)
                    {
                        int k = (int)s;
                        float f = (float)(s-k);
                        Frame a = Section(k), b = Section(k+1);
                        Frame c = new Frame(Vector3.Lerp(a.p,b.p,f),Vector3.Lerp(a.f,b.f,f).normalized);
                        NfTie(ties,c,s);
                        if(start < West + 80)
                        {
                            ClipBlock(clips,c,s,-cx-.088f,.027f); ClipBlock(clips,c,s,-cx+.088f,.027f);
                            ClipBlock(clips,c,s,cx-.088f,.027f); ClipBlock(clips,c,s,cx+.088f,.027f);
                        }
                    }
                    var r = MountTrackSurface(group,"Railhead",rail,JointRail);
                    var t = MountTrackSurface(group,"V1_ProfiledSleepers",ties,JointTie);
                    t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    var b0 = MountTrackSurface(group,"Continuous_Ballast",bed,JointBed,true);
                    if(clips.Count>0) MountTrackSurface(group,"RailClips",clips,JointFastener);
                    trackPreview.Add(new TrackPiece { start=start,end=end,rails=r,sleepers=t,bed=b0 });
                }
            }

            void ContinuousServicePath(Transform stage)
            {
                LocalMaterial(JointDrain,"Rock_Gorge","Rock_Gorge",.18f);
                float[] x = {WalkIn,WalkEdge,WalkEdge+.025f,DrainEdge-.024f,DrainEdge,Inner-.004f};
                var seams = Node(stage,"Continuous_Service_Bench_And_Drain");
                for (int first = PathStart; first < targetEnd; first += 112)
                {
                    int end = Math.Min(first+112,targetEnd);
                    var concrete = new Surface();
                    var drain = new Surface();
                    for (int s = first; s < end; ++s)
                    {
                        Frame a = Section(s), b = Section(s+1);
                        float ya = WalkHeight(s), yb = WalkHeight(s+1);
                        for (int k = -1; k <= 1; k += 2)
                        {
                            Vector3 legA = a.At(k*WalkIn,Formation-.035f), legB = b.At(k*WalkIn,Formation-.035f);
                            BenchFace(concrete,a,b,s,a.At(k*WalkIn,ya),legA,legB,b.At(k*WalkIn,yb),-k*a.r);
                            for (int j=1;j<x.Length;++j)
                            {
                                float dx = k*x[j-1],dy = k*x[j];
                                float la = (j-1==2 || j-1==3) ? SlotDepth(s) : 0;
                                float rb = (j==2 || j==3) ? SlotDepth(s) : 0;
                                float la2 = (j-1==2 || j-1==3) ? SlotDepth(s+1) : 0;
                                float rb2 = (j==2 || j==3) ? SlotDepth(s+1) : 0;
                                BenchFace(j==3?drain:concrete,a,b,s,a.At(dx,ya-la),a.At(dy,ya-rb),
                                    b.At(dy,yb-rb2),b.At(dx,yb-la2),Vector3.up);
                            }
                            if(s<West)
                                BenchFace(concrete,a,b,s,a.At(k*(Inner-.004f),Formation-.035f), a.At(k*(Inner-.004f),ya),
                                    b.At(k*(Inner-.004f),yb), b.At(k*(Inner-.004f),Formation-.035f),k*a.r);
                        }
                    }
                    Transform t = Node(seams,$"Supported_slab_{first}_{end}");
                    MeshFilter walk = MountTrackSurface(t,"Walking_kerb_and_cast_in_channel",concrete,ServiceMaterial,true);
                    MeshFilter groove = MountTrackSurface(t,"Drainage_invert_no_overlay",drain,JointDrain,true);
                    servicePreview.Add(walk.GetComponent<MeshCollider>());
                    servicePreview.Add(groove.GetComponent<MeshCollider>());
                }
            }

            static void BenchFace(Surface mesh,Frame a,Frame b,int station,Vector3 p,Vector3 q,Vector3 r,Vector3 s,Vector3 normal)
            {
                bool vertical=Mathf.Abs(Vector3.Dot(normal,Vector3.up))<.1f;
                float U(Vector3 point,Frame f)=>Vector3.Dot(point-f.p,vertical?Vector3.up:f.r);
                mesh.SetFace(p,q,r,s,normal,new Vector2(U(p,a),station*.57f),new Vector2(U(q,a),station*.57f),
                    new Vector2(U(r,b),(station+1)*.57f),new Vector2(U(s,b),(station+1)*.57f));
                mesh.Paint(ShadeLocal(a,station,p),ShadeLocal(a,station,q),ShadeLocal(b,station+1,r),ShadeLocal(b,station+1,s));
            }

            static float TopOfMesh(MeshFilter mf, Vector3 target)
            {
                Mesh mesh=mf.sharedMesh;
                Vector3 v=mf.transform.InverseTransformPoint(target);
                var points=mesh.vertices;
                var ind=mesh.triangles;
                float h=float.NegativeInfinity;
                for (int i=0;i<ind.Length;i+=3)
                {
                    Vector3 a=points[ind[i]], b=points[ind[i+1]], c=points[ind[i+2]];
                    float d=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                    if (Mathf.Abs(d)<1e-7f) continue;
                    float u=((b.z-c.z)*(v.x-c.x)+(c.x-b.x)*(v.z-c.z))/d;
                    float w=((c.z-a.z)*(v.x-c.x)+(a.x-c.x)*(v.z-c.z))/d;
                    float t=1-u-w;
                    if (Mathf.Min(u,w,t)<-.0001f) continue;
                    h=Mathf.Max(h,a.y*u+b.y*w+c.y*t);
                }
                return h-v.y;
            }

            Vector3 JointPoint(double s, float x)
            {
                int k=(int)Math.Floor(s);
                Frame a=Section(k),b=Section(k+1);
                return root.transform.TransformPoint(Vector3.Lerp(a.At(x,0),b.At(x,0),(float)(s-k)));
            }

            TrackPiece JointTrackAt(double s)
            {
                foreach(var t in trackPreview) if(s>=t.start && s<t.end) return t;
                throw new InvalidOperationException("Gap in the continuous Songqiao track preview.");
            }

            void AuditPortalJoint()
            {
                int railRays=0, sleeperSamples=0, channelRays=0;
                foreach(int at in new[]{Join,West, BoredStart, StubStart+96, West+21})
                {
                    foreach(double s in new[]{at-.036,at+.036})
                    {
                        var t = JointTrackAt(s);
                        foreach(float x in new[]{-.75f,.75f})
                        {
                            var p=JointPoint(s,x);
                            float y=TopOfMesh(t.rails,p);
                            if(float.IsInfinity(y) || Mathf.Abs(y)> .0021f)
                                throw new InvalidOperationException("Railhead has a discontinuity near " + s);
                            railRays++;
                        }
                        float bed=TopOfMesh(t.bed,JointPoint(s,0));
                        if(Mathf.Abs(bed+.249f)>.0021f)
                            throw new InvalidOperationException("Ballast top changes datum near " + s);
                    }
                    double a = Math.Floor(at/JointPitch)*JointPitch;
                    foreach(double s in new[]{a,a+JointPitch})
                    {
                        var t = JointTrackAt(s);
                        var p = JointPoint(s,0);
                        float top = TopOfMesh(t.sleepers,p), bed = TopOfMesh(t.bed,p);
                        if(float.IsInfinity(top) || Mathf.Abs(top+.214f)>.0021f ||
                           top-bed < .029f)
                            throw new InvalidOperationException("A sleeper is absent or buried under the ballast at " + s);
                        sleeperSamples++;
                    }
                }
                for(int s=PathStart+1;s<=West+19;s+=2)
                {
                    foreach(float x in new[]{-3.23f,-2.83f,2.83f,3.23f})
                    {
                        var ray = new Ray(JointPoint(s,x)+Vector3.up*.15f,Vector3.down);
                        float first=float.PositiveInfinity;
                        foreach (MeshCollider c in servicePreview)
                            if(c.bounds.SqrDistance(ray.origin) < 1f && c.Raycast(ray,out var hit,1.4f))
                                first=Mathf.Min(first,hit.distance);
                        float y = WalkHeight(s) - (Mathf.Abs(x)>3.20f?SlotDepth(s):0);
                        if(float.IsInfinity(first) || Mathf.Abs(.15f-first-y)>.004f)
                            throw new InvalidOperationException("West transition walkway/drain absent around " + s);
                        channelRays++;
                    }
                }
                Debug.Log($"WF_SONGQIAO_PORTAL_JOINT_OK railheads {railRays} ≤2.1mm, sleepers {sleeperSamples} at .625m pitch exposing ~35mm, service/drain {channelRays} ≤4mm; continuity preview only.",root);
            }
        }
    }
}
#endif

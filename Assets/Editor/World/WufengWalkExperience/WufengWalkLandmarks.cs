#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static RailwayRenaissance.World.EditorTools.WalkExperience.WufengWalkExperience;

namespace RailwayRenaissance.World.EditorTools.WalkExperience
{
    /// <summary>
    /// Terrain-following silhouettes only. The north river and any new western depot,
    /// sidings or tracks are reserved exclusively in the planning map.
    /// </summary>
    internal sealed class WufengWalkLandmarks : IDisposable
    {
        readonly RailwayCorridorAlignment line;
        readonly CorridorTerrainStreamer ground;
        readonly Transform root;
        WufengWalkMesh near, fares;
        int teaRuns, teaSlices, fences, houses;
        int teaRootPoints, teaColliderPoints, teaRejections;
        float teaMaxRootGap=float.NegativeInfinity, teaMaxColliderGap=float.NegativeInfinity;
        float teaMaxRootWind;
        const float TeaWindM = .009f;
        const float MaxRootLiftM = -.002f;
        readonly List<string> skipped = new();
        internal Transform NearRoot => near?.Root;
        internal Transform SurveyRoot => fares?.Root;
        internal bool HasProposals => fares != null && fares.Root && fares.Root.gameObject.activeSelf;
        internal string Diagnostics =>
            $"南坡：{teaRuns} 条短茶垄 / {teaSlices} 个贴地段；道口与站台 {fences} 个低景框"
            +(HasProposals?$"；勘查：{houses} 处村屋、旧茶厂轮廓；北河及新西库只在规划图预留。":"")
            +(skipped.Count==0?"":" 退让：" + string.Join("、",skipped.Distinct()));

        internal WufengWalkLandmarks(RailwayCorridorAlignment line, CorridorTerrainStreamer terrain, Transform root)
        {
            this.line=line; ground=terrain; this.root=root;
        }

        internal void BuildValley()
        {
            Need(near==null,"山谷临时对象尚未释放。");
            near = new WufengWalkMesh(root,"WF_Tea_Contour_and_Low_Frames");
            var teas = new []
            {
                near.Foliage("young tea",new Color(.333f,.501f,.249f),new Color(.204f,.256f,.162f),new Color(.265f,.371f,.20f),true,TeaWindM),
                near.Foliage("mature tea",new Color(.282f,.454f,.218f),new Color(.191f,.233f,.157f),new Color(.235f,.341f,.184f),true,TeaWindM),
                near.Foliage("unpicked tea",new Color(.29f,.451f,.212f),new Color(.201f,.25f,.159f),new Color(.248f,.345f,.175f),true,TeaWindM)
            };
            // Stand on the real platform, turn toward the south. A near patch, a broken
            // middle patch and a long high line are intentionally staggered, not wallpaper.
            var patches = new (float s0,float length,float side,int rows,int age)[]
            {
                (28,44,-24.7f,3,0), (80,52,-28.0f,3,1), (64,50,-38.7f,3,1),
                (111,54,-47.0f,4,0), (-14,42,-37.5f,3,2),
                (163,27,-32.6f,3,2)
            };
            for (int p=0;p<patches.Length;p++)
            {
                var c=patches[p];
                for(int row=0; row<c.rows;++row)
                {
                    float s = c.s0 + 1.7f * (row % 3);
                    float r = c.side - 2.43f * row;
                    Tea(near,teas[(c.age+row%2)%3],s,c.length-row*1.75f,r,p,row);
                }
            }
            Frames(near);
            Need(near.Triangles<=12000, "南坡观察层超出 12,000 三角面的预算。");
            near.Flush();
            Need(teaRuns>=6 && teaRootPoints>=100 && teaColliderPoints>=36,
                "南坡根部验证覆盖不足，保留 R2。");
            Need(teaMaxRootGap<=MaxRootLiftM && teaMaxColliderGap<=MaxRootLiftM && teaMaxRootWind<.00001f,
                "茶冠脚边悬空或风把下边带离地面。");
            Debug.Log($"[WF_WALK_TEA] runs={teaRuns} span={teaSlices} roots={teaRootPoints} liveTerrainRays={teaColliderPoints} " +
                $"maxSampleRootLiftMm={teaMaxRootGap*1000f:0.0} maxColliderRootLiftMm={teaMaxColliderGap*1000f:0.0} " +
                $"maxShaderWindAtRootMm={teaMaxRootWind*1000f:0.000} rejectedBreaks={teaRejections} meshes={near.RendererCount} tris={near.Triangles}");
        }

        bool Ground(float s,float r,out Vector3 pos)
        {
            pos=At(line,s,r);
            if (s < line.RangeStart+.25 || s > line.RangeEnd-.25 ||
                !ground.TrySampleHeight(pos,out float h) || float.IsNaN(h) || float.IsInfinity(h)) return false;
            pos.y=h;
            return true;
        }

        const int CrownSides=9;
        readonly struct TeaRing
        {
            internal readonly float S,R,Width,Height,Detail;
            internal readonly Vector3 Center;
            internal TeaRing(float s,float r,float width,float height,float detail,Vector3 center)
            { S=s;R=r;Width=width;Height=height;Detail=detail;Center=center; }
        }

        void Tea(WufengWalkMesh m,Material leaf,float s0,float span,float r0,int patch,int row)
        {
            int n=Mathf.Max(2,Mathf.CeilToInt(span/.74f));
            var section=new List<TeaRing>(n+1);
            int emitted=0;
            void Finish()
            {
                // Tiny disconnected slivers read as green rectangular paving. A short
                // missing run should remain natural grass between intact bushes.
                if(section.Count>=5 && (section[^1].S-section[0].S)>=2.85f)
                {
                    var mesh=new Vector3[section.Count,CrownSides];
                    var growth=new float[section.Count,CrownSides];
                    var tint=new float[section.Count,CrownSides];
                    bool verified=true;
                    for(int j=0;j<section.Count && verified;++j)
                    {
                        var q=section[j];
                        float edge=Mathf.Min(q.S-section[0].S,section[^1].S-q.S);
                        // Seal each break below terrain and ease width/height into the
                        // crown over more than one sample. No opaque end plates.
                        float blend=Mathf.SmoothStep(0f,1f,edge/1.23f);
                        float width=Mathf.Lerp(.18f,1f,blend)*q.Width;
                        for(int k=0;k<CrownSides;++k)
                        {
                            float ang=Mathf.PI*k/(CrownSides-1);
                            float off=-Mathf.Cos(ang)*width;
                            if(!Ground(q.S,q.R+off,out var b))
                            {verified=false;break;}
                            float round=Mathf.Pow(Mathf.Max(0,Mathf.Sin(ang)),1.13f);
                            // Low asymmetry looks like neighboring shrubs after pruning,
                            // without high-frequency noisy leaves from across the railway.
                            float dapple=.07f*Mathf.Sin(q.S*6.20f+k*.95f+patch*.7f)
                                         +.038f*Mathf.Sin(q.S*2.9f-k*.55f);
                            b.y+=round*(q.Height+dapple)*blend-.087f;
                            mesh[j,k]=b;
                            growth[j,k]=round*blend;
                            tint[j,k]=.844f+round*.090f+q.Detail*.062f;
                        }
                    }
                    if(verified && AnchoredCrown(mesh,growth))
                    {
                        m.CrownStrip(leaf,mesh,growth,tint);
                        teaSlices+=section.Count-1;
                        emitted++;
                    }
                    else teaRejections++;
                }
                section.Clear();
            }
            for(int j=0;j<=n;++j)
            {
                float f=j/(float)n;
                float s=s0+span*f;
                float variation=Mathf.PerlinNoise(patch*5.39f+row*.642f,s*.235f);
                float r=r0+Mathf.Sin(f*4.6f+patch*.62f)*1.65f+Mathf.Sin(s*.21f+row*.27f)*.17f;
                float width=.55f+variation*.125f+.045f*Mathf.Sin(s*2.75f+row*.64f);
                float h=.369f+.122f*variation+.066f*Mathf.Sin(s*2.41f+patch*.63f)
                        +.026f*Mathf.Sin(s*6.12f+row*.89f);
                if (!Ground(s,r,out var c) || !Ground(s,r-width,out var low) ||
                    !Ground(s,r+width,out var high) || Mathf.Abs(low.y-high.y)>.647f ||
                    !WufengSite.Clear(c.x,c.z,width+.06f) ||
                    (row==2 && Mathf.Abs(f-.365f)<.026f && patch%2==0))
                { Finish();continue; }
                if(section.Count>0)
                {
                    var q=section[^1];
                    if((c-q.Center).sqrMagnitude>1.92f || Mathf.Abs(c.y-q.Center.y)>.64f)
                        Finish();
                }
                section.Add(new TeaRing(s,r,width,h,variation,c));
            }
            Finish();
            if(emitted>0) teaRuns+=emitted;
        }

        bool AnchoredCrown(Vector3[,] p,float[,] growth)
        {
            int count=p.GetLength(0), width=p.GetLength(1);
            int samples=0, rays=0;
            float maxGap=float.NegativeInfinity,maxCollider=float.NegativeInfinity,maxWind=0f;
            bool Check(Vector3 a,float strength,bool sampleCollider)
            {
                if (!ground.TrySampleHeight(a,out float groundY) ||
                    float.IsNaN(groundY) || float.IsInfinity(groundY)) return false;
                float lift=a.y-groundY;
                maxGap=Mathf.Max(maxGap,lift);
                // WufengAnimeFoliage uses UV.y for sway when _UseVertexColor=1.
                // The length bound includes both X and Z, whatever the time/phase.
                maxWind=Mathf.Max(maxWind,TeaWindM*1.221f*Mathf.Clamp01(strength));
                if(lift>MaxRootLiftM ||maxWind>=.00001f)return false;
                samples++;
                if(sampleCollider)
                {
                    if(!Physics.Raycast(a+Vector3.up*.55f, Vector3.down,out var hit,1.10f,~0,
                        QueryTriggerInteraction.Ignore) || !(hit.collider is TerrainCollider)) return false;
                    float live=a.y-hit.point.y;
                    if(live>MaxRootLiftM) return false;
                    maxCollider=Mathf.Max(maxCollider,live);
                    rays++;
                }
                return true;
            }
            foreach(int k in new[]{0,width-1})
                for(int j=0;j<count-1;++j)
                    for(int q=0;q<4;++q)
                    {
                        float t=q/4f;
                        if(!Check(Vector3.Lerp(p[j,k],p[j+1,k],t),Mathf.Lerp(growth[j,k],growth[j+1,k],t),
                                  q==2 && j%3==0)) return false;
                    }
            foreach(int j in new[]{0,count-1})
                for(int k=0;k<width-1;++k)
                    for(int q=0;q<3;++q)
                    {
                        float t=q/3f;
                        if(!Check(Vector3.Lerp(p[j,k],p[j,k+1],t),Mathf.Lerp(growth[j,k],growth[j,k+1],t),
                                  q==1 && k%3==0)) return false;
                    }
            if(!Check(p[count-1,width-1],growth[count-1,width-1],true))return false;
            teaRootPoints+=samples;teaColliderPoints+=rays;
            teaMaxRootGap=Mathf.Max(teaMaxRootGap,maxGap);
            teaMaxColliderGap=Mathf.Max(teaMaxColliderGap,maxCollider);
            teaMaxRootWind=Mathf.Max(teaMaxRootWind,maxWind);
            return true;
        }

        void Frames(WufengWalkMesh m)
        {
            var stone = m.Asset("FieldStoneA",new Color(.37f,.37f,.33f));
            var stone2 = m.Asset("FieldStoneB",new Color(.32f,.34f,.31f));
            var timber = m.Tint("weathered wood",new Color(.255f,.229f,.179f));
            var rnd = new System.Random(20261217);
            // Outside the crossing's foundation and north connector at R19.7.
            // Short and discontinuous low walls make the perspective readable without
            // masking the arms/signal. No route conditioning comes from these elements.
            foreach (var lane in new[] {(s:189.7f,r:11.4f),(s:179.9f,r:-11.6f),
                                        (s:179.8f,r:15.35f),(s:190.1f,r:-16.1f)})
            {
                int elements=0;
                for (int j=0;j<6;++j)
                {
                    float r=lane.r + (lane.r>0?1f:-1f)*.51f*j;
                    if (!Ground(lane.s,r,out var a) ||
                        !WufengSite.Clear(a.x,a.z,.28f)) continue;
                    if (!IsSurface(a, .22f, 1.5f)) continue;
                    float h=.21f+(float)rnd.NextDouble()*.18f;
                    var b=line.SampleAt(lane.s);
                    var q=Quaternion.LookRotation(b.Right,Vector3.up)*Quaternion.Euler(0,6f*(j%3-1),0);
                    m.Box(a+Vector3.up*(h*.42f),new Vector3(.39f,h,.54f),q,j%3==0?stone2:stone);
                    if (j==1||j==4)
                        m.Box(a+Vector3.up*(h+.033f),new Vector3(.37f,.073f,.46f),q,timber);
                    elements++;
                }
                if (elements>0) fences++;
            }
            // Tea-hill retaining stones are below R=-20 and outside any occupied route.
            foreach (float start in new[]{39f,72f})
            {
                int yes=0;
                for (int i=0;i<11;++i)
                {
                    float s=start+i*.58f;
                    float r=-21.8f+Mathf.Sin(s*.2f)*.38f;
                    if (!Ground(s,r,out var p)||!WufengSite.Clear(p.x,p.z,.40f))continue;
                    if (!IsSurface(p,.24f,1.6f)) continue;
                    Quaternion q=Quaternion.LookRotation(line.SampleAt(s).Forward,Vector3.up)*
                        Quaternion.Euler(0f,9f*(i%3-1),0f);
                    float h=.19f+(float)rnd.NextDouble()*.27f;
                    m.Box(p+Vector3.up*h*.38f,new Vector3(.43f,h,.59f),q,i%4==2?stone2:stone);
                    yes++;
                }
                if (yes>0) fences++;
            }
        }

        bool IsSurface(Vector3 p,float maxUp,float elevation)
        {
            if (!Physics.Raycast(p+Vector3.up*elevation,Vector3.down,out var hit,elevation+.25f,
                ~0,QueryTriggerInteraction.Ignore)) return false;
            return hit.collider is TerrainCollider && Mathf.Abs(hit.point.y-p.y)<maxUp;
        }

        internal void Proposals(bool enabled)
        {
            if (!enabled)
            {
                if (fares != null && fares.Root) fares.Root.gameObject.SetActive(false);
                return;
            }
            if (fares != null) { fares.Root.gameObject.SetActive(true);return; }
            var draft = new WufengWalkMesh(root,"WF_Optional_Village_Footprint_Survey");
            try
            {
                BuildProposals(draft);
                draft.Flush();
                // Protect the original railway corridor even if a candidate survey shifts.
                var zero=line.SampleAt(0);
                var axis=Vector3.ProjectOnPlane(zero.Right,Vector3.up).normalized;
                foreach (var r in draft.Root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Bounds b=r.bounds;
                    float side=Vector3.Dot(b.center-zero.Position,axis)-
                        Mathf.Abs(axis.x)*b.extents.x-Mathf.Abs(axis.z)*b.extents.z;
                    Need(side>20f,"村屋勘查轮廓靠近现有股道；隐藏轮廓。");
                }
                fares = draft;
            }
            catch { draft.Dispose();throw; }
        }

        void BuildProposals(WufengWalkMesh d)
        {
            var clay = d.Tint("washed clay",new Color(.57f,.493f,.397f));
            var white = d.Tint("chalk wash",new Color(.66f,.646f,.561f));
            var stone = d.Tint("old foundation",new Color(.32f,.342f,.315f));
            var roof = d.Tint("grey roof",new Color(.254f,.289f,.298f));
            var brick = d.Tint("brick shell",new Color(.435f,.288f,.223f));
            var wood = d.Tint("timber shadow",new Color(.206f,.204f,.174f));
            var ash = d.Tint("shutter grey",new Color(.326f,.361f,.345f));
            // Candidates only for unnamed farmyards; the four named existing references
            // and the river basin await canonical layout. Stay clear of K0+185 and the actual Docks.
            foreach (var x in new[] { (s:62.0f,r:29.4f,w:5.8f,l:8.2f,h:3.16f,old:true),
                                       (s:81.1f,r:33.6f,w:5.3f,l:8.8f,h:3.70f,old:false),
                                       (s:116.0f,r:26.5f,w:5.1f,l:7.1f,h:3.02f,old:true),
                                       (s:149.5f,r:31.9f,w:5.2f,l:8.0f,h:3.38f,old:false)})
            {
                var rot=Quaternion.LookRotation(line.SampleAt(x.s).Right,Vector3.up)*Quaternion.Euler(0,x.old?-11:9,0);
                if (!FootprintSweep(x.s,x.r,x.l,x.w,rot,2.35f,out var at,out float drop))
                { skipped.Add("北坡农舍 "+x.s.ToString("F0")); continue; }
                var wall=x.old?clay:white;
                d.Box(at-Vector3.up*(drop*.5f),new Vector3(x.l+.36f,drop+.04f,x.w+.24f),rot,stone);
                House(d,at,rot,x.l,x.w,x.h,wall,roof,wood,ash);
                houses++;
            }

            // Footprint along the contour, not a false ground-level road to a finished tea factory.
            // The smokestack is silent and remains a landmark in mist.
            var factoryRot=Quaternion.LookRotation(line.SampleAt(-64).Right,Vector3.up);
            if (FootprintSweep(-64,46.2f,12.8f,5.3f,factoryRot,2.5f,out var plant,out float fall))
            {
                d.Box(plant-Vector3.up*fall*.51f,new Vector3(13.16f,fall+.11f,5.70f),factoryRot,stone);
                House(d,plant,factoryRot,12.8f,5.3f,4.26f,brick,roof,wood,ash);
                d.Tube(plant+factoryRot*new Vector3(-5.8f,-fall,1.72f),.52f,.37f,11.3f+fall,10,brick);
                houses++;
            }
            else skipped.Add("茶厂台基标高");

            // Decision: north river and new western depot/sidings are paper-only.
            // No fallback terrain branch can build these even if a newer DEM becomes flatter.
        }

        bool FootprintSweep(float s,float r,float w,float l,Quaternion rot,float range,out Vector3 at,out float fill)
        {
            // Small neighborhoods only for unsettled farm/landmark silhouettes.
            // Do not shift a named character, mainline, road, stand or station.
            foreach (var delta in new[]{(0f,0f),(-3.6f,0f),(3.6f,0f),(0f,-1.25f),(0f,1.18f),
                                         (-2.9f,-1.3f),(2.9f,1.3f),(-5.0f,-1.0f),(4.8f,.65f)})
                if (Footprint(s+delta.Item1,r+delta.Item2,w,l,rot,range,out at,out fill,false))
                {
                    Debug.Log($"[WF WALK SURVEY] accepted nominal S{s:F1}/R{r:F1} at S{s+delta.Item1:F1}/R{r+delta.Item2:F1}, grade fill {fill:F2}m.");
                    return true;
                }
            return Footprint(s,r,w,l,rot,range,out at,out fill);
        }

        bool Footprint(float s,float r,float w,float l,Quaternion rot,float maxDelta,
            out Vector3 at,out float fill,bool log=true)
        {
            void Reason(string msg) { if(log) Debug.Log("[WF WALK SURVEY] S"+s.ToString("F1")+
               "/R"+r.ToString("F1")+" rejected: "+msg); }
            fill=0;
            if (!Ground(s,r,out at)) { Reason("no native terrain sample");return false; }
            var bounds=new List<float>();
            for (int i=-2;i<=2;++i)
            for (int j=-2;j<=2;++j)
            {
                Vector3 p=at+rot*new Vector3(i*w*.25f,0,j*l*.25f);
                if (!ground.TrySampleHeight(p,out float h)) { Reason("outer edge outside terrain"); return false; }
                if (!WufengSite.Clear(p.x,p.z,.43f)) { Reason("reserved at "+p.ToString("F2")); return false; }
                p.y=h;
                if (!IsSurface(p,.23f,4.3f)) { Reason("native footing hidden or blocked at "+p.ToString("F2")); return false; }
                bounds.Add(h);
            }
            float lo=bounds.Min(), hi=bounds.Max();
            if (hi-lo>maxDelta) { Reason("grade span "+(hi-lo).ToString("F2")+"m exceeds "+maxDelta.ToString("F2")+"m"); return false; }
            at.y = hi + .08f;
            fill = hi-lo+.18f;
            return true;
        }

        static void House(WufengWalkMesh d,Vector3 at,Quaternion q,float w,float l,float h,
            Material wall,Material roof,Material fascias,Material window)
        {
            d.Box(at+Vector3.up*h*.5f,new Vector3(w,h,l),q,wall);
            d.SolidRoof(at,q,w,l,h-.02f,h+1.18f,roof,fascias);
            for (int i=-1;i<=1;++i)
            {
                float x=i*w*.28f;
                float face=-l*.5f-.02f+(i==1?-.006f:0f);
                d.Box(at+q*new Vector3(x,h*.53f,face),new Vector3(i==0?.68f:.62f,i==0?h*.65f:.72f,.061f),q,window);
                if (i!=0) d.Box(at+q*new Vector3(x,h*.53f-.42f,face),new Vector3(.79f,.07f,.12f),q,fascias);
            }
        }

        public void Dispose()
        {
            fares?.Dispose(); fares=null;
            near?.Dispose(); near=null;
        }
    }
}
#endif

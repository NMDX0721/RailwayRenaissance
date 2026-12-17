#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using RailwayRenaissance.World.VillageDraft;
using Object=UnityEngine.Object;
using Kit=RailwayRenaissance.World.EditorTools.WufengGinkgoSquareProps.Kit;
using MeshDraft=RailwayRenaissance.World.EditorTools.WufengGinkgoSquareProps.Builder;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Opt-in actual corridor square; existing station/street rail, 185m road and
    /// home locations are not moved. No TerrainData clone/occupancy/default map edits.</summary>
    public static class WufengGinkgoSquarePreview
    {
        const string Menu="Railway/World/Wufeng Whitebox/Old Ginkgo Yard/";
        const string RootName="WF_Ginkgo_Yard_Walkable_Preview";
        const string GroundShader="Assets/Shaders/World/WufengGinkgoSquareGround.shader";
        // x = east along the rails, z = north. The two approved direction relationships
        // have more authority than approximate pixel scale on a drawn map.
        static readonly Vector2[] Outline={
            new Vector2(-6.94f,-.71f),new Vector2(-5.39f,-1.38f),new Vector2(-3.10f,-1.83f),
            new Vector2(-.70f,-1.87f),new Vector2(1.07f,-1.66f),new Vector2(4.37f,-1.78f),
            new Vector2(6.83f,-.90f),new Vector2(6.74f,.42f),new Vector2(6.11f,1.36f),
            new Vector2(4.68f,1.64f),new Vector2(1.72f,1.76f),new Vector2(-1.81f,1.80f),
            new Vector2(-3.77f,1.47f),new Vector2(-6.25f,1.33f),new Vector2(-7.04f,.54f)
        };

        static Kit kit;
        static Plan selected;
        static List<Vector3> fromStreet,toVillage,toWest;
        static Material soil;
        static readonly Vector3 Up=Vector3.up;
        static readonly Vector3 Down=Vector3.down;

        sealed class Plan
        {
            internal WufengVillageRoute road;
            internal Scene scene;
            internal float s,n,baseY,fill;
            internal Quaternion rot;
            internal Vector3 origin;
            internal readonly List<Vector3> props=new List<Vector3>();
            internal Transform root;
            internal Collider yardFloor;
            internal float Y(float x,float z) => baseY-.014f*x+.046f*z+.010f*Mathf.Sin(x*.81f+z*.88f);
            internal Vector3 World(float x,float z,float y) => origin+rot*new Vector3(x,y,z);
            internal Vector3 Local(Vector3 w)=>Quaternion.Inverse(rot)*(w-origin);
            internal Vector3 Walk(float x,float z)=>new Vector3(x,Y(x,z),z);
            internal Vector3 Geo(float s0,float n0,float y) =>WufengVillageRoute.World(road.Alignment,new WufengRouteLayout.Point(s0,n0,y));
        }

        internal static Transform Current=>selected?.root;
        internal static (float station,float north) GeographicCenter => selected==null?(0f,0f):(selected.s,selected.n);
        internal static IReadOnlyList<Vector3> StreetApproach=>fromStreet;
        internal static IReadOnlyList<Vector3> VillageApproach=>toVillage;
        internal static IReadOnlyList<Vector3> FarmApproach=>toWest;

        static void Need(bool condition,string why)
        {
            if(!condition)throw new InvalidOperationException("[WF ginkgo] "+why);
        }

        static WufengVillageRoute Route()
        {
            var road=Object.FindAnyObjectByType<WufengVillageRoute>();
            Need(EditorApplication.isPlaying&&SceneManager.GetActiveScene().name=="WufengCorridor_V1" &&
                 !WufengSite.Building&&road&&road.Surface&&road.Crossing,
                 "Open WufengCorridor_V1 with Village route enabled and wait for the active site.");
            Need(Math.Abs(road.Alignment.CrossingWufengS-185f)<.10f,"Reference crossing is not K0+185.");
            return road;
        }

        [MenuItem(Menu+"1 Survey the north station spur (read-only)")]
        public static void Survey()
        {
            var r=Route();
            foreach(float c in new[]{39.50f,41.06f,43.10f,44.80f})
                foreach(float n in new[]{23.44f,23.28f,23.10f})
                    try
                    {
                        var p=MakePlan(r,c,n);
                        var l=BuildEnds(p);
                        Debug.Log($"[WF GINKGO SURVEY] ACCEPT s={c:F2} north={n:F2} yard={p.baseY:F3} max fill={p.fill:F3}, main={Span(l.main):F2}m, village={Span(l.village):F2}m, western footpath={Span(l.west):F2}m");
                    }
                    catch(InvalidOperationException e){Debug.Log($"[WF GINKGO SURVEY] REJECT s={c:F2} north={n:F2}: {e.Message}");}
        }

        [MenuItem(Menu+"2 Place walkable Ginkgo yard in Play")]
        public static void Place()
        {
            var road=Route();
            Need(!Current&&!GameObject.Find(RootName),"Remove the previous ginkgo preview first.");
            var misses=new List<string>();
            foreach(float s in new[]{41.06f,39.50f,43.10f,44.80f})
            {
                foreach(float n in new[]{23.44f,23.28f,23.10f})
                {
                    try
                    {
                        var p=MakePlan(road,s,n);
                        var routes=BuildEnds(p);
                        PlacePlan(p,routes.main,routes.village,routes.west);
                        return;
                    }
                    catch(InvalidOperationException ex)
                    {
                        misses.Add($"{s:F2}/{n:F2}: {ex.Message}");
                        Clear();
                    }
                }
            }
            throw new InvalidOperationException("No acceptable north terrace without moving protected geometry:\n"+string.Join("\n",misses));
        }

        static void AddGroundLook(MeshDraft b,Vector3 at,float stone,float coverage,float wear,float rich)
        {
            b.P(at,new Vector2(at.x,at.z),new Color(Mathf.Clamp01(stone),Mathf.Clamp01(coverage),
                  Mathf.Clamp01(wear),Mathf.Clamp01(rich)));
        }
        static float Curve(float a,float b,float u)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,u));
        static Vector3 Flat(Vector3 p)=>Vector3.ProjectOnPlane(p,Up);
        static float Span(List<Vector3> p)
        {
            float len=0;
            for(int i=1;i<p.Count;i++)len+=Flat(p[i]-p[i-1]).magnitude;
            return len;
        }
        static float Native(Scene scene,Vector3 q)
        {
            var t=WufengSite.TileAt(q.x,q.z);
            Need(t&&t.gameObject.scene==scene,"No live terrain inside the loaded station.");
            return t.SampleHeight(q)+t.transform.position.y;
        }

        static bool Inside(Vector2 t)
        {
            bool inside=false;
            for(int i=0,j=Outline.Length-1;i<Outline.Length;j=i++)
            {
                var a=Outline[i];var b=Outline[j];
                if(((a.y>t.y)!=(b.y>t.y)) &&
                   t.x < (b.x-a.x)*(t.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
        static Plan MakePlan(WufengVillageRoute road,float s,float north)
        {
            var a=road.Alignment;
            var p=new Plan{road=road,scene=road.gameObject.scene,s=s,n=north};
            var tangent=a.SampleAt(s);var dir=Flat(tangent.Right).normalized;
            p.rot=Quaternion.LookRotation(dir,Up);p.origin=p.Geo(s,north,0);
            Need(Vector3.Dot(Flat(tangent.Forward).normalized,p.rot*Vector3.right)>.998f,
                 "Lost east/north map relation.");
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int covered=0;
            for(float x=-7.1f;x<7.15f;x+=.158f)
            for(float z=-1.94f;z<1.86f;z+=.153f)
            {
                if(!Inside(new Vector2(x,z)))continue;
                float y=Native(p.scene,p.World(x,z,0))+.014f-p.Y(x,z);
                lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);covered++;
            }
            Need(covered>1100,"Only an incomplete landform was sampled.");
            p.baseY=hi+.014f;p.fill=hi-lo+.021f;
            Need(p.fill<.98f,"Bench would need excessive height above existing hillside: "+p.fill.ToString("F3"));
            // Treat true hard barriers as constraints, never move the route's guardrail
            // or use the 185 m crossing as a shortcut.
            Vector3 c=p.World(-.05f,-.04f,p.baseY+.90f);
            var blockers=Physics.OverlapBox(c,new Vector3(6.70f,.87f,1.70f),p.rot,~0,QueryTriggerInteraction.Ignore)
                  .Where(x=>x && x.gameObject.scene==p.scene && x is not TerrainCollider)
                  .Select(x=>x.name).Distinct().Take(10).ToArray();
            Need(blockers.Length==0,"Existing hard objects inside surveyed terrace: "+string.Join(", ",blockers));
            return p;
        }

        static float PathProbe(Plan p,Vector3 u)
        {
            return Native(p.scene,p.World(u.x,u.z,0))-p.origin.y;
        }
        static Vector3 WfEdge(Plan p,float chain,bool center=false)
        {
            var at=WufengRouteLayout.At(chain);
            Vector3 c=p.Geo(chain,at.C.R+(center?.28f:.84f),at.C.Y);
            Need(Physics.Raycast(c+Up*.155f,Down,out var hit,.41f,~0,QueryTriggerInteraction.Ignore) &&
                hit.collider==p.road.Surface,"Cannot join the real walking deck at chainage "+chain.ToString("F2"));
            var l=p.Local(c);l.y=hit.point.y+.0015f;return l;
        }

        static (List<Vector3> main,List<Vector3> village,List<Vector3> west) BuildEnds(Plan p)
        {
            float start=Mathf.Max(32.86f,p.s-8.4f);
            var first=WfEdge(p,start,true);
            var entryA=p.Local(p.Geo(start+.65f,21.42f,0));
            var entryB=p.Local(p.Geo(start+3.11f,22.07f,0));
            var entryC=p.Local(p.Geo(p.s-1.85f,p.n-1.56f,0));
            var inGate=p.Walk(-.82f,-1.15f);
            var main=StripCenters(p,new[]{first,entryA,entryB,entryC,inGate},1.76f,.178f,.93f);

            var second=WfEdge(p,p.s+11.39f,true);
            var departA=p.Walk(4.98f,-.795f);
            var departB=p.Local(p.Geo(p.s+6.57f,p.n-1.59f,0));
            var departC=p.Local(p.Geo(p.s+8.54f,21.54f,0));
            var village=StripCenters(p,new[]{departA,departB,departC,second},1.64f,.165f,.88f);

            var westStart=p.Walk(-5.88f,-.31f);
            var westB=p.Walk(-6.99f,-.08f);
            var westC=p.Walk(-9.37f,-.98f);
            var westEnd=p.Walk(-11.39f,-.33f);
            westEnd.y=PathProbe(p,westEnd)+.006f;
            var west=StripCenters(p,new[]{westStart,westB,westC,westEnd},1.19f,.23f,1f,true);
            return(main,village,west);
        }

        static List<Vector3> StripCenters(Plan p,Vector3[] anchors,float width,float maxGrade,float maxFill,bool west=false)
        {
            var r=new List<Vector3>(); float dist=0;
            for(int i=1;i<anchors.Length;i++)dist+=Flat(anchors[i]-anchors[i-1]).magnitude;
            Need(dist>3.5f&&dist<19f,"Unreasonable connection length "+dist.ToString("F3"));
            float along=0;
            for(int i=1;i<anchors.Length;i++)
            {
                var a=anchors[i-1];var b=anchors[i];
                float span=Flat(b-a).magnitude;
                int n=Mathf.Max(1,Mathf.CeilToInt(span/.156f));
                for(int j=i==1?0:1;j<=n;j++)
                {
                    float t=j/(float)n;
                    var at=Vector3.Lerp(a,b,t);
                    float y=Mathf.Lerp(anchors[0].y,anchors[anchors.Length-1].y,(along+span*t)/dist);
                    r.Add(new Vector3(at.x,y,at.z));
                }
                along+=span;
            }
            var heights=new float[r.Count];
            for(int i=0;i<r.Count;i++)
            {
                var at=r[i];
                var side=Perp(r,i);
                float y=at.y;
                foreach(float f in new[]{-.44f,-.23f,0f,.23f,.44f})
                    y=Mathf.Max(y,PathProbe(p,at+side*(f*width*(west?Curve(0,5,r.Count-1-i):1f)))+.005f);
                if(Inside(new Vector2(at.x,at.z)))y=Mathf.Max(y,p.Y(at.x,at.z)+.001f);
                heights[i]=y;
            }
            heights[0]=anchors[0].y;heights[heights.Length-1]=anchors[anchors.Length-1].y;
            for(int i=1;i<r.Count;i++)heights[i]=Mathf.Max(heights[i],heights[i-1]-maxGrade*Flat(r[i]-r[i-1]).magnitude);
            for(int i=r.Count-2;i>=0;i--)heights[i]=Mathf.Max(heights[i],heights[i+1]-maxGrade*Flat(r[i+1]-r[i]).magnitude);
            Need(heights[0]-anchors[0].y<.009f&&heights[heights.Length-1]-anchors[anchors.Length-1].y<.010f,
                 $"Existing terrain at fixed walk seam (grade {maxGrade:P0}, endpoints {heights[0]-anchors[0].y:F3}/{heights[heights.Length-1]-anchors[anchors.Length-1].y:F3}).");
            float peak=0,fill=0;
            for(int i=0;i<r.Count;i++)
            {
                var at=r[i];at.y=heights[i];r[i]=at;
                if(i>0)peak=Mathf.Max(peak,Mathf.Abs(at.y-r[i-1].y)/Flat(r[i]-r[i-1]).magnitude);
                fill=Mathf.Max(fill,at.y-PathProbe(p,at));
            }
            Need(fill<=maxFill&&peak<=maxGrade+.01f,
                 $"Walk surface demands fill {fill:F3}m, grade {peak:P1}.");
            Debug.Log($"[WF GINKGO JOIN] length={dist:F3}m max grade={peak:P1} max center fill={fill:F3}m");
            return r;
        }

        static Vector3 Perp(IReadOnlyList<Vector3> p,int i)
            =>Vector3.Cross(Up,Flat(p[Math.Min(p.Count-1,i+1)]-p[Math.Max(i-1,0)]).normalized);

        static void PlacePlan(Plan p,List<Vector3> main,List<Vector3> village,List<Vector3> west)
        {
            var root=new GameObject(RootName){hideFlags=HideFlags.DontSave};
            SceneManager.MoveGameObjectToScene(root,p.scene);
            root.transform.SetPositionAndRotation(p.origin,p.rot);
            p.root=root.transform;selected=p;
            BeginCleanup();
            var k=new Kit(p.root);kit=k;
            var sh=AssetDatabase.LoadAssetAtPath<Shader>(GroundShader);
            Need(sh&&sh.isSupported,"Approved ground art not available.");
            soil=new Material(sh){name="Existing Wufeng soil and old flagstones",hideFlags=HideFlags.DontSave};
            k.transient.Add(soil);
            GroundYard(p,k);
            Join("Entrance | grey stone into tamped earth",p,k,main,1.76f,true,false);
            Join("East exit | rejoins the real village pedestrian road",p,k,village,1.64f,false,true);
            Join("West farm footpath | grades back to the original ground",p,k,west,1.19f,false,false);
            float Floor(Vector3 q)=>Inside(new Vector2(q.x,q.z))?p.Y(q.x,q.z):PathProbe(p,q);

            var tree=WufengGinkgoSquareProps.HeroGinkgo(k,p.Walk(-3.55f,.75f),Floor);
            var board=WufengGinkgoSquareProps.Blackboard(k,p.Walk(-1.30f,1.055f));
            var well=WufengGinkgoSquareProps.Well(k,p.Walk(3.38f,.27f));
            var decor=k.Node("Retaining stones and two modest planted edges",Vector3.zero);
            WufengGinkgoSquareProps.RetainingPieces(k,decor,new Vector3(-5.64f,0,-1.192f),new Vector3(-2.64f,0,-1.226f),2,Floor);
            WufengGinkgoSquareProps.RetainingPieces(k,decor,new Vector3(3.49f,0,-1.654f),new Vector3(6.25f,0,-.862f),1,Floor);
            WufengGinkgoSquareProps.RetainingPieces(k,decor,new Vector3(-6.18f,0,1.26f),new Vector3(-4.44f,0,1.48f),2,Floor);
            WufengGinkgoSquareProps.RetainingPieces(k,decor,new Vector3(-.07f,0,1.46f),new Vector3(3.31f,0,1.47f),2,Floor);
            WufengGinkgoSquareProps.BambooBed(k,decor,new Vector3(-5.07f,0,-1.89f),new Vector3(-2.86f,0,-2.24f),.13f,Floor);
            WufengGinkgoSquareProps.BambooBed(k,decor,new Vector3(6.29f,0,.94f),new Vector3(4.58f,0,1.94f),.09f,Floor);
            var reservePoint=new Vector3(8.31f,0,4.55f);
            reservePoint.y=Floor(reservePoint);
            k.Node("Reserved northeast plot | no dwelling asset placed",reservePoint);
            AddWeatheredFlags(p,k,main,village);
            AddLitter(p,k);

            Physics.SyncTransforms();
            var turnaround=p.Walk(.35f,-.61f);
            fromStreet=main.ToList();
            fromStreet.Add(turnaround);
            toVillage=new List<Vector3>{turnaround,p.Walk(2.97f,-.84f)};
            toVillage.AddRange(village);
            toWest=new List<Vector3>{turnaround,p.Walk(-2.37f,-.65f),p.Walk(-4.54f,-.49f)};
            toWest.AddRange(west);
            int tests=WalkProof(p,fromStreet,"station → ginkgo clearing");
            tests+=WalkProof(p,toVillage,"clearing → village branch");
            tests+=WalkProof(p,toWest,"clearing → west farm path");
            tests+=WalkProof(p,new List<Vector3>{turnaround,p.Walk(-.72f,-.42f),p.Walk(-1.17f,.17f)},
                 "read chalkboard frontage");
            tests+=WalkProof(p,new List<Vector3>{turnaround,p.Walk(1.65f,-.79f),p.Walk(2.35f,-.40f)},
                 "well frontage");
            Need(tree&&board&&well&&p.yardFloor,"Missing modeled square object.");
            Debug.Log($"[WF GINKGO] WALK_OK {tests} feet/capsule samples in both directions and sizes; " +
                $"center K0+{p.s:F2} N {p.n:F2}, survey floor {p.baseY:F3}, fill {p.fill:F3}m, {k.TriangleCount} authored triangles (includes both tree LODs).");
        }

        static void GroundYard(Plan p,Kit k)
        {
            var b=new MeshDraft();
            var edge=new List<Vector2>();
            for(int j=0;j<Outline.Length;j++)
            {
                var a=Outline[j];var q=Outline[(j+1)%Outline.Length];
                int steps=Mathf.CeilToInt(Vector2.Distance(a,q)/.20f);
                for(int n=0;n<steps;n++)edge.Add(Vector2.Lerp(a,q,n/(float)steps));
            }
            const int rings=15;
            int nEdge=edge.Count;
            AddGroundLook(b,p.Walk(0,0),0,0,1,.29f);
            for(int i=1;i<=rings;i++)
            {
                for(int j=0;j<nEdge;j++)
                {
                    float radius=i/(float)rings;
                    var q=edge[j]*radius;
                    var pt=p.Walk(q.x,q.y);
                    if(i==rings)
                    {
                        // A variable, buried toe crosses the existing land only
                        // at its own soft edge; never extends across old paving.
                        var v=edge[j].normalized;
                        float lip=.16f+Mathf.PerlinNoise(q.x*.61f+18.2f,q.y*.78f)*.31f;
                        pt.x+=v.x*lip;pt.z+=v.y*lip;
                        pt.y=Mathf.Min(pt.y-.039f,PathProbe(p,pt)-.026f);
                    }
                    float wear=1f-Curve(.55f,.99f,radius);
                    AddGroundLook(b,pt,.034f,Curve(.68f,1,radius),wear,
                        Mathf.Clamp01(.50f+q.y*.23f));
                }
            }
            for(int i=1;i<=rings;i++)
            for(int j=0;j<nEdge;j++)
            {
                if(i==1)b.Up(0,1+j,1+(j+1)%nEdge);
                else
                {
                    int a=1+(i-2)*nEdge+j,q0=1+(i-2)*nEdge+(j+1)%nEdge;
                    b.Up(a,q0,q0+nEdge); b.Up(a,q0+nEdge,a+nEdge);
                }
            }
            var t=k.Emit("Merged low earth clearing with buried toe",b,soil,cast:false);
            p.yardFloor=t.gameObject.AddComponent<MeshCollider>();
            ((MeshCollider)p.yardFloor).sharedMesh=t.GetComponent<MeshFilter>().sharedMesh;
        }

        static void Join(string name,Plan p,Kit k,List<Vector3> track,float width,bool entrance,bool towardStreet)
        {
            var b=new MeshDraft();
            const int columns=11;
            float length=Span(track),dist=0;
            for(int i=0;i<track.Count;i++)
            {
                var c=track[i];
                if(i>0)dist+=Flat(c-track[i-1]).magnitude;
                var side=Perp(track,i);
                for(int j=0;j<columns;j++)
                {
                    float x=j/(float)(columns-1)*2f-1f,f=Mathf.Abs(x);
                    float ext=f<.67f?width*.5f*f/.67f:width*.5f+.49f*Curve(.67f,1f,f);
                    float irregular=(Mathf.PerlinNoise(c.x*.58f+(x<0?61:11),c.z*1.11f)-.5f)*.18f*Curve(.74f,1,f);
                    var pos=c+side*Mathf.Sign(x)*(ext+irregular);
                    float native=PathProbe(p,pos);
                    float toe=Curve(.68f,1,f);
                    pos.y=Mathf.Lerp(c.y+.0015f,Mathf.Min(c.y-.031f,native-.028f),toe);
                    // West is an unpaved farm footpath: its last 80 cm feathers
                    // to surveyed natural soil, not a shelf that a mouse hits.
                    if(!entrance&&!towardStreet)
                    {
                        float dissolve=Curve(length-.86f,length-.06f,dist);
                        float ground= native + Mathf.Lerp(.0027f,-.022f,Curve(.63f,1f,f));
                        pos.y=Mathf.Lerp(pos.y,ground,dissolve);
                    }
                    bool room=Inside(new Vector2(pos.x,pos.z))&&f<.67f;
                    if(room)pos.y=Mathf.Max(pos.y,p.Y(pos.x,pos.z)+.0039f);
                    float cover=Curve(.32f,.98f,f);
                    float stone=(entrance?1f-Curve(.96f,3.30f,dist):towardStreet?Curve(length-2.45f,length-.54f,dist)*.77f:0f)
                        *(1f-Curve(.47f,.94f,f));
                    bool roadLip=entrance&&dist<.82f||towardStreet&&dist>length-.82f;
                    // Only the contacts align with the real existing deck.
                    if(roadLip&&f<.68f)
                       pos.y=Mathf.Max(pos.y,c.y+.0011f);
                    AddGroundLook(b,pos,stone,cover,1f-Curve(.33f,.86f,f),Curve(.48f,.80f,f)*.7f);
                }
                if(i==0)continue;
                for(int j=0;j<columns-1;j++)
                {
                    int a=(i-1)*columns+j;
                    b.Up(a,a+1,a+columns+1);b.Up(a,a+columns+1,a+columns);
                }
            }
            var t=k.Emit(name,b,soil,cast:false);
            t.gameObject.AddComponent<MeshCollider>().sharedMesh=t.GetComponent<MeshFilter>().sharedMesh;
        }

        static void AddWeatheredFlags(Plan p,Kit k,List<Vector3> main,List<Vector3> east)
        {
            var stone=new MeshDraft();
            foreach(var g in new[]{main,east})
            {
                
                for(int i=1;i<g.Count-1;i+=4)
                {
                    float norm=i/(float)(g.Count-1);
                    bool allowed=g==main?(norm>.11f&&norm<.58f):(norm>.65f&&norm<.94f);
                    if(!allowed)continue;
                    var a=g[i];var right=Perp(g,i);var ds=g[i+1]-g[i-1];var step=Flat(ds).normalized; float grade=ds.y/Mathf.Max(.01f,Flat(ds).magnitude);
                    float f=g==main?1f-Curve(.37f,.65f,norm):Curve(.55f,.95f,norm);
                    int inRow=k.Hit(.43f)?2:1;
                    for(int j=0;j<inRow;j++)
                    {
                        if(!k.Hit(.45f+.36f*f))continue;
                        var center=a+right*(inRow==1?k.Pick(-.46f,.31f):(j==0?-1:1)*k.Pick(.24f,.42f));
                        center+=step*k.Pick(-.14f,.13f); center.y+=Vector3.Dot(center-a,step)*grade;
                        var color=Color.white;
                        float radius=k.Pick(.122f,.31f);
                        int core=stone.P(center+Up*.0041f, new Vector2(center.x,center.z),color);
                        int v=stone.v.Count;
                        for(int n=0;n<8;n++)
                        {
                            float t=n/8f*Mathf.PI*2+k.Pick(-.12f,.13f);
                            var q=center+right*(Mathf.Sin(t)*radius*k.Pick(.83f,1.14f))+
                                  step*(Mathf.Cos(t)*radius*k.Pick(.54f,.82f))-Up*.0049f;
                            q.y+=Vector3.Dot(q-center,step)*grade; stone.P(q,new Vector2(q.x,q.z),color);
                        }
                        for(int n=0;n<8;n++)stone.Up(core,v+n,v+(n+1)%8);
                    }
                }
            }
            if(stone.v.Count>0)k.Emit("Scattered old set stones at stone–dirt seam",stone,k.stone,cast:false);
        }

        static void AddLitter(Plan p,Kit k)
        {
            var b=new MeshDraft();
            for(int j=0;j<190;j++)
            {
                float angle=k.Pick(0,6.283185f),rad=k.Pick(.44f,3.5f);
                float x=-3.30f+Mathf.Sin(angle)*rad,z=.88f+Mathf.Cos(angle)*rad*.72f;
                if(!Inside(new Vector2(x,z))||k.Hit(.12f))continue;
                var q=p.Walk(x,z)+Up*.0085f;
                float size=k.Pick(.022f,.061f);
                float t=k.Pick(0,6.28f);
                var v=new Vector3(Mathf.Cos(t),0,Mathf.Sin(t))*size;
                var c=Vector3.Cross(v,Up);
                var pigment=Color.Lerp(new Color32(135,119,31,255),new Color32(214,181,59,255),k.Pick(.32f,.85f)); pigment.a=0f;
                int a=b.P(q-v*.94f,Vector2.zero,pigment),m=b.P(q+c*.85f+v*.30f,Vector2.up,pigment),
                    n=b.P(q+v*.25f,Vector2.one,pigment),s=b.P(q-c*.84f+v*.43f,Vector2.right,pigment);
                b.Up(a,m,n);b.Up(a,n,s);
            }
            if(b.v.Count>0)k.Emit("Sparse leaf scatter in shade, not a tiled decal",b,k.leaves,cast:false);
        }

        static int WalkProof(Plan p,List<Vector3> route,string label)
        {
            int total=0;
            foreach(bool small in new[]{false,true})
            foreach(bool reverse in new[]{false,true})
            {
                var order=new List<Vector3>(route);
                if(reverse)order.Reverse();
                float scale=small?CorridorMouseAvatar.TraversalScale:1f;
                var feet=p.World(order[0].x,order[0].z,order[0].y);
                Need(Physics.Raycast(feet+Up*.21f,Down,out var h,.69f,~0,QueryTriggerInteraction.Ignore),
                    label+" has no starting surface.");
                feet.y=h.point.y;
                Need(CorridorBodyClearance.CanStand(feet,scale),label+" starting capsule blocked.");
                for(int i=1;i<order.Count;i++)
                {
                    var a=order[i-1];var b=order[i];
                    int cells=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.029f));
                    for(int j=1;j<=cells;j++)
                    {
                        var l=Vector3.Lerp(a,b,j/(float)cells);
                        var desired=p.World(l.x,l.z,l.y);
                        var delta=desired-feet;delta.y=0;
                        var advance=small?CorridorBodyClearance.MoveSmall(feet,delta,scale):
                                          CorridorBodyClearance.Move(feet,delta,false,false,out _);
                        Need((advance-delta).sqrMagnitude<.00000036f,
                             label+" body blocked at "+l.ToString("F3")+" mouse="+small+" reverse="+reverse);
                        feet+=advance;
                        Need(Physics.Raycast(feet+Up*.17f,Down,out h,.62f,~0,QueryTriggerInteraction.Ignore),
                             label+" missing collision ground.");
                        Need(Mathf.Abs(h.point.y-feet.y)<.1302f*scale+.0005f,
                             label+" floor step "+(h.point.y-feet.y).ToString("F4")+" at "+l.ToString("F3")+" by "+h.collider.name);
                        feet.y=h.point.y;
                        Need(CorridorBodyClearance.CanStand(feet,scale),label+" no body clearance near "+l.ToString("F3"));
                        total++;
                    }
                }
            }
            return total;
        }

        static void BeginCleanup()
        {
            EditorApplication.playModeStateChanged-=Mode;
            EditorApplication.playModeStateChanged+=Mode;
            AssemblyReloadEvents.beforeAssemblyReload-=Clear;
            AssemblyReloadEvents.beforeAssemblyReload+=Clear;
        }
        static void Mode(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Clear();}
        [MenuItem(Menu+"3 Remove Ginkgo yard preview")]
        public static void Clear()
        {
            EditorApplication.playModeStateChanged-=Mode;
            AssemblyReloadEvents.beforeAssemblyReload-=Clear;
            var p=selected;selected=null; fromStreet=toVillage=toWest=null;
            if(p?.root)
            {
                p.root.gameObject.SetActive(false);
                Dispose(p.root.gameObject);
            }
            if(kit!=null)
            {
                foreach(var x in kit.meshes)Dispose(x);
                foreach(var m in kit.transient)Dispose(m);
            }
            kit=null;soil=null;
            Physics.SyncTransforms();
        }
        static void Dispose(Object x)
        {
            if(!x)return;
            if(Application.isPlaying)Object.Destroy(x);else Object.DestroyImmediate(x);
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using Chance=System.Random;

namespace RailwayRenaissance.World.EditorTools
{
    // Standalone native meshes, not an image plane or a recolored cherry tree.
    internal static class WufengGinkgoSquareProps
    {
        const string WorldMats="Assets/Materials/World/Wufeng_";
        const string LeafShader="Assets/Shaders/World/WufengGinkgoFoliage.shader";

        internal sealed class Kit
        {
            internal Transform root;
            internal Material bark,granite,stone,wood,black,tin,band,paper,chalk,inside,leaves,bamboo;
            internal readonly List<Mesh> meshes=new();
            internal readonly List<Material> transient=new();
            internal int TriangleCount;
            internal readonly Chance rnd=new Chance(20761216);
            internal float Pick(float lo,float hi)=>lo+(float)rnd.NextDouble()*(hi-lo);
            internal bool Hit(float probability)=>rnd.NextDouble()<probability;

            internal Kit(Transform t)
            {
                root=t;
                bark=Existing("Bark"); granite=LocalRock("Weathered grey well stone",0x827e72,.51f); stone=LocalRock("Smoother unmortared coping",0x969186,.31f);
                wood=Existing("Timber_Warm"); tin=Tone("Neutral patched roof sheet",0x626457); bamboo=Existing("Bamboo_Basket");
                
                black=Tone("Old matte chalkboard",0x252e2b);
                band=Tone("Dull strap metal",0x595c57);
                paper=Tone("Corner paper",0xb1a28a);
                chalk=Tone("Worn chalk trace",0xbbb5a2);
                inside=Tone("Well throat shadow",0x201d18);
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(LeafShader);
                if(!shader||!shader.isSupported)throw new InvalidOperationException("Missing hero ginkgo leaf shader.");
                leaves=new Material(shader){name="Living yellow-green ginkgo leaves",hideFlags=HideFlags.DontSave};
                transient.Add(leaves);
            }

            internal static Material Existing(string name)
            {
                var asset=AssetDatabase.LoadAssetAtPath<Material>(WorldMats+name+".mat");
                if(!asset)throw new InvalidOperationException("Existing world palette missing: "+name);
                return asset;
            }
            Material LocalRock(string label,int tint,float grit)
            {
                // Reuse rock's actual relief normal, never paint a tiled wall texture
                // over the individually modeled joints of each old masonry block.
                var m=new Material(Existing("FieldStoneA")){name=label,hideFlags=HideFlags.DontSave};
                Color c=new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,255);
                m.SetColor("_BaseColor",c);
                m.SetFloat("_Smoothness",.086f);
                m.SetFloat("_BumpScale",grit);
                transient.Add(m);
                return m;
            }
            Material Tone(string label,int rgb)
            {
                var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=label,hideFlags=HideFlags.DontSave};
                Color c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.08f);
                transient.Add(m);return m;
            }
            internal Transform Node(string name,Vector3 at,Transform under=null)
            {
                var g=new GameObject(name){hideFlags=HideFlags.DontSave};
                g.transform.SetParent(under?under:root,false);g.transform.localPosition=at;
                return g.transform;
            }
            internal Transform Box(string name,Vector3 at,Vector3 scale,Material mat,Transform host,bool solid=false,
                float pitch=0,float yaw=0,float roll=0)
            {
                var b=new Builder();
                b.Block(Vector3.zero,scale,Quaternion.identity);
                var o=Emit(name,b,mat,host);
                o.localPosition=at;o.localRotation=Quaternion.Euler(pitch,yaw,roll);
                if(solid)o.gameObject.AddComponent<BoxCollider>().size=scale;
                return o;
            }
            internal Transform Emit(string name,Builder b,Material m,Transform host=null,bool cast=true)
            {
                var o=Node(name,Vector3.zero,host);
                var mesh=MeshAsset(name,b);
                o.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=o.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=m;
                r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
                r.receiveShadows=true;
                return o;
            }
            internal Mesh MeshAsset(string name,Builder b)
            {
                if(b.v.Count<3 || b.indices.Count<3)throw new InvalidOperationException(name+" is empty.");
                var m=new Mesh {name=name,hideFlags=HideFlags.DontSave};
                if(b.v.Count>65000)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(b.v);m.SetColors(b.colors);m.SetUVs(0,b.uv);
                m.SetTriangles(b.indices,0);m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
                meshes.Add(m);TriangleCount+=b.indices.Count/3;return m;
            }
        }

        internal sealed class Builder
        {
            internal readonly List<Vector3> v=new();internal readonly List<Vector2> uv=new();
            internal readonly List<Color32> colors=new();internal readonly List<int> indices=new();
            internal int P(Vector3 p,Vector2 u,Color c)
            {
                int i=v.Count;
                v.Add(p);uv.Add(u);colors.Add(c);return i;
            }
            internal void T(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            internal void Up(int a,int b,int c)
            {
                if(Vector3.Cross(v[b]-v[a],v[c]-v[a]).y<0f)T(a,c,b);else T(a,b,c);
            }
            internal void Q(int a,int b,int c,int d){T(a,b,c);T(a,c,d);}
            internal void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int start=v.Count;
                P(a,new Vector2(a.x+a.z,a.y+a.z),Color.white);P(b,new Vector2(b.x+b.z,b.y+b.z),Color.white);
                P(c,new Vector2(c.x+c.z,c.y+c.z),Color.white);P(d,new Vector2(d.x+d.z,d.y+d.z),Color.white);
                Q(start,start+1,start+2,start+3);
            }
            internal void Block(Vector3 at,Vector3 scale,Quaternion r)
            {
                Vector3 V(float x,float y,float z)=>at+r*Vector3.Scale(scale,new Vector3(x,y,z))*.5f;
                var a=V(-1,-1,-1);var b=V(-1,1,-1);var c=V(1,1,-1);var d=V(1,-1,-1);
                var e=V(-1,-1,1);var f=V(-1,1,1);var g=V(1,1,1);var h=V(1,-1,1);
                Face(a,b,c,d);Face(d,c,g,h);Face(h,g,f,e);Face(e,f,b,a);Face(b,f,g,c);Face(e,a,d,h);
            }
            internal void Tube(Vector3[] center,float[] radius,int sides,float seed,float ridge=.14f)
            {
                int start=v.Count;
                float run=0;
                for(int i=0;i<center.Length;i++)
                {
                    if(i>0)run+=Vector3.Distance(center[i],center[i-1]);
                    var tangent=(center[Math.Min(i+1,center.Length-1)]-center[Math.Max(0,i-1)]).normalized;
                    var n=Vector3.Cross(tangent,Vector3.forward).normalized;
                    if(n.sqrMagnitude<.5f)n=Vector3.Cross(tangent,Vector3.right).normalized;
                    var bin=Vector3.Cross(tangent,n).normalized;
                    for(int j=0;j<=sides;j++)
                    {
                        float t=j*Mathf.PI*2/sides;
                        float variation=1f+ridge*(.55f*Mathf.Sin(5*t+seed+i*.2f)+.45f*Mathf.Cos(3*t+seed+i*.28f));
                        P(center[i]+(n*Mathf.Cos(t)+bin*Mathf.Sin(t))*radius[i]*variation,
                          new Vector2(j/(float)sides*.72f,run*.63f),Color.white);
                    }
                    if(i>0)
                    for(int j=0;j<sides;j++)
                    {
                        int a=start+(i-1)*(sides+1)+j;
                        Q(a,a+1,a+sides+2,a+sides+1);
                    }
                }
                int end=v.Count-(sides+1);
                int cap=P(center[center.Length-1],Vector2.one,Color.white);
                for(int j=0;j<sides;j++)T(end+j,end+j+1,cap);
            }
        }

        internal static Transform HeroGinkgo(Kit k,Vector3 anchor,Func<Vector3,float> floor)
        {
            var tree=k.Node("Silver apricot | split trunk, fan-leaf crown",anchor);
            var wood=new Builder();var near=new Builder();var far=new Builder();
            var trunk=new[]{new Vector3(.02f,-.24f,.04f),new Vector3(.03f,.05f,.01f),new Vector3(.00f,.44f,0),
                new Vector3(-.12f,1.36f,.00f),new Vector3(-.22f,2.65f,-.10f),new Vector3(-.13f,3.89f,-.22f),
                new Vector3(.18f,5.18f,-.19f),new Vector3(.41f,6.47f,-.15f),new Vector3(.31f,7.78f,-.31f),
                new Vector3(.26f,9.05f,-.32f),new Vector3(.50f,9.91f,.02f)};
            wood.Tube(trunk,new[]{.73f,.76f,.62f,.51f,.45f,.38f,.29f,.21f,.14f,.072f,.019f},19,43,.22f);
            for(int a=0;a<8;a++)
            {
                float t=2*Mathf.PI*a/8+k.Pick(-.21f,.18f);
                var dir=new Vector3(Mathf.Sin(t),0,Mathf.Cos(t));
                float length=k.Pick(.90f,1.62f);
                var toe=dir*length;toe.y=floor(anchor+toe)-anchor.y-.029f;
                wood.Tube(new[]{new Vector3(0,k.Pick(.32f,.61f),0),dir*(length*.54f)+Vector3.up*(toe.y+.11f),toe},
                          new[]{k.Pick(.18f,.31f),k.Pick(.07f,.13f),.014f},8,t,.23f);
            }
            var shoot=new[]{(-2.9f,6.48f,.81f),(-4.26f,7.53f,.09f),(-3.12f,8.69f,-1.99f),
                (-.68f,8.42f,-3.39f),(1.72f,7.03f,-3.05f),(3.54f,7.91f,-1.51f),(4.73f,8.86f,.27f),
                (2.7f,8.20f,2.97f),(-1.10f,8.16f,3.35f),(-3.68f,7.33f,2.50f),
                (.45f,10.13f,.48f),(-1.24f,9.53f,1.55f),(2.47f,9.73f,1.06f)};
            for(int j=0;j<shoot.Length;j++)
            {
                var s=shoot[j];var tip=new Vector3(s.Item1,s.Item2,s.Item3);
                var root=trunk[Math.Min(8,3+j/3)]-Vector3.up*k.Pick(.02f,.26f);
                var elbow=Vector3.Lerp(root,tip,.48f)+new Vector3(k.Pick(-.37f,.32f),k.Pick(-.48f,.17f),k.Pick(-.24f,.24f));
                var sweep=Vector3.Lerp(elbow,tip,.61f)+new Vector3(k.Pick(-.25f,.23f),-.12f,k.Pick(-.31f,.24f));
                wood.Tube(new[]{root,elbow,sweep,tip},new[]{k.Pick(.17f,.29f)*(j<5?1:.76f),.142f,.061f,.017f},11,j,.19f);
                for(int cell=0;cell<7;cell++)
                {
                    var seed=Vector3.Lerp(elbow,tip,k.Pick(.57f,1.05f));
                    var burstW=new Vector3(k.Pick(-1.23f,1.23f),k.Pick(.07f,.76f),k.Pick(-1.19f,1.19f));
                    var c=seed+burstW;
                    wood.Tube(new[]{seed,Vector3.Lerp(seed,c,.57f)-.11f*Vector3.up,c},new[]{.029f,.018f,.0049f},6,cell,.19f);
                    for(int l=0;l<33;l++)
                    {
                        var leafAt=c+new Vector3(k.Pick(-.68f,.68f),k.Pick(-.32f,.73f),k.Pick(-.67f,.67f));
                        var leafTone=Color.Lerp(new Color32(80,115,29,255),new Color32(214,201,52,255),k.Pick(.27f,.78f));
                        if(j>=9||k.Hit(.22f))leafTone=Color.Lerp(leafTone,new Color32(226,199,52,255),.31f);
                        float roll=k.Pick(-73f,73f);
                        float yaw=k.Pick(0f,360f);
                        float pitch=k.Pick(-43f,55f);
                        float size=k.Pick(.111f,.247f); // widened just enough for this viewing distance
                        Fan(near,leafAt,size,Quaternion.Euler(pitch,yaw,roll),leafTone);
                        if(l%3==0)Fan(far,leafAt,size*1.43f,Quaternion.Euler(pitch,yaw,roll),leafTone);
                    }
                }
            }
            var bark=k.Emit("Root flare and thirteen tapering branch systems",wood,k.bark,tree);
            var l0=k.Emit("LOD0 split fan leaves",near,k.leaves,tree);
            var l1=k.Emit("LOD1 split fan leaves",far,k.leaves,tree);
            var lod=tree.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.13f,new[]{l0.GetComponent<Renderer>(),bark.GetComponent<Renderer>()}),
                              new LOD(.013f,new[]{l1.GetComponent<Renderer>(),bark.GetComponent<Renderer>()})});
            lod.RecalculateBounds();
            var col=tree.gameObject.AddComponent<CapsuleCollider>();col.radius=.53f;col.height=3.52f;col.center=new Vector3(-.06f,1.63f,0);
            return tree;
        }

        static void Fan(Builder b,Vector3 at,float scale,Quaternion rot,Color pigment)
        {
            Vector3 q(float x,float y,float z)=>at+rot*new Vector3(x,y,z)*scale;
            var margin=new[]{new Vector2(0,-.13f),new Vector2(-.28f,.20f),new Vector2(-.64f,.55f),
                new Vector2(-.62f,.81f),new Vector2(-.38f,1.03f),new Vector2(-.113f,1.11f),
                new Vector2(.03f,.80f),new Vector2(.173f,1.08f),new Vector2(.47f,1.02f),
                new Vector2(.67f,.81f),new Vector2(.64f,.55f),new Vector2(.31f,.19f)};
            int p=b.P(q(0,.35f,.123f),new Vector2(.5f,.55f),pigment*.94f);
            int a=b.v.Count;
            for(int n=0;n<margin.Length;n++)
            {
                var m=margin[n];
                b.P(q(m.x,m.y,Mathf.Abs(m.x)*.18f),new Vector2((m.x+1)*.5f,m.y),
                    Color.Lerp(pigment,pigment*1.11f,Mathf.Clamp01(m.y)));
            }
            for(int n=0;n<margin.Length;n++)b.T(p,a+n,a+(n+1)%margin.Length);
        }

        internal static Transform Well(Kit k,Vector3 spot)
        {
            var w=k.Node("Stone well | open throat, leaning lid and bucket",spot);
            var stones=new Builder();var cap=new Builder();var inlay=new Builder();
            for(int tier=0;tier<4;tier++)
            {
                int count=tier==3?12:15;
                float inner=.44f, outer=tier==3?.735f:.69f;
                for(int j=0;j<count;j++)
                {
                    float baseAngle=2*Mathf.PI*(j+(tier%2)*.47f)/count;
                    float a=baseAngle+.019f+k.Pick(0,.013f);
                    float c=baseAngle+(2*Mathf.PI/count)-k.Pick(.022f,.043f);
                    float d=k.Pick(-.028f,.024f);
                    float y0=tier*.167f-.034f+d*.55f;
                    float y1=y0+.154f;
                    var mesh=tier==3?cap:stones;
                    RingBlock(mesh,a,c,inner+k.Pick(-.018f,.014f),outer+d,y0,y1,k.Pick(-.018f,.013f));
                }
            }
            k.Emit("Worn ring of fifteen irregular masonry blocks",stones,k.granite,w);
            k.Emit("Grey hand-set coping",cap,k.stone,w);
            for(int j=0;j<22;j++)
            {
                float t=(float)j/22*Mathf.PI*2;
                float q=(float)(j+1)/22*Mathf.PI*2;
                RingBlock(inlay,t,q,.374f,.473f,-.56f,.302f,0);
                int a=inlay.P(new Vector3(Mathf.Sin(t)*.41f,-.51f,Mathf.Cos(t)*.41f),Vector2.zero,Color.white);
                int b=inlay.P(new Vector3(Mathf.Sin(q)*.41f,-.51f,Mathf.Cos(q)*.41f),Vector2.right,Color.white);
                int c=inlay.P(new Vector3(0,-.51f,0),Vector2.up,Color.white);inlay.Up(a,b,c);
            }
            k.Emit("Recessed dark throat, not a filled lid",inlay,k.inside,w,false);

            var lid=k.Node("Wooden half-cover leaned against stone",new Vector3(.73f,.42f,-.17f),w);
            lid.localRotation=Quaternion.Euler(-63,18,-4);
            var lidMesh=new Builder();
            for(int i=0;i<8;i++)
            {
                float y=Mathf.Lerp(-.331f,.332f,(i+.5f)/8);
                float span=Mathf.Sqrt(Mathf.Max(0,.35f*.35f-y*y));
                lidMesh.Block(new Vector3(0,y,0),new Vector3(span*2f,.075f,.039f),Quaternion.Euler(0,0,k.Pick(-1.3f,1.3f)));
            }
            k.Emit("Old split planks",lidMesh,k.wood,lid);
            var bucket=k.Node("Well bucket",new Vector3(.84f,.03f,.45f),w);
            var sides=new Builder();var bands=new Builder();var handle=new Builder();
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6+.024f,c=(i+1)*Mathf.PI/6-.022f;
                RingBlock(sides,a,c,.104f,.155f,0,.263f,k.Pick(-.007f,.006f));
                RingBlock(bands,a-.026f,c+.02f,.140f,.159f,.055f,.080f,0);
                RingBlock(bands,a-.026f,c+.02f,.140f,.164f,.210f,.235f,0);
            }
            var handleV=new Vector3[11];var radius=new float[11];
            for(int i=0;i<11;i++){float f=i/10f*Mathf.PI;handleV[i]=new Vector3(Mathf.Cos(f)*.16f,.23f+Mathf.Sin(f)*.158f,0);radius[i]=.011f;}
            handle.Tube(handleV,radius,7,12,.09f);
            k.Emit("Bucket staves",sides,k.wood,bucket);k.Emit("Bucket bands",bands,k.band,bucket);
            k.Emit("Bucket loop",handle,k.band,bucket);
            // A single stout cylinder proxies the ring, so the visual opening
            // is safe from a tiny incidental walk-in while the object remains scenery.
            var bump=w.gameObject.AddComponent<CapsuleCollider>();
            bump.radius=.66f;bump.height=1.32f;bump.center=new Vector3(0,.03f,0);
            return w;
        }

        internal static void RingBlock(Builder b,float a,float c,float r0,float r1,float y0,float y1,float wobble)
        {
            Vector3 P(float t,float r,float y)=>new Vector3(Mathf.Sin(t)*r,y,Mathf.Cos(t)*r);
            float m=(a+c)*.5f;float outer=r1+.015f;
            void Out(Vector3 A,Vector3 B,Vector3 C,Vector3 D)=>b.Face(D,C,B,A);
            Out(P(a,r1,y0),P(a,r1,y1),P(m,outer,y1+wobble),P(m,outer,y0+wobble*.35f));
            Out(P(m,outer,y0+wobble*.35f),P(m,outer,y1+wobble),P(c,r1,y1),P(c,r1,y0));
            Out(P(c,r0,y0),P(c,r0,y1),P(a,r0,y1),P(a,r0,y0));
            Out(P(a,r0,y1),P(c,r0,y1),P(c,r1,y1),P(a,r1,y1));
            Out(P(a,r1,y0),P(a,r0,y0),P(a,r0,y1),P(a,r1,y1));
            Out(P(c,r0,y0),P(c,r1,y0),P(c,r1,y1),P(c,r0,y1));
        }

        internal static Transform Blackboard(Kit k,Vector3 point)
        {
            var b=k.Node("Supply chalkboard under a small mended eave",point);
            b.localRotation=Quaternion.Euler(0,6.7f,0);
            var frame=new Builder();var roof=new Builder();
            frame.Block(new Vector3(-.68f,1.055f,.035f),new Vector3(.121f,2.14f,.121f),Quaternion.Euler(0,0,-1.4f));
            frame.Block(new Vector3(.67f,1.068f,.012f),new Vector3(.118f,2.125f,.138f),Quaternion.Euler(0,0,.9f));
            frame.Block(new Vector3(0,1.095f,-.014f),new Vector3(1.48f,.081f,.127f),Quaternion.identity);
            frame.Block(new Vector3(0,1.915f,.019f),new Vector3(1.51f,.096f,.126f),Quaternion.Euler(0,0,-.5f));
            frame.Block(new Vector3(0,1.090f,-.067f),new Vector3(1.38f,.041f,.167f),Quaternion.identity);
            for(int i=0;i<12;i++)
                roof.Block(new Vector3(-.805f+i*.146f,2.145f+k.Pick(-.014f,.014f),-.063f),
                    new Vector3(k.Pick(.151f,.168f),k.Pick(.045f,.061f),k.Pick(.72f,.79f)),
                    Quaternion.Euler(-13.2f,k.Pick(-1.6f,1.7f),k.Pick(-1.2f,1.4f)));
            k.Emit("Two repaired legs, rail, chalk shelf",frame,k.wood,b);
            k.Emit("Crooked short rain cover",roof,k.tin,b);
            k.Box("Tarnished green-black board",new Vector3(0,1.501f,-.031f),new Vector3(1.27f,.758f,.051f),k.black,b,true);
            k.Box("Two worn chalk ends",new Vector3(-.36f,1.126f,-.096f),new Vector3(.051f,.012f,.012f),k.chalk,b,false,1,7,0);
            k.Box("Folded corner note",new Vector3(.395f,1.388f,-.063f),new Vector3(.139f,.166f,.006f),k.paper,b,false,0,0,-6);
            var line=new Builder();
            for(int i=0;i<15;i++)
            {
                float width=k.Pick(.024f,.096f);
                line.Block(new Vector3(-.457f+(i%5)*.142f+k.Pick(-.025f,.02f),1.47f-(i/5)*.085f,-.0612f),
                    new Vector3(width,k.Pick(.0028f,.0064f),.0015f),Quaternion.Euler(0,0,k.Pick(-5,6)));
            }
            k.Emit("Faded handwritten chalk marks",line,k.chalk,b,false);
            var spot=k.Node("补给登记",new Vector3(-.447f,1.813f,-.0611f),b);
            var font=Resources.Load<Font>("Fonts/MiSans-Semibold");
            if(!font)throw new InvalidOperationException("Existing local Chinese font is missing.");
            var title=spot.gameObject.AddComponent<TextMesh>(); title.text="补给登记";title.font=font;
            title.anchor=TextAnchor.UpperLeft;title.fontSize=80;title.characterSize=.158f*10f/title.fontSize;
            title.color=new Color32(205,200,177,255);
            spot.GetComponent<MeshRenderer>().sharedMaterial=font.material;
            var l=b.gameObject.AddComponent<BoxCollider>();
            l.center=new Vector3(0,.52f,0);l.size=new Vector3(1.42f,1.04f,.21f);
            return b;
        }

        internal static void RetainingPieces(Kit k,Transform group,Vector3 from,Vector3 to,int rows,Func<Vector3,float> y)
        {
            var d=to-from;d.y=0;float len=d.magnitude;d=d.normalized;
            var stones=new Builder();
            for(int r=0;r<rows;r++)
            {
                float t=r==0?0:k.Pick(0,.19f);
                while(t<len)
                {
                    float n=Mathf.Min(k.Pick(.23f,.58f),len-t);
                    if(n<.075f)break;
                    var pos=from+d*(t+n*.5f);
                    pos.y=y(pos)+.076f+r*.141f+k.Pick(-.025f,.018f);
                    if(r==0||k.Hit(.78f))
                       stones.Block(pos,new Vector3(n-.006f,k.Pick(.120f,.168f),k.Pick(.20f,.31f)),
                          Quaternion.LookRotation(Vector3.Cross(d,Vector3.up))*Quaternion.Euler(0,k.Pick(-4,4),k.Pick(-6,5)));
                    t+=n;
                }
            }
            if(stones.v.Count>2)k.Emit("Broken low fieldstone border",stones,k.granite,group);
        }

        internal static void BambooBed(Kit k,Transform group,Vector3 from,Vector3 to,float half,Func<Vector3,float> floor)
        {
            var along=to-from;along.y=0;float len=along.magnitude;along=along.normalized;
            var cross=Vector3.Cross(Vector3.up,along);
            var canes=new Builder();var crops=new Builder();
            for(int i=0;i<Mathf.CeilToInt(len/.265f);i++)
            {
                var q=from+along*(.145f+i*.265f)+cross*k.Pick(-.043f,.043f);q.y=floor(q)-.078f;
                float y=k.Pick(.40f,.66f);
                canes.Tube(new[]{q,q+new Vector3(k.Pick(-.038f,.039f),y,k.Pick(-.042f,.043f))},
                    new[]{k.Pick(.019f,.029f),k.Pick(.016f,.023f)},6,i,.09f);
            }
            foreach(float y in new[]{.20f,.38f})
            {
                var p=from;p.y=floor(p)+y;var q=to;q.y=floor(q)+y;
                canes.Tube(new[]{p,Vector3.Lerp(p,q,.46f)-Vector3.up*.033f,q},new[]{.018f,.019f,.017f},6,y,.11f);
            }
            for(int i=0;i<4;i++)
            for(int row=0;row<Mathf.FloorToInt(len/.51f);row++)
            {
                var q=from+cross*(half+i*.17f)+along*(.28f+row*.51f);
                q.y=floor(q)+.006f;
                for(int j=0;j<5;j++)
                {
                    var twist=Quaternion.Euler(k.Pick(41,65),k.Pick(0,360),k.Pick(-45,45));
                    Fan(crops,q,.17f+k.Pick(0,.09f),twist,new Color32(115,144,56,255));
                }
            }
            if(canes.v.Count>0)k.Emit("Uneven bamboo canes at garden edge",canes,k.bamboo,group);
            if(crops.v.Count>0)k.Emit("Low vegetables, outside the walk",crops,k.leaves,group);
        }
    }
}
#endif

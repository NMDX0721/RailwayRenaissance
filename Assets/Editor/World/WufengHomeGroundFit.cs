#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Ground makeup for the two map-home previews. Purely visual; the surveyed
    /// slope and its original collision mesh deliberately remain the source of truth.</summary>
    internal sealed class WufengHomeGroundFit
    {
        const float ShoulderWidth=.57f;
        const int Rows=13;
        const float EdgeSink=.026f;
        internal const string ShaderPath="Assets/Shaders/World/WufengHomeGroundFit.shader";
        internal GameObject Root { get; private set; }
        internal int TriangleCount { get; private set; }
        internal float LowestNorth { get; private set; }=float.PositiveInfinity;
        internal float MaximumPathDetailHeight { get; private set; }

        internal void SetDetail(bool on)
        {
            if(!Root)return;
            foreach(var r in Root.GetComponentsInChildren<MeshRenderer>(true))
                if(r.sharedMaterial)r.sharedMaterial.SetFloat("_FineGround",on?1f:0f);
        }

        static float On(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v,Vector3.up);
        static float N(float x,float y) => Mathf.PerlinNoise(x,y);

        internal static WufengHomeGroundFit Build(GameObject parent,Transform house,Vector4 bounds,
            IReadOnlyList<Vector3> path,float width,Shader shader,bool isAunt,Func<Vector3,float> terrain,
            List<Mesh> resources,List<Material> materials)
        {
            var fit=new WufengHomeGroundFit { Root=new GameObject("Wufeng home site ground (look only)") };
            fit.Root.transform.SetParent(parent.transform,false);
            if(path.Count<8 || !shader || !shader.isSupported) throw new InvalidOperationException("Home-ground shader/path is not available.");
            var bank=fit.Bank(house,bounds,isAunt,terrain,path[0].x);
            var approach=fit.Access(path,width,terrain);
            foreach(var surface in new[]{bank,approach})
                if(surface.vertices.Count<100 || surface.indices.Count<100)
                    throw new InvalidOperationException("Home-ground art did not cover its measured strip.");
            fit.Attach(bank,"Rounded earth bench, root-packed toe",true,shader,isAunt,resources,materials);
            fit.Attach(approach,"Tamped connector with broken earth edge",false,shader,isAunt,resources,materials);
            if(!isAunt && fit.LowestNorth<3.85f) throw new InvalidOperationException("Rendered yard would touch the track envelope.");
            return fit;
        }

        MeshData Bank(Transform house,Vector4 box,bool aunt,Func<Vector3,float> terrain,float stationStartNorth)
        {
            Vector3 L(float x,float z)=>house.TransformPoint(x,0,z);
            var corners=new[]{L(box.x,box.z),L(box.y,box.z),L(box.y,box.w),L(box.x,box.w)};
            var center=L((box.x+box.y)*.5f,(box.z+box.w)*.5f);
            var bisectors=new Vector3[4];
            for(int i=0;i<4;i++)bisectors[i]=Flat(corners[i]-center).normalized;
            var mesh=new MeshData();
            int row=0;
            float length=0f;
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                var along=Flat(corners[j]-corners[i]);
                var outward=Vector3.Cross(along.normalized,Vector3.up);
                if(Vector3.Dot(outward,(corners[j]+corners[i])*.5f-center)<0)outward=-outward;
                int pieces=Mathf.CeilToInt(along.magnitude/.188f);
                for(int k=0;k<=pieces;k++)
                {
                    if(k==0&&i>0)continue;
                    float u=k/(float)pieces;
                    var b=Vector3.Lerp(corners[i],corners[j],u);
                    var mixA=Vector3.Lerp(bisectors[i],outward,On(0,.58f,u*along.magnitude));
                    var mixB=Vector3.Lerp(bisectors[j],outward,On(0,.58f,(1-u)*along.magnitude));
                    var dir=(u<.5f?mixA:mixB).normalized;
                    float counter=length+along.magnitude*u;
                    float seed=aunt?14.73f:29.64f;
                    float spread=N(b.x*.68f+seed,b.z*.68f)*.65f+N(b.x*1.63f+seed,b.z*1.63f)*.35f;
                    float cut=house.position.y-terrain(b);
                    float reach=Mathf.Clamp(.39f+cut*.78f,.48f,1.24f)+(.42f*spread-.18f);
                    // Keep rendered skirts clear of touching the rail or the station platform.
                    if(!aunt&&dir.x<-.001f)reach=Mathf.Min(reach,(b.x-3.87f)/-dir.x);
                    if(aunt&&dir.x<-.001f)reach=Mathf.Min(reach,(b.x-stationStartNorth-.34f)/-dir.x);
                    reach=Mathf.Clamp(reach,.21f,1.39f);
                    float wallY=house.position.y-.021f;
                    for(int col=0;col<Rows;col++)
                    {
                        float f=col/(float)(Rows-1);
                        var pos=b+dir*(f*reach-.018f);
                        float raw=terrain(pos);
                        float toe=1f-Mathf.Pow(1f-f,aunt?2.31f:2.03f);
                        float small=(N(pos.x*2.6f+seed,pos.z*2.6f)-.5f)*.058f*Mathf.Sin(f*Mathf.PI);
                        pos.y=Mathf.Lerp(wallY,Mathf.Min(raw-EdgeSink,wallY-EdgeSink),toe)+small;
                        float dress=(1f-On(.37f,.98f,f))*(.66f+.34f*spread);
                        float cover=On(.12f,.97f,f);
                        float wet=On(.36f,.87f,f)*(.53f+.47f*spread);
                        float exposed=On(.07f,.78f,cut);
                        mesh.V(pos,new Vector2(f,counter),new Color(dress,cover,wet,exposed));
                        LowestNorth=Mathf.Min(LowestNorth,pos.x);
                    }
                    if(row>0)mesh.Strip(row,Rows);
                    row++;
                }
                length+=along.magnitude;
            }
            return mesh;
        }

        MeshData Access(IReadOnlyList<Vector3> centers,float width,Func<Vector3,float> terrain)
        {
            var mesh=new MeshData();
            var half=width*.5f;
            float run=0f;
            for(int i=0;i<centers.Count;i++)
            {
                var c=centers[i];
                if(i>0)run+=Flat(c-centers[i-1]).magnitude;
                var forward=Flat(centers[Math.Min(centers.Count-1,i+1)]-centers[Math.Max(0,i-1)]).normalized;
                var right=Vector3.Cross(Vector3.up,forward);
                float t=i/(float)(centers.Count-1);
                float fan=On(0,.83f,run)*(1f-On(.86f,1f,t)); // retain both surveyed end contacts
                float seamHead=On(.05f,.83f,run);
                for(int j=0;j<Rows;j++)
                {
                    float lateral=(2f*j/(Rows-1)-1);
                    float d=Mathf.Abs(lateral);
                    float side=lateral>=0f?1f:-1f;
                    float offset=d<.66f ? Mathf.Lerp(0,half,d/.66f):
                         half+ShoulderWidth*Mathf.InverseLerp(.66f,1f,d);
                    float noise=N(c.x*1.29f+side*9f,c.z*1.29f)-.5f;
                    offset+=noise*.31f*On(.70f,1f,d)*fan;
                    var p=c+right*(side*offset);
                    float native=terrain(p);
                    float drop=On(.65f,1f,d);
                    if(i==0||i==centers.Count-1)drop=Mathf.InverseLerp(.66f,1f,d);
                    float ripple=(N(p.x*3.45f+3.74f,p.z*3.45f)-.5f)*.0075f*fan;
                    p.y=Mathf.Lerp(c.y+.0019f+ripple,Mathf.Min(native-EdgeSink,c.y-EdgeSink),drop);
                    float formed=(1f-On(.39f,.93f,d))*(.62f+.38f*seamHead);
                    float cover=On(.42f,.97f,d);
                    float wet=(1f-On(.74f,1f,d))*On(.33f,.61f,d)*(.45f+.55f*N(c.x*.81f+side,c.z*.81f));
                    float depth=On(.032f,.72f,c.y-native);
                    if(d<.61f)MaximumPathDetailHeight=Mathf.Max(MaximumPathDetailHeight,Mathf.Abs(p.y-c.y));
                    mesh.V(p,new Vector2(lateral,run),new Color(formed,cover,wet,depth));
                    LowestNorth=Mathf.Min(LowestNorth,p.x);
                }
                if(i>0)mesh.Strip(i,Rows);
            }
            return mesh;
        }

        sealed class MeshData
        {
            internal readonly List<Vector3> vertices=new List<Vector3>();
            internal readonly List<Vector2> uv=new List<Vector2>();
            internal readonly List<Color32> masks=new List<Color32>();
            internal readonly List<int> indices=new List<int>();
            internal void V(Vector3 p,Vector2 ts,Color c){vertices.Add(p);uv.Add(ts);masks.Add(c);}
            internal void T(int a,int b,int c)
            {
                if(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).y<0f)(b,c)=(c,b);
                indices.Add(a);indices.Add(b);indices.Add(c);
            }
            internal void Strip(int row,int cols)
            {
                for(int j=0;j<cols-1;j++){int a=(row-1)*cols+j;T(a,a+1,a+cols+1);T(a,a+cols+1,a+cols);}
            }
        }

        void Attach(MeshData source,string label,bool bank,Shader shader,bool isAunt,List<Mesh> meshes,List<Material> materials)
        {
            var g=new GameObject(label);
            g.transform.SetParent(Root.transform,false);
            var mesh=new Mesh{name=label,hideFlags=HideFlags.DontSave};
            mesh.SetVertices(source.vertices);mesh.SetUVs(0,source.uv);mesh.SetColors(source.masks);
            mesh.SetTriangles(source.indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=g.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=true;
            var m=new Material(shader){name=label,hideFlags=HideFlags.DontSave};
            m.SetFloat("_IsXiulan",isAunt?1f:0f);
            m.SetFloat("_IsBank",bank?1f:0f);
            renderer.sharedMaterial=m;
            meshes.Add(mesh);materials.Add(m);
            TriangleCount+=source.indices.Count/3;
        }
    }
}
#endif

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class NF5KLivery
{
    static Transform root;
    static Material pink,pale,branch,pollen;
    public static void Build(Transform parent,Material blue,Material cream,Material red)
    {
        root=new GameObject("Reference_Livery").transform;root.SetParent(parent,false);
        LoadSakuraMats();
        blue.SetFloat("_Metallic",.22f);blue.SetFloat("_Smoothness",.32f);EditorUtility.SetDirty(blue);
        cream.SetFloat("_Metallic",.10f);cream.SetFloat("_Smoothness",.27f);EditorUtility.SetDirty(cream);
        var seam=Mat("Livery_Panel_Seam",new Color(.035f,.075f,.14f));
        foreach(int side in new[]{-1,1})
        {
            SideSakura(side);
            SideDetails(side);
            // The supplied illustration shows this flag; the opposite side is a symmetric design assumption.
            SideRect("Flag_White_Base",side,.76f,.39f,.80f,.34f,cream);
            SideRect("Flag_Red_Field",side,.76f,.39f,.80f,.22f,red,.003f);
            SideRect("Flag_Blue_Top",side,.91f,.39f,.80f,.035f,blue,.005f);
            SideRect("Flag_Blue_Bottom",side,.61f,.39f,.80f,.035f,blue,.005f);
            Disc("Flag_White_Disc",new Vector3(side*1.474f,.76f,.21f),.090f,cream,side);
            Star("Flag_Red_Star",new Vector3(side*1.477f,.76f,.21f),.072f,red,side);
            Text("Side_Number", "NF-5K",new Vector3(side*1.47f,.65f,2.25f),side>0?Quaternion.Euler(0,-90,0):Quaternion.Euler(0,90,0),.17f,cream);
            var frontBranch=new[]{new Vector2(side*.39f,.29f),new Vector2(side*.62f,.35f),new Vector2(side*.90f,.47f),new Vector2(side*1.08f,.69f)};
            Branch(frontBranch,0,.006f);
            Branch(new[]{frontBranch[1],new Vector2(side*.77f,.58f),new Vector2(side*.72f,.76f)},0,.004f);
            foreach(var f in new[]{new Vector3(.48f,.32f,.065f),new Vector3(.65f,.40f,.080f),new Vector3(.80f,.49f,.072f),new Vector3(.72f,.73f,.059f),new Vector3(.98f,.59f,.075f),new Vector3(1.06f,.72f,.047f)})
                Flower(new Vector3(side*f.x,f.y,FrontZ(side*f.x)-.009f),0,f.z);
            // Window rail and panel joints remain separate from decorative artwork.
            for(int i=0;i<7;i++)SideRect("Painted_Panel_Seam",side,.73f,3.8f+i*1.8f,.006f,.61f,seam);
        }
        Text("Front_Number_Text","NF-5K",new Vector3(0,.53f,-.710f),Quaternion.identity,.13f,cream);
        Debug.Log("NF5K_LIVERY_OK: geometric sakura, flags, lettering; no baked illustration pasted onto body");
    }
    static Material hatch,louver,seamDark;
    static void LoadSakuraMats()
    {
        pink=Mat("Livery_Sakura_Pink",new Color(.88f,.43f,.55f),1.1f);
        pale=Mat("Livery_Sakura_Pale",new Color(.97f,.69f,.75f),1.2f);
        pollen=Mat("Livery_Sakura_Pollen",new Color(.82f,.63f,.32f),1.0f);
        branch=Mat("Livery_Branch",new Color(.66f,.26f,.36f),.9f);
        hatch=Mat("Livery_Hatch",new Color(.50f,.54f,.58f));
        louver=Mat("Livery_Louver",new Color(.045f,.07f,.11f));
        seamDark=Mat("Livery_Panel_Seam",new Color(.035f,.075f,.14f));
    }
    // Standalone refresh: replaces the side sakura and body details of an existing Reference_Livery (front blossoms and flags stay).
    public static void RebuildExterior(Transform liveryRoot)
    {
        root=liveryRoot;LoadSakuraMats();
        foreach(Transform t in new List<Transform>(liveryRoot.Cast<Transform>()))
        {
            bool sakura=t.name.StartsWith("Painted_Sakura")||t.name=="Sakura_Petal_Drift"||t.name=="Sakura_Sparkle";
            if(t.name=="Body_Detail"||(sakura&&Mathf.Abs(t.localPosition.x)>1.3f))Object.DestroyImmediate(t.gameObject);
        }
        foreach(int side in new[]{-1,1}){SideSakura(side);SideDetails(side);}
    }
    static Quaternion SideRot(int side){return side>0?Quaternion.Euler(0,-90,0):Quaternion.Euler(0,90,0);}
    static void SideSakura(int side)
    {
        var rng=new System.Random(side>0?1701:4242);
        System.Func<float,float,float> R=(lo,hi)=>lo+(float)rng.NextDouble()*(hi-lo);
        float z=R(2.55f,3.1f);int cluster=0;
        while(z<14.4f)
        {
            float len=R(.8f,1.9f);if(z+len>15.1f)len=15.1f-z;if(len<.5f)break;
            int n=5;float y0=R(.43f,.56f),rise=R(.12f,.50f)*(cluster%2==0?1f:.8f),bow=R(-.06f,.06f);
            var path=new Vector2[n];
            for(int i=0;i<n;i++){float k=i/(float)(n-1);path[i]=new Vector2(z+k*len,Mathf.Clamp(y0+rise*Mathf.Pow(k,1.35f)+bow*Mathf.Sin(k*6.2f),.42f,.96f));}
            Branch(path,side,R(.012f,.018f));
            var tips=new List<Vector2>{path[n-1],path[n-2]};
            int twigs=rng.Next(2,5);
            for(int tw=0;tw<twigs;tw++)
            {
                int pi=rng.Next(1,n-1);float up=rng.Next(2)==0?1f:-1f,tl=R(.18f,.45f);
                var a=path[pi];var m=a+new Vector2(R(.06f,.2f)*(rng.Next(2)*2-1),up*tl*.5f);var e=m+new Vector2(R(-.14f,.14f),up*tl*.5f);
                e.y=Mathf.Clamp(e.y,.40f,.99f);m.y=Mathf.Clamp(m.y,.40f,.99f);
                Branch(new[]{a,m,e},side,R(.006f,.01f));tips.Add(e);tips.Add(m);
            }
            int blooms=rng.Next(9,16);
            for(int f=0;f<blooms;f++)
            {
                Vector2 b=tips[rng.Next(tips.Count)];if(rng.Next(3)==0){float k=(float)rng.NextDouble();b=path[(int)(k*(n-1))];}
                b+=new Vector2(R(-.14f,.14f),R(-.09f,.09f));b.y=Mathf.Clamp(b.y,.44f,.97f);
                float rad=rng.Next(5)==0?R(.04f,.06f):R(.075f,.165f);
                FlowerAt(new Vector3(side*1.468f,b.y,b.x),side,rad,f);
            }
            int drift=rng.Next(3,8);
            for(int d=0;d<drift;d++)
            {
                float dz=z+R(-.35f,len+.45f),dy=R(.42f,.99f),pr=R(.035f,.07f);
                var g=new GameObject("Sakura_Petal_Drift");g.transform.SetParent(root,false);g.transform.localPosition=new Vector3(side*1.468f,dy,dz);
                g.transform.localRotation=SideRot(side)*Quaternion.Euler(0,0,R(0f,360f));g.transform.localScale=Vector3.one*pr;
                var mf=g.AddComponent<MeshFilter>();mf.sharedMesh=PetalMesh();g.AddComponent<MeshRenderer>().sharedMaterial=rng.Next(2)==0?pale:pink;
            }
            if(rng.Next(2)==0)
            {
                float sz=z+R(0f,len),sy=R(.5f,.98f),sr=R(.025f,.05f);
                var sp=new GameObject("Sakura_Sparkle").transform;sp.SetParent(root,false);sp.localPosition=new Vector3(side*1.468f,sy,sz);
                sp.localRotation=SideRot(side)*Quaternion.Euler(0,0,45f);
                Stroke("Sparkle_A",sp,new Vector3(-sr,0,0),new Vector3(sr,0,0),sr*.18f,pale);Stroke("Sparkle_B",sp,new Vector3(0,-sr,0),new Vector3(0,sr,0),sr*.18f,pale);
            }
            z+=len+R(.45f,1.9f);cluster++;
        }
    }
    static void FlowerAt(Vector3 p,int side,float radius,int seed)
    {
        var flower=new GameObject("Painted_Sakura_Blossom").transform;flower.SetParent(root,false);flower.localPosition=p;
        flower.localRotation=SideRot(side)*Quaternion.Euler(0,0,(seed*37.7f+p.z*53f)%360f);
        int petals=radius<.045f?4:5;
        for(int i=0;i<petals;i++)
        {
            var petal=new GameObject("Notched_Petal",typeof(MeshFilter),typeof(MeshRenderer));petal.transform.SetParent(flower,false);
            petal.transform.localPosition=new Vector3(0,0,-i*.00015f);
            petal.transform.localRotation=Quaternion.Euler(0,0,i*(360f/petals)+Mathf.Sin(seed*1.9f+p.y*17)*14f);
            petal.transform.localScale=Vector3.one*radius*(.90f+.14f*Mathf.Sin(i*2.3f+p.y*21+seed));
            petal.GetComponent<MeshFilter>().sharedMesh=PetalMesh();petal.GetComponent<Renderer>().sharedMaterial=(i+seed)%3==0?pale:pink;
        }
        if(radius>.05f)for(int i=0;i<6;i++)
        {
            float a=i*Mathf.PI/3+seed;Vector3 tip=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius*.24f;
            Stroke("Sakura_Stamen",flower,new Vector3(0,0,-.001f),tip+Vector3.back*.001f,radius*.014f,pollen);
        }
    }
    // Body details: lower-shell access hatches with handles, vent louvers and joints, irregularly spaced
    static void SideDetails(int side)
    {
        var rng=new System.Random(side>0?77:991);
        System.Func<float,float,float> R=(lo,hi)=>lo+(float)rng.NextDouble()*(hi-lo);
        var holder=new GameObject("Body_Detail").transform;holder.SetParent(root,false);
        float z=R(2.6f,3.4f);
        while(z<15.2f)
        {
            int kind=rng.Next(4);float w=kind==0?R(.9f,1.4f):kind==1?R(.5f,.8f):R(.3f,.55f);
            if(kind==0||kind==1)
            {
                Rect(holder,side,.150f,z+w/2,w,.17f,hatch,.002f);
                Rect(holder,side,.150f,z+w/2,w-.03f,.14f,seamDark,.0035f);
                Rect(holder,side,.150f,z+w/2,w-.07f,.11f,hatch,.0045f);
                Rect(holder,side,.150f,z+w*.78f,.08f,.02f,louver,.0065f);
            }
            else if(kind==2){for(int i=0;i<4;i++)Rect(holder,side,.095f+i*.034f,z+w/2,w,.014f,louver,.002f);}
            else Rect(holder,side,.150f,z+w/2,.006f,.22f,louver,.002f);
            z+=w+R(.35f,1.6f);
        }
    }
    static void Rect(Transform parent,int side,float y,float zc,float width,float height,Material m,float extra)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name="Detail_Plate";obj.transform.SetParent(parent,false);
        obj.transform.localPosition=new Vector3(side*(1.464f+extra),y,zc);obj.transform.localScale=new Vector3(.003f,height,width);
        obj.GetComponent<Renderer>().sharedMaterial=m;Object.DestroyImmediate(obj.GetComponent<Collider>());
    }
    static float FrontZ(float x)
    {
        float q=Mathf.Clamp01((Mathf.Abs(x)-1.10f)/.35f);
        return -.15f-.50f*Mathf.Sqrt(1-q*q);
    }
    static Mesh PetalMesh()
    {
        const string path="Assets/Models/Cab/NF5KBodyMeshes/Notched_Sakura_Petal.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh!=null)return mesh;
        var edge=new[]{new Vector2(0,.035f),new Vector2(-.25f,.20f),new Vector2(-.37f,.48f),new Vector2(-.32f,.74f),new Vector2(-.13f,.94f),new Vector2(0,.82f),new Vector2(.13f,.94f),new Vector2(.32f,.74f),new Vector2(.37f,.48f),new Vector2(.25f,.20f)};
        var v=new List<Vector3>{new Vector3(0,.45f,0)};var t=new List<int>();
        foreach(var point in edge)v.Add(point);
        for(int i=0;i<edge.Length;i++){t.Add(0);t.Add(i+1);t.Add((i+1)%edge.Length+1);}
        mesh=new Mesh{name="Notched_Sakura_Petal"};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
    static void Flower(Vector3 p,int side,float radius)
    {
        var flower=new GameObject("Painted_Sakura_Blossom").transform;flower.SetParent(root,false);flower.localPosition=p;
        flower.localRotation=side==0?Quaternion.identity:Quaternion.Euler(0,side>0?-90:90,0);
        float phase=Mathf.Sin(p.y*31+p.z*13+p.x*7)*24;
        for(int i=0;i<5;i++)
        {
            var petal=new GameObject("Notched_Petal",typeof(MeshFilter),typeof(MeshRenderer));petal.transform.SetParent(flower,false);
            petal.transform.localPosition=new Vector3(0,0,-i*.00015f);
            petal.transform.localRotation=Quaternion.Euler(0,0,i*72+phase);
            petal.transform.localScale=Vector3.one*radius*(.94f+.08f*Mathf.Sin(i*2.3f+p.y*21));
            petal.GetComponent<MeshFilter>().sharedMesh=PetalMesh();petal.GetComponent<Renderer>().sharedMaterial=i%3==0?pale:pink;
        }
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI/4;Vector3 tip=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius*.23f;
            Stroke("Sakura_Stamen",flower,new Vector3(0,0,-.001f),tip+Vector3.back*.001f,radius*.014f,pollen);
        }
    }
    static void Branch(Vector2[] path,int side,float width)
    {
        for(int i=0;i<path.Length-1;i++)
        {
            Vector3 a,b;
            if(side==0){a=new Vector3(path[i].x,path[i].y,FrontZ(path[i].x)-.006f);b=new Vector3(path[i+1].x,path[i+1].y,FrontZ(path[i+1].x)-.006f);}
            else{a=new Vector3(side*1.466f,path[i].y,path[i].x);b=new Vector3(side*1.466f,path[i+1].y,path[i+1].x);}
            // Project each thin painted segment onto the local surface plane.
            var obj=new GameObject("Painted_Sakura_Branch");obj.transform.SetParent(root,false);obj.transform.localPosition=(a+b)/2;
            obj.transform.localRotation=side==0?Quaternion.identity:Quaternion.Euler(0,side>0?-90:90,0);
            var localA=obj.transform.InverseTransformPoint(root.TransformPoint(a));var localB=obj.transform.InverseTransformPoint(root.TransformPoint(b));
            Stroke("Branch_Ink",obj.transform,localA,localB,width,branch);
        }
    }
    static void Stroke(string name,Transform parent,Vector3 a,Vector3 b,float width,Material material)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);
        obj.transform.localPosition=(a+b)/2;obj.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2((b-a).y,(b-a).x)*Mathf.Rad2Deg);
        obj.transform.localScale=new Vector3(Vector3.Distance(a,b),width,.0005f);obj.GetComponent<Renderer>().sharedMaterial=material;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
    }
    static void SideRect(string name,int side,float y,float z,float width,float height,Material material,float extra=0)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(root,false);
        obj.transform.localPosition=new Vector3(side*(1.464f+extra),y,z);obj.transform.localScale=new Vector3(.003f,height,width);
        obj.GetComponent<Renderer>().sharedMaterial=material;Object.DestroyImmediate(obj.GetComponent<Collider>());
    }
    static void Disc(string name,Vector3 position,float radius,Material material,int side)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);obj.name=name;obj.transform.SetParent(root,false);
        obj.transform.localPosition=position;obj.transform.localRotation=side==0?Quaternion.Euler(90,0,0):Quaternion.Euler(0,0,90);
        obj.transform.localScale=new Vector3(radius*2,.001f,radius*2);obj.GetComponent<Renderer>().sharedMaterial=material;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
    }
    static void Star(string name,Vector3 p,float radius,Material material,int side)
    {
        var points=new List<Vector3>{Vector3.zero};var triangles=new List<int>();
        for(int i=0;i<10;i++)
        {float a=(90+36*i)*Mathf.Deg2Rad,r=i%2==0?radius:radius*.43f;points.Add(new Vector3(0,Mathf.Sin(a)*r,Mathf.Cos(a)*r));}
        for(int i=0;i<10;i++){triangles.Add(0);triangles.Add((i+1)%10+1);triangles.Add(i+1);}
        string path="Assets/Models/Cab/NF5KBodyMeshes/Flag_Star.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
        mesh.SetVertices(points);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();EditorUtility.SetDirty(mesh);
        var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));obj.transform.SetParent(root,false);obj.transform.localPosition=p;
        if(side<0)obj.transform.localRotation=Quaternion.Euler(0,180,0);
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;obj.GetComponent<Renderer>().sharedMaterial=material;
    }
    static void Text(string name,string value,Vector3 p,Quaternion rotation,float size,Material color)
    {
        var v=new List<Vector3>();var t=new List<int>();
        // Custom condensed industrial lettering; deliberately not identified as a historical railway font.
        var glyphs=new Dictionary<char,Vector2[]>
        {
            ['N']=Polygon(0,0, .17f,0, .17f,.69f, .51f,0, .70f,0, .70f,1, .53f,1, .53f,.31f, .19f,1, 0,1),
            ['F']=Polygon(0,0, .18f,0, .18f,.43f, .53f,.43f, .53f,.59f, .18f,.59f, .18f,.83f, .65f,.83f, .65f,1, 0,1),
            ['-']=Polygon(.08f,.42f, .54f,.42f, .54f,.58f, .08f,.58f),
            ['5']=Polygon(.02f,.08f, .12f,0, .49f,0, .65f,.14f, .65f,.46f, .52f,.60f, .19f,.60f, .21f,.83f, .64f,.83f, .64f,1, .05f,1, 0,.44f, .44f,.44f, .48f,.39f, .48f,.20f, .43f,.16f, .19f,.16f, .14f,.20f),
            ['K']=Polygon(0,0, .18f,0, .18f,.32f, .28f,.44f, .51f,0, .72f,0, .40f,.58f, .72f,1, .50f,1, .18f,.60f, .18f,1, 0,1)
        };
        for(int c=0;c<value.Length;c++)
        {
            var polygon=glyphs[value[c]];int start=v.Count;
            var offset=new Vector2(c*.82f-(value.Length-1)*.41f-.35f,-.5f);
            foreach(var point in polygon)v.Add((Vector3)(point+offset));
            var remaining=new List<int>();for(int i=0;i<polygon.Length;i++)remaining.Add(i);
            int guard=0;
            while(remaining.Count>2 && guard++<100)
            {
                bool clipped=false;
                for(int j=0;j<remaining.Count;j++)
                {
                    int ia=remaining[(j+remaining.Count-1)%remaining.Count],ib=remaining[j],ic=remaining[(j+1)%remaining.Count];
                    var a=polygon[ia];var b=polygon[ib];var d=polygon[ic];
                    if(Cross(b-a,d-b)<=0)continue;
                    bool inside=false;
                    foreach(int k in remaining)if(k!=ia&&k!=ib&&k!=ic&&Cross(b-a,polygon[k]-a)>=0&&Cross(d-b,polygon[k]-b)>=0&&Cross(a-d,polygon[k]-d)>=0){inside=true;break;}
                    if(inside)continue;
                    t.Add(start+ia);t.Add(start+ic);t.Add(start+ib);remaining.RemoveAt(j);clipped=true;break;
                }
                if(!clipped)throw new System.InvalidOperationException("Nameplate glyph triangulation failed: "+value[c]);
            }
        }
        string path="Assets/Models/Cab/NF5KBodyMeshes/"+name+"_Lettering.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();EditorUtility.SetDirty(mesh);
        var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));obj.transform.SetParent(root,false);
        obj.transform.localPosition=p;obj.transform.localRotation=rotation;obj.transform.localScale=Vector3.one*size;
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;obj.GetComponent<Renderer>().sharedMaterial=color;
    }

    static Vector2[] Polygon(params float[] values)
    {
        var points=new Vector2[values.Length/2];for(int i=0;i<points.Length;i++)points[i]=new Vector2(values[i*2],values[i*2+1]);
        return points;
    }
    static float Cross(Vector2 a,Vector2 b){return a.x*b.y-a.y*b.x;}

    static Material Mat(string name,Color color,float glow=0f)
    {
        string path="Assets/Resources/Cab/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
        mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.29f);
        if(glow>0f){mat.SetColor("_EmissionColor",color*glow);mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;mat.EnableKeyword("_EMISSION");Debug.Log("EXT kw "+name+" "+mat.IsKeywordEnabled("_EMISSION"));}
        EditorUtility.SetDirty(mat);return mat;
    }
}

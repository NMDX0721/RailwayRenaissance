#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static RailwayRenaissance.World.EditorTools.WalkExperience.WufengWalkExperience;

namespace RailwayRenaissance.World.EditorTools.WalkExperience
{
    // Small one-time batches (one renderer per material plus optional grouping).
    // All vertices are in scene world metres. This class never produces colliders.
    internal sealed class WufengWalkMesh : IDisposable
    {
        sealed class Draft
        {
            internal readonly List<Vector3> Points = new();
            internal readonly List<Vector2> UV = new();
            internal readonly List<Vector3> Normals = new();
            internal readonly List<Color32> Colors = new();
            internal readonly List<int> Tri = new();
        }

        readonly Dictionary<Material,Draft> batches = new();
        readonly Dictionary<string,Material> assets = new();
        readonly List<Mesh> meshes = new();
        readonly List<Material> borrowedClones = new();
        internal Transform Root { get; }
        internal int Triangles => batches.Values.Sum(d=>d.Tri.Count/3);
        internal int RendererCount => meshes.Count;
        internal string Diagnostics => RendererCount + " meshes, " + Triangles + " triangles";
        bool flushed;

        internal WufengWalkMesh(Transform parent,string name)
        {
            Root = new GameObject(name) { hideFlags = HideFlags.DontSave }.transform;
            Root.SetParent(parent, false);
        }

        internal Material Asset(string key,Color alt)
        {
            if (assets.TryGetValue(key, out var stored)) return stored;
            const string dir = "Assets/Materials/World/Wufeng_";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(dir + key + ".mat");
            if (!mat)
            {
                // Generated fallback is local, not an AssetDatabase mutation.
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                Need(shader != null, "找不到环境占位材质。");
                mat = new Material(shader) { name = "WF muted " + key, hideFlags = HideFlags.HideAndDontSave };
                mat.SetColor("_BaseColor", alt);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", .13f);
                borrowedClones.Add(mat);
            }
            assets.Add(key, mat);
            return mat;
        }

        internal Material Tint(string id,Color color,float smoothness = .13f)
        {
            if (assets.TryGetValue(id,out var there)) return there;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Need(shader != null, "找不到环境基础材质。");
            var mat = new Material(shader) { name = "WF " + id, hideFlags = HideFlags.HideAndDontSave };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            borrowedClones.Add(mat);
            assets.Add(id,mat);
            return mat;
        }

        internal Material Foliage(string key,Color baseColor,Color shadow,Color rim,bool rootedWind = false,float windAmplitude = .009f)
        {
            if (assets.TryGetValue(key,out var there)) return there;
            var shader=Shader.Find("Railway/World/AnimeFoliage");
            if (!shader) return Tint(key,baseColor);
            var mat=new Material(shader){name="WF "+key,hideFlags=HideFlags.HideAndDontSave};
            mat.SetColor("_BaseColor",baseColor);
            mat.SetColor("_ShadowColor",shadow);
            mat.SetColor("_RimColor",rim);
            mat.SetFloat("_UseVertexColor",rootedWind?1f:0f);
            mat.SetFloat("_WindAmp", Mathf.Clamp(windAmplitude,0f,.05f));
            mat.SetFloat("_WindSpeed",.82f);
            mat.SetFloat("_CelSoftness",.41f);
            mat.SetFloat("_CelThreshold",.15f);
            borrowedClones.Add(mat);
            assets.Add(key,mat);
            return mat;
        }

        Draft Get(Material m)
        {
            if (!batches.TryGetValue(m,out var d)) batches.Add(m,d=new Draft());
            return d;
        }

        static Vector2 Map(Vector3 p,Vector3 n)
        {
            if (Mathf.Abs(n.y)>.70f) return new Vector2(p.x,p.z)*.61f;
            return Mathf.Abs(n.x)>Mathf.Abs(n.z) ? new Vector2(p.z,p.y)*.56f : new Vector2(p.x,p.y)*.56f;
        }

        internal void Face(Material mat,Vector3 a,Vector3 b,Vector3 c)
        {
            Vector3 n = Vector3.Cross(b-a,c-a);
            if (n.sqrMagnitude < .00000000001f) return;
            n.Normalize();
            var d = Get(mat);
            int i = d.Points.Count;
            d.Points.Add(a);d.Points.Add(b);d.Points.Add(c);
            d.Normals.Add(n);d.Normals.Add(n);d.Normals.Add(n);
            var white=new Color32(255,255,255,255);
            d.Colors.Add(white);d.Colors.Add(white);d.Colors.Add(white);
            d.UV.Add(Map(a,n));d.UV.Add(Map(b,n));d.UV.Add(Map(c,n));
            d.Tri.Add(i);d.Tri.Add(i+1);d.Tri.Add(i+2);
        }
        internal void Face(Material mat,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            Face(mat,a,b,c);Face(mat,a,c,d);
        }

        // One index buffer per tea age, not pooled chunks of rendered boxes. Analytic
        // strip normals smooth across the top and preserve the actual shape near the
        // taper. The UV Y used by AnimeFoliage is root-to-crown so foliage can't slide.
        internal void CrownStrip(Material mat,Vector3[,] positions,float[,] growth,float[,] tints)
        {
            int rings=positions.GetLength(0), sides=positions.GetLength(1);
            Need(rings>=3 && sides>=3 && growth.GetLength(0)==rings && growth.GetLength(1)==sides
                && tints.GetLength(0)==rings && tints.GetLength(1)==sides,"茶垄轮廓样本不完整。");
            var d=Get(mat);
            int start=d.Points.Count;
            for(int j=0;j<rings;++j)
            {
                int back=Mathf.Max(0,j-1),ahead=Mathf.Min(rings-1,j+1);
                for(int k=0;k<sides;++k)
                {
                    Vector3 p=positions[j,k];
                    var across=positions[j,Mathf.Min(sides-1,k+1)]-positions[j,Mathf.Max(0,k-1)];
                    var along=positions[ahead,k]-positions[back,k];
                    var n=Vector3.Cross(across,along).normalized;
                    if(n.sqrMagnitude<.1f) n=Vector3.up;
                    d.Points.Add(p);
                    d.Normals.Add(n);
                    d.UV.Add(new Vector2(p.x*.61f,Mathf.Clamp01(growth[j,k])));
                    byte leaf=(byte)Mathf.RoundToInt(255f*Mathf.Clamp(tints[j,k],.74f,1f));
                    d.Colors.Add(new Color32(leaf,leaf,leaf,255));
                }
            }
            for(int j=0;j<rings-1;++j)
                for(int k=0;k<sides-1;++k)
                {
                    int a=start+j*sides+k,b=a+1,c=a+sides+1,e=a+sides;
                    d.Tri.Add(a);d.Tri.Add(b);d.Tri.Add(c);
                    d.Tri.Add(a);d.Tri.Add(c);d.Tri.Add(e);
                }
        }

        internal void Box(Vector3 position,Vector3 size,Quaternion rotation,Material material)
        {
            var half=size*.5f;
            Vector3 P(float x,float y,float z)=>position+rotation*Vector3.Scale(half,new Vector3(x,y,z));
            var a=P(-1,-1,-1);var b=P(1,-1,-1);var c=P(1,-1,1);var d=P(-1,-1,1);
            var e=P(-1,1,-1);var f=P(1,1,-1);var g=P(1,1,1);var h=P(-1,1,1);
            Face(material,a,b,c,d);Face(material,e,h,g,f);
            Face(material,a,e,f,b);Face(material,b,f,g,c);Face(material,c,g,h,d);Face(material,d,h,e,a);
        }

        internal void SolidRoof(Vector3 center,Quaternion rot,float width,float length,float eave,float ridge,Material tile,Material trim)
        {
            Vector3 P(float x,float y,float z)=>center+rot*new Vector3(x,y,z);
            float x=width*.5f+.16f, z=length*.5f+.22f;
            var a=P(-x,eave,-z);var b=P(-x,eave,z);
            var c=P(x,eave,z);var d=P(x,eave,-z);
            var tip0=P(0,ridge,-z);var tip1=P(0,ridge,z);
            Face(tile,a,b,tip1,tip0);Face(tile,tip0,tip1,c,d);
            Face(trim,a,tip0,d);Face(trim,b,c,tip1);
            // Shadowed fascia is a physical eave, not a grid of noisy painted tiles.
            Face(trim, a, a-Vector3.up*.11f,b-Vector3.up*.11f,b);
            Face(trim, c, c-Vector3.up*.11f,d-Vector3.up*.11f,d);
        }

        internal void Tube(Vector3 basePos,float rad,float upperRadius,float height,int sides,Material mat)
        {
            Vector3 P(int i,float y,float r)
            {
                float angle=(i% sides)*Mathf.PI*2f/sides;
                return basePos+new Vector3(Mathf.Cos(angle)*r,y,Mathf.Sin(angle)*r);
            }
            for (int i=0;i<sides;++i)
            {
                var a=P(i,0,rad);var b=P(i+1,0,rad);
                var c=P(i+1,height,upperRadius);var d=P(i,height,upperRadius);
                Face(mat,b,a,d,c);Face(mat,c,d,basePos+Vector3.up*height);
            }
        }

        internal void Flush(bool castShadows=false)
        {
            if (flushed) return;
            flushed = true;
            foreach (var (mat,d) in batches)
            {
                var g = new GameObject(mat.name) { hideFlags = HideFlags.DontSave };
                g.transform.SetParent(Root, false);
                var mesh = new Mesh
                {
                    name = mat.name + " | walk preview",
                    hideFlags = HideFlags.HideAndDontSave,
                    indexFormat = d.Points.Count < 60000 ? IndexFormat.UInt16 : IndexFormat.UInt32
                };
                mesh.SetVertices(d.Points);
                mesh.SetUVs(0,d.UV);
                mesh.SetTriangles(d.Tri,0);
                mesh.SetNormals(d.Normals);
                mesh.SetColors(d.Colors);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r=g.AddComponent<MeshRenderer>();
                r.sharedMaterial=mat;
                // Tiny wood/stone geometry still receives real sun shadows. Remote plans
                // don't compete for shadow-map bandwidth with active stock foliage/rail.
                r.shadowCastingMode=castShadows?ShadowCastingMode.On:ShadowCastingMode.Off;
                r.receiveShadows=true;
                meshes.Add(mesh);
            }
        }

        public void Dispose()
        {
            if (Root) HideAndDestroy(Root.gameObject);
            foreach (var m in meshes) DestroyTransient(m);
            foreach (var m in borrowedClones) DestroyTransient(m);
            batches.Clear();
            meshes.Clear();
            assets.Clear();
            borrowedClones.Clear();
        }
    }
}
#endif

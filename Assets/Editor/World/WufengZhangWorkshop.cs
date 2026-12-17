#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Opt-in authoring for the mechanic's house. No automatic world placement, track edits or vehicle scripts.</summary>
    public static class WufengZhangWorkshop
    {
        public const string AssetDir = "Assets/Models/World/ZhangWorkshop/";
        public const string PrefabDir = "Assets/Prefabs/World/ZhangWorkshop/";
        public const string House = "WF_ZhangWorkshop", Cart = "WF_ZhangHandcar";
        public const string Hinge = "North door hinge";
        public const float SwingY = -96f;
        public const string Menu = "Railway/World/Wufeng Whitebox/Zhang Workshop/";

        // Blender west/south/up -> Unity east/up/north (+Z is the north door).
        public static Vector3 Local(float west,float south,float up) => new Vector3(-west,up,-south);
        static Vector3 P(float[] v) => Local(v[0],v[1],v[2]);

#pragma warning disable CS0649
        [Serializable] sealed class Obstacle { public string id; public float[] center, size; }
        [Serializable] sealed class Slot { public string node; public string[] materials; }
        [Serializable] sealed class Lamp { public float[] center,color,aim; public float range,intensity,outer,inner,shadow; }
        [Serializable] sealed class Plan
        {
            public int schema,components;
            public string key;
            public float[] doorPivot,northThreshold;
            public Obstacle[] boxes;
            public Lamp[] lamps;
            public Slot[] slots;
        }
#pragma warning restore CS0649

        public static GameObject Build(Transform parent,Vector3 centerGround,Vector3 east,Vector3 north,bool doorOpen=true)
        {
            var data = Read(House);
            var root = Place(parent,centerGround,east,north,data,"WF_Z_");
            try
            {
                Vector3 actual=root.transform.InverseTransformPoint(Find(root,"WF_Z_Entry").position);
                if ((actual-P(data.northThreshold)).magnitude>.006f) throw new InvalidDataException("FBX threshold mismatch.");
                var hinge=Child(root.transform,Hinge,P(data.doorPivot));
                Find(root,"11_Hinged_Green_Door").SetParent(hinge,true);
                var boxes=Child(root.transform,"Collision",Vector3.zero);
                foreach (var o in data.boxes)
                {
                    bool leaf=o.id=="Leaf_closed";
                    Vector3 pos=P(o.center);
                    var t=Child(leaf?hinge:boxes,o.id,leaf ? pos-hinge.localPosition : pos);
                    t.gameObject.AddComponent<BoxCollider>().size=new Vector3(o.size[0],o.size[2],o.size[1]);
                }
                hinge.localRotation=Quaternion.Euler(0,doorOpen?SwingY:0,0);
                var lamps=Child(root.transform,"Task lights",Vector3.zero);
                int i=0;
                foreach (var spec in data.lamps)
                {
                    var tr=Child(lamps,"Light_"+i,P(spec.center));
                    var l=tr.gameObject.AddComponent<Light>();
                    bool directed=spec.aim!=null && spec.aim.Length==3 && spec.outer>0f;
                    l.type=directed?LightType.Spot:LightType.Point;
                    l.range=spec.range;l.intensity=spec.intensity;
                    if(directed)
                    {
                        tr.localRotation=Quaternion.LookRotation(P(spec.aim).normalized,Vector3.up);
                        l.spotAngle=spec.outer;
                        l.innerSpotAngle=spec.inner;
                    }
                    l.color=new Color(spec.color[0],spec.color[1],spec.color[2],1);
                    l.shadows=(directed? spec.shadow>0f : i==0)?LightShadows.Soft:LightShadows.None;
                    l.shadowStrength=directed?spec.shadow:1f;
                    l.shadowResolution=LightShadowResolution.Low;
                    l.shadowBias=.031f;l.shadowNormalBias=.225f;l.shadowNearPlane=.045f;
                    ++i;
                }
                return root;
            }
            catch { Object.DestroyImmediate(root); throw; }
        }

        /// <summary>Prop only; placement on top of an approved siding is the caller's responsibility.</summary>
        public static GameObject BuildDisplayHandcar(Transform parent,Vector3 railTop,Vector3 east,Vector3 north)
            => Place(parent,railTop,east,north,Read(Cart),"ZC_");

        static Transform Child(Transform owner,string name,Vector3 local)
        {
            var t=new GameObject(name).transform;t.SetParent(owner,false);t.localPosition=local;return t;
        }

        static Transform Find(GameObject owner,string name)
        {
            foreach(Transform t in owner.GetComponentsInChildren<Transform>(true)) if(t.name==name)return t;
            throw new InvalidDataException("Missing workshop FBX node: "+name);
        }

        static Plan Read(string name)
        {
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDir+name+".json");
            if(!source) throw new FileNotFoundException("Missing workshop manifest: "+name);
            var p=JsonUtility.FromJson<Plan>(source.text);
            if (p==null || p.schema!=1 || p.key!=name || p.slots==null || p.components!=p.slots.Length ||
                (name==House && (p.boxes==null || p.lamps==null || p.doorPivot==null || p.northThreshold==null)))
                throw new InvalidDataException("Invalid workshop manifest: "+name);
            return p;
        }

        static GameObject Place(Transform parent,Vector3 location,Vector3 east,Vector3 north,Plan data,string prefix)
        {
            east=Vector3.ProjectOnPlane(east,Vector3.up).normalized;
            north=Vector3.ProjectOnPlane(north,Vector3.up).normalized;
            if(Vector3.Dot(east,Vector3.Cross(Vector3.up,north))<.999f)
                throw new ArgumentException("Expected orthogonal east and north from the station frame.");
            if(parent && (parent.lossyScale-Vector3.one).sqrMagnitude>1e-6f)
                throw new ArgumentException("Use a unit-scale map anchor.");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDir+data.key+".fbx");
            if(!model) throw new FileNotFoundException(data.key+".fbx");
            var root=new GameObject(data.key);
            try
            {
                var source=Object.Instantiate(model,root.transform,false);source.name=data.key+"_Geometry";
                var o=Find(source,prefix+(data.key==House?"Origin":"Center"));
                var n=Find(source,prefix+"North").position-o.position;
                var u=Find(source,prefix+"Up").position-o.position;
                var e=Find(source,prefix+"East");
                if(n.magnitude<1e-5f || u.magnitude<1e-5f) throw new InvalidDataException("Collapsed FBX basis.");
                var s=source.transform;
                s.localRotation=Quaternion.Inverse(Quaternion.LookRotation(n,u))*s.localRotation;
                s.localScale/=n.magnitude;
                s.localPosition-=o.position;
                if ((e.position-Vector3.right).magnitude>.003f ||
                    (Find(source,prefix+"North").position-Vector3.forward).magnitude>.003f ||
                    (Find(source,prefix+"Up").position-Vector3.up).magnitude>.003f)
                    throw new InvalidDataException("Orientation mismatch: "+data.key+", East="+e.position);
                BindTextures(source,data);
                root.transform.SetParent(parent,false);
                root.transform.SetPositionAndRotation(location,Quaternion.LookRotation(north,Vector3.up));
                return root;
            }
            catch { Object.DestroyImmediate(root); throw; }
        }

        static void BindTextures(GameObject source,Plan data)
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDir+"WF_Zhang_Surface.png");
            var lit=Shader.Find("Universal Render Pipeline/Lit");
            if (!lit || !tex) throw new InvalidDataException("Workshop needs URP/Lit and its surface atlas.");
            var cache=new Dictionary<string,Material>();
            var specs=data.slots.ToDictionary(s=>s.node,s=>s.materials);
            var renderers=source.GetComponentsInChildren<MeshRenderer>(true);
            if(renderers.Length!=data.components) throw new InvalidDataException("Wrong node count "+renderers.Length);
            foreach (var r in renderers)
            {
                var slots=r.sharedMaterials;
                if(!specs.TryGetValue(r.name,out var names) || names.Length!=slots.Length)
                    throw new InvalidDataException("Unexpected submesh slots in "+r.name+": "+slots.Length);
                for (int i=0;i<slots.Length;++i)
                {
                    string key=slots[i] && names.Contains(slots[i].name) ? slots[i].name : names[i];
                    if(!cache.TryGetValue(key,out var mat))
                    {
                        mat=ReadOrCreate(lit,tex,key);cache.Add(key,mat);
                    }
                    slots[i]=mat;
                }
                r.sharedMaterials=slots;
                r.receiveShadows=true;
                if (slots.Length==1 && slots[0].name=="WF_Zhang_Glass")r.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        static Material ReadOrCreate(Shader lit,Texture2D tex,string key)
        {
            if(key!="WF_Zhang_Body" && key!="WF_Zhang_Glass" && key!="WF_Zhang_Metal" &&
               key!="WF_Zhang_Light" && key!="WF_Zhang_CoalFire" && key!="WF_Zhang_CottonTwill" && key!="WF_Zhang_ScarfWeave")
                throw new InvalidDataException("Unknown material: "+key);
            string path=AssetDir+key+".mat";
            var saved=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(saved) return saved;
            if(File.Exists(path)) throw new InvalidDataException("Refusing to replace "+path);
            // The world variant switch rewrites URP/Lit and may clear emission keywords in Play.
            // These two small surfaces are self-luminous only; the physical room light comes from the three fixtures.
            if(key=="WF_Zhang_Light" || key=="WF_Zhang_CoalFire")
            {
                var unlit=Shader.Find("Universal Render Pipeline/Unlit");
                if(!unlit)throw new InvalidDataException("Practical surface shader unavailable: "+key);
                var glow=new Material(unlit){name=key};
                glow.SetTexture("_BaseMap",tex);
                glow.SetColor("_BaseColor",key=="WF_Zhang_Light"?new Color(1.1f,1.08f,.98f,1f):new Color(1.65f,1.12f,.78f,1f));
                glow.SetFloat("_Cull",(float)CullMode.Off);
                glow.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                AssetDatabase.CreateAsset(glow,path);
                return glow;
            }
            if (key=="WF_Zhang_CottonTwill" || key=="WF_Zhang_ScarfWeave")
            {
                // Separate from brick, painted metal and living-room fabrics. These few
                // exterior cloth faces need only the existing URP/Lit shader.
                bool cotton=key=="WF_Zhang_CottonTwill";
                var clothD=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDir+"WF_Zhang_Laundry_D.png");
                var clothAO=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDir+"WF_Zhang_Laundry_AO.png");
                if (!clothD || !clothAO)
                    throw new InvalidDataException("Laundry atlas assets missing: "+key);
                var cloth=new Material(lit){name=key};
                cloth.SetColor("_BaseColor",Color.white);
                cloth.SetTexture("_BaseMap",clothD);
                cloth.SetTexture("_OcclusionMap",clothAO);
                cloth.SetFloat("_OcclusionStrength",cotton?.26f:.22f);
                cloth.SetFloat("_Smoothness",cotton?.083f:.057f);
                cloth.SetFloat("_WorkflowMode",1f);
                cloth.SetFloat("_Metallic",0f);
                cloth.SetFloat("_SpecularHighlights",0f);
                float s=cotton?.020f:.015f;
                cloth.SetColor("_SpecColor",new Color(s,s*.97f,s*.915f,1f));
                cloth.SetFloat("_EnvironmentReflections",0f);
                cloth.SetFloat("_ScreenSpaceReflections",0f);
                cloth.SetFloat("_ScreenSpaceReflectionsContributeTransparent",0f);
                cloth.SetFloat("_Cull",(float)CullMode.Off);
                cloth.doubleSidedGI=true;
                foreach(string tag in new[]{"_OCCLUSIONMAP","_SPECULARHIGHLIGHTS_OFF",
                    "_ENVIRONMENTREFLECTIONS_OFF","_SCREENSPACEREFLECTIONS_OFF",
                    "_SCREENSPACEREFLECTIONSCONTRIBUTETRANSPARENT_OFF"}) cloth.EnableKeyword(tag);
                AssetDatabase.CreateAsset(cloth,path);
                return cloth;
            }
            var mat=new Material(lit){name=key};
            mat.SetTexture("_BaseMap",tex);mat.SetColor("_BaseColor",Color.white);
            mat.SetFloat("_Smoothness",key=="WF_Zhang_Metal"?.46f:.192f);
            mat.SetFloat("_Metallic",key=="WF_Zhang_Metal"?.32f:0f);
            mat.SetFloat("_Cull",(float)CullMode.Off);
            mat.doubleSidedGI=true;
            if(key=="WF_Zhang_Glass")
            {
                mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);
                mat.SetColor("_BaseColor",new Color(.88f,.945f,1f,.061f));mat.SetFloat("_Smoothness",.856f);
                mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);mat.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite",0f);mat.SetOverrideTag("RenderType","Transparent");
                mat.renderQueue=(int)RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetShaderPassEnabled("ShadowCaster",false);mat.SetShaderPassEnabled("DepthOnly",false);
                mat.SetShaderPassEnabled("DepthNormals",false);
            }
            AssetDatabase.CreateAsset(mat,path);
            return mat;
        }

        [MenuItem(Menu+"1 Bake new independent prefabs (no overwrite)")]
        public static void BakeNew()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            foreach (var label in new [] {House,Cart})
                if(File.Exists(PrefabDir+label+".prefab") || File.Exists(PrefabDir+label+".prefab.meta"))
                    throw new IOException("Will not replace "+label);
            if (!AssetDatabase.IsValidFolder(PrefabDir.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/Prefabs/World","ZhangWorkshop");
            GameObject h=null,cart=null;
            try
            {
                h=Build(null,Vector3.zero,Vector3.right,Vector3.forward);
                cart=BuildDisplayHandcar(null,Vector3.zero,Vector3.right,Vector3.forward);
                foreach(var go in new[]{h,cart})
                {
                    var saved=PrefabUtility.SaveAsPrefabAsset(go,PrefabDir+go.name+".prefab",out bool ok);
                    if(!ok || !saved) throw new IOException("Failed to write "+go.name);
                }
            }
            finally
            {
                if(h) Object.DestroyImmediate(h);
                if(cart) Object.DestroyImmediate(cart);
            }
        }
    }
}
#endif


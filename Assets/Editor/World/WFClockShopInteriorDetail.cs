// Optional detail layer on the existing town rehearsal. Source room, colliders and story are untouched.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public static class WFClockShopInteriorDetail
    {
        public const string Folder="Assets/Models/World/ClockShopFineProps/";
        public const string Model=Folder+"WF_ClockShopFineProps.fbx";
        public const string Paint="Railway/Wufeng/ClockPropPaint";
        internal const string SignFibrePath=Folder+"WF_ClockPlaqueFibre.png";
        public const string Glass="Railway/Wufeng/ClockDialGlass";
        static readonly (string name,string rgb,float metal,float rough,float linen,float glow)[] Specs={
            ("Muslin","E0D9BF",0,.82f,.84f,0),("Hem","B5AB93",0,.85f,.46f,0),
            ("Brass","BF9958",.47f,.36f,0,0),("Tarnish","796343",.31f,.59f,0,0),
            ("Steel","929391",.51f,.38f,0,0),("BlueSteel","495457",.36f,.42f,0,0),
            ("RimBlack","373839",.22f,.49f,0,0),("WaxedOak","735440",.05f,.54f,0,0),
            ("OldHandle","753833",.07f,.58f,0,0),("GreenGlass","2C6D55",.09f,.25f,0,0),
            ("VitreousLip","699182",.05f,.246f,0,.025f),("Opal","DEC9A2",0,.57f,0,.064f),
            ("TableOak","84684F",.01f,.64f,0,0),("TableEdge","75593F",.01f,.65f,0,0),
            ("FloorOak","927657",0,.69f,0,0),("FloorTrim","7B604B",0,.71f,0,0),
            ("RoofBoard","7B6751",0,.85f,0,0),("RoofBeam","665442",0,.78f,0,0),
            ("IvoryLining","C7B89D",0,.68f,0,.026f),
            ("SignOak","896947",0,.90f,0,0),("CarveShade","49372D",0,.97f,0,0),("VermilionCut","B74631",0,.94f,0,.29f),
            ("LimeWash","CDB994",0,.94f,0,0),("LowWood","6D503A",0,.84f,0,0)
        };
        static void Need(bool ok,string message) { if(!ok)throw new InvalidOperationException("Clock Shop detail: "+message); }
        static Transform NeedFind(Transform parent,string name)
        {
            Transform t=parent.Find(name);
            Need(t,"missing project anchor "+name);
            return t;
        }
        static Material Mat(Shader shader,string tag)
        {
            return new Material(shader)
            {
                name="ClockShop detail · "+tag,
                hideFlags=HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
        }
        static Dictionary<string,Material> Palette()
        {
            Shader opaque=Shader.Find(Paint),lens=Shader.Find(Glass);
            Need(opaque&&lens,"required local shader not imported.");
            var grain=AssetDatabase.LoadAssetAtPath<Texture2D>(SignFibrePath);
            Need(grain&&grain.width==1024&&grain.height==256&&grain.mipmapCount>1,
                 "plaque fibre atlas lost its native data size or mip chain.");
            var map=new Dictionary<string,Material>();
            foreach(var (name,rgb,metal,rough,linen,glow) in Specs)
            {
                Need(ColorUtility.TryParseHtmlString("#"+rgb,out var tint),"invalid surface "+name);
                var m=Mat(opaque,name);
                m.SetColor("_BaseColor",tint);m.SetFloat("_Metal",metal);
                m.SetFloat("_Rough",rough);m.SetFloat("_Linen",linen);m.SetFloat("_Glow",glow);
                // The already inset pigmented bevel is the only material with this optical behavior.
                // It is surface emission, not a light or a Global Illumination contributor.
                if(name=="VermilionCut")
                {
                    m.SetFloat("_VermilionDarkResponse",1);
                    m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                    Need(ColorUtility.TryParseHtmlString("#9D4938",out var priorDusk),
                         "Original night pigment reference missing.");
                    m.SetColor("_VermilionNightTint",priorDusk);
                }
                if(name=="SignOak")m.SetFloat("_PlaqueWood",1);
                if(name=="SignOak" || name=="VermilionCut")
                {
                    m.SetTexture("_ClockPlaqueFibre",grain);
                    m.SetFloat("_PlaqueFibreMode",1);
                }
                bool carved=name=="SignOak" || name=="CarveShade" || name=="VermilionCut";
                m.SetFloat("_BoardStyle",(name.StartsWith("Table") || name=="LowWood" || carved)?1:
                           name.StartsWith("Floor")?2:name.StartsWith("Roof")?3:0);
                if(carved || name=="LowWood" || name=="LimeWash")m.SetFloat("_Varnish",carved?.08f:.21f);
                if(name=="LimeWash")m.SetFloat("_LimeWall",1);
                m.SetFloat("_CasedShade",name=="GreenGlass"?1:name=="VitreousLip"?.48f:0);
                map.Add(name,m);
            }
            var main=Mat(lens,"clear clock lens");
            main.SetColor("_Tint",new Color(.86f,.91f,.89f,1));
            main.SetFloat("_Thick",.040f);
            map.Add("ClockGlass",main);
            var loupe=Mat(lens,"dark inset loupe lens");
            loupe.SetColor("_Tint",new Color(.50f,.58f,.57f,1));
            loupe.SetFloat("_Thick",.151f);
            map.Add("GlassDark",loupe);
            return map;
        }
        public static void Apply(Transform room,WFClockShopChapter3Walk walk)
        {
            var bench=NeedFind(room,"Repair bench · green shade");
            var boards=NeedFind(room,"Clock wall");
            var shell=NeedFind(room,"Town shop · tea van arrival pending");
            var sign=NeedFind(shell,"TownTeaVanDoor · no corridor coordinates/Inside sign");
            var station=NeedFind(boards,"Station clock");
            var tin=NeedFind(boards,"Clock 3");
            var wood=NeedFind(boards,"Clock 2");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var frame=walk.Frame;
            Need(model&&frame&&walk.Photograph&&walk.SecondHand,"missing reviewed prefab, original photograph or seconds hand.");
            Need(Mathf.Abs(bench.localScale.x-.75f)<.001f &&
                Vector3.Distance(bench.localPosition,new Vector3(.424f,0,3.74f))<.002f,
                "old worktop/socket changed. Recheck alignment instead of guessing.");
            var marker=NeedFind(model.transform,"ClockDetail_BenchPlane");
            Need(Vector3.Distance(model.transform.InverseTransformPoint(marker.position),new Vector3(0,.883f,0))<.006f,
                "Blender FBX axis, scale or worktop marker changed.");
            var clipping=new HashSet<Collider>(room.GetComponentsInChildren<Collider>(true));
            var zones=new Dictionary<string,Transform>
            {{"Bench",bench},{"Light",bench},{"Station",station},{"Tin",tin},{"Wood",wood},
              {"Table",bench},{"Floor",shell},{"Roof",shell},{"Sign",sign}};
            var palette=Palette();
            int groups=0,triangles=0;
            foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string[] token=renderer.name.Split(new[]{"__"},StringSplitOptions.None);
                Need(token.Length==2,"unexpected Blender group "+renderer.name);
                Need(zones.TryGetValue(token[0],out var parent),"invalid clock/bench target "+token[0]);
                Need(palette.TryGetValue(token[1],out var material),"unknown artist palette "+token[1]);
                var src=renderer.GetComponent<MeshFilter>();
                Need(src && src.sharedMesh && src.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color),
                     "mesh or weather colour data missing on "+renderer.name);
                var go=new GameObject("Fine prop · "+renderer.name);
                go.transform.SetParent(parent,false);
                Matrix4x4 m=model.transform.worldToLocalMatrix*renderer.localToWorldMatrix;
                go.transform.localPosition=m.GetColumn(3);go.transform.localRotation=m.rotation;
                go.transform.localScale=m.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh=src.sharedMesh;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
                r.shadowCastingMode=(token[1]=="ClockGlass"||token[1]=="GlassDark"||token[1]=="Opal")
                    ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if(token[0]=="Bench" && token[1]!="Opal")
                {
                    var bd=src.sharedMesh.bounds;
                    Need(bd.max.y<1.005f && bd.min.y>.876f,"desk assembly receded through the surface: "+renderer.name+" "+bd);
                }
                triangles+=(int)src.sharedMesh.GetIndexCount(0)/3;++groups;
            }
            Need(groups>=32&&groups<51&&triangles>=18000&&triangles<41500,
                 $"unexpected group/triangle count {groups}/{triangles}.");
            var replace=new HashSet<string>
            {
                "White cloth","Clock movement","Inside plate","Movement gear",
                "Loupe","Loupe glass","Enamel shade","Illuminated underside","Opal globe",
                "Lamp foot","Lamp stem","Curved arm"
            };
            int removed=0;
            for(int i=0;i<bench.childCount;++i)
            {
                Transform t=bench.GetChild(i);
                if(!replace.Contains(t.name))continue;
                Need(t.GetComponentsInChildren<Collider>(true).Length==0,"would disable an old collider.");
                t.gameObject.SetActive(false);++removed;
            }
            Need(removed==18,"old worktop part layout changed: "+removed);
            // Replace only renderers. Existing board, ceiling and table collision stay exactly in the original room.
            var main=NeedFind(bench,"Workbench");
            var originalDeskCollider=main.GetComponent<BoxCollider>();
            Need(originalDeskCollider && originalDeskCollider.enabled &&
                Mathf.Abs(main.localPosition.y+main.localScale.y*.5f-.883f)<.003f,"old tabletop/collider invariant.");
            main.GetComponent<MeshRenderer>().enabled=false;
            int skinned=0;
            foreach(Transform t in shell)
            {
                if(t.name!="Worn boards" && t.name!="Ceiling" && t.name!="Crossbeam" && t.name!="Rafter")continue;
                var render=t.GetComponent<MeshRenderer>();
                Need(render,"old interior surface was changed: "+t.name);
                render.enabled=false;++skinned;
            }
            Need(skinned==35,"unexpected number of legacy floor and soffit panels "+skinned);
            var plaster=new HashSet<string>{"Left wall","Back wall","Yard reveal","Yard lintel","Above window"};
            var wainscot=new HashSet<string>{"Rear skirting","Left skirting","Window sill","Front transom"};
            int stucco=0,woodwork=0;
            foreach(Transform t in shell)
            {
                if(!t.TryGetComponent(out MeshRenderer surface))continue;
                if(plaster.Contains(t.name)){surface.sharedMaterial=palette["LimeWash"];++stucco;}
                if(wainscot.Contains(t.name)){surface.sharedMaterial=palette["LowWood"];++woodwork;}
            }
            Need(stucco==5&&woodwork==4,"original wall or wainscot sockets changed.");
            NeedFind(sign,"Board").GetComponent<MeshRenderer>().enabled=false;
            TextMesh oldSign=sign.GetComponentInChildren<TextMesh>(true);
            Need(oldSign&&oldSign.text=="鐘 錶 修 理","do not change the existing sign's four characters.");
            oldSign.GetComponent<MeshRenderer>().enabled=false; // new text is physically recessed into its own unique board.
            var oldEntryLight=NeedFind(shell,"Street blue").GetComponent<Light>();
            Need(oldEntryLight&&oldEntryLight.type==LightType.Point,"old entry light changed.");
            oldEntryLight.intensity=.105f;oldEntryLight.range=1.55f;oldEntryLight.color=new Color(.70f,.78f,.89f);
            foreach(Transform d in bench)
                if(d.name=="Drawer" && d.TryGetComponent(out MeshRenderer r))r.sharedMaterial=palette["TableEdge"];
            var task=NeedFind(bench,"Task light").GetComponent<Light>();
            Need(task&&task.type==LightType.Point,"old task lamp changed before detailing.");
            task.type=LightType.Spot;
            Vector3 lensLocal=new Vector3(-.322f,1.428f,-.003f);
            Vector3 deskLocal=new Vector3(-.153f,.887f,-.038f);
            task.transform.SetPositionAndRotation(bench.TransformPoint(lensLocal),
                Quaternion.LookRotation(bench.TransformPoint(deskLocal)-bench.TransformPoint(lensLocal),Vector3.up));
            task.range=.98f;task.intensity=.205f;task.color=new Color(1f,.90f,.742f);
            task.spotAngle=80f;task.innerSpotAngle=39f;
            task.shadows=LightShadows.Soft;task.shadowStrength=.47f;
            task.shadowBias=.061f;task.shadowNormalBias=.28f;
            Need(originalDeskCollider.enabled,"no change to desk collision permitted.");
            Debug.Log("WF_CLOCK_LIME_OK scoped mineral broad repairs, new wood, nonuniform deep hand-chiselled Traditional sign and partially fluorescent vermilion on only its chisel rim in dusk, room entry & task-light gains.");
            Debug.Log("WF_CLOCK_SURFACES_OK visual floor, fitted soffit, benches and one practical spot. 35 original room renderers replaced, colliders untouched.");
            var after=room.GetComponentsInChildren<Collider>(true);
            Need(after.Length==clipping.Count,"collision count changed.");
            foreach(var c in after)Need(clipping.Contains(c),"original collider duplicated or removed.");
            Need(walk.Frame==frame && walk.Photograph,"old photo position changed.");
            Debug.Log($"WF_CLOCK_INSIDE_OK {groups} Blender groups, {triangles} triangles, {clipping.Count} original colliders; intact stand clock hands and frame.");
        }
    }
}


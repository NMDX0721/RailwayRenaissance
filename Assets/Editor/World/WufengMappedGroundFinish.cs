#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using RailwayRenaissance.World.VillageDraft;
using Object=UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Temporarily dress only the established Wufeng pedestrian surfaces.
    /// Render slots, not colliders or mesh/asset writes. Original drainage atlas, joints
    /// and tactile sections stay in place.</summary>
    internal sealed class WufengMappedGroundFinish
    {
        internal const string ShaderPath="Assets/Shaders/World/WufengMappedGroundFinish.shader";
        const string Paver="Wufeng_Paver";
        readonly List<Binding> bindings=new List<Binding>();
        readonly Dictionary<string,Material> colors=new Dictionary<string,Material>();
        Shader shader;

        sealed class Binding
        {
            internal MeshRenderer renderer;
            internal Material[] original,look;
        }

        internal int Renderers=>bindings.Count;
        internal int MaterialInstances=>colors.Count;
        internal int ChangedSlots=>bindings.Sum(b=>b.original.Zip(b.look,(a,c)=>a!=c?1:0).Sum());
        internal int VisibleSlots=>bindings.Sum(b=>b.renderer?b.renderer.sharedMaterials
            .Zip(b.look,(m,c)=>m==c && colors.Values.Contains(c)?1:0).Sum():0);

        static void Need(bool ok,string why)
        {
            if(!ok)throw new InvalidOperationException("[WF ground] "+why);
        }

        internal static WufengMappedGroundFinish Build(WufengVillageRoute route)
        {
            var paint=new WufengMappedGroundFinish();
            try
            {
                var scene=route.gameObject.scene;
                paint.shader=AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                Need(paint.shader&&paint.shader.isSupported,"Ground shader unavailable.");
                var trail=route.GetComponent<MeshRenderer>();
                Need(trail && route.GetComponent<MeshFilter>()?.sharedMesh==route.Surface.sharedMesh &&
                    route.Surface.sharedMesh.name=="WF_Walk_Top","Expected the original surveyed street-to-village deck.");
                var block=new MaterialPropertyBlock();
                trail.GetPropertyBlock(block);
                var joints=block.GetTexture(Shader.PropertyToID("_BaseMap"));
                Need(joints&&joints.name=="WF_Village_Flagstones","Original drainage/joint atlas missing.");
                paint.Select(trail,0,joints);

                var street=scene.GetRootGameObjects().Where(g=>g &&
                    (g.name=="WufengStationStreet"||g.name=="WufengStationStreet(Clone)")).SingleOrDefault();
                Need(street,"No unambiguous Wufeng station street.");
                int streetCount=0;
                foreach(Transform t in street.transform)
                {
                    if((t.name!="PaverA" && t.name!="PaverB") || !t.TryGetComponent<MeshRenderer>(out var mr))continue;
                    Need(paint.Select(mr,1),"Station street tile did not have the expected paver.");
                    streetCount++;
                }
                Need(streetCount==17,"Station street paver count changed: "+streetCount);

                // Only the primary pavers of the eleven named Wufeng station sections.
                // No rail materials, raised tactile warning strip, wall, coping, other station or station room.
                var station=GameObject.Find("Station_Wufeng");
                Need(station&&station.scene==scene,"No named Wufeng station.");
                for(int i=0;i<11;i++)
                {
                    var section=station.transform.Find("Wufeng_PlatSec_"+i.ToString("D2"));
                    Need(section,"Wufeng platform section is missing: "+i);
                    int num=0;
                    foreach(var mr in section.GetComponentsInChildren<MeshRenderer>(true))
                        if(paint.Select(mr,2))num++;
                    Need(num>0,"No known paver slots in Wufeng platform "+i);
                }
                paint.Set(true);
                Debug.Log($"[WF GROUND FINISH] {paint.Renderers} existing renderers, {paint.ChangedSlots} pavement slots, "+
                    $"{paint.MaterialInstances} temporary coats; atlas seams/gutter + tactile untouched, no geometry/contacts added.");
                return paint;
            }
            catch
            {
                paint.Release();
                throw;
            }
        }

        bool Select(MeshRenderer renderer,int mode,Texture jointAtlas=null)
        {
            var original=renderer.sharedMaterials;
            var output=(Material[])original.Clone();
            bool changed=false;
            for(int i=0;i<original.Length;i++)
            {
                var old=original[i];
                if(!old || !old.shader)continue;
                // Most live materials have the harmless " (StationAnime)" instance suffix.
                string label=old.name.Split(' ')[0];
                int grade=label==Paver+"A"?0:label==Paver+"B"?1:label==Paver+"C"?2:-1;
                if(mode!=0 && grade<0)continue;
                if(mode==0)grade=1;
                string key=mode+":"+grade;
                if(!colors.TryGetValue(key,out var m))
                {
                    m=new Material(shader){name="WF local pedestrian stone "+key,hideFlags=HideFlags.DontSave};
                    m.SetFloat("_StoneMode",mode);
                    m.SetFloat("_SetVar",grade);
                    if(jointAtlas)m.SetTexture("_JointMap",jointAtlas);
                    colors.Add(key,m);
                }
                output[i]=m;
                changed=true;
            }
            if(changed)bindings.Add(new Binding{renderer=renderer,original=original,look=output});
            return changed;
        }

        internal void Set(bool enable)
        {
            foreach(var b in bindings)
            {
                if(!b.renderer)continue;
                var now=b.renderer.sharedMaterials;
                if(now.Length!=b.look.Length)continue;
                var from=enable?b.original:b.look;
                var to=enable?b.look:b.original;
                bool dirty=false;
                for(int i=0;i<now.Length;i++)
                {
                    // Do not roll back someone else's change to a renderer in Play.
                    if(now[i]!=from[i]||to[i]==from[i])continue;
                    now[i]=to[i];
                    dirty=true;
                }
                if(dirty)b.renderer.sharedMaterials=now;
            }
        }

        internal void Release()
        {
            Set(false);
            foreach(var m in colors.Values)
            {
                if(!m)continue;
                if(Application.isPlaying)Object.Destroy(m);else Object.DestroyImmediate(m);
            }
            colors.Clear();
            bindings.Clear();
        }
    }
}
#endif

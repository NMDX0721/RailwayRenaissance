#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Reversible instance materials for Geographic Homes only.
    /// Does not add lights, change placement, or write material assets.</summary>
    [InitializeOnLoad]
    public static class WufengMappedHomeLighting
    {
        const string Menu="Railway/World/Wufeng Whitebox/Geographic Homes/5 Match lighting to new site";
        const string Toggle="WF_MapHomeLightEnabled_261216";
        static readonly int Site=Shader.PropertyToID("_WFHomeContext");
        static readonly List<Bind> bindings=new List<Bind>();
        static readonly List<Material> clones=new List<Material>();
        static readonly RaycastHit[] Hits=new RaycastHit[64];
        static Transform lastRepair,lastAunt;
        struct Bind { public Renderer renderer; public Material[] before,after; }
        static bool Enabled => SessionState.GetBool(Toggle,true);

        static WufengMappedHomeLighting()
        {
            EditorApplication.update+=Refresh;
            EditorApplication.playModeStateChanged+=s=>
            {
                if(s==PlayModeStateChange.ExitingPlayMode)Release();
            };
            AssemblyReloadEvents.beforeAssemblyReload+=Release;
        }

        [MenuItem(Menu)]
        static void Flip() => SetEnabled(!Enabled);
        [MenuItem(Menu,true)]
        static bool CheckItem()
        {
            UnityEditor.Menu.SetChecked(Menu,Enabled);
            return EditorApplication.isPlaying &&
                (WufengGeographicHomePlacement.NewRepairLot || WufengGeographicHomePlacement.NewAuntHouse);
        }
        public static bool IsEnabled=>Enabled;
        public static void SetEnabled(bool enabled)
        {
            SessionState.SetBool(Toggle,enabled);
            Refresh();
        }

        static float ReadOpening(Transform parcel,Vector3 aperture,Vector3 normal,bool high=false)
        {
            float capacity=0;
            var x=new[]{-.64f,-.31f,0f,.31f,.64f};
            var slopes=high?new[]{.47f,.89f}:new[]{.06f,.27f};
            var w=parcel.TransformPoint(aperture);
            foreach(var s in slopes)
            foreach(var t in x)
            {
                Vector3 d=parcel.TransformDirection((normal+Vector3.right*t+Vector3.up*s).normalized);
                float first=18f;
                int count=Physics.RaycastNonAlloc(w,d,Hits,18f,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++)
                {
                    var h=Hits[i];
                    if(!h.collider||h.transform.IsChildOf(parcel))continue;
                    first=Mathf.Min(first,h.distance);
                }
                capacity+=Mathf.SmoothStep(.20f,1,Mathf.InverseLerp(.45f,11.4f,first));
            }
            return Mathf.Clamp01(capacity*.1f);
        }

        static void Attach(Transform owner,Transform surfaces,bool aunt)
        {
            if(!owner||!surfaces)return;
            string shade=aunt?"RailwayRenaissance/World/AuntLi":"RailwayRenaissance/World/LiRepair";
            var a=aunt?new Vector3(.84f,1.566f,2.967f):new Vector3(0,1.41f,4.057f);
            var b=aunt?new Vector3(.38f,1.686f,9.591f):new Vector3(-4.265f,1.52f,8.812f);
            float front=ReadOpening(owner,a,Vector3.back);
            float back=ReadOpening(owner,b,Vector3.forward);
            float sky=ReadOpening(owner,b,Vector3.forward,true);
            var values=new Vector4(1,front,back,sky);
            var bySource=new Dictionary<Material,Material>();
            foreach(var r in surfaces.GetComponentsInChildren<MeshRenderer>(true))
            {
                var old=r.sharedMaterials;
                Material[] next=null;
                for(int i=0;i<old.Length;i++)
                {
                    var from=old[i];
                    if(!from||!from.shader||from.shader.name!=shade||!from.HasProperty(Site))continue;
                    if(!bySource.TryGetValue(from,out var c))
                    {
                        c=new Material(from){name=from.name+" [Mapped site only]",hideFlags=HideFlags.HideAndDontSave};
                        c.SetVector(Site,values);bySource.Add(from,c);clones.Add(c);
                    }
                    if(next==null)next=(Material[])old.Clone();
                    next[i]=c;
                }
                if(next==null)continue;
                bindings.Add(new Bind{renderer=r,before=old,after=next});
                r.sharedMaterials=next;
            }
            Debug.Log($"[WF MAP LIGHT] {owner.name} front={front:F3} rear={back:F3} upper={sky:F3} " +
                      $"shader={shade} clones={bySource.Count}");
        }

        static void Refresh()
        {
            var repair=EditorApplication.isPlaying && Enabled?WufengGeographicHomePlacement.NewRepairLot:null;
            var aunt=EditorApplication.isPlaying && Enabled?WufengGeographicHomePlacement.NewAuntHouse:null;
            if(ReferenceEquals(repair,lastRepair)&&ReferenceEquals(aunt,lastAunt))return;
            Release();
            lastRepair=repair;lastAunt=aunt;
            if(!repair&&!aunt)return;
            Physics.SyncTransforms();
            if(repair)Attach(repair,repair.Find("RepairHome"),false);
            if(aunt)Attach(aunt,aunt,true);
        }

        public static void Release()
        {
            foreach(var e in bindings)
            {
                if(!e.renderer)continue;
                var cur=e.renderer.sharedMaterials;
                bool edited=false;
                for(int i=0;i<cur.Length && i<e.after.Length;i++)
                {
                    if(cur[i]!=e.after[i]||cur[i]==e.before[i])continue;
                    cur[i]=e.before[i];edited=true;
                }
                if(edited)e.renderer.sharedMaterials=cur;
            }
            bindings.Clear();
            foreach(var m in clones) if(m)Object.DestroyImmediate(m);
            clones.Clear();lastRepair=null;lastAunt=null;
        }

        public static int LiveMaterials=>clones.Count;
        public static int BoundRenderers=>bindings.Count;
    }
}
#endif


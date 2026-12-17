// Explicitly invoked authoring and a disposable Play preview. No changes to the
// route, lane, save, NPC addresses or existing five home/station plots.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using RailwayRenaissance.World.VillageDraft;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    [InitializeOnLoad]
    public static class WFAuntLiHome
    {
        const string Menu="Railway/World/Wufeng Whitebox/Aunt Li/";
        const string AssetsDir="Assets/Models/World/AuntLi/";
        const string Prefab="Assets/Prefabs/World/AuntLi/WF_AuntLi.prefab";
        const string Preview="WF_AuntLi_StaffRow_Preview";
        const string Scene="WufengCorridor_V1";
        const float AtS=49f;
        static GameObject placed;
        static Mesh landing;
        [Serializable] sealed class Entry
        {
#pragma warning disable CS0649
            public string id;
            public float x,y,z,w,h,d,a;
#pragma warning restore CS0649
        }
        [Serializable] sealed class Contacts
        {
#pragma warning disable CS0649
            public Entry[] items;
#pragma warning restore CS0649
        }

        static void Need(bool ok,string reason)
        {
            if (!ok) throw new InvalidOperationException("[WF Aunt Li] "+reason);
        }
        static T Asset<T>(string path) where T:Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            Need(asset,"Missing asset: "+path);
            return asset;
        }
        static Transform Node(Transform parent,string name,float x=0,float y=0,float z=0)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false); t.localPosition=new Vector3(x,y,z);
            return t;
        }
        static void Verify(GameObject asset)
        {
            var meshes=asset.GetComponentsInChildren<MeshFilter>(true);
            Need(meshes.Length>=24,"Incomplete Blender groups: "+meshes.Length);
            int tris=0, glaze=0;
            foreach(var m in meshes)
            {
                Mesh data=m.sharedMesh;
                var r=m.GetComponent<MeshRenderer>();
                var mat=r.sharedMaterial;
                bool glass=m.name.StartsWith("29_",StringComparison.Ordinal);
                Need(data && data.HasVertexAttribute(VertexAttribute.Color) &&
                    data.HasVertexAttribute(VertexAttribute.TexCoord0) && data.HasVertexAttribute(VertexAttribute.TexCoord1) &&
                    mat && mat.shader && (glass ?
                      mat.shader.name=="RailwayRenaissance/World/AuntLiGlass" && mat.renderQueue==(int)RenderQueue.Transparent &&
                      r.shadowCastingMode==ShadowCastingMode.Off && !m.GetComponent<Collider>() :
                      mat.shader.name=="RailwayRenaissance/World/AuntLi" && mat.GetTexture("_BaseMap")),
                    "Broken mesh / material: "+m.name);
                for(int j=0;j<data.subMeshCount;j++)
                {
                    var n=(int)data.GetIndexCount(j)/3;
                    tris+=n;
                    if(glass)glaze+=n;
                }
            }
            Need(glaze==78,$"Expected 39 single-sheet window panes, saw {glaze} triangles.");
            Need(asset.transform.Find("FrontHinge/04_FrontLeaf") && asset.transform.Find("GateHinge/06_GardenLeaf"), "Missing door leaf or incorrect hierarchy.");
            var proxies=asset.GetComponentsInChildren<BoxCollider>(true);
            Need(proxies.Length>=64,"Incomplete contact set");
            Need(Mathf.Abs(asset.transform.lossyScale.x-1)<.0001f,"Unit-scale parcel required.");
            Debug.Log($"[WF Aunt Li] ASSET_OK: {meshes.Length} mesh groups; {tris} tris; {proxies.Length} box proxies; 39 single-sheet window panes");
        }
        [MenuItem(Menu+"1 Bake prefab in Edit Mode")]
        public static void Bake()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Bake must run in Edit Mode.");
            var shader=Asset<Shader>(AssetsDir+"AuntLi_Wash.shader");
            var src=Asset<GameObject>(AssetsDir+"WF_AuntLi.fbx");
            var paper=Asset<Texture2D>(AssetsDir+"AuntLi_Print.png");
            var data=JsonUtility.FromJson<Contacts>(File.ReadAllText(AssetsDir+"AuntLi_Contacts.json"));
            Need(data?.items!=null && data.items.Length>=64,"Invalid contacts file.");
            string mp=AssetsDir+"AuntLi_Wash.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(mp);
            if(!mat)
            {
                mat=new Material(shader){name="AuntLi_Wash"};
                AssetDatabase.CreateAsset(mat,mp);
            }
            mat.shader=shader;
            mat.SetTexture("_BaseMap",paper);
            for(int j=0;j<mat.passCount;j++) ShaderUtil.CompilePass(mat,j,true);
            foreach(var msg in ShaderUtil.GetShaderMessages(shader))
                Debug.Log($"[WF Aunt Li] Shader:{msg.line} {msg.severity} {msg.message}");
            Need(shader.isSupported && !ShaderUtil.ShaderHasError(shader),"Compile AuntLi_Wash on a graphics-enabled editor first.");
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
            var glassShader=Asset<Shader>(AssetsDir+"AuntLi_Glass.shader");
            string gp=AssetsDir+"AuntLi_Glass.mat";
            var glassMat=AssetDatabase.LoadAssetAtPath<Material>(gp);
            if(!glassMat)
            {
                glassMat=new Material(glassShader){name="AuntLi_Glass"};
                AssetDatabase.CreateAsset(glassMat,gp);
            }
            glassMat.shader=glassShader;
            ShaderUtil.CompilePass(glassMat,0,true);
            foreach(var msg in ShaderUtil.GetShaderMessages(glassShader))
                Debug.Log($"[WF Aunt Li] Glass Shader:{msg.line} {msg.severity} {msg.message}");
            Need(glassShader.isSupported && !ShaderUtil.ShaderHasError(glassShader),"Compile AuntLi_Glass on a graphics-enabled editor first.");
            EditorUtility.SetDirty(glassMat); AssetDatabase.SaveAssetIfDirty(glassMat);
            var root=new GameObject("WF_AuntLi");
            try
            {
                var t=root.transform;
                var geo=Object.Instantiate(src,t,false);
                geo.name="Blender";geo.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                geo.transform.localScale=Vector3.one;
                var gate=Node(t,"GateHinge",1.973f,0,.438f);
                var entry=Node(t,"FrontHinge",-2.159f,0,3.121f);
                var contacts=Node(t,"Contacts");
                var bounds=new Bounds(new Vector3(0,1,4),Vector3.zero);
                foreach(var r in geo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool glazing=r.name.StartsWith("29_",StringComparison.Ordinal);
                    r.sharedMaterial=glazing?glassMat:mat;
                    if(glazing)r.shadowCastingMode=ShadowCastingMode.Off;
                    bounds.Encapsulate(r.bounds);
                    if(r.name.StartsWith("04_",StringComparison.Ordinal))
                    {
                        Need((r.bounds.center-new Vector3(-1.65f,1.04f,3.121f)).sqrMagnitude<.03f,"FBX leaf axes changed.");
                        r.transform.SetParent(entry,true);
                    }
                    if(r.name.StartsWith("06_",StringComparison.Ordinal))
                    {
                        Need((r.bounds.center-new Vector3(1.402f,.433f,.438f)).sqrMagnitude<.03f,"FBX gate axes changed.");
                        r.transform.SetParent(gate,true);
                    }
                }
                Debug.Log("[WF Aunt Li] Blender extent: "+bounds);
                Need(bounds.size.x>16.7f && bounds.size.x<18.6f && bounds.min.z>.015f && bounds.max.z<10.27f,"Check authoring extent; keep platform clear.");
                int k=0;
                foreach(var obj in data.items)
                {
                    Need(obj.w>0 && obj.h>0 && obj.d>0,"Invalid contact "+obj.id);
                    var proxy=Node(contacts,$"{++k:00}_{obj.id}",obj.x,obj.y,obj.z);
                    proxy.localRotation=Quaternion.Euler(0,obj.a,0);
                    proxy.gameObject.AddComponent<BoxCollider>().size=new Vector3(obj.w,obj.h,obj.d);
                    if(obj.id=="EntryLeaf")proxy.SetParent(entry,true);
                    if(obj.id=="GardenLeaf")proxy.SetParent(gate,true);
                }
                Node(t,"Garden",1.403f,.002f,.617f);
                Node(t,"Entry",-1.65f,.02f,2.965f);
                Node(t,"Accounts",.80f,.032f,4.845f);
                Node(t,"Bedroom",1.15f,.032f,6.82f);
                Node(t,"Study",1.08f,.032f,7.99f);
                Verify(root);
                if(!AssetDatabase.IsValidFolder("Assets/Prefabs/World/AuntLi"))
                    AssetDatabase.CreateFolder("Assets/Prefabs/World","AuntLi");
                var saved=PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool success);
                Need(saved && success,"Failed to save prefab.");
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.ImportAsset(Prefab,ImportAssetOptions.ForceSynchronousImport);
            Verify(Asset<GameObject>(Prefab));
        }

        static Vector3 Edge(WufengVillageRoute road,float s)
            => WufengVillageRoute.World(road.Alignment,WufengRouteLayout.At(s).Inside);

        // The lane bends 1 metre before this parcel. Join the inside edge, not a
        // straight slab over the footpath. Add no terrain edits or global masks.
        static void JoinLane(WufengVillageRoute road,Transform t)
        {
            var verts=new List<Vector3>(); var ix=new List<int>();
            var uv=new List<Vector2>();var uv1=new List<Vector2>();var col=new List<Color32>();
            var node=Node(t,"LaneApron");
            landing=new Mesh{name="WF_AuntLi_TemporaryApron",hideFlags=HideFlags.DontSave};
            const int N=66;
            for(int i=0;i<=N;i++)
            {
                float x=Mathf.Lerp(-8.65f,8.65f,i/(float)N);
                Vector3 w=t.TransformPoint(x,0,0);
                float station=8.6f-w.z;
                Vector3 a=t.InverseTransformPoint(Edge(road,station));
                Need(Mathf.Abs(a.x-x)<.045f && a.z<.164f,"Changed approach alignment: "+a.ToString("F3"));
                var colour=new Color32(181,153,120,243);
                foreach(var v in new[]{new Vector3(x,a.y+.0008f,a.z-.006f),new Vector3(x,(Mathf.Abs(x)<2.84f?0:-.012f),.183f)})
                {
                    verts.Add(v);uv.Add(new Vector2(10,0));uv1.Add(new Vector2(v.x,v.z));col.Add(colour);
                }
                int j=2*i;
                if(i>0)ix.AddRange(new[]{j-2,j-1,j,j,j-1,j+1});
            }
            landing.SetVertices(verts);landing.SetTriangles(ix,0);landing.SetColors(col);
            landing.SetUVs(0,uv);landing.SetUVs(1,uv1);landing.RecalculateNormals();landing.RecalculateBounds();
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=landing;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Asset<Material>(AssetsDir+"AuntLi_Wash.mat");
            node.gameObject.AddComponent<MeshCollider>().sharedMesh=landing;
        }
        static void CheckSite(Transform t)
        {
            var terrains=Terrain.activeTerrains;
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int n=0;
            for(int ix=0;ix<=32;ix++)
            for(int iz=0;iz<=20;iz++)
            {
                var w=t.TransformPoint(Mathf.Lerp(-8.64f,8.64f,ix/32f),0,Mathf.Lerp(.18f,9.52f,iz/20f));
                bool ok=false;
                foreach(var ter in terrains)
                {
                    if(!ter || !ter.terrainData || ter.gameObject.scene!=t.gameObject.scene)continue;
                    Vector3 b=ter.transform.position,m=ter.terrainData.size;
                    if(w.x<b.x || w.x>b.x+m.x || w.z<b.z || w.z>b.z+m.z) continue;
                    float diff=w.y-(ter.SampleHeight(w)+b.y);
                    lo=Mathf.Min(lo,diff);hi=Mathf.Max(hi,diff);n++;ok=true;break;
                }
                Need(ok,"Parcel outside loaded terrain");
            }
            Debug.Log($"[WF Aunt Li] K0+{AtS:000} DEM_OK {n} points, pad rises {lo:F3}..{hi:F3}m above terrain.");
            Need(lo>.012f && hi<.64f,"Existing grade conflicts with foundation.");
            var boxes=Physics.OverlapBox(t.TransformPoint(0,1.214f,4.854f),new Vector3(8.61f,1.181f,4.62f),t.rotation,~0,QueryTriggerInteraction.Ignore);
            foreach(var b in boxes) if(!b.transform.IsChildOf(t) && !(b is TerrainCollider))
                throw new InvalidOperationException("Foreign collider in proposed staff row: "+b.name+" "+b.bounds);
        }
        // The K0+046 decorative cherry has no collider. A sphere/box sweep
        // alone would miss its canopy in the bedroom. Never move its source;
        // only suppress its drawing while a temporary, unsaved stand-in exists.
        static readonly Dictionary<MeshRenderer,bool> WasHidden=new Dictionary<MeshRenderer,bool>();
        static void StageCherry(Transform t)
        {
            var origin=GameObject.Find("Sakura_10");
            if(!origin || origin.scene!=t.gameObject.scene) return;
            Vector3 q=t.InverseTransformPoint(origin.transform.position);
            if(Mathf.Abs(q.x)>8.65f || q.z<=.18f || q.z>=9.54f) return;
            Need(!origin.GetComponentInChildren<Collider>(true) &&
                !origin.GetComponentInChildren<CorridorInteractableAnchor>(true) &&
                !origin.GetComponentInChildren<MonoBehaviour>(true) && origin.GetComponent<LODGroup>(),
                "Cherry is no longer purely decorative; choose another site.");
            var visible=origin.GetComponentsInChildren<MeshRenderer>(true);
            Need(visible.Length>0 && visible[0].GetComponent<MeshFilter>().sharedMesh.name.Contains("Sakura"),
                "Sakura_10 has changed; do not move.");
            Vector3 target=t.TransformPoint(3.62f,0,-6.16f);
            bool ground=false;
            foreach(var terrain in Terrain.activeTerrains)
            {
                if(!terrain || !terrain.terrainData || terrain.gameObject.scene!=t.gameObject.scene)continue;
                Vector3 p=target-terrain.transform.position;
                var sz=terrain.terrainData.size;
                if(p.x<0 || p.x>sz.x || p.z<0 || p.z>sz.z)continue;
                target.y=terrain.transform.position.y+terrain.SampleHeight(target)-.1f;
                ground=true;break;
            }
            Need(ground,"No terrain for cherry stand-in.");
            foreach(var hit in Physics.OverlapBox(target+Vector3.up*1.6f,new Vector3(.76f,1.57f,.76f),
                t.rotation,~0,QueryTriggerInteraction.Ignore))
                if(!(hit is TerrainCollider))throw new InvalidOperationException("Blocked tree stand-in site: "+hit.name);
            var tree=Object.Instantiate(origin,target,origin.transform.rotation,t);
            tree.name="OrnamentalCherry_OnlyWhilePreviewing";
            tree.hideFlags=HideFlags.DontSave;
            tree.transform.localScale=origin.transform.lossyScale;
            foreach(var r in visible)
            {
                WasHidden.Add(r,r.forceRenderingOff);r.forceRenderingOff=true;
            }
            EditorApplication.update+=WatchPreview;
            Debug.Log("[WF Aunt Li] CHERRY_PREVIEW: ornamental LODs="+visible.Length+"; clone on slope at "+target.ToString("F3"));
        }
        static void WatchPreview()
        {
            if(!placed || !placed.activeInHierarchy || !EditorApplication.isPlaying)Remove();
        }
        static void OpenDoors(bool open)
        {
            Need(placed,"Place the Play Mode preview first.");
            placed.transform.Find("FrontHinge").localRotation=Quaternion.Euler(0,open?94:0,0);
            placed.transform.Find("GateHinge").localRotation=Quaternion.Euler(0,open?96:0,0);
            Physics.SyncTransforms();
        }
        [MenuItem(Menu+"2 Place at station end in Play Mode")]
        public static void Place()
        {
            var scene=SceneManager.GetSceneByName(Scene);
            Need(EditorApplication.isPlaying && scene.isLoaded && !WufengSite.Building,"Use the running WufengCorridor_V1 after village route loads.");
            Need(!placed && !GameObject.Find(Preview),"Remove the previous preview first.");
            var road=Object.FindAnyObjectByType<WufengVillageRoute>();
            Need(road && road.Surface && road.gameObject.scene==scene,"Enable the village route before entering Play.");
            var src=Asset<GameObject>(Prefab);
            Verify(src);
            placed=Object.Instantiate(src);
            placed.name=Preview;
            placed.SetActive(false);
            try
            {
                SceneManager.MoveGameObjectToScene(placed,scene);
                var t=placed.transform;
                t.SetPositionAndRotation(Edge(road,AtS),Quaternion.LookRotation(-road.Alignment.SampleAt(AtS).Right,Vector3.up));
                Physics.SyncTransforms();
                CheckSite(t);JoinLane(road,t);
                StageCherry(t);
                placed.SetActive(true);
                OpenDoors(true);
                EditorApplication.playModeStateChanged+=OnState;
                AssemblyReloadEvents.beforeAssemblyReload+=Remove;
                Debug.Log("[WF Aunt Li] PLACED origin="+t.position.ToString("F3")+" forward="+t.forward+"; Play Mode only.");
            }
            catch { Remove(); throw; }
        }
        static void OnState(PlayModeStateChange change)
        {
            if(change==PlayModeStateChange.ExitingPlayMode)Remove();
        }
        [MenuItem(Menu+"3 Open both doors in preview")]
        public static void Open() => OpenDoors(true);
        [MenuItem(Menu+"4 Close both doors in preview")]
        public static void Close() => OpenDoors(false);
        [MenuItem(Menu+"6 Remove preview")]
        public static void Remove()
        {
            EditorApplication.update-=WatchPreview;
            int count=0;
            foreach(var p in WasHidden)
                if(p.Key){p.Key.forceRenderingOff=p.Value;count++;}
            WasHidden.Clear();
            if(count>0)Debug.Log("[WF Aunt Li] CHERRY_RESTORED: "+count+" renderers.");
            EditorApplication.playModeStateChanged-=OnState;
            AssemblyReloadEvents.beforeAssemblyReload-=Remove;
            if(placed){placed.SetActive(false);Object.Destroy(placed);}
            if(landing)Object.Destroy(landing);
            placed=null;landing=null;
        }


        // Stand and small-avatar sweeps use the same cast, step and overlap checks
        // as the player. Closed gates are tested as physical obstructions as well.
        [MenuItem(Menu+"5 Test paths in preview")]
        public static void Walk()
        {
            Need(placed,"Place the staff row first.");
            OpenDoors(false);
            var lot=placed.transform;
            foreach(var gate in new[]{new Vector2(1.412f,.152f),new Vector2(-1.65f,2.786f)})
            {
                bool hit=Physics.Raycast(lot.TransformPoint(gate.x,.171f,gate.y),lot.forward,out var info,.6f,~0,QueryTriggerInteraction.Ignore);
                Need(hit && (info.collider.name.Contains("GardenLeaf") || info.collider.name.Contains("EntryLeaf")),"Closed leaf failed: "+gate);
            }
            OpenDoors(true);
            var routes=new Dictionary<string,Vector2[]>
            {
                ["Gate/Hall"]=new[]{new Vector2(1.412f,-.36f),new Vector2(1.412f,1.316f),
                    new Vector2(-1.65f,1.316f),new Vector2(-1.65f,3.696f),new Vector2(.844f,3.696f),
                    new Vector2(1.174f,4.39f),new Vector2(1.174f,5.343f)},
                ["Accounts"]=new[]{new Vector2(1.174f,4.39f),new Vector2(1.174f,4.83f),new Vector2(.803f,4.83f)},
                ["Study"]=new[]{new Vector2(1.174f,5.343f),new Vector2(1.174f,6.338f),new Vector2(1.02f,6.946f),new Vector2(1.02f,7.952f)},
                ["Reading"]=new[]{new Vector2(1.174f,6.338f),new Vector2(.859f,6.933f),new Vector2(.034f,6.933f),new Vector2(.034f,7.311f)}
            };
            int failed=0,passed=0,points=0;
            foreach(var route in routes)
            foreach(bool small in new[]{false,true})
            foreach(bool backwards in new[]{false,true})
            {
                var track=new List<Vector2>(route.Value);
                if(backwards)track.Reverse();
                try {points+=Trace(lot,track,small);passed++;}
                catch(Exception ex)
                {
                    failed++;
                    Debug.LogError($"[WF Aunt Li] {route.Key} small={small} reverse={backwards}: {ex.Message}");
                }
            }
            Need(failed==0,$"{failed} failed / {passed} passed");
            Debug.Log($"[WF Aunt Li] WALK_OK {passed} two-way human/mouse routes, {points} checks; both doors stop closed.");
        }

        static int Trace(Transform lot,List<Vector2> p,bool small)
        {
            float scale=small?CorridorMouseAvatar.TraversalScale:1f;
            int tests=0;
            Vector3 PointOf(Vector2 point)=>lot.TransformPoint(point.x,0,point.y);
            float Floor(Vector3 at)
            {
                if(!Physics.Raycast(at+Vector3.up*.16f,Vector3.down,out var hit,.42f,~0,QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("No floor "+lot.InverseTransformPoint(at).ToString("F3"));
                return hit.point.y;
            }
            Vector3 feet=PointOf(p[0]);feet.y=Floor(feet);
            for(int j=1;j<p.Count;j++)
            {
                Vector3 a=PointOf(p[j-1]),b=PointOf(p[j]);
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.024f));
                for(int k=1;k<=steps;k++)
                {
                    Vector3 delta=Vector3.Lerp(a,b,k/(float)steps)-feet;delta.y=0;
                    Vector3 moved=small?CorridorBodyClearance.MoveSmall(feet,delta,scale):
                        CorridorBodyClearance.Move(feet,delta,false,false,out _);
                    Need((moved-delta).magnitude<.0005f,"Cast blocked at "+lot.InverseTransformPoint(feet).ToString("F3"));
                    feet+=moved;
                    float h=Floor(feet);
                    Need(Mathf.Abs(h-feet.y)<=.13f*scale+.0004f && Mathf.Abs(h-lot.position.y)<.043f,
                        "Step at "+lot.InverseTransformPoint(feet).ToString("F3")+" to "+(h-lot.position.y).ToString("F4"));
                    feet.y=h;
                    Need(CorridorBodyClearance.CanStand(feet,scale),"Overlap at "+lot.InverseTransformPoint(feet).ToString("F3"));
                    tests++;
                }
            }
            return tests;
        }

        const string Flag="WFAuntLiBatchPreview2612";
        static int waitFrame=-1,phase,exitCode;
        static string OutputDir=>Environment.GetEnvironmentVariable("WF_AUNTLI_OUT");
        static WFAuntLiHome()
        {
            if(Application.isBatchMode && SessionState.GetBool(Flag,false))EditorApplication.update+=Tick;
        }
        // Local artist QA only. No project output directory or user-specific path is stored.
        public static void Batch()
        {
            Need(Application.isBatchMode && Directory.Exists(OutputDir),"Set WF_AUNTLI_OUT to an existing external review folder; run in batch mode.");
            if(Environment.GetEnvironmentVariable("WF_AUNTLI_NOBUILD")!="1")Bake();
            EditorSceneManager.OpenScene("Assets/Scenes/"+Scene+".unity");
            SessionState.SetBool(Flag+"OriginalRoute",WufengVillageRoute.EnabledForSession);
            WufengVillageRoute.EnabledForSession=true;
            SessionState.SetBool(Flag,true);
            SessionState.SetString(Flag+"Start",DateTime.UtcNow.Ticks.ToString());
            EditorApplication.update-=Tick;
            EditorApplication.update+=Tick;
            EditorApplication.EnterPlaymode();
        }
        static void End(int status)
        {
            EditorApplication.update-=Tick;
            SessionState.SetBool(Flag,false);
            WufengVillageRoute.EnabledForSession=SessionState.GetBool(Flag+"OriginalRoute",false);
            Remove();
            EditorApplication.Exit(status);
        }
        static void Tick()
        {
            try
            {
                if(long.TryParse(SessionState.GetString(Flag+"Start",""),out var ticks) &&
                    DateTime.UtcNow-new DateTime(ticks)>TimeSpan.FromSeconds(230))throw new TimeoutException("Timed out waiting for station.");
                if(!EditorApplication.isPlaying || Time.frameCount<24 || WufengSite.Building)return;
                if(waitFrame<0)
                {
                    var route=Object.FindAnyObjectByType<WufengVillageRoute>();
                    if(!route || !route.Surface)return;
                    WufengVillageWhitebox.Place();
                    Place();
                    CorridorAtmosphereController.Current?.SetHour(10.5f);
                    waitFrame=Time.frameCount+19;return;
                }
                if(Time.frameCount<waitFrame)return;
                if(phase==0)
                {
                    try { Walk(); }
                    catch(Exception ex){Debug.LogException(ex);exitCode=2;}
                    try { WufengVillageRouteReview.Check(); }
                    catch(Exception ex){Debug.LogException(ex);exitCode=3;}
                    OpenDoors(false);
                    Shot("01_Street",new Vector3(-5.741f,3.836f,-5.684f),new Vector3(.528f,1.741f,3.034f),35);
                    Shot("02_EndStation",new Vector3(-8.042f,4.317f,-6.743f),new Vector3(.264f,1.246f,3.698f),39);
                    Shot("03_Laundry",new Vector3(-1.106f,1.353f,.529f),new Vector3(.031f,1.647f,2.311f),71);
                    Shot("04_Bicycle",new Vector3(-.491f,1.15f,1.396f),new Vector3(1.805f,.774f,2.166f),57);
                    Shot("05_StationSide",new Vector3(8.01f,6.667f,15.706f),new Vector3(.286f,1.776f,5.549f),49);
                    Shot("23_DoorCarpentry",new Vector3(-1.325f,1.51f,1.819f),new Vector3(-1.654f,1.107f,3.092f),64);
                    OpenDoors(true);
                    Shot("06_Entrance",new Vector3(1.351f,1.54f,-1.063f),new Vector3(-.93f,1.079f,3.113f),56);
                    Shot("21_AirwellRoof",new Vector3(-5.49f,6.964f,3.002f),new Vector3(-3.64f,3.057f,4.928f),47);
                    Shot("24_PlainGlassFromYard",new Vector3(1.352f,1.551f,1.626f),new Vector3(.849f,1.509f,3.11f),61);
                    Shot("07_RowAndLane",new Vector3(-5.49f,9.574f,-8.642f),new Vector3(.13f,.211f,4.624f),46);
                    CorridorAtmosphereController.Current?.SetHour(16.6f);
                    waitFrame=Time.frameCount+21;phase=1;return;
                }
                if(phase==1)
                {
                    Shot("08_Accounts",new Vector3(.713f,1.487f,3.295f),new Vector3(-.611f,1.326f,5.541f),60);
                    Shot("20_HallWindow",new Vector3(-.991f,1.581f,3.878f),new Vector3(-2.733f,1.560f,4.424f),62);
                    Shot("28_SeatedSideWindow",new Vector3(-1.84f,1.194f,4.344f),new Vector3(-2.712f,1.658f,4.495f),70);
                    Shot("29_SeatedRearWindow",new Vector3(.232f,1.201f,8.096f),new Vector3(.32f,1.533f,9.19f),72);
                    Shot("09_Study",new Vector3(.038f,1.241f,6.283f),new Vector3(-.156f,1.098f,9.068f),73);
                    Shot("10_Desk",new Vector3(.782f,1.45f,7.174f),new Vector3(.337f,1.10f,8.766f),52);
                    Shot("11_Punch",new Vector3(-1.459f,1.691f,4.738f),new Vector3(-2.015f,1.275f,5.786f),48);
                    Shot("12_Treadle",new Vector3(-1.159f,1.302f,4.81f),new Vector3(-2.276f,.894f,4.453f),63);
                    Shot("13_Ledger",new Vector3(.572f,1.495f,4.254f),new Vector3(-.415f,.886f,4.884f),46);
                    Shot("14_Sunset",new Vector3(-5.741f,3.836f,-5.684f),new Vector3(.528f,1.741f,3.034f),35);
                    Shot("15_Passage",new Vector3(.396f,1.419f,3.312f),new Vector3(-.309f,1.167f,5.635f),66);
                    Shot("16_Bedside",new Vector3(-1.213f,1.357f,6.484f),new Vector3(-2.217f,1.133f,7.759f),62);
                    Shot("17_StudyEntrance",new Vector3(.528f,1.36f,6.255f),new Vector3(-.357f,1.025f,8.842f),84);
                    CorridorAtmosphereController.Current?.SetHour(20.9f);
                    waitFrame=Time.frameCount+20;phase=2;return;
                }
                if(phase==2)
                {
                Shot("18_Evening",new Vector3(-5.741f,3.836f,-5.684f),new Vector3(.528f,1.741f,3.034f),35);
                Shot("19_EveningDesk",new Vector3(.782f,1.45f,7.174f),new Vector3(.337f,1.10f,8.766f),52);
                Shot("22_EveningHallWindow",new Vector3(-.991f,1.581f,3.878f),new Vector3(-2.733f,1.560f,4.424f),62);
                CorridorAtmosphereController.Current?.SetHour(18.55f);
                waitFrame=Time.frameCount+19;phase=3;return;
                }
                if(phase==3)
                {
                    Shot("25_DuskHallWindow",new Vector3(-.991f,1.581f,3.878f),new Vector3(-2.733f,1.560f,4.424f),62);
                    Shot("30_DuskStudy",new Vector3(.782f,1.45f,7.174f),new Vector3(.337f,1.10f,8.766f),52);
                    CorridorWeatherController.LockForReview(WeatherPreset.LightRain);
                    CorridorAtmosphereController.Current?.SetHour(15.75f);
                    waitFrame=Time.frameCount+21;phase=4;return;
                }
                Shot("26_RainCoping",new Vector3(-4.986f,5.878f,3.903f),new Vector3(-3.672f,3.161f,4.566f),41);
                Shot("27_RainHallWindow",new Vector3(-.991f,1.581f,3.878f),new Vector3(-2.733f,1.560f,4.424f),62);
                CorridorWeatherController.LockForReview(null);
                foreach(var filename in new[]{"AuntLi_Wash.shader","AuntLi_Glass.shader"})
                    Need(!ShaderUtil.ShaderHasError(Asset<Shader>(AssetsDir+filename)),"Shader errors in live variant: "+filename);
                Debug.Log("[WF Aunt Li] CAPTURE_COMPLETE status="+exitCode);
                End(exitCode);
            }
            catch(Exception ex){Debug.LogException(ex);End(1);}
        }
        static void Shot(string name,Vector3 eye,Vector3 focus,float fov)
        {
            if(Environment.GetEnvironmentVariable("WF_AUNTLI_LIGHTPASS")=="1" &&
               !(name.StartsWith("08_")||name.StartsWith("10_")||name.StartsWith("17_")||
                 name.StartsWith("19_")||name.StartsWith("20_")||name.StartsWith("21_")||
                 name.StartsWith("24_")||name.StartsWith("25_")||name.StartsWith("26_")||
                 name.StartsWith("27_")||name.StartsWith("28_")||name.StartsWith("29_")||name.StartsWith("30_")))return;
            var t=placed.transform;
            var g=new GameObject("Aunt Li QA");
            var camera=g.AddComponent<Camera>();
            camera.enabled=false;camera.nearClipPlane=.033f;camera.farClipPlane=1150;camera.fieldOfView=fov;
            g.transform.position=t.TransformPoint(eye);
            g.transform.LookAt(t.TransformPoint(focus));
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var prev=RenderTexture.active;var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1920,1080),0,0);
                File.WriteAllBytes(Path.Combine(OutputDir,name+".png"),tex.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(tex);Object.DestroyImmediate(g);
            }
        }
    }
}
#endif


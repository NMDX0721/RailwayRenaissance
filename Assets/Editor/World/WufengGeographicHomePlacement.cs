#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.World;
using RailwayRenaissance.World.VillageDraft;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Opt-in map placement for two finished homes in the existing
    /// corridor. Legacy roles/prefabs and scenes stay untouched.</summary>
    public static class WufengGeographicHomePlacement
    {
        const string Menu="Railway/World/Wufeng Whitebox/Geographic Homes/";
        const string SceneName="WufengCorridor_V1";
        const string RepairPrefab="Assets/Prefabs/World/LiRepair/WF_H01_LiRepair.prefab";
        const string AuntPrefab="Assets/Prefabs/World/AuntLi/WF_AuntLi.prefab";
        const string RepairPreview="WF_Mapped_H01_RepairedHome";
        const string AuntPreview="WF_Mapped_AuntLi";
        const string OldRepair="WF_Village_Whitebox_B";
        const string OldAunt="WF_AuntLi_StaffRow_Preview";
        static Site repair,aunt;
        static WufengMappedGroundFinish walkingStone;
        static readonly Vector3 Up=Vector3.up;
        static readonly Vector3 Down=Vector3.down;

        sealed class Site
        {
            internal GameObject root;
            internal Transform building,oldLot,oldTie;
            internal Vector3 oldPos;
            internal Quaternion oldRot;
            internal bool oldTieEnabled;
            internal List<Mesh> meshes=new List<Mesh>();
            internal List<Material> materials=new List<Material>();
            internal WufengHomeGroundFit fittedGround;
            internal Renderer[] measuredSkin;
            internal List<Vector3> route;
            internal string name;
            internal Vector3 near,far;
            internal float y0,y1;
            internal Terrain terrain;
            internal TerrainData original,localBench;
        }

        static void Need(bool ok,string why)
        {
            if(!ok)throw new InvalidOperationException("[WF map homes] "+why);
        }
        static T Asset<T>(string path) where T:Object
        {
            var a=AssetDatabase.LoadAssetAtPath<T>(path);
            Need(a,path+" is missing.");
            return a;
        }
        static WufengVillageRoute Road()
        {
            var r=Object.FindAnyObjectByType<WufengVillageRoute>();
            Need(EditorApplication.isPlaying && SceneManager.GetActiveScene().name==SceneName &&
                 !WufengSite.Building && r && r.Surface && r.Crossing,
                 "Open the existing corridor in Play with the village route enabled.");
            return r;
        }
        static Vector3 World(RailwayCorridorAlignment a,float s,float r,float y)
            => WufengVillageRoute.World(a,new WufengRouteLayout.Point(s,r,y));
        static Vector3 Horizontal(Vector3 v)
            => Vector3.ProjectOnPlane(v,Up).normalized;
        static void BeginCleanup()
        {
            EditorApplication.playModeStateChanged-=OnPlay;
            EditorApplication.playModeStateChanged+=OnPlay;
            AssemblyReloadEvents.beforeAssemblyReload-=Restore;
            AssemblyReloadEvents.beforeAssemblyReload+=Restore;
        }

        [MenuItem(Menu+"2 Place Old Li northeast of crossing")]
        public static void PlaceRepair()
        {
            var road=Road();
            Need(repair==null && !GameObject.Find(RepairPreview),"Clear mapped H01 first.");
            var align=road.Alignment;
            Need(Math.Abs(align.CrossingWufengS-185f)<.1f,"Crossing chainage changed.");
            var oldRoot=GameObject.Find(OldRepair);
            if(!oldRoot){WufengVillageWhitebox.Place();oldRoot=GameObject.Find(OldRepair);}
            var oldLot=oldRoot?oldRoot.transform.Find("H01"):null;
            Need(oldLot && oldLot.Find("RepairHome/Apron"),"Cannot prove a single existing H01 instance.");
            var backup=new Site {name="H01",oldLot=oldLot,oldPos=oldLot.position,oldRot=oldLot.rotation,
                                 oldTie=oldLot.Find("H01_LandformTieIn")};
            backup.oldTieEnabled=backup.oldTie && backup.oldTie.gameObject.activeSelf;
            backup.building=oldLot.Find("RepairHome");
            repair=backup;
            try
            {
                // Preserve the existing bedroom's geometry and rail-facing rear.
                const float s=205.5f,n=13.54f;
                Quaternion rotation=Quaternion.LookRotation(-Horizontal(align.SampleAt(s).Right),Up);
                var footprint=rect(-7.15f,6.45f,.04f,9.05f);
                var startSite=World(align,s,n,0);
                var span=Survey(footprint,startSite,rotation,oldLot,3.64f,1.88f,"Old Li");
                float datum=span.x+.914f;
                CutBench(backup,footprint,startSite,rotation,datum,8.3f,.93f);
                CheckBench(footprint,startSite,rotation,datum,.94f);
                backup.y0=span.x;backup.y1=span.y;
                backup.near=World(align,s,n,datum);
                if(backup.oldTie)backup.oldTie.gameObject.SetActive(false);
                oldLot.SetPositionAndRotation(backup.near,rotation);
                backup.root=new GameObject(RepairPreview);
                SceneManager.MoveGameObjectToScene(backup.root,oldLot.gameObject.scene);
                backup.root.hideFlags=HideFlags.DontSave;
                BeginCleanup();
                var earth=backup.building.Find("Apron").GetComponent<Renderer>().sharedMaterial;
                Support(backup,oldLot,rect(-7.15f,6.45f,.18f,9.05f),earth);
                // The first short diagonal meets the live slab on the remote north road shoulder.
                float dy=road.Crossing.bounds.max.y;
                var leg=new List<Vector3>{
                    World(align,184.72f,19.70f,dy+.0013f),
                    World(align,186.80f,20.49f,0),
                    World(align,189.03f,20.89f,0),
                    World(align,191.35f,20.86f,0),
                    World(align,194.94f,20.53f,0),
                    World(align,196.95f,20.06f,0),
                    World(align,201.70f,17.75f,0),
                    World(align,204.92f,15.81f,0),
                    oldLot.TransformPoint(0,0,-.74f),
                    oldLot.TransformPoint(0,0,.208f)
                };
                backup.route=Access(backup,leg,2.08f,earth,dy+.0013f,datum+.0025f,1.00f);
                BlendSite(backup,oldLot,rect(-7.15f,6.45f,.18f,9.05f),2.08f);
                backup.route.Insert(0,World(align,182.27f,19.7f,dy));
                backup.far=oldLot.TransformPoint(0,0,1.67f);
                backup.route.Add(backup.far);
                Physics.SyncTransforms();
                int checks=TestFourWays(backup.route,"branch from north crossing");
                int indoor=TestFourWays(Local(oldLot,new[]{(0f,-.32f),(0f,7.41f),(-3.43f,7.41f),(-3.43f,6.18f),(-4.62f,6.18f)}),"H01 hall/bed");
                indoor+=TestFourWays(Local(oldLot,new[]{(0f,-.32f),(0f,1.68f),(2.07f,1.68f),(2.07f,2.685f),(1.954f,3.49f)}),"H01 front/shop");
                indoor+=TestFourWays(Local(oldLot,new[]{(0f,-.32f),(0f,1.48f),(3.881f,1.48f),(3.881f,3.257f),(4.038f,3.58f),(4.038f,5.772f),(4.776f,5.772f)}),"H01 front/engine");
                indoor+=TestFourWays(Local(oldLot,new[]{(0f,-.32f),(0f,2.43f),(-1.52f,2.43f)}),"H01 front/kennel");
                BlendSharedWalk(road);
                Debug.Log($"[WF PLAN RELOC] REPAIR_OK s={s} N={n} y={datum:F4}, route+interior={checks}+{indoor}, former H01 root moved; no duplicate, no track change");
            }
            catch { RestoreRepair();throw; }
        }

        [MenuItem(Menu+"3 Place Li Xiulan northwest of station")]
        public static void PlaceAunt()
        {
            var road=Road();
            Need(aunt==null&&!GameObject.Find(AuntPreview)&&!GameObject.Find(OldAunt),
                 "Close the old station-end Aunt Li preview before new placement.");
            var prefab=Asset<GameObject>(AuntPrefab);
            var align=road.Alignment;
            var p=new Site {name="Xiulan"};
            aunt=p;
            try
            {
                // Door/garden face south to the station, and the rear windows
                // stay transparent (toward paddy/slope) with their own framing.
                const float s=-29f,n=13.12f;
                var rot=Quaternion.LookRotation(Horizontal(align.SampleAt(s).Right),Up);
                var at=World(align,s,n,0);
                var footprint=rect(-9.05f,8.79f,.11f,9.93f);
                var span=Survey(footprint,at,rot,null,3.55f,1.82f,"Li Xiulan");
                at.y=span.x+.82f;p.y0=span.x;p.y1=span.y;p.near=at;
                CutBench(p,footprint,at,rot,at.y,15.6f,.99f);
                CheckBench(footprint,at,rot,at.y,.89f);
                p.root=new GameObject(AuntPreview);
                SceneManager.MoveGameObjectToScene(p.root,road.gameObject.scene);
                p.root.hideFlags=HideFlags.DontSave;
                var home=Object.Instantiate(prefab,at,rot,p.root.transform);
                p.building=home.transform;
                var front=p.building.Find("FrontHinge");
                var gate=p.building.Find("GateHinge");
                Need(front && gate && p.building.GetComponentsInChildren<BoxCollider>(true).Length>30,"Updated Aunt Li prefab lost doors or contacts.");
                front.localRotation=Quaternion.Euler(0,94,0);
                gate.localRotation=Quaternion.Euler(0,96,0);
                BeginCleanup();
                Material pathMat=Asset<Material>("Assets/Models/World/AuntLi/AuntLi_Wash.mat");
                Support(p,p.building,rect(-8.65f,8.65f,.18f,9.52f),pathMat,true);
                // Existing platform west side serves this short test connector.
                // It is not a claim that the planned station square is built.
                const float walkS=-30.66f;
                var start=World(align,walkS,6.62f,align.SampleAt(walkS).Position.y+.55f);
                Need(FindGround(start+.14f*Up,.48f,out var h0) &&
                    h0.collider.name.Contains("Platform",StringComparison.OrdinalIgnoreCase),
                    "No functional west platform link at the review waypoint.");
                float yStart=h0.point.y;
                var ends=new List<Vector3>{
                    World(align,walkS,7.10f,yStart+.0014f),
                    World(align,walkS,9.38f,0),
                    World(align,-30.18f,10.93f,0),
                    World(align,-28.86f,11.73f,0),
                    p.building.TransformPoint(1.412f,0,-.72f),
                    p.building.TransformPoint(1.412f,0,.210f)
                };
                p.route=Access(p,ends,2.02f,pathMat,yStart+.0014f,at.y+.0012f,1.33f,true);
                BlendSite(p,p.building,rect(-8.65f,8.65f,.18f,9.52f),2.02f,true);
                p.route.Insert(0,start);
                p.far=p.building.TransformPoint(1.412f,0,1.315f);
                p.route.Add(p.far);
                Physics.SyncTransforms();
                int outside=TestFourWays(p.route,"NW station path");
                int inside=TestFourWays(Local(p.building,new[]{(1.412f,-.36f),(1.412f,1.316f),(-1.65f,1.316f),(-1.65f,3.696f),(.844f,3.696f),(1.174f,4.39f),(1.174f,5.343f),(1.174f,6.338f),(1.02f,6.946f),(1.02f,7.952f)}),"Aunt Li hall/study");
                inside+=TestFourWays(Local(p.building,new[]{(1.174f,4.39f),(1.174f,4.83f),(.803f,4.83f)}),"Aunt Li accounts");
                inside+=TestFourWays(Local(p.building,new[]{(1.174f,6.338f),(.859f,6.933f),(.034f,6.933f),(.034f,7.311f)}),"Aunt Li reading");
                BlendSharedWalk(road);
                Debug.Log($"[WF PLAN RELOC] AUNT_OK s={s} N={n} y={at.y:F4}, route+interior={outside}+{inside}; no other actor removed.");
            }
            catch { RestoreAunt();throw; }
        }

        static Vector4 rect(float x0,float x1,float z0,float z1)
            => new Vector4(x0,x1,z0,z1);

        static void BlendSite(Site p,Transform house,Vector4 lawn,float width,bool isAunt=false)
        {
            var grass=Asset<Shader>(WufengHomeGroundFit.ShaderPath);
            p.measuredSkin=new[]{p.name+"_LocalizedEarthShoulder",p.name+"_MeasuredAccess"}
                .Select(n=>p.root.transform.Find(n)?.GetComponent<MeshRenderer>()).ToArray();
            Need(p.measuredSkin.All(x=>x && x.GetComponent<MeshCollider>()),"Missing the measured ground below the landscape pass.");
            var scene=p.root.scene;
            var fit=WufengHomeGroundFit.Build(p.root,house,lawn,p.route,width,grass,isAunt,
                q=>Ground(scene,q),p.meshes,p.materials);
            Need(!fit.Root.GetComponentInChildren<Collider>(), "Landscape art unexpectedly introduced collision.");
            Need(fit.MaximumPathDetailHeight<.008f, "Surface detail strays above the surveyed walking grade.");
            p.fittedGround=fit;
            SelectGround(p,true);
            Debug.Log($"[WF HOME GROUND] {p.name} {fit.TriangleCount} visual triangles / two meshes, "+
                $"walk-surface deviation={fit.MaximumPathDetailHeight*1000:F1}mm, no new colliders; "+
                $"roadward visual margin N={fit.LowestNorth:F2} m.");
        }

        static void SelectGround(Site p,bool useFitted)
        {
            if(p?.fittedGround==null)return;
            p.fittedGround.Root.SetActive(useFitted);
            foreach(var skin in p.measuredSkin) if(skin)skin.enabled=!useFitted;
        }
        // Test harness takes same-position comparisons in a single unmodified lighting state.
        internal static void SetGroundFitForReview(bool value)
        {
            SelectGround(repair,value);
            SelectGround(aunt,value);
        }

        static void BlendSharedWalk(WufengVillageRoute road)
        {
            if(walkingStone!=null)return;
            try { walkingStone=WufengMappedGroundFinish.Build(road); }
            catch(Exception ex)
            {
                // Keep the valid mapped homes if an unrelated station/walk renderer has changed identity.
                Debug.LogWarning("[WF ground] Current preview still walks; original station surface retained. "+ex.Message);
            }
        }

        internal static WufengMappedGroundFinish StationWalkLook=>walkingStone;
        internal static void SetGroundDetailForReview(bool value)
        {
            walkingStone?.Set(value);
            repair?.fittedGround?.SetDetail(value);
            aunt?.fittedGround?.SetDetail(value);
        }

        static void ReleaseSharedWalkIfIdle()
        {
            if(repair!=null||aunt!=null)return;
            walkingStone?.Release();
            walkingStone=null;
        }

        // Sample the active local bench when present. These are not world-origin cardinal transforms.
        static float Ground(Scene scene,Vector3 p)
        {
            foreach(var t in Terrain.activeTerrains)
            {
                if(!t||!t.terrainData||t.gameObject.scene!=scene)continue;
                var o=t.transform.position;var s=t.terrainData.size;
                if(p.x<o.x||p.x>o.x+s.x||p.z<o.z||p.z>o.z+s.z)continue;
                return t.SampleHeight(p)+o.y;
            }
            throw new InvalidOperationException("No loaded ground at "+p);
        }

        static Vector3 Survey(Vector4 rect,Vector3 a,Quaternion rot,Transform owned,float clearance,float maxSpan,string title)
        {
            Scene scene=SceneManager.GetActiveScene();
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int nx=Mathf.CeilToInt((rect.y-rect.x)/.193f),nz=Mathf.CeilToInt((rect.w-rect.z)/.193f);
            for(int u=0;u<=nx;u++)
            for(int v=0;v<=nz;v++)
            {
                float y=Ground(scene,a+rot*new Vector3(Mathf.Lerp(rect.x,rect.y,u/(float)nx),0,Mathf.Lerp(rect.z,rect.w,v/(float)nz)));
                lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
            }
            float yAt=hi+.034f;
            Debug.Log($"[WF PLAN RELOC] SITE {title}: raw={lo:F3}…{hi:F3}, {nx+1}×{nz+1}, target={yAt:F3}");
            Need(hi-lo<maxSpan,title+" real ground exceeds reviewed parcel slope ("+(hi-lo).ToString("F3")+" m).");
            var midpoint=a+rot*new Vector3((rect.x+rect.y)*.5f,0,(rect.z+rect.w)*.5f);
            midpoint.y=yAt+clearance*.5f-.031f;
            Vector3 extent=new Vector3((rect.y-rect.x)*.5f+.05f,clearance*.5f+.025f,(rect.w-rect.z)*.5f+.05f);
            var blocks=Physics.OverlapBox(midpoint,extent,rot,~0,QueryTriggerInteraction.Ignore)
                .Where(b=> b && b.gameObject.scene==scene && b is not TerrainCollider &&
                          (!owned || !b.transform.IsChildOf(owned)))
                .Select(b=>b.name).Distinct().ToArray();
            Need(blocks.Length==0,title+" hard obstruction within parcel: "+string.Join(", ",blocks));
            return new Vector3(lo,hi,yAt);
        }


        // Clone only the touched terrain tile in Play, starting from the
        // already graded runtime terrain. Edit 2–3 interior rows of its height grid,
        // never any vertices near rail/yard limits, and restore on preview removal.
        static void CutBench(Site p,Vector4 r,Vector3 at,Quaternion rotation,float floor,float minNorth,float maxCut)
        {
            Scene scene=SceneManager.GetActiveScene();
            var tile=Terrain.activeTerrains.FirstOrDefault(t=>t && t.terrainData && t.gameObject.scene==scene &&
                at.x>=t.transform.position.x && at.x<=t.transform.position.x+t.terrainData.size.x &&
                at.z>=t.transform.position.z && at.z<=t.transform.position.z+t.terrainData.size.z);
            Need(tile,"No terrain tile at proposed lot.");
            var pre=tile.terrainData;var pivot=tile.transform.position;
            var res=pre.heightmapResolution;float grid=pre.size.x/(res-1);
            var corners=new[]{new Vector3(r.x,0,r.z),new Vector3(r.y,0,r.z),new Vector3(r.y,0,r.w),new Vector3(r.x,0,r.w)}
                .Select(v=>at+rotation*v).ToArray();
            float expand=grid*1.03f;
            int ix0=Mathf.Max(0,Mathf.FloorToInt((corners.Min(c=>c.x)-expand-pivot.x)/grid));
            int iz0=Mathf.Max(0,Mathf.FloorToInt((corners.Min(c=>c.z)-expand-pivot.z)/grid));
            int ix1=Mathf.Min(res-1,Mathf.CeilToInt((corners.Max(c=>c.x)+expand-pivot.x)/grid));
            int iz1=Mathf.Min(res-1,Mathf.CeilToInt((corners.Max(c=>c.z)+expand-pivot.z)/grid));
            float limit=floor-.028f;
            var patch=pre.GetHeights(ix0,iz0,ix1-ix0+1,iz1-iz0+1);
            var inv=Quaternion.Inverse(rotation);
            int changed=0;float deepest=0f;
            for(int iz=0;iz<=iz1-iz0;iz++)
            for(int ix=0;ix<=ix1-ix0;ix++)
            {
                var world=pivot+new Vector3((ix+ix0)*grid,0,(iz+iz0)*grid);
                // Current Wufeng corridor geographic North has already been
                // checked as +X. No edits under the old crossing cottages,
                // tracks, station slab or any other previous preview.
                if(world.x<minNorth)continue;
                float s=8.6f-world.z;
                if(p.name=="H01" && (s<197.0f||s>217.5f))continue;
                if(p.name=="Xiulan" && (s<-40.0f||s>-18.2f))continue;
                var q=inv*(world-at);
                float edge=Mathf.Max(Mathf.Max(r.x-q.x,q.x-r.y),Mathf.Max(r.z-q.z,q.z-r.w));
                if(edge>expand)continue;
                float y=patch[iz,ix]*pre.size.y+pivot.y;
                if(y<=limit)continue;
                float fade=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(grid*.6f,expand,edge));
                float dy=Mathf.Min(maxCut,y-limit)*fade;
                if(dy<.001f)continue;
                patch[iz,ix]=(y-dy-pivot.y)/pre.size.y;
                changed++;deepest=Mathf.Max(deepest,dy);
            }
            Need(changed>0 && changed<=23,p.name+" bench would modify an unreviewed area ("+changed+" height vertices).");
            p.terrain=tile;p.original=pre;p.localBench=Object.Instantiate(pre);
            p.localBench.name=pre.name+" (WF local home preview only)";
            p.localBench.hideFlags=HideFlags.DontSave;
            p.localBench.SetHeights(ix0,iz0,patch);
            tile.terrainData=p.localBench;
            if(tile.TryGetComponent<TerrainCollider>(out var tc))tc.terrainData=p.localBench;
            tile.Flush();
            Physics.SyncTransforms();
            Debug.Log($"[WF PLAN RELOC] BENCH {p.name} {changed} height vertices, deepest={deepest:F3}m, original preserved.");
        }

        static void CheckBench(Vector4 r,Vector3 at,Quaternion q,float floor,float maxSupport)
        {
            var scene=SceneManager.GetActiveScene(); float min=float.MaxValue,max=float.MinValue;
            for(int x=0;x<=37;x++)
            for(int z=0;z<=26;z++)
            {
                float y=Ground(scene,at+q*new Vector3(Mathf.Lerp(r.x,r.y,x/37f),0,Mathf.Lerp(r.z,r.w,z/26f)));
                max=Mathf.Max(max,y);min=Mathf.Min(min,y);
            }
            Debug.Log($"[WF PLAN RELOC] GRADE after local cut {min:F3}..{max:F3}; floor={floor:F3}");
            Need(max<floor-.006f && floor-min<maxSupport,
                "Actual yard needs a wider terrain rework; stop instead of lifting it "+(floor-min).ToString("F3"));
        }

        sealed class GroundMesh
        {
            internal readonly List<Vector3> v=new List<Vector3>();
            internal readonly List<Vector2> uv=new List<Vector2>(),uv1=new List<Vector2>();
            internal readonly List<int> ix=new List<int>();
            internal readonly List<Color32> color=new List<Color32>();
            internal void Vertex(Vector3 p,Transform reference,bool fabric)
            {
                v.Add(p);
                var l=reference?reference.InverseTransformPoint(p):p;
                uv.Add(fabric?new Vector2(10,0):new Vector2(p.z*.54f,p.x*.54f));
                uv1.Add(new Vector2(l.x,l.z));
                color.Add(new Color32(172,145,117,248));
            }
            internal void T(int a,int b,int c)
            {
                if(Vector3.Cross(v[b]-v[a],v[c]-v[a]).y<0)ix.AddRange(new[]{a,c,b});
                else ix.AddRange(new[]{a,b,c});
            }
            internal void Join(int i,int count)
            {
                for(int j=0;j<count-1;j++)
                {
                    int a=count*(i-1)+j;
                    T(a,a+1,a+count+1);T(a,a+count+1,a+count);
                }
            }
            internal void Attach(Site site,string label,Material mat,bool solid)
            {
                Need(v.Count>0 && ix.Count>0,"Empty grade mesh.");
                var mesh=new Mesh{name=label,hideFlags=HideFlags.DontSave};
                site.meshes.Add(mesh);
                mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,uv1);mesh.SetColors(color);
                mesh.SetTriangles(ix,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
                var obj=new GameObject(label);obj.transform.SetParent(site.root.transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
                if(solid)obj.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
        }

        // Only a retaining skirt under the established foundation, not a
        // blanket level board across the town. Locally sink its sloped toe.
        static void Support(Site p,Transform parcel,Vector4 r,Material earth,bool auntMat=false)
        {
            var mesh=new GroundMesh();
            Vector3 At(float x,float z)=>parcel.TransformPoint(x,0,z);
            var rim=new[]{At(r.x,r.z),At(r.y,r.z),At(r.y,r.w),At(r.x,r.w)};
            var ctr=At((r.y+r.x)*.5f,(r.w+r.z)*.5f);
            // Shared corner rays so that there is no exposed wedge or floating patch.
            var corners=rim.Select(pt=>Horizontal(pt-ctr)).ToArray();
            int row=0;
            const int width=6;
            for(int edge=0;edge<4;edge++)
            {
                int next=(edge+1)%4;
                float len=Vector3.Distance(rim[edge],rim[next]);
                int n=Mathf.CeilToInt(len/.275f);
                var outward=Horizontal(Vector3.Cross(rim[next]-rim[edge],Up));
                if(Vector3.Dot(outward,(rim[next]+rim[edge])*.5f-ctr)<0)outward=-outward;
                for(int i=0;i<=n;i++)
                {
                    if(i==0 && edge>0)continue;
                    float t=i/(float)n;
                    var q=Vector3.Lerp(rim[edge],rim[next],t);
                    var dir=i==0?corners[edge]:i==n?corners[next]:outward;
                    float drop=parcel.position.y-Ground(parcel.gameObject.scene,q);
                    float reach=Mathf.Clamp(.36f+drop*.55f,.43f,1.16f);
                    for(int j=0;j<width;j++)
                    {
                        float f=j/(float)(width-1);
                        var pt=q+dir*(f*reach-.012f);
                        float y=Ground(parcel.gameObject.scene,pt)-.024f;
                        // Hugs under the existing foundation. Nothing can rise
                        // over the yard walking surface inside its true rim.
                        float top=parcel.position.y-.017f;
                        pt.y=Mathf.Lerp(top,Mathf.Min(y,top),Mathf.SmoothStep(0,1,f));
                        mesh.Vertex(pt,parcel,auntMat);
                    }
                    if(row>0)mesh.Join(row,width);
                    row++;
                }
            }
            mesh.Attach(p,p.name+"_LocalizedEarthShoulder",earth,true);
        }

        static List<Vector3> Access(Site p,List<Vector3> knots,float width,Material earth,float headY,float endY,float maxFill,bool auntMat=false)
        {
            float length=0;
            for(int i=1;i<knots.Count;i++)length+=Vector3.Distance(new Vector3(knots[i-1].x,0,knots[i-1].z),
                                                     new Vector3(knots[i].x,0,knots[i].z));
            Need(length>2&&length<29,"New access strip exceeds the local placement scope.");
            float grade=(endY-headY)/length;
            var centers=new List<Vector3>();
            var traveled=0f;
            for(int i=1;i<knots.Count;i++)
            {
                var a=knots[i-1];var b=knots[i];
                a.y=b.y=0f;
                float d=Vector3.Distance(a,b);
                int count=Mathf.CeilToInt(d/.173f);
                for(int j=i==1?0:1;j<=count;j++)
                {
                    float u=j/(float)count;
                    var at=Vector3.Lerp(a,b,u);
                    at.y=headY+grade*(traveled+u*d);centers.Add(at);
                }
                traveled+=d;
            }
            // Form the lowest smooth, walkable grade above the actual
            // path-width terrain. Max-of-neighbor grades leaves no curb jump.
            // Fix the two terminal heights at the existing floor/sill.
            var heights=new float[centers.Count];
            for(int i=0;i<centers.Count;i++)
            {
                var at=centers[i];
                var a=centers[Math.Max(0,i-1)];var b=centers[Math.Min(centers.Count-1,i+1)];
                var right=Vector3.Cross(Up,Horizontal(b-a));
                float z=at.y;
                foreach(float t in new[]{-.5f,-.27f,0f,.27f,.5f})
                    z=Mathf.Max(z,Ground(p.root.scene,at+width*t*right)+.009f);
                heights[i]=z;
            }
            heights[0]=headY;heights[heights.Length-1]=endY;
            float riseLimit=.055f;
            for(int i=1;i<centers.Count;i++)
                heights[i]=Mathf.Max(heights[i],heights[i-1]-riseLimit*Vector3.Distance(centers[i],centers[i-1]));
            for(int i=centers.Count-2;i>=0;i--)
                heights[i]=Mathf.Max(heights[i],heights[i+1]-riseLimit*Vector3.Distance(centers[i],centers[i+1]));
            Need(heights[0]-headY<.008f&&heights[heights.Length-1]-endY<.008f,
                p.name+" existing land blocks the fixed terminal grade ("+(heights[0]-headY).ToString("F3")+"/"+(heights[heights.Length-1]-endY).ToString("F3")+").");
            heights[0]=headY;heights[heights.Length-1]=endY;
            float steepest=0f;
            for(int i=0;i<centers.Count;i++)
            {
                var at=centers[i];at.y=heights[i];centers[i]=at;
                if(i>0){var d=centers[i]-centers[i-1];steepest=Mathf.Max(steepest,Mathf.Abs(d.y)/new Vector2(d.x,d.z).magnitude);}
            }
            Need(steepest<.066f,p.name+" path too steep: "+steepest.ToString("F3"));
            var me=new GroundMesh();
            const int num=5;
            float below=0f,above=0f;
            for(int i=0;i<centers.Count;i++)
            {
                var a=centers[Math.Max(0,i-1)];var b=centers[Math.Min(centers.Count-1,i+1)];
                var right=Vector3.Cross(Up,Horizontal(b-a));
                var at=centers[i];
                // No two flat, z-fighting slabs; sides fall into landed earth.
                float half=width*.5f;
                for(int j=0;j<num;j++)
                {
                    float w=j==0? -half-.57f : j==num-1?half+.57f : (j-2)*half;
                    var q=at+right*w;
                    float native=Ground(p.root.scene,q);
                    if(j==0||j==num-1)q.y=Mathf.Min(native-.014f,at.y-.014f);
                    else
                    {
                        below=Mathf.Max(below,native-at.y);
                        above=Mathf.Max(above,at.y-native);
                    }
                    me.Vertex(q,p.building,auntMat);
                }
                if(i>0)me.Join(i,num);
            }
            Need(below<.042f && above<maxFill,
                p.name+" ungrounded access; native above="+below.ToString("F3")+", fill="+above.ToString("F3"));
            Debug.Log($"[WF PLAN RELOC] ACCESS {p.name} length={length:F2}m mean grade={grade*100:F2}% peak={steepest*100:F2}% fill={above:F3}m");
            me.Attach(p,p.name+"_MeasuredAccess",earth,true);
            return centers;
        }

        static bool FindGround(Vector3 p,float down,out RaycastHit hit)
            =>Physics.Raycast(p,Down,out hit,down,~0,QueryTriggerInteraction.Ignore);

        static List<Vector3> Local(Transform t,(float x,float z)[] points)
            =>points.Select(p=>t.TransformPoint(p.x,0,p.z)).ToList();

        static int TestFourWays(List<Vector3> path,string name)
        {
            int total=0;
            foreach(bool small in new[]{false,true})
            foreach(bool reverse in new[]{false,true})
            {
                var pts=new List<Vector3>(path);
                if(reverse)pts.Reverse();
                total+=Walk(pts,small,name+" mouse="+small+" reverse="+reverse);
            }
            return total;
        }

        static int Walk(List<Vector3> pts,bool small,string name)
        {
            var scale=small?CorridorMouseAvatar.TraversalScale:1f;
            var feet=pts[0];
            Need(FindGround(feet+Up*.26f,.72f,out var start),name+" start missing floor "+feet);
            feet.y=start.point.y;
            Need(CorridorBodyClearance.CanStand(feet,scale),name+" started blocked "+feet);
            int checks=0;
            for(int i=1;i<pts.Count;i++)
            {
                var a=pts[i-1];var b=pts[i];
                int n=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.028f));
                for(int j=1;j<=n;j++)
                {
                    var expected=Vector3.Lerp(a,b,j/(float)n);
                    var delta=expected-feet;delta.y=0f;
                    var walked=small?CorridorBodyClearance.MoveSmall(feet,delta,scale):
                        CorridorBodyClearance.Move(feet,delta,false,false,out _);
                    if((walked-delta).sqrMagnitude>=.00000031f)
                    {
                        float radius=CorridorBodyClearance.StandingRadius*scale;
                        var low=feet+Up*(.13f*scale+radius);var high=feet+Up*(1.68f*scale-radius);
                        var blocked=Physics.CapsuleCastAll(low,high,radius,delta.normalized,delta.magnitude+.012f,
                              ~0,QueryTriggerInteraction.Ignore).Select(x=>x.collider.name+" "+x.collider.bounds);
                        var around=Physics.OverlapCapsule(low+delta,high+delta,radius,~0,QueryTriggerInteraction.Ignore)
                             .Select(x=>x.name+" "+x.bounds);
                        throw new InvalidOperationException(name+" collision at "+feet.ToString("F3")
                             +" swept="+string.Join("|",blocked)+" nearby="+string.Join("|",around)
                             +" dv="+delta.ToString("F3")+" got="+walked.ToString("F3"));
                    }
                    feet+=walked;
                    Need(FindGround(feet+Up*.22f,.57f,out var hit),name+" missing ground "+feet.ToString("F3"));
                    float step=hit.point.y-feet.y;
                    Need(Mathf.Abs(step)<=.1301f*scale+.0004f,
                        name+" step "+step.ToString("F3")+" at "+feet.ToString("F3")+" "+hit.collider.name);
                    feet.y=hit.point.y;
                    Need(CorridorBodyClearance.CanStand(feet,scale),name+" clearance "+feet.ToString("F3"));
                    checks++;
                }
            }
            return checks;
        }

        internal static Transform NewRepairLot => repair?.oldLot;
        internal static Transform NewAuntHouse => aunt?.building;

        [MenuItem(Menu+"4 Restore legacy previews")]
        public static void Restore()
        {
            RestoreAunt();RestoreRepair();
            EditorApplication.playModeStateChanged-=OnPlay;
            AssemblyReloadEvents.beforeAssemblyReload-=Restore;
            Physics.SyncTransforms();
        }
        static void OnPlay(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.ExitingPlayMode)Restore();
        }
        static void RestoreRepair()
        {
            if(repair==null)return;
            var p=repair;repair=null;
            if(p.oldLot)
            {
                p.oldLot.SetPositionAndRotation(p.oldPos,p.oldRot);
                if(p.oldTie)p.oldTie.gameObject.SetActive(p.oldTieEnabled);
            }
            Release(p);
            ReleaseSharedWalkIfIdle();
        }
        static void RestoreAunt()
        {
            if(aunt==null)return;
            var r=aunt;aunt=null;
            Release(r);
            ReleaseSharedWalkIfIdle();
        }
        static void Release(Site p)
        {
            if(p.localBench && p.terrain && p.terrain.terrainData==p.localBench)
            {
                p.terrain.terrainData=p.original;
                if(p.terrain.TryGetComponent<TerrainCollider>(out var tc))tc.terrainData=p.original;
            }
            if(p.localBench){if(Application.isPlaying)Object.Destroy(p.localBench);else Object.DestroyImmediate(p.localBench);}
            if(p.root){p.root.SetActive(false);if(Application.isPlaying)Object.Destroy(p.root);else Object.DestroyImmediate(p.root);}
            foreach(var m in p.meshes)
                if(m){if(Application.isPlaying)Object.Destroy(m);else Object.DestroyImmediate(m);}
            foreach(var m in p.materials)
                if(m){if(Application.isPlaying)Object.Destroy(m);else Object.DestroyImmediate(m);}
        }
    }
}
#endif

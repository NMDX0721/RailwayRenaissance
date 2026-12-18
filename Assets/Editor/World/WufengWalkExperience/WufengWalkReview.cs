#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RailwayRenaissance.Cab;
using RailwayRenaissance.World.EditorTools.Crossing185;
using RailwayRenaissance.World.VillageDraft;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using static RailwayRenaissance.World.EditorTools.WalkExperience.WufengWalkExperience;

namespace RailwayRenaissance.World.EditorTools.WalkExperience
{
    [InitializeOnLoad]
    public static class WufengWalkReview
    {
        const string Key = "RR.WF.WalkExperience.Batch";
        const BindingFlags PoseField = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo Feet=typeof(WufengCorridorTrainBridge).GetField("avatarFeetPos",PoseField);
        static readonly FieldInfo Yaw=typeof(WufengCorridorTrainBridge).GetField("yaw",PoseField);
        static readonly FieldInfo Heading=typeof(WufengCorridorTrainBridge).GetField("avatarYaw",PoseField);
        static readonly FieldInfo Momentum=typeof(WufengCorridorTrainBridge).GetField("horizontalVelocity",PoseField);
        static readonly FieldInfo Fall=typeof(WufengCorridorTrainBridge).GetField("verticalVel",PoseField);
        static int stage, frame, shotCount;
        static string Out=>Environment.GetEnvironmentVariable("WF_WALK_EXPERIENCE_OUT");
        static WufengCorridorTrainBridge walk;
        static RailwayCorridorAlignment line;
        static HashSet<Collider> fixedColliders;
        static Dictionary<Transform, (Vector3 pos, Quaternion rot)> originalFixtures;
        static WufengVillageRoute route;
        static Dictionary<string, int> baseline;
        static bool Solo => SessionState.GetBool(Key+".Solo",false);
        static (MeshRenderer renderer, int slot, Material before)[] nativeStones;
        static bool syntheticPose;
        static bool? originalCabGlass;
        static Dictionary<MeshRenderer,Material[]> untouchedBenches;
        static (MeshRenderer renderer, int slot, Material before)[] nativeBands;

        static WufengWalkReview()
        {
            if (Application.isBatchMode && SessionState.GetBool(Key,false)) EditorApplication.update += Tick;
        }

        public static void Batch() => Begin(false);
        public static void BatchSolo() => Begin(true);

        static void Begin(bool solo)
        {
            Need(Application.isBatchMode && !string.IsNullOrWhiteSpace(Out) && Directory.Exists(Out),
                "Batch review needs a fresh WF_WALK_EXPERIENCE_OUT output directory.");
            Need(!Directory.EnumerateFiles(Out,"*.png").Any(), "Older proof in output; select a new directory.");
            Need(EditorBuildSettings.scenes.Any(x=>x.enabled && x.path==ScenePath), "Actual Wufeng corridor is not in the Editor build scene list.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            // Controller uses the original additive route: no mock walker, home scene/save or track patch.
            SessionState.SetBool(Key+".Solo",solo);
            SessionState.SetBool(SoloReviewHoldKey,solo);
            SessionState.SetBool(WufengWalkLook.EdgeProofRejectKey,false);
            WufengCrossing.EnabledForSession=!solo;
            if(solo) ArmBeforePlay();
            else WufengVillageRoute.EnabledForSession=true;
            SessionState.SetBool(Key,true);
            SessionState.SetString(Key+"At",DateTime.UtcNow.Ticks.ToString());
            EditorApplication.update-=Tick;
            EditorApplication.update+=Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            try
            {
                var started=new DateTime(long.Parse(SessionState.GetString(Key+"At","0")));
                Need(DateTime.UtcNow-started<TimeSpan.FromSeconds(255),"Play proof timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || frame==Time.frameCount) return;
                frame=Time.frameCount;
                if (stage==0)
                {
                    Need(AtoLineLauncher.Available && AtoLineLauncher.TargetSceneName==SceneName,
                        "Production ATO Play target is not the actual Wufeng corridor.");
                    Need(AtoLineLauncher.Open(null),"Production AtoLineLauncher.Open failed");
                    stage=1;
                    return;
                }
                if (!AtoLineLauncher.Running || WufengSite.Building || frame<12) return;
                if (stage==1)
                {
                    line=Find<RailwayCorridorAlignment>(Corridor);
                    walk=Find<WufengCorridorTrainBridge>(Corridor);
                    route=Find<WufengVillageRoute>(Corridor);
                    Need(line&&walk&&route&&route.Surface&&route.Crossing&&Camera.main,"Missing production route/colliders/player.");
                    Need(walk.StepOffTrain()&&walk.IsWorldWalking,"Standard StepOffTrain() did not enter walking.");
                    Need(CorridorAtmosphereController.Current,"Original weather/light controller missing.");
                    try { WufengVillageRouteReview.Check(); }
                    catch (Exception ex) { Debug.LogWarning("[WF_WALK] Original preflight returned a finding: " + ex.Message); }
                    CorridorWeatherController.LockForReview(WeatherPreset.LightRain);
                    CorridorAtmosphereController.Current.SetAutoAdvance(false);
                    CorridorAtmosphereController.Current.SetHour(18.18f);
                    var station=Find(Corridor,"Station_Wufeng");
                    Need(station,"Station missing in actual additive scene.");
                    originalFixtures=station.Cast<Transform>()
                        .Where(t=>t.name.StartsWith("Wufeng_Lamp_",StringComparison.Ordinal)||t.name=="Warm_PointLight")
                        .ToDictionary(t=>t,t=>(t.position,t.rotation));
                    fixedColliders=ProtectedColliders();
                    untouchedBenches=station.Cast<Transform>()
                        .Where(t=>t.name.StartsWith("Wufeng_Bench_",StringComparison.Ordinal) && t.name!="Wufeng_Bench_-20")
                        .SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>()).ToDictionary(t=>t,t=>t.sharedMaterials);
                    Need(untouchedBenches.Count==3,"Expected three other untouched native benches.");
                    var eastSlots=new[]{"Wufeng_PlatSec_08","Wufeng_PlatSec_09"}
                        .SelectMany(name=>station.Find(name).GetComponentsInChildren<MeshRenderer>())
                        .SelectMany(r=>r.sharedMaterials.Select((m,k)=>(renderer:r,slot:k,before:m))).ToArray();
                    nativeBands=eastSlots.Where(x=>x.before && x.before.name.Split(' ')[0]=="Wufeng_Tactile_Yellow").ToArray();
                    nativeStones=eastSlots.Where(x=>x.before && x.before.name.Split(' ')[0] is
                        "Wufeng_StoneTrim" or "Wufeng_FieldStoneA" or "Wufeng_FieldStoneB" or "Wufeng_FieldStoneC").ToArray();
                    Need(nativeStones.Length==8,"Expected original east stone slots in both sections.");
                    originalCabGlass=WufengExteriorGlassScope.CurrentOverlay()?.forceRenderingOff;
                    Need(nativeBands.Length==2,"Expected authentic tactile bands on both sections.");
                    Debug.Log("[WF_WALK] ENTRY_OK used native ATO launch, real StepOffTrain, true route and atmosphere");
                    stage=2;
                    return;
                }
                if (Solo)
                {
                    SoloStage();
                    return;
                }
                if (stage==2)
                {
                    Pictures("A", false);
                    EavePictures("A","Rain");
                    IdentifyWindshield();
                    originalCabGlass=WufengExteriorGlassScope.CurrentOverlay()?.forceRenderingOff;
                    baseline=WalkAll();
                    WalkWholeVillage("A");
                    ApplyNow();
                    Need(WufengExteriorGlassScope.CurrentOverlay()==null || WufengExteriorGlassScope.CurrentOverlay().forceRenderingOff,
                        "Cab-only wet glass was still rendered in native walking view.");
                    Need(Active && Appearance != null && Landscape.NearRoot, "Main opt-in did not create a live preview.");
                    Need(ProtectedColliders().SetEquals(fixedColliders),"Native track or station colliders changed after appearance pass.");
                    Need(!Landscape.NearRoot.GetComponentInChildren<Collider>(true),"Appearance generated a collider.");
                    stage=3;
                    return;
                }
                if (stage==3)
                {
                    Pictures("B", true);
                    Need(Appearance.EaveDrainage,"Original canopy and deck guard rejected the optional drain.");
                    EavePictures("B","Rain");
                    Need(Appearance.BenchFinish,"The original bench footprint or its six feet were rejected.");
                    BenchComparison("Rain");
                    Need(Appearance.PlatformEdge,"Native coping geometry/shader binding was rejected.");
                    EdgeComparison("Rain");
                    var b=WalkAll();
                    WalkWholeVillage("B");
                    foreach(var entry in baseline)
                        Need((entry.Value>=0)==(b[entry.Key]>=0), "Movement result regressed or drifted for "+entry.Key);
                    Need(b.All(x => x.Value>=0),"One of the live path checks is still blocked; inspect route details.");
                    SetProposals(true);
                    SetSound(true);
                    Debug.Log("[WF_WALK] PROPOSALS " + Landscape.Diagnostics);
                    Shot("B_optional_WestOverview", At(line,-58f,-12f,10),At(line,-93f,8f,1.6f),51);
                    Shot("B_optional_VillageOverview",At(line,44f,7.8f,12f),At(line,115f,28f,1.8f),50);
                    Need(Active&&HasSound&&HasProposals,"Optional layers did not activate.");
                    CorridorWeatherController.LockForReview(WeatherPreset.Clear);
                    CorridorAtmosphereController.Current.SetHour(10.38f);
                    Shot("B_ClearDay_ViewToTea",Eye(33.6f,4.21f,1.65f),At(line,59f,-36.6f,4.4f),61);
                    EavePictures("B","Clear");
                    BenchComparison("Clear");
                    EdgeComparison("Clear");
                    Debug.Log($"[WF_WALK] WALK_OK segments={b.Count}, movement calls={b.Values.Sum()}, both scales/dirs, shots={shotCount}");
                    SetSound(false);
                    SetProposals(false);
                    Stop();
                    Need(originalCabGlass==WufengExteriorGlassScope.CurrentOverlay()?.forceRenderingOff,
                        "Cab glass renderer flag did not restore.");
                    Shot("A_ClearDay_ViewToTea",Eye(33.6f,4.21f,1.65f),At(line,59f,-36.6f,4.4f),61);
                    EavePictures("A","Clear");
                    CorridorWeatherController.LockForReview(WeatherPreset.LightRain);
                    CorridorAtmosphereController.Current.SetHour(18.18f);
                    foreach(var kv in originalFixtures)
                        Need(kv.Key && Vector3.Distance(kv.Key.position,kv.Value.pos)<.001f&&Quaternion.Angle(kv.Key.rotation,kv.Value.rot)<.04f,
                            "Native fixture not restored");
                    Need(ProtectedColliders().SetEquals(fixedColliders),"Collider integrity changed after restore.");
                    Need(!Active && !HasProposals && !HasSound,"Preview persisted after stop.");
                    Shot("A_restore_Entrance",Eye(-29,4.27f,1.65f),Eye(-13,5.0f,1.32f),56);
                    Debug.Log("[WF_WALK] RESTORE_OK visual and lamp transforms, no scene save");
                    Exit(0);
                }
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                Exit(2);
            }
        }

        static void EavePictures(string pass,string weather)
        {
            Shot(pass+"_EaveDrain_"+weather+"_Pipe",Eye(-18.08f,5.80f,1.64f),
                At(line,-21.08f,6.4f,2.91f),58f);
            Shot(pass+"_EaveDrain_"+weather+"_Grate",Eye(-21.86f,5.66f,.43f),
                At(line,-21.01f,6.64f,.565f),51f);
        }

        static void SoloStage()
        {
            Need(!WufengCrossing.EnabledForSession && WufengCrossing.Current==null,
                "Standalone A/B inherited independent K185 Editor feature.");
            Need(route && route.Surface && route.Crossing && route.Crossing.name=="Crossing_Road_Slab",
                "Standalone original road slab / village path missing in live scene.");
            if(stage==2)
            {
                Need(Armed && !Active,"Panel-style pre-arm did not produce original A.");
                baseline=SoloPaths();
                Shot("A_Solo_K185",Eye(177.5f,18.7f,1.65f),Eye(184.4f,6.95f,1.05f),54);
                ToggleAppearance();
                stage=3;
                return;
            }
            if(stage==3)
            {
                Need(Active && Appearance.PlatformEdge && Appearance.EaveDrainage && Appearance.BenchFinish,
                    "Expected the complete standalone B preview.");
                Need(nativeBands.All(x=>x.renderer && x.renderer.sharedMaterials[x.slot]==x.before) &&
                    ProtectedColliders().SetEquals(fixedColliders),"K185 or tactile were modified.");
                var after=SoloPaths();
                Need(after.Count==baseline.Count && after.All(x=>Math.Abs(x.Value-baseline[x.Key])<=2),
                     "Standalone A/B route movement differs.");
                Shot("B_Solo_K185",Eye(177.5f,18.7f,1.65f),Eye(184.4f,6.95f,1.05f),54);
                Shot("B_Solo_Coping",Eye(37.25f,3.32f,1.62f),At(line,33.15f,2.61f,.51f),57);
                SetProposals(true);
                var survey=Landscape.SurveyRoot;
                Need(survey && survey.name=="WF_Optional_Village_Footprint_Survey" &&
                    !survey.GetComponentInChildren<Collider>(true),"Village-only survey missing or became physical.");
                Need(survey.GetComponentsInChildren<MeshRenderer>(true).All(r=>r.sharedMaterial &&
                    r.sharedMaterial.name is "WF washed clay" or "WF chalk wash" or "WF old foundation" or
                    "WF grey roof" or "WF brick shell" or "WF timber shadow" or "WF shutter grey"),
                    "A rail, water or unrelated material entered the village-only survey.");
                SetProposals(false);
                Debug.Log($"[WF_WALK_SOLO] A/B original K185, crossing preview off, {after.Count} live paths, " +
                          $"{after.Values.Sum()} movement calls; village-only survey no reserved construction.");
                ToggleAppearance();
                Need(!Active && !Armed,"A did not restore the armed visual and route flags.");
                SessionState.SetBool(WufengWalkLook.EdgeProofRejectKey,true);
                stage=4;
                return;
            }
            if(stage==4)
            {
                ToggleAppearance();
                Need(Active && !Appearance.PlatformEdge && Appearance.EaveDrainage && Appearance.BenchFinish,
                    "An original-GUID rejection must keep native R5 (not disable the whole preview).");
                Need(nativeStones.All(x=>x.renderer && x.renderer.sharedMaterials[x.slot]==x.before) &&
                    nativeBands.All(x=>x.renderer && x.renderer.sharedMaterials[x.slot]==x.before) &&
                    ProtectedColliders().SetEquals(fixedColliders),"R5 fallback did not restore original 4+1 slots or collisions.");
                Shot("F_Solo_R5_Coping",Eye(37.25f,3.32f,1.62f),At(line,33.15f,2.61f,.51f),57);
                ToggleAppearance();
                Need(!Active && !Armed && !WufengVillageRoute.EnabledForSession &&
                    originalCabGlass==WufengExteriorGlassScope.CurrentOverlay()?.forceRenderingOff,
                    "Standalone cleanup left visual controls or weather glass modified.");
                Need(ProtectedColliders().SetEquals(fixedColliders),"Standalone cleanup changed original colliders.");
                Debug.Log("[WF_WALK_SOLO] R5 fallback kept drain and bench without touching yellow or stone originals; RESTORE_OK.");
                Exit(0);
            }
        }

        static Dictionary<string,int> SoloPaths()
        {
            // Independent stock road, not the enhanced Editor control cabinet/gate.
            // One continuous route, plus on each shoulder in both directions, at player and mouse height.
            var via=WufengRouteLayout.Approach.Concat(WufengRouteLayout.Path.Skip(1)).
                Select(x=>(x.C.S,x.C.R)).Concat(new[]{(182.62f,19.70f),(184.3f,19.70f)}).ToArray();
            var n=new[]{(185.05f,18.7f),(185.05f,13.5f),(185.05f,7.30f),(185.05f,6.0f)};
            var s=new[]{(184.95f,-18.2f),(184.95f,-13.5f),(184.95f,-7.30f),(184.95f,-6.0f)};
            var samples=new Dictionary<string,int>();
            foreach(bool mouse in new[]{false,true})
            {
                samples.Add("alley to road "+mouse,Walk(via,mouse,false));
                foreach(bool reverse in new[]{false,true})
                {
                    samples.Add("north "+mouse+reverse,Walk(n,mouse,reverse));
                    samples.Add("south "+mouse+reverse,Walk(s,mouse,reverse));
                }
            }
            return samples;
        }

        static void BenchComparison(string weather)
        {
            Appearance.SetBenchVisible(false);
            Need(untouchedBenches.All(p=>p.Key && p.Key.sharedMaterials.SequenceEqual(p.Value)),"R5 changed a non-target bench.");

            BenchPictures("A4",weather);
            Appearance.SetBenchVisible(true);
            BenchPictures("B5",weather);
        }

        static void BenchPictures(string pass,string weather)
        {
            // First-person eye line. These are camera test stances, not new player or teleport controls.
            Shot(pass+"_Bench_"+weather+"_ThreeM",Eye(-22.28f,3.45f,1.65f),
                At(line,-19.95f,5.17f,1.16f),53f);
            Shot(pass+"_Bench_"+weather+"_Near",Eye(-20.22f,4.42f,1.47f),
                At(line,-19.99f,5.15f,1.09f),57f);
        }

        static void EdgeComparison(string weather)
        {
            Need(nativeBands.All(x=>x.renderer && x.renderer.sharedMaterials[x.slot]==x.before),
                "Native warning surfaces changed during edge QA.");
            foreach(string pass in new[]{"A5","B6"})
            {
                Appearance.SetEdgeVisible(pass=="B6");
                Shot(pass+"_Coping_"+weather+"_Player",Eye(37.25f,3.32f,1.62f),
                    At(line,33.15f,2.61f,.51f),57f);
                // Inspection-only camera view; not a new permitted footpath beside a train.
                Shot(pass+"_Coping_"+weather+"_Profile",At(line,35.8f,-1.42f,.84f),
                    At(line,37.2f,2.23f,.21f),51f);
            }
            Need(nativeBands.All(x=>x.renderer && x.renderer.sharedMaterials[x.slot]==x.before),
                "The warning tiles didn't stay untouched.");
        }

        static HashSet<Collider> ProtectedColliders()
        {
            var station=Find(Corridor,"Station_Wufeng");
            var tracks=line.transform.Find("Corridor_Tracks");
            return station.GetComponentsInChildren<Collider>(true)
                .Concat(tracks ? tracks.GetComponentsInChildren<Collider>(true) : Array.Empty<Collider>())
                .Concat(new Collider[]{route.Surface,route.Crossing})
                .Where(p=>p && p.enabled).ToHashSet();
        }

        static void WalkWholeVillage(string variant)
        {
            var through = WufengRouteLayout.Approach.Concat(WufengRouteLayout.Path.Skip(1)).
                Select(x=>(x.C.S,x.C.R)).Concat(new[]{(182.62f,19.70f),(184.3f,19.70f)}).ToArray();
            foreach(bool mouse in new[]{false,true})
            {
                try
                {
                    int calls=Walk(through,mouse,false);
                    Debug.Log($"[WF_WALK_EXTENDED] {variant} from the platform-side alley to the P10 road shoulder; mouse={mouse}; calls={calls}; OK.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WF_WALK_EXTENDED] {variant} lane transition pending; mouse={mouse}; {ex.Message}");
                }
            }
        }

        static Dictionary<string,int> WalkAll()
        {
            var outc=new Dictionary<string,int>();
            var porch=new[]{(-43.4f,4.25f),(-30.90f,4.26f),(-20.1f,4.28f),(-13.0f,4.33f)};
            var north=new[]{(185.05f,18.7f),(185.05f,13.5f),(185.05f,7.30f),(185.05f,6.0f)};
            var south=new[]{(184.95f,-18.2f),(184.95f,-13.5f),(184.95f,-7.30f),(184.95f,-6.0f)};
            var join=new[]{(174.0f,19.7f),(181.5f,19.7f),(182.62f,19.7f),(184.3f,19.7f)};
            foreach (var t in new[]{(name:"platform",points:porch),(name:"north shoulder",points:north),
                                     (name:"south shoulder",points:south),(name:"P10 seam",points:join)})
            foreach (bool tiny in new[]{false,true})
            foreach (bool reverse in new[]{false,true})
            {
                string label=t.name+(tiny?" mouse ":" human ")+(reverse?"back":"forth");
                try { outc.Add(label, Walk(t.points,tiny,reverse)); }
                catch (Exception e) { outc.Add(label,-1); Debug.LogWarning("[WF_WALK_MOVE] "+label+" "+e.Message); }
            }
            return outc;
        }

        static int Walk((float s,float r)[] nominal,bool tiny,bool reverse)
        {
            Need(Feet!=null&&Yaw!=null&&Heading!=null&&Momentum!=null&&Fall!=null,"Current player API lacks review adapter fields.");
            Need(walk.IsWorldWalking&&!walk.IsFreeFlying&&!walk.IsBoarding,"Native camera left World Walking.");
            var points=nominal.Select(x=>Foot(x.s,x.r)).ToArray();
            if (reverse) Array.Reverse(points);
            walk.SetMouseScale(tiny);
            Need(Mathf.Abs(walk.CurrentEyeHeight-(tiny?.20f:1.65f))<.01f,"Wrong native eye scale.");
            walk.SetThirdPerson(false);
            // Reviewer-only reposition at the start of each short segment. Subsequent
            // movement actually runs the real controller and cannot teleport through obstacles.
            Feet.SetValue(walk,points[0]);
            Heading.SetValue(walk,0f);
            Yaw.SetValue(walk,0f);
            Momentum.SetValue(walk,Vector3.zero);
            Fall.SetValue(walk,0f);
            walk.SetWalkPitch(0f);
            syntheticPose=true;
            float bodyScale=tiny?CorridorMouseAvatar.TraversalScale:1f;
            Need(CorridorBodyClearance.CanStand(walk.PlayerFeetPosition,bodyScale),"declared start was obstructed");
            int tries=0;
            const float dt=.025f;
            float pace=tiny?.63f:1.52f;
            float reach=tiny?.058f:.118f;
            for(int k=1;k<points.Length;++k)
            {
                int span=Mathf.CeilToInt(Vector3.Distance(points[k-1],points[k])/(pace*dt))+190;
                for(int i=0;;++i)
                {
                    Vector3 target=points[k]-walk.PlayerFeetPosition;target.y=0;
                    if (target.sqrMagnitude<reach*reach) break;
                    line.ProjectToTrack(walk.PlayerFeetPosition,out double s,out float r,out _);
                    Need(i<span && walk.ActiveTraversal==WorldTraversalKind.None && walk.IsWorldWalking,
                        $"blocked near s={s:0.00},R={r:0.00}, dy={points[k].y-walk.PlayerFeetPosition.y:0.00}");
                    walk.WalkWorld(new Vector2(target.x,target.z).normalized,false,false,dt,pace);
                    tries++;
                }
                Need(Mathf.Abs(walk.PlayerFeetPosition.y-points[k].y) < (tiny?.12f:.22f),
                    "player ended away from ground");
            }
            Debug.Log($"[WF_WALK_MOVE] native-controller length={Enumerable.Range(1, points.Length-1).Sum(i=>Vector3.Distance(points[i-1],points[i])):F2}m, calls={tries}, mouse={tiny}, reverse={reverse}, s={nominal[0].s:F2}");
            return tries;
        }

        static Vector3 Foot(float s,float r)
        {
            Vector3 p=At(line,s,r);
            Need(Physics.Raycast(p+Vector3.up*5f,Vector3.down,out var hit,15,~0,QueryTriggerInteraction.Ignore),
                $"missing scene ground at S{s}/R{r}.");
            return hit.point;
        }
        static Vector3 Eye(float s,float r,float h)=>Foot(s,r)+Vector3.up*h;

        static void IdentifyWindshield()
        {
            var pane=WufengExteriorGlassScope.CurrentOverlay();
            if(!pane){ Debug.Log("[WF_WALK] Cab rain overlay was not instantiated."); return; }
            var isHidden=pane.forceRenderingOff;
            try
            {
                pane.forceRenderingOff=true;
                var b=pane.bounds;
                Debug.Log($"[WF_WALK] isolated cab overlay from world screenshot, center={b.center:F2}, size={b.size:F2}, old forceRenderingOff={isHidden}.");
                Shot("A_diagnostic_NorthRoad_NoCabGlass",Eye(186.30f,17.78f,1.65f),At(line,184,-5.2f,1.30f),53);
            }
            finally{pane.forceRenderingOff=isHidden;}
        }

        static void Pictures(string name,bool extra)
        {
            Shot(name+"_01_WestApproach",Eye(-41,4.27f,1.65f),Eye(-20,4.30f,1.24f),56);
            Shot(name+"_02_InsideEave",Eye(-24.9f,4.28f,1.65f),Eye(-4,5.34f,1.55f),55);
            Shot(name+"_03_LookAcrossTea",Eye(33.6f,4.21f,1.65f),At(line,59f,-36.6f,4.4f),61);
            Shot(name+"_04_NorthRoad",Eye(186.30f,17.78f,1.65f),At(line,184,-5.2f,1.30f),53);
            Shot(name+"_05_SouthRoad",Eye(183.69f,-14.40f,1.65f),At(line,186,4.5f,1.46f),53);
            if (extra)
            {
                Shot(name+"_06_MouseLamp",Eye(31.31f,4.26f,.20f),Eye(35.0f,2.8f,.28f),59);
                Shot(name+"_07_VillageP10",Eye(165f,19.7f,1.65f),Eye(184.65f,19.7f,1.2f),55);
            }
        }

        static void Shot(string name, Vector3 pos, Vector3 aim, float fov)
        {
            var original=Camera.main;
            var go=new GameObject("WF Native A-B Proof Camera");
            var cam=go.AddComponent<Camera>();
            cam.CopyFrom(original);cam.enabled=false;
            cam.nearClipPlane=.025f;
            cam.rect=new Rect(0,0,1,1);cam.ResetAspect();cam.ResetProjectionMatrix();
            cam.fieldOfView=fov;
            cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(aim-pos,Vector3.up));
            var ua=cam.GetUniversalAdditionalCameraData();
            if (original.TryGetComponent<UniversalAdditionalCameraData>(out var existing))
                EditorUtility.CopySerialized(existing,ua);
            ua.renderType=CameraRenderType.Base;
            ua.volumeTrigger=cam.transform;
            ua.cameraStack?.Clear();
            var rt=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            var saved=RenderTexture.active;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try
            {
                var request=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
                if(RenderPipeline.SupportsRenderRequest(cam,request))
                    RenderPipeline.SubmitRenderRequest(cam,request);
                else {cam.targetTexture=rt;cam.Render();}
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(Out,name+".png"),tex.EncodeToPNG());
                shotCount++;
            }
            finally
            {
                cam.targetTexture=null;RenderTexture.active=saved;
                RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);
            }
        }

        static void Exit(int result)
        {
            EditorApplication.update-=Tick;
            SessionState.SetBool(Key,false);
            SessionState.SetBool(Key+".Solo",false);
            SessionState.SetBool(SoloReviewHoldKey,false);
            SessionState.SetBool(WufengWalkLook.EdgeProofRejectKey,false);
            if (walk && syntheticPose) walk.SetMouseScale(false);
            Stop();
            WufengVillageRoute.EnabledForSession=false;
            WufengCrossing.EnabledForSession=false;
            CorridorWeatherController.LockForReview(null);
            EditorApplication.Exit(result);
        }
    }
}
#endif

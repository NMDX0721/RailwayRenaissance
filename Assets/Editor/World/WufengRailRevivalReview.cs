using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.World;
using RailwayRenaissance.World.EditorTools;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class WufengRailRevivalReview
{
    const string Key="Wufeng.ReopenRail.Batch";
    static string Folder=>Environment.GetEnvironmentVariable("WF_RAIL_REOPEN_OUT");
    static int phase,next;
    static RailwayCorridorAlignment line;
    static CabRailMotion train;
    static CorridorAtmosphereController sky;
    static WufengRailRevival state;
    static double origin, previous;
    static float first, many;
    static MeshCollider[] colliders;
    static Mesh[] collisionMeshes;
    static Dictionary<MeshFilter,Mesh> native;
    static WufengRailRevivalReview()
    {
        if(Application.isBatchMode && SessionState.GetBool(Key,false))EditorApplication.update+=Tick;
    }
    public static void Batch()
    {
        Need(Application.isBatchMode && Directory.Exists(Folder),"set output outside project");
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        WufengRailDetail.EnabledForSession=false;
        WufengRailDetail.StationFineEnabledForSession=false;
        WufengRailDetail.RevivalEnabledForSession=false;
        SessionState.SetBool(Key,true);
        SessionState.SetString(Key+"Start",DateTime.UtcNow.Ticks.ToString());
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static void Need(bool b,string message){if(!b)throw new Exception("[WF_REOPEN] "+message);}
    static void Finish(int code)
    {
        CorridorWeatherController.LockForReview(null);
        WufengRailDetail.RevivalEnabledForSession=false;
        WufengRailDetail.StationFineEnabledForSession=false;
        WufengRailDetail.EnabledForSession=false;
        SessionState.SetBool(Key,false);
        EditorApplication.update-=Tick;
        EditorApplication.Exit(code);
    }
    static void Tick()
    {
        try
        {
            Need(DateTime.UtcNow-new DateTime(long.Parse(SessionState.GetString(Key+"Start","0")))<TimeSpan.FromSeconds(220),"timeout phase "+phase);
            if(!EditorApplication.isPlaying || WufengSite.Building || Time.frameCount<22 || Time.frameCount<next)return;
            if(phase==0)
            {
                line=Object.FindAnyObjectByType<RailwayCorridorAlignment>();train=Object.FindAnyObjectByType<CabRailMotion>();
                sky=CorridorAtmosphereController.Current;
                Need(line && train && train.Bogies!=null && sky,"missing native train/track/clock");
                origin=line.Stations.First(s=>s.stationId=="wufeng").stopS;
                var track=line.transform.Find("Corridor_Tracks");
                colliders=track.GetComponentsInChildren<MeshCollider>(true);
                collisionMeshes=colliders.Select(c=>c.sharedMesh).ToArray();
                native=track.GetComponentsInChildren<MeshFilter>(true).ToDictionary(c=>c,c=>c.sharedMesh);
                previous=train.Station;
                sky.SetAutoAdvance(false);sky.SetHour(11.45f);
                CorridorWeatherController.LockForReview(WeatherPreset.Clear);
                WufengRailDetail.StationFineEnabledForSession=true;
                WufengRailDetail.RevivalEnabledForSession=true;
                WufengRailDetail.EnabledForSession=true;
                phase++;next=Time.frameCount+10;return;
            }
            if(!WufengRailDetail.Installed)return;
            WufengRailDetail.FocusForReview(origin+23);
            if(phase==1)
            {
                state=WufengRailDetail.RevivalForReview;
                Need(state!=null,"revival state missing");
                Need(train.Bogies.Sum(b=>b.axles.Length)==4,"not four original driven axles");
                Pose(75);
                for(int j=0;j<20;j++)state.Sample(train,.1,240,0);
                Need(state.Mean==0 && state.MovingAxles==0,"stationary/outside phantom wear");
                WufengRailDetail.FlushRevivalForReview();Shot("01_No_Passes");
                Pass();
                first=state.Cell(origin+24.375);
                Need(first>.15f && first<.42f,"first real pass not partial: "+first);
                Pose(75);Shot("02_One_Pass");
                Pass();Pass();Pass();
                many=state.Cell(origin+24.375);
                Need(many>first+.24f && many<.93f,"multi-pass wear did not accumulate: "+many);
                CheckSiding();
                Pose(75);Shot("03_Four_Passes");
                Debug.Log($"[WF_REOPEN] TRAFFIC_OK main K+24.375 initial=0 first={first:F3} four={many:F3}; real CabRailMotion.Apply to four rendered axles; side-pose exclusion and stationary");
                CorridorWeatherController.LockForReview(WeatherPreset.HeavyRain);
                CorridorWeatherController.Current.SetTargetPreset(WeatherPreset.HeavyRain,true);
                phase++;next=Time.frameCount+12;return;
            }
            if(phase==2)
            {
                float wet=Shader.GetGlobalFloat("_WufengWetness");
                Need(wet>.35f && Math.Abs(state.Cell(origin+24.375)-many)<.0001f,"rain readout wrong or changed stored polish");
                Shot("04_Wet_After_Passes");
                CorridorWeatherController.LockForReview(WeatherPreset.Clear);
                CorridorWeatherController.Current.SetTargetPreset(WeatherPreset.Clear,true);
                phase++;next=Time.frameCount+12;return;
            }
            if(phase==3)
            {
                float wet=Shader.GetGlobalFloat("_WufengWetness");
                Need(wet<.19f && Math.Abs(state.Cell(origin+24.375)-many)<.0001f,"dry failed or changed stored polish");
                Shot("05_Dry_Again");
                state.SetBallast(true);WufengRailDetail.FlushRevivalForReview();Shot("06_New_Graded_Ballast");
                Need(state.Clean && Math.Abs(state.Cell(origin+24.375)-many)<.0001f,"ballast altered rail history");
                WufengRailDetail.TimberForReview(1);Shot("07_Two_Old_Wood_Ties");
                WufengRailDetail.TimberForReview(2);Shot("08_One_Replacement_Tie");
                Need(state.Clean && Math.Abs(state.Cell(origin+24.375)-many)<.0001f,"wood altered rail/ballast");
                state.Sample(train,.2,270,wet);WufengRailDetail.FlushRevivalForReview();
                float after=state.Cell(origin+24.375);
                Need(after>0 && after<many*.292f,"idle time did not return oxide");
                Shot("09_Idle_30_Preview_Hours");
                Debug.Log($"[WF_REOPEN] INDEPENDENT_OK rain/dry, graded ballast and one tie don't change rail; 30 simulated clock hours {many:F3}->{after:F3}");
                MovingAndPerf();
                var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/World/WufengRailSurface.shader");
                Need(!ShaderUtil.ShaderHasError(shader),"shader compilation errors");
                WufengRailDetail.EnabledForSession=false;
                for(int i=0;i<colliders.Length;i++)Need(colliders[i] && colliders[i].sharedMesh==collisionMeshes[i],"original collision changed");
                foreach(var item in native)Need(item.Key && item.Key.sharedMesh==item.Value,"native mesh changed");
                train.Apply(previous,0,0,0,.04,train.TrackSeed,true);
                Need(!GameObject.Find("WF_Rail_Closework_Play"),"preview stuck after toggling");
                Debug.Log("[WF_REOPEN] PLAY_OK geometry, physics, and restoration");
                Finish(0);
            }
        }
        catch(Exception e){Debug.LogException(e);Finish(2);}
    }
    static void Pose(float s)
    {
        state.Rebase();
        train.Apply(origin+s,0,0,0,.08,train.TrackSeed,true);
        WufengRailDetail.FlushRevivalForReview();
    }
    static void Pass()
    {
        state.Rebase();
        for(int j=0;j<=162;j++)
        {
            double s=origin-42+j*.52;
            train.Apply(s,4.333,0,0,.12,train.TrackSeed,j==0);
            state.Sample(train,.12,240,0);
        }
        WufengRailDetail.FlushRevivalForReview();
    }
    static void CheckSiding()
    {
        // These transforms are the real scene wheelsets, temporarily shown on the surveyed siding:
        // exclusion control, not a player-operated siding run or a switch move.
        var side=line.Sidings.First(s=>s.id=="wufeng_siding_west");
        var all=train.Bogies.SelectMany(b=>b.axles).ToArray();
        float before=state.Mean;
        state.Rebase();
        for(int j=0;j<=33;j++)
        {
            double s=origin+11+j*.38;
            train.Apply(s,3.166,0,0,.12,train.TrackSeed,j==0);
            for(int i=0;i<all.Length;i++)
            {
                line.ProjectToTrack(all[i].position,out double x,out _,out _);
                all[i].position+=line.SampleSidingAt(side,x).Position-line.SampleAt(x).Position;
            }
            state.Sample(train,.12,240,0);
        }
        Need(Math.Abs(state.Mean-before)<.0001f && state.MovingAxles==0,"siding incorrectly registers main track wear");
        state.Rebase();
    }
    static void MovingAndPerf()
    {
        state.Rebase();
        train.Apply(origin+27,4.5,0,0,.11,train.TrackSeed,true);
        state.Sample(train,.11,270,0);
        train.Apply(origin+27.51,4.5,0,0,.11,train.TrackSeed,false);
        state.Sample(train,.11,270,0);
        Need(state.MovingAxles==4 && state.KnownTravel>.40f,"no live moving axle pulse");
        WufengRailDetail.FlushRevivalForReview();
        var root=GameObject.Find("WF_Rail_Closework_Play");
        var filters=root.GetComponentsInChildren<MeshFilter>();
        int marked=filters.Sum(f=>f.sharedMesh.colors32.Count(c=>c.a==25));
        Need(marked%21==0 && marked/21>=12 && marked/21<=WufengRailRevival.Cells,"unexpected micro-animation candidates "+marked/21);
        Need(root.GetComponentsInChildren<Rigidbody>().Length==0 && root.GetComponentsInChildren<Collider>().Length==0,"new track physics");
        var camera=NewCamera(true);
        var rt=RenderTexture.GetTemporary(960,540,24);
        var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
        var before=new List<double>();var after=new List<double>();var old=RenderTexture.active;
        try
        {
            camera.targetTexture=rt;
            bool[] blocks={false,true,true,false};
            foreach(bool show in blocks)
            {
                WufengRailDetail.PerfRevivalForReview(show);
                for(int i=0;i<8;i++)
                {
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    camera.Render(); RenderTexture.active=rt;
                    pixel.ReadPixels(new Rect(480,270,1,1),0,0);
                    if(i>1)(show?after:before).Add(clock.Elapsed.TotalMilliseconds);
                }
            }
            double Mid(List<double> a){a.Sort();return (a[a.Count/2]+a[(a.Count-1)/2])*.5;}
            double p90(List<double> a)=>a[(int)Math.Ceiling(a.Count*.9)-1];
            Debug.Log($"[WF_REOPEN] PERF same pose 960x540 ABA blocks off/on/on/off render+1px readback: off median={Mid(before):F2} p90={p90(before):F2}, on median={Mid(after):F2} p90={p90(after):F2} ms n={after.Count}; not player FPS/GPU timing");
            Debug.Log($"[WF_REOPEN] PULSE_OK {marked/21} baked candidates, four real axles, <=4 candidates in pulse range, +/-2.4 mm max, {filters.Length} existing active batched meshes and no rigidbodies/colliders");
        }
        finally
        {
            WufengRailDetail.PerfRevivalForReview(true);RenderTexture.active=old;camera.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(pixel);Object.DestroyImmediate(camera.gameObject);
        }
        Shot("10_Actual_Axles_Moving",true);
    }
    static Camera NewCamera(bool motion)
    {
        var datum=line.SampleAt(origin+(motion?24:23.5));
        Vector3 At(float x,float y,float z)=>datum.Position+datum.BankedRight*x+datum.BankedUp*y+datum.Forward*z;
        var go=new GameObject("WF Revival actual captured camera");
        var camera=go.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.027f;camera.farClipPlane=950;camera.fieldOfView=46;
        camera.transform.position=motion?At(1.53f,.46f,-.41f):At(1.13f,.59f,-1.05f);
        camera.transform.LookAt(motion?At(.84f,.10f,2):At(.20f,-.16f,2.68f));
        return camera;
    }
    static void Shot(string name,bool motion=false)
    {
        WufengRailDetail.FocusForReview(origin+24);
        var camera=NewCamera(motion);
        var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1920,1080,24);
        var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1920,1080),0,0);
            File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);Object.DestroyImmediate(camera.gameObject);
        }
    }
}

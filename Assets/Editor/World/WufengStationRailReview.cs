using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.World;
using RailwayRenaissance.World.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class WufengStationRailReview
{
    const string Key="WF185.StationRailReview.v2";
    static string Out => Environment.GetEnvironmentVariable("WF_STATION_RAIL_OUT");
    static int stage, wait;
    static RailwayCorridorAlignment line;
    static double center;
    static readonly Dictionary<MeshFilter,Mesh> meshes=new();
    static readonly Dictionary<MeshCollider,Mesh> colliders=new();
    static readonly Dictionary<MeshRenderer,Material> sourceMaterials=new();
    static readonly double[] protectedAreas={110,185,3500,5200,6000,8000};
    static readonly Dictionary<double,Hash128> protectedBaseline=new();

    static WufengStationRailReview()
    {
        if(Application.isBatchMode && SessionState.GetBool(Key,false)) EditorApplication.update+=Tick;
    }

    public static void Batch()
    {
        Need(Application.isBatchMode && Directory.Exists(Out),"set a local WF_STATION_RAIL_OUT directory");
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        WufengRailDetail.EnabledForSession=false;
        WufengRailDetail.StationFineEnabledForSession=false;
        SessionState.SetBool(Key,true);
        SessionState.SetString(Key+"Started",DateTime.UtcNow.Ticks.ToString());
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Need(bool ok,string issue)
    {
        if(!ok)throw new InvalidOperationException("[WF_STATION] "+issue);
    }

    static void Exit(int code)
    {
        WufengRailDetail.StationFineEnabledForSession=false;
        WufengRailDetail.EnabledForSession=false;
        EditorApplication.update-=Tick;
        SessionState.SetBool(Key,false);
        EditorApplication.Exit(code);
    }

    static void Tick()
    {
        try
        {
            var started=new DateTime(long.Parse(SessionState.GetString(Key+"Started","0")));
            Need(DateTime.UtcNow-started<TimeSpan.FromSeconds(220),"Play timeout");
            if (!EditorApplication.isPlaying || WufengSite.Building || Time.frameCount<22 || Time.frameCount<wait) return;
            if(stage==0)
            {
                line=Object.FindAnyObjectByType<RailwayCorridorAlignment>();
                Need(line,"corridor alignment missing");
                center=line.Stations.First(s=>s.stationId=="wufeng").stopS;
                var track=line.transform.Find("Corridor_Tracks");
                Need(track,"native track hierarchy missing");
                foreach(var f in track.GetComponentsInChildren<MeshFilter>(true))meshes.Add(f,f.sharedMesh);
                foreach(var c in track.GetComponentsInChildren<MeshCollider>(true))colliders.Add(c,c.sharedMesh);
                foreach(var r in track.GetComponentsInChildren<MeshRenderer>(true))sourceMaterials.Add(r,r.sharedMaterial);
                Need(meshes.Count>150 && colliders.Count>25,"incomplete native track");
                CorridorWeatherController.LockForReview(WeatherPreset.Clear);
                CorridorAtmosphereController.Current?.SetHour(11.45f);
                WufengRailDetail.EnabledForSession=true;
                stage++;wait=Time.frameCount+9;return;
            }
            if(!WufengRailDetail.Installed)return;
            if(stage==1)
            {
                VerifyNative(false);
                foreach(var s in protectedAreas)protectedBaseline[s]=GeometryAt(s);
                Pictures("Baseline");
                WufengRailDetail.StationFineEnabledForSession=true;
                stage++;wait=Time.frameCount+4;return;
            }
            if(stage==2)
            {
                VerifyNative(false);
                foreach(var s in protectedAreas)Need(protectedBaseline[s]==GeometryAt(s),
                    "safety/clearance area appearance geometry changed at "+s);
                WufengRailDetail.FocusForReview(center+25);
                string enabled=WufengRailDetail.Stats;
                Need(enabled.Contains("stationFine=True") && !enabled.Contains("fittings=0"),"station refinement did not engage");
                var h=GameObject.Find("WF_Rail_Closework_Play");
                Need(!h.GetComponentsInChildren<Collider>(true).Any(),"beauty window has physics");
                var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/World/WufengRailSurface.shader");
                Pictures("Refined");
                Need(shader && !ShaderUtil.ShaderHasError(shader),"station shader error");
                Debug.Log("[WF_STATION] FINISH_OK "+enabled);
                Debug.Log("[WF_STATION] PROTECTED_OK identical detail geometry at K0+110, K0+185, K3+500, K5+200, K6+000, K8+000");
                WufengRailDetail.StationFineEnabledForSession=false;
                Pictures("RestoreA4", onlyOne:true);
                WufengRailDetail.EnabledForSession=false;
                VerifyNative(true);
                Debug.Log("[WF_STATION] PLAY_OK restored current scene and original shared track assets");
                Exit(0);
            }
        }
        catch(Exception e){Debug.LogException(e);Exit(2);}
    }

    static void VerifyNative(bool original)
    {
        foreach(var p in meshes)Need(p.Key && p.Key.sharedMesh==p.Value,"native mesh reference touched");
        foreach(var p in colliders)Need(p.Key && p.Key.sharedMesh==p.Value,"native collider reference touched");
        if(original)
        {
            Need(!GameObject.Find("WF_Rail_Closework_Play"),"preview geometry retained");
            foreach(var p in sourceMaterials) Need(p.Key && p.Key.sharedMaterial==p.Value,"original material lost");
        }
    }

    static Hash128 GeometryAt(double s)
    {
        WufengRailDetail.FocusForReview(s);
        var h=GameObject.Find("WF_Rail_Closework_Play");
        Need(h,"detail window missing");
        Hash128 result=default;
        foreach(var f in h.GetComponentsInChildren<MeshFilter>().OrderBy(f=>f.name))
        {
            result.Append(f.name);
            foreach(var p in f.sharedMesh.vertices){result.Append(p.x);result.Append(p.y);result.Append(p.z);}
        }
        return result;
    }

    static void Pictures(string name,bool onlyOne=false)
    {
        Shot(name+"_Platform",center+23,2.96f,2.14f,.28f,.80f,-.02f,-5.60f,50);
        if(onlyOne)return;
        Shot(name+"_Joint",center+23.5,1.16f,.395f,-.44f,.75f,-.105f,1.64f,44);
        Shot(name+"_Shoulder",center+27,-2.14f,.57f,0,-.45f,-.148f,-2.05f,51);
    }

    static void Shot(string name,double s,float x,float y,float z,float a,float b,float c,float fov)
    {
        WufengRailDetail.FocusForReview(s);
        var datum=line.SampleAt(s);
        Vector3 At(float X,float Y,float Z)=>datum.Position+datum.BankedRight*X+datum.BankedUp*Y+datum.Forward*Z;
        var g=new GameObject("Station rail review camera");
        var camera=g.AddComponent<Camera>();
        camera.enabled=false;camera.nearClipPlane=.027f;camera.farClipPlane=950;camera.fieldOfView=fov;
        camera.transform.position=At(x,y,z); camera.transform.LookAt(At(a,b,c));
        var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1920,1080,24);
        var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1920,1080),0,0);
            File.WriteAllBytes(Path.Combine(Out,name+".png"),tex.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);Object.DestroyImmediate(g);
        }
    }
}

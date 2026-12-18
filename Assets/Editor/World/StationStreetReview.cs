using System;
using System.IO;
using RailwayRenaissance.Characters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    [InitializeOnLoad]
    public static class StationStreetReview
    {
        const string Key="WufengStreetTest";
        static int start,stage;
        static WufengStationStreet street;
        static Camera view;
        static StationStreetReview()
        {
            if (SessionState.GetBool(Key,false)) EditorApplication.update+=Tick;
        }
        public static void Batch()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-buildStreet")>=0) WufengStreetBuilder.Build();
            EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount<12) return;
            try
            {
                if (stage==0)
                {
                    street=Object.FindAnyObjectByType<WufengStationStreet>();
                    if (!street) throw new Exception("No street in corridor");
                    var bridge=Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                    if(!bridge.StepOffTrain(street.transform.TransformPoint(3,0,1.6f))) throw new Exception("Off train");
                    bridge.SetMouseScale(false);
                    CorridorAtmosphereController.Current?.SetHour(14);
                    view=new GameObject("StreetReview").AddComponent<Camera>();
                    view.enabled=false;
                    view.nearClipPlane=.035f;
                    start=Time.frameCount;
                    stage++;
                }
                if(stage==1 && Time.frameCount>start+16)
                {
                    var hands=street.demonstrator.GetComponent<XingningHands>();
                    if(!hands.Play(SharedHandPose.Victory,false,15)||!hands.Play(SharedHandPose.Victory,true,15))
                        throw new Exception("Actor not ready");
                    start=Time.frameCount;
                    stage++;
                }
                if(stage==2 && Time.frameCount>start+34)
                {
                    var actor=street.demonstrator.GetComponent<Animator>();
                    var hand=actor.GetBoneTransform(HumanBodyBones.LeftHand);
                    Debug.Log("Studio wrist above elbow: "+(hand.position.y-actor.GetBoneTransform(HumanBodyBones.LeftLowerArm).position.y));
                    Shoot("street",new(-12,2.6f,-2),new(3,1.5f,3.8f),62);
                    Shoot("shop",new(8,1.55f,-2),new(9,1.95f,4),64);
                    Shoot("training",new(9,1.35f,3.9f),new(9,1.1f,6.48f),45);
                    Shoot("streetOverview",new(23,15,-15),new(0,0,0),50);
                    foreach(float x in new[]{-11f,11f}) Walk(new(x,0,-10.9f),new(x,0,0));
                    Walk(new(11,0,0),new(9,0,0));
                    Walk(new(9,0,0),new(9,0,5.4f));
                    Walk(new(-11,0,0),new(9,0,0));
                    Walk(new(9,0,5.4f),new(7,0,5.4f));
                    Walk(new(7,0,5.4f),new(7,0,8.4f));
                    Walk(new(7,0,8.4f),new(10.5f,0,8.4f));
                    Debug.Log("STREET_PLAY_OK");
                    End(0);
                }
            }
            catch(Exception ex){Debug.LogException(ex);End(1);}
        }
        static void Walk(Vector3 a,Vector3 b)
        {
            var from=street.transform.TransformPoint(a);
            var to=street.transform.TransformPoint(b);
            float length=Vector3.Distance(from,to);
            Vector3 delta=(to-from).normalized*.1f;
            for(float d=0;d<length-.02f;d+=.1f)
            {
                var moved=CorridorBodyClearance.Move(from,delta,false,false,out _);
                if (Vector3.Distance(moved,delta)>.005f) throw new Exception("Blocked at "+street.transform.InverseTransformPoint(from));
                from+=delta;
                if(!Physics.Raycast(from+Vector3.up*.24f,Vector3.down,out var hit,.46f,~0,QueryTriggerInteraction.Ignore))
                    throw new Exception("Step gap "+street.transform.InverseTransformPoint(from));
                from.y=hit.point.y;
            }
        }
        static void End(int code)
        {
            SessionState.SetBool(Key,false);
            EditorApplication.update-=Tick;
            EditorApplication.Exit(code);
        }
        static void Shoot(string name,Vector3 pos,Vector3 look,float angle)
        {
            view.transform.position=street.transform.TransformPoint(pos);
            view.transform.LookAt(street.transform.TransformPoint(look));
            view.fieldOfView=angle;
            var rt=RenderTexture.GetTemporary(1080,640,24);
            var prev=RenderTexture.active;
            var tex=new Texture2D(1080,640,TextureFormat.RGB24,false);
            try
            {
                view.targetTexture=rt;
                view.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1080,640),0,0);
                Directory.CreateDirectory("Library/XN");
                File.WriteAllBytes("Library/XN/"+name+".png",tex.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(tex);
                view.targetTexture=null;
                RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}

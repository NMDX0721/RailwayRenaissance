using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class VNLive2DSampleReview
{
    private const string Pending = "VNLive2DSampleReview.Pending";
    private const string Output = "D:/Unity Project/RailwayRenaissance/tools/vn/live2d_integration_20261105/acceptance";
    private static VNLive2DModelBridge bridge;
    private static CubismEyeBlinkController eye;
    private static CubismAutoEyeBlinkInput autoEye;
    private static Camera camera;
    private static RenderTexture target;
    private static AudioSource audio;
    private static int stage, frame;
    private static double deadline, stageStart;
    private static float minEye = 1, maxMouth;
    private static readonly List<string> checks = new List<string>();
    private static readonly List<string> errors = new List<string>();
    private static readonly List<string> editorDiagnostics = new List<string>();

    static VNLive2DSampleReview()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        deadline = EditorApplication.timeSinceStartup + 180;
        EditorApplication.update += Step;
        Application.logMessageReceived += Log;
    }

    public static void Batch()
    {
        if (!Application.dataPath.Replace('\\','/').EndsWith("/VNLive2DReviewProject/Assets"))
            throw new InvalidOperationException("Isolated Live2D evaluation project required");
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Assets/Review");
        var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Live2D/Cubism/Rendering/URP/CubismURPRenderer.asset");
        Require(renderer != null, "Official URP renderer missing");
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Review/Live2DReviewPipeline.asset");
        bool createPipeline = pipeline == null;
        if (createPipeline)
        {
            // Offline UPM workaround: preserve asset GUIDs but resolve resources
            // from the registered Assets copy, not an unregistered Packages path.
            pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            var serialized = new SerializedObject(pipeline);
            var list = serialized.FindProperty("m_RendererDataList");
            list.arraySize = 1; list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ResourceReloader.ReloadAllNullIn(pipeline,"Assets/OfflinePackages/com.unity.render-pipelines.universal");
        }
        pipeline.msaaSampleCount = 1;
        pipeline.supportsHDR = false;
        if (createPipeline) AssetDatabase.CreateAsset(pipeline,"Assets/Review/Live2DReviewPipeline.asset");
        var global = AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>("Assets/Review/ReviewGlobalSettings.asset");
        Require(global != null,"Review global settings missing");
        GraphicsSettings.RegisterRenderPipelineSettings<UniversalRenderPipeline>(global);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        PlayerSettings.companyName = "CodexInternalReview";
        PlayerSettings.productName = "Live2DInternalEvaluation";
        PlayerSettings.runInBackground = true;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Live2D/Cubism/Samples/Models/Ren/Ren.prefab");
        Require(prefab != null, "Official Ren sample prefab missing");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "OFFICIAL_SAMPLE_NOT_GAME_CHARACTER";
        foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
        var driver = model.AddComponent<VNLive2DModelBridge>();
        driver.CharacterId = "official_sample_only";
        if (model.GetComponent<CubismAutoEyeBlinkInput>() == null) model.AddComponent<CubismAutoEyeBlinkInput>();
        var cam = new GameObject("Live2DReviewCamera").AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 2;
        cam.transform.position = new Vector3(0,0,-10);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.06f,.07f,.09f,0);
        cam.allowHDR = false; cam.allowMSAA = false;
        cam.gameObject.AddComponent<AudioListener>();
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        EditorSceneManager.SaveScene(scene,"Assets/Review/Live2DReview.unity");
        SessionState.SetBool(Pending,true);
        EditorApplication.isPlaying = true;
    }

    private static void Require(bool value,string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Log(string message,string trace,LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            if (trace.Contains("UnityEditor.Search.SearchDatabase")) editorDiagnostics.Add(message + "\n" + trace);
            else errors.Add(message);
        }
    }

    private static void Step()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Live2D Play review timeout");
            frame++;
            if (stage == 0)
            {
                if (frame < 90) return;
                bridge = UnityEngine.Object.FindAnyObjectByType<VNLive2DModelBridge>();
                Require(bridge != null,"Bridge not running");
                Require(bridge.HasParameter("ParamEyeLOpen") && bridge.HasParameter("ParamMouthOpenY"),"Real model parameters missing");
                eye = bridge.GetComponent<CubismEyeBlinkController>();
                autoEye = bridge.GetComponent<CubismAutoEyeBlinkInput>();
                Require(eye != null && autoEye != null,"Official sample blink controls missing");
                camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
                target = new RenderTexture(2560,1440,24,RenderTextureFormat.ARGB32);
                target.Create(); camera.targetTexture = target;
                var renderers = bridge.GetComponentsInChildren<Renderer>();
                Require(renderers.Length > 0,"No model drawables");
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                camera.transform.position = new Vector3(bounds.center.x,bounds.center.y,-10);
                camera.orthographicSize = Mathf.Max(.5f,bounds.extents.y*1.12f);
                audio = bridge.gameObject.AddComponent<AudioSource>(); audio.playOnAwake=false; audio.loop=true; audio.volume=.65f;
                bridge.VoiceSource = audio;
                stage=1; frame=0; return;
            }
            minEye = Mathf.Min(minEye,bridge.ReadParameter("ParamEyeLOpen"));
            maxMouth = Mathf.Max(maxMouth,bridge.MouthOpening);
            if (frame < 24) return;
            if (stage == 1)
            {
                Capture("01_neutral");
                autoEye.enabled=false; eye.EyeOpening=0;
                stage=2;
            }
            else if (stage == 2)
            {
                Require(bridge.ReadParameter("ParamEyeLOpen")<.1f,"Eye did not close");
                Capture("02_eyes_closed"); checks.Add("Actual Cubism eye parameter and rendered closed eyes");
                eye.EyeOpening=1;
                float[] pcm=new float[44100];
                for(int i=0;i<pcm.Length;i++)pcm[i]=.45f*Mathf.Sin(i*2*Mathf.PI*220/44100f);
                var clip=AudioClip.Create("SYNTHETIC_TEST_TONE_NOT_CHARACTER_VOICE",pcm.Length,1,44100,false);
                clip.SetData(pcm,0);audio.clip=clip;bridge.SpeechEnabled=true;audio.Play();
                stage=3;
            }
            else if (stage == 3)
            {
                Require(maxMouth>.1f,"Actual AudioSource did not drive mouth");
                Require(bridge.ReadParameter("ParamMouthOpenY")>.05f,"Cubism mouth parameter did not change");
                Capture("03_audio_mouth_open");checks.Add("Real AudioSource synthetic test tone drives model mouth, no TTS claimed");
                audio.Pause();stage=4;
            }
            else if (stage == 4)
            {
                Require(bridge.MouthOpening==0 && bridge.ReadParameter("ParamMouthOpenY")<.01f,"Pause did not close mouth");
                checks.Add("Paused audio closes mouth");audio.UnPause();audio.mute=true;stage=5;
            }
            else if (stage == 5)
            {
                Require(bridge.MouthOpening==0,"Mute did not close mouth");checks.Add("Muted audio closes mouth");
                audio.mute=false;audio.Stop();audio.clip=null;stage=6;
            }
            else if (stage == 6)
            {
                Require(bridge.MouthOpening==0,"Cleared audio did not close mouth");checks.Add("Stopped/cleared source closes mouth");
                Require(bridge.SetExpression("exp_03"),"Expression asset missing");stage=7;stageStart=EditorApplication.timeSinceStartup;
            }
            else if (stage == 7)
            {
                if(EditorApplication.timeSinceStartup-stageStart<1.25)return;
                Require(bridge.GetComponent<CubismExpressionController>().CurrentExpressionIndex>=0,"Expression not selected");
                Require(bridge.ReadParameter("ParamEyeLOpen") < .1f,"Expression did not affect actual eye parameter");
                Capture("04_expression");checks.Add("Official exp3 expression selected through adapter");
                Require(!bridge.SetExpression("not_an_expression"),"Unknown expression should not be accepted");
                bridge.SetExpression("normal");stage=8;stageStart=EditorApplication.timeSinceStartup;
            }
            else if (stage == 8)
            {
                if(EditorApplication.timeSinceStartup-stageStart<1.25)return;
                Require(bridge.ReadParameter("ParamEyeLOpen") > .9f,"Normal expression failed to reopen eyes");
                Capture("05_stopped");checks.Add("Normal expression restored after fade");
                Finish(true);return;
            }
            frame=0;
        }
        catch(Exception ex) {errors.Add(ex.ToString());Finish(false);}
    }

    private static void Capture(string name)
    {
        var previous=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();RenderTexture.active=previous;
        int visible=0;var pixels=image.GetPixels32();
        foreach(var p in pixels)if(p.a>200 && (p.r>45 || p.g>45 || p.b>45))visible++;
        Require(visible>20000,"Blank/black render: "+name+" visible="+visible);
        File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
    }

    [Serializable] private sealed class Report {public bool passed;public string scope;public string unity;public string sdk;public int width=2560,height=1440;public float minimumEye,maximumMouth;public int audioSamples;public string[] checks,errors,editorDiagnostics;}
    private static void Finish(bool success)
    {
        SessionState.SetBool(Pending,false);EditorApplication.update-=Step;Application.logMessageReceived-=Log;
        var report=new Report{passed=success&&errors.Count==0,scope="Isolated Unity Play, official sample model only; not Jiaying Xu or device acceptance",unity=Application.unityVersion,sdk="5-r.6.1",minimumEye=minEye,maximumMouth=maxMouth,audioSamples=bridge!=null?bridge.AudioSamplesRead:0,checks=checks.ToArray(),errors=errors.ToArray(),editorDiagnostics=editorDiagnostics.ToArray()};
        File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(report,true));
        Debug.Log(report.passed?"VN_LIVE2D_SAMPLE_PLAY_OK":"VN_LIVE2D_SAMPLE_PLAY_FAILED");
        if(camera!=null)camera.targetTexture=null;if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
        EditorApplication.Exit(report.passed?0:1);
    }
}

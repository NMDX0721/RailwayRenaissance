using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RailwayRenaissance.Cab;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Temporary: times the scene camera at 2560x1440 from several views and with one cost switched off at a time. Nothing is saved.
// Batch, WITHOUT -quit: -executeMethod PerfProbe.Run
[InitializeOnLoad]
public static class PerfProbe
{
    const string Key = "PerfProbe.Pending";
    static IEnumerator<bool> script; static double deadline; static int last;

    static PerfProbe() { if (SessionState.GetBool(Key, false)) Start(); }
    public static void Run() { SessionState.SetBool(Key, true); EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); Start(); EditorApplication.isPlaying = true; }
    static void Start() { script = null; deadline = EditorApplication.timeSinceStartup + 500; EditorApplication.update -= Tick; EditorApplication.update += Tick; }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("probe timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount == last || Time.frameCount < 10) return;
            last = Time.frameCount;
            script ??= Script();
            if (!script.MoveNext()) { Log("finished"); Finish(0); }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; EditorApplication.isPlaying = false; EditorApplication.Exit(code); }
    static void Log(string text) => Debug.Log("PERF " + text);
    static IEnumerable<bool> Wait(double seconds) { double end = EditorApplication.timeSinceStartup + seconds; while (EditorApplication.timeSinceStartup < end) yield return true; }

    static IEnumerator<bool> Script()
    {
        AtoLineLauncher.Open(() => { });
        for (int i = 0; i < 600 && !AtoLineLauncher.Running; i++) yield return true;
        foreach (var f in Wait(2)) yield return f;
        var views = Object.FindAnyObjectByType<AtoCameraViews>(); var cam = Camera.main;
        Object.FindAnyObjectByType<CabDaylightEnvironment>()?.SetHour(12f);
        var asset = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        Log("gpu " + SystemInfo.graphicsDeviceName + " asset " + asset.name + " msaa " + asset.msaaSampleCount + " scale " + asset.renderScale + " shadowDist " + asset.shadowDistance + " hdr " + asset.supportsHDR);
        var add = cam.GetUniversalAdditionalCameraData();
        Log("camera renderer index via data; post " + add.renderPostProcessing + " ssao-capable");
        int lights = 0, shadowLights = 0; foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.gameObject.activeInHierarchy) { lights++; if (l.shadows != LightShadows.None) shadowLights++; }
        int rends = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.enabled && r.gameObject.activeInHierarchy);
        Log("active lights " + lights + " shadow lights " + shadowLights + " renderers " + rends);

        {
            var groups = new Dictionary<string, (int n, long tris, int casters, int mats)>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var t = r.transform; string key = t.name; int depth = 0; while (t.parent != null && depth < 2) { t = t.parent; depth++; }
                var top = r.transform; while (top.parent != null) top = top.parent; var p2 = r.transform.parent; key = top.name + " / " + (p2 != null ? (p2.parent != null ? p2.parent.name + "/" : "") + p2.name : r.name);
                long tr = 0; var mf = r.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) for (int m = 0; m < mf.sharedMesh.subMeshCount; m++) tr += mf.sharedMesh.GetIndexCount(m) / 3;
                else if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null) for (int m = 0; m < sk.sharedMesh.subMeshCount; m++) tr += sk.sharedMesh.GetIndexCount(m) / 3;
                groups.TryGetValue(key, out var g); g.n++; g.tris += tr; if (r.shadowCastingMode != ShadowCastingMode.Off) g.casters++; g.mats += r.sharedMaterials.Length; groups[key] = g;
            }
            foreach (var kv in groups.OrderByDescending(k => k.Value.n).Take(22)) Log($"census by count: {kv.Value.n} renderers, {kv.Value.tris / 1000}k tris, {kv.Value.casters} cast shadows, {kv.Value.mats} mats  <- {kv.Key}");
            foreach (var kv in groups.OrderByDescending(k => k.Value.tris).Take(14)) Log($"census by tris: {kv.Value.tris / 1000}k tris, {kv.Value.n} renderers, {kv.Value.casters} cast shadows  <- {kv.Key}");
            Log("static batching flags: " + Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.enabled && r.gameObject.activeInHierarchy && r.isPartOfStaticBatch) + " batched, LODGroups " + Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Length);
        }
        {
            var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            Log($"property blocks on {all.Count(r => r.HasPropertyBlock())} of {all.Length} renderers; unique materials {all.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count()}; unique meshes {all.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null).Select(f => f.sharedMesh).Distinct().Count()}");
            foreach (var g in all.Where(r => r.HasPropertyBlock()).GroupBy(r => r.sharedMaterial != null ? r.sharedMaterial.name : "-").OrderByDescending(g => g.Count()).Take(8)) Log($"  MPB {g.Count()} x {g.Key}");
            foreach (var g in all.GroupBy(r => r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-").OrderByDescending(g => g.Count()).Take(8)) Log($"  shader {g.Count()} x {g.Key}");
        }
        var rt = new RenderTexture(2560, 1440, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        var tex = new Texture2D(1, 1);
        var draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");

        double Time1(int n)
        {
            RenderTexture.active = rt; var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) cam.Render();
            tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); sw.Stop();
            return sw.Elapsed.TotalMilliseconds / n;
        }

        foreach (var (vname, index) in new[] { ("driver", 0), ("walking", 5), ("mouse saloon", AtoCameraViews.MouseFirst + 2), ("outside", 2) })
        {
            views.Show(index); foreach (var f in Wait(1.0)) yield return f;
            cam.targetTexture = rt;
            Time1(4);
            for (int k = 0; k < 3; k++) { AtoRenderQuality.CycleLevel(); yield return true; yield return true; cam.targetTexture = rt; Time1(3); Log($"[{vname}] level {AtoRenderQuality.LevelNames[AtoRenderQuality.Level]} {Time1(20):F2} ms"); }
            {   // GPU resident drawer + small-mesh culling + occlusion culling: only with Forward+ on every renderer
                var list = (ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(asset);
                var modes = new List<RenderingMode>(); foreach (var d in list) if (d is UniversalRendererData ur) { modes.Add(ur.renderingMode); ur.renderingMode = RenderingMode.ForwardPlus; }
                var mode0 = asset.gpuResidentDrawerMode; var occ0 = asset.gpuResidentDrawerEnableOcclusionCullingInCameras; var small0 = asset.smallMeshScreenPercentage;
                asset.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing; asset.smallMeshScreenPercentage = 0f; yield return true; yield return true; yield return true; cam.targetTexture = rt; Time1(4);
                asset.IsGPUResidentDrawerSupportedBySRP(out string why, out var sev); Log($"[{vname}] GRD supported: '{why}'");
                Log($"[{vname}] GRD on {Time1(20):F2} ms");
                asset.smallMeshScreenPercentage = 1f; yield return true; Time1(3); Log($"[{vname}] GRD + small mesh 1% {Time1(20):F2} ms");
                asset.smallMeshScreenPercentage = 3f; yield return true; Time1(3); Log($"[{vname}] GRD + small mesh 3% {Time1(20):F2} ms");
                asset.gpuResidentDrawerEnableOcclusionCullingInCameras = true; yield return true; Time1(3); Log($"[{vname}] GRD + small 3% + occlusion {Time1(20):F2} ms");
                asset.gpuResidentDrawerMode = mode0; asset.gpuResidentDrawerEnableOcclusionCullingInCameras = occ0; asset.smallMeshScreenPercentage = small0;
                int k2 = 0; foreach (var d in list) if (d is UniversalRendererData ur2) ur2.renderingMode = modes[k2++]; yield return true;
            }
            {   // the ambient occlusion pass: off, depth-only source, and as it is
                var list2 = (ScriptableRendererData[])typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(asset);
                ScreenSpaceAmbientOcclusion feat = null; foreach (var d in list2) if (d != null) foreach (var f in d.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion o) feat = o;
                if (feat != null)
                {
                    var fld = typeof(ScreenSpaceAmbientOcclusion).GetField("m_Settings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    object box = fld.GetValue(feat); var srcField = box.GetType().GetField("Source", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); object orig = srcField.GetValue(box);
                    Log($"[{vname}] ssao source {orig} active {feat.isActive}");
                    cam.targetTexture = rt; Time1(3); Log($"[{vname}] ssao as is {Time1(20):F2} ms");
                    srcField.SetValue(box, System.Enum.ToObject(srcField.FieldType, 0)); fld.SetValue(feat, box); feat.Create(); yield return true; yield return true; Time1(3); Log($"[{vname}] ssao depth source {Time1(20):F2} ms");
                    srcField.SetValue(box, orig);
                    var BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var dsField = box.GetType().GetField("Downsample", BF); object ds0 = dsField.GetValue(box);
                    dsField.SetValue(box, true); fld.SetValue(feat, box); feat.Create(); yield return true; yield return true; Time1(3); Log($"[{vname}] ssao half resolution {Time1(20):F2} ms");
                    dsField.SetValue(box, ds0);
                    srcField.SetValue(box, orig); fld.SetValue(feat, box); feat.Create(); feat.SetActive(false); yield return true; yield return true; Time1(3); Log($"[{vname}] ssao off {Time1(20):F2} ms");
                    feat.SetActive(true); feat.Create(); yield return true; yield return true;
                }
            }
            int msaa0 = asset.msaaSampleCount; float scale0 = asset.renderScale; float dist0 = asset.shadowDistance;
            Log($"[{vname}] base {Time1(20):F2} ms  draws {draw.LastValue} tris {tri.LastValue / 1000}k");
            asset.msaaSampleCount = 1; Log($"[{vname}] msaa off {Time1(20):F2} ms"); asset.msaaSampleCount = msaa0;
            asset.renderScale = .67f; Log($"[{vname}] scale .67 {Time1(20):F2} ms"); asset.renderScale = scale0;
            asset.shadowDistance = 0f; Log($"[{vname}] no shadows {Time1(20):F2} ms"); asset.shadowDistance = dist0;
            add.renderPostProcessing = false; Log($"[{vname}] no post {Time1(20):F2} ms"); add.renderPostProcessing = true;
            int mask = cam.cullingMask; var lmask = new List<(Light, bool)>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type != LightType.Directional) { lmask.Add((l, l.enabled)); l.enabled = false; }
            Log($"[{vname}] no extra lights {Time1(20):F2} ms"); foreach (var (l, on) in lmask) l.enabled = on;
            cam.cullingMask = 0; Log($"[{vname}] draw nothing {Time1(20):F2} ms"); cam.cullingMask = mask;
            cam.targetTexture = null;
            yield return true;
        }
    }
}

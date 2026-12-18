using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// Render-cost probe for Suiyue: draw calls, SetPass calls, triangles, vertices and average render time for a
    /// close-up and a medium story shot under the same lighting. Output lines start with "[Perf]".
    /// </summary>
    public static class SuiyuePerfProbe
    {
        const string PrefabPath = "Assets/Prefabs/Characters/Suiyue_Base.prefab";

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        public static void Run()
        {
            // optional what-if switches: -perfShadow <res>,<cascades>   -perfMergeEye 1
            var shadowArg = Arg("-perfShadow");
            if (shadowArg != null)
            {
                var parts = shadowArg.Split(',');
                foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                    var so = new SerializedObject(asset);
                    so.FindProperty("m_MainLightShadowmapResolution").intValue = int.Parse(parts[0]);
                    so.FindProperty("m_ShadowCascadeCount").intValue = int.Parse(parts[1]);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                Debug.Log($"[Perf] shadow override {shadowArg}");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sunGo = new GameObject("KeySun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.0f; sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.shadows = LightShadows.Soft; sunGo.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fillGo = new GameObject("Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.28f; fill.color = new Color(0.84f, 0.90f, 1.0f);
            fill.shadows = LightShadows.None; fillGo.transform.rotation = Quaternion.Euler(20f, -45f, 0f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (Arg("-perfMergeEye") == "1")
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.name == "Suiyue_Body" && smr.sharedMaterials.Length > 1)
                    {
                        var m = smr.sharedMaterials; m[1] = m[0]; smr.sharedMaterials = m;
                        Debug.Log("[Perf] eye slot merged into skin material");
                    }
            int meshTris = 0, meshVerts = 0, renderers = 0, subMeshes = 0;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
                renderers++; meshVerts += smr.sharedMesh.vertexCount; subMeshes += smr.sharedMesh.subMeshCount;
                for (int s = 0; s < smr.sharedMesh.subMeshCount; s++) meshTris += (int)(smr.sharedMesh.GetIndexCount(s) / 3);
            }
            Debug.Log($"[Perf] mesh skinned renderers={renderers} submeshes={subMeshes} vertices={meshVerts} triangles={meshTris}");

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.92f, 0.92f, 0.94f, 1f);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;

            // forward draws = one per submesh/material slot; each distinct material is one SRP-Batcher batch / SetPass
            var mats = new System.Collections.Generic.HashSet<Material>();
            int slots = 0, hairTris = 0, bodyTris = 0;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
                var ms = smr.sharedMaterials;
                for (int i = 0; i < ms.Length && i < smr.sharedMesh.subMeshCount; i++)
                {
                    slots++; if (ms[i] != null) mats.Add(ms[i]);
                    int tr = (int)(smr.sharedMesh.GetIndexCount(i) / 3);
                    Debug.Log($"[Perf] slot {smr.name}[{i}] material={(ms[i] != null ? ms[i].name : "null")} shader={(ms[i] != null ? ms[i].shader.name : "")} triangles={tr}");
                }
            }
            Debug.Log($"[Perf] forward draw calls (submesh slots)={slots} distinct materials (SetPass/batches)={mats.Count}");

            var shots = new (string name, Vector3 pos, Vector3 look, float fov)[]
            {
                ("closeup", new Vector3(0.065f, 1.55f, 0.96f), new Vector3(0f, 1.525f, 0f), 23f),
                ("medium", new Vector3(0.1f, 1.30f, 2.8f), new Vector3(0f, 1.2f, 0f), 24f),
            };
            const int w = 1920, h = 1080, warm = 20, runs = 200;
            var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            foreach (var shot in shots)
            {
                cam.transform.position = shot.pos; cam.transform.LookAt(shot.look); cam.fieldOfView = shot.fov;
                var rt = RenderTexture.GetTemporary(desc);
                cam.targetTexture = rt;
                for (int i = 0; i < warm; i++) cam.Render();
                var rd = RenderTexture.active; RenderTexture.active = rt;
                var t0 = new Texture2D(2, 2, TextureFormat.RGB24, false); t0.ReadPixels(new Rect(0, 0, 2, 2), 0, 0);
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < runs; i++) cam.Render();
                t0.ReadPixels(new Rect(0, 0, 2, 2), 0, 0);          // forces the GPU to finish all queued frames
                sw.Stop();
                RenderTexture.active = rd; cam.targetTexture = null; Object.DestroyImmediate(t0); RenderTexture.ReleaseTemporary(rt);
                Debug.Log($"[Perf] shot={shot.name} synced_ms_per_frame={sw.Elapsed.TotalMilliseconds / runs:F3}");
            }
            EditorApplication.Exit(0);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 草本植被评审：近景、中景、低机位、车窗、黄昏五组固定机位（机位只由线路和生态图决定，改草不会挪动），
    /// 记录草的实例数、三角面、网格与实例内存、渲染耗时，以及相机挪动 2 毫米时画面的变化比例（细叶闪烁的参考值）。
    /// 全是编辑器里的数字，不是打包版性能。环境变量 GRASS_REVIEW_OUT 指定输出目录。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengGrassReview
    {
        const string PendingKey = "WufengGrassReview.Pending";
        const int Width = 2560, Height = 1440;
        static double deadline;
        static IEnumerator job;
        static int jobFrame;

        static WufengGrassReview()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 400.0;
            EditorApplication.update += Tick;
        }

        const string MeadowShader = "Assets/Resources/Shaders/AnimeMeadow.shader", MeadowMaterial = "Assets/Resources/Shaders/AnimeMeadow.mat";

        public static void Batch()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(MeadowShader);
            if (shader != null && AssetDatabase.LoadAssetAtPath<Material>(MeadowMaterial) == null)
            {
                AssetDatabase.CreateAsset(new Material(shader) { enableInstancing = true }, MeadowMaterial);
                AssetDatabase.SaveAssets();
            }
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 400.0;
            EditorApplication.update += Tick;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("timeout"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4 || Time.frameCount == jobFrame) return;
            jobFrame = Time.frameCount;
            try
            {
                job ??= Run();
                if (!job.MoveNext()) Finish(null);
            }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(PendingKey, false);
            if (error == null) Debug.Log("WUFENG_GRASS_REVIEW_OK");
            else Debug.LogError("WUFENG_GRASS_REVIEW_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        static float Ground(float x, float z)
        {
            var terrain = WufengSite.TileAt(x, z);
            return terrain == null ? 0f : terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        static Vector3 On(Vector3 p, float lift) => new(p.x, Ground(p.x, p.z) + lift, p.z);

        /// <summary>线路 s 处两侧找一块草厚、周围没有树和石头、从车窗看得见的缓坡。要在那一带铺好之后调用。</summary>
        static Vector3 Meadow(RailwayCorridorAlignment alignment, WufengGroundScatter litter, float s, out float at)
        {
            Vector3 best = default;
            float score = -9f;
            at = s;
            for (float along = -100f; along <= 100f; along += 5f)
            for (float lateral = 10f; lateral <= 30f; lateral += 4f)
            foreach (float side in new[] { -1f, 1f })
            {
                var here = alignment.SampleAt(s + along);
                var p = here.Position + here.Right * (lateral * side);
                var terrain = WufengSite.TileAt(p.x, p.z);
                if (terrain == null || !WufengSite.Clear(p.x, p.z, 2.5f) || WufengSite.Wet(p.x, p.z, 2f)) continue;
                if (litter.Blocked(p.x, p.z, 4.5f)) continue;
                var eye = here.Position + Vector3.up * 3f;
                if (Physics.Linecast(eye, On(p, 0.3f))) continue;                 // 挡墙、地面起伏挡住的不要
                float slope = 0f, cover = 0f;
                for (int k = 0; k < 9; k++)
                {
                    float x = p.x + (k % 3 - 1) * 2f, z = p.z + (k / 3 - 1) * 2f;
                    var local = new Vector3(x, 0f, z) - terrain.transform.position;
                    slope = Mathf.Max(slope, terrain.terrainData.GetSteepness(local.x / terrain.terrainData.size.x, local.z / terrain.terrainData.size.z));
                    cover += WufengEcology.At(x, z).cover / 9f;
                }
                float value = cover - Mathf.Max(0f, slope - 14f) * 0.03f;
                if (value > score) { score = value; best = p; at = s + along; }
            }
            if (score <= -9f) throw new Exception("No open meadow near K" + s);
            return On(best, 0f);
        }

        // 某一类（草丛 0、三叶草 3、野花 6）里离 near 最近的一株；hue：-1 不限，0 白，1 黄，2 蓝（与着色器的分区一致）
        static Vector3? FindInstance(WufengGrassField turf, int kind, Vector3 near, int hue, float within)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
            var set = new HashSet<int>(((List<int>[])typeof(WufengGrassField).GetField("byKind", any).GetValue(turf))[kind]);
            var patches = (IDictionary)typeof(WufengGrassField).GetField("patches", any).GetValue(turf);
            Vector3? best = null; float bestD = within * within;
            foreach (var patch in patches.Values)
                foreach (var sub in (Array)patch.GetType().GetField("subs").GetValue(patch))
                {
                    var all = (Matrix4x4[][])sub.GetType().GetField("all").GetValue(sub);
                    foreach (int i in set)
                        foreach (var m in all[i])
                        {
                            float dx = m.m03 - near.x, dz = m.m23 - near.z, d = dx * dx + dz * dz;
                            if (d >= bestD || d < 1.5f * 1.5f) continue;
                            if (hue >= 0)
                            {
                                float h = Mathf.PerlinNoise(m.m03 * 0.17f + 4f, m.m23 * 0.17f);
                                if ((h > 0.56f ? 1 : h < 0.36f ? 2 : 0) != hue) continue;
                            }
                            bestD = d; best = new Vector3(m.m03, m.m13, m.m23);
                        }
                }
            return best;
        }

        // 画面里能看到的实例与三角面，按绘制时的细节级
        static (long inst, long tri, long[] lodTri) Visible(WufengGrassField turf, Camera cam, Vector3 eye)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
            float nearRange = (float)typeof(WufengGrassField).GetField("NearRange", BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
            float midRange = (float)typeof(WufengGrassField).GetField("MidRange", BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var models = (IList)typeof(WufengGrassField).GetField("models", any).GetValue(turf);
            var meshes = models.Cast<object>().Select(m => (Mesh[])m.GetType().GetField("mesh").GetValue(m)).ToArray();
            var patches = (IDictionary)typeof(WufengGrassField).GetField("patches", any).GetValue(turf);
            long inst = 0, tri = 0; var lodTri = new long[3];
            foreach (var patch in patches.Values)
                foreach (var sub in (Array)patch.GetType().GetField("subs").GetValue(patch))
                {
                    var st = sub.GetType();
                    var bounds = (Bounds)st.GetField("bounds").GetValue(sub);
                    float d = Mathf.Sqrt(bounds.SqrDistance(eye));
                    if (d > 80f || !GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                    int lod = d < nearRange ? 0 : d < midRange ? 1 : 2;
                    var list = (Matrix4x4[][])st.GetField(lod == 2 ? "far" : "all").GetValue(sub);
                    for (int i = 0; i < meshes.Length; i++)
                    {
                        if (meshes[i][lod] == null || list[i].Length == 0) continue;
                        long t = (long)meshes[i][lod].GetIndexCount(0) / 3 * list[i].Length;
                        inst += list[i].Length; tri += t; lodTri[lod] += t;
                    }
                }
            return (inst, tri, lodTri);
        }

        static Dictionary<string, Mesh> LoadMicro()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Vegetation/WF_Grass_Micro.fbx");
            if (go == null) throw new Exception("WF_Grass_Micro.fbx is missing; run the builder with GRASS_MICRO_FILE=1");
            return go.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name, f => f.sharedMesh);
        }

        // 把这些种类的细节层级 0 换成微观档网格；其他种类用普通档（首次调用时记下）
        static void UseMicro(WufengGrassField turf, string[] kinds, Dictionary<string, Mesh> micro, Dictionary<string, Mesh> std)
        {
            var models = (IList)typeof(WufengGrassField).GetField("models", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(turf);
            foreach (var m in models)
            {
                var key = (string)m.GetType().GetField("key").GetValue(m);
                var meshes = (Mesh[])m.GetType().GetField("mesh").GetValue(m);
                if (!std.ContainsKey(key)) std[key] = meshes[0];
                micro.TryGetValue("VEG_" + key + "_L0", out var alt);
                meshes[0] = kinds.Contains(key.Split('_')[0]) && alt != null ? alt : std[key];
            }
        }

        static IEnumerator Run()
        {
            var output = Environment.GetEnvironmentVariable("GRASS_REVIEW_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/grass_review";
            if (Directory.Exists(output) && !output.Replace('\\', '/').StartsWith("Library/") && Directory.GetFiles(output, "*.png").Length > 0)
                throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);

            var cam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            var turf = UnityEngine.Object.FindAnyObjectByType<WufengGrassField>();
            var litter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (cam == null || turf == null || alignment == null || !WufengAnimeInterior.On) throw new Exception("Scene is missing camera, grass or alignment");
            alignment.EnsureBuilt();
            if (driver != null) driver.ReviewPanelVisible = false;
            if (views != null) views.WorldWalkSuspended = true;
            if (bridge != null) bridge.enabled = false;
            cam.transform.SetParent(null, true);
            var hud = GameObject.Find("Ato_Hud");
            if (hud != null) hud.SetActive(false);
            foreach (var r in cam.GetComponentsInChildren<Renderer>(false)) r.enabled = false;
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            yield return null;

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            int msaa = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa };
            rt.Create();
            float nearClip = cam.nearClipPlane;
            var sun = -RenderSettings.sun.transform.forward;
            var sunFlat = new Vector3(sun.x, 0f, sun.z).normalized;

            var spots = new Vector3[2];
            var where = new float[2];
            foreach (var (i, s) in new[] { (0, 5200f), (1, 3500f) })
            {
                var stand = alignment.SampleAt(s);
                for (int warm = 0; warm < 30; warm++)
                {
                    cam.transform.SetPositionAndRotation(stand.Position + Vector3.up * 3f, Quaternion.LookRotation(stand.Forward, Vector3.up));
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    yield return null;
                }
                spots[i] = Meadow(alignment, litter, s, out where[i]);
            }
            var a = spots[0];
            var b = spots[1];
            var window = alignment.SampleAt(where[0] - 6f);
            var side = Quaternion.Euler(0f, 90f, 0f) * sunFlat;
            // 名称, 机位, 注视点, 视角, 钟点
            var shots = new List<(string name, Vector3 from, Vector3 to, float fov, float hour, bool measure)>

            {
                ("1_close", On(a - side * 1.5f, 1.15f), On(a, 0.12f), 48f, 9.5f, true),
                ("2_mid", On(a - side * 9f, 3.2f), On(a + side * 2f, 0.3f), 50f, 9.5f, true),
                ("3_low_backlit", On(a - sunFlat * 2.2f, 0.28f), On(a + sunFlat * 1.5f, 0.28f), 55f, 9.5f, true),
                ("4_window", window.Position + Vector3.up * 3f, a + Vector3.up * 0.2f, 50f, 9.5f, true),
                ("5_dusk", On(b - side * 3.5f, 1.4f), On(b + side * 0.5f, 0.2f), 52f, 17.6f, true),
                ("6_mouse_eye", On(a - side * 0.7f, 0.04f), On(a + side * 1.2f, 0.05f), 60f, 9.5f, true),
            };
            // 近景单张：在草甸一带找实物（草丛、三叶草、三种颜色的野花），从侧面 0.4~0.5 米看
            var only = Environment.GetEnvironmentVariable("GRASS_ONLY");
            if (!string.IsNullOrEmpty(only)) shots.RemoveAll(x => !only.Split(',').Contains(x.name));
            for (int warm = 0; warm < 8; warm++)
            {                                            // 镜头先挪到草甸，让这一带的草长出来再找
                cam.transform.SetPositionAndRotation(On(a - side * 3f, 1.5f), Quaternion.LookRotation(On(a, 0.2f) - On(a - side * 3f, 1.5f), Vector3.up));
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                yield return null;
            }
            foreach (var (tag, kind, hue, dist, up, look) in new[] { ("7_blade_close", 0, -1, 0.55f, 0.28f, 0.14f), ("8_clover_close", 3, -1, 0.34f, 0.2f, 0.03f),
                         ("9_flower_yellow", 6, 1, 0.34f, 0.16f, 0.12f), ("10_flower_white", 6, 0, 0.34f, 0.16f, 0.12f), ("11_flower_blue", 6, 2, 0.34f, 0.16f, 0.12f) })
            {
                var hit = FindInstance(turf, kind, a, hue, 60f);
                if (hit == null) { Debug.Log("WUFENG_GRASS_CLOSE_MISSING " + tag); continue; }
                var t = hit.Value;
                if (string.IsNullOrEmpty(only) || only.Split(',').Contains(tag)) shots.Add((tag, t + side * dist + Vector3.up * up, t + Vector3.up * look, 38f, 9.5f, false));
            }

            var report = new StringBuilder();
            report.AppendLine("草本植被记录（编辑器内估计，非打包版性能）");
            report.AppendLine($"time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={Width}x{Height} msaa={msaa} renderScale={(urp != null ? urp.renderScale : 1f)}");
            {                                            // 半宽向量核对：叶片两边顶点之间应等于两倍半宽
                var kit = Resources.Load<GameObject>("Vegetation/WF_Grass_Kit");
                var filter = kit != null ? kit.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "VEG_straw_0_L0") : null;
                if (filter != null)
                {
                    var mesh = filter.sharedMesh;
                    using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                    using var v = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                    using var s = new Unity.Collections.NativeArray<Vector2>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                    using var c = new Unity.Collections.NativeArray<Vector2>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                    data[0].GetVertices(v);
                    data[0].GetUVs(1, s);
                    data[0].GetUVs(2, c);
                    int tried = 0, right = 0;
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (c[i].y > -0.5f) continue;
                        var half = new Vector3(s[i].x, s[i].y, c[i].x);
                        var want = v[i] - half * 2f;
                        tried++;
                        for (int j = 0; j < v.Length; j++)
                            if (c[j].y > 0.5f && (v[j] - want).magnitude < half.magnitude * 0.1f) { right++; break; }
                    }
                    Debug.Log($"WUFENG_GRASS_SIDE matched={right}/{tried} scale={filter.transform.lossyScale}");
                }
            }
            report.AppendLine($"spots: meadowA={a} meadowB={b} windowS={where[0] - 6f:F0}");
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            foreach (var shot in shots)
            {
                CorridorAtmosphereController.Current?.SetHour(shot.hour);
                void Aim(Vector3 shift)
                {
                    cam.transform.SetPositionAndRotation(shot.from + shift, Quaternion.LookRotation(shot.to - shot.from, Vector3.up));
                    cam.fieldOfView = shot.fov;
                    var light = RenderSettings.sun;
                    Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                }
                cam.nearClipPlane = shot.name == "6_mouse_eye" ? 0.02f : nearClip;       // 贴地小视角：近裁面太大会切进坡面
                for (int warm = 0; warm < 30; warm++)
                {
                    Aim(Vector3.zero);
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    yield return null;
                }

                Color32[] Take()
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    var small = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(rt, small);
                    var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                    var active = RenderTexture.active;
                    RenderTexture.active = small;
                    tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(small);
                    var pixels = tex.GetPixels32();
                    UnityEngine.Object.DestroyImmediate(tex);
                    return pixels;
                }

                Aim(Vector3.zero);
                var still = Take();
                var png = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                png.SetPixels32(still);
                File.WriteAllBytes(Path.Combine(output, shot.name + ".png"), png.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(png);

                if (!shot.measure) { report.AppendLine($"{shot.name}: close-up only, from={shot.from} to={shot.to}"); yield return null; continue; }
                if (shot.name == "6_mouse_eye")
                {                                            // 左下角的蓝绿色是什么：沿视口左下角射线看第一个撞到的东西
                    foreach (var vp in new[] { new Vector2(0.02f, 0.03f), new Vector2(0.06f, 0.08f), new Vector2(0.1f, 0.12f) })
                    {
                        var ray = cam.ViewportPointToRay(vp);
                        report.AppendLine(Physics.Raycast(ray, out var rh, 80f, ~0, QueryTriggerInteraction.Collide)
                            ? $"mouse_eye corner ray {vp}: {rh.collider.name} ({rh.collider.GetType().Name}) at {rh.distance:F2} m" : $"mouse_eye corner ray {vp}: nothing hit");
                    }
                }

                // 相机横移 2 毫米：亮度跳变超过 20/255 的像素比例
                // 旧口径：横移 2 毫米（贴地近景里会带来几个像素的视差，不全是闪烁）；新口径：在注视距离上横移 0.25 个像素
                float subpixel = (shot.to - shot.from).magnitude * 0.25f / (0.5f * Height / Mathf.Tan(shot.fov * 0.5f * Mathf.Deg2Rad));
                double Jitter(bool grass, float amount = 0.002f)
                {
                    turf.enabled = grass;
                    Aim(Vector3.zero);
                    var one = Take();
                    Aim(cam.transform.right * amount);
                    var two = Take();
                    int changed = 0;
                    for (int i = 0; i < one.Length; i++)
                    {
                        int d = (one[i].r * 3 + one[i].g * 6 + one[i].b) - (two[i].r * 3 + two[i].g * 6 + two[i].b);
                        if (Mathf.Abs(d) > 200) changed++;
                    }
                    turf.enabled = true;
                    return changed * 100.0 / one.Length;
                }
                if (Environment.GetEnvironmentVariable("GRASS_AB") == "1")
                {                                            // 同一进程里交替换网格：只换细节层级 0 的近景网格，轮流量整帧耗时（中位数与波动）
                    var micro = LoadMicro();
                    var sets = new (string tag, string[] kinds)[] { ("std", new string[0]), ("microTussock", new[] { "tussock" }), ("microClover", new[] { "clover" }),
                                                                   ("microFlowers", new[] { "daisy" }), ("microAll", new[] { "tussock", "clover", "daisy" }) };
                    var times = sets.ToDictionary(x => x.tag, x => new List<double>());
                    var back = new Dictionary<string, Mesh>();
                    var probe2 = new Texture2D(1, 1, TextureFormat.RGB24, false);
                    const int abRounds = 9, abFrames = 10;
                    for (int r = 0; r < abRounds; r++)
                        for (int k = 0; k < sets.Length; k++)
                        {
                            var set = sets[(k + r) % sets.Length];                 // 每轮换起点，抵消时间漂移
                            UseMicro(turf, set.kinds, micro, back);
                            Aim(Vector3.zero);
                            var watch = new System.Diagnostics.Stopwatch();
                            cam.targetTexture = rt;
                            for (int f = -3; f < abFrames; f++)
                            {
                                if (f == 0) watch.Start();
                                cam.Render();
                                var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
                                Graphics.Blit(rt, small);
                                var act = RenderTexture.active; RenderTexture.active = small;
                                probe2.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                                RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                            }
                            watch.Stop(); cam.targetTexture = null;
                            times[set.tag].Add(watch.Elapsed.TotalMilliseconds / abFrames);
                        }
                    UnityEngine.Object.DestroyImmediate(probe2);
                    UseMicro(turf, new string[0], micro, back);
                    var ab = new StringBuilder($"AB {shot.name}:");
                    foreach (var set in sets)
                    {
                        var list = times[set.tag]; list.Sort();
                        ab.Append($" {set.tag}={list[list.Count / 2]:F2}ms[{list[1]:F2}..{list[list.Count - 2]:F2}]");
                    }
                    report.AppendLine(ab.ToString());
                    yield return null;
                    continue;
                }
                if (Environment.GetEnvironmentVariable("GRASS_FLICKER") == "1")
                {                                            // 每次只改一项，量相机挪 2 毫米后画面变化的像素比例
                    var line = new StringBuilder($"FLICKER {shot.name}:");
                    var msaaOf = new Action<int>(n => { rt.Release(); rt.antiAliasing = n; rt.Create(); });
                    (string tag, Action on, Action off)[] vars =
                    {
                        ("base", () => { }, () => { }),
                        ("noShadowRecv", () => turf.ReceiveShadows = false, () => turf.ReceiveShadows = true),
                        ("lodAll0", () => WufengGrassField.ForceLod = 0, () => WufengGrassField.ForceLod = -1),
                        ("lodAll1", () => WufengGrassField.ForceLod = 1, () => WufengGrassField.ForceLod = -1),
                        ("msaa1", () => msaaOf(1), () => msaaOf(msaa)),
                        ("msaa2", () => msaaOf(2), () => msaaOf(msaa)),
                        ("msaa8", () => msaaOf(8), () => msaaOf(msaa)),
                    };
                    foreach (var v in vars)
                    {
                        v.on();
                        for (int w = 0; w < 3; w++) { Aim(Vector3.zero); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }
                        double flick = Jitter(true), sub = Jitter(true, subpixel);
                        Aim(Vector3.zero);
                        var lp = Take(); double lum = 0; for (int i = 0; i < lp.Length; i += 7) lum += lp[i].r * 0.3 + lp[i].g * 0.59 + lp[i].b * 0.11;
                        line.Append($" {v.tag}={flick:F2}|{sub:F2}/L{lum / (lp.Length / 7):F1}");
                        v.off();
                    }
                    report.AppendLine(line.ToString());
                    yield return null;
                    continue;
                }
                double withGrass = Jitter(true), without = Jitter(false), subGrass = Jitter(true, subpixel), subBare = Jitter(false, subpixel);

                // 草的实例与三角面：画面里能看到的块，按绘制时的分级算
                Aim(Vector3.zero);
                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                var models = (IList)typeof(WufengGrassField).GetField("models", hidden).GetValue(turf);
                var patches = (IDictionary)typeof(WufengGrassField).GetField("patches", hidden).GetValue(turf);
                var meshes = models.Cast<object>().Select(m => (Mesh[])m.GetType().GetField("mesh").GetValue(m)).ToArray();
                float nearRange = (float)typeof(WufengGrassField).GetField("NearRange", BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
                float midRange = (float)typeof(WufengGrassField).GetField("MidRange", BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
                long instances = 0, triangles = 0, held = 0; var byLodI = new long[3]; var byLodT = new long[3];
                foreach (var patch in patches.Values)
                {
                    var type = patch.GetType();
                    foreach (var sub in (Array)type.GetField("subs").GetValue(patch))
                    {
                    var st = sub.GetType();
                    var bounds = (Bounds)st.GetField("bounds").GetValue(sub);
                    var all = (Matrix4x4[][])st.GetField("all").GetValue(sub);
                    var far = (Matrix4x4[][])st.GetField("far").GetValue(sub);
                    held += all.Sum(x => (long)x.Length) + far.Sum(x => (long)x.Length);
                    float d = Mathf.Sqrt(bounds.SqrDistance(shot.from));
                    if (d > 80f || !GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                    int lod = d < nearRange ? 0 : d < midRange ? 1 : 2;
                    for (int i = 0; i < meshes.Length; i++)
                    {
                        var list = lod == 2 ? far[i] : all[i];
                        if (meshes[i][lod] == null || list.Length == 0) continue;
                        instances += list.Length;
                        triangles += (long)meshes[i][lod].GetIndexCount(0) / 3 * list.Length;
                        byLodI[lod] += list.Length; byLodT[lod] += (long)meshes[i][lod].GetIndexCount(0) / 3 * list.Length;
                    }
                    }
                }
                long meshBytes = meshes.SelectMany(x => x).Where(x => x != null).Distinct().Sum(x => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(x));

                if (Environment.GetEnvironmentVariable("GRASS_DIAG") == "1")
                {                                            // 拆解：全分辨率 / 极小分辨率（只剩提交和顶点）/ 单倍采样 / 不受阴影
                    double Frames(RenderTexture target, bool grass, bool shadows)
                    {
                        turf.enabled = grass;
                        turf.ReceiveShadows = shadows;
                        Aim(Vector3.zero);
                        var watch = new System.Diagnostics.Stopwatch();
                        var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
                        cam.targetTexture = target;
                        for (int f = -3; f < 10; f++)
                        {
                            if (f == 0) watch.Start();
                            cam.Render();
                            var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
                            Graphics.Blit(target, small);
                            var active = RenderTexture.active;
                            RenderTexture.active = small;
                            one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                            RenderTexture.active = active;
                            RenderTexture.ReleaseTemporary(small);
                        }
                        watch.Stop();
                        cam.targetTexture = null;
                        turf.enabled = true;
                        turf.ReceiveShadows = true;
                        UnityEngine.Object.DestroyImmediate(one);
                        return watch.Elapsed.TotalMilliseconds / 10;
                    }
                    var tiny = new RenderTexture(160, 90, 24, RenderTextureFormat.ARGB32);
                    var flat = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                    tiny.Create();
                    flat.Create();
                    var text = new StringBuilder($"{shot.name}:");
                    foreach (var (tag, target, shadows) in new[] { ("full", rt, true), ("tiny", tiny, true), ("msaa1", flat, true), ("noShadow", rt, false) })
                    {
                        var diffs = new List<double>();
                        for (int r = 0; r < 9; r++)
                        {
                            double on = 0, off = 0;
                            if (r % 2 == 0) { on = Frames(target, true, shadows); off = Frames(target, false, shadows); }
                            else { off = Frames(target, false, shadows); on = Frames(target, true, shadows); }
                            diffs.Add(on - off);
                        }
                        diffs.Sort();
                        text.Append($" {tag}={diffs[4]:F2}ms[{diffs[2]:F2}..{diffs[6]:F2}]");
                    }
                    Frames(rt, true, true);
                    text.Append($" drawCalls={turf.DrawCalls} submitMs={turf.SubmitMs:F2}");
                    Debug.Log("WUFENG_GRASS_DIAG " + text);
                    tiny.Release();
                    flat.Release();
                    continue;
                }

                // 渲染耗时：有草和没草交替各画几轮，取差值中位数
                const int rounds = 11, frames = 12;
                var cost = new List<double>(); var gpuCost = new List<double>(); var frameTimes = new FrameTiming[1];
                var total = new List<double>();
                var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                double Time1(bool grass, out double gpu)
                {
                    double gpuSum = 0; int gpuN = 0;
                    turf.enabled = grass;
                    Aim(Vector3.zero);
                    var watch = new System.Diagnostics.Stopwatch();
                    cam.targetTexture = rt;
                    for (int f = -3; f < frames; f++)
                    {
                        if (f == 0) watch.Start();
                        cam.Render();
                        var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
                        Graphics.Blit(rt, small);
                        var active = RenderTexture.active;
                        RenderTexture.active = small;
                        probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);      // 等 GPU 画完
                        RenderTexture.active = active;
                        RenderTexture.ReleaseTemporary(small);
                        if (f >= 0) { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, frameTimes) > 0 && frameTimes[0].gpuFrameTime > 0) { gpuSum += frameTimes[0].gpuFrameTime; gpuN++; } }
                    }
                    watch.Stop();
                    cam.targetTexture = null;
                    turf.enabled = true;
                    gpu = gpuN > 0 ? gpuSum / gpuN : -1;
                    return watch.Elapsed.TotalMilliseconds / frames;
                }
                for (int r = 0; r < rounds; r++)
                {
                    double on, off, gOn, gOff;
                    if (r % 2 == 0) { on = Time1(true, out gOn); off = Time1(false, out gOff); }
                    else { off = Time1(false, out gOff); on = Time1(true, out gOn); }
                    cost.Add(on - off);
                    if (gOn >= 0 && gOff >= 0) gpuCost.Add(gOn - gOff);
                    total.Add(on);
                }
                UnityEngine.Object.DestroyImmediate(probe);
                cost.Sort(); gpuCost.Sort();
                total.Sort();

                report.AppendLine($"{shot.name}: visibleInstances={instances} visibleTriangles={triangles} byLod(inst/tri)=L0:{byLodI[0]}/{byLodT[0]} L1:{byLodI[1]}/{byLodT[1]} L2:{byLodI[2]}/{byLodT[2]} heldInstances={held} " +
                    $"meshKB={meshBytes / 1024} instanceKB={held * 64 / 1024} grassMs={cost[rounds / 2]:F2} (range {cost[0]:F2}..{cost[rounds - 1]:F2}) gpuGrassMs={(gpuCost.Count > 0 ? gpuCost[gpuCost.Count / 2].ToString("F2") + " (range " + gpuCost[0].ToString("F2") + ".." + gpuCost[gpuCost.Count - 1].ToString("F2") + ")" : "unavailable")} frameMs={total[rounds / 2]:F2} " +
                    $"jitterPct withGrass={withGrass:F2} noGrass={without:F2} subpixelPct withGrass={subGrass:F2} noGrass={subBare:F2} from={shot.from} to={shot.to}");
                yield return null;
            }
            if (Environment.GetEnvironmentVariable("GRASS_SEQUENCE") != "0")
            {
                // 连续帧：每帧记可见实例、三角面、草覆盖率、草的平均亮度，隔几帧存一张图；LOD 边界与行车速度各一组
                var driveAt = where[0] - 6f;
                var walks = new (string tag, int count, int save, float fov, Func<int, (Vector3 eye, Vector3 look)> pose)[]
                {
                    ("lodwalk", 120, 8, 55f, f => { var at = a - side * (30f - 0.25f * f); return (On(at, 1.2f), On(at + side * 6f, 0.25f)); }),
                    ("drive", 90, 6, 60f, f =>
                    {
                        var p = alignment.SampleAt(driveAt - 30f + f * 0.67f);              // 20 米每秒、30 帧每秒
                        return (p.Position + Vector3.up * 3f, p.Position + Vector3.up * 3f + p.Forward * 30f + Vector3.down * 3f);
                    }),
                };
                foreach (var walk in walks)
                {
                    var seqDir = Path.Combine(output, "seq_" + walk.tag); Directory.CreateDirectory(seqDir);
                    var csv = new StringBuilder("frame,metres,instances,triangles,L0tri,L1tri,L2tri,drawCalls,coveragePct,grassLuma\n");
                    CorridorAtmosphereController.Current?.SetHour(9.5f);
                    Color32[] Grab()
                    {
                        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                        var small = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
                        Graphics.Blit(rt, small);
                        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                        var active = RenderTexture.active; RenderTexture.active = small;
                        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        RenderTexture.active = active; RenderTexture.ReleaseTemporary(small);
                        var px = tex.GetPixels32(); UnityEngine.Object.DestroyImmediate(tex); return px;
                    }
                    for (int f = 0; f < walk.count; f++)
                    {
                        var (eye, look) = walk.pose(f);
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
                        cam.fieldOfView = walk.fov;
                        var light = RenderSettings.sun;
                        Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                        for (int warm = 0; warm < 2; warm++) { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }
                        turf.enabled = false; var bare = Grab();
                        turf.enabled = true; var full = Grab();
                        int covered = 0; double luma = 0;
                        for (int i = 0; i < full.Length; i++)
                        {
                            int d = Mathf.Abs((full[i].r * 3 + full[i].g * 6 + full[i].b) - (bare[i].r * 3 + bare[i].g * 6 + bare[i].b));
                            if (d > 120) { covered++; luma += (full[i].r * 0.3 + full[i].g * 0.59 + full[i].b * 0.11); }
                        }
                        var seen = Visible(turf, cam, eye);
                        double metres = walk.tag == "drive" ? f * 0.67 : f * 0.25;
                        csv.AppendLine($"{f},{metres:F2},{seen.inst},{seen.tri},{seen.lodTri[0]},{seen.lodTri[1]},{seen.lodTri[2]},{turf.DrawCalls},{covered * 100.0 / full.Length:F2},{(covered > 0 ? luma / covered : 0):F1}");
                        if (f % walk.save == 0)
                        {
                            var png2 = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                            png2.SetPixels32(full);
                            File.WriteAllBytes(Path.Combine(seqDir, $"frame_{f:D3}.png"), png2.EncodeToPNG());
                            UnityEngine.Object.DestroyImmediate(png2);
                        }
                    }
                    File.WriteAllText(Path.Combine(output, "sequence_" + walk.tag + ".csv"), csv.ToString());
                }
            }
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllText(Path.Combine(output, "report.txt"), report.ToString());
            Debug.Log("WUFENG_GRASS_COST\n" + report);
        }
    }
}

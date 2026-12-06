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
    /// 灌木评审：近景、中景、车窗、低机位逆光、黄昏、微型角色视角六组固定机位（机位由线路与现有灌木位置决定，
    /// 换灌木模型不会挪动位置），外加独立资产展示。记录可见灌木实例数、各 LOD 实例、三角面、绘制批次、
    /// 整帧耗时与灌木开/关的整帧差（编辑器内数字，不是打包版性能；GPU 耗时不可得）。
    /// 环境变量 SHRUB_REVIEW_OUT 指定输出目录；SHRUB_ONLY 逗号分隔只拍某几张；SHRUB_SHOWCASE=0 跳过资产展示。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengShrubReview
    {
        const string PendingKey = "WufengShrubReview.Pending";
        const int Width = 2560, Height = 1440;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        static double deadline;
        static IEnumerator job;
        static int jobFrame;

        static WufengShrubReview()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            deadline = EditorApplication.timeSinceStartup + 900.0;
            EditorApplication.update += Tick;
        }

        const string ShrubShader = "Assets/Resources/Shaders/AnimeShrub.shader", ShrubMaterial = "Assets/Resources/Shaders/AnimeShrub.mat";

        public static void Batch()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShrubShader);
            if (shader != null && AssetDatabase.LoadAssetAtPath<Material>(ShrubMaterial) == null)
            {
                AssetDatabase.CreateAsset(new Material(shader) { enableInstancing = true }, ShrubMaterial);
                AssetDatabase.SaveAssets();
            }
            foreach (var tag in new[] { "R1", "R2" })
            {
                var r1Shader = AssetDatabase.LoadAssetAtPath<Shader>($"Assets/Editor/ReviewBaselines/AnimeShrub_{tag}.shader");
                if (r1Shader != null && AssetDatabase.LoadAssetAtPath<Material>($"Assets/Editor/ReviewBaselines/AnimeShrub_{tag}.mat") == null)
                {
                    AssetDatabase.CreateAsset(new Material(r1Shader) { enableInstancing = true }, $"Assets/Editor/ReviewBaselines/AnimeShrub_{tag}.mat");
                    AssetDatabase.SaveAssets();
                }
            }
            EditorSceneManager.OpenScene(WufengCorridorBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            deadline = EditorApplication.timeSinceStartup + 900.0;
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
            WufengGroundScatter.ReviewHide = -1;
            if (error == null) Debug.Log("WUFENG_SHRUB_REVIEW_OK");
            else Debug.LogError("WUFENG_SHRUB_REVIEW_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        static float Ground(float x, float z)
        {
            var terrain = WufengSite.TileAt(x, z);
            return terrain == null ? 0f : terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        static Vector3 On(Vector3 p, float lift) => new(p.x, Ground(p.x, p.z) + lift, p.z);

        sealed class Shrubs
        {
            public WufengGroundScatter scatter;
            public IList models;
            public List<int> shrubModels = new();
            public Mesh[][] mesh;                       // [model][lod]
            public float near(object layer) => (float)layer.GetType().GetField("near").GetValue(layer);
        }

        static IEnumerable<(object patch, float near, float mid)> AllPatches(WufengGroundScatter s)
        {
            foreach (var name in new[] { "litter", "forest" })
            {
                var layer = typeof(WufengGroundScatter).GetField(name, Hidden).GetValue(s);
                float near = (float)layer.GetType().GetField("near").GetValue(layer), mid = (float)layer.GetType().GetField("mid").GetValue(layer);
                var patches = (IDictionary)layer.GetType().GetField("patches").GetValue(layer);
                foreach (var p in patches.Values) yield return (p, near, mid);
            }
            foreach (var p in (IList)typeof(WufengGroundScatter).GetField("fixedPatches", Hidden).GetValue(s)) yield return (p, 25f, 85f);
        }

        static int TriCount(Mesh m)
        {
            if (m == null) return 0;
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return (int)n;
        }

        // 一台相机此刻会画多少灌木：与 WufengGroundScatter.DrawPatch 同一套规则（按块距离选 LOD，块包围盒进视锥才算）
        static (long inst, long tri, int[] lodInst, long[] lodTri, int calls, int shadowCalls, long shadowTri) Stats(Shrubs sh, Camera cam)
        {
            if (sh.scatter.ShrubKit)
            {                                                // 新灌木：直接读散布器自己记的本帧提交数
                var s = sh.scatter;
                return (s.ShrubInstances, s.ShrubTriangles, (int[])s.ShrubLod.Clone(), (long[])s.ShrubLodTriangles.Clone(), s.ShrubCalls, s.ShrubShadowCalls, s.ShrubShadowTriangles);
            }
            return OldRule(sh, cam);
        }

        // 旧规则（块级）：块包围盒进视锥、块距离选 LOD、超出 Reach 不画；块里所有实例都算
        static (long inst, long tri, int[] lodInst, long[] lodTri, int calls, int shadowCalls, long shadowTri) OldRule(Shrubs sh, Camera cam)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var eye = cam.transform.position;
            var reach = (float[])typeof(WufengGroundScatter).GetField("Reach", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            long inst = 0, tri = 0, shadowTri = 0; int calls = 0, shadowCalls = 0;
            var lodInst = new int[3]; var lodTri = new long[3];
            foreach (var (patch, near, mid) in AllPatches(sh.scatter))
            {
                var bounds = (Bounds)patch.GetType().GetField("bounds").GetValue(patch);
                if (!GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                float d = Mathf.Sqrt(bounds.SqrDistance(eye));
                int lod = d < near ? 0 : d < mid ? 1 : 2;
                var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                foreach (int m in sh.shrubModels)
                {
                    int n = items[m].Length;
                    if (n == 0 || d > reach[2]) continue;
                    var mesh = sh.mesh[m][lod] != null ? sh.mesh[m][lod] : sh.mesh[m][0];
                    long t = TriCount(mesh);
                    inst += n; tri += t * n; lodInst[lod] += n; lodTri[lod] += t * n;
                    int batches = (n + 1022) / 1023;
                    calls += batches;
                    if (lod < 2) { shadowCalls += batches; shadowTri += t * n; }        // 阴影级联会再画一遍（只算主光一层，实际更多）
                }
            }
            return (inst, tri, lodInst, lodTri, calls, shadowCalls, shadowTri);
        }

        // 排查新旧可见实例数不一致：同一台相机，分别数「块级规则」「只看视锥（实例级，不限距离）」「实例级视锥且在远剔除距离内」
        static string Reconcile(Shrubs sh, Camera cam)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var eye = cam.transform.position;
            var reach = (float[])typeof(WufengGroundScatter).GetField("Reach", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            long patchRule = 0, frustumAll = 0, frustumNear = 0, behind = 0; int patches = 0;
            foreach (var (patch, near, mid) in AllPatches(sh.scatter))
            {
                var bounds = (Bounds)patch.GetType().GetField("bounds").GetValue(patch);
                var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                bool patchIn = GeometryUtility.TestPlanesAABB(planes, bounds);
                float d = Mathf.Sqrt(bounds.SqrDistance(eye));
                foreach (int m in sh.shrubModels)
                    foreach (var mat in items[m])
                    {
                        var p = (Vector3)mat.GetColumn(3);
                        float sc = mat.GetColumn(0).magnitude;
                        var b = new Bounds(p + Vector3.up * sc * 0.6f, Vector3.one * sc * 2.6f);
                        bool inF = GeometryUtility.TestPlanesAABB(planes, b);
                        if (patchIn && d <= reach[2]) { patchRule++; if (!inF) behind++; }
                        if (inF) { frustumAll++; if ((p - eye).magnitude < reach[2]) frustumNear++; }
                    }
                if (patchIn) patches++;
            }
            return $"reconcile: 块级规则实例数={patchRule}（其中实际不在视锥内={behind}） 实例级视锥内={frustumAll} 视锥内且在远剔除距离内={frustumNear} 进视锥的块={patches}";
        }

        static Shrubs Gather(WufengGroundScatter scatter)
        {
            var sh = new Shrubs { scatter = scatter };
            sh.models = (IList)typeof(WufengGroundScatter).GetField("models", Hidden).GetValue(scatter);
            var meshes = new List<Mesh[]>();
            for (int i = 0; i < sh.models.Count; i++)
            {
                var m = sh.models[i];
                var kind = m.GetType().GetField("kind").GetValue(m).ToString();
                meshes.Add((Mesh[])m.GetType().GetField("mesh").GetValue(m));
                if (kind == "Shrub") sh.shrubModels.Add(i);
            }
            sh.mesh = meshes.ToArray();
            return sh;
        }

        // 离某点最近、周围灌木成团、缩放适中的一株（同一批摆放，换模型不挪位置）
        static (Vector3 at, float scale, int model, int neighbours)? FindShrub(Shrubs sh, Vector3 near, float radius, float minScale, float maxScale, int[] onlyModels = null, Func<Vector3, bool> accept = null)
        {
            (Vector3 at, float scale, int model, int neighbours)? best = null;
            float bestScore = -1e9f;
            var all = new List<(Vector3 p, float s, int m)>();
            foreach (var (patch, _, _) in AllPatches(sh.scatter))
            {
                var items = (Matrix4x4[][])patch.GetType().GetField("items").GetValue(patch);
                foreach (int m in sh.shrubModels)
                    foreach (var mat in items[m])
                    {
                        var p = (Vector3)mat.GetColumn(3);
                        if ((p - near).sqrMagnitude < radius * radius) all.Add((p, mat.GetColumn(0).magnitude, m));
                    }
            }
            foreach (var c in all)
            {
                if (c.s < minScale || c.s > maxScale) continue;
                if (onlyModels != null && !onlyModels.Contains(c.m)) continue;
                if (accept != null && !accept(c.p)) continue;
                int friends = all.Count(o => (o.p - c.p).sqrMagnitude < 36f);
                float score = friends * 2f - (c.p - near).magnitude * 0.05f;
                if (score > bestScore) { bestScore = score; best = (c.p, c.s, c.m, friends); }
            }
            return best;
        }

        static IEnumerator Run()
        {
            var output = Environment.GetEnvironmentVariable("SHRUB_REVIEW_OUT");
            if (string.IsNullOrEmpty(output)) output = "Library/shrub_review";
            if (Directory.Exists(output) && !output.Replace('\\', '/').StartsWith("Library/") && Directory.GetFiles(output, "*.png").Length > 0)
                throw new Exception("Refusing to overwrite " + output);
            Directory.CreateDirectory(output);
            var only = Environment.GetEnvironmentVariable("SHRUB_ONLY");
            bool wanted(string n) => string.IsNullOrEmpty(only) || only.Split(',').Contains(n);

            var cam = Camera.main;
            var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
            var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
            var views = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
            var litter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            if (cam == null || litter == null || alignment == null || !WufengAnimeInterior.On) throw new Exception("Scene is missing camera, scatter or alignment");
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
            var side = Quaternion.Euler(0f, 90f, 0f) * sunFlat;
            var sh = Gather(litter);
            if (sh.shrubModels.Count == 0) throw new Exception("No shrub models in scatter");

            void Warm(Vector3 from, Vector3 to, int frames)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            }

            var bigBounds = new List<Bounds>();
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (mr.bounds.size.magnitude > 5f && mr.bounds.size.y > 1.2f && !mr.GetComponent<Terrain>()) bigBounds.Add(mr.bounds);
            // 机位：先按期望方向放，被树干、石头或别的灌木挡住（视线上每 1.5 米查一次占位）就绕着目标换个角度，再不行就拉近
            Vector3? TryEye(Vector3 target, Vector3 dir, float dist, float height)
            {
                foreach (float shrink in new[] { 1f, 0.75f, 0.55f })
                    foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, 180f })
                    {
                        var d = Quaternion.Euler(0f, turn, 0f) * dir;
                        var from = target - d * dist * shrink;
                        bool clear = true;
                        for (float s = 0f; s <= dist * shrink && clear; s += 1.5f)
                        {
                            var q = target - d * s;
                            if ((q - target).magnitude > 1.8f && litter.Blocked(q.x, q.z, 0.9f)) clear = false;
                        }
                        if (clear && litter.Blocked(from.x, from.z, 2.6f)) clear = false;   // 机位自己别钻进树干或树冠里
                        // 墙、房子这些没有碰撞体的大件：视线和机位都不能落在它们的包围盒里
                        if (clear)
                            foreach (var bb in bigBounds)
                            {
                                var e = bb; e.Expand(0.6f);
                                for (float s = 0f; s <= dist * shrink + 0.01f; s += 0.75f)
                                    if (e.Contains(On(target - d * s, height + (1f - s / (dist * shrink)) * 0f))) { clear = false; break; }
                                if (!clear) break;
                            }
                        if (clear && !Physics.Linecast(On(from, height), target + Vector3.up * 0.5f)) return On(from, height);
                    }
                return null;
            }
            Vector3 Eye(Vector3 target, Vector3 dir, float dist, float height) => TryEye(target, dir, dist, height) ?? On(target - dir * dist * 0.55f, height);
            // 这一株四周要放得下近景、中景、逆光和黄昏的机位，才拿来当评审对象
            int Viable(Vector3 at) => (TryEye(at, side, 3.2f, 1.1f) != null ? 1 : 0) + (TryEye(at, side, 11f, 2.6f) != null ? 1 : 0) + (TryEye(at, -sunFlat, 3.6f, 0.30f) != null ? 1 : 0) + (TryEye(at, side, 1.6f, 0.07f) != null ? 1 : 0);
            // 找两处灌木成团、从车窗看得见的地方（A 白天，B 黄昏）
            var spots = new (Vector3 at, float scale, int model, int friends, float s)[2];
            foreach (var (i, s) in new[] { (0, 5200f), (1, 3500f) })
            {
                var stand = alignment.SampleAt(s);
                for (int warm = 0; warm < 40; warm++)
                {
                    Warm(stand.Position + Vector3.up * 3f, stand.Position + stand.Forward * 30f + Vector3.up * 2f, 1);
                    yield return null;
                }
                (Vector3 at, float scale, int model, int friends, float s)? pick = null;
                float bestScore = -1e9f;
                for (float along = -80f; along <= 80f; along += 8f)
                {
                    var here = alignment.SampleAt(s + along);
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        var probe = here.Position + here.Right * (18f * sgn);
                        var f = FindShrub(sh, probe, 14f, 0.85f, 1.35f);
                        if (f == null) continue;
                        var eye = here.Position + Vector3.up * 3f;
                        if (Physics.Linecast(eye, f.Value.at + Vector3.up * 0.6f)) continue;
                        float score = Viable(f.Value.at) * 100f + f.Value.neighbours * 2f - Mathf.Abs((f.Value.at - here.Position).magnitude - 16f) * 0.2f;
                        if (score > bestScore) { bestScore = score; pick = (f.Value.at, f.Value.scale, f.Value.model, f.Value.neighbours, s + along); }
                    }
                }
                if (pick == null) throw new Exception("No shrub cluster near K" + s);
                spots[i] = pick.Value;
            }
            var a = spots[0].at; var b = spots[1].at;
            var windowStand = alignment.SampleAt(spots[1].s);
            // 三个重点机位：自然密生、向阳、树荫下（缺了就退回 A/B 两处）
            var denseAt = FindShrub(sh, a, 150f, 0.85f, 1.4f, new[] { 20, 21 })?.at ?? b;
            var shadeAt = FindShrub(sh, b, 140f, 0.85f, 1.4f, null, p => (litter.Blocked(p.x + sunFlat.x * 3f, p.z + sunFlat.z * 3f, 2.2f) || litter.Blocked(p.x + sunFlat.x * 6f, p.z + sunFlat.z * 6f, 2.6f)) && TryEye(p, side, 3.4f, 1.0f) != null)?.at ?? b;
            var shots = new List<(string name, Vector3 from, Vector3 to, float fov, float hour)>
            {
                ("1_close", Eye(a, side, 3.2f, 1.1f), On(a, 0.55f), 48f, 9.5f),
                ("2_mid", Eye(b, side, 10f, 2.4f), On(b, 0.6f), 50f, 9.5f),
                ("3_low_backlit", Eye(a, sunFlat, 3.6f, 0.30f), On(a, 0.55f), 55f, 9.5f),
                ("4_window", windowStand.Position + Vector3.up * 3f, b + Vector3.up * 0.6f, 50f, 9.5f),
                ("5_dusk", Eye(b, side, 5.0f, 1.4f), On(b, 0.6f), 52f, 17.6f),
                ("6_mouse_eye", Eye(a, side, 1.6f, 0.07f), On(a, 0.30f), 60f, 9.5f),
                ("7_dense_natural", Eye(denseAt, side, 3.4f, 1.0f), On(denseAt, 0.6f), 48f, 9.5f),
                ("8_sunlit", Eye(a, -sunFlat, 3.4f, 0.9f), On(a, 0.6f), 48f, 9.5f),
                ("9_shade", Eye(shadeAt, side, 3.4f, 1.0f), On(shadeAt, 0.6f), 48f, 9.5f),
            };
            // 机位文件：第一次运行写下，之后同一批对照（R1 套件 / R2 套件）读同一份，保证机位完全相同
            var camFile = Environment.GetEnvironmentVariable("SHRUB_CAMS");
            if (!string.IsNullOrEmpty(camFile))
            {
                if (File.Exists(camFile))
                {
                    var fixedShots = new List<(string name, Vector3 from, Vector3 to, float fov, float hour)>();
                    foreach (var line in File.ReadAllLines(camFile))
                    {
                        var f = line.Split(';'); if (f.Length < 5) continue;
                        Vector3 V(string s) { var c = s.Split(','); return new Vector3(float.Parse(c[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture)); }
                        fixedShots.Add((f[0], V(f[1]), V(f[2]), float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture)));
                    }
                    if (fixedShots.Count > 0) shots = fixedShots;
                }
                else
                {
                    string F(Vector3 v) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", v.x, v.y, v.z);
                    File.WriteAllLines(camFile, shots.Select(s => $"{s.name};{F(s.from)};{F(s.to)};{s.fov.ToString(System.Globalization.CultureInfo.InvariantCulture)};{s.hour.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));
                }
            }
            shots.RemoveAll(x => !wanted(x.name));

            var report = new StringBuilder();
            report.AppendLine("灌木评审记录（编辑器内估计，非打包版性能）");
            report.AppendLine($"time={DateTime.Now:yyyy-MM-dd HH:mm} gpu={SystemInfo.graphicsDeviceName} render={Width}x{Height} msaa={msaa} renderScale={(urp != null ? urp.renderScale : 1f)}");
            report.AppendLine($"spots: A={a} scale={spots[0].scale:F2} friends={spots[0].friends} s={spots[0].s:F0} | B={b} scale={spots[1].scale:F2} friends={spots[1].friends} s={spots[1].s:F0}");
            var modelNames = sh.shrubModels.Select(m => $"{m}:{string.Join("/", sh.mesh[m].Select(TriCount))}").ToArray();
            report.AppendLine("shrubModels(index:tri L0/L1/L2) " + string.Join(" ", modelNames));
            long meshBytes = 0;
            foreach (var m in sh.shrubModels) foreach (var me in sh.mesh[m]) if (me != null) meshBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(me);
            report.AppendLine($"shrubMeshKB={meshBytes / 1024}");
            foreach (var m in sh.shrubModels)
            {
                var parts = new List<string>();
                for (int lod = 0; lod < 3; lod++)
                {
                    var me = sh.mesh[m][lod]; if (me == null) continue;
                    var vs = me.vertices; var ts = me.triangles; double area = 0;
                    for (int k = 0; k < ts.Length; k += 3) area += Vector3.Cross(vs[ts[k + 1]] - vs[ts[k]], vs[ts[k + 2]] - vs[ts[k]]).magnitude * 0.5;
                    parts.Add($"L{lod}: tri={ts.Length / 3} 表面积={area:F2}m2 包围盒={me.bounds.size.x:F2}x{me.bounds.size.z:F2}x{me.bounds.size.y:F2}");
                }
                report.AppendLine($"mesh {m}: " + string.Join(" | ", parts));
            }

            foreach (var shot in shots)
            {
                CorridorAtmosphereController.Current?.SetHour(shot.hour);
                // 树冠遮阴测试（SHRUB_CANOPY=1）：只在评审里于太阳方向上空放一团只投影的“树冠”，不触碰正式世界散布
                var canopyRoot = Environment.GetEnvironmentVariable("SHRUB_CANOPY") == "1" ? new GameObject("ReviewCanopy") : null;
                if (canopyRoot != null)
                {
                    var toSun = -RenderSettings.sun.transform.forward;
                    var crng = new System.Random(7);
                    for (int c = 0; c < 9; c++)
                    {
                        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        UnityEngine.Object.DestroyImmediate(s.GetComponent<Collider>());
                        s.transform.SetParent(canopyRoot.transform);
                        var jitter = new Vector3((float)crng.NextDouble() - 0.5f, (float)crng.NextDouble() - 0.5f, (float)crng.NextDouble() - 0.5f) * 3.6f;
                        s.transform.position = shot.to + toSun * 6.0f + jitter;
                        s.transform.localScale = Vector3.one * (1.6f + (float)crng.NextDouble() * 1.2f);
                        var cmr = s.GetComponent<MeshRenderer>(); cmr.shadowCastingMode = ShadowCastingMode.ShadowsOnly; cmr.receiveShadows = false;
                    }
                }
                void Aim()
                {
                    cam.transform.SetPositionAndRotation(shot.from, Quaternion.LookRotation(shot.to - shot.from, Vector3.up));
                    cam.fieldOfView = shot.fov;
                    var light = RenderSettings.sun;
                    Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                }
                cam.nearClipPlane = shot.name == "6_mouse_eye" ? 0.02f : nearClip;
                for (int warm = 0; warm < 30; warm++) { Aim(); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; yield return null; }

                Aim();
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                Save(rt, Path.Combine(output, shot.name + (canopyRoot != null ? "_canopy" : "") + ".png"));
                if (canopyRoot != null) { UnityEngine.Object.DestroyImmediate(canopyRoot); continue; }

                var st = Stats(sh, cam);
                // 整帧耗时：灌木开/关交替，每组 9 轮 × 10 帧，取中位数；开关之差是整帧 CPU 墙钟差，不是灌木本身的 CPU/GPU 耗时
                var withTimes = new List<double>(); var withoutTimes = new List<double>();
                var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                for (int r = 0; r < 9; r++)
                    foreach (bool on in new[] { r % 2 == 0, r % 2 != 0 })
                    {
                        WufengGroundScatter.ReviewHide = on ? -1 : 2;
                        Aim();
                        var watch = new System.Diagnostics.Stopwatch();
                        cam.targetTexture = rt;
                        for (int f = -3; f < 10; f++)
                        {
                            if (f == 0) watch.Start();
                            cam.Render();
                            var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
                            Graphics.Blit(rt, small);
                            var act = RenderTexture.active; RenderTexture.active = small;
                            probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                            RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                        }
                        watch.Stop(); cam.targetTexture = null;
                        (on ? withTimes : withoutTimes).Add(watch.Elapsed.TotalMilliseconds / 10.0);
                    }
                UnityEngine.Object.DestroyImmediate(probe);
                WufengGroundScatter.ReviewHide = -1;
                withTimes.Sort(); withoutTimes.Sort();
                report.AppendLine($"{shot.name}: visibleShrubInstances={st.inst} visibleTriangles={st.tri} byLod(inst/tri)=L0:{st.lodInst[0]}/{st.lodTri[0]} L1:{st.lodInst[1]}/{st.lodTri[1]} L2:{st.lodInst[2]}/{st.lodTri[2]} " +
                                  $"drawCalls={st.calls} shadowCasterCalls={st.shadowCalls} shadowCasterTriangles={st.shadowTri} " +
                                  $"{Reconcile(sh, cam)} " +
                                  $"frameMs={withTimes[4]:F2} (range {withTimes[0]:F2}..{withTimes[8]:F2}) frameMsNoShrub={withoutTimes[4]:F2} (range {withoutTimes[0]:F2}..{withoutTimes[8]:F2}) wholeFrameDiffMs={withTimes[4] - withoutTimes[4]:F2}");
                yield return null;
            }

            // 独立资产展示：高空一块平地，按种类每个单独一张，再来一张全排；近/中/远 LOD 并排
            if (Environment.GetEnvironmentVariable("SHRUB_SHOWCASE") != "0")
            {
                CorridorAtmosphereController.Current?.SetHour(9.5f);
                var origin = a + Vector3.up * 220f;
                var root = new GameObject("ShrubShowcase");
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.SetParent(root.transform, false);
                floor.transform.position = origin + new Vector3(0f, 0f, 12f); floor.transform.localScale = new Vector3(8f, 1f, 8f);
                UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
                var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.34f, 0.18f) };
                floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
                var material = (Environment.GetEnvironmentVariable("SHRUB_KIT") is "R1" or "R2") ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Editor/ReviewBaselines/AnimeShrub_" + Environment.GetEnvironmentVariable("SHRUB_KIT") + ".mat") : Resources.Load<Material>("Shaders/AnimeShrub") ?? Resources.Load<Material>("Shaders/AnimeGrass");
                var spawned = new List<(GameObject go, string label, int lod)>();
                var xs = sh.shrubModels.ToList();
                for (int i = 0; i < xs.Count; i++)
                    for (int lod = 0; lod < 3; lod++)
                    {
                        var mesh = sh.mesh[xs[i]][lod]; if (mesh == null) continue;
                        var go = new GameObject($"shrub_{xs[i]}_L{lod}");
                        go.transform.SetParent(root.transform, false);
                        go.transform.position = origin + new Vector3((i - (xs.Count - 1) * 0.5f) * 3.4f, 0.02f, lod * 3.6f);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = material;
                        var block = new MaterialPropertyBlock(); block.SetFloat("_Reach", 240f); mr.SetPropertyBlock(block);
                        mr.shadowCastingMode = ShadowCastingMode.On; mr.receiveShadows = true;
                        spawned.Add((go, $"m{xs[i]}", lod));
                    }
                cam.nearClipPlane = nearClip;
                var sunPos = side;
                IEnumerator Shoot(string name, Vector3 from, Vector3 to, float fov)
                {
                    cam.fieldOfView = fov;
                    for (int w = 0; w < 6; w++)
                    {
                        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                        var light = RenderSettings.sun;
                        Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                        yield return null;
                    }
                    Save(rt, Path.Combine(output, name + ".png"));
                }
                if (wanted("A_lineup"))
                    for (var e = Shoot("A_lineup", origin + new Vector3(0f, 3.4f, -14.5f), origin + new Vector3(0f, 0.6f, 3.6f), 58f); e.MoveNext();) yield return null;
                for (int i = 0; i < xs.Count; i++)
                    if (wanted("A_model_" + xs[i]))
                    {
                        var at = origin + new Vector3((i - (xs.Count - 1) * 0.5f) * 3.4f, 0f, 0f);
                        for (var e = Shoot($"A_model_{xs[i]}", at + new Vector3(0f, 1.0f, -3.9f), at + new Vector3(0f, 0.62f, 0f), 46f); e.MoveNext();) yield return null;
                    }
                // LOD 对照：同一个型号的三级并排（左 L0、中 L1、右 L2），看有没有变秃、冠幅缩小
                var strip = new List<GameObject>();
                for (int i = 0; i < xs.Count; i++)
                    for (int lod = 0; lod < 3; lod++)
                    {
                        var mesh = sh.mesh[xs[i]][lod]; if (mesh == null) continue;
                        var go = new GameObject($"lod_{xs[i]}_L{lod}");
                        go.transform.SetParent(root.transform, false);
                        go.transform.position = origin + new Vector3((i - (xs.Count - 1) * 0.5f) * 5.6f + (lod - 1) * 1.8f, 0.02f, 26f);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = material;
                        var block = new MaterialPropertyBlock(); block.SetFloat("_Reach", 240f); mr.SetPropertyBlock(block);
                        mr.shadowCastingMode = lod < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off; mr.receiveShadows = true;
                        strip.Add(go);
                    }
                for (int i = 0; i < xs.Count; i++)
                    if (wanted("A_lod_" + xs[i]))
                    {
                        var at = origin + new Vector3((i - (xs.Count - 1) * 0.5f) * 5.6f, 0f, 26f);
                        for (var e = Shoot($"A_lod_{xs[i]}", at + new Vector3(0f, 1.0f, -5.2f), at + new Vector3(0f, 0.65f, 0f), 46f); e.MoveNext();) yield return null;
                    }
                UnityEngine.Object.Destroy(root);
                yield return null;
            }

            // LOD 过渡的动态验收：固定光照与风相位，同一距离下把 L0/L1/L2 各渲一遍，量覆盖像素、亮度、投影，逐帧写 CSV；沿途存连续截图
            if (Environment.GetEnvironmentVariable("SHRUB_DYNLOD") == "1")
            {
                CorridorAtmosphereController.Current?.SetHour(9.5f);
                var root = new GameObject("ShrubDyn");
                var origin = a + Vector3.up * 220f + new Vector3(400f, 0f, 0f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.SetParent(root.transform, false);
                floor.transform.position = origin; floor.transform.localScale = new Vector3(60f, 1f, 60f);
                UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
                floor.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.34f, 0.18f) };
                var material = (Environment.GetEnvironmentVariable("SHRUB_KIT") is "R1" or "R2") ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Editor/ReviewBaselines/AnimeShrub_" + Environment.GetEnvironmentVariable("SHRUB_KIT") + ".mat") : Resources.Load<Material>("Shaders/AnimeShrub");
                cam.nearClipPlane = nearClip; cam.fieldOfView = 40f;
                float[] dists = { 8, 12, 16, 17.5f, 18.5f, 20, 24, 32, 48, 60, 64, 66, 70, 80, 100, 120 };
                float[] frames = { 8, 12, 16, 17.5f, 18.5f, 24, 32, 48, 60, 64, 66, 70, 80, 120 };
                var csv = new StringBuilder("model,dist,lod,actualLod,coveragePx,mass,meanR,meanG,meanB,meanLum,shadowPx,shadowDark\n");
                var rt2 = rt;
                Color32[] Grab(Vector3 from, Vector3 to, bool save, string png)
                {
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                    Shader.SetGlobalFloat("_WufengWindShift", 3.7f - Time.timeSinceLevelLoad);   // 风相位固定
                    var light = RenderSettings.sun;
                    Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                    cam.targetTexture = rt2; cam.Render(); cam.targetTexture = null;
                    if (save) Save(rt2, png);
                    var small = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(rt2, small);
                    var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                    var act = RenderTexture.active; RenderTexture.active = small;
                    tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                    var px = tex.GetPixels32();
                    UnityEngine.Object.DestroyImmediate(tex);
                    return px;
                }
                var dynModels = new[] { 20, 26, 24 };
                foreach (int model in dynModels)
                {
                    if (model >= sh.mesh.Length || sh.mesh[model] == null) continue;
                    var go = new GameObject("dyn"); go.transform.SetParent(root.transform, false);
                    go.transform.position = origin;
                    var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = material; mr.receiveShadows = true;
                    var block = new MaterialPropertyBlock(); block.SetFloat("_Reach", 400f); mr.SetPropertyBlock(block);
                    foreach (float d in dists)
                    {
                        var from = origin + new Vector3(0f, 1.2f, -d); var to = origin + new Vector3(0f, 0.7f, 0f);
                        mr.enabled = false; yield return null;
                        var bg = Grab(from, to, false, null);
                        int actual = d < 18f ? 0 : d < 65f ? 1 : 2;
                        for (int lod = 0; lod < 3; lod++)
                        {
                            mf.sharedMesh = sh.mesh[model][lod];
                            mr.enabled = true; mr.shadowCastingMode = ShadowCastingMode.On; yield return null;
                            var img = Grab(from, to, Array.IndexOf(frames, d) >= 0 && lod == actual, Path.Combine(output, $"dyn_m{model}_d{d:000.0}_L{lod}.png"));
                            long cov = 0; double sr = 0, sg = 0, sb = 0, mass = 0;
                            for (int i = 0; i < img.Length; i++)
                            {
                                int df = Mathf.Abs(img[i].r - bg[i].r) + Mathf.Abs(img[i].g - bg[i].g) + Mathf.Abs(img[i].b - bg[i].b);
                                mass += ((bg[i].r + bg[i].g + bg[i].b) - (img[i].r + img[i].g + img[i].b)) / 765.0;
                                if (df > 36) { cov++; sr += img[i].r; sg += img[i].g; sb += img[i].b; }
                            }
                            mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly; yield return null;
                            var shd = Grab(from, to, false, null);
                            long sp = 0; double dark = 0;
                            for (int i = 0; i < shd.Length; i++)
                            {
                                int df = (bg[i].r + bg[i].g + bg[i].b) - (shd[i].r + shd[i].g + shd[i].b);
                                if (df > 18) { sp++; dark += df / 3.0; }
                            }
                            double n = Math.Max(1, cov);
                            csv.AppendLine($"{model},{d},{lod},{actual},{cov},{mass:F1},{sr / n:F1},{sg / n:F1},{sb / n:F1},{(0.2126 * sr + 0.7152 * sg + 0.0722 * sb) / n:F1},{sp},{dark / Math.Max(1, sp):F1}");
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(go);
                }
                File.WriteAllText(Path.Combine(output, "lod_dynamic.csv"), csv.ToString());
                UnityEngine.Object.Destroy(root);
                yield return null;
            }

            // LOD 动态验收 v2（R3.1）：独立物体遮罩（平涂品红，按背景反算亚像素覆盖率），分别统计覆盖、屏幕包围盒、冠层亮度颜色、独立投影
            if (Environment.GetEnvironmentVariable("SHRUB_DYNLOD2") == "1")
            {
                CorridorAtmosphereController.Current?.SetHour(9.5f);
                var root = new GameObject("ShrubDyn2");
                var origin = a + Vector3.up * 220f + new Vector3(400f, 0f, 0f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.SetParent(root.transform, false);
                floor.transform.position = origin; floor.transform.localScale = new Vector3(60f, 1f, 60f);
                UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
                floor.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.34f, 0.18f) };
                var material = (Environment.GetEnvironmentVariable("SHRUB_KIT") is "R1" or "R2") ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Editor/ReviewBaselines/AnimeShrub_" + Environment.GetEnvironmentVariable("SHRUB_KIT") + ".mat") : Resources.Load<Material>("Shaders/AnimeShrub");
                cam.nearClipPlane = nearClip; cam.fieldOfView = 40f;
                var ds = new List<float> { 8, 12, 16, 20, 24, 32, 48, 60, 70, 80, 100, 120 };
                for (float x = 17f; x <= 19.001f; x += 0.25f) ds.Add(x);
                for (float x = 63f; x <= 67.001f; x += 0.5f) ds.Add(x);
                ds = ds.Distinct().OrderBy(x => x).ToList();
                var csv = new StringBuilder("model,dist,lod,actualLod,coverage,bboxW,bboxH,meanR,meanG,meanB,meanLum,shadowPx,shadowDark\n");
                Color32[] Grab(Vector3 from, Vector3 to, string png, RectInt? crop)
                {
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                    Shader.SetGlobalFloat("_WufengWindShift", 3.7f - Time.timeSinceLevelLoad);
                    var light = RenderSettings.sun;
                    Shader.SetGlobalFloat("_AnimeStationDay", Mathf.Clamp01(light.color.linear.grayscale * light.intensity) * Mathf.Clamp01(-light.transform.forward.y * 4f));
                    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                    var small = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(rt, small);
                    var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                    var act = RenderTexture.active; RenderTexture.active = small;
                    tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = act; RenderTexture.ReleaseTemporary(small);
                    var px = tex.GetPixels32();
                    if (png != null && crop.HasValue)
                    {
                        var c = crop.Value; var sub = new Texture2D(c.width, c.height, TextureFormat.RGB24, false);
                        sub.SetPixels(tex.GetPixels(c.x, c.y, c.width, c.height)); File.WriteAllBytes(png, sub.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(sub);
                    }
                    UnityEngine.Object.DestroyImmediate(tex);
                    return px;
                }
                foreach (int model in new[] { 18, 20, 22, 24, 26 })
                {
                    if (model >= sh.mesh.Length || sh.mesh[model] == null) continue;
                    var go = new GameObject("dyn"); go.transform.SetParent(root.transform, false); go.transform.position = origin;
                    var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = material; mr.receiveShadows = true;
                    var block = new MaterialPropertyBlock(); block.SetFloat("_Reach", 400f); mr.SetPropertyBlock(block);
                    foreach (float d in ds)
                    {
                        var from = origin + new Vector3(0f, 1.2f, -d); var to = origin + new Vector3(0f, 0.7f, 0f);
                        int actual = d < 18f ? 0 : d < 65f ? 1 : 2;
                        mr.enabled = false; yield return null;
                        var bg = Grab(from, to, null, null);
                        bool fine = (d >= 17f && d <= 19f) || (d >= 63f && d <= 67f);
                        for (int lod = 0; lod < 3; lod++)
                        {
                            mf.sharedMesh = sh.mesh[model][lod];
                            mr.enabled = true; mr.shadowCastingMode = ShadowCastingMode.On;
                            Shader.SetGlobalFloat("_ShrubDebug", 2f); yield return null;
                            var mk = Grab(from, to, null, null);
                            Shader.SetGlobalFloat("_ShrubDebug", 0f); yield return null;
                            var cropR = new RectInt(Width / 2 - 240, Height / 2 - 160, 480, 320);
                            var img = Grab(from, to, fine && lod == actual ? Path.Combine(output, $"dyn2_m{model}_d{d:000.00}_L{lod}.png") : null, cropR);
                            double cov = 0, sr = 0, sg = 0, sb = 0, sw = 0; int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
                            for (int i = 0; i < mk.Length; i++)
                            {
                                if (bg[i].g < 60) continue;
                                float f = Mathf.Clamp01((bg[i].g - mk[i].g) / (float)bg[i].g);
                                if (f < 0.02f) continue;
                                cov += f;
                                if (f > 0.5f)
                                {
                                    int x = i % Width, y = i / Width; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                                    sr += img[i].r; sg += img[i].g; sb += img[i].b; sw += 1;
                                }
                            }
                            mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly; yield return null;
                            var shd = Grab(from, to, null, null);
                            long sp = 0; double dark = 0;
                            for (int i = 0; i < shd.Length; i++)
                            {
                                int df = (bg[i].r + bg[i].g + bg[i].b) - (shd[i].r + shd[i].g + shd[i].b);
                                if (df > 18) { sp++; dark += df / 3.0; }
                            }
                            double n = Math.Max(1, sw);
                            csv.AppendLine($"{model},{d},{lod},{actual},{cov:F0},{(x1 >= 0 ? x1 - x0 + 1 : 0)},{(y1 >= 0 ? y1 - y0 + 1 : 0)},{sr / n:F1},{sg / n:F1},{sb / n:F1},{(0.2126 * sr + 0.7152 * sg + 0.0722 * sb) / n:F1},{sp},{dark / Math.Max(1, sp):F1}");
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(go);
                }
                File.WriteAllText(Path.Combine(output, "lod_dynamic2.csv"), csv.ToString());
                UnityEngine.Object.Destroy(root);
                yield return null;
            }

            File.WriteAllText(Path.Combine(output, "report.txt"), report.ToString());
            Debug.Log(report.ToString());
        }

        static void Save(RenderTexture rt, string path)
        {
            var small = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(rt, small);
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = small;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(small);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}

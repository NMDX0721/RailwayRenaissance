using System;
using System.Collections.Generic;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// Non-authoring, opt-in Play pass for the existing corridor. Do not rebuild or serialize the corridor:
    /// the track meshes, poles, gates, guard rails, colliders and material assets belong to other systems.
    /// </summary>
    [InitializeOnLoad]
    public static class WufengRailDetail
    {
        const string Menu = "Railway/World/雾峰轨道/近景精修（本次编辑器会话）";
        const string Key = "RailwayRenaissance.Wufeng.TrackFinish.Play.v1";
        const string StationKey = "RailwayRenaissance.Wufeng.TrackFinish.Station.v2";
        const string StationMenu = "Railway/World/雾峰轨道/站台正线二次精修（对照）";
        const string ShapeKey = "RailwayRenaissance.Wufeng.TrackFinish.Shape.v1";
        const string ShapeMenu = "Railway/World/雾峰轨道/站台光影与立体材质（对照）";
        const string RevivalKey="RailwayRenaissance.Wufeng.TrackFinish.Reopen.v1";
        const string Steps="Railway/World/雾峰轨道/复通痕迹/";
        const string RevivalMenu=Steps+"启用复通痕迹（当前Play）";
        const string ShaderPath = "Assets/Editor/World/WufengRailSurface.shader";
        const string SceneName = "WufengCorridor_V1";
        static readonly string[] Kinds = { "Rails", "Sleepers", "Fasteners", "Pads", "Ballast" };
        static Pass pass;
        static double nextCheck;

        static WufengRailDetail()
        {
            EditorApplication.playModeStateChanged += mode =>
            {
                if (mode == PlayModeStateChange.ExitingPlayMode || mode == PlayModeStateChange.EnteredEditMode) Stop();
                else if (mode == PlayModeStateChange.EnteredPlayMode) Listen();
            };
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            if (EnabledForSession) EditorApplication.delayCall += Listen;
        }

        public static bool EnabledForSession
        {
            get => SessionState.GetBool(Key, false);
            set
            {
                SessionState.SetBool(Key, value);
                if (value) Listen(); else Stop();
            }
        }

        public static bool StationFineEnabledForSession
        {
            get => SessionState.GetBool(StationKey, false);
            set
            {
                if (value == StationFineEnabledForSession) return;
                SessionState.SetBool(StationKey, value);
                pass?.SetStation(value);
            }
        }

        [MenuItem(StationMenu)] static void ToggleStation()
        {
            StationFineEnabledForSession = !StationFineEnabledForSession;
            Debug.Log("[WF_RAIL] " + (StationFineEnabledForSession ?
                "站台正线二次精修已打开，仅雾峰站前后约 67 m 生效。" :
                "站台正线二次精修已关闭，恢复原轨道预览。"));
        }

        [MenuItem(StationMenu, true)]
        static bool ValidateStation()
        {
            UnityEditor.Menu.SetChecked(StationMenu, StationFineEnabledForSession);
            return EnabledForSession;
        }

        public static bool ShapeEnabledForSession
        {
            get => SessionState.GetBool(ShapeKey, false);
            set
            {
                if (value == ShapeEnabledForSession) return;
                SessionState.SetBool(ShapeKey, value);
                pass?.SetShape(value);
            }
        }

        [MenuItem(ShapeMenu)] static void ToggleShape()
        {
            ShapeEnabledForSession = !ShapeEnabledForSession;
            Debug.Log("[WF_RAIL] " + (ShapeEnabledForSession ?
                "站台已启用局部接触阴影与立体材质，可再次点击对照。" :
                "已返回站台二次精修原光影。"));
        }

        [MenuItem(ShapeMenu, true)] static bool ValidateShape()
        {
            UnityEditor.Menu.SetChecked(ShapeMenu, ShapeEnabledForSession);
            return EnabledForSession && StationFineEnabledForSession;
        }

        public static bool RevivalEnabledForSession
        {
            get=>SessionState.GetBool(RevivalKey,false);
            set { SessionState.SetBool(RevivalKey,value);pass?.SetRevival(value); }
        }

        [MenuItem(RevivalMenu)] static void ToggleRevival(){RevivalEnabledForSession=!RevivalEnabledForSession;}
        [MenuItem(RevivalMenu,true)]
        static bool ValidateRevival()
        {
            UnityEditor.Menu.SetChecked(RevivalMenu,RevivalEnabledForSession);
            return EnabledForSession && StationFineEnabledForSession;
        }

        [MenuItem(Steps+"砟床：欠养护")] static void OldBed()=>pass?.SetBed(false);
        [MenuItem(Steps+"砟床：更换合适级配")] static void NewBed()=>pass?.SetBed(true);
        [MenuItem(Steps+"历史留用木枕：旧木")] static void OldWood()=>pass?.SetTimber(1);
        [MenuItem(Steps+"历史留用木枕：换其中一根")] static void NewWood()=>pass?.SetTimber(2);
        [MenuItem(Steps+"历史留用木枕：恢复原混凝土")] static void DefaultWood()=>pass?.SetTimber(0);
        [MenuItem(Steps+"重置本次痕迹")] static void ResetMarks()=>pass?.ResetRevival();
        [MenuItem(Steps+"查看预览状态")] static void PrintMarks()=>Debug.Log("[WF_REOPEN] "+(pass?.GetRevival?.Status ?? "请先开启预览"));
        [MenuItem(Steps+"砟床：欠养护",true)]
        [MenuItem(Steps+"砟床：更换合适级配",true)]
        [MenuItem(Steps+"历史留用木枕：旧木",true)]
        [MenuItem(Steps+"历史留用木枕：换其中一根",true)]
        [MenuItem(Steps+"历史留用木枕：恢复原混凝土",true)]
        [MenuItem(Steps+"重置本次痕迹",true)]
        [MenuItem(Steps+"查看预览状态",true)]
        static bool CanPreviewRevival()=>RevivalEnabledForSession && pass?.GetRevival!=null;

        internal static WufengRailRevival RevivalForReview=>Application.isBatchMode?pass?.GetRevival:null;
        internal static void FlushRevivalForReview(){if(Application.isBatchMode)pass?.PaintRevival();}
        internal static void TimberForReview(int i){if(Application.isBatchMode)pass?.SetTimber(i);}
        internal static void PerfRevivalForReview(bool show){if(Application.isBatchMode)pass?.SetSamplingVisuals(show);}
        public static bool Installed => pass != null && pass.Ready;
        public static int Renderers => pass?.Count ?? 0;
        public static string Stats => Installed ? pass.Summary : "off";

        [MenuItem(Menu)] static void Toggle()
        {
            EnabledForSession = !EnabledForSession;
            Debug.Log("[WF_RAIL] " + (EnabledForSession ? "已开启，进入 WufengCorridor_V1 Play 后生效。" : "已关闭。"));
        }

        [MenuItem(Menu, true)]
        static bool Validate()
        {
            UnityEditor.Menu.SetChecked(Menu, EnabledForSession);
            return true;
        }

        static void Listen()
        {
            if (!EnabledForSession || !EditorApplication.isPlaying) return;
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
            nextCheck = 0;
        }

        static void Stop()
        {
            EditorApplication.update -= Update;
            pass?.Dispose();
            pass = null;
        }

        static void Update()
        {
            if (!Application.isPlaying || !EnabledForSession) { Stop(); return; }
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + .15;
            try
            {
                if (pass != null && !pass.Ready) { pass.Dispose(); pass = null; }
                if (WufengSite.Building || Time.frameCount < 3) return;
                if (pass == null)
                {
                    var scene = SceneManager.GetSceneByName(SceneName);
                    if (!scene.IsValid() || !scene.isLoaded) return;
                    var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                    if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                        throw new InvalidOperationException("Track shader unavailable, original renderers retained.");
                    var p = new Pass();
                    try { p.Install(scene, shader); pass = p; }
                    catch { p.Dispose(); throw; }
                }
                var eye = Camera.main;
                if (eye) pass.Follow(eye.transform.position);
                if(!Application.isBatchMode)pass.SampleRevival();
            }
            catch (Exception ex)
            {
                EnabledForSession = false;
                Debug.LogException(ex);
            }
        }

        // Non-main camera captures can move the detail window for the current frame without moving a train/player.
        public static void FocusForReview(double metres)
        {
            if (!Installed || !Application.isPlaying) throw new InvalidOperationException("Enable the Play pass first.");
            pass.Focus(metres);
        }

        sealed class Pass : IDisposable
        {
            readonly List<(MeshRenderer renderer, Material original, Material applied)> changes = new();
            readonly Dictionary<(Material, int), Material> finishes = new();
            readonly Dictionary<int, Cell> cells = new();
            readonly Stack<Cell> cache = new();
            readonly List<int> stale = new();
            readonly WufengRailMesh writer = new();
            RailwayCorridorAlignment line;
            GameObject holder;
            Material extras;
            CorridorTrackSample stationCenter;
            bool foundStation, stationFine, revivalVisible;
            WufengRailRevival revival;
            CabRailMotion drivePose;
            double lastLive=-1;
            int timber;
            int first = int.MinValue;
            Vector3 lastEye;
            bool haveEye;
            const double Window = 12.5; // 20 nominal seats per source interval, exactly half a joint.
            const int Radius = 3;
            public bool Ready => line && holder && line.gameObject.scene.isLoaded;
            public int Count => changes.Count;

            sealed class Cell
            {
                public readonly Mesh mesh;
                public readonly GameObject obj;
                public WufengRailMesh.Counts counts;
                public Cell(Transform parent, Material material)
                {
                    obj = new GameObject("Shoulder") { hideFlags = HideFlags.DontSave };
                    obj.transform.SetParent(parent, false);
                    mesh = new Mesh { name = "WF local fastening and verge", hideFlags = HideFlags.DontSave };
                    mesh.MarkDynamic();
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = obj.AddComponent<MeshRenderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    r.sharedMaterial = material;
                }
            }

            public void Install(Scene scene, Shader shader)
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    var found = root.GetComponentInChildren<RailwayCorridorAlignment>(true);
                    if (found == null) continue;
                    if (line != null) throw new InvalidOperationException("Multiple corridor alignments.");
                    line = found;
                }
                var track = line ? line.transform.Find("Corridor_Tracks") : null;
                if (!track) throw new InvalidOperationException("The live corridor track root is missing.");
                line.EnsureBuilt();
                // This finish is calibrated to the actual straight Wufeng platform, not extrapolated.
                foreach (var sp in line.Stations)
                {
                    if (sp.stationId != "wufeng" || sp.lateralSign != 1 ||
                        sp.startS + 8 >= sp.stopS + WufengRailMesh.FineLeft ||
                        sp.endS - 8 <= sp.stopS + WufengRailMesh.FineRight) continue;
                    stationCenter = line.SampleAt(sp.stopS);
                    var a = line.SampleAt(sp.stopS + WufengRailMesh.FineLeft);
                    var b = line.SampleAt(sp.stopS + WufengRailMesh.FineRight);
                    foundStation = Vector3.Dot(a.Forward, stationCenter.Forward) > .99999f &&
                        Vector3.Dot(b.Forward, stationCenter.Forward) > .99999f &&
                        Math.Abs(sp.stopS-line.SignalWufengS) > 44 &&
                        Math.Abs(sp.stopS-line.CrossingWufengS) > 50;
                }
                foreach (Transform chunk in track)
                {
                    if (!chunk.name.StartsWith("MainTrack_Chunk_", StringComparison.Ordinal)
                        && !chunk.name.StartsWith("Siding_", StringComparison.Ordinal)) continue;
                    for (int k = 0; k < Kinds.Length; ++k)
                    {
                        var node = chunk.Find(Kinds[k]);
                        var r = node ? node.GetComponent<MeshRenderer>() : null;
                        if (!r || !r.sharedMaterial || !node.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                            throw new InvalidOperationException("Unexpected track hierarchy: " + chunk.name + "/" + Kinds[k]);
                        var mesh = filter.sharedMesh;
                        if (k == 4 && (mesh.vertexCount % 20 != 0 || r.isPartOfStaticBatch))
                            throw new InvalidOperationException("Unexpected ballast strip layout in " + chunk.name);
                        var old = r.sharedMaterial;
                        if (!finishes.TryGetValue((old, k), out var paint))
                        {
                            paint = MaterialFor(shader, k, Kinds[k]);
                            if (old.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap",old.GetTexture("_BaseMap"));
                            finishes.Add((old, k), paint);
                        }
                        changes.Add((r, old, paint));
                    }
                }
                if (changes.Count == 0) throw new InvalidOperationException("No native track renderers.");
                holder = new GameObject("WF_Rail_Closework_Play") { hideFlags = HideFlags.DontSave };
                SceneManager.MoveGameObjectToScene(holder, scene);
                extras = MaterialFor(shader, 5, "Clip, ballast and verge");
                SetStation(StationFineEnabledForSession);
                foreach (var c in changes) c.renderer.sharedMaterial = c.applied;
                Debug.Log($"[WF_RAIL] {Count} existing renderers, {finishes.Count} shared finishes, K{line.RangeStart}..{line.RangeEnd}.");
            }

            static Material MaterialFor(Shader shader, int type, string label)
            {
                var m = new Material(shader) { name = "WF rail finish / " + label, hideFlags = HideFlags.DontSave };
                m.SetFloat("_Kind", type);
                m.SetFloat("_Cull", type == 0 || type == 5 ? (float)CullMode.Off : (float)CullMode.Back);
                return m;
            }

            public void SetStation(bool on)
            {
                if (!foundStation && on)
                    Debug.LogWarning("[WF_RAIL] Station datum changed; only the existing track preview will be used.");
                stationFine = on && foundStation;
                void Paint(Material m)
                {
                    m.SetVector("_WFStationAnchor", new Vector4(stationCenter.Position.x, stationCenter.Position.y,
                        stationCenter.Position.z, (float)stationCenter.s));
                    var f = stationCenter.Forward;
                    var r = stationCenter.Right;
                    m.SetVector("_WFStationAxes", new Vector4(f.x,f.z,r.x,r.z));
                    m.SetVector("_WFStationBand", new Vector4(WufengRailMesh.FineLeft,
                        WufengRailMesh.FineRight,WufengRailMesh.Feather,stationFine?1:0));
                }
                foreach (var m in finishes.Values) if (m) Paint(m);
                if (extras) Paint(extras);
                SetShape(ShapeEnabledForSession);
                SetRevival(RevivalEnabledForSession);
                int saved = first;
                if (saved != int.MinValue)
                {
                    Activate(int.MinValue);
                    Activate(saved);
                }
            }

            public void SetShape(bool on)
            {
                float show = on && stationFine && foundStation ? 1 : 0;
                foreach (var m in finishes.Values) if (m) m.SetFloat("_WFShapeFinish", show);
                if (extras) extras.SetFloat("_WFShapeFinish", show);
            }

            public WufengRailRevival GetRevival=>revival;
            public void SetRevival(bool show)
            {
                revivalVisible=show && stationFine && foundStation;
                if(revivalVisible && revival==null)revival=new WufengRailRevival(line,stationCenter);
                revival?.Rebase();
                lastLive=-1;
                PaintRevival();
            }
            public void SampleRevival()
            {
                if(!revivalVisible || revival==null)return;
                var a=CorridorAtmosphereController.Current;
                double now=Time.timeAsDouble;
                double elapsed=lastLive<0?0:now-lastLive;
                if(elapsed<=0 && lastLive>=0)return;
                lastLive=now;
                if(!drivePose)drivePose=Object.FindAnyObjectByType<CabRailMotion>();
                double hour=a ? GameData.GetDay()*24.0+a.Hour : double.NaN;
                revival.Sample(drivePose,elapsed,hour,CorridorWeatherState.GlobalWetness);
                PaintRevival();
            }
            public void PaintRevival()
            {
                if(revival==null)return;
                foreach(var m in finishes.Values) if(m)
                {
                    revival.Apply(m,revivalVisible);
                    m.SetFloat("_WFReopenTimber",revivalVisible?timber:0);
                }
                if(extras)revival.Apply(extras,revivalVisible);
            }
            public void SetSamplingVisuals(bool enabled){revivalVisible=enabled;PaintRevival();}
            public void SetBed(bool clean){revival?.SetBallast(clean);PaintRevival();}
            public void SetTimber(int value){timber=Mathf.Clamp(value,0,2);PaintRevival();}
            public void ResetRevival(){revival?.Reset();timber=0;PaintRevival();}

            public void Follow(Vector3 eye)
            {
                if (haveEye && (lastEye - eye).sqrMagnitude < 2.25f) return;
                line.ProjectToTrack(eye, out double s, out _, out _);
                var to = line.SampleAt(s);
                Activate((eye - to.Position).sqrMagnitude > 60f * 60f ? int.MinValue : (int)Math.Floor(s / Window));
                lastEye = eye;
                haveEye = true;
            }

            public void Focus(double s)
            {
                Activate((int)Math.Floor(Math.Clamp(s, line.RangeStart, line.RangeEnd) / Window));
                haveEye = false;
            }

            void Activate(int center)
            {
                if (center == first) return;
                first = center;
                stale.Clear();
                foreach (var pair in cells)
                    if (center == int.MinValue || Math.Abs(pair.Key - center) > Radius) stale.Add(pair.Key);
                foreach (var key in stale)
                {
                    var entry = cells[key];
                    entry.obj.SetActive(false);
                    cache.Push(entry);
                    cells.Remove(key);
                }
                if (center == int.MinValue) return;
                for (int i = center - Radius; i <= center + Radius; ++i)
                {
                    if (cells.ContainsKey(i)) continue;
                    double begin = Math.Max(line.RangeStart, i * Window);
                    double end = Math.Min(line.RangeEnd, (i + 1) * Window);
                    if (end <= begin) continue;
                    var cell = cache.Count > 0 ? cache.Pop() : new Cell(holder.transform, extras);
                    cells.Add(i, cell);
                    cell.obj.name = "WF_SeatAndVerge_" + i;
                    cell.counts = writer.Build(line, begin, end, cell.mesh,
                        stationFine?stationCenter.s:double.NaN);
                    cell.obj.SetActive(cell.mesh.vertexCount != 0);
                }
            }

            public string Summary
            {
                get
                {
                    int clips = 0, joints = 0, rocks = 0, tufts = 0, fittings = 0, tris = 0, verts = 0;
                    foreach (var c in cells.Values)
                    {
                        clips += c.counts.clips; joints += c.counts.joints;
                        rocks += c.counts.rocks; tufts += c.counts.tufts; fittings += c.counts.fittings;
                        tris += c.counts.tris;
                        verts += c.mesh.vertexCount;
                    }
                    return $"cells={cells.Count}, pooled={cache.Count}, clips={clips}, joints={joints}, chips={rocks}, herbs={tufts}, fittings={fittings}, verts={verts}, tris={tris}, stationFine={stationFine}";
                }
            }

            public void Dispose()
            {
                foreach (var c in changes)
                    if (c.renderer && c.renderer.sharedMaterial == c.applied) c.renderer.sharedMaterial = c.original;
                if (holder) Object.DestroyImmediate(holder);
                foreach (var c in cells.Values) if (c.mesh) Object.DestroyImmediate(c.mesh);
                foreach (var c in cache) if (c.mesh) Object.DestroyImmediate(c.mesh);
                foreach (var m in finishes.Values) if (m) Object.DestroyImmediate(m);
                if (extras) Object.DestroyImmediate(extras);
                revival?.Dispose();revival=null;
                cells.Clear(); cache.Clear(); finishes.Clear(); changes.Clear();
            }
        }
    }
}

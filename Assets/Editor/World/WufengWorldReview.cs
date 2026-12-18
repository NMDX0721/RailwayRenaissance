using UnityEngine.Rendering.Universal;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 雾峰线 Phase 1 (1:1 8.32 km · 10 块流式 Terrain) 自动化几何/材质/动力学与 Play Mode 视觉验收入口。
    /// 批处理入口：WufengWorldReview.Batch（不加 -quit）。
    /// </summary>
    [InitializeOnLoad]
    public static class WufengWorldReview
    {
        const string PendingKey = "WufengWorldReview.Pending";
        const string StaticLineKey = "WufengWorldReview.StaticLine";
        const string OutputDir = "tools/world_review/wufeng_v1";

        static readonly List<string> errors = new();
        static readonly List<string> reportLines = new();
        static double deadline;
        static int step;
        static bool hookInstalled;

        static WufengWorldReview()
        {
            if (SessionState.GetBool(PendingKey, false))
            {
                deadline = EditorApplication.timeSinceStartup + 120.0;
                InstallLogHook();
                EditorApplication.update += PlayUpdate;
            }
        }

        public static void Batch()
        {
            try
            {
                Directory.CreateDirectory(OutputDir);
                SessionState.SetString(StaticLineKey, string.Empty);
                WufengCorridorBuilder.BuildScene(saveScene: true);
                CorridorWeatherController.LockForReview(WeatherPreset.Clear);
                VerifyStaticGeometry();
                SessionState.SetBool(PendingKey, true);
                InstallLogHook();
                deadline = EditorApplication.timeSinceStartup + 120.0;
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
            }
            catch (Exception e)
            {
                Debug.LogError("WUFENG_WORLD_REVIEW_BUILD_FAIL: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void InstallLogHook()
        {
            if (hookInstalled) return;
            hookInstalled = true;
            errors.Clear();
            Application.logMessageReceived += (cond, trace, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"[{type}] {cond}");
            };
        }

        static void Require(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException(msg);
        }

        static void VerifyStaticGeometry()
        {
            Physics.SyncTransforms();
            var align = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            Require(align != null, "Missing RailwayCorridorAlignment in WufengCorridor_V1");
            align.EnsureBuilt();
            Require(align.Stations.Count == 2, $"Expected 2 stations got {align.Stations.Count}");
            Require(align.Sidings.Count == 2, $"Expected 2 sidings got {align.Sidings.Count}");

            // 1. 验证 s=0 锚点与 CabReviewTrack 契约完全一致
            var s0 = align.SampleAt(0.0);
            Require(Vector3.Distance(s0.Position, new Vector3(0f, RailwayCorridorAlignment.RailDatum, RailwayCorridorAlignment.ZOrigin)) < 0.002f,
                $"s=0 anchor mismatch: {s0.Position}");
            Require(Vector3.Dot(s0.Forward, Vector3.back) > 0.9999f, $"s=0 tangent mismatch: {s0.Forward}");

            // 2. 验证 10 块 2 km x 2 km 流式地形邻接、全线 8.32 km 净空（无穿轨）及 K5+200 涵洞净空
            var streamer = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>();
            Require(streamer != null && streamer.Tiles.Count == 10, $"Expected 10 Terrain tiles got {streamer?.Tiles.Count ?? 0}");
            streamer.StitchNeighbors();

            double maxTrackCheckErr = 0.0;
            int samplesChecked = 0;
            float minClearance = 999f;
            for (double s = -80.0; s <= 8160.0; s += 20.0)
            {
                var smp = align.SampleAt(s);
                align.ProjectToTrack(smp.Position, out double projS, out float projLat, out float projY);
                maxTrackCheckErr = Math.Max(maxTrackCheckErr, Math.Abs(projY - smp.Position.y));
                Require(Math.Abs(projLat) < 0.02f && Math.Abs(projS - s) < 0.30f,
                    $"ProjectToTrack drift at s={s}: projS={projS} lat={projLat}");

                if (Math.Abs(s - align.CulvertS) > 10.0)
                {
                    foreach (float lat in new[] { -1.3f, 0f, 1.3f })
                    {
                        Vector3 p = smp.Position + smp.Right * lat;
                        float gy = WufengCorridorBuilder.SampleTerrainHeight(p);
                        float clearance = smp.Position.y - gy;
                        minClearance = Mathf.Min(minClearance, clearance);
                        Require(clearance >= 0.30f, $"Terrain pierces track at s={s} lat={lat}: groundY={gy} railY={smp.Position.y}");
                    }
                }
                samplesChecked++;
            }

            // 3. 验证 K2+100 欠超高曲线、物理倾覆动力学接口及 K5+200 涵洞
            var cantSmp = align.SampleAt(2100.0);
            Require(Math.Abs(cantSmp.ActualCantMm - 50.0) < 1.0 && Math.Abs(cantSmp.DesignCantMm - 80.0) < 1.0,
                $"K2+100 cant mismatch: act={cantSmp.ActualCantMm} des={cantSmp.DesignCantMm}");
            align.ComputeLateralDynamics(2100.0, 12.5f, out _, out float def45, out float ratio45);
            align.ComputeLateralDynamics(2100.0, 36.1f, out _, out _, out float ratio130);
            Require(def45 > 20f && ratio45 < 0.20f && ratio130 > 1.0f,
                $"ComputeLateralDynamics unexpected at K2+100: def45={def45} ratio45={ratio45} ratio130={ratio130}");

            // 4. 验证双站台限界（靠轨边 >= 2.10 m）与 Collider + 碰撞障碍物注册
            var volumes = UnityEngine.Object.FindObjectsByType<PlatformClearanceVolume>();
            Require(volumes.Length == 2, $"Expected 2 PlatformClearanceVolume got {volumes.Length}");
            foreach (var v in volumes)
            {
                Require(v.GetComponent<Collider>() != null, $"Platform {v.spec.stationId} missing Collider");
                Require(v.spec.edgeOffsetFromCenterX >= 2.10f, $"Platform {v.spec.stationId} gauge violation: {v.spec.edgeOffsetFromCenterX}");
                var smp = align.SampleAt(v.spec.stopS);
                float edgeTop = smp.Position.y + v.spec.platformHeightAboveRail;
                Vector3 rayFrom = smp.Position + smp.Right * (v.spec.lateralSign * (v.spec.edgeOffsetFromCenterX + 0.35f)) + Vector3.up * 3.0f;
                Require(v.GetComponent<Collider>().Raycast(new Ray(rayFrom, Vector3.down), out var hit, 6f),
                    $"Platform {v.spec.stationId} deck raycast missed");
                Require(Mathf.Abs(hit.point.y - edgeTop) < 0.01f, $"Platform {v.spec.stationId} top mismatch: {hit.point.y} vs {edgeTop}");
            }

            var hazards = UnityEngine.Object.FindObjectsByType<WorldHazardCollider>();
            Require(hazards.Length >= 25, $"Expected >=25 WorldHazardCollider entries got {hazards.Length}");

            // 4b. 验证道床与轨枕顶面法向朝上（防止背面剔除发黑）
            var chunk0 = GameObject.Find("MainTrack_Chunk_00");
            Require(chunk0 != null, "Missing MainTrack_Chunk_00");
            foreach (string subName in new[] { "Ballast", "Sleepers" })
            {
                var sub = chunk0.transform.Find(subName);
                Require(sub != null, $"Missing MainTrack_Chunk_00/{subName}");
                var m = sub.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] nrms = m.normals;
                float maxY = -1f;
                for (int i = 0; i < nrms.Length; i++) maxY = Mathf.Max(maxY, nrms[i].y);
                Require(maxY > 0.7f, $"Upward normal missing on MainTrack_Chunk_00/{subName}: maxY={maxY}");
            }

            // 4c. 验证 K5+200 溪流未因 SmoothStep 漂移，且水面高于涵洞混凝土底板
            var culSmp = align.SampleAt(align.CulvertS);
            var streamGo = GameObject.Find("K5200_Culvert_Stream");
            Require(streamGo != null, "Missing K5200_Culvert_Stream");
            var streamMesh = streamGo.GetComponent<MeshFilter>().sharedMesh;
            float distXZ = Vector2.Distance(new Vector2(streamMesh.bounds.center.x, streamMesh.bounds.center.z),
                                            new Vector2(culSmp.Position.x, culSmp.Position.z));
            Require(distXZ < 25f, $"K5200_Culvert_Stream drifted from culvert by {distXZ:F1}m");
            Vector3 midWater = streamMesh.vertices[streamMesh.vertexCount / 2];
            Require(midWater.y > culSmp.Position.y - 3.50f && midWater.y < culSmp.Position.y - 2.0f,
                $"K5200_Culvert_Stream water elevation out of culvert barrel: y={midWater.y:F2} vs railY={culSmp.Position.y:F2}");

            // 5. 验证场景所有 Renderer 均有有效材质（无粉红错误材质；世界物体无未映射 Default-Material）
            var worldRoot = GameObject.Find("Wufeng_Corridor_Root")?.transform;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                bool isWorld = worldRoot != null && r.transform.IsChildOf(worldRoot);
                foreach (var m in r.sharedMaterials)
                {
                    Require(m != null && m.shader != null && m.shader.name != "Hidden/InternalErrorShader",
                        $"Invalid or error shader material on {r.gameObject.name}: {m?.name}");
                    if (isWorld)
                        Require(m.name != "Default-Material", $"Unmapped Default-Material on world object {r.gameObject.name}");
                }
            }

            // 6. 验证 3 节 NF-5K 列车与走廊桥接组件已合入场景
            Require(UnityEngine.Object.FindAnyObjectByType<CabRailMotion>() != null, "Missing CabRailMotion in WufengCorridor_V1");
            Require(UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>() != null, "Missing CabSimulationDriver in WufengCorridor_V1");
            Require(UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>() != null, "Missing WufengCorridorTrainBridge in WufengCorridor_V1");
            Require(GameObject.Find("Car2_Intermediate") != null && GameObject.Find("Car3_Tail") != null, "Missing Car2_Intermediate or Car3_Tail");

            string statLine = $"STATIC_GEO_OK span={align.RangeStart}..{align.RangeEnd} tiles={streamer.Tiles.Count} samples={samplesChecked} minClear={minClearance:F2}m maxProjErr={maxTrackCheckErr:F5}m hazards={hazards.Length}";
            SessionState.SetString(StaticLineKey, statLine);
            Debug.Log("[WufengWorldReview] " + statLine);
        }

        static void PlayUpdate()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("Timeout in PlayUpdate step=" + step); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 4) return;

            try
            {
                if (step == 0)
                {
                    reportLines.Clear();
                    string savedStat = SessionState.GetString(StaticLineKey, string.Empty);
                    if (!string.IsNullOrEmpty(savedStat)) reportLines.Add(savedStat);

                    var sig = UnityEngine.Object.FindAnyObjectByType<SemaphoreSignal>();
                    var gate = UnityEngine.Object.FindAnyObjectByType<LevelCrossingGate>();
                    var clock = UnityEngine.Object.FindAnyObjectByType<StationClock>();
                    var bridge = UnityEngine.Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                    var motion = UnityEngine.Object.FindAnyObjectByType<CabRailMotion>();
                    var driver = UnityEngine.Object.FindAnyObjectByType<CabSimulationDriver>();
                    var atoViews = UnityEngine.Object.FindAnyObjectByType<AtoCameraViews>();
                    var align = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
                    var atmos = UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                    Require(sig != null && gate != null && clock != null && bridge != null && motion != null && driver != null && atoViews != null && align != null && atmos != null,
                        $"Missing runtime controllers in Play Mode: sig={sig != null} gate={gate != null} clock={clock != null} bridge={bridge != null} motion={motion != null} driver={driver != null} atoViews={atoViews != null} align={align != null} atmos={atmos != null}");

                    Require(motion.Track != null && motion.Track.IsCustom && Math.Abs(motion.Track.RangeEnd - 8200.0) < 1.0,
                        $"CabRailMotion did not bind 8.32 km custom corridor track: custom={motion.Track?.IsCustom} end={motion.Track?.RangeEnd}");
                    string trackLine = $"TRAIN_TRACK_OK span={motion.Track.RangeStart}..{motion.Track.RangeEnd}";
                    reportLines.Add(trackLine);
                    Debug.Log("[WufengWorldReview] " + trackLine);

                    Require(CrewBadge.ExternalHourProvider != null, "CrewBadge.ExternalHourProvider was not wired");
                    var eng = driver.GetComponent<CabEngineState>();
                    Require(eng != null && eng.DistanceToNextStation > 7500f,
                        $"Expected Wufeng->Chashan ~8000m DistanceToNextStation, got {eng?.DistanceToNextStation}");

                    Require(bridge.StepOffTrain() && bridge.IsWorldWalking, "StepOffTrain failed");
                    Require(Camera.main.transform.position.y > RailwayCorridorAlignment.RailDatum + 1.5f,
                        $"Unexpected off-train eye height on Wufeng platform: {Camera.main.transform.position.y}");
                    bridge.ToggleThirdPerson();
                    Require(bridge.IsThirdPerson, "ToggleThirdPerson failed to enter 3P");
                    bridge.ToggleThirdPerson();
                    Require(!bridge.IsThirdPerson, "ToggleThirdPerson failed to return to 1P");
                    bridge.ToggleFreeFly();
                    Require(bridge.IsFreeFlying, "ToggleFreeFly failed to enter noclip free-fly");
                    bridge.ToggleFreeFly();
                    Require(!bridge.IsFreeFlying, "ToggleFreeFly failed to exit noclip free-fly");
                    Require(bridge.StepOnTrain(0) && !bridge.IsWorldWalking, "StepOnTrain failed");
                    const string boardLine = "BOARDING_OK CAMERA_MODES_OK";
                    reportLines.Add(boardLine);
                    Debug.Log("[WufengWorldReview] " + boardLine);

                    var exploreUi = bridge.GetComponent<WufengCorridorExploreUI>();
                    Require(exploreUi != null, "WufengCorridorExploreUI was not auto-attached to WufengCorridorTrainBridge");
                    exploreUi.DrawerOpen = true;
                    exploreUi.ActiveTab = 0; exploreUi.SyncNow();
                    exploreUi.ActiveTab = 1; exploreUi.SyncNow();
                    exploreUi.ActiveTab = 2; exploreUi.SyncNow();
                    exploreUi.DrawerOpen = false;
                    exploreUi.RestartTutorial();
                    Require(exploreUi.TutorialVisible && exploreUi.TutorialStep == 0,
                        $"Tutorial failed to start at step 0: visible={exploreUi.TutorialVisible} step={exploreUi.TutorialStep}");
                    Require(bridge.StepOffTrain(), "ExploreUI tutorial step 0 StepOffTrain failed");
                    exploreUi.SyncNow();
                    Require(exploreUi.TutorialStep == 1, $"Expected tutorial step 1 after StepOffTrain, got {exploreUi.TutorialStep}");
                    Require(bridge.SetThirdPerson(true), "ExploreUI tutorial step 1 SetThirdPerson failed");
                    exploreUi.SyncNow();
                    Require(exploreUi.TutorialStep == 2, $"Expected tutorial step 2 after SetThirdPerson, got {exploreUi.TutorialStep}");
                    bridge.SetMouseScale(true);
                    exploreUi.SyncNow();
                    Require(exploreUi.TutorialStep == 3, $"Expected tutorial step 3 after SetMouseScale, got {exploreUi.TutorialStep}");
                    bridge.SetMouseScale(false);
                    exploreUi.DismissTutorial();
                    Require(!exploreUi.TutorialVisible, "ExploreUI tutorial failed to dismiss");
                    Require(bridge.StepOnTrain(0) && !bridge.IsWorldWalking, "ExploreUI could not return to cab view 0");
                    const string exploreLine = "EXPLORE_UI_OK";
                    reportLines.Add(exploreLine);
                    Debug.Log("[WufengWorldReview] " + exploreLine);

                    // 天文太阳弧线（东->南->西）与白天熄灯/黄昏亮灯校验
                    atmos.SetHour(6.25f);
                    float azDawn = atmos.SunAzimuthDeg;
                    Require(azDawn > 65f && azDawn < 105f, $"Dawn azimuth should be East (65..105), got {azDawn}");
                    atmos.SetHour(12.0f);
                    float azNoon = atmos.SunAzimuthDeg;
                    float elNoon = atmos.SunElevationDeg;
                    float dayLamp = atmos.ActiveLampAverageIntensity();
                    Require(azNoon > 165f && azNoon < 195f && elNoon > 55f, $"Noon sun arc unexpected: az={azNoon} el={elNoon}");
                    Require(dayLamp < 0.05f, $"Daytime lamps should auto-off, got {dayLamp}");
                    atmos.SetHour(17.75f);
                    float azDusk = atmos.SunAzimuthDeg;
                    Require(azDusk > 255f && azDusk < 295f, $"Evening azimuth should be West (255..295), got {azDusk}");
                    atmos.SetHour(18.22f);
                    float duskLamp = atmos.ActiveLampAverageIntensity();
                    Require(duskLamp > 0.35f, $"Dusk lamps should illuminate, got {duskLamp}");
                    atmos.SetHour(9.5f);
                    string atmosLine = $"ATMOS_OK az={azDawn:F1}/{azNoon:F1}/{azDusk:F1} noonElev={elNoon:F1} lamps={dayLamp:F2}/{duskLamp:F2}";
                    reportLines.Add(atmosLine);
                    Debug.Log("[WufengWorldReview] " + atmosLine);

                    sig.ApplyImmediate(false);
                    float redZ = sig.CurrentArmAngle;
                    sig.ApplyImmediate(true);
                    float greenZ = sig.CurrentArmAngle;
                    Require(Mathf.Abs(greenZ - redZ) > 30f, $"Semaphore arm did not swing: {redZ} -> {greenZ}");

                    gate.ApplyImmediate(false);
                    float openDeg = gate.CurrentElevationDegrees;
                    gate.ApplyImmediate(true);
                    float closedDeg = gate.CurrentElevationDegrees;
                    Require(Mathf.Abs(openDeg - closedDeg) > 60f, $"Crossing gate did not move: {openDeg} -> {closedDeg}");

                    clock.SyncFromHour(9.5f);
                    float h930 = clock.CurrentHourAngle;
                    clock.SyncFromHour(18.0f);
                    Require(Mathf.Abs(clock.CurrentHourAngle - h930) > 90f, "StationClock hand did not update");

                    string playLine = $"PLAY_CONTROLLERS_OK sigDelta={Mathf.Abs(greenZ - redZ):F1} gateDelta={Mathf.Abs(openDeg - closedDeg):F1}";
                    reportLines.Add(playLine);
                    Debug.Log("[WufengWorldReview] " + playLine);

                    driver.ReviewPanelVisible = false;
                    atoViews.WorldWalkSuspended = true;
                    bridge.enabled = false;
                    Camera.main.transform.SetParent(null, true);
                    var hud = GameObject.Find("Ato_Hud");
                    if (hud != null) hud.SetActive(false);

                    CaptureAllViews(align);
                    Require(errors.Count == 0, $"Captured {errors.Count} Unity errors: {string.Join(" | ", errors)}");

                    File.WriteAllLines(Path.Combine(OutputDir, "report.txt"), reportLines);
                    Finish(null);
                }
            }
            catch (Exception e)
            {
                Finish(e.ToString());
            }
        }

        static Vector3 ClampAboveGround(Vector3 pos, float minClearanceM)
        {
            float gy = WufengCorridorBuilder.SampleTerrainHeight(pos);
            if (pos.y < gy + minClearanceM) pos.y = gy + minClearanceM;
            return pos;
        }

        /// <summary>脱轨弯道实景（给用户做脱轨效果参考）：K1+890..K2+350 R300 欠超高段，空线一组、整列停在弯上一组。</summary>
        static void DerailCurve(Camera cam, RailwayCorridorAlignment align)
        {
            const string dir = "../derail_curve_20261204/";
            Directory.CreateDirectory(Path.Combine(OutputDir, dir));
            var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in arms) r.enabled = false;

            var mid = align.SampleAt(2100.0);
            // 弯道外侧：圆心在转向一侧，另一侧即脱轨甩出的方向
            Vector3 chordMid = (align.SampleAt(2040.0).Position + align.SampleAt(2160.0).Position) * 0.5f;
            Vector3 outward = mid.Position - chordMid; outward.y = 0f; outward.Normalize();
            Vector3 Over(double s, float outM, float up)
            {
                var at = align.SampleAt(s);
                Vector3 side = Vector3.Dot(at.Right, outward) >= 0f ? at.Right : -at.Right;
                return ClampAboveGround(at.Position + side * outM + Vector3.up * up, Mathf.Min(up, 1.6f));
            }
            Vector3 On(double s, float up) => align.SampleAt(s).Position + Vector3.up * up;

            var views = new (string name, Vector3 eye, Vector3 look, float fov)[]
            {
                ("A_driver_approach", On(2010.0, 3.2f), On(2085.0, 1.2f), 55f),
                ("B_outer_ground",    Over(2060.0, 11f, 1.7f), On(2110.0, 1.6f), 50f),
                ("C_inner_ground",    Over(2060.0, -11f, 1.7f), On(2110.0, 1.6f), 50f),
                ("D_outer_high",      Over(2040.0, 26f, 18f), On(2110.0, 0f), 50f),
                ("E_top_down",        On(2095.0, 95f) - mid.Forward * 6f, On(2100.0, 0f), 55f),
                ("F_far_whole_curve", Over(1990.0, -45f, 30f), On(2130.0, 0f), 50f),
            };

            var motion = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabRailMotion>();
            Require(motion != null && motion.Vehicle != null, "Missing rail motion for the curve shots");
            double was = motion.Station;
            void Park(double station)
            {
                motion.Apply(station, 0.0, 0.0, 0.0, 0.02, motion.TrackSeed, true);
                foreach (var f in UnityEngine.Object.FindObjectsByType<RailwayRenaissance.Cab.CabConsistFollower>(FindObjectsSortMode.None))
                    f.SendMessage("LateUpdate");
            }

            Park(-100.0);       // 空线：先把车挪出画面
            foreach (var v in views) Shoot(cam, dir + "empty_" + v.name, v.eye, v.look, v.fov, 2560, 1440);
            Park(2125.0);       // 头车过弯心，后两节在弯上
            foreach (var v in views)
                if (v.name != "A_driver_approach") Shoot(cam, dir + "train_" + v.name, v.eye, v.look, v.fov, 2560, 1440);
            reportLines.Add($"DERAIL_CURVE_OK head={motion.Station:F0} body={motion.Vehicle.position}");
            Park(was);
            foreach (var r in arms) r.enabled = true;
        }

        /// <summary>光照色调样板台：同一道阳光下摆灰球、白墙、石头、灌木和一棵投树影的树，运行时临时放置。</summary>
        static void LightSample(Camera cam, Transform house)
        {
            const string dir = "../component_01_light/";
            Directory.CreateDirectory(Path.Combine(OutputDir, dir));
            var kit = Resources.Load<GameObject>("Vegetation/WF_Veg_Kit");
            var plant = Resources.Load<Material>("Shaders/AnimeGrass");
            var paint = Resources.Load<Shader>("Shaders/AnimeStation");
            Require(kit != null && plant != null && paint != null, "Light sample is missing assets");

            Vector3 seek = house.TransformPoint(new Vector3(16f, 0f, -14f)), centre = seek;
            bool found = false;
            for (int ring = 0; ring < 30 && !found; ring++)
                for (int a = 0; a < 16 && !found; a++)
                {
                    Vector3 at = seek + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * (ring * 1.5f);
                    float low = float.MaxValue, high = float.MinValue;
                    for (int c = 0; c < 8; c++)
                    {
                        float h = WufengCorridorBuilder.SampleTerrainHeight(at + Quaternion.Euler(0f, c * 45f, 0f) * Vector3.forward * 3f);
                        low = Mathf.Min(low, h); high = Mathf.Max(high, h);
                    }
                    if (high - low < 0.45f && WufengSite.Clear(at.x, at.z, 4f)) { centre = at; found = true; }
                }
            Require(found, "No flat clear spot for the light sample");
            centre.y = WufengCorridorBuilder.SampleTerrainHeight(centre);

            // 机位固定（按 9.5 时太阳方位取侧光），改前改后才能逐像素对比
            Vector3 flat = new Vector3(0.952f, 0f, 0.307f).normalized;
            Vector3 toEye = Quaternion.Euler(0f, 55f, 0f) * flat;
            Vector3 across = Vector3.Cross(Vector3.up, toEye).normalized;

            var made = new List<UnityEngine.Object>();
            Material Paint(Color color)
            {
                var m = new Material(paint);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_WorldTone", 1f);
                made.Add(m);
                return m;
            }
            Vector3 Stand(float side, float near, float up)
            {
                Vector3 at = centre + across * side + toEye * near;
                at.y = WufengCorridorBuilder.SampleTerrainHeight(at) + up;
                return at;
            }
            void Shape(PrimitiveType type, Vector3 at, Vector3 size, Quaternion turn, Material m)
            {
                var go = GameObject.CreatePrimitive(type);
                go.transform.SetPositionAndRotation(at, turn);
                go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = m;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                made.Add(go);
            }
            void Place(string name, Vector3 at, float scale)
            {
                var filter = Array.Find(kit.GetComponentsInChildren<MeshFilter>(true), f => f.name.StartsWith("VEG_" + name, StringComparison.OrdinalIgnoreCase) && f.name.EndsWith("_L0"));
                Require(filter != null, "Kit model missing: " + name);
                var go = new GameObject("Sample_" + name);
                var node = filter.transform.localToWorldMatrix;
                go.transform.SetPositionAndRotation(at, node.rotation);
                go.transform.localScale = node.lossyScale * scale;
                go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = plant;
                made.Add(go);
            }
            Shape(PrimitiveType.Sphere, Stand(-1.5f, 0.3f, 0.45f), Vector3.one * 0.9f, Quaternion.identity, Paint(new Color(0.5f, 0.5f, 0.5f)));
            Shape(PrimitiveType.Cube, Stand(0.2f, -1.3f, 0.75f), new Vector3(2.2f, 1.5f, 0.25f), Quaternion.LookRotation(Quaternion.Euler(0f, -20f, 0f) * toEye), Paint(new Color(0.78f, 0.76f, 0.72f)));
            Place("Boulder", Stand(1.5f, 0.4f, 0.05f), 0.8f);
            Place("Shrub", Stand(2.7f, -0.6f, 0f), 1f);
            Place("Tree", centre + flat * 4.5f - across * 0.5f, 1f);

            var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in arms) r.enabled = false;
            Vector3 eye = Stand(0f, 6.5f, 2.1f);
            Shoot(cam, dir + "sample", eye, centre + Vector3.up * 0.5f, 52f, 2560, 1440);
            // 迎着太阳往树冠里看：光晕与光束
            Shoot(cam, dir + "backlit", Stand(0f, 0f, 1.1f) - flat * 6f + across * 1.5f, centre + flat * 3f + Vector3.up * 2.4f, 62f, 2560, 1440);
            foreach (var r in arms) r.enabled = true;
            foreach (var o in made)
                if (o is GameObject) UnityEngine.Object.DestroyImmediate(o);
            foreach (var o in made)
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            var sun = RenderSettings.sun;
            Require(UnityEngine.Object.FindAnyObjectByType<WufengSunGlow>() != null, "Sun glow was not installed");
            reportLines.Add($"LIGHT_SAMPLE_OK at={centre} sun={(sun != null ? -sun.transform.forward : Vector3.zero)}");
        }

        /// <summary>地表固定机位（近、中、俯视、低角度坡面），暂时去掉云影，只看材质本身。</summary>
        static void GroundShots(Camera cam, Transform house)
        {
            const string dir = "../component_02_ground/";
            Directory.CreateDirectory(Path.Combine(OutputDir, dir));
            var atmos = CorridorAtmosphereController.Current;
            atmos?.SetHour(9.5f);
            float shade = Shader.GetGlobalFloat("_WufengCloudShadow");
            Shader.SetGlobalFloat("_WufengCloudShadow", 0f);
            var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in arms) r.enabled = false;
            Vector3 Ground(Vector3 at, float up) { at.y = WufengCorridorBuilder.SampleTerrainHeight(at) + up; return at; }
            void Look(string name, Vector3 from, float eyeUp, Vector3 to, float fov) =>
                Shoot(cam, dir + name, Ground(house.TransformPoint(from), eyeUp), Ground(house.TransformPoint(to), 0f), fov, 2560, 1440);
            Look("near", new Vector3(16f, 0f, -14f), 1.5f, new Vector3(19f, 0f, -19f), 55f);
            Look("mid", new Vector3(14f, 0f, -8f), 7f, new Vector3(34f, 0f, -38f), 55f);
            Look("high", new Vector3(10f, 0f, 0f), 40f, new Vector3(60f, 0f, -110f), 58f);
            Look("slope", new Vector3(6f, 0f, -70f), 3f, new Vector3(30f, 0f, -150f), 55f);
            // the view from a coach window, a little down the line from the station, to either side
            var line = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            double beside = 0.0;
            for (double s = 0.0; s < 8000.0; s += 5.0)
                if ((line.SampleAt(s).Position - house.position).sqrMagnitude < (line.SampleAt(beside).Position - house.position).sqrMagnitude) beside = s;
            var seat = line.SampleAt(beside + 260.0);
            foreach (var (side, tag) in new[] { (1f, "window_r"), (-1f, "window_l") })
                Shoot(cam, dir + tag, seat.Position + seat.Right * (1.6f * side) + Vector3.up * 3.0f,
                    Ground(seat.Position + seat.Right * (34f * side) + seat.Forward * 22f, 1.0f), 55f, 2560, 1440);
            foreach (var r in arms) r.enabled = true;
            Shader.SetGlobalFloat("_WufengCloudShadow", shade);
        }

        /// <summary>地表回归：走远再回来是否一致、镜头微移时远景是否闪、车窗连续行进、黄昏。</summary>
        static void GroundChecks(Camera cam, Transform house)
        {
            const string dir = "../component_02_ground/";
            var atmos = CorridorAtmosphereController.Current;
            atmos?.SetHour(9.5f);
            var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in arms) r.enabled = false;
            var line = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            double beside = 0.0;
            for (double s = 0.0; s < 8000.0; s += 5.0)
                if ((line.SampleAt(s).Position - house.position).sqrMagnitude < (line.SampleAt(beside).Position - house.position).sqrMagnitude) beside = s;
            Vector3 Ground(Vector3 at, float up) { at.y = WufengCorridorBuilder.SampleTerrainHeight(at) + up; return at; }
            var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var read = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var target = cam.targetTexture;
            var active = RenderTexture.active;
            cam.targetTexture = rt;
            Color32[] Grab(Vector3 from, Vector3 to)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                cam.fieldOfView = 55f;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                return read.GetPixels32();
            }
            double Differ(Color32[] a, Color32[] b)
            {
                long sum = 0;
                for (int i = 0; i < a.Length / 2; i++) sum += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);   // lower half: the ground
                return sum / (a.Length / 2 * 3.0);
            }
            try
            {
                var near = Ground(house.TransformPoint(new Vector3(16f, 0f, -14f)), 1.5f);
                var nearAt = Ground(house.TransformPoint(new Vector3(19f, 0f, -19f)), 0f);
                var first = Grab(near, nearAt);
                var again = Grab(near, nearAt);
                var away = line.SampleAt(beside + 900.0);
                Grab(away.Position + Vector3.up * 3f, away.Position + away.Forward * 30f);
                var back = Grab(near, nearAt);
                Debug.Log($"WUFENG_GROUND_CHECK contact same={Differ(first, again):F3} afterReturn={Differ(first, back):F3}");

                var terrain = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>().Tiles[0].terrain;
                var land = terrain.materialTemplate;
                var current = land.shader;
                var high = Ground(house.TransformPoint(new Vector3(10f, 0f, 0f)), 40f);
                var highAt = Ground(house.TransformPoint(new Vector3(60f, 0f, -110f)), 0f);
                var nudge = Quaternion.LookRotation(highAt - high) * Vector3.right * 0.04f;
                foreach (var (tag, shader) in new[] { ("round3", Shader.Find("Hidden/GroundPerf/round3")), ("current", current) })
                {
                    land.shader = shader;
                    var a = Grab(high, highAt);
                    var b = Grab(high + nudge, highAt + nudge);
                    Debug.Log($"WUFENG_GROUND_CHECK farNudge shader={tag} diff={Differ(a, b):F3}");
                }
                land.shader = current;

                // terrain level of detail: the same view with the mesh simplification as shipped and almost off
                var seatLod = line.SampleAt(beside + 260.0);
                var lodFrom = seatLod.Position - seatLod.Right * 1.6f + Vector3.up * 3.0f;
                var lodTo = Ground(seatLod.Position - seatLod.Right * 34f + seatLod.Forward * 22f, 1.0f);
                var tiles = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>().Tiles;
                float shipped = tiles[0].terrain.heightmapPixelError;
                var coarse = Grab(lodFrom, lodTo);
                var errors = new float[tiles.Count];
                for (int i = 0; i < tiles.Count; i++) { errors[i] = tiles[i].terrain.heightmapPixelError; tiles[i].terrain.heightmapPixelError = 1f; }
                var fineMesh = Grab(lodFrom, lodTo);
                // control: a grossly simplified mesh must change the picture, or this camera never saw the setting change
                for (int i = 0; i < tiles.Count; i++) { tiles[i].terrain.heightmapPixelError = 200f; tiles[i].terrain.Flush(); }
                var rough = Grab(lodFrom, lodTo);
                for (int i = 0; i < tiles.Count; i++) { tiles[i].terrain.heightmapPixelError = errors[i]; tiles[i].terrain.Flush(); }
                Debug.Log($"WUFENG_GROUND_CHECK terrainLod pixelError={shipped} diffToFinest={Differ(coarse, fineMesh):F3} controlDiffTo200={Differ(coarse, rough):F3} enabled={tiles[0].terrain.drawHeightmap}");

                // continuous running: 0.4 m a frame (12 m/s at 30 fps). The planting normally adds a few cells a frame;
                // clearing its once-per-frame guard lets it do that here too, so cells arrive as they would in play.
                var turf = UnityEngine.Object.FindAnyObjectByType<WufengGrassField>();
                var litter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
                const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var guards = new (object owner, System.Reflection.FieldInfo field)[]
                {
                    (turf, typeof(WufengGrassField).GetField("filledFrame", hidden)),
                    (litter, typeof(WufengGroundScatter).GetField("filledFrame", hidden)),
                };
                string frames = Path.GetFullPath("Library/ground_drive");
                Directory.CreateDirectory(frames);
                Color32[] last = null;
                var steps = new System.Collections.Generic.List<double>();
                for (int k = 0; k < 180; k++)
                {
                    foreach (var (owner, field) in guards) field.SetValue(owner, -1);
                    var seat = line.SampleAt(beside + 230.0 + k * 0.4);
                    var now = Grab(seat.Position - seat.Right * 1.6f + Vector3.up * 3.0f,
                        Ground(seat.Position - seat.Right * 34f + seat.Forward * 22f, 1.0f));
                    File.WriteAllBytes(Path.Combine(frames, $"f{k:D3}.png"), read.EncodeToPNG());
                    if (last != null) steps.Add(Differ(last, now));
                    last = now;
                }
                var sorted = new System.Collections.Generic.List<double>(steps);
                sorted.Sort();
                Debug.Log($"WUFENG_GROUND_CHECK drive frames={steps.Count + 1} stepDiffMedian={sorted[sorted.Count / 2]:F3} max={sorted[sorted.Count - 1]:F3} maxAtFrame={steps.IndexOf(sorted[sorted.Count - 1]) + 1}");

                for (int k = 0; k < 4; k++)
                {
                    var seat = line.SampleAt(beside + 260.0 + k * 12.0);
                    cam.targetTexture = target;
                    Shoot(cam, dir + "drive_" + k, seat.Position - seat.Right * 1.6f + Vector3.up * 3.0f,
                        Ground(seat.Position - seat.Right * 34f + seat.Forward * 22f, 1.0f), 55f, 1280, 720);
                }
                atmos?.SetHour(17.8f);
                Shoot(cam, dir + "dusk_near", near, nearAt, 55f, 1920, 1080);
                var side = line.SampleAt(beside + 260.0);
                Shoot(cam, dir + "dusk_window", side.Position - side.Right * 1.6f + Vector3.up * 3.0f,
                    Ground(side.Position - side.Right * 34f + side.Forward * 22f, 1.0f), 55f, 1920, 1080);
                atmos?.SetHour(9.5f);
            }
            finally
            {
                cam.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(read);
                foreach (var r in arms) r.enabled = true;
            }
        }

        /// <summary>
        /// 地形材质的 GPU 帧耗时（编辑器内估计）：同一场景同一机位，只换地形着色器，轮流测、取中位数。
        /// flat 是不做任何材质计算的对照；round1/round2 是 GroundPerf 里保存的旧版；current 是现行版。
        /// </summary>
        static void GroundCost(Camera cam, Transform house)
        {
            var terrain = UnityEngine.Object.FindAnyObjectByType<CorridorTerrainStreamer>().Tiles[0].terrain;
            var land = terrain.materialTemplate;
            var current = land.shader;
            var names = new[] { "flat", "round1", "round2", "round3", "current" };
            var shaders = new Shader[names.Length];
            for (int i = 0; i < names.Length - 1; i++)
            {
                shaders[i] = Shader.Find("Hidden/GroundPerf/" + names[i]);
                Require(shaders[i] != null && shaders[i].isSupported, "Missing ground perf shader " + names[i]);
            }
            shaders[names.Length - 1] = current;
            CorridorAtmosphereController.Current?.SetHour(9.5f);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in arms) r.enabled = false;
            var line = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            double beside = 0.0;
            for (double s = 0.0; s < 8000.0; s += 5.0)
                if ((line.SampleAt(s).Position - house.position).sqrMagnitude < (line.SampleAt(beside).Position - house.position).sqrMagnitude) beside = s;
            var seat = line.SampleAt(beside + 260.0);
            Vector3 Ground(Vector3 at, float up) { at.y = WufengCorridorBuilder.SampleTerrainHeight(at) + up; return at; }
            var views = new (string tag, Vector3 from, Vector3 to, float fov)[]
            {
                ("near", Ground(house.TransformPoint(new Vector3(16f, 0f, -14f)), 1.5f), Ground(house.TransformPoint(new Vector3(19f, 0f, -19f)), 0f), 55f),
                ("high", Ground(house.TransformPoint(new Vector3(10f, 0f, 0f)), 40f), Ground(house.TransformPoint(new Vector3(60f, 0f, -110f)), 0f), 58f),
                ("window", seat.Position + seat.Right * 1.6f + Vector3.up * 3f, Ground(seat.Position + seat.Right * 34f + seat.Forward * 22f, 1f), 55f),
            };
            var rt = RenderTexture.GetTemporary(2560, 1440, 24, RenderTextureFormat.ARGB32);
            var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var target = cam.targetTexture;
            var active = RenderTexture.active;
            cam.targetTexture = rt;
            try
            {
                foreach (var view in views)
                {
                    cam.transform.SetPositionAndRotation(view.from, Quaternion.LookRotation(view.to - view.from, Vector3.up));
                    cam.fieldOfView = view.fov;
                    const int rounds = 7, frames = 40, warm = 8;
                    var ms = new double[names.Length][];
                    for (int i = 0; i < names.Length; i++) ms[i] = new double[rounds];
                    for (int r = 0; r < rounds; r++)
                        for (int k = 0; k < names.Length; k++)
                        {
                            int i = r % 2 == 0 ? k : names.Length - 1 - k;
                            land.shader = shaders[i];
                            var watch = new System.Diagnostics.Stopwatch();
                            for (int n = -warm; n < frames; n++)
                            {
                                if (n == 0) watch.Start();
                                cam.Render();
                                RenderTexture.active = rt;
                                probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);      // waits for the GPU
                            }
                            ms[i][r] = watch.Elapsed.TotalMilliseconds / frames;
                        }
                    var flat = (double[])ms[0].Clone();
                    for (int i = 0; i < names.Length; i++)
                    {
                        var over = new double[rounds];
                        for (int r = 0; r < rounds; r++) over[r] = ms[i][r] - flat[r];
                        Array.Sort(over);
                        Array.Sort(ms[i]);
                        Debug.Log($"WUFENG_GROUND_COST view={view.tag} shader={names[i]} frame={ms[i][rounds / 2]:F2} overFlat={over[rounds / 2]:F2} spread={over[1]:F2}..{over[rounds - 2]:F2} gpu={SystemInfo.graphicsDeviceName}");
                    }
                }
            }
            finally
            {
                land.shader = current;
                cam.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(probe);
                ShaderUtil.allowAsyncCompilation = async;
                foreach (var r in arms) r.enabled = true;
            }
        }

        /// <summary>天空与远山固定机位：站房上空两个方向平视。</summary>
        static void SkyShots(Camera cam, Transform house)
        {
            const string dir = "../component_12_sky/";
            Directory.CreateDirectory(Path.Combine(OutputDir, dir));
            var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in arms) r.enabled = false;
            Vector3 eye = house.position + Vector3.up * 45f;
            Shoot(cam, dir + "sky_north", eye, eye + new Vector3(0.05f, 0.10f, 1f), 62f, 2560, 1440);
            Shoot(cam, dir + "sky_south", eye, eye + new Vector3(-0.2f, 0.10f, -1f), 62f, 2560, 1440);
            Shoot(cam, dir + "sky_east", eye, eye + new Vector3(1f, 0.12f, 0.05f), 62f, 2560, 1440);
            // through the day, with the sun behind, beside and ahead of the camera
            var atmos = CorridorAtmosphereController.Current;
            if (atmos != null)
            {
                float was = atmos.Hour;
                foreach (var (hour, tag) in new[] { (12f, "noon"), (15.5f, "afternoon"), (17.75f, "presunset"), (18.35f, "sunset"), (18.75f, "after") })
                {
                    atmos.SetHour(hour);
                    var sun = -RenderSettings.sun.transform.forward;
                    var flat = new Vector3(sun.x, 0f, sun.z).normalized;
                    Debug.Log($"WUFENG_SKY_HOUR {tag} sunAltitude={atmos.SunElevationDeg:F1}");
                    Shoot(cam, dir + $"day_{tag}_front", eye, eye - flat + Vector3.up * 0.14f, 62f, 1280, 720);
                    Shoot(cam, dir + $"day_{tag}_side", eye, eye + new Vector3(flat.z, 0.14f, -flat.x), 62f, 1280, 720);
                    Shoot(cam, dir + $"day_{tag}_back", eye, eye + flat + Vector3.up * 0.14f, 62f, 1280, 720);
                }
                atmos.SetHour(12f);
                for (int k = 0; k < 8; k++)      // a full turn: no seam or repeat may show
                    Shoot(cam, dir + $"turn_{k}", eye, eye + Quaternion.Euler(0f, k * 45f, 0f) * new Vector3(0f, 0.22f, 1f), 62f, 960, 540);
                Shoot(cam, dir + "motion_a", eye, eye + new Vector3(-0.2f, 0.18f, -1f), 62f, 1280, 720);
                Shader.SetGlobalFloat("_WufengCloudClock", 0.5f);
                Shoot(cam, dir + "motion_b", eye, eye + new Vector3(-0.2f, 0.18f, -1f), 62f, 1280, 720);
                Shader.SetGlobalFloat("_WufengCloudClock", 0f);
                // a full turn in small steps, and the same view with less and more cloud (a material setting, not a weather system)
                Directory.CreateDirectory(Path.Combine(OutputDir, dir + "rotate"));
                for (int k = 0; k < 72; k++)
                    Shoot(cam, dir + $"rotate/r_{k:D2}", eye, eye + Quaternion.Euler(0f, k * 5f, 0f) * new Vector3(0f, 0.22f, 1f), 62f, 640, 360);
                var skyMat = RenderSettings.skybox;
                float coverage = skyMat.GetFloat("_CloudCoverage");
                foreach (var (amount, tag) in new[] { (0.20f, "less"), (0.75f, "more") })
                {
                    skyMat.SetFloat("_CloudCoverage", amount);
                    Shoot(cam, dir + $"cover_{tag}", eye, eye + new Vector3(-0.2f, 0.18f, -1f), 62f, 1280, 720);
                }
                skyMat.SetFloat("_CloudCoverage", coverage);
                // the whole day in small steps, to catch any jump in colour or light between one time and the next
                Directory.CreateDirectory(Path.Combine(OutputDir, dir + "cycle"));
                for (int k = 0; k <= 150; k++)
                {
                    float at = 5f + k * 0.1f;
                    atmos.SetHour(at);
                    Debug.Log($"WUFENG_SKY_CYCLE {k} hour={at:F1} sunAltitude={atmos.SunElevationDeg:F2}");
                    Shoot(cam, dir + $"cycle/c_{k:D3}", eye, eye + new Vector3(-0.2f, 0.12f, -1f), 62f, 480, 270);
                }
                atmos.SetHour(was);
                SkyCost(cam, eye);
            }
            foreach (var name in new[] { "Sky/WF_CloudPanorama", "Sky/WF_CloudLayers" })
            {
                var tex = Resources.Load<Texture2D>(name);
                Require(tex != null, "Missing " + name);
                Debug.Log($"WUFENG_CLOUD_TEXTURE {name} {tex.width}x{tex.height} {tex.format} mips={tex.mipmapCount} bytes={UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex)}");
            }
            foreach (var r in arms) r.enabled = true;
        }

        /// <summary>Editor estimate of the sky's own GPU cost: frames with only the sky against frames with a flat fill.</summary>
        static void SkyCost(Camera cam, Vector3 eye)
        {
            var atmos = CorridorAtmosphereController.Current;
            // noon looking at the great cloud, then into a low sun, where the cloud lining takes its extra samples
            atmos.SetHour(12f);
            SkyCostAt(cam, eye, new Vector3(-0.2f, 0.45f, -1f), "noon");
            atmos.SetHour(17.75f);
            var sun = -RenderSettings.sun.transform.forward;
            SkyCostAt(cam, eye, new Vector3(sun.x, 0f, sun.z).normalized + Vector3.up * 0.3f, "backlit");
        }

        static void SkyCostAt(Camera cam, Vector3 eye, Vector3 look, string tag)
        {
            var rt = RenderTexture.GetTemporary(2560, 1440, 24, RenderTextureFormat.ARGB32);
            var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var flags = cam.clearFlags;
            int mask = cam.cullingMask;
            var target = cam.targetTexture;
            var active = RenderTexture.active;
            cam.targetTexture = rt;
            cam.cullingMask = 0;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look, Vector3.up));
            double Run(CameraClearFlags mode)
            {
                cam.clearFlags = mode;
                var watch = new System.Diagnostics.Stopwatch();
                const int frames = 120;
                for (int n = -20; n < frames; n++)
                {
                    if (n == 0) watch.Start();
                    cam.Render();
                    RenderTexture.active = rt;
                    probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);      // waits for the GPU
                }
                return watch.Elapsed.TotalMilliseconds / frames;
            }
            const int rounds = 7;                       // flat and sky taken in turn; the median difference rides out the editor's jitter
            var flat = new double[rounds];
            var sky = new double[rounds];
            var extra = new double[rounds];
            for (int r = 0; r < rounds; r++)
            {
                flat[r] = Run(CameraClearFlags.SolidColor);
                sky[r] = Run(CameraClearFlags.Skybox);
                extra[r] = sky[r] - flat[r];
            }
            Array.Sort(flat); Array.Sort(sky); Array.Sort(extra);
            Debug.Log($"WUFENG_SKY_COST {tag} 2560x1440 flatMedianMs={flat[rounds / 2]:F3} skyMedianMs={sky[rounds / 2]:F3} " +
                      $"skyExtraMs median={extra[rounds / 2]:F3} range={extra[0]:F3}..{extra[rounds - 1]:F3} gpu={SystemInfo.graphicsDeviceName}");
            cam.clearFlags = flags;
            cam.cullingMask = mask;
            cam.targetTexture = target;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(probe);
        }

        static void CaptureAllViews(RailwayCorridorAlignment align)
        {
            Directory.CreateDirectory(OutputDir);   // shots overwrite by name; nothing is deleted
            var cam = Camera.main;
            Require(cam != null, "Missing Main Camera");
            var atmos = CorridorAtmosphereController.Current;
            var gate = UnityEngine.Object.FindAnyObjectByType<LevelCrossingGate>();
            var sig = UnityEngine.Object.FindAnyObjectByType<SemaphoreSignal>();

            atmos?.SetHour(9.5f);
            sig?.ApplyImmediate(true);
            gate?.ApplyImmediate(false);

            float rY = RailwayCorridorAlignment.RailDatum;
            float wufTop = rY + 0.55f;

            // 1. 雾1 雾峰村站正立面晨光（石砌红瓦站房、雨棚、挂钟、雾1站牌、樱花与茶山）
            Shoot(cam, "01_wufeng_station_morning",
                ClampAboveGround(new Vector3(-4.2f, wufTop + 2.3f, RailwayCorridorAlignment.ZOrigin + 24f), 1.5f),
                new Vector3(7.4f, wufTop + 1.8f, RailwayCorridorAlignment.ZOrigin + 0.5f), 54f);

            // 2. 雾峰西侧会让线、老陈砖构地沟机车库、信号机与 K0+185 村道口
            gate?.ApplyImmediate(true);
            Shoot(cam, "02_wufeng_depot_crossing",
                ClampAboveGround(new Vector3(-12.5f, rY + 6.2f, RailwayCorridorAlignment.ZOrigin - 56f), 2.0f),
                new Vector3(0.5f, rY + 1.0f, RailwayCorridorAlignment.ZOrigin - 135f), 54f);

            // 3. 20 cm 五鼠俯贴轨面视角（破碎道砟+花岗岩帽石站台压迫感）
            gate?.ApplyImmediate(false);
            Shoot(cam, "03_wufeng_mouse_scale_20cm",
                new Vector3(0.95f, rY + 0.14f, RailwayCorridorAlignment.ZOrigin + 26f),
                new Vector3(2.4f, wufTop + 0.45f, RailwayCorridorAlignment.ZOrigin + 2f), 58f);

            // 4. K2+100 欠超高急弯（R300、限速45/曲率牌、石砌挡土墙、框格护坡、茶垄与弯道倾斜钢轨）
            var s1870 = align.SampleAt(1870.0);
            var s1960 = align.SampleAt(1960.0);
            Shoot(cam, "04_k2100_deficient_cant_curve",
                ClampAboveGround(s1870.Position + s1870.Right * (-4.5f) + Vector3.up * 3.4f, 2.0f),
                s1960.Position + s1960.Right * 2.5f + Vector3.up * 1.4f, 54f);

            DerailCurve(cam, align);

            // 5. K3+500 渗水冲沟、三块压沟石、鸣笛标与村道口
            var s3460 = align.SampleAt(3460.0);
            var s3505 = align.SampleAt(3505.0);
            Shoot(cam, "05_k3500_gully_crossing",
                ClampAboveGround(s3460.Position + s3460.Right * (-6.5f) + Vector3.up * 4.2f, 2.0f),
                s3505.Position + s3505.Right * 4.0f + Vector3.up * 0.8f, 54f);

            // 6. K5+200 现浇水泥箱涵（过涧流水+桥涵护轨+滑坡挡墙+道班房+轨料架）
            var s5175 = align.SampleAt(5175.0);
            var s5210 = align.SampleAt(5210.0);
            Shoot(cam, "06_k5200_cement_culvert_hut",
                ClampAboveGround(s5210.Position + s5210.Right * 16.5f + s5210.Forward * (-14f) + Vector3.up * 1.5f, 2.0f),
                s5175.Position + s5175.Forward * 24f + Vector3.down * 1.4f, 52f);

            // 7. K6+000 +12‰ 浅坡顶无守进山便道道口与坡度/鸣笛标
            var s5966 = align.SampleAt(5966.0);
            var s6008 = align.SampleAt(6008.0);
            Shoot(cam, "07_k6000_crest_logging_crossing",
                ClampAboveGround(s5966.Position + s5966.Right * (-3.8f) + Vector3.up * 2.6f, 1.8f),
                s6008.Position + Vector3.up * 0.9f, 52f);

            // 8. 雾2 茶山站全貌（两层红灰砖站房、雾2/松桥7km 站牌、茶筐、花岗岩低站台与背后梯田茶园）
            var sCs = align.SampleAt(8000.0);
            Vector3 csFwd = new Vector3(sCs.Forward.x, 0f, sCs.Forward.z).normalized;
            Shoot(cam, "08_chashan_station_two_story",
                ClampAboveGround(sCs.Position + sCs.Right * (-4.5f) + csFwd * (-22f) + Vector3.up * 3.4f, 2.0f),
                sCs.Position + sCs.Right * 7.0f + Vector3.up * 2.2f, 52f);

            // 9. 雾2 茶山站侧院特写（石板院落、木轱辘古石井、井边竹藤椅与两层红砖檐口）
            Shoot(cam, "09_chashan_courtyard_well_chair",
                ClampAboveGround(sCs.Position + sCs.Right * 4.2f + csFwd * 4.4f + Vector3.up * 2.15f, 1.4f),
                sCs.Position + sCs.Right * 9.3f + csFwd * 7.1f + Vector3.up * 1.15f, 52f);

            // 10. 雾1 雾峰村站 18:13 黄昏暖光（暖亮格栅窗、檐下站灯、鹅颈立灯与暮色晚霞）
            atmos?.SetHour(18.22f);
            sig?.ApplyImmediate(false);
            gate?.ApplyImmediate(true);
            Shoot(cam, "10_wufeng_dusk_lamps",
                ClampAboveGround(new Vector3(3.1f, wufTop + 1.80f, RailwayCorridorAlignment.ZOrigin + 28f), 1.2f),
                new Vector3(7.8f, wufTop + 1.75f, RailwayCorridorAlignment.ZOrigin + 1f), 56f);

            // 11. K5+200 溪流特写（上午侧顺光：波纹折射、浅水透底、菲涅尔天光与碎石岩边白沫）
            atmos?.SetHour(10.5f);
            sig?.ApplyImmediate(true);
            gate?.ApplyImmediate(false);
            var sCulClose = align.SampleAt(alignmentCulvertS(align));
            Shoot(cam, "11_k5200_creek_water_closeup",
                ClampAboveGround(sCulClose.Position + sCulClose.Right * (-17.5f) + sCulClose.Forward * (-4.5f) + Vector3.up * (-1.1f), 1.0f),
                sCulClose.Position + sCulClose.Right * (-4.5f) + Vector3.down * 3.1f, 50f);

            // 12. 17:15 金色夕照：低角度偏西阳光斜射雾峰村站与钢轨
            atmos?.SetHour(17.25f);
            Shoot(cam, "12_wufeng_golden_hour_sun",
                ClampAboveGround(new Vector3(-5.5f, wufTop + 2.8f, RailwayCorridorAlignment.ZOrigin + 34f), 1.5f),
                new Vector3(6.5f, wufTop + 1.6f, RailwayCorridorAlignment.ZOrigin - 12f), 54f);

            // 13. NF-5K 驾驶室主视角实拍（风挡外为雾1 雾峰村站站台、雨棚与浙东群山）
            atmos?.SetHour(9.5f);
            var cabBody = GameObject.Find("CabInterior_Blockout")?.transform;
            if (cabBody != null)
            {
                Vector3 cabEye = cabBody.TransformPoint(new Vector3(0.65f, 1.38f, 0.78f));
                Vector3 cabLook = cabBody.TransformPoint(new Vector3(0.60f, 1.22f, -15.0f));
                UnityEngine.Object.FindAnyObjectByType<TrainExteriorAnime>()?.Follow(cabEye);
                Shoot(cam, "13_cab_driver_view_wufeng", cabEye, cabLook, 56f);

                // 右侧机械速度表：给 75 km/h，指针应落在表盘正上方
                var speedo = UnityEngine.Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabSpeedometer>();
                Require(speedo != null, "Speedometer driver was not installed");
                speedo.Show(75f);
                Vector3 dial = speedo.transform.position;
                Shoot(cam, "13b_speedometer_75kmh", Vector3.Lerp(cabEye, dial, 0.55f), dial, 40f);
                speedo.Show(0f);
                reportLines.Add("SPEEDOMETER_OK");
            }

            // 14. 雾峰站调度室可进入 3D 室内实拍（调度台、策略板、五鼠爬桌斜坡、暖窝与跑轮）
            var house = GameObject.Find("Wufeng_Station_Building")?.transform;
            var anchors = UnityEngine.Object.FindObjectsByType<CorridorInteractableAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (house == null || anchors == null || anchors.Length < 10)
                throw new Exception($"Station interior verification failed: house={house != null}, anchors={anchors?.Length ?? 0}");
            reportLines.Add($"STATION_INTERIOR_OK anchors={anchors.Length}");

            atmos?.SetHour(9.5f);
            Vector3 intEye = house.TransformPoint(new Vector3(-1.85f, 1.55f, 0.85f));
            Vector3 intLook = house.TransformPoint(new Vector3(0.10f, 0.85f, 4.65f));
            Shoot(cam, "14_wufeng_station_interior", intEye, intLook, 66f);

            // 固定对照机位（站房局部坐标，-X 临轨、+Z 调度室侧）
            void Fixed(string name, Vector3 eye, Vector3 look, float fov)
                => Shoot(cam, name, house.TransformPoint(eye), house.TransformPoint(look), fov, 2560, 1440);
            Fixed("station_A_dispatch_wide", new Vector3(-1.50f, 1.65f, 0.65f), new Vector3(0.60f, 0.90f, 4.80f), 64f);
            Fixed("station_B_dispatch_reverse", new Vector3(-0.70f, 1.65f, 6.75f), new Vector3(0.80f, 0.90f, 1.00f), 64f);
            Fixed("station_C_desk_closeup", new Vector3(-0.75f, 1.40f, 2.40f), new Vector3(0.70f, 0.85f, 3.30f), 52f);
            Fixed("station_D_mouse_view", new Vector3(-1.60f, 0.34f, 3.00f), new Vector3(0.20f, 0.55f, 4.20f), 62f);
            Fixed("station_E_station_hall", new Vector3(-1.70f, 1.65f, -0.50f), new Vector3(0.70f, 1.00f, -4.60f), 64f);
            Fixed("station_F_exterior_front", new Vector3(-7.60f, 2.10f, 0.00f), new Vector3(-1.80f, 1.90f, 0.00f), 56f);
            Fixed("station_G_exterior_45", new Vector3(-8.50f, 3.20f, -9.80f), new Vector3(-0.60f, 2.10f, 0.00f), 52f);
            Fixed("station_H_roof_eave", new Vector3(-5.80f, 3.60f, -4.50f), new Vector3(-1.50f, 3.55f, 0.50f), 48f);
            Fixed("station_I_platform", new Vector3(-9.10f, 0.70f, 9.50f), new Vector3(-3.50f, 0.60f, 1.00f), 56f);

            // 画风对照：同机位拍“列车同款”与“无画风”，上面 station_* 是游戏实际使用的室外版
            var looks = UnityEngine.Object.FindObjectsByType<WufengAnimeInterior>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            void Compare(string tag, bool styled, WufengAnimeInterior.Style style)
            {
                foreach (var l in looks) l.Restore();
                WufengAnimeInterior.Current = style;
                if (styled) foreach (var l in looks) l.ApplyIfReady();
                Fixed(tag + "_F_front", new Vector3(-7.60f, 2.10f, 0.00f), new Vector3(-1.80f, 1.90f, 0.00f), 56f);
                Fixed(tag + "_G_45", new Vector3(-8.50f, 3.20f, -9.80f), new Vector3(-0.60f, 2.10f, 0.00f), 52f);
                Fixed(tag + "_I_platform", new Vector3(-9.10f, 0.70f, 9.50f), new Vector3(-3.50f, 0.60f, 1.00f), 56f);
            }
            Compare("look_plain", false, WufengAnimeInterior.Style.Outdoor);
            Compare("look_A_train", true, WufengAnimeInterior.Style.TrainEverywhere);
            Compare("look_B_outdoor", true, WufengAnimeInterior.Style.Outdoor);

            // 车外壳画风前后对照（车体局部坐标）
            var train = UnityEngine.Object.FindAnyObjectByType<TrainExteriorAnime>();
            var body = GameObject.Find("CabInterior_Blockout")?.transform;
            if (train != null && body != null)
            {
                void TrainShots(string tag)
                {
                    Shoot(cam, tag + "_nose", body.TransformPoint(new Vector3(-5.2f, 1.9f, -6.0f)), body.TransformPoint(new Vector3(0f, 0.8f, 2.0f)), 50f, 2560, 1440);
                    Shoot(cam, tag + "_nose_other", body.TransformPoint(new Vector3(5.2f, 1.9f, -6.0f)), body.TransformPoint(new Vector3(0f, 0.8f, 2.0f)), 50f, 2560, 1440);
                    Shoot(cam, tag + "_side", body.TransformPoint(new Vector3(-7.5f, 1.4f, 9.0f)), body.TransformPoint(new Vector3(0f, 0.8f, 9.0f)), 56f, 2560, 1440);
                }
                train.Restore();
                TrainShots("train_plain");
                train.Follow(body.TransformPoint(new Vector3(-5.2f, 1.9f, -6.0f)));
                Require(train.Applied, "Train exterior style did not apply from outside");
                TrainShots("train_anime");
                reportLines.Add("TRAIN_EXTERIOR_ANIME_OK materials=" + train.Repainted);
                Require(train.Repainted > 0, "Train exterior style repainted nothing");
            }
            else reportLines.Add("TRAIN_EXTERIOR_ANIME_SKIPPED");

            if (train != null && body != null) TrainPortraits(cam, body, train);

            var scenery = UnityEngine.Object.FindAnyObjectByType<WufengAnimeLandscape>();
            Require(scenery != null && scenery.Applied && scenery.Terrains > 0, "Anime landscape was not applied");
            reportLines.Add($"ANIME_LANDSCAPE_OK terrains={scenery.Terrains} plants={scenery.Plants}");

            // 实体草与风：近景一张，再按风场时间连拍一组做动图
            var turf = UnityEngine.Object.FindAnyObjectByType<WufengGrassField>();
            var house2 = GameObject.Find("Wufeng_Station_Building")?.transform;
            Require(turf != null && house2 != null, "Grass field or station house missing");
            {
                Directory.CreateDirectory(Path.Combine(OutputDir, "../grass_wind_20261204"));
                Vector3 eye = house2.TransformPoint(new Vector3(7.5f, 1.0f, -13f));
                Vector3 look = house2.TransformPoint(new Vector3(6.5f, 0.0f, -5f));
                float ground = WufengCorridorBuilder.SampleTerrainHeight(eye);
                eye.y = ground + 0.85f;
                look.y = WufengCorridorBuilder.SampleTerrainHeight(look) + 0.15f;
                var arms = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
                foreach (var r in arms) r.enabled = false;
                Shoot(cam, "../grass_wind_20261204/grass_near", eye, look, 56f, 2560, 1440);
                for (int i = 0; i < 24; i++)
                {
                    Shader.SetGlobalFloat("_WufengWindShift", i / 12f);
                    Shoot(cam, $"../grass_wind_20261204/frame_{i:D2}", eye, look, 56f, 960, 540);
                }
                Shader.SetGlobalFloat("_WufengWindShift", 0f);
                foreach (var r in arms) r.enabled = true;
            }
            Require(turf.Clumps > 0, "Grass field grew nothing");
            LightSample(cam, house2);
            GroundShots(cam, house2);
            Debug.Log($"WUFENG_GROUND_COUNTS clumps={UnityEngine.Object.FindAnyObjectByType<WufengGrassField>().Clumps} things={UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>().Things} trees={UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>().Trees}");
            if (Environment.GetEnvironmentVariable("WUFENG_REVIEW_GROUND_COST") == "1") { GroundCost(cam, house2); GroundChecks(cam, house2); }
            if (Environment.GetEnvironmentVariable("WUFENG_REVIEW_SKIP_SKY") != "1") SkyShots(cam, house2);
            var litter = UnityEngine.Object.FindAnyObjectByType<WufengGroundScatter>();
            Require(litter != null && litter.Things > 0, "Ground scatter placed nothing");
            reportLines.Add($"GROUND_SCATTER_OK models={litter.Models} things={litter.Things} trees={litter.Trees} replacedRocks={litter.ReplacedRocks} teaBushes={litter.TeaBushes} solidCells={WufengSite.SolidCells} lift={WufengSite.LargestLift:F2} puddles={WufengSite.PuddleCount}");
            reportLines.Add($"GRASS_FIELD_OK cells={turf.Cells} clumps={turf.Clumps} oldTuftBatches={turf.OldTufts} models={turf.Models}");

            reportLines.Add("SHOTS_OK count=23 dir=" + OutputDir);
        }

        /// <summary>整列参考图（给用户做脱轨效果参考）：单独图层、纯色底，外加一张场景内全景。</summary>
        static void TrainPortraits(Camera cam, Transform body, TrainExteriorAnime train)
        {
            const string dir = "../train_reference_20261204/";
            Directory.CreateDirectory(Path.Combine(OutputDir, dir));
            var cars = new[] { "CabInterior_Blockout", "Car2_Intermediate", "Car3_Tail" };
            var parts = new System.Collections.Generic.List<(GameObject go, int layer)>();
            var box = new Bounds();
            bool any = false;
            foreach (var root in body.gameObject.scene.GetRootGameObjects())
            {
                if (Array.IndexOf(cars, root.name) < 0) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r is ParticleSystemRenderer) continue;
                    parts.Add((r.gameObject, r.gameObject.layer));
                    // 灯光锥一类的透明体很长，不参与取景
                    if (r.sharedMaterial == null || r.sharedMaterial.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent) continue;
                    var lb = r.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                        var q = body.InverseTransformPoint(r.transform.TransformPoint(corner));
                        if (Mathf.Abs(q.x) > 4f || q.y < -3f || q.y > 6f) continue;
                        if (!any) { box = new Bounds(q, Vector3.zero); any = true; } else box.Encapsulate(q);
                    }
                }
            }
            Require(any, "No train renderers found for portraits");
            Debug.Log($"TRAIN_PORTRAIT_BOUNDS center={box.center:F2} size={box.size:F2} renderers={parts.Count}");

            train.ApplyNow();
            var extra = cam.GetUniversalAdditionalCameraData();
            int mask = cam.cullingMask;
            var flags = cam.clearFlags;
            var background = cam.backgroundColor;
            float far = cam.farClipPlane;
            bool post = extra.renderPostProcessing, fog = RenderSettings.fog;
            Vector3 mid = body.TransformPoint(box.center);
            Vector3 size = box.size;
            try
            {
                foreach (var (go, _) in parts) go.layer = 31;
                cam.cullingMask = 1 << 31;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.80f, 0.82f, 0.85f, 1f);
                cam.farClipPlane = 600f;
                RenderSettings.fog = false;

                void Flat(string name, Vector3 localDir, float across, float high, int width)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = high * 0.5f;
                    int height = Mathf.RoundToInt(width * high / across);
                    Shoot(cam, dir + name, mid + body.TransformDirection(localDir) * 120f, mid, 30f, width, height);
                    cam.orthographic = false;
                }
                Flat("train_side_A", Vector3.left, size.z * 1.04f, size.y * 1.35f, 7680);
                Flat("train_side_B", Vector3.right, size.z * 1.04f, size.y * 1.35f, 7680);
                Flat("train_front", Vector3.back, size.y * 1.30f, size.y * 1.30f, 2048);

                void Angled(string name, Vector3 localDir)
                    => Shoot(cam, dir + name, mid + body.TransformDirection(localDir.normalized) * (size.z * 1.15f), mid, 26f, 3840, 2160);
                Angled("train_quarter_front", new Vector3(-0.60f, 0.22f, -0.77f));
                Angled("train_quarter_rear", new Vector3(-0.60f, 0.30f, 0.74f));
                Angled("train_quarter_high", new Vector3(-0.72f, 0.58f, -0.38f));
            }
            finally
            {
                foreach (var (go, layer) in parts) go.layer = layer;
                cam.orthographic = false;
                cam.cullingMask = mask;
                cam.clearFlags = flags;
                cam.backgroundColor = background;
                cam.farClipPlane = far;
                extra.renderPostProcessing = post;
                RenderSettings.fog = fog;
            }

            var hands = Array.FindAll(cam.GetComponentsInChildren<Renderer>(false), r => r.enabled);
            foreach (var r in hands) r.enabled = false;
            Shoot(cam, dir + "train_in_scene",
                body.TransformPoint(box.center + new Vector3(-24f, 24f, -box.extents.z - 20f)), mid, 38f, 3840, 2160);
            foreach (var r in hands) r.enabled = true;
            Debug.Log("TRAIN_PORTRAITS_OK");
        }

        static double alignmentCulvertS(RailwayCorridorAlignment a) => a != null ? a.CulvertS : 5200.0;

        static void Shoot(Camera cam, string fileStem, Vector3 pos, Vector3 lookAt, float fov, int width = 1600, int height = 900)
        {
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos, Vector3.up));
            cam.fieldOfView = fov;

            // the game refreshes this every frame (WufengAnimeInterior); a review that changes the hour has to do it too
            var daySun = RenderSettings.sun;
            Shader.SetGlobalFloat("_AnimeStationDay", daySun != null && daySun.isActiveAndEnabled
                ? Mathf.Clamp01(daySun.color.linear.grayscale * daySun.intensity) * Mathf.Clamp01(-daySun.transform.forward.y * 4f)
                : 0.4f);

            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            var prevTarget = cam.targetTexture;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(OutputDir, fileStem + ".png"), tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= PlayUpdate;
            SessionState.SetBool(PendingKey, false);
            if (error == null) Debug.Log("WUFENG_WORLD_REVIEW_OK");
            else Debug.LogError("WUFENG_WORLD_REVIEW_FAILED: " + error);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}

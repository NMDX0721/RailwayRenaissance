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

        static void CaptureAllViews(RailwayCorridorAlignment align)
        {
            if (Directory.Exists(OutputDir))
            {
                foreach (var oldPng in Directory.GetFiles(OutputDir, "*.png"))
                    File.Delete(oldPng);
            }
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
                Shoot(cam, "13_cab_driver_view_wufeng", cabEye, cabLook, 56f);
            }

            // 14. 雾峰站调度室可进入 3D 室内实拍（调度台、策略板、五鼠爬桌斜坡、暖窝与跑轮）
            var house = GameObject.Find("Wufeng_Station_Building")?.transform;
            var anchors = UnityEngine.Object.FindObjectsByType<CorridorInteractableAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (house == null || anchors == null || anchors.Length < 10)
                throw new Exception($"Station interior verification failed: house={house != null}, anchors={anchors?.Length ?? 0}");
            reportLines.Add($"STATION_INTERIOR_OK anchors={anchors.Length}");

            atmos?.SetHour(18.0f);
            Vector3 intEye = house.TransformPoint(new Vector3(-1.85f, 1.55f, 0.85f));
            Vector3 intLook = house.TransformPoint(new Vector3(0.10f, 0.85f, 4.65f));
            Shoot(cam, "14_wufeng_station_interior", intEye, intLook, 66f);

            reportLines.Add("SHOTS_OK count=14 dir=" + OutputDir);
        }

        static double alignmentCulvertS(RailwayCorridorAlignment a) => a != null ? a.CulvertS : 5200.0;

        static void Shoot(Camera cam, string fileStem, Vector3 pos, Vector3 lookAt, float fov)
        {
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos, Vector3.up));
            cam.fieldOfView = fov;

            var rt = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            var prevTarget = cam.targetTexture;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 使用 Blender 5.2.2 LTS 模块化 3D 资产构建：
    /// 1) 雾1 雾峰村站（K0+000：参照重绘站场图、石砌红瓦站房+一体雨棚+时刻表+挂钟+雾1站牌+老陈地沟检修车棚+樱花茶田+村道口）
    /// 2) 雾2 茶山站（K8+000：参照重绘站场图、两层红灰砖站房+石板院古井竹椅+90m花岗岩站台+竹茶筐+雾2站牌+梯田茶园）
    /// </summary>
    public static class WufengStationBuilder
    {
        public static void BuildAll(Transform parent, RailwayCorridorAlignment alignment, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var root = new GameObject("Stations_And_Landmarks");
            root.transform.SetParent(parent, false);

            var wufengSpec = alignment.Stations[0];
            var chashanSpec = alignment.Stations[1];

            BuildWufengStation(root.transform, alignment, wufengSpec, mats, matLookup);
            BuildLevelCrossingAndVillage(root.transform, alignment, mats, matLookup);
            BuildSemaphore(root.transform, alignment, alignment.SignalWufengS, "Semaphore_Wufeng_Out", mats, matLookup);
            BuildSemaphore(root.transform, alignment, alignment.SignalChashanS, "Semaphore_Chashan_In", mats, matLookup);
            BuildChashanStation(root.transform, alignment, chashanSpec, mats, matLookup);
        }

        static Vector3 AtY(Vector3 p, float y) => new Vector3(p.x, y, p.z);

        // ------------------------------------------------------------------ 雾1 雾峰村站 (K0+000, s = -55 .. 55)
        static void BuildWufengStation(Transform parent, RailwayCorridorAlignment alignment, StationPlatformSpec spec, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var stRoot = new GameObject("Station_Wufeng");
            stRoot.transform.SetParent(parent, false);
            stRoot.AddComponent<WufengAnimeInterior>();   // 整个雾峰站区用列车同款新海诚画风（站房内外、站台、陈设）

            var smp = alignment.SampleAt(spec.stopS);
            float railY = smp.Position.y;
            float platTop = railY + spec.platformHeightAboveRail;
            float baseBot = railY - 0.65f;
            float len = (float)(spec.endS - spec.startS); // 110 m
            var midSmp = alignment.SampleAt((spec.startS + spec.endS) * 0.5);
            Quaternion stRot = Quaternion.LookRotation(-new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized, Vector3.up);

            // 1. 站台物理限界 + 碰撞体载体（保证与列车登车梯和审查射线 100% 一致）
            float centerX = spec.lateralSign * (spec.edgeOffsetFromCenterX + spec.platformWidth * 0.5f);
            var platColObj = new GameObject("Wufeng_Platform_Deck");
            platColObj.transform.SetParent(stRoot.transform, false);
            platColObj.transform.SetPositionAndRotation(AtY(midSmp.Position + midSmp.Right * centerX, (baseBot + platTop) * 0.5f), stRot);
            var col = platColObj.AddComponent<BoxCollider>();
            col.size = new Vector3(spec.platformWidth, platTop - baseBot, len);
            platColObj.AddComponent<PlatformClearanceVolume>().spec = spec;
            var phz = platColObj.AddComponent<WorldHazardCollider>();
            phz.kind = WorldHazardKind.PlatformEdge;

            // 11 块 10m Blender 站台段拼出 110 m 无拉伸防滑站台 + 两端斜坡
            for (int i = 0; i < 11; i++)
            {
                double secS = spec.startS + 5.0 + i * 10.0;
                var secSmp = alignment.SampleAt(secS);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Platform_Section_10m", stRoot.transform, $"Wufeng_PlatSec_{i:D2}",
                    AtY(secSmp.Position + secSmp.Right * spec.edgeOffsetFromCenterX, railY), stRot, matLookup, true, false);
            }

            var southRampSmp = alignment.SampleAt(spec.startS);
            WufengCorridorBuilder.SpawnWorldAsset("WF_Platform_Ramp", stRoot.transform, "Wufeng_Ramp_South",
                AtY(southRampSmp.Position + southRampSmp.Right * spec.edgeOffsetFromCenterX, railY), stRot, matLookup, false, true, WorldHazardKind.PlatformEdge);

            var northRampSmp = alignment.SampleAt(spec.endS);
            WufengCorridorBuilder.SpawnWorldAsset("WF_Platform_Ramp", stRoot.transform, "Wufeng_Ramp_North",
                AtY(northRampSmp.Position + northRampSmp.Right * (spec.edgeOffsetFromCenterX + spec.platformWidth), railY), stRot * Quaternion.Euler(0f, 180f, 0f), matLookup, false, true, WorldHazardKind.PlatformEdge);

            // 2. 重绘雾峰石砌红瓦站房（可推门进入 3D 室内：调度室/站务大厅/五鼠设施，分段精准碰撞防穿模）
            Vector3 houseOrigin = AtY(alignment.SampleAt(-2f).Position + smp.Right * 9.85f, platTop);
            var houseGo = WufengCorridorBuilder.SpawnWorldAsset("WF_Station_Wufeng", stRoot.transform, "Wufeng_Station_Building",
                houseOrigin, stRot, matLookup, true, false, WorldHazardKind.SolidStructure);
            AttachClockHands(houseGo, smp.Right, mats);
            SetupWalkableWufengStationInterior(houseGo, mats);

            // 延伸站台候车雨棚与暖灯（北端衔接站房侧）
            for (float s = -27f; s <= -15f; s += 6f)
            {
                Vector3 cBase = AtY(alignment.SampleAt(s).Position + smp.Right * 6.05f, platTop);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Canopy_Bay", stRoot.transform, $"Wufeng_Canopy_{(int)s}", cBase, stRot, matLookup, true, false);
                AttachWarmLight(stRoot.transform, cBase - smp.Right * 2.15f + Vector3.up * 2.55f, 13f, 2.1f);
            }
            AttachWarmLight(stRoot.transform, houseOrigin - smp.Right * 3.00f + Vector3.up * 2.35f, 7f, 1.6f);

            // 3. 站台立灯、双面「雾1 雾峰」不透穿搪瓷站牌与实木长凳
            foreach (float lampS in new[] { -46f, -34f, 16f, 34f, 48f })
            {
                Vector3 lp = AtY(alignment.SampleAt(lampS).Position + smp.Right * 2.85f, platTop);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Prop_StandingLamp", stRoot.transform, $"Wufeng_Lamp_{(int)lampS}", lp, stRot, matLookup, true, false);
                AttachWarmLight(stRoot.transform, lp - smp.Right * 0.48f + Vector3.up * 3.60f, 13f, 2.2f);
            }

            foreach (float signS in new[] { -38f, 26f })
            {
                Vector3 sp = AtY(alignment.SampleAt(signS).Position + smp.Right * 3.35f, platTop);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Station_Sign_Wufeng", stRoot.transform, $"Wufeng_Sign_{(int)signS}",
                    sp, stRot, matLookup, true, true, WorldHazardKind.BreakableSign, 1600f);
            }

            foreach (float benchS in new[] { -31f, -20f, 13f, 35f })
            {
                Vector3 bp = AtY(alignment.SampleAt(benchS).Position + smp.Right * 5.20f, platTop);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Prop_Bench", stRoot.transform, $"Wufeng_Bench_{(int)benchS}", bp, stRot, matLookup, true, false);
            }

            // 4. 西侧让车线上方：老陈红砖钢桁检修车棚（含中心地沟，下沉 0.24 m 使地面齐平轨顶）
            var sidingMid = alignment.SampleAt(23.0);
            Vector3 shedPos = AtY(sidingMid.Position + sidingMid.Right * (-5.2f), railY - 0.24f);
            var shedGo = WufengCorridorBuilder.SpawnWorldAsset("WF_Laochen_Depot_Shed", stRoot.transform, "Laochen_Depot_Shed",
                shedPos, stRot, matLookup, true, true, WorldHazardKind.SolidStructure);
            AddInteractAnchor(shedGo.transform, "depot_shed", "老陈地沟检修棚 · 车库人员", "按 E 查看乘务班组与列车车况",
                Vector3.zero, CorridorAnchorKind.DepotShed, 4.2f, mouseFriendly: true);

            // 5. 雾峰站后樱花树群（优先使用 Meshy 多级 LOD 樱花树，近景 320k 零糊花瓣、远景自动切 LOD1/LOD2）
            var sakuraLods = WufengCorridorBuilder.LoadMeshyLodMeshes("WF_Meshy_Sakura_Tree");
            float[] sakuraThresholds = sakuraLods.Length == 3 ? new[] { 0.18f, 0.06f, 0.01f } : new[] { 0.06f, 0.01f };
            var rnd = new System.Random(20261128);
            for (int i = 0; i < 11; i++)
            {
                float s = -46f + i * 9.2f;
                if (s > -14f && s < 10f) continue;
                float lat = 9.4f + (float)rnd.NextDouble() * 3.6f;
                Vector3 tp = alignment.SampleAt(s).Position + smp.Right * lat;
                tp.y = WufengCorridorBuilder.SampleTerrainHeight(tp) - 0.1f;
                float sc = 0.88f + (float)rnd.NextDouble() * 0.42f;
                Quaternion rot = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                if (sakuraLods.Length > 0 && mats.meshySakura != null)
                {
                    var skGo = WufengCorridorBuilder.SpawnMeshyLodInstance(stRoot.transform, $"Sakura_{i:D2}",
                        tp, rot, Vector3.one * sc, sakuraLods, sakuraThresholds, mats.meshySakura, castShadowLod0: true);
                    if (i == 0 && skGo != null)
                        AddInteractAnchor(skGo.transform, "sakura_00", "雾峰站樱花树", "按 E 轻摇树梢", Vector3.up * 0.4f, CorridorAnchorKind.SakuraTree, 2.6f, true);
                }
                else
                {
                    var tree = WufengCorridorBuilder.SpawnWorldAsset("WF_Tree_Sakura", stRoot.transform, $"Sakura_{i:D2}",
                        tp, rot, matLookup, true, false);
                    tree.transform.localScale = Vector3.one * sc;
                }
            }
        }

        // ------------------------------------------------------------------ 雾2 茶山站 (K8+000, s = 7955 .. 8045)
        static void BuildChashanStation(Transform parent, RailwayCorridorAlignment alignment, StationPlatformSpec spec, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var csRoot = new GameObject("Station_Chashan");
            csRoot.transform.SetParent(parent, false);

            var smp = alignment.SampleAt(spec.stopS);
            float railY = smp.Position.y;
            float platTop = railY + spec.platformHeightAboveRail;
            float baseBot = railY - 0.65f;
            float len = (float)(spec.endS - spec.startS); // 90 m
            Vector3 flatFwd = new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized;
            Quaternion csRot = Quaternion.LookRotation(-flatFwd, Vector3.up);

            float centerX = spec.lateralSign * (spec.edgeOffsetFromCenterX + spec.platformWidth * 0.5f);
            var deckColObj = new GameObject("Chashan_Platform_Deck");
            deckColObj.transform.SetParent(csRoot.transform, false);
            deckColObj.transform.SetPositionAndRotation(AtY(smp.Position + smp.Right * centerX, (baseBot + platTop) * 0.5f), csRot);
            var col = deckColObj.AddComponent<BoxCollider>();
            col.size = new Vector3(spec.platformWidth, platTop - baseBot, len);
            deckColObj.AddComponent<PlatformClearanceVolume>().spec = spec;
            var chz = deckColObj.AddComponent<WorldHazardCollider>();
            chz.kind = WorldHazardKind.PlatformEdge;

            // 9 段 10m 站台段拼出 90 m（y 略降 0.05m 贴合 0.50m 低站台高程）
            for (int i = 0; i < 9; i++)
            {
                double secS = spec.startS + 5.0 + i * 10.0;
                var secSmp = alignment.SampleAt(secS);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Platform_Section_10m", csRoot.transform, $"Chashan_PlatSec_{i:D2}",
                    AtY(secSmp.Position + secSmp.Right * spec.edgeOffsetFromCenterX, railY - 0.05f), csRot, matLookup, true, false);
            }

            // 两层红灰砖站房 + 石板院落古石井与竹藤椅
            Vector3 bldgPos = AtY(smp.Position + smp.Right * 9.55f, platTop);
            WufengCorridorBuilder.SpawnWorldAsset("WF_Station_Chashan", csRoot.transform, "Chashan_Station_Building",
                bldgPos, csRot, matLookup, true, true, WorldHazardKind.SolidStructure);
            AttachWarmLight(csRoot.transform, bldgPos - smp.Right * 3.65f + Vector3.up * 2.45f, 13f, 2.0f);

            // 茶青装卸托盘与竹筐 + 「雾2 茶山 (松桥 7km)」搪瓷站牌 + 站台灯
            WufengCorridorBuilder.SpawnWorldAsset("WF_Prop_TeaBaskets", csRoot.transform, "Chashan_Tea_Baskets",
                AtY(smp.Position + smp.Right * 4.5f + flatFwd * 10f, platTop), csRot, matLookup, true, false);
            WufengCorridorBuilder.SpawnWorldAsset("WF_Station_Sign_Chashan", csRoot.transform, "Chashan_Station_Sign",
                AtY(smp.Position + smp.Right * 3.25f - flatFwd * 9.5f, platTop), csRot, matLookup, true, true, WorldHazardKind.BreakableSign, 1600f);

            foreach (float ds in new[] { -28f, 22f })
            {
                Vector3 lp = AtY(smp.Position + smp.Right * 2.85f + flatFwd * ds, platTop);
                WufengCorridorBuilder.SpawnWorldAsset("WF_Prop_StandingLamp", csRoot.transform, $"Chashan_Lamp_{(int)ds}", lp, csRot, matLookup, true, false);
                AttachWarmLight(csRoot.transform, lp - smp.Right * 0.48f + Vector3.up * 3.60f, 13f, 2.1f);
            }
        }

        // ------------------------------------------------------------------ 雾峰村道平交道口 (K0+185) & 马头墙村宅
        static void BuildLevelCrossingAndVillage(Transform parent, RailwayCorridorAlignment alignment, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var crossRoot = new GameObject("Wufeng_Level_Crossing");
            crossRoot.transform.SetParent(parent, false);

            var smp = alignment.SampleAt(alignment.CrossingWufengS);
            float roadY = smp.Position.y - 0.03f;

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Crossing_Road_Slab";
            slab.transform.SetParent(crossRoot.transform, false);
            slab.transform.position = new Vector3(smp.Position.x, roadY - 0.11f, smp.Position.z);
            slab.transform.localScale = new Vector3(52f, 0.24f, 5.4f);
            slab.GetComponent<Renderer>().sharedMaterial = mats.asphaltVillage;

            var gateCtrl = crossRoot.AddComponent<LevelCrossingGate>();
            var pivots = new Transform[2];
            var lights = new List<Light>();

            for (int side = -1; side <= 1; side += 2)
            {
                int idx = side < 0 ? 0 : 1;
                Vector3 postBase = new Vector3(smp.Position.x + side * 3.2f, roadY, smp.Position.z + (side < 0 ? 3.1f : -3.1f));
                var gateInst = WufengCorridorBuilder.SpawnWorldAsset("WF_Crossing_Gate_Kit", crossRoot.transform, $"Crossing_Gate_{idx}",
                    postBase, Quaternion.Euler(0f, side < 0 ? 0f : 180f, 0f), matLookup, true, true, WorldHazardKind.BreakableGate, 1200f);

                var armChild = gateInst.transform.Find("Crossing_Arm");
                var pivotWrapper = new GameObject($"Gate_Bar_Pivot_{idx}").transform;
                pivotWrapper.SetParent(crossRoot.transform, false);
                pivotWrapper.position = armChild != null ? armChild.position : (postBase + Vector3.up * 1.05f);
                pivotWrapper.rotation = Quaternion.identity;
                if (armChild != null)
                {
                    armChild.SetParent(pivotWrapper, false);
                    armChild.localPosition = Vector3.zero;
                    armChild.localRotation = Quaternion.Euler(0f, side < 0 ? 0f : 180f, 0f);
                }
                pivots[idx] = pivotWrapper;

                for (int b = 0; b < 2; b++)
                {
                    Vector3 bp = postBase + Vector3.up * 2.90f + Vector3.right * ((b - 0.5f) * 0.44f);
                    var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    lens.name = $"Cross_Lamp_{idx}_{b}";
                    lens.transform.SetParent(crossRoot.transform, false);
                    lens.transform.position = bp;
                    lens.transform.localScale = Vector3.one * 0.16f;
                    lens.GetComponent<Renderer>().sharedMaterial = b == 0 ? mats.redSignal : mats.amberSignal;
                    UnityEngine.Object.DestroyImmediate(lens.GetComponent<Collider>());

                    var l = new GameObject($"Cross_Flash_{idx}_{b}").AddComponent<Light>();
                    l.transform.SetParent(crossRoot.transform, false);
                    l.transform.position = bp;
                    l.type = LightType.Point; l.range = 6f; l.intensity = 1.6f;
                    l.color = b == 0 ? Color.red : new Color(1f, 0.65f, 0.15f);
                    l.shadows = LightShadows.None;
                    lights.Add(l);
                }
            }
            gateCtrl.Bind(pivots[0], pivots[1], lights.ToArray(), closed: false);

            foreach (var (ox, oz, yaw, sc) in new[] { (13.0f, 7.0f, 0f, 1.0f), (15.0f, -7.2f, 12f, 0.92f), (-13.5f, 7.5f, 180f, 0.96f) })
            {
                Vector3 cp = new Vector3(smp.Position.x + ox, 0f, smp.Position.z + oz);
                cp.y = WufengCorridorBuilder.SampleTerrainHeight(cp) - 0.15f;
                var cot = WufengCorridorBuilder.SpawnWorldAsset("WF_Village_Cottage", crossRoot.transform, $"Village_Cottage_{(int)ox}",
                    cp, Quaternion.Euler(0f, yaw, 0f), matLookup, true, true, WorldHazardKind.SolidStructure);
                cot.transform.localScale = Vector3.one * sc;
            }
        }

        // ------------------------------------------------------------------ 臂板信号机
        static void BuildSemaphore(Transform parent, RailwayCorridorAlignment alignment, double s, string name, WufengWorldMaterials.Bundle mats, Dictionary<string, Material> matLookup)
        {
            var smp = alignment.SampleAt(s);
            Vector3 flatFwd = new Vector3(smp.Forward.x, 0f, smp.Forward.z).normalized;
            Vector3 basePos = smp.Position + smp.Right * 2.45f;
            basePos.y = smp.Position.y - 0.45f;
            Quaternion rot = Quaternion.LookRotation(-flatFwd, Vector3.up);

            var sigGo = WufengCorridorBuilder.SpawnWorldAsset("WF_Semaphore_Kit", parent, name, basePos, rot, matLookup, true, true, WorldHazardKind.BreakableSign, 2000f);
            var armPivot = sigGo.transform.Find("Semaphore_Arm");

            var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lens.name = "Signal_Lens";
            lens.transform.SetParent(sigGo.transform, false);
            lens.transform.localPosition = new Vector3(0f, 4.30f, 0.25f);
            lens.transform.localScale = Vector3.one * 0.20f;
            var lensR = lens.GetComponent<Renderer>();
            lensR.sharedMaterial = mats.redSignal;
            UnityEngine.Object.DestroyImmediate(lens.GetComponent<Collider>());

            var l = new GameObject("Signal_Light").AddComponent<Light>();
            l.transform.SetParent(sigGo.transform, false);
            l.transform.localPosition = new Vector3(0f, 4.30f, 0.36f);
            l.type = LightType.Point; l.range = 7f; l.intensity = 1.5f; l.shadows = LightShadows.None;

            sigGo.AddComponent<SemaphoreSignal>().Bind(armPivot, lensR, l, mats.redSignal, mats.greenSignal, proceed: false);
        }

        // ------------------------------------------------------------------ 站钟与暖光辅助
        static void AttachClockHands(GameObject houseGo, Vector3 rightDir, WufengWorldMaterials.Bundle mats)
        {
            var center = houseGo.transform.Find("Clock_Center");
            if (center == null) return;

            var clockRoot = new GameObject("Wufeng_Station_Clock");
            clockRoot.transform.localScale = Vector3.one * 0.5f;   // the porch gable clock is half the old wall clock
            clockRoot.transform.SetParent(houseGo.transform, false);
            clockRoot.transform.position = center.position;
            clockRoot.transform.rotation = Quaternion.LookRotation(rightDir, Vector3.up);

            var hourPivot = new GameObject("HourHand").transform;
            hourPivot.SetParent(clockRoot.transform, false);
            hourPivot.localPosition = new Vector3(0f, 0f, -0.02f);
            var hBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hBar.transform.SetParent(hourPivot, false);
            hBar.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            hBar.transform.localScale = new Vector3(0.036f, 0.19f, 0.014f);
            hBar.GetComponent<Renderer>().sharedMaterial = mats.steelDark;
            UnityEngine.Object.DestroyImmediate(hBar.GetComponent<Collider>());

            var minPivot = new GameObject("MinuteHand").transform;
            minPivot.SetParent(clockRoot.transform, false);
            minPivot.localPosition = new Vector3(0f, 0f, -0.035f);
            var mBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mBar.transform.SetParent(minPivot, false);
            mBar.transform.localPosition = new Vector3(0f, 0.13f, 0f);
            mBar.transform.localScale = new Vector3(0.024f, 0.27f, 0.014f);
            mBar.GetComponent<Renderer>().sharedMaterial = mats.steelDark;
            UnityEngine.Object.DestroyImmediate(mBar.GetComponent<Collider>());

            clockRoot.AddComponent<StationClock>().Bind(hourPivot, minPivot);
        }

        static void AttachWarmLight(Transform parent, Vector3 pos, float range, float intensity)
        {
            var l = new GameObject("Warm_PointLight").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = new Color(1.0f, 0.80f, 0.52f);
            l.shadows = LightShadows.None;
        }

        static void SetupWalkableWufengStationInterior(GameObject houseGo, WufengWorldMaterials.Bundle mats)
        {
            if (houseGo == null) return;
            if (houseGo.GetComponent<WufengAnimeInterior>() == null)
                houseGo.AddComponent<WufengAnimeInterior>();
            var colRoot = new GameObject("Station_Colliders").transform;
            colRoot.SetParent(houseGo.transform, false);

            // 分段盒体碰撞：严格保留 1.84 m 正门通道与 0.36 m 五鼠洞口畅通
            AddBoxCol(colRoot, "Floor_Slab", new Vector3(0f, 0.08f, 0f), new Vector3(5.68f, 0.16f, 14.88f), false);
            AddBoxCol(colRoot, "Roof_Cap", new Vector3(0f, 4.10f, 0f), new Vector3(5.8f, 1.50f, 15.2f), true);
            AddBoxCol(colRoot, "Wall_South", new Vector3(0f, 1.76f, -7.17f), new Vector3(5.4f, 3.20f, 0.26f), true);
            AddBoxCol(colRoot, "Wall_North", new Vector3(0f, 1.76f, 7.17f), new Vector3(5.4f, 3.20f, 0.26f), true);
            AddBoxCol(colRoot, "Wall_East", new Vector3(2.57f, 1.76f, 0f), new Vector3(0.26f, 3.20f, 14.08f), true);

            // 西墙（临轨侧 x = -2.57）避开大门 z=-0.92..+0.92 与五鼠洞 z=+1.27..+1.63
            AddBoxCol(colRoot, "Wall_West_South", new Vector3(-2.57f, 1.76f, -3.98f), new Vector3(0.26f, 3.20f, 6.12f), true);
            AddBoxCol(colRoot, "Wall_West_Lintel", new Vector3(-2.57f, 2.86f, 0f), new Vector3(0.26f, 0.99f, 1.84f), true);
            AddBoxCol(colRoot, "Wall_West_Pillar", new Vector3(-2.57f, 1.76f, 1.095f), new Vector3(0.26f, 3.20f, 0.35f), true);
            AddBoxCol(colRoot, "Wall_West_MouseLintel", new Vector3(-2.57f, 1.935f, 1.45f), new Vector3(0.26f, 2.83f, 0.36f), true);
            AddBoxCol(colRoot, "Wall_West_North", new Vector3(-2.57f, 1.76f, 4.335f), new Vector3(0.26f, 3.20f, 5.41f), true);

            // 室内隔断墙 z=0.0（留出中间 1.60 m 拱门）
            AddBoxCol(colRoot, "Partition_West", new Vector3(-1.62f, 1.76f, 0f), new Vector3(1.64f, 3.20f, 0.16f), false);
            AddBoxCol(colRoot, "Partition_East", new Vector3(1.62f, 1.76f, 0f), new Vector3(1.64f, 3.20f, 0.16f), false);
            AddBoxCol(colRoot, "Partition_Lintel", new Vector3(0f, 2.80f, 0f), new Vector3(1.60f, 1.10f, 0.16f), false);

            // 入口门廊两根木柱，北端墙边的木箱与木桶
            foreach (float pz in new[] { -1.17f, 1.17f })
                AddBoxCol(colRoot, $"PorchPost_{pz:F2}", new Vector3(-3.80f, 1.34f, pz), new Vector3(0.20f, 2.68f, 0.16f), true);
            AddBoxCol(colRoot, "Prop_Crates", new Vector3(-3.01f, 0.45f, 6.30f), new Vector3(0.52f, 0.90f, 1.06f), false);
            AddBoxCol(colRoot, "Prop_Barrel", new Vector3(-3.00f, 0.34f, 5.42f), new Vector3(0.48f, 0.68f, 0.48f), false);

            // 室内经营家具碰撞 + 五鼠爬桌斜坡
            AddBoxCol(colRoot, "Prop_DispatchDesk", new Vector3(0.60f, 0.49f, 3.20f), new Vector3(1.22f, 0.66f, 2.08f), false);
            AddBoxCol(colRoot, "Prop_RadioTable", new Vector3(1.70f, 0.52f, 1.40f), new Vector3(0.72f, 0.72f, 0.85f), false);
            AddBoxCol(colRoot, "Prop_DutySofa", new Vector3(1.45f, 0.38f, 5.75f), new Vector3(0.90f, 0.44f, 1.90f), false);
            AddBoxCol(colRoot, "Prop_TicketCounter", new Vector3(0.75f, 0.64f, -4.20f), new Vector3(0.95f, 0.96f, 2.30f), false);
            AddBoxCol(colRoot, "Prop_HallBench", new Vector3(-1.45f, 0.38f, -5.40f), new Vector3(0.62f, 0.44f, 2.10f), false);

            var extRamp = AddBoxCol(colRoot, "Mouse_ExtRamp", new Vector3(-3.16f, 0.08f, 1.45f), new Vector3(0.95f, 0.06f, 0.36f), false);
            extRamp.transform.localRotation = Quaternion.Euler(0f, 0f, 9.2f);
            var deskRamp = AddBoxCol(colRoot, "Mouse_DeskRamp", new Vector3(-0.38f, 0.49f, 3.88f), new Vector3(0.98f, 0.05f, 0.28f), false);
            deskRamp.transform.localRotation = Quaternion.Euler(0f, 0f, 36.6f);

            // 室内暖光灯（调度室 + 站务大厅）
            var l1 = new GameObject("Interior_Lamp_Dispatch").AddComponent<Light>();
            l1.transform.SetParent(houseGo.transform, false);
            l1.transform.localPosition = new Vector3(0f, 2.55f, 3.20f);
            l1.type = LightType.Point; l1.range = 8.5f; l1.intensity = 1.6f; l1.color = new Color(1.0f, 0.84f, 0.58f); l1.shadows = LightShadows.None;

            var l2 = new GameObject("Interior_Lamp_Hall").AddComponent<Light>();
            l2.transform.SetParent(houseGo.transform, false);
            l2.transform.localPosition = new Vector3(0f, 2.55f, -3.40f);
            l2.type = LightType.Point; l2.range = 8.5f; l2.intensity = 1.6f; l2.color = new Color(1.0f, 0.84f, 0.58f); l2.shadows = LightShadows.None;

            // 五鼠可旋转镂空木制跑轮子物体
            var wheelPivot = new GameObject("MouseWheel_Rotor").transform;
            wheelPivot.SetParent(houseGo.transform, false);
            wheelPivot.localPosition = new Vector3(-1.85f, 0.54f, 4.55f);
            float wheelR = 0.20f;
            for (int seg = 0; seg < 10; seg++)
            {
                float a = seg * (360f / 10f) * Mathf.Deg2Rad;
                var slat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slat.name = $"Wheel_Slat_{seg}";
                slat.transform.SetParent(wheelPivot, false);
                slat.transform.localPosition = new Vector3(Mathf.Cos(a) * wheelR, Mathf.Sin(a) * wheelR, 0f);
                slat.transform.localRotation = Quaternion.Euler(0f, 0f, seg * 36f);
                slat.transform.localScale = new Vector3(0.02f, 0.125f, 0.11f);
                slat.GetComponent<Renderer>().sharedMaterial = mats.timberWarm;
                UnityEngine.Object.DestroyImmediate(slat.GetComponent<Collider>());
            }
            for (int sp = 0; sp < 4; sp++)
            {
                var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spoke.name = $"Wheel_Spoke_{sp}";
                spoke.transform.SetParent(wheelPivot, false);
                spoke.transform.localPosition = new Vector3(0f, 0f, -0.045f);
                spoke.transform.localRotation = Quaternion.Euler(0f, 0f, sp * 45f);
                spoke.transform.localScale = new Vector3(0.014f, wheelR * 1.92f, 0.014f);
                spoke.GetComponent<Renderer>().sharedMaterial = mats.steelDark;
                UnityEngine.Object.DestroyImmediate(spoke.GetComponent<Collider>());
            }
            var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "Wheel_AxleHub";
            hub.transform.SetParent(wheelPivot, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hub.transform.localScale = new Vector3(0.055f, 0.07f, 0.055f);
            hub.GetComponent<Renderer>().sharedMaterial = mats.steelDark;
            UnityEngine.Object.DestroyImmediate(hub.GetComponent<Collider>());

            // 绑定全部 2D 模拟经营与五鼠交互锚点
            AddInteractAnchor(houseGo.transform, "dispatch_desk", "行车调度台 · 发车方案", "按 E 打开调度台调整每日趟数与收支",
                new Vector3(0.45f, 0.50f, 3.20f), CorridorAnchorKind.DispatchDesk, 2.4f, true);
            AddInteractAnchor(houseGo.transform, "strategy_board", "经营策略板 · 四维策略", "按 E 调整人员/检修/站务/对外策略",
                new Vector3(2.15f, 0.90f, 4.60f), CorridorAnchorKind.StrategyBoard, 2.3f, true);
            AddInteractAnchor(houseGo.transform, "shortwave_radio", "短波电台 · 沙能动态", "按 E 监听电台通报与沙能竞争动向",
                new Vector3(1.50f, 0.60f, 1.40f), CorridorAnchorKind.ShortwaveRadio, 2.2f, true);
            AddInteractAnchor(houseGo.transform, "duty_sofa", "值班沙发 · 小憩与日结", "按 E 歇脚恢复活力或结束今日结算",
                new Vector3(1.20f, 0.45f, 5.75f), CorridorAnchorKind.RestSofa, 2.4f, true);
            AddInteractAnchor(houseGo.transform, "order_board", "委托公告板 · 在办订单", "按 E 查看并核销沿线货运/故事委托",
                new Vector3(2.15f, 0.90f, -2.20f), CorridorAnchorKind.OrderBoard, 2.4f, true);
            AddInteractAnchor(houseGo.transform, "ticket_counter", "售票与账房窗口", "按 E 查看站场账房、监管与线路评级",
                new Vector3(0.45f, 0.55f, -4.20f), CorridorAnchorKind.TicketCounter, 2.5f, true);
            AddInteractAnchor(houseGo.transform, "mouse_nest", "五鼠暖窝 · 干草与奶酪", "按 E 钻进小窝休息（活力 +45% · 饱食 +30%）",
                new Vector3(-1.85f, 0.25f, 5.85f), CorridorAnchorKind.MouseNest, 1.9f, true);
            AddInteractAnchor(houseGo.transform, "mouse_wheel", "五鼠跑轮 · 健身发电", "按 E 踩动跑轮加速旋转（活力 +15%）",
                new Vector3(-1.85f, 0.35f, 4.55f), CorridorAnchorKind.MouseWheel, 1.9f, true, wheelPivot);
        }

        static GameObject AddBoxCol(Transform parent, string name, Vector3 localCenter, Vector3 size, bool hazard)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            if (hazard)
                go.AddComponent<WorldHazardCollider>().kind = WorldHazardKind.SolidStructure;
            return go;
        }

        static void AddInteractAnchor(Transform parent, string id, string title, string subtitle, Vector3 localPos,
            CorridorAnchorKind kind, float radius, bool mouseFriendly, Transform spinTarget = null)
        {
            var go = new GameObject($"Anchor_{id}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var a = go.AddComponent<CorridorInteractableAnchor>();
            a.anchorId = id;
            a.title = title;
            a.subtitle = subtitle;
            a.kind = kind;
            a.interactRadius = radius;
            a.mouseFriendly = mouseFriendly;
            a.spinTarget = spinTarget;
        }
    }
}

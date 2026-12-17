# AGY-STATION-REMODEL · 雾峰调度站与站房重做

> **执行方**：Google Antigravity（反重力）
> **验收方**：用户本人，逐阶段看图
> **日期**：2026-12-03
> **起因**：用户原话「3D场景建筑 调度站我不满意建模」
> **做法**：照 NF-5K 列车那套做——按实物尺寸分部件、脚本生成、可重复构建、分轮出图、没验证的照实写。

---

## 0. 开工前必读

| 内容 | 文件 |
|---|---|
| 站房生成脚本（改这里） | `tools/world_assets/build_wufeng_world_kit.py` 的 `build_wufeng_station`、`build_chashan_station` |
| 摆放、碰撞、交互锚点 | `Assets/Editor/World/WufengStationBuilder.cs` |
| 材质与贴图生成 | `Assets/Editor/World/WufengWorldMaterials.cs` |
| 批处理验收与出图 | `Assets/Editor/World/WufengWorldReview.cs` |
| 室内动漫画风 | `Assets/Scripts/World/WufengAnimeInterior.cs` |
| 现状说明 | `docs/for-ai/WUFENG_3D_CORRIDOR.md` |
| 列车做法参考 | `docs/for-ai/NF5K_ANIME_DETAIL_PASS.md`、`NF5K_PASSENGER_INTERIOR.md`、`NF5K_HEADCAR_LAYOUT.md`；`Assets/Editor/NF5KPassengerInterior.cs`（`RoundedBox`、`Rod`）、`NF5KExtinguisherModel.cs`（`Lathe`）、`NF5KFrontMechanical.cs`（`Tube`、`Extrude`） |

**参考图（内容、布局、配色以它们为准）**，都在 `Assets/Resources/Art/Explore/Concept/`：

- `dispatch_room_hd_art_direction_v2.png` —— 调度室，**主参考**
- `dispatch_room_reference_v1.png` —— 调度室补充
- `wufeng_station_nf5k_hd_art_board_v3.png` —— 站房外观，**主参考**
- `wufeng_buildings_hd_art_board_v1.png`、`wufeng_hd_material_study_v1.png`、`station_layout_wufeng_nf5k_concept_v2.png`

参考图是像素画。**只取内容和配色，不要在 3D 里做像素贴图**；渲染保持现在的 3D 动漫（新海诚式）画风。道具细节还可参考 `Assets/Resources/Art/Explore/Props/`、`PropsHD/`。

---

## 1. 现状问题（对照 `tools/world_review/wufeng_v1/`）

**调度室（`14_wufeng_station_interior.png`）**

1. 家具全是方盒子：桌子是三个盒子，电话是灰盒子，台灯是绿盒子，杯子是白方块。
2. 地板、护墙板、家具共用同一张 256² 木纹，拉伸成波浪纹，分不出哪是哪。
3. 墙面是几条平色带，没有木构架、没有层次。
4. 窗户是贴在墙上的实心块，画面里发黑，看不到窗外。
5. 策略板是几块纯色方片；沙发像棋盘格；鼠轮和爬梯很糙。
6. 光只有橙和紫两种大色块，对比生硬；房间很空。

**站房外观（`01_wufeng_station_morning.png`、`12_wufeng_golden_hour_sun.png`）**

7. 看上去是一座敞开的黑棚子加一堵素砖墙，读不出「车站」。
8. 屋顶是两块平板，没有瓦垄、檐口厚度、封檐板的层次。
9. 窗是贴片，墙上没有真正的洞口和进深。

**茶山站（`08_chashan_station_two_story.png`）**

10. 素砖方盒加灰色人字顶，窗子很小。

**根子上的原因**：整座站房是一个网格、一个函数里的几百个 `add_box`，没有倒角、没有车削件、没有部件划分。

---

## 2. 做法（沿用列车的方法，必须照做）

1. **按真实尺寸分部件。** 一件东西拆成它实际的组成部分。例：转盘电话 = 底座、拨号盘（带指孔）、叉簧、听筒、卷线。不允许用一个盒子代表一件物品。
2. **用对的几何体。**
   - 有倒角的盒：木框、金属件倒角 2–4 mm，软垫明显圆润。现在的 `add_box` 没有倒角，先给生成脚本加 `add_rounded_box`（`bmesh.ops.bevel`）。
   - 车削件（lathe）：灯罩、灯座、水壶、杯子、墨水瓶、印章、炉身、桌腿。
   - 挤出轮廓（extrude）：线脚、桌面边、沙发扶手、牛腿、封檐板。
   - 沿路径的管（tube）：烟囱管、电话线、扶手、灯臂、衣帽架挂钩。
3. **部件有名字、能单独改。** 导出结构为 `WF_Station_Wufeng_Root` 下分 `Exterior`、`Interior`，室内再按家具分组（`Desk`、`Stove`、`Sofa`……）。重复件（椅腿、瓦、窗框、抽屉拉手）共享网格。
4. **每种材料自己的贴图。** 至少分开：地板木、家具深木、护墙板、墙面灰泥、地毯、沙发皮或绒、纸张（地图、时刻表、账本）、铸铁、黄铜、玻璃。贴图由脚本确定性生成（不用随机时间种子，重跑结果一致），主要面 1024²；**木纹顺着构件长度方向**，UV 要按部件展开，不能只按世界轴投影。只用低幅度的明度和粗糙度变化，不堆脏污和噪点。
5. **接缝处理干净。** 不许浮空薄片、不许穿插、不许共面闪烁；门窗洞口要有框、压条和回口进深。
6. **优化不做减法。** 不靠减细节换帧率；靠按材质合并同组网格、共享网格、远处 LOD、小件不投阴影。给个量级：室内三角面约 15 万以内、外观约 12 万以内、材质约 40 个以内；超了先合批，别先删细节。
7. **画风。** 室内用列车同款 `AnimeInterior`（经 `WufengAnimeInterior`，**运行时材质副本**，磁盘上的材质不改）。建议只套在 `Interior` 子节点上，外观保持原有光照（现在整座房子都套了）。注意它按材质名决定是否抹平贴图：名字含 `Timber/Wood/Plaster/Terracotta/Brick/Cloth/Floor/Seat` 的会被柔化，**地图、时刻表、标牌这类要看清字的材质名里不要带这些词**。
8. **新材质要登记两处**：`build_wufeng_world_kit.py` 的 `MAT_DEFS` 和 `WufengWorldMaterials.BuildMaterialLookup`。

---

## 3. 分阶段

每个阶段做完 → 出图 → **停下等用户看** → 通过再做下一阶段。不要一口气全做。

### 阶段 0：基线图（改任何东西之前）

- `WufengWorldReview.CaptureAllViews` 会用 `File.Delete` 清掉 `wufeng_v1/*.png`。**先把现有图复制到 `tools/world_review/station_baseline_20261203/`。**
- 给出图脚本加下列固定机位（站房局部坐标，+X 背轨、-X 临轨、+Z 是调度室一侧，地板顶 y≈0.16），**白天（9:30）、2560×1440**，改前改后同机位：
  - A 调度室全景：眼 (-1.5, 1.65, 0.65) → 看 (0.6, 0.9, 4.8)
  - B 反向：眼 (-0.7, 1.65, 6.75) → 看 (0.8, 0.9, 1.0)
  - C 调度台近景：眼 (-0.75, 1.40, 2.4) → 看 (0.7, 0.85, 3.3)
  - D 五鼠视角：眼 (-1.6, 0.34, 3.0) → 看 (0.2, 0.55, 4.2)
  - E 站务大厅：眼 (-1.7, 1.65, -0.5) → 看 (0.7, 1.0, -4.6)
  - F 站房正面（从站台临轨侧）、G 45° 外观、H 屋顶檐口近景
- 现有第 14 张是 18:00 拍的，评审改用白天。

### 阶段 1：调度室（优先）

房间约 4.9 m 宽（x）× 6.9 m 深（z 从 0 到 7.04）× 3.0 m 高。**现有家具的位置不动**（锚点和碰撞都按这些位置写的），新增件填进空处。

| 部件 | 位置（建议） | 要做到什么 |
|---|---|---|
| 调度台 | (0.60, z 3.20) 原位 | 深色实木：带线脚的桌面、两侧抽屉柜（抽屉缝、黄铜拉手）、中间膝洞、踢脚 |
| 桌上物件 | 台面 | 转盘电话（卷线）、绿罩铜座台灯、摊开的账本、算盘（真的有档和珠）、收音机、座式话筒、印章与印台、墨水瓶和笔、红星搪瓷杯、散页单据 |
| 座椅 | (1.48, 3.20) 原位 | 红皮座椅：弧形靠背、铆钉边、扶手、椅腿 |
| 策略板 | 东墙 z 4.60 原位 | 做成行车调度图板：木框、手绘线路与站名、磁钉与状态牌、粉笔槽；不要纯色方片 |
| 墙上物件 | 东墙、北墙空处 | 手绘线路图、挂钟（有刻度和指针）、合影相框、软木地图板（图钉和纸条） |
| 短波电台 | (1.70, z 1.40) 原位 | 电台有旋钮、刻度盘、喇叭网、天线；边桌四腿加横撑 |
| 沙发与茶几 | (1.45, z 5.75) 原位 | 栗红拉扣沙发（圆润坐垫、扣钉凹陷、卷扶手、木脚）、茶壶、茶杯、点心盘；旁边可加一把单人扶手椅，前提是不挡路 |
| 铸铁炉 | 西北角约 (-1.6, 6.6) | 炉身、炉门、炉脚、水壶、直通天花的烟管、煤斗；地面垫板 |
| 文件柜、书架 | 靠隔墙 z≈0.25，x=±1.6 | 墨绿铁皮柜（抽屉、标签框、拉手）；书架上有档案盒和书脊 |
| 衣帽架 | 约 (-2.2, 0.35) | 挂制服外套和大盖帽；旁边图纸筒 |
| 地毯 | 沙发区和调度台下 | 有边框纹样，略高出地板、无闪烁 |
| 窗 | 西墙四扇、北墙一扇 | **真洞口**：墙上开洞、木框、12 格窗棂、玻璃（透明队列）、窗台、窗帘杆和有褶皱的布帘；能看见窗外 |
| 墙与顶 | 全室 | 木立柱和梁分出墙面格、护墙板分条、踢脚和顶角线、地板分板条 |
| 灯 | 原两盏吊灯加台灯 | 白天靠窗光为主、吊灯为辅；炉口一点暖光；避免整面墙过曝，曝光问题按单个材质处理 |
| 五鼠设施 | 原位 | 暖窝（编织边、干草丝、奶酪楔块带孔）、跑轮（圆环轮辋、横档、支架、轴）、爬桌斜坡（木板、防滑条、扶边） |

站务大厅（z < 0）同样标准：售票窗（铁栅、台面、账本、票板）、长条椅、委托公告板（钉着纸条）。

### 阶段 2：雾峰站房外观

按 `wufeng_station_nf5k_hd_art_board_v3.png`：

- 屋顶：陶瓦一垄一垄做出来（共享瓦片网格或带起伏的瓦垄），有屋脊、檐口厚度、封檐板、檐下椽头；少量颜色不同的补瓦。
- 墙：下部毛石、上部风化灰泥，石块有凸凹和灰缝；转角石。
- 入口：**木构人字门廊** + 站名匾 + 蓝色木制双开门（门板分格、铁件）。
- 窗：真洞口、多格窗棂、石或木窗台、过梁；夜间透暖光。
- 红砖烟囱（压顶、泛水）、鹅颈壁灯、挂钟、时刻表框、电表箱、电线杆。
- 站台：石砌立面、黄色安全线、台阶；长椅、木箱、行李车、樱花树和栅栏。
- 两侧附属小屋（参考图里有两间）：**可选**，先出摆位草图给用户看；不得侵入限界。

### 阶段 3：茶山站和其余

茶山站按同一标准做两层站房（分层线脚、真窗洞、瓦顶、门廊、院子里的井和竹椅）。检修棚、村舍、雨棚等用户点名再做。

---

## 4. 不能弄坏的东西

**尺寸与限界**
- 站房占地 5.4 × 14.6 m、檐高 3.35 m；临轨雨棚外沿约在局部 x = -5.05，任何新增构件不得越过它伸向轨道。
- 站台 `PlatformClearanceVolume`、股道边距（≥2.10 m）不动。

**通行（人和五鼠都要走得通）**
- 正门洞 z = -0.92…+0.92（净宽约 1.84 m）；隔墙拱门 1.60 m；
- 鼠洞 z = +1.27…+1.63、高约 0.36 m，外侧坡道；爬桌斜坡。
- 碰撞盒在 `SetupWalkableWufengStationInterior` 里是**手写的**。几何位置一改，碰撞必须同步改；新增的大件（炉子、柜子、扶手椅）要加碰撞盒。
- 现在桌面离地约 0.66 m，偏矮。如果抬到 0.76 m，爬桌斜坡、斜坡碰撞和锚点要一起改。

**交互锚点（id 与类型一个不能少、不能改名）**

| id | 类型 | 局部位置 |
|---|---|---|
| dispatch_desk | DispatchDesk | (0.45, 0.50, 3.20) |
| strategy_board | StrategyBoard | (2.15, 0.90, 4.60) |
| shortwave_radio | ShortwaveRadio | (1.50, 0.60, 1.40) |
| duty_sofa | RestSofa | (1.20, 0.45, 5.75) |
| order_board | OrderBoard | (2.15, 0.90, -2.20) |
| ticket_counter | TicketCounter | (0.45, 0.55, -4.20) |
| mouse_nest | MouseNest | (-1.85, 0.25, 5.85) |
| mouse_wheel | MouseWheel | (-1.85, 0.35, 4.55) |
| depot_shed | DepotShed | 检修棚上 |
| sakura_00 | SakuraTree | 樱花树上 |

**程序接口**
- 物体名 `Wufeng_Station_Building`、根节点 `WF_Station_Wufeng_Root`、空物体 `Clock_Center` 保留（钟的位置变了就跟着移）。
- `MouseWheel_Rotor` 要继续能转（跑轮换成 Blender 网格的话，转动部分单独成物体）。
- `AttachWarmLight` 的灯随构件位置调整。

---

## 5. 构建与验收

一次只跑一个 Unity。启动前确认没有 `Unity.exe` 进程（别人也在用同一个工程）。

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --python tools\world_assets\build_wufeng_world_kit.py -- --only-wufeng-station
```

```powershell
& "D:\Unity Hub\Editor\Unity.exe" -batchmode -projectPath "D:\Unity Project\RailwayRenaissance" -executeMethod RailwayRenaissance.World.EditorTools.WufengWorldReview.Batch -logFile Library\unity_station_remodel.log
```

不加 `-quit`。这个批处理会重建并保存 `WufengCorridor_V1.unity`。

**每阶段交付**
- [ ] 日志里有 `STATION_INTERIOR_OK anchors=10`、`SHOTS_OK`、`WUFENG_WORLD_REVIEW_OK`，零报错
- [ ] 同机位改前、改后对照图（白天、2560×1440）
- [ ] 人从正门走进两个房间、五鼠走鼠洞并爬上桌，实机走一遍（没走就写「未验证」）
- [ ] 所有交互点按键能打开对应面板
- [ ] 三角面数、材质数、改前改后帧率
- [ ] 室内看不到列车窗光的斑块（`AnimeInterior` 着色器带列车的光束全局量，确认站房没被影响）
- [ ] 在 `docs/for-ai/WUFENG_3D_CORRIDOR.md` 记一段：改了什么、什么是推定、什么没验证

**自查标准**：把截图和参考图并排，一眼能认出每件东西是什么；任何一件放大看都不像方盒子。

---

## 6. 约束

- **不提交、不推送**，除非用户明确说。工作区里有别人未提交的改动（包括站房脚本本身），在现有内容上改，不要还原、不要覆盖。
- **不永久删除任何文件**；要删先列清单给用户确认，走回收站。`发行/`、`中转站/` 一律不动。
- 不改列车侧代码（`Assets/Scripts/Cab/`、`Assets/Editor/NF5K*`、`AnimeInterior` 脚本与着色器），不改五鼠爪子相关文件。
- 不建 git worktree。
- Meshy 等付费生成服务：**先问用户**，不要自己花积分。建筑本体和家具用脚本建模。
- 做不到或没验证的，照实写，不要写成已通过。

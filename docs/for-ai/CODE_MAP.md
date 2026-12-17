# 铁路复兴：沙能冲击 — 代码地图

2026-12-14 雾峰走廊动态天气、GPU 浅水物理、积雪足迹、实用雨伞与列车联动。`CorridorWeatherController` / `CorridorWeatherState` 维护默认开启的 7 档连续天气演进并注入 `CorridorAtmosphereController`、`WufengLight.hlsl` 与 `WufengWind.hlsl`。`CorridorSurfaceWater.compute` / `CorridorSurfaceWaterSim` 以视点跟随滑动窗口运行 Virtual Pipe Model 浅水方程（PC GPU `256×256` + `AsyncGPUReadback`，移动端降档 CPU `128×128`），输出 `_WufengWaterSimMap` 驱动 `AnimeTerrain` / `AnimeStation` 径流与积水涟漪，启用时接管 `WufengSite` 静态水洼并联动 `CorridorCreekWater`。`CorridorSnowTrailSim` 维护 `_WufengSnowTrailMap` 记录 `CorridorFootstepFluidFX` 采样真实脚骨/五鼠/列车轮轨产生的踩水波纹、湿靴印与可回填雪印。`CorridorUmbrella` 运行时构建长柄伞挂接 `CorridorProtagonist.RightWrist` 经 `WorldActionWheel` 开关，屏蔽降水并阻断隐性淋湿/寒意对 `CrewVitals.SpendWeatherExposure` 的消耗（严禁 HUD 外显）。列车侧由 `CabSimulationDriver.WeatherRailGrip` 接入湿轨粘着并由 `CabWindshieldWeather` 实现前挡雨滴/起霜与极坐标刮雨器。见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

苏星柠的动作情绪由 XingningFace.ForState 选择，SetEmotion 手动覆盖，ResumeActionEmotion 恢复自动。XingningPose 读取 Gesture 驱动上身、颈部和头部侧倾。XingningFace.SetGaze 和 ResumeActionGaze 控制 RRAnimeToon.AmberEyes 的 _XNGaze。Joy、Grin、Question 和 Round 形态由 prepare_xingning.py 生成，XingningSetup 采样连续切换。苏星柠的侧后发偏向由 CharacterSpringBone.BobTip 按发段保留，XingningSetup.CheckDynamics 验证停风、反向和重置。上下件由 tools/character_assets/xingning_garments.py 拆分，XingningFace 同步坐姿，XingningSetup.CheckGarmentRims 核验接缝。苏星柠短发的 16 条发链、耳缘与后颈间距和上身支撑区权重在 tools/character_assets/prepare_xingning.py 中生成。CharacterSpringBone.UpdateBreasts 处理左右联动。XingningSetup.ContactSample 导出动作蒙皮供 tools/character_assets/check_xingning_clearance.py 检查。苏星柠的场景风由 `Assets/Scripts/Characters/XingningWind.cs` 按走廊天气和遮挡采样，`XingningSetup.WindReview` 记录上中下段位移。短发惯性由 `CharacterSpringBone.BobTip` 解算，`MeasureHair` 测量发尾蒙皮偏移，`XingningSetup.CheckDynamics` 复查不同采样率和急停。运行时站姿、跑步摆臂与走跑颈部和视线调整在 `Assets/Scripts/Characters/XingningPose.cs`，由 `XingningSetup` 挂到预制体。默认头姿、肩肘及髋腿权重、坐姿修正、侧后发束走向 `twist` 与发纹采样 `strand_uv` 在 `tools/character_assets/prepare_xingning.py`。`XingningFace` 根据 Sit_Idle 状态混合 Seated 形态，`XingningSetup` 单独配置四条身体弹簧和八条发骨链，`BreastSpring.translationGain` 默认 0.45，星柠胸部使用 0.81、臀部使用 0.49，`MeasureBody` 检查动作与静止位移，`MeasureSurface` 对比同帧蒙皮表面。见 [角色管线](CHARACTER_3D_PIPELINE.md)。

2026-12-12 苏星柠 3D 素体与短发。入口为 `Assets/Prefabs/Characters/Xingning.prefab`，`XingningFace` 控制表情、眨眼与 Talk 节奏口型，`RRAnimeToon.shader` 的可选 `_TOON_LIPS` 分支淡化底图嘴线，头发沿用原始 Meshy 发网和 UV，`XingningSetup` 排除人形眼骨误绑定并检查发根位置，单一 Lips 网格通过 Smile、Frown、Speak 形变，`CharacterSpringBone` 控制短发。重建、九项动作和独立 Play Mode 检查见 [3D 角色管线](CHARACTER_3D_PIPELINE.md)。

2026-12-08 首次运营来讯接入经营效果。 `OperationsStory` 记录乌金岭广告发生及应对结算，`GameData.AdvanceDay` 将宣传支出和信任奖励归入正常账目，`VNSaveSystem` 同槽保存沙能状态和最近日报。见 [每日结算公式](DAILY_SETTLEMENT_FORMULAS.md)。

2026-12-07 序章转运营后篇。 `VNManager.Operations` 在原 3D 走廊上播放运营来讯并返回调用面板，`OperationsStory` 管理运营日期、剧本完成度与选择快照，`VNSaveSystem` 把后篇状态并入运营自动槽。RDA 与雾峰站房日结使用同一来讯入口。见 [序章与运营后篇的过渡](VN_OPERATIONS_TRANSITION.md)。

2026-12-05 3D 世界 Tab 呼出平板（叠层，默认窗口模式，F 切全屏，升起淡入动作）。`GameMainUI.Overlay.cs` 提供 `ShowOverlay`/`HideOverlay`/`ToggleOverlayMode`/`SetOverlayTargetRect`，`AtoLineLauncher` 读 Tab，`InteractPanel.ExternalModal` 让平板开着时 3D 输入冻结、点击不穿透；视角循环由 Tab 改为 Z，车外上车位去掉 Tab。详见 [TABLET_3D_OVERLAY.md](TABLET_3D_OVERLAY.md)。

2026-12-08 3D 平板设备与剧情书签：`GameMainUI.Overlay` 将系统动作挂到玻璃外的游戏交互层；`HeldTablet` 播放对应食指轨迹后调用壳层导航，减少动效时跳过。笔记与归途共用 `TabletBookmarksUI`；`StoryReplayService` 由 `BookmarkManager` 验证跳转坐标，3D 模式借 `VNManager.Operations` 在当前世界打开阅读层并恢复原任务。见 [平板壳层](TABLET_SYSTEM_SHELL.md) 与 [3D 叠层](TABLET_3D_OVERLAY.md)。

2026-12-08 3D 平板开屏。实体键位置与动画由 `HeldTablet` 提供，`GameMainUI.Overlay` 管理手持待机、移动端呼出亮屏以及安全区内的全屏备用操作。`CorridorMobileGamepadInput` 通过 `ToggleOverlayFromTouch` 呼出，锁屏与任务恢复由 `GameMainUI` 管理，播放器音量复用原会话。见 [亮屏与锁屏](TABLET_3D_OVERLAY.md#亮屏与锁屏)。

2026-12-05 手持平板（1b）：`Cab/HeldTablet.cs` 窗口模式下把平板模型抬到眼前，左手托、右手食指点，低头看；第一人称时平板界面经 `GameMainUI.SetOverlaySurface` 画到模型玻璃的 RenderTexture 上，点击射线换算到玻璃 UV。模型脚本 `tools/tablet/build_tablet.py`，导入设置 `Assets/Editor/HeldTabletImport.cs`。见 [TABLET_3D_OVERLAY.md](TABLET_3D_OVERLAY.md)。

2026-12-05 岁月 Meshy 换版。 `prepare_suiyue_meshy.py` 合成光头素体与独立卷发、修整耳甲并生成七条发丝骨链、抬臂和屈膝形态。 `retouch_suiyue_garment.py` 处理 4K Albedo 的衣边和耳甲。 `SuiyueImportSetup` 切换模型、材质、60 fps Walk 和原库 Run，并绑定 `CharacterSpringBone` 和 `SuiyueLegPoseCorrection`。跑步按支撑相启用脚部 IK，发束叠加按移动速度和步频计算的气流。见[角色资产管线](CHARACTER_3D_PIPELINE.md)。

岁月身体随动沿用 `CharacterSpringBone.ConfigureBodySprings`，胸部和臀部各一对辅助骨。 `SuiyueLegPoseCorrection` 按 Animator 进出 Run 的过渡进度淡入淡出脚部与摆臂 IK。独立 Play Mode 记录四根身体辅助骨的位移和跑停 IK 权重。

岁月 3D 表情由 `prepare_suiyue_meshy.py` 导出形态，`SuiyueFaceController` 执行眨眼、待机变化与表情混合。同脚本为发顶外层发束绑定两条短链，仍由 `CharacterSpringBone` 求解。 `SuiyueImportSetup.BuildAndReview` 记录眨眼、笑容及风和跑动下的发顶响应。

岁月近景通过 `prepare_suiyue_meshy.py` 修整鼻唇、耳部与发束法线，通过 `retouch_suiyue_garment.py` 在 UV 上定位内眼角、鼻翼和唇线。 `RRAnimeToon.shader` 的 Hair Satin 用于岁月发材质，柔化自阴影和方向性高光，最终近景位于 `Library/SuiyueMeshy20261205/FaceHairPolishReview/`。

岁月闭口浅笑由 `prepare_suiyue_meshy.py` 的形态与 `SuiyueFaceController` 的 `Happy` 权重共同控制。`SuiyueImportSetup` 分别配置发顶、额前刘海、鬓发和后发的重力下垂目标。`CharacterSpringBone` 使用世界重力求解，并按头部朝向限制额前双短链的向内摆动。`BuildAndReview` 记录刘海在风和跑步下的摆角，以及零风时的重力下沉。见 [3D 角色制作流程](CHARACTER_3D_PIPELINE.md)。

`prepare_suiyue_meshy.py` 调用 `retouch_suiyue_hair.py` 从原始发色图压低烘焙亮块并强化发丝方向。`RRAnimeToon.shader` 通过发材质的 `Hair Satin` 权重柔化直射和边缘反射，`SuiyueImportSetup` 写入发材质参数。见 [3D 角色制作流程](CHARACTER_3D_PIPELINE.md)。

岁月的手指由 `bind_suiyue_fingers.py` 拟合骨链、蒙皮与手背外侧甲面，`retouch_suiyue_garment.py` 将短甲细节写入原 4K 底色图。`SuiyueHandPose` 混合待机、跑步、挥手与共享指形，按岁月的绑定骨轴校正中指伸展线与拇指对掌。`BuildAndReview` 用随腕骨旋转的手背方向确定对照机位。见 [3D 角色制作流程](CHARACTER_3D_PIPELINE.md)。

`WorldActionWheel` 由 `WufengCorridorTrainBridge` 下车场景挂载，使用 `InteractPanel` 模态屏蔽视角滚轮。`K` 与屏幕入口打开同一轮盘，当前角色的动作继续走走廊角色入口。附近有岁月时，可显式切换到她并调用已有的动画和表情控制。见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

林彪悍的竖中指手势用 `WorldCharacterMotionLibrary` 的逐指时序和拇指局部四元数关键帧，`CorridorProtagonist` 混合局部指骨姿态并驱动屈曲修正形变。`ProtagonistImportSetup` 检查定姿接触、掌指关节体积和伸掌回归，可录制游戏内动作。见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

交互手势从 `WorldCharacterMotionLibrary` 采样逐指弯曲和拇指对掌角，`CorridorProtagonist.SetInteractionHandPose` 把姿势混入指定手的当前动画。左右掌肉辅助骨随拇指根部转动，分担虎口软组织的变形。车内外的交互逻辑各自负责手腕目标、触发和释放。

车外动作共享库由 `WorldCharacterMotionLibrary` 提供。 `WorldTraversal` 用边缘、落脚点和站立胶囊规划空格翻越/攀爬路线，`WufengCorridorTrainBridge` 每帧推进并检查碰撞，`CorridorProtagonist` 根据库采样手脚与躯干的姿势。第一人称由同一角色提供手脚，低头幅度和动作阶段决定相机位置及手部姿势。`CorridorBoarding` 按步行视角显示门柱支撑动作。配置入口和实机检查见[雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-02 林彪悍下摆与手指精修。`prepare_protagonist.py` 修整袖口、下摆和末节手指，按连续袖口边清理局部 UV 并补甲床和指节起伏，并把正面腰线权重收向骨盆。 靴底与前掌采用分区蒙皮，攀爬逐脚对齐台面，按小腿相对姿态限制踝关节折角。膝部按真实屈曲平面对齐并驱动局部裤腿修正。`CorridorProtagonist` 分别控制 30 节指骨，`WufengCorridorTrainBridge` 为车外第三人称提供站立手势 `K` 及双手伸掌检查 `J` / `Shift+J`。`ProtagonistImportSetup` 复查手势角度、腰线接缝及手部与裤面距离，并输出自然放手、翻腕和定姿近景。指蹼按网格连通性回收，三张手势采样检查不同手指之间的拉伸。十指各有两节体积修正，姿态层按各指屈曲角驱动。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-02 林彪悍关节与动作状态。`CorridorProtagonist` 通过移动意图、实际速度和落地冲击选择 12 个动作状态，并以独立关节姿态层细化起步、冲刺、急停、转身和重落地。姿态层先于弹力求解，下一帧动画计算前还原。FBX 蒙皮按实际腰胸骨骼层级修正。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-02 林彪悍待机与探索状态。`CorridorProtagonist` 保持足底支撑并驱动腰胯左右移重。`CrewBadge` 在原左上角显示饱食度和活力值。`WufengCorridorTrainBridge` 从实际位移和落地触发消耗，`CrewVitals` 将旧精神与生命合并为活力并持续保存饱食，处理透支、饥饿和留 1% 活力的坠落伤害。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

- 2026-12-05 3D 任务与一天运营（草稿 PR #21）：`Quests/WorldQuests`（任务核心、每日编排）、`World/WorldQuestRunner`（任务点、追踪、选择、流程图；`.Clock` 部分管 3D 天时与长椅快进动效）、`Operations/LineOperations`（时刻表、准点、按里程分段票价 `FareBetween`、站台票款，日结接口见 DAILY_SETTLEMENT_FORMULAS §四之二）、`World/WorldOperations`（站台乘客小人、售票窗口、出站补票、列车到发记录）、`World/TimetableView`（时刻表板界面与小运行图）。内容在 `Resources/Quests/world_quests.json`、`Resources/Operations/timetable.json`；说明见 [WORLD_QUESTS.md](WORLD_QUESTS.md)。

- 2026-12-03 Stage B 第 1 步站房室内新海诚动漫化（已批处理通过）：新增 `Assets/Scripts/World/WufengAnimeInterior.cs`（只读复用列车同款 `AnimeInterior.shader`）；`build_wufeng_world_kit.py` 升级暖白灰泥天顶+木梁、28 边平滑圆锥搪瓷吊灯与室内窗框布帘。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_step1_anime.log`）零报错通过（`STATION_INTERIOR_OK`、`SHOTS_OK count=14`、`WUFENG_WORLD_REVIEW_OK`）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

- 2026-12-07 沙能飞行器与浮空运输舰 3D 建模（零穿模 + 0721 完整驾驶/生活内饰 + 专属涂装隔离）：Blender 5.2（[build_sand_craft.py](../../tools/world_assets/build_sand_craft.py)）参考 `hangar.png`/`car_interior.png`/`cabin_interior.png` 导出真中空 `WF_SandCraft_Chollima.fbx`（含 0721 驾驶舱与生活舱全套内饰）与 `WF_SandAirship_Cruiser.fbx`；[CorridorSandCraftTraffic.cs](../../Assets/Scripts/World/CorridorSandCraftTraffic.cs) 接入 `Shaders/AnimeStation` 并严守 0721 钴蓝为主角专属（高空 NPC 仅刷民用银红 / 0309 灰 / 军绿巡逻）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

- 2026-12-06 安卓手机端触控、全场景手柄与移动端性能预算：新增 [AndroidGamepadRuntime.cs](../../Assets/Scripts/AndroidGamepadRuntime.cs)（息屏常亮、横屏、`60 FPS`、防锁定光标吞触控、`lowMemory` 自动释放与全场景 UI 手柄虚拟光标）、[CorridorMobileGamepadInput.cs](../../Assets/Scripts/World/CorridorMobileGamepadInput.cs)（触控↔手柄热切换、双指捏合缩放、NF-5K 完整驾驶按键、震动反馈）与 [AndroidApkBuild.cs](../../Assets/Editor/AndroidApkBuild.cs)（一键 Android BGM Streaming + `Models/World` & `Resources/bg,characters` ASTC 6x6 + 2D 关 Mipmap 覆写与 Test/Release APK 导出）；[WorldActionWheel.cs](../../Assets/Scripts/World/WorldActionWheel.cs) 补齐手柄操作与触控避让；[CorridorTerrainStreamer.cs](../../Assets/Scripts/World/CorridorTerrainStreamer.cs) 新增移动端 LOD/草距/地形误差降载预算；[LoginManager.cs](../../Assets/Scripts/LoginManager.cs) 与 [TraceLog.cs](../../Assets/Scripts/TraceLog.cs) 补齐移动端路径保护。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

- 2026-12-06 3D 站场经营统一收口至 HyperOS 平板 · RDA：`GameMainUI.ShowOverlayRda` 支持 3D 场景内直达 `TabletRDAAppUI` 指定页（3D 叠层下 `"RDA"` 走正式「站台纸本」图形化界面）；`TabletRDAAppUI`「人员」页补齐 5 岗位调派与三渠道招聘；`CorridorStationInteraction` 站房设施 `[E]` 全部接入平板 RDA 并挂接 `OnDayEnded` 次日重置及首次入场 `Tab` 平板引导提示。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

- 2026-12-06 2D→3D 经营闭环补齐：`VNManager.TransitionToGameplay` 在 3D 场景可用时将序章终点切至 `"驾驶台"`（进入 `WufengCorridor_V1`）；`GameData` 新增 `AddTrainCondition(int)`；`WufengManagementUI.cs` 扩展至 7 页签，补齐「车库人员」派岗/休假/培训/招聘与新增「小卖部与茶摊」（补给回血/修车/茶摊定性镇情与委托刷新）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

- 2026-12-03 Stage B 雾峰站房精细 3D 室内、模拟经营移植、五鼠设施与全线实体 3D 草地（已批处理通过）：`build_wufeng_world_kit.py --only-stage-b` 逐部件精修 `WF_Station_Wufeng.fbx`（调度台/绿罩台灯/转盘电话/策略板/电台/沙发茶几/售票栅栏/五鼠防滑斜坡与奶酪暖窝）并导出 `WF_Grass_Cluster_3D`/`_Tall_3D.fbx`；`WufengWorldMaterials` 修复地形 `RGB24` 哑光与 `512×512` 法线；`WufengCorridorBuilder` 为全线 10 块地形挂载 GPU 实例化实体 3D 草地与路堑岩体露头；`WufengStationBuilder` 配齐分段防穿模碰撞、镂空木制五鼠跑轮与 10 处交互锚点，接入 `CorridorStationInteraction.cs` 与 `WufengManagementUI.cs`。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_stage_b_rgb24.log`）零报错通过（`STATION_INTERIOR_OK anchors=10`、`SHOTS_OK count=14`、`WUFENG_WORLD_REVIEW_OK`）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

- 2026-12-06 雾峰 3D 走廊 BGM 绑定与音乐 App 注册：`Assets/Resources/bgm/` 落盘 `wf_station_morning.mp3`、《轨缝上的春风》`wf_corridor_cruise.mp3`、《粉暮与站灯》`wf_dusk_sakura.mp3`、《地沟守夜人》`wf_night_depot.mp3`、《二十厘米的站台》`wf_mouse_scale.mp3`、《茶山午后》`wf_chashan_terrace.mp3`、《溪谷与道尺》`wf_gully_patrol.mp3` 与《欠超高与暗涌》`wf_sand_alert.mp3`（**8/8 全集落盘**），并在 `StoryArchiveCatalog`、`TabletMusicAppUI`、`MusicMainStageView` 与 `MusicAlbumArtResolver` 完成全量注册；`CorridorBgmController.cs` 接入 `SetAlertActive` 告警覆盖、`K8+000` 茶山站与 `K2+100/K3+500/K5+200` 溪谷徒步区段触发、等功率 `3.2s` 交叉淡入淡出、行车迟滞防抖、手动跳时即切与断点续播。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-12-02 Meshy 植被多级 LOD（`LOD0/LOD1/LOD2`）与 4K/2K 高保真升级（已批处理通过）：`process_meshy_foliage.py --run` 逐包处理并即时清理临时目录，导出樱花（`320k/65k/38.6k`）、古樟（`240k/143k/138.8k`）、翠绿大树 `WF_Meshy_Lush_Tree`（`240k/55k/52.1k`）、油菜花（`110k/50.2k`）及 `4096` Albedo + `2048` Normal；`WufengCorridorBuilder.SpawnMeshyLodInstance` 挂载 `LODGroup`（`CrossFade` + 仅 `LOD0` 投射阴影 + GPU Instancing）并替换山坡松树位点。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_meshy_lushtree.log`）零报错通过（`WUFENG_WORLD_REVIEW_OK`、`SHOTS_OK count=13`）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-12-02 林彪悍气喘和跑停。`WufengCorridorTrainBridge` 读取 `Stride` 的体力处理车外减速和力竭原地恢复。`CorridorBreathing` 驱动合成气声与呼吸节律，`CorridorProtagonist` 驱动跑停惯性、胸背起伏和力竭双手撑腿姿态。`CharacterSpringBone` 为腹骨提供按世界单位限制的位移和加速度滤波。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-02 林彪悍步态修正。`prepare_protagonist.py` 按 Meshy 动作自身的帧范围导出走跑循环。`ProtagonistImportSetup` 拒绝大量停帧的长片段，按角色真实网格校准脚底基准，并在雾峰站台采样实际骨骼与烘焙靴底。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-01/02 雾峰走廊 Stage C 精细新海诚 3D 叶片树木重构与无用视频清理：删除 3 份未使用的 `cloud_sea` 视频（`215.10 MB`）；`build_wufeng_world_kit.py --only-trees` 用三级弯枝 + 真实 3D 折面叶片/针叶扇/花瓣簇重制山松 `A/B/C`、阔叶树 `A/B/C`、樱花树与灌木 `A/B`；`WufengAnimeFoliage.shader` 新增世界空间碎斑、单株色差、接地 AO 与逆光次表面透光。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_shinkai_trees.log`）零报错通过（`STATIC_GEO_OK`、`TRAIN_TRACK_OK`、`BOARDING_OK CAMERA_MODES_OK`、`EXPLORE_UI_OK`、`ATMOS_OK`、`PLAY_CONTROLLERS_OK`、`SHOTS_OK count=13`）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-12-01 雾峰走廊二/三级折叠交互卡片与新手引导（`WufengCorridorExploreUI.cs`）：`WufengCorridorTrainBridge` 暴露 `IsMouseScale`、`CurrentSpeedMps`、`Atmosphere`、`TimePresetIndex`、`ThirdPersonDistance` 与 `SetTimePreset(int)` 并在 `Start()` 自动挂载 `WufengCorridorExploreUI`；通过原生 `InteractPanel` 实现右侧边栏一级折叠圆钮「漫游」→ 二级 3 页签（视角与出行 / 摄影与天时 / 指南与快捷键）→ 三级折叠子卡（指定上车位置、完整快捷键对照表）以及底部非模态 4 步状态驱动引导；`WufengWorldReview` 已接入 `EXPLORE_UI_OK` 校验（待 Unity Editor 关闭锁文件后跑批处理复核）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-12-01 雾峰走廊（`WufengCorridor_V1.unity`）新海诚动漫风重构与无冲突视角按键升级：新增 `Assets/Shaders/World/WufengAnimeSky.shader`（`Railway/World/AnimeSky`）与 `Assets/Shaders/World/WufengAnimeFoliage.shader`（`Railway/World/AnimeFoliage`），更新 `CorridorAtmosphereController`、`WufengWorldMaterials` 与 `WufengCorridorBuilder`（青蓝空气透视、赛璐珞积云、魔幻黄昏、油菜花/野花/草甸合批）；`WufengCorridorTrainBridge` 支持 1P/3P（`V`/`F5`）与穿墙自由飞行（`F8`/`Esc`），并将上下车改为 `X`、五鼠尺度改为 `M`、时段/昼夜改为 `F6`/`F7`，归还 `G`/`T`/`L` 给驾驶室灯光。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_anime.log`）零报错通过（`STATIC_GEO_OK`、`TRAIN_TRACK_OK`、`BOARDING_OK CAMERA_MODES_OK`、`ATMOS_OK`、`PLAY_CONTROLLERS_OK`、`SHOTS_OK count=13`）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-12-01 林彪悍车外通行和动作精修。 `CorridorBodyClearance` 以两种胶囊体宽度在 `WufengCorridorTrainBridge` 中处理正常通行、地面窄缝和阻挡。桥接器对人类主角施加平面加速和制动，`CorridorProtagonist` 读取实际速度和落地冲击并驱动惯性姿态、逐脚贴地、侧身短步与眨眼。`prepare_protagonist.py` 细化手掌指节并在挤行网格中保护手部，`ProtagonistImportSetup` 将形变初值归零。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-01 林彪悍 3D 细节补充。`prepare_protagonist.py` 为主角 FBX 拟合 `Smile` / `Focus` 面部形变。`CorridorProtagonist` 以脚步状态平滑驱动表情、手指、转向和落地过渡；主角弹力在 `CharacterSpringBone` 内使用细分步长和限幅防积累。详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-01 雾峰走廊操控角色 1 接入林彪悍。首个人类角色栏由 `CabCharacterSwitch` 显示，`WufengCorridorTrainBridge` 维护车外步行脚点、腾空和 `F5` 第一/第三人称，`CorridorProtagonist` 加载角色预制体并驱动待机/走/跑/腾空。`prepare_protagonist.py` 生成含 30 根手指骨、5 根身体弹力骨的 59 骨骼 FBX；`CharacterSpringBone` 驱动胸、腹及臀部弹力。模型导入与现有场景的 Play 检查位于 `ProtagonistImportSetup`，详见 [雾峰走廊](WUFENG_3D_CORRIDOR.md)。

2026-12-02 岁月（`Suiyue_Base`）8K 对称紫眸面部重绘、独立 V2 梅子紫卷发接入、光头颅顶填充（`Suiyue_HeadCap`）与 8K 素体/内衣去噪闭环：`upgrade_suiyue_rig_and_face.py` 将连续无破洞面部 `Suiyue_Body`（`49,802` 面，剔除前发突出发片 `py < -0.181` 并平滑额头太阳穴 `4,346` 顶点，含 16 套 BlendShape 与 100% 原版 8K 胸罩/内裤细节，全顶点 `HairMask(G)=0.0`）、`Suiyue_HeadCap`（`1,216` 面额头采样肤色 UV 颅顶球壳，`Z=[1.402..1.566]` 且 `Y >= -0.128` 防穿模）与独立 Meshy V2 紫卷发 `Suiyue_Hair`（`185,330` 面含红色蝴蝶结 `3,963` 顶点，顺下对齐 `Z=[0.8958..1.6342]` 并绑定 77 骨骼光滑权重）导出为 `Suiyue_Base.fbx`（`21.40 MB`，共 `236,348` 面）；`SuiyueImportSetup.cs` 为 `Suiyue_Hair.mat` 接入梅子紫调优 `4096×4096` `Suiyue_Hair_V2_Albedo.png`（`13.75 MB`，保留鲜红蝴蝶结）与 `Suiyue_Hair_V2_Normal.png`；`polish_suiyue_albedo.py` 在 8K `Suiyue_Albedo.png`（`38.27 MB`）清理胸衣/内裤肩带杂点（`254,992 px`）、提亮白衣接缝灰边（`421,502 px`）与内部暗折痕（`135,233 px`）、清理上胸旧发梢（`951,404 px`）与孤立皮肤暗点（`2,294 px`）、匀化大腿肤色（`596,512 px`），并执行 `8K` 重心投影对称紫眸二次元面部重绘（`897,385 px`，暖调肤色 `(216,182,175)` 与唇线 `Z=1.403`）；Unity `6000.6.9f1` `-batchmode` `BuildAndReview` 与 `PlaceAndReviewInWufengScene` 均零报错通过（`EXIT_CODE=0`）。详见 [CHARACTER_3D_PIPELINE.md](CHARACTER_3D_PIPELINE.md)。

2026-12-01 紫苏（`zisu`）2D 绘本立绘重绘替换与画风统一：已将重绘后的 2D 粗褐线绘本风终稿及 2.5D 参考稿归档至 `tools/vn/little_yellow_mice/zisu_2d_storybook_final.jpg` 与 `zisu_25d_ref_v2.jpg`，去除外围白底与抗锯齿白边并封装为 `1024×1088` 真透明 RGBA PNG 覆盖 [zisu_normal.png](../../Assets/Resources/characters/zisu_normal.png)（保留原 `.meta` GUID `c84a91d2f5e64b01893c7e12a4d60f2b`，画风与 `豆包 / 小穗 / 石头` 对齐并保留真实环纹鼠尾）。

2026-11-29 雾峰线 `8.32 km` 走廊与 3 节 NF-5K 列车合流、零空气墙开门进出与无缝地形接缝修复：`WufengCorridorBuilder` 合入 `AtoLineClosedLoopGraded` 的 3 节 NF-5K 编组并注册 `WufengCorridor_V1.unity` 至 `EditorBuildSettings`；`AtoLineLauncher` 优先加载 `WufengCorridor_V1`；`AtoCameraViews.SteppingThroughOpenDoor` + `WufengCorridorTrainBridge` 实现停车时直接走出/走回已打开 `CabSideDoor`（零空气墙），同步 `CrewBadge.ExternalHourProvider` 时钟、`CorridorAtmosphereController` 雾效与 `8000 m` 雾峰↔茶山 ATC 里程；`build_wufeng_8km_topography.py` 改在 halo 网格上算坡度梯度并配合 `CorridorTerrainStreamer` `allowAutoConnect`/`Flush()` 消除山坡十字接缝；同时修复 `HoloAction` 车门自遮挡与单向拖拽卡死。Unity `6000.6.9f1` 批处理 `WufengWorldReview.Batch`（`Library/unity_wufeng_merged.log`）通过（`PROC_EXIT=0`，`ERR_COUNT=0`，`STATIC_GEO_OK`、`TRAIN_TRACK_OK`、`BOARDING_OK`、`ATMOS_OK`、`PLAY_CONTROLLERS_OK`、`SHOTS_OK count=13`）。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-11-29 雾峰线 Phase 1（`8.32 km`）轨道枕木与路侧建模 V4 精修：`CorridorTrackMeshGenerator` 升级为 7 截面放样中凹型预应力混凝土轨枕（`AddProfiledSleeper`）、5 件式扣件垫板（垫板 + 轨距块 + 弹条肩部）、主线每 `25 m` 标准钢轨接头鱼尾板与 6 点圆肩微波动有砟道床；`tools/world_assets/build_wufeng_world_kit.py` 重塑 `WF_Crossing_Unguarded`（多板木铺装 + 混凝土斜坡引道 + 护轮轨 + 4 根红白护桩 + 黑白交叉标）、`WF_Prop_TelegraphPole`（混凝土基座/爬梯钉/双裙瓷瓶）与 `WF_Tree_Pine`（根盘 + 7 层枝轮），并微调 `WufengCorridorBuilder.BuildTerrainConformingRoadRibbon` 衔接斜坡引道。Unity `6000.6.9f1` 批处理 `WufengWorldReview.Batch`（`Library/unity_wufeng_v4.log`）通过（`PROC_EXIT=0`，`ERR_COUNT=0`，12 张 `1600×900` 实拍图均已人工核验）。

2026-11-29 雾峰线 Phase 1（`8.32 km` `K-0+120..K8+200`）3D 走廊 V3 升级与视觉打磨（独立于列车线）：扩展 `Assets/Scenes/WufengCorridor_V1.unity` 至 10 块 `2 km × 2 km` 浙东无缝 DEM 地形（`tools/world_assets/build_wufeng_8km_topography.py`）与 41 个 Blender `5.2.2 LTS` 模块化 FBX 资产（`tools/world_assets/build_wufeng_world_kit.py`，新增 `WF_Rock_Outcrop_A/B`）。新增 `CorridorAtmosphereController`（`29.5°N` 东→南→西天文太阳轨迹、ACES 曝光与黄昏站灯自动切换）、`Assets/Shaders/World/WufengCreekWater.shader` + `CorridorCreekWater`（无深度贴图依赖的 URP 溪流着色器，含 2D 域扭曲条纹白沫与日光波光）、`CorridorTerrainStreamer`、`WorldHazardCollider`（225 处注册）与 `RailwayCorridorAlignment.ComputeLateralDynamics` 防脱轨/倾覆动力学接口；修复 `CorridorTrackMeshGenerator` 道床/轨枕法向与远景莫尔纹、`WufengCorridorBuilder` 贴地村道丝带与 `K5+200` 溪流定位。专属材质与后处理全部置于 `Assets/Materials/World/`（未触碰 `Cab/*`、`ATO/*` 与 `URP/*`）。Unity `6000.6.9f1` 批处理 `WufengWorldReview.Batch` 通过（`PROC_EXIT=0`，`ERR_COUNT=0`，`STATIC_GEO_OK span=-120..8200 tiles=10 samples=413 minClear=0.62m maxProjErr=0.00000m hazards=225`，`ATMOS_OK az=80.8/180.0/279.2 noonElev=73.0 lamps=0.00/1.59`，`PLAY_CONTROLLERS_OK sigDelta=315.0 gateDelta=82.0`，12 张 `1600×900` 实拍图均已人工审图核验）。NF-5K 列车联跑/碰撞解算、Android 端性能与 Phase 2（`K8+200..K23`）仍待后续推进。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-11-28 雾峰 3D 走廊首期切片（`WufengCorridor_V1`，独立于列车线）：在同分支新建 `Assets/Scripts/World/`（`RailwayCorridorAlignment`、`CorridorTrackMeshGenerator`、`PlatformClearanceVolume`、`SemaphoreSignal`、`LevelCrossingGate`、`StationClock`、`CorridorFreeWalkPreview`）与 `Assets/Editor/World/`（`WufengWorldMaterials`、`WufengStationBuilder`、`WufengCorridorBuilder`、`WufengWorldReview`），生成 `1.93 km` 走廊场景 `Assets/Scenes/WufengCorridor_V1.unity`（含雾峰村站/西侧会让线/平交道口/松桥五孔桥/茶山乘降所/老鸦峡隧道，沿用 `CabReviewTrack` `RailDatum=-1.3612222`、`ZOrigin=8.6`、`-Z` 切线与 `1.435 m` 轨距基准，只读复用 `Track_*.mat` 不碰 `Cab/*`）。Unity `6000.6.9f1` 批处理 `WufengWorldReview.Batch` 通过（`UNITY_EXIT=0`，`STATIC_GEO_OK samples=373 maxProjErr=0.00000m`，`PLAY_CONTROLLERS_OK sigDelta=315.0 gateDelta=82.0`，输出 8 张 `1600×900` 实拍图至 `tools/world_review/wufeng_v1/`）；人工审图已识别松桥河谷撕裂/阶梯拱、茶山站牌文字透穿、长站台 UV 拉伸与粗白盒植被 4 项 V1 视觉待修点，且暂未与 NF-5K 列车联跑及 Android 实机测试。详见 [WUFENG_3D_CORRIDOR.md](WUFENG_3D_CORRIDOR.md)。

2026-11-28 全 3D 化战略转型与 3D 开放世界属性/军警通缉设计稿入库（仅设计文档，尚未编码）：用户拍板暂停新增 2D 探索与 2D 像素表现，全面转向 **3D 轨道走廊式半开放世界**（写实偏暖工业场景 × 精致三渲二/二次元 3D 角色；第一/第三人称自由切换；现有 2D VN/Live2D/立绘冻结不删，留作历史原型、3D 建模参考与平板配图）。已新建并更新 [3D开放世界_属性与军警通缉系统设计.md](../../参考资料/系统/3D开放世界_属性与军警通缉系统设计.md)、[周安澜_人物背景与剧情衔接.md](../../参考资料/设定/周安澜_人物背景与剧情衔接.md)（24 岁浙东山镇派出所外勤片警，管 `1–3` 星与吊销陪考）、[顾寒霜_人物背景与剧情衔接.md](../../参考资料/设定/顾寒霜_人物背景与剧情衔接.md)（31 岁县人民武装部战备干事，管 `4–6` 星铁道封控与第 4/5 区域准入）。已明确：三维属性（体能/耐力/专注 `1–4` 级）、休整短 Buff、作风 `1–5` 档与 `6` 星定性证据状态并入既有 HyperOS 平板 App（`RDA` / `笔记` / 通知中心与超岛）；检修专注模式默认键位 `Tab`（或鼠标侧键）+ 手柄 `L3+R3`；周/顾二人不进 `CabCharacterSwitch` 核心驾驶切换，走外部执法+私信+高羁绊红颜同乘/陪考线。同步更新 [AGENTS.md](../../AGENTS.md) 与 [参考资料/INDEX.md](../../参考资料/INDEX.md)。

2026-11-27 浅川灯里（`akari` / `Dengli`）Live2D 动态表情接入与 A/B 口型候选 Unity Play 验收闭环：已抽象 [VNSuiyuePortraitCamera.cs](../../Assets/Scripts/VN/VNSuiyuePortraitCamera.cs) 与 [VNSuiyueCubismRenderFeature.cs](../../Assets/Scripts/VN/VNSuiyueCubismRenderFeature.cs) 为共享 `IVNPortraitCamera` 接口，新增 [VNDengliPortrait.cs](../../Assets/Scripts/VN/VNDengliPortrait.cs)（`ICubismUpdatable`，`6.4 s` 待机呼吸与纯眨眼不牵动眉毛、4 套 `.exp3.json` 映射 16 种 VN 情绪、头发/丝带物理、`VNVoicePlayer` RMS 开口与 A/B 测试覆盖）、[VNDengliPortraitCamera.cs](../../Assets/Scripts/VN/VNDengliPortraitCamera.cs)、[VNDengliPreviewSetup.cs](../../Assets/Editor/VNDengliPreviewSetup.cs) 及 [VNDengliReview.cs](../../Assets/Editor/VNDengliReview.cs)，并在 [CharacterSpriteManager.cs](../../Assets/Scripts/VN/CharacterSpriteManager.cs) 与 `Resources/VNPortraits/catalogue.json` 完成 `akari` 接通（发布默认关闭，保留 `akari_normal.png` 回退）。同步导入 `Dengli_AB_20261127/delivery` 运行时包至 `Assets/Resources/VNPortraits/DengliAB/`；Unity `6000.6.9f1` 执行 `VNDengliReview.Batch` 通过并返回 `VN_DENGLI_PLAY_OK`（Base `50` drawables 含 `ArtMeshImage_3`；AB `55` drawables，`ParamDengliSpeechShape=[-1,1]`，槽位 `435.6×653.9`，Game View `2560×1440`，`t=0.42` 展唇 `+0.88`、`t=2.06` 圆唇 `-0.94`、`t=1.25` 停顿闭合，`0.14/0.145/0.15` 无双唇重影）。详见 [VN_LIVE2D_INTEGRATION.md](VN_LIVE2D_INTEGRATION.md)；带声音对照录像与 Android/Player 实机尚待补验。

2026-11-27 石头（`shitou`）2D 终稿立绘入库与首批五鼠主立绘全员闭环：已归档原稿与终稿至 `tools/vn/little_yellow_mice/shitou_sketch_v1.jpg` 及 `shitou_2d_storybook_final.jpg`（去胸前斜皮带改侧腰图卷、浓白老眉柔化、黑眸增点克制高光、全图转为 2D 暖深棕粗外线平涂、拉顺敲砟锤小杖），零残留白隙抠净并规范为 `1024×1088` 真透明 RGBA PNG `Assets/Resources/characters/shitou_normal.png`（GUID `e7a3c4b91d8e46f29a1b5c3d7e9f0814`，与 `tuanzi / doubao / xiaosui` 同系画风统一）。已完成 `CharacterSpriteManager`（`SpeakerAlias` 映射 `石头 / 石叔 / Shitou` → `shitou`，`PlaceholderTint` 信号灰蓝，`charSlotSize["shitou"] = (316, 336)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog.Characters`（`ArchiveChar_shitou`）、`Wiki/wiki_articles.json`（`portrait = characters/shitou`）及 `VN_ASSET_SPEC.md` 同步。至此首批五鼠（`tuanzi / doubao / xiaosui / shitou / zisu`）主立绘已全数绑定入库。

2026-11-27 石头（`shitou`，原石叔）深化建档、五鼠全员闭环与 2D 立绘提示词定稿：已新建 [石头_人物背景与剧情衔接.md](../../参考资料/设定/石头_人物背景与剧情衔接.md)，确立 `2072` 大废线平壤封库百叶风向求生身世、啮齿类路径积分×工务「看听踩摸敲」巡道法与冬防「三折」依据、跨老陈与黑子/赵师傅/`岁月`（卫星图 vs 活地图）/`2074` 松桥火灾指退路救紫苏旧恩/`23 km` 矿区煤灰派塌方指路旧情之五界全景关系网，以及双流派×三枚「传习绝活」（「蓝晒暗道·折返无伤」「听桥探石·汛冻双锁」「杖问退路·霸王停火」）与 `7–8` 岁半退休传杖闭环；同步更新 [角色设定.md](../../参考资料/设定/角色设定.md)、[wiki_articles.json](../../Assets/Resources/Wiki/wiki_articles.json)（新增 `shitou` 百科词条）与 [美术资产AI提词.md §1.10 E](../../参考资料/资产/美术资产AI提词.md)（对齐 `团子/豆包/小穗` 的 2D 粗褐线手绘平涂立绘提示词，风化道砟土黄褐＋银灰吻＋灰蓝蓝晒线路图残布披肩＋敲砟铁锤粉笔刻度巡线小杖）。待用户出图后绑定 `shitou_normal.png`。

2026-11-27 小穗（`xiaosui`）2D 差异化终稿立绘入库与全链路绑定：已归档原图与概念稿至 `tools/vn/little_yellow_mice/xiaosui_naturalist_v1.jpg`、`xiaosui_watercolor_v2.jpg` 及终稿 `xiaosui_2d_storybook_final.jpg`，基于终稿微修近侧眼尾白点使双眼呈纯黑无眼白锐利眸，精确抠除外围白底及 `7` 处封闭白隙（避开双眼高光与奶油胸腹），规范为 `1024×1088` 真透明 RGBA PNG `Assets/Resources/characters/xiaosui_normal.png`（GUID `b4c8e2d17a9f45e08c21d39f641b7a2c`，与 `tuanzi_normal.png` / `doubao_normal.png` 2D 粗褐线手绘平涂画风一致，保持黑线姬鼠燕麦灰褐背毛＋深栗脊线＋听诊信号杖与绿搭巾差异化识别）。已完成 `CharacterSpriteManager`（`SpeakerAlias` 映射 `小穗 / Xiaosui` → `xiaosui`，`PlaceholderTint` 信号绿，`charSlotSize["xiaosui"] = (286, 304)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog.Characters`（`ArchiveChar_xiaosui`）、`Wiki/wiki_articles.json`（`portrait = characters/xiaosui`）及 `VN_ASSET_SPEC.md` 同步。

2026-11-27 小穗（`xiaosui`）差异化视觉定稿与全量重绘提示词：因初试纯黄 2D 卡通稿易与市面既有鼠角色撞脸且轮廓单薄，废弃局部增改方案，正式将小穗确立为 **「复古东亚博物手绘钢笔线＋淡彩工坊风」**：毛色破格转为黑线姬鼠系 **干麦穗燕麦灰褐（`#CBB799`→`#A89578`）配深栗炭褐脊线（`#4A3728`）**、微透冷灰粉椭圆真鼠耳、半眯冷冽黑曜石豆眼，并配属独家器物 **「黄铜针尖钢轨听诊信号杖（双形旗二合一）」＋ 信号绿不对称半肩搭巾（游丝铜扣＋干麦穗）＋ 绿皮铜丝耳挂**。已同步更新 [小穗_人物背景与剧情衔接.md](../../参考资料/设定/小穗_人物背景与剧情衔接.md)、[角色设定.md](../../参考资料/设定/角色设定.md)、[wiki_articles.json](../../Assets/Resources/Wiki/wiki_articles.json) 与 [美术资产AI提词.md §1.10 D](../../参考资料/资产/美术资产AI提词.md) 全量中英文提示词。

2026-11-27 小穗（`xiaosui`）深化建档、五界关系网与 2D 立绘提示词定稿：已新建 [小穗_人物背景与剧情衔接.md](../../参考资料/设定/小穗_人物背景与剧情衔接.md)，明确 `2075` 夏平壤旧机务库吊车尾听震求生身世、骨传导＋四肢震波三角定位＋冷机 `敲缸/抱瓦` 听诊及鼠类二色觉几何双形旗（对齐 `Car2CounterBuild.cs`）、跨五鼠/人类(`苏星柠/浅川灯里/茶嫂/张工/老陈`)/`岁月`/`3 cm` 迷你城/`23 km` 煤灰派全景关系网、六大核心叙事要点及「双流派 × 三枚传习绝活」体系；同步更新 [角色设定.md](../../参考资料/设定/角色设定.md)、[wiki_articles.json](../../Assets/Resources/Wiki/wiki_articles.json)（新增 `xiaosui` 百科词条）与 [美术资产AI提词.md §1.10 D](../../参考资料/资产/美术资产AI提词.md)（新增对齐 `tuanzi / doubao` 的 **2D 粗褐线手绘平涂单鼠全身 `1024×1088` 纯白无影底立绘提示词** 并升级设定表提示词）。待用户生成立绘后绑定 `xiaosui_normal.png`。

2026-11-27 豆包（`doubao`）2D 终稿立绘入库与游戏内绑定：已归档原图与终稿至 `tools/vn/little_yellow_mice/doubao_concept_v1_bow.jpg` 及 `doubao_concept_v2_hex_washer_final.jpg`（去蝴蝶结改黄铜六角螺母＋橙布小发夹、去飘浮特效与鼻下竖线），连通外围与木盒角封闭白底精确抠净并规范为 `1024×1088` 真透明 RGBA PNG `Assets/Resources/characters/doubao_normal.png`（GUID `a5e391b74d2c4f809b3a72e1c4d8f052`，与 `tuanzi_normal.png` 2D 粗褐线手绘平涂画风一致）。已完成 `CharacterSpriteManager`（`SpeakerAlias` 映射 `豆包 / Doubao` → `doubao`，`PlaceholderTint` 信号橙，`charSlotSize["doubao"] = (300, 319)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog.Characters`（`ArchiveChar_doubao`）、`Wiki/wiki_articles.json`（`portrait = characters/doubao`）、[豆包_人物背景与剧情衔接.md](../../参考资料/设定/豆包_人物背景与剧情衔接.md) 及 `VN_ASSET_SPEC.md` 同步。

2026-11-27 团子（`tuanzi`，原阿团）主立绘修复入库与游戏绑定：已将 `media_1795754971033_c66fc64e.png` 归档至 [tuanzi_conductor_marble_20261127.png](../../tools/vn/little_yellow_mice/tuanzi_conductor_marble_20261127.png)，修复原图躯干约 `42.5%` 像素 `alpha=241..254` 半透明底色渗透隐患为纯实心 `alpha=255`（保留边缘抗锯齿），写入 `Assets/Resources/characters/tuanzi_normal.png`（`1024×768` RGBA，GUID `f2a718c439e54b1280c634d921780e3a`）。已完成 `CharacterSpriteManager`（`SpeakerAlias` 映射 `团子 / 阿团 / Tuanzi` → `tuanzi`，`PlaceholderTint` 信号红，`charSlotSize["tuanzi"] = (380, 285)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog.Characters`（`ArchiveChar_tuanzi`）、`Wiki/wiki_articles.json`（新增 `tuanzi` 百科条目直连 `characters/tuanzi`）及 `VN_ASSET_SPEC.md` 同步。

2026-11-27 豆包（`doubao`）深化建档与五鼠「双流派 × 传习绝活」属性体系定稿：已新建 [豆包_人物背景与剧情衔接.md](../../参考资料/设定/豆包_人物背景与剧情衔接.md)，明确平壤旧机务库寒冬饥荒身世、SY-22 2 号车尾三罐分级金库与 `Ø40 cm` 跑轮突发演练、及对茶嫂/苏星柠/三线鼠邦的互动关系；确立五鼠通用 **「先天经验双流派（铁道经营流 × 鼠帮战流，互不冲突）＋ 后天学习主动技『传习绝活』」** 架构，并同步更新 [角色设定.md](../../参考资料/设定/角色设定.md)、[wiki_articles.json](../../Assets/Resources/Wiki/wiki_articles.json)（新增 `doubao` 百科词条）与 [美术资产AI提词.md §1.10 C](../../参考资料/资产/美术资产AI提词.md)。

2026-11-26 茶嫂（`chasao`，许清芸）终稿立绘入库与全链路绑定：已将常规平视且补全罗纹短袜＋防滑齿纹鞋底留白的茶嫂立绘无损抠净并规范化为 `1024×1536` 真透明 RGBA PNG [chasao_normal.png](../../Assets/Resources/characters/chasao_normal.png)（GUID `d91f48e2a3b74c6091e2b8f5c7a30419`；原图与低仰角 GTS 自由创作图归档于 `tools/vn/chasao_candidates_20261126/`）。已完成 `CharacterSpriteManager`（`SpeakerAlias` 映射 `茶嫂 / 许清芸 / 阿芸` → `chasao`，`PlaceholderTint` 茶苔绿，`charSlotSize["chasao"] = (444, 666)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog.Characters`（`ArchiveChar_chasao`）、`StoryArchiveProgress`（`prologue_05_inspection` 解锁）、`Wiki/wiki_articles.json`（`portrait = characters/chasao`）、`prologue_05_inspection.json`（30 处）与 `prologue_08_first_run.json`（2 处）`"chars"` 舞台站位、及 `VN_ASSET_SPEC.md` 同步。

2026-11-26 茶嫂（`chasao`，许清芸）深度建档与 28 岁年轻化定稿：已新建 [茶嫂_人物背景与剧情衔接.md](../../参考资料/设定/茶嫂_人物背景与剧情衔接.md)，并同步更新 [角色设定.md](../../参考资料/设定/角色设定.md)、[故事线时间轴.md](../../参考资料/设定/故事线时间轴.md) 与 [wiki_articles.json](../../Assets/Resources/Wiki/wiki_articles.json)（`chasao` 百科词条，`ArchiveStory_prologue_05_inspection` 解锁）。将茶嫂年龄正式定调为 **28 岁（2048 年生，只比主角大 3 岁，完美兼容 2056 童年慢车哭闹及 2071 前奶奶谷口数灯两条硬时间线）**、确立「山野飒爽茶铺老板娘 × 2 号车尾雾峰茶摊主理人 × 脚下豆包暗薪守茶默契」定位，并同步校准 [ExploreCharacters.cs](../../Assets/Scripts/UI/Tablet/Apps/ExploreCharacters.cs) 与 [TabletExploreAppUI.cs](../../Assets/Scripts/UI/Tablet/Apps/TabletExploreAppUI.cs) 过时「霜降」台词残留为「谷雨春茶 / 立夏前」。

2026-11-26 紫苏阶段二立绘入库与游戏内绑定：已将 `media_1795692638368_b29f574d.jpg` 归档至 `tools/vn/little_yellow_mice/zisu_stage2_uniform_v1.jpg`，并连通外围及 4 处封闭黑底精确抠净封装为真透明 RGBA PNG `Assets/Resources/characters/zisu_normal.png`（`1024×1088`，`zisu_normal.png.meta` GUID `c84a91d2f5e64b01893c7e12a4d60f2b`）。已完成 `CharacterSpriteManager`（`SpeakerAlias` 映射 `紫苏 / 站务员紫苏 / Zisu` → `zisu`，`PlaceholderTint` 信号紫，`charSlotSize["zisu"] = (300, 319)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog.Characters`（`ArchiveChar_zisu`，支持 `TabletGalleryModel` 相册收录）、`Assets/Resources/Wiki/wiki_articles.json`（新增 `zisu` 百科词条与 `characters/zisu` 头像直连）及 `VN_ASSET_SPEC.md` 同步。

2026-11-26 苏星柠角色定稿入库与 `akari / xingning` 标签清理：已全面清理过时内部标签 `xiaofang` → `akari`（同步重命名 `Assets/Resources/characters/akari_normal.png`）与 `wangxiaodi` → `xingning`；26 岁（`~150 cm`）野生机车棚少女「苏星柠」透明全身主立绘 `Assets/Resources/characters/xingning_normal.png`（`1024×1536` RGBA，浅鼠尾草绿挽袖衬衫＋炭黑九分背带裤＋裤兜红条纹抹布＋左举黄铜六角螺母＆右持红布扳手＋颈前铜护目镜）已抠净边缘杂边入库（另有 4 张备用 CG 候选归档于 `tools/vn/xingning_candidates_20261126/`）。已完成 `CharacterSpriteManager`（`akari (436, 654)` / `xingning (404, 606)`）、`DialogueBox.GetTermAvatar`、`StoryArchiveCatalog`、`StoryArchiveProgress`、`CrewManager`、`VNManager`、`ExploreCharacters`、`TabletExploreAppUI`、`WorldSeedData`、`Assets/Resources/Seeds/seed_*.json`、`Wiki/wiki_articles.json`、`prologue_06/07/08`（补齐苏星柠 `15` 处 `"chars"` 舞台站位）全链路同步。

2026-11-26 浅川灯里全身立绘正式抠图入库与绑定：`media_1795650874678_bd015e7e.jpg` 经去纯白底与靴底投影后无损居中铺入 `1024×1536`（`2:3`）真透明 RGBA PNG `Assets/Resources/characters/akari_normal.png`（高侧马尾条纹樱花发带＋条纹领结＋深蓝灰细金边短马甲＋左襟哑光铜信号灯胸针＋日文「`当番`」红袖章＋金双线樱花山岭铁道高架桥长袴＋炭灰罗纹袜与黑系带短靴＋挺括手旗）；`CharacterSpriteManager` 新增 `charSlotSize["akari"] = (436, 654)`（按 161cm 比例对齐 193cm 老陈），`DialogueBox.GetTermAvatar` 接入 `浅川灯里 / 灯里 / 小芳` 术语卡头像映射，并在 `prologue_06_team.json` 与 `prologue_08_first_run.json` 浅川灯里对白行补齐 `"chars": [{"name": "浅川灯里", "pos": "center"}]` 舞台站位（同时兼容 `TabletWikiAppUI.LoadPortrait` 与 `TabletGalleryModel` 相册自动收录）。

2026-11-25 角色定名与人物丰满同步：22 岁调度员新秀由暂名「小芳」正式定名为「浅川灯里」（`あさかわ あかり` / 呼唤名「灯里」），内部 ID 保留 `akari` / `ArchiveChar_akari`。并补全三块核心丰满设定与日系 VN 五维性格图谱：① 2066 年日本最后民营线停运后因祖父昔日技术交流渊源受林悍一句话接来雾峰（已获用户确认定稿）；② 具体梦想（亲手摇旗发首班车）、恐惧（磁石电话里卡壳）、凡事核对三遍与上发条/擦时刻表/熨手旗痕迹及「灯里=信号灯里的光」核心意象；③ 平时档（「那个……」拖尾+紧张突蹦硬规程）vs 值班档（短句逐字复诵）及「雾峰村站，灯里」/心底日语默数三下招牌。已同步 `prologue_06`/`08`、`StoryArchiveCatalog`、`Wiki/wiki_articles.json`、`ExploreCharacters`、`TabletWikiAppUI.LoadPortrait`、`浅川灯里_人物背景与剧情衔接.md`、`故事线时间轴.md`、`浅川灯里_日语音色与配音基准.md`、本地化源表与 `美术资产AI提词.md §1.7`。

2026-11-25 VN 结构拆分与运行时优化：`VNManager` 拆分为 5 个 partial 文件（`VNManager.cs` / `.Input.cs` / `.Overlays.cs` / `.Archive.cs` / `.Presentation.cs`）；`VNBacklog` 拆分为 3 个 partial 文件（`VNBacklog.cs` / `.Scrollbar.cs` / `.Textures.cs`），并抽取公共样式与点击拦截辅助 `VNUIHelpers.cs`。性能与资源侧：`VNBacklog.Textures` 与 `BackgroundManager` 运行时生成纹理静态缓存并标记 `HideFlags.HideAndDontSave`，转场后清空 `bgNew` 纹理引用；`VNManager.HideCgScreen` 清空 CG 纹理引用；`CharacterSpriteManager` 复用缓冲并增加 `48` 条 LRU 容量裁剪（`TrimCacheIfNeeded`）；`DialogueBox` 缓存术语头像纹理；`VNManager.UpdateProgress` 预计算场景偏移转为 `O(1)`，`RefreshBookmarkMarks` 仅在启动或书签变更时刷新；`StoryArchiveProgress.AutoUnlock` 合并为单次 `PlayerPrefs.Save()` 批写；`BookmarkManager` 与 `VNSaveSystem` 增加原始 JSON 校验缓存（外部改写 `PlayerPrefs` 时自动失效），`BookmarkManager.SaveAuto` 加入 `5f` 秒节流刷盘并在退场/失焦/暂停/结束时刷盘；`VNSaveLoadUI.RefreshSlots` 合并单次全槽扫描。已通过 Unity `6000.6.9f1` 批处理编译、Roslyn 离线编译及文案/流程脚本校验；Play Mode 验收（需隔离工程 `VNCompiledReviewProject` 或独立运行目录）暂未执行。

2026-11-19 老陈立绘：`CharacterSpriteManager` 为老陈所有情绪请求统一加载 `Resources/characters/laochen_redesign` V4，使用 500×750 全身槽位等比显示，待新版表情差分制作；术语卡的老陈头像也引用此图。旧资源副本和人物调整提案见 `tools/vn/laochen_redesign_20261119/`，原旧资源暂留以保持其他引用可用。主画是单层 PNG，尚非 Live2D 模型。运行验收状态见该目录 README。

2026-11-19 VN 术语百科暂停。从正文或回顾打开百科时，`GameMainUI.VnTipsBlockStory` 暂停 VN 自动推进并屏蔽键鼠输入，直到平板关闭。返回剧情当帧仍屏蔽推进，避免系统返回键同时被 VN 接收。

2026-11-19 PR #13 复审跟进。百科切回前台时重新生成已打开的动态合集，游客关注并入账号后清除本地缓存。VN 跳转撤销绑定原剧本实例，换章、读档或退出时清理撤销状态和提示。

2026-11-18 PR #13 审核跟进。媒姬百科在前台检测词条解锁变化并刷新当前页，保留导航与滚动位置。`VNManager` 在回顾跳转、书签重放与无曲名的旧存档中恢复目标句之前最近一条生效的场景内配乐。自动照明分别记录两个客室灯区和近光灯的命令版本，白天只撤销自入夜以来未被其他命令接管的自动设置。

2026-11-18 PR #12 审核跟进。RDA 和巡线共用平板任务，切换应用保留巡线视图，回收视图时保存区域、位置、时间、精力和发现奖励状态。巡线仅在前台且系统面板、子页或地图内面板关闭时处理世界输入。经营 HUD 通过 `GameData.GetDailyCapacity()` 显示计划运力。控制中心分页只消费横拖的松手事件，歌词页从面板卸载时解除静态引用。

2026-11-18 巡线室外 56×24 格。`ExploreMapView.DrawOutdoorArt` 将 `Scenes/scene_wufeng_station_v2` 和 `Scenes/scene_wufeng_east` 按黄线与四条钢轨接合。逻辑网格负责通行、小地图、铁路商店、东端道口及货运栈台交互。`DrawTrain` 单独叠绘 v8 编组 `Vehicles/train_nf5k_parked`。`TabletExploreAppUI.BuildStatus` 提供紧凑状态卡。`ExploreReview.Batch` 包含商店柜台和东段寻路验证。见[室外美术单](../../Assets/Resources/Art/EXPLORE_MAIN_SCENE_ART_BRIEF.md)。

2026-11-18 巡线地图角色。`ExploreCharacters.TrySprite` 加载男主四向待机与行走帧。`ExploreMapView.DrawChar` 以脚底为锚将男主位图绘制为 34×51 世界像素。其他角色尺寸、逻辑位置与碰撞沿用原有地图规则。见[探索美术规格](../../Assets/Resources/Art/EXPLORE_ASSET_SPEC.md)。

2026-11-13 巡线/RDA 车辆身份校正：`UI/Tablet/Apps/TabletExploreAppUI.cs` 的站台交互、7 格停靠灰盒和 `TabletRDAAppUI.cs` 的机车卡现在指向 NF-5K「耕牛」朝鲜原厂涂装；0721「沙子飞猪」仍是独立沙能飞行载具。探索层正式图块、车辆和角色素材尚未接入，首批美术参考与尺寸限制见 `Assets/Resources/Art/EXPLORE_ASSET_SPEC.md`。

Cubism Java 控件探测。 `tools/vn/cubism_jab_probe.py` 通过随编辑器提供的 Java Access Bridge 枚举窗口、控件和可用动作；指定已核对的窗口、路径和控件名时可调用公开动作。`tools/vn/suiyue_cubism_head_import/src/SuiyuePrototypeReview.cs` 在隔离 Unity 工程分别验证静态基线、双眼透明度眨眼原型和 SDK 眼部控制器的参数、渲染器、透明画面与重新睁眼还原；同目录的 `SuiyueBlinkLoop.cs`、`SuiyueAutoBlinkReview.cs` 实现并验证定时循环及暂停恢复。`tools/vn/repair_suiyue_eye_underlay.py` 生成眼部旧轮廓清理 PSD 候选，当前 cmo3/moc3 仍有重影，见[接入记录](VN_LIVE2D_INTEGRATION.md)。

岁月头部样机导入。 `tools/vn/prepare_suiyue_cubism_import.py` 将校色工作稿整理为独立 RGB PSD，生成眼睛遮罩映射和 2.5K 静态对照。见[接入记录](VN_LIVE2D_INTEGRATION.md)。

岁月耳廓和颈部校色。 `tools/vn/calibrate_suiyue_ear_neck.py` 按参考图七组色样调整局部肤色，输出独立 PSD 和前后对照。见[分层记录](VN_LIVE2D_LAYERING.md)。

岁月耳廓补画。 `tools/vn/rebuild_suiyue_ear_occlusion.py` 对生成素材做双耳独立配准，将补画置于前发下方，并输出独立 PSD 与两类位移对照。见[分层记录](VN_LIVE2D_LAYERING.md)。

岁月接触边打磨。 `tools/vn/polish_suiyue_contact_edges.py` 复用轮廓重拆流程，输出独立工作 PSD、刚性位移对照和固定发根的栅格预览。见[分层记录](VN_LIVE2D_LAYERING.md)。

2026-11-10 岁月轮廓重拆。 `tools/vn/rebuild_suiyue_head_contours.py` 按原画重分眉毛、刘海和耳前交界，输出 77 层工作 PSD 与左右位移对照。检查范围见[分层记录](VN_LIVE2D_LAYERING.md)。

2026-11-06 发束内部接缝：`tools/vn/refine_suiyue_hair_seams.py`输出66层独立工作PSD、位移对照及待重拆轮廓图。默认合成保持在1/255内，眉毛交叉与耳前残边仍未通过视觉验收；见[分层范围](VN_LIVE2D_LAYERING.md)。

2026-11-06 额头遮挡层：`prepare_suiyue_head_underlay.py`输出独立头部补画PSD，前发材质重分类、边缘颜色分离和±2px位移检查。默认图保持在1/255误差内，但细碎接缝未通过视觉验收；见[分层范围](VN_LIVE2D_LAYERING.md)。


2026-11-06 眼部与肤色：`polish_suiyue_eye_layers.py`局部清理虹膜外圈残留；`calibrate_suiyue_skin.py`按用户原立绘的四组材质取样校准面部肤色，输出独立工作PSD。最新路径与边界见[分层记录](VN_LIVE2D_LAYERING.md)。


2026-11-06 面部分层第二轮：`tools/vn/refine_suiyue_face_layers.py`生成独立PSD、完整虹膜裁切、开口分件和闭眼参考；小幅视线检查属于栅格素材验证，不是Live2D运行。见[分层进展](VN_LIVE2D_LAYERING.md)。


2026-11-06 岁月分层：`tools/vn/build_suiyue_layers.py`输出同画布PNG、蒙版和首轮PSD，并做原像素还原与PSD重读验证；补画层默认关闭，未进入Cubism绑定。见[分层范围](VN_LIVE2D_LAYERING.md)。


2026-11-05 ATO 3D 试验线：`tools/ato_track/build_track_module.py`（Blender）生成 25/5 米平直及 ±10/±20‰ 坡度模块、贴图和表层碎石；`AtoTestLineBuilder` 做材质、预制体（含 LOD）并按片段表拼线，同一片段表经 `TrackFor` 转成 `CabReviewTrack.Straight(...)`。`CabReviewTrack` 默认仍是旧 180 米半径检查线，Straight 模式为直线加分段坡度，`HeightAt/GradePermilleAt` 给出轨高与坡度。`CabRailMotion.UseTrack` 换线并把坡度接到 `CabSimulationDriver.RouteGradePermille`，坡度线上车体与转向架随坡俯仰；末端保护改按线路 `RangeEnd/RangeStart`，判断封装为 `RouteEndBrakeRequired`。`AtoLineReview.Batch` 做验收，见 [ATO_ROUTE_3D.md](ATO_ROUTE_3D.md)。

2026-11-21 岁月 Live2D 开发预览：`VNPortraitStoryStage` 从播放游标重建平板阶段，`VNManager` 在正常显示和回看恢复前把阶段传给 `CharacterSpriteManager`。第三章开发开关命中时，立绘槽显示 `VNSuiyuePortrait` 的透明 RenderTexture，口型从实际播出的 `VNVoicePlayer` 音源读取。默认关闭，模型无法加载时沿用 PNG。见[接入及验收](VN_LIVE2D_INTEGRATION.md)。

2026-11-05 序章连续性复查：第08章首发标志改为 `first_run_briefing_vehicle` / `first_run_briefing_return`，只控制说明台词；`VNManager.GetVariable` 兼容旧存档 `first_run_conservative` / `first_run_aggressive`，新键显式值优先。正文资金、期限、称谓与修订验证边界见 [连续性记录](VN_PROLOGUE_CONTINUITY_20261105.md)。

2026-11-04 冷却模块：`NF5KCoolingReview` 在独立 CabCoolingReview 中生成车底散热芯、百叶、双轴流风扇、罩壳与接口，复用原动力包络。见 [冷却模块](NF5K_COOLING_DETAIL.md)。

2026-11-03 设备装车：`NF5KEquipmentInstallation` 导出电池箱/燃油箱共享预制体，Apply用于四基线整车及CabInteriorBlockoutSetup再生成，保留驾驶接线；缩短后段通用占位柜留出燃油箱空间。见 [装车与验收](NF5K_EQUIPMENT_INSTALLATION.md)。

2026-11-03 燃油箱第二件：`NF5KFuelTankReview.Batch` 复制独立 CabFuelTankReview，生成焊接削角箱壳/箍带吊架/车侧加油接口/油位及供回油接口/排污护件/防晃板；保留细化电池箱，28姿态外部干涉报告与四机位输出。见 [燃油箱结构细化](NF5K_FUEL_TANK_DETAIL.md)。

2026-11-03 电池箱近景：`NF5KBatteryFineFinish` 增加折边薄板细节、搭扣、导轨、模塑壳体及固定件；`BatteryLabel.shader` 提供URP深度正确的标识。`NF5KBatteryDetailReview` 集成细化并重新进行31姿态外部干涉检查。见 [电池箱修订](NF5K_BATTERY_DETAIL.md)。

2026-11-03 电池箱首件细化：`NF5KBatteryDetailReview.Batch` 生成独立 CabBatteryDetailReview，45个壳体/托盘/固定件/电池与绝缘部件，31个收纳/抽出姿态的外部干涉检查及双状态近景。参考LPA/HOPPECKE及铁路电池箱结构资料，边界见 [电池箱细化](NF5K_BATTERY_DETAIL.md)。

2026-11-03 动力布局：`NF5KPowerLayoutReview.Batch` 复制独立 CabPowerLayoutReview，新增动力/冷却/燃油/电池候选外包络、检修方向、18姿态保守包围盒筛查及图像/CSV/JSON；不覆盖基线或ATO、不接动力仿真。见 [动力包络首轮](NF5K_POWER_LAYOUT.md)。

2026-11-03 VN多语言架构：`VNLocalization`加载语言目录与按章节的独立译文JSON，稳定ID/坐标回退＋源文SHA-256防误绑，命中/缺文件缓存；`DialogueBox.Localization`将显式segments按句组显示（小副语言在上、大主语言在下，颜色与行距区分），共用打字机与术语命中。`VNManager`选择/地点/新闻支持主语言。中日英样例与Gemini十章空翻译工作包、导出/回传校验工具已备。详见[多语言协议](VN_LOCALIZATION.md)。

2026-11-03字幕语言修订：`VNSubtitleSettings`管理主/副字幕语言与副字幕字号，默认中文＋副字幕关闭；平板显示设置新增语言选择和实时预览。`DialogueBox`移除框外日文条，主副文字统一在同一对白框中分层显示、按内容扩高；主语言日文缺译回退中文且不重复副字幕。旧布尔偏好仅做显式迁移。详见[字幕语言与排版修订](VN_JAPANESE_SUBTITLES_20261103.md)。

2026-11-03日语副字幕：`DialogueEntry.textJa`保存审校后的日文字幕，`VNManager`传到`DialogueBox`独立日文标签；平板显示设置增加即时生效的`VNJapaneseSubtitles`开关。旧JSON缺字段自动隐藏，主中文打字机保持原逻辑。另修回顾立绘恢复中两处局部类型不匹配。功能范围、验证入口和翻译先行流程见[日语副字幕](VN_JAPANESE_SUBTITLES_20261103.md)；岁月正文225条发言的声音设计依据见[音色基准](../../参考资料/资产/岁月_日语音色与配音基准.md)。

2026-11-15 图鉴归档：旧图鉴（`TitleArchiveUI` 的角色/列车图鉴、设置里的 TIPS 术语图鉴页）已全部由媒姬百科（`TabletWikiAppUI`/`TabletWikiData`/`TabletWikiBlocks`）取代，代码里不再有图鉴界面。`StoryArchiveCatalog`/`StoryArchiveProgress` 仍是解锁进度与目录的数据层（百科、相册、音乐、归途共用），不能删。VN tips：铁路术语来自 `Resources/Terms.json`，世界观/线路/车辆类 tips 来自 `Resources/Wiki/wiki_articles.json` 条目的 `tips` 字段，id 与百科条目一致（`TermHighlightSystem.Initialize`）。「雾峰村」「沙能」「沙币」按用户决定不做 tips。

2026-11-03最终收尾：旧`TitleArchiveUI`、`MainStoryUI`与meta已删除。`StoryArchiveProgress`承接解锁、`StoryArchiveCatalog`承接目录、`StoryReplayService`承接回放；归途新增`TabletBookmarksUI`，相册补CG/场景，百科补人物/列车，笔记与RDA通过`TabletHistoryUI`呈现成就/统计。`GameMainUI.OpenTabletApp`统一入口，保留原Prefs键。`BookmarkManager`新增分支快照、单调更新时间与安全跳转；`VNViewportLayout`支持Windows及Android平板安全区。`GameData`音量getter缓存，`CharacterSpriteManager`增加查空缓存和显式清理。接口、证据和平台限制见 [最终平板验收](VN_FINAL_TABLET_ACCEPTANCE_20261103.md)。

2026-11-03 VN连续推进：`SelectOption`补齐跨场景背景/BGM请求；结束页单次绑定并消费续章目标，阻止重复开章/点击穿透；`StartScriptInternal`只在自然续章保留变量，修复07维修选择丢失导致08时间线错误。实际管理器全部选项/跨章验收入口`VNPrologueFlowReview.Batch`，方法和边界见 [连续流程复核](VN_FULL_FLOW_REVIEW_20261103.md)。

2026-11-02序章选项收尾：`OptionData.nextDialogue`补充场景内跳转；`VNManager.SelectOption`验证目标、支持多赋值，`SetupOptionsUI`显示选择提示并下移按钮；`VNSaveSystem`保存/恢复条件变量。`BackgroundManager.ResolveAssetName`修正客舱昼夜文件倒置（普通/retro共用）。原03章三处越界目标已修复，11节点25选项静态检查及旅途两路真实按钮、存读档、2.5K显示通过；未替代全篇通关。接口与证据见 [选项与文本复核](VN_JOURNEY_FLOW_REVIEW_20261102.md)。

2026-11-02 隔门近景：`NF5KPassageDoorFinish.MakeLever` 生成持久化连续弯颈执手网格，圆底座与独立锁孔取代矩形长底板；`NF5KPassengerInterior.RoundedBox` 开放为Editor共用圆角工具，门部件共享其网格。`NF5KPassageDoorReview` 新增 handle_detail 近景。见 [隔门细化](NF5K_PASSAGE_DOOR.md)。

2026-11-02佯教授：CharacterSpriteManager新增佯教授/佯明远到daoshi的别名；六表情原图已入库，表情回退0。序章01—03共59个说话人标签及少量教授身份台词已适配，场景/条目/选择目标未变。验收覆盖五别名、六贴图与2.5K实际台词截图。见 [角色差分接入与边界](VN_PROFESSOR_EXPRESSIONS_20261102.md)；另记录序章03既有三处越界选择目标，未把资源验收扩称完整流程通过。

2026-11-02旧启动进度修复：`LoginManager.Start`作为Login场景兼容入口，保留全局设置初始化后直接路由VN_Test，不再创建AutoLoginUI或执行凭证进度动画。`LegacyLoginStartupReview.Batch`在独立项目实际验证跳转且无旧UI实例。详情及Player验证边界见 [启动路由修复](VN_STARTUP_ROUTING_20261102.md)。

2026-11-02 隔门第二轮比例：`NF5KPassageDoorFinish` 同步调整隔墙开口为800mm、门扇776mm并重做双面圆杆执手/销筒合页；转轴移至前侧销筒，四基线场景迁移、扫掠、通行代理及Play开关在proportion_v9通过。见 [隔门修订状态](NF5K_PASSAGE_DOOR.md)。

2026-11-02 隔门外观：`NF5KPassageDoorFinish.Apply` 共用于基线生成及四场景迁移，补固定门框、灰绿门扇立边/顶边、嵌窗密封与压条、五金及踢板；独立玻璃材质抑制检查补光的强反光。验证及边界见 [隔门说明](NF5K_PASSAGE_DOOR.md)。

2026-11-02 驾驶室性能：`CabPhysicsQueries` 合并变脏后的查询前同步；Context 缓存遮挡组件并限制每次 Update 最多五射线；FlexibleHose 按网格空间端点/基向量变化更新。`NF5KCabPerformanceReview.Batch` 验证计数与移动射线，详见 [运行时成本](CAB_RUNTIME_PERFORMANCE.md)。

2026-11-02 VN 2.5K布局：`CharacterSpriteManager`按过滤后的角色数量居中/分列，同场统一等比例缩放并响应容器尺寸变化；角色显示次序沿用left/center/right。`VNAssetCompletionReview`新增正式PanelSettings副本与DialogueBox的2560×1440单/双/三人布局检查、small/full CG截图，独立Unity通过；未新增剧情出场名单。见 [2.5K验收](VN_2_5K_LAYOUT_20261102.md)。

2026-11-02导师占位修复：新增 `Resources/characters/daoshi_normal.png`，使用既有 `CharacterSpriteManager` flat资源路径和normal回退，无需改运行时显示策略；导师不加入男主隐藏名单。`VNAssetCompletionReview`增加导师三种别名、六种表情请求的实际贴图对象/无占位检查与实验室截图，独立Unity通过。正常比例主立绘与Q版CG分开；默认图已齐，45次情绪请求仍回退normal。来源、审计与证据见 `tools/vn/mentor_portrait_provenance_20261102.json`、`prologue_asset_audit_20261102_mentor.json`、`mentor_acceptance_20261102/`。

2026-11-02 VN验收更新：`VNAssetCompletionReview.Batch`在独立编译快照项目通过七张CG实际显示、small/full比例与点击回调、十章1207组配置男主隐藏检查。`tools/vn/compile_review_sources.py`记录编译源哈希，`prepare_compiled_review.py`按实际程序集依赖准备隔离项目，`collect_acceptance_evidence.py`核对VN源码及12张图片一致性并收集10张截图。证据和仍未完成的发布门槛见 [本轮验收](VN_ACCEPTANCE_20261102.md)；下方更早的运行未完成记录以此更新为准。

2026-11-02 VN：`Resources/cg/` 七张序章必要CG已按脚本text名称接入；`tools/vn/prologue_asset_audit_20261102.json`确认背景/CG文件引用无缺失，02章四处岁月happy已改为已有smile/excited，表情回退0，导师立绘仍暂缓定脸。`CharacterSpriteManager`过滤男主立绘，`VNManager.LayoutCgImage`赋予CG等比例尺寸；`VNAssetCompletionReview.Batch`覆盖七张CG导入/显示，但本次Unity启动在导入前退出，未获得运行通过证据。当前状态见 [序章补全计划](VN_PROLOGUE_COMPLETION_PLAN.md) 与 [视觉方向](VN_VISUAL_DIRECTION.md)。

2026-11-01 VN发布准备：`tools/vn/audit_prologue_assets.py` 静态核对序章十章背景/BGM/CG、显式立绘与对白台本，输出源文件哈希和缺口定位；不代表Unity运行验收。补图与配音实施顺序见 [序章补全计划](VN_PROLOGUE_COMPLETION_PLAN.md)。

2026-11-01：`CabPassageDoor` 管理基线驾驶室隔门，与 `CabContextInteraction` 共用交互菜单；`NF5KPassageDoorReview.Batch` 负责四检查场景 Editor API 迁移、扫掠、短通路胶囊体和 Play 动作分发检查。ATO 精修隔门未迁移，见 [隔门说明](NF5K_PASSAGE_DOOR.md)。

2026-11-01：`Assets/Editor/NF5KStructureReview.cs` 新增只读已保存场景的尺寸清单及六面正交截图入口 `NF5KStructureReview.Batch`；不重建或保存场景。结构、通行缺口与证据见 [整车结构复核](NF5K_STRUCTURE_REVIEW.md)。

2026-11-01 平板账号系统（本地仿真，无网络）：`UI/Tablet/Account/AccountService.cs` 管资料（PlayerPrefs `XiaomiAccountProfile_v1`、`TabletSetupDone_v1`）、加盐哈希密码、内存短信验证码；`UI/Tablet/Account/TabletSetupWizard.cs` 是开机激活/注册向导（`Flow.Activation` 与 `Flow.RegisterOnly`，`Active`/`HandleBack` 供系统返回使用）；`UI/Tablet/Apps/TabletSettingsAppUI.Account.cs` 是设置里的账号中心（改昵称、头像、改密码、短信重置）。剧情接入：`Resources/Scripts/prologue_02_day0.json` 的 `special` 条目 `TABLET_SETUP` 由 `VNManager.ShowTabletSetup` 处理，向导打开期间 `tabletSetupOpen` 拦截点击、键盘和自动播放。`GameMainUI.OverlayHost` 是向导等全屏覆盖层的宿主。见 [平板 HyperOS 说明](TABLET_HYPEROS_PAD_SUPER_ISLAND.md)。

2026-10-28：`NotesTabletTaskLifecycle` 在任务回收、关闭时调用 `TabletNotesAppUI.ReleaseTaskView` 解除静态控件引用；任务快照仍负责草稿恢复。

2026-10-28 PR #7：`GameMainUI` 子页返回移除完整窗口，批量关闭清理任务引用，壳层模糊重采样在隐藏后等待帧结束；详见 `TABLET_SYSTEM_SHELL.md`。

2026-10-28 PR #7 平板审查修正：`TabletNotificationStorage` 失败后只读；最近任务隔离键盘焦点；RDA/归途前台重建数据；图鉴重建状态与视图分离；高斯模糊 shader 位于 `Resources/UI/TabletGaussianBlur.shader`。见 `TABLET_SYSTEM_SHELL.md`。

2026-10-27 平板：`GameMainUI`、`TabletEdgeGesture`、`TabletTaskSession` 提供系统导航、页面栈、快照与任务生命周期；计算器引擎保存在任务 AppState，回收视图时解除事件订阅。`TabletLocalBackupService` 在写入前拒绝不完整 V2 快照及固定键映射。见 [平板壳层](TABLET_SYSTEM_SHELL.md) 和 [PR7 修复记录](PR7_REVIEW_REPAIR.md)。

2026-10-26 PR #6：同步main既有牵引退档/灯光面板防穿透/停机回中立修复，扩展NF5KSimulationReview和NF5KContextInteractionReview实际Play回归。见[审查修复与验证](PR6_REVIEW_REPAIR.md)。

2026-10-26 ATO V2：`CabAtoControllerV2`共用有限候选预测并切换三目标；`AtoRouteTask`保存相对起点/限速/时刻，`CabManualControlIntent`处理真实操作接管。研究检查点封装v2、暂停落盘恢复、精确环境与Tick调度已验；冻结失配实验仍有失败。详见[研究结果](../research/ato_v2_results.md)及[接口记录](ATO_V2_IMPLEMENTATION.md)。

2026-10-25 ATO第二版开始：`CabAtoCheckpoint`为冻结V1控制器提供精确兼容侧车；研究适配器新增完整检查点/暂停，物理适配器新增恢复通知与预验证。见[第二版实施记录](ATO_V2_IMPLEMENTATION.md)，路线/三模式状态按该记录后续验证。

2026-10-25研究指标：`research/ato/Program.cs`新增观测队列与冻结压力协议执行，`analyze_stress.py`核对配对、哈希与调控代价；未变更游戏控制器/内核。见[压力测试](../research/stress_metrics_review.md)。

2026-10-25研究后续：`CabAtoController`暴露切换惩罚/最短驻留参数，Unity适配器默认0.5秒；`research/ato/heldout-protocol-v1.json`冻结首次留出工况，`analyze.py`核对配对、哈希和实际切换间隔。见[本轮结果](../research/switching_and_holdout_review.md)。

2026-10-25研究原型：`Cab/Research/CabAtoController`为独立离散预测/有效响应估计核心，`CabAtoResearchDriver`通过`CabSimulationDriver.BeforeSimulationStep`每5步发送既有驾驶命令；人工接管与联锁保留。`NF5KAtoResearchReview`生成独立场景并做真实Play验收，`research/ato`保存开发对照。见[实现与限制](ATO_RESEARCH_IMPLEMENTATION.md)，未完成留出测试或实车标定。

2026-10-26 历史审核修正：新局调用监管 `ResetState` 清除旧持久化；日结公告在面板重建后追加，快照使用监管结算后的新 Day 并记录离散档位；VN 进度条回退不降低已解锁上限，VNExitData 员工数据注入 CrewManager；音乐切歌保存目标 deck 引用。政治/老化趋势仅绘制缓存档位阶梯，不绘制连续压力值。
2026-10-22动漫3D细节：`NF5KAnimeDetailPass`为四门补充随动五金、全车导水沿并收敛主车漆细噪点；从既有生成入口调用，独立BatchBuild同步四个检查场景并执行门扇/驾驶回归。视觉基线为双像素VN、动漫3D、硬核机制，见[细节轮次说明](NF5K_ANIME_DETAIL_PASS.md)。
2026-10-22走行部运动：`CabReviewTrack`提供独立检查线路；`CabRailMotion`只读后端有符号位移，驱动轮对转角、车体/转向架循迹及有限悬挂表现；`CabRailReviewViews`提供跟随视角。`NF5KRailMotionReview`生成CabRailMotionReview并验证直线/曲线/倒车/制动；原静态场景保留。不是轮轨接触力求解器，见[运动说明](NF5K_RAIL_MOTION.md)。
2026-10-22钢轮分层修正：`NF5KWheelGeometry`外侧辐板改连续弧面；`NF5KWheelSteelFinish`统一非接触区基础材质，积尘按局部分布；`NF5KBogieDetailReview`出图临时增加双侧补光和中性反射围场，不改变保存的车灯。见[走行部说明](NF5K_BOGIE_REFINEMENT.md)。
2026-10-22钢轮实拍精修：`NF5KWheelGeometry`提供带圆角的V3共享轮体和截面采样；`NF5KWheelSteelFinish`按截面位置生成克制的细锈与磨亮带；`NF5KWheelTrackReview`替换现有轮网格并扫描截面验证支承。参考图存于`中转站/NF5K_Wheel_References/`，见[走行部说明](NF5K_BOGIE_REFINEMENT.md)。
2026-10-22轮轨与使用痕迹：`NF5KWheelTrackReview`保存三份检查场景的静态支承轨、降低的轨下地面和保留登车基准的轨旁走道，核对8轮踏面接触与轮缘净空；`NF5KWheelSteelFinish`沿截面分配磨亮带/氧化肩部/积尘；`NF5KBoardingAudit`优先采用走道顶面。检查轨不属于线路后端，见[走行部复核](NF5K_BOGIE_REFINEMENT.md)。
2026-10-22钢轮表面：`NF5KWheelSteelFinish`分离踏面与氧化辐板的颜色、金属度/光滑度和细法线纹理；`NF5KRunningGear.WheelUV`改用截面累计弧长展开并生成切线，消除圆柱面UV退化。轮体几何保持不变。见[走行部复核](NF5K_BOGIE_REFINEMENT.md)。
2026-10-22登车/轮体复核：`NF5KBoardingAudit`检查四级梯两侧靴子/抬脚与扶手距离，输出JSON和临时比例人偶；`NF5KAccessLadder`改四级、外移圆管扶手并清理旧磨耗条碰撞体，`NF5KSurfaceFinish`停止重建旧装饰。`NF5KRunningGear`采用18点凹形轮体截面，细节见[走行部复核](NF5K_BOGIE_REFINEMENT.md)。收纳、桥板及站台联锁仍未实现。
2026-10-21走行部灰色系：`NF5KRunningGearFinish`分配灰绿漆架/浅灰轴箱/暖灰设备材质；钢轮改用截面硬肩法线网格。`NF5KAccessLadder`生成开口格栅、六角螺栓/垫圈与12块反光片，`Assets/Shaders/CabRetroreflective.shader`提供受光方向回归近似；`NF5KReflectorReview`独立验证关灯与不同照射角。见[转向架细化](NF5K_BOGIE_REFINEMENT.md)。
2026-10-21梯子/钢轮修正：`NF5KAccessLadder.BuildSide`由车体持续生成入口和转向架独立更新入口共用，构建固定板、托臂、斜撑及踏步连接；`NF5KRunningGear.FinishWheelMaterials/WheelUV`提供轮辐板/踏面分区及同心加工纹理，`NF5KIndustrialFinish.Build`收尾复用以防旧材质覆盖。见[NF5K转向架细化](NF5K_BOGIE_REFINEMENT.md)。
2026-10-21转向架精修：`NF5KRunningGear`补轴箱导向、弹簧承座与弧形踏面闸瓦，将电机/齿轮箱移到非旋转驱动组；`NF5KIndustrialFinish.FinishRunningGear`补钢构小倒角。`NF5KBogieDetailReview`更新三份既有审阅场景并出柔光近景，不重建驾驶台。见[转向架细化](NF5K_BOGIE_REFINEMENT.md)。
2026-10-21场景交互首版：`CabContextInteraction`接管模拟审阅场景的聚焦、近邻提示、多动作、InputAction改键与首次设置/状态引导；`CabStartupPointer`在其存在时停用旧逐帧输入，保留射线验证接口。`NF5KContextInteractionReview`验证绑定切换与设置输入隔离。规格见[场景交互与驾驶教学](../../参考资料/系统/场景交互与驾驶教学设计.md)。小黄鼠委托、全局快捷键冲突管理和完整线路教学尚未实现。
驾驶台联锁补充：`CabContextInteraction`拦截照明审阅面板的鼠标区域，并允许停机后将换向器退回空档；`CabEngineState.SetThrottle`允许在牵引闭锁期间减档，增档仍受启机、供风、制动及停放制动约束。见[NF5K驾驶交互](NF5K_DRIVING_INTERACTION.md)。
2026-10-21驾驶交互：`CabDrivingTarget`通过`CabStartupPointer`射线分发牵引手轮、大小闸及换向手柄动作；`NF5KDrivingInteractionSetup`由`NF5KSimulationReview.Prepare`在模拟审阅场景中安装网格碰撞体与校准转轴。操作沿用CabEngineState联锁，F2隐藏测试面板。见[NF5K驾驶交互](NF5K_DRIVING_INTERACTION.md)。

NF-5K全车工业材质：`NF5KIndustrialFinish.Build`在SurfaceFinish后应用区域漆面、独立橡胶、玻璃预乘反射及毫米级倒角，保留BoxCollider体积；专用贴图/倒角网格保存于`NF5KBodyMeshes`。`CabInteriorBlockoutSetup`增加分层天光、主光软阴影、弱补光和独立审阅地面，默认仍保存闭门场景。

NF-5K门窗专项：`NF5KReferenceBody.GlazedOpening`统一封板/压边/密封/玻璃/回口；`RakedZ/Shoulder`连接倾斜风挡与车壳；驾驶侧窗安装基准外移、客室窗间与门后过渡面闭合。渲染新增`door_window_junction_view.png`，独立门扇控制和扫掠检查保留。

NF-5K侧门：运行组件`CabSideDoor`提供开度与锁舌退入，编辑器`NF5KDoorReview`检查4门扫掠；`NF5KReferenceBody`切分门洞并将连续腰带挂在门扇上，`NF5KLivery`按字牌名称持久化独立粗体车型标识。0721属于沙能载具，NF-5K车队编号未指定。`CabInteriorBlockoutSetup`保存闭门场景，并另渲染开门预览。门控输入/牵引联锁仍未接。

NF-5K材质：`NF5KSurfaceFinish.Build`在场景保存前补UV、生成Paint/Metal微表面纹理与Soft_Studio_Environment立方体，调整漆面/金属/玻璃材质并补紧固件及踏步磨耗。入口仍`CabInteriorBlockoutSetup.BatchBuild`；纹理与环境资源持久保存至`NF5KBodyMeshes`，未新增运行时依赖或物理玻璃模型。

NF-5K涂装纠偏：`FrontChevron`降低中心并加深弧线，`BuildNoseDetails`补奶油色下裙围带；`NF5KLivery.PetalMesh/Flower/Branch`使用共享缺口花瓣、细蕊与枝条构图替代圆片散点。生成入口及整车/轮对接线不变。

NF-5K完整车体候选：`NF5KReferenceBody`延长至z=17.5并封闭后端；`NF5KRunningGear`生成2组双轴动力转向架及持久车轮截面/螺旋弹簧网格，`ValidateReload`检查2架/4轴/8轮及后贯通门；`NF5KLivery`生成樱花、旗帜及几何车号，字牌使用普通深度测试，避免默认TextMesh透视显示。仍是静态模型，不接轮轨/驱动仿真。见[NF-5K结构基线](NF5K_HEADCAR_LAYOUT.md)最新条目。

NF-5K前脸第二轮：`NF5KReferenceBody.BuildNoseDetails`生成内收下裙、通风口、翼徽与车钩预留包络，`Cylinder`生成圆筒顶灯及压圈；侧门补固定门框。车钩暂无运动/受力功能。

2026-10-21：驾驶客运头车外壳由`Assets/Editor/NF5KReferenceBody.cs`生成圆弧肩部、拱顶、圆角窗框及钢门/扶手/登车梯，入口仍为`CabInteriorBlockoutSetup.BatchBuild`；持久网格位于`Assets/Models/Cab/NF5KBodyMeshes/`，新增外观参考视角。设计推定与未完成项见[NF-5K结构基线](NF5K_HEADCAR_LAYOUT.md)。

驾驶客运合造头车灰模：`CabInteriorBlockoutSetup.BatchBuild`生成CabInteriorBlockout场景，左侧单台、侧门/前风挡、顶棚占位、客室隔门与三排客席首段。用户明确NF-5K头车内含客运空间，撤销“18 m短机车内双司机室”试排；另一端随整列编组安排。权威说明见 [NF-5K结构基线](NF5K_HEADCAR_LAYOUT.md)。

主台启动鼠标链：`CabStartupClickTarget`按Key/FuelPump/Start/Stop派发，`CabStartupPointer`使用Input System鼠标和限定层Physics射线；主台编辑器构建安装StartupControlsWithoutKey并绑定同一CabEngineState。左键插钥匙/转主控/开关/启动停机，右键拔钥匙。完整驾驶室/后端/线路/场景路线见 [仿真实施路线](LOCOMOTIVE_SIMULATION_ROADMAP.md)，这些扩展尚未实现。

启动组件：`build_startup_controls.py`生成with_key/without_key/key_only GLB与FBX；`CabStartupAssetSetup.BatchBuild`生成带钥匙、空锁与独立MasterKey三预制体。`CabStartupControls`提供插拔/旋转/燃油泵/启动停机接口与状态灯，显式绑定CabEngineState；局部联锁非全局发动机守卫，鼠标射线及背包尚未接。见启动组件任务。

机油压力表：`build_oil_pressure_gauge.py`生成0–1 MPa窄框表；`CabOilPressureGauge.cs`读取OilPressureMpa。主台构建加入OilPressure标定节点和运行组件，301点校验世界位置、异常/超量程及停机状态。主体PBR纹理由build_console_body.py生成到Textures/MainConsole，统一导出URP。见油压表任务。

主体第三版在 `build_console_body.py` 中分离Short系列制动阀部件安装位置，并增加辅助控制/铭牌几何；审计断言双阀主轴平面间距>0.20 m。完整性与各国参考见 [设备核对](CAB_EQUIPMENT_COMPLETENESS.md)，新增按钮/换向柄/警示镜片尚未实现交互驱动。

主体第二版仍由 `build_console_body.py` 生成：`prism` 挤出非矩形控制台截面与台面轮廓，连续壳体替代左右桌柜；渲染/FBX/Unity重建流程及资源路径不变。具体结构变更见主体任务第二版条目。

主驾驶台试装入口：`tools/cab_reference/build_console_body.py`，原生导出 `export_main_console_unity.py`，Unity编辑器入口 `CabMainConsoleAssetSetup.BatchBuild`。输出MainConsoleStudy预制体与CabMainConsoleReview场景；电流/转速/风压/水温共用一个CabEngineState，油温/均衡风缸缺失，控制件尚未交互绑定。参见[主体试装任务](dispatch/orders/CODEX-CAB-MAIN-CONSOLE-20261020.md)。

温度表Unity入口：`Assets/Editor/CabTemperatureAssetSetup.cs`，运行组件 `Assets/Scripts/Cab/CabTemperatureGauge.cs`；原生资源 `UnityTemperatureGauges`、预制体 `TemperatureGaugesFinal.prefab`、场景 `CabTemperatureReview.unity`。各表读取共享配置，水温接WaterTempCelsius、油温缺失标无效，保留原值及量程/红区状态；后端热模拟未实现。最终源/预览及验证边界见温度表任务。

最新温度配置：`Assets/Resources/Cab/temperature_instrument_profile.json`，模型脚本读取水温40–120/油温50–150 ℃及各自红区；41/21刻度基线与各361行程点检查。后端计划见 [热管理设计](CAB_THERMAL_SIMULATION_DESIGN.md)，尚未替换CabEngineState旧水温公式；未新增油温运行信号。

温度表科学校核入口：`tools/cab_reference/refine_temperature_gauges.py`，输出 `Assets/Models/Cab/water_oil_temperature_gauges_refined.glb` 及温度表目录内审计/源文件/柔光预览；各361行程点和31刻度基线检查。油温信号及Unity接线尚未实现，参见温度表任务。

柴油机转速表最终美术稿：`Assets/Models/Cab/diesel_tachometer_final.glb`，入口`tools/cab_reference/finalize_diesel_tachometer.py`。0–1500 r/min设计选型、50细分/250数字，31条刻度基线与361位置包络检查；旧漆/发黑钢/玻璃分材质，凹式三触点接头加定位口。内部表芯及电气接口仍未考证，尚未接Unity；现有EngineRpm范围需另校准。见[定稿说明](dispatch/orders/CODEX-CAB-TACHOMETER-20261020.md)。

压力表Unity接线：`Assets/Scripts/Cab/CabDuplexPressureGauges.cs`读取三路现有风压，四针独立、缺失均衡风缸信号回零停放并标无效；入口`Assets/Editor/CabPressureGaugeAssetSetup.cs`，预制体`Assets/Resources/Cab/DuplexPressureGaugesFinal.prefab`，验收场景`Assets/Scenes/CabPressureGaugeReview.unity`。四针各361位置/异常输入/状态刷新随导入核验。下一件柴油机转速表首版`Assets/Models/Cab/diesel_tachometer_study.glb`，入口`tools/cab_reference/build_diesel_tachometer.py`，0–1500 r/min候选、黑色指示端，尚未接Unity；见[转速表任务](dispatch/orders/CODEX-CAB-TACHOMETER-20261020.md)。

双针空气压力表组最终美术稿：`Assets/Models/Cab/duplex_air_gauges_final.glb`，入口`tools/cab_reference/finalize_duplex_air_gauges.py`。发黑钢压圈/漆壳/玻璃分材质，独立内轴与黑针外套、背面通道标识；四针各361位置径向检查，四孔口中心/壁面射线复核，77网格/52931三角面。量程和针色仍是设计选型，均衡风缸信号缺失，尚未接Unity。见[最终稿说明](dispatch/orders/CODEX-CAB-PRESSURE-20261020.md)。

双针空气压力表组首版：`Assets/Models/Cab/duplex_air_gauges_study.glb`，入口`tools/cab_reference/build_duplex_air_gauges.py`；两只模块、四个独立指针节点、背面四只开孔接口。总风/制动缸候选0–1600 kPa，列车管/均衡风缸候选0–1000 kPa；量程及针色为设计选型，均衡风缸信号尚未实现，未接Unity。见[压力表任务](dispatch/orders/CODEX-CAB-PRESSURE-20261020.md)。

电流表Unity接口：`Assets/Scripts/Cab/CabLinearCurrentGauge.cs`读取显式绑定的`CabEngineState.TractionCurrentAmps`，支持0–1500 A弧形指示、超量程/无效输入标志。导入入口`Assets/Editor/CabLinearGaugeAssetSetup.cs`，FBX/PBR资源在`Assets/Models/Cab/UnityLinearGauge`，预制体`Assets/Resources/Cab/LinearCurrentGaugeFinal.prefab`及验收场景`Assets/Scenes/CabLinearGaugeReview.unity`；单体已绑定，尚未组装主3D操纵台。301位置/转角及状态绑定检查随导入执行。下一批组件与信号缺口见[东风4组件计划](DF4_CAB_COMPONENT_PLAN.md)。

长条电流表最终美术稿：`Assets/Models/Cab/linear_gauge_final.glb`，入口 `tools/cab_reference/finalize_linear_gauge.py`；23网格、6151三角面，独立指示节点，最终贴图 `Assets/Models/Cab/Textures/LinearGaugeFinal/`。0–1500 A直流选型及301位置几何检查继承前版，旧漆/缎面钢/玻璃材质分离；原车用途、量程、测量接口与电磁驱动未确认，尚未接Unity。见[任务定稿说明](dispatch/orders/CODEX-CAB-LINEAR-GAUGE-20261020.md)。

长条仪表最新候选：`Assets/Models/Cab/linear_gauge_calibrated.glb`，入口 `tools/cab_reference/upgrade_linear_scale.py`。0–1500 A直流刻度为自主选型，50 A细分/250 A数字，弧长刻度与运动映射一致；301位置窗口包络及数字边界检查通过。螺钉改在压框上下实体边。原车用途/量程、表芯、分流器接口仍未确认，未接Unity；详见[模块任务](dispatch/orders/CODEX-CAB-LINEAR-GAUGE-20261020.md)。

长条仪表当前候选：`Assets/Models/Cab/linear_gauge_raised_bezel.glb`，入口 `tools/cab_reference/refine_linear_bezel.py`。导槽与右向刻度共用基线，新增随弧形窗口开孔的凸起压框与嵌入玻璃；上端螺钉避让压框。14网格、5502三角面，尚未接Unity，内部机构仍属自主设计候选。预览、尺寸及验证范围见[模块任务](dispatch/orders/CODEX-CAB-LINEAR-GAUGE-20261020.md)。

长条仪表自主机构候选：`linear_gauge_mechanism_refined.glb`，入口`tools/cab_reference/design_linear_indicator.py`。刻线朝右、宽红指示端、独立玻璃；弧形导轨/连接杆/指示件按101个位置验证尖端可达与窗口包络。并非原车机构考证，驱动力/摩擦/全装配碰撞未验收，未接Unity。见模块任务。

窄长仪表弧线方向已按用户纠正为向左（-0.006米视觉弓高），连续圆弧配合法向刻线，同名`linear_gauge_curved_refined.glb`与预览已更新；曲率仍未考证，同类Jewell/Tsuruga资料见模块任务。

窄长仪表近照弧线版：`Assets/Models/Cab/linear_gauge_curved_refined.glb`，入口`tools/cab_reference/curve_linear_gauge.py`；刻度板/玻璃轮廓/窗框开口/刻线同步改弧线，外壳保持直线。弓高与机构未考证，未接Unity，见[模块任务](dispatch/orders/CODEX-CAB-LINEAR-GAUGE-20261020.md)。

窄长仪表单模块细化：`Assets/Models/Cab/linear_gauge_photo_refined.glb`，入口`tools/cab_reference/refine_linear_gauge.py`，真实凹窗、薄玻璃、旧漆PBR；撤销滑块机构假定，独立指示件仅作视觉占位。量程/单位/机构待核实，未接Unity，见[模块任务](dispatch/orders/CODEX-CAB-LINEAR-GAUGE-20261020.md)。

速度表Unity接入验证完成：`Assets/Resources/Cab/SpeedometerFinal.prefab`及`Assets/Scenes/CabSpeedometerReview.unity`已生成，批处理成功退出，31个Renderer，约0.18×0.19×0.12米；未接主驾驶台实际速度读数。下一件长条电气仪表单模块灰模已生成。

速度表Unity导入入口`Assets/Editor/CabSpeedometerAssetSetup.cs`，原生FBX/贴图在`Assets/Models/Cab/UnitySpeedometer`，目标预制体`Assets/Resources/Cab/SpeedometerFinal.prefab`，玻璃使用URP透明近似。下一个长条电气仪表已生成单只灰模`linear_gauge_photo_blockout.glb`，机构/范围未核实，见[模块任务](dispatch/orders/CODEX-CAB-LINEAR-GAUGE-20261020.md)。

速度表最终美术稿：`Assets/Models/Cab/speedometer_final.glb`，入口`tools/cab_reference/finalize_speedometer.py`；保留后仰/收分轮廓与金属旧漆材质，补装配细节、合并静态打印层，独立指针保留。背部细节为用户授权设计，尺寸/型号未考证，未接Unity，见[速度表任务](dispatch/orders/CODEX-CAB-SPEEDOMETER-20261019.md)。

速度表箱体轮廓候选：`Assets/Models/Cab/speedometer_tapered_refined.glb`，入口`tools/cab_reference/reshape_speedometer.py`，前面框总成小幅后仰、后壳收分、底脚收薄；7度为视觉估计，并非原车型号考证。新增侧视预览，未接Unity。见[速度表任务](dispatch/orders/CODEX-CAB-SPEEDOMETER-20261019.md)。

速度表去塑料感候选：`Assets/Models/Cab/speedometer_metal_refined.glb`，入口`tools/cab_reference/polish_speedometer.py`；区分旧漆壳/缎面金属板/发黑钢圈，收薄刻线与黄色中心，新增独立保护玻璃。透射材质未来需单独转换Unity，未接场景。见[速度表任务](dispatch/orders/CODEX-CAB-SPEEDOMETER-20261019.md)。

2026-10-20速度表细化：`Assets/Models/Cab/speedometer_photo_refined.glb`，入口`tools/cab_reference/refine_speedometer.py`，补旧金属前面板/螺钉/几何数字/单位与尖细指针，深灰绿哑光漆壳。量程与尺寸仍为原图视觉估计，同类Hasler资料只作对照；未接Unity。见[速度表任务](dispatch/orders/CODEX-CAB-SPEEDOMETER-20261019.md)。

Unity制动阀资源已导入：`Assets/Resources/Cab/BrakeValvesWithHandles.prefab`、`BrakeValvesWithoutHandles.prefab`及`Assets/Scenes/CabComponentReview.unity`，URP材质/原生FBX位于`Assets/Models/Cab/UnityBrake`；编辑器入口`Assets/Editor/CabBrakeAssetSetup.cs`。Unity执行成功，有柄57个Renderer，约0.19×0.22×0.24米；未接主驾驶台交互。下一组件`speedometer_photo_blockout.glb`首版外形已生成，见[速度表任务](dispatch/orders/CODEX-CAB-SPEEDOMETER-20261019.md)。

制动阀最终美术资产：`Assets/Models/Cab/brake_valves_final_without_handles.glb` / `brake_valves_final_with_handles.glb`，复现入口`tools/cab_reference/finalize_brake.py`。最终连接改为方形传动端/方孔轮毂、轴肩承托垫片、轴向螺钉及头下垫片；统一暖银灰哑光配色。作为游戏美术设计定稿，非真实制动机构工程认证，未接Unity。源、预览和限制见[任务记录](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀原厂参考质感版：`Assets/Models/Cab/brake_valves_reference_without_handles.glb` / `brake_valves_reference_with_handles.glb`；入口`tools/cab_reference/polish_brake_reference.py`，对照H-6剖面图与S-6实物插图优化小闸握头/颈部，并区分哑光铸壳、加工银面、旧钢及黑色握柄。国外同类结构仅供比较，未确认原车型号，未接Unity，见[任务记录](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀连接设计双版本：`Assets/Models/Cab/brake_valves_connection_without_handles.glb` / `brake_valves_connection_with_handles.glb`，入口`tools/cab_reference/engineer_brake_connection.py`。槽壁/双凸块传扭、轴向螺钉防脱，大/小闸把分形并分设展示角，短阀圆盘扩大24%；属于用户授权的模型设计，非实车型号复原，未做载荷/全行程或Unity验收。见[任务记录](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀哑光双版本：`Assets/Models/Cab/brake_valves_without_handles.glb`（42网格/18084三角面）与`brake_valves_with_handles.glb`（48网格/22556三角面），各6张内嵌图，入口`tools/cab_reference/build_brake_variants.py`。上版圆孔/侧开槽已撤回；当前浅矩形接口和可拆闸把仍为未考证候选，未接Unity。中英文参考与边界见[任务记录](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀卡槽材质版：`Assets/Models/Cab/brake_valves_photo_slotted.glb`，42网格、6张内嵌PBR图，外露轴新增真实切削凹座/卡槽/竖槽，材质改为粗糙银灰铸件和旧钢材；入口`tools/cab_reference/finish_brake_slots.py`。槽尺寸及背面槽数仍为照片估计，未接Unity，见[任务记录](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀近照细化：`Assets/Models/Cab/brake_valves_photo_detailed.glb`，生成入口`tools/cab_reference/detail_brake.py`；按用户近照加宽壳体并补铸造筋/法兰凸耳，保留独立轴，制动手柄外形待核实。仍为候选，见[任务记录](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀银灰候选：`Assets/Models/Cab/brake_valves_photo_refined.glb`，25网格/14888三角面、6张内嵌PBR图；修复两处装配空隙，生成入口`tools/cab_reference/refine_brake.py`。仍是照片估计，未定稿/未接Unity，见[制动阀任务](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

制动阀首版灰模：`Assets/Models/Cab/brake_valves_photo_blockout.glb`，25网格/14888三角面，包含高低两组立式阀体与独立轴节点；生成入口`tools/cab_reference/build_brake_gray.py`，源与预览在`tools/cab_reference/brake_review/`。具体型号、尺寸与细部仍为待核实占位，未接Unity。见[制动阀任务](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

下一组件制动阀：已通过`tools/cab_reference/inspect_brake.py`检查旧`jz7_brake_valve.glb`（单网格327864三角面），外形与原图左侧银色立式阀组不符，保留旧件；新模型尚未生成，型号待核对。见[制动阀任务](dispatch/orders/CODEX-CAB-BRAKE-20261019.md)。

控制器美术定稿：`Assets/Models/Cab/controller_handwheel_final.glb`，保留17网格/20628三角面/7个可动子件，增加克制磨亮、擦痕与边缘积灰，12张内嵌PBR图；复现入口`tools/cab_reference/finalize_controller.py`，源与预览位于`tools/cab_reference/controller_review/`。未接入Unity，三辐与工程尺寸仍未经考证。详见[控制器记录](dispatch/orders/CODEX-CAB-CONTROLLER-20261019.md)。

控制器黑漆候选：`Assets/Models/Cab/controller_handwheel_refined.glb`，17网格/20628三角面，12张内嵌PBR图；生成入口`tools/cab_reference/refine_controller.py`，保留分件旋转节点与原灰模，未接入Unity。形体尺寸和三辐仍为待考证估计，详见控制器建模记录。

控制器灰模第二版：暂保留三辐，将手轮旋转节点降低0.012米，轮毂减薄并缩小，同步调整固定轴与中心盖；尺寸仍为照片估计，交付路径不变，未接入Unity。详见下方控制器建模记录。

2026-10-19 驾驶台下一件：新增controller_handwheel_blockout.glb分件灰模（17网格、11412三角面），可动轮缘/轮毂/暂定三辐归Handwheel_Pivot，底板及轴座固定。原throttle_controller.glb外形不符，保留未替换；具体型号、辐条布局与行程待核实，未接入Unity交互。见[控制器建模记录](dispatch/orders/CODEX-CAB-CONTROLLER-20261019.md)。

> 每个脚本的职责、依赖关系、修改影响范围。供 AI 代理快速定位代码。

> **2026-10-18 静态核对**：`Assets/Scripts` 为 99 个 C# 文件。下图表示入口关系，新增核心模块见下表；存在调用链不等于运行验收通过。具体风险见 [审查回执](dispatch/orders/CODEX-AUDIT-20261018.md)。

| 模块 | 定位入口 | 当前接线 / 限制 |
|---|---|---|
| 世界生成 | `WorldGen/WorldGenerator.cs`、`WorldSeedData.cs`、`WorldInitializer.cs` | 生成/注入 API 已有；新游戏只写 seedCode，经营入口却读 seedId，正常路径需整合 |
| 区域解锁 | `WorldGen/RegionUnlockManager.cs` | `GameData.AdvanceDay` 调用 DailyCheck；剧情/科技门槛仍有 TODO，依赖种子初始化 |
| 模板叙事 | `Narrative/NarrativeEngine.cs`、`WorldAnalyzer.cs`、`StoryEvaluator.cs`、`TemplateFiller.cs`、`NarrativeRhythm.cs` | 每日结算末尾检查并分发；部分效果、VN 与临时订单消费尚未接入 |
| 政治/老化 | `GameData.cs`、`Systems/RegulatoryEventSystem.cs` | 新局清除旧监管持久化；监管档位在法定程序节点迁移，破产触发后立即保存 |
| 趋势看板 | `UI/TabletTrendDashboardUI.cs`、`UI/Tablet/Apps/TabletRDAAppUI.cs` | 政治/老化曲线使用快照中的离散档位阶梯；连续量不得映射到图形位置 |
| 人事 | `CrewManager.cs`、`Core/FluctuationEngine.cs` | VNExitData 核心技能与疲劳先注入，随后日结更新成长/疲劳；工资先计算 |
| 订单 | `OrderManager.cs` | CompleteOrder 累计 pendingDailyIncome；DailySettle 返回并清零，GameData 统一入账 |
| 登录服务 | `Core/Auth/UserAuthService.cs`、`LoginManager.cs` | 独立认证服务已存在，但大型登录 UI 类仍未完成拆分 |
| 驾驶台 | `Cab/CabConsoleUI.cs`、`CabEngineState.cs`、`Cab3DSceneController.cs`、`CabPalette.cs` | 已有状态机、UI 和 3D 控制；当前工作区存在未提交修改，本轮未改动 |

2026-10-19 模型补充：旧 `Assets/Models/Cab/piano_switches_8gang.glb` 实为10键。当前十键候选为凸形实心块体（视觉估计底长0.0255、宽0.0064、高0.0107），上缘前后各内收0.0025、棱线倒角0.00030/5段；整体仍±22°，端面收口独立调整，安装轴下移后高点约0.0066。压框内侧采用与端面匹配的退让斜面，外轮廓覆盖完整桌面安装孔。逐三角形校验带倒角键体与膨胀0.00015的真实凸压框实体不相交，输出 frame_clearance_check.json；仅验证当前两种摆放，未验收中间动画行程。结构/参数仍为照片对照假设。另有 alignment_check.json、正面/俯视/侧视检查图及final_material_reference.png参考视角预览。未替换旧模型、未接入运行场景。任务与交付见 [琴键建模记录](dispatch/orders/CODEX-CAB-SWITCHES-20261019.md)。

主结算顺序：收入/订单/成本/补贴 → 人事日更 → 净收入及策略效果 → 老化/政治连续量 → 随机事件/沙能 → 月账与日快照 → Day++ / 区域检查 / 教程 → RefreshBoards → 监管及破产程序 → 模板叙事。后置效果可能未进入先前快照与日变化，修复前不能宣称所有口径一致。

---

## 一、类依赖图

```
LoginManager ──────────→ TitleScreen ──────────→ NewGameSetupUI
  │                       │ 依赖:                   │ 依赖:
  │ 依赖:                  │  UIDocument            │  UIDocument
  │  Resources/*.png      │  VideoPlayer           │  GameConfig
  │  PlayerPrefs          │  Resources/UI/         │
  │  auth.json            │  LoginManager          │
  │                       │  NewGameSetupUI        │
  │                       │  StoryArchiveProgress  │
  │                       ▼                        │
  │                  VN_Test (VNManager + .Input/.Overlays/.Archive/.Presentation) │
  │                    │ 依赖:                      │
  │                    │  JSONParser                │
  │                    │  DialogueBox (+ .Localization/.Presentation) │
  │                    │  BackgroundManager         │
  │                    │  CharacterSpriteManager    │
  │                    │  VNBacklog (+ .Scrollbar/.Textures) │
  │                    │  VNSaveSystem              │
  │                    │  VNSaveLoadUI              │
  │                    │  VNUIHelpers               │
  │                    │  FullScreenNews            │
  │                    │  VNAudioManager            │
  │                    │  GameConfig                │
  │                    │                            │
  │                    ▼                            │
  │              StationSlice_V1                     │
  │              [RuntimeInitializeOnLoadMethod]    │
  │              RailRevivalRuntimeBootstrap        │
  │                    │ 构建 UI 布局               │
  │                    ▼                            │
  │              UIManager ───── GameData ──── EventManager
  │                 │            │                  │ 依赖:
  │                 │            │ 依赖:             │  Resources/events.json
  │                 │            │  GameConfig      │
  │                 │            │  EventManager    │
  │                 │            │  SandRivalManager│
  │                 │            │  TutorialManager │
  │                 │            │                  │
  │                 ├── ButtonController           │
  │                 ├── VisualAssetBinder          │
  │                 ├── AudioManager               │
  │                 │                              │
  │                 ▼                              ▼
  │          OrderManager ──── CrewManager ──── SandRivalManager
  │             │                 │                  │
  │             │ 依赖:           │ 依赖:             │ 依赖: 无
  │             │  Resources/    │  Resources/       │ (纯数据)
  │             │  orders.json   │  (无外部资源)      │
  │             │  GameData      │                   │
  │             │                 │                   │
  │             ▼                 ▼                   ▼
  │          TutorialManager   AchievementManager
  │             │                 │
  │             │ 依赖:           │ 依赖:
  │             │  GameData       │  GameData
  │             │  AudioManager   │
  └─────────────┴─────────────────┘
```

---

## 二、静态类 vs MonoBehaviours

### 静态类（无 GameObject，全局访问）
| 类 | 访问方式 | 初始化时机 |
|----|----------|-----------|
| `GameData` | `GameData.XXX` | AdvanceDay 调 InitializeIfNeeded；VN 入口 ApplyVNExitData 调 InitializeSubsystems 并标记 initialized |
| `CrewManager` | `CrewManager.XXX` | GameData.InitializeSubsystems 调 Initialize |
| `EventManager` | `EventManager.XXX` | `GameData.InitializeIfNeeded()` 中调用 |
| `SandRivalManager` | `SandRivalManager.XXX` | 同上 |
| `OrderManager` | `OrderManager.XXX` | GameData.InitializeSubsystems 调 Initialize；每日由 DailySettle 推进 |
| `Narrative.NarrativeEngine` | `NarrativeEngine.XXX` | CheckForEvent 懒初始化；新局清理完整性待核验 |
| `RegulatoryEventSystem` | 完整命名空间或 using | 新局 `ResetState` 删除监管持久化；`Initialize`/`RestoreFromSave` 用于恢复既有状态 |

### 单例
| 类 | Instance | 创建时机 |
|----|----------|----------|
| `VNManager` | `VNManager.Instance` | VN_Test 场景中 Awake() |
| `VNAudioManager` | `VNAudioManager.Instance` | VNManager.Awake() 创建 |
| `AudioManager` | `AudioManager.Instance` | Bootstrap 创建 |
| `MusicCloudSyncEngine` | `MusicCloudSyncEngine.Instance` | 随身听多源聚合与云端流媒体服务（单例） |
| `TutorialManager` | `TutorialManager.Instance` | 场景中挂载 |

---

## 三、关键修改路径

### 3.1 要改经济系统参数
```
GameData.cs (常量)           ← 直接改
  ↓
GameConfig.cs (PlayerPrefs)  ← 运行时改
```

初始趋势必须走创世核种子；修改结算入口还需核对 OrderManager、人事日更、监管程序、叙事后置效果和槽位存档。公式与已知差异见 `DAILY_SETTLEMENT_FORMULAS.md` §七，不能据上述常量入口绕过种子初值规则。

### 3.2 要加新的 VN 剧本
```
1. 创建 Resources/Scripts/prologue_XX_xxx.json（所有 d 条目必须带合法 t 字段如 n/d/thought/loc/cg/special，禁填 s="NAR"）
2. 在上一本最后一句改 nextScript 指向新剧本，并在 VNManager.GetEpisodeTitle / StoryArchiveCatalog 同步章节名
3. 或修改 VNManager.Start() 中的默认启动剧本
4. 修改后必跑 python tools/vn/audit_final_text.py 与 python tools/vn/audit_prologue_flow.py，并按需重跑 tools/vn/export_prologue_source_tsv.py
```
- **VN BGM 驻留与尾奏（`VNAudioManager`）**：顺序切场默认受 `1800` 字最短驻留约束；从非人声曲切入 `VocalBgms`（含 `sleepers`）或从白噪音 `AmbientBgms`（`ambient_nature` / `train_ambient`）切出时豁免该门槛；`prologue_10_transition` 执行 `TRANSITION_TO_GAMEPLAY` 切入平板探索时若正播人声终曲，调用 `LetCurrentBgmFinishNaturally()` 关闭循环让余下尾奏自然响完后再释放。

### 3.3 要加新的随机事件
```
1. 编辑 Resources/events.json
2. 按格式添加事件模板
3. EventManager 自动加载
```

### 3.4 要加新的订单类型
```
1. 编辑 Resources/orders.json
2. 按格式添加订单模板
3. OrderManager 自动加载
```

### 3.5 要改 UI 布局
```
StationSlice_V1 → RailRevivalRuntimeBootstrap.cs (560行)
  → LayoutRootPanels() 控制面板位置
  → EnsureUi() 控制所有 UI 元素创建
  → 所有 UI 用代码创建（没有预制体）
```

### 3.6 要改 VN 对话框与术语系统 (DialogueBox.cs & Terms.json)
```
VN/DialogueBox.cs (1,061行) — BuildUI()、ShowDialogue()、TermClickSystem
  → 术语悬浮交互：默认不交互时不显示下划线，鼠标悬停时基线动态高亮下划线，移出消失
  → 术语弹出卡片（Bottom Dock）：正下方展开、单人词典释义+角色头像框展示，弹性盒排版防御（防图鉴按钮被挤飞）
  → 术语词库：Resources/Terms.json（全篇 65 条核心工业术语，覆盖动力总成、机车空气制动、工务保线等，346处高亮）
  → 样式：Resources/UI/VN/DialogueBox.uss
```

### 3.7 要改 VN 对话回顾与铁道滚动条 (VNBacklog*.cs)
```
VN/VNBacklog.cs（主面板与条目） + VN/VNBacklog.Scrollbar.cs（铁道滚动条与动效） + VN/VNBacklog.Textures.cs（静态缓存程序化纹理） + VN/VNUIHelpers.cs（公共边框/圆角/点击拦截辅助）
  → 有色半透明背景：MakeBacklogWashiTex() 128×128 双线性平铺（静态缓存 + HideAndDontSave），包含造纸横向经纬丝、32px菱形方格暗纹、悬浮金箔/沙能微斑；透光度 65%，底层场景/立绘清晰可见
  → 顶部渐隐与磨砂：MakeBacklogFadeMaskTex()（静态缓存 + HideAndDontSave）与 Resources/UI/frosted.uss，暖沙褐过渡
  → 第一阶段（驻留景）：道砟平齐轨顶(top=0)防遮挡、列车加长至104px、完备段(200px)内自由拖拽并就地停驻（Park）、无反弹拖影
  → 第二阶段（正常滚动）：SbThumbHeight() 上下文自适应弹性缩放（最高达轨长70%）、拦截原生大刻度步进、16ms动量指数阻尼平滑滑行(* 0.88f)
  → 条目排版：暖木纹姓名横向缎带、高反差象牙白台词、柔和缩进旁白、纤细暖金分割线、黑底金边圆角「跳转」药丸按钮
```

### 3.8 要改标题界面
```
TitleScreen.cs — 使用 UI Toolkit
  → 布局在 Resources/UI/TitleScreen.uxml
  → 样式在 Resources/UI/TitleScreenStyles.uss
  → PanelSettings 在 Resources/UI/TitleScreenPanelSettings.asset
```

### 3.9 3D 世界的随身平板 (Tablet UI & Apps)

雾峰走廊经 `AtoLineLauncher` 运行，`HeldTablet` 和 `GameMainUI.Overlay` 提供设备入口与全屏世界绘制门控。平板前台保留可见世界画质，并跳过视野外无投影的地物批次和不可见镜面反射。笔记在任务前台刷新最近一份站房日报，计算器历史随任务引擎恢复。平板根节点提供全局滚动条样式，应用可覆盖。见 [平板壳层](TABLET_SYSTEM_SHELL.md) 与 [3D 叠层](TABLET_3D_OVERLAY.md)。

2026-10-19 核对：下列播放器特性描述仅表示入口或代码存在。云端 Apple/SoundCloud 存在固定示例返回，网易云有模拟歌单兜底，B站有虚构凭据兜底；不能将其视为真实平台功能已验收。音效时间由 GameMainUI.Update 与窗口定时器重复推进的风险待修。详情见 [近期任务复核](dispatch/reports/20261019_codex_recent_tasks_review.md)。
```
GameMainUI.cs (Tablet OS Shell, ~2,000行)
  ├── TabletSuperIsland.cs (小米澎湃OS 超级岛 / 焦点通知：微胶囊态、大岛展开态、双岛分化，多 App 适配)
  ├── TabletShellView.cs (控制中心面板：双胶囊大卡、双纵向胶囊滑块、流体播控微件、磨砂状态栏把手)
  ├── TabletUIHelper.cs (HyperOS Tokens: 连续大圆角、亚克力磨砂、Squircle徽章色彩)
  ├── BuildFullScreenAppContainer: 彻底消除白色“狗皮膏药”，全面升级为 Folia-Major 暗黑视听沉浸容器（深墨黑 #14171C、亚克力毛玻璃顶栏、细黄铜金线高光、实体工业暗色微交互胶囊），所有平板 App 告别刺眼白框
  ├── BuildHudMusicCapsule: Folia 风格随身听 Mini 胶囊（位于状态栏时间右侧，未播放自动隐藏、仅播放中显现；微型黑胶旋转 + 曲名 + 极简播控）
  ├── TabletUIHelper.cs (色系定义/字体定义/统一样式卡片骨架)
  └── Assets/Scripts/UI/Tablet/Apps/
        ├── TabletReturnJourneyUI.cs   (归途：主线剧情时间轴/全幕回溯)
        ├── TabletMusicAppUI.cs        (随身听主壳：全屏沉浸视听舞台 + Spotify 架构 + Folia-Major 视听动效 · 单一明确状态机 s_currentView 路由分流彻底终结串台错位；内置 26 轨真实时长映射表杜绝写死 02:50；收藏视图采用复古车票空状态；私人磁带夹黄铜虚线框与Win32文件快捷导入；未解锁项绑定轻微抖动 Shake 与信标电报 Toast)
        ├── MusicSidebarNavView.cs     (随身听左侧导航栏：统一状态枚举 MusicViewId[Discover/Ost/Cloud/Favorites/LocalTape/RadioAuto/Scenery/Ambient]，上下半区播单均纳入单一高亮状态管理，左侧3px黄铜金光标、底部 FM-88 铁道铭牌)
        ├── MusicPlayerBarView.cs      (随身听专业三段式底部控制台：SDF亚像素抗锯齿无边框通透播控5键[纯矢量平滑渲染消灭方块错位]；细黄铜细轨+8px圆珠音量条[彻底去除粗白十字滑块]；百分比对齐进度轨；UpdateControlsState零GC局部复用更新)
        ├── MusicAlbumArtResolver.cs   (16-bit 像素实体工业复古封套与环境光色板解析：消灭塑料黄同心圆灾难、全量 26 首曲目专属世界观图元生成[站台/机车/云海/暴雪/沙能等]、左上角工务调频钢印与右下角黑胶防伪金箔印记、Folia风格自适应背景氛围光晕色彩提取)
        ├── MusicNowPlayingSidebarView.cs (随身听右侧视窗：140x140像素实体封套内嵌16段复古琥珀LED实时频谱条、flexGrow自适应歌词视窗、加粗高亮金黄歌词消除挤压粘连、标题右侧⛶展开全屏歌词按键、下一首队列预览卡片)
        ├── MusicAudioEffectsEngine.cs (随身听声音工程与调频滤镜引擎：Folia 平滑交叉淡入淡出 Crossfade + Wow & Flutter 磁带音调物理微晃 + 荒原电台调频质感拨钮[原声/机车/先民] + 停站自熄睡眠定时器)
        ├── MusicPonderArchiveView.cs  (随身听 Ponder 深度叙事视窗：借鉴 Folia PonderFocusFrame，章节关键帧时间轴 Chapter Timeline + 先民工务局绝密留声档案下钻 + 点击节点跳播)
        ├── MusicVinylShelfView.cs     (随身听黑胶展架模式：借鉴 Folia Vinyl Wall，26 首原声化作工务调度室展架上的实体唱片盒，液态玻璃次表面晶体折射，未解锁精密机械挂锁徽章与已解锁金章)
        ├── MusicIconHelper.cs         (纯代码矢量与16-bit工业像素组件库：SDF抗锯齿矢量生成器[GetShuffleTexture/GetRepeatTexture/GetTrackNavTexture]、深炭黑工业内嵌输入框[StyleIndustrialTextField]、微呼吸LED状态指示灯[CreateLedIndicatorLamp]、紧凑胶囊徽章[CreateCompactPillBadge]、物理轻抖反馈[TriggerShakeFeedback]、Folia级液态玻璃卡片体系与真空管VU表盘)
        ├── LocalMusicFileImporter.cs  (本地音频一键多选导入桥接器：呼出Win32原生文件对话框并自动拷贝至CustomMusic)
        ├── MusicCloudSyncEngine.cs    (云端多源对齐引擎：全量支持Folia 4大阵营9大平台/协议[网易云扫码、B站音频、Spotify开放生态、QQ音乐绿钻、酷狗音乐KRC歌词、波点音乐极简流媒体、YouTube Music全球Remix、Navidrome/Subsonic私人NAS无损云、AMLL社区逐字歌词引擎及万能直链穿透]，所有平台表单全面升级为深炭黑工业风+琥珀金焦点反馈)
        ├── SimpleQrCodeGenerator.cs   (纯C#轻量级调频二维码矩阵生成器：脱机高对比度渲染 + 在线高清通道兜底)
        ├── TabletGalleryAppUI.cs      (相册：回忆画廊/全屏大图灯箱)
        ├── TabletSettingsAppUI.cs     (设置：24截图分类/媒姬百科入口/按键映射/开发者；旧「TIPS 术语图鉴」页已删除，`ShowTipsPage` 只跳转百科)
        ├── TabletRDAAppUI.cs          (RDA：调度助手/线路车况/五线态势胶囊入口/T304联动)
        ├── TabletWikiAppUI.cs         (媒姬百科界面：首页/关注/搜索/足迹/更多五个标签、词条页、VN 进入态「返回剧情」；2026-11 重做，取代旧图鉴)
        ├── TabletWikiData.cs          (媒姬百科数据层：合并 Resources/Wiki/wiki_articles.json 手写词条、Terms.json 术语、StoryArchiveCatalog 的章节/场景/CG/音乐目录)
        │     写作规则见 docs/for-ai/WIKI_WRITING_RULES.md（多人对话口吻、三拍结构、事实红线）
        ├── TabletWikiBlocks.cs        (媒姬百科正文块：图表、@draw 代码示意图、@talk 对话块)
        ├── TabletNotesAppUI.cs        (笔记与成就：分类栏、卡片/列表总览、详情、待办勾选、最近日报与超级岛置顶)
        └── TabletSystemToolsAppUI.cs  (系统工具集：Hero气象+水文量规/米家机车IoT遥测与超级岛挂载/文件管理多色分段条/图形拓扑铁道路线图/触觉圆角计算器等)
```

---

---

## 四、资源引用关系

### 4.1 Resources（运行时加载）
```
路径                              被谁加载
Resources/Scripts/*.json          JSONParser → VNManager
Resources/events.json             EventManager
Resources/orders.json             OrderManager
Resources/bg/*.png                BackgroundManager
Resources/characters/*.png        CharacterSpriteManager
Resources/bgm/*.ogg               VNAudioManager
Resources/sfx/*.ogg               VNAudioManager
Resources/Fonts/zpix              LoginManager, VNManager, DialogueBox 等
Resources/UI/Login/*.png          LoginManager
Resources/UI/TitleScreen*         TitleScreen
Resources/UI/VN/DialogueBox.uss   VNManager
Resources/Cursors/*.png           LoginManager, VNManager
```

### 4.2 PlayerPrefs 键值
```
Key                             类型          用途
VN_Save_{0-2}                   JSON string   VN 存档
SaveSlot_{0-2}                  JSON string   经营存档
RailGameConfig                  JSON string   游戏配置
VNExitData                      JSON string   VN→经营过渡
VN_AutoLoad                     int           自动加载标记
Username                        string        用户名
```

---

## 五、各场景必须的组件

### Login.unity
- `LoginManager` (脚本)
- 自动创建：Canvas, EventSystem, Camera, AudioSource

### TitleScreen.unity
- `UIDocument` (组件)
- `TitleScreen` (脚本)
- `VideoPlayer` (可选，视频背景)
- 自动创建：Camera, EventSystem, BGM AudioSource

### VN_Test.unity
- `VNManager` (脚本)
- `TutorialManager` (脚本，可选)
- 自动创建：Canvas (UI Toolkit), EventSystem, VNAudioManager

### StationSlice_V1.unity
- 无必需组件（Bootstrap 自动创建一切）
- 可选：`TrainPlaceholder_Legacy` / `TrainCandidate_01` / `Train`, `Ground` (Tilemap)

---

## 六、存档/读档路径

### VN 存档
```
VNManager 菜单 → 存档 → VNSaveLoadUI.OpenSavePanel()
  → VNSaveSystem.SaveGame(slot, scriptName, sceneIndex, dialogueIndex, bgName, bgmName)
  → PlayerPrefs.SetString("VN_Save_" + slot, JsonUtility.ToJson(data))
  → PlayerPrefs.Save()
```

### VN 读档
```
VNManager 菜单 → 读档 → VNSaveLoadUI.OpenLoadPanel()
  → VNSaveSystem.LoadGame(slot)
  → VNManager.LoadFromSave(data)
  → 恢复场景/背景/BGM/对话位置
```

### 自动加载（"继续运营"）
```
TitleScreen.OnContinue()
  → PlayerPrefs.SetInt("VN_AutoLoad", 1)
  → SceneManager.LoadScene("VN_Test")
  → VNManager.Start() 检测 VN_AutoLoad=1
  → LoadLatestSave() → 加载最近存档
```

### 经营存档
```
VNSaveSystem.SaveGameplayData(slotIndex) — 保存 Money/Trust/TrainCondition/Passengers/Day
VNSaveSystem.LoadGameplayData(slotIndex) — 恢复上述数据
```

**当前限制**：槽位 JSON 实际仅有 money、trust、trainCondition、expectedPassengers、day、carCount 六项。政治/老化与监管程序从全局 PlayerPrefs 恢复，种子、员工、订单待收入、叙事冷却及趋势历史未由该槽位保存。读取旧槽位可能混入当前全局状态；RestoreFromSave 未建立完整子系统/初始化状态。不要把上述方法描述为「完整世界存档」。

---

## 七、编辑器脚本

### 编辑器脚本（Assets/Editor/）
| 脚本 | 用途 |
|------|------|
| `FixSpriteImports.cs` | 修复精灵导入设置 |
| `SpriteImportFixer.cs` | 精灵导入修复 |
| `VNFinalSetup.cs` | VN 场景最终设置 |
| `TitleScreenSetup.cs` | 标题界面场景设置 |
| `CloudSeaSetup.cs` | 云海场景设置 |
| `RailRevivalMvpSetup.cs` | MVP 场景设置 |

---

## 八、常见问题排查

### 8.1 编译错误
```
Unity Editor 日志: C:\Users\Oe_Lee\AppData\Local\Unity\Editor\Editor.log
命令行验证: Unity.exe -quit -batchmode -projectPath "D:\Unity Project\RailwayRenaissance"
```

### 8.2 VN 剧本不显示
- 检查 `Resources/Scripts/{name}.json` 是否存在
- 检查 JSON 格式是否匹配 `ScriptData` 结构
- 检查 `VNManager.Start()` 中启动的剧本名

### 8.3 经营场景不显示 UI
- `RailRevivalRuntimeBootstrap` 需 `[RuntimeInitializeOnLoadMethod]`
- 检查 `StationSlice_V1` 是否在 Build Settings 中
- 检查 `Resources/UI/TitleScreenPanelSettings.asset` 是否存在

### 8.4 资源加载失败
- 所有资源必须放在 `Resources/` 目录下
- 路径名需匹配（`Resources/bg/lab` → `bg/lab` 无扩展名）
- 资源类型需匹配（`Resources.Load<Texture2D>` 读图片，`Resources.Load<AudioClip>` 读音频）

---

*本文档由 AI 代理于 2026-08-14 自动生成，修改代码后请同步更新。*
2026-10-20 最新接线：`CabDieselTachometer` 读取显式绑定的 `CabEngineState.EngineRpm`，`CabTachometerAssetSetup.BatchBuild` 生成 `DieselTachometerFinal.prefab` / `CabTachometerReview.unity`。301 点、异常输入、发动机启停与超量程通过；表显上限1500 r/min，保留原始输入和超量程标记，不改发动机物理。下一件 `build_temperature_gauges.py` 输出水温/油温双模块首版，油温独立信号缺失，尚未绑定。详见对应组件任务。



### 2026-10-21 ????????
???????????????????????????????????????6mm???????????????????NF-5K?????????`CabInteriorBlockoutSetup.Shot`?4200?3000????`NF5KReviewDownsample.shader`??????1400?1000?????????????????????SSAA??????????????????


### 2026-10-21 NF-5K????
`NF5KLivery.Text`??????????????????????????????5?????????125mm????????????????????????????????????????????????????????


### 2026-10-21 NF-5K exterior lighting
NF5KIndustrialFinish calls NF5KFrontLightingSetup, which binds CabExteriorLighting to CabEngineState. NF5KLightingReview verifies dark renders and NF5KLightingPlayReview verifies real Play Mode switching and cleanup. See [lighting specification](NF5K_EXTERIOR_LIGHTING.md).


### 2026-10-21 NF-5K front mechanical fittings
NF5KReferenceBody.BuildNoseDetails calls NF5KFrontMechanical.Build for cast coupler parts, support/draft-sill geometry, parked brake hose and skirt details. ValidateReload checks persistence and nominal hose clearance. See [mechanical specification and planned interior lighting](NF5K_FRONT_MECHANICAL.md).


### 2026-10-21 NF-5K interior lighting
CabInteriorLighting and NF5KInteriorLightingSetup add independent cab ceiling/task, dimmable instrument, two passenger zones and automatic emergency transfer from explicit normal/backup supply inputs. NF5KInteriorLightingReview checks renders and NF5KLightingPlayReview checks runtime. See [interior lighting specification](NF5K_INTERIOR_LIGHTING.md). Passenger interior remains a blockout; physical glass reflections and battery simulation are unverified.


### 2026-10-21 Cab lighting real-reference revision
Vossloh DE18 documents two ceiling lights, dimmable instruments/reading lights and access lighting. NF-5K now has 18 interior fixtures: two cab ceiling, independent driver/assistant task lights, two access footlights, two instrument lights, six passenger and four emergency. Normal, night and service views are rendered separately. New APIs: SetAssistantTask and SetAccess. See NF5K_INTERIOR_LIGHTING.md.


### 2026-10-21 Passenger interior fittings
NF5KPassengerInterior replaces passenger seat/wall blocks with 48 individual seats, supported luggage racks, framed inner windows, heater covers and vestibule details. Native rounded meshes and woven texture are persisted/shared. ValidateReload checks candidate aisle and reserved zones; NF5KDoorReview now includes new seat/rack colliders. See NF5K_PASSENGER_INTERIOR.md for references and unverified certification/interaction limits.
# NF5K lighting audit (2026-10-21)

`CabDiffuseFill` supplies smooth circuit-dependent diffuse SH to opaque interior receivers; approximation point-light bindings are culled from rendering. `CabInteriorReflections.RefreshIfChanged` refreshes diffuse coefficients before capturing reflection probes. See the audit for approximation limits.

`Assets/Scripts/Cab/CabInteriorReflections.cs` refreshes four local reflection probes on lighting-signature changes. `NF5KLightingRendererSetup` creates the probes; review capture refreshes them before screenshots. Reflection improves environmental specular response and does not implement diffuse GI.

`NF5KLightingRendererSetup.ConfigureSurfaces` separates approximate bounce from transparent surfaces through rendering layers and installs an isolated Neutral tone-map Volume. Review screenshots use HDR intermediate render targets before SDR PNG conversion.

Follow-up: renderer setup enables shared additional-light soft shadows; `CabInteriorLighting.Fixture.lowerBounce` binds floor-reflection fill to the same circuit and power/disable lifecycle as its parent fixture.

`Assets/Editor/NF5KLightingRendererSetup.cs` installs the camera-specific Forward+ renderer during `CabInteriorBlockoutSetup.Build`. See [NF5K_LIGHTING_AUDIT.md](NF5K_LIGHTING_AUDIT.md) for measured-render checks, reference sources and unresolved shadow/Gamma/GI limitations.
# Passenger seat clearance follow-up (2026-10-21)

`NF5KPassengerInterior.ValidateReload` now checks seat/wall-envelope clearance, floor grounding and seat intersections with window sills, lower liners and heater covers, in addition to aisle/vestibule checks. See `NF5K_PASSENGER_INTERIOR.md` for corrected dimensions.
# NF5K daylight and proportion review (2026-10-21)

`NF5KDaylightReview` measures reloaded geometry, generates `CabDaylightReview.unity` and captures three daylight lamp-off/on pairs. Runtime `CabDaylightEnvironment` provides the same presets in Chinese. See `NF5K_DAYLIGHT_REVIEW.md` for scene usage and approximation boundaries.
# NF5K cab fittings (2026-10-22)

Gauge/manual follow-up: `NF5KExtinguisherModel` adds a continuous-zone printed pressure dial, tapered pointer, rolled bezel and convex lens; `BuildManual` builds an adjacent readable manual in a fixed pocket. `CabSafetyEquipment.IsManual` exposes only reading, while the three removable items retain their existing path. Catalog and labels now use full Chinese/English pairs without the parenthetical classification label. See [NF5K_FIRE_MANUAL_AND_GAUGE.md](NF5K_FIRE_MANUAL_AND_GAUGE.md).

Formal equipment dossier: `CabSafetyCatalog` loads shared `safety_equipment_profile.json`; Python label generation reads the same manufacturer/model/specification fields. `CabContextInteraction` presents a scrollable modal dossier with Escape/close and background-input isolation, checked by `NF5KContextInteractionReview`. The fictional manufacturer is 白岳消防器材厂 and the product is 守安 BYF-23R; development limitations stay in documentation.

Extinguisher rebuild: `NF5KExtinguisherModel` replaces capsule bodies with a drawn-cylinder profile, separate valve/flat handles/gauge/pin/seal and a curved discharge hose. `build_extinguisher_label.py` produces a complete Chinese reference label mapped to a curved mesh. `CabSafetyEquipment` now opens/closes retaining bands and orients held bottles toward the player. See [NF5K_EXTINGUISHER_REFERENCE.md](NF5K_EXTINGUISHER_REFERENCE.md).

Safety follow-up: `CabSafetyEquipment` supplies inspection pickup/return for two extinguishers and one hammer via existing `CabContextInteraction`. `NF5KSafetyEquipmentReview` validates dock rays, menu choices, near-dock return and single-item/disable guards. The fittings generator adds Chinese identification plates and mount details. See [NF5K_SAFETY_INTERACTION.md](NF5K_SAFETY_INTERACTION.md); spraying and window breakage remain unimplemented.

Refinement: dedicated satin enamel/paper/safety materials, a 105 mm parking grip, mount/cover/legend details and proportioned clipboard. The same generator adds front/rear passenger fire-extinguisher models, front passage grab rails and a rear emergency-hammer mounting panel. Safety equipment remains static. Selected seat-envelope checks and parking mesh-ray/moving-command regressions are included; see the specification below.

`CabWorldLabel` binds dynamic font atlases to a depth-tested URP `CabWorldLabel.shader` through property blocks; font rebuilds refresh the binding, and physical labels are occluded by opaque cab walls.

`NF5KCabFittings` adds a driver-side parking selector and auxiliary shelf/radio/handset/map pockets in four whole-car review scenes. `CabDrivingTarget.ParkingBrake` feeds the existing simulation driver with stopped/zero-throttle guards; `CabContextInteraction` exposes held apply/release choices. Auxiliary equipment remains visual only. See [NF5K_CAB_FITTINGS.md](NF5K_CAB_FITTINGS.md).

# NF5K pneumatic equipment (2026-10-22)

`NF5KPneumaticEquipment.Apply` generates reservoirs, dryer/manifold, separate MR/BP/BC visual piping and eight sanding assemblies in all four review scenes. `CabFlexibleHose` follows body/bogie ports after `CabRailMotion`; `NF5KSimulationPlayReview` checks moved endpoints. This is visual equipment, without new pressure or sanding simulation. See [NF5K_PNEUMATIC_EQUIPMENT.md](NF5K_PNEUMATIC_EQUIPMENT.md).

# NF5K simulation backend (2026-10-21)

`CabSimulation.cs` is the pure 50Hz diesel-electric/air-brake/longitudinal kernel; `CabSimulationCodec.cs` preserves exact checkpoint scalars. `CabSimulationDriver` is an opt-in writer through `CabEngineState.UpdatePhysics`, projecting to existing gauges and lighting supply inputs. `NF5KSimulationReview` generates `CabSimulationReview.unity` and validates the kernel plus actual Play Mode. Legacy scenes keep the old physics path. See `NF5K_SIMULATION_BACKEND.md` for formulas, sources, candidate parameters and unimplemented systems.

## 音乐实际入口校正（2026-10-27）
GameMainUI.LaunchApp（音乐）经 TabletMusicAppUI.BuildMusicApp 进入 RailwayMusicTerminalView；MusicLibraryStore、MusicSessionDriver 与 MusicTimedText 分担本地持久化、统一播放推进和字幕解析。样式为 Resources/UI/MusicTerminal.uss。上文旧音乐条目列出的多平台全量支持不代表真实接入完成；云端保留配置入口，未接通同步明确返回失败，实际边界以 MUSIC_TERMINAL.md 和源码为准。歌词疑难片段保留未验证状态，不阻塞本轮 UI 验收。


## 2026-10-28 Windows体验验收进展
- Windows Player 按当前启用的 VN_Test、StationSlice_V1 场景构建至 tools/compile/music_windows_review_20261028，build.log 返回码0；使用本机已校验 Burst 1.8.30 tgz 路径，非可移植依赖方案。
- 新增UI Toolkit聚焦按钮和音量滑块方向键事件回归，keyboard-review.log 含 MUSIC_KEYBOARD_FOCUS_OK 和 MUSIC_REVIEW_OK；已有音乐入口/滚动条/播放交互检查一并通过。
- 实际独立程序界面、硬件听音、导入与重启恢复仍未执行；窗口动效和布局尚未完成新一轮精修，不能将构建通过等同整轮验收完成。原声含本地补齐的资源；场景入口与本机依赖按上述构建设置记录。

2026-10-28 队列体验修正：直接播放缺失或锁定条目前先检查可用性并提示，保留队列项；正常连播跳过逻辑不变。新增缺失文件界面回归，结果待确认。

2026-10-28 队列异步播放：直接播放的队列项仅在音频开始后移除；加载失败或取消时保留，加载期间队列变化则保守保留，防止误删重复曲目。常规连播保持原有跳过逻辑。待Unity运行回归。

开发版独立Player验收：MusicPlayerReviewBuild设置独立测试应用身份后构建，MusicPlayerRuntimeReview仅在开发版收到-music-player-review时进入真实平板音乐入口。测试结果与边界见MUSIC_TERMINAL.md。


独立Player首次运行入口/内存状态通过，但跨进程恢复失败；隔离LocalLow目录中File.Replace探针返回Access denied。开发版验收钩子改用测试包内独立review-state目录，应用身份仍独立，常规发布不启用；待重新构建及复验。

独立Player验收结果：music_player_isolated_review_v2实际调用平板音乐并跨进程读取隔离状态通过；使用开发版、独立应用身份和review-state目录，具体覆盖及未验项见MUSIC_TERMINAL.md。


独立Player v3额外验证模式、队列、歌单和按钮恢复播放；使用独立身份与review-state，结果及限制见MUSIC_TERMINAL.md。


独立Player验收新增1440×900曲库/详情与1024×768曲库/队列截图、紧凑播控边界及音量滑块居中检查；测试包隔离应用身份与数据，待构建及实际截图核验。

独立Player v4实际音乐入口、1024紧凑播控/音量滑块几何和跨进程按钮恢复播放通过；曲库截图可读。详情/队列截图捕获在入场动画期间，不能作为最终视觉验收；新增实时等待后复拍，待构建与核验。

多渠道当前能力及逐项验收入口见 MUSIC_CHANNEL_CAPABILITIES.md；旧引擎方法不代表新版已接通。

多来源标识基础：MusicSourceId保留旧原声ID和local:小写文件名，新增cloud:来源:曲目ID命名空间以防跨平台冲突；目前在线来源尚未接入共享曲库，待运行回归。

- 网易云开发桥接：`tools/music/netease-service/bridge.js` 使用标准输入输出调用依赖，不监听 HTTP；已接入 Unity 并完成匿名播放测试，真实账号与正式分发仍待验证。参见同目录 README。

- `NeteaseLocalBridge`：Unity 侧 Windows 子进程管理与 JSON 消息分发；处理服务缺失、退出、超时，不打印提供方输出。共用通信层已连接云端界面及播放器；真实账号登录和各来源的私人歌单仍待验证。

- 网易云曲目元数据保存在音乐状态 `cloudTracks`，使用 `cloud:netease:<id>`；通过 `NeteaseLocalBridge` 临时解析音频，复用既有播放器、收藏与队列。Windows 隔离测试包已验证匿名播放，真实账号及正式发行仍待验证。

- `LocalMusicFileImporter.ImportAudioFiles` 遇同名歌曲按文件内容判断重复；不同音频自动编号并保留同名字幕，不覆盖已存在的文件。

- `MusicLocalMetadata` 安全读取常见 MP3 ID3 曲名和作者；`RefreshLocal` 更新检索元数据，缺失或不支持的标签回退文件名。

- `MusicLyricsView` 可通过本机桥接请求网易云已有 LRC 和翻译；手动导入字幕优先，返回的时间数据原样解析。

- `MusicAlbumArtResolver` 对本地曲目优先读取同名 PNG/JPEG，刷新曲库时失效旧封面缓存；缺失或无效时使用铁路档案封套。

- `NeteaseLocalBridge.ForProvider` 为网易云、QQ、酷狗、波点、Subsonic 和 WebDAV 创建独立子进程；云端曲库用 `cloud:<provider>:<id>` 区分来源，QQ 路径为实验状态，真实账号验证待完成。

- 酷狗来源桥接在 `tools/music/kugou-service/bridge.js`，与网易云、QQ 使用独立子进程；曲目标识包含 hash 和专辑关联编号。登录及播放为实验状态。

- 本地 MP3 的 `MusicLocalMetadata` 还可读取普通 ID3 APIC 图片；`MusicAlbumArtResolver` 优先同名图片，再取嵌入图片，最后回退铁路档案封套。

- 波点桥接 `tools/music/bodian-service/bridge.js` 使用 Node 24+ 与 AGPL-3.0 上游；账号状态为本机会话，地区限制会停止自动连播。账号及播放仍需验证，发行前审查许可证及源码义务。

- `tools/music/subsonic-service/bridge.js` 实现 Subsonic 1.16.1 鉴权、搜索、歌单及临时音频地址；Unity 子进程只在内存持有认证，禁止远程明文 HTTP、跨服务器曲目误用和重定向。

- `tools/music/webdav-service/bridge.js` 支持 HTTPS WebDAV 的根目录及直接子目录音频，并限制根目录和重定向。授权头仅经私有进程管道发送给播放器，不写存档；真实服务仍待验证。

- 在线曲目 `coverUrl` 不参与存档；`MusicAlbumArtResolver.LoadRemoteCover` 异步读取 HTTPS 封面，歌词舞台在图片到达后重新取色，失败时保留铁路封套。

- `MusicLibrarySession.Advance` 自动跳过但保留不可用队列条目，成功开始后才消费匹配项；队列在加载期间变化则不误删。


- 音乐云端扫码：`RailwayMusicTerminalView.RenderCloud` 的 `music-cloud-qr-start`、`music-cloud-status`、`music-cloud-qr` 为开发验收定位点；`NeteaseMusicRuntimeReview` 增加点击后图片可见检查，2026-10-29 构建启动失败，尚未验收。

- 2026-10-29：v10 Windows 界面测试证实网易云二维码在实际 UI 中显示为 150×150；扫码和个人歌单尚未验收。扫码生成期间防重复触发，完成后滚动至二维码。


- 2026-10-29：Spotify 入口在 `RailwayMusicTerminalView.RenderCloud`，`NeteaseLocalBridge.ForProvider("spotify")` 启动 `tools/music/spotify-service/bridge.js`。后者基于保留 AGPL 许可证的 Folia 模块，PKCE/曲库/原生音频适配通过独立进程与仅回环音频服务连接 Unity；凭据只在内存。`MusicLibrarySession` 支持 `cloud:spotify:<22字符ID>`，Spotify HTTP 仅接受本机回环且禁用重定向。`MusicLyricsView` 读取来源已有逐行时间，不生成新时间轴。网易云补设备初始化与可失败的匿名刷新，非标准扫码状态明确报错。

- v12 测试构建改为 `BuildOptions.None` + `MUSIC_RUNTIME_REVIEW`，仅本次 BuildPlayer 附加定义，不修改项目全局符号；保留隔离入口并移除 Development 调试广播，Windows 运行验证通过。


- 2026-10-30：首页与统一搜索由 `RailwayMusicTerminalView.RenderHome/RenderSearch` 构建；曲目行共用 `AddTrackRow`，首页来源卡片直接选择顶部搜索或打开连接管理。`MusicCatalogSearch` 隔离在线搜索请求协调（350ms 视图防抖、每来源一个在途与最新待查词、60秒/24项缓存），视图代号保护过期响应。默认自动合并网易云与本应用已验证连接的来源，始终展示已收录匹配，并可手动筛选。匿名播放不等于账号登录；个人歌单仍走各来源验证。

- 2026-11-01 舞台样式系统：`MusicStageStyle.cs` 定义 `IStageStyle`、`StageContext`、`StageTuning`、`StageFonts` 与 `StageStyles` 注册表（luminous、partita、tilt、claddagh、cadenza、cappella、pendolo、still）；`MusicStageLyrics` 是宿主，`MusicStageWord` 是共享词动画。样式只读 `StageContext`，姿态是音频时钟的函数（暂停冻结、定位重建）。验证走 `RailwayMusicTerminalReview` 的压力测试（`StressStyles`），在 1120×700 与 1440×900 下断言字符在舞台内、词互不遮盖。独立实现，未复制 Folia（AGPL）源码。

- 2026-11-01 随身听拆分：`RailwayMusicTerminalView` 为 partial 类：`.Charts`（榜单页、热搜、搜索下拉与滚动提示）、`.Home`（筛选胶囊、封面快捷卡、大封面行）、`.Theme`（封面取色强调色，经 `MusicReactiveStageView.AccentFor`）、`.Replace`（在线曲目不可用时跨来源替换，`MusicLibrarySession.ReplaceTrack`）、`.Match`（本地歌曲匹配网易云歌词与封面，记录存于 `MusicLyricPreference.match*`）。`MusicCharts` 缓存网易云匿名榜单与热搜（`tools/music/netease-service/bridge.js` 新增 `toplists`、`hot_search`）；`MusicLyricFilter` 去除制作信息与版权行（`MusicLibraryState.lyricFilter/lyricFilterWords`）；`MusicAudioEffectsEngine` 的四档音色是真实信号链（`MusicLibraryState.toneMode`）。来自在线来源的文字一律 `enableRichText=false`。

- 自动来源：`NeteaseLocalBridge.HasSession/SessionChanged` 只反映本应用验证过的进程会话；`RenderSearch` 默认自动合并网易云与已连接来源，`RenderOnlineSearch` 分来源展示请求状态。`RenderHome` 同时显示接入与登录状态。

- 已连接来源页复用 `SessionUserId/SessionNickname` 的公开资料并自动读歌单；登录令牌仍仅在服务进程内。v17 实际 Windows 自动合并检查通过（私有服务使用 fixture）。


- 2026-10-30 Folia 内容页精修：`RenderHome/HomeSongs/HomeCloudLists/CollectionCard` 构建封面优先的首页与真实歌单内容，来源状态压缩成栏；`RenderCloud` 的账户设置折叠，已登录默认展示歌单墙与可播放列表。`ShowDetail` 按来源显示歌手/专辑/真实时长与原声信息，支持刷新和队列/收藏/歌单。`EnsureRemoteMetadata` 补 NetEase/Spotify 曲目信息，网易云在 Tick 中按最多50首批量请求；`MusicAlbumArtResolver` 支持失败冷却重试、HTTPS有限跳转、URL版本保护、512缩略图和歌单图片。公开专辑与时长可保存在原 v1 JSON 的可选字段，带签名URL不落盘。

### VN reading presentation (2026-11-03)

`VNManager.Presentation.cs` wires transport and optional Japanese atmosphere signals; `VNVoicePlayer.cs` validates locale/script audio catalogues against source and translation hashes. `DialogueBox.Presentation.cs` positions bookmark/replay/voice scrub controls. `VNRailwayArt.cs` draws 19 chapter route profiles and the train cursor. `VNViewportLayout` applies tablet hit sizes and safe areas. Design and evidence: [VN_READING_PRESENTATION.md](VN_READING_PRESENTATION.md).
2026-10-28 ATO V3：新增独立空间速度包络候选及 .NET 检查；三目标规划、控制接线和实验尚未实现，见 ATO_V3_IMPLEMENTATION.md。
2026-10-28 后续：V3 局部控制雏形已有单次内核运行；平稳和省气仍停在起点，未通过验收，详情见 ATO_V3_IMPLEMENTATION.md。
2026-10-28 V3进度：`AtoTrajectoryPlanner`、`CabAtoControllerV3`及研究封装v3接入独立场景；V2仍为默认。冻结配对实验和失败及个人参赛范围见 [V3研究记录](../research/ato_v3_results.md)。
2026-10-28 V3个人参赛准备：独立研究报告和事实底稿分别见 [V3研究记录](../research/ato_v3_results.md)、[个人参赛准备](../research/ato_v3_personal_entry.md)；学生实际贡献待按事实填写，实验含失败案例。
2026-10-29 进度反馈开发实验：仅在 `research/ato-v3/followup/` 的冻结源码副本中添加反馈并对照；已观察到普遍晚到，不接入游戏，见 [开发记录](../research/ato_schedule_feedback_development.md)。
2026-10-29 末端渐退反馈候选：隔离研究实验与新种子/工况冻结测试已运行；成功率未优于 V3，部分模式 jerk 和排气代理增加，未接入游戏，见同一开发记录。

2026-11-04 平板机车遥测通过 CabEngineState.ActiveInstance 获取启用的驾驶室。实例启用时注册，禁用时仅清理自己的引用。GameMainUI 使用此入口读取驾驶状态。

2026-11-04 ATO V3 恢复经 `CabAtoControllerV3.DecodeCheckpoint` 迁移历史版本 1 的状态字段。驱动的停车误差与路线遥测跟随 V3 任务，V2 路线开关关闭时仍可使用 V3 目标。

### 雾峰线 Phase 1（K-0+120 .. K8+200，8.32 km）3D 开放走廊（2026-11-28）

- **全线地形与 Blender 套件**：`tools/world_assets/build_wufeng_8km_topography.py` 导出 10 块 `2 km × 2 km` DEM/Splat 地形瓦片与 `Wufeng_8km_Alignment.json`；`tools/world_assets/build_wufeng_textures.py` 烘焙工务/站牌贴图；`tools/world_assets/build_wufeng_world_kit.py` 通过 Blender `5.2.2 LTS` 导出 39 个 `.fbx`（`u2b(x,y,z)=(-x,-z,y)`，尖角 `>35°` 自动 `split_edges`，单面标牌跳过 `recalc_face_normals`）。
- **运行时走廊组件**（`Assets/Scripts/World/`）：`RailwayCorridorAlignment`（36 段平纵断面、超高 `BankedRight/BankedUp` 与防脱轨 `ComputeLateralDynamics`）、`CorridorTrackMeshGenerator`（含 `K5+200` 涵顶护轨与道砟 `MeshCollider`）、`CorridorTerrainStreamer`（10 块地形邻接与距离切换）、`WorldHazardCollider`（225 处可破坏/实体路侧障碍元数据）、`PlatformClearanceVolume`、`SemaphoreSignal`、`LevelCrossingGate`、`StationClock`、`CorridorFreeWalkPreview`（存在 `CabEngineState` 自动让位）。
- **编辑器构建与自动验收**（`Assets/Editor/World/`）：`WufengWorldMaterials`、`WufengStationBuilder`、`WufengCorridorBuilder`、`WufengWorldReview.Batch`。Windows Unity `6000.6.9f1` 批处理通过 `STATIC_GEO_OK`、`PLAY_CONTROLLERS_OK` 与 10 张实机渲染审图（详情、边界与坐标契约见 `docs/for-ai/WUFENG_3D_CORRIDOR.md`）；与 Claude 列车联跑及脱轨/碰撞列车端接入、Android 实机与 Phase 2（`K8+200..K23`）待续。

雾峰车外五鼠第三人称通过 WufengCorridorTrainBridge 加载 World/Tuanzi。TuanziRigImport.Build 从已导入的 Meshy 蒙皮 FBX 烘焙测量站立网格，将预制体足底至耳尖校准为 0.24 m。CorridorMouseAvatar 按水平实速切换原生 Walking / Running，静止时轻微呼吸，离地保持腾空姿态。

CorridorMouseAvatar 根据着地状态边沿驱动起跳伸展与落地回弹，TuanziRigPlayReview.Batch 通过走廊 WalkWorld 输入验证起跳、落地与恢复。

团子车外动作由 CorridorMouseAvatar 复用 WorldCharacterMotionLibrary 的手脚时序、WorldTraversal 的落点规划与 CorridorProtagonist 的两节骨骼解算。WufengCorridorTrainBridge 使用五鼠尺度的胶囊和可翻攀范围。见雾峰走廊的团子动作记录。

车内五鼠第一人称的抓握视觉由 MouseToyInput.PresentGrip 送入 MousePaws，MouseGrip.GripPoint 提供随装置运动的锚点，MousePawHand 处理两节手指和肉垫。参见雾峰走廊文档的车内五鼠交互。

MousePawHand 为每根鼠爪手指生成连续双节蒙皮，MouseGrip.PinchGrip 将鼠厕布帘送入 MousePaws 的拇指对捏姿势。

团子第一人称鼠爪现使用 TuanziPawsBuild 从团子原模提取的左右蒙皮。MousePawHand 按原肩肘及肘腕骨长解算，交互在原几何上应用 Wrap / Pinch 变形。详见雾峰走廊。

MousePawHand 按源骨长解算并限制鼠爪肘腕活动，TuanziPawsBuild 在原模肘腕附近平滑骨权重。参见雾峰走廊的第一人称肘腕调校。

TuanziPawsBuild 新增手臂局部邻域平滑、三角面细分和肘部曲面蒙皮。MousePawHand 驱动原骨长与肘部曲面关节，详见雾峰走廊。

苏星柠手部（2026-12-15）由 tools/character_assets/bind_xingning_fingers.py 生成，XingningSetup.Build 写入 XingningHands。WorldActionWheel 调用 XingningHands.Play，WorldCharacterMotionLibrary 共享手势，逐指控制用 SetDigit。播放检查与预览见 CHARACTER_3D_PIPELINE.md。

2026-12-15 雾峰站前街。WufengStreetBuilder.Build 生成建筑和嵌套角色，WufengSite.Steps 调用 WufengStationStreet.Install。StationStreetReview.Batch 检查站台到实训间的步行路径。详见 WUFENG_3D_CORRIDOR.md。

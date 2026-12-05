# 总任务清单（自动任务先读这个）

更新：2026-11-23。目标：把 NF-5K 客舱夜景做到新干线参考的质感，再做驾驶室，有余力做站台（参考雾峰站）。世界观：铁路复兴，站名 雾峰/分水岭/茶山，青/奶白/红涂装，樱花；不是真实复兴号。

## 铁律（每次开工先看）
- 全部改动未提交；不提交、不开 PR，等用户说。不写署名行。
- 删除只走 Windows 回收站，先列清单经用户确认；`发行/`、`中转站/` 不碰；不用 git worktree。
- Unity 批处理串行：启动前 `tasklist | grep Unity.exe` 必须为空；用暂存目录的 `run.ps1 <类.方法> <日志名>`。流程：`AtoSaloonRelight.Batch` → `AtoLightReview.NightReview`，看 `tools/ato_track/review/night/*.png`（aisle / front_end / rear_end / low_up / wall / head_front / tray / holo）。
- 细节建模走 Blender 5.2（`tools/passenger/*.py`），不用 Unity 基础体拼。
- 不动：头枕巾广告图与品牌、2+2 座位布局与座位号体系、两节车配色是否统一（待用户裁决，不要擅自统一）。
- 与音乐/VN 会话共用项目：改共享资源（URP 资源、体积、.mat）前看 git status。

## 已完成（客舱）
行李舱可开合（`SaloonBinDoor` + 三张"行李舱"上推动作卡/侧）；`AtoHud`；两端墙面灯光开关板（灯光只在开关处控制）；推门动作卡；呼叫乘务长按卡。
拱形天花 + 凸起灯槽 + 双灯带夹圆环射灯；车顶外壳抬高；座椅头枕哑光；SSAO；封闭行李舱；座位号牌（窗柱）；出风口；端墙灭火器/SOS/线路图；信息屏；过道不锈钢镶边 + 暗红花纹地毯；灯光模式（标准/明亮/柔和/阅读/睡眠/应急）+ 亮度；悬浮面板 `SaloonHoloPanel`（两处光点，走近展开）；客舱漫步视角（按 6）。

## 待办（按顺序，做完勾掉）
### 1. 客舱光照收尾
- [x] 近处过曝：行李舱门/壁板已压（门板反照率 .80→.60，补光/灯组强度下调）；前景椅背白壳仍偏亮，待做
- [ ] 纵深衰减：远端不死黑、近端不死白
- [ ] 阅读灯光池；圆环射灯接 `CabInteriorLighting` 开关
  - 12/05 代码已写（未出图）：`AtoSaloonRelight` 每对座椅在行李架下沿加一盏无阴影小聚光 + 灯罩（`Saloon_Reading_*` / `Reading_Lens`，共 24 盏），挂到对应天花分区的 Fixture（`readingLights`/`readingEmitters`），`CabInteriorLighting` 只在"阅读"模式启用，其他模式直接关灯不占开销。待做：重跑 `AtoSaloonRelight.Batch` 出图，调 `readingIntensity`（现 .55）、角度 48°/24°、位置。
  - 圆环射灯：核实已接开关（`Downlight_Ring/Core` 在 k=0/k=3 Fixture 的 `extraEmitters` 里，随前/后区开关与模式走），只差 Play 模式里目视确认
- [ ] 接触阴影（SSAO 已有，评估烘焙 AO）；座椅脚下要有接触影
- [ ] 两端车厢色温/门材质逻辑（先问用户，不擅自统一）
- [ ] Play 模式帧率实测（约 30 盏灯 + 补光 + Bloom + SSAO）
  - 12/05 已备好：`SaloonPerfProbe.Run`（批处理，不加 -quit；或菜单 Tools/Ato/Saloon Perf Probe），夜间过道视角，按 标准/阅读/夜间 × 三档画质 × PC 2560x1440 / 平板 2560x1600 / 1920x1200 计时，再在平板分辨率逐项关阴影/SSAO/MSAA/后处理/补光，报告写到 `tools/ato_track/review/perf/saloon_perf.txt`。实际光源数：每个天花分区 11 盏（1 投影广角 + 2 洗墙 + 2 天花辉光 + 4 座椅补光 + 2 行李架补光）× 6 分区 ≈ 66 盏/节，不是 30。
  - 平板：`AtoRenderQuality` 在移动平台默认"流畅"档，渲染缩放上限 .75/.85/1，流畅档关掉点光/聚光阴影（地面烘焙 AO 保留）；`enableFrameTimingStats` 打开，平板上 F3 叠层能看到 GPU 时间。真机数据要打包到平板上用 F3 看

### 2. 客舱建模与材质（Blender）
- [ ] 座椅：圆球拉手、头枕巾做垂感（减薄、下沿外张）、单柱底座→悬臂/双脚、窗边外侧扶手
- [ ] 行李舱收口细节（对照参考图 32/35/33）
- [ ] 端墙设备柜门、案内图、贯通门显示屏精细化
- [ ] 去克隆：网兜内容逐排变化多数清空；头枕巾 2–3 种交替；2–3 张座椅放倒；个别座位放包/外套
- [ ] 材质：座椅布纹放大/加噪；地毯短绒感；地板压边
- [ ] 复古（朝鲜客车式）风格穿插，只用世界观内虚构徽记文字：木质壁板、窗帘（蕾丝/绒布）、黄铜件、搪瓷铭牌、褶边灯罩
- [ ] 窗外树木拉远 + 薄雾（`AtoSceneryBuilder.cs`，走廊最小 18 m）

### 3. 悬浮交互 UI（详见 `docs/holo-ui-plan.md`）
- [x] 通用 `HoloAction` 已做（客舱 SOS 长按卡）；待接车门、行李舱、驾驶室
- [ ] 准星悬浮标签（名称 + 手型），客舱设备 → 驾驶室
- [x] 贴边 HUD + 世界星标已做（`AtoHud.cs`：左上目标、右上下一站/速度/信号、屏幕边缘钳位的距离标记；默认目标=客舱灯光开关）。未做：右下罗盘、限速（CabEngineState 无该字段）；仅编译通过，未在运行模式看过
- [ ] 到站停车投影标记（轨道高亮）
- [ ] 对话选择卡（态度词 + 倒计时 + 带锁，锁挂现有旗标系统；先查旗标接口）
- [ ] 章节流程图卡（数据来自旗标/选择记录，只显示路径和漏项）

### 4. 驾驶室（客舱完成后；计划见 `docs/cab-polish-plan.md`）
- [ ] 开工前确认驾驶室用哪套模型/脚本、哪些来自 Blender、是否影响另一会话
- [x] 已做：前景两块大黑盒其实是仪表罩灯（`Instrument_Hood_Light_*`），已缩小并后移；红色急停蘑菇钮 + 铭牌（`CabPolish.Apply`，截图 `tools/ato_track/review/cab/`）
- [ ] 台面分层斜面、去掉前景两块大黑盒（余项：台面斜面分层、仪表罩/玻璃、电话、拨动开关排、磨损、夜间仪表照明）、仪表罩/玻璃/标签、电话听筒、红色紧急按钮、拨动开关排、磨损材质、夜间仪表照明、窗框遮阳

### 5. 站台（有余力再做，参考雾峰站）
- [x] 摸底结论（11/23）：雾峰村站是 2D 探索场景的美术主题（`docs/for-ai/EXPLORE_FIXTURES_AND_DISCOVERY.md` §11：春日樱花、红瓦站房、茶田、0 km 起点；机制"复兴磨损叠层"），3D 里目前只有 `Assets/Scenes/StationSlice_V1.unity` 和 AtoLine 场景的沿线布景，没有 3D 站台。3D 站台应按此主题做：红瓦站房 + 樱花 + 茶田背景，站名牌"雾峰"。待做：确认 StationSlice_V1 用途、站台高度/停车点与 NF-5K 门位对齐。
- [ ] （原条）先摸底：雾峰站现有场景/脚本/文档（`docs/for-ai/EXPLORE_FIXTURES_AND_DISCOVERY.md`、`ExploreReview.cs`、`AtoSceneryBuilder.cs`、探索场景），列出已有与缺项，写进本文件再动手
- [x] 已做（`Assets/Editor/WufengStation.cs`，方法 `WufengStation.Build`，幂等）：在现有 ATO 站台（s=900）旁加红瓦站房（歇山顶、窗、门、站名牌"雾峰 WUFENG"）、两块立式站名牌、长椅、路灯（点光源）、樱花树 14 棵、茶田垄。截图在 `tools/ato_track/review/station/`。仍待：站台与 NF-5K 门位对齐核对、夜景灯光、雨棚细化、Blender 精模
- [ ] （原条）站台与列车对位（高度、停车点、门位），站名牌/雨棚/座椅/时刻表/标线按雾峰站风格；夜景灯光沿用本方案的低强度 + 接触影原则
- [ ] 与 5 号以上悬浮 UI 的停车标/星标联动

### 6. 工程收尾
- [ ] `NF5KPassengerInterior.cs`、`NF5KReferenceBody.cs` 与新座椅/平天花/抬高车顶同步，避免重建回退
- [ ] 删除 `Assets/Editor/AtoSaloonProbe.cs`、`scratch/shinkansen_ref/t.jpg` 等无用物（回收站，先确认）
- [ ] 提交前审查共享资源改动（NF5KForwardPlus.asset、NF5KLightingVolume、大量 .mat）
- [ ] Notion 同步；提交/PR 等用户发话

## 验收（每批）
同机位出对比图（过道纵深 + 侧面窗列）；自查：近处无死白、座位号可读、座椅脚下有接触影、端墙设备齐、灯光模式切换正常、面板在夜景里可读。

## 相关文档
`docs/saloon-polish-plan.md`（客舱细表）· `docs/cab-polish-plan.md` · `docs/holo-ui-plan.md` · 桌面 `0721_Cabin_Night_Reference.md`（Drive 参考图链接与验收口径）

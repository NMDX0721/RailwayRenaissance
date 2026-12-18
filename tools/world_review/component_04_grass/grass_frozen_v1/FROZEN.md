# grass_frozen_v1 (2026-12-06)

草本植被组件冻结版。第二/三/四轮完整记录保留在上级目录（r02_*、r03_*、r04_*、r05_perf），本目录只放结论与回滚说明。

## 冻结内容
- Assets/Scripts/World/WufengGrassField.cs（实例化绘制、四分块 LOD、群落生态）
- Assets/Resources/Shaders/AnimeMeadow.shader / AnimeMeadow.mat
- Assets/Resources/Vegetation/WF_Grass_Kit.fbx（标准细节套件，由 tools/world_assets/build_wufeng_grass.py 生成）
- Assets/Models/Vegetation/WF_Grass_Micro.fbx：仅微观镜头评审用，不在 Resources，不被场景/预制体/运行时代码引用，不进构建
- Assets/Editor/World/WufengGrassReview.cs：评审工具（仅编辑器）
- 完整最终源码副本：../r04_final_source/

## 性能验收（r05_perf，编辑器 2560x1440 MSAA4，同机位/风相位/时间，r02/r03/r04 交替各 2 轮）
帧时间中位（ms，两轮）：
| 镜头 | r02 | r03 | r04 |
|---|---|---|---|
| 1_close | 20.9/19.3 | 19.5/19.3 | 19.6/19.3 |
| 2_mid | 40.9/36.2 | 36.8/36.2 | 37.1/36.8 |
| 3_low_backlit | 50.5/48.8 | 48.2/49.4 | 48.0/48.6 |
| 4_window | 36.1/34.0 | 34.6/34.9 | 34.7/34.9 |
| 5_dusk | 43.2/36.9 | 38.3/36.8 | 36.5/36.7 |
可见三角面：r04 比 r03 少 5–12%，与 r02 相差 +0.1% ~ +14%（近处 LOD0 更细）。
结论：r04 与 r02 帧时间在测量漂移（约 ±4 ms）之内，未见性能回退。
草开/关整帧差只是整帧 CPU 墙钟差，不是草的 CPU/GPU 耗时；GPU 耗时在编辑器批处理下不可得（FrameTimingManager 无数据）。
绘制调用数未写入 r05 报告；r04 的绘制调用见 ../r04_final/sequence_*.csv。
网格内存 3.3–3.7 MB，实例数据 8.5–13.3 MB（64 B/实例，常驻实例 13.5–21.3 万）。

## 闪烁（亚像素 0.25 px 新口径；仅同口径比较）
| 镜头 | r02 | r03 | r04 |
|---|---|---|---|
| 1_close | 0.53 | 0.42 | 0.43 |
| 2_mid | 3.39 | 3.39 | 3.41 |
| 3_low_backlit | 4.50 | 3.92 | 3.94 |
| 4_window | 5.06 | 4.61 | 4.61 |
| 5_dusk | 0.23 | 0.24 | 0.23 |
r03 与 r04 在新口径下无差别；逆光与窗外两镜头仍略高于 4%，列入后续专项。

## 回滚
- 回到第三轮：用 ../r03_b_source/ 中的 WufengGrassField.cs、AnimeMeadow.shader、WF_Grass_Kit.fbx 覆盖对应文件。
- 回到第二轮性能基线：用 ../r02_c_quarters_source/（评审工具所需的 ForceLod / Model.key 补丁见 r05 运行脚本）。
- 停用草本：WufengGrassField 组件 enabled=false 即回到旧 AnimeGrass 套件之外的无草状态。

## 提交说明
WufengGrassField.cs 在工作区里另含“启动加载进度”钩子（WufengSite.Gentle/Steps），属另一任务，未随本次提交；
提交的是去掉该钩子的版本（WufengGrassField.committed_nohook.cs）。

## 转交后续专项
- 三叶草、花瓣、花萼、叶脉精修，微距地面贴图 → 微观世界专项
- 黄昏地面偏暗 → 全局照明专项
- 真机驾驶、GPU 耗时、打包版性能、启动崩溃原因 → 综合性能专项

# TREE_RUNTIME_INTEGRATION — tree_frozen_v1 正式运行时接入

日期 2026-12-09。分支 feat/cab-drive-physics-20261203。**未提交、未推送。**

## 1. 接入内容
| 项 | 位置 | 说明 |
|---|---|---|
| 运行时乔木绘制 | `Assets/Scripts/World/WufengTreeR6.cs`（新） | 冻结 R6.1 young/mature/old × LOD0/1/2；逐株按屏幕占比选级（阈值 0.22/0.07/0.015），LOD0/1 投影、LOD2 不投影；龄级 B 方案 30/60/10（位置哈希，与评审相同）；缩放 = 冻结系数 k × Clamp(原缩放,0.8,1.2) |
| 资源包 | `Assets/Resources/Vegetation/WF_TreeR6_Kit.prefab`（新，由 `WufengTreeR6KitBuilder` 生成） | 只**引用**冻结 FBX 网格（R6 九个 + Meshy R3 三个 LOD）与 Meshy R5 材质，未改动它们 |
| 位置覆盖读取层 | `Assets/Scripts/World/WufengTreeOverrides.cs`（新） | 表 `Assets/Resources/World/WufengTreeOverrides.csv`（74 行，副本 `TREE_RUNTIME_OVERRIDES_v3.csv`） |
| 散布脚本接入点 | `Assets/Scripts/World/WufengGroundScatter.cs`（改，4 处小增量） | ① 字段 `treeR6`；② Start 里加载并换 Meshy 固定阔叶树；③ Draw 末尾 `DrawTreesR6`，DrawPatch 里跳过旧乔木；④ Scatter 里乔木最终矩阵生成后调用 `WufengTreeOverrides.Apply` |
| 评审/验收脚本 | `Assets/Editor/World/WufengTreePlacement.cs`（新） | 新增 R7_RT=1 正式路径模式、三角面几何检查 |

## 2. 回滚开关（相互独立）
- `TREE_R6=0`（或 `WufengTreeR6.Enabled=false`）→ 退回旧乔木绘制，Meshy 固定树也不替换（`TREE_R6_MESHY=0` 可单独关闭 Meshy 替换）。
- `TREE_OVR=0`（或 `WufengTreeOverrides.Enabled=false`）→ 不应用位置覆盖。
- 已验证：覆盖关闭时散布与未接入覆盖逐位一致（见 TREE_RUNTIME_CLEARANCE.csv 的 before 列与 `rt_off`）。

## 3. P0 保护
- 冻结 34 项 SHA256：全部一致（接入前后各核一次）。冻结 FBX、着色器、材质、生成器均未改动，未重新生成 FBX。
- `WufengGroundScatter.cs` 工作区原有其他会话的未提交改动（`GameMainUI.OverlayWorldCovered` 相关的绘制剔除，约 +12/−7 行）：位于 `Draw`/`DrawPatch` 的另一处，**未还原、未覆盖**；我的改动是在同文件的增量，与之无文本冲突。提交时该文件会同时带上两方改动，需要分开提交请先沟通。

## 4. 龄级映射核对（不是假设）
- 运行时（覆盖关闭）young/mature/old = 611/1302/215（28.7%/61.2%/10.1%），与评审 harness 的 611/1302/215 完全一致。
- 被移动的树沿用原位置的龄级（覆盖表 age 列）：运行时核对 74/74 一致，缩放一致，旋转/缩放矩阵一致。
- 冻结缩放系数运行时由 AgeMid/L0 高度算出，与冻结值一致（young 0.890 / mature 0.742 / old 0.879，评审日志同值）。

## 5. 覆盖机制的安全性核对
| 检查 | 结果 |
|---|---|
| 表项命中 | 74/74，重复键 0 |
| 非目标实例（2054 棵）位置/龄级/旋转/缩放 | 与未启用覆盖的 R6 散布完全一致，变化 0 |
| 随机序列 | 覆盖在生成**之后**套用于最终矩阵；`taken`/占位用原采样点，随机数序列不变 |
| 地面高度 | 重采样新位置的地形，保留原下沉量 `dy` |
| 碰撞占位 | 同步移动（`solids` 用移动后的 `at`） |
| 跨分块移动 | 5 棵移出原 48 m 分块，最多越出 1.68 m；分块包围盒外扩 6 m、R6 绘制按每株剔除，无影响 |
| 卸载/重新加载 | 线路开头 683 棵：卸载后重新生成逐位一致，0 不符，0 缺失 |
| 重启后确定性 | 两次独立启动的运行时实例/限界清单逐字节一致 |

## 6. 与前期结论的差异（必须说明）
前期（评审 harness，顶点级）给出 50→55 棵问题树。本次改用正式运行时矩阵 + **三角面级**检查后，发现长三角面（树干/粗枝）可在顶点都远离电线时穿过电线。共 35 棵不达标：34 棵三角面距电线不足 0.75 m（最小 0.001 m，其中 16 棵是已移动过的），1 棵离电杆仅 0.41 m（设定间距 0.5 m；此前问题集只判“落进杆包围盒”，没判间距）。已在同一授权（仅位置调整）内用三角面判据重新求解，覆盖表由 55 行变为 **74 行**（16 行重算、19 行新增）。未放宽任何标准。

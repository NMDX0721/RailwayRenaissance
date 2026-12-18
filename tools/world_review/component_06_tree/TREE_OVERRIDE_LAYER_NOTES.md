# 乔木位置覆盖读取层（准备阶段，未接入游戏）

- 覆盖表：`Assets/Resources/World/WufengTreeOverrides.csv`（55 行 = 原 50 + 补齐 5；副本 `placement/p8/placement_overrides_v2.csv`）。回滚：删除/清空该文件或保持 `Enabled=false`。
- 读取层：`Assets/Scripts/World/WufengTreeOverrides.cs`，默认 `Enabled=false`；未改 `WufengGroundScatter.cs`。
- 补齐 5 棵（线距 0.575–0.708 m）：各移动 0.5 m，线距 ≥0.75 m。
- 隔离验证（`placement/p9`，2128 棵）：开关关 0 变化；开关开 55/55 命中、非目标 0 变化、龄级全部取到、几何复核 0 失败（侵入限界 0，线距≥0.75 m 或无线，电杆/建筑 0）；平均位移 1.67 m，最大 6.50 m。
- 匹配约束：键为散布最终矩阵平移，x/z 四舍五入 0.1 m；游戏散布按格播种确定，覆盖在生成之后套用，不影响其他树的随机序列。
- 未做：散布脚本里的一行调用（正式接入）、R6 乔木尚未用于游戏、正式场景六机位重渲。

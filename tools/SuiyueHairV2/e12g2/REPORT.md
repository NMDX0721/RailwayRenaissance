# E1.2-G2 G2c 动态验证与几何风险验收

状态：实验完成，等待人工评审。正式 FBX / Prefab / 材质 / Shader / FaceController 未改，未动右眼、嘴、头发、耳朵，未做 Corrective BlendShape，未做 F3-B。

核心算法不变：`e_final = e_smooth × (1 − smoothstep(0.45, 0.92, b))`，b 为归一化 Blink。基线 F2，眨眼 T2，左眼。

## 证据类型（务必区分）

| 内容 | 来源 |
|---|---|
| 交叉三角统计 | 离线几何（F2 实验网格 3853 顶点 / 4986 三角，与 G1 同一三角集合；Blink 与 Wide 姿态对权重严格线性，G1 实测误差 0.0003 mm） |
| 外露可见性 | **Unity 完整身体网格**（234051 顶点，BakeMesh 蒙皮结果，MeshCollider 射线，15 个方向）；不再用裁剪补丁 |
| 真实渲染对比 | Unity 单帧渲染（真实材质，左眼，毛发关闭） |
| 动态日志与曲线 | **编辑模式下的控制器逻辑移植模拟**（公式与 `SuiyueFaceController.LateUpdate` 一致），不是 Play Mode 运行 |
| 视频 | Unity 逐权重渲染帧按模拟日志序列合成，**不是运行模式录屏**，我也没有实际播放审看，只用 ffmpeg 抽帧看过一帧 |

没做真 Play Mode 的原因：当前批处理路径是 `executeMethod` 方法返回即退出，不能驱动 LateUpdate 多帧；开 Play Mode 录屏需要占用编辑器会话，与其他会话共用工程，本轮没做。

## P0-1：中段 58 对新增交叉

扫描 Blink 75–95%（1% 步长）、Eye_Wide 请求 85，同一三角集合。详见 `pairs.json`、`pairs.py`。

| Blink | e_final | 纯 Blink | G0（Wide 直通） | G2c | G2c 相对纯 Blink 新增 | G2c 相对 G0 新增 | 相对 G0 已解决 |
|---|---|---|---|---|---|---|---|
| 75 | 25.3 | 129 | 72 | 72 | 0 | 0 | 0 |
| 79 | 15.9 | 153 | 88 | 136 | 48 | 48 | 0 |
| 80 | 13.8 | 172 | 90 | 109 | 20 | 20 | 1 |
| 85 | 5.1 | 161 | 94 | 174 | **58** | 81 | 1 |
| 88 | 1.7 | 166 | 103 | 180 | 42 | 78 | 1 |
| 90 | 0.45 | 174 | 108 | 174 | 0 | 67 | 1 |
| 92–95 | 0 | = 纯 Blink | | = 纯 Blink | 0 | | |

- 新增交叉在 Blink 76–89% 出现，峰值 85% 的 58 对（79% 为 48 对）。Blink ≥ 90% 时与纯 Blink 完全一致。
- 结构归属：全部是**主皮肤内的层间交叉**，没有一对涉及睫毛带、眼球盘、Backing 或眼皮线。85%：50 对为「皮肤片 6823（脸侧皮肤片）× 上眼睑岛 684」，5 对 × 岛 46，3 对 × 岛 46/684。79%：32 对 × 岛 62/684，16 对 × 岛 684。88%：18 对 × 岛 61/684，15 对 × 684，9 对 × 46。
- 这些交叉对在纯 Blink、G0 同一权重下**并不总是存在**（所以统计为「新增」），原因是 G2c 在该区间把上眼睑还拉着 5–25 的 Wide 提升量，与 Blink 正在下压的方向相反，皮肤层与脸侧皮肤片互相错位。它们不是原本就重叠的同色层的重现，而是中段短暂产生的新相交位置。
- 位置：85% 时 x −13…22、y −1.6…1.3、z −3…11 mm，沿上眼睑边缘与脸侧皮肤片。

**完整网格可见性（Unity）**：这些交叉点逐点射线检测，58/58 在至少 10 个方向上是外表面可见的（即交叉线暴露在外层）；纯 Blink 在同一权重同样有 97/161 点暴露，G0 为 42/94。所以「暴露」本身不是新现象。

**真实渲染对比（`boards/pairs_real_render_diff.jpg`）**：G2c 与纯 Blink 在 B80/85/88/90 的正面与外 45° 渲染中，皮肤区域差异像素（max 通道差 >30）为 0 或 1–5，全部差异（B85 正面 593 px，B88 235，B90 2）集中在睫毛带 / 眼睑边缘。`skin_diff.txt` 有逐项数字。没有看到外表面折痕、裂缝或轮廓变化。

结论：58 对是中段暂时的同色皮肤层交叉，Unity 渲染里不构成可见缺陷。我没有找到应报告为真实外表面缺陷的证据；没修改几何。局限：只做了正面、外 45°、近景三个机位，没做更多光线方向的细审。

## P0-2：动态运行验证（模拟）

`sim.py`、`dyn2.py`，日志在 `logs/*.csv`（列：t、dt、blink、req、smooth、final、jump），总表 `sim_summary.json`、`dyn2.json`。

模拟了：Eye_Wide 固定 0/50/85/100；闭眼过程中请求 0→85（rise35）；睁眼过程中 85→0（drop130）；中途取消 Surprised（cancel50）；连续两次眨眼（double，间隔 300 ms）；眨眼进行中再次触发（restart150，沿用现有控制器会重置计时的行为）；帧率 20/30/60/120 与不稳定帧间隔（8–100 ms 随机）。

| 检查项 | 结果 |
|---|---|
| final ≤ smoothed 恒成立 | 全部 45 个场景/帧率组合成立 |
| Blink ≥ 92 时 final Eye_Wide = 0 | 全部成立 |
| 事后恢复（final 回到平滑值） | 全部恢复；见下方说明 |
| 请求/平滑状态被协调污染 | 没有：协调结果只写入独立的 final 变量，不回写 request 与 smooth（模拟里 smooth 只由 request 与 Lerp 决定；各场景 smooth 的最终值与单纯平滑一致） |
| 完全闭合（b ≥ 99）帧数 | 60 fps 2–3 帧、120 fps 3 帧、30 fps 1 帧 |
| 低帧率丢闭合 | **20 fps 峰值只到 93，仅 1 帧 ≥ 92；不稳定帧间隔下峰值 95。T2 本身在 ≤ 20 fps 下就达不到 100，这是时间曲线采样问题，与 G2c 无关** |

「睁眼后 Wide 恢复延迟」：以 `dyn2.json` 的 `restore_after_peak_ms` 为准（从 Blink 峰值到 final 回到平滑值 95%，且 Blink < 45），为 67–102 ms，随帧率变化。

**需要注意的跳变**：协调会让眼睑单帧位移增加。同一帧率下上眼睑最大逐帧位移（Unity 蒙皮 F2 网格，线性模型）：

- 60 fps：G2c 10.2 mm，对比纯 Blink / G0 的 8.4 mm，约 **+22%**。
- 30 fps：13.3 vs 11.4 mm（+17%）；120 fps：5.5 vs 4.6 mm（+20%）；抖动帧：21.6 vs 19.7 mm（+10%）。
- 原因：Wide 在 85–92% 区间被压到 0，叠加在闭眼运动上，使该段眼睑下降得更快。这是 G2c 的设计行为（Wide 在 b 0.45–0.92 内淡出），但意味着眨眼早期闭合会略快。我没有判断这是否可见；曲线在 `boards/log_*_60fps.png` 与 `fps_compare_fix85.jpg`。
- rise35 场景（眨眼时才请求 Surprised）G2c 与 G0 完全一致（1.0 倍），因为此时平滑值还很小。

渲染与视频（Unity 逐帧渲染，G0 与 G2c 并排）：`boards/rise35_*`、`cancel50_*`、`double_*` 的 `normal_60fps.mp4` 与 `slow10x_60fps.mp4`。

## P1

**Eye_Wide 完整网格位移**（`fullmesh.txt`、`data/full_Wide100.bin`）：
- 整个身体网格 234051 顶点中，Eye_Wide 100 只移动 **1689 个顶点**，最大 2.51 mm，y −21.7…+24.6 mm。其中左眼一侧（x<60）1133，右眼一侧 556（右眼结构旧，不评价）。
- 与 Brow_Up（870 顶点，y 26–58）、Mouth_O（11452）、Mouth_A（10723）**重叠为 0**。与 Eye_Smile（372）重叠 209 顶点（眼下皮肤）。与 Blink 重叠 1611 顶点。
- 全局衰减只作用在 Eye_Wide 自己的权重上，不会碰眉、脸颊下部、嘴。Brow_Up/Mouth_O 照常运行。此前 45 mm 补丁外「未知」的部分已确认：补丁外没有 Eye_Wide 位移。
- Wide 的 78 个顶点不被 Blink 移动，远小于总量，影响可忽略。

**Eye_Smile / Mouth_A 基础回归**：Mouth_A 与 Wide 无重叠，G1 已验证 Mouth_A + Blink 与纯 Blink 完全一致，本轮未重复。Eye_Smile 与 Wide 有 209 顶点重叠，Smile+Blink 95–100 时 G1 已记录的 26–38 对层间交叉是既有缺陷，本轮没有改变。本轮没有重新渲染 Smile/Wide 组合。

**既有缺陷单独登记**（与 G2c 新增区分）：Eye_Wide 单独（Blink 0）已有可见层间交叉 13/18/25/27（Wide 50/75/85/100），G1 记录，本轮未处理。

**Happy 对自动眨眼的抑制**：现为 `currentEmotion != Happy` 的名称判断（Happy 期间不触发自动眨眼）。以后若要避免眼周形变冲突，更合理的依据是实际闭眼程度或 Eye_Smile 当前权重，而不是情绪名。本轮不改。

**覆盖脚本审计**：Assets 中没有动画、Controller、Prefab 含 `blendShape.Eye_Wide/Blink`。`SuiyueBlendShapeMirror` 只复制 `Mouth_` 前缀形态键。`CorridorProtagonist` 写的是另一个角色。没有找到其他脚本覆盖岁月最终权重。

## 验收清单

| 项 | 状态 |
|---|---|
| 睁眼保留 Eye_Wide | 满足（b < 0.45 时系数 1） |
| Blink ≥ 92% 时 final Eye_Wide = 0 | 满足 |
| 完全闭合与 F2 纯 Blink 一致 | 满足（95–100 交叉集合与纯 Blink 完全一致，几何同值） |
| 动态切换后恢复 | 满足（模拟） |
| 无新增明显可见几何缺陷 | 渲染未见；中段 76–89% 有 58 对暂时性层间交叉，同色，渲染无差异 |
| 非目标表情不受影响 | 位移不重叠（眉/嘴），Eye_Smile 有 209 顶点交集 |
| 正式资产未污染 | 满足 |
| 帧提取证据与运行模式证据分开 | 已标注；**没有 Play Mode 证据** |

**不能说完全通过的两点**：（1）没有真正的 Play Mode 录屏和实机控制器接入，动态数据来自对控制器公式的移植模拟；（2）眨眼闭眼段眼睑逐帧位移比现状大约 10–22%，是否可见需要人工播放视频判断。

## 文件

- 脚本：`pairs.py`、`sim.py`、`dyn2.py`、`figs.py`；Unity 工具 `Assets/Editor/Characters/SuiyueEyeLabG2.cs`
- 数据：`pairs.json`、`sim_summary.json`、`dyn2.json`、`skin_diff.txt`、`fullmesh.txt`、`logs/`、`data/full_Wide100.bin`
- 图：`boards/pairs_real_render_diff.jpg`、`log_*_60fps.png`、`fps_compare_fix85.jpg`
- 视频：`boards/{rise35,cancel50,double}_{normal,slow10x}_60fps.mp4`
- 复现：`bash Library/B3_run2.sh SuiyueEyeLabG2 Run`（任务文件 `Library/E12G2/jobs.txt`），再运行上面各 py。

## 评审裁定补记（E1.2-G3 开工时）

G2c 批准并冻结为实验协调方案，不代表正式运行时验收完成。中段 76–89% 的交叉是**真实新增的几何交叉**；只是在当前材质与已测机位下没有发现明显渲染缺陷，**不能写成几何完全安全**。上文“不构成可见缺陷”应按此理解。

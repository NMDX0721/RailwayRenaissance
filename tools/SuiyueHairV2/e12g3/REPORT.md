# E1.2-G3 G2c 真实 Play Mode 验证

状态：实验完成，等待人工评审。未进入 E1.3。正式 FBX / Prefab / 材质 / Shader / FaceController 未改；未动右眼、嘴、头发、耳朵；未做 Corrective BlendShape。G2c 公式未改。

## 运行方式（证据边界）

- **真实 Play Mode**：批处理编辑器 `executeMethod` → 临时开启 Enter Play Mode Options（不重载域、不重载场景，结束时恢复，`ProjectSettings/EditorSettings.asset` 无改动）→ `EditorApplication.EnterPlaymode()`。控制器是真正的 MonoBehaviour，在 `LateUpdate` 里用实际 `Time.deltaTime`。
- **控制器是隔离副本**（`Assets/Scripts/Characters/Lab/SuiyueEyeLabRuntime.cs`，`#if UNITY_EDITOR`，不进打包）：复制正式 `LateUpdate` 逻辑，加 T2、G2c、闭合保障开关和逐帧回调。**不是正式组件本身**。
- **场景是实验场景**：预制体上的 Animator、手/腿姿态、弹簧骨、发丝混合等脚本全部停用（否则待机动画会移动头部，镜头对不上）。所以**没有验证**这些脚本同时运行时的相互影响。
- **网格**：左眼 F2 实验网格，毛发隐藏。
- **没有用 Unity Test Framework**：实验装置依赖编辑器里现生成的内存网格和材质，UTF 会重载域和场景、还要新增测试程序集；没有改项目依赖。
- 两类运行分开：
  - **计时运行（t_*）**：`targetFrameRate`，真实帧间隔（墙钟与 deltaTime 一致），不截图。
  - **录制运行（r_*）**：`Time.captureFramerate = N`，每帧 deltaTime 固定 1/N，帧在 Play Mode 内逐帧保存，按 N fps 编码。录制时墙钟更慢。**这是 Play Mode 内逐帧采集，不是编辑器窗口录屏**（批处理没有窗口）。合成时只加了文字和并排布局。
- 右眼仍是旧结构，不纳入评审。

共 114 次运行。全部运行都满足：final ≤ smoothed；Blink ≥ 92 时 final = 0；渲染器实际权重等于日志值。

## P0-2 低帧率闭合完整性

扫描：20/30/60/120 fps 和抖动帧（60 目标 + 随机 sleep），眨眼起点相对帧偏移 0 / 0.25 / 0.5 / 0.75 帧。

| 帧率 | 纯 T2 最低峰值 | 4 个偏移中 b≥99 的帧数 | 保障候选最低峰值 | 保障额外时间 (ms) |
|---|---|---|---|---|
| 20 | 93.0 | 0, 0, 1, 1 | 100.0 | 0, 10, 22.5, 35 |
| 30 | 98.5 | 0, 1, 1, 1 | 99.9 | 0, 0, 0, 14.2 |
| 60 | 100.0 | 1, 1, 2, 2 | 100.0 | 全 0 |
| 120 | 100.0 | 3, 3, 3, 4 | 100.0 | 全 0 |
| 抖动 | 97.2 | 0, 1, 1, 2 | 100.0 | 0, 0, 16.1, 26.9 |

- 会跳过 b≥99 的阶段：20 个 `fix85` 纯 T2 运行中有 4 个（20、30、抖动帧）。
- **没有“完全没闭合”的眨眼**：最低峰值 93，全部至少 1 帧 ≥ 92。
- 画面差异：20 fps、偏移 0 时，纯 T2 峰值 93，外 45° 能看到一丝眼白；保障候选完全闭合（`play_lowfps_20fps_ph0_*`）。正面几乎看不出。
- 60 fps、偏移 0 的实际时序（游戏时间）：b≥99 出现在第 50–67 ms 两帧（设计停留 15 ms，采样后约 2 帧），第 200 ms 回到 b<1（第一帧已是 16.7 ms 处，对应设计总长 220 ms）。
- **结论**：这是 T2 的采样问题，与 G2c 无关。影响很小。保障候选有效，代价只在低帧率出现（最多 +35 ms），正常帧率零代价。**是否采纳由评审决定，目前不作默认。**
- 局限：抖动帧的两组（有/无保障）随机序列不同，不是一一配对。

## P0-3 惊讶取消与恢复

场景：固定惊讶（fix85）、眨眼中进入（rise35）、睁眼中取消（drop130）、闭眼中取消（cancel50）、连续两次（double）、眨眼中再次触发（repeat150）。

cancel50@60 计时运行（详见 `stats.txt`）：final 在 67–83 ms 为 0，100 ms 17.8，117 ms **46.6**，之后与 smoothed 一起单调衰减。

- **有回升，但没有发现“重新瞪眼”**：final 始终 ≤ smoothed，任何时刻眼睛开度都不大于“没有协调”时的开度（117 ms 为 12.70 对 12.80 mm）。回升发生在睁眼过程中，与开眼方向一致。录制帧里没看到反弹。录制运行的峰值是 41（取消事件落在不同帧上）。
- **异常加速**：有可量化的加速。上眼睑逐帧最大位移（由实际权重按线性形态键换算）：

| 场景 @60 fps | 闭眼段 G2c / 无协调 (mm) | 睁眼段 G2c / 无协调 (mm) |
|---|---|---|
| fix85 | 10.24 / 8.37 (+22%) | 5.86 / 4.63 (+27%) |
| cancel50 | 10.24 / 8.36 | 5.29 / 4.63 (+14%) |
| drop130 | 10.23 / 8.36 | 5.86 / 4.63 |
| double | 10.25 / 8.37 | 10.24 / 8.36 |

- **连续眨眼**：没有额外跳变，第二次与第一次同样。rise35 与无协调完全一致（进入惊讶时平滑值还很小）。repeat150 沿用现有控制器“重新计时”行为。
- **结论**：没有发现明确的动态缺陷，公式不改。如果播放后觉得睁眼偏快，最小修复建议是只限制 final 回升速率（例如每秒最多 +300），闭眼方向不限；**未实现、未测试**。

## P0-4 动态观感

`boards/play_{fix85,rise35,cancel50,double}_60fps_{normal,slow10x}.mp4`（左：正面，右：外 45°），低帧率对比 `play_lowfps_*`，阶段拼图 `play_stages_*.jpg`，真实日志曲线 `log_*.png`。

我只看了静帧和阶段拼图，**没有实际播放审看视频**；动态观感需要人工判断。

## P1

T0–T3 四套预设保留在实验控制器里（T2 默认），选择接口登记在 `docs/for-ai/SUIYUE_BLINK_PRESETS.md`。本轮只跑了 T2。

## 过程中出过的问题

- 批处理下 `WaitForEndOfFrame` 永远不触发，第一次冒烟运行卡死；改为在控制器写完权重后直接采集。
- 第一批录制里 Animator 移动了头部，外 45° 镜头拍到耳朵；停用脚本后**全部运行重做**，现有数据都来自修正后的装置。
- 实验脚本从 `Assets/Editor` 移到运行时程序集时（Editor 目录的脚本不能挂载），我把自己刚生成、已无对应脚本的一个 `.meta` 送进了回收站。

## 文件与复现

- 代码：`Assets/Scripts/Characters/Lab/SuiyueEyeLabRuntime.cs`、`Assets/Editor/Characters/SuiyueEyeLabG3.cs`、`SuiyueEyeLabE12.cs`（加一行 `SetFade`）
- 数据：`logs/*.csv`（逐帧：墙钟、游戏时间、deltaTime、Blink、request、smoothed、final、渲染器权重、保障状态）、`summary.json`、`geo.json`、`stats.txt`、`plan.txt`
- 脚本：`analyze.py`、`geo.py`、`videos.py`、`curves.py`、`stats.py`、`boards.py`
- 复现：`plan.txt` 放到 `Library/E12G3/`，`bash Library/B3_run2.sh SuiyueEyeLabG3 Run`，再依次运行上面的 py（低帧率对比视频调用 `videos.py` 里的 `make`）。

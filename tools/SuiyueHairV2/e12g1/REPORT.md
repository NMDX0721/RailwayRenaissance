# E1.2-G1 眼部表情冲突诊断与权重协调实验（左眼 F2 基线）

只做诊断和内存级权重协调实验。没有改正式 FBX、Prefab、材质、Shader、FaceController，没有改 Basis、任何形态键、睫毛带、眼球盘，没有碰右眼，没有做 F3-B，没有建 Corrective BlendShape。Unity 侧只新增编辑器脚本 `Assets/Editor/Characters/SuiyueEyeLabG1.cs`（只读渲染与导出，已确认编译通过）。

参考资料访问情况：本轮没有访问 VRM 规范页、vrm.dev 教程和 Unity SkinnedMeshRenderer 文档，**没有声称读过**。VRM 的 Expression Override 思想只来自评审指令的转述，本轮方案（按 Blink 抑制 Eye_Wide）是我基于实测数据设计的，没有照搬其规则。

## 结论（先看这里）

1. **冲突真实存在**：Eye_Wide 与 Blink 直接叠加（G0）时，Blink ≥95% 左眼前视仍露出 5.8–8.5 mm² 的眼球（纯 Blink 为 0.4），闭合线出现波浪，下方有一条浅色眼白细缝。100% 时仍有 3.4（W85）/ 6.3（W100）mm²，睫毛带弯折度从 0.23 升到 0.61/0.69 mm。
2. **成因**：Eye_Wide 向上提上眼睑皮肤（最大 2.5 mm），方向与 Blink 相反。两者同时移动的顶点有 1074 个，**全部方向相反**（皮肤 451、睫毛带 303、眼皮线 320）。直接相加会让闭合差一截。
3. **权重协调可以解决**：把 Eye_Wide 的有效权重在 Blink 接近闭合时衰减到 0，100% 与 95% 的眼球外露、闭合线波浪、睫毛带弯折全部回到纯 Blink 水平。
4. **推荐 G2c**：`e_eff = e × (1 − smoothstep(0.45, 0.92, b))`。睁眼和半闭时保留 Wide，b≥0.92 衰减为 0，闭合线与纯 Blink 完全相同；0.92 之后 Wide 请求值仍保留，睁眼后自然恢复。
5. **未解决**：Eye_Wide 单独存在时已有 13–27 对新增可见层间交叉（W50–W100），本轮不处理；衰减过程中的小权重段层间交叉数量会增加，但都是同色皮肤叠层，Unity 渲染里看不出（见 §5）。

## 1. 运行时表情系统审计（正式运行时逻辑，`Assets/Scripts/Characters/SuiyueFaceController.cs`）

| 问题 | 实际情况 |
|---|---|
| Eye_Wide 的调用范围 | 只有 `SetEmotion(Surprised)` 一处写入（行 127，权重 85）。调用方：`WorldActionWheel` 的“惊讶”菜单项（`Emote(Surprised)`，行 163/231）。没有其他调用方，没有定时器，一旦设置会一直保留到“恢复自然”。 |
| 触发条件与持续时间 | 玩家手动选“惊讶”触发，持续到手动恢复。预设里 Brow_Up 85、Mouth_O 75 一起设置。 |
| 自动 Blink 与情绪的顺序 | `LateUpdate` 每帧：先算 `blinkWeight`（自动眨眼，除 Happy 外都会触发，所以 Surprised 期间**仍然眨眼**），再逐形态键循环：Blink = max(情绪目标, blinkWeight)，**直接赋值不经平滑**；其他形态键对情绪目标做 `Lerp(…, 1−exp(−8·dt))`（时间常数约 125 ms）。 |
| 同一帧重复写入 | 控制器内每个形态键每帧只写一次（`SetBlendShapeWeight` 行 229）。仓库里还有 `SuiyueBlendShapeMirror`（实验）把一个网格的权重拷到另一个网格，以及 `CorridorProtagonist`（行 1023）写另一类形态键；没有发现对 Suiyue_Body 的 Blink/Eye_Wide 的第二处写入。 |
| Blink / Blink_L / Blink_R 互斥 | **没有互斥逻辑**。`Blink_L`、`Blink_R` 在 `ShapeNames` 里，但从不被设置，始终为 0；Blink 与 Blink_L+Blink_R 的几何一致性已在 E0.2-B/F2 验证（差 0.0000 mm），运行时不会同时出现。 |
| 睫毛带、Backing、眼睑皮肤、眼皮线是否用同一最终权重 | **正式运行时没有这些结构**（睫毛带和眼皮线是 EyeLab 实验，未接入正式 Prefab）。实验里它们都是同一个 Body 网格的形态键，随同一 Blink/Eye_Wide 权重一起蒙皮，眼皮线淡出材质用的是 `Blink` 权重（`SuiyueEyeLabE12.Pose` 里 `_Fade = Fade(max(Blink, Blink_L))`）。把 Eye_Wide 的有效权重改小不影响这个淡出。Backing 本身不动，所以不涉及权重。 |
| 请求值与最终渲染权重是否分离 | 部分分离：`targetWeights`（请求）和 `currentWeights`（最终）是两个数组，Eye_Wide 的最终值经过平滑；但 **Blink 绕过平滑**，没有“眨眼对 Wide 的抑制”这一层。 |
| 眨眼曲线 | 正式运行时的 `blinkDuration = 0.14` 是旧的 T0 曲线（63/77 ms），不是已选定的 T2。 |

EyeLab 实验逻辑：`SuiyueEyeLabE12.Pose`/`SuiyueEyeLabG1` 直接把权重传给蒙皮，是实验工具，不属于正式运行时。

## 2. 组合矩阵（G0 现状，48 组，Unity 蒙皮后）

方法：`SuiyueEyeLabG1.Run` 用 F2 左眼网格，对 Blink {0,25,50,75,85,90,95,100} × Eye_Wide {0,25,50,75,85,100} 的 48 个状态逐一做蒙皮导出与分区渲染；48 个状态里 15 个同时做了真实材质渲染。**姿态对权重严格线性**（48 组实测值与 `B0 + b·dB + e·dW` 的最大差 0.0003 mm），所以后面的候选用线性合成，数据与 Unity 蒙皮结果等价。

关键结果（`matrix_G0.json`，图 `boards/matrix_G0.jpg`；面积为离线光栅，单位 mm²，纯 Blink 同权重为参照）：

| Blink | Eye_Wide | 前视眼球 | 外侧 45° | 侧面 | 睫毛带弯折 mm | 纯 Blink 前视 |
|---|---|---|---|---|---|---|
| 90 | 85 | 46.9 | 51.9 | 31.0 | 0.59 | 11.0 |
| 95 | 50 | 1.2 | 8.0 | 10.0 | 0.40 | 0.4 |
| 95 | 85 | 5.8 | 11.8 | 11.1 | 0.60 | 0.4 |
| 95 | 100 | 8.5 | 14.8 | 12.8 | 0.69 | 0.4 |
| 100 | 50 | 0.1 | 1.1 | 1.1 | 0.40 | 0 |
| 100 | 85 | 3.4 | 4.3 | 2.3 | 0.61 | 0 |
| 100 | 100 | 6.3 | 7.4 | 4.0 | 0.69 | 0 |

- 85–90% 时面积增大是正常的半闭眼开口（Wide 让眼睛略大），不算缺陷。**缺陷起点是 b≥95**（本该几乎闭合，却仍露出眼球，闭合线波浪）。
- 睫毛带弯折（中心线二阶差最大值）随 Eye_Wide 权重线性上升，睁眼时也是 0.27→0.53，所以它是 Eye_Wide 自带的形状，闭眼时才成问题。
- 蒙皮顶点冲突：Blink 与 Eye_Wide 同时移动超过 0.3 mm 的顶点 1074 个，**全部方向相反**。
- 层间相交（相对纯 Blink 新增，且离线判为可见的对数）：W0 时为 0；Eye_Wide 单独存在（B0）就有 13（W50）到 27（W100）对，**是 Eye_Wide 自带的既有缺陷，本轮不处理**；B100 W50/W85/W100 为 39/9/12 对。
- 其他代表性组合：
  - Eye_Smile 44 + Blink：100% 时眼球外露 0，闭合正常；新增层间相交 26–38 对（B95/B100），是既有的 Smile 问题（E1.2-F2 报告里 Smile44_B100 为 343 对）。
  - Mouth_A 80 + Blink：与纯 Blink 逐项相同（眼部不受影响）。
- Eye_Wide 在 45 mm 补丁内移动的是上下眼睑及周围皮肤（y −21…+25 mm），y>25 没有位移，嘴部/脸颊下方位移为 0。补丁范围外没有数据，**无法证明正式 Eye_Wide 在更大范围内没有其他位移**。

## 3. 权重协调候选（离线线性合成，`cand.py`，`matrix_cand.json`）

| 候选 | 公式 | e_eff（Eye_Wide 请求 85）在 b=0.75 / 0.85 / 0.95 / 1.0 |
|---|---|---|
| G0 | 直接相加 | 85 / 85 / 85 / 85 |
| G1 | e(1−b) | 21 / 13 / 4.3 / 0 |
| G2a | e(1−smoothstep(0.30,0.95,b)) | 19 / 5.4 / 0 / 0 |
| G2b | e(1−smoothstep(0.55,1.00,b)) | 50 / 22 / 2.9 / 0 |
| G2c | e(1−smoothstep(0.45,0.92,b)) | 25 / 5.1 / 0 / 0 |

G2 的 a、c 选取依据：G0 实测缺陷从 b≈0.95 开始，b≈0.85–0.90 起显现，所以起点选 0.30/0.45/0.55 三组，终点在 0.92–1.00。只试了 3 组，不是参数搜索。

关键指标（Eye_Wide 请求 85；眼球面积为前视 mm²；弯折为睫毛带 mm；括号内是新增可见层间相交对数）：

| 候选 | B85 | B90 | B95 | B100 |
|---|---|---|---|---|
| G0 | 99.5 / 0.58 (1) | 46.9 / 0.59 (1) | 5.8 / 0.60 (8) | 3.4 / 0.61 (9) |
| G1 | 69.4 / 0.16 (19) | 15.3 / 0.16 (69) | 0.46 / 0.19 (29) | 0 / 0.23 (0) |
| G2a | 65.9 / 0.15 (62) | 11.7 / 0.18 (13) | 0.36 / 0.21 (0) | 0 / 0.23 (0) |
| G2b | 73.6 / 0.22 (33) | 16.2 / 0.16 (60) | 0.42 / 0.20 (19) | 0 / 0.23 (0) |
| **G2c** | 65.7 / 0.15 (58) | 11.2 / 0.18 (0) | 0.36 / 0.21 (0) | 0 / 0.23 (0) |

- 纯 Blink 同权重：B90 11.0，B95 0.36，B100 0。G2a/G2c 在 B≥95 与纯 Blink 完全一致；G1、G2b 在 B95 仍有少量 Wide（e_eff 3–4），产生 19–41 对新增可见交叉。
- 睁眼（B0）和 b<0.45 时 G2c 与 G0 完全相同：Eye_Wide 完整保留。
- 层间相交在衰减中段（b≈0.85，e_eff≈5）增加，见 §5 的说明。
- 对 Eye_Wide 里有效的非眼睑形变：本补丁内 Eye_Wide 只移动眼睑皮肤、睫毛带、眼皮线（见 §2），没有看到非眼睑区域位移，因此整体衰减不会损失补丁内其他表现；补丁外未知。

典型失败与修复对比图：`boards/failure_vs_fix.jpg`（B85/B95/B100/B95 L45/B100 外眼角，真实 Unity 材质）。

## 4. 动态验证（T2 眨眼，请求值变化，连续两次眨眼）

条件：左眼 F2；Blink 用已选定的 T2（70/15/135 ms）在 60 fps 采样；Eye_Wide 请求 85。
- S1 稳定 85（最常见：先“惊讶”后自动眨眼）。
- S2 请求从 0 升到 85（控制器平滑速度 8/s），与眨眼同时开始。
- S3 请求在 100 ms 从 85 释放。
- S4 稳定 85，300 ms 后第二次眨眼。

图：`boards/curve_S{1..4}_weights.png`（时间—Blink—请求—有效 Eye_Wide），`boards/curve_S{1..4}_aperture.png`（时间—前视最高眼球柱高，mm）。曲线每个点是 60 fps 的一帧。

S1 结果：纯 Blink 全闭 100% 需要 2–3 帧；G0 在 t=67、83 ms 的两帧仍有 0.6 mm 开口，在 t=100 ms 有 1.7 mm（纯 Blink 0.5）；G1/G2a/G2c 与纯 Blink 完全一致。

视频：`boards/surprised_blink_normal_60fps.mp4`、`surprised_blink_slow10x_60fps.mp4`（上排左眼特写，下排对话距离含头发的面部，五列分别为 G0、G1、G2a、G2b、G2c）。**视频是 Unity 逐权重渲染帧按 T2 曲线合成的，不是运行模式录屏**；每个源帧 = 1/60 s，慢放每帧重复 10 次。对话距离那一排里，画面右侧的眼是改造过的左眼 F2，画面左侧的右眼仍是旧结构（与 F2 无关，不作为评审依据；它同样被权重协调，但没有 F2/B1 结构，G0 的缺陷在它身上也能看到）。

**没有做的**：运行模式（Play Mode）录屏，没有逐帧记录运行时实际写入权重；S2–S4 只有曲线，没有逐帧渲染；两次眨眼的第二次在 S4 里也只看曲线。

## 5. 视觉检查与已知风险

- 真实材质下，G1/G2a/G2b/G2c 在 B95/B100 的闭合线都与纯 Blink 的干净弧线一致，浅色眼白细缝消失（`failure_vs_fix.jpg`）。
- 衰减中段（b≈0.85–0.9）新增层间相交数多（G2c 在 B85 为 58 对，G2a 62 对），原因是 Wide 的衰减让上、下几层叠合的眼睑皮肤位移不同步，叠层关系变化。这些是同色皮肤叠层，本轮渲染（B85、B90 的前视/外侧 45°）没看到异常，但**没有做 1% 步长的角度逐帧审看**。
- 在小权重（e_eff≈2–5）段，G1/G2b 的层间相交比 G0 更多（G1 B95 W100：41 对 vs G0 8 对），所以 G2c/G2a 把有效权重在 0.92/0.95 前归零是有意义的：不要让 Wide 停在小而非零的值。

## 6. 是否需要 Corrective BlendShape（只判断）

**暂不需要**。G2c 能同时满足“闭眼自然”和“睁眼保留 Wide”，Blink 本身没有改。只有在你不接受“Wide 在 b>0.45 就逐渐减弱”时才需要：它只在眨眼的约 50 ms 内起作用，肉眼看是眼睛略微收窄一点再闭上。

如果以后要做，建议：
- 修正结构：上眼睑皮肤（451 个）、睫毛带（303 个）、眼皮线（320 个）上与 Blink 方向相反的 Wide 分量，不动下眼睑与 Backing。
- 触发条件：形态键权重 = Blink × Eye_Wide，形状 = 对 b≈0.5–0.9 的叠加残差做补偿，不进单独 Blink 或单独 Wide 的通路。
- 污染控制：只在两个权重都不为 0 时叠加，单独 Blink 或 Wide 时权重为 0。
- 是否需要中间形态：需要，因为 Wide 提拉与 Blink 下压的叠加在 b=0.5–0.9 之间是非线性（层间叠合变化），一个终点形态不够。

## 7. 推荐方案、未解决缺陷、正式接入所需改动

**推荐 G2c**：`e_eff = e × (1 − smoothstep(0.45, 0.92, b))`，b 为归一化最终 Blink 权重。

正式接入时需要的改动（本轮未做）：
1. 在 `SuiyueFaceController.LateUpdate` 里，**在 Eye_Wide 的平滑 Lerp 之后**把最终权重乘以 `1 − smoothstep(0.45, 0.92, blinkWeight/100)`，**不要**乘到请求值上再 Lerp：Lerp 的时间常数约 125 ms，比闭眼（70 ms）慢，会使抑制来不及。
2. 请求值 `targetWeights` 保持不变，最终值 `currentWeights` 里存平滑后的值，再另存一个“有效值”写入 `SetBlendShapeWeight`。
3. Blink 曲线本身：正式控制器的 0.14 s 是 T0，不是 T2，是否同时升级留给后续。
4. 与 `SuiyueBlendShapeMirror` 的关系：镜像读源网格已写入的权重，会自动取到有效值。
5. 参数化：smoothstep 的两个边界应作为序列化字段，方便将来与 T0–T3 的情绪预设联动。

未解决：
- Eye_Wide 单独存在时的 13–27 对可见层间交叉（既有）。
- 衰减中段的层间交叉增加，同色皮肤，未在渲染中看出异常，但没做逐帧细审。
- 右眼没有 F2 结构，Eye_Wide 冲突在右眼更严重，不在本轮范围内。
- 补丁外（45 mm 以外）的 Eye_Wide 位移无数据。
- 没有运行模式录屏。

## 8. 文件与复现

- Unity：`Assets/Editor/Characters/SuiyueEyeLabG1.cs`（`SuiyueEyeLabG1.Run`，读 `Library/E12G1/jobs.txt`，写 `Library/E12G1/shots` 和 `geo_G1.bin`）。
- 离线：`lib3.py`、`matrix.py`（48 组）、`cand.py`（G0/G1/G2）、`dyn.py`（时间曲线）、`figs.py`（图和视频，需要 ffmpeg）。
- 数据：`data/geo_G1.bin`（48+8 个蒙皮状态）、`data/jobs_matrix.txt`、`data/jobs_candidates.txt`、`matrix_G0.json`、`matrix_cand.json`、`dyn.json`、`cand_log.txt`。
- 复现顺序：把 `data/jobs_matrix.txt` 放到 `Library/E12G1/jobs.txt` → `bash Library/B3_run2.sh SuiyueEyeLabG1 Run` → `python -I tools/SuiyueHairV2/e12g1/matrix.py` → 换成 `jobs_candidates.txt` 再跑 Unity → `cand.py` → `dyn.py` → `figs.py`。
- 图：`boards/matrix_G0.jpg`、`failure_vs_fix.jpg`、`curve_S*_weights.png`、`curve_S*_aperture.png`、两个视频。

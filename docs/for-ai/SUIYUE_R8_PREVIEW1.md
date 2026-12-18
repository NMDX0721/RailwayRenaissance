# 岁月 R8-Preview.1a 共享开发版（原 R8-Preview.1）

**状态：开发版，不是正式资产。** R7.2（`Suiyue_Meshy_Base.fbx` / `Suiyue_Base.prefab`）未改动，仍是正式模型和回滚基线。

## 版本记录
| 版本 | 日期 | 来源提交 | 内容 |
|---|---|---|---|
| R8-Preview.1 | 2026-12-10 | `eca4f5781`（R8-A3，r8A3.blend） | 新口周（B2 Basis + 重做的 Mouth_A + 嘴角位移场修复）接入 Unity。已被 1a 取代 |
| **R8-Preview.1a** | 2026-12-10 | 同一几何（r8A3.blend）+ 顶点色修复 | 修复口周淡色斑块：新口周补丁的顶点色由默认白色改为皮肤值 (0,0,0,1)。几何、蒙皮、BlendShape、UV、Prefab、FBX 路径与 GUID 全部不变，其他任务无需重配引用 |

## 资产路径
- FBX：`Assets/Models/Characters/Suiyue/Preview1/Suiyue_R8_Preview1.fbx`（导入设置复制自 R7.2，含同一份 Humanoid 映射；材质沿用 `Suiyue/Materials`）
- **共享 Prefab：`Assets/Prefabs/Characters/Preview/Suiyue_R8_Preview1.prefab`**（`Suiyue_Base.prefab` 的副本，只把 FBX 引用换成新 FBX；组件、Animator Controller、材质、头发、内衣印花均与 R7.2 相同）
- 测试场景：`Assets/Scenes/Experimental/Suiyue_R8_Preview1_Test.unity`
- 验证脚本：`Assets/Editor/Characters/SuiyuePreview1.cs`（`-executeMethod RailwayRenaissance.Characters.EditorTools.SuiyuePreview1.Run`，不要加 `-nographics`，否则截图为空）
- 导出脚本：`tools/character_assets/perioral_retopology/export_preview1a.py`（1a，含顶点色修复；`export_preview1.py` 是 Preview.1 原版）；Blender 导出参数同 R7.2 流水线
- 斑块诊断脚本：`Assets/Editor/Characters/SuiyuePreview1aDiag.cs` + `Assets/Editor/Characters/Diag/RRPreviewDiag.shader`（`Hidden/RR/PreviewDiag`，仅编辑器诊断渲染用，不进游戏材质）
- 截图与原始报告：`docs/for-ai/r8_preview1/`（Preview.1）、`docs/for-ai/r8_preview1a/`（1a 修复前后、诊断对照、多光向、验收）

## 怎么用
其他任务把角色 Prefab 引用从 `Suiyue_Base.prefab` 换成 `Suiyue_R8_Preview1.prefab` 即可，**不要复制 FBX**。接口不变：`SuiyueFaceController`（Blink/视线/情绪/`SetMouthVowels`）、Animator 状态名（Idle、Walk、Run、Wave、Talk、Jump、Inspect、Sit_Idle、Idle_LookAround）、BlendShape 名称与顺序全部与 R7.2 相同。后续升级共享版时 Prefab 路径和 GUID 保持不变。

## 与 R7.2 的兼容性（Unity 实测，原始数据见 report.txt）
- 骨架 85 根，名称、顺序一致；Humanoid 映射差异 0；Avatar 有效且为 Human；Animator Controller 同一个；根组件列表一致。
- 蒙皮：Body/Hair/内衣印花无无权重顶点，每顶点最多 4 骨，权重和 1.000，骨索引无越界。
- BlendShape：Body 20 个、Hair 2 个，名称与索引顺序完全一致。Blink/Eye/Brow/Knee 等非口部键最大位移与 R7.2 相同。Mouth_A 为 R8-A3 版（最大位移 12.7 → 9.0 mm，开口面积保持）。
- 材质槽：Body 2 槽（Suiyue_Toon、独立 Suiyue_Eye），Hair、内衣印花与 R7.2 相同。
- 身体动画：9 个状态逐骨对比（53 个人形骨骼）与 R7.2 最大差 0.00 mm（对照组 R7.2 对 R7.2 也是 0.00）。
- 顶点 232125 → 229749，三角形 372025 → 365844（Body）；特写渲染 1.234 → 1.210 ms/帧，无性能变化。
- Console：验证运行期间 0 个 error。

## 已知限制（开发版，不要当最终）
1. ~~口周淡色斑块~~：**已在 1a 修复**，见下节。口周唇部最终 UV/材质仍未做（唇色目前来自旧贴图采样，无新的唇部贴图），属于后续美术项。
2. **牙列、口腔内部**沿用旧美术（旧牙列未重建），张嘴能看到但不是最终。
3. **只有 Mouth_A 是新做的**。Mouth_I/U/E/O 与 Smile/Sad/Pout 只是按新 Basis 临时重挂（旧位移），其中 U、O、Sad 有少量翻面（U 15、O 9、Sad 4），**不要当作最终口型使用，也不要做完整表情混合验收**。
4. 眼睛遗留（眼睑锯齿、外眼角、Blink=1 竖向折痕）未处理，Blink=100 时左眼仍有细黑线。
5. 嘴角连接处有 3 条 0.3–0.5 mm 短边拉伸超过 3 倍（A=100% 最大 4.19 倍），左嘴角上方有一小簇细褶。

## R8-Preview.1a 根因与修复
**现象**：Unity 里 Suiyue_Toon 下口周一圈有淡色碎片斑块，边缘锯齿，rest 与张嘴都有，R7.2 没有。

**根因（已用同机位逐项对照确认）**：新口周补丁在 Blender 里新建，顶点色属性 `Color`（CORNER/BYTE_COLOR）取了默认白色 (1,1,1,1)，5188 个 corner（Unity 里 2330 个顶点），其余脸部皮肤是 (0,0,0,*)。Suiyue_Toon 用顶点色 R 作 faceMask、G 作 hairMask：白色补丁被当成“头发”着色——用头发阴影色、头发高光与天使环、身体法线强度，而周围皮肤是皮肤着色。斑块边界正好是补丁边界，所以边缘就是补丁的锯齿轮廓。

**排除项（同一模型、机位、灯光、姿态）**：
- Unlit Albedo：口周颜色平滑，无斑块 → 贴图和 UV 采样没问题。
- 关闭法线贴图 / 换中性法线贴图：斑块仍在，只是明暗略变 → 不是法线贴图造成。
- 世界空间法线、法线贴图后法线：平滑连续 → 法线无问题。（切线可视化按 UV 岛分块是正常现象；R7.2 同样。）
- 顶点色可视化：补丁恰好为白，周围为黑；R7.2 同区域全黑 → 这是唯一与斑块边界吻合的差异。
- 假设验证：运行时把白色顶点改成 (0,0,0,1)，斑块立刻消失（`s_before_after.png`）。

**修复**：`export_preview1a.py` 在导出前把 `Suiyue_Body` 所有白色 corner 改为 (0,0,0,1)（这些 corner 全部在口周 bbox 内，|x|<0.036 m、z 1.468–1.505）。只改顶点色，没动几何、UV、法线、权重、BlendShape，也没改任何材质或光照参数。FBX 在原路径覆盖（meta/GUID 不变），Prefab 不变。

**1a 验收（正式 Suiyue_Toon 材质，Unity 实测）**：Rest 正/45°/90°/低角度、Mouth_A 0/25/50/75/100% 各四视角、16 帧连续开闭口（无非有限顶点）、头部左右转与俯仰、5 个光照方向（rest 与 A100，正面与 50°）、Blink 与 A+Blink、9 个动画状态与 R7.2 骨骼差 0.00 mm、骨架/Avatar/蒙皮/BlendShape 名称与索引全部同 R7.2、Console 0 个 error。顶点 232125 → 229689（顶点色统一后少拆分 60 个顶点）。口周现在比 R7.2 的口周更干净（R7.2 有若干小亮点和碎片）。

**1a 之后的剩余限制**：见下表第 2–5 条不变；另有下巴处一个很小的暗点（旧模型下巴非流形边遗留，Preview.1 与 1a 都有）。

## 更新机制
牙列、口腔、其他口型继续用独立实验资产；阶段验收后才更新共享版。每次更新在上表追加：版本号、提交号、变更内容、已知兼容性问题。

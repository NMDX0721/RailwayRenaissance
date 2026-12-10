# 岁月 R8-Preview.1 共享开发版

**状态：开发版，不是正式资产。** R7.2（`Suiyue_Meshy_Base.fbx` / `Suiyue_Base.prefab`）未改动，仍是正式模型和回滚基线。

## 版本记录
| 版本 | 日期 | 来源提交 | 内容 |
|---|---|---|---|
| R8-Preview.1 | 2026-12-10 | `eca4f5781`（R8-A3，r8A3.blend） | 新口周（B2 Basis + 重做的 Mouth_A + 嘴角位移场修复）接入 Unity |

## 资产路径
- FBX：`Assets/Models/Characters/Suiyue/Preview1/Suiyue_R8_Preview1.fbx`（导入设置复制自 R7.2，含同一份 Humanoid 映射；材质沿用 `Suiyue/Materials`）
- **共享 Prefab：`Assets/Prefabs/Characters/Preview/Suiyue_R8_Preview1.prefab`**（`Suiyue_Base.prefab` 的副本，只把 FBX 引用换成新 FBX；组件、Animator Controller、材质、头发、内衣印花均与 R7.2 相同）
- 测试场景：`Assets/Scenes/Experimental/Suiyue_R8_Preview1_Test.unity`
- 验证脚本：`Assets/Editor/Characters/SuiyuePreview1.cs`（`-executeMethod RailwayRenaissance.Characters.EditorTools.SuiyuePreview1.Run`，不要加 `-nographics`，否则截图为空）
- 导出脚本：`tools/character_assets/perioral_retopology/export_preview1.py`（Blender 导出参数同 R7.2 流水线）
- 截图与原始报告：`docs/for-ai/r8_preview1/`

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
1. **口周贴图/UV 未处理**：Unity 的 Suiyue_Toon（含法线贴图）下，口周一圈有淡色碎片状斑块（新补丁面的 UV 暂用皮肤采样近似）。属于“唇部最终 UV 和材质”未完成项，R7.2 无此现象。
2. **牙列、口腔内部**沿用旧美术（旧牙列未重建），张嘴能看到但不是最终。
3. **只有 Mouth_A 是新做的**。Mouth_I/U/E/O 与 Smile/Sad/Pout 只是按新 Basis 临时重挂（旧位移），其中 U、O、Sad 有少量翻面（U 15、O 9、Sad 4），**不要当作最终口型使用，也不要做完整表情混合验收**。
4. 眼睛遗留（眼睑锯齿、外眼角、Blink=1 竖向折痕）未处理，Blink=100 时左眼仍有细黑线。
5. 嘴角连接处有 3 条 0.3–0.5 mm 短边拉伸超过 3 倍（A=100% 最大 4.19 倍），左嘴角上方有一小簇细褶。

## 更新机制
牙列、口腔、其他口型继续用独立实验资产；阶段验收后才更新共享版。每次更新在上表追加：版本号、提交号、变更内容、已知兼容性问题。

# R8-T1 上下牙列重建（实验资产，未覆盖共享 Preview.1a）

基线：A3 几何 `eca4f5781` + Preview.1a 渲染属性 `28e2f6522`。R7.2 / Preview.1a 原样保留为回滚基线。

## 交付内容
| 项 | 路径 |
|---|---|
| 生成脚本（纯 numpy，参数化） | `tools/character_assets/teeth_t1/t1_geom.py` |
| 高模可编辑母版构建（每颗牙一个对象） | `t1_build_master.py` → `Library/SuiyueWork/t1/teeth_master.blend`（不入库，可重跑） |
| 运行时装配（删旧牙、并入上下牙/牙龈、下颌刚体 Mouth_* 键） | `t1_runtime.py` |
| 验证（顶点属性继承、拓扑、体积、权重…） | `t1_validate.py`，输出 `r8_t1/validator_output.txt` |
| 穿插检查 / 刚体误差 / 截面 / Blender 渲染 | `t1_pen.py` `t1_rigid_error.py` `t1_section.py` `t1_render.py` |
| 贴图（程序生成 + AO 烘焙） | `t1_tex.py` `t1_bake.py` `t1_finalize_tex.py`（2048²，新文件） |
| 实验 FBX / 预制体 / 场景 | `Assets/Models/Characters/Suiyue/T1/Suiyue_R8_T1.fbx`、`Assets/Prefabs/Characters/Experimental/Suiyue_R8_T1.prefab`、`Assets/Scenes/Experimental/Suiyue_R8_T1_Test.unity` |
| 材质 | `T1/Materials/Suiyue_Teeth_T1.mat`、`Suiyue_Gum_T1.mat`（RRAnimeToon） |
| 下颌键镜像（无新骨骼） | `Assets/Scripts/Characters/Experimental/SuiyueBlendShapeMirror.cs` |
| Unity 验收脚本 | `Assets/Editor/Characters/SuiyueT1Setup.cs`、`SuiyueT1Review.cs` |

## 结构与预算（LOD0）
- 每弓 14 颗（中切/侧切/尖牙/双尖 ×2/磨牙 ×2，无智齿）：上牙 15496 tris、下牙 15496 tris（预算 8000–16000）；上牙龈 2616、下牙龈 2424 tris（预算 2000–4000）。合计 36032。
- 后牙为真实咬合面：上第一/二磨牙 4 尖 + 窝沟，下磨牙 5 尖 + 窝沟，双尖牙双尖 + 中央沟；切缘、尖牙牙尖、唇/舌（腭）面曲线、牙颈线、龈乳头与牙龈包络均为几何。短根桩（下 0.8 mm，上 2.2 mm）与牙龈相连，保留日后牙根/牙髓/牙槽骨扩展位。
- 命名：`Tooth_{1|2|3|4}{1..7}`（FDI，1=右上 2=左上 3=左下 4=右下），`Gum_Upper/Lower`；母版按 `Teeth_Upper/Lower`、`Gum_Upper/Lower` 集合分组；每颗牙网格在自己的局部牙坐标系，`matrix_world` 为角色局部放置（Z0 = 1.4843 m 咬合平面，面朝 −Y）。
- 运行时按四个独立网格导出：`Suiyue_Teeth_Upper/Lower`、`Suiyue_Gum_Upper/Lower`（不合并成单一网格；合批以后再定）。LOD1/2：每颗牙的 `nwall`/帽环数是参数，可直接降。
- UV：牙 8×4 图集（256×512/颗），牙龈 2048² 上半/下半分别为上/下牙龈。

## 顶点属性继承（后续所有资产生成脚本必须过）
新牙/牙龈顶点色显式 = (0,1,0,1)（hairMask=1：启用高光与材质法线），UV 集名、颜色属性名/域/类型与 `Suiyue_Body` 一致；`t1_validate.py` 禁止默认白色角点，并检查 Body 口周区域无白色角点（Preview.1a 根因）。`t1_runtime.py` 对 Body 副本同样做 5188 个白色角点 → (0,0,0,1) 的修复，`t1_export.py` 不重复处理。验证失败时脚本返回非 0 退出码。
- 材质：Suiyue_Toon 同一 RRAnimeToon shader；牙/龈各自材质实例，关闭 hair-only 特性（_HairSatin/_HairDepth/_HairHemi/_ScalpCap 等）。已确认 shader 支持顶点遮罩、法线贴图（_NormalScale）和高光（hairMask 驱动）。

## 动画
- 兼容现有 `Mouth_*` BlendShape 接口，无新颌骨：下牙/下牙龈带 `Mouth_Smile/Sad/Pout/A/I/U/E/O`，其中 A/I/U/E/O 为旧模型拟合出的刚体旋转（A 4.970°、I 1.657°、U 2.438°、E 3.092°、O 4.753°，Smile/Sad/Pout 为 0），上牙静止。
- 终点刚体残差 ≤ 0.00012 mm。中间权重下线性混合 vs 真刚体旋转的最大误差（Mouth_A）：w=0.25 → 0.054 mm，w=0.5 → 0.072 mm，w=0.75 → 0.054 mm（Mouth_O 0.066 mm；其余更小），全部 < 0.1 mm，见 `r8_t1/rigid_error.txt`。
- Unity 中 `SuiyueBlendShapeMirror` 把 Body 的 `Mouth_*` 权重逐帧复制到下牙/下牙龈；未来口腔系统可替换为自己的下颌控制器。批处理中混合形状权重只对“新实例化的预制体”生效（与 Preview.1a 诊断同一限制）。

## 为适配 A3 面部所做的调整
- 下弓比上弓后缩 3.6 mm（overjet），下牙龈唇侧向内收，避免下唇/颏唇沟处牙龈穿出皮肤（Unity 首次渲染曾在下巴出现红色薄片，已修复；Blender 逐顶点穿透检查 A=0 时上下牙/牙龈穿出皮肤 0 个）。
- 上中切牙中线间隙缩小（中心 −0.4 mm）。

## 验收
Unity 渲染见 `r8_t1/unity/`（外观正面/45°/90°/低角度 A=0–100%、仅牙列正面、口内看前牙/后牙、上下咬合面、牙龈交界、单颗前牙/后牙），Blender 真实几何截面见 `r8_t1/blender/`（轴向上/下牙冠、矢状磨牙/切牙、冠状磨牙/切牙）。
- 穿插：A=0/0.25/0.5/0.75/1 下，下牙/牙龈相对 Body 外皮 0 个穿出；上/下牙互穿 0。A>0 时上牙从上唇开口处暴露属正常（射线先打到口内壁，非穿出）。

## 已知限制 / 待办
1. 截面渲染的封口（cap）在牙冠凹陷处偶有黑色封口缺失，是截面封口程序的伪影，不是网格缺口（网格已通过流形/体积检查）。
2. 中间权重刚体误差是线性 BlendShape 的固有限制（见上，<0.1 mm）。
3. 牙冠为程序化造型，非手工雕刻；尖牙/磨牙牙尖形状可通过 `t1_geom.py` 参数继续调。
4. 贴图为程序生成 + AO，非手绘；2048² 在超近景（单牙特写）仍够用，如需更高需另议。
5. **Unity 最终复验未完成**：Unity 批处理被另一会话未提交的 `Assets/Editor/Characters/SuiyueB3Capture.cs`（语法错误，125 行）阻断编译。`r8_t1/unity/` 中的截图来自最后一次可运行的 Unity 渲染（中线间隙缩小前的版本）；FBX 已更新到最终版，待该文件修复后重跑 `SuiyueT1Review.Run` 即可刷新。
6. 未接入口腔其余系统（完整牙龈、上颚、舌、前庭、口底、咽喉/消化道）；仅预留空间与组织方式。

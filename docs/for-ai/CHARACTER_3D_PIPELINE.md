# 3D 角色资产加工与导入管线（`CHARACTER_3D_PIPELINE.md`）

> 适用范围：全面 3D 化战略转型（2026-11-28）后，所有自研 / Meshy AI 生成的二次元三渲二 3D 角色（含底模 `*_Base` 与换装套件）。

## 岁月嘴部

2026-12-08 嘴部重建（`rebuild_suiyue_mouth.py`，取代 `add_suiyue_mouth_interior.py`）。Meshy 原唇只有一层外皮，唇线处是互相折叠的碎面和针孔：45° 出现黑色碎笔触、白色月牙（透过唇缘与口腔之间的空隙看到背景），侧面唇像刀片，口腔一靠近唇缘就透出暗环。现做法：删除唇红区外扩 1.2 mm 内的全部原始面（顶点保留为游离点，索引不变）和唇后方的内侧碎片；在静止位置焊接后的皮肤上找唇洞外轮廓（清掉捏点和“耳朵”面，直到成为单一闭环）；从轮廓顶点直接长出参数化唇网格：10 行唇面（深度取原唇正面投影，轮廓锯齿两行内过渡到平滑轮廓，列按弧长在唇缘上均匀单调分布）、4 行 0.9 mm 圆卷边、5 行内唇衬里，最后一行就是口腔前环，口腔与之同列，整嘴是一个封闭曲面。嘴角处原网格上下唇本来分开（静止重合、张口分离），该点拆成上下两列。形变键：唇面行按 Mouth_A 中的实际运动区分上下唇取原顶点位移，再在同侧列间做 σ=3 列的高斯平滑（去掉原 O 口型的竖褶）；卷边和衬里跟随本列唇缘，口腔前 6 环渐隐；下牙与舌（60%）跟随下唇中段。上牙弓加宽到 ±12.2 mm、两端前磨牙高度收到接近 0 藏入颊内，牙色块两侧压暗。唇面 UV 按“列×行”排入反照率 2176–2368 × 1760–1840 的空闲块，由 `paint_suiyue_lip_patch.py` 从原唇绘制正面投影转印（第 0 行就是原皮肤颜色，接缝不可见）；该块法线压平。输入必须是仍带原始唇的 FBX（提交 8280768d7 的版本），脚本文件头有命令。验收近照 `Library/SuiyueCloseup/q*`（对照基线 `w*`）。遗留：原网格嘴部以外仍有少量翻面细三角（Blender 实体图里的小黑三角），未处理。

2026-12-09 R5（同一脚本迭代，回滚标签 `suiyue-mouth-r4`）：①口腔前环移到牙齿正前方（上 y=-0.0803/z=1.4945，下 y=-0.073/z=1.479，且离原表面 ≥3 mm）：上唇内侧竖直贴住上牙前面，剖面是楔形而不是水平薄片（参照用户给的灰模剖面参考），唇从 2 cm 长的“管”变成约 5 mm 厚的唇球；上唇圆卷边约 1.8 mm、下唇 1.6 mm，唇红向唇缘回收 1.6 mm（上）/0.6 mm（下）；上唇回收多于下唇会从下方仰视露出缝，两唇要一起前后调。②静止时上下唇重叠 0.8 mm（GAP=-0.0008），并对每颗牙做射线检查：静止与 Smile/Sad/Pout 的 1/3、2/3、满权重下，从 0/±20/±35/±45/±55/±70° 和 ±15° 俯仰看都不能透出牙（否则整颗后移）；`Library/SuiyueWork/gapcheck.py` 可复查。③下颌：每个张口键按下唇中段下落量算转角（铰点 y=0、z=1.500，A≈5°），皮肤只补“原键还没做到的那部分”旋转，下巴 A 中下落约 5.5 mm；下牙、舌（85%）、口腔下半环随颌转，上牙和上腭不动；下巴区形变量按静止位置焊接后做拉普拉斯平滑，去掉原键褶皱且不会裂缝。④嘴角：唇缘行在半宽 70% 以外向上下唇平均运动过渡，张口时嘴角收成尖而不是竖直截断；张口键上唇中部上抬约 1 mm，开口呈椭圆。⑤单颗牙（上牙弓整体后移 1.5 mm 给上唇留厚度，下切牙抬高 2.5 mm 在上牙后形成咬合重叠，牙冠近龈处收窄）：上 5+5（中切/侧切/尖牙/两颗前磨牙）、下 4+4，超椭圆截面沿牙弓弯曲、牙冠外倾、切缘圆角、牙间隙 0.12 mm，每颗牙在牙色列上横向映射（两侧压暗 26%）；舌背抬高，A/O 时露在开口底部。⑥近照工具新增 `-cuBg green|purple`、`-cuPitch`（负值=仰视）、`-cuPoses rest,A@50,...`、`-cuMat clay`；剖面/线框图 `Library/SuiyueWork/bl_section.py` + `plot_section.py`。下巴原网格有一条 <0.1 mm 的开放裂缝（静止时是白色小勾，张口会裂开），脚本把这类近重合的开放边顶点在所有形态键里焊在一起。遗留：张口时侧面上唇仍偏薄（唇红只有约 3 mm 高，再加大卷边会从仰视露缝）；原 Meshy 网格下巴静止时本身有褶（灰模可见，未改脸型）；唇色仍偏浓（本轮按要求未重绘）。
2026-12-09 R6（同一脚本迭代，回滚标签 `suiyue-mouth-r5`，更早 `suiyue-mouth-r4`）：①口周局部加密：唇带两侧边按唇距分两级细分（跳过含开放边界顶点的边，否则会把皮肤孔填充放大出黑洞），顶点 22.1 万→23.2 万，面 35.6 万→36.4 万；加密后对静止形和所有 `Mouth_*` 键的位移做按焊接位置的 Taubin 平滑（λ.5/μ-.53），并对朝向翻转的面回退顶点（仍有约 83 个微小折面，在下巴/脸颊，原网格就有）。②人中前凸 1.9 mm 的填充（对所有形态键层加，键位移不变），上唇从“屋檐”变成连续体积。③上下牙龈：沿牙弓扫掠的新月形截面（`make_gum`），牙冠与口腔之间不再悬空，推回射线检测加命中窗口 `-0.095<y<-0.050`（否则牙龈会被整体推走）。④唇贴图 `paint_suiyue_lip_patch.py` 的 `soften()`：按红度加权降饱和、外圈行做 σ=7 横向模糊，去掉色块与口红感；口腔贴图牙龈/口腔壁色调同步。⑤下巴开放裂缝与翻面三角：翻面检测范围扩大到 |x|<7.5 cm、z 1.41–1.535，阈值 -0.15。验收（`Library/SuiyueWork/accept.sh`、`speech_gen.py`）：正面/45°/90°/仰视 ×（贴图/灰模）、绿/紫背景 45°与90°、A@25–100/O@50–100、日语连续对话（正常 .14s 一音，慢速 .30s）+ 眨眼 + 微笑 + 口型叠加共 29/34 帧：闭唇不透牙、背景色不透、连续帧无跳变。遗留：张口 90° 上唇仍偏薄；Meshy 下巴/脸颊褶皱与白色小三角（原网格裂缝，静止即有）未重做；I/E 小权重时牙齿从细缝露出一线属于正常张口；唇色仍需用户看贴图后再定；未做 Unity 里 SkinnedMesh 实际语音驱动，只做了姿态序列。

---

## 1. 标准目录结构

| 路径 | 用途 |
|------|------|
| `tools/character_assets/process_suiyue_textures.py` | 从 Meshy 原始压缩包提取全分辨率贴图并打包 URP MaskMap |
| `tools/character_assets/polish_suiyue_albedo.py` | 基于 UV 三角面精确遮罩清理 8K Albedo 胸衣/内裤肩带杂点（`254,992 px`）、白衣-皮肤接缝灰边（`421,502 px`）、内部暗折痕（`135,233 px`）、上胸旧发梢清理（`951,404 px`）与胸肩颈部孤立皮肤暗点（`2,294 px`），右大腿肤色匀化（`596,512 px`），并执行 `8K` 重心投影对称紫眸二次元面部重绘（`897,385 px`，暖调肤色对齐颈部与唇线 `Z=1.403`）；**100% 保留原版 8K 内衣细节**；另将 4K `Suiyue_Hair_V2_Albedo.png` 调校为深邃梅子紫罗兰（完整保留鲜红蝴蝶结） |
| `tools/character_assets/process_suiyue_meshy.py` | Blender 5.2 后台批处理：完整保留原模面数与拓扑导出角色 FBX 与 Walk/Run 动画 FBX |
| `tools/character_assets/upgrade_suiyue_rig_and_face.py` | 扩展至 77 根骨骼（21 发丝/丝带含外侧 `Hair_Back_LL/RR` + 30 Humanoid 手指 + 2 胸部物理 `Breast_L/R`）、Taubin 皮肤保体积平滑（含大腿 12 轮加固、额头太阳穴 `4,346` 顶点平滑与 4 轮法线平滑）、连续无破洞 `Suiyue_Body`（`49,802` 面，16 套 BlendShape，剔除前发遮挡发片 `py < -0.181`，全顶点 `HairMask(G)=0.0`）+ `Suiyue_HeadCap`（`1,216` 面光滑动漫光头颅顶填充，`Z=[1.402..1.566]`，`Y >= -0.128`）+ 接入独立 Meshy V2 紫卷发 `Suiyue_Hair`（`185,330` 面含红色蝴蝶结、顺下微调发际线 `Z=[0.8958..1.6342]`、77 骨骼光滑权重绑定） |
| `tools/character_assets/build_suiyue_animations.py` | 基于直立站姿骨架生成全部 9 套 60fps 动作（含自然手指卷曲/张开姿态及无脚部反转的 `Suiyue_Walk`/`Suiyue_Run`）至 `Suiyue_Anim_Library.fbx` |
| `tools/character_assets/blend/<Char>_Base.blend` | 角色主工程 `.blend`（保留完整高模源与材质绑定） |
| `tools/character_assets/review/<char>_v1/` | Unity Play Mode 批处理渲染验收图（`2x SSAA + 4x MSAA + SMAA High`）与 `report.txt` |
| `Assets/Shaders/Character/RRAnimeToon.shader` | URP 17.6 专用三渲二赛璐珞着色器（辐照度亮度保真压缩、发丝各向异性天使环高光、`fwidth()` 边缘抗锯齿） |
| `Assets/Scripts/Characters/SuiyueFaceController.cs` | 运行时 16 套 BlendShape 表情、自动眨眼与唇形驱动 |
| `Assets/Scripts/Characters/CharacterSpringBone.cs` | 阻尼 Verlet 头发/丝带物理（头球+躯干/大臂/小臂胶囊碰撞、分段刚度渐变、速度风阻与 `SetWind` 接口）+ 二阶阻尼弹簧胸部物理（`Breast_L/R`） |
| `Assets/Models/Characters/<Char>/` | `<Char>_Base.fbx`、`Suiyue_Anim_Mixamo.fbx`、`Suiyue_Anim_Library.fbx`、`Textures/`、`Materials/`、`*_Animator.controller` |
| `Assets/Prefabs/Characters/<Char>_Base.prefab` | 可直接入场的角色预制体（含 `SkinnedMeshRenderer`、`Animator`、`CapsuleCollider`、`SuiyueFaceController`、`CharacterSpringBone`） |
| `Assets/Editor/Characters/SuiyueImportSetup.cs` | Unity 导入配置、材质/动画控制器/Prefab 自动构建与 Play Mode 渲染验收入口 |

---

## 2. 加工规范（Meshy AI → 游戏实机）

1. **Windows 长路径规避**：Meshy 导出 ZIP 内的 FBX 文件名过长，解压至临时短路径 `tools/character_assets/work_<char>/` 后加工，导出完成后清理临时目录，避免超过 Windows 260 字符限制及仓库体积膨胀。
2. **原生高模全细节保留（严禁减面重构）**：根据用户拍板（2026-12-01），角色底模完整保留 Meshy 原始 **286,737** 三角面与原始法线/UV/蒙皮权重，不执行 Decimate 减面或顶点焊接重构，确保发丝、五官、锁骨与衣物细节不丢失。
3. **贴图全分辨率规格（PC / Android 双端）**：
   - `*_Albedo.png`：`8192×8192` RGB 无损保留（PC 端 `8192`，Android 端覆写 `2048` + `ASTC_6x6`）。
   - `*_Normal.png`：`4096×4096` RGB OpenGL 法线无损保留（PC 端 `4096`，Android 端覆写 `1024`）。
   - `*_MaskMap.png`：`4096×4096` RGBA（`sRGB=false`），`R=Metallic`、`G=AO(255)`、`B=0`、`A=Smoothness(255 - Roughness)`。
4. **骨骼与动画分离**：
   - 角色底模 FBX（`*_Base.fbx`）不烘焙动画，导入为 `Human` Avatar（`CreateFromThisModel`）。
   - 动画 FBX（`*_Anim_Mixamo.fbx`）删除网格仅保留 `Armature` 与 60fps 动作（简化系数 `0.2`），导入为 `Human` Avatar（`CreateFromThisModel`），开启原地循环与根节点 Y/旋转锁定；通过 Unity Humanoid 重定向可直接驱动 `*_Base` 预制体。
5. **三渲二材质口径**：`Suiyue_Toon.mat` 默认关闭背面挤出描边（`_OutlineWidth = 0`，避免细吊带/发丝边缘产生自交黑点），开启高法线强度（`_NormalScale = 0.70`）与暖柔阴影过渡。

---

## 3. 岁月底模（`Suiyue_Base`）实测验收数据（2026-12-01）

- **网格与全骨骼保留**：`Suiyue_Body` 完整保留 `286,737` 三角面（`Suiyue_Base.fbx` `26.50 MB`），`Scale=(1.000, 1.000, 1.000)`，身高 `1.65m`；骨架升级为 **77 根骨骼**（24 基础 Humanoid + 30 Humanoid 手指指节 `HumanoidFingerBonesMapped: 30/30` + 21 发丝/蝴蝶结物理链含外侧 `Hair_Back_LL`/`RR` + 2 胸部物理骨骼 `Breast_L`/`Breast_R`）。
- **三独立子网格、光头颅顶填充、8K 面部重绘与独立 V2 紫卷发接入（2026-12-02）**：`upgrade_suiyue_rig_and_face.py` 生成共用 77 根骨骼的 3 个子网格（`Suiyue_Base.fbx` `21.40 MB`，合计 `236,348` 面，严禁减面/严禁降分辨率）：
  - `Suiyue_Body`（`49,802` 面，完整连续无破洞面部网格并剔除前发突出发片 `py < -0.181`，保留 16 套面部 BlendShape 与 **100% 原版 8K 胸罩/内裤细绑带、蝴蝶结与褶皱细节**；严格将 `Suiyue_Body` 全顶点 `HairMask(G)` 清零为 `0.0`；大腿经 12 轮 Taubin 几何平滑、额头/太阳穴 `4,346` 顶点平滑、手腕/手掌经 3 轮 Taubin 平滑与 4 轮法线平滑）；
  - `Suiyue_HeadCap`（`1,216` 面，基于额头中心采样肤色 UV 构建光滑动漫光头颅顶球壳，`Z=[1.402..1.566]` 且正面全量内缩 `Y >= -0.128` 防穿模，绑定 `mixamorig:Head` 满权重，彻底消除颅顶中空）；
  - `Suiyue_Hair`（`185,330` 面独立 Meshy V2 紫卷发含红色蝴蝶结 `3,963` 顶点，转换至 `arm_obj` 本地坐标系并顺下对齐 `Z=[0.8958..1.6342]`，绑定 77 骨骼光滑权重与 `4096×4096` 梅子紫调优 `Suiyue_Hair_V2_Albedo.png` + `Suiyue_Hair_V2_Normal.png` 至 `Suiyue_Hair.mat`）。
  `polish_suiyue_albedo.py` 对 8K `Suiyue_Albedo.png`（`38.27 MB`）清理肩带杂点（`254,992 px`）、提亮白衣-皮肤接缝灰边（`421,502 px`）与内部暗折痕（`135,233 px`）、清理上胸旧发梢（`951,404 px`）与孤立皮肤暗点（`2,294 px`）、设置内裤下缘 `12 px` 保护缓冲区后匀化大腿肤色（`596,512 px`），并执行 `8K` 重心投影对称紫眸二次元面部重绘（`897,385 px`，暖调肤色 `(216,182,175)` 对齐颈部与唇线 `Z=1.403`）。
- **Taubin 保体积平滑与裸肤法线归零**：对平滑躯干/大腿/额头执行 4 轮 Taubin 保体积平滑并重算 239,457 顶点焊接法线；`RRAnimeToon.shader` 将裸肤法线强度归零（`bodyNrm = lerp(0.0h, _NormalScale, IN.hairMask)`，发丝保持 `0.85` 锐度），彻底消除大腿、胸下与额头的凹凸法线噪点。
- **焊接图权重与动作库修复**：`upgrade_suiyue_rig_and_face.py` 基于 `143,161` 空间焊接节点与 `430,211` 条边，彻底消除 `Wave` 高举右臂腋下翼片与左臂过细、`strict_back_hair leak = 0`、`hand_hips_leak = 0`；重建脚踝/脚掌/脚趾刚性权重并锚定内裤绑带至 `Hips`；`build_suiyue_animations.py` 在直立站姿骨架上重制 60fps `Suiyue_Walk` 与 `Suiyue_Run`（取代静置姿势反转的原 Mixamo 动作）并柔化 `Wave` 前臂扭转与 `Walk` 手指放松姿态，全部 9 套动作统一从 `Suiyue_Anim_Library.fbx` 导出。
- **头发胶囊碰撞 + 胸部弹性物理**：`CharacterSpringBone.cs` 管理 `9` 条发丝/丝带链（含 `Hair_Back_LL/RR`），配备头部球体及躯干/左右大臂/左右小臂解析胶囊碰撞体（向后偏移推开）、分段角度/刚度渐变、速度风阻与 `SetWind` 接口；新增 `Breast_L`/`Breast_R` 二阶阻尼谐振子，由胸腔世界空间加速度与重力驱动自然弹性形变。
- **着色器与全链路抗锯齿**：`RRAnimeToon.shader` 采用哑光动漫肤质（身体法线平滑至 `0.24` 消除大腿法线噪点，发丝保持 `0.85` 锐度），在乘以 `albedo` 前对总辐照度执行亮度保真软拐点压缩，新增发丝 Kajiya-Kay 天使环各向异性高光与 `fwidth()` 边缘抗锯齿；`Assets/Settings/URP/URPAsset.asset` 开启 `4x MSAA`，验收相机开启 `SMAA High` + `2x SSAA` 超采样降噪。
- **3D 开放世界入场与批处理实机验收**：`SuiyueImportSetup.PlaceInWufengScene` 已将 `Suiyue_Base.prefab` 作为 `Suiyue_WorldNPC` 部署至 `Assets/Scenes/WufengCorridor_V1.unity` 雾峰站台（`s = 14.0`）；`BuildAndReview` 与 `PlaceAndReviewInWufengScene` 在 Unity `6000.6.9f1` `-batchmode` 下均以 `EXIT_CODE=0` 通过，全部 16 组棚拍+实景截图核验完成。

# 3D 角色资产加工与导入管线（`CHARACTER_3D_PIPELINE.md`）

## 2026-12-21 团子精修 v2（中华杯）

`Assets/Models/Meshy/Tuanzi/Tuanzi.fbx` 与 `Tuanzi.png` 换成精修 v2，由 `tools/character_assets/tuanzi/build_tuanzi_showcase.py` 从 Meshy 原模（提交 `65ba4ee7`）生成，可重跑复现：

- v1 比例粗改：肚子按椭球收成圆梨形，肩部收窄，手臂绕骨轴变细（手掌只收一点），整体左右对称；头和脚不动。尾巴游离段（Meshy 把它蒙到了 LeftArm）整段平移，保持接在身上。
- v2 精修：Meshy 把正面刘海和嘴镜像到了后脑，这块网格压回光滑后脑勺，贴图同处涂成毛色；帽子、耳朵、正面刘海和脸不动。
- 只改顶点位置、法线（按面积重算，和 Meshy 原法线在原模上一致到 cos ≥ 0.97）与贴图。三角面、UV、骨骼、蒙皮权重、Walking/Running 都不变，顶点数不变；重合的接缝顶点移动后仍重合，`TuanziSurfaceImport` 的焊接、表面细化和权重平滑照常在导入时叠加。
- 未在 Unity 里实跑：导入后要看 `TuanziRigPlayReview` 的走跑、翻越、攀爬有无穿模；手臂变细后需要重跑 `TuanziPawsBuild` 更新第一人称爪子 `TuanziPaws.asset`。
- 过程文件（v0 / v1 / v2 的 FBX、贴图与三版四视图）存在项目文件夹 `zhonghua-cup/团子模型过程/`，不进仓库。

## 2026-12-21 团子展示出图（中华杯）

`Assets/Editor/Characters/TuanziShowcaseCapture.cs`：菜单「Railway/Characters/团子展示出图（三视图 + 转台）」或 `-executeMethod RailwayRenaissance.Characters.EditorTools.TuanziShowcaseCapture.Run`。只读模型，不改任何资源；在空场景里用同一套三点光出图，输出到 `Library/TuanziShowcase/<tag>/`：

- `views/`：正交 2048² 的正、四分之三、侧、背、背四分之三，以及四视图拼图 `sheet.png`
- `hero.png`（四分之三透视主视觉）、`detail/head.png`、`detail/head_back.png`、`detail/tail_clip.png`
- `turntable/frame_###.png`（默认 180 帧，一圈 6 秒）和 `turntable.mp4`（编辑器支持 `MediaEncoder` 时直接写出；不支持时只有序列，可用 `ffmpeg -framerate 30 -i frame_%03d.png -pix_fmt yuv420p turntable.mp4` 合成）

参数：`-tuanziModel <模型或预制体路径>`（默认 `Assets/Models/Meshy/Tuanzi/Tuanzi.fbx`，换成新模型时改这里）、`-tuanziMaterial`、`-tuanziTag`、`-tuanziClip Walking -tuanziTime 0.25`（取某一帧姿势，默认绑定姿势）、`-tuanziFrames`、`-tuanziTransparent`（透明底，便于排 PDF）。未在 Unity 里实跑过。

## 2026-12-12 苏星柠 Xingning

`Assets/Resources/characters/xingning_{normal,curious,excited,serious,worried}.png` 仅作为情绪参考。结合《星柠·找到了六角螺母》及序章 06–08 的对话检查角色辨识度。日常一侧嘴角先扬，好奇单侧挑眉，兴奋睁眼露齿，认真压低内眉，担心抬起眉心。苏星柠短发以原始 Meshy Anime Short Hair Remesh 三角网格为基础，保留原 UV、发色与法线贴图，星柠单独使用 _HairSoft 0、_HairHemi 0.32、_NormalScale 0.21 和 _HairSpecIntensity 0.19。默认头姿保持端正。新增发束由 strand_uv 按发根到发梢的进度和截面横向位置采样原 4096 图集的弧形发纹，颜色和法线共用坐标。无发夹侧额前发梢使用 brow_tip 连通遮罩上提。耳前发束截面沿生长方向做渐隐浅槽。侧后发直接按方位角和高度扭转原发束，后颈用 hem 遮罩上收，内衬边缘缩进发尾上方，耳后下层轻微外展。发旋上的单根弧线中段加宽，末端保留渐细。复查 Library/XN/salon.png 的同角度对比和 profile.png 的跑步视角。

XingningSetup 导入时移除 Humanoid 对 Hair_ 骨骼的自动人体映射。苏星柠没有独立眼球骨，旧 Avatar 把两个刘海根骨当作左右眼，动作重定向会拉动发根约 40 mm。使用 Hair_Fringe_XN_L/R 独立链名。待机和跑步抽样以 Head 和蒙皮逆绑定矩阵计算发根位置，偏差超过 0.1 mm 则批处理失败。

XingningSetup 仅为本角色启用 CharacterSpringBone.ConfigureShortBob。BobTip 在头部局部空间记录未弯曲链的参考点，按世界速度变化驱动各段。末节长度按前一节估算，呆毛乘 0.79，侧发、后发与刘海乘 1.06。刘海、呆毛、侧发、后发基准角频率分别为 41、27、28、25 rad/s，阻尼比分别为 0.85、0.57、0.63、0.66。根部频率系数 1.24，末端 0.88。刘海根部和末端限转 1.8° 和 4°，呆毛 5.5° 和 12°，侧发 4.1° 和 7.5°，后发 4.7° 和 9°。原地动作补足 Animator Speed 与实测前进速度之间的迎风差。转头风阻按相对头部中心的切向速度计算，速度上限 0.23 m/s，刘海、呆毛、侧后发系数分别为 1.6、2.4、5.2。星柠环境微风振幅为 0.18。

星柠预制体的 XingningWind 负责环境风。Automatic 仅在同场景存在激活的 CorridorAtmosphereController 时使用 TabletWeather.Now，世界北为 -Z，东为 +X，风向名称表示来源。其他场景可选 Outdoors 或 Indoors。每 10 秒更新天气，每 0.2 秒自头部向上 12 m、向来风 5 m 检查非触发碰撞体，跳过角色自身。露天、仅屋顶、仅迎风墙和双遮挡的风力系数为 1、0.24、0.32、0。进入遮挡后平滑衰减。没有场景风时仍保留轻微环境扰动和运动惯性。无碰撞体的封闭空间应显式选择 Indoors。CharacterSpringBone.SetWind 手动接管环境风，ResumeWeatherWind 恢复自动输入。

两侧和后脑十三条链均带 _00 上段，共 16 链 45 节。Front_Fly_L/R 为耳前细束和外侧发束，Back_LL/RR 沿后脑斜向外层分布。上述四条细束的频率系数为 0.82。Back_Outer_L/R 单独控制交错外层，频率系数 0.74。Front_Temple_L/R 控制耳前两道窄束，频率系数 0.91。八条细束的阻尼比 0.55，阵风时间偏移 0.21 秒。AutoSetupChains(true) 收集上段，重新分配连续的上段、中段和发梢权重，发夹仍完全跟随 Head。短发按链错开阵风，末段滞后上段 0.17 秒，附加横向扰动和升力，靠头皮方向削弱风压。WindReview 在固定头姿下按静风 1 秒、横风 3.5 秒、反向 2 秒、停风 1.5 秒采样，横风基准 3.6 m/s。wind.csv 按距最低发梢 0–85、85–170、170–239 mm 的三个高度带统计相对静风的平均位移，排除顶部呆毛。CheckShelter 用临时碰撞体检查遮挡。

2026-12-13 拆分上下件。prepare_xingning.py 在输出前调用 xingning_garments.split_garments，按原图集色差和高度筛选面，跨 UV 缝投票。UnderwearTop 和 UnderwearBottom 使用独立蒙皮渲染器、独立材质和原图集，分别导出 41,285 和 32,050 个三角面。BodyBase 内侧保留原拓扑的素色衬布，边缘共位，内部最多内收 1.6 mm，隐藏外件后仍有衬布。原模型没有可恢复的独立内层身体曲面。上下件权重从原网格逐顶点转移，XingningFace 同步下件 Seated 形态。XingningSetup.CheckGarmentRims 在待机、跑步、坐姿抽查绑定位置相同的顶点，变形后最大间距上限 0.5 mm。

prepare_xingning.py 使用绑定姿态身体三角面距离降低贴肤层的发骨影响，耳缘和后颈另行衰减。后颈按头骨局部空间的运动范围向后让位。运行 XingningSetup.Batch 时同时传入 -xingningFrames 和 -xingningContacts，随后执行 blender -b --factory-startup -P tools/character_assets/check_xingning_clearance.py -- Library/XN/contacts。输出每帧新穿入超过 1 mm 的顶点数、最大深度和最深点头骨局部毫米坐标。只检查静风时离皮肤超过 1 mm、头部局部高度低于 145 mm 的点。最近面法线判为内部时，再用三条向上偏斜的射线按交点奇偶性多数表决，减小折痕和翻面误判。任一采样出现超过阈值的新增穿入即抛出异常。折痕和开口处仍可能误判，不覆盖发束间自交和连续帧。

侧发、后发允许相互交叠。BobTip 用头骨上轴和未弯曲发段的径向量计算切线。相对气流切向分量超过 0.65 m/s 后，按方向与强度改变每段的临时偏向和持续偏向，3.1 m/s 达到满值。停风后临时偏向以后脑外层 5.2 秒、其他细束 3.4 秒、主束 4.2 秒的时间常数衰减，持续项在后脑外层、耳前窄束、其他细束、主束分别保留 78%、51%、69%、61% 权重，后续气流可改写。两项在原有限角之前合成，不累积位移。只在当前实例中保留，模拟重置时清空。刘海和呆毛仍自行归位。CheckDynamics 以 30、60、120 fps 记录后脑中央末节在侧风、停风 2 秒和 16 秒、逆风后停风 16 秒及瞬移后的方向。接触检查含停风后的第 437 和 467 帧，另含五种表情的 pose 采样，共 39 个动态采样。

短发及配套身体弹簧约按 240 Hz 分步积分，分别将每次速度变化限制在 1.05 和 1.2 m/s。短发模式下首帧、帧间隔超过 100 ms、根节点瞬移超过 0.5 m 时重置运动历史，单段锚点跳变超过 0.4 m 也会局部重置。XingningSetup.CheckDynamics 在独立实例按 30、60、120 fps 回放平移、上下起伏、转向、急停和 5 m 瞬移，report.txt 中 Replay 记录末节相对静止角度及骨骼位移。settle 为急停后最后一次超出发梢 0.25°、胸部 0.7 mm 或臀部 0.5 mm 的采样时刻。此测试不代表设备渲染性能。
MeasureHair 在相同姿态临时恢复发骨局部旋转，比较头部坐标下发尾最低点往上 85 mm 内的网格，输出 hairMotion.csv。偏移包含重力与气流造成的静态偏转。change_100ms_mm 记录相邻 100 ms 采样之间各顶点在头部坐标下的弯曲位移变化量均值，用于区分静态偏转与动态摆动。frames/bob 为跟随头部旋转和位置的侧后机位，依次采样待机、步行、跑步、张望各 40 帧。两枚发夹固定到 Head，发梢以连续遮罩混合至左右发骨。检查时比较无风、横风、停风后的角度并抽查跑步与转头。

2026-12-13 星柠视线和头姿。XingningFace.SetGaze(Vector2) 使用正面画面坐标，向右和向上为正，输入限制到单位圆。ResumeActionGaze 恢复按情绪自动注视。视线采用 56 ms 平滑时间，_XNGaze.xy 在 UV2 面部坐标中最多横移 4.4 mm、纵移 2.3 mm，z 是瞳孔比例，w 为眨眼权重。_XNEyeStretch 补偿不同表情造成的虹膜纵向拉伸，兴奋、好奇、认真分别修正 +17%、+8%、−11%。眼睑仍由蒙皮驱动，未添加眼球骨或眼球实体。XingningPose 让颈骨和头骨分担 35% 和 65% 的附加侧倾。日常和认真为零，兴奋 -4.6°、好奇 −7.4°（正面看发顶向画面左侧，下巴向右）、担心 -2.7°，非待机动作减弱，跑步和走路进一步抑制。Inspect 使用动作自带的俯仰和侧倾，按过渡权重淡出附加旋转，保留眼神和眉形变化。XingningSetup 在每段第 60 帧记录 roll、gaze_mm 并导出接触检查网格。随后 gaze0 到 gaze4 分别检查左、右、上、下和恢复自动，记录实际偏移。

2026-12-13 表情联动。XingningFace 在执行顺序 -100 根据动作选择情绪，挥手开心、检查好奇、跑步轻微专注，其余默认常态。SetEmotion 手动指定优先，ResumeActionEmotion 恢复自动。眼眉、口型、姿态用临界阻尼解析步进，响应率分别为每秒 19、15、11，切换时保留速度。Joy 轻抬下眼睑和一侧眉毛，Smile 主要用于常态有偏向的笑意。兴奋以 Surprise 打开眼睛、Grin 联动下颌与 Lips 的张口曲面，Blink 只由眨眼触发。好奇用 Question 和 Round，认真与担心通过 Focus 和 Concern 区分，嘴角不向下折。XingningPose 在 -80 读取 Gesture，待机时兴奋左手抬起，好奇右臂前屈，担心收肩，走跑时减弱俯仰。使用 XingningSetup.Batch -xingningFrames 检查 frames/mood、frames/gesture 每秒 30 帧的六段连续切换（每段 1.3 秒，共 234 帧），另有 expressionSideExcited 和 expressionSideWorried。

嘴部开合以同一曲面上缘抬起 23%、下缘下降 77% 分配位移，Speak 满权重中央开度增量为绑定空间 13 mm，Grin 有单独的 25 mm 开度曲线，10.5% 分配给上缘。Surprise 用左右虹膜区的横向校正减轻眼睑上抬时的纵向拉长。固定 UV 的上齿和舌面明暗在闭口时淡出。交谈节奏的基础开度为 0.32，两次正弦振幅分别为 0.30 和 0.14，过渡时混合两段状态的口型，以 0.042 秒平滑时间并入情绪开度。批处理最后固定待机姿势，顺序输出 `Library/XN/expression*.png` 便于同角度比较。

默认头姿在 Blender 绑定空间统一校正头部、形态键、头发和发骨，保留动画自身的转头。鬓发内层后梳，前片中央增加骨盆权重，肩腋、肘和髋部沿网格邻接平滑权重。坐姿使用 Seated 形态模拟受压，`XingningFace` 按 Sit_Idle 状态及过渡进度驱动，未检测真实座椅接触。检查和张望默认使用 Normal，Worried 和 Serious 降低眉形及嘴角变化。复查 `shoulders.png`、`rear2.png`、`seat.png`、`rear6.png` 和 `face4.png`。

原始头发有 19 个连通分量。保留主网格和两枚发夹，清理 16 个小分量。假人面部从下巴开始限定区域沿边搜索，移除与主网格粘连的内壳。对鬓角、耳后、颈后和前发分别计算位移，用拓扑邻接平滑影响权重，保留源发丝几何。后脑按方位角、高度和沿网格平滑的后区权重绕头部旋转，顶层向侧方抬高，发尾分区反向回收。耳上侧发单独抬升，额角下层发束跟随 Fringe 骨链。发夹与呆毛不参与后区形变。20261212 合成版只用来观察头发连接，不作为生成输入。耳下的侧向修形随下颌和耳根区域平滑衰减，所有表情共用同一基底修正。耳前短束、发夹下方的贴合层和后颈内衬补在源网格之后，沿用原发色图集。检查 hair0_-90、hair0_90、hair0_-145 和 hair0_180，同时对照跑步时 hair2 的对应角度。身体按倾斜绑定姿势分别从 Spine1 和 Hips 分配权重给 Chest_L/R 与 Glute_L/R，每顶点最多四项。XingningSetup 在自动配置发骨后调用 ConfigureBodySprings。胸部只从 Spine1 现有权重中按 (0.33 + 0.65 × cup) × smooth((1-distance)/0.61) 转移，四骨限制不变。cup 按高度与距中心线的横向距离向肩带、下围、中央连接处平滑衰减。上下件各有独立网格，沿用辅助骨和边缘权重，未单独求解布料。成对辅助骨按上帧平均位移和速度施加回中力，系数为 76 和 4。胸部刚度 195、阻尼 14.7、惯性 0.47、加速度响应 23、平移增益 0.91、位移上限 12.8 mm，臀部刚度 228、阻尼 19、惯性 0.34、加速度响应 18、平移增益 0.49、上限 4.1 mm。角色局部横向和纵向加速度按区域衰减，内部形变从 7 到 14 mm 逐渐提高刚度，最大增幅 55%。-xingningFrames 同步输出 surface.csv。MeasureSurface 对相同姿态分别烘焙正常网格和仅将 Chest_L/R 恢复到预制体局部姿态的网格，记录表面最大位移毫米数和超过 2 mm 的顶点数，复原后再拍摄。烘焙结果已包含导入倍率，校验高度后直接计算差值。独立测试在各状态第 12 至 45 帧记录骨骼局部偏移换算的世界毫米值。冻结动画后静态下垂分别为 0.46 和 0.20 mm。rear1、rear2、rear6 是走、跑和坐姿斜后方抽帧。坐姿采用预制形变，未模拟真实接触和衣物碰撞。

XingningPose 在 Humanoid 求值之后、发骨模拟之前按动画状态与过渡进度调整姿态。Idle 和 Idle_LookAround 放松上臂和前臂，胸椎前倾补偿 3°，步行补偿 2°，维持原视线。Walk、Run 调整颈骨方向，保留原动作的转头与身体升降，在角色局部坐标内对头部旋转与颈部方向做指数平滑，响应分别为每秒 13 与 16。俯仰和侧倾向局部基准的混合量分别为待机 38%、步行 65%、跑步 49%，保留主动张望。跑步上臂后摆超过 40° 时收回超出部分的 74%。不移动骨骼关节位置、不改共享控制器。用 XingningSetup.Batch 加 -xingningFrames 生成 Library/XN/motion.txt 和 frames/profile0000 至 0119，按待机、步行、跑步各 40 帧检查。记录依次为状态、帧号、模型局部头颈与髋位置、左右肩肘腕位置及头骨世界欧拉角。

呆毛沿网格连接找出原先双端相连的 3356 个顶点，封住原连接面，从发旋中央重建单根渐细的开放弧线，沿曲线进度混合两节发骨。耳上补顺发流的短束，后颈缩短内衬，侧后方仅收拢外沿突起。复查时同时看正面、斜侧和受风侧面。Blender 编辑源文件生成在 Library/XN/Xingning.blend，内含打包的身体和发色贴图，Unity 的材质、物理组件和动画控制器由 XingningSetup 配置。

短发适配以 `Assets/Resources/characters/xingning_normal.png` 为准。原始短发带有融合的展示头模，重建时先切除下巴和颈部，再分别调整内壳、眉间主刘海、发夹侧留白、鬓角和后颈。保留身体头型。现有十六条发链，后发左、中、右三条按横向距离共享权重，每顶点最多保留四项并归一化。短发使用头部和胸部球体保护，不使用长发的手臂推开规则。复查 `Library/XN/face0.png`、`face2.png` 及 `hair{0,2,8}_{-50,50,155}.png`，对应待机、跑步和受风时的斜侧与后侧视角。注意眼角、颊侧和颈部有无发片穿出。

独立素体预制体为 `Assets/Prefabs/Characters/Xingning.prefab`。以原模型 1.70 m 为基准缩放到约 1.50 m，翘发另计。未放入正式场景。重建时在项目根目录运行 Blender 5.2，两个参数依次为 20261205 Anime Girl Rigged 和 Anime Short Hair Remesh 300k 的完整 ZIP 路径。

```text
blender -b --factory-startup -P tools/character_assets/prepare_xingning.py -- BODY.zip HAIR.zip
```

此脚本依赖这两份网格的姿态、尺寸及 UV。导入后从 Unity 菜单 `Railway/Characters/Xingning/Rebuild` 重建。身体与短发独立使用各自的 Albedo、Normal 和 AnimeToon 材质。发根跟随 Head，两侧鬓发、两侧刘海和翘发各一条双骨链。通过 `CharacterSpringBone.SetWind` 施加风。

`Xingning.overrideController` 继承岁月的动作状态机，Walk、Run 替换为原包的 Humanoid 片段。原地播放，位移交给调用方，Jump 预览也不施加角色整体起跳位移。Speed 从 0 依次越过 0.1、3.5 切换走跑。IsTalking、IsSitting 为布尔值，Wave、Inspect、Jump 为触发器。待机状态为 Idle，张望为 Idle_LookAround。`XingningFace.SetEmotion` 支持 Normal、Excited、Curious、Serious、Worried，默认自动眨眼，也可调用 `BlinkOnce()`。

短发按连通网格平滑法线，材质使用 AnimeToon 的丝缎光泽、环境明暗与贴图柔化。身体网格 UV2 保存未截断的面部坐标，眉毛按原图集色差调色，AmberEyes 根据左右眼睑轮廓分别裁切程序化虹膜、瞳孔和高光，仅身体材质启用 `_TOON_LIPS`，重新导入时保留第二套 UV。该分支淡化底图原有嘴线，并读取顶点色蓝通道调暖脸颊，_CheekWarmth 由 MaterialPropertyBlock 逐实例控制，日常为 0.13，开心最多 0.45。固定的 Lips 蒙皮网格沿面部曲面生成，使用同一份 XingningLips 材质。XingningFace 将身体 Smile、Frown、Grin、Speak 权重同步到 Lips，Talk 通过动画时间控制开合，退出后回到当前情绪的开度。当前为节奏口型，未接语音或音素分析。

批处理另加 `-xingningFrames` 可在 `Library/XN/frames/` 输出九个动作各两秒的 body、head 两路 PNG 序列，按 20 fps 读取。报告同时检查交谈开口峰值和结束后闭口值，`talkOpen.png` 为张嘴特写。

以 Unity `-batchmode -executeMethod XingningSetup.Batch` 启动独立检查，保留图形设备，省略 `-quit`。自动重建后进入空场景播放，输出在 `Library/XN/` 下，包含动作及面部截图、闭眼特写和 `report.txt`。测试直接进入指定状态，固定姿势下比较无风、加风、停风后的翘发角度。正式场景交互、全周期接触和移动端性能需另测。

## 2026-12-05 岁月 Meshy 换版

全身复查加入耳轮与鬓发间隙、双侧抬臂后发修正形态和双膝屈曲修正形态。播放时 `CharacterSpringBone` 依据肘部后摆平滑驱动同侧后发的让位形态，七条发骨链继续模拟惯性、碰撞和风。 `SuiyueLegPoseCorrection` 只装到有膝形态的岁月预制体上，柔和限制极端屈膝和摆动脚踝下垂，保留常规站姿。独立 Play Mode 的同一跑步帧中，落入手臂代理胶囊的发网格顶点从 9,060 降至 3。冻结身体姿态下的换向风使发骨局部角最多变化 32.00°。三视角全身照、耳部、跑步及发丝受风演示位于 `Library/SuiyueMeshy20261205/FitAndMotionReview/`。跑步屈膝极限帧仍有一小处轮廓折痕，主场景与整段运动的实机验收仍需检查。

耳甲补了浅凹形体与 4K UV 区域内的柔和阴影。岁月发束的运动启用 `Animator.Speed` 相对气流和跑步节拍驱动，与已有移动阻力连续过渡。实际角色前进速度优先计入，原地动作补足差值。发根仍绑定 Head，跑步靠发尾的七条骨链、碰撞与避让形态共同表现。独立 Play Mode 先录换向风，停风并预跑后录完整 Run 周期，结果统一保存在 `Library/SuiyueMeshy20261205/EarAndRunReview/`。

耳廓第二轮分开耳轮、耳甲凹面和耳屏，4K 贴图只局部处理凹面与外缘。衣边第二轮依据浅色衣料邻域清理烘焙暗线，并补查肩带最高处。对比原始 Mixamo 跑步与原库跑步后，岁月 Run 使用原库动作，控制器将一个步态周期定为 0.72 s。 `SuiyueLegPoseCorrection` 在跑步支撑相探测脚下表面并施加脚部 IK，摆动相限制尖脚角度，膝部只驱动形态键。双肘依据步频在身侧交替摆动，进出跑步时脚部和手臂 IK 随 Animator 过渡平滑加权。

当前底模的胸部与臀部各绑定两根辅助骨，由已有 `CharacterSpringBone` 加速度与阻尼模型驱动。局部权重最多保留四个归一化骨骼影响，胸部位移上限 3.6 mm，臀部 2.6 mm。独立 Unity Play Mode 的跑停检查观察到中间 IK 权重并确认停稳后回到 0。跑停实录与数据在 `Library/SuiyueMeshy20261205/BodyMotionReview/`。穿上水手服后需和裙腰、上衣与挂件一起复查这四个部位，雾峰实景跑停仍待验收。

岁月 3D 底模新增 11 个表情形态，包括闭眼、双侧单眼闭合、眉形和轻微口角变化。 `SuiyueFaceController` 默认启用定时眨眼及轻微待机表情，供 3D 交互调用的接口包括 `SetEmotion` 和 `BlinkOnce`。现有眼睛随 UV 眼睑表面压合，口型与 3D 对话接线仍待制作。发顶两条短链只影响外层发梢，发根与发际线保留 Head 权重。头发现在有九条活动链，独立 Play Mode 验证睁闭眼、微笑和发顶在跑动、受风两种条件下的响应。

眉耳近景精修根据原始底模的三维眉带定位 UV，在原生 4K Albedo 上清除旧眉残迹与上眼睑杂线后重画渐细眉弧；眉形继续随既有表情形态变化。耳廓调整集中在靠外轮廓，收顺露在鬓发之外的耳轮与耳垂，耳甲继续保留凹面与局部阴影。独立 Play Mode 对照睁眼、闭眼和耳侧视图。

本轮在三维位置定位双内眼角杂点、唇线和鼻翼，新增鼻尖与唇缘微量体积，贴图处理仍保留 4K。耳部新增对耳轮内脊，并平滑重雕范围的角法线。发束沿重合 UV 缝平均法线，减弱原始法线贴图幅度。 `RRAnimeToon.shader` 的 Hair Satin 参数默认关闭，岁月发材质使用它柔化自阴影与方向性高光。发丝的纯 Albedo 对照和 Unity 有光近景用于区分颜色与受光断带。

第二版 ZIP 的静态素体与贴图与上一版逐文件相同。动作 FBX 新增 60 fps 的 `FunnyDancing_01`，随资源导入，现有 NPC 状态机继续使用原九个状态。Blender 发型调整压低前发际、遮住后脑露出的头皮，并给两颊及跑步摆臂留出空间。头顶根部由 Head 固定，五条后发链和两条鬓发链共 19 根辅助骨由 `CharacterSpringBone` 驱动，沿用头、躯干和手臂碰撞。衣边由 `retouch_suiyue_garment.py` 在本批 UV 范围内用邻近布料提亮烘焙暗边，原始 4K 贴图另存。该脚本由 Blender 管线调用，需要外部 Python 的 NumPy 和 OpenCV。

- 新素材来自 12 月 3 日的 `Anime_Female_Rigged` 动作包和 12 月 4 日的 `Wavy_Hairstyle_300k` 发型包。将两个 ZIP 的 FBX 与 PNG 解到同一目录，在 Blender 5.2.2 下运行 `--background --python-exit-code 1 --python tools/character_assets/prepare_suiyue_meshy.py -- <解包目录> <输出目录>`。将合成 FBX 作为 `Suiyue_Meshy_Base.fbx` 放入 `Assets/Models/Characters/Suiyue/`，动作 FBX 同目录，四张贴图放入 `Textures/`。
- 素体为带完整颅顶的 1.70 m 新网格，保留 298,363 个三角面和原 24 根骨骼。发型源含展示假人，利用对应 UV 剥离假人后保留 297,232 个三角面。两件素材均未执行减面。Blender 验证覆盖 FBX 重读、网格权重及正面、侧面、三分之四视角。
- 新素体与头发各使用同包自带的 4096×4096 Albedo 和 Normal，保留原生尺寸。旧版 8K 贴图与原 `Suiyue_Base.fbx` 保留用于旧版对照。
- Unity 入口是 `SuiyueImportSetup.BuildAndReview` 或 **Tools → RailwayRenaissance → Characters → Build Suiyue Base Prefab**。构建会更新原预制体路径下的网格、材质和状态机引用。进雾峰走廊使用同菜单下的 **Place Suiyue In Wufeng Scene**。

2026-12-08 嘴部重建（`rebuild_suiyue_mouth.py`，取代 `add_suiyue_mouth_interior.py`）。Meshy 原唇只有一层外皮，唇线处是互相折叠的碎面和针孔：45° 出现黑色碎笔触、白色月牙（透过唇缘与口腔之间的空隙看到背景），侧面唇像刀片，口腔一靠近唇缘就透出暗环。现做法：删除唇红区外扩 1.2 mm 内的全部原始面（顶点保留为游离点，索引不变）和唇后方的内侧碎片；在静止位置焊接后的皮肤上找唇洞外轮廓（清掉捏点和“耳朵”面，直到成为单一闭环）；从轮廓顶点直接长出参数化唇网格：10 行唇面（深度取原唇正面投影，轮廓锯齿两行内过渡到平滑轮廓，列按弧长在唇缘上均匀单调分布）、4 行 0.9 mm 圆卷边、5 行内唇衬里，最后一行就是口腔前环，口腔与之同列，整嘴是一个封闭曲面。嘴角处原网格上下唇本来分开（静止重合、张口分离），该点拆成上下两列。形变键：唇面行按 Mouth_A 中的实际运动区分上下唇取原顶点位移，再在同侧列间做 σ=3 列的高斯平滑（去掉原 O 口型的竖褶）；卷边和衬里跟随本列唇缘，口腔前 6 环渐隐；下牙与舌（60%）跟随下唇中段。上牙弓加宽到 ±12.2 mm、两端前磨牙高度收到接近 0 藏入颊内，牙色块两侧压暗。唇面 UV 按“列×行”排入反照率 2176–2368 × 1760–1840 的空闲块，由 `paint_suiyue_lip_patch.py` 从原唇绘制正面投影转印（第 0 行就是原皮肤颜色，接缝不可见）；该块法线压平。输入必须是仍带原始唇的 FBX（提交 8280768d7 的版本），脚本文件头有命令。验收近照 `Library/SuiyueCloseup/q*`（对照基线 `w*`）。遗留：原网格嘴部以外仍有少量翻面细三角（Blender 实体图里的小黑三角），未处理。

2026-12-09 R5（同一脚本迭代，回滚标签 `suiyue-mouth-r4`）：①口腔前环移到牙齿正前方（上 y=-0.0803/z=1.4945，下 y=-0.073/z=1.479，且离原表面 ≥3 mm）：上唇内侧竖直贴住上牙前面，剖面是楔形而不是水平薄片（参照用户给的灰模剖面参考），唇从 2 cm 长的“管”变成约 5 mm 厚的唇球；上唇圆卷边约 1.8 mm、下唇 1.6 mm，唇红向唇缘回收 1.6 mm（上）/0.6 mm（下）；上唇回收多于下唇会从下方仰视露出缝，两唇要一起前后调。②静止时上下唇重叠 0.8 mm（GAP=-0.0008），并对每颗牙做射线检查：静止与 Smile/Sad/Pout 的 1/3、2/3、满权重下，从 0/±20/±35/±45/±55/±70° 和 ±15° 俯仰看都不能透出牙（否则整颗后移）；`Library/SuiyueWork/gapcheck.py` 可复查。③下颌：每个张口键按下唇中段下落量算转角（铰点 y=0、z=1.500，A≈5°），皮肤只补“原键还没做到的那部分”旋转，下巴 A 中下落约 5.5 mm；下牙、舌（85%）、口腔下半环随颌转，上牙和上腭不动；下巴区形变量按静止位置焊接后做拉普拉斯平滑，去掉原键褶皱且不会裂缝。④嘴角：唇缘行在半宽 70% 以外向上下唇平均运动过渡，张口时嘴角收成尖而不是竖直截断；张口键上唇中部上抬约 1 mm，开口呈椭圆。⑤单颗牙（上牙弓整体后移 1.5 mm 给上唇留厚度，下切牙抬高 2.5 mm 在上牙后形成咬合重叠，牙冠近龈处收窄）：上 5+5（中切/侧切/尖牙/两颗前磨牙）、下 4+4，超椭圆截面沿牙弓弯曲、牙冠外倾、切缘圆角、牙间隙 0.12 mm，每颗牙在牙色列上横向映射（两侧压暗 26%）；舌背抬高，A/O 时露在开口底部。⑥近照工具新增 `-cuBg green|purple`、`-cuPitch`（负值=仰视）、`-cuPoses rest,A@50,...`、`-cuMat clay`；剖面/线框图 `Library/SuiyueWork/bl_section.py` + `plot_section.py`。下巴原网格有一条 <0.1 mm 的开放裂缝（静止时是白色小勾，张口会裂开），脚本把这类近重合的开放边顶点在所有形态键里焊在一起。遗留：张口时侧面上唇仍偏薄（唇红只有约 3 mm 高，再加大卷边会从仰视露缝）；原 Meshy 网格下巴静止时本身有褶（灰模可见，未改脸型）；唇色仍偏浓（本轮按要求未重绘）。

2026-12-06 形变键修复。`shape_key_add` 必须传 `from_mix=False`：Blender 默认把此前各键混进新键，导致位移逐键翻倍。本次补回 `Mouth_A/I/U/E/O`（嘴唇表面封闭，没有口腔，只做唇形变化）。当前 `Suiyue_Meshy_Base.fbx` 只移植了形变键数据，网格、骨骼和权重保持原样；脚本里单独成网格的指甲改动尚未导出安装。独立 Unity 6000.6.9f1 工程确认身体 20 个、头发 2 个形态，最大位移与 Blender 一致。修复前文件在 `Library/SuiyueMeshy20261205/BeforeShapeKeyFix/`。

`bind_suiyue_fingers.py` 按素体的手指截面拟合双手各五条三节骨链。指尖局部加密，平滑截面延伸到指节过渡区。指蹼向掌根收回，指尖按连通片分配权重，指根沿真实拓扑平滑过渡。十枚短甲以轻微凸起贴合现有手指网格，甲面和浅色甲沿经 UV 插值烘入 4K 底色图。指侧的烘焙暗点按手部 UV 范围用邻近肤色修补。成品身体网格为 348,674 面。`SuiyueHandPose` 读取 `WorldCharacterMotionLibrary` 的放松和整手抓握角度，混出待机、跑步和挥手手型。`SetHandPose` 接受共享手型和混合权重。竖中指姿态按岁月的骨架校正中指三维伸展线，分别调整相邻手指的指根和末节，并限制拇指朝屈曲食指的对掌角。独立 `BuildAndReview` 核对 30/30 Humanoid 指骨、常用手型、中指屈角与相邻指尖的投影间距，并对同机位的烘焙蒙皮进行位移检查。近照和报告见 `Library/SuiyueMeshy20261205/MiddleFingerReview/`。
- Walk 和 Run 使用原始动画 FBX 中的两个 take。Blender 重导骨架曾改变抽帧腿部姿势，因此保留原始 FBX。独立 Unity 6000.6.9f1 工程确认新版包三段动作均为 60 fps Humanoid，回写主项目时保留原预制体和控制器 GUID。独立工程的 Play Mode 棚拍位于 `Library/SuiyueMeshy20261205/RevisionReview/`。本次七条骨链启用后，在冻结身体姿态的加风检查中，发骨局部角变化最大为 22.90°。后发碰到摆臂时优先向身后让位，跑步抽帧仍可见局部发束与上臂相交。雾峰实景仍待验收。

本轮将岁月的 `Happy` 收为浅闭口笑。Blender 导出的笑眼和嘴角形态减幅，`SuiyueFaceController` 将笑眼、抬眉、嘴角目标权重分别调至 44、8、66。发顶、鬓发、后发分别设置 5、12、22 mm 的重力下垂目标，求解使用世界重力，发根固定，沿骨链逐段增大响应。目标值用于求解，实际位移受发束朝向、角度限制及碰撞影响。

独立 Unity 6000.6.9f1 的 `BuildAndReview` 通过。固定姿势和零风时，开关重力两次稳定后，`Hair_Back_LL` 末端的向下位移最大，为 15.59 mm。运行时眨眼和浅笑分别达到 99.3 和 65.8 的形态权重。近照、重力对照和报告位于 `Library/SuiyueMeshy20261205/SmileGravityReview/`。本轮验收覆盖角色预制体的 Play Mode，雾峰场景待实景验收。

中分两侧的额前刘海各增加一条 `Hair_Fringe` 短链。权重由发际向发尖递增，短链随世界重力、跑步惯性和风力更新。每节有独立摆角范围，并以头部朝向限制向额头内侧的变化。现有鬓发和发顶继续使用各自的链。独立 Unity `BuildAndReview` 通过。无风静止时刘海骨链末端最大下沉 2.17 mm，侧风和跑步下的最大局部转角变化分别为 14.07° 和 10.67°。近照及报告位于 `Library/SuiyueMeshy20261205/FringeReview/`。

发丝精修由 `retouch_suiyue_hair.py` 从 Meshy 原片重建 4096×4096 发色图。它减弱发束上的烘焙亮块，并依据局部梯度保留和增强顺着发束的细纹。红色蝴蝶结和透明通道保持原像素。材质的 `Hair Satin` 软化了直接受光、反射和轮廓光，同时将法线贴图强度调为 0.20。独立 Unity Play Mode 通过，包含原有 11 条物理链的运行回归。同机位改前、改后图在 `Library/SuiyueMeshy20261205/FineHairReview/`。

手部验收相机以绑定时的手背方向为准，随腕骨转换到当前姿势。每组张手和手势近照由同一份冻结蒙皮拍摄手背、掌心和侧面。正侧机位沿中指末节甲面的切向正交拍摄，保留斜侧机位观察指缝。甲面按手指位置和手背表面法线限制。指根沿网格连边扩大混权范围，`Middle_Web_Left/Right` 随对应手的收指阶段为指蹼和中指近节补形。新增验收位于 `Library/SuiyueMeshy20261205/HandSidesReview/`。

> 适用范围：全面 3D 化战略转型（2026-11-28）后，所有自研 / Meshy AI 生成的二次元三渲二 3D 角色（含底模 `*_Base` 与换装套件）。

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
| `Assets/Models/Characters/<Char>/` | 岁月当前模型为 `Suiyue_Meshy_Base.fbx`。Walk 来自 `Suiyue_Meshy_Locomotion.fbx`，Run 及其余已绑定状态来自 `Suiyue_Anim_Library.fbx`。贴图与材质分别在 `Textures/` 和 `Materials/` |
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

### 苏星柠手部（2026-12-15）

`prepare_xingning.py` 调用 `bind_xingning_fingers.py`，按 20261205 原模两手各自的弯曲截面拟合每指三节骨与一个不参与蒙皮的指尖标记。焊接 UV 重合点用于计算连通域，保留源 UV 接缝，按指尖连通域限制权重扩散，手腕在原模左侧 32 mm、右侧 46 mm 范围内过渡。身体 UV2 在 (32,32) 周围预留指甲区域，由 RRAnimeToon 的 _TOON_LIPS 分支绘制短甲。更换原模后需重新测量骨链和指缝。

`XingningSetup.Build` 排除 XN_ 自定义指骨的 Humanoid 自动映射，预制体的 `XingningHands` 在 XingningPose 之后运行。Play(pose,leftHand,seconds) 默认举右手 2.4 秒，Relaxed 放下手，切换姿势会清空该手逐指覆盖。SetDigit(leftHand,digit,degrees,spread) 接受近端到远端三个弯曲角，传 null 释放单指，张开角限制在 ±22 度。握持与捏取是预设姿势，不检测道具表面。

播放时选中场景里的 Xingning，在 Xingning Hands 面板切左右手，按钮预览 8 秒，滑块调整单指。批处理用 `-batchmode -executeMethod XingningSetup.Batch -xingningHands`，保留图形设备且省略 -quit。生成 Library/XN 下 digit、side、arms 开头的图片。检查每手 20 个节点和中指高于食指、无名指、小指至少 35 mm。通过标记为 XN_HANDS_PASSED，仍需目检弯曲和物体接触。

手势回归还会单独抬右手，在竖中指姿势上通过 SetDigit 伸展食指，检查食指与中指都高于无名指，标记 XN_DIGIT_OVERRIDE_OK。WorldActionWheelReview.Batch 在走廊播放时临时放入苏星柠，验证切换目标、点击手势和右手指尖高度，退出时不保存场景。

星柠手势的形状校正（2026-12-15）。竖中指与比耶的伸直指在 XingningHands.ExtensionOffset 按左右手、指节分别补偿网格中心与骨轴的偏差。表内为相对掌面坐标的各节绝对角度，不逐节累加。比耶时掌心朝外，食指和中指分别向外展开 18°、15°，无名指与小指分开设定弯曲量。SetDigit 指定的手指跳过自动校正。验收需同时查看 digitLeft、digitRight、sideLeft、sideRight 与 arms 的 MiddleFinger 和 Victory 图。

比耶回归记录 XN_VICTORY 左右手食指与中指指尖间距和两根伸出指相对收拢指的最小垂直高度差。当前星柠预制体以 43–85 mm、至少 45 mm 检查手势是否塌陷。阈值只用于角色预览，未定义通用人体尺寸。

前臂旋转与衣缘（2026-12-15）。bind_xingning_fingers.py 每侧另加两根 XN_Twist 辅助骨，XingningHands 以网格绑定矩阵定义屈肘平面，沿前臂逐步传递腕部旋转。xingning_garments.py 在拆分衣片前按原网格邻接平滑腋下与肩带的权重，阻止小臂牵动上衣。-xingningHands 在比耶时核对上下衣片边缘与身体，边缘重合不能排除衣片内部拉扯。

肘腕校正补充。每侧 XN_Elbow 支撑骨分担屈伸，原始模型的弯曲左肘在伸直时沿横截面回收，最大 15 mm。计算屈肘平面前归一化两段方向，腕部使用绑定旋转计算轴向转角。比耶时小指的近端收向无名指，末节保留指腹空间。检查图 elbowLeft、elbowRight 用于对照正面的 armsVictory。

星柠小指比例。bind_xingning_fingers.py 在原始弯指姿势校准右手关节，按同手无名指三段总长的 79% 定小指骨链长度。此值为角色造型选择。按指节轴向分配长度调整，径向收窄从根部 6.5% 渐增至末端 15.5%，以蒙皮权重过渡到掌部。所有形态键同步位移，指甲沿用原表面 UV2。xingning_garments.py 在左右腋下对称扩散权重，截取四骨前平滑接近截断值的次要权重。运行 XingningSetup.Batch -xingningHands 核对 XN_PINKY 两侧比值在 0.76 至 0.82 内，并查看伸掌、握拳、比耶侧面和 armsVictory 腋下衣缘。
伸掌时四根长指也使用 ExtensionOffset，左右手小指与无名指各自校正横向偏转和屈伸。手动 SetDigit 保留输入角度，握拳与比耶的弯指不套用伸掌补偿。

### 星柠比耶与衣缘复查

比耶时左右分别控制小指、无名指和拇指的三节角度，右掌稍向外转。绑定时只沿相连网格平滑掌指交界。参考 [V 手形](https://www.aisa.solutions/asl/signs/letter-v) 的收指方向。运行 XingningSetup.Batch -xingningHands 后，检查 Library/XN 内 fold、foldSide、strap 两侧近景和 armsVictory，再运行以下命令。

```
blender -b --factory-startup --python-exit-code 1 -P tools/character_assets/check_xingning_fold.py
```

工具读取比耶保持帧的 BakeMesh，限定在两指第二指间关节中点附近 90 mm。按各顶点最大权重骨骼分组，跨组的过渡三角面跳过。三根折指之间或小指与邻近非手指表面相交时失败。无名指和拇指与其他近邻表面的交点另列，需结合指根折痕人工复查。不能据此推断整个过渡动画无穿插。

皮肤使用 RailwayRenaissance/AnimeToon，_SkinForm 为 0.6。上下衣料仍走同一着色器，关闭皮肤塑形，法线强度 0.19，高光强度 0.035，面部和头发顶点蒙版归零。身体与衣料保留相同的接缝纹理，用顶点 alpha 存储沿网格扩散的覆盖率，_FittedTrim 为 0.78 时绘制窄包边。其他材质默认 0。右肩带依据原始侧倾姿势单独平滑腋下接头。查看 XN_SKIN 核实播放时绑定。

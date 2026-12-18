# 雾峰线 Phase 1 3D 开放走廊（WufengCorridor_V1 · 8.32 km）

## 动态天气、GPU 浅水物理、积雪足迹、实用雨伞与列车联动（2026-12-14）

- **动态天气系统（默认开启自动连续演进）**：`CorridorWeatherController` 与 `CorridorWeatherState` 驱动 7 档气象（晴朗/多云/阴云/细雨/暴雨/小雪/暴雪）、昼夜温差、阵风方向与暴雨远雷；直接注入 `CorridorAtmosphereController.ApplyTime` 与 `WufengLight.hlsl` / `WufengWind.hlsl`，统一控制云量、太阳柔化、暗天站灯提前点亮以及室外地形/站房/岩石/草木湿润与坡度积雪。`F9` 循环天气、`F10` 开关自动流转；`WufengCorridorExploreUI`「摄影与天时」页签提供快选与客观气象读数；`WufengWorldReview.Batch` 锁定晴天保持基线零回归。
- **高级实时浅水物理（Virtual Pipe Model）**：`CorridorSurfaceWater.compute` 与 `CorridorSurfaceWaterSim` 维护视点跟随滑动水文窗口（PC `256×256 @ 0.5 m` GPU Compute + `AsyncGPUReadback`，Android/无 ComputeShader 自动降档至同方程 CPU `128×128 @ 0.75 m`），按真实起伏地形高程、渗透率与屋顶/伞下遮蔽实时计算降雨汇流、洼地积水与日照蒸发，通过 `_WufengWaterSimMap` 在 `AnimeTerrain` / `AnimeStation` 渲染坡面径流 FlowMap 拉丝、水镜天空反射与多相位雨滴同心涟漪（启用后接管 `WufengSite` 静态 24 圆水洼）；`CorridorCreekWater` 同步暴雨涨水与暴雪霜冷。
- **积雪踩踏足迹与踩水反馈**：`CorridorSnowTrailSim` 维护 `512×512`（移动端 `256×256`）滚动雪印/湿印贴图（`_WufengSnowTrailMap`），`CorridorFootstepFluidFX` 读取 `CorridorProtagonist` 真实脚骨与 `0.20 m` 五鼠坐标注入浅水波纹/水花/衰减湿靴印/积雪压痕，并在列车行经时压出轮轨雪槽，降雪时旧雪印自然回填。
- **实用功能雨伞与隐性暴露结算**：`CorridorUmbrella` 运行时生成 8 骨长柄伞并挂接 `CorridorProtagonist.RightWrist`（`WorldActionWheel` 新增「撑伞/收伞」，上车/五鼠/翻越自动收伞），提供真实遮雨雪粒子、伞下干区+伞檐滴水、伞面听雨音效；隐性淋湿/寒意不在 UI 外显进度条，仅在未遮蔽暴露超阈值时最终作用于 `CrewVitals.SpendWeatherExposure`。
- **NF-5K 列车联动**：`CabSimulationDriver` 新增 `WeatherRailGrip` 与 `WeatherAmbientC` 可选回调，按铁路「湿轨陷阱」模型动态调整轨面附着系数（细雨初湿最低约 `0.42`，暴雨冲刷回升至 `0.62`，`SandOn` 撒砂恢复）；`CabWindshieldWeather` + `CabWindshieldWeather.shader` 在前挡风玻璃渲染重力雨滴、风压流线、低温边角起霜与极坐标刮雨器清扫遮罩。
- **程序化粒子与音效**：`CorridorPrecipitationFX` 与 `CorridorWeatherAudio` 全程实时生成（零静态预制与大体积音频），遵守 `GameData.EffectsLevel` 与室内低通滤波。
- **专项验收**：`WufengWeatherWaterReview.Batch`（报告与截图在 `tools/world_review/weather_water_v1/`），Unity `6000.6.9f1` 批处理已零报错通过（`WATER_CONSERVATION_OK gpu=True err=0.00%`、`UMBRELLA_OK`、`SNOW_TRAIL_OK`、`CAB_LINK_OK lightRainGrip=0.42`、`WUFENG_WEATHER_WATER_REVIEW_OK`），且 `WufengWorldReview.Batch` 晴天基线零回归通过（`WUFENG_WORLD_REVIEW_OK`）。

## 3D 动作轮盘

林彪悍在车外步行时，可按 `K` 或点击屏幕右下角的「动作」打开独立轮盘。滚轮逐项循环，点击项目直接执行，中央按钮或回车执行当前高亮项，`Esc` 收起。轮盘打开时阻挡视角缩放和步行输入。伸左掌、伸右掌与竖中指走既有动作入口。三米内有岁月时，可切换目标使用她的挥手、浅笑、惊讶和恢复自然表情。

`WorldActionWheelReview.Batch` 在已有走廊场景的隔离副本通过。合成键盘和滚轮输入覆盖呼出、循环选中、镜头距离隔离和回车确认。UI Toolkit 屏幕命中测试与指针事件覆盖入口按钮、目标切换和扇区按钮，确认触发岁月浅笑。报告在 `Library/WorldActionWheelReview/report.txt`。触屏设备仍待实机验证。

## 操控角色 1 · 林彪悍

车外第三人称的竖中指手势为每个指节设置弯曲角。Blender 四根长指的 Bone Roll 以掌骨横向为依据，输出 Y/X 骨轴并关闭附加末端骨。Unity 在 `LateUpdate` 从缓存的局部静止旋转叠加手势，收拳用掌面校准的弯曲轴，伸掌才使用外展。拇指使用这副骨架标定的局部四元数关键帧，以 `Quaternion.Slerp` 先过渡对掌，再收紧近节和末节。收手反向经过这些阶段。参考 [Valve Skeleton Poser](https://valvesoftware.github.io/steamvr_unity_plugin/articles/Skeleton-Poser.html) 和 [Meta 手部姿势编辑](https://developers.meta.com/vr/documentation/unity/unity-isdk-creating-handgrab-poses/)。

共享姿势库提供放松、整手抓握、指尖捏取、按键、拨杆、握拳、指向和竖中指。其他角色可调用 `SampleHandCurl(pose, digit)` 获取近端至末端的角度，再调用 `ThumbOpposition(pose)`。交互方通过 `SetInteractionHandPose(left, pose, weight)` 混合对应手的局部关节，手腕位置和释放时机仍由交互方控制。轮盘中的伸掌继续使用各手的展开姿势。

先校准骨骼，再通过修正形变恢复屈曲指节体积。伸出的中指用绑定姿势的近节和末节蒙皮网格推导伸展方向，同时驱动中指根部体积修正。八处掌指关节形状在高屈曲时补手背隆起及掌侧压褶。握拳形状同时塑造大鱼际、小鱼际与掌心浅凹，并在腕口前淡出。掌根到腕口用渐变权重交接 Hand 和 Forearm。`RightGestureWrist` 随竖中指手势的转腕阶段混合，只缓和掌根贴近腕口的皮肤折痕，形变在布边前衰减。局部法线沿相连网格做平滑，由 Unity 从 FBX 导入。甲缘按连续遮罩切分原有皮肤三角形，沿交点插值 UV 和蒙皮权重，指甲和皮肤共用边界顶点。

Unity 评审分别拍手背、两侧与掌侧。掌心正视机位以食指和小指的指根确定掌宽方向。定姿检查拇指末节在掌宽方向对指束的覆盖，记录指腹采样中心越过食指中线的距离，以及它与食指、无名指中节表面的最近采样距离。两次翻腕和保持帧检查网格相交。加 `-recordHandReview` 可在 `Library/ProtagonistConcept20261201/hand_recording` 输出 24 fps 连续帧，并逐帧检查抬手和收手期间的手指网格相交。

左右手各有一根掌肉辅助骨，挂在腕骨下，分担拇指根部转动对虎口皮肤的牵拉。三节拇指主骨继续驱动指节，辅助骨只控制掌根软组织。Unity 检查其父骨和实际转角，并把辅助骨蒙皮区域纳入掌面穿模检测。

重新分配已离开虎口的拇指皮肤权重时，以网格位置和两节指骨的实际弯折轴为准，修正旧模型中整块仍绑定到腕骨的皮肤。靠近虎口的顶点逐渐恢复腕骨和拇指骨的混合。旧权重对照见 `Library/protagonist_thumb_rebind_weights.log`，新版翻腕回归见 `Library/unity_thumb_edge_review.log`。

FBX 检查在腕口范围找到 247 条皮肤与布料共用的边，未发现单独开放的皮肤边，并确认十根手指均有指甲材质面。详见 `Library/protagonist_cuff_nails_audit.log`。

抓握和拨杆姿势在计算屈曲角时先抵消一部分底模自带的勾指，并减小末节卷入掌面的幅度。拇指对掌量随姿势变化，为食指和掌面留出空间。Unity 评审检查四种姿势的四根长指，近节与中节之间的夹角不得达到 89°。

掌根靠手臂的一侧沿浅弧收进袖口。皮肤延伸到网格上厚袖口的凸缘，并与布料共用切分顶点。腕部蒙皮仍按实际关节位置过渡，布料 UV 修补沿凸缘分界。

贴近皮肤的 12 毫米袖口使用原布料材质。每侧腕口共用一块与附近袖布明度接近的图集样本，沿布面连续映射 UV，以消除逐面取样形成的斑驳。指甲保留分指曲面和独立材质。

车外第一人称复用角色的骨架、动画和蒙皮，从显示网格剔除由头骨主导的三角面。低头时前臂进入视野，继续低头可查看鞋尖。翻越和攀爬仍由场景碰撞规划并驱动手部找支点，第一人称相机随动作阶段调整。人形上下车沿用扶门柱动作，并尊重步行视角选择。

Unity Play 在站台复验双手、双鞋、翻越和攀爬，截图汇总见 `Library/ProtagonistConcept20261201/protagonist_first_person_review.jpg`，日志见 `Library/unity_first_person_mesh_readable_review.log`。低矮障碍翻越的支撑阶段仍可见左手与障碍局部相交。上下车及驾驶室控件未纳入这组截图。

掌根每隔 2 毫米测量一条横截面，以两侧掌面的实测位置拟合一条浅弧。沿掌侧表面将高点和低点收向同一浅弧，最大补形 17 毫米，向掌边与袖口渐隐。掌根的手掌骨与前臂骨权重按到袖口斜面的距离平滑过渡，调整集中在皮肤侧，并按原比例保留其他骨骼的影响。

掌面在四指根到掌心之间增加连续曲面的平滑过渡，偏移上限为 3.5 毫米。手部材质使用统一肤色，由蒙皮后的曲面形成阴影。手部材质仍沿袖口分配，以保留布料的纹理。

掌侧指根通过横截面采样定位。导出时沿掌侧轮廓给局部凹陷补回最多 4 毫米厚度，共址的 UV 拆点使用相同偏移。左掌静止时在高度 0.818 米、横向采样坐标 0.070 米处的表面坐标从 0.515 米移到 0.511 米。导出后逐指活动结果见 `Library/protagonist_pad_digit_independence.log`。

指缝回收后，资产生成器只沿同一片相连皮肤平滑四个指蹼的隆起边缘，每个顶点位移上限为 3 毫米。复验要同时查看张掌和蜷指画面，并对导出的 FBX 重跑十指独立活动检查。

双手远端指骨在生成 FBX 时分别按各指连通表面的横截面中心定位，指尖终点距该指最低点约 2 毫米。张掌时，中节按本指近节方向展开并保留部分自然弯曲。对最终 FBX 的逐指检查中，每次旋转一根近节骨 25°，该指高权重末节顶点位移中位数为 30.67–37.60 毫米，其余四指同类顶点最大位移在 0.01 毫米显示精度下为零。记录见 `Library/protagonist_digit_independence.log`。

攀爬第 26 帧的 Unity Play 对照记录于 `Library/unity_climb_knee_cloth_review.log`。右膝修正权重为 67.3%，同姿势开关修正时表面最大位移为 7.4 毫米。对照图在 `Library/ProtagonistConcept20261201/protagonist_climb_knee_26.png` 和同目录的 `protagonist_climb_knee_control.png`。这项测量用于确认修正确实作用于裤腿，褶皱外观仍需结合动作画面判断。

源裤腿蒙皮的大腿到小腿过渡落在膝骨以下。资产脚本把过渡重新对准膝轴，膝窝后侧采用稍宽的过渡带。攀爬时，大腿和小腿的轴向转动对齐实际屈膝平面，按各自屈曲角驱动两侧裤腿修正，支撑膝盖正面轮廓并收浅膝窝褶。Unity 同一帧对照开启和关闭修正的裤腿网格，并保留膝踝范围和鞋底接触检查。

车外第三人称站定时，轮盘可分别选择伸右掌或伸左掌，手指按各自方向摊开。Unity Play 通过相同入口复查五指三节骨骼和指尖间距，并保存掌心、手背及骨骼叠加图。手部独立子网格复用原底色，降低镜面高光和自发光；导入时按索引规模确认手部材质槽。 重新拟合指骨前，左右手的五条指链均已运行并拍照，最窄的相邻指尖引导点约 38.5 毫米。骨线末端是按末节方向外推的引导点。当时右手骨骼叠加图可见小指线偏向外侧，掌侧指根仍有局部硬褶。

每根手指的关节在自己的平面内弯曲，食指、无名指和小指使用不同的屈曲幅度。FBX 给双手十指的两节指关节提供独立体积修正，运行时按当前关节弯曲量逐个驱动，给线性蒙皮容易压扁的指节补回体积。手势验收对比同一姿势下启用修正与只用线性蒙皮的网格，同时复查翻腕、最终定姿和指缝。 `Library/unity_open_palm_final.log` 记录本轮导入了 20 个指节体积修正，开启前后定姿蒙皮网格最大位移为 1.62 毫米。

攀爬时后脚更早向台面前送，降低摆动顶点。髋部根据当前脚踝目标提前承重，膝盖略向各自侧展开，避免小腿在脚落地前折回。脚踝方向由小腿骨和绑定姿势共同限定，靠近台面后再找平鞋底。验收在越沿到站稳之间逐帧测量膝踝角度及鞋底净空。 在 1.02 米平顶用例中，对应第 26 帧的右膝屈曲从 97.9° 降到 74.0°，右踝相对绑定从 70.9° 降到 32.8°。第 19–33 帧的关节和鞋底检查见 `Library/unity_climb_joint_final.log`。

手指末节按连通片逐指收圆和修边。四道指蹼回收至指根，掌心仍是连续的皮肤曲面，指根窄带的权重回到手掌。绑定前在两手以相同横截面确认五指分离，Unity 以自然放手、翻腕两帧和竖中指定姿复核轮廓与指根拉伸。 中间截面两手均由两块连片变为五处独立指形。三帧相邻手指之间被显著拉长的最长网格边分别为 13.2、17.8 和 17.8 毫米，见 `Library/unity_finger_web_final.log`。

鞋底和鞋跟由各自脚骨驱动，前掌在趾根逐渐过渡到趾骨，靴筒保留到小腿的权重过渡。攀爬按前后脚分别计算脚踝轨迹，到达平台前先提离边缘，前脚落地后保持原位，后脚再收上来。验收用蒙皮后的鞋底顶点分别测鞋跟和前掌到台面的有符号距离，并抓取前脚落定和双脚站稳的鞋部近景。 在 1.02 米平顶障碍上，落定与动作交接后的四处最低点距台面均约 0.1 毫米以内。采样同时检查越沿时的鞋底穿入，见 `Library/unity_boot_contact_final.log`。

手势近景的骨骼检查和美术验收分别记录。纯白材质和仅底色两张对照确认，指缝黑条和腕口双环纹随原图集底色出现。资产脚本在袖口过渡处切出连续的缝线，局部重映射腕口和指缝 UV，并在手背补指节、关节折痕和甲床几何。夹克侧片减少前臂和手掌的权重，抬手时由躯干带动侧片。手势使用胸前腕位，在抬手途中收拢其他手指，拇指向食指内侧回扣。 复拍和变形日志见 `Library/unity_hand_jacket_visual.log`。同角度检查腕口只剩一条布料边，指缝底色黑条消失。夹克侧片的局部拉伸缩短，深屈时指根仍有可见拉伸。

车外步行时，空格先检查身前障碍和落脚空间。薄矮障碍有安全落点时触发翻越，可双手撑住且顶部可站稳的高台触发攀爬。默认有效高度为 0.33–1.20 米，0.79 米以下优先尝试翻越。落点、头顶净空或边缘支撑不足时回到普通跳跃。力竭和侧身挤行沿用原来的跳跃限制。施工场景用静态碰撞体描述可踩的连续平面，薄障碍的另一侧应给站立胶囊留出落脚区。

`Assets/Resources/World/SharedCharacterMotions.asset` 为共享动作配置。配置包含翻越、攀爬的持续时间和探测高度，以及手掌间距、抬腿、躯干倾角和手势腕位。共享代码按归一化时间提供姿势，角色姿势组件把手脚放到场景边缘及腿的目标位置。使用同一套 Mixamo 命名和 Animator 状态契约的角色可以复用组件与配置。独立体型可复制配置资产，再赋给该预制体的 `Motion Library` 字段。

姿势对位采用目标落点和肘膝弯曲方向两个约束。先在场景测量边缘和落点，再用各自时间窗控制撑手、离地、过障和落脚。参考 [Unity Two Bone IK](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.2/manual/constraints/TwoBoneIKConstraint.html) 与 [Epic Motion Warping 的攀爬落点示例](https://dev.epicgames.com/documentation/en-us/unreal-engine/motion-warping-in-unreal-engine)，本项目沿用自己的 C# IK 与场景探测。

衬衫下摆与裤腰的共边统一蒙皮，正面下摆更偏向骨盆权重，腹部弹力逐渐过渡到腰线。下摆、两侧袖口与指尖单独做受限的网格整形，指尖沿各自指轴收圆，撑腿时手指按关节自然分开。检查覆盖普通站立、连续 Play 中的力竭撑腿以及手部顶点相对裤面的有符号深度。

车外第三人称的林彪悍站定后可从轮盘播放右手竖中指。五指各有三节独立蒙皮骨，中指维持伸展，食指、无名指及小指分节收拢，拇指做对掌。抬手使用双关节手臂 IK，前臂分担手腕旋转。开始移动、起跳、挤行或力竭时结束手势。FBX 生成脚本按指尖的实际连通网格分配末节蒙皮，并沿实际连边平滑指根与手腕的权重、对齐 UV 接缝。下袖按原网格的衣袖和裤面分界清理残留的大腿权重，以免抬手时牵扯袖口。

`ProtagonistImportSetup.BuildAndReview` 从车外第三人称的正常入口运行同一个手势，等待定姿后检查中指朝向、相对高度和三个收拢手指的关节角，在抬手翻腕途中另抓两帧，并输出正面、侧面及站台全身图 `Library/ProtagonistConcept20261201/protagonist_middle_finger_*.png`。关节数值和近景外观独立验收。 `Library/unity_world_character_hand_verified.log` 覆盖 0.64 米翻越、1.02 米攀爬、普通跳跃、两帧翻腕及中指定姿。翻腕帧手腕已分别抬升 0.32 米和 0.46 米，复核时关节方向偏折为 21.1° 与 32.0°。指缝近景仍可见局部暗边。

左上角乘务徽章保留饱食度和活力值两半圈，鼠标悬停显示名称和数值。原精神值并入活力值，前者的独立自然衰减撤销。`CrewVitals` 读取既有活力存档，首次迁移时取旧精神值和旧生命值的较低值，两个字段均缺失时从满值开始。

普通跑步消耗体力。双击 Shift 冲刺，或力竭时按住 Shift 加方向强行跑，在实际移动期间每秒额外消耗 3.5% 活力和 4.5% 饱食度。松开后恢复原地撑腿喘气，透支期间暂停体力恢复。饱食度低于 25% 时每秒掉 0.3% 活力，补充饱食跨过阈值后停止损耗。坠地速度超过 7.6 m/s 才扣活力，每超出 1 m/s 扣 6.8%，这些损耗最低留 1% 活力。达到下限后无法透支，待体力恢复仍可走路。

正常待机时双脚保留支撑，骨盆低频左右移重并扭腰，由下脊柱反向调整。进入力竭撑腿后淡出这段待机动作，恢复移动后逐脚回到正常步态。

主角 Animator 区分待机、走、跑、腾空、落地、挤行、起步、冲刺、急停、转身、力竭喘气和重落地。起步、转身、急停及冲刺以现有步态为底，由姿态层改变重心和关节。转身由骨盆、胸椎、颈部和头分担，冲刺追加锁骨摆动、肘屈伸和脚趾推动，重落地增加骨盆缓冲。下一帧 Animator 计算前还原姿态层写入的骨骼变换，防止停帧时累积前倾。骨架实际由下到上为 `Spine02 → Spine01 → Spine`，后者承担上胸、锁骨与胸部弹力骨。

Windows Unity Play 回归见 `Library/unity_protagonist_joint_states_run.log`。`WUFENG_PROTAGONIST_VARIANTS_OK` 验证五个扩展状态、肘与趾关节响应，`WUFENG_PROTAGONIST_LIVE_BRACE_OK` 对自然更新的三个喘气时点采样。连续 Play 帧的手部最大测得穿入为 0.8 mm，另外三张定格样本的最大值为 2.0 mm。正常步态、腹部回稳及活力数值规则也通过回归。实际胸口近景见 `Library/ProtagonistConcept20261201/protagonist_live_chest_*.png`。

车外跑停与气喘。按实际移速维持跑步步态，收步时等速度下降再切回走路。高速转向稍慢，起跑和持续跑动都有躯干前倾。林彪悍继续使用现有 `Stride` 体力值，低于 35% 后会喘气，速度系数从 1 线性降到约 0.57。体力耗尽时清零水平速度，暂停移动、跳跃和上车。角色保持靴底支撑，屈膝后坐、躯干前折和低头，双臂依据大腿位置求解撑腿姿势。呼吸表现集中在胸背，缩小耸肩幅度。按现有体力恢复规则达到 25% 后可再次移动，35% 以下仍受减速影响。

`CorridorBreathing` 将实际位移速度、体力和力竭状态转成呼吸频率和肩胸起伏。停止跑动后逐渐恢复平稳。气声为程序合成，吸气和呼气与同一个呼吸周期同步，随主音量和音效音量设置变化。切换第一/第三人称时呼吸连续。

腹部 `Belly` 挂在中段脊柱并重新拟合腹前的蒙皮范围，胸部弹力骨挂在上胸。撑腿前倾由骨盆和下脊柱承担，胸廓整体跟随。腹前和上胸布料剔除误绑到头臂和腿部的权重，重合 UV 接缝统一权重并向邻面平滑过渡。腹部弹簧在姿态求解后执行，滤波父骨加速度，并以世界单位限制腹骨平移，避免 FBX 内部缩放将该幅度压小。验收在多个呼吸时点对裤面发射射线，按手部顶点相对裤面的有符号深度检查穿入。

雾峰站台 Unity Play 检查见 `Library/unity_protagonist_exertion_final.log` 的 `WUFENG_PROTAGONIST_EXHAUSTION_OK`。20% 体力时步速为 1.35 m/s，耗尽时连续移动和跳跃输入无位移，上车请求被拒绝。低于解除门槛仍保持原地，恢复到 26% 的采样点重新迈步。第一人称保持呼吸音效触发。力竭动图见 `Library/ProtagonistConcept20261201/protagonist_exhausted.gif`。

2026-12-02 修正主角走跑与靴底。Meshy 动作重导出时只烘焙有效周期，去掉原先 Blender 默认场景范围造成的大量尾部停帧。预制体用实际网格顶点校准 1.70 m 身高和靴底零点。操控角色 1 的正常步行、跑步和冲刺上限分别为 1.65、3.8 和 4.64 m/s，并沿用原有耐力控制。

Windows Unity Play 复测见 `Library/unity_protagonist_stride_final.log`。采样完整跑步循环，左右脚前后相对位移为 −0.748 至 0.682 m，左右手为 −0.575 至 0.584 m。烘焙靴底最低点在待机时与站台齐平，落地时低于站台 7 mm。起跑后松键，首个 40 ms 制动步移动 0.082 m，随后停稳。固定机位的 12 帧跑步循环为 `Library/ProtagonistConcept20261201/protagonist_run_cycle.gif`。站台双手近景和搭配其他动作截图见同目录的 `polish_*.png`。双手保护区和 0.502 m 的侧身截面见上一轮 `Library/unity_protagonist_polish_contact_final.log`。

从游戏的 ATO 线路入口进入雾峰走廊。角色栏第一个人类槽位显示「林彪悍」，下车后默认第一人称。停车时按 `X` 下车或从已打开的车门走出，按 `V`/`F5` 切换第一/第三人称，按 `F8` 进入/退出穿墙自由飞行视角（`Esc` 也可退出，`WASD` 移动、`E/空格` 升、`Q/Ctrl` 降、`Shift/Alt` 加速）。`WASD` 移动，`Shift` 跑步，`M` 切换人类/五鼠（`0.20 m`）尺度，`F6` 切换时段，`F7` 切换自动昼夜。上车、切换到五鼠尺度或回到第一人称时隐藏主角网格。

> **2026-12-03 Stage B 第 1 步：站房室内接入列车同款 `AnimeInterior` 新海诚画风（已批处理通过）**：新增 `Assets/Scripts/World/WufengAnimeInterior.cs`（只读复用 `Shaders/AnimeInterior`，不改动列车侧代码），在 `WufengStationBuilder` 与 `WufengCorridorTrainBridge` 自动挂载；`build_wufeng_world_kit.py --only-wufeng-station` 升级暖白灰泥天顶+木角线与 4 根横梁、28 边平滑圆锥搪瓷吊灯+球形暖光灯泡、以及西/北墙木窗框与布帘。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_step1_anime.log`）零报错通过（`STATION_INTERIOR_OK anchors=10`、`SHOTS_OK count=14`、`WUFENG_WORLD_REVIEW_OK`）。

> **2026-12-07 沙能飞行器与浮空运输舰 3D 建模及高空动态编队（`build_sand_craft.py` + `CorridorSandCraftTraffic.cs`）**：参考序章 [hangar.png](../../Assets/Resources/bg/hangar.png)、[car_interior.png](../../Assets/Resources/bg/car_interior.png) 与 [cabin_interior.png](../../Assets/Resources/bg/cabin_interior.png)，由 Blender 5.2（[build_sand_craft.py](../../tools/world_assets/build_sand_craft.py)）导出无穿模、真中空含完整 0721 内饰的新海诚风 3D 资产至 `Assets/Resources/Models/World/`：1) `WF_SandCraft_Chollima.fbx`（156 部件，Solidify 实体壁厚 + 布尔真开窗 + 零穿模环形接缝肋/双金腰线；完整 0721 驾驶舱含双圆表/地图蓝屏/拨动开关/红急停/保温壶/金千里马摆件/后视镜中国结/双橄榄绿高背座椅，以及后部生活舱含隔断推拉门与电视/顶灯带/沙发抱枕/行李架四行李箱/木茶几酒瓶/观景大窗床铺与补给箱）；2) `WF_SandAirship_Cruiser.fbx`（72 部件，零穿模环形装甲肋与腰线）。[CorridorSandCraftTraffic.cs](../../Assets/Scripts/World/CorridorSandCraftTraffic.cs) 严守「0721 钴蓝为主角专属座驾」设定，高空 NPC 编队仅刷出民用银红、0309 工业灰与军绿巡逻涂装，使用 `Shaders/AnimeStation` 渲染并随 `SandRivalManager.GetPenetration("wufeng")` 动态缩放编队规模。

> **2026-12-06 安卓手机端触控适配、全手柄深度对称体验、性能预算与一键 APK 打包（`AndroidGamepadRuntime.cs` + `CorridorMobileGamepadInput.cs` + `AndroidApkBuild.cs`）**：1) 新增全局 [AndroidGamepadRuntime.cs](../../Assets/Scripts/AndroidGamepadRuntime.cs)（`AfterSceneLoad` 自动挂载）：移动端锁定息屏常亮（`SleepTimeout.NeverSleep`）、横屏、默认 `60 FPS`、防 `CursorLockMode.Locked` 吞触控、`Application.lowMemory` 自动释放未用资源，并在登录/主菜单/VN/独立平板及 3D 弹窗期间提供全场景手柄虚拟光标；2) [CorridorMobileGamepadInput.cs](../../Assets/Scripts/World/CorridorMobileGamepadInput.cs) 支持触控↔手柄热切换、步行双指捏合缩放第三人称视距、顶部「动作」按钮直通 `WorldActionWheel`、NF-5K 一键启机/车门/大灯/换向/牵引±/制动±/鸣笛及震动反馈；3) [WorldActionWheel.cs](../../Assets/Scripts/World/WorldActionWheel.cs) 补齐手柄 `LB` 呼出/十字键切项/`A` 确认/`B` 关闭，并在触控 HUD 显式时自动避让右下角按钮；4) [CorridorTerrainStreamer.cs](../../Assets/Scripts/World/CorridorTerrainStreamer.cs) 在移动端自动下调 `QualitySettings.lodBias <= 0.65`、草地绘制距离 `<= 85 m` 与密度 `<= 0.55`、地形误差 `>= 8`；5) [LoginManager.cs](../../Assets/Scripts/LoginManager.cs) 与 [TraceLog.cs](../../Assets/Scripts/TraceLog.cs) 补齐移动端安全路径保护；[AndroidApkBuild.cs](../../Assets/Editor/AndroidApkBuild.cs) 新增 `Optimize Assets For Android`（`bgm/*` 安卓覆写 `Streaming + Vorbis 70%`，`Models/World` 覆写 `ASTC 6x6 1024px`，`Resources/bg` 与 `Resources/characters` 覆写 `ASTC 6x6` 并关闭 2D Mipmap 省 33% 显存）与 `Build Android APK (Test / Release)` 一键打包菜单。

> **2026-12-06 3D 站场经营统一收口至 HyperOS 平板 · RDA（`GameMainUI.ShowOverlayRda` + `TabletRDAAppUI` 人员派岗/招募升级）**：`CorridorStationInteraction` 站房调度台/策略板/公告板/车库/电台/沙发 `[E]` 交互与 `WufengCorridorExploreUI` 按钮现直接抬起 3D 平板叠层并跳转至 `TabletRDAAppUI` 对应页面（订阅 `TabletRDAAppUI.OnDayEnded` 自动恢复活力/饱食并拨回次日 `07:30`，首次入场弹出 `Tab` 平板引导轻提示）；`GameMainUI` 在 3D 叠层下将 `"RDA"` 切回正式「站台纸本」图形化界面（不再显示旧 2D 像素探索）；`TabletRDAAppUI`「人员」页补齐 5 岗位一键调派（`AssignRole`）与三渠道招募（`RecruitByChannel`）；`WufengManagementUI` 保留第 7 页签「小卖部与茶摊」作临时补给入口。

> **2026-12-06 2D→3D 经营闭环补齐（`VNManager` 主入口切换 + `WufengManagementUI` 7 页签升级）**：`VNManager.TransitionToGameplay` 在 `AtoLineLauncher.Available` 为真时直接打开 `"驾驶台"`（进入 3D `WufengCorridor_V1`，否则回退 2D `"巡线"`）；`GameData` 新增 `AddTrainCondition(int)`；`WufengManagementUI.cs` 升级为 7 页签：在「车库人员」补齐员工点选、5 岗位调派（`AssignRole`）、休假/返岗（`SetResting`）、技能培训（`Train`）与三渠道招聘（`RecruitByChannel`），并新增第 7 页签「小卖部与茶摊」（站台热便当、五鼠奶酪干粮、机车润滑检修包、信号电池手旗及李阿姨茶摊定性镇情/货主委托刷新，严守政治压力与老化不外显数值铁律）。

> **2026-12-03 Stage B 雾峰站房可进入 3D 室内、2D 模拟经营全量移植、五鼠设施与全线实体 3D 草地（已批处理通过）**：`build_wufeng_world_kit.py --only-stage-b` 导出逐部件精细化 `WF_Station_Wufeng.fbx`（暖色灰泥内墙+木护墙板、抽屉拉手调度台+绿罩台灯+转盘电话、策略板粉笔槽+状态卡、短波电台四脚边桌、抱枕沙发+茶几茶具、委托公告板、售票铁栅栏与账本算盘、以及五鼠 `0.36 m` 门洞/室外与防滑爬桌双斜坡/奶酪暖窝/镂空木制跑轮）及 `WF_Grass_Cluster_3D.fbx` / `WF_Grass_Cluster_Tall_3D.fbx`；`WufengWorldMaterials` 将地形贴图升级为 `512×512` `RGB24` 哑光格式（彻底消除 Alpha 误作高光的泛白问题）并紧缩平铺；`WufengCorridorBuilder` 为全线 10 块地形挂载 GPU 实例化 `DetailPrototype` 实体 3D 草地并增设路堑山石露头；`WufengStationBuilder` 配齐分段防穿模碰撞与 10 处交互锚点，接入 `CorridorStationInteraction.cs` 与 `WufengManagementUI.cs`（6 页签模拟经营终端）。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_stage_b_rgb24.log`）零报错通过（`STATION_INTERIOR_OK anchors=10`、`SHOTS_OK count=14`、`WUFENG_WORLD_REVIEW_OK`）。

> **2026-12-06 雾峰 3D 走廊专属配乐绑定与音乐 App 注册（[CorridorBgmController.cs](../../Assets/Scripts/World/CorridorBgmController.cs)）**：将《雾峰晨露》（`wf_station_morning.mp3`）、《轨缝上的春风》（`wf_corridor_cruise.mp3`）、《粉暮与站灯》（`wf_dusk_sakura.mp3`）、《地沟守夜人》（`wf_night_depot.mp3`，`20:00–05:30` 夜间站场）、《二十厘米的站台》（`wf_mouse_scale.mp3`，`M` 键 `0.20 m` 五鼠尺度探索）、《茶山午后》（`wf_chashan_terrace.mp3`，`K8+000` 茶山站区段）、《溪谷与道尺》（`wf_gully_patrol.mp3`，`K2+100`/`K3+500`/`K5+200` 溪谷徒步巡线）与《欠超高与暗涌》（`wf_sand_alert.mp3`，`CorridorBgmController.SetAlertActive` 险情最高优先级覆盖）**8/8 全曲目**落盘至 `Assets/Resources/bgm/`，并在 `StoryArchiveCatalog`、`TabletMusicAppUI`、`MusicMainStageView`（「雾峰线 3D 走廊 · 四时原声」货架）与 `MusicAlbumArtResolver`（`wf_night_depot`/`wf_sand_alert` → `night_cargo`、`wf_mouse_scale`/`wf_chashan_terrace` → `platform`、`wf_gully_patrol` → `iron_and_ash`）完成全量注册。`CorridorBgmController` 支持告警覆盖/五鼠尺度/天时（含 `F6` 手动跳时加速淡切 `2.2s`）/行车迟滞防抖（`2.5 m/s` 进、`0.4 m/s` + `5.0s` 停稳退、`6.0s` 最小驻留）/空间区段触发（`K8+000` 茶山站 `350–420 m`、`K2+100`/`K3+500`/`K5+200` 溪谷徒步巡线 `280–340 m`）、等功率 `3.2s` 交叉淡入淡出、切回断点续播（`-1.5s`）、档案自动解锁及平板播放器静音让位。

> **2026-12-02 Meshy 多级 LOD（`LOD0/LOD1/LOD2`）与 4K/2K 高保真植被管线（已批处理通过）**：`process_meshy_foliage.py --run` 逐包解压处理并即时清理临时目录，导出樱花树（`LOD0` `320k` / `LOD1` `65k` / `LOD2` `38.6k` 面）、古樟大树（`LOD0` `240k` / `LOD1` `143k` / `LOD2` `138.8k` 面）、翠绿大树 `WF_Meshy_Lush_Tree`（`LOD0` `240k` / `LOD1` `55k` / `LOD2` `52.1k` 面）、油菜花丛（`LOD0` `110k` / `LOD1` `50.2k` 面）及 `4096×4096` Albedo + `2048×2048` Normal；`WufengStationBuilder` 与 `WufengCorridorBuilder` 通过 `SpawnMeshyLodInstance` 挂载 `LODGroup`（`CrossFade` 平滑过渡 + 仅 `LOD0` 投射阴影 + GPU Instancing），山坡原程序化松树位点同步替换为 `WF_Meshy_Lush_Tree`。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_meshy_lushtree.log`）零报错通过（`STATIC_GEO_OK`、`TRAIN_TRACK_OK`、`BOARDING_OK CAMERA_MODES_OK`、`EXPLORE_UI_OK`、`ATMOS_OK`、`PLAY_CONTROLLERS_OK`、`SHOTS_OK count=13`、`WUFENG_WORLD_REVIEW_OK`），13 张实拍图均已复核通过。

> **2026-12-01/02 Stage C 精细新海诚 3D 叶片树木与植被重构（已批处理通过）**：删除 3 份未使用的 `cloud_sea` 视频（释放 `215.10 MB`）；`build_wufeng_world_kit.py --only-trees` 新增 `add_curved_branch`、`add_3d_leaf_sprig`（V 形折面 3D 叶片）与 `add_3d_pine_fan`（立体针叶扇），将樱花树 `WF_Tree_Sakura`、山松 `WF_Tree_Pine_A/B/C`、阔叶树 `WF_Tree_Broadleaf_A/B/C` 与灌木 `WF_Shrub_A/B` 全部改用三级弯枝 + 真实 3D 叶片/花瓣建模（配合球化法线转移）；`WufengAnimeFoliage.shader` 叠加世界空间双频碎斑、单株色差、接地 AO 与逆光次表面透光（`backLight`），并驱动 `BuildStylizedMeadowAndFlowers` 生成的连片 3D 草叶、油菜花与五瓣野花。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_shinkai_trees.log`）零报错通过（`EXPLORE_UI_OK`、`SHOTS_OK count=13`）。

> **2026-12-01 二/三级交互卡片与漫游引导（[WufengCorridorExploreUI.cs](../../Assets/Scripts/World/WufengCorridorExploreUI.cs)）**：`WufengCorridorTrainBridge.Start()` 自动挂载 `WufengCorridorExploreUI`：
> - **一级入口**：右侧边栏折叠圆钮「漫游」（默认收起，不遮挡主画面）。
> - **二级页签（3 栏）**：① **视角与出行**（下车/上车、1P/3P 切换与镜距滑块、1.65 m/0.20 m 五鼠尺度）；② **摄影与天时**（`F8` 自由穿墙视角开关与操作说明、5 档时段快选、天时滑块、自动昼夜流转）；③ **指南与快捷键**（重播/收起引导）。
> - **三级折叠子卡**：①「选择上车位置 ▾」（驾驶室/客室前/客室后/尾端/站台外）；②「展开完整快捷键对照表 ▾」。
> - **状态驱动 4 步交互引导**：底部居中非模态面板，按实际状态自动推进（`下车步行 → 1P/3P 切换 → 0.20 m 五鼠尺度 → 摄影与天时抽屉`），每步均附带一键试用按钮与跳过/不再提示（持久化于 `Wufeng.Corridor.ExploreGuide.v1`）。

> **2026-12-01 新海诚动漫风重构与按键防冲突升级**：新增 `Assets/Shaders/World/WufengAnimeSky.shader`（`Railway/World/AnimeSky`，3 段式天穹渐变 + 5 倍频域扭曲赛璐珞积云 + 卷云 + 太阳光晕）与 `Assets/Shaders/World/WufengAnimeFoliage.shader`（`Railway/World/AnimeFoliage`，微风顶点摆动 + 2 阶赛璐珞明暗 + 逆光边缘光），联动 `CorridorAtmosphereController` 驱动青蓝空气透视、粉紫/琥珀魔幻黄昏与柔光 Bloom（`Wufeng_Corridor_PostFX.asset`），并在 `WufengCorridorBuilder` 中合批生成草甸簇、油菜花田与野花群落；`WufengCorridorTrainBridge` 重构全部快捷键以彻底消除与驾驶室灯光按键（`G` 沟灯、`T` 时刻表灯、`L` 驾驶室顶灯）的冲突。Unity `6000.6.9f1` `WufengWorldReview.Batch`（`Library/unity_wufeng_anime.log`）零报错通过，输出 13 张实拍图。

`WufengCorridorTrainBridge` 以脚底位置处理移动、落地和车门接驳，追尾相机单独采样墙体和地形遮挡。林彪悍的水平速度经过加速和制动约束，松键后短距离收步，掉头先减速。最终位移仍经过实体碰撞扫掠，遇阻不会蓄积速度。`CorridorProtagonist` 以实际速度调步频，以加速度驱动躯干的前倾、后仰和侧倾。落地屈膝以约 0.24 秒恢复，冲击姿势由落地前的垂直速度决定。支撑脚用射线和双骨链贴地，并短暂锚定脚点。Animator 使用 Generic 骨架、关闭根运动，车内操作沿用第一人称。

Meshy 原始 24 根躯干和四肢骨骼保留。主角另加每指三节的 30 根手指骨和 5 根弹力骨，合计 59 根。胸部左右、腹部和臀部左右分别绑定到相应躯干或大腿父骨并使用 `CharacterSpringBone` 的阻尼弹力；主角隐藏时恢复这些骨骼的局部静止姿态。主角的弹力求解使用 120 Hz 上限步长并消除达到幅度上限时继续向外的速度，其他角色沿用原有步长。沿用 Meshy 的 30 fps 走跑动作和 287,966 三角面工装网格。

主角 FBX 使用 `Smile`、`Focus` 和 `Blink` 面部 BlendShape。待机轻微微笑，跑动、腾空和落地提高专注权重。跑动时手指逐渐收拢，站稳后放开。手掌和指节局部平滑保留袖口与指尖轮廓。导入阶段忽略 FBX 的形变初值，预制体及运行时初始化也将权重归零。原预制体在第一帧可能带着满权重挤行，导致手掌被横压、指尖被拉出。挤行形变在手部设保护区，在袖口附近平滑衰减。角色材质降低光滑度和法线强度，并给模型增加少量带贴图的暖色填光。眼球、嘴部及服装仍使用原有的贴图和网格，独立眼球与视线驱动、可换装分件及移动设备性能待做。

面部 FBX 在表情制作前对脸颊、下颌和下巴做局部几何平滑。同坐标接缝顶点共用位移，单点移动上限 1.8 mm，保留原拓扑和 UV。林彪悍在走廊下车步行时用 `CorridorBodyClearance` 对实体碰撞器做水平胶囊扫掠。正常直径 0.76 m，地面窄缝允许自动收肩至 0.58 m 的碰撞直径，移动速度变为同输入状态下的 36%。挤行时转为侧身短步、夹肘，并驱动保护手部的 `Squeeze` 网格形变。停在缝中维持姿势并停步，离开后放松。通道太窄时在边缘停下。逐部位软组织接触和车内挤行尚未接入。

本轮 Blender 对比验证 1,298 个头部网格顶点被微调，身体基础网格位置未发生超出导出误差的变化。Windows Unity Play 在实际场景中生成验证通道并实测 0.95 m 正常通过、0.65 m 挤过且中途停下不恢复宽度、0.48 m 阻挡。形变在袖臂带的烘焙网格测得 1.097 m 收至 0.559 m。日志 `Library/unity_protagonist_passage.log` 包含 `WUFENG_PROTAGONIST_CLEARANCE_OK`、`WUFENG_PROTAGONIST_SQUEEZE_MESH_OK` 和正常入口回归结果。真实站场逐门逐道的人工验收仍待进行。

编辑器命令 `Railway Renaissance/Characters/Build Protagonist` 生成运行时预制体及材质。源 FBX、独立动作和运行时贴图位于 `Assets/Models/Characters/Protagonist/`，Blender 输入准备脚本位于 `tools/character_assets/prepare_protagonist.py`。批处理入口 `RailwayRenaissance.Characters.EditorTools.ProtagonistImportSetup.BuildAndReview` 打开现有场景，通过视角和移动接口验证上下车、第一/第三人称、走跑跳与五鼠尺度。

Windows Unity 6000.6.9f1 图形批处理退出码为 0，记录 `WUFENG_PROTAGONIST_PLAY_OK`、`WUFENG_PROTAGONIST_FACE_HAND_OK` 和 `WUFENG_PROTAGONIST_SPRINGS_OK`。Unity 烘焙网格中微笑和专注分别改变 428 和 1,402 个顶点，落地状态、手指旋转和五根弹力骨均通过脚本场景检查。日志为 `Library/unity_protagonist_expression.log`。实景全身图和三张表情对照保存在 `Library/ProtagonistConcept20261201/`。玩家实按键、完整动作观感和设备性能尚待手动验收。

> 更新日期：2026-11-29 · `K-0+120 .. K8+200`（`8.32 km` 1:1 真实尺度 `雾1 雾峰村` → `雾2 茶山` 半开放铁路走廊），10 块 `2 km × 2 km` 无缝 DEM 地形 + 41 个 Blender 5.2.2 LTS 模块化 FBX 资产，含浙东天文日照周期、`Railway/World/CreekWater` 物理感溪流着色器、外轨超高欠超高动力学与路侧防脱轨碰撞元数据，并与 Claude 负责的列车系统严格隔离。

---

## 1. 场景、工具链与代码资产清单

| 类别 | 路径 | 职责说明 |
|------|------|----------|
| 核心场景 | `Assets/Scenes/WufengCorridor_V1.unity` | `s = -120..8200 m` 1:1 走廊：`雾1 雾峰村站 (K0+000)` — 西侧会让线与老陈地沟检修车棚 — `K0+185` 村道口 — `K2+100` 欠超高急弯 — `K3+500` 渗水冲沟与贴地村道道口 — `K5+200` 现浇水泥箱涵与动态山涧溪流/滑坡挡墙/道班房 — `K6+000` `+12‰` 坡顶无守道口 — `雾2 茶山站 (K8+000)`（预留 `K8+200` 接续 `松桥 K15` / `矿区 K23`） |
| 地形生成器 | `tools/world_assets/build_wufeng_8km_topography.py` | 生成全线连续浙东山地 DEM（含 `K2+100` 非对称路堑 `32°` 边坡包络与 halo `relax_max_slope`）、水文溪谷、10 块 `2000×2000 m` Unity 地形切片（`Tile_*_DEM.raw` `513×513` `<u2` 与单通道无损缩放 `Tile_*_Splat.png` `256×256` RGBA）、`Wufeng_8km_Alignment.json` 与俯视工程规划总图 |
| 贴图生成器 | `tools/world_assets/build_wufeng_textures.py` | 烘焙 24+ 张高分辨率 PBR、溪流水面法线与中文铁路标识贴图（含 `雾1`/`雾2` 站牌、运行时刻表、挂钟、`鸣`/`45`/`解除`/`↑12‰`/`↑7‰`/`R=300` 工务牌，以及专属中等影调轨道 `wf_ballast/sleeper/rail` 贴图与 `wf_water_nrm.png`） |
| Blender 套件 | `tools/world_assets/build_wufeng_world_kit.py` | 调用 Blender `5.2.2 LTS` 导出 41 个模块化 `.fbx`（含精修后的多板斜坡护轮轨红白护桩交叉标道口 `WF_Crossing_Unguarded`、带混泥土基座/爬梯钉/双裙瓷瓶电杆 `WF_Prop_TelegraphPole`、7 层根盘山松 `WF_Tree_Pine`、`WF_Rock_Outcrop_A/B` 等）至 `Assets/Models/World/WF_*.fbx` 并存档 `.blend` 至 `tools/world_assets/blend/`；采用 `u2b(x,y,z)=(-x,-z,y)` 抵消 Unity FBX RH→LH X 翻转、对 `>35°` 棱边执行 `split_edges`，且对独立单面标牌 quad 跳过 `recalc_face_normals` |
| 列车合流与上下车 | `Assets/Scripts/World/WufengCorridorTrainBridge.cs` / `Assets/Scripts/Cab/AtoLineLauncher.cs` / `CabReviewTrack.cs` / `CabConsistFollower.cs` / `AtoCameraViews.cs` / `HoloAction.cs` / `CrewBadge.cs` | 将 3 节 NF-5K 列车（`CabInterior_Blockout` / `Car2_Intermediate` / `Car3_Tail`）合入 `WufengCorridor_V1.unity` 并注册至 `EditorBuildSettings`；`AtoLineLauncher` 优先加载 `WufengCorridor_V1`（缺省回退 `AtoLineClosedLoopGraded`）；`CabReviewTrack.Custom` 绑定 `8.32 km` 曲线与坡度，支持 `CabConsistFollower` 曲线铰接、零空气墙走出/走回已开 `CabSideDoor`（`SteppingThroughOpenDoor`）及 `G` 键上下车、`CrewBadge.ExternalHourProvider` 天时时钟同步与 `CabEngineState` 8000 m 站距同步，并修复 `HoloAction` 车门自遮挡与单向拖拽卡死 |
| 线路基准 | `Assets/Scripts/World/RailwayCorridorAlignment.cs` | 36 段平面曲率（直/缓/圆）与竖曲线积分；提供 `BankedRight` / `BankedUp` / `ActualCantMm` / `CantRollRad` 与 **`ComputeLateralDynamics(s, speedMps, out cantDefMm, out latAccelMs2, out overturnRatio)`** 防脱轨/倾覆接口 |
| 轨道生成 | `Assets/Scripts/World/CorridorTrackMeshGenerator.cs` | 挤压连续工字钢轨、7 截面放样中凹型混凝土轨枕（`AddProfiledSleeper` 顶面法向朝上 + 侧面法向柔化并关闭轨枕阴影）、5 件式扣件垫板（垫板 + 轨距块 + 弹条肩部）、主线每 `25 m` 标准钢轨接头鱼尾板、6 点圆肩带微幅边坡波动有砟道床 `MeshCollider`、`K5+200` 涵顶内侧护轨及左右两条会让侧线 |
| 天文大气光影 | `Assets/Scripts/World/CorridorAtmosphereController.cs` | 浙东 `29.5°N` 球面天文东→南→西太阳轨迹、光学大气质量色温与峰值强度校准（正午 `1.16`）、ACES `Volume` 曝光控制（`Wufeng_Corridor_PostFX.asset`，日间 `-0.18`）、站台/站房暖灯日间自动熄灭与黄昏自动点亮 |
| 溪流着色器与驱动 | `Assets/Shaders/World/WufengCreekWater.shader` / `Assets/Scripts/World/CorridorCreekWater.cs` | URP 透明着色器 `Railway/World/CreekWater`（无 `_CameraDepthTexture` 依赖，兼容只读 `URPAsset`）：顶点波浪起伏、双层流动法线、Schlick Fresnel 天空反射、Blinn-Phong 日光波光与 2D 域扭曲条纹白沫 |
| 流式地形 | `Assets/Scripts/World/CorridorTerrainStreamer.cs` | 10 块 `2 km × 2 km` 邻接拼接（`SetNeighbors`）、距离流式切换与任意坐标 `TrySampleHeight` |
| 碰撞元数据 | `Assets/Scripts/World/WorldHazardCollider.cs` | 挂载于路侧建筑、挡墙、涵洞翼墙、标牌、道口栏杆与电杆（225 处已注册），记录 `WorldHazardKind` 与 `breakImpulseN` |
| 站台限界 | `Assets/Scripts/World/PlatformClearanceVolume.cs` | 站台边缘几何参数载体与 `FindNearest(Vector3, float)`，供列车登车梯接驳查询 |
| 路侧控制器 | `Assets/Scripts/World/SemaphoreSignal.cs` / `LevelCrossingGate.cs` / `StationClock.cs` / `CorridorFreeWalkPreview.cs` | 臂板信号机（`0°`/`-45°`）、道口双侧栏杆（`82°`/`0°`）、站钟、无车漫游（`1.65 m` 人视角 / `0.20 m` 五鼠视角 / 自由飞，`T` 切换时段、`L` 开关时间流逝；若存在 `CabEngineState` 自动让位） |
| 材质贴图管理 | `Assets/Editor/World/WufengWorldMaterials.cs` | 自动配置 41 个 `.fbx`（树/茶可读、`ImportStandard`）与 `WF_*` 贴图导入设置（`Trilinear` + `anisoLevel=16`），构建独立 `Wufeng_Track_*`、`Wufeng_Creek_Water`、`Wufeng_Dirt_Road` 材质与 4 层 `TerrainLayer`（不修改 `Assets/Materials/ATO/`） |
| 站场/走廊建造 | `Assets/Editor/World/WufengStationBuilder.cs` / `WufengCorridorBuilder.cs` | 菜单 `Railway/World/Build Wufeng Corridor V1`：拼接 10 块 `Terrain`、全线轨道、41 种 Blender 资产、SMAA High 相机与全局后处理 `Volume`、贴地村道丝带（`BuildTerrainConformingRoadRibbon`）、5 列溪流网格与坡度校验护坡/林木 |
| 自动验收 | `Assets/Editor/World/WufengWorldReview.cs` | 批处理入口 `RailwayRenaissance.World.EditorTools.WufengWorldReview.Batch`：静态几何/净空/动力学/道床法向/溪流高程/碰撞体检、天文日照与暖灯自动开关验收（`ATMOS_OK`）、Play Mode 联动与 12 机位 `1600×900` 截图，通过 `SessionState` 跨 Play 域重载保留完整报告 |

---

## 2. 与列车模块（Claude）的空间及物理契约

### 2.1 空间与限界基准
- **锚点对齐**：与 `CabReviewTrack` 保持一致——`RailDatum = -1.3612222f`、`ZOrigin = 8.6f`、`s = 0` 位于 `(0, RailDatum, 8.6)`、起点切线朝 `-Z`、`Right = Cross(Forward, Up) = +X`。
- **轨距断面**：内侧轨距 `TrackGaugeInner = 1.435 m`，轨头宽 `RailHeadWidth = 0.065 m`，双轨中心距 `RailCenterSpan = 1.500 m`，轨高 `RailHeight = 0.172 m`。
- **站台列表**（均由 `PlatformClearanceVolume` 暴露 `StationPlatformSpec`）：
  - `wufeng`（雾1 雾峰村）：`s = -55..55 m`，`stopS = 0`，轨面高 `0.55 m`，靠轨边距中心 `2.15 m`，`lateralSign = +1`。
  - `chashan`（雾2 茶山）：`s = 7955..8045 m`，`stopS = 8000`，轨面高 `0.50 m`，靠轨边距中心 `2.15 m`，`lateralSign = +1`。
- **会让/存车线**：`wufeng_siding_west`（`s = -65..145 m`, `lat = -5.2 m`）；`chashan_tea_spur`（`s = 7920..8100 m`, `lat = -5.0 m`, 尽头止冲挡）。

### 2.2 脱轨 / 倾覆 / 碰撞物理世界侧接口
- **曲线超高与横向动力学**：`RailwayCorridorAlignment.SampleAt(s)` 提供 `BankedRight` / `BankedUp` 与 `ActualCantMm`；`ComputeLateralDynamics(s, speedMps, ...)` 输出未平衡欠超高（`cantDefMm`）、未平衡横向加速度及临界倾覆比（`K2+100 R=300 m` 处按实设超高 `50 mm` 与限速 `45 km/h` 校验：`45 km/h` 时 `ratio < 0.20`，超速 `130 km/h` 时 `ratio > 1.0`）。
- **物理碰撞载体**：连续道床与地形均为实心 `MeshCollider` / `TerrainCollider`，全线 225 个路侧结构物（站台缘、挡墙、涵洞壁、道口栏杆、信号机/标牌/电杆）挂载 `WorldHazardCollider`。

### 2.3 文件隔离（严禁跨界修改）
- 轨道、溪流与后处理全部使用 `Assets/Materials/World/` 专属资源；仅只读复用 `Assets/Settings/URP/NF5KDaySky.mat`。
- 严禁修改 Claude 负责的列车与闭环测试文件：`Assets/Scripts/Cab/*`、`Assets/Models/Cab/*`、`Assets/Scenes/AtoLineClosedLoop*.unity`、`Assets/Editor/AtoLineClosedLoop.cs`、`Assets/Editor/WufengStation.cs`、`Assets/Materials/ATO/*`、`Assets/Settings/URP/*`。

---

## 3. 已验证证据与运行记录

- **地形 DEM/Splat 导出**（`python tools/world_assets/build_wufeng_8km_topography.py`）：
  `WUFENG_8KM_TOPO_OK span=-120..8200m tiles=10 minSubgradeClear=0.62m maxSlope=57.9deg domain=8000x6000m elev=-2.0..154.6m endY=34.63m`
- **Blender 5.2.2 LTS 资产构建**（`blender.exe --background --python tools/world_assets/build_wufeng_world_kit.py`）：
  `WUFENG_BLENDER_KIT_OK count=41`
- **Unity `6000.6.9f1` 批处理验收**（`Start-Process Unity.exe -ArgumentList "-batchmode","-projectPath",".","-executeMethod","RailwayRenaissance.World.EditorTools.WufengWorldReview.Batch","-logFile","Library/unity_wufeng_merged.log"`，`PROC_EXIT=0`，`ERR_COUNT=0`）：
  - `STATIC_GEO_OK span=-120..8200 tiles=10 samples=413 minClear=0.62m maxProjErr=0.00000m hazards=225`
  - `TRAIN_TRACK_OK span=-120..8200`
  - `BOARDING_OK`
  - `ATMOS_OK az=80.8/180.0/279.2 noonElev=73.0 lamps=0.00/1.59`
  - `PLAY_CONTROLLERS_OK sigDelta=315.0 gateDelta=82.0`
  - `SHOTS_OK count=13 dir=tools/world_review/wufeng_v1`
  - `WUFENG_WORLD_REVIEW_OK`
- **人工视觉审图**：13 张 `1600×900` 实机渲染图均已核验（3 节 NF-5K 列车停靠雾峰村站且转向架落轨精准、`13_cab_driver_view_wufeng.png` 驾驶室风挡外雾峰站与浙东群山同框、中凹型变截面轨枕/五件式扣件/`25 m` 鱼尾板/圆肩道床、多板斜坡道口与溪流均正常）。

---

## 4. 尚未验证与后续规划边界（诚实声明）

1. **列车实机联跑与碰撞解算**：列车侧脱轨/倾覆物理响应与路侧 `WorldHazardCollider` 撞击破坏逻辑需与 Claude 的列车动力学模块协商对接；目前 NF-5K 列车尚未进入 `WufengCorridor_V1.unity` 实机跑通。
2. **Android 端真机与流式性能**：10 块 `2 km × 2 km` 地形、组合林木与远景雾效尚未构建并实测 Android 平板帧率及显存占用。
3. **Phase 2 延伸段（K8+200 .. K23）**：当前已于 `K8+200` 端头留出高程（`34.63 m`）与平面切线衔接锚点（`Wufeng_8km_Alignment.json`）；`K15 松桥五孔石拱桥 / W3`、`老鸦峡隧道` 与 `K23 矿区 (W4)` 留待 Phase 2 继续向东北延伸建设。

### 团子车外第三人称（2026-12-03）
在雾峰走廊下车，M 切换五鼠尺度，V/F5 切到第三人称。团子直立到头顶约 20 cm，含耳约 24 cm。模型按站立网格校准为 0.24 m，足底对齐角色原点。五鼠镜头使用通用的 0.20 m 眼高。World/Tuanzi 使用 Meshy 原包的蒙皮、22 根绑定骨和 Walking、Running。位移由走廊控制器驱动，静止时有轻微呼吸，离地时保持步态采样姿势。Unity 6000.6.9f1 无图形 Play Mode 已检查下车显示、两段动作骨骼采样与切回第一人称隐藏。验收入口 TuanziRigPlayReview.Batch；画面观感、足底滑移与设备帧率待实测。

团子起跳时身形纵向伸展 2.5%，触地首帧下压 6.5%，约 0.15 秒恢复。横向按体积补偿，视觉变形以足底为支点，仅作用于模型。

2026-12-03 图形验证：Unity D3D11 Play Mode 在雾峰站台经 WalkWorld 跳跃输入验证起跳伸展、接地压缩与 0.24 秒内恢复，并复查两段动作骨骼和切回第一人称隐藏。日志 Library/tuanzi-jump-play.log 中两项 TUANZI 标记通过；Library/tuanzi-corridor-play.png 可见列车旁的团子。该单帧仅记录落地恢复后的外观。

身高校准复验：Unity 烘焙站立蒙皮测得模型高 0.2400 m、足底 Y = 0.0000 m（Library/tuanzi-height-build.log）。重建后雾峰站台 D3D11 Play Mode 的走跑、跳跃落地和视角切换检查通过（Library/tuanzi-height-play.log）。

雾峰实景检查使用 TuanziRigPlayReview.VisualBatch。在现有场景中逐步调用走廊移动方法，采集站台默认镜头和 31 帧近景，覆盖走、跑、跳、落地。车内按实际小黄鼠镜头检查鼠门和鼠厕，并在二号车茶水柜鼠洞拍照。鼠门与鼠厕布帘开合通过运行时组件检查。车内团子是 24 cm 尺寸参照实例。茶水柜鼠洞资产的标称尺度约 16 cm，直立团子高于洞口。此次截图用于确定空间比例，团子车内移动和穿洞验收待接入。输出位于 Library/TuanziVisualReview，结果见 Library/tuanzi-visual-review.log。

团子四肢动作。车外面向可达障碍按空格，使用共享动作库按五鼠比例规划翻越或攀上有落脚面的墙沿，其他情况正常跳跃。站立路径胶囊与侧面探测使用 0.17 倍人体参数，翻越及攀爬的触发高度取共享动作库配置后缩放。走跑目标速度为 0.45 / 0.90 m/s，按实际速度调步频，走跑交叉淡入时继承循环相位。保留原 Meshy 蒙皮，运行时解析四肢 Mixamo 骨骼链并用两节骨骼求解在起跳时收腿摆臂、翻越时曲膝和攀爬时向墙沿伸手。使用 VisualBatch 在雾峰站台与临时 9.5 cm / 17 cm 障碍上验证。

Unity D3D11 Play Mode 复验记录在 Library/tuanzi-traversal-review.log。实景跑速达到 0.90 m/s，跳跃抬升约 0.18 m。团子在同场景的临时障碍上翻过 9.5 cm 挡块并落回地面，攀上 17 cm 平台并落在顶面。两项验证检查实际角色位移与落点。手掌连续贴边、各关节蒙皮变形和复杂地形接触仍需进一步逐帧验收。

车内五鼠第一人称交互使用 MouseToyInput → MousePaws → MousePawHand。每爪三根主指和一根拇指，各有根节、末节与肉垫。握持按动作调整卷曲，松开后回到放松姿势。每次连续交互固定抓握侧。鼠门和鼠厕优先取把手或布面的实际位置，其他装置使用自己的动态抓握点或交互碰撞体中心。手臂使用经过肘部的连续曲面，向腕部渐细。MousePawInteractionReview.Batch 在雾峰列车内检查鼠门与鼠厕布帘，输出 Library/MousePawInteractionReview。

Unity D3D11 Play Mode 通过鼠门与鼠厕布帘的抓握、指末节卷曲、松手恢复和人类视角隐藏断言。验证直接调用场景道具与握持动作入口，未回放鼠标轨迹。日志 Library/mouse-paw-interaction.log。

鼠爪交互细化。每根手指由连续蒙皮跨过根节及末节，权重在关节附近渐变。掌面有中央掌垫、拇指垫、外侧掌垫和指腹，末节带短爪。第一人称上臂采用细毛纹理，爪掌采用细颗粒纹理。门把采用手指依次卷曲的包握，鼠厕布帘用拇指与靠内主指捏布，其他手指较松。验证续用 MousePawInteractionReview.Batch。

D3D11 在列车实景复验两种抓握和松手。门把的内侧主指与中指末节分别弯曲 24.4° / 22.5°，布帘分别为 36.6° / 14.7°。结果与截图见 Library/mouse-paw-detail.log 和 Library/MousePawInteractionReview。

团子第一人称鼠爪按原模定稿。TuanziPawsBuild.Build 从 24 cm 团子蒙皮提取实际左右肩至爪尖的几何、UV 与材质。左上臂 / 前臂 / 腕至爪尖为 26.0 / 23.3 / 20.7 mm，右侧为 27.8 / 23.8 / 25.4 mm。MousePawHand 以这两组尺寸计算肘部和腕部，目标超出可达范围时停止伸展。原模爪尖通过局部变形提供包握和捏布两种姿势。旧手工爪掌与爪尖外观属于前一轮样式。TuanziPawsBuild.Build 和 MousePawInteractionReview.Batch 分别验证提取尺寸、实际材质引用、握持时的骨长与松手恢复。

第一人称鼠爪肘腕调校。MousePawHand 保持原骨长，肘屈曲限在 18°–108°，肘的弯曲方向在伸手过程中连续平滑。腕屈伸上限 32°，抓握旋转由前臂和腕分担。TuanziPawsBuild 在肘、腕附近平滑相邻骨骼的蒙皮权重，手掌其余网格沿用原模。MousePawInteractionReview.Batch 逐步检查鼠门和布帘抓握的骨长与角度。

团子第一人称手臂曲面精修。原模蒙皮提取时隔离躯干面片，沿原 UV 接缝共用几何邻域平滑手臂，细分后以原始法线为主补足局部过渡。肘部增加随上臂与前臂共同转动的蒙皮关节，承担关节中央顶点权重。抓握与捏布继续使用原贴图与爪型。Unity 检查通过 MousePawInteractionReview.Batch。

## 雾峰站站台与站房外观升级（2026-12-04，Claude，未提交）

- 几何：`tools/world_assets/station_area.py`（新）生成站房外观、站台段、长椅、立灯；`build_wufeng_world_kit.py -- --only-station-area` 只重出这四个 FBX。室内布局、碰撞通道（正门、五鼠洞）沿用原值；站房长雨棚按美术板改为门廊。
- 画风：整个 `Station_Wufeng` 挂 `WufengAnimeInterior`。室外用新着色器 `Resources/Shaders/AnimeStation.shader`，名为 `Interior` 的部分仍用列车的 `AnimeInterior`。站区开关为 `PlayerPrefs "StationAnime"`（默认开），不再跟随“车内新海诚画风”；列车侧代码未改。
- 审查：`WufengWorldReview.Batch` 增加 `station_A..I` 固定机位和 `look_plain / look_A_train / look_B_outdoor` 对照图，`SHOTS_OK`、`WUFENG_WORLD_REVIEW_OK` 通过；对照图副本在 `tools/world_review/station_look_compare_20261204/`。
- 未验证：实际走进门、鼠钻洞和爬桌，交互点与面板，碰撞手感，帧率。
- 未做：调度室室内、茶山站、美术板上的两间附属小屋、站台雨棚钢架换样式。

### 同日追加（未提交）

- 站房建模往写实调：毛石、瓦片、窗框、角石、檐槽、门廊柱都改细；灰泥与石材加表面颗粒法线（灰泥底图带受潮渐变，平铺会出横纹，所以不用底图）。改前模型与脚本备份在 `tools/world_review/station_model_v1_20261204/`。
- 站房窗玻璃在室外画风下白天映天空、入夜亮灯。
- 车外壳：`Assets/Scripts/World/TrainExteriorAnime.cs`（新，由走廊桥接挂载）套 `AnimeStation`。车壳内外是同一批网格，镜头在车里时还原，在车外时套上。列车侧代码未改。对照图在 `tools/world_review/train_look_20261204/`，`TRAIN_EXTERIOR_ANIME_OK materials=58`。
- 未验证：游戏中实际上下车时的切换观感与卡顿、夜间车外观感、帧率。

## 2026-12-04：速度表接入、远山草地画风、列车整列参考图（Claude，未提交）

- 右侧机械速度表：`Assets/Scripts/Cab/CabSpeedometer.cs`，场景载入后自动挂到 `Speed_Needle_Pivot`。
- 主台仍未接：四个警示灯（油压低、水温高、充电、故障，`Unbound_Warning_Lens_0..3`），通信/备用安装位为空。
- 地形画风：`Assets/Resources/Shaders/AnimeTerrain.shader`（+ 同名 .mat，带实例化）；`Assets/Scripts/World/WufengAnimeLandscape.cs` 运行时给 10 块地形换材质，给 Meshy 树丛与岩石套 AnimeStation。开关同站区 `StationAnime`。TerrainData / TerrainLayer 资产未改。
- 地面立体草 `Wufeng_Terrain_Grass3D` 改用 `Railway/World/AnimeFoliage`（项目材质改动，不随开关切换）。
- 审查多出 `ANIME_LANDSCAPE_OK`；整列参考图在 `tools/world_review/train_reference_20261204/`，改前基线在 `tools/world_review/landscape_baseline_20261204/`。
- 未验证：打包版本、帧率、游戏内开关切换。

### 实体草与风（2026-12-04）

用户要求：所有草要有实体，不能只是贴图；树和草随风有飘逸动作；建模要精细。分步做。

- `WufengGrassField`：镜头周围约 62 m 实时撒叶片几何（实例化），避开轨道、土路和非地形碰撞体；开关同 `StationAnime`；开启时隐藏旧批次 `Meadow_Grass_Tufts`（不删除）。
- `Resources/Shaders/AnimeGrass.shader` 与共用风场 `WufengWind.hlsl`；`AnimeStation` 增加 `_WindSway`，Meshy 树丛由 `WufengAnimeLandscape` 打开。
- 评审动态帧：全局 `_WufengWindShift`；输出在 `tools/world_review/grass_wind_20261204/`。
- 未做：树影跟随摆动、精细树模、远山实体树（现在仍是地形着色器画的树丛）；帧率与打包版未测。

### 泥土地面、起伏与地上物（2026-12-04，取代上节的绿色草地做法）

用户反馈：草太假；地面应是正常泥土（绿色由独立建模负责）；土地不一定平、也不一定空。

- `AnimeTerrain` 改为泥土/岩石/道砟，不再画草色和树丛；`WufengSoil.hlsl` 供地形与土堆共用，并用法线扰动做坑洼。
- 模型套件 `tools/world_assets/build_wufeng_vegetation.py` → `Resources/Vegetation/WF_Veg_Kit.fbx`（草丛、矮草、阔叶、三叶、穗草、枯草、花、碎石、石块、土包、土坷垃、灌木、枯灌丛、枯枝、树桩）。
- `WufengGrassField` 种草本；`WufengGroundScatter` 撒起伏与地上物，并把悬空的路堑岩石下沉。均运行时生成、无碰撞体。
- 脱轨弯道参考图：`tools/world_review/derail_curve_20261204/`（K1+890..K2+350，空线与整列各一组）。
- 未做：真实改地形高度（TerrainData 含他人未提交改动）、远处实体乔木、树影摆动、茶垄绿块替换；帧率与打包版未测。

### Android 移动端渲染与触控 HUD（2026-12-07）

- `Assets/Scripts/UI/Interact/InteractGlass.cs`：移动端（`Application.isMobilePlatform`）跳过 UI Toolkit 自定义 `backdropFilter`（`LiquidGlassFrost`/`LiquidGlassFilter` + `Blur`），改用原生液态玻璃半透明底色与 `Rim` 亮边，解决 Android Vulkan/GLES3 下右侧半屏冻结、弹窗残影与加载卡背景穿透问题。
- `Assets/Scripts/UI/Interact/LoadingCard.cs`：加载遮罩背景不透明度从 `0.94f` 改为 `1f`，防止无相机清屏阶段进度条光点重影。
- `Assets/Scripts/AndroidGamepadRuntime.cs`：移动端启动前自动写入 `Cab.Interaction.Intro.v1 = 1`，跳过 PC 端「选一个顺手的交互键（E 键 / 鼠标左键）」首次弹窗。
- `Assets/Scripts/World/CorridorMobileGamepadInput.cs`：触控 HUD 统一改用 `InteractGlass.Dress(..., blur: false)` + `InteractTheme.Label`，移除与原生左下/右下/右上重复叠压的旧状态条与按钮，改为顶部居中胶囊栏（`平板`/`视角`/`动作`/`五鼠`）与内收边距的拇指双推杆/圆形动作键布局（`牵引 ±` 竖排、`制动 ±` 横排、4 枚圆形车控键、`启机` 就绪自动隐藏）；虚拟摇杆与视角滑动同时支持**车外走廊步行**与**车内站立走动**（车内通过虚拟 `KeyboardState` 驱动 `AtoCameraViews`，右上小圆钮自动切换为「入座」）。

### 沙艇体系（1 代沙梭 0721「沙子飞猪 / 千里马」Parts 1–5 & 3 代沙舰「沙鲸」原型 Part 6，2026-12-08）

- **统一命名口径（2026-12-09 用户拍板）**：总称 **「沙艇」**；轻型高速穿梭机（如 0721「沙子飞猪 / 千里马」）称 **「沙梭」**；36 m 重型浮空运输/巡洋舰称 **「沙舰 / 重沙艇」**（正式对应第三代 **「沙鲸号 / 沙鲸计划」原型舰**）。对应完整四代分批民用谱系：0 代试验车「奇幻沙子」（2050）→ 1 代商用飞艇「沙子飞猪 / 0721」（2053）→ 2 代分批矩阵（2063「沙驴号」通勤首发 → 2064「沙鸡号」微车 / 「沙牛号」货运 → 2065「沙熊号」山区 SUV → 2066「沙燕号」双座轻型飞行沙梭 → 2068「沙鹤号」支线客运沙梭）→ 3 代重型沙舰「沙鲸号」（2076–2077 试车中，极寒 `-20°C` 续航跌至 47%）。
- **军警特种沙艇双轨序列（2026-12-09 补齐）**：按年代错峰列装，对应三阶 6 星通缉——2 代民改警：1–2 星 **「沙犬号」**（2066，← 沙熊/沙驴基层巡逻）、3 星 **「沙隼号」**（2069，← 沙燕低空高速拦截，序章蓝徽追捕艇）、4 星 **「沙狼号」**（2071，2 代后期 ← 沙鹤跨区联勤重装拦截）；独立军用线：5 星 **「沙雕号」**（2073，2 代半独立重装突击炮艇，序章红星边防追捕艇）、6 星 **「沙鲲号」**（2077，3 代先导 ← 沙鲸平台军用化武装指挥沙舰）。当前已完成 3D 建模的资产为 `WF_SandCraft_Chollima.fbx`（1 代 0721）、`WF_SandShuttle_Swallow.fbx`（2 代沙燕号）、`WF_SandShuttle_Falcon.fbx`（2 代民改警沙隼号）、`WF_SandGunship_Eagle.fbx`（2 代半独立军用沙雕号）与 `WF_SandAirship_Cruiser.fbx`（3 代沙鲸原型）。
- **沙能发动机序列（USET `US` 系列，2026-12-09 用户拍板）**：采用「工程代号 + 机械绰号」双轨命名——`US-10「火种」（Spark）`（1 代 0721 手工精装原型堆）、`US-22「响尾蛇 / 蜂鸟」（Sidewinder / Hummingbird）`（2 代民用主力：沙燕/沙鹤用；地面减配型 `US-22G` 装沙驴/沙熊，因流化硅床高频沙沙共振得名）、`US-25M「霹雳」（Thunderbolt）`（军警高功拦截专用：沙隼/沙狼/沙雕用）、`US-300「熔炉 / 巨兽」（Furnace / Leviathan）`（3 代沙鲸/沙鲲重型串联堆）。
- **沙艇五大核心弱点（世界观与玩法对抗基准）**：1) **恶劣天气与强雷暴脆弱**（山谷浓雾盲航、电弧反应堆畏雷击与侧风）；2) **重货悬停能耗陡增**（大宗矿砂/木材运输成本远高于铁路）；3) **玻璃态硅渣清灰维保频繁**（闭环流化硅床定期需进站开底舱清渣）；4) **外挂反应堆吊舱与硅床视窗暴露**（侧翼吊舱与散热/磁约束环为物理薄弱点）；5) **无法穿行隧道与长时极寒停机**（强依赖地面站台供电与铁路转运兜底）。

- **Blender 模块化重构与导出**：`tools/world_assets/sand_craft_parts/export_chollima_preview.py` 串联 `part1_chollima_hull.py` ~ `part5_chollima_living_cabin.py`（`bake_space_transform=False` 保留机械枢轴、17 个 `CURVE` 转 `MESH`、580 个无 UV 网格生成米制 Box UV），导出 611 网格 / 76,082 三角面至 `Assets/Resources/Models/World/WF_SandCraft_Chollima.fbx`，并生成 9 张 CRT/仪表/电视/海报贴图与 7 套 NF-5K 风格 3-Map PBR 纹理（`_Albedo` + `_Normal` + `_MetallicSmoothness` RGBA：`CastOlive`/`Leather`/`Gunmetal`/`BrushedSteel`/`Mahogany`/`AntiqueBronze`/`PlaidFabric`）至 `Assets/Resources/Models/World/Textures/Chollima/`。
  - **Part 1–4**：车外 `ext_dark_metal` 纯正深枪灰、平滑底盘过渡、侧腹折叠展开短翼（`Chollima_WingPivot_L/R`）+ 翼尖闭环流化硅床沙能反应堆（精密多级旋压收敛-扩张钟形磁约束离子喷口 + 双铜感应线圈，零 Z-fighting）、尾部雷达信标 `Chollima_TailRadarGlobe`（`glow_radar_strobe`）、27 个独立枢轴交互控件 + 6 枚 3D 仪表指针 + 古铜飞马雕像。
  - **Part 5（后段生活舱，`part5_chollima_living_cabin.py`）**：严格内嵌于 `|x| <= 1.38, y = -3.65..+0.66, z = 0.66..2.78`（零穿模），采用世界空间 Box UV 消除桌面/布料拉伸；对照 `Assets/Resources/bg/cabin_interior.png` 构建前隔断墙 + 独立可滑动推拉门 `Ctrl_CabinSlideDoor` + 发光电视 `Cabin_DoorTVScreen` + 书法挂轴/`0721` 铭牌/海报、左格子布沙发/圆润 `Subsurf` 抱枕/公仔/黄铜壁灯/行李架与 4 个行李箱、嵌入式边框三拼板红木茶几（绿瓶/茶具/点心碗/笔记本）、右卧铺长凳/中国结流苏与后部补给木箱。
- **实时灯光与闪光控制器**：`Assets/Scripts/World/ChollimaLightingController.cs` 只读复用列车原生 `RR/LampGlow`（`Resources/Cab/Lamp_Glow` 与 `Lamp_Shaft`），驱动前大灯体积光束、尾雷达 1.4 s 航空双闪、背脊红闪、黄昏限定的翼尖流化沙床暖琥珀微光，以及均衡照度的驾驶室与后段生活舱暖光照明。
- **NPC 编队材质兼容**：`Assets/Scripts/World/CorridorSandCraftTraffic.cs` 补充 `ext_dark_metal`、`glow_sand_amber`、`glow_radar_strobe`、`statue_bronze`、`cabin_plaid`、`bottle_green`、`luggage_*` 等映射（继续严守 NPC 编队绝不使用 0721 钴蓝涂装）。
- **Unity 实机 URP 画风与光照验收**：`Assets/Editor/World/SandCraftInGameReview.cs`（`Tools/World/Review 0721 Chollima In-Game Lighting` / `SandCraftInGameReview.Batch`）实现 100% 游戏原生新海诚画风对齐——车外采用 `Shaders/AnimeStation`，驾驶室与生活舱均采用 `Shaders/AnimeInterior`（同步 `_AnimeInteriorTone`/`Shade`/`Sun` 全局参数并保留 7 套 PBR 法线贴图），输出 `u01`–`u05`（含黄昏后段生活舱视角 `u05_living_cabin_ingame_pov.png`）；日志 `WING_PIVOTS_OK count=2`、`INTERACTIVE_CONTROLS_OK count=28`、`SAND_CRAFT_UNITY_REVIEW_OK`。
- **Part 6（第三代「沙鲸」原型沙舰，`WF_SandAirship_Cruiser.fbx`）**：`tools/world_assets/sand_craft_parts/part6_sand_airship_cruiser.py` 构建 36 m 装甲主囊体（10 道贴合环肋、防撞头锥与系留环/空速管、侧腹散热百叶与铜管、脊背护栏检修栈桥与 4 具螺栓加沙筒仓、前抛物面雷达与双闪标）、下挂龙骨桁架与前出全景舰桥（5 窗棂玻璃/暖光内舱/双万向探照灯/每侧 10 铜框舷窗/货舱双门与 3 具底舱硅渣排料门）、4 具外挂闭环流化硅床沙能反应堆吊舱（无航空扇叶，含沿翼面外接铜管供沙管路、5 栏暖琥珀砂床视窗、航行灯鳍与带散热鳍片/双线圈的多级旋压磁约束离子喷口）及十字尾翼，导出 341 网格 / 24,188 三角面至 `Assets/Resources/Models/World/WF_SandAirship_Cruiser.fbx`（`CRUISER_FBX_EXPORT_OK`）。
- **Part 7（第二代可飞行民用沙梭「沙燕号」，`WF_SandShuttle_Swallow.fbx`）**：`tools/world_assets/sand_craft_parts/part7_sand_shuttle_swallow.py` 按「2066 复古流线型民用飞行轿跑 / 浮空快艇」定位构建（彻底去战机化）：5.8 m 圆润轿跑车身（复古前防撞杠、双圆暖光车头灯、朱红/镀铬腰线、车门区镀铬门把手、机腹硅渣排料门与宽大滑橇）、并列双座全景硬顶座舱（贴合 A/B/C 柱与橡胶密封条的汽车级高光低噪挡风玻璃、双雨刷、内/外后视镜、带侧翼双橄榄绿座椅、中央扶手箱与悬浮推杆、木纹中控与方向盘）、后背胶囊式压力流沙储罐（twin 紧固抱箍、3 栏格栅砂量视窗、黄铜法兰接头与铜加沙口）、水平「燕尾双剪」尾翼，以及翼根整流平滑过渡的侧腹短翼与翼尖一体化闭环流化硅床反应堆吊舱（4 栏琥珀砂床视窗、外露黄铜供沙管、多级旋压磁约束离子喷口与双铜线圈），导出 145 网格 / 10,264 三角面至 `Assets/Resources/Models/World/WF_SandShuttle_Swallow.fbx`（`SWALLOW_FBX_EXPORT_OK`），并由 `CorridorSandCraftTraffic.cs` 在高空民用编队优先刷出。
- **Part 8（3 星交安局高速拦截沙梭「沙隼号」，`WF_SandShuttle_Falcon.fbx`）**：`tools/world_assets/sand_craft_parts/part8_sand_falcon_police.py` 配合 `gen_falcon_livery_tex.py` 基于「沙燕号」民用轿跑母体做民改警强化改装：机身采用无顶/侧接缝柱面 UV + `2048×2048` 警用彩绘贴图（`Textures/Falcon/Falcon_Body_Livery_Albedo.png`，警务白主身 + 深警蓝流线引擎盖箭形饰带与下裙边 + 反光金细线 + 「警 察 / 交安警察 POLICE 04」与金边盾徽，彻底消除曲面贴块穿模），翼尖上下叠放双联 `US-25M「霹雳」` 强化流化硅床推进堆（全机 4 具磁约束离子喷口 + 加粗双路黄铜供沙管），配车顶双层高能红/蓝爆闪警灯条、前牛栏杠红/蓝中网爆闪灯 + 测速雷达鼻罩 + 双高音喊话器、A 柱双电动侧探照灯 + 机腹搜索探照灯 + 光电球、后背装甲护笼双联高压胶囊流沙罐与双长鞭天线，导出 209 网格 / 14,604 三角面至 `Assets/Resources/Models/World/WF_SandShuttle_Falcon.fbx`（`FALCON_FBX_EXPORT_OK`），并由 `CorridorSandCraftTraffic.cs` 在高空巡逻槽位优先刷出。
- **Part 9（5 星边防军独立重装炮艇「沙雕号」，`WF_SandGunship_Eagle.fbx`）**：（小体型成年驾驶员紧凑型载具世界观方向已同步至 `参考资料/设定/世界观与车辆设定.md` §二）`tools/world_assets/sand_craft_parts/part9_sand_gunship_eagle.py` 配合 `gen_eagle_livery_tex.py` 按「飞空铁甲重炮堡垒 / 悬浮武装炮舰」彻底去战机化构建（无尖鼻、无飞机机翼与尾翼）：7.6 m × 3.2 m 宽体 8 边倾斜铁甲艇身（平头防撞推障铲杠、双大口径探照灯、ERA 反应装甲裙板、`2048×2048` 寒地军绿折线迷彩与「红星 / 边防 07」贴图、4 腿重型液压着陆脚掌）、艇背居中 360° 重型装甲主炮塔（带抽烟装置与多孔制退器的 2.7 m 大口径主炮 + 并列机枪 + 烟雾弹 + 红色光电瞄准镜）、宽体低矮防弹装甲舰桥、艇首下颌双联速射副炮塔、双肩集成 6 联重型火箭发射箱、后背全封闭装甲双联流沙舱，以及四具粗壮装甲悬臂外挂的重甲包裹式 `US-25M「霹雳」` 流化硅床推进舱，导出 200 网格 / 8,576 三角面至 `Assets/Resources/Models/World/WF_SandGunship_Eagle.fbx`（`EAGLE_FBX_EXPORT_OK`）。
  - **2026-12-11 艇底与质感重做（星际战舰母舰搭载小型炮艇气质）**：艇底改为深 V 型船底（`build_boat_bottom`：龙骨梁、舭部护栏、每侧 2 道防溅条、5 道横向肋骨、艉部双护鳍、艏柱、舭部排渣舱，着陆腿缩短并落在龙骨下）；装甲改用做旧 PBR 套件（`gen_eagle_livery_tex.py` 生成 `Eagle_Armor_Albedo/Roughness/Bump.png` 轧制钢板、焊缝、铆钉、油污、划痕，船体彩绘叠加烟尘污渍与红色吃水线），避免塑料感；新增 `build_starship_gunboat_details`（叠层装甲台阶、背部沟槽与肩部机械细节、舷侧青蓝/琥珀灯带、机库夹爪舱、艏部装甲喙与青蓝传感缝、艏艉近防炮塔、指挥桅杆与雷达、艉部三联主推进器阵列），当前 364 网格 / 14,972 三角面。贴图路径 `Assets/Resources/Models/World/Textures/Eagle/`，QA 图含艇底仰视 `e06_underside.png` 与侧面轮廓 `e07_profile.png`。
  - **2026-12-13 推翻重构：一体化 5 星边防军战术重甲炮艇（「比例校准 + 亮可读山地军钢配色」）**：
    - 涂装与亮可读抗塑料配色（`gen_eagle_livery_tex.py` + `part9_sand_gunship_eagle.py`）：贴合 8.5 m 级大气层内边防重甲炮艇定位，采用**浅灰绿钛钢上甲板反荫蔽 + 白线分界条 + 中灰绿山地军钢船体 + 可读深枪铁灰舭部 + 暗锈红吃水线**，辅以做旧战列绯红与战术黄铜金点缀；将 `y = 1.00..3.10` 上舷侧线性化为单整平面，使「红星 / 边防 07 / BF-07 ARMORED GUNBOAT」100% 落于同一平面且无折痕；全舰装甲接入 Cycles `AmbientOcclusion`（抬高暗部基底保可读性）+ 3D 多尺度 `Noise` 粗糙度/铸钢微凹凸 + `Pointiness` 倒角磨白；
    - 五大重装一体化总成：`Eagle_MonolithicHull`（10 截面连续炮艇船体、贴合式舰艏鼻锥与内凹带护栏矩形探照灯、下颌光电球与加粗 30mm 双联带消焰器重型机炮、止于登乘门前的中后舷连续裙板与带铰链/拉手/3 级扶手的乘员舱门、机腹双嵌入式悬停百叶格栅、干净清爽的尾部防爆舱壁与真开口带铜环青蓝发光主加力喷口）+ 连续中轴上层建筑脊（前倾隐身舰桥、炮座与双侧斜置 6 联重型 VLS 导弹井及侧舷散热百叶、后段流化硅舱/双铜加沙口/双散热百叶、后甲板带弹鼓与光电箱的多面削角 RWS 近防炮塔及双雷达杆隐身主桅杆）+ **战术重炮比例的双联 3.25 m 电磁沙能主炮塔**（连续阶梯式护盾、4 道铜质电磁加速线圈、琥珀能量导轨槽与真开膛多孔制退器）+ **双侧可垂直倾转 VTOL `US-25M` 推进短舱**（`Eagle_NacellePivot_L/R` 独立旋转关节，原点对齐于舰侧重型旋转耳轴 `Eagle_NacelleTrunnion_*` 与同轴铜质供沙旋转接头，垂直上升/贴地悬停时绕局部 X 轴向下竖转至 `85°–88°`，配琥珀流化硅床视窗与双铜线圈平滑真开口发光离子双喷口）+ 4 腿可收放液压起落架（`Eagle_GearLeg_{R|L}_{F|R}`，`SandCraftLandingGear.cs`），导出为 `234` 网格 / `15,896` 三角面的 [WF_SandGunship_Eagle.fbx](file:///d:/Unity%20Project/RailwayRenaissance/Assets/Resources/Models/World/WF_SandGunship_Eagle.fbx)（`EAGLE_FBX_EXPORT_OK`）；新增 `Assets/Scripts/World/SandCraftPropulsionVFX.cs`（带 EMA 速度平滑与 `0.45 s` 滞回保护的 5 态自动 VTOL 状态机 `Parked/Takeoff/Hover/Cruise/Landing`、自动联动 `SandCraftLandingGear`、3 层 `128×256` 程序化马赫环 URP Additive 离子焰与动态点光源、流化硅床琥珀脉动及贴地 VTOL 下洗扬尘）与 `Assets/Scripts/World/SandCraftWeaponVFX.cs`（Dahlgren 电磁导轨炮等离子爆燃+45 颗熔渣火花+钨芯穿甲弹丸、Mk 41 VLS 尖锥尾翼战术导弹+滚滚氧化铝浓烟柱、颌下 30mm 交错实弹与湍流火球、尾部 CIWS 点射及 `TriggerDemoSalvo()`），配套 `e09_vtol_ascent.png`（Cycles `Principled Volume` 3D 体积超音速马赫环尾焰）、`e10_weapons_firing.png`（体积等离子爆燃+VLS 浓烟热发射+30mm 实弹验收图）及物理 `MULTIPLE_SCATTERING` 自然光测试 `e11_daylight_vtol.png` / `e12_daylight_weapons.png`；另新建独立 3D 硬核内饰生成器 `part9_eagle_interior.py`，导出同坐标系对齐的 [WF_SandGunship_Eagle_Interior.fbx](file:///d:/Unity%20Project/RailwayRenaissance/Assets/Resources/Models/World/WF_SandGunship_Eagle_Interior.fbx)（`188` 网格 / `6,280` 三角面，含双座装甲驾驶舱 MFD/HUD/HOTAS/VTOL 操纵台、中舱炮座环/手轮气密登乘门/4 折叠边防军跳跃座椅/武器急救架、后舱流化硅反应堆琥珀观察窗与双铜供沙管阀组），并通过 `i01–i04` 4 张内饰验收图核验。

### Android 平板与触控实机 UX 修复（2026-12-08）

- **VN 平板右上角对齐**：`Assets/Scripts/VN/VNViewportLayout.cs` 取消触屏端 `Mathf.Max(right + 16f, 44f)` 额外左偏，`Auto` / `Menu` 栏紧贴安全区右缘 `right + 10f`。
- **3D 载入进度条单调递增**：`Assets/Scripts/UI/Interact/LoadingCard.cs` 的 `StageLoad.Part` 与 `LoadingCard.Tick` 加入 `Mathf.Max` 单调保护，消除进入 3D 世界时异步阶段切换导致的进度条回弹。
- **3D 触控 HUD 与手势重构（`Assets/Scripts/World/CorridorMobileGamepadInput.cs`）**：
  - 全屏非阻塞单指滑动转视角（通过 `RuntimePanelUtils.ScreenToPanel` + `panel.Pick` 跳过所有交互 UI，驾驶/车内/车外通用，`LateUpdate` 同步写入驾驶室/车内主相机）。
  - 步行摇杆放大至 `188×188`（`JoyRadius = 78f`），移除独立「冲刺」与「上车」按钮，改为三段步态（步行 → 外推疾跑 → 继续外推超级疾跑，上拉到底锁定超级疾跑；顶部悬浮状态胶囊），右侧仅保留「交互」（智能切换锚点/入座/上车）与「跳跃」。
  - 软件内侧滑返回：`TabletEdgeGesture` 侧边热区扩至 `64px` 并新增边缘弧形箭头反馈，`GameMainUI` 放行窗口态平板与注册向导侧滑，`CorridorMobileGamepadInput` 支持 3D 漫游抽屉与站前经营面板侧滑关闭。
  - Android 原生沉浸、震动与生命周期：`Assets/Plugins/Android/AndroidNativeBridge.java` + `Assets/Scripts/AndroidNative.cs` 封装刘海/挖孔短边延伸与 Sticky 沉浸全屏（`AndroidGamepadRuntime` 在切回焦点时自动重刷，暂停时自动保存 `PlayerPrefs`），并为牵引/制动推杆、换向、疾跑/超级疾跑、跳跃、鸣笛及侧滑返回达标接入线性马达震动反馈。
  - Android 游戏手势防误触退出：`AndroidNativeBridge.applyGestureGuard` 在屏幕左右下侧拇指操作区设置 `190dp` 高系统手势排除区（`setSystemGestureExclusionRects`），`installBackGuard`（API 33+ `OnBackInvokedCallback`）配合 `AndroidGamepadRuntime.OnAndroidNativeBackInvoked` 实现 2 秒内二次侧滑才触发返回的防误触拦截。
  - 驾驶模式移除多排按钮墙，改为左右 **垂直推杆滑块**（左侧牵引 `0~8` 级、右侧制动 `6` 档）+ 底部居中 3 枚胶囊（`启机/松停放`、`换向` 点按或左右划切档、`鸣笛`）。
- **屏蔽纯触屏端 `X`/`E`/键位提示与引导优化**：`WufengCorridorExploreUI.cs`（纯触屏态 `漫游引导` 移至顶部居中 `TopCenter` 避开摇杆与按钮，隐藏 PC 快捷键对照表并展示手势说明）、`CorridorStationInteraction.cs` 与 `WorldQuestRunner.Clock.cs` 在未接外置手柄的移动端全部隐藏 `X`/`E`/`Tab`/`F5`/`M`/`F8` 字样，改为「点按交互」「轻触跳过」。
- **模拟手机号/验证码与安卓本地选图**：`TabletSetupWizard.cs` 为手机号/验证码启用数字键盘（`NumberPad`）、自动聚焦、取消全选覆盖、新增「填入验证码」快捷按钮与满 6 位自动校验；新增 `Assets/Plugins/Android/TabletImagePickerBridge.java` 与 `TabletFilePicker.PickImageAsync`（`TabletAvatar.cs`、`TabletSettingsAppUI.Account.cs`、`MusicStageBackgrounds.cs`、`RailwayMusicTerminalView.Settings.cs`），打通 Android 原生相册选图。




苏星柠手势（2026-12-15）。场景有启用的 XingningHands 且距离玩家不超过 3 米时，K 动作轮盘可切换到最近的苏星柠，选择左右手和伸掌、握拳、竖中指、指向、点赞、比耶、捏取、握持。执行时再次确认距离。原玩家与岁月入口保留，未自动生成角色或道具。

## 雾峰站前街与检修实训间（2026-12-15）

参考《序章剧情》村口与铁路位置、《苏星柠_人物背景与剧情衔接》机车棚经历。街道与商铺是新增的场景布置。由雾峰站站房两端绕至背轨侧，沿街设日杂铺、雾峰茶铺、检修实训间。前两间为外景。蓝牌实训间开放进门，接近星柠后按 K 切换到她。K0+185 的道口村道与原村宅保留。

`WufengStreetBuilder.Build` 从站区材质和星柠嵌套预制体生成 `Resources/World/WufengStationStreet.prefab`。修改建筑后用 Railway/World/Build Wufeng Station Street 重建。WufengSite.Steps 在植被占位计算前安装，街道局部 X 沿站台、Z 远离轨道。WufengAnimeInterior 根据 Interior 分组区分站房室内外材质，星柠仍使用角色着色器。相机接近 35 米时启用角色和室内灯，离开 40 米后关闭。不写入场景文件，不增设快捷键。

`RailwayRenaissance.World.EditorTools.StationStreetReview.Batch` 在走廊播放，输出 Library/XN 下的 streetOverview、street、shop、training 截图，并使用 CorridorBodyClearance 检查连接道与入口，省略 -quit。加 -buildStreet 可在测试前重建街道。

站房两端有站前街指示牌。建筑下的山坡通过 WufengStationStreet.Grade 在局部运行时地形副本上修整，并同步地面碰撞，卸载时释放副本。实训间有地面站位圈、身高刻度、工具交接板和工作台。步行检查包括街面、两个入口和绕至星柠身后，未覆盖移动端人工漫游。

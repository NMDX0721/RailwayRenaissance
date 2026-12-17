# 3D 世界里按 Tab 呼出平板（叠层模式）

2026-12-05 起，平板可以直接叠在 3D 世界上使用，不再需要 F10 卸载 3D 场景回平板。这是“平板玩法迁入 3D 世界”方案的第一步（1a），方案文档见项目 Claude Doc《平板玩法迁入 3D 世界：迁移方案》。

2026-12-08 确认 3D 世界是游玩主体，平板是随身工具。暂停菜单将随手拿出平板和退出 3D 世界标为两个操作。窗口呼出只通过 `InteractPanel.ModalShown` 门控玩家输入，列车仿真、世界时间和世界画面继续运行。暂停菜单仍可独立暂停。

## 操作

| 按键 | 作用 |
|---|---|
| Tab | 呼出 / 收起平板（平板里的输入框有焦点时不收起） |
| F | 平板开着时切换窗口模式与全屏模式（输入框有焦点时不响应） |
| Esc | 平板里的返回；已经在桌面时收起平板 |
| Z | 循环视角（原来是 Tab） |
| 6 | 车外步行时回到站台位（原来 6 和 Tab 都可以） |

暂停菜单提供“平板 · Tab”。窗口模式的透明蓝色操作条跟随平板投影边缘，提供返回、主页、最近应用、全屏和收起。能操作实体键时，亮屏、息屏和音量只在机身对应按键处提供。全屏、第三人称或缺少实体键时在操作条提供备用入口。按钮之间留出小间距，屏幕动作的文案和图标随状态切换。第一人称用实体玻璃的四角投影，第三人称用显示窗口边界。空间不足时换到另一侧或上方，操作条使用游戏交互层的字体、颜色和玻璃描边。全屏模式在平板画面之外预留独立的底部游戏操作区，窄屏改用图标，并计入系统安全区。F10 返回平板的入口保留。

第一人称手持时，按钮由独立的 `InteractLayer` 游戏面板绘制，玻璃只显示平板应用。点击返回时，食指从左边缘向内划；主页从底边上划；最近应用在底边上划后稍停。手势结束时调用既有系统操作。全屏、无法持握和开启“减少动效”时直接执行。Tab 和 F 可随时控制设备层，平板内的通知和控制中心仍可通过状态区点开。离开 3D 后使用系统设置里的原有导航方式。

## 行为

- **窗口模式（默认）**：屏幕叠层占画面高度的 66%，水平居中，下沿离屏幕底边 6%。手持玻璃约占高度的 54%。显示期间收起 3D 右侧快捷栏，行车信息保留。模式记在 `PlayerPrefs` 的 `Tablet.Overlay.Windowed.v1`。
- **全屏模式**：和原来一样铺满屏幕。两种模式之间切换有缩放过渡。
- **呼出/收起动作**：通用动作，从下方升起 56 逻辑像素、由 94% 放大到 100% 并淡入，240 ms，EaseOutCubic；收起反向。开启“减少动效”时不做动画。
- **世界不暂停**：时间、列车、天气照常走。平板开着时 `InteractPanel.ModalShown` 为真，读这个开关的 3D 脚本（移动、视角、上下车、交互提示等）全部停下；准星模式交还鼠标。
- **鼠标/准星**：准星模式下呼出平板自动切成鼠标模式（光标解锁、指针显示、准星隐藏），窗口和全屏之间切换时保持鼠标；Tab、Esc、“收起”按钮、“驾驶台”任一方式收起后立即切回准星。这是临时借用，不改 `Cab.Interaction.Aim.v1` 里存的选择；平板开着时轻点 Ctrl 不会切换模式。原本就是鼠标模式的玩家不受影响。
- **亮屏**：桌面端使用可操作实体侧键的手持模式时，首次拿出从待机开始。通过触控呼出或移动端入口打开时直接亮屏，首次进入显示锁屏。面容回馈结束后，轻触、上滑或者按空格进入。锁定前打开的应用保留任务与页面。已解锁时单纯收起再拿出，会恢复当前桌面或应用。
- 平板开着时在平板里点“驾驶台”，等于收起平板回到世界。
- 叠层开着时如果平板被别的路径直接藏起来（根元素 display 设为 None，例如从平板进了 VN），`GameMainUI.Update` 里的 `AbortOverlayIfHidden` 会解除叠层：世界恢复响应、准星回来、样式和排序还原。
- 不能呼出的情况：暂停菜单、对话选择、阅读页、仪表近看、鼠窝睡眠、脱轨演出期间。

## 实现

- `GameMainUI.Overlay.cs`（`GameMainUI` 改为 partial）：`ShowOverlay` / `HideOverlay` / `HideOverlayImmediate` / `ToggleOverlayMode` / `SetOverlayTargetRect`。平板逻辑分辨率不变，只对根元素做缩放和平移，各应用布局不用改。叠层期间平板 PanelSettings 排序抬到 120，盖住 3D 的 `InteractLayer`（58），收起后恢复。
- `SetOverlayTargetRect(Rect?)`：给阶段 1b 的平板实体模型用，传入模型玻璃在屏幕上的矩形（像素，左上原点），窗口就贴到那里。
- `InteractPanel.ExternalModal` / `ExternalShown`：外部（平板）占住屏幕的钩子，并入 `ModalShown`，`PointerOver` 在平板开着时恒为真，所以 3D 点击不会穿透。
- `AtoLineLauncher.Update` 读 Tab；`Close()` 先 `HideOverlayImmediate()`，F10 回平板时平板按原来的全屏样子显示。
- 原来不看 `ModalShown` 的字母键脚本补了 `InteractPanel.ExternalShown` 判断：`SaloonReadingLights`（R）、`CabExteriorLighting`（H/K/G/;/,/.）、`CabDeskLamps`（T/N/Y）、`CabInteriorLighting`（L/I/U/[/]/V/J）、`DestinationBoard`（B）、`CorridorFreeWalkPreview`；鼠标点击补了 `SaloonHoloPanel`、`CabStartupPointer`。

## 阶段 1b：手持平板

- **行为**：窗口模式下按 Tab，平板从腰部抬到眼前（目标约 0.5 s，“减少动效”时 0.15 s）。左手托左下边，右手食指在移动指针或按下时伸向触点，闲置时退到玻璃下方。镜头随持握低头，步行时目标俯角 30°，驾驶座在原姿态上增加至多 15°。收起后镜头回正。玻璃亮屏在抬手过程后半段淡入（`GameMainUI.OverlayShowDelayMs`）。
- **第一人称**（车内步行/驾驶座用 `CabHands` 的手臂；车外雾峰走廊用主角模型 + `CharacterHands`）：平板界面画到模型玻璃的 RenderTexture 上（`GameMainUI.SetOverlaySurface`），点击是从指针向玻璃投射射线并换算 UV。玻璃约占视野高度 54%，中心在视线下方 9°，相机近裁面临时压到 0.05 m。
- **第三人称**（车外走廊）：主角在胸前托着平板、头颈低下，相机不动；界面仍是 1a 的屏幕窗口（玻璃太小没法点），右手指尖按指针在窗口里的相对位置在模型上比划。
- **不拿在手里的情况**：全屏模式、五鼠/团子、车外几个评审视角、上下车和翻越攀爬期间，仍是 1a 的屏幕叠层。窗口切全屏时平板放下、界面回到屏幕；切回窗口再抬起。
- **实现**：`Cab/HeldTablet.cs`（`HeldTablet.Raise()` 由 `AtoLineLauncher` 的 Tab 和暂停菜单调用；早帧 order -500 撤掉上一帧加的低头，`HeldTabletPose` 在 order 250 摆平板、加低头、给手下指令；`CabHands` / `CharacterHands` 改为 order 260 在它之后执行）。`GameMainUI.Overlay.cs` 新增 `SetOverlaySurface`、`OverlayOnSurface`、`OverlayShowDelayMs`；画在玻璃上时平板 UI 无额外外框，外部按钮挂在游戏交互层。`WufengCorridorTrainBridge.WalkingProtagonist` 暴露当前在走的主角。
- **模型**：`tools/tablet/build_tablet.py`（Blender 5.2）生成 `Assets/Resources/Models/Tablet/HeldTablet.fbx`。机身 296.2×203.1×5.67 mm，玻璃 281.1×187.4 mm，比例 3:2。边框跟随机身轮廓。机身正背保持平整，侧壁到正面的过渡由成组倒圆环面构成。`HeldTablet` 从可读的 `Screen__glass` 网格顶点和 UV 拟合投影，以玻璃宽高比生成界面纹理。
- **显示开销**：第一人称直接将同一个 UI Toolkit 面板画到玻璃纹理。纹理按投影估算，1080p 时约 1248×832。全屏、第三人称和收起时解除纹理绑定，纹理缓存至场景退出。模型关闭投影与接收阴影。

- **摄像头外观**：正面长边居中为嵌入式前摄。从横屏背面看，后摄在右上角，采用机身同色的圆角方形底座。底座上部是黑色跑道形嵌件，右侧为单个主摄，左侧为闪光灯。摄像头为外观模型，独立于显示玻璃和触点 UV。Blender 回读 FBX 检查位置、层次、网格和玻璃比例，并从正后方及近处渲染。Unity 在车内步行和驾驶位持握时均加载了前后摄网格。见 `Library/TabletRearCorrection/` 与 [Pad 9 Pro Max 实物评测](https://news.mydrivers.com/1/1149/1149509_1.htm)。
- **材质精修**：外壳和后摄底座使用缎面铝，底座以薄密封圈接合机背。主摄使用窄倒角镜圈、内凹镜筒、深色光学盖片和微凸的镀膜中心镜片。闪光灯有细边和带切面的暖白扩散片。底座下半部的 XRING 字样与背板中央的小米字标用独立网格和各自的深灰材质表现，中央字标放大，XRING 抑制反光以加强银色底座上的对比。Blender 用 FBX 回读验证层次、玻璃 UV 和字样朝向，Unity 运行时材质由 `HeldTablet.Dress` 按同名材质键绑定。预览在 `Library/TabletMarkContrastReview/`。
- **整机细节**：玻璃外侧增设窄密封边。两侧各两组扬声器开孔，另有麦克风小孔、带独立内舌的 USB-C 槽、侧面电源键与顶边音量键。背面保留 XRING、补中央字标和三枚内嵌键盘触点。铝壳在 Blender 导出时一次性切出封底孔腔，暗色内壁合并进一个网格。材质沿用 URP Lit 和名称后缀，屏幕仍是独立的 3:2 UV 网格。造型参考实物评测，尺寸与孔数按游戏模型尺度取值。验收截图和孔深检查在 `Library/TabletWholeDeviceReview/`。见 [快科技 Pad 9 Pro Max 外观图赏](https://news.mydrivers.com/1/1149/1149509_1.htm)。

## 亮屏与锁屏

- `HeldTablet` 按实物照片调整中央字标宽度约 37.5 mm、相机底座比例、键盘触点和扬声器栅孔。实体电源和音量键以相机射线命中网格包围盒并播放下压反馈。玻璃边的操作提示由游戏交互层绘制，也可点击。全屏与第三人称有独立备用入口。
- `GameMainUI` 息屏、锁屏待确认、解锁三态共用同一应用任务。电源灭屏关闭系统面板并暂停前台 UI，亮屏按序播放壁纸渐显、面容图标与确认反馈，再渐隐进入设备。扫脸是主角的剧情演出。减少动效时保留同一操作路径。
- 无可操作实体侧键时，手动息屏后可以轻触黑屏唤醒。触控重新呼出同样会唤醒屏幕。全屏操作条按 `Screen.safeArea` 避开底部和右侧系统保留区。
- 锁屏用项目资源 `Wallpapers/wufeng_lock_blue_hour`，时钟与日期叠在蓝调天空。音量键使用平板播放器的媒体音量并短暂显示百分比。实体接口与扬声器开孔为外观模型。见 [实物背板图](https://img1.mydrivers.com/img/20260908/ca50980a-aab6-45c5-bfe6-0a50249e6117.jpg)、[小米人脸解锁指南](https://cdn.cnbj1.fds.api.mi-img.com/ics-resources/articles/646c74973234545fd058f1a1.html)。

## 平板前台的世界渲染预算

- 窗口和手持模式保留原世界相机、URP 渲染比例、抗锯齿、阴影与 LOD。跳过视锥外的平面镜反射和无投影的散布物批次，视野外仍可能投影进画面的物件照常提交。
- 全屏平板淡入完成以后，主相机继续启用并保持可查询，临时关闭其世界物件剔除掩码、后处理和阴影，跳过草场、散布物、日光光束与列车动态反射的渲染提交。列车、时间、天气和物理继续运行。需要重新露出世界时立即恢复原相机状态，切回窗口、收起、外部隐藏与销毁均走恢复逻辑。
- 帧率或 GPU 帧时间增益需在目标设备实测。

## 未验证与已知限制

- 2026-12-08 雾峰隔离 Play Mode 在驾驶座用鼠标输入触发玻璃外主页键，先完成食指上划，再回桌面并保持持握。最近应用、系统返回、书签原句与分支恢复、退出回书签架均通过断言。测试覆盖车内步行、驾驶座、车外第一及第三人称，并复查全屏时列车仿真继续以及切回窗口恢复可见世界。日志 `Library/tablet-pad9-bookmarks-nav-final.log`，截图 `Library/TabletPad9BookmarksNav/`。安卓触控仍待真机验证。

- 2026-12-08 精修复验 `Library/tablet-device-polish-final.log` 退出 0。车内步行与驾驶座确认手持期间原渲染比例、抗锯齿和相机剔除掩码保持，全屏期间主相机仍启用且列车仿真步继续，回到窗口恢复世界绘制。笔记滚动条箭头隐藏与计算器图标控件均通过断言。截图在 `Library/TabletDevicePolishFinal/`。

- 2026-12-08 正式 `WufengCorridor_V1` 隔离 Play Mode 审查通过车内步行、驾驶座、车外第一及第三人称的呼出、切屏与收起。车内两次持握期间世界时间和列车仿真 Tick 持续增长，`ModalShown` 保持为真，屏幕输出为 960×540。测试通过 UI Toolkit 的屏幕坐标映射派发玻璃点击，真实鼠标悬停与原生点击仍需有焦点的 Game 视图复核。日志 `Library/tablet-held-world-complete.log`，驾驶座笔记和计算器实拍在 `Library/TabletHeldWorldAcceptance/`。

- 2026-12-05 本机批处理验收：`RailwayRenaissance.Editor.TabletOverlayReview.Batch`（带图形、不加 -quit）。走真实入口（空场景 → 平板 → `AtoLineLauncher.Open`），用评审键盘真按 Tab / F / Esc，截图到 `tools/compile/tablet_overlay_review/`。断言全部通过：叠层状态、`ModalShown`、准星/鼠标切换、排序 120 与恢复、按钮位置、Esc 收起时不连带打开暂停菜单、`Cab.Interaction.Aim.v1` 不变。评审用临时展示设置文件，本机开着“减少动效”也会跑动画（批处理约 12 帧/秒，只采到 0→0.84→0.98→1 三帧）。
- 还没验证：真实键盘手感、各应用缩小后的可读性、3D 各脚本是否全部冻结（只验了 `ModalShown` / `AimInput`）、F10 返回后的平板样子、安卓。批处理没有 Game 视图，`Cursor.lockState` 读不到 Locked，只验了指针显隐、以及收起后与呼出前一致。
- 屏幕窗口按显示比例排布；第一人称手持玻璃采用 3:2，布局按设备玻璃尺寸适配。
- 安卓没有键盘：现已通过 `CorridorMobileGamepadInput` 在 3D 画面右上角提供触控「平板」按钮，并在移动平台默认全屏模式打开平板；手柄支持 `Start / Select` 呼出与 `B / Select` 收起。
- `HeldTabletReview.Batch` 隔离 Play Mode 验证了手动息屏、点击黑屏唤起锁屏和触控入口重新打开后亮屏。日志 `Library/TabletWakeReview/unity-android-wake.log`。Android 实机显示与安全区尺寸待验。
- `CODE_MAP` 里 11/28 的设计稿把“检修专注模式”默认键位定为 Tab（尚未编码），现在 Tab 给了平板，那个功能以后需要换键。
- 2026-12-12 修 PR #24 审查意见两条（未编译、未在 Play 验证）：①第三人称低头：主角 FBX 是 Generic 骨架（`animator.isHuman` 为假），原来直接跳过头颈；现在 Generic 时按骨骼名 `Neck` / `Head` 找（与 `CorridorProtagonist` 一致），每个主角只找一次。②玻璃上的输入法候选窗：画在玻璃上时 UI Toolkit 的屏幕→面板换算不是线性的，玻璃外返回 NaN，音乐输入框的 `PlaceImeWindow` 会把 NaN 传给 `LegacyInputAdapter.SetImeCursor`。现在 `SetOverlaySurface` 多一个可选的 `uvToScreen`（`HeldTablet.UvToScreen`，玻璃 UV → 屏幕），`GameMainUI.TryPanelToScreenOnSurface` 用它把输入框位置换成屏幕坐标；不在玻璃上时仍按原来的两点比例换算，并拒绝 NaN。
- 2026-12-12 修 PR #17 补审的四条（Codex，均 P2；未编译、未在 Play 验证）：
  ① 拖着闸把/换向手柄/手轮时按 Tab：`CabContextInteraction.Update` 在 `DragControl()` 前先看 `InteractPanel.ModalShown`，平板一开就松手，鼠标在平板上移动不再拨动驾驶台。
  ② F10 回平板后 RDA 不能走：收叠层走 `Hide()` 会把当前应用转到后台，`OpenCabApp` 的回调原来只把根元素显示出来。现在用 `ShowAfterWorld()` 同时补发 `OnForeground`。
  ③ 从叠层的“返程”应用重看剧集：`StoryReplayService` 单场景加载 `VN_Test` 把 3D 世界卸掉，`AtoLineLauncher` 因为 `DontDestroyOnLoad` 还在、`Running` 一直为真，驾驶台再也打不开。现在它监听 `sceneUnloaded`，自己的场景被别人卸掉就恢复时间和被静音的相机/监听器后自毁（不调 `onClosed`）。
  ④ 窗口叠层下的边缘手势：`OnSystemPointerDown/Move/Up` 改用 `GesturePoint`（`root.WorldToLocal`）和 `GestureSize`（`root.layout.size`），按平板自己的坐标判断顶边/底边。全屏和画在 3D 玻璃上时 root 没有变换，结果不变。

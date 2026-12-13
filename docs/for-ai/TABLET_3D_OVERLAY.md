# 3D 世界里按 Tab 呼出平板（叠层模式）

2026-12-05 起，平板可以直接叠在 3D 世界上使用，不再需要 F10 卸载 3D 场景回平板。这是“平板玩法迁入 3D 世界”方案的第一步（1a），方案文档见项目 Claude Doc《平板玩法迁入 3D 世界：迁移方案》。

## 操作

| 按键 | 作用 |
|---|---|
| Tab | 呼出 / 收起平板（平板里的输入框有焦点时不收起） |
| F | 平板开着时切换窗口模式与全屏模式（输入框有焦点时不响应） |
| Esc | 平板里的返回；已经在桌面时收起平板 |
| Z | 循环视角（原来是 Tab） |
| 6 | 车外步行时回到站台位（原来 6 和 Tab 都可以） |

暂停菜单增加“平板 · Tab”按钮。叠层时有“全屏/窗口 · F”和“收起 · Tab”两个小按钮：窗口模式挂在窗口右下角正下方（平板外面；放不下时放到窗口右侧），全屏时在左下角。不放进平板里的右下角，免得压住桌面的“岁月”悬浮球和各应用的角落按钮。F10 返回平板仍然保留。

## 行为

- **窗口模式（默认）**：平板整块缩放到屏幕高度的 62%，水平居中，下沿离屏幕底边 6%，带 9 像素深色边框和圆角。四周照常渲染 3D 世界。模式记在 `PlayerPrefs` 的 `Tablet.Overlay.Windowed.v1`。
- **全屏模式**：和原来一样铺满屏幕。两种模式之间切换有缩放过渡。
- **呼出/收起动作**：通用动作，从下方升起 56 逻辑像素、由 94% 放大到 100% 并淡入，240 ms，EaseOutCubic；收起反向。开启“减少动效”时不做动画。
- **世界不暂停**：时间、列车、天气照常走。平板开着时 `InteractPanel.ModalShown` 为真，读这个开关的 3D 脚本（移动、视角、上下车、交互提示等）全部停下；准星模式交还鼠标。
- **鼠标/准星**：准星模式下呼出平板自动切成鼠标模式（光标解锁、指针显示、准星隐藏），窗口和全屏之间切换时保持鼠标；Tab、Esc、“收起”按钮、“驾驶台”任一方式收起后立即切回准星。这是临时借用，不改 `Cab.Interaction.Aim.v1` 里存的选择；平板开着时轻点 Ctrl 不会切换模式。原本就是鼠标模式的玩家不受影响。
- **不走锁屏**：直接回到上次的桌面或应用。
- 平板开着时在平板里点“驾驶台”，等于收起平板回到世界。
- 叠层开着时如果平板被别的路径直接藏起来（根元素 display 设为 None，例如从平板进了 VN），`GameMainUI.Update` 里的 `AbortOverlayIfHidden` 会解除叠层：世界恢复响应、准星回来、样式和排序还原。
- 不能呼出的情况：暂停菜单、对话选择、阅读页、仪表近看、鼠窝睡眠、脱轨演出期间。

## 实现

- `GameMainUI.Overlay.cs`（`GameMainUI` 改为 partial）：`ShowOverlay` / `HideOverlay` / `HideOverlayImmediate` / `ToggleOverlayMode` / `SetOverlayTargetRect`。平板逻辑分辨率不变，只对根元素做缩放和平移，各应用布局不用改。叠层期间平板 PanelSettings 排序抬到 120，盖住 3D 的 `InteractLayer`（58），收起后恢复。
- `SetOverlayTargetRect(Rect?)`：给阶段 1b 的平板实体模型用，传入模型玻璃在屏幕上的矩形（像素，左上原点），窗口就贴到那里。
- `InteractPanel.ExternalModal` / `ExternalShown`：外部（平板）占住屏幕的钩子，并入 `ModalShown`，`PointerOver` 在平板开着时恒为真，所以 3D 点击不会穿透。
- `AtoLineLauncher.Update` 读 Tab；`Close()` 先 `HideOverlayImmediate()`，F10 回平板时平板按原来的全屏样子显示。
- 原来不看 `ModalShown` 的字母键脚本补了 `InteractPanel.ExternalShown` 判断：`SaloonReadingLights`（R）、`CabExteriorLighting`（H/K/G/;/,/.）、`CabDeskLamps`（T/N/Y）、`CabInteriorLighting`（L/I/U/[/]/V/J）、`DestinationBoard`（B）、`CorridorFreeWalkPreview`；鼠标点击补了 `SaloonHoloPanel`、`CabStartupPointer`。

## 阶段 1b：手持平板（2026-12-05，草稿，未在 Unity 里验证）

- **行为**：窗口模式下按 Tab，平板从腰部抬到眼前（约 0.5 s，“减少动效”时 0.15 s），左手从背面托住（手掌贴在平板背面左三分之一，手指横着藏在玻璃后面，只露前臂；手势 `HandGesture.Cradle` 只管手指弯曲，朝向由 `HandActor.HoldAligned` 按平板的轴给），右手食指从右下方以较浅的角度伸向指针（不是直直戳进屏幕，那样会缩成一团），按住左键时按下去；同时低头（步行总共 30°；驾驶座本来就低头约 14°，再多低 15°），收起时反向，镜头回正。界面在平板抬到 60% 时才亮屏淡入（`GameMainUI.OverlayShowDelayMs`）。
- **第一人称**（车内步行/驾驶座用 `CabHands` 的手臂；车外雾峰走廊用主角模型 + `CharacterHands`）：平板界面画到模型玻璃的 RenderTexture 上（`GameMainUI.SetOverlaySurface`），点击是从指针打一条射线到玻璃上换算 UV，所以手指挡在屏幕前是真的挡住。玻璃约占视野高度 46%，中心在视线下方 9°，相机近裁面临时压到 0.05 m。
- **第三人称**（车外走廊）：主角在胸前托着平板、头颈低下，相机不动；界面仍是 1a 的屏幕窗口（玻璃太小没法点），右手指尖按指针在窗口里的相对位置在模型上比划。
- **不拿在手里的情况**：全屏模式、五鼠/团子、车外几个评审视角、上下车和翻越攀爬期间，仍是 1a 的屏幕叠层。窗口切全屏时平板放下、界面回到屏幕；切回窗口再抬起。
- **实现**：`Cab/HeldTablet.cs`（`HeldTablet.Raise()` 由 `AtoLineLauncher` 的 Tab 和暂停菜单调用；早帧 order -500 撤掉上一帧加的低头，`HeldTabletPose` 在 order 250 摆平板、加低头、给手下指令；`CabHands` / `CharacterHands` 改为 order 260 在它之后执行）。`GameMainUI.Overlay.cs` 新增 `SetOverlaySurface`、`OverlayOnSurface`、`OverlayShowDelayMs`；画在玻璃上时外框和两个小按钮不显示。`WufengCorridorTrainBridge.WalkingProtagonist` 暴露当前在走的主角。
- **模型**：`tools/tablet/build_tablet.py`（Blender 5.2）生成 `Assets/Resources/Models/Tablet/HeldTablet.fbx`：玻璃 240×135 mm（16:9），边框 7 mm，机身 254×149×6.2 mm，圆角 12 mm，摄像头岛、电源键、音量键。物体名 `<名字>__<材质键>`（aluminium / bezel_black / glass / lens_black），`HeldTablet` 按键名在运行时配 URP 材质；玻璃位置和朝向从 `Screen__glass` 网格的顶点和 UV 拟合，导出轴向不影响。`Assets/Editor/HeldTabletImport.cs` 让这个目录下的模型保持可读。没有模型时用一块同尺寸的方块代替。
- **还没验证**：编译、手部 IK 是否自然（Cradle 的手型数值是估的）、玻璃上的点击换算、低头角度与平板距离的观感、走廊主角第一人称下手臂与身体的穿插、第三人称头颈弯曲方向。拿着平板走路是 1c。

## 未验证与已知限制

- 2026-12-05 本机批处理验收：`RailwayRenaissance.Editor.TabletOverlayReview.Batch`（带图形、不加 -quit）。走真实入口（空场景 → 平板 → `AtoLineLauncher.Open`），用评审键盘真按 Tab / F / Esc，截图到 `tools/compile/tablet_overlay_review/`。断言全部通过：叠层状态、`ModalShown`、准星/鼠标切换、排序 120 与恢复、按钮位置、Esc 收起时不连带打开暂停菜单、`Cab.Interaction.Aim.v1` 不变。评审用临时展示设置文件，本机开着“减少动效”也会跑动画（批处理约 12 帧/秒，只采到 0→0.84→0.98→1 三帧）。
- 还没验证：真实键盘手感、各应用缩小后的可读性、3D 各脚本是否全部冻结（只验了 `ModalShown` / `AimInput`）、F10 返回后的平板样子、安卓。批处理没有 Game 视图，`Cursor.lockState` 读不到 Locked，只验了指针显隐、以及收起后与呼出前一致。
- 窗口保持屏幕宽高比（16:9 屏幕上就是 16:9）；1b 的平板模型玻璃也做成 16:9。
- 安卓没有键盘，触屏呼出按钮放到阶段 5。
- `CODE_MAP` 里 11/28 的设计稿把“检修专注模式”默认键位定为 Tab（尚未编码），现在 Tab 给了平板，那个功能以后需要换键。
- 2026-12-12 修 PR #24 审查意见两条（未编译、未在 Play 验证）：①第三人称低头：主角 FBX 是 Generic 骨架（`animator.isHuman` 为假），原来直接跳过头颈；现在 Generic 时按骨骼名 `Neck` / `Head` 找（与 `CorridorProtagonist` 一致），每个主角只找一次。②玻璃上的输入法候选窗：画在玻璃上时 UI Toolkit 的屏幕→面板换算不是线性的，玻璃外返回 NaN，音乐输入框的 `PlaceImeWindow` 会把 NaN 传给 `LegacyInputAdapter.SetImeCursor`。现在 `SetOverlaySurface` 多一个可选的 `uvToScreen`（`HeldTablet.UvToScreen`，玻璃 UV → 屏幕），`GameMainUI.TryPanelToScreenOnSurface` 用它把输入框位置换成屏幕坐标；不在玻璃上时仍按原来的两点比例换算，并拒绝 NaN。
- 2026-12-12 修 PR #17 补审的四条（Codex，均 P2；未编译、未在 Play 验证）：
  ① 拖着闸把/换向手柄/手轮时按 Tab：`CabContextInteraction.Update` 在 `DragControl()` 前先看 `InteractPanel.ModalShown`，平板一开就松手，鼠标在平板上移动不再拨动驾驶台。
  ② F10 回平板后 RDA 不能走：收叠层走 `Hide()` 会把当前应用转到后台，`OpenCabApp` 的回调原来只把根元素显示出来。现在用 `ShowAfterWorld()` 同时补发 `OnForeground`。
  ③ 从叠层的“返程”应用重看剧集：`StoryReplayService` 单场景加载 `VN_Test` 把 3D 世界卸掉，`AtoLineLauncher` 因为 `DontDestroyOnLoad` 还在、`Running` 一直为真，驾驶台再也打不开。现在它监听 `sceneUnloaded`，自己的场景被别人卸掉就恢复时间和被静音的相机/监听器后自毁（不调 `onClosed`）。
  ④ 窗口叠层下的边缘手势：`OnSystemPointerDown/Move/Up` 改用 `GesturePoint`（`root.WorldToLocal`）和 `GestureSize`（`root.layout.size`），按平板自己的坐标判断顶边/底边。全屏和画在 3D 玻璃上时 root 没有变换，结果不变。

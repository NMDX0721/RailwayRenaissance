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

## 未验证与已知限制

- 2026-12-05 本机批处理验收：`RailwayRenaissance.Editor.TabletOverlayReview.Batch`（带图形、不加 -quit）。走真实入口（空场景 → 平板 → `AtoLineLauncher.Open`），用评审键盘真按 Tab / F / Esc，截图到 `tools/compile/tablet_overlay_review/`。断言全部通过：叠层状态、`ModalShown`、准星/鼠标切换、排序 120 与恢复、按钮位置、Esc 收起时不连带打开暂停菜单、`Cab.Interaction.Aim.v1` 不变。评审用临时展示设置文件，本机开着“减少动效”也会跑动画（批处理约 12 帧/秒，只采到 0→0.84→0.98→1 三帧）。
- 还没验证：真实键盘手感、各应用缩小后的可读性、3D 各脚本是否全部冻结（只验了 `ModalShown` / `AimInput`）、F10 返回后的平板样子、安卓。批处理没有 Game 视图，`Cursor.lockState` 读不到 Locked，只验了指针显隐、以及收起后与呼出前一致。
- 窗口保持屏幕宽高比（16:9 屏幕上就是 16:9），平板实体模型如果做成 16:10，1b 对位时需要决定留边还是裁切。
- 安卓没有键盘，触屏呼出按钮放到阶段 5。
- `CODE_MAP` 里 11/28 的设计稿把“检修专注模式”默认键位定为 Tab（尚未编码），现在 Tab 给了平板，那个功能以后需要换键。

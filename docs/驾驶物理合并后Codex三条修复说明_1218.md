# PR #39 合并后 Codex 补审的 3 条问题：修复说明（2026-12-18）

给电脑上的 Claude Code 会话用。三条都已在当前 main（合并提交 `ef559cbb`）里逐行核对过，都真实存在，PR 上没有任何回复或修复提交。

## 来源

- PR #39「驾驶物理、世界场景与岁月口周/眼部研究」，2026-12-18 02:51 UTC 合并。
- Codex 对最后一次提交 `148dbfd0` 的审查：review 6403931510，02:50:48 UTC 提交，比合并早 17 秒，3 条行内评论：
  - 4972247636 雨伞滴水（`Assets/Resources/Shaders/CorridorSurfaceWater.compute`）
  - 4972247643 手柄驾驶不通知人工接管（`Assets/Scripts/World/CorridorMobileGamepadInput.cs`）
  - 4972247650 RDA 叠层丢失旧视图（`Assets/Scripts/GameMainUI.Overlay.cs`）
- 交接文档里「最后一次提交未经审查」这句话需要更新：它审过了，审出了这 3 条。
- 三条都是 P2。建议放在一个小 PR 里一起修（按用户定的规矩：体量小可以不等 Codex，但仍要编译通过、用户二次确认后再合并）。

建议优先级：第 2 条（自动驾驶不交出控制，可能继续牵引）> 第 3 条（叠层残留窗口，玩家能直接看到）> 第 1 条（屋檐下伞边积水，视觉问题）。

另加 1 项（12-18 用户确认一起修）：驾驶台面板 `CabConsoleUI` 的牵引、制动、换向等按钮有跟第 2 条一样的接管漏洞，写在第 2 条下面的「2b」。

---

## 第 2 条：手柄 / 触屏驾驶指令没有通知人工接管

### 核对结果：存在

- `CorridorMobileGamepadInput.PollGamepad()` 驾驶分支（约 605–636 行）直接调用 `engineState.ThrottleUp()` / `ThrottleDown()` / `BrakeApplyStep()` / `BrakeReleaseStep()`，`StepReverser()`（696 行起）直接调用 `SetReverser()`，`PerformEnginePrepStep()`（652 行起）直接改 `SetThrottle(0)` / `SetReverser` / `ParkingBrake`。整个文件里没有一次 `CabManualControlIntent.Notify`。
- 触屏推杆 `ApplyThrottleFromPanelY()`（1104 行）、`ApplyBrakeFromPanelY()`（1141 行）和换向胶囊（1166–1190 行）同样直接改，同样没通知。
- `CabAtoResearchDriver.OnStep()`（137 行）的兜底检测只看「油门/制动档位跟上次自动指令比有没有变」，再加发动机、停放制动、换向、独立制动几项。
- 已有的正确做法：`CabDrivingTarget.Activate()`（Assets/Scripts/Cab/CabDrivingTarget.cs:37）和 `CabSimulationDriver` 面板的 `Manual()`（170 行）都是先 `CabManualControlIntent.Notify(state)` 再下指令。

### 影响

自动运行开着时：
- 制动在「常用」及以上时按 RT 加牵引，`SetThrottle` 被联锁拒绝，档位不变；
- 牵引已经是 0 档时按 LT；
- 触屏推杆拖到被联锁拒绝的档位；

这几种情况下档位值没变，兜底检测看不出玩家动过，自动运行继续掌控，下一个控制周期照样可能施加牵引。驾驶模式导演 `CabDrivingModeDirector.OnManual` 也收不到，自动模式不会挂起。

### 改法

文件：`Assets/Scripts/World/CorridorMobileGamepadInput.cs`

1. 加一个小助手（文件已经 `using System;` 和 `using RailwayRenaissance.Cab;`）：
   ```csharp
   void Manual(Action command)
   {
       if (engineState == null) return;
       RailwayRenaissance.Cab.Research.CabManualControlIntent.Notify(engineState);
       command();
   }
   ```
2. 驾驶分支里凡是改牵引、制动、换向、停放制动、启机的调用都包进去：
   - `engineState.ThrottleUp()` → `Manual(engineState.ThrottleUp)`；`ThrottleDown`、`BrakeApplyStep`、`BrakeReleaseStep` 同理。
   - `StepReverser()`、`CycleReverser()` 里的 `SetReverser(...)` 包进 `Manual(() => ...)`。
   - `PerformEnginePrepStep()` 整个方法体包进 `Manual`（它会改换向、牵引、停放制动）。
3. 触屏：`ApplyThrottleFromPanelY()` 和 `ApplyBrakeFromPanelY()` 里把 `SetThrottle(notch)` / `SetBrakeNotch(...)` 包进 `Manual`；建议在推杆按下（`OnThrottleDown` / `OnBrakeDown`）时就先 `Notify` 一次，这样即使目标档位等于当前档位、指令被拒，按下推杆本身也算接管。换向胶囊里调用 `SetReverser` / `CycleReverser` 的地方同样处理。
4. 不要包：鸣笛 `TriggerHorn`、车门 `ToggleAllSideDoors`、头灯 `ToggleHeadlight`，这些不算抢驾驶权，跟 `CabDrivingTarget` 的口径一致。
5. 驾驶台面板按钮一起修（用户 12-18 确认纳入本次修复，Codex 没提这处，是核对时顺带发现的）：`Assets/Scripts/Cab/CabConsoleUI.cs` 里的按钮回调全部直接调 `engineState`，整个文件没有一次 `Notify`，漏洞跟手柄完全一样。见下面「2b」。

注意：`Notify` 触发的是 `Relinquish()`，它只把自动运行设为不活跃，不会把牵引归零，所以先 Notify 再执行指令的顺序跟 `CabDrivingTarget` 一样，不会出现「接管时先被清零再 +1」的问题。

### 验证

- Unity Play（雾峰走廊或 CabAtoResearchReview 场景），连手柄：
  1. 启机、充风、前进换向、缓解停放制动，接通自动运行（状态显示「自动运行已接管」）。
  2. 等自动运行把制动放到「常用」或以上，按 RT。期望：状态立刻变成「人工接管，自动命令停止」，之后速度不再被自动牵引拉高。
  3. 重新接通自动运行，等它牵引回到 0 档时按 LT。期望同上。
  4. 自动驾驶模式（驾驶模式设为自动）下做同样操作，应看到「你接手了。需要时在「驾驶模式」里交还给我们」。
  5. 安卓/触屏：自动运行中按住牵引推杆但不改变档位，同样应交出控制。
- 鸣笛、开关门、头灯在自动运行中按下，自动运行应保持不变。
- 可选批处理：在 `Assets/Editor/NF5KAtoResearchReview.cs` 加一段，用 Input System 测试设备（`InputSystem.AddDevice<Gamepad>()` 后按 RT）或把驾驶指令抽成 `internal` 方法直接调用，断言 `CabAtoResearchDriver.Active == false`。

### 2b. 驾驶台面板（CabConsoleUI）按钮：同样补上接管通知

#### 核对结果：存在

文件 `Assets/Scripts/Cab/CabConsoleUI.cs`（命名空间 `RailwayRenaissance.Cab`，当前 main 行号）：

| 行 | 控件 | 现在的调用 |
|---|---|---|
| 438–440 | 换向按钮「前进 F / 中立 N / 后退 R」 | `engineState.SetReverser(...)` |
| 493–494 | 「提手柄 +」「降手柄 -」 | `engineState.ThrottleUp()` / `ThrottleDown()` |
| 575–577 | 「缓解」「制动」「紧急排风」 | `BrakeReleaseStep()` / `BrakeApplyStep()` / `SetBrakeNotch(Emergency)` |
| 578–582 | 「小闸」 | `SetIndependentBrake(next)` |
| 约 609–613 | 琴键「启机点火」 | `StartEngine()` / `StopEngine()` |
| 约 663–667 | 「● 急停拍钮」 | `SetBrakeNotch(Emergency)` + `SetThrottle(0)` |
| 1030–1033 | HUD「牵引 +」「牵引 -」「减速制动」「缓解」 | `ThrottleUp()` / `ThrottleDown()` / `BrakeApplyStep()` / `BrakeReleaseStep()` |

影响同第 2 条：自动运行中按「提手柄 +」被联锁拒绝、在 0 档按「降手柄 -」、在缓解位按「缓解」时，档位不变，自动运行察觉不到，继续掌控。

#### 改法

1. 在 `CabConsoleUI` 类里加助手：
   ```csharp
   void Manual(System.Action command)
   {
       if (engineState == null) return;
       Research.CabManualControlIntent.Notify(engineState);
       command();
   }
   ```
   （`CabManualControlIntent` 在 `RailwayRenaissance.Cab.Research`，本文件已在 `RailwayRenaissance.Cab` 里，写 `Research.` 前缀即可，跟 `CabDrivingTarget.cs:37` 写法一致。）
2. 上表每个回调都包进去，例如：
   - `new Button(() => engineState.ThrottleUp())` → `new Button(() => Manual(engineState.ThrottleUp))`
   - `new Button(() => engineState.SetReverser(ReverserPosition.Forward))` → `new Button(() => Manual(() => engineState.SetReverser(ReverserPosition.Forward)))`
   - 「小闸」「启机点火」「急停拍钮」把整个 lambda 体放进 `Manual(() => { ... })`。
3. 不包：「前照大灯」「撒砂」「汽笛鸣响」「鸣笛抖动」「切换车灯」「切换雨刷」这些不涉及驾驶权的按钮。
4. 调试用的 `SetDebugSpeed()`（约 1183 行，会直接 `OverrideSpeed`）属于开发面板，不是玩家输入，不改；如果想保险，也可以在开头加一次 `Notify`，避免调试时自动运行跟强设速度打架。
5. 改完全局搜一遍还有没有别的玩家输入直接改 `CabEngineState` 而不通知：
   `grep -rn "\.ThrottleUp()\|\.ThrottleDown()\|\.BrakeApplyStep()\|\.BrakeReleaseStep()\|\.SetThrottle(\|\.SetBrakeNotch(\|\.SetReverser(\|\.SetIndependentBrake(" Assets/Scripts`
   排除自动运行自身（`CabAtoResearchDriver`、各 ATO 控制器）、联锁内部和存档恢复，其余玩家入口都应经过 `Notify`。搜到新的入口先列给用户看，再决定是否纳入。

#### 验证

- Unity Play，打开驾驶台面板（`CabConsoleUI`，含 HUD 简版按钮）：
  1. 接通自动运行，等它把制动放到「常用」或以上，点「提手柄 +」（面板和 HUD 各测一次）。期望：状态立刻变成「人工接管，自动命令停止」，速度不再被自动牵引拉高。
  2. 重新接通，等牵引回到 0 档点「降手柄 -」；再接通，制动在缓解位时点「缓解」。期望同上。
  3. 换向按钮、小闸、紧急排风、急停拍钮、启机点火各点一次，都应交出控制。
  4. 驾驶模式为自动时，同样操作应看到「你接手了。需要时在「驾驶模式」里交还给我们」。
  5. 自动运行中点大灯、撒砂、汽笛、雨刷，自动运行保持不变。
- 批处理（可与第 2 条合并）：在 `NF5KAtoResearchReview` 里接通自动运行后，直接调用面板按钮的 `clicked` 回调（或用 `Button` 的 `SendEvent(ClickEvent)`），断言 `CabAtoResearchDriver.Active == false`。

---

## 第 3 条：站房交互打开 RDA 时丢掉旧视图

### 核对结果：存在

`Assets/Scripts/GameMainUI.Overlay.cs:159` `ShowOverlayRda()`：

```csharp
var existing = Instance.FindTabletTask("RDA");
if (existing != null) existing.Root = null;
Instance.LaunchApp("RDA");
```

- 收起平板（`EndOverlay` → `Hide()`）不会清 `activeTabletTask`，所以 RDA 在前台时收起，它仍是活动任务，视图仍挂在根节点下。
- 把 `Root` 直接置空后，`ActivateTabletTask()`（GameMainUI.cs:3156）里 `activeTabletTask.Root` 已是 null，跳过了隐藏旧视图；接着 `CreateTabletTaskLayer()` 因为 `appLayer` 不是空层，又新建一层插进去。
- 结果：旧 RDA 层没被隐藏、没调用 `OnViewReclaimed`、也没从层级里移除。回桌面时只隐藏新层，旧窗口露在桌面上；每在站房多交互一次就多一个孤儿层。RDA 不在前台时，旧层虽然是隐藏的，也会一直留在层级里累积。
- 另一个顺带问题：如果 RDA 任务最早是在叠层外创建的，它的 `Lifecycle` 是 `ExploreTabletTaskLifecycle`，置空 Root 后重建出的是叠层 RDA 内容，生命周期对不上。

### 改法

文件：`Assets/Scripts/GameMainUI.Overlay.cs`，`ShowOverlayRda()`。

推荐：用现成的 `CloseTabletTask("RDA")` 代替 `existing.Root = null`，再 `LaunchApp("RDA")`：

```csharp
if (Instance != null)
{
    if (Instance.FindTabletTask("RDA") != null) Instance.CloseTabletTask("RDA");
    Instance.LaunchApp("RDA");
}
```

`CloseTabletTask()`（GameMainUI.cs:3383）已经做了完整清理：活动任务先回桌面、调用 `OnClosed`、清空并从层级移除 Root、清页面栈和快照、从任务列表删除。重新 `LaunchApp` 会按当前 `overlayActive` 选对生命周期并建新视图，`TabletRDAAppUI.OpenPage(l1, l2, restricted)` 预设的页面照常生效。

需要留意两点并在 Play 里确认：
- `CloseTabletTask` 里会走 `ReturnToTabletHome()`；它在 `tipsOpenedFromVN` 为真时会 `Hide()`。从站房进来这条路一般不会带着 VN 小卡来源，但改完要确认平板没有被意外收起。
- `ReturnToTabletHome()` 会给旧层播离开动画，随后旧层马上被移除，应该看不到闪烁；如果有，改用下面的备选。

备选（不想关闭任务、想保留任务列表位置时）：在 `GameMainUI.cs` 加一个私有方法，逻辑照搬 `ReclaimInactiveTabletTasks()` 单个任务那段，但允许处理活动任务：若是活动任务先置 `activeTabletTask = null; appLayer = null;`，然后 `OnViewReclaimed`、`Pages.Clear()`、`Root.Clear()`、`Root.RemoveFromHierarchy()`、`Root = null`，并清掉 `Snapshot` / `SuspendedPageBuilders`（站房入口要求打开指定页，不应恢复旧页面）。`ShowOverlayRda` 调这个方法代替 `existing.Root = null`。

### 验证

- Unity Play（雾峰走廊）：
  1. 按 Tab 呼出平板，打开 RDA，停在 RDA 里按 Tab 收起。
  2. 走到站房办公桌（或策略板、公告板、车库）交互，平板应直接显示对应 RDA 页面。
  3. 点回桌面：桌面上不能残留任何 RDA 窗口。
  4. 收起后再交互 3 次，每次回桌面都应干净。用 UI Toolkit Debugger 看根节点，名为 `tablet-app-layer` 的 RDA 层始终只有一个。
  5. 再测一次「RDA 不在前台」的情况：先开 RDA、切到别的应用、收起，再站房交互，同样只能有一个 RDA 层。
- 可选批处理：在 `Assets/Editor/TabletInteractionReview.cs` 加用例：`LaunchApp("RDA")` → 收起叠层 → 连续两次 `ShowOverlayRda(1, 0)` → `ReturnToTabletHome()`，断言根节点下 display 为 Flex 的 `tablet-app-layer` 数量为 0，且总的 RDA 层不超过 1 个。

---

## 第 1 条：屋檐下撑伞，伞边仍往地上滴水

### 核对结果：存在

- GPU：`Assets/Resources/Shaders/CorridorSurfaceWater.compute` `CS_AddRainAndImpulse`（约 63–76 行）：
  ```hlsl
  float openFactor = saturate(1.0 - max(shelter, umbrellaBlock));
  d += (_RainRate * (openFactor + umbrellaDrip) + _MeltRate * (1.0 - shelter)) * _DeltaTime;
  ```
  `openFactor` 已经乘上了遮蔽，`umbrellaDrip`（1.65）却完全不看遮蔽。
- CPU：`Assets/Scripts/World/CorridorSurfaceWaterSim.cs` `StepCpu()`（约 798–810 行）一模一样：`rainRate * (open + uDrip)`。
- `CorridorUmbrella.CanHoldUmbrella()`（CorridorUmbrella.cs:76）不检查头顶有没有屋顶，`GetWorldDisc()`（85 行）也不排除，所以在站台雨棚或房檐下撑着伞，伞边一圈会持续积水。

### 改法

两个后端必须一起改，保持一致。

1. 逐格遮蔽（必做，最小改动）：
   - compute：`d += (_RainRate * (openFactor + umbrellaDrip * (1.0 - shelter)) + _MeltRate * (1.0 - shelter)) * _DeltaTime;`
   - CPU：`float d = cpuDepthA[i] + (rainRate * (open + uDrip * (1f - shelter)) + meltRate * (1f - shelter)) * dt;`
   理由：滴水格本身在屋顶下（shelter = 1），说明伞缘也在屋顶下，雨落不到伞上。
2. 整把伞的遮蔽（建议一起做，覆盖伞心在檐下、伞缘伸出檐外的情况）：
   - `CorridorUmbrella.UpdateExposureAndVitals()` 已经做了从主角位置向上 14 m 的射线，算出 `underRoof`，并写进 `CorridorWeatherState.CharacterUnderCover`。
   - 在 `CorridorSurfaceWaterSim.StepPhysics()` 里算 `float umbrellaDripScale = CorridorWeatherState.CharacterUnderCover ? 0f : 1f;`，CPU 路径把 `uDrip` 乘上它，GPU 路径加一个 `compute.SetFloat("_UmbrellaDripScale", umbrellaDripScale);`，compute 里声明 `float _UmbrellaDripScale;` 并乘到 `umbrellaDrip` 上。
   - 如果想更准，可以在 `CorridorUmbrella` 里从伞顶（`CanopyWorldY`）往上射线，单独给出「雨能落到伞面」的布尔值，代替 `CharacterUnderCover`；注意射线要排除伞自己（伞是运行时网格，目前没碰撞体，一般没问题）。
3. 改完更新 `docs/for-ai/WUFENG_3D_CORRIDOR.md` 里伞的说明一句：滴水只在雨能落到伞面时产生。

### 验证

- Unity Play（雾峰走廊，PC 走 GPU 路径；再在编辑器里强制 CPU 路径或安卓真机测一次）：
  1. F9 切到下雨，站到站台雨棚或房檐下，撑伞站 60 秒以上。期望：伞边一圈不再出现水洼。
  2. 走出雨棚到露天，伞边应照常出现滴水环、伞下是干地。
  3. 站在檐口边、伞一半伸出去：改了第 2 步后应不滴水；只改第 1 步时，伸出去那半圈会有少量滴水，可以接受但要知道。
- 批处理：在 `Assets/Editor/World/WufengWeatherWaterReview.cs` 的伞检查（约 219–236 行附近）后加一段：关蒸发下渗（`DisableEvapAndInfiltrationForTest = true`），把伞所在区域设为遮蔽（或把伞放到场景里已知雨棚下），撑伞推进若干步，用 `RequestReadbackNow()` 等回读后断言伞缘一圈的水深增量 ≈ 0；再移到露天断言增量 > 0。跑 `WufengWeatherWaterReview.Batch` 和 `WufengWorldReview.Batch`，确认晴天基线零回归。

---

## 收尾

- 三条改完后，在 PR #39 对应三条评论下各回一句改了什么（跟之前 Claude Code 的回复格式一致），并更新交接文档里「最后一次提交未经审查」那句。
- 新开修复 PR，不要直接推 main；等编译检查通过、用户二次确认再合并。

# 通用手部动作（人类角色共用）

老鼠不使用本系统，爪子见下面「老鼠爪子」。

## 组成（`Assets/Scripts/Characters/Hands/`）

| 文件 | 作用 |
|---|---|
| `HandGestureLibrary.cs` | 手势表：指形、手掌朝向、接触部位、时长、行程。`Resources/World/SharedHandGestures.asset` 存在时覆盖内置表 |
| `HandRig.cs` | 适配任意人形模型：优先用 Humanoid Avatar，否则按骨骼名（`LeftArm / LeftForeArm / LeftHand / LeftHandIndex1` …） |
| `HandActor.cs` | 播放手势：`Play`（单次动作）、`Hold`（操作中每帧调用） |
| `CharacterHands.cs` | 第三人称角色用：挂到模型上，调用 `Play` / `Hold` |

第一人称在 `Assets/Scripts/Cab/CabHands.cs`；悬浮操作提示到手势的映射在 `Assets/Scripts/Cab/HoloActionHands.cs`。

手势：`Press`（点按）、`Flick`（拨开关）、`Pinch`（钥匙/小旋钮）、`Knob`、`Grip`（手柄/手轮）、`Squeeze`（扣、扳机）、`Palm`（推门/推椅背）、`Hook`（拉边缘）、`Hold`（拿杯子/纸）、`Rub`（搓手）。

## 新增交互时

- 用 `HoloAction` 的操作自动带手势（按提示形状和动词判断）。判断不对时设 `action.gesture`；提示点与实物有偏移时设 `action.touch`。
- 其他输入路径：`CabHands.Do(手势, 世界坐标, 位移)`、持续操作 `CabHands.Hold(...)`、键盘开关 `CabHands.Flick()`。

## 新增人类角色

- `CrewRoster` 里给角色填 `body`（Resources 下的模型 prefab），第一人称手臂随之更换。
- 第一人称裁手臂要求网格开启 Read/Write。`Suiyue_Base.fbx` 目前未开启；骨骼适配已验证可用。

## 验收状态

2026-12-03：批处理截图核对了各手势和两个模型的骨骼绑定。各交互在游戏内的手感、`CharacterHands` 的实际播放未测。

## 老鼠爪子（第一人称）

团子没有手指骨，爪子是固定形状的静态网格，动作只改位置和朝向。

| 文件 | 作用 |
|---|---|
| `Assets/Scripts/Characters/Hands/PawSet.cs` | 一套爪子资源：左右爪、前臂网格、材质、尺寸 |
| `Assets/Editor/Characters/TuanziPawsBuild.cs` | 从 `Tuanzi.prefab` 抽出爪子，生成 `Resources/World/TuanziPaws.asset`（不改模型导入设置） |
| `Assets/Scripts/Cab/MousePaws.cs` | 静止、跑动、跳跃、睡觉姿态；`Work`（按 `MouseGesture`）、`Tap`、`Nibble`、`Carry` |

接入点：`MouseToyInput.cs`（抓、拖、点、滚轮）、`MouseLife.cs`（啃、叼）。换老鼠时另做一套 `PawSet`，在 `CrewRoster` 的 `paws` 里指定。

状态：2026-12-03 写完，爪子的外观、大小、位置和各动作尚未截图或试玩核对（探针 `BoardingProbe` 的 `GANG_SCAN=1` 会拍 `paws_*.png`）。

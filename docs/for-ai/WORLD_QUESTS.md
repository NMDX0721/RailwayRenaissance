# 世界任务系统（WorldQuests）与样章《第一班车》

2026-12-05 起。方案文档：[3D 场景玩法与任务系统方案](https://claude.ai/artifact/RQFA4pJ6MaD5DuySw22oLJ)（阶段 1）。

## 结构

| 文件 | 职责 |
| --- | --- |
| `Assets/Scripts/Quests/WorldQuests.cs` | 任务核心（静态，不依赖场景）：读内容、判定条件、结算目标、错过、结局、奖励、重开 |
| `Assets/Scripts/Quests/WorldQuestData.cs` | JSON 数据结构 |
| `Assets/Resources/Quests/world_quests.json` | 任务内容。改内容只改这里 |
| `Assets/Scripts/World/WorldQuestRunner.cs` | 雾峰走廊里的场景侧：生成任务点、指差呼称、挥旗时机、发车与停准检测、选择卡、HUD 追踪、台词纸条、完成后流程图 |
| `Assets/Scripts/World/CorridorStationInteraction.cs` | 锚点被按 E 时上报任务；新增电话、信号机手柄、道口栏杆、任务点四种锚点 |
| `Assets/Editor/WorldQuestReview.cs` | 不开场景的逻辑评审，菜单 Railway Renaissance/Quests/Review World Quests，批处理 `WorldQuestReview.Batch`，通过时日志 `WORLD_QUESTS_OK` |

`CorridorStationInteraction.Awake` 自动挂上 `WorldQuestRunner`；玩家第一次下车步行时启动本场景（`scene = "wufeng"`）的任务。

## 进度存在哪

全部写进 `InteractRecord`（随编号存档槽保存，VN 可读）：

- `wq.<任务>.start` / `.done` / `.end.<结局>`
- `wq.<任务>.<目标>`（完成）、`.<目标>.good`（在容差内）、`.<目标>.missed`（错过）
- 选项按内容里写的完整 id 记录，例如 `wq.first_train.pick.flag`
- 每日任务（`"repeat": "daily"`）在 `wq.` 后加 `d<天数>.`，只保留今天和昨天

条件里 `@x` 表示本任务的 `wq.<任务>.x`。

## 目标类型与上报

| kind | 谁上报 | key |
| --- | --- | --- |
| Talk | 电话锚点 | 锚点 id |
| Interact | 任意锚点被按 E | 锚点 id（站房原有锚点 id 见 `WufengStationBuilder`：dispatch_desk、order_board、ticket_counter…） |
| Signal | 信号机手柄 | `<锚点>.clear` / `<锚点>.stop` |
| Gate | 道口栏杆 | `<锚点>.closed` / `<锚点>.open` |
| Point | 准星对准信号机按 E | `<信号机锚点>.<要求的显示>` |
| Timing | 在任务点按 E 开始扫针，再按一次 | 任务点 id；值 = 偏离中心的比例 |
| Depart | 列车离开站台范围且在动 | 站 id（wufeng / chashan） |
| Stop | 列车在站台范围内停稳 1.5 秒 | 站 id；值 = 距停车标米数 |
| Choose | 选择卡 | choices 里的 id |
| Reach | 步行进入线路区段（离轨道 15 m 内） | `"起-止"` 里程米数，如 `"3460-3540"` |

目标字段：`after`（先完成哪些）、`when`（分支条件）、`before`（若那个目标先完成，本目标记为错过）、`tolerance`（容差，达到写 `.good`）、`say` / `goodSay` / `missSay`（完成时纸条台词）。走不到的分支和依赖已错过目标的目标不阻塞结束。

任务点 `spots` 的 `place`：`anchor:<id>`（缺锚点时退回 s/lateral/height 的轨旁位置）、`ifmissing:<id>`（场景没有该锚点时才生成替身）、`signal:wufeng|chashan`、`gate:wufeng`、`track`。

多个任务写同一个 spot id（如 `signal_wufeng`、`gate_wufeng`）时共用一个任务点，任一任务需要就显示，上报对所有在做的任务都算。

## 每日任务与日程

`"repeat": "daily"` 的任务不自己开始，由 `WorldQuests.PlanToday(场景)` 每天发一次（`WorldQuestRunner` 发现天数变化时调用，记 `wq.d<天>.planned`，重进场景不重抽）：

- 每天件数在 `director.minPerDay`–`maxPerDay`（默认 2–4）之间按天抽，不固定；有主线任务在做时少 1 件（不少于 1）；`source = "routine"` 的最多 `director.routineMax` 件（默认 1）。
- 保底：第一轮按限制抽完若不到 `minPerDay`，第二轮放开日常/玩法限制补齐（樱花、信号日检这类无条件任务就是保底池）。
- 每种 `mechanic` 一天只出一件；昨天出过的玩法排到最后（不连续两天同一种）。
- `weight` 是抽中几率；随机种子按天数固定。
- `conditions`：`minDay`、`trainConditionBelow`、`trustBelow`、`decayGradeAtLeast`、`politicalTierAtLeast`、`sandAtLeast`，满足才进池（经营状态先变，任务来回应）。
- `order`（freight / urgent / story）：开始时绑定一张当前公告板上没被占用的同类订单，标题里 `{order}` 换成订单名；任务完成时若订单仍在板上就调 `OrderManager.CompleteOrder` 结算（订单奖励由订单系统发，任务本身不再加钱）。没有可接订单时不会抽到。

现有 5 个每日任务：巡线冲沟（patrol，Reach+清沟）、量急弯轨距（measure，车况 < 80 才出，Timing）、送货（delivery，绑货运订单：装货→发车→茶山停车→卸货）、信号机日检（ritual/routine，开放→呼称→关闭→呼称）、樱花下歇口气（rest/routine）。每日任务结束不弹流程图。

## 一天的时间（用户 12/5 定）

- 一天 24–30 分钟：玩家第一次下车步行时 `WorldQuestRunner`（`WorldQuestRunner.Clock.cs`）打开天空自动走时，一天 `director.dayMinutes`（默认 27）分钟。
- 加速：站台候车长椅（`director.waitSpots`：wait_wufeng、wait_chashan）按 E，可选「等一小时」或「等到下一个时段」（早班 6:30 / 上午 9:30 / 午后 12:30 / 傍晚 17:00 / 入夜 20:00），天空每秒快进 3 小时。最晚等到 `waitUntil`（21:30），之后回值班室沙发结算当天（沙发原有结算推进 GameData 的天数）。
- 失败不留永久后果：每日任务没做完当天过期，只是拿不到奖励；一次性任务的「错过」只影响结局和台词，奖励照发，可在流程图「重新开始本章」重玩。今后加惩罚也只用可恢复的数值（当天收入、临时口碑），不动永久状态。

## 样章《第一班车》

接电话 → 调度台确认班次 / 拎茶篓 → 扳信号机手柄 → 指差呼称 → 放道口栏杆（须在发车前）→ 选择「亲手挥旗 / 交给岁月」→ 挥旗时机或请岁月广播 → 发车 → 茶山停准（±5 m 为好）→ 交茶篓。结局：一切照章 / 惊险的道口 / 匆匆发车 / 到了就好。奖励资金 120、口碑 2。台词为占位，待剧本侧替换。

## 待本机验证

云端没有 Unity，以下只能在本机 Play 确认：编译；任务点位置（电话、茶篓按站房锚点偏移，可能要调 `ox/oy/oz`）；步行时 `AtoHud` 是否显示星标（它只在 Walking 视角画星标）；`CabRailMotion.Station` 与停车标的对应是否就是车头位置；扫针手感；冲沟（s≈3500）、急弯（s≈2100）、货堆（s≈-30）任务点是否落在可走到的地面上。

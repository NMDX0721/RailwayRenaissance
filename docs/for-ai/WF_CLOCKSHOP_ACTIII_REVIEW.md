# 第一章第三幕｜镇上钟表铺 · 独立 3D 排演

来源：#34 的 `chapter1_06_close.json`（`d0c225d9`，行 426–760，EP06）。第三幕是第一章中的一幕，不是第三章。茶嫂开收茶车载林彪悍、老陈下山到镇上，饭后再返回雾峰站。**门外是镇街取景面，不是雾峰村的某栋房子。** 与既有村路共享的是叙事顺序，不是未经确认的物理坐标。

## 进入与退出

- 在 Unity 中妥善保存当前工作，File → New Scene → **Empty**，保留一个干净、未保存的空场景。菜单：**Railway → World → Wufeng Chapter Drafts → Clock Shop - Act III**。该命令在当前空场景创建一个可撤销的根对象，不加载、关闭或保存其他场景。
- Game 视图进入 Play：WASD 行走，方向键或按住鼠标右键转头；H 隐藏提示。前方柜台背后的旧相框藏在大钟下面。开局靠近按 E 不会放大。
- 沿柜台右侧穿过后门，靠近后院方桌按 **G**，仅在本次排演中跳至饭后、已明确两人关系的状态。此时回到柜台前，正对相框、站在距相框 1.9 m 内且视线没有被挡住，按 **E** 查看合影。E 或 Esc 放下。回后院再按 G 可重置，退出 Play 不保存进度。
- 结束排演后关闭这个未保存的临时场景并放弃更改。Ctrl+Z 只撤销根对象，不能还原空场景的暮色环境光。不要把它加入 Build Settings。材质与对象在内存中生成；没有永久场景写入或随正式游戏启动的钩子。

## 交接与验收

- 构建：`RailwayRenaissance.World.EditorTools.WFClockShopChapter3Review.Build()` 返回 `WF_ClockShop_ActIII_Rehearsal`，根组件 `RailwayRenaissance.World.WFClockShopChapter3Walk` 持有 `Body / View / Frame / Supper / Photograph`。两个文件都由 `UNITY_EDITOR` 条件剔除，组件不进入玩家版本。
- 桌边、柜台、门框和凳子有真实碰撞。构建时 `CheckWalk` 检查入店→柜台→右侧过道→后院的胶囊体净空，以及柜台前看到照片的视线，通过打印 `WF_CLOCKSHOP_ROUTE_OK`。照片存在时，`CheckPhotoGate` 验证揭示前拒绝、揭示后靠近查看、关闭、背对及远距离拒绝，结束还原机位与状态，通过打印 `WF_CLOCKSHOP_PHOTO_OK`。这两项检查不等于键鼠实玩。
- 合影：优先读取 `Assets/Textures/World/Props/wf_clockshop_photo_2051.png`；此分支无正式文件时，仅读取 `Assets/Editor/World/WFClockShop2051Preview.png`。后者与 #34 的原图 Git blob `be8e2a0b3db7187db5d933e4f0bc7502a2573785` 相同，未滤色、未重绘。正式路径合入后，核实引用再移除 Editor 备用图及其独立 meta。两者都缺失时保留空相框并报告缺失，不拿其他人物代替。
- 室内验证：进门半封木板、背墙及侧墙的走钟、玻璃柜台、旧收音机、绿灯下的齿轮与计步表，后院三凳、三副碗筷、笋子炖腊肉、青菜和新茶。人物与剧情对白未编入此排演。
- 门口 `TownTeaVanDoor · no corridor coordinates` 是茶车到达标记。正式整合需要剧情层确认镇上位置与接驳、饭后揭示事件和返回站点。届时应改用正式交互与剧情标记，不可把 G 键、排演摄像机、临时灯光、调试 UI 或假传送点接入存档。原有雾峰村路径仍走 `Railway → World → Village route`，本工具不修改其地理或任务状态。

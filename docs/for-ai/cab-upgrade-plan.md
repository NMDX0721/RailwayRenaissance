# 驾驶室升级清单（对照 0 系新干线驾驶台）

参考：用户给的 18 条链接（0 系见 12–18 号，本地下载在 `scratch/shinkansen_cab_ref/`）；旧对照结论见 `docs/cab-polish-plan.md`。
定位：本车是 NF-5K 柴油改装头车（青/奶白/红），年代感取 0 系的分层台面和细节密度，不照搬新干线形体。

## 现有部件（场景 AtoLineClosedLoopGraded）
- 主台：`MainConsoleStudy`（DF4 改装，Blender 来源 tools/cab_reference/*，棕色酚醛台面 + 黑/橄榄色仪表排）；双闸、司控器手轮、换向柄、钢琴键开关组、启动盒、速度表、双针风压表、竖条表 x5、紧急按钮（CabPolish）、无线电（仅外形）。
- 前窗两块 + 雨刮、左右侧窗、两侧门、客室过道门、双座椅位、脚踏、警惕踏板占位、顶灯两盏 + 工作灯 + 仪表罩灯 + 门区脚灯 + 应急灯（CabInteriorLighting 回路）。
- 生成：`CabInteriorBlockoutSetup`、`NF5K*`、`Cab*AssetSetup`、`CabPolish`；场景由 Ato* 编辑器原地修改，**不要直接改 .unity**。

## 缺项与不对之处（按观感影响排序）
1. **座椅是三块方盒**（基座/坐垫/靠背）——P0，已做。
2. **遮阳板是一块黑色平板占位**（Driver_Sun_Visor_Reserved），驾驶视角正上方最扎眼——P0，已做。
3. **台面是平板 + 平黑仪表墙，没有分层/斜面/仪表罩**；0 系是斜面台面、凸起仪表组、透明罩——P1 未做（需重做 MainConsole，影响面大）。
4. **缺 0 系标志性的中央电话听筒+螺旋线**——P0，已做（放在台面右侧空位，非中央，因中央被仪表占满）。
5. 灯光：驾驶室灯色温不统一（5000K/2800K 混用）、台面夜间靠两盏小罩灯、其余死黑——P0，已做（统一 3800K + 遮阳板下灯带）。
6. 台面材质：棕酚醛在暖灯下发橙粉，0 系为绿台面——P1，建议改墨绿并加磨损。
7. 顶棚：`Ceiling_Fan_Reserved` 黑圆盘占位仍在；顶灯只有两个小灯——P1。
8. 缺：仪表标签牌/警告贴纸、成排小拨动开关、仪表透明罩、手柄/刹把手套磨损细节、门窗帘、警惕踏板实体——P2。
9. 主控制器/制动手柄：功能区分已有，造型偏工业柴油（非 0 系双黑手柄），属世界观取舍，不改。

## 本轮已完成
- `tools/cab/build_cab_upgrade.py`（Blender）→ `Assets/Models/Cab/Upgrade/CabSeat.fbx`（旋转座椅：五星脚/气杆/坐垫/靠背/头枕/扶手/背壳）、`CabFittings.fbx`（电话座+听筒+螺旋线、遮阳板）。
- `Assets/Editor/CabUpgrade.cs`：`Apply`（幂等，换座椅、换遮阳板、挂电话 + 指针标签「调度电话」、驾驶室回路灯统一 `CabLightPalette.Kelvin`=3800K、新增 `Cab_Visor_Strip_Light` 走 Instrument 回路即仪表调光）、`ShotsBefore/ShotsAfter`、`Probe`。`CabInteriorLighting` 新增 `AddFixtures/PruneDestroyedFixtures`，`CabInteriorReflections` 新增 `InvalidateLampCache`。
- 对比图：`tools/ato_track/review/cab/compare_*.png`（左改前右改后；`tools/cab/make_compare.py` 生成）。

## 后续
电话听筒反光偏白（可降 CabPhone_Handset albedo）；遮阳板灯带 StripIntensity=1.4 为初值，夜间台面亮度提升有限，可再调；做 P1 台面分层。

# 行车惯性、超速报警、脱轨与破损

## 组成（`Assets/Scripts/Cab/`）

| 文件 | 作用 |
|---|---|
| `CabInertia.cs` | 只在渲染时挪动眼睛：制动前冲、牵引后仰、停稳一顿、随速度摇晃、每 25 m 轨缝颠一下并响一声、高速视野略放宽 |
| `CabOverspeed.cs` | 超速分级、蜂鸣器、轮缘尖叫、告警灯、屏幕红框和横幅、脱轨风险累积。只报警，不动任何操纵件 |
| `CabRailDynamics.cs` | 空转、抱死滑行、重制动闸瓦火花、车钩游隙与撞击声、冲出线路尽头 |
| `CabDerailment.cs` | 脱轨过场：停模拟、交给刚体物理、四个机位慢镜头、火花/尘土/烟/火光与声音，按 R 复原 |
| `CabWreckPhysics.cs` | 独立物理场景里的刚体车厢、车钩关节、地面 |
| `CabWreckDamage.cs` | 车身凹陷、碎窗、部件脱落、道砟和枕木碎块；可复原 |
| `CabMotionFx.cs` | 实时后处理：随速度的动态模糊、撞击时色散和暗角 |

`CabSimulation.cs`：闸瓦摩擦随速度下降（50 km/h 以下不变，108 km/h 时少 20%）；新增只供表现用的 `SlipExcess`、`WheelsSliding`。

## 分级与判定（`CabOverspeed.Judge`）

| 级别 | 条件 | 表现 |
|---|---|---|
| 前方限速 | 下一限速更低且按 0.5 m/s² 来不及 | 轻提示音、黄色横幅 |
| 超速 | 超 2 km/h 以上 | 双音提示每 3 秒、琥珀灯 |
| 报警 | 超 7 km/h 以上 | 间歇蜂鸣、红灯闪、红框 |
| 危险 | 超 15 km/h，或 1.3 倍且超 7 | 急促警笛、轮缘尖叫、剧烈摇晃 |
| 脱轨风险 | 1.45 倍且超 18 km/h；弯道横向加速度超 1.6 m/s² | 风险条累积，满了即脱轨 |
| 倾覆 | 达到风险且 1.7 倍，或横向加速度 2.6 m/s² | 倾覆过场 |

数值是游戏设定，不是实车脱轨准则。

限速来源依次为：自动驾驶任务；走廊场景用 `RailwayCorridorAlignment` 的分段限速（按车头里程和行进方向给下一限速）；测试线用标准 900 m 任务。

脱轨过场在暂停菜单打开时一起停住（不步进、不切镜头、不收按键）。按 R 按出事前的行进方向反向退 260 m，且不退出线路范围（`CabDerailment.RewindTo`）。

## 脱轨物理

- 每节车 40 t：一个车体盒加两个转向架盒；相邻车用有限位、可拉断的关节相连。以 1/240 s 手动步进，慢镜头就是少走步数。
- 单独的物理场景，不碰游戏世界。地面只取轨面以下的线路网格和地形碰撞体：高于轨面的网格可能是车上不属于车厢子节点的东西（风挡、人物），放进去会把车顶飞。
- 脱轨：首转向架侧向一推，另加扶正力矩，车身倾斜、折角但不倒。倾覆：给足绕纵轴的角速度，翻到侧面。
- 路堑里横过来的车，两端搭在坡上，中段会架空，看着像悬着。

## 设置

“车辆破损”（存 `PlayerPrefs` 键 `Cab.Damage.v1`，默认开）：关闭后仍然超速报警和脱轨，车身不凹、窗不碎、部件不掉、不冒烟起火；道砟、尘土、火花照旧。

## 顺带修掉的旧问题

第三节车（`Car3_Tail`）在场景里没有跟随组件：`Car3Build` 加上后又被它自己的清理循环删掉，行车时尾车停在原地。现在运行时由 `CabConsistFollower` 补挂，构建脚本顺序也改了（场景没有重建）。

## 参考

- 报警先于干预、超限分档：[ATP 概述](https://railwaynews.net/wiki/what-is-automatic-train-protection-atp-the-digital-guardian-of-rail-safety)
- 弯道超速时内侧车轮减载、绕外轨翻转：[Frontiers 护轨论文](https://www.frontiersin.org/articles/10.3389/fmech.2018.00008)
- 脱轨后多体行为：[Multibody System Dynamics 论文](https://link.springer.com/article/10.1007/s11044-024-09990-4)
- 撞击处按半径位移顶点：[Unity 论坛](https://discussions.unity.com/t/now-with-source-mesh-deformation-on-impact/414788)

## 验收状态

探针 `BoardingProbe.RunGangway`：`DRIVE_SCAN=1` 倾覆与脱轨（`drive_*.png`，屏幕界面不进截图），`DRIVE_SCAN=2` 滑行、关闭车损、冲出尽头、制动仿真检查（`NF5KSimulationReview.Validate` 全部通过）。

未验证：声音、动态模糊和色散的观感、手感、帧率（都要在编辑器里实玩）；空转（需在起步满牵引或低黏着下看）；弯道横向加速度判定分支；打包版本里网格可读性和 Shader 是否齐全。

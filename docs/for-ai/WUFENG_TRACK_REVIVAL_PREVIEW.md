# 雾峰正线：复通痕迹（首轮可逆预览）

## 看哪里
在 `WufengCorridor_V1` 进入 Play。先在 **Railway → World → 雾峰轨道** 开启「近景精修（本次编辑器会话）」和「站台正线二次精修（对照）」，再开「复通痕迹 → 启用复通痕迹（当前Play）」。
关掉复通后是原站台精修；不存入存档、发行或故事设定。现有范围 K−32～+35，尾端淡出，侧线、信号和道口不变。

- **复通轨面**：用实际机车的四个轮轴位置及里程跨度更新 27 个 2.5m 视觉单元。未压过附近保持低光泽、每次由暗渐亮，只改钢轨细接触带；两节跟随车厢目前没有可信轴位置，不纳入。本地关开但未退出 Play 可以对照；退出后清除。暂停、跨位置重置、停在轨上、同里程另一股道均不计通过。世界钟/长椅等候读取小时衰减，30小时等试验数只是绘画标定而非实测腐蚀速度。
- **砟床**：独立切「欠养护 / 更换合适级配」。欠养护状态让角砾轮廓间夹碎小屑、尘泥塞缝；换新保留大小混合与锐棱、少些泥尘，没有把石子单纯做大。没有计算实际渗透、维修成本、振动和降噪。
- **枕木**：原站台枕木为混凝土，默认不改。此菜单可给 K+21.875 与 K+24.375 两个实验样本显示旧留用木枕的色变/末端浅裂，其中仅一根可以换为新木纹。恢复即原混凝土。不是已定故事资产，也不把视觉痕迹当结构安全诊断；碰撞、标高、支撑不变。
- **雨湿与少量微颤**：读取现有 `GlobalWetness`，湿露抑制接触带亮光但不能自行抹掉通过历史；天干继续显示之前走过的区域。现有合批碎粒中每4根枕木至多标一颗，局部只有四个轴的约0.86m作用域、最多四颗同时产生短距离GPU微颤，振幅2.4mm为美术上限，不用额外渲染器、动态刚体、材质资源修改或新的正式物理。

## 原始研究和本项目范围
- [Suzuki 等，真实轨面现场 X 射线氧化物变化](https://www.sciencedirect.com/science/article/abs/pii/S0043164810003881)：车辆多次通过影响锈层，变化取决于位置、线路与运行状态。这里用同一平直站台的艺术近似，未从论文反推固定使用次数。
- [White 等，实车轨面湿干不同](https://eprints.whiterose.ac.uk/id/eprint/209564/7/white-et-al-2023-rail-wheel-friction-quantification-and-its-variability-under-lab-and-field-trial-conditions.pdf)：湿/干交替与车辆通过都会影响氧化层和污染物。真湿表面并非总在所有光角都哑光；游戏用减弱狭窄高光表达潮湿，不改变黏着/制动。
- [FRA，Quantitative Assessment of the Influence of Drainage on Track Support](https://railroads.fra.dot.gov/elibrary/quantitative-assessment-influence-drainage-track-support)：不同污染位置与维护方式影响排水和支撑，不能简单等同“越换大石就越稳、越安静”。
- [Birmingham 大学·作者团队的高速车底流动与轨道实测](https://research.birmingham.ac.uk/en/publications/full-scale-measurements-of-train-underbody-flows-and-track-forces/)：研究高速条件下气动/机械因素，本项目低速山村仅表现移动重车轮旁微动，不移植飞砟现象。
- [FRA 木与复合枕研究](https://railroads.fra.dot.gov/sites/fra.dot.gov/files/2024-04/Composite%20Ties.pdf#page=10)、[FRA 木枕道钉固定研究](https://railroads.fra.dot.gov/elibrary/timber-crosstie-spike-fastener-failure-investigation-field-evaluation-alternative-fastener)：木材损伤、裂纹和紧固件问题不同。现场维护须独立检查，游戏示意不提供寿命/安全等级。
- [Unity 6000.6 帧计时](https://docs.unity.com/en-us/engine/6000.6/manual/analysis/graphics-performance-profiling/profile-rendering/frame-timing-manager/get-timing-data)：本轮可记录同场景和机位的离屏相机 render+readback 对比，不把它当玩家或 GPU FPS。

## 重拍
用同项目 Unity 跑 `-batchmode -projectPath "<工程>" -executeMethod WufengRailRevivalReview.Batch -logFile "<日志>"`，项目外设置 `WF_RAIL_REOPEN_OUT` 指向现有目录；与本机其他 Unity 互斥。不加 `-quit` 或 `-nographics`。
批测沿实际主线路径推进原生机车和其四轴 Transform，经同一个采样器累积；侧线是按真实线路坐标临时摆轮的判定对照。非手动全程驾驶，在独立 Play 回合内还原原网格与碰撞体。


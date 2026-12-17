# 浅川灯里 · Meshy 基础角色检查

**2026-12-16 / Unity 6000.6.9f1**。这是一个可手动放入雾峰站的 3D 动作候选，不是剧情中默认出场的角色，也不是制服定稿。未改 2D 立绘、存档、列车控制器、角色轮盘或其他人的预制体。

## 复查步骤

1. 打开 `Assets/Scenes/WufengCorridor_V1.unity` 后进入 Play Mode，等走廊和站台加载完。无需重建资源。
2. 选择 `Railway > Characters > Akari > 2. Place on Wufeng platform (Play only)`。菜单会在站台尝试几处落点；找不到无遮挡的地面时拒绝生成。生成后自动选中角色，重复点击不叠加。
3. 在 Inspector 里测试 Walk、Run、Turn、Wave、Sit / stand、Stop。沿站台前进前先转向，行走与跑步均检测地面和前方遮挡；靠近月台边缘时停止，不自动跳下。坐姿只测动作，不会自动寻找座椅。
4. 选择同级菜单 `3. Remove inspection actor (Play only)`，或退出 Play Mode。不要保存运行时对象到场景。
5. 只有替换了这个候选的 FBX 或贴图后，才需在非 Play 状态用 `1. Rebuild inspection prefab` 重建。该命令会按代码重新写入候选材质、导入设置、足底探针与 Prefab，先备份有意手调的参数。

## 模型与动作

- 原文件：`Meshy_AI_anime_girl_figure_20261212_image-to-3d-texture.zip`（SHA-256 `9cd6db65fdaa40d7ed1e690fa09bfe9ee59b22c004b2f7c1e6ec15980358c05f`），单个静态网格，原姿势屈肘、提踵；没有骨骼或表情形态。
- 新资产：`Assets/Models/Characters/Akari/`，预制体：`Assets/Prefabs/Characters/Preview/Akari_Meshy.prefab`。源网格 2,053,808 三角面，候选 155,000 三角面；Blender 77,258 个几何顶点，Unity 导入后 108,406 顶点（UV/顶点属性拆分），站立身高按 1.61 m 校准。
- 按连通区域回正双臂、肩膀、躯干、腿和脚，局部处理腋下与发束相交，保留 Meshy UV、底色与法线。非全身手工四边面重建。顶点色 R/G 驱动项目 AnimeToon 的面部与头发区，而非全身都套头发高光。
- 25 根变形骨、每顶点不超过 4 个归一化权重。使用项目现有 Suiyue Animator 的 Humanoid 重定向；没有改动共享控制器。独立的 `AkariDispatcherMotion` 在动画采样后修正闭合手掌净空、上臂扭转、头发与背部的距离。马尾使用项目 `CharacterSpringBone` 三节链，限制发根和发梢摆幅。
- 86 个足底采样点用于校正可见网格高度。雾峰以现有盒碰撞面为基准，单独区别石板、盲道和边缘压顶。跑步、跳跃保留腾空段。这不是完整脚步 IK、布料、布娃娃或可控跳跃系统。

## 已验证及边界

- 在原雾峰走廊 Play Mode 内调用同一菜单，生成点 (3.6000, -0.8112, 12.1000)，石板可见面相对物理面低 4 mm，站立脚底误差在本次记录精度内为 0；转向沿站台走 0.8782 m、发出挥手触发、收回成功。场景文件验证前后散列一致。截图只调整了临时相机，不替换场景灯光。
- 最终版在 Play Mode 另取独立副本，Idle / Walk / Run / Wave / Inspect / Talk / Sit_Idle / Jump / Idle_LookAround 各采 12 个相位，共 108 个姿态。行走脚底从高出 18.83–37.97 mm 降至 -0.19–0 mm；坐姿原下陷 22.66–28.41 mm，调整后 0 mm。跳跃最低 -0.25 mm、最高离地 24.86 mm。
- 对绑定姿态和每个动作 0%、25%、50%、75% 共 36 个 Unity BakeMesh 样本做非相邻三角形 BVH 相交检查；按绑定位置合并 UV 缝重复点，均未检出相交。不是所有帧、所有动画混合或未来服装无穿插的保证。
- 前一轮隔离碰撞场地还验证了 187 个实际帧：走 1.5 m、转 90°、跑 2 m、碰墙前停止、进入坐姿。最终站台检查没有在站台上重放这组障碍物。
- 剩余：原图右眼附近颜色受刘海影响，仍为烘焙表情；拳头未拆为独立手指，不能精细持旗。制服、鞋袜与独立面部绑定不在本轮变更内。发布前还需测试角色轮盘/岗位行为、换装、座椅定位、连续斜坡与性能预算。

命令行回归：使用 Unity 的 `-batchmode -projectPath <项目> -executeMethod RailwayRenaissance.Characters.EditorTools.AkariDispatcherSetup.Batch`，传环境变量 `RR_AKARI_QA` 指向独立的空报告目录。默认跑隔离运动场；再设 `RR_AKARI_PLATFORM=1` 改跑真实站台。不要加 `-quit` 或 `-nographics`，批测自己退出。运行前确认无其他 Editor 占用，备份可能被 Unity 自动重写的材料。

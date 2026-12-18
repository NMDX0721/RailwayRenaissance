# 工作区缺失的已跟踪文件（只读检查，2026-12-10）

分支 `feat/cab-drive-physics-20261203`，HEAD f2705bfa3。共 64 条，均为 ` D`（磁盘上缺失，未暂存，索引与 HEAD 一致）。
本次**没有**恢复、删除、暂存或提交其中任何文件。

## 移交（2026-12-10）
原因调查转交独立的资产安全任务，不阻塞牙列研发。标记“远端有=否”的 34 个文件已备份到 `E:\RR-AssetBackup\2026-12-10\git-objects\`（清单 `suiyue_asset_backup_manifest_20261210.csv`，同一块物理盘）。
待办：查明 62 个文件缺失原因；决定哪些恢复到工作区；决定是否推送含这些内容的本地提交或另做异地备份；查清前不做 gc / prune / 历史清理。

## 结论
1. `Suiyue_Base.fbx` / `.meta`（2 个）：原因明确。会话 04f047f0 在你回复“移入回收站”后执行（12-09 05:50 UTC），文件仍在回收站；`Suiyue_Base.prefab` 现引用 `Suiyue_Meshy_Base.fbx`；没有任何资产引用旧 GUID。
2. 其余 62 个：**没有找到移动或删除它们的命令**，原因未确定。回收站里没有记录。12-07 09:31 UTC 移入回收站的 RR-review 副本现在也不在回收站里，说明之后清空过回收站，所以“没有记录”不能证明是永久删除。
3. 时间线（会话记录，UTC）：`Suiyue_Base.blend` 与头发素材在 12-07 01:37 的文件列表里还在；blend、旧脚本、v1 评审图、工作备份、缓存（32 个）在 12-07 02:47 的 git status 里已缺失；头发素材和 Editor 脚本更晚才有缺失记录（见表）。01:37–02:47 之间三个活动会话执行的删除/移动命令都不指向这些路径；其中有一个清理会话在回收临时目录和 `RailwayRenaissance-cloud-main` 工作树，两者与这批文件没有查到直接关系。
4. **风险**：`tools/character_assets/blend/Suiyue_Base.blend`（123,124,495 字节，blob a080c2f55e216510db78003aad82546d31469c46）等表中“远端有=否”的内容只存在于本机 `.git`，按本地的远端跟踪引用判断（本次未 fetch），GitHub 上没有，共 34 个。仓库损坏或历史被清理就无法找回。
5. 引用关系：缺失的 `.meta` GUID 没有被任何已跟踪资产引用；Editor 脚本类名没有被其他代码引用；当前工程编译通过。

搜索范围：项目目录（不含 .git、PackageCache、Artifacts、Bee、ShaderCache）、回收站全部 856 项、本机 Claude 与 Codex 会话记录。其他磁盘位置未搜索。

如需恢复，应在你确认后按路径逐组执行 `git restore -- <路径>`，不做全局操作。

## 明细
| 路径 | Git | 所属组件 | 最早缺失记录 (UTC) | 移动/替换证据 | 远端有 |
|---|---|---|---|---|---|
| `Assets/Editor/CabBrakeAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 11:51 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabBrakeAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 11:51 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabInteriorBlockoutSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 11:51 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabInteriorBlockoutSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 11:51 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabLinearGaugeAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabLinearGaugeAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabMainConsoleAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabMainConsoleAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabPressureGaugeAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabPressureGaugeAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabSpeedometerAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabSpeedometerAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabStartupAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabStartupAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabTachometerAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabTachometerAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabTemperatureAssetSetup.cs` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CabTemperatureAssetSetup.cs.meta` | D | 驾驶室组件搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CloudSeaSetup.cs` | D | 早期场景/标题/MVP 搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/CloudSeaSetup.cs.meta` | D | 早期场景/标题/MVP 搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/RailRevivalMvpSetup.cs` | D | 早期场景/标题/MVP 搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/RailRevivalMvpSetup.cs.meta` | D | 早期场景/标题/MVP 搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/TitleScreenSetup.cs` | D | 早期场景/标题/MVP 搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Editor/TitleScreenSetup.cs.meta` | D | 早期场景/标题/MVP 搭建脚本 | 2026-12-08 14:08 | 仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Models/Characters/Suiyue/Suiyue_Base.fbx` | D | 岁月旧版运行模型 | 2026-12-09 05:52 | 经用户确认移入回收站（仍在）；已由 Suiyue_Meshy_Base.fbx 替代；仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `Assets/Models/Characters/Suiyue/Suiyue_Base.fbx.meta` | D | 岁月旧版运行模型 | 2026-12-09 05:52 | 经用户确认移入回收站（仍在）；已由 Suiyue_Meshy_Base.fbx 替代；仅 Library 评审工程副本里有同内容（不是移动） | 是 |
| `tools/character_assets/__pycache__/bind_suiyue_fingers.cpython-313.pyc` | D | Python 缓存 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/__pycache__/cut_suiyue_eyes.cpython-313.pyc` | D | Python 缓存 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/__pycache__/cut_suiyue_mouth.cpython-313.pyc` | D | Python 缓存 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/__pycache__/retouch_suiyue_eye_tails.cpython-313.pyc` | D | Python 缓存 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/blend/Suiyue_Base.blend` | D | 岁月旧版 Blender 源文件 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/hair_meshy_v2/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri.fbx` | D | 岁月 V2 头发 Meshy 原始素材 | 2026-12-07 09:13 | 无 | **否** |
| `tools/character_assets/hair_meshy_v2/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri.png` | D | 岁月 V2 头发 Meshy 原始素材 | 2026-12-07 09:13 | 无 | **否** |
| `tools/character_assets/hair_meshy_v2/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_metallic.png` | D | 岁月 V2 头发 Meshy 原始素材 | 2026-12-07 09:13 | 无 | **否** |
| `tools/character_assets/hair_meshy_v2/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_metallic_roughness.png` | D | 岁月 V2 头发 Meshy 原始素材 | 2026-12-07 09:13 | 无 | **否** |
| `tools/character_assets/hair_meshy_v2/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_normal.png` | D | 岁月 V2 头发 Meshy 原始素材 | 2026-12-07 09:13 | 同内容文件：Assets/Models/Characters/Suiyue/Textures/Suiyue_Hair_V2_Normal.png | 是 |
| `tools/character_assets/hair_meshy_v2/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx/Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_roughness.png` | D | 岁月 V2 头发 Meshy 原始素材 | 2026-12-07 09:13 | 无 | **否** |
| `tools/character_assets/polish_suiyue_albedo.py` | D | 岁月旧版处理脚本 | 2026-12-07 02:47 | 无 | 是 |
| `tools/character_assets/process_suiyue_meshy.py` | D | 岁月旧版处理脚本 | 2026-12-07 02:47 | 无 | 是 |
| `tools/character_assets/process_suiyue_textures.py` | D | 岁月旧版处理脚本 | 2026-12-07 02:47 | 无 | 是 |
| `tools/character_assets/review/suiyue_v1/01_front_full.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/02_side_right.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/03_back_full.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/04_face_closeup.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/05_walk_pose.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/06_run_pose.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/07_face_smile.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/08_face_blink.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/09_face_surprised.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/10_pose_wave.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/11_pose_sit.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/12_light_morning_sun.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/13_light_golden_hour.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/14_light_cabin_warm.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/15_world_wufeng_platform.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/16_world_wufeng_closeup.png` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/review/suiyue_v1/report.txt` | D | 岁月 v1 评审图 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/upgrade_suiyue_rig_and_face.py` | D | 岁月旧版处理脚本 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/work_suiyue_backup/Suiyue_Albedo_raw.png` | D | 岁月贴图/UV 工作备份 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/work_suiyue_backup/uv_body_cleanup.npz` | D | 岁月贴图/UV 工作备份 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/work_suiyue_backup/uv_face_cleanup.npz` | D | 岁月贴图/UV 工作备份 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/work_suiyue_backup/uv_face_redo.npz` | D | 岁月贴图/UV 工作备份 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/work_suiyue_backup/uv_hair_submesh.npz` | D | 岁月贴图/UV 工作备份 | 2026-12-07 02:47 | 无 | **否** |
| `tools/character_assets/work_suiyue_backup/uv_regions.npz` | D | 岁月贴图/UV 工作备份 | 2026-12-07 02:47 | 无 | **否** |

# 乔木组件冻结：tree_frozen_v1

冻结日期 2026-12-08（R6.1 完成后，用户书面授权“Component 06 — 乔木正式冻结授权”）。
授权范围仅限 Component 06 乔木**资产**；不含整个自然环境，也不含正式散布系统。**资产冻结 ≠ 位置冻结**。

## 1. 冻结基线（唯一正式乔木资产）
| 项 | 值 |
|---|---|
| 模型 | `Assets/Models/World/CamphorProto/WF_Camphor_R6.fbx`（guid c504fa8506fea5940b82a018ff98ab4f） |
| 着色器 | `Assets/Resources/Shaders/AnimeTreeR6.shader`（guid e73989f5bda72c744b17f0b6559b9f56） |
| Meshy 阔叶材质 | `Assets/Materials/World/Wufeng_Meshy_Broadleaf_R5.mat`（guid 4be89daf3cae702468224d22ba71c8f2）→ `AnimeTreeMeshy.shader`（guid d7c90a9f5393fe445943a52a30dd691f） |
| Meshy LOD 网格 | `WF_Meshy_Broadleaf_Tree_R3_LOD0/1/2.fbx`（`MeshyFoliage/`） |
| 生成器 | `tools/world_assets/build_wufeng_camphor_r6.py`，Blender 5.2.2 LTS，种子 9101 / 9202 / 9303 |
| 生态龄级占比 | B 方案 young/mature/old = 30/60/10（哈希 `AgeOf`） |
| 等比缩放 k | young 0.890 / mature 0.742 / old 0.879（AgeMid 5.0 / 8.5 / 11.5 m） |
| LOD 阈值（屏高） | 0.22 / 0.07 / 0.015；LOD0/1 投影，LOD2 不投影 |
| R6.1 叶色 | `_LeafYoung (0.56,0.76,0.36,1)`、`_LeafSun (0.50,0.72,0.27,1)` |
| R6.1 根/地形拟合 | 路径后段按 0.50–0.85 下潜、`sink_cap=-0.20`；old 修剪 `deep_trim=0.20, deep_depth=0.78` |
| R6.1 young LOD | `lod_gain {1:0.96, 2:0.92}`，`lod_cap {1:2.6, 2:3.3}` |

LOD 三角面（LOD0 / LOD1 / LOD2）：young 13,258 / 2,800 / 700；mature 34,693 / 6,499 / 1,500；**old 38,800** / 6,500 / 1,500；阴影代理 SH 900 / 1,600 / 1,600。
完整哈希见 `tree_frozen_v1_SHA256.txt`（34 个文件）。关键值：
- WF_Camphor_R6.fbx `8737adff254971c532c77fbdb4322b63ded12643a388032975914a81d62e7d8f`
- WF_Camphor_R6_stats.txt `a64026c207822c63e173faf4a126d7441b0dafcac35f4478444986b610886a1e`
- AnimeTreeR6.shader `d997111f2c0a62d25af628eba7e7e644b5aec9cd5f46d1d5e7437f0231c45793`
- build_wufeng_camphor_r6.py `7ae63c6c55204d5a1ae824aa3c39aa41aed21568b6bce78accc85f29e3fe8ccc`

## 2. 可复现性
重新运行生成器得到的 `R6_TRIS`/`R6_STAT` 统计文件**逐字节一致**（40 条 R6_TRIS），但 FBX 字节**不确定**（重生成 sha256 6651b18f…，大小相同）。因此以仓库内 FBX 为准，不要覆盖重生成。

## 3. 历史保留（未覆盖、未删除）
R1–R6 全部历史模型（Kit/R3/R4/R5）、着色器（AnimeTree/R3/R4/R5）、材质（R3/R4/R5）、生成器、评审脚本与报告均保留。R6.1 之前的基线备份在 `tools/world_assets/baseline/`。
大体量评审图片/数据目录（约 5.1 GB，如 `r6_final1`、`r6_roots2`、`r61_lod7_t1`、`r61_iso4_t1`、`r61_final3_t1`）**保留在磁盘，不入库**。

## 4. 已接受的已知限制（不得宣称已解决）
- young LOD 覆盖率比 1.107–1.120
- young LOD 亮度 pop 4.1%
- Meshy LOD 覆盖 pop 5.1%
- L2 远景阴影消失
- 近景叶片仍偏平
- 树干半透明水平带（归全局光照项目）
- GPU 时间未测

## 5. 正式散布接入的强制条件
1. 修正 2 棵侵入列车限界的老树位置。
2. 13 棵近电线树须避让。
3. 对树冠/枝条/风摆位移做空间检查。
4. 对电线杆、电线、列车限界做几何核验。
5. 修正后重渲关键机位。
6. 不得仅凭树冠半径理论估算宣称通过。

## 6. 分工
- 乔木组件：进入冻结，不再改外观与 LOD。
- 正式散布系统：独立验收。
- 全局光照：接收树干水平带与植被光照。
- 微观世界：接收近景叶片、冠层组织、微细节。
- 性能项目：GPU、draw call、1% Low、正式场景性能。

## 7. 证据与报告
`REVIEW_R1_AUDIT.md` … `REVIEW_R6.md`、`REVIEW_R61_FINAL.md`、`REVIEW_R51_CORRIDOR.md`；脚本 `lod_pop.py`、`r6run.sh`、`r61lod.sh`。
未经明确授权不推送远程、不删除历史版本。

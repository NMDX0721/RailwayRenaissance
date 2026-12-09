# 交接：非嘴形键共享唇周偏移（给嘴部专项会话）

状态：实验结果，**未合并**。正式 FBX（Suiyue_Meshy_Base.fbx，6d9bd6ae5，sha256 a2a0fcef…93554b1）未被改动；双方协调后由一方统一写入，避免同时写 FBX。

1. 污染最早出现：a294e7163（12-07 lip volume v4，design_suiyue_mouth_v1.py）。bb072b5d5 及更早版本这些键在唇周为 0。
2. 原因：该脚本把"唇向前 (-y) 最多 3.685mm"同时写进了所有 shape key 的 data（含 Basis 的 key 数据），但导出的静止网格没有同步；结果偏移只留在非 Basis 键里（Basis 与键之间不一致）。后续嘴部重建（R5-R7.2）一路继承，细分后仍存在。
3. 污染范围：4292 个顶点，世界 y 方向，bbox x -0.032..0.031，y -0.086..-0.062，z 1.472..1.497。涉及 12 个键：Knee_Flex_Left/Right、Eye_Smile、Eye_Wide、Brow_Up/Angry/Sad、Middle_Web_Left/Right、Blink、Blink_L、Blink_R（E0.2-A 与 E0.2-B 已在实验副本中清除；Mouth_* 未动）。
4. 提取方式（脚本 v229_fix.py / v230_fix9.py）：头部区域(z>1.30)内，上述键中，九个非嘴形非眨眼键位移逐位相同且非零的顶点集合 C；偏移 O = Knee_Flex_Left 在 C 上的位移。每个键只做 key[C] -= O[C]。不整键归零，不碰 Basis。每次重新从 FBX 推导，不要复用 .npz 的索引到新网格（脚本在 FBX 哈希变化时会中止）。
5. 后续改静止几何时：嘴部脚本若移动 Basis，必须对其余非嘴形键在同一顶点上施加**同一个位移**并同时修改 Basis；只改 Basis 而不改其它键，会让这些键里携带 -Δ 的伪位移；只改其它键而不改 Basis（a294e7163 的做法）则产生本次污染。验证办法：移动后重跑 v229/v230 的提取，C 应为空，且 Blink==Blink_L+Blink_R。
6. Mouth_*：可能有同类问题（口型位移里混有"整体前推"成分），但其有效口型位移必须由嘴部专项自行判断，本轮未检查、未修改。
7. 已登记缺陷：Unity 嘴部特写里的白色三角形属于嘴部专项，本实验不处理。

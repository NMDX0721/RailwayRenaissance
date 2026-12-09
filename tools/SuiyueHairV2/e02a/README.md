# EarLab E0.2-A - Blink shared lip offset removal (experiment, not merged)

Base asset: Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx, last committed in 6d9bd6ae5 (working tree equal to that blob),
sha256 a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1, 232351 verts, 372060 faces, 21 shape keys.
The FBX was only read. Result lives in Library/HairV2/E02A/Suiyue_E02A.blend (not committed, ~100 MB); the patch is in blink_offset_patch.npz.

Root cause: commit a294e7163 (design_suiyue_mouth_v1.py) edited key.data of every key including Basis, but the exported rest mesh did not move,
so a forward (-y, up to 3.685 mm) lip offset ended up baked into all non-Basis keys (Knee_Flex_L/R, Eye_Smile, Eye_Wide, Brow_*, Middle_Web_*,
Blink, Blink_L, Blink_R) and never into the rest shape. Before that commit (bb072b5d5) those keys had 0 lip delta and Blink == Blink_L + Blink_R.
Offset field: 4292 verts, world-y only, bbox x -0.032..0.031, y -0.086..-0.062, z 1.472..1.497, identical in all 9 non-mouth/non-blink keys.

Reapply to a newer FBX (field is re-derived from the FBX itself, nothing is index-mapped from history):
  FBXP=<fbx> OUTD=<dir> "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b -P tools/SuiyueHairV2/v229_fix.py
Only Blink / Blink_L / Blink_R are modified, only on the offset verts. To merge into the mouth pipeline, call the same subtraction
(key_abs[C] -= O[C] for those 3 keys) at the end of their script, after any change to the lip band; abort if the patch's base_sha256/vertex count
no longer matches and recompute O instead of reusing the .npz.

Not touched / to hand over: the 9 other keys carry the same offset (inventory only); Mouth_* keys were not checked for it;
white triangle defects on cheek/chin seen in Unity mouth close-ups (e.g. Library/SuiyueCloseup/spN45mouth_*) belong to the mouth session.

# EarLab E0.4-B1 - lid seam displacement consistency (experiment copies only)

Baseline: E0.2-B (`Library/HairV2/E02B/Suiyue_E02B.blend`). E0.3-B is not inherited. Official FBX sha256 a2a0fcef... unchanged (asserted by every script).
Experiment assets (local, not committed): `Library/HairV2/E04B/Suiyue_E04B1_step1.blend`, `Suiyue_E04B1_step2.blend`.
Committed: scripts v234_explore/v234_classify/v235_b1/v236_render/v237_wedge, `classification.json`, `e04b1_report.json`, `step1_patch.npz`, `step2_patch.npz`, `wedge_source.json`, `sheet_*.jpg`.
Renders are Blender Workbench (skin + eye + original FBX hair textures), **not Unity** (no toon shader, no editor used).

## 1. Semantic classification of coincident vertices (position equal to 0.01 mm, within 40 mm of the eye box, Blink delta spread > 0.1 mm)
Rules, in order: (C) eye disc slot1 with skin; (C) island >=50 verts driven >90% by Blink and folded at rest (tucked lid pleat that unrolls); (C) members joined by zero-length edges; (C) vertex normals not aligned (min dot < 0.3, overlapping/back-to-back);
else same island -> (A) UV/normal seam duplicate; else different islands -> (B) seam between skin pieces.

| class | L | R | meaning |
|---|---|---|---|
| A | 2 | 0 | same-piece seam duplicates (both on the 644-vertex lower-lid piece, outer/inner corner) |
| B | 12 | 16 | cross-piece seams, outer-canthus ribbon of tiny pieces (3-12 verts) vs lid sheet |
| C | 35 | 35 | not touched: the 360-vertex pleat sheet on each side (stacked at rest, unrolls on blink), eye disc, overlapping surfaces |

Correction to E0.4-A: most of the "19 same-island groups, max 19.8 mm" were the intentionally folded pleat sheet (class C), not seam errors. Real same-piece seam errors: 2.
Typical A/B pattern: one member moves (0,+4,-X) mm (X 8-12), its duplicate is static, each side agrees with its own neighbours - i.e. a clean mask cliff at the seam, not a stray vertex.
Near-coincident (0.1-0.4 mm, not exactly equal) boundary pairs were checked: mismatch rate is the same at every distance, so they are ordinary neighbours, not a seam signal; not used.

## 2-3. Repair (Blink key only; the same vector goes to Blink_L for x>0, Blink_R for x<0, so Blink = L+R is kept; residual 0.0002 mm before and after)
Verified L/R mapping: Blink == Blink_L on all left verts, == Blink_R on all right verts (<0.001 mm); 33/34 verts carry the other side's key tiny motion, not touched.
Rule M ("lid motion wins"): per group, members that disagree with their own piece's neighbours by >1 mm are not credible; among credible members the larger motion is the target (median of members within 0.5 mm of it). All members get the target; the neighbours of every changed member get a decaying correction (smoothstep over R=4 mm along the same piece's edges), never into class C, eye disc, or already fixed seeds.
- Step 1 (A, independent blend): 2 groups, 35 verts changed (x 62.8-65.6), max 12.2 mm. A spread 12.2 -> 0.
- Step 2 (B, on top of step 1): 28 groups; step2 vs step1: 122 verts changed, max 12.3 mm; B spread max 12.5 -> 0; A stays 0 (protected).
- Not changed: Basis, topology/UV/skin, eye disc (0 verts), class C (0 verts), other keys, Mouth_*.

## 4. Five-stage Blink comparison
`sheet_eyeL.jpg`, `sheet_eyeR.jpg`, `sheet_eyeL45.jpg` (no hair), `sheet_eyeL_hair.jpg`, `sheet_face_hair.jpg`, `sheet_conv.jpg` (conversation distance); rows baseline / step1 / step2, columns 0/25/50/75/100 %.
Visible result: the big dark wedges and vertical creases at 50-100 % are unchanged by both steps. The only visible difference is a cleaner lower lid rim at 100 % in step 2. 0 % (rest) is bit-identical.

## 5. New vs residual geometry defects (region 9550 faces, Blink; before -> after, **new / resolved** counted separately)
New / resolved vs baseline (final run):
- 50 %: step1 flip 4/2, rot>90 2/0, area>3x 6/1, edge>3x 13/2, intersect pairs 33/20; step2 flip 24/7, rot 24/5, area 44/5, edge 61/12, pairs 129/47.
- 100 %: step1 flip 6/8, rot 4/2, area 12/0, edge 21/0, pairs 92/72; step2 flip 19/9, rot 33/7, area 53/1, edge 85/3, pairs 220/142.
Baseline totals at 100 %: flip 346, rot>90 484, area>3x 1537, edge>3x 901, intersect pairs 1896 (35 at rest). Full 0/25/50/75/100 and L-only/R-only tables: `e04b1_report.json` -> `metrics_final`.
Seams at 100 %: groups with spread > 1 mm, A 2 -> 0, B 28 -> 0 (step 2), C 68 -> 68 (intentionally untouched).
Sweep (policy M/S/O x R 2/4/8): all policies that close every seam create 220-313 new intersection pairs at 100 %; outlier-only policy O creates the fewest (new flip 13, new pairs 143 at R=4) but leaves 15-18 B groups and 1 A group open. R=4 was the best of the M sweeps.

## 6. Is route B still necessary? Yes.
`wedge_source.json`: edges near the eye whose Blink delta jumps > 6 mm: baseline 599 (209 touch any coincident-group vertex, 390 lie inside one piece; 391 are static-to-moving mask edges); step 2: 636. Seam welding closed the seams but moved the cliff to the neighbouring edges (+37 shear edges, +39 over-stretched faces).
So the wedges and creases come mainly from the in-piece mask cliff of the key (about 390 edges), which data consistency at seams cannot remove. Seam fixing alone is not recommended as the formal fix; if kept, prefer step 1 only (low risk, net resolved >= new flips) or policy O.

## 7. Non-target integrity (re-read from the saved step2 blend)
Changed keys: Blink, Blink_L, Blink_R only; Basis identical; rest vertex positions identical; polys 372060 / loops 1116180 / edges 597952 / vertex groups 57 / UV layers 1 unchanged; eye disc (slot1) changed verts 0; class C changed verts 0; Mouth_* and all other keys identical; lip band (11726 verts) unchanged in all Blink keys; Blink_L changed on right side 0, Blink_R changed on left side 0.

## 8. Registered, not handled: closed-eye look
Historic Unity closed-eye capture has almost no closed-eye contour or lashes. Here too the lashes are texture-only and the pleat unrolls over them. To check later: lash texture / UV stretch / lid coverage / a closed-eye line. No texture or lash change was made.

## 9. Suiyue_Base.fbx(.meta) and tools/character_assets/blend/Suiyue_Base.blend show as deleted
Not from this session. Nothing in Assets references the fbx GUID. A transcript search finds it only in the session "清理电脑上无效过时文件" (last active 12-07), so it is probably that cleanup. Left as is; not restored, not committed.

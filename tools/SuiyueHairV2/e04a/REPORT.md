# EarLab E0.4-A - eyelid structure check and repair route (read-only; no asset changed)

## 1. Eye system actually used (read from files, Unity not launched)
- Prefab Assets/Prefabs/Characters/Suiyue_Base.prefab (variant used by Assets/Resources/World/SuiyueNpc.prefab, spawned by SuiyueScenePresence).
- Face SkinnedMeshRenderer = Suiyue_Body straight from Suiyue_Meshy_Base.fbx (guid 2f496075...), materials slot0 Suiyue_Toon (skin), slot1 Suiyue_Eye (painted iris, gaze via _GazeL/_GazeR property block).
  So the Blender body mesh IS the displayed one; no replacement mesh for skin/eyes. Overrides exist only for hair (Suiyue_Hair_Fit.asset) and Suiyue_UnderwearPrint.asset.
- No separate eyeball or eyelash meshes: lashes are painted in the skin texture; the eye disc is the slot1 triangles of the same mesh (separate island, not welded to the skin).
- BlendShape data: the FBX shape keys (import blendShapeNormalImportMode=2 None -> rest normals are used while blinking; weldVertices=1).
- Runtime: SuiyueFaceController drives ONLY the "Blink" key (index 0) for auto blink (0->100->0 over 0.14 s, interval 2.4-5.2 s); Blink_L/Blink_R are only reachable via SetTarget (no caller found). Eye_Smile/Brow_* are blended separately.
  VNSuiyuePortrait is a Live2D (Cubism) path and CorridorProtagonist drives another character's "Blink"; neither uses this mesh's lid.
- Consequence: Blink (not Blink_L/Blink_R) is the key that matters in game; earlier notes saying the runtime sets L and R were wrong.
- Note: git status shows Assets/Models/Characters/Suiyue/Suiyue_Base.fbx(.meta) deleted in the working tree - not done by this session.

## 2. Unity actual look
Not run now: two Unity editors from other sessions are open, not touched. Existing Unity captures (Library/SuiyueBeforeAfter/hl2_eyes_closed.png, 12-07 21:10, normal skin/game shader, close-up)
show fully closed eyes as smooth skin with no vertical slits; only one small black sliver at the outer end of the picture-left eye. These predate today's keys and are close-ups only; the current FBX at 0/25/50/75/100 %,
game conversation distance and the temple (mostly hair-covered in that capture) are NOT verified. Likely reasons the grey-mesh stripes are invisible in Unity: rest normals (no blend-shape normals) and a flat skin texture; texture streaking and the black sliver are the visible risks.

## 3. Geometry diagnosis (E0.2-B baseline, Blink key, both sides; e04a_geometry.json, e04a_margin_cracks.json)
| item | L (x>0) | R (x<0) |
|---|---|---|
| independent skin islands carrying lid motion | 6 pieces (one 360-vertex sheet moves entirely) | 6 pieces (same) |
| eye disc (slot1) welded to skin | no (separate island) | no |
| coincident-position vertex groups whose Blink deltas differ >1 mm, across islands | 30 (28 >3 mm, max 13.4 mm) | 31 (30 >3 mm, max 11.0 mm) |
| same, inside one island (UV/normal seam duplicates) | 19 (max 19.8 mm) | 18 (max 20.7 mm) |
| of the 49 groups per side: within 3 mm of the eye opening | 48 | 48 |
| moving >8 mm vertices within 1 hop of a static vertex | 76 of 536 (14%) | 64 of 575 (11%) |
| median hops / mm from a >8 mm vertex to static skin | 5 / 12.5 | 5 / 10.5 |
| band edges stretched >3x at 100% | 419 of 3528 | 477 of 3781 |
|  of those, rest length <0.5 mm | 199 (47%) | 231 (48%) |
| median rest length stretched vs all band edges | 0.59 vs 1.3 mm | 0.66 vs 1.21 mm |
| skin faces facing front at rest and back at 100% | 361 (97 mm2 projected) | 361 (116 mm2) |
Lid margin gap by x-bin was computed from the skin boundary edges but mixes the cover sheet boundary with the main hole boundary (lower boundary also drops 12-20 mm, upper gap does not reach 0): NOT reliable, not used for conclusions.

Cause: D (combined). Dominant: C - lid is built from independent skin pieces welded only by coincident positions, and their displacements disagree by up to 13 mm at those positions (cracks, black wedges, discontinuous closing edge);
plus A - key data is inconsistent even between same-island duplicates (up to 20 mm) and about 1 in 8 big movers has an abrupt neighbour; B - secondary: stretching lands on tiny (<0.5 mm) edges rather than on long coarse triangles, so the topology is dense but the displacement field does not respect it.
Temple tail: moving skin sheet end stays attached to static skin (earlier E0.1/E0.3 data); attenuation helped (121->30 self-intersections) but added 14 fold faces, so it treats a symptom of the same field/weld problem.

## 4. Baseline choice
Use E0.2-B as the formal baseline: pure removal of a proven shared offset, only 12 keys changed, nothing else moves. Keep E0.3-B as a stored candidate patch (e03/e03b npz), not inherited: runtime uses Blink only, the patch adds 14 new fold faces (3 on the right in self-intersection),
and lid-key rebuild will redefine the same area; re-evaluate the patch afterwards on the new key.

## 5. Report checks
- E0.3-B right side: Blink_R changed 34 vertices, x from -82.4 to -57.0 mm, 0 with x>=0; Blink_L changed 54, x 53.9..82.2 mm; Blink total 88 = 54+34. Right = x<0 is consistent with data (earlier wording "|x|>0的右侧" was loose).
- Lip view difference: fixed-condition test (same camera/material/keys, only Blink keys swapped E02B,E03B,E02B,E03B, Blink=100%, 45 deg) gave 0 differing pixels in all pairs; keys in the lip band are numerically identical. The earlier sheet difference is NOT reproduced and its cause is NOT established.

## 6. Minimal route (proposal only)
Recommended: B, built on A's data-consistency step, with C only as fallback.
1. Prerequisite (A, no topology change): make coincident-position vertices share one delta (same-island duplicates must be identical; cross-island pairs resolved by a rule, e.g. attach the sheet edge to the lower-margin/main-skin target). Expect to remove the cracks without touching Basis.
2. B: keep static Basis, eye disc, UV, skin weights; define the closed target from the existing lid margins and the eye disc (upper margin descends onto the lower margin; margins land on a smooth closing curve in front of the disc),
   interpolate the displacement field over the lid pieces by mesh distance (smooth, bounded), then check with objective constraints: edge-length ratio (e.g. <=2.5 vs rest), area ratio, face reversal vs neighbours, self/eye-disc penetration, margin gap <= small tolerance, at 0/25/50/75/100 %; Blink only first (runtime key), L/R later by symmetric derivation.
3. C (local retopology of the lid band) only if tiny edges (<0.5 mm, ~48% of stretched ones) cannot meet the constraints after B; it would touch topology/UV/skin weights, so it is last.
Why: protects open-eye look, eye, UV, skin and other keys; targets the largest measured cause (disagreeing piece motion) instead of tuning falloff.
Before starting: run the existing Unity capture harness for the current FBX at 0/25/50/75/100 % and at conversation distance when an editor can be used safely, to confirm which of these defects are actually visible.

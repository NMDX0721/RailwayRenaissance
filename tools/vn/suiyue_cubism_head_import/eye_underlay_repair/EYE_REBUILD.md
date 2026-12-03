# 岁月眼部重建

当前 cmo3 为实验候选，不能作为美术完成版。用户指出画面右侧眼珠仍与眼眶不协调。

## PSD2Live 与 MCP 修订

眨眼复修集中在开眼值 0.50。左右上睑略降，眼白纵向再收拢，下睑该帧透明度调低。保存重开后复现九档开合，正视、三个扫视姿态与全闭对照逐像素一致。半闭仍可见淡的下缘。[半闭前后对照](psd2live_polish/blink_comparison.png) · [九档开合](psd2live_polish/blink_steps.png)。

表情复修压低眼白亮度，柔化虹膜与上睑颜色。闭口沿原嘴线减轻嘴角和下唇阴影，在中间接上浅线。保存重开后核对脸部与背标渲染，刷新导出文件和扫视开合图。[表情前后对照](psd2live_polish/face_comparison.png)。

后续[脸部打磨版](psd2live_polish/suiyue_polished.psd2live)另存于同一模型的历史分支。逐眼同步平移虹膜、瞳孔和高光，收窄左右扫视端点，微抬画面右眼完全睁开时的上睑，保留全闭关键形。复查立绘尺寸后，将正视的两眼落点略往画面左侧移，并让瞳孔略宽、略短。微调鼻口中轴，压低下颌反光、眉侧亮屑和领口内的肤色断层。平板独立背标采用用户参考图的小米字形，与机身底层统一局部灰度，消除字标四周的矩形色差。

[脸部前后对照](psd2live_polish/face_comparison.png) · [全身正视](psd2live_polish/fullbody.png) · [扫视与开合](psd2live_polish/eye_motion.png) · [平板背标](psd2live_polish/tablet_xiaomi.png)。保存重开后核对参数、网格和变形器，并比较脸部与背标渲染。眼周仍有少量分层轮廓可见。现版导出供 Cubism 和 Unity 后续验收。

PSD2Live 3.8.3 通过本机 MCP 导入内眼角淡描边版 CMO3。`redraw_suiyue_eye_details.py --review-detail` 生成修订 PSD，重开后核对 84 个图层项。只提取左右上眼睑和眼白共四层，按导入图层的画布矩形各保留一像素边距，再通过 `workspace_apply_edits` 替换图像。保留原网格、参数和变形器。

两侧眼白在开眼值 0.50 压缩垂直关键形，在 0.25 将本侧眼白及下睑的透明度设为零，收掉近闭时脱离上睑的浅色边。原工程保留半闭修订的历史。正视、全闭和三个扫视姿态与半闭修订前逐像素一致。修订工程保存重开后六姿态图逐字节一致。接近闭眼的一段仍可见浅淡下缘。

[可编辑 PSD2Live 工程](psd2live_review/suiyue_eye_review.psd2live) · [眼睛开合](psd2live_review/blink_review.png) · [扫视和半闭](psd2live_review/eye_motion_review.png) · [CMO3 导出](psd2live_review/cmo3/suiyue_eye_soft_edge_candidate.cmo3) · [MOC3 模型入口](psd2live_review/moc3/suiyue_eye_soft_edge_candidate.model3.json)。导出 CMO3 重导入 PSD2Live 后保有 27 个参数、76 个图层、76 个网格及 5 个变形器。导出时重建了一页纹理，重导入预览可见放大后的边缘差异。MOC3 的模型 JSON、二进制签名和 4096 贴图文件引用已核对。Cubism 与 Unity 中的导出效果待验收。

## 高清效果候选

内眼角淡描边版为 `suiyue_eye_soft_edge_candidate.cmo3`。`tools/vn/redraw_suiyue_eye_details.py --soft-inner-edge` 仅对参考眼形版的四个上下睑图层做鼻侧墨线渐淡和暖色过渡。保留眼白轮廓和虹膜剪贴。已在 Cubism 检查正视、左右扫视、半闭、全闭和恢复睁眼。半闭仍可见浅色眼白边。[Cubism 描边对照](../../cubism_eye_rig_review/eye_soft_edge_cubism_comparison.png)、[动作对照](../../cubism_eye_rig_review/eye_soft_edge_motion_review.png)。

参考眼形版在最终调整下睫毛后再次保存，已复查正视、左右扫视、半闭、全闭和恢复睁眼。半闭仍有浅色眼白边。[动作对照](../../cubism_eye_rig_review/eye_profile_motion_review.png)。

参考眼形版为 `suiyue_eye_profile_candidate.cmo3`。`tools/vn/redraw_suiyue_eye_details.py --reference-profile` 独立重画两眼的上沿、内侧短转折和下沿。画面左眼下睑中段较平，鼻梁侧收口更短。画面右眼的下沿保持斜势，转向眼尾时抬起。下睫毛根部随新下沿定位。PSD 重开后只有六个眼白及上下睑图层像素变化，重新导入眼裂外轮廓版 Cubism 模型以保留眼部尺寸和瞳孔比例。[参考与 Cubism 前后对照](../../cubism_eye_rig_review/eye_profile_cubism_comparison.png)、[PSD 前后](../../cubism_eye_rig_review/eye_profile_psd_comparison.png)。

眼裂外轮廓版为 `suiyue_eye_outline_candidate.cmo3`。保留双眼加高版的眼睑和眼白外形，双眼 `Eye_L_IrisTilt`、`Eye_R_IrisTilt` 倍率设为 90.5%，让虹膜、瞳孔、高光随同一组变形回到接近加高前的面积。已复查左右扫视、半闭、全闭和恢复睁眼。全闭时只见睫毛和褶线，半闭仍可见浅色眼白边。[外轮廓前后对照](../../cubism_eye_rig_review/eye_outline_comparison.png)、[眼部动作](../../cubism_eye_rig_review/eye_outline_motion_review.png)。

双眼加高版为 `suiyue_eye_taller_candidate.cmo3`。在 Cubism 中分别围绕原中心扩大 `Eye_R_Proportion` 和 `Eye_L_Proportion` 的外框，操作量约为垂直 16% 和水平 5–6%。复查了正视、左右扫视、半闭、全闭和恢复睁眼。全闭时仅见睫毛和褶线，半闭仍可见浅色眼白边。[正视前后对照](../../cubism_eye_rig_review/eye_taller_comparison.png)、[眼部动作对照](../../cubism_eye_rig_review/eye_taller_motion_review.png)。

内眼角修整版为 `suiyue_eye_smooth_candidate.cmo3`。使用 `tools/vn/redraw_suiyue_eye_details.py --smooth-inner`，在鼻梁侧把短折线和局部色块替换为切向连续的平缓弧线。两眼分别调整，眼白和上下睑共享新的交点。PSD 重开核对仅六个轮廓图层的像素发生变化，原虹膜、瞳孔和高光仍沿用。[参考与 Cubism 修整前后](../../cubism_eye_rig_review/eye_smooth_cubism_comparison.png)。

在另存后的 Cubism 模型里复查左右扫视、半闭、全闭和重新睁眼。扫视时虹膜由眼眶剪贴，闭眼时仅见眼睑与睫毛。半闭仍可见浅色眼白边。[内眼角修整版动作对照](../../cubism_eye_rig_review/eye_smooth_motion_review.png)。

眼部重画版为 `suiyue_eye_redraw_candidate.cmo3`。`tools/vn/redraw_suiyue_eye_details.py` 沿用已定位的图层范围，按两眼分别绘制上睑、下睑和眼白轮廓。靠鼻侧先转折，再经短弧接入下睑，并用淡暖色标出内眼角。画面右眼的眼裂较低，外眼角抬起。上睑增加一层淡褶线，上睫毛根部贴合眼睑，外侧下睫毛画成细尖笔触。主高光延续独立层，虹膜层重画同方向的次高光。重开 PSD 核对仅十个目标层像素变化，其他层、剪贴和坐标保持一致。将修订 PSD 替换进现有模型并另存。[参考图与 Cubism 重画前后](../../cubism_eye_rig_review/eye_redraw_cubism_comparison.png)、[PSD 前后](../../cubism_eye_rig_review/eye_redraw_psd_comparison.png)。

Cubism 已复查中性、左右扫视、半闭、全闭和重新睁眼。全闭未见虹膜残留，半闭时眼白仍有一道较亮的边。[重画版动作对照](../../cubism_eye_rig_review/eye_redraw_motion_review.png)。

眼形对照版为 `suiyue_eye_shape_candidate.cmo3`。`tools/vn/shape_suiyue_eye_contours.py` 以精修参考图为眼形依据，修圆画面左眼内眼角，调整下睑弧线，微抬画面右眼外眼角并降低眼裂外侧高度。眼白、上眼睑和下眼睑使用同一套轮廓变换，PSD 重开核对仅这六个图层有像素变化。虹膜、瞳孔、高光的纹理和坐标保持原值。替换 PSD 后在 Cubism 另存，复查正视、左右扫视、半闭、全闭和重新睁眼。扫视时眼珠留在眼眶内，全闭未见虹膜残留。半闭时下眼睑仍略显生硬。[参考与 Cubism 前后对照](../../cubism_eye_rig_review/eye_shape_cubism_comparison.png)、[眼形版动态参数截图](../../cubism_eye_rig_review/eye_shape_motion_review.png)。

面部补缝版保存为 `suiyue_face_seams_candidate.cmo3`。`tools/vn/repair_suiyue_face_seams.py` 以面部精修版为输入，对照原立绘定位眉区、下颌、颈部、领口及周边发丝和上衣的断层。修补分配给已有切片，保护眼周和鼻口，颜色取相邻区域校准后的原画色。分层稿重新读取后核对了层位置、顺序和剪贴标记，眼白、虹膜、瞳孔、眼睑和鼻口层像素仍相同。检查区域内原画连续处的弱覆盖像素由 27,830 降至 2,528。部分细边仍可在放大时看到。[Cubism 补缝前后](../../cubism_eye_rig_review/face_seams_cubism_comparison.png)、[PSD 补缝前后](../../cubism_eye_rig_review/face_seams_psd_comparison.png)。

在 Cubism 重新导入素材并另存后，检查了左看、右看、半闭、全闭和恢复睁眼，未见虹膜越出眼睑或闭眼残留。旧精修版 CMO3 的 SHA-256 在另存前后相同。[补缝版动作复查](../../cubism_eye_rig_review/face_seams_motion_review.png)。

面部精修版为 `suiyue_face_polish_candidate.cmo3`。`tools/vn/polish_suiyue_face_layers.py` 在虹膜比例版的 1984×3172 画布上修改 18 个现有层。鼻口重画后在底脸补齐旧切片边缘，采用小鼻尖暗面、淡鼻梁侧影、断开的闭口笑线和下唇浅色。保留原面部比例，增加刘海投影、暖色腮红、更明确的颈部暗面、下睫毛、虹膜上方暗部和次高光。画面右眼的眼白与上下眼睑横向收窄约 5%，眉色调整为暗灰紫。PSD 重新打开后验证了层位置、顺序、剪贴、可见性和透明度。将 PSD 替换到已有 Cubism 模型并另存，现有眼睛参数和变形器继续使用。眉区、下颌和领口仍可见部分来自拍摄前就存在的素材拼接细边。[Cubism 精修前后](../../cubism_eye_rig_review/face_polish_cubism_comparison.png)、[PSD 精修对照](../../cubism_eye_rig_review/face_polish_psd_comparison.png)。

在 Cubism 检查精修版正视、左右扫视、半闭、全闭及恢复睁眼。扫视时虹膜受同侧眼眶剪贴，全闭未见虹膜残留。[精修版动态参数截图](../../cubism_eye_rig_review/face_polish_motion_review.png)。

美术参考 `suiyue_face_polish_art_reference.png` 由内置 imagegen 编辑模式生成，输入为同姿势的旧版 Cubism 画面与用户提供的全身立绘。参考图用于对照光影与笔触，模型以原有分层逐层调整。

<details>
<summary>面部参考图生成提示</summary>

Edit the first reference (close crop of Suiyue face, neck and collar) into a clean finished Japanese cel-animation style paintover for a Live2D artist. Second reference (original full-body Suiyue) shows identity and intended palette; preserve the first image's framing, head tilt, hair silhouette and bangs, face proportions, neutral smile, iris size and gaze, collar and jacket design. Keep eye shapes spatially aligned with the base, with the eye on SCREEN RIGHT slightly narrower as the farther eye, still centered and aligned to other gaze. No pixel art, clean finely antialiased high-resolution illustration. Remove the thin white tracing/slice outlines all over the image, especially the squared nose and mouth outlines; these are production artifacts. Nose should be a tiny warm triangular penumbra at the tip with a short tapered mark and a very faint side-of-bridge tone, minimal highlight. Build a more expressive small closed smile: subtle darker little mouth corners, short soft break at the center line, a very delicate peach shadow under the lower lip. Keep mouth closed. Add a clear but subtle cel-shadow directly under the foreground bangs across forehead and temples, soft pale warm apricot blush on both cheeks, clean harder edge on chin-cast shadow across the neck with a warm muted tone. Add a thin light lower lid contour with two restrained lower-lash marks, iris top gradient cast shadow and one tiny secondary highlight, primary glint retained. Brows should be muted deep gray-purple matching hair, lightened a touch. Keep neck anatomy, clothing, colors and facial identity. Do not introduce new graphics or writing. Natural illustrative color with minimal texture and no airstreak overlays.

</details>

虹膜比例版为 `suiyue_iris_fit_candidate.cmo3`。通过 `tools/vn/fit_suiyue_iris_height.py` 改的是完整虹膜纹理。以 PSD 中 alpha ≥ 128 的像素计，画面左眼由 78 px 压到 56 px，右眼由 78 px 压到 52 px。黑色瞳孔各自绕中心压短约 12%，保持独立层。重新读取 PSD 验证只有两侧虹膜和瞳孔四层像素变化，层坐标、顺序和剪贴标记保持一致。用该 PSD 替换已有模型的校色素材，保留其眼珠倾角与动作键形。[PSD 无剪贴和正常剪贴对照](../../cubism_eye_rig_review/iris_height_comparison.png)。

眼珠角度版为 `suiyue_eye_skin_tilt_candidate.cmo3`。`Eye_L_IrisTilt`（画面右眼）和 `Eye_R_IrisTilt`（画面左眼）分别绕各自眼珠中心追加约 5.5°、5.9° 的顺时针旋转。每个变形器带动同侧虹膜、瞳孔和高光，眼白、上下眼睑、剪贴和已有参数键形继续沿用。重开保存文件的同哈希副本，隐藏编辑器手柄，检查正视、左右视线极限、半闭、全闭和恢复睁眼。未见可见虹膜越过眼睑或闭眼时残留。[Cubism 参数对照](../../cubism_eye_rig_review/tilt_mask_and_motion_review.png)。这次调整的是静止姿势的倾斜，动态头部转动尚未联动。

肤色源稿由 `tools/vn/calibrate_suiyue_hd_skin.py` 生成，输出 `suiyue_fullbody_hd_skin_candidate.psd`。根据全身参考的肤色取样，微调脸部亮面、画面右耳和颈部，颈部阴影与亮面采用不同校色幅度。重新打开 PSD 后对照所有图层，位置、透明度、alpha 和剪贴标记相同，眼部纹理未发生变化。在 Cubism 上替换原 PSD 并另存为 `suiyue_eye_skin_review_candidate.cmo3`，同坐标取样确认颈部亮面 RGB 从 252/222/204 变为 249/206/190，参考取样为 251/204/188。已复查半闭、全闭和左右扫视并恢复正视。[面部对照](../../cubism_eye_rig_review/eye_skin_comparison.png)、[全身对照](../../cubism_eye_rig_review/eye_skin_full_comparison.png)、[动态参数截图](../../cubism_eye_rig_review/eye_skin_motion_review.png)。

全身参考复核版为 `suiyue_natural_eye_spacing_candidate.cmo3`。在紧凑版基础上微调双眼眼眶位置和高低差，画面右眼（角色左眼）的虹膜、瞳孔和高光通过 `Eye_L_GazeCenter` 单独定中，取眼眶开口和双眼注视方向为依据。全身参考用于核对轮廓和姿态。对照见[全身](../../cubism_eye_rig_review/natural_full_comparison.png)和[面部](../../cubism_eye_rig_review/natural_eye_spacing_comparison.png)。已在 Cubism 检查半闭、全闭和横向视线两端，[动态参数截图](../../cubism_eye_rig_review/natural_eye_motion_review.png)。原立绘拼接边缘在模型放大时仍可见，尚未验证 Unity。

眼睛大小和间距调整版另存为 `suiyue_compact_eye_rig_candidate.cmo3`。左右各以一个父级弯曲变形器统一调整眼白、虹膜、瞳孔、高光和上下眼睑，眉毛留在各自的原位置。双眼缩小约 8–9%，中心距收窄约 8%。在 Cubism 中复查睁眼、半闭、全闭和横向视线两个极限，见[动态参数截图](../../cubism_eye_rig_review/compact_eye_rig_review.png)。恢复至睁眼和中性视线。原模型仍可用于对照。组装脚本的 `--compact-eyes` 可另行生成同方向的 76 层 PSD 比例参考，当前 CMO3 使用已有模型的变形器保留绑定。

`tools/vn/assemble_suiyue_hd_eye_model.py` 将两组眼部定位到 1984×3172 的整身画布，保留原眉毛，移除被替代的旧眼部层。输出 76 层 `suiyue_fullbody_hd_eyes_candidate.psd`。在 Cubism FREE 版创建并保存了独立的 `suiyue_fullbody_hd_eyes_candidate.cmo3`。已在 Cubism 中将每侧虹膜、瞳孔和高光指定到同侧眼白进行剪贴。睁眼横向三档视线检查见 [Cubism 视线截图](../../cubism_eye_rig_review/hd_cubism_gaze_review.png)。

左右眼独立绑定开合。闭眼时缩合并下移眼白网格，遮住虹膜、瞳孔和高光，同时淡出下眼睑。上睫毛设置了半闭关键形。已在 Cubism 检查睁开、半闭、全闭和重新睁眼，见 [Cubism 截图](../../cubism_eye_rig_review/hd_cubism_blink_review.png)。全闭画面无可见虹膜残留，半闭时外眼角仍可细修。放大仍可见原立绘部分拼接边缘。垂直视线、随头部转动、重开验证和 Unity 导出待核验。

2026-11-18 已生成 `suiyue_eyes_hd_parts.psd`。两只眼各有眼白、虹膜、瞳孔、高光及上下眼睑，共 12 层。虹膜、瞳孔及高光保留完整纹理，PSD 内按同侧眼白剪贴。分层稿以 1683×935 的脸部参考图坐标保存。`tools/vn/build_suiyue_hd_eye_layers.py` 生成的视线与眨眼对照图用于离线审查，随后以整身候选在 Cubism 内完成了上述绑定。

`suiyue_eye_rebuild_hd_reference.png` 为内置 imagegen 编辑模式生成的整脸重绘参考。提示重点：保持身份、脸部姿态、紫灰虹膜和微笑，修复两眼视线与透视，上下眼睑自然遮挡虹膜，恢复细下眼睑和暖肤过渡，去除外眼角硬灰块、白贴片和编辑器标记，清晰平滑非像素插画。该图也重新细化了脸部与睫毛，未验证全身衔接；尚未分层或导入 Cubism，不能作为 moc3 成果。

## 已确认缺陷

- 独立椭圆虹膜下缘几乎完整暴露，外观像贴在眼白上；下眼睑没有有效遮挡虹膜。
- 将所有暗色像素洗白会连同下眼睑灰粉色边缘一起删除；恢复原层又带回外眼角大灰块。两种候选均未通过用户验收。
- 原画眼珠只有约 29×41 像素；400% 编辑器放大显示不能作为高清素材交付。
- PSD 内移动纹理曾超过旧 ArtMesh，造成竖直截断。恢复源图坐标并移动整体网格消除了该截断，但不等于眼部造型通过。

## 重建要求

先以完整脸部重绘确认两眼一致的视线和透视，保留角色身份、头部姿态、紫灰虹膜及厚上睫毛。上眼睑遮住虹膜上缘，下眼睑自然遮挡下缘；眼白为自然杏仁形，外眼角没有硬灰块。保持清晰平滑的非像素插画。

高清重绘是美术参考，不能直接宣称为可动模型。分层须保留干净底脸、眼白、完整虹膜、独立瞳孔、上下眼睑及高光。现有模型移动和旋转只编辑了睁眼关键值；需核验半闭眼与闭眼、视线边界、重开 cmo3 和 Unity 画面。高清源图不应再无条件缩回 29×41。

# VN Live2D

## 2026-11-29 浅川灯里 `.mavatar` 运行时接入与 HyperOS 平板「米聊」（`aituber-onair` 管线）

- 新增 `Assets/StreamingAssets/MAvatar/akari_v7.mavatar`（2K 分层 + 11 组动漫表情叠加层 + 眨眼/口型精灵表）及可平滑升级至 Live2D 的统一接口 [IAvatarPortraitDriver.cs](../../Assets/Scripts/VN/Mavatar/IAvatarPortraitDriver.cs)、ZIP 资源加载器 [MavatarPackage.cs](../../Assets/Scripts/VN/Mavatar/MavatarPackage.cs) 与 UI Toolkit 驱动 [VNMavatarPortrait.cs](../../Assets/Scripts/VN/Mavatar/VNMavatarPortrait.cs)。
- [CharacterSpriteManager.cs](../../Assets/Scripts/VN/CharacterSpriteManager.cs) 在 `spriteId == "akari"` 且开启开发开关 `VNAkariMavatarPreview`（菜单 `Tools → VN → Dengli → Enable MAvatar preview (浅川灯里 v7)`，[VNDengliPreviewSetup.cs](../../Assets/Editor/VNDengliPreviewSetup.cs)）时挂载 `.mavatar` 角色，支持呼吸、自动眨眼、视线跟随、16 项 VN 表情、11 项叠加层与语音 RMS 口型同步；开关关闭时回退现有 Live2D / PNG 路径。
- 在 HyperOS 平板新增「米聊」应用（[AITuberOnAirCore.cs](../../Assets/Scripts/UI/Tablet/Apps/MiChat/AITuberOnAirCore.cs)、[TabletMiChatAppUI.cs](../../Assets/Scripts/UI/Tablet/Apps/MiChat/TabletMiChatAppUI.cs)，注册于 [GameMainUI.cs](../../Assets/Scripts/GameMainUI.cs)），移植 `shinshin86/aituber-onair` 核心管线：多服务商预设（DeepSeek / OpenAI / Gemini 兼容 + 内置浅川灯里离线人格）、真实 WAV TTS 与 `AudioSource` RMS 音频口型驱动、三层短期+长期摘要记忆（`michat_memory.json`）、游戏画面截屏 Vision 看图吐槽、On-Air 铁道弹幕实况播报、立绘视线跟随与点击触摸互动；UI 采用 `MiSans` 字体、`TabletIconElement` 矢量图标与三段式演播室布局。

## 2026-11-27 浅川灯里（`akari` / `Dengli`）Live2D 开发预览与 A/B 音素口型验收

- 主工程保持开发开关默认关闭，发布版与开关关闭时回退静态立绘 [akari_normal.png](../../Assets/Resources/characters/akari_normal.png)。本地通过菜单 `Tools → VN → Dengli → Enable Live2D preview` / `Enable A-B candidate preview` / `Disable Live2D preview`（[VNDengliPreviewSetup.cs](../../Assets/Editor/VNDengliPreviewSetup.cs)）控制。
- 新增 [VNDengliPortrait.cs](../../Assets/Scripts/VN/VNDengliPortrait.cs)（`ICubismUpdatable`，`ExecutionOrder = CubismPhysicsController - 1`）与 [VNDengliPortraitCamera.cs](../../Assets/Scripts/VN/VNDengliPortraitCamera.cs)，并将 [VNSuiyuePortraitCamera.cs](../../Assets/Scripts/VN/VNSuiyuePortraitCamera.cs) 与 [VNSuiyueCubismRenderFeature.cs](../../Assets/Scripts/VN/VNSuiyueCubismRenderFeature.cs) 抽象为共享 `IVNPortraitCamera` 接口，使共用 `UniversalRenderer.asset` 同时支持岁月与灯里离屏渲染而不影响岁月现状。
- [CharacterSpriteManager.cs](../../Assets/Scripts/VN/CharacterSpriteManager.cs) 在 `spriteId == "akari"` 且开启 `VNDengliLive2DPreview` 时挂载 `VNDengliPortrait`（`Resources/VNPortraits/catalogue.json` 已登记 `akari`），驱动 `dengli.idle.motion3.json`（`6.4 s` 呼吸与纯眨眼，眨眼不牵动眉毛）、`neutral / warm / focus / response` 四套 `.exp3.json` 映射 16 种 VN 情绪、`CubismPhysicsController` 头发/丝带物理与 `VNVoicePlayer` RMS 语音开口（或 A/B 测试覆盖曲线）。
- 基底模型 `Assets/Resources/VNPortraits/Dengli/dengli.moc3`（SHA-256 `fd7f20c9...`）已强制同步重导，主工程实测 `50` drawables（含 `ArtMeshImage_3`）；`Assets/Resources/VNPortraits/DengliAB/dengli_ab.moc3` 实测已更新为 `quality-repair/uncovered-layers` 独立补底版（SHA-256 `668e3014...`，实测 `55` drawables，`ParamDengliSpeechShape` 范围 `[-1, 1]`，相对早先 `Dengli_AB_20261127/delivery/` `e2e197f1...` 为 `54` drawables + 三处补底）。
- 验收入口 `VNDengliReview.Batch`（[VNDengliReview.cs](../../Assets/Editor/VNDengliReview.cs)）在 Unity `6000.6.9f1` Play 模式通过并产出 `VN_DENGLI_PLAY_OK`（日志 `Library/unity_dengli_review.log`，报告与截帧位于 `Library/DengliLive2DReview/unity_play_review/`）：
  - `2560×1440` Game View、灯里槽位 `435.6×653.9`、离屏 RT `720×1080`；
  - 眨眼 `t=3.07` 双眼闭合 `0.000/0.000` 且 `browDelta=0`，闭眼后正常重睁，开关关闭精确回退 `akari_normal`；
  - `DengliAB` 在固定 `ParamMouthForm=0.14` 下对照 `dengli_ab.A.motion3.json`（`SpeechShape=0`）与 `dengli_ab.B.motion3.json`：A/B 在 `t=0.00 / 0.42 / 0.78 / 1.25 / 1.95 / 2.06 / 2.40 / 3.20` 保持相同 `ParamMouthOpenY`，B 在 `t=0.42` 展唇峰值达 `+0.8800`、`t=2.06` 圆唇峰值达 `-0.9400`、`t=1.25` 逗号停顿归零，8 组关键帧 `pixelDiff=True`，且 `0.14 / 0.145 / 0.15` 开口阈值特写均未见双唇重影。
- 边界与待办：上述为 Unity Editor Play 确定性时间采样与 PNG 截帧验证，**尚未生成带声音的实时对照录像**，Windows Player 独立包、Android 平板实机与正式配音实测待后续补齐。

## 2026-11-21 岁月《旅途》开发预览

- 主工程使用 Unity 6000.6.9f1 和 URP 17.6.0，安装原版 Cubism SDK R6.1 的 Unity 资源包，排除 SDK 示例。版本与哈希由 `tools/vn/install_suiyue_live2d_sdk.py` 校验。
- 岁月持平板源工程与表情对照在 `tools/vn/suiyue_cubism_head_import/eye_underlay_repair/psd2live_journey/`。`tools/vn/author_suiyue_journey.py` 记录口型和眉毛绑定过程。Cubism 5.0 兼容 MOC3 通过官方 Core 一致性检查，主工程成功导入 `Resources/VNPortraits/Suiyue/suiyue.prefab`。PSD2Live 的 5.3 候选未通过同一检查。
- 通过 `Tools → VN → Suiyue → Enable Journey preview` 本地开启。游戏只在开发环境、第三章、持平板阶段且槽位当前显示岁月时创建模型。现有站位和表情映射驱动同一实例，旁白、离场及关闭小说会清理实例和 RenderTexture。加载失败及开关关闭时用原 PNG 路径。发布默认关闭。
- `VNSuiyuePortrait` 负责眨眼、眉毛、视线与嘴角。首批为常态、微笑、温柔、认真、担忧、好奇、得意。兴奋复用微笑加抬眉，开心复用微笑，冷静回常态。口型取 `VNVoicePlayer` 实际输出，当前出声说话人为岁月才允许开口。
- 两个验收游标为 `s1/d29` 和 `s3/d69`。电话挂断后两句显式标记岁月站位，台词原文和索引一致。ElevenLabs 试配稿和导入命令见[第三章日语样音](../../参考资料/资产/岁月_第三章日语样音.md)。

验收入口为 `VNSuiyueJourneyReview.Batch`，从真实 `VN_Test` 进入。图形批处理可在 Windows 加 `-job-worker-count 0` 避开本机 UI Toolkit Painter2D 原生作业崩溃。`-suiyueAtlas2048` 仅用于候选对照，运行后用 `VNSuiyueJourneySetup.Prepare` 恢复 4096。

4096 与 2048 两次主工程 Windows Editor Play 均产出 `VN_SUIYUE_JOURNEY_PLAY_OK`。检查涵盖正常章节入口和逐句推进、书签定位、回看跳转、存档恢复入口、两种表情的渲染差异、双眼闭合和重睁、测试音出声与停顿、暂停、静音、换人、播放结束及无音源、退场释放 RenderTexture、渲染器初始化失败及开发开关关闭的 PNG 回退，以及拿到平板前的 `normal_no_pad`。真实配音尚未入库。测试音由本地 AudioSource 播放。

面部补缝版用 `tools/vn/refine_suiyue_journey_face.py` 单独保存为 `suiyue_journey_clean_face.psd2live`，并导出 `CleanFaceCubism50`。画面左眼上方的碎线来自旧眼形边缘与周围补底的拼缝。局部补画避开动态眼层，保留双眼眨动。眉眼的前后对比与闭眼截图见 `Library/SuiyueJourneyReview/forehead_unity_comparison.png`。近距离放大后，闭眼时刘海边仍有少量细碎残线。

图与日志位于 `Library/SuiyueJourneyReview/` 和 `Library/suiyue_journey_clean_face_{4096,2048,restore}.log`。同镜头裁切中，2048 的眼部细线和小米背标较软，项目已恢复并重新导入 4096。第三章完整手动游玩、Windows Player 与 Android 平板实机待验。

面部细节由验收镜头直接渲染为 1200×900 PNG，文件位于 `Library/SuiyueJourneyReview/4096/face_*_1200x900.png`。小说立绘的实时 RenderTexture 为 720×1080。高清特写验收日志为 `Library/suiyue_journey_face_hd.log`。

上眼睑复修用 `tools/vn/refine_suiyue_journey_face.py --upper-lid` 从面部补缝版生成 `suiyue_journey_upper_lid.psd2live` 及 `UpperLidCubism50`。在 `facial_edge_pixels` 源层擦去画面左眼上方的旧轮廓，补齐睫毛上方的肤色并减弱褶皱反差。睁眼和闭眼的 Unity 原像素对比见 `Library/SuiyueJourneyReview/upper_lid_comparison.png`，闭眼特写仍可见浅色接痕。

`tools/vn/refine_suiyue_journey_face.py --lid-seam` 在复修版基础上补掉闭眼露出的横向及斜向白线。当前主工程使用 `suiyue_journey_lid_seam.psd2live` 的 `LidSeamCubism50` 4096 导出。修补限定在肤色区域，Unity 原像素对比见 `Library/SuiyueJourneyReview/lid_white_seam_comparison.png`。第三章复验日志 `Library/suiyue_journey_lid_seam.log` 包含 `VN_SUIYUE_JOURNEY_PLAY_OK`。

`VNSuiyueJourneyReview.Batch -suiyueExpressions` 在第三章常规验收后逐项走表情控制器，输出 1200×900 画面和参数日志。初版对照在 `Library/SuiyueJourneyReview/expressions_review.png`，特写中多个表情共用微笑弧线，惊讶与单眼眨回退为常态。

表情重制使用 `tools/vn/design_suiyue_expressions.py`，工程是 `suiyue_journey_expression_design.psd2live`。独立嘴形由 `ParamExpressionMouth` 选择。摆出表情时，`ParamMouthOpenY` 随语音把表情嘴形衔接到发声嘴形。左右眼睑保留各自表情张度并与眨眼相乘，`wink` 只触发一次单眼动作。担忧采用下压嘴角和睁大双眼，得意采用单侧扬嘴及半眯眼，好奇采用相反的眼睑差异和小嘴形。参照 [Live2D 表情教程](https://docs.live2d.com/en/cubism-editor-tutorials/expression/) 和 [CLIP STUDIO 表情设计](https://tips.clip-studio.com/en-us/articles/11361)。

Cubism Core 核对了八种表达嘴形的独立可见性和全张口时的语音嘴形。Unity Editor 通过剧情表情、测试音口型、眨眼、单眼眨及回到常态的检查。日志为 `Library/suiyue_journey_expression_redesign.log`，表情对照为 `Library/SuiyueJourneyReview/expressions_redesign.png`。真人样音及设备验收待进行。放大特写仍能看见嘴部周围的肤色分层接缝。

表情打磨用 `tools/vn/polish_suiyue_expression_art.py` 混合修补鼻周和嘴周的底层肤色边界，并把原始面部分层的口腔、齿、舌、上唇和下唇合成为发声材质。工程为 `suiyue_journey_expression_polished.psd2live`，导出位于 `ExpressionPolishCubism50`。Unity Editor 全套表情通过，见 `Library/suiyue_journey_expression_polish.log` 和 `Library/SuiyueJourneyReview/expressions_polished.png`。

单张立绘对照版以 `Assets/Resources/characters/suiyue/` 中 9 月归档的担忧、好奇、得意、认真为基准。制作入口为 `tools/vn/match_suiyue_original_portraits.py`，主工程使用 `OriginalExpressionsCubism50` 的 4096 导出。担忧与好奇的圆口直接取自各自的单张立绘，担忧切入时独立于语音做约半秒张口反应，随后收口。得意加强同向侧视，认真使用 `ParamSeriousBrow` 收紧两眉。Cubism Core 检查了担忧嘴形与语音嘴形的互斥及两侧眉毛顶点变化。Unity 复验读回担忧张口的口腔像素并检查反应后收口，日志见 `Library/suiyue_journey_original_expressions_visual.log`。与源立绘的对照见 `Library/SuiyueJourneyReview/original_portrait_expression_matched_grid.png`。

头部与表情新版通过 `tools/vn/rig_suiyue_expression_head.py` 制作，源工程为 `suiyue_journey_head_motion.psd2live`，主工程使用 `HeadMotionCubism50` 的 4096 导出。`ParamJourneyHeadPose` 对现有面部、眼睛组及邻近发束做小幅联动，位移从面部向下巴、领口和外侧发束逐渐归零。担忧的反应嘴改成收敛的浅张口，得意使用单侧轻眯和同向侧视。惊讶使用新绘的上下边缘不对称开口和口腔明暗，由 `ParamJourneySurprise` 带出两侧的眉毛与上睑折线，上睑折线随眨眼淡出。语音开口继续驱动 `ParamMouthOpenY`，台词停顿时回到当前剧情的嘴形。

Windows Editor Play 在 `Library/suiyue_journey_surprise_parts.log` 记录 `VN_SUIYUE_JOURNEY_PLAY_OK`，验证两种反应嘴形的实际画面、脸部网格位移、外套固定及回到常态。对照图为 `Library/SuiyueJourneyReview/head_motion_expression_review.png`。放大画面中仍可见部分发束及颈口素材接缝，实机与真实日语配音验收待进行。

眼口对照版使用 `tools/vn/refine_suiyue_reference_features.py`，源工程为 `suiyue_journey_reference_features.psd2live`，主工程采用 `ReferenceFeaturesCubism50` 的 4096 导出。按单张立绘收薄上睫毛、让下睑与眼白在靠鼻一侧同向收窄、略收虹膜横径并保留原瞳孔和遮罩。担忧改为纵向张口与暖色口腔，得意使用不对称嘴线和更明显的半睁眼。保留原模型的眨眼和语音嘴形绑定。

新版通过 Windows Editor Play，见 `Library/suiyue_reference_features_final.log` 的 `VN_SUIYUE_JOURNEY_PLAY_OK`。原型立绘、上一版和新版的对照为 `Library/SuiyueJourneyReview/suiyue_reference_features_comparison.png`。

同一制作脚本进一步重画得意的折线嘴角和惊讶的纵向口腔。惊讶使用新 ArtMesh 与同样的头部变形，保留语音张口时的显隐绑定。PSD2Live 独立层可见面积为旧画的 10.16 倍。1200×900 Unity 同位置截图中，口腔深色像素由 2113 增至 19821，约 9.38 倍。截图见 `Library/SuiyueJourneyReview/suiyue_surprise_mouth_comparison.png`，最终第三章和表情回归见 `Library/suiyue_redrawn_reaction_mouths_final.log`。

原型修正版重新调整了惊讶的口形和眼神。独立嘴网格采用上窄下圆的无齿开口，暗红向珊瑚色过渡，开口和语音嘴形按各自参数切换。将口形高宽比和鼻下、下巴留白纳入画面对照。新增 `ParamJourneyStartledEyes` 联动两侧上睑和下睑，惊讶完整使用、担忧只在短促反应期使用一部分，眨眼和视线仍沿用原眼组。

用 [PSD2Live 的 CC0 tml 样例](https://github.com/tsunehimatoi/psd2live-examples/releases/tag/assets-v1) 验证了 PSD 导入、保存可编辑工程、CMO3 和 MOC3 导出、原版 CMO3 重开与三档 Angle Y 渲染。原包及 3.8.3 推荐和最小预设生成的三个 MOC3 均通过项目内 Cubism Core 一致性检查。两次重导都有四轴关键形近似及结构丢项，推荐预设在本次导出使用三页图集，最小预设使用一页。原包的九宫格用头部上仰和下俯的实际轮廓变形，见 `Library/SuiyuePSD2Live/upstream-examples/tml/tml-angle-y.png`。

参照 tml 及 [日和的官方 Angle XY 教程](https://docs.live2d.com/en/cubism-editor-tutorials/xy/)，岁月的反应仰头使用独立 `ParamJourneyHeadLift`，作用于脸、发束、眼组、反应口及下颌底面的投影。两侧眼白增高、增宽沿用独立的受惊眼形关键形。左右转头尚以现有分层为基础。这版使用 3.8.3 验收，[3.8.4 已发布](https://github.com/tsunehimatoi/psd2live/releases/tag/v3.8.4)。

最终 Windows Editor Play 日志为 `Library/suiyue_prototype_reaction_perspective.log`，输出 `VN_SUIYUE_JOURNEY_PLAY_OK`。检查对比同一表情有无眼形和仰头关键形时的实际网格，确认两侧眼白增宽、增高且鼻尖上移。静态画面仍是轻度仰头，眉毛和发际的分层细边在特写中可见。

分层嘴候选由 `tools/vn/study_suiyue_shared_mouth.py` 从当前模型另存。对照 [Dajoong 的十二点嘴形商单展示](https://dajoong.cloud/en/) 与 [PiPu 的口腔内外和下颌绑定](https://www.youtube.com/watch?v=7ZpOy3_E3Zo)，把四档开合和三档嘴形组合为十二组关键形。唇缘、闭口线、口腔、舌面和唇下阴影共用开合变形，脸部下颌跟随大张口。保留原画形状的头部俯仰，并检查了正脸和仰头时舌面都落在口腔范围内。候选快照见 `Library/SuiyuePSD2Live/suiyue_shared_mouth_study.png`，可编辑 CMO3 位于 `SharedMouthStudyCmo3`。本轮证据是 PSD2Live 画面，正式小说接入和语音回归尚未验收。

## 历史评估

2026-11-17 right-eye sclera correction candidate: the centered-iris raster still showed a broad grey outer wedge on the image-right eye. Source-layer inspection traced it to `eye_L_sclera_complete`, not to the iris position. `tools/vn/integrate_suiyue_hd_irises.py --clean-sclera` outputs `tools/vn/suiyue_cubism_head_import/eye_underlay_repair/suiyue_head_eyes_sclera_repair_candidate.psd`. It keeps the existing sclera alpha and 70-layer structure while recoloring the dark outer wedge using a generated smooth anime sclera color. Comparison against the previous candidate changes 392 composite pixels, all inside the image-right sclera box x=539..589, y=230..254. `hd_anime_clean_sclera_clipped_crop.png` is only a raster approximation of Cubism clipping. The existing cmo3 has been reopened in Cubism, but replacement and Editor visual acceptance are still pending.

2026-11-17 Suiyue right-eye alignment candidate: `tools/vn/integrate_suiyue_hd_irises.py` regenerates the 70-layer anime-style PSD at `tools/vn/suiyue_cubism_head_import/eye_underlay_repair/suiyue_head_eyes_hd_anime_candidate.psd`. The image-right eye is character-L. Its iris was shifted down three source pixels; after applying the existing sclera clipping mask, its visible alpha centroid is y=239.51 against sclera y=239.46. The other eye's corresponding centers are y=225.71 and y=225.34. `hd_anime_clipped_crop.png` is a raster preview of that clipping relationship, not an Editor or Unity render. Pupil positions remain baked into each iris layer. Cubism ArtMesh coverage and motion, new cmo3/moc3 export, and VN integration remain unverified; preserve the existing model files until visual acceptance.

2026-11-15 Suiyue eye underlay repair candidate: `tools/vn/repair_suiyue_eye_underlay.py` writes a separate PSD at `tools/vn/suiyue_cubism_head_import/eye_underlay_repair/suiyue_head_eyes_clean_candidate.psd`. The eye-area correction is folded into the existing `facial_edge_pixels` layer to retain 70 source layers and 8 groups. PSD reopen and raster comparison show maximum delta 1 outside the eye review region; open/closed eye crops no longer show the baked duplicate contours or a hard skin patch. The editable cmo3 was backed up before attempting Cubism's PSD replacement. Replacement and new moc3 export are unverified because the desktop became inaccessible; the old runtime model remains the current one.

2026-11-15 eye overlap diagnosis: the current Suiyue open/closed eye renders retain eye-socket strokes under the moving eye parts. The layer comparison in `tools/vn/suiyue_cubism_head_import/eye_underlay_diagnostic_20261115.png` identifies old contours in `facial_edge_pixels` and `face_base_visible`, with some old strokes also in `face_under_eyes`. This is a visible art defect despite parameter and controller Play checks passing. Clean the underlay art, reimport the PSD, re-export the model, and repeat visual eye checks before production integration; the current cmo3/moc3 are not repaired.

2026-11-15 Suiyue timed blink: canonical `tools/vn/suiyue_cubism_head_import/src/SuiyueBlinkLoop.cs` drives the SDK eye controller through a timed close, brief closed hold and reopen. Pausing opens both eyes and resets the timer; resuming waits for another interval. In isolated Unity Play, `SuiyueAutoBlinkReview.Batch` observed close, reopen, pause held open, and a second close after resume; see `tools/vn/suiyue_cubism_head_import/unity_auto_blink_acceptance/result.json`. This verifies the loop in the isolated model scene. Production VN loading and pause/voice lifecycle wiring remain pending.

2026-11-15 Suiyue SDK eye controller: the isolated `SuiyuePrototypeReview.BatchController` scene adds `CubismEyeBlinkParameter` to both eye-open parameters, attaches `CubismEyeBlinkController` in Override mode, and refreshes the SDK update controller. In actual Unity Play, controller opening 1→0→1 produced 1,732 changed pixels on closure and restored the original frame exactly; see `tools/vn/suiyue_cubism_head_import/unity_controller_acceptance/result.json`. This verifies controller wiring in the isolated setup. VN portrait integration, normal UPM install and player/device acceptance remain pending.

2026-11-15 Suiyue blink prototype: `suiyue_head_prototype.cmo3` now has three key values on `ParamEyeLOpen` and `ParamEyeROpen` for both matching iris and sclera ArtMeshes. At open value 1 their opacity reads 100%; at closed value 0 it reads 0%, while the upper lids remain visible. The prior static cmo3 is preserved as `suiyue_head_prototype_atlas_baseline_20261115.cmo3`; the new runtime export is `suiyue_head_blink_prototype.moc3` with its own model3, cdi3 and 2048 texture. In isolated Unity Play, `SuiyuePrototypeReview.BatchBlink` reports 70 renderers, 27 parameters, 1,732 changed pixels at both eyes 0, and zero changed pixels after reopening to 1. See `tools/vn/suiyue_cubism_head_import/unity_blink_acceptance/result.json` and the open/closed/reopened PNGs. Eye crops were visually inspected. This is a functional opacity blink prototype, not a sculpted closed-lid deformation; eye seam polish, other expressions, normal SDK install, production VN integration and Windows/Android build acceptance remain pending. The review disables `CubismParameterStore` only to set direct test values, and advances the SDK two render-buffer updates before readback.

2026-11-15 custom Suiyue static acceptance: Cubism Editor 5.3.05 beta1 FREE exported `suiyue_head_prototype.moc3`, `.model3.json`, `.cdi3.json` and one 2048×2048 RGBA texture from the editable cmo3. Export selected SDK 5.0 compatibility. All model3 file references resolve. The existing isolated Unity 6000.5.8f1 / Cubism SDK 5-r.6.1 / offline URP review project imported the model to a prefab. `SuiyuePrototypeReview.Batch` then passed actual Play rendering with 70 renderers, 27 parameters and a 2560×1440 transparent readback; see `tools/vn/suiyue_cubism_head_import/unity_acceptance/result.json` and `suiyue_static_2560x1440.png`. The screenshot was visually inspected. A follow-up Play readback set both `ParamEyeLOpen` and `ParamEyeROpen` to zero, disabled the test `CubismParameterStore`, advanced two `ForceUpdateNow` updates, then compared the resulting frame to neutral: `eyeClosedPixelDiff = 0`. The second frame is `suiyue_eye_parameters_zero_2560x1440.png`; this confirms the original static export has no eye closure response despite containing the parameter IDs. That original static export proves only loading and rendering in the isolated setup; the later blink export and its limits are recorded above. A separate UnityEditor.Search.SearchDatabase index exception remains in the log, as with the official sample check.

2026-11-13 Suiyue editor import: the hash-matched 70-part PSD at `tools/vn/suiyue_cubism_head_import/suiyue_head_import.psd` was opened in Cubism Editor 5.3.05 beta1 FREE and saved as `suiyue_head_prototype.cmo3` in the same directory. The model canvas and part folders were visually read back. Both iris clipping IDs were entered against their matching sclera ArtMesh IDs and the cmo3 was saved; the two Inspector screenshots are in that directory's README. Deformer/keyform binding and expressions are still pending. The Java bridge can read and invoke menus, and a guarded foreground file chooser path completed import and save. `cubism_jab_probe.py --window <observed HWND> --start-path '[0,1,1]'` narrows the accessibility tree for later inspection.

Java bridge restart acceptance. The empty FREE editor was closed through WindowPattern and reopened from Explorer after enabling JAB. The client read the startup dialog and successfully invoked the observed “以FREE版启动” and welcome “确定” controls. The resulting main window reported FREE. `打开文件...` was also invoked through its advertised Java action. The file chooser became visible, but a fresh bridge client could not attach while the first client was blocked in that modal action. The untouched chooser was cancelled through WindowPattern. No PSD was imported or cmo3 saved in this run. Java control-tree reading and explicit control invocation are verified, while modal-dialog continuation needs a persistent-client design. Foreground keyboard/mouse input remains unverified.

2026-11-12 Java accessibility setup. `tools/vn/cubism_jab_probe.py` loads the bundled 64-bit Java Access Bridge, pumps native messages and queries only Cubism windows and accessibility nodes/actions. The first probe found the manually opened FREE window but no Java bridge connection. The bundled official `jabswitch -enable` succeeded and wrote the standard user accessibility configuration. A manual restart of the working FREE instance is pending before tree/action access can be verified. This is a separate route from the foreground-input helper failure below. No rig edits have been made by the probe.

2026-11-12 desktop check. The user manually opened Cubism FREE and the title was independently read through Windows UI Automation. `tools/vn/cubism_eye_rig_review/free_window.png` shows an empty modeling workspace. Window capture works. `SetForegroundWindow`, AppActivate and a title-bar input attempt did not grant the helper foreground input, and the guarded helper refused to send Ctrl+O to another process. No PSD import, cmo3 save, eye clipping or rig operation was performed in this run. The desktop helper is diagnostic and currently cannot drive the editor. Actual GUI binding requires a functioning desktop input surface or user operation.

2026-11-11 Editor startup. Cubism 5.3.05 beta1 is installed on E:. The user confirmed manual launch of the ASCII-path copy opens in FREE mode. Agent-launched instances show unregistered and log a NullPointerException in `CEAppCtrl.command_loginApplication`, reproduced with Chinese and ASCII installation paths. Supplying the real COMPUTERNAME alone did not resolve it. Use the manually launched instance for the next import. Exact launch-context cause and actual Suiyue PSD import remain unverified. Evidence is under `tools/vn/cubism_startup_diagnostics_20261111/`.

Suiyue head prototype handoff. `tools/vn/prepare_suiyue_cubism_import.py` exports the RGB 8-bit sRGB import PSD with 70 independent visible parts and eight folders. Full irises require two explicit Cubism clipping assignments, completed in the current cmo3. Reopen and masked-neutral checks pass, with a 2560×1440 static comparison under `tools/vn/suiyue_cubism_head_import/`. Editor import, runtime export and isolated static Unity Play are recorded above; key forms and production VN acceptance remain pending.

2026-11-06 art update: user prioritizes Suiyue. A first source-pixel separation PSD and hidden repair plates are available; they are not rig-ready or runtime-bound. See [layering scope and evidence](VN_LIVE2D_LAYERING.md).

## Verified scope

The official Ren sample runs in **Unity 6000.5.8f1 / cached URP 17.5.0** in the isolated project `Library/VNLive2DReviewProject`. The final run is `tools/vn/live2d_integration_20261105/unity_play_attempt16.log`, with marker `VN_LIVE2D_SAMPLE_PLAY_OK`. This is an offline source-copy evaluation, **not a normal UPM import, main VN integration, custom character acceptance, Windows Player or Android tablet acceptance**.

`acceptance/result.json` and five PNGs under that evidence directory record:

- 2560×1440 actual RenderTexture readbacks, visibly reviewed; PNG alpha ranges 0–255.
- Actual Cubism eye parameter closes; exp_03 affects the eye parameter; normal reopens the eye after fade.
- A real AudioSource playing a synthetic sine-wave fixture drives ParamMouthOpenY. This is not Japanese TTS or character voice quality validation.
- Pause, mute and stop/clear close the mouth.
- Unknown expression is rejected; normal expression restores after fade.
- No collected model/render runtime errors in the final run. One separate Editor SearchDatabase index exception remains recorded in `editorDiagnostics`; the Editor is not claimed error-free.

This does not independently certify every mask/inverted-mask feature, all poses, frame-rate stability, multiple-character composition or mobile performance.

## SDK provenance and compatibility

Downloaded the complete [official SDK](https://www.live2d.com/en/sdk/download/unity/), Cubism 5 SDK for Unity R6_1 (`5-r.6.1`). Package SHA256: `7e16fda1140b3199b5d231422243b3396d7c5b07b4ce1bb510bacc72246bd2ad`. Original package, official source, native libraries and sample licences are retained. The SDK and sample assets do **not** inherit this game's MIT licence. Official samples are internal evaluation assets and are not story characters.

The project's main manifest requests URP 17.0.3, but its cached package source actually reports 17.5.0. The evaluation uses that cache and records the distinction; main package settings were not changed.

Normal UPM launch failed before SDK import with `The "path" argument must be of type string. Received undefined` and empty request params. `-noUpm` alone omitted package assemblies. The working isolated fallback copies cached package source under Assets, retains physical Packages trees for shader includes, excludes vendor test trees outside Assets, and uses the main project's serialized URP resource catalogue. It is a development workaround, not proof that normal package installation works.

One isolated SDK compatibility patch enables its existing `EntityId.ToULong(GetEntityId())` branch at `UNITY_6000_5_OR_NEWER`, because this installed 6.5 Editor already treats GetInstanceID as an obsolete error. The original SDK gates that branch at 6.6. Vendor runtime code is otherwise unmodified. Never silently copy this evaluation environment into the main game.

## Owned adapter source

Canonical source is under `tools/vn/live2d_integration_20261105/src/`; matching copies are compiled in the isolated project:

- `VNLive2DModelBridge`: caches real parameters and expression assets, samples actual AudioSource output into a reused buffer, gates pause/mute/listener/stop, and closes the mouth. SpeechEnabled must be supplied only for the actual voiced speaker when integrated with VNVoicePlayer.
- `VNLive2DBasePose`: when Animator is inactive, restores authored parameter defaults **after Fade but before ParameterStore/Expression/Blink**. HasUpdateController is explicit to prevent a second LateUpdate from undoing blink/expression output.
- `VNLive2DSampleReview`: creates the isolated review scene via Editor API, runs Play checks, captures 2.5K frames and exits with the result marker.

Expression asset names may end in `.exp3`; the bridge accepts the stem. Neutral uses an authored normal expression when supplied. If absent, it creates a per-instance default expression for the parameters referenced by the model's expressions, without mutating the shared asset. Setting index -1 alone was insufficient to restore this sample; earlier failed runs are retained. Owned expression data is released on destruction.

`prepare_live2d_review.py` unpacks a hash-checked original package into a fresh isolated target. `prepare_live2d_offline.py` records the offline fallback setup. These setup scripts were assembled from the successful operations; fresh end-to-end recreation has not been separately accepted. Do not rerun the pristine extractor over the compatibility-patched target.

## Remaining production work

1. Produce 嘉颖徐 layered PSD, repaired occluded parts, editable cmo3, moc3/model3 and expression exports. Her young master PNG is still a flat candidate, not a rigged model.
2. Resolve normal UPM import and adopt only required SDK runtime assets into the game; preserve licences and isolate official samples from release content.
3. Implement UI Toolkit portrait presentation through per-slot transparent rendering, voice-speaker binding, reactions/standing positions, resource lifetime and PNG fallback. The evaluation bridge is not yet connected to VNManager.
4. Validate 嘉颖徐 in the actual VN at 2560×1440 with existing characters, bookmarks and seek. Then build 岁月 with actual no-tablet/tablet arm poses selected from VNPortraitStoryStage.
5. Complete Windows Player and Android tablet acceptance. No such build/device evidence is supplied here.


## 灯里 A/B 预览画质（2026-11-27）

灯里两套 Cubism 图集由 Cubism 导入流程管理。自动与手动资源 Sprite 导入工具均跳过这两套图集，以保留无压缩、MipMap 和三线性采样，避免重新导入时回到点采样。原始立绘为 887×1774，2048 图集在抽查部件上的打包比例为 1，源画细节决定可放大的上限。

A/B 开发预览使用 `Library/DengliLive2DReview/quality-repair/Dengli_画面精度与白线修复.psd2live` 导出的 MOC 和图集。保留原画、原冻结包、语音曲线和表情数据。此版清理下巴及肩部材质切边，从同一原画恢复部分断开的细发丝。Cubism Core 比较了 36 组口型、转头与眼开度组合，原有 54 个 drawable 的顶点和不透明度一致。素材与 436×654 槽位预览前后图、验证数据见 `Library/DengliLive2DReview/quality-repair/`。新一轮 Unity Play 因同一工作区已有编辑器占用而待验证。

退回后的三处返修使用独立源工程 `Library/DengliLive2DReview/quality-repair/round2/Dengli_三处边缘返修_清残边.psd2live`，清理下巴轮廓、颈层伸到衣领的补底、侧发上粘附的肤色残片与画面左眼附近切边。只替换 A/B 模型与贴图，48 组 Cubism Core 对照中所有 drawable 的顶点和不透明度完全一致。实尺寸对照见 `round2/436x654_返修姿势.png`。

独立补底版使用 `Library/DengliLive2DReview/quality-repair/uncovered-layers/Dengli_三处独立补底版.psd2live`。下巴颈部、发束下的衣领、画面左眼外角有各自的补底 ArtMesh，分别继承相邻脖子、躯干和脸底的变形。补底仅补连续表面，原画和 A/B 动作可回退。Cubism Core 验证 48 个组合中原有 55 个 ArtMesh 的顶点及不透明度不变。补底单层与合成证据见 `独立补底_三处对照.png`；眼角上层细残线仍需实尺寸复查。

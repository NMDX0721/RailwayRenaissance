# 浅川灯里 Live2D 对白开发预览

负责人是 Antigravity。请在 VN 真实对白路径把浅川灯里（角色 ID `akari`）接入开发预览，保持发布默认关闭和现有 PNG 回退。保留既有立绘槽位、站位、变焦和对话逻辑。岁月模型、资源及行为维持原状。

冻结运行包位于 `Assets/Resources/VNPortraits/Dengli/`，入口 `dengli.model3.json`。MOC SHA-256 为 `fd7f20c99aec791704427a1781551cd466ae229cc1dce9cb886ac4d2b63bbaf7`。源工程为 `Library/DengliLive2DReview/Dengli_VN_实尺寸冻结版.psd2live`。请先确认 Unity 实际实例化的是新版 MOC（50 个 drawable，包含 `ArtMeshImage_3`），以排除旧 prefab 或导入缓存。资源与记录均在当前共享工作区。

Codex 按 `akari` 的 436×654 逻辑槽位导出了 6.4 秒、60 fps 待机，逐帧复查约 2.917–3.250 秒的眨眼。Cubism Core 对 385 个采样点比对同头姿下的眉毛位置及不透明度，差值为零。嘴部在 `ParamMouthOpenY=0.145` 已完全交由新开口层，微张、全张及四个表情均有实尺寸预览。预览证据放在 `Library/DengliLive2DReview` 下的 `dengli-idle-vn-size.mp4`、`vn-size-blink-frames/`、`vn-size-candidate/`、`vn-size-core-replay.json`。

## Unity Play 验收

- 用真实对白与 VN 布局进入 Play，报告实际 Game View 分辨率和当时角色槽位像素尺寸，保存原尺寸截图或短录像。至少记录完整 6.4 秒待机、闭合过渡、微张和全张，以及常态、微笑、认真、应答切换。确认单纯眨眼眉毛不动，近闭合没有灰影、下唇没有重影或可见缝。
- 已保留完整口型行程。如 Unity 实测仍有重影，记录首个复现值和实尺寸截图，与 Codex 确认后再按用户授权设置对白口型上限。
- 发际接缝先按实尺寸记录。需要调整时先核对实际头转幅度，补绘留待最后。保留原 PNG。
- 回执请列出实际接线文件、编译和运行日志、截图目录及未通过项，并明确预览旗标关闭时的 PNG 回退是否实测。

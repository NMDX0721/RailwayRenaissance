# Cubism Java Bridge 验证

2026-11-15 眼部操作：`window_action.ps1` 在每次鼠标/键盘输入前核对 FREE 编辑器 PID，并把调用线程与前台及目标窗口输入线程短暂关联；支持点击、右键、悬停、有限滚动和截图。用悬停提示确认了参数面板“新增3个键”按钮。已在 `../suiyue_cubism_head_import/suiyue_head_prototype.cmo3` 给两侧虹膜、眼白建立开闭关键值并导出独立的 blink moc3。目标选择、0/1 透明度和隔离 Unity Play 的往返画面均有读回，详见[岁月样机记录](../suiyue_cubism_head_import/README.md)。本目录是过程截图；中途误选角度 X 的关键点和右上眼睑透明度均已撤销，最终 cmo3 与 Unity 导出验证为准。

启用编辑器附带的官方 Java Access Bridge 后，已正常重启 Cubism 5.3.05 beta1，并通过控件动作选择 FREE 模式。`../cubism_jab_probe.py` 默认只读枚举当前 Cubism 进程的窗口、控件、边界、状态和可用动作。显式传入窗口、控件路径和预期名称时，脚本重新匹配控件后才能调用其公开动作。

已验证启动模式选择、欢迎提示确认和打开文件菜单。打开文件会阻塞当前动作调用，临时建立的第二个桥接客户端无法在此时完成连接，故尚未自动填写文件名。此前探测时已正常取消文件选择器；当时 PSD 导入和眼部绑定仍待验证。

接口依据为 [Oracle Java Access Bridge API](https://docs.oracle.com/en/java/javase/17/access/java-access-bridge-api.html) 和 OpenJDK 17 的公开 ABI。当前脚本按已观察的中文控件标签校验，界面语言变化后需重新读取控件树。结果见 `restart_result.json`。

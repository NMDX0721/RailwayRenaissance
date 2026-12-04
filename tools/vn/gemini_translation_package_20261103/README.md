# Gemini翻译任务包

ja/与en/各有十章序章模板。批量翻译尚未执行。

请按[VN多语言协议](../../../docs/for-ai/VN_LOCALIZATION.md)的“给Gemini的工作包”操作：填写每条text与segments[].text，保留源文、key、sourceHash及分段；译文连接一致后再标ready。人名读音、术语或情节有疑问保留draft，另列问题。字幕不要夹入TTS标签。

回传同名文件，使用tools/vn/translation_package.py验证。资源目录、批量导出及运行样例说明见协议文件。

# Freefall Windows v0.2.0 · Windows x64

[Portable ZIP / 下载便携版](https://github.com/wuhene/freefall-windows/releases/download/v0.2.0/Freefall-Windows-x64-v0.2.0.zip) · [SHA-256](https://github.com/wuhene/freefall-windows/releases/download/v0.2.0/SHA256SUMS)

## English

Extract the whole ZIP and run **FreefallDesk.exe**. The unsigned package includes Python and the [Freefall v0.2.0 runtime](https://github.com/walidboulanouar/freefall/releases/tag/v0.2.0). This is a separate community release.

- **Desktop control** starts without a target-app picker. It can move the pointer, click, type, scroll and use keyboard shortcuts across apps on the primary display. Enter sends now. Shift + Enter inserts a line break.
- **Ask screen** answers questions in a floating window without sending input. **Preview** shows plans only.
- **Ctrl + Alt + Space** listens for one request. Hands-free uses local Windows dictation with “Hey Freefall”. Optional No wake word lets recognized nearby speech submit requests directly. Both are off at startup. A compatible Windows speech recognizer is required.
- **Stop** or press **Esc twice** to interrupt. Some sensitive actions and Enter key injection require approval. Previously executed actions cannot be undone by Stop.

Desktop control is the initial mode. The selected model may receive screen images and transcribed requests. Close private content first. Supervise actions and use Ask screen when you only need information. Do not use unattended around other people. Some protected windows and keyboard shortcuts are unsupported.

## 简体中文

完整解压后运行 **FreefallDesk.exe**。便携版未签名，已内置 Python 和 [Freefall 上游运行组件](https://github.com/walidboulanouar/freefall)。本项目由社区独立维护。

- **桌面接管**移除了目标应用选择。主屏幕上可跨应用移动指针、点击、输入、滚动和使用快捷键。回车直接发送，Shift + 回车换行。
- **屏幕问答**只读，答案显示在悬浮窗。**预览模式**只显示计划。
- **Ctrl + Alt + Space** 说一句话。开启“全接入”后，在本机持续听写，说“小助手”加指令。另选“免唤醒”后，旁人的语音也可能直接触发任务。两项默认关闭，需安装 Windows 语音识别语言包。
- 点击**停止**或**连按两次 Esc** 中断任务。部分敏感操作和向其他应用发送回车需要确认。已执行的操作不会回滚。

初始模式为桌面接管。模型可能收到主屏幕画面和转写后的请求，请先关闭隐私内容。建议全程观察，仅需了解画面时选择屏幕问答。部分受保护窗口和快捷键不支持。

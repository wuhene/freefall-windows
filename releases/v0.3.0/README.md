# Freefall Windows v0.3.0

Extract the entire Windows x64 ZIP and open FreefallDesk.exe. The binary is unsigned. Verify SHA256SUMS before running.

- Check **Live session** and send a message. Freefall v0.3.0 handles native Windows capture, local WebSocket transport, frame filtering and input. Stop or double Esc ends the session and unlocks model selection.
- DeepSeek Harness reuses one SDK process. Screenshots are sent on demand during tasks. Windows transcribes speech locally.
- Gemini Live streams changed screen frames to Gemini until stopped. This may incur charges. Requires a Gemini API key.
- Desktop control can click and type across apps. Use Ask screen for read-only use. The native client blocks requests requiring extra confirmation.
- Tested with DeepSeek Harness on synthetic screens and simulated input. Gemini Live was not tested with a paid account.

## 简体中文

请完整解压 Windows x64 便携包，核对 SHA256SUMS 后启动 FreefallDesk.exe。客户端未签名。

- 勾选「实时会话」后发送消息。复用 Freefall v0.3.0 原生 Windows 采集、本地 WebSocket、画面变化检测和输入。点停止或连按两次 Esc 结束会话并解锁模型切换。
- DeepSeek Harness 复用同一个 SDK 进程，任务期间按需发送画面。语音由 Windows 本地转写。
- Gemini Live 需要 Gemini API Key，持续发送变化画面直到停止，可能产生费用。
- 桌面接管可以跨应用点击和输入。仅需问答时可选「屏幕问答」。原生客户端拦截需要额外确认的操作。
- 使用 DSH、合成画面和模拟输入进行测试。未通过 Gemini 账号进行联网测试。

Based on / 基于 [walidboulanouar/freefall](https://github.com/walidboulanouar/freefall/tree/v0.3.0).

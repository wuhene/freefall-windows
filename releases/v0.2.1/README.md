# Freefall Windows v0.2.1 · Windows x64

[Download ZIP / 下载便携版](https://github.com/wuhene/freefall-windows/releases/download/v0.2.1/Freefall-Windows-x64-v0.2.1.zip) · [SHA-256](https://github.com/wuhene/freefall-windows/releases/download/v0.2.1/SHA256SUMS)

## English

Extract the entire ZIP and run FreefallDesk.exe. This unsigned Windows build uses [Freefall v0.2.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.2.0).

- Desktop control sends the primary screenshot and request to the selected model first, including requests to launch apps. The model chooses whether to answer, clarify, launch a named program or request desktop interaction. There are no keyword shortcuts in this route.
- The main window stays visible for questions. A desktop action minimizes it and takes a fresh screenshot before planning. This adds a model request for actions.
- Harness retries a malformed tool response once. Repeated tool markup fails the task without executing it or displaying it as an answer.

Use Ask screen to guarantee read-only behavior. Double Esc interrupts the task and microphone. Full desktop images may contain sensitive data.

## 简体中文

解压整个 ZIP 后运行 FreefallDesk.exe。本版未签名，基于上游 Freefall v0.2.0。

- 桌面接管时，包括启动应用在内的请求会先连同主屏幕截图提交给所选模型，由模型判断该回答、追问、启动应用还是操作桌面。已移除本地关键词分流。
- 问答时不再自动最小化。模型选择操作桌面后，窗口才会最小化并重新截屏规划。操作类任务会多一次模型请求。
- Harness 返回工具标记时自动重试一次，再次返回无效内容则报告失败，不执行、不当成答案。

仅需了解画面时请选择只读的“屏幕问答”。连按两次 Esc 中断任务和监听。请注意主屏幕截图可能含有隐私信息。

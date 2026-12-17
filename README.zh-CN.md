# Freefall Windows

[English](README.md) · **简体中文** · [下载 Windows x64 便携版](https://github.com/wuhene/freefall-windows/releases/latest) · [版本记录](releases/README.md)

**用语音或文字操控 Windows 桌面。** 直接询问当前屏幕内容，或让模型跨应用点击、输入、滚动和使用快捷键，无需指定目标应用。

本项目是基于 **[walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)** 开发的非官方 Windows 图形客户端。感谢上游作者和贡献者提供屏幕捕获、Windows 输入、任务规划与模型适配能力。本仓库独立维护 WPF 界面、账号接入、模型配置、应用启动、语言切换和便携版打包。

![Windows 操控模式与 DeepSeek Harness](preview-zh.png)

## 下载与运行

1. 打开 [GitHub Releases](https://github.com/wuhene/freefall-windows/releases/latest)，在 Assets 里下载 **Freefall-Windows-x64-v0.3.3.zip**。GitHub 自动生成的 Source code 是源码包，需要自行编译。
2. 使用 PowerShell 的 `Get-FileHash` 核对发布页的 **SHA256SUMS**。客户端未签名，Windows 可能提示未知发布者。
3. 将整个 ZIP 解压到较短的可写路径，双击 **FreefallDesk.exe**。保留同目录下的文件和子目录。已内置 Freefall 运行组件和 Python。
4. 初次体验可选择“离线演示”，点击“开始预览”。该模式使用模拟画面，无需账号、联网或共享屏幕。

右上角可以切换简体中文和 English。软件会记住语言偏好，已有日志和模型回复保留原文。

## 连续追问

窗口在内存中保留最近六轮请求、简短回答、已核实的应用名和任务状态。普通模式和实时模式都会把这些文字发给当前模型，停止或失败后也能追问。历史中不包含截图和操作日志。点「新对话」可清空本地上下文并断开空闲的实时会话。关闭客户端，或使用其他服务商、模型或接口地址发送消息时，上下文会重置。Gemini Live 使用自身会话上下文。

## 实时会话

勾选「实时会话」后发送第一条消息。Freefall 原生 Windows 客户端每秒采集约一帧主屏幕画面，通过经过身份校验的本机 WebSocket 传给上游 Hub。LiveAgent 会过滤静止画面。点击「停止」或连按两次 Esc 结束采集，即可切换模型。未勾选时每次任务结束都会断开。

- **DeepSeek Harness 和其他图文模型**在提问或执行操作时按需接收画面。空闲时画面留在本机。DSH 复用同一 SDK 进程，每次独立请求，不会持续接收视频或麦克风原始音频。
- **Gemini Live** 使用上游实时连接。填写 Gemini 密钥，勾选实时会话并发送首条消息后，空闲期间变化的画面也可能发送给 Gemini 并产生费用。两种方式均使用 Windows 本地语音转写。

## 发送与操控

输入框按 **Enter** 直接发送，**Shift + Enter** 换行。发送后从截图中排除主窗口。仅当模型决定操作桌面时，窗口才会最小化并重新截屏。回答显示在屏幕悬浮窗中，点 **Freefall ↗** 返回主窗口。

| 模式 | 行为 |
| --- | --- |
| 桌面接管（初始模式） | 在主屏幕跨应用移动指针、点击、输入、滚动、使用快捷键。模型结合请求和画面决定回答、追问、启动应用或操控桌面。 |
| 屏幕问答 | 发送一张主屏幕截图和问题，只展示答案，不向桌面发送输入。 |
| 预览模式 | 只列出操作计划，不执行。 |

模型可以根据画面和应用信息选择任务栏按钮、开始菜单快捷方式或桌面导航。组合任务在切换应用后检查前台窗口，再读取新画面。快捷方式须指向无参数的本地 EXE。部分系统工具、管理员窗口和手势不支持。

**连按两次 Esc 或点击停止**可中断任务。「桌面接管」中的「自主执行」允许模型直接发送、删除、提交和关闭窗口，无需逐步确认。开关默认关闭，选择会保存在本机。Freefall 的禁止规则和 Windows 权限仍有效。已完成的动作不会回滚。模型可能误判意图，仅需了解屏幕时请选“屏幕问答”。

## 语音

- **按键说话**或 **Ctrl + Alt + Space** 听取一句话并自动提交。需要麦克风权限和 Windows 语音识别语言包。
- **全接入**持续在本机听写，并显示转写结果。说“小助手”加问题或指令，例如“小助手，屏幕上是什么”。普通环境对话仅在本机转写。
- **免唤醒**需要单独勾选。识别到的旁人语音也可能直接提交任务、发送屏幕并触发操作，请在私人环境使用。
- 连按两次 Esc 可停止监听。全接入和免唤醒在启动时默认关闭。应用不保存原始录音，提交的文字可能出现在活动记录和模型请求中。

## 模型与推理强度

| 服务商 | 设置 |
| --- | --- |
| ChatGPT · Codex | 先在本机登录。优先使用签名有效的桌面版 CLI，找不到时尝试默认 npm 安装路径。点击“测试连接”刷新账号可见模型及各自的推理档位。 |
| DeepSeek Harness | 单独安装并登录 Windows 版 Harness。使用本机账号和支持图片的 `deepseek-flash`，无需填写 API Key。提供模型默认、关闭、低、高和最大档位。已测试 0.3.0-rc.3。 |
| DeepSeek API | 单独填写 API Key。上游 Flash 适配器默认关闭思考以缩短等待。 |
| OpenAI、Anthropic、Gemini、OpenRouter | 填写视觉模型 ID、API Key 和对应的 Base URL。 |
| 自定义 OpenAI 兼容接口、Ollama | 使用 Chat Completions 接口，地址需包含 API 路径前缀，例如 `http://localhost:11434/v1`。远程地址使用 HTTPS。 |

切换服务商前点击“保存设置”。编辑 Base URL 会清空密钥。较高推理档位可能导致任务超时。Harness 与 API 连接测试会发送简短文本，可能消耗额度。

## 隐私

- 所选服务商可能收到主屏幕画面和任务文字。请先关闭隐私内容。语音识别和模型都可能出错，操控期间请留意实际操作。
- Harness 可能在本机保留会话和图片。接入时禁用其原生工具和 MCP，拒绝来自 Harness 的工具审批请求。由 Freefall 的桌面模块执行操作。
- 使用 Windows 当前用户的 DPAPI 加密保存配置。退出软件后删除 `%LOCALAPPDATA%\FreefallDesk` 下的 `profiles.dat` 和 `language.txt` 可重置本客户端，不会清除服务商的登录状态。

## 自行构建

在 Windows x64、Git、Rust 和 Cargo、PowerShell 和 .NET Framework 4.x WPF 编译环境下，从仓库根目录执行：

```powershell
.\package.ps1 -Version v0.3.3
```

脚本下载并校验上游 MSI，提取运行组件、从固定版本上游源码编译原生客户端、编译界面、运行离线测试，最后将 ZIP 和 SHA-256 校验值写入 `dist\v0.3.3`。可用 `-Msi <路径>` 指定已有安装包。重复构建时请使用新的目标目录。

## 来源与许可

便携版沿用 [Freefall v0.3.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.0) 的 Windows 运行组件，本项目单独维护版本号。详见 [MIT 许可证](LICENSE) 和 [来源声明](NOTICE.md)。

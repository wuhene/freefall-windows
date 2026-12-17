# Freefall Windows

[English](README.md) · **简体中文** · [下载 Windows x64 便携版](https://github.com/wuhene/freefall-windows/releases/latest) · [版本记录](releases/README.md)

**用自然语言操控 Windows 应用。** 输入“打开飞书”启动本机应用，或选择一个已打开的应用，让视觉模型根据界面内容点击按钮、填写文本。默认进入预览模式，便于先检查计划。

本项目是基于 **[walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)** 开发的非官方 Windows 图形客户端。感谢上游作者和贡献者提供屏幕捕获、Windows 输入、任务规划与模型适配能力。本仓库独立维护 WPF 界面、账号接入、模型配置、应用启动、语言切换和便携版打包。

![Windows 操控模式与 DeepSeek Harness](preview-zh.png)

## 下载与运行

1. 打开 [GitHub Releases](https://github.com/wuhene/freefall-windows/releases/latest)，在 Assets 里下载 **Freefall-Windows-x64-v0.1.0.zip**。GitHub 自动生成的 Source code 是源码包，需要自行编译。
2. 使用 PowerShell 的 `Get-FileHash` 核对发布页的 **SHA256SUMS**。客户端未签名，Windows 可能提示未知发布者。
3. 将整个 ZIP 解压到较短的可写路径，双击 **FreefallDesk.exe**。保留同目录下的文件和子目录。已内置 Freefall 运行组件和 Python。
4. 初次体验可选择“离线演示”，点击“开始预览”。该模式使用模拟画面，无需账号、联网或共享屏幕。

右上角可以切换简体中文和 English。软件会记住语言偏好，已有日志和模型回复保留原文。

## 预览与操控

| 目标 | 操作 |
| --- | --- |
| 查看计划 | 选择“预览模式”，指定应用或整个主屏幕，输入任务，按 Ctrl + Enter。确认共享范围后，活动记录会显示操作计划，不执行点击或输入。 |
| 启动本机应用 | 切换到“操控模式”，输入“打开飞书”等指令，确认可执行文件路径。本地启动要求名称与开始菜单快捷方式一致，仅支持指向本地 EXE 且无附加参数的快捷方式，不发送画面。 |
| 实际点击和输入 | 选择“操控模式”和已打开的目标应用，例如要求“在姓名栏输入张三”。核对目标和服务商后确认执行。 |
| 中断任务 | 点击“停止”或连按两次 Esc。已经执行的操作不会自动撤销。 |

**操控范围限定在单个可见应用。** 底层使用上游 Windows 后台输入。部分自绘控件、管理员权限窗口或不接受后台输入的应用可能无法操作。同名程序有多个窗口时，底层绑定第一个匹配的可见进程。需要额外审批的指令默认拒绝。暂不支持全桌面接管和语音输入。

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

- 黄色边框表示正在采集画面。任务、画面和界面文本可能发送给所选服务商。全屏共享可能包含其他窗口和历史日志，建议优先选择单个应用。
- Harness 可能在本机保留会话和图片。接入时禁用其原生工具和 MCP，拒绝来自 Harness 的工具审批请求。由 Freefall 执行目标应用内的操作。
- 使用 Windows 当前用户的 DPAPI 加密保存配置。退出软件后删除 `%LOCALAPPDATA%\FreefallDesk` 下的 `profiles.dat` 和 `language.txt` 可重置本客户端，不会清除服务商的登录状态。

## 自行构建

在 Windows x64、PowerShell 和 .NET Framework 4.x WPF 编译环境下，从仓库根目录执行：

```powershell
.\package.ps1 -Version v0.1.0
```

脚本下载并校验上游 MSI，提取运行组件、编译界面、运行离线测试，最后将 ZIP 和 SHA-256 校验值写入 `dist\v0.1.0`。可用 `-Msi <路径>` 指定已有安装包。重复构建时请使用新的目标目录。

## 来源与许可

便携版沿用 [Freefall v0.2.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.2.0) 的 Windows 运行组件，本项目单独维护版本号。详见 [MIT 许可证](LICENSE) 和 [来源声明](NOTICE.md)。

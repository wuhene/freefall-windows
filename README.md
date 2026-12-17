# Freefall Windows

**English** · [简体中文](README.zh-CN.md) · [Download for Windows x64](https://github.com/wuhene/freefall-windows/releases/latest) · [Release notes](releases/README.md)

An unofficial Windows desktop client based on **[walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)**. Thank you to the Freefall authors and contributors for the screen capture client, planning engine and provider adapters. This project adds a bilingual WPF interface, model profiles, local account integration and portable Windows builds.

**Control Windows apps with natural language.** Launch an installed program by name or let a vision model click controls and enter text in a visible application. Start in Preview to inspect a plan without sending any input.

![Windows app control with DeepSeek Harness and reasoning settings](preview-en.png)

## Try it in a minute

1. Download **Freefall-Windows-x64-v0.1.0.zip** from [Releases](https://github.com/wuhene/freefall-windows/releases/latest). Choose the portable ZIP under Assets. GitHub's source archives require a build.
2. Compare the SHA-256 with the release's **SHA256SUMS**. The desktop executable is unsigned. Extract the complete archive to a short writable path on Windows x64, then open **FreefallDesk.exe**. Keep the adjacent files together. The ZIP includes the Freefall runtime and Python.
3. Choose **Offline demo** and click **Run preview**. The Activity pane shows scripted steps using a synthetic screen. This mode needs no account, screen sharing or network.
4. For a real preview, select a provider and a vision model. Choose a visible application or the primary display, enter a task and press **Ctrl + Enter**. Review the destination before confirming. A yellow border indicates capture. Follow the plan in Activity. Click **Stop** or press Esc twice to interrupt.

## Control an application

Choose **Control app** in the top right. This setting resets to Preview on startup.

- **Launch a program** by entering `Open AppName` with its exact Start menu shortcut name. Check the executable path before confirming. This local action only supports shortcuts to local executables without arguments. No screenshot or model request is needed.
- **Click and type** by choosing an open application under **Target app**, entering a task such as “Type hello into the Name field”, and confirming the target and provider. This uses Freefall's native background input. The application must have a visible window and support the requested UI actions. If multiple windows share the same executable, the native client binds to the first matching process.
- **Interrupt** with Stop or two presses of Esc. Completed actions are not undone. Commands requiring additional approval are denied. No unrestricted desktop control or voice input is included.

Use the top-right language selector to switch between English and 简体中文. The app remembers this choice. Existing log lines and model responses keep their original language.

## Providers

| Selection | Setup |
| --- | --- |
| ChatGPT · Codex | Sign in locally. The app prefers the signed desktop CLI, then the default Windows x64 npm installation. **Test** refreshes the visible models and reasoning levels reported by the CLI. |
| DeepSeek Harness | Sign in to the separately installed Windows app. The signed Harness SDK runtime uses the `deepseek-account` route with `deepseek-flash` for screenshots. Choose model default, off, low, high or max. Tested with Harness 0.3.0-rc.3. |
| DeepSeek API | Enter a DeepSeek API key separately. The upstream Flash adapter disables thinking for faster previews. |
| OpenAI, Anthropic, Gemini, OpenRouter | Enter a supported vision model ID, API key and API base URL. |
| OpenAI compatible, Ollama | Enter a Chat Completions base URL including its API prefix, e.g. `http://localhost:11434/v1`. Use HTTPS for remote hosts. |

Save edits before switching profiles. Editing an endpoint clears its key. Codex levels depend on the selected model. Higher reasoning can exceed the preview timeout. Harness and API connection tests send short text prompts and may use quota.

## Privacy

- Tasks can include screen images and application UI text. Full display sharing may include other windows and earlier Activity entries. Prefer a single application where possible.
- Harness may retain sessions and images locally. The integration requests an empty native tool allowlist, disables MCP and rejects runtime action requests. Local sign-in does not imply offline inference.
- Windows DPAPI protects saved profiles for the current Windows account. To reset this app, close it and remove `profiles.dat` and `language.txt` from `%LOCALAPPDATA%\FreefallDesk`. This leaves provider logins intact.

## Build from source

Use Windows x64, PowerShell and the .NET Framework 4.x WPF compiler. From the repository root, run:

```powershell
.\package.ps1 -Version v0.1.0
```

This verifies and extracts the pinned upstream MSI, builds the GUI, runs offline tests and writes the portable ZIP plus SHA-256 to `dist\v0.1.0`. Supply `-Msi <path>` to use an existing MSI. Use a fresh destination for each build. See [version history](releases/README.md).

## Credits and license

[Freefall v0.2.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.2.0) supplies the bundled Windows runtime. This project has its own version numbers and release process. See the original [MIT license](LICENSE) and [attribution](NOTICE.md).

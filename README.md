# Freefall Windows

**English** · [简体中文](README.zh-CN.md) · [Download for Windows x64](https://github.com/wuhene/freefall-windows/releases/latest) · [Release notes](releases/README.md)

An unofficial Windows desktop client based on **[walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)**. Thank you to the Freefall authors and contributors for the screen capture client, planning engine and provider adapters. This project adds a bilingual WPF interface, model profiles, local account integration and portable Windows builds.

**Talk to your Windows desktop.** Ask what is on the screen, launch a program, or let a vision model use the mouse and keyboard across apps. No target application is required.

![Freefall Windows with desktop control, voice options and DeepSeek Harness](preview-en.png)

The floating answer appears above your desktop. The screenshots show the English UI with sample content.

![Floating answer for a sample image](answer-en.png)

## Quick start

1. Download **Freefall-Windows-x64-v0.3.3.zip** under [Release assets](https://github.com/wuhene/freefall-windows/releases/latest). The GitHub source archives require a build.
2. Verify its SHA-256 against **SHA256SUMS**. The app is unsigned. Extract the whole ZIP to a short writable path on Windows x64. Open **FreefallDesk.exe**. The ZIP includes Python and the Freefall runtime.
3. Select a provider. Try **Offline demo** for a simulated plan with no screen capture. Switch back to a real model and select the desired mode. The language menu switches between English and Simplified Chinese.
4. Enter a task and press **Enter** to send. Use **Shift + Enter** for a new line. The app excludes its window from capture. It minimizes only if the model requests desktop input, then captures a fresh frame. Results appear in a floating panel. **Freefall ↗** returns to the main window.

## Follow-ups

The window keeps up to six recent requests, short replies, verified app names and task outcomes in memory. Follow-ups use this text even after Stop or a failed task. No screenshots or action logs are added to this history. The selected model receives the context on subsequent requests, including in single-task mode. **New chat** clears local context and ends an idle live session. Closing the app or sending to a different provider, model or endpoint resets the context. Gemini Live uses its own session context.

## Live session

Check **Live session** and send a message. The native Freefall Windows client captures the primary screen about once a second and streams frames over an authenticated loopback WebSocket to Freefall's Hub. LiveAgent filters unchanged frames. **Stop** or double Esc ends capture and unlocks model selection. With the box cleared, the session ends after one task.

- **DeepSeek Harness and other image models** receive images during requests and follow-up actions. Idle capture stays local. Harness reuses the SDK process with separate requests. It does not continuously receive video or raw microphone audio.
- **Gemini Live** uses the upstream realtime connection. Changed frames can go to Gemini even between questions and incur charges. Enter a Gemini key, check Live session, and send the first message. Speech uses Windows dictation in both cases.

## Modes

| Mode | Behavior |
| --- | --- |
| Desktop control (initial) | Can move the pointer, click, type, scroll and send shortcuts across apps on the primary display. The model sees the request and screenshot and chooses whether to answer, clarify, launch an app or act. |
| Ask screen | Sends one screen image and your question to the selected model. No input is posted, even if the response contains commands. |
| Preview | Shows planned commands in Activity without executing them. |

When you name an app, the model can choose its taskbar button, a local shortcut, or desktop navigation. The client verifies the foreground app before continuing a combined launch and read request. For a local launch, include the exact Start menu shortcut name in your request. Only local executables with no shortcut arguments are eligible. The model sees the initial screenshot even for a local launch. Some system tools, elevated windows and input gestures are unsupported.

**Double Esc or Stop** interrupts a task. **Auto-approve** in Desktop control lets the model directly send, delete, submit and close without per-action confirmation. This option is saved locally and off by default. Freefall deny rules and Windows permissions still apply. Changes already made are not rolled back. Supervise control sessions. The model can misinterpret intent. Choose **Ask screen** for guaranteed read-only answers.

## Voice

- **Speak** or **Ctrl + Alt + Space** listens for a single request and submits it automatically. Requires an installed Windows dictation recognizer and microphone access.
- **Hands-free** keeps the microphone active and displays local captions. Say “Hey Freefall” followed by a request, or “小助手” with a Chinese recognizer. Other speech remains local in this mode.
- **No wake word** is a separate opt-in. Recognized nearby speech can send your screen and start actions without further confirmation. Use only in a private setting. Both microphone options reset to off at launch.
- Double Esc stops listening. The app doesn't save raw microphone audio. Submitted transcripts can appear in model requests and activity history.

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

- The selected provider can receive the primary display, including private windows. Close sensitive content before sending. Speech recognition and model output can be incorrect.
- Harness may retain sessions and images locally. The integration requests an empty native tool allowlist, disables MCP and rejects runtime action requests. Local sign-in does not imply offline inference.
- Windows DPAPI protects saved profiles for the current Windows account. To reset this app, close it and remove `profiles.dat` and `language.txt` from `%LOCALAPPDATA%\FreefallDesk`. This leaves provider logins intact.

## Build from source

Use Windows x64, Git, Rust with Cargo, PowerShell and the .NET Framework 4.x WPF compiler. From the repository root, run:

```powershell
.\package.ps1 -Version v0.3.3
```

This verifies and extracts the pinned upstream MSI, builds the native adapter from pinned Freefall sources and the GUI, runs offline tests and writes the portable ZIP plus SHA-256 to `dist\v0.3.3`. Supply `-Msi <path>` to use an existing MSI. Use a fresh destination for each build. See [version history](releases/README.md).

## Credits and license

[Freefall v0.3.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.0) supplies the bundled Windows runtime. This project has its own version numbers and release process. See the original [MIT license](LICENSE) and [attribution](NOTICE.md).

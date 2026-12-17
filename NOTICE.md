# Attribution / 项目来源

Freefall Windows is an independent Windows desktop front end maintained by [wuhene](https://github.com/wuhene). It is based on [walidboulanouar/freefall](https://github.com/walidboulanouar/freefall), copyright © 2026 Freefall contributors, distributed under the MIT License.

The portable ZIP redistributes the runtime from [Freefall v0.3.0 for Windows x64](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.0). The original Windows executable, Python brain and accompanying license files are included. See LICENSE.txt, brain/python/LICENSE.txt and the dependency notices in the runtime. The upstream MSI SHA-256 is `3d8e58fe9de50db96f83176f8855cac56ed002b3a0c885660820832f03c96da9`.

This project supplies the WPF interface, provider selection, account integration, local settings, language switching and portable packaging. Codex and DeepSeek Harness are separately installed applications. This project is not endorsed by or affiliated with the upstream maintainers, OpenAI or DeepSeek.

本项目由 wuhene 独立维护，基于 [walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)。便携版沿用上游 v0.3.0 的 Windows 客户端、Python 后端及许可证。感谢 Freefall 原作者和贡献者。这里新增的是 Windows 图形界面、账号接入、模型与推理强度设置、语言切换和便携打包。Codex 与 DeepSeek Harness 需另行安装。本项目为社区作品，与上游及模型服务商没有官方隶属关系。

The freefall-session.exe entry point links Freefall's Rust Windows, client-core and protocol crates at [8fc22dd](https://github.com/walidboulanouar/freefall/tree/8fc22dd0255aebf05d1aa777dd2920ebdcdd472a/clients). Freefall's Python Hub, Session and LiveAgent come from the pinned MSI. The WPF lifecycle adapter and Harness integration are maintained here.

# Freefall Windows v0.3.1

Verify SHA256SUMS, extract the full unsigned Windows x64 ZIP and run FreefallDesk.exe.

- The model can choose a Windows taskbar button, a shortcut or desktop navigation. Multi-step requests continue with a fresh frame after window activation.
- Desktop control now offers **Auto-approve**. This saved, opt-in setting allows actions including sending, deleting and closing without additional confirmation. Stop or double Esc interrupts the session. Windows permissions and Freefall deny rules still apply.
- Ask screen and Preview remain read-only. A blocked command no longer triggers a misleading installation warning.
- Tested with DeepSeek Harness and simulated input. Supervise real tasks.

## 简体中文

核对 SHA256SUMS 后完整解压 Windows x64 便携包，打开 FreefallDesk.exe。客户端未签名。

- 模型可选择任务栏按钮、快捷方式或桌面导航。切换到目标应用后会重新读屏，继续完成组合任务。
- 桌面接管新增「自主执行」，默认关闭，本机记住选择。开启后模型可直接发送、删除或关闭窗口。点击停止或连按两次 Esc 中断。Windows 权限和 Freefall 的禁止规则仍有效。
- 问答和预览仍只读。修复命令被拦截后误报安装错误的问题。
- 已用 DeepSeek Harness 和模拟输入测试，实际操作时请留意屏幕。

Based on / 基于 [walidboulanouar/freefall](https://github.com/walidboulanouar/freefall/tree/v0.3.0).

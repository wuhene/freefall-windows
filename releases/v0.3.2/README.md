# Freefall Windows v0.3.2

Verify SHA256SUMS, extract the unsigned ZIP, then start FreefallDesk.exe.

- Activity shows the effective Auto-approve state for each desktop control task. New profiles start with it off. The choice is saved locally. With it on, actions such as sending or deleting can run without confirmation.
- After activating an app, wait for two new frames and verify the foreground again. Harness receives the verified app name on its first planning turn to avoid repeating the switch.
- Double Esc or Stop interrupts the session. Windows permissions and Freefall deny rules still apply.

## 简体中文

核实 SHA256SUMS 后，完整解压未签名的便携包，打开 FreefallDesk.exe。

- 桌面接管时，活动记录显示当前会话的实际自主执行状态。首次使用默认关闭，勾选后在本机记住。开启后模型可以直接发送或删除，无需逐步确认。
- 切换应用后等待两帧，再次核实前台窗口。首次规划时告知 DSH 已切换到的应用，减少重复切窗。
- 连按两次 Esc 或点击停止可中断会话。Windows 权限和 Freefall 禁止规则仍有效。

Based on / 基于 [walidboulanouar/freefall](https://github.com/walidboulanouar/freefall/tree/v0.3.0).

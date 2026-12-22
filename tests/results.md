# Beta 01 verification

[English guide](../README.md) · [简体中文](../README.zh-CN.md) · [Manual checks](README.md)

| Area | Evidence | Boundary |
|---|---|---|
| Windows build | 240 offline assertions passed in the Windows test build | The runner uses a simulated device bus and transport. It excludes the physical HID adapter, Windows startup registry store and live clipboard. |
| Device handling | Model filtering, multiple units, stale selections, unplug, reconnect, timeouts and readback mismatch | No claim of universal firmware support |
| Interface | Actual WPF components rendered offscreen for standard, mini, tray, light, dark, external theme, first use, disconnected and confirmation states | Windows shell placement and sign-in still need real-world checks |
| Sharing | Code, link and TXT samples round-tripped through locally generated QR cards. Tests also read 960, 720 and 600 pixel JPEG copies at quality 75. | Sample codes and links are fixtures. No sign-in, public post or device import was performed. |
| Earlier build | One DX1 II on Windows 11 switched EQ1 → EQ2 → EQ3 → EQ1. The desktop control and TOPPING Home agreed on the selected slots. | This predates Beta 01 and is separate from the offline tests. |

## Repeat the checks

Run [Build.ps1](../src/Build.ps1) with `-Test`. The output includes an assertion log and the PNGs used for layout review. See [workflow tests](WorkflowTests.cs) for the tray-only start, device handover and QR transport.

## 中文摘要

Windows 隔离构建通过 240 项自动检查。使用模拟设备与离屏界面，不修改真实启动项、剪贴板或耳放。已验证分享卡片的原图和三档 JPEG 样图。早期构建在一台实机上完成三档往返，本版尚未验证登录自启、不同固件及真实多机环境。

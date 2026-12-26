# ToneDeck 0.11.0 Beta 3

[English guide](../README.md) · [简体中文](../README.zh-CN.md) · [Reproduce these checks](README.md)

## Release candidate

Tested locally on Windows 11 Pro x64, build 26300. The app and the test harness are compiled separately. The harness uses test adapters for the DAC, notification service, logon store and external applications. A separate window run creates real WPF windows on an isolated Windows desktop.

| Area | Local result |
| --- | --- |
| Windows | 2,682 offline assertions and 86 isolated window checks. The window suite checks focus, shortcuts, editing, modal dialogs and shutdown. |
| Switching | 21 simulated switches across seven combinations of names, widths and themes. The mini bar, main slot labels and tray rows kept the same measured positions during the request and after confirmation. |
| Layout and lifetime | 489 viewport checks across 12 widths in both languages. Seven font and lifetime checks included collection of replaced components and audition buffers. |
| Curves | 2,329 numerical checks included 2,056 response points from eight desktop profiles. Browser tests rendered 192 points including shelf resonances outside the plot. The largest measured deviation rounded to 0.000022 dB. |
| Preset voicing | The 24-second bundled track measured −21.8 LUFS integrated in Vocal, Live, Warm and Original at 48 kHz. The measurement used the saved preamps, the player’s coefficients and [FFmpeg ebur128](https://ffmpeg.org/ffmpeg-filters.html#ebur128) before the volume control. Other recordings can differ. |
| Browser | 692 assertions per full Edge and Chrome run. Both included the two public pages, nine standalone files, local audio, passage loops, five-round ABX and TXT export. Ten downloaded TXT files per browser were parsed again by the Windows code. |
| Touch | Each of three engines exercised six language and viewport combinations. Selection moved the measured label centers by 0 CSS pixels. Chromium and Firefox passed 312 checks each. The Windows WebKit test build passed 123 interface and download checks, including the missing-engine message. Web Audio was unavailable there, so audio rendering was skipped. |
| Accessibility | axe-core 4.10.3 checked 22 views. Sixteen additional color samples covered active buttons, plot labels and artwork. SVG text still needs visual review. These checks do not replace work with a screen reader. |
| Distribution | Four local fonts, 17 embedded tray icons and two single-file player languages. The Windows ZIP contains 14 files. The build is unsigned. |

The counts above come from different suites with some overlap. Files generated on the test machine, preference data and local hardware identifiers are excluded from the release.

One earlier window run failed to focus the rename field. Twelve consecutive reruns on a later build passed. The test now includes the focus and active window state in failure reports. The initial failure has no confirmed cause. Two concurrent browser runs also exceeded the first download event timeout in fresh profiles. The download check now has its own deadline and still verifies browser completion and file contents.

### Live checks

The physical DX1 II, Explorer tray, sign-in startup, cross-application clipboard, mixed-DPI monitors and assistive technologies still need [live verification](README.md#live-checks). Browser checks use isolated desktop engines, including simulated touch. Listening tests made numerical measurements with muted output. Subjective comfort and sound quality still require personal listening.

### 中文摘要

Windows 版通过 2,682 项离线检查和 86 项隔离窗口检查。三档切换前后测量了小条、面板和托盘的控件与文字位置。中英文网页在 Edge 和 Chrome 各通过 692 项检查。WebKit 的 Windows 测试版缺少 Web Audio，只验证界面、导出和错误提示。耳放、系统托盘服务、启动项和剪贴板使用模拟环境。真实硬件切档、屏幕阅读器、跨屏缩放和听感仍需实机确认。

## Historical Beta 2 verification

The following results are for the earlier local preview.

| Area | Evidence | Limits |
| --- | --- | --- |
| Windows application | 923 offline assertions and 49 isolated window checks. Four additional consecutive runs of the window suite passed. | The DX1 II, Explorer notification service, sign-in store, clipboard and browser use test adapters. |
| Independent QA | All 20 original probes and 46 follow-up checks passed after two rounds of fixes. | The same hardware and desktop isolation applies. |
| Cards | Three PNG presets and two official-reference fixtures from the offline prototype were recognized by the packaged code. Three older cards matched their companion TXT files. | Codes and links are examples. No public post or account access. |
| Distribution | Nine files were compared with the extracted ZIP. Four fonts and nine embedded ICOs matched their sources, as did the nine sizes of the application icon in the native Windows resources. | Unsigned local preview. |

### Beta 2 中文摘要

本地体验版通过 923 项离线检查、49 项隔离窗口检查及两轮独立复验共 66 项。覆盖旧档误恢复、分享失败、组件缺失、初次占用、读屏控制、键盘焦点和高缩放显示。测试使用模拟耳放，未修改登录启动项。

## Historical Beta 01 verification

[English guide](../README.md) · [简体中文](../README.zh-CN.md) · [Manual checks](README.md)

| Area | Evidence | Boundary |
|---|---|---|
| Windows build | 240 offline assertions passed in the Windows test build | The runner uses a simulated device bus and transport. It excludes the physical HID adapter, Windows startup registry store and live clipboard. |
| Device handling | Model filtering, multiple units, stale selections, unplug, reconnect, timeouts and readback mismatch | No claim of universal firmware support |
| Interface | Actual WPF components rendered offscreen for standard, mini, tray, light, dark, external theme, first use, disconnected and confirmation states | Windows shell placement and sign-in still need real-world checks |
| Sharing | Code, link and TXT samples round-tripped through locally generated QR cards. Tests also read 960, 720 and 600 pixel JPEG copies at quality 75. | Sample codes and links are fixtures. No sign-in, public post or device import was performed. |
| Earlier build | One DX1 II on Windows 11 switched EQ1 → EQ2 → EQ3 → EQ1. The desktop control and TOPPING Home agreed on the selected slots. | This predates Beta 01 and is separate from the offline tests. |

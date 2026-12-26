# 音色盘的 Windows 构建

[项目首页](../README.zh-CN.md) · [English overview](../README.md) · [使用指南](Guide.txt) · [验收](../tests/README.md)

Windows 10 / 11，.NET Framework 4.8，WPF，AnyCPU。构建和测试可在没有 DX1 II 的电脑上完成。请从仓库根目录运行 PowerShell。编译需要仓库内的 `docs` 素材。

## 编译与打包

~~~powershell
.\src\Build.ps1 -Test -WindowTest
.\tools\Package.ps1 -WindowTest -Players
.\tools\Verify-Package.ps1 -Players
~~~

- 第一个命令编译 `Build\ToneDeck\ToneDeck.exe`，运行独立的 `Build\Tests\Check.exe`。日志、截图和浏览器测试用文件在 `Build\Tests`。
- 第二个命令重新编译并执行测试。在 `Release\ToneDeck` 生成 Windows ZIP 和 SHA256SUMS.txt。可通过 `-Dest` 指定发布目录。
- 可选的 `-Players` 会额外发布中英两份单文件试听页。它们使用内置三档示例，不包含编辑器里打开的文件。试听页与 ZIP 的摘要都列在同一份清单中。
- 第三个命令复核清单内的文件名、版本、SHA-256、ZIP 的 14 项内容、依赖版本和试听页。可用 `-Directory` 指定发布目录。只打包 Windows 程序时，后两个命令都省略 `-Players`。

命令均不启动正式客户端。要使用便携版，请完整解压 ZIP 后运行 `ToneDeck\ToneDeck.exe`。试运行前先从托盘退出旧实例。

四个 DM Sans 字重以 [WPF 应用本地字体](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/packaging-fonts-with-applications)的形式放在 `Fonts`，无需在 Windows 注册。字体缺失时使用系统字体。

`Build.ps1` 使用 Windows 自带的 .NET Framework 编译器。首次构建时，[Restore.ps1](../tools/Restore.ps1) 获取固定版本的 ZXing.Net 0.16.11 并核对 NuGet 包及 net48 程序集。离线环境可预先放置匹配的 `src\Library\zxing.dll`。程序集 SHA-256 如下。

~~~text
52F00A43F9574A411009899A6236F3EFB5B597FBAE0F3163DFEC9CBB0C1F4D38
~~~

## 代码索引

| 路径 | 职责 |
| --- | --- |
| [App.cs](App.cs)、[WindowsShell.cs](WindowsShell.cs)、[NotificationIcon.cs](NotificationIcon.cs) | 单实例、窗口定位、系统通知、托盘和消息 |
| [Presenter.cs](Presenter.cs)、[StateText.cs](StateText.cs) | 状态与视图联动，弹窗、快捷反馈和返回路径 |
| [DeviceSession.cs](DeviceSession.cs)、[Devices.cs](Devices.cs) | 读取、排队、复核、回读及重连时的选择 |
| [DxPort.cs](DxPort.cs)、[EqProtocol.cs](EqProtocol.cs) | 支持的 HID 接口和有限的硬件命令 |
| [Local.cs](Local.cs)、[Startup.cs](Startup.cs)、[Shortcuts.cs](Shortcuts.cs) | 偏好迁移、登录启动和可选组合键 |
| [Theme.cs](Theme.cs)、[ContrastColors.cs](ContrastColors.cs)、[Controls.xaml](Controls.xaml) | 主题、系统高对比度、键盘焦点和控件模板 |
| [Language.cs](Language.cs)、[English.cs](English.cs) | 应用文案和占位符。用户文件名和档位名原样保留 |
| [TuningDraft.cs](TuningDraft.cs)、[PeqValues.cs](PeqValues.cs)、[Response.cs](Response.cs) | 十段模型、输入范围、历史和频率响应 |
| [TuningCenter.cs](TuningCenter.cs)、[PlotEditing.cs](PlotEditing.cs)、[TuningLibrary.cs](TuningLibrary.cs) | 编辑窗口、曲线拖动、收藏与对照 |
| [Sharing.cs](Sharing.cs)、[ShareFlow.cs](ShareFlow.cs)、[PasteSource.cs](PasteSource.cs) | 文件和分享码分流、显式粘贴与异步读取 |
| [Poster.cs](Poster.cs)、[ShareImage.cs](ShareImage.cs) | 卡片渲染、二维码识别及聊天压缩预览 |
| [TuningSet.cs](TuningSet.cs)、[ListeningPage.cs](ListeningPage.cs)、[网页播放器](../docs/listen.js) | 自选试听组合、独立页面、Web Audio 和临时文件清理 |

## 硬件状态

切换请求绑定用户看到的设备和原档位。发送前重新核对，收到回读才更新确认状态。可写目标限于关闭 PEQ 和 EQ1–3。外部配置只读。没有答复时保留未知状态并等待主动重读，不自动重发，也不转发到下一台接入的设备。

比较记录只来自本次连续连接中确认的本地档位。直通会清空比较记录，但可保留本次连接中确认过的恢复目标。初次接入已经直通时，需要手动选档。休眠时撤销尚未发出的请求，唤醒后重新读取。

全局快捷键使用 [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) 和 [WM_HOTKEY](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-hotkey)。恢复与焦点逻辑涉及 [WM_POWERBROADCAST](https://learn.microsoft.com/en-us/windows/win32/power/wm-powerbroadcast) 和 [SetActiveWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setactivewindow)。高对比度根据 [HighContrast](https://learn.microsoft.com/en-us/dotnet/api/system.windows.systemparameters.highcontrast) 与 [SystemColors](https://learn.microsoft.com/en-us/dotnet/api/system.windows.systemcolors) 切换。

## 参数、文件与设置

| 项目 | 范围 |
| --- | --- |
| 前级 | −30 到 +12 dB |
| 频率 | 20 到 20,000 Hz |
| 段增益 | −12 到 +12 dB |
| Q | 0.1 到 20 |
| 滤波 | 1–10 段，PK、LSC、HSC，至少启用一段 |
| 文本 | 十进制小数，最多八位。TXT 文件上限 32 KB |

曲线基于 [Audio EQ Cookbook](https://www.w3.org/TR/audio-eq-cookbook/)，显示 20 Hz 到 20 kHz 的响应。峰值提示、试听补偿和前级建议会额外检查曲线两端以外的频率，覆盖从直流到[采样率的一半](https://www.w3.org/TR/webaudio-1.0/#dom-baseaudiocontext-samplerate)。桌面模型的采样率为 48 kHz，浏览器按实际音频上下文的采样率计算。

峰值指含前级的滤波器频响估计，无法据此推断具体音轨的瞬时峰值或耳机的实际声压。「预留 1 dB」只降低草稿的前级。若前级已经达到下限仍无法满足目标，请先降低频段增益。

编辑器只处理本地参数。预设库在用户收藏时新建 TXT，拒绝覆盖同名文件。调音台预览只传入规范化的参数文本。组合试听另带用户填写的显示名，默认采用「预设 1」等通用名称。显示名以 UTF-8 编码，由浏览器按纯文本显示。两种页面都排除源文件名、备注、路径、设备标识和用户选择的本地音频。

独立试听页内嵌素材、代码、字体和许可。Ctrl+Enter 生成临时预览，下一次试听或正常退出时清理本实例上一次生成且未被修改的预览。异常中断可能留下一份临时文件。组合试听中另存的 HTML 由用户保管。公开构建仅打包无自选参数、无显示名的中英示例页。

本机目录为 `%LOCALAPPDATA%\bygaogao\ToneDeck`，偏好放在 `preferences.v1`，收藏放在 `Presets`。首次迁移按当前版本、预览版、Pocket EQ 的顺序查找设置。档位名称按 Windows 设备接口区分，更换 USB 接口后可能需要重新命名。保留旧版的单实例事件和启动项值名 `PocketEQ.bygaogao`。登录启动默认关闭，只有用户的显式设置会改变启动项。

首次启动按[界面语言](https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo.currentuiculture?view=netframework-4.8.1)选择简体中文或英文。已有偏好优先，早期没有语言字段的配置保持中文。设置、收藏和导出都先在目标目录以独立文件完成写入。新收藏只允许新建，设置和用户确认覆盖的导出才会[替换旧文件](https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace?view=netframework-4.8.1)。

## 维护

增加 C# 源文件后，在 [Build.ps1](Build.ps1) 里登记。测试入口位于 [Tests.cs](../tests/Tests.cs)，测试文件名以 `Tests.cs` 结尾。更改播放器时，请同步两个 HTML 入口、嵌入资源列表和本机页面的脚本顺序。运行 `python tests/check-project.py` 检查版本、源文件、翻译与资源。

[皮肤规范](SKINS.md) · [第三方组件](Notices.txt) · [试听素材](../docs/credits.md)

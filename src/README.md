# Pocket EQ

不愧是高高 · [@bygaogao](https://github.com/bygaogao)

DX1 II 桌面均衡器。Windows 10 / 11，.NET Framework 4.8，WPF，AnyCPU。

## 构建与离线检查

在源码目录打开 PowerShell，执行以下命令。

~~~powershell
.\Build.ps1 -Test
~~~

编译器来自 Windows 的 .NET Framework。构建脚本只调用离线检查程序，生成的正式程序不会自动运行。默认输出在上级目录 Build\PocketEQ，检查结果在 Build\Tests\checks.txt。首次构建通过 tools/Restore.ps1 从 NuGet 下载 ZXing.Net 0.16.11 并校验包和程序集。也可离线将匹配的 net48 版 zxing.dll 放入 Library 目录。

在源码目录执行以下命令可重新生成已检查的分发包。

~~~powershell
..\tools\Package.ps1
~~~

## 代码结构

| 职责 | 入口 |
|---|---|
| 窗口、托盘生命周期与单实例 | App.cs、TrayPanel.cs |
| 页面导航、切档、设备状态 | Presenter.cs、Devices.cs |
| 主窗口与复用控件 | Widget.xaml、Controls.xaml、Components.cs、Actions.cs |
| Windows USB HID 与报文 | DxPort.cs、EqProtocol.cs |
| 开机启动、外部操作 | Startup.cs、WindowsDesktop.cs、Desktop.cs |
| 本机偏好和主题 | Local.cs、Light.skin、Dark.skin、Iris.skin |
| 分享码、文件、曲线与卡片 | ShareFlow.cs、Sharing.cs、Poster.cs、ShareImage.cs |
| 离线检查 | tests 目录下的 Tests.cs、ShareTests.cs、WorkflowTests.cs |

## 设备范围

仅接受匹配产品名、控制接口与报文长度的 DX1 II。枚举结果按 Windows 接口区分，备注按本机接口单独存储。切档绑定点击时的设备并回读确认。只允许读取 PEQ 开关和档位、切换 EQ0 至 EQ3。设备协议依据公开社区资料，早期版在一台真机测试过 EQ1、EQ2、EQ3。分享不走硬件写参数通道。

## 运行边界

- 正式程序第一次正常启动时设置当前用户登录启动项。命令行参数为 --tray。使用界面开关可移除本程序的启动项。
- TESTS 构建排除 App.cs、DxPort.cs、WindowsDesktop.cs。测试使用模拟设备、模拟启动项与内存剪贴板，渲染窗口不显示到桌面。
- 程序只在用户点击时打开外部链接。官方生成分享码、登录及确认写入均在浏览器完成。二维码由本机生成和识别。
- 控件、托盘和卡片共享主题设置。卡片中的曲线是按 48 kHz 算出的滤波器合成增益，与耳机声学实测有别。
- 若未来更换固件，请在个人测试设备上核对读数、三档切换、断线恢复和原档位还原，再扩大分发。

## 扩展皮肤

参阅 [皮肤规范](SKINS.md)。版本信息集中在 ProductInfo.cs。发版时同步更新 app.manifest、Guide.txt、Notices.txt、工具脚本与仓库文档。其他三方信息见 [Notices](Notices.txt)。

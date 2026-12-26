# 音色盘 · ToneDeck

[English](README.md) · [发布版本](https://github.com/bygaogao/pocket-eq/releases) · [网页试听](https://bygaogao.github.io/pocket-eq/zh.html) · [使用指南](src/Guide.txt) · [版本记录](CHANGELOG.zh-CN.md)

![音色盘主面板和桌面小条，现场档已确认](docs/share-zh.png)

从 Windows 托盘切换 **TOPPING DX1 II** 的 EQ1、EQ2、EQ3。没有耳放时也能试听、调音、收藏和分享预设。

## 先听一首熟悉的歌

用浏览器打开文件名以 `player-zh.html` 结尾的独立试听页，或从源码目录打开 [docs/zh.html](docs/zh.html)。使用源码时请保留完整的 `docs` 文件夹。点唱片播放，也可以选择自己的音频。音频、导入的参数和盲听结果都留在浏览器里。

用同一段副歌试三档。**人声**把主唱推近，**现场**突出底鼓和镲片，**暖厚**增加中低频厚度、柔化高频。

- **对比**　按 1、2、3 换档，按 0 听原声。退格键在最近两档之间切换。点两次「选段循环」标出起点和终点，切档后继续听这一段。
- **微调**　选前级或已启用的频段。加减键每次 0.5 dB，滑块每格 0.1 dB。用「听原稿」来回比较。「完成」暂存到当前页。微调时点「另存 TXT」或按 Ctrl+S（Mac 用 ⌘S）。有未导出的修改时，支持离开提醒的浏览器会在刷新或关闭前询问。
- **盲听**　依次选两档，点「盲听」。每轮 X 随机取自 A 或 B，五轮结束后查看结果。「统一前级」临时采用两档中较低的有效前级，实际响度仍可能不同。

原声不加滤波。公开示例的原声前级为 −6.6 dB。从调音台试听时，原声参照打开时草稿的有效前级，最高为 −1 dB。播放器会按估算峰值额外衰减，试听补偿只影响播放。若耳放已开启均衡，网页滤波会和设备的 EQ 叠加。

## 在 Windows 上切档

**0.11.0 Beta 3** 适用于 Windows 10 / 11，需要 .NET Framework 4.8。本版未签名。可在[发布列表](https://github.com/bygaogao/pocket-eq/releases)选择对应的 Windows ZIP，或[从当前源码构建](src/README.md)。

1. 从托盘退出旧版。把整个 ZIP 解压到固定目录，运行 `ToneDeck.exe`。中文系统首次打开显示简体中文，其他系统显示英文，点齿轮可以切换。
2. 用 USB 数据线连接 DX1 II。接入多台时，先在右上角选择设备。点一个档位，等耳放确认后，该档会高亮。
3. 用退格键来回比较最近确认的两档。右键托盘图标也能直接切档，或在设置里打开桌面小条。

**关闭均衡前先调低音量或摘下耳机。** 进入直通时音量可能突然升高。若接入时已经直通，开启均衡需先选档。结果未知时点「重新读取」，程序不会自动重发切换指令。

| 操作 | 功能 |
| --- | --- |
| 在面板或托盘菜单按 1、2、3 | 选择对应档位 |
| 退格键 | 切回上一档 |
| 在面板选中一档按 F2 | 修改本机名称 |
| 在面板按 Ctrl+V | 预览刚复制的文件、卡片、参数或分享码 |
| Ctrl+Alt 或 Ctrl+Shift 加 1–4 | 可选的全局快捷键，前三个切档，第四个来回比较 |

## 调音与分享

![调音台中的十个频段、实线草稿与虚线对照](docs/assets/images/editor-zh.png)

点面板底部的推子图标，打开 TXT 或预设卡片。横向拖动频点改变频率，纵向改变增益。按住 Shift 开始拖动可微调，Esc 取消。Ctrl+L 打开预设库，Ctrl+B 选另一份文件对照，Ctrl+Enter 在本机试听当前草稿。

点「另存 TXT」保留参数，点「制作卡片」生成带曲线和二维码的 PNG。接收方把图片拖进音色盘即可读回参数。可以试试[人声](docs/examples/Vocal-zh.png)、[现场](docs/examples/Live-zh.png)或[暖厚](docs/examples/Warm-zh.png)。官方分享码和公开链接另有入口。

想把自己的几份调音放在一起听，可以在预设库点**「组合试听」**。拖入 1–3 份 TXT 或预设卡片，也可以加入当前草稿。填写显示名，排好顺序，点「另存 HTML」。用浏览器打开这一份文件就能试听和盲听。文件包含所选参数、填写的显示名和内置示例音频，源文件名与本地歌曲不会写入。

主面板控制耳放里已有的档位和均衡开关，调音台处理本地文件。要把新参数应用到耳放，请在 [TOPPING Home](https://home.toppingaudio.com/peq) 选中目标档位，先导出当前配置备份，再导入 TXT。导入可能立即生效，请核对前级与频段。

## 设置与开发

首次使用默认关闭登录自启。试用新版会保留已有启动路径，点「改用此版本」才会迁移。设置和收藏放在 `%LOCALAPPDATA%\bygaogao\ToneDeck`。移除程序前先关闭该版本的自启，再退出并删除程序文件夹。

在仓库根目录用 PowerShell 构建并运行隔离测试。

~~~powershell
.\src\Build.ps1 -Test -WindowTest
~~~

[构建和打包](src/README.md) · [测试](tests/README.md) · [结果与范围](tests/results.md) · [自定义皮肤](src/SKINS.md) · [素材与组件](docs/credits.md) · [MIT 许可](LICENSE)

[早期版本 Pocket EQ](https://github.com/bygaogao/pocket-eq/releases/tag/v0.10.0-beta.1) · 不愧是高高 [@bygaogao](https://github.com/bygaogao)

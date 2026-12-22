<p>
  <a href="https://bygaogao.github.io/pocket-eq/film-zh.html">
    <picture>
      <source media="(max-width: 639px)" srcset="assets/cover-zh-compact.png">
      <img src="assets/cover-zh.png" alt="Pocket EQ。同一首歌，三种听感。观看 24 秒短片。">
    </picture>
  </a>
</p>

**简体中文** · [English](README.md) · [短片 00:24 ↗](https://bygaogao.github.io/pocket-eq/film-zh.html) · [在线试听 ↗](https://bygaogao.github.io/pocket-eq/zh.html)<br>
[下载 Windows 版](https://github.com/bygaogao/pocket-eq/releases/download/v0.10.0-beta.1/pocket-eq-v0.10.0-beta.1-windows.zip) · [开始使用](#install) · [分享 EQ](#share) · [从源码构建](#build) · [版本记录](CHANGELOG.zh-CN.md)

# 副歌还没唱完，来得及换个 EQ 吗？

**右键点开托盘，选一档，接着听。**

Pocket EQ 把拓品 DX1 II 里存好的三组 EQ 放在桌面上。切换后，控件读取耳放返回的档位，再高亮对应的那一行。你可以给三档起名字，也可以把控件收成一条。

<p>
  <a href="https://bygaogao.github.io/pocket-eq/zh.html#listen">
    <picture>
      <source media="(max-width: 639px) and (prefers-reduced-motion: reduce)" srcset="assets/switch-zh-compact.png">
      <source media="(prefers-reduced-motion: reduce)" srcset="assets/switch-zh.png">
      <source media="(max-width: 639px)" srcset="assets/switch-zh-compact.gif">
      <img src="assets/switch-zh.gif" alt="在人声、现场、暖厚三组示例之间切换，右侧曲线显示前级补偿前的调音差异。">
    </picture>
  </a>
</p>

[先用浏览器试听](https://bygaogao.github.io/pocket-eq/zh.html#listen)。同一段旋律，在人声、现场、暖厚三种听感之间来回切。也可以选自己的音乐。试听只在本地播放，不上传歌曲，不访问耳放。[下载示例卡片与 TXT](https://bygaogao.github.io/pocket-eq/zh.html#share)

<a id="install"></a>
## 一分钟上手

**Windows 10 / 11** · .NET Framework 4.8 · **仅适配 DX1 II** · 简体中文

1. 先退出旧版。[下载 Windows 压缩包](https://github.com/bygaogao/pocket-eq/releases/download/v0.10.0-beta.1/pocket-eq-v0.10.0-beta.1-windows.zip)，完整解压到固定目录，运行 `PocketEQ.exe`。本测试版未签名。[校验文件](https://github.com/bygaogao/pocket-eq/releases/download/v0.10.0-beta.1/SHA256SUMS.txt)
2. 用 USB 数据线连接 DX1 II。接了多台时，点顶部设备标识选择。不同 EQ 的响度可能不同，先调低音量。
3. 点击 **EQ1、EQ2、EQ3**。浮窗获得焦点时也能按 **1、2、3**。切档不会改动耳放的音量或增益设置。

**默认开启开机启动。** 下次登录 Windows 时只驻留托盘。可在菜单或右键托盘中关闭「开机启动」。移除程序前，先关闭该选项，再点「退出」并删除解压目录。

| 操作 | 效果 |
|---|---|
| 左键点击托盘图标 | 唤回控件 |
| 右键点击托盘图标 | 直接切档、分享、导入或退出 |
| 双击标题栏空白处 | 切换迷你模式 |
| 点击 × | 收到托盘 |
| 档位名称 | 只修改本机备注，保留耳放内的配置名称 |
| 外观与皮肤 | 跟随系统、浅色、深色或[自定义皮肤](src/SKINS.md) |

<a id="share"></a>
## 把调音发给朋友

**用官方分享码。** 在 [TOPPING Home](https://home.toppingaudio.com/peq) 选中配置，点击「分享到社区」。把官网生成的八位分享码或支持的公开链接粘回「分享 EQ」制卡。接收方点「导入分享」，复制分享码，在官网选择「导入 → 分享码导入」。

**用离线卡片。** 选择官网导出的 PEQ TXT 文件，生成带参数二维码的 PNG。接收方把图片拖入控件，就能预览并另存 TXT。若同时提供分享码和文件，二维码优先携带官方分享，曲线由文件绘制。

写入前，请备份目标档位。登录、发布和写入新参数都在 TOPPING Home 确认。

<a id="build"></a>
## 从源码构建

在 Windows 上安装 .NET Framework 4.8 后，从仓库根目录打开 PowerShell。

~~~powershell
.\src\Build.ps1 -Test
~~~

首次构建从 NuGet 获取固定版本的 ZXing.Net 并校验文件。离线检查使用模拟设备，渲染实际 WPF 组件，不接触真实 USB、启动项或剪贴板。[测试结果](tests/results.md) · [实机复核清单](tests/README.md) · [代码结构](src/README.md)

早期构建已在一台 DX1 II 上验证三个档位。Beta 01 尚未重新实机验证。如果机器的 EQ 灯闪烁，请按[官方说明书](https://dl.topping.audio/um/DX1_II_V1.2_EN.pdf#page=5)检查播放格式。

---

开发者 [不愧是高高 · @bygaogao](https://github.com/bygaogao) · [MIT](LICENSE) · [反馈问题](https://github.com/bygaogao/pocket-eq/issues/new/choose)

本项目为第三方同好工具，与 TOPPING 无隶属关系。[第三方说明](src/Notices.txt) · [DM Sans 字体许可](docs/OFL.txt)

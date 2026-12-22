<p>
  <a href="https://bygaogao.github.io/pocket-eq/film.html">
    <picture>
      <source media="(max-width: 639px)" srcset="assets/cover-en-compact.png">
      <img src="assets/cover.png" alt="Pocket EQ. One track. Three tunings. Watch the 24-second film.">
    </picture>
  </a>
</p>

**English** · [简体中文](README.zh-CN.md) · [Film 00:24 ↗](https://bygaogao.github.io/pocket-eq/film.html) · [Listening demo ↗](https://bygaogao.github.io/pocket-eq/)<br>
[Download for Windows](https://github.com/bygaogao/pocket-eq/releases/download/v0.10.0-beta.1/pocket-eq-v0.10.0-beta.1-windows.zip) · [Set up](#install) · [Share an EQ](#share) · [Build](#build) · [Release notes](CHANGELOG.md)

# Can you switch EQ before the chorus ends?

**Right-click the tray icon. Pick a slot. Keep listening.**

Pocket EQ puts the three presets already stored on your TOPPING DX1 II within reach of your mouse. The highlighted row follows the slot reported by the device. Give each slot a name you recognize, then shrink the widget to a single row.

<p>
  <a href="https://bygaogao.github.io/pocket-eq/#listen">
    <picture>
      <source media="(max-width: 639px) and (prefers-reduced-motion: reduce)" srcset="assets/switch-en-compact.png">
      <source media="(prefers-reduced-motion: reduce)" srcset="assets/switch-en.png">
      <source media="(max-width: 639px)" srcset="assets/switch-en-compact.gif">
      <img src="assets/switch-en.gif" alt="The selection switches between three example presets. The chart shows each curve before its level trim.">
    </picture>
  </a>
</p>

[Try it in the browser](https://bygaogao.github.io/pocket-eq/#listen). Hear the same passage with **Vocal**, **Live** and **Warm**, or choose a track from your device. The demo uses Web Audio. It never connects to your DAC or uploads your track. The examples are available as [cards and TXT files](https://bygaogao.github.io/pocket-eq/#share).

<a id="install"></a>
## Set up in a minute

**Windows 10 or 11** · .NET Framework 4.8 · **DX1 II only** · Simplified Chinese interface

1. Quit any older version. [Download the Windows ZIP](https://github.com/bygaogao/pocket-eq/releases/download/v0.10.0-beta.1/pocket-eq-v0.10.0-beta.1-windows.zip), extract the whole folder to a permanent location and launch `PocketEQ.exe`. This beta is unsigned. [SHA-256 checksum](https://github.com/bygaogao/pocket-eq/releases/download/v0.10.0-beta.1/SHA256SUMS.txt)
2. Connect the DX1 II by USB. If more than one is present, click the device badge to choose. Start at low volume. Presets can differ in loudness.
3. Select **EQ1**, **EQ2** or **EQ3**. With the widget in focus you can also press **1**, **2** or **3**. The app reads back the selected slot without changing the volume or gain controls.

**Sign-in startup is on by default.** At your next Windows sign-in, Pocket EQ starts in the tray. Toggle **开机启动** in the menu or tray to opt out. To remove it, disable startup, choose **退出**, then delete the extracted folder.

| Control | What it does |
|---|---|
| Left-click the tray icon | Show the widget |
| Right-click the tray icon | Switch presets, share or import an EQ, or quit |
| Double-click empty title space | Toggle Mini mode |
| **×** | Hide to the tray |
| **档位名称** | Set labels on this PC. The device’s preset names stay intact |
| **外观与皮肤** | Match Windows, choose light or dark, or load a [custom skin](src/SKINS.md) |

<a id="share"></a>
## Send the curve

**With a TOPPING code.** Publish your preset in [TOPPING Home](https://home.toppingaudio.com/peq). Paste the resulting eight-character code or supported public link into **分享 EQ** to make a card. A recipient can choose **导入分享** to copy the code and open the official import page.

**With a file.** Drop an exported PEQ TXT file into **分享 EQ**. The PNG carries the parameters in its QR code. Drop that PNG into Pocket EQ to preview and save the TXT. When you supply both a code and a file, the QR carries the official share and the file provides the illustrated curve.

Back up your destination slot first. Sign-in, publication, and writing a new preset are confirmed in TOPPING Home. Pocket EQ never publishes a preset on your behalf.

<a id="build"></a>
## Build and verify

From PowerShell on Windows with .NET Framework 4.8

~~~powershell
.\src\Build.ps1 -Test
~~~

The first build restores a pinned, checksum-verified ZXing.Net package. The offline checks use simulated devices and render the actual WPF controls. They skip the physical USB transport, registry startup adapter and real clipboard. [Test scope and results](tests/results.md) · [Hardware checklist](tests/README.md) · [Source layout](src/README.md)

Beta 01 has not been retested on physical hardware. An earlier build switched all three slots on one DX1 II. If the device’s EQ indicator flashes, check the playback format in the [DX1 II manual](https://dl.topping.audio/um/DX1_II_V1.2_EN.pdf#page=5).

---

Made by [不愧是高高 · @bygaogao](https://github.com/bygaogao) · [MIT](LICENSE) · [Report an issue](https://github.com/bygaogao/pocket-eq/issues/new/choose)

An independent community project for the TOPPING DX1 II. [Third-party notices](src/Notices.txt) · [DM Sans license](docs/OFL.txt)

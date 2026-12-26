# ToneDeck · 音色盘

[简体中文](README.zh-CN.md) · [Releases](https://github.com/bygaogao/pocket-eq/releases) · [Player](https://bygaogao.github.io/pocket-eq/) · [Guide](src/Guide.en.txt) · [Changes](CHANGELOG.md)

![ToneDeck with Live selected on the desktop and in the mini bar](docs/share-en.png)

Switch EQ1, EQ2 and EQ3 on a **TOPPING DX1 II** from the Windows tray. The EQ editor, preset library and listening player also work without a DAC.

## Start with a track

Open a standalone `player-en.html` release asset or the [English player](docs/index.html) in a browser. From a source checkout, keep the `docs` folder together. Press Play or choose a local audio file. Playback starts on request. Audio, imported settings and ABX answers stay in the browser.

Try the same passage in all three slots. **Vocal** brings the singer forward. **Live** emphasizes the kick and cymbals. **Warm** adds body to the lower mids and softens the highs.

- **Compare** with 1, 2, 3 and 0. Backspace returns to the previous setting. Click Loop twice to repeat a passage across switches.
- **Tune** adjusts the preamp or an enabled band. Step by 0.5 dB, move the slider by 0.1 dB or listen to the original. Done keeps edits in the current tab. While tuning, use Save TXT or Ctrl+S (⌘S on Mac). The page asks for confirmation on exit if you have edits left to export and your browser allows prompts.
- **ABX test** compares the two most recently selected sounds. X is randomly assigned in each of five trials. Match preamps uses the lower effective preamp. Filtering can still change perceived loudness.

The examples use a −6.6 dB unfiltered reference. In the editor preview, Flat follows the opening draft’s effective preamp up to −1 dB. A separate trim can reduce playback peaks without editing the file. Any device EQ also affects what you hear.

## Use the Windows app

**0.11.0 Beta 3** targets Windows 10 and 11 with .NET Framework 4.8. This build is unsigned. Choose the matching Windows ZIP on the [release list](https://github.com/bygaogao/pocket-eq/releases) or [build this checkout](src/README.md).

1. Quit the old tray app. Extract the entire ZIP to a permanent folder and run `ToneDeck.exe`. New installations use Chinese on Chinese systems and English elsewhere. To change languages, select the gear.
2. Connect the DX1 II by USB. If several are connected, choose one in the upper right. Select a slot. It stays highlighted once the DAC confirms the change.
3. Use Backspace to alternate between the last two confirmed slots. Right-click the tray icon for direct access or enable the mini bar in Settings.

**Lower the volume or remove your headphones before bypassing EQ.** The level can jump. If a session begins in bypass, select a slot to enable EQ. An unconfirmed change requires a new read. ToneDeck never resends it automatically.

| Control | Action |
| --- | --- |
| 1 / 2 / 3 in the panel or tray menu | Select a slot |
| Backspace | Switch back to the last confirmed slot |
| F2 in the panel | Rename the focused slot locally |
| Ctrl+V in the panel | Inspect a copied file, card, PEQ text or share code |
| Ctrl+Alt or Ctrl+Shift with 1–4 | Optional system shortcuts for EQ1–3 and comparison |

## Edit and share

![EQ editor showing a reference curve and ten available bands](docs/assets/images/editor-en.png)

Open the editor to load a TXT or a card. Drag an active point to change frequency and gain. Hold Shift when you start dragging for finer movement. Esc cancels the drag. Use Ctrl+L for the library, Ctrl+B to overlay another file and Ctrl+Enter to hear the draft in an offline browser page.

**Save TXT** writes a file. **Make card** creates a PNG containing a graph and QR code. A recipient can drop the card into ToneDeck to recover the settings. Try [Vocal](docs/examples/Vocal.png), [Live](docs/examples/Live.png) or [Warm](docs/examples/Warm.png). TOPPING codes and links remain separate references.

Choose **Build a player** in the library to compare up to three presets in one file. Add the current draft, TXT files or preset cards. Edit the labels, arrange the order and choose **Save HTML**. The standalone player includes the selected settings, the display labels and the demo recording. Source filenames and local tracks stay out of the export.

The desktop controls switch the existing hardware slots and PEQ bypass. The editor works on local files. To apply a new filter set, choose the target and back up its current configuration in [TOPPING Home](https://home.toppingaudio.com/peq). Import the TXT there and check the preamp and bands. An import can take effect immediately.

## Settings and development

Sign-in startup is opt-in. A previous startup path stays in place until you choose **Use this version**. Settings and saved TXT files live under `%LOCALAPPDATA%\bygaogao\ToneDeck`. Before removing a copy that starts at sign-in, disable its startup entry, then quit and delete its application folder.

Build and run the isolated tests from PowerShell at the repository root.

~~~powershell
.\src\Build.ps1 -Test -WindowTest
~~~

[Build and packaging](src/README.md) · [Testing](tests/README.md) · [Results and limits](tests/results.md) · [Custom skins](src/SKINS.md) · [Credits](docs/credits.md) · [MIT license](LICENSE)

Previously [Pocket EQ](https://github.com/bygaogao/pocket-eq/releases/tag/v0.10.0-beta.1) · [@bygaogao](https://github.com/bygaogao)

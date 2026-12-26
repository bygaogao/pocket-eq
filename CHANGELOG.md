# Release notes

[简体中文](CHANGELOG.zh-CN.md) · [Project](README.md)

## ToneDeck · v0.11.0-beta.3 · Pre-release

- Retune the three public presets for forward vocals, crisp live percussion and warmer lower mids. All three match the level of Original on the bundled track to the nearest 0.1 LUFS.

- Compare the last two confirmed slots with Backspace or the two-way arrow. The tray icon follows the confirmed slot. System shortcuts and quieter feedback are optional.
- Suspend cancels unsent switches. Wake triggers a fresh read. Comparison history clears on bypass, disconnect, an external profile or an uncertain result.
- Edit ten PK, LSC and HSC bands with up to eight decimal places. Drag a point, compare a second curve, undo changes or reserve 1 dB of estimated headroom by lowering the preamp.
- Save, search and compare local TXT presets in the library. Open the editor and sharing tools even with the DAC disconnected.
- The mini bar uses equal-width slots. A progress ring on the record keeps names centered while switching. Highlighted rows, sharing tabs, skins and comparison buttons keep their text in place.
- Choose Build a player to name, arrange, preview and save up to three settings as one offline HTML file. Playback trim and preamp suggestions now include frequencies beyond the graph.
- Press Ctrl+Enter for an offline audition. Choose Listen to all three in the library for the bundled examples. The browser player supports local audio, passage loops, live gain edits, TXT export and five-trial ABX comparisons.
- Paste copied files, images, parameters or share codes into the panel. Inspect incoming curves and recover older cards. New cards use a larger QR code.
- Use Ctrl+S or ⌘S while tuning to download a TXT. Browsers that support exit prompts can warn about unexported edits. A missing Web Audio feature now has its own recovery message.
- The first run follows the Windows display language. Existing preferences take priority. Change the language in Settings. Narrow layouts, contrast, focus and long labels have been revised.
- File exports and settings are written in full before replacing the destination. The earlier Pocket EQ short film remains in the archive.
- Sign-in startup is now opt-in. A new copy leaves the existing entry alone until you choose Use this version in Settings.

Hardware controls still cover the DX1 II’s local slots and PEQ bypass. Back up the target in [TOPPING Home](https://home.toppingaudio.com/peq) before importing a new filter file there.

## ToneDeck · v0.11.0-beta.2 · Local preview

- Ask for a slot when a connection starts in bypass. Recover from a busy first scan after reconnection.
- Clear stale results on failed replacements. Reject ambiguous codes and generic pages. Keep the filter table and TXT export available when QR support is missing.
- Route assistive actions through the same confirmation and readback logic. Keep the skin list open after refresh.
- Focus the confirmed slot on first read and device changes. Preserve selections in share fields during appearance changes and fit long names to narrow screens.

## ToneDeck · v0.11.0-beta.1 · Local preview

- Introduces the vinyl mark, status tray icons, a compact panel and a non-activating strip.
- Confirms switches by readback and keeps pending requests bound to their original device.
- Separates offline PEQ files from TOPPING Home codes and links. Supports card recovery and local JPEG preview.
- Imports earlier preferences into a separate folder. Includes DM Sans and its license.

## Beta 01 · v0.10.0-beta.1 · 2026-12-22

First public Windows preview for the TOPPING DX1 II.

- Switch three stored EQ slots from a floating widget, a single-row view or the Windows tray. Verify the selection using the device response.
- Keep individual names on this PC. Choose the device explicitly when several are connected.
- Share official codes and supported links as cards. Exchange offline filter parameters through PNG, JPEG and TXT. Review changes before applying in TOPPING Home.
- Match Windows appearance, select light or dark, or use a local skin. The sample skin is Iris.
- Launch to the tray at Windows sign-in by default. The control is available in the menu and the tray.

**Scope.** The interface is Simplified Chinese. The executable is unsigned. This release passed [offline checks](tests/results.md). An earlier build was exercised on one physical DX1 II. This release still needs independent checks across firmware versions and Windows installations.

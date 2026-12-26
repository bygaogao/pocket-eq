# Verifying ToneDeck

[Project](../README.md) · [最近验证记录](results.md) · [构建与打包](../src/README.md)

Run commands from the repository root on Windows with .NET Framework 4.8. The app build uses the system C# compiler and the pinned ZXing.Net package. Python, Node and browser tools are only for the extra checks described below.

## Native app

~~~powershell
.\src\Build.ps1 -Test -WindowTest
.\src\Build.ps1 -Test -Suite Recovery
.\src\Build.ps1 -Test -Suite Viewport
.\src\Build.ps1 -Test -Suite Lifetime
.\src\Build.ps1 -Test -Suite Site
~~~

The build creates `Build\ToneDeck` without launching the production executable. `Build\Tests\Check.exe` excludes App.cs, DxPort.cs and WindowsDesktop.cs. It uses simulated devices, notifications, startup preferences, clipboard data, file dialogs and browser launches. Test presets and configuration live under a temporary test directory.

| Output in Build/Tests | What to inspect |
| --- | --- |
| checks.txt | Device identity, requests, readback, sleep, disconnects, conflicts, settings, UI Automation, local files, history, QR round trips and language |
| windows.txt | Real window handles, focus, keyboard routes, accessibility actions and the non-activating mini bar on a separate Windows desktop |
| checks-viewport.txt, viewport.txt | Horizontal hit targets and action text across both languages at 12 widths from 324 to 840 DIP. The second file is empty on success |
| checks-lifetime.txt | Local font weights and release of replaced view trees, QR images and player buffers |
| site-*.png, response.csv | Rendered WPF examples, QR images and numerical response data for comparison with the browser |
| listen-*.html | Self-contained editor, custom set and example players. Only the two sample-only files can be packaged |

Other focused suites are `Switch`, `Layout`, `Share`, `Cards`, `Tuning`, `Library`, `Plot`, `Listening`, `Paste`, `Language`, `Contrast` and `Startup`. The full run includes compact layout cases. Use `Viewport`, `Lifetime` and `Site` separately for the longer probes and publication assets.

The [selection checks](SelectionLayoutTests.cs) compare actual text and control bounds while awaiting a reply and after confirmation. The [browser checks](selection.cjs) compare position and size before pressing, while pressed and after activation with animation enabled.

The layout suite renders the standard views at 100%, 125% and 150%, then measures the mini bar at up to 300%. The plot timing measures input processing only. The window suite never switches the input desktop. The [contrast suite](ContrastTests.cs) uses injected Windows colors and selected text pairs against the [WCAG text contrast reference](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html). It also compares the selected fill with adjacent surfaces using a [3:1 contrast target](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast.html).

## Site and audio

The Python checks use only the standard library. The Node checks below have no package dependencies. Run the native Site suite first for the cross-check against the desktop model.

~~~powershell
python tests\check-project.py
python tests\check-site.py
node tests\check-audio.cjs .\Build\Tests
node tests\check-fine.cjs
node tests\check-waveform.cjs
~~~

The response comparison covers eight native profiles. It includes filter centers, high-Q extrema, inactive bands, shelving slopes and playback attenuation. The chart stays between 20 Hz and 20 kHz. The headroom estimate includes the response from DC to Nyquist. The export suite checks eight-decimal values, original filter indices, edits, reset, redo and clamped values. The waveform suite checks the decode queue and discards late data from a previous track.

## Browser checks

The following optional tools can live in the ignored Build directory. The browser harness uses a fresh muted headless profile and a loopback-only server for the local `docs` folder. Requests to external services fail the run. The editor pages are loaded directly as local files.

~~~powershell
npm.cmd install --prefix .\Build\TestTools --no-save --no-audit --no-fund --ignore-scripts playwright-core@1.56.1 axe-core@4.10.3 '@resvg/resvg-js@2.6.2'
$env:NODE_PATH = (Resolve-Path .\Build\TestTools\node_modules).Path
node tests\check-browser.cjs --offline=Build/Tests
node tests\check-browser.cjs --offline=Build/Tests --audit --out=Build/Audit
Get-ChildItem .\Build\Browser -Filter '*edited.txt' -File | ForEach-Object {
    & .\Build\Tests\Check.exe --verify-export $_.FullName
    if ($LASTEXITCODE) { throw 'Browser export failed native verification' }
}
~~~

Edge is the default. Set `TONEDECK_BROWSER` to another installed Chromium executable or pass a quoted `--browser=...` argument. Use `--layout`, `--interaction`, `--selection`, `--audio`, `--fine` or `--offlineOnly` to focus a run. An offline run requires `--offline=Build/Tests`.

The fine adjustment suite checks navigation protection for outstanding edits, undo to an exported revision, and actual TXT downloads with the keyboard. Starting the download releases the reminder for that slot. The browser handles file completion and may suppress prompts.

The browser suite checks actual signal at the player’s master gain. At 44.1, 48 and 96 kHz it compares rendered impulse responses with six plotted profiles, then measures four additional shelf fixtures at DC, Nyquist and two resonances outside the graph. It also tests preamp matching, returning to file gains and changing volume. Check `web-audio.json`, `levels.json`, the screenshots and the downloaded TXT files. The audit writes `accessibility.json` and `colors.json`. Inspect any items flagged for review, especially SVG text and decorative backgrounds.

## Standalone players and touch

The optional touch checks use local HTML files without a server. They measure the position of the buttons and the center of each label, tap through both languages at three viewport sizes, edit a gain and download a TXT. They render the same 192 response points when `OfflineAudioContext` is available. A runtime without Web Audio gets a separate message check and an explicit skip for the numerical test.

~~~powershell
node tests\check-portable.cjs chromium
$env:PLAYWRIGHT_BROWSERS_PATH = Join-Path $PWD 'Build\TestBrowsers'
node .\Build\TestTools\node_modules\playwright-core\cli.js install firefox webkit
node tests\check-portable.cjs firefox
node tests\check-portable.cjs webkit
~~~

Use a second argument such as `Release/ToneDeck` to inspect the packaged files. [Playwright browser builds](https://playwright.dev/docs/browsers) and simulated touch input cannot establish compatibility with a particular phone or with Safari on a Mac.

## Optional endurance runs

Use separate build directories for concurrent copies of the native runner. The real dispatcher timer remains active. The tests create a timestamped CSV beside the test executable or under the selected browser output folder.

~~~powershell
.\Build\Tests\Check.exe --soak 120
.\Build\Tests\Check.exe --idle 120
node tests\check-player-session.cjs --page=Build/Tests/listen-samples.html --seconds=120
~~~

- The active run alternates tray interaction, language and theme changes, sleep, reconnection, lost replies, QR exchange, an editor audition and layout changes. It checks the simulated command sequence and detects extra selections between actions.
- The idle run starts in the tray. Stable polls must leave the UI, visibility and hardware selection unchanged.
- The player run checks continued signal, slot changes, gain drags, undo, loops, blind trials, pause and resume. The sample file stays on the local machine. Readings include active and retired filter paths, DOM size and the browser’s reported JS heap when available.

## Publication assets

~~~powershell
node tools\draw-tray.cjs --check
node tools\render-covers.cjs
.\tools\Package.ps1 -WindowTest -Players
.\tools\Verify-Package.ps1 -Players
~~~

The tray check compares 72 regenerated frames with the checked-in icons. Without `--check` it rewrites the eight slot and bypass ICOs. The cover renderer writes to `Build\Artwork`. It uses the real WPF captures under `docs/assets/images` and the player’s record. Review the results before updating the images.

## Live checks

1. Start with playback paused and volume low. Record the application version, Windows build, firmware, selected slot, volume and gain.
2. Connect a DX1 II and compare the panel with the device. Relaunching the same copy should restore the existing window.
3. Switch 1 → 2 → 3 and back. Compare with Backspace and with the optional shortcut. Check the actual device after each selection. Verify that the level, gain and routing stayed unchanged.
4. Test the bypass prompt with playback paused. Cancel once, then confirm separately. Restore the starting slot. Check resume after sleep and a fresh connection in bypass.
5. If two units are available, choose one. Disconnect it during a selection. Verify that the other unit receives no queued change.
6. Test the Explorer icon, dragging between monitors, another app’s keyboard focus, clipboard exchange and screen-reader feedback. On a test account, opt into sign-in startup, verify the path and sign-in behavior, then restore the original setting.
7. For filter imports, back up the destination in [TOPPING Home](https://home.toppingaudio.com/peq). Use a disposable export and verify the preamp and bands. Importing may take effect immediately.

Keep device identifiers, share codes, personal recordings and private presets out of reports and public assets.

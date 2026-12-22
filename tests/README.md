# Offline verification

Run this in PowerShell from the repository root on a Windows machine with .NET Framework 4.8.

~~~powershell
.\src\Build.ps1 -Test
~~~

The first build restores ZXing.Net from NuGet. The test executable excludes the physical USB transport, Windows startup store and clipboard adapter. Its simulated transport supplies delayed replies, changed devices and invalid responses. It renders WPF controls offscreen. Results and PNG captures land in `Build/Tests`.

## What to check on hardware

1. Start with playback paused and volume low. Record the current EQ, level and gain.
2. Connect a DX1 II over USB. Verify the selected slot against the front panel. Relaunching the program should show the same window.
3. Switch 1 → 2 → 3 and back. Verify the front panel after each step. Change slots outside the app and wait for the control to follow. Confirm the volume and gain settings did not move.
4. Test the PEQ-off confirmation with playback paused. Cancel it, then try a separate confirmation. Restore the starting slot.
5. Disconnect and reconnect. If a second unit is available, select a unit explicitly. Unplug it during a selection and verify that the remaining unit receives no queued change.
6. In the system tray, test left-click restore, right-click selection and exit. On a dedicated test account, opt out of sign-in startup, reopen, and check that the choice sticks. If you opt in again, verify tray-only launch after sign-in.
7. Use a disposable preset export for import testing. Keep a backup of the destination. Confirm on TOPPING Home before applying.

Record results with the tested app version, Windows build and firmware in a [public report](https://github.com/bygaogao/pocket-eq/issues/new/choose). Omit identifiers and private presets.

# ToneDeck credits

[ToneDeck](../README.md) and the earlier Pocket EQ release are part of the same [MIT-licensed project](../LICENSE) by [@bygaogao](https://github.com/bygaogao). The example tunings, the instrumental *Three Takes*, the original short film and the record artwork ship with this repository. Both language editions use the same recording.

The Windows previews show the WPF controls with simulated device states. The PNG cards come from the desktop card renderer. [SiteAssetsTests.cs](../tests/SiteAssetsTests.cs) creates both sets of images. The [cover renderer](../tools/render-covers.cjs) uses the player’s record and those captures.

## Type and software

[DM Sans](https://github.com/googlefonts/dm-fonts) is distributed under the [SIL Open Font License](OFL.txt). The web font comes from [Breakout](https://github.com/bygaogao/breakout), another project by the same author.

The Windows app uses [ZXing.Net](https://github.com/micjahn/ZXing.Net) for QR encoding and decoding. The [distribution notices](../src/Notices.txt) list the pinned version and licenses.

## Audio

The player draws small local files from [decoded audio](https://developer.mozilla.org/en-US/docs/Web/API/BaseAudioContext/decodeAudioData). The waveform uses the energy of [individual channels](https://developer.mozilla.org/en-US/docs/Web/API/AudioBuffer/getChannelData). Files longer than eight minutes or larger than 32 MiB use a plain progress bar to avoid an extra full decode.

The [desktop](../src/Response.cs) and [browser](peq.js) response models use the [W3C Audio EQ Cookbook](https://www.w3.org/TR/audio-eq-cookbook/). The browser player uses [IIR filters](https://developer.mozilla.org/en-US/docs/Web/API/BaseAudioContext/createIIRFilter) and [gain transitions](https://developer.mozilla.org/en-US/docs/Web/API/AudioParam/setTargetAtTime). [Browser tests](../tests/check-browser.cjs) render test signals in an [OfflineAudioContext](https://developer.mozilla.org/en-US/docs/Web/API/OfflineAudioContext).

The chart covers 20 Hz to 20 kHz. The estimate for headroom also checks the response outside the chart, from DC to the [Nyquist frequency](https://www.w3.org/TR/webaudio-1.0/#dom-baseaudiocontext-samplerate). This estimate describes the combined filter response including the preamp. Actual audio peaks depend on the input signal.

The player requests a [browser exit prompt](https://developer.mozilla.org/en-US/docs/Web/API/Window/beforeunload_event) only for unexported edits. The browser decides whether to display it. An export request hands the download to the browser. The page cannot confirm where or whether the file was saved.

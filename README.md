# AetherSDR
This is BETA software.


A native Windows x64 software-defined radio receiver for RTL-SDR USB dongles and other SDR receivers through SoapySDR. AetherSDR is a self-contained WPF application with a live RF spectrum, scrolling waterfall, stereo FM broadcast decoding, narrowband FM/AM/SSB reception, a band scanner, and WAV audio recording.

![AetherSDR running with a live RTL-SDR dongle](docs/screenshot.jpg)

## Quick start

1. Unzip `AetherSDR-win-x64.zip`.
2. For an RTL-SDR dongle, make sure it is bound to the **WinUSB** driver (use [Zadig](https://zadig.akeo.ie/) if Windows installed a DVB-T driver instead).
3. Run `AetherSDR.exe`.
4. Pick the receiver **Manufacturer** and **Model** in the Hardware card. Realtek, Nooelec, and RTL-SDR Blog models use the bundled RTL-SDR backend directly. Other models use SoapySDR and need `SoapySDR.dll` plus the vendor's SoapySDR module next to `AetherSDR.exe` (see [Other SDR receivers](#other-sdr-receivers-soapysdr)).

The app auto-detects the first RTL-SDR, starts the receiver at 99.500 MHz WFM, and begins playing demodulated audio through the Windows default output device. No .NET runtime installation is needed for the published build.

## Features

- **Live spectrum and waterfall** — 4096-point FFT, peak hold, dBFS grid, frequency axis, hover readout, a draggable VFO marker with passband shading, and 1×–32× zoom that scales both the spectrum and waterfall.
- **Tuning** — click or drag the spectrum to tune, scroll to step, double-click to recenter, type a frequency directly, use the step buttons, or pick a band preset.
- **Demodulation** — WFM (stereo with 19 kHz pilot PLL and selectable 50 µs / 75 µs / Off de-emphasis, with a stereo/mono switch for the 87.5–108 MHz broadcast band), NFM, AM, USB, and LSB with an adjustable SSB carrier offset and one-click **auto-Tune**.
- **Auto mode** — samples the spectrum around the VFO and automatically selects WFM, NFM, AM, USB, or LSB; can be switched off for manual mode selection.
- **Band presets** — FM Broadcast, Airband, Weather, Marine VHF, 2m Ham, 70cm Ham, PMR446, ISM 433, 10m Ham, 12m Ham, and 11m CB.
- **Band scanner** — scans the selected band and stops on the first signal above the squelch threshold (or -55 dBFS when squelch is off).
- **Audio** — WASAPI shared-mode output, output device selection, volume, mute, linked stereo AGC with Off / Fast / Medium / Slow speeds, adjustable audio compressor/limiter (threshold, ratio, attack, release), squelch, and WAV recording at 48 kHz / 16-bit stereo.
- **Receiver selection** — choose from a catalog of SDR manufacturers and models. RTL-SDR models use the bundled `librtlsdr` backend; HackRF, Airspy, SDRplay, LimeSDR, ADALM-PLUTO, Funcube, Ettus USRP, and generic SoapySDR devices use the SoapySDR backend.
- **Hardware control** — device selection and refresh, configurable device-open retries and timeout for a busy dongle, direct sampling (Off / I / Q / Auto) for HF reception below the tuner range, clock source selection (internal/external reference) on receivers that expose it through SoapySDR, offset tuning (100–1000 kHz) to move the LO away from the DC spike, preset sample rates from 1.024 to 2.560 MS/s plus custom rates from 0.900 to 3.200 MS/s with automatic fallback, automatic or manual tuner gain, PPM frequency correction, RTL AGC, Bias-T on supported dongles, and I/Q swap for mirrored dongles.
- **Display appearance** — sliders for spectrum and waterfall color, contrast, brightness, and sensitivity (down to -100 dB), with a one-click reset.
- **Signal scale and sensitivity** — switch the signal readout, segmented meter, and spectrum Y-axis between dBFS and S points, and adjust meter sensitivity from -100 to +30 dB. S points use 3 dB per S-unit, with S9 at -73 dBFS and a calibrated meter up to S9+60 dB.
- **Noise reduction** — switchable NB (noise blanker), ANL (automatic noise limiter), manual notch, and auto-notch, each with its own slider.
- **Status** — live signal meter, stereo lock indicator, audio buffer health, dropped-byte counter, tuner name, and gain step count.
- **Updates** — **Check updates** in the top bar queries the latest GitHub release and reports whether a newer version is available, offering to open the release page.
- **Settings persistence** — all receiver, audio, display, and window settings are saved to `%LOCALAPPDATA%\AetherSDR\settings.json` on exit and restored on the next launch.
- **Diagnostics bundle** — **Diagnostics** in the top bar writes a zip with app/runtime versions, engine status, device and audio info, receiver catalog, settings, and crash logs to `Documents\AetherSDR\Diagnostics`.

## Using AetherSDR

### Tuning

- **Click or drag** the spectrum or waterfall to move the VFO. The VFO can move within the current sample-rate span without retuning the dongle; when it approaches the edge, the hardware center frequency follows automatically.
- **Double-click** the spectrum to recenter the hardware on that frequency.
- **Mouse wheel** steps the VFO by the selected step size.
- **Ctrl+mouse wheel** zooms the spectrum and waterfall around the pointer frequency.
- **Zoom buttons** in the Spectrum & Waterfall header step from 1× to 32× around the VFO; **Reset** returns to the full sample-rate span.
- **Go to MHz** accepts values such as `99.500`, `100.2`, `100000 kHz`, or `100000000 Hz`.
- **Step** offers 1 kHz, 5 kHz, 12.5 kHz, 25 kHz, 100 kHz, and 1 MHz.
- **Band presets** set the mode, bandwidth, step size, scan range, and a sensible default frequency for that band.

### Modes and bandwidth

| Mode | Default bandwidth | Notes |
| --- | --- | --- |
| WFM | 200 kHz | Stereo when a 19 kHz pilot is present; stereo/mono selectable in the 87.5–108 MHz broadcast band |
| NFM | 12.5 kHz | Narrowband voice/data; 5–25 kHz adjustable |
| AM | 10 kHz | Envelope detection; 4–20 kHz adjustable |
| USB | 2.4 kHz | Upper sideband; 1–6 kHz adjustable; adjustable SSB offset |
| LSB | 2.4 kHz | Lower sideband; 1–6 kHz adjustable; adjustable SSB offset |

The bandwidth slider range changes with the selected mode. Changing mode or bandwidth while scanning stops the scan.

### Auto mode

Turn on **AUTO MODE** in the Demodulation card to let AetherSDR classify the waveform around the VFO and select the demodulator automatically. The detector samples a high-resolution FFT around the VFO and looks for:

- Wideband energy spanning roughly 80 kHz or more → **WFM** (200 kHz).
- Energy concentrated on the upper or lower sideband → **USB** or **LSB** (2.4 kHz).
- A dominant centre carrier with symmetric sidebands → **AM** (10 kHz).
- Symmetric narrowband sidebands without a dominant carrier → **NFM** (12.5 kHz).

The mode radio buttons and bandwidth slider are locked while auto mode is on; the detected mode and bandwidth are shown in the UI. If no signal is strong enough to classify, the current mode is kept. Turn **AUTO MODE** off to return to manual selection.

### SSB offset and FM stereo

- **SSB offset** — shown for USB and LSB. It sets the carrier offset from the VFO, from 0.5 to 5.0 kHz (default 1.5 kHz). The minimum is raised to half the selected bandwidth so the passband stays on the chosen sideband.
- **auto-Tune** — estimates the received SSB signal's offset from a high-resolution FFT around the VFO, then moves the offset slider so the passband is centred on the signal. It searches the selected sideband, ignores the opposite sideband, and reports when no signal is strong enough to tune.
- **FM stereo** — the **FM STEREO** switch is active only for WFM inside the 87.5–108 MHz broadcast band. Turn it off for mono reception; outside that band the switch is disabled and stereo decoding remains enabled whenever a pilot is present.
- **De-emphasis** — the **DE-EMPHASIS** selector offers **50 us**, **75 us**, and **Off** for WFM. 50 µs is the default (Europe and most of the world); 75 µs matches North American FM broadcast; Off bypasses the de-emphasis filter. The selector is disabled outside WFM and the choice is restored when the receiver restarts.

### Display appearance and signal scale

The panel below the spectrum and waterfall has two rows of sliders:

- **SPECTRUM** — **COLOR** sets the trace and fill hue (0–360°), **CONTRAST** scales the trace saturation and fill intensity (0.50×–2.00×), **BRIGHTNESS** adjusts the trace and fill brightness (-100% to +100%), and **SENSITIVITY** sets the spectrum floor from -100 dB to -10 dB.
- **WATERFALL** — **COLOR SHIFT** rotates the waterfall palette hue (0–360°), **CONTRAST** stretches or compresses the palette around its midpoint (0.50×–2.00×), **BRIGHTNESS** shifts the palette up or down (-100% to +100%), and **SENSITIVITY** sets the waterfall floor from -100 dB to -10 dB. Changes recolor the existing waterfall history immediately.
- The **↺** button resets both rows to their defaults (spectrum hue 188°, waterfall shift 0°, contrast 1.00×, brightness 0%, sensitivity -100 dB).

**SIGNAL SCALE** in the Demodulation card switches the signal readout, segmented meter, and spectrum Y-axis between:

- **dBFS** — the meter spans -100 to 0 dBFS and the spectrum axis is labeled in dBFS.
- **S Points** — the meter is calibrated in 28 segments of 3 dB from S1 to S9+60 dB, with S9 at -73 dBFS and S1 at -97 dBFS. The readout shows S1–S9 and S9+3 through S9+60 in 3 dB steps, capped at S9+60. The spectrum Y-axis labels and hover readout switch to S points as well. The calibration is fixed to this reference; it is not adjusted per receiver or band.

**SENSITIVITY** next to the scale selector adds a -100 to +30 dB offset to both the signal readout and the segmented meter, shown as a signed dB value (for example `+12 dB` or `-6 dB`). The default is `+0 dB`. The offset applies in both dBFS and S Points modes, so a positive value makes the meter and readout more sensitive and a negative value makes them less sensitive.

### Noise reduction

The **NOISE REDUCTION** card in the left column has four switchable audio-domain processors, each with a slider:

- **NB** — noise blanker. The slider (0–100%) sets how aggressively impulsive noise spikes are blanked; higher values blank shorter spikes above a lower threshold.
- **ANL** — automatic noise limiter. The slider (0–100%) sets the peak-limiting threshold; higher values limit peaks more strongly.
- **NOTCH** — manual notch filter. The slider sets the notch frequency from 50 Hz to 5 kHz; the filter uses a fixed Q of 8.
- **AUTO NOTCH** — automatic notch filter. The slider (0–100%) sets the notch depth. The detector scans 300 Hz–4 kHz for a persistent narrowband tone and tracks it with a notch filter; when no tone is present, the filter bypasses.

All four processors run after demodulation and before squelch, AGC, recording, and audio output.

**AGC** in the Demodulation card selects the linked stereo audio AGC speed:

- **Off** — bypasses the audio AGC (unity gain).
- **Fast** — fast attack and release for quickly changing signal levels.
- **Medium** — the default balanced setting.
- **Slow** — slow attack and release for a steadier background level.

The AGC runs after squelch and before recording and the volume/mute control. The selected mode is restored when the receiver restarts.

The **COMPRESSOR** card adds a linked stereo feed-forward compressor/limiter after the AGC and before recording and volume:

- **Threshold** — -60 to 0 dBFS; compression starts above this level.
- **Ratio** — 1:1 to 20:1; 20:1 acts as a limiter.
- **Attack** — 0.1 to 100 ms; how quickly gain reduction engages.
- **Release** — 10 to 1000 ms; how quickly gain recovers.

The compressor is off by default. Its switch and four sliders are applied live and restored when the receiver restarts.

### Scanner

Select a band preset, then press **Start Scan**. The scanner steps through the band using that preset's step size and stops when the channel power reaches the squelch threshold. If squelch is off, it uses -55 dBFS. Press **Stop Scan** or `Esc` to stop manually.

### Recording

Press **Record** (or `Ctrl+R`) to write demodulated audio to:

```
Documents\AetherSDR\Recordings\aether_YYYYMMDD_HHmmss.wav
```

Recording is 48 kHz, 16-bit stereo PCM. The recording is taken after squelch, AGC, and the compressor/limiter but before the volume/mute control, so changing the speaker volume does not alter the file. The folder button next to Record opens the recordings directory.

### Diagnostics

Press **Diagnostics** in the top bar to create a support bundle at:

```
Documents\AetherSDR\Diagnostics\AetherSDR-diagnostics-YYYYMMDD_HHmmss.zip
```

The bundle contains `app-info.txt` (app and runtime versions, OS, current receiver settings), `receiver-status.json` (full engine status snapshot), `device-info.txt` (selected receiver, detected devices, tuner, and capabilities), `audio-devices.txt`, `receiver-catalog.txt`, `settings.json` when present, and `crash.log` when present. The toast shows the saved filename.

### Other SDR receivers (SoapySDR)

The Hardware card has **Manufacturer** and **Model** selectors above **Device**. The catalog includes:

| Manufacturer | Models | Backend |
| --- | --- | --- |
| Realtek | RTL-SDR R820T, RTL-SDR R820T2, RTL-SDR R828D, RTL-SDR E4000 | Bundled `librtlsdr` |
| Nooelec | NESDR Smart, NESDR Mini 2+ | Bundled `librtlsdr` |
| RTL-SDR Blog | RTL-SDR Blog V3, RTL-SDR Blog V4 | Bundled `librtlsdr` |
| Great Scott Gadgets | HackRF One | SoapySDR |
| Airspy | Airspy R2, Airspy Mini, Airspy HF+ Discovery | SoapySDR |
| SDRplay | RSP1, RSP1A, RSP2, RSPdx, RSPduo | SoapySDR |
| Lime Microsystems | LimeSDR Mini, LimeSDR USB | SoapySDR |
| Analog Devices | ADALM-PLUTO | SoapySDR |
| Funcube | Funcube Dongle Pro+ | SoapySDR |
| Ettus Research | USRP B200, USRP B210 | SoapySDR |
| Generic | SoapySDR Device | SoapySDR |

RTL-SDR models use the bundled `librtlsdr.dll` and need no extra files. All other models load `SoapySDR.dll` from the application folder and ask SoapySDR for the matching driver module. `SoapySDR.dll` and vendor modules are **not bundled** with AetherSDR; install SoapySDR for Windows and copy `SoapySDR.dll` plus the vendor module (for example `hackrfSupport.dll`, `airspySupport.dll`, `sdrplaySupport.dll`, `limeSuiteSupport.dll`, `plutosdrSupport.dll`, `fcdproplusSupport.dll`, or `uhdSupport.dll`) next to `AetherSDR.exe`. See `native/win-x64/README.md` for details.

Selecting a non-RTL model refreshes the device list through SoapySDR. If `SoapySDR.dll` or the vendor module is missing, AetherSDR reports the problem in the status toast and leaves the receiver stopped instead of crashing. Sample rates, gain stages, and optional controls depend on what the selected SoapySDR device exposes; RTL AGC, Bias-T, and direct sampling are RTL-SDR-specific. Only RTL-SDR hardware has been tested with this build; the SoapySDR path is implemented against the SoapySDR C API but has not been verified against physical non-RTL receivers.

### Hardware settings

- **Manufacturer / Model** — choose the receiver family and model. Changing to a different backend stops the current stream and refreshes the device list.
- **Device** — select among detected devices for the chosen manufacturer/model; changing device restarts the stream.
- **Open retries / Open timeout** — controls how AetherSDR handles a busy dongle when starting the receiver. **Open retries** (0–10, default 3) is the number of retries after the first open attempt; **Open timeout** (0.5–10 s, default 2.0 s) is the total retry window. Retries are spaced 250 ms apart and stop when either limit is reached. The settings apply on the next Start Receiver; the error toast reports the number of attempts and elapsed time.
- **Sample rate** — 1.024, 1.536, 2.048, 2.400, or 2.560 MS/s, or **Custom...** for any rate from 0.900 to 3.200 MS/s (enter MS/s, e.g. `1.800`, and click **Apply** or press Enter). Changing rate restarts the stream. If the receiver rejects a custom rate, AetherSDR automatically falls back to the nearest preset and reports the fallback in the toast and status bar.
- **Gain** — auto tuner gain by default. Turn off **Auto gain** to choose one of the tuner's discrete gain steps.
- **PPM correction** — -100 to +100 ppm, applied after a short debounce.
- **Direct sampling** — **Off**, **I**, **Q**, or **Auto**. Off uses the tuner (24 MHz and above). I and Q enable the RTL2832U direct-sampling branches and allow tuning down to 0.5 MHz. Auto uses the Q branch below 24 MHz and turns direct sampling off at 24 MHz and above. Direct sampling is RTL-SDR-only; the selector is disabled for SoapySDR models.
- **Clock source** — lists the reference clock sources reported by the receiver (for example `internal` and `external`) and switches between them live. The selection is remembered for the next start. RTL-SDR dongles do not expose a clock selector through librtlsdr, so the selector shows **Internal** and is disabled; clock source selection is available on SoapySDR receivers whose module reports clock sources.
- **Offset tuning** — shifts the hardware LO away from the tuned VFO by the selected offset (100–1000 kHz, default 500 kHz) so the DC spike falls outside the passband. The VFO readout stays on the tuned frequency while the spectrum center shows the shifted LO. The effective offset is limited to 40% of the sample rate, and the LO is shifted to the other side if the requested direction would leave the tuning range.
- **RTL AGC** — enables the RTL2832U digital AGC.
- **Bias-T** — supplies 5 V on the antenna port on dongles that support it; disabled automatically when unsupported.
- **Swap I/Q** — swaps the I and Q channels (conjugates the complex baseband) to correct a mirrored spectrum. The spectrum, waterfall, and demodulator all follow the setting. On a normal dongle this mirrors the display and may prevent WFM stereo lock, so enable it only when your dongle shows stations on the wrong side of center.

## Shortcuts

| Input | Action |
| --- | --- |
| `Up` / `Down` | Step VFO up / down |
| `PageUp` / `PageDown` | Step VFO by 10× |
| `Ctrl+R` | Start / stop recording |
| `Ctrl+M` | Mute / unmute |
| `Ctrl++` / `Ctrl+-` | Zoom spectrum and waterfall in / out |
| `Ctrl+0` | Reset spectrum zoom |
| `F5` | Refresh device list for the selected receiver |
| `Esc` | Stop scanning |
| Click / drag spectrum | Tune VFO |
| Double-click spectrum | Recenter hardware |
| Mouse wheel over display | Step VFO |

Arrow-key stepping is ignored while a text box, combo box, or slider has focus so those controls keep their normal keyboard behavior.

## Building from source

Requirements:

- Windows 10 or 11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- An RTL-SDR dongle bound to WinUSB for live testing

```powershell
dotnet build AetherSDR.slnx
dotnet test tests/AetherSdr.Core.Tests/AetherSdr.Core.Tests.csproj
```

Run the debug build:

```powershell
dotnet run --project src/AetherSdr.App/AetherSdr.App.csproj
```

Publish a self-contained single-file Windows x64 build:

```powershell
dotnet publish src/AetherSdr.App/AetherSdr.App.csproj -c Release -r win-x64 --self-contained true -o dist/AetherSDR-win-x64
```

The publish folder contains `AetherSDR.exe` plus the three RTL-SDR native DLLs it loads from its own directory:

- `librtlsdr.dll`
- `libusb-1.0.dll`
- `libwinpthread-1.dll`

The native DLLs live in `native/win-x64/` and are copied to the app output automatically. They come from the Osmocom weekly Windows x64 build `rtl-sdr-64bit-20261018.zip` (librtlsdr/libusb).

To use non-RTL receivers, also place `SoapySDR.dll` and the matching vendor SoapySDR module in the publish folder. They are not included in the repository or release zip; see `native/win-x64/README.md`.

## Project layout

```
src/AetherSdr.Core/          Native P/Invoke, DSP, engine, audio and recording
  Native/RtlSdrNative.cs     librtlsdr bindings and device enumeration
  Native/SoapySdrNative.cs   SoapySDR C API bindings for non-RTL receivers
  Receivers/                 Receiver abstraction, model catalog, RTL-SDR and SoapySDR backends
  Dsp/                       FFT, FIR/polyphase filters, biquads, resampler, demodulators
  Engine/SdrEngine.cs        Receiver reader thread, DSP thread, WASAPI output, WAV writer
src/AetherSdr.App/           WPF UI, custom spectrum/waterfall control, styles
tests/AetherSdr.Core.Tests/  Synthetic-signal DSP and receiver-catalog tests
tools/AetherSdr.Smoke/       Live hardware smoke-test console app
tools/make-icon.ps1          Regenerates the application icon
native/win-x64/              x64 librtlsdr runtime DLLs and SoapySDR setup notes
```

### Signal path

1. The selected receiver backend delivers IQ buffers on a dedicated reader thread: `rtlsdr_read_async` for RTL-SDR models, or SoapySDR's stream API for other models.
2. A lock-protected ring buffer decouples USB callbacks from DSP.
3. The DSP thread mixes the VFO to baseband with a 4096-entry NCO table, then applies two polyphase decimation stages.
4. WFM uses a 256 kHz intermediate rate, an FM discriminator, a 19 kHz pilot PLL, a DSB-SC stereo matrix, selectable 50 µs / 75 µs / Off de-emphasis, and audio decimation/resampling to 48 kHz.
5. NFM, AM, and SSB use a ~32 kHz intermediate rate with a channel FIR, mode-specific demodulation, audio band-limiting, and linear resampling to 48 kHz.
6. Noise blanker, ANL, manual notch, and auto-notch run after demodulation, followed by squelch, linked stereo AGC, volume/mute, WASAPI output, and optional WAV recording.
7. A 4096-point Hann-windowed FFT produces the spectrum at up to 25 fps; the UI renders the trace, peak hold, waterfall, and VFO overlay.

## Testing

- `dotnet test` runs 120 tests: synthetic-signal DSP tests covering FFT calibration, polyphase decimation, resampling, AM, NFM, WFM stereo, forced mono, and mono stations, USB, LSB, custom SSB offsets, SSB auto-tune estimation, auto mode classification, broadcast-band boundaries, I/Q swap, ring-buffer wrap/overflow, and AGC; receiver-catalog tests covering manufacturers, models, backend selection, and default model IDs; sample-rate policy tests covering custom-rate validation and nearest-preset fallback; device-open policy tests covering retry/timeout clamping, retry decisions, and retry delay; clock-source policy tests covering requested/current/first-source resolution; AGC mode tests covering Off bypass, Fast/Medium/Slow response ordering, and slow-mode normalization; compressor tests covering disabled bypass, above/below-threshold behavior, ratio, attack, and release; de-emphasis tests covering Off/50 µs/75 µs high-frequency attenuation ordering and the 75/50 µs ratio; settings tests covering JSON round-trip and missing/corrupt-file fallback; update-check tests covering semantic version comparison; diagnostics bundle tests covering text and existing-file zip creation; signal-scale tests covering dBFS formatting, 3 dB S-units, S9+60 capping, and meter normalization; and noise-reduction tests covering impulse blanking, ANL peak limiting, manual notch attenuation, auto-notch tone detection/attenuation, and disabled-chain bypass.
- `dotnet run --project tools/AetherSdr.Smoke` opens the attached dongle and exercises WFM at 2.048/2.4/2.56 MS/s, forced WFM mono, I/Q swap, NFM, AM, USB, LSB, custom SSB offsets, SSB auto-tune, auto mode detection, a virtual audio cable output, and WAV recording. It reports signal level, stereo lock, dropped bytes, spectrum frames, CPU usage, and recording RMS.
- The UI was exercised through Windows UI Automation for frequency entry, mode/bandwidth switching, band presets, spectrum zoom, volume, squelch, mute, gain, PPM, RTL AGC, sample-rate changes, audio-device switching, recording, scanning, stop/start, receiver manufacturer/model selection (39 checks, including all catalog options, the missing-SoapySDR error path, and switching RTL-SDR models while live), display appearance plus signal scale, sensitivity, and noise reduction (58 checks covering all eleven sliders, labels, reset, dBFS/S-points switching, +20/-20/-100 dB readout shifts, S-points offset, NB/ANL/notch/auto-notch switches and labels, and staying live), direct sampling (21 checks covering Off/I/Q/Auto, 10 MHz HF tuning, Auto branch switching, Off-mode clamping to 24 MHz, and staying live), offset tuning (17 checks covering the toggle, 500/800 kHz LO shifts, VFO stability, disabling, and staying live), custom sample rate (23 checks covering the Custom option, 1.800/2.000 MS/s rates, invalid and out-of-range input, automatic fallback from an unsupported 0.900 MS/s rate to 1.024 MS/s, and restoring the preset), device-open retry/timeout (15 checks using a second instance to hold the dongle busy, covering default retries, zero retries, two retries, timeout cutoff, labels, and the primary instance staying live), clock source (9 checks covering the Internal fallback, disabled state on RTL-SDR, stop/start persistence, and staying live), AGC (14 checks covering Off/Fast/Medium/Slow selection, default Medium, staying live, and stop/start persistence), compressor/limiter (23 checks covering the switch, defaults, threshold/ratio/attack/release labels, live updates, stop/start persistence, and restoring defaults), de-emphasis (19 checks covering 50 us/75 us/Off selection, toasts, WFM-only enablement, selection preservation, stop/start persistence, and restoring 50 us), settings persistence (34 checks covering save on exit, JSON contents, restore after relaunch for frequency, volume, squelch, AGC, compressor, offset tuning, custom sample rate, signal scale, sensitivity, display hue, and de-emphasis, plus cleanup), update check (7 checks covering the button, the up-to-date result, re-enablement, and staying live), and diagnostics bundle (21 checks covering the button, toast, zip creation, required entries, app/runtime/OS info, device and tuner info, and the running status snapshot). Non-RTL receiver hardware was not tested because none is attached.

## Troubleshooting

- **No RTL-SDR detected** — confirm the dongle is in WinUSB mode. In Device Manager, the composite device's `Bulk-In, Interface` should use the `WinUSB` service. Use Zadig to replace a DVB-T driver if needed, then press `F5`.
- **`SoapySDR.dll was not found`** — the selected model uses the SoapySDR backend. Copy `SoapySDR.dll` and the vendor module for that receiver next to `AetherSDR.exe`, then press `F5` or reselect the model. RTL-SDR models do not need SoapySDR.
- **No devices found for a SoapySDR model** — check that the vendor's driver/module is installed and that the receiver is not in use by another program. The device must be exposed by the matching SoapySDR module.
- **Sample rate or gain rejected on a SoapySDR receiver** — supported rates and gain stages vary by hardware. Try a lower sample rate or automatic gain; the status toast reports the backend error.
- **Device is busy / could not open** — another SDR program (SDR#, SDR++, rtl_tcp, etc.) is using the dongle. Close it and press Start Receiver. AetherSDR retries automatically using the **Open retries** and **Open timeout** settings in the Hardware card; increase them if the other program takes a moment to release the dongle, or set retries to 0 for an immediate failure.
- **Audio unavailable** — check the selected output device in the Audio card. AetherSDR uses WASAPI shared mode; if the default endpoint is disconnected, pick another device.
- **Update check failed** — the app could not reach the GitHub releases API. Check the internet connection or try again later; the receiver keeps running.
- **Settings not restored** — settings are saved on a normal window close to `%LOCALAPPDATA%\AetherSDR\settings.json`. If the file is missing or corrupt, AetherSDR starts with defaults.
- **Dropped bytes** — lower the sample rate (2.048 MS/s is the safest default) or reduce USB contention. The status bar shows a dropped-byte count if the ring buffer overflows.
- **Sample rate rejected** — some dongles or USB controllers cannot sustain 2.4 or 2.56 MS/s. Use 2.048 MS/s or lower. A rejected custom rate falls back automatically to the nearest preset; the toast and status bar show the rate actually in use.
- **Bias-T disabled** — the attached dongle does not expose Bias-T control through librtlsdr. It is not a software fault.
- **No HF reception below 24 MHz** — set **Direct sampling** to **I**, **Q**, or **Auto**. Auto uses the Q branch below 24 MHz. Many RTL-SDR dongles have no HF input path wired to the antenna connector, so direct sampling may receive only noise or broadcast breakthrough; that is a hardware limitation, not a tuning error.
- **Direct sampling selector disabled** — the selected receiver is not an RTL-SDR model, or the bundled `librtlsdr.dll` does not expose `rtlsdr_set_direct_sampling`.
- **DC spike at the tuned frequency** — enable **Offset tuning** in the Frequency card. The hardware center moves by the selected offset (default 500 kHz) while the VFO stays on the tuned frequency; the spectrum center readout shows the shifted LO.
- **Clock source selector disabled** — the selected receiver does not report clock sources through its backend. RTL-SDR dongles have no clock selector in librtlsdr; use a SoapySDR receiver whose module exposes internal/external clock sources.
- **Mirrored spectrum / stations on the wrong side of center** — enable **Swap I/Q** in the Hardware card. The setting applies live to both the display and demodulator.
- **SmartScreen warning** — the published executable is not code-signed. Choose "More info" → "Run anyway" if you trust the build.

## Limitations

- RTL-SDR dongles are receive-only and typically usable from about 24 MHz to 1.766 GHz depending on the tuner (R820T/R828D). HF reception below 24 MHz requires direct sampling or an upconverter. Direct sampling is selectable as Off / I / Q / Auto and tunes down to 0.5 MHz, but it only works on dongles with an HF path wired to the antenna connector; Auto uses the Q branch below 24 MHz. Offset tuning shifts the LO by up to 1000 kHz, limited to 40% of the selected sample rate. Custom sample rates are accepted from 0.900 to 3.200 MS/s; rates the receiver rejects fall back to the nearest preset, and the actual rate reported by the hardware is used for DSP and the spectrum scale. Device-open retries use a 250 ms delay and a total timeout window; a native open call that blocks inside the driver cannot be interrupted before it returns.
- Non-RTL receivers require a separately installed `SoapySDR.dll` and vendor module. The SoapySDR backend is implemented against the SoapySDR C API but has not been hardware-tested in this build; only RTL-SDR hardware was verified. Frequency range, sample rates, gain controls, clock source availability, and Bias-T support depend on the receiver and its SoapySDR module. Clock source selection is implemented against `SoapySDRDevice_listClockSources`, `SoapySDRDevice_getClockSource`, and `SoapySDRDevice_setClockSource`; RTL-SDR shows a disabled Internal selector.
- WFM stereo is decoded, with a mono option for the 87.5–108 MHz broadcast band; RDS/RBDS, DAB, ADS-B, APRS, trunking, digital voice, and IQ recording are not implemented.
- NFM, AM, USB, and LSB are mono. Noise reduction (NB, ANL, manual notch, and auto-notch) runs in the audio domain after demodulation; there is no equalizer or RF-domain noise blanker. Auto-notch tracks the strongest tone between 300 Hz and 4 kHz.
- S-point readings use a fixed calibration (S9 = -73 dBFS, 3 dB per S-unit, S9+60 maximum). There is no per-receiver or per-band calibration offset.
- The scanner stops on channel power above threshold; it does not decode CTCSS/DCS or identify station names.
- Audio output uses WASAPI shared mode with a 100 ms latency request and a 250 ms jitter buffer. Bluetooth and very small buffers may add latency.
- The app is portable and unsigned; there is no installer or automatic update mechanism.

## Third-party notices

AetherSDR loads and distributes third-party components. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and the `LICENSES/` folder in the published build for details and license texts.

- **librtlsdr** — GPL-2.0. The bundled `librtlsdr.dll` is the unmodified x64 binary from the Osmocom weekly build `rtl-sdr-64bit-20261018.zip`. Source: <https://github.com/librtlsdr/librtlsdr> / <https://osmocom.org/projects/rtl-sdr/wiki>.
- **libusb** — LGPL-2.1. Bundled `libusb-1.0.dll` from the same Osmocom package.
- **NAudio** — MIT. Used for WASAPI output and WAV writing.
- **mingw-w64 runtime** — `libwinpthread-1.dll` from the same Osmocom package.
- **.NET / WPF** — MIT. Bundled by the self-contained publish.
- **SoapySDR** — optional, not bundled. AetherSDR loads a user-supplied `SoapySDR.dll` and vendor modules at runtime for non-RTL receivers. SoapySDR is distributed under the Boost Software License 1.0; vendor modules have their own licenses.

Because the distributed application links against GPL-2.0 `librtlsdr`, redistribution of the combined binary should comply with GPL-2.0. The AetherSDR source is included in this workspace so the build can be reproduced and relinked.

# AetherSDR
This is BETA software.


A native Windows x64 software-defined radio receiver for RTL-SDR USB dongles and other SDR receivers through SoapySDR. AetherSDR is a self-contained WPF application with a live RF spectrum, scrolling waterfall, stereo FM broadcast decoding, narrowband FM/AM/SSB/CW reception, SSB passband tuning, selectable FM IF bandwidth and FM noise reduction, a built-in CW decoder window, automatic noise-floor tracking, a band scanner, and WAV audio recording.

![AetherSDR running with a live RTL-SDR dongle](docs/screenshot.jpg)

## Quick start

1. Unzip `AetherSDR-win-x64.zip`.
2. For an RTL-SDR dongle, make sure it is bound to the **WinUSB** driver (use [Zadig](https://zadig.akeo.ie/) if Windows installed a DVB-T driver instead).
3. Run `AetherSDR.exe`.
4. Pick the receiver **Manufacturer** and **Model** in the Hardware card. Realtek, Nooelec, and RTL-SDR Blog models use the bundled RTL-SDR backend directly. Other models use SoapySDR and need `SoapySDR.dll` plus the vendor's SoapySDR module next to `AetherSDR.exe` (see [Other SDR receivers](#other-sdr-receivers-soapysdr)).

The app auto-detects the first RTL-SDR, starts the receiver at 99.500 MHz WFM, and begins playing demodulated audio through the Windows default output device. No .NET runtime installation is needed for the published build.

## Features

- **Live spectrum and waterfall** — 4096-point FFT, peak hold, dBFS grid, frequency axis, hover readout, a draggable VFO marker with passband shading, and 1×–32× zoom that scales both the spectrum and waterfall.
- **Tuning** — click or drag the spectrum to tune, scroll to step (or zoom, depending on the mouse-wheel setting), double-click to recenter, type a frequency directly, use the step buttons, or pick a band preset.
- **Demodulation** — WFM (stereo with 19 kHz pilot PLL, adjustable stereo pilot lock threshold and maximum stereo blend, selectable 50 µs / 75 µs / Off de-emphasis, and a stereo/mono switch for the 87.5–108 MHz broadcast band), NFM, AM, USB, LSB, and CW. WFM and NFM offer selectable IF bandwidth presets; USB and LSB use independent low/high passband cuts with one-click **auto-Tune**; CW has adjustable pitch and bandwidth.
- **CW Decoder window** — a pop-out CW Decoder child window with a built-in Morse decoder and controls for pitch, bandwidth, decoding speed (5–60 WPM), decode threshold, decoder on/off, decoded text, **Clear**, and **Copy**. It auto-opens for CW and NFM (for repeater identification) and hides on WFM, AM, USB, and LSB.
- **FM noise reduction** — an FM-only **FM NR** slider (0–100%, default Off) combining a strength-controlled high-cut filter with adaptive impulse blanking for WFM and NFM.
- **Automatic noise floor** — the **AUTO NOISE FLOOR** switch in Display controls tracks the live spectrum noise floor and automatically sets the spectrum and waterfall display reference floor.
- **RDS / RBDS** — decodes FM broadcast station name (PS), radiotext (RT), program type (PTY), and clock (CT) from the 57 kHz subcarrier, including in forced-mono mode, and shows them in the Demodulation card.
- **Auto mode** — samples the spectrum around the VFO and automatically selects WFM, NFM, AM, USB, or LSB; can be switched off for manual mode selection.
- **Band presets and band plan** — FM Broadcast, Airband, Weather, Marine VHF, 2m Ham, 70cm Ham, PMR446, ISM 433, 10m Ham, 12m Ham, and 11m CB. **Edit band plan...** in the Band presets card opens an editor for band names, start/end frequency ranges, default modes, and scan steps. The current band is preselected, **Apply** updates the preset buttons and scanner, **Reset defaults** restores the built-in plan, and the plan is saved as `BandPlan`.
- **Band scanner** — scans a band preset, a user-defined range, or a memory bank with three signal-handling modes: **Pause then resume** (default: holds on signals above the squelch threshold or -55 dBFS when squelch is off, then resumes after the adjustable drop delay), **Stop on signal** (stops the scan and resets the button to Start Scan), or **Loop continuously** (keeps stepping through signals). Per-channel dwell is adjustable from 50 to 2000 ms (default 140 ms) and resume delay from 0 to 10,000 ms (default 1500 ms). Audio is muted while scanning and unmuted on stop. **Auto threshold** estimates the scan threshold from the live spectrum noise floor instead of squelch.
- **Memory channels and scan ranges** — save named channels in named memory banks, import channel lists from CSV with an optional bank/group column, and define named start/end/step scan ranges, then select **Band preset**, **Range: <name>**, or **Bank: <name>** as the scan source. Bank scans step through the bank's channels and wrap around.
- **Priority channel and scan skip list** — periodically check a configurable priority frequency while scanning (default off at 121.500 MHz every 5 s; interval 1–60 s) and apply the active scan mode when a priority signal is found. The skip list excludes specific frequencies or frequency ranges from band, range, and bank scans; priority checks are not skipped.
- **Audio** — WASAPI shared-mode output, output device selection, volume, mute, linked stereo AGC with Off / Fast / Medium / Slow presets plus target level, attack, release, and decay controls, adjustable audio compressor/limiter (threshold, ratio, attack, release), squelch, and WAV recording at 48 kHz / 16-bit stereo.
- **Receiver selection** — choose from a catalog of SDR manufacturers and models. RTL-SDR models use the bundled `librtlsdr` backend; HackRF, Airspy, SDRplay, LimeSDR, ADALM-PLUTO, Funcube, Ettus USRP, and generic SoapySDR devices use the SoapySDR backend.
- **Hardware control** — device selection and refresh, device serial pinning to bind a profile to a specific dongle serial, configurable device-open retries and timeout for a busy dongle, direct sampling (Off / I / Q / Auto) for HF reception below the tuner range, clock source selection (internal/external reference) on receivers that expose it through SoapySDR, offset tuning (100–1000 kHz) to move the LO away from the DC spike, automatic or manual I/Q DC offset removal, preset sample rates from 1.024 to 2.560 MS/s plus custom rates from 0.900 to 3.200 MS/s with automatic fallback, automatic or manual tuner gain, a per-band gain calibration table for signal readout and meter corrections, PPM frequency correction, RTL AGC, Bias-T on supported dongles, and I/Q swap for mirrored dongles.
- **Display appearance** — sliders for spectrum and waterfall color, contrast, brightness, and sensitivity (down to -100 dB), with a one-click reset, plus an **AUTO NOISE FLOOR** switch that tracks the noise floor and adjusts the spectrum and waterfall reference automatically.
- **High-DPI scaling** — choose **View → High-DPI scaling** to select **Per-monitor v2 (recommended)** (the default), **Per-monitor**, **System DPI**, or **Windows scaling (unaware)**. Per-monitor v2 renders text, controls, menus, dialogs, and the spectrum/waterfall crisply on each monitor and rescales when the window moves between displays with different DPI. The selection is saved to `settings.json` and `DpiAwareness` in the `[Display]` config section; use **Restart to apply** to relaunch with the selected mode.
- **Font scale** — choose **View → Font scale** to scale interface text from 80% to 150% (80, 90, 100, 110, 120, 130, 140, and 150%; default 100%) independently of Windows DPI scaling. The change applies live to panels, menus, tooltips, dialogs, the frequency readout, and custom-drawn labels, and is saved as `FontScalePercent` in `settings.json` and the `[Display]` config section.
- **Per-monitor window layout** — AetherSDR remembers each monitor's normal window position and size plus its maximized state, keyed by monitor device ID. On launch it restores the layout for the last monitor used; if that monitor is disconnected it falls back to the primary monitor's saved layout (or the default size). Moving or resizing the window updates the active monitor's layout when the move finishes, and other monitors' layouts are preserved. Saved as `LastMonitorId` and `MonitorLayouts` in `settings.json` and the `[Window]` config section.
- **Signal scale and sensitivity** — switch the signal readout, segmented meter, and spectrum Y-axis between dBFS and S points, adjust global meter sensitivity from -100 to +30 dB, and apply per-band gain corrections from the Hardware card. S points use 3 dB per S-unit, with S9 at -73 dBFS and a calibrated meter up to S9+60 dB.
- **Noise reduction** — switchable NB (noise blanker), ANL (automatic noise limiter), manual notch, and auto-notch, each with its own slider.
- **Status** — live signal meter, stereo lock indicator, audio buffer health, dropped-byte counter, tuner name, and gain step count, plus a customizable status bar.
- **Panel visibility** — choose **View → Panels** to show or hide the Frequency, Demodulation, Noise reduction, Compressor, Audio, Hardware, Band presets, Band scanner, and Display controls cards, or use **Show all panels**. Hidden panels stay hidden across launches.
- **Panel layouts** — drag the dividers beside the left and right control panels to resize the docks (220–520 px), then choose **View → Panel layouts** to save the current panel visibility, dock widths, and detached-window state as a named preset. **Default layout** shows all panels, resets dock widths to 320/312, and docks detached windows; **Delete saved preset...** removes presets. Presets and current widths are saved as `PanelLayoutPresets`, `LeftPanelWidth`, and `RightPanelWidth` in `settings.json` and the `[Window]` config section.
- **Detachable panels** — choose **View → Detached windows** to move the Spectrum & waterfall display or any control card (Frequency, Demodulation, Noise reduction, Compressor, Audio, Hardware, Band presets, Band scanner, Display controls) into its own resizable window. Each detached window has a **Dock** button, and closing it also docks the panel. **Dock all panels** returns everything to the main window, and a placeholder with **Dock spectrum** appears when the display is detached. Detached panels stay live, follow the active theme and font scale, remember their position, size, monitor, and maximized state, and restore on the next launch. Saved as `DetachedPanels` and `DetachedPanelLayouts` in `settings.json` and the `[Window]` config section.
- **Mouse-wheel behavior** — choose **View → Mouse wheel** to make the wheel step by the selected step size or by a fixed 1 kHz, 5 kHz, 12.5 kHz, 25 kHz, 100 kHz, or 1 MHz step, or to zoom the spectrum and waterfall. In Zoom spectrum mode, scroll zooms and `Ctrl+scroll` steps; otherwise scroll steps and `Ctrl+scroll` zooms. The choice is saved across launches.
- **Status bar customization** — choose **View → Status bar** to toggle Receiver status, Sample rate, Tuner, FFT size, Hint, Audio output, and Buffer status independently, or use **Show all status items**. Changes update live and are saved across launches.
- **Confirmation dialogs** — stopping the receiver, overwriting an existing recording, and exiting AetherSDR show a themed confirmation dialog with a safe Cancel option.
- **Accessibility** — controls expose UI Automation names and descriptive help text for screen readers, including band preset buttons, the spectrum/waterfall display, signal meter, and confirmation dialog buttons; dynamic buttons announce their current action.
- **Updates** — **Check updates** in the top bar queries the latest GitHub release and reports whether a newer version is available, offering to open the release page.
- **Window modes** — **View** in the top bar opens Mini mode (compact 560×260 tuning/status view), Always on top, Full screen (`F11`), and Minimize to tray. The tray icon restores the window on click or double-click and offers Show, Mini mode, Always on top, Full screen, and Exit.
- **Keyboard shortcuts editor** — choose **View → Keyboard shortcuts...** to remap 14 actions: frequency stepping, recording, mute, zoom, device refresh, full screen, mini mode, always on top, and minimize to tray. Select **Change**, press the new combination, resolve conflicts, reset individual rows or all defaults, and select **Save**; changes apply immediately, update menu gesture labels, tooltips, and accessible help text, and persist in `settings.json` and the `[Shortcuts]` config section.
- **Themes** — Dark, Light, and High contrast themes switch the entire interface live, including panels, controls, spectrum/waterfall axes, tooltips, and the window title bar. Choose **View → Theme**; the selection is saved across launches.
- **Accent color** — choose Cyan, Blue, Purple, Pink, Red, Orange, Yellow, or Green under **View → Accent color**; the accent updates buttons, sliders, toggles, selections, badges, focus borders, and gradients live in every theme and is saved across launches.
- **Settings persistence and config file** — all receiver, audio, AGC, FM stereo, FM noise reduction, SSB passband, CW, and CW decoder settings, display (including automatic noise floor), window, theme, accent color, panel, status-bar, mouse-wheel, high-DPI scaling, font scaling, per-monitor window layout, panel widths and layout presets, detached panels and detached window layouts, keyboard-shortcut settings (including Always on top and Mini mode), band plan edits, pinned device serial, and scanner settings (dwell, resume delay, scan mode, source, ranges, memory banks, skip list, priority channel, and automatic threshold) are saved to `%LOCALAPPDATA%\AetherSDR\settings.json` and restored on the next launch. A user-editable `AetherSDR.ini` (or `AetherSDR.json`) config file next to `AetherSDR.exe` takes precedence when present; **Config** in the top bar creates it and shows its path.
- **Diagnostics bundle** — **Diagnostics** in the top bar writes a zip with app/runtime versions, engine status, device and audio info, receiver catalog, settings, and crash logs to `Documents\AetherSDR\Diagnostics`.

## Using AetherSDR

### Tuning

- **Click or drag** the spectrum or waterfall to move the VFO. The VFO can move within the current sample-rate span without retuning the dongle; when it approaches the edge, the hardware center frequency follows automatically.
- **Double-click** the spectrum to recenter the hardware on that frequency.
- **Mouse wheel** steps the VFO by the behavior selected under **View → Mouse wheel** (default: the selected step size). Choose a fixed step of 1 kHz, 5 kHz, 12.5 kHz, 25 kHz, 100 kHz, or 1 MHz, or **Zoom spectrum** to make scroll zoom the spectrum and waterfall around the pointer.
- **Ctrl+mouse wheel** zooms in step modes; in **Zoom spectrum** mode it steps by the selected step size instead.
- **Zoom buttons** in the Spectrum & Waterfall header step from 1× to 32× around the VFO; **Reset** returns to the full sample-rate span.
- **Go to MHz** accepts values such as `99.500`, `100.2`, `100000 kHz`, or `100000000 Hz`.
- **Step** offers 1 kHz, 5 kHz, 12.5 kHz, 25 kHz, 100 kHz, and 1 MHz.
- **Band presets** set the mode, bandwidth, step size, scan range, and a sensible default frequency for that band. Use **Edit band plan...** to change a band's name, start/end range, mode, or step; the default frequency is preserved when still inside the new range and clamped otherwise, and changing the mode selects that mode's default bandwidth.

### Modes and bandwidth

| Mode | Default bandwidth | Notes |
| --- | --- | --- |
| WFM | 200 kHz | Stereo when a 19 kHz pilot is present; stereo/mono selectable in the 87.5–108 MHz broadcast band; IF bandwidth presets 80, 100, 120, 150, 180, 200, 230, 250 kHz plus Custom |
| NFM | 12.5 kHz | Narrowband voice/data; IF bandwidth presets 5, 6.25, 8, 10, 12.5, 15, 20, 25 kHz plus Custom; FM NR; CW Decoder available for repeater identification |
| AM | 10 kHz | Envelope detection; 4–20 kHz adjustable |
| USB | 2.4 kHz | Upper sideband; independent low cut 50–1000 Hz and high cut 500–6000 Hz (minimum 200 Hz width); adjustable SSB passband and auto-Tune |
| LSB | 2.4 kHz | Lower sideband; independent low cut 50–1000 Hz and high cut 500–6000 Hz (minimum 200 Hz width); adjustable SSB passband and auto-Tune |
| CW | 300 Hz | Continuous wave (Morse); pitch 300–1200 Hz (default 700 Hz), bandwidth 50–2000 Hz; CW Decoder window |

The bandwidth slider range changes with the selected mode. Changing mode or bandwidth while scanning stops the scan.

### Auto mode

Turn on **AUTO MODE** in the Demodulation card to let AetherSDR classify the waveform around the VFO and select the demodulator automatically. The detector samples a high-resolution FFT around the VFO and looks for:

- Wideband energy spanning roughly 80 kHz or more → **WFM** (200 kHz).
- Energy concentrated on the upper or lower sideband → **USB** or **LSB** (2.4 kHz).
- A dominant centre carrier with symmetric sidebands → **AM** (10 kHz).
- Symmetric narrowband sidebands without a dominant carrier → **NFM** (12.5 kHz).

Auto mode selects WFM, NFM, AM, USB, or LSB; select CW manually. The mode radio buttons and bandwidth slider are locked while auto mode is on; the detected mode and bandwidth are shown in the UI. If no signal is strong enough to classify, the current mode is kept. Turn **AUTO MODE** off to return to manual selection.

### SSB passband, CW decoder, and FM controls

- **SSB passband tuning** — shown for USB and LSB in place of the single bandwidth slider. **LOW CUT** sets the lower audio passband edge from 50 to 1000 Hz (default 300 Hz) and **HIGH CUT** sets the upper edge from 500 to 6000 Hz (default 2700 Hz). The passband readout shows the current cuts (for example `300-2700 Hz`), the width is the high cut minus the low cut, and the cuts are normalized to keep at least a 200 Hz width: raising the low cut above the high cut pushes the high cut up, and lowering the high cut below the low cut pushes the low cut down. The single bandwidth panel is hidden for SSB.
- **auto-Tune** — in the SSB passband header. It estimates the received SSB signal's centre frequency from a high-resolution FFT around the VFO, keeps the current passband width, and moves the low and high cuts so the passband is centred on the signal. It searches the selected sideband, ignores the opposite sideband, and reports when no signal is strong enough to tune or the receiver is stopped. The legacy `SsbOffsetHz` value is kept in sync with the passband centre for compatibility and diagnostics.
- **CW** — continuous-wave (Morse) demodulation with an adjustable BFO tone. **CW PITCH** (300–1200 Hz, default 700 Hz) sets both the received audio tone and the decoder tone; **BANDWIDTH** (50–2000 Hz, default 300 Hz) narrows the channel filter around the pitch. The CW pitch slider is shown in the Demodulation card in CW mode, and the same pitch is available in the CW Decoder window.
- **CW Decoder window** — click **CW Decoder** in the Demodulation card, or let it open automatically. The pop-out child window contains the built-in Morse decoder: a **DECODER** on/off switch (default on), **CW PITCH** (300–1200 Hz), **CW BANDWIDTH** (50–2000 Hz, enabled in CW mode only), **DECODER SPEED** (5–60 WPM, default 20), **DECODE THRESHOLD** (5–95% of nominal tone amplitude, default 35%), the decoded text with a character count, **Clear**, and **Copy** with a status message. The header reports `Listening`, `Tone detected`, `Receiving`, `Decoder off`, or `Off` with the selected WPM. The decoder runs on demodulated audio after the compressor and before the volume/mute control and does not alter the audio you hear. The window auto-opens for CW and NFM (so an NFM repeater identifier tone can be decoded by matching the pitch to the identifier tone), stays hidden on WFM, AM, USB, and LSB, and also hides in Mini mode, full screen, and when minimized. Closing the window hides it until you press **CW Decoder** again or change mode; switching modes resets that user-hide state. The decoder text is not persisted across restarts.
- **FM IF bandwidth** — shown for WFM and NFM. Pick a preset in the **IF BANDWIDTH** list: WFM offers 80, 100, 120, 150, 180, 200, 230, and 250 kHz; NFM offers 5, 6.25, 8, 10, 12.5, 15, 20, and 25 kHz. The list also shows **Custom** when the current bandwidth does not match a preset; use the main **BANDWIDTH** slider to set an arbitrary width (WFM 100–250 kHz, NFM 5–25 kHz). Choosing a preset updates the slider and applies the new IF bandwidth live.
- **FM noise reduction** — shown for WFM and NFM. **FM NR** runs from 0 to 100% (default `Off` at 0%); it combines a 4th-order high-cut filter whose cutoff moves from 15 kHz at low settings down to 3 kHz at 100% with an adaptive impulse blanker. At 0% the processor is bypassed. It runs on the demodulated stereo audio after the Noise reduction card (NB/ANL/notch) and before squelch, AGC, compressor, recording, and volume, and has no effect in AM, USB, LSB, or CW.
- **FM stereo** — the **FM STEREO** switch is active only for WFM inside the 87.5–108 MHz broadcast band. Turn it off for mono reception; outside that band the switch is disabled and stereo decoding remains enabled whenever a pilot is present.
- **Pilot lock threshold and stereo blend** — shown for WFM in the broadcast band. **PILOT LOCK THRESHOLD** sets the pilot amplitude needed to start blending stereo (0.5–8.0%, default 1.5%); lower values lock weaker stations, while higher values reject false stereo on noisy signals. **STEREO BLEND** limits maximum stereo separation from 0 to 100% (default 100%); 0% forces mono while keeping the pilot PLL and RDS decoder running. Both controls are restored on receiver restart and saved in settings.
- **RDS / RBDS** — for WFM in the 87.5–108 MHz band, the **RDS / RBDS** panel shows station name (PS), program type (PTY), local clock (CT), and radiotext (RT) once block synchronization succeeds; until then it shows `No RDS` and placeholders. RDS is decoded from the 57 kHz subcarrier even when stereo is turned off or stereo blend is 0%, and the panel hides outside WFM broadcast.
- **De-emphasis** — the **DE-EMPHASIS** selector offers **50 us**, **75 us**, and **Off** for WFM. 50 µs is the default (Europe and most of the world); 75 µs matches North American FM broadcast; Off bypasses the de-emphasis filter. The selector is disabled outside WFM and the choice is restored when the receiver restarts.

### Display appearance and signal scale

The panel below the spectrum and waterfall has two slider rows and an automatic noise-floor row:

- **SPECTRUM** — **COLOR** sets the trace and fill hue (0–360°), **CONTRAST** scales the trace saturation and fill intensity (0.50×–2.00×), **BRIGHTNESS** adjusts the trace and fill brightness (-100% to +100%), and **SENSITIVITY** sets the spectrum floor from -100 dB to -10 dB.
- **WATERFALL** — **COLOR SHIFT** rotates the waterfall palette hue (0–360°), **CONTRAST** stretches or compresses the palette around its midpoint (0.50×–2.00×), **BRIGHTNESS** shifts the palette up or down (-100% to +100%), and **SENSITIVITY** sets the waterfall floor from -100 dB to -10 dB. Changes recolor the existing waterfall history immediately.
- **AUTO NOISE FLOOR** — turn on the switch to track the live noise floor and adjust the display reference automatically. AetherSDR estimates the noise floor from the 25th percentile of the current spectrum, smooths the estimate, and sets both the **SPECTRUM SENSITIVITY** and **WATERFALL SENSITIVITY** sliders to the rounded reference floor (noise floor minus 15 dB, clamped to -100 to -10 dB). The row shows the estimate (for example `-62.0 dBFS`) and the hint reports `Noise floor -62.0 dBFS · reference -77 dB`. The two sensitivity sliders are disabled while automatic mode is on; turn the switch off to return to manual sensitivity, or use **↺**, which resets both rows and turns automatic noise floor off. The switch state is saved as `AutoNoiseFloorEnabled` in `settings.json` and the `[Display]` config section. It changes only the display reference, not the signal readout, S-meter offset, or the scanner's Auto threshold.
- The **↺** button resets both rows to their defaults (spectrum hue 188°, waterfall shift 0°, contrast 1.00×, brightness 0%, sensitivity -100 dB) and turns **AUTO NOISE FLOOR** off.

**SIGNAL SCALE** in the Demodulation card switches the signal readout, segmented meter, and spectrum Y-axis between:

- **dBFS** — the meter spans -100 to 0 dBFS and the spectrum axis is labeled in dBFS.
- **S Points** — the meter is calibrated in 28 segments of 3 dB from S1 to S9+60 dB, with S9 at -73 dBFS and S1 at -97 dBFS. The readout shows S1–S9 and S9+3 through S9+60 in 3 dB steps, capped at S9+60. The spectrum Y-axis labels and hover readout switch to S points as well. The S-point reference is fixed (S9 = -73 dBFS, 3 dB per S-unit); per-band corrections are applied separately through the gain calibration table.

**SENSITIVITY** next to the scale selector adds a -100 to +30 dB offset to both the signal readout and the segmented meter, shown as a signed dB value (for example `+12 dB` or `-6 dB`). The default is `+0 dB`. The offset applies in both dBFS and S Points modes, so a positive value makes the meter and readout more sensitive and a negative value makes them less sensitive.

**GAIN CALIBRATION** in the Hardware card opens the gain calibration table, with one correction field for each of the eleven band presets. Enter a correction from -100 to +30 dB (0.1 dB resolution; default `0` dB) to offset the signal readout and segmented meter for that band. The correction is added to the global sensitivity offset and applies in both dBFS and S Points modes; positive values raise the displayed signal and negative values lower it. The active band is resolved from the VFO frequency, preferring the selected band preset when ranges overlap (70cm Ham and ISM 433). Frequencies outside all band presets use no per-band correction. The Hardware card shows the active band's correction, and the table is saved as `GainCalibrationTable` in `settings.json` and the `[Display]` config section. **Reset all** sets every band to 0 dB, and **Cancel** discards changes.

### Noise reduction

The **NOISE REDUCTION** card in the left column has four switchable audio-domain processors, each with a slider:

- **NB** — noise blanker. The slider (0–100%) sets how aggressively impulsive noise spikes are blanked; higher values blank shorter spikes above a lower threshold.
- **ANL** — automatic noise limiter. The slider (0–100%) sets the peak-limiting threshold; higher values limit peaks more strongly.
- **NOTCH** — manual notch filter. The slider sets the notch frequency from 50 Hz to 5 kHz; the filter uses a fixed Q of 8.
- **AUTO NOTCH** — automatic notch filter. The slider (0–100%) sets the notch depth. The detector scans 300 Hz–4 kHz for a persistent narrowband tone and tracks it with a notch filter; when no tone is present, the filter bypasses.

All four processors run after demodulation and before squelch, AGC, recording, and audio output.

**AGC** in the Demodulation card selects the linked stereo audio AGC preset and lets you fine-tune its time constants:

- **Off** — bypasses the audio AGC (unity gain).
- **Fast** — preset target 12%, attack 10 ms, release 80 ms, decay 150 ms.
- **Medium** — the default preset: target 12%, attack 25 ms, release 300 ms, decay 500 ms.
- **Slow** — preset target 12%, attack 80 ms, release 1200 ms, decay 2000 ms.

Selecting Fast, Medium, or Slow loads its preset into the sliders; adjust them for custom values:

- **Target level** — 1–50% (default 12%), the target audio RMS level.
- **Attack** — 1–1000 ms (default 25 ms), how quickly gain reduces when audio gets louder.
- **Release** — 10–5000 ms (default 300 ms), how quickly gain rises when audio gets quieter.
- **Decay** — 10–10000 ms (default 500 ms), how quickly gain returns toward unity when audio is inactive or silent.

The AGC runs after squelch and before recording and the volume/mute control. The selected mode and custom slider values are restored when the receiver restarts and are saved in settings/config.

The **COMPRESSOR** card adds a linked stereo feed-forward compressor/limiter after the AGC and before recording and volume:

- **Threshold** — -60 to 0 dBFS; compression starts above this level.
- **Ratio** — 1:1 to 20:1; 20:1 acts as a limiter.
- **Attack** — 0.1 to 100 ms; how quickly gain reduction engages.
- **Release** — 10 to 1000 ms; how quickly gain recovers.

The compressor is off by default. Its switch and four sliders are applied live and restored when the receiver restarts.

### Band plan

Press **Edit band plan...** in the Band presets card to open the band plan editor. It preselects the currently active band and shows that band's name, start and end frequencies (MHz, or with `kHz`/`Hz` suffixes), default demodulation mode (`WFM`, `NFM`, `AM`, `USB`, or `LSB`), and scan step (kHz). Select another band from the **Band** list to edit it.

**Update band** validates the entry before changing the working plan: names are required, unique (case-insensitive), and limited to 40 characters; frequencies must be between 0.5 and 1766 MHz with end greater than start; and the step must be between 0.1 and 5000 kHz. The default tuning frequency stays at its previous value if it remains inside the new range, or is clamped into the new range. Changing the mode sets the band's default bandwidth for that mode. Select **Apply** to rebuild the Band presets buttons, update the scanner range/step, migrate gain-calibration entries when a band is renamed, save the plan, and show a **Band plan updated** toast. **Cancel** discards all edits. **Reset defaults** restores the built-in 11-band plan in the dialog; select **Apply** to save it. The plan is saved as `BandPlan` in `settings.json` and the `[Receiver]` config section, and the built-in default plan is stored as an empty value.

### Scanner

Choose a **Scan source** in the Band scanner card: **Band preset** (uses the selected band preset's range and step), **Range: <name>** (uses a saved range's start, end, and step), or **Bank: <name>** (steps through the bank's named channels and wraps back to the first channel). Press **Start Scan**. The scanner pauses on each channel for the **DWELL TIME** (50–2000 ms, default 140 ms).

By default, **Scan mode** controls what happens when channel power reaches the squelch threshold (or -55 dBFS when squelch is off):

- **Pause then resume** (default) — holds on the signal and shows `Found ...`; the scan stays active. When the signal drops below the threshold, the scanner waits for the **RESUME DELAY** (0–10,000 ms, default 1500 ms), then resumes with the next channel. If the signal returns during the delay, the scanner keeps holding and restarts the delay after it drops again.
- **Stop on signal** — stops the scan, resets the button to **Start Scan**, shows `Found ...`, and shows a signal-found toast.
- **Loop continuously** — keeps stepping through channels even while signals are present, so every channel in the source is visited.

Turn on **Auto threshold** in the Band scanner card to estimate the threshold from the live spectrum instead of using squelch. AetherSDR takes the 25th percentile per-bin noise floor, scales it for the channel bandwidth using the actual sample rate and 4096-point FFT, adds a 3 dB margin, and clamps the result to -95 to -10 dBFS. The card shows the current threshold and noise floor (for example `Auto threshold: -34.7 dBFS (noise floor -37.7 dBFS)`), and the setting is saved as `ScanAutoThreshold` in `settings.json` and the `[Receiver]` config section. While a scan is active, audio is muted regardless of the Mute switch; **Stop Scan**, Stop on signal, and `Esc` restore audio and switch Mute off. If Start Scan fails, mute is left unchanged.

Changing the dwell slider updates the current channel's remaining pause, and changing the resume slider updates an active resume countdown. Press **Stop Scan** or `Esc` to stop manually.

**Edit scan ranges** opens the scan range dialog. Enter an optional name (up to 40 characters), start and end frequencies in MHz (or with `kHz`/`Hz` suffixes), and a step in kHz. End must be greater than start, step is clamped to 100 Hz–5 MHz (default 25 kHz), and duplicate names are rejected. Saved ranges appear as `Range: <name>` in the Scan source list.

**Edit memory banks** opens the memory bank dialog. Add or update named banks and named channels with frequencies from 0.5 to 1766 MHz; duplicate bank or channel names are rejected. Saved banks appear as `Bank: <name>` in the Scan source list. A bank scan starts on the current VFO if it matches a channel, otherwise on the first channel, and skips channels in the skip list. **Import CSV...** reads a CSV with a frequency column (`Frequency`, `Freq`, `MHz`, `kHz`, or `Hz`; default MHz, with unit suffixes accepted), an optional name column (`Name`, `Channel`, `Label`, `Station`, etc.), and an optional bank column (`Bank`, `Group`, `Category`, or `List`). Without a bank column, channels go into the selected bank or a bank named after the file; rows with a bank column create or reuse those banks. Existing channel names update their frequency, invalid or out-of-range rows are skipped and reported, and imported channels are staged until **Apply**.

**Edit scan skip list** opens a multiline list of frequencies and ranges to skip during scanning. Enter one entry per line or separate entries with commas or semicolons. Frequencies use MHz by default and accept `kHz`/`Hz` suffixes; ranges use `-` or `..` (for example `145.5-146` or `433.92`). Entries are sorted, merged, and saved in compact form. Skip entries apply to band, range, and bank scans and are ignored by priority checks.

Turn on the **Priority channel** switch to check a priority frequency periodically while scanning. **Set priority channel** opens a dialog for the frequency (0.5–1766 MHz, default 121.500 MHz) and check interval (1–60 s, default 5 s). Every interval the scanner tunes to the priority frequency for the current dwell time; if it is above threshold, **Stop on signal** stops the scan, **Pause then resume** holds on the priority channel, and **Loop continuously** shows a priority toast and continues scanning. The Band scanner card shows the current priority configuration and On/Off state.

Dwell, resume delay, scan mode, scan source, scan ranges, memory banks, skip list, priority channel, and automatic threshold are saved in `settings.json` and the `[Receiver]` config section.

### Recording

Press **Record** (or `Ctrl+R`) to write demodulated audio to:

```
Documents\AetherSDR\Recordings\aether_YYYYMMDD_HHmmss.wav
```

Recording is 48 kHz, 16-bit stereo PCM. The recording is taken after squelch, AGC, and the compressor/limiter but before the volume/mute control, so changing the speaker volume does not alter the file. If a file with the same timestamp already exists, AetherSDR asks for confirmation before overwriting it. The folder button next to Record opens the recordings directory.

### Diagnostics

Press **Diagnostics** in the top bar to create a support bundle at:

```
Documents\AetherSDR\Diagnostics\AetherSDR-diagnostics-YYYYMMDD_HHmmss.zip
```

The bundle contains `app-info.txt` (app and runtime versions, OS, current receiver settings, band plan band count and default/custom status, scan dwell and resume delay, scan skip list, scan mode and source, scan range and memory bank counts, priority channel configuration, pinned device serial, automatic scan threshold state and estimate, scan audio mute state, DC offset mode and applied/manual I/Q offsets, AGC mode and target/attack/release/decay values, FM stereo pilot threshold and blend values, CW pitch, bandwidth, decoder state, WPM, threshold and window visibility, SSB low/high cuts and width, FM IF bandwidth and FM noise reduction, automatic noise floor enabled/estimate/reference, RDS sync state and decoded PS/PTY/clock/radiotext, configured and active high-DPI scaling modes, the current font scale, detached panels, gain calibration table, and the current display scale), `receiver-status.json` (full engine status snapshot including RDS and CW decoder state), `device-info.txt` (selected receiver, detected devices, tuner, and capabilities), `audio-devices.txt`, `receiver-catalog.txt`, `settings.json` when present, and `crash.log` when present. The toast shows the saved filename.

### Config file

AetherSDR reads an optional user-editable config file on startup. It looks for `AetherSDR.json` first, then `AetherSDR.ini`, next to `AetherSDR.exe`; if neither is found it checks `%LOCALAPPDATA%\AetherSDR`. The first file found takes precedence over `settings.json`.

Press **Config** in the top bar to create `AetherSDR.ini` next to the executable (or in `%LOCALAPPDATA%\AetherSDR` if the app folder is not writable) and show its full path. The INI file is grouped into `[General]`, `[Receiver]`, `[Audio]`, `[NoiseReduction]`, `[Display]`, `[Shortcuts]`, and `[Window]` sections; keys match the JSON property names. Booleans accept `true`/`false` (also `1`/`0`, `yes`/`no`, `on`/`off`), enums use their names (for example `Mode=WFM`, `AgcMode=Medium`, `FmDeEmphasis=Us50`), and numbers use invariant decimal notation. Unknown keys and invalid values are ignored.

AGC slider values are stored as `AgcTargetLevelPercent` (1–50%, default 12), `AgcAttackMs` (1–1000, default 25), `AgcReleaseMs` (10–5000, default 300), and `AgcDecayMs` (10–10000, default 500) in the `[Audio]` section; FM stereo controls are stored as `FmPilotLockThresholdPercent` (0.5–8.0, default 1.5) and `FmStereoBlendPercent` (0–100, default 100) in `[Receiver]`. FM noise reduction is stored as `FmNoiseReductionPercent` (0–100, default 0) in `[Audio]`; SSB passband cuts are stored as `SsbLowCutHz` (50–1000, default 300) and `SsbHighCutHz` (500–6000, default 2700) in `[Receiver]`, with `SsbOffsetHz` kept in sync as the passband centre; CW settings are stored in `[Receiver]` as `CwPitchHz` (300–1200, default 700), `CwBandwidthHz` (50–2000, default 300), `CwDecoderEnabled` (default `true`), `CwDecoderWpm` (5–60, default 20), and `CwDecoderThresholdPercent` (5–95, default 35); automatic noise floor is stored as `AutoNoiseFloorEnabled` (default `false`) in `[Display]`. On exit AetherSDR writes the active config file in its existing format (INI or JSON) and also updates `settings.json`. If the config file is missing or corrupt, the app falls back to `settings.json` or defaults. The `[General]` section includes `Theme` (`Dark`, `Light`, or `HighContrast`) and `AccentColor` (`Cyan`, `Blue`, `Purple`, `Pink`, `Red`, `Orange`, `Yellow`, or `Green`). The `[Display]` section includes `WheelMode` (`SelectedStep`, `Step1kHz`, `Step5kHz`, `Step12_5kHz`, `Step25kHz`, `Step100kHz`, `Step1MHz`, or `Zoom`) and `DpiAwareness` (`PerMonitorV2`, `PerMonitor`, `System`, or `Unaware`; default `PerMonitorV2`), `FontScalePercent` (80, 90, 100, 110, 120, 130, 140, or 150; default 100), and `AutoNoiseFloorEnabled` (default `false`). `GainCalibrationTable` stores a compact JSON object mapping band names to signal gain corrections in dB (for example `{"2m Ham":4.5,"11m CB":12}`); values are clamped to -100 to +30 dB and zero entries are omitted. The `[Receiver]` section includes `BandPlan` (compact JSON array of band presets with `Name`, `RangeLabel`, `StartHz`, `EndHz`, `DefaultHz`, `StepHz`, `Mode`, and `BandwidthHz`; omitted when the built-in default plan is active; modes are `WFM`, `NFM`, `AM`, `USB`, `LSB`, or `CW`; frequencies are clamped to 0.5–1766 MHz; step is clamped to 100 Hz–5 MHz; invalid or corrupt plans fall back to the 11-band default), `PinnedDeviceSerial` (trimmed dongle serial bound to this profile; empty means any matching device), `DcOffsetMode` (`Off`, `Auto`, or `Manual`; default `Off`), `DcOffsetManualI` and `DcOffsetManualQ` (manual I/Q offsets in ADC codes, clamped to -50 to +50; default `0`), `ScanDwellMs` (per-channel scan pause from 50 to 2000 ms; default 140), `ScanResumeDelayMs` (delay after a signal drops before resuming from 0 to 10,000 ms; default 1500), `ScanMode` (`Pause`, `Stop`, or `Loop`; default `Pause`), `ScanSource` (`band`, `range:<name>`, or `bank:<name>`; default `band`), `ScanRanges` (compact JSON array of named ranges with `Name`, `StartHz`, `EndHz`, and `StepHz`; step clamped to 100 Hz–5 MHz), `MemoryBanks` (compact JSON array of named banks with `Channels` containing `Name` and `FrequencyHz`), `ScanSkipList` (semicolon-separated compact frequencies/ranges in MHz, for example `145.5-146;433.92`), `PriorityEnabled` (default `false`), `PriorityFrequencyHz` (0.5–1766 MHz; default `121500000`), and `PriorityIntervalMs` (1000–60,000 ms; default `5000`). The `[Window]` section includes `AlwaysOnTop`, `MiniMode`, `LastMonitorId` and `MonitorLayouts` (per-monitor layout entries in the form `monitorId|left|top|width|height|maximized`, separated by semicolons), `DetachedPanels` (semicolon-separated panel IDs such as `Spectrum;Frequency;Hardware`), `DetachedPanelLayouts` (entries in the form `panelId|monitorId|left|top|width|height|maximized`, separated by semicolons), `LeftPanelWidth` and `RightPanelWidth` (docked panel widths in device-independent pixels, clamped to 220–520; defaults 320 and 312), `PanelLayoutPresets` (compact JSON array of named layout snapshots), the panel visibility keys (`ShowFrequencyPanel`, `ShowDemodulationPanel`, `ShowNoiseReductionPanel`, `ShowCompressorPanel`, `ShowAudioPanel`, `ShowHardwarePanel`, `ShowBandPresetsPanel`, `ShowBandScannerPanel`, `ShowDisplayControlsPanel`), and the status-bar keys (`ShowStatusReceiver`, `ShowStatusSampleRate`, `ShowStatusTuner`, `ShowStatusFft`, `ShowStatusHint`, `ShowStatusAudio`, `ShowStatusBuffer`), alongside the window size and maximized state. All panel and status-bar keys default to `true`; `WheelMode` defaults to `SelectedStep`. The `[Shortcuts]` section stores `ShortcutStepUp`, `ShortcutStepDown`, `ShortcutStepPageUp`, `ShortcutStepPageDown`, `ShortcutToggleRecord`, `ShortcutToggleMute`, `ShortcutZoomIn`, `ShortcutZoomOut`, `ShortcutResetZoom`, `ShortcutRefreshDevices`, `ShortcutToggleFullScreen`, `ShortcutToggleMiniMode`, `ShortcutToggleAlwaysOnTop`, and `ShortcutMinimizeToTray`. Shortcut values use `Ctrl`, `Alt`, and `Shift` modifiers in that order followed by the key (for example `Ctrl+Shift+M`, `Ctrl++`, `Ctrl+-`, `Ctrl+0`, `Up`, `F5`); invalid, duplicate, reserved, or Windows-key combinations fall back to the action's default or leave it unassigned.

### Window modes

Press **View** in the top bar to open the window-mode menu:

- **Mini mode** — switches to a compact 560×260 tuning/status view with frequency, mode/bandwidth, signal, live status, sample rate, a tune entry, step buttons, Start/Stop, Always on top, and Restore. Press `Esc`, `Ctrl+Shift+M`, or **Restore** to return to the full layout. The normal window size and maximized state are preserved.
- **Always on top** — keeps the receiver above other windows. Toggle it from the View menu, the mini view's **Top** button, the tray menu, or `Ctrl+Shift+T`. The setting is saved across launches.
- **Full screen** — hides the top bar, side panels, display controls, status bar, and window caption so the spectrum and waterfall fill the screen. A small HUD shows frequency, mode, signal, and live status; press `F11`, `Esc`, or **Exit full screen** to leave. Full screen is session-only and does not persist.
- **Minimize to tray** — hides the window and keeps the receiver running in the notification area. Click or double-click the tray icon to restore, or right-click it for Show AetherSDR, Mini mode, Always on top, Full screen, and Exit. `Ctrl+Shift+W` also minimizes to tray. Closing the window still exits the app.

Mini mode is saved across launches; full screen is not. If Windows hides the tray icon, open **Show Hidden Icons** in the taskbar notification area.

### High-DPI scaling

Choose **View → High-DPI scaling** to choose how AetherSDR renders on high-DPI and mixed-DPI monitor setups:

- **Per-monitor v2 (recommended)** — the default. AetherSDR is explicitly Per-Monitor V2 DPI aware, so WPF renders text, controls, dialogs, menus, the spectrum, and the waterfall at the active monitor's DPI and updates when the window moves to a monitor with a different scale factor. The spectrum and waterfall custom drawing and signal meter follow the active display scale automatically.
- **Per-monitor** — legacy per-monitor DPI awareness. Useful if a particular graphics driver or remote-session setup behaves better with the older per-monitor mode.
- **System DPI** — scale once using the primary display's DPI. Windows may stretch the window on monitors with a different scale factor, so it can look blurry when moved to another display.
- **Windows scaling (unaware)** — DPI-unaware mode; Windows bitmap-scales the whole window. This can look blurry on high-DPI displays but keeps the app at a fixed physical size.

The menu shows a check mark for the saved mode. Changing the mode saves it immediately to `settings.json` and the active config file (`DpiAwareness` in `[Display]`), shows a toast noting that a restart is required, and enables **Restart to apply** in the same submenu. Selecting **Restart to apply** saves settings, closes the receiver cleanly, and relaunches AetherSDR with the new DPI mode. The **Restart to apply** item stays disabled when the saved mode already matches the running process. The **View** button's accessible help text mentions high-DPI scaling, and the **Diagnostics** bundle's `app-info.txt` reports the configured mode, active window DPI mode, and current display scale.

### Font scale

Choose **View → Font scale** to adjust text size independently of display DPI. Presets are **80%**, **90%**, **100% (default)**, **110%**, **120%**, **130%**, **140%**, and **150%**. The menu shows a check mark for the current scale; selecting a preset applies it live to window and panel text, menus, tooltips, dialogs, the frequency readout, and custom-drawn labels without changing window size or DPI awareness. The selection is saved immediately to `settings.json` and `FontScalePercent` in `[Display]`, restored on the next launch, and reported in the **Diagnostics** bundle's `app-info.txt`. Use **100% (default)** to return to the standard text size.

### Per-monitor window layout

AetherSDR stores a normal window rectangle (position and size in physical pixels) and a maximized flag for each monitor, keyed by the monitor's device ID. On startup it restores the layout for the monitor that was active when the app last closed (`LastMonitorId`), including whether the window was maximized. If that monitor is no longer connected, AetherSDR falls back to the primary monitor's saved layout, clamps the rectangle to the monitor's work area so it cannot open off-screen, and updates `LastMonitorId` to the active monitor. Dragging or resizing the window records the new layout for the monitor it lands on once the move finishes, while layouts for other monitors are kept. Window layouts are stored in `MonitorLayouts` in `settings.json` and the `[Window]` config section; panel visibility remains a global setting rather than per-monitor.

### Keyboard shortcuts

Choose **View → Keyboard shortcuts...** to open the shortcut editor. It lists these remappable actions:

- **Step frequency up / down** (`Up` / `Down`), **Step frequency up / down 10x** (`PageUp` / `PageDown`)
- **Start / stop recording** (`Ctrl+R`) and **Mute / unmute audio** (`Ctrl+M`)
- **Zoom in** (`Ctrl++`), **Zoom out** (`Ctrl+-`), and **Reset zoom** (`Ctrl+0`)
- **Refresh device list** (`F5`)
- **Toggle full screen** (`F11`), **Toggle mini mode** (`Ctrl+Shift+M`), **Toggle always on top** (`Ctrl+Shift+T`), and **Minimize to tray** (`Ctrl+Shift+W`)

Select **Change** next to an action, then press the new key combination. Press `Esc` to cancel capture. If the combination is already assigned to another action, the editor reports the conflict and keeps capture active so you can try another combination. **Reset** restores one action to its default; **Reset all** restores every action. Select **Save** to apply immediately and persist to `settings.json` and the active config file (`[Shortcuts]` section); **Cancel** discards edits.

After saving, the View menu gesture labels, button tooltips, accessible help text, and shortcut-dependent toasts update to match. `Escape` remains fixed for closing dialogs, leaving full screen or mini mode, and stopping the scanner, and is not remappable. Windows-key combinations and reserved keys (`Esc`, `Tab`, `Enter`, `Space`, and `Backspace`) are rejected. Plain-letter and arrow shortcuts are ignored while a text box, combo box, or slider has focus so typing and control navigation still work; modified and function-key shortcuts remain active. Shortcuts work while AetherSDR is focused; they are not global system hotkeys.

### Themes

Choose **View → Theme** to switch the whole interface live:

- **Dark** — the default navy/cyan theme.
- **Light** — a light gray/white theme with dark text and a darker spectrum trace for contrast.
- **High contrast** — a black background with white, yellow, and cyan accents and strong borders.

The active theme applies to the title bar, top bar, cards, inputs, sliders, toggles, combo boxes, tooltips, toast messages, mini mode, full-screen HUD, spectrum/waterfall axes and backgrounds, and signal meter. The selection is saved to `settings.json` and the active `AetherSDR.ini`/`AetherSDR.json` file, and restored on the next launch.

### Accent color

Choose **View → Accent color** to recolor the UI accent live:

- **Cyan** (default), **Blue**, **Purple**, **Pink**, **Red**, **Orange**, **Yellow**, and **Green**.

The accent color is applied to primary buttons and their hover/pressed states, sliders, toggle switches, selected segments and combo items, badges, focus borders, carets, selection highlights, and logo/background gradients. It adapts automatically to the active theme: brighter accents on Dark, deeper accents on Light, and high-visibility accents on High contrast. The selection is saved to `settings.json` and the active `AetherSDR.ini`/`AetherSDR.json` file, and restored on the next launch.

### Panels

Choose **View → Panels** to toggle individual cards on or off:

- **Frequency**, **Demodulation**, **Noise reduction**, **Compressor**, **Audio**, **Hardware**, **Band presets**, **Band scanner**, and **Display controls**.
- **Show all panels** restores every card at once.

Hiding a panel collapses it without stopping the receiver; the spectrum, waterfall, and remaining cards expand to use the space. Panel visibility is saved to `settings.json` and the active config file (`Show*Panel` keys in `[Window]`), and restored on the next launch. The View → Panels menu shows a check mark for each visible panel.

### Panel layouts

Drag the vertical divider on either side of the spectrum and waterfall display to resize the left and right control docks. Widths are clamped between 220 and 520 pixels and saved as `LeftPanelWidth` and `RightPanelWidth` in `settings.json` and the `[Window]` config section.

Choose **View → Panel layouts** to manage presets:

- **Default layout** — shows all panels, resets the left and right dock widths to 320 and 312, and docks any detached windows.
- **Save current layout...** — opens a name dialog and saves the current visibility of all nine cards, both dock widths, the detached panel list, and each detached window's position, size, monitor, and maximized state. Saving with an existing name asks before replacing it.
- **Saved preset names** — appear directly in the Panel layouts submenu; selecting one restores its visibility, dock widths, and detached windows, including saved detached bounds.
- **Delete saved preset...** — opens a dialog listing saved presets; delete one or more and close the dialog to remove them.

Presets are stored as a compact JSON array in `PanelLayoutPresets` in `settings.json` and the `[Window]` config section. Invalid JSON, blank names, duplicate names (last wins), and out-of-range widths are normalized or ignored when loading. Applying a preset saves the active layout immediately; panel visibility, widths, and detached state are also saved on normal exit.

### Detached windows

Choose **View → Detached windows** to move the **Spectrum & waterfall** display or any of the nine control cards into its own window. The menu shows a check mark for each detached panel and includes **Dock all panels**. A detached panel is hosted in a separate resizable window with a title bar, a **Dock** button, and a **Dock** action when the window is closed. Closing a detached window docks that panel back into the main window instead of exiting AetherSDR.

When the spectrum and waterfall are detached, the main window shows a placeholder with a **Dock spectrum** button. Detached panels remain fully live: tuning, zoom, sliders, toggles, band presets, audio controls, and hardware settings keep updating the receiver, and the panels follow the active theme and font scale. Detached windows remember their position, size, monitor, and maximized state; if a saved monitor is disconnected they are clamped to the primary monitor's work area. Detached state and window layouts are stored as `DetachedPanels` and `DetachedPanelLayouts` in `settings.json` and the `[Window]` config section and restored on the next launch. Mini mode hides detached windows until you leave mini mode. Full screen hides detached control windows and temporarily docks a detached spectrum, then re-detaches it when you exit full screen.

### Mouse wheel behavior

Choose **View → Mouse wheel** to control what scrolling over the spectrum and waterfall does:

- **Selected step** (default) — scroll steps the VFO by the **Step** size selected in the Frequency card; `Ctrl+scroll` zooms.
- **1 kHz**, **5 kHz**, **12.5 kHz**, **25 kHz**, **100 kHz**, **1 MHz** — scroll always uses that fixed step regardless of the Step selector; `Ctrl+scroll` zooms.
- **Zoom spectrum** — scroll zooms the spectrum and waterfall around the pointer; `Ctrl+scroll` steps the VFO by the selected step size.

The status hint under the display updates to show the active wheel behavior. The choice is saved to `settings.json` and as `WheelMode` in the `[Display]` section of the config file, and restored on the next launch.

### Status bar

Choose **View → Status bar** to choose which status items are shown:

- **Receiver status** (`LIVE` / `STOPPED`), **Sample rate**, **Tuner** name and gain step count, and **FFT size** appear on the left.
- **Hint** shows the tuning hint centered in the status bar.
- **Audio output** and **Buffer status** (`Buffer OK` or dropped-byte count) appear on the right.
- **Show all status items** restores every item at once.

Changes apply immediately, and the View → Status bar menu shows a check mark for each visible item. The selection is saved to `settings.json` and the `ShowStatus*` keys in the `[Window]` section of the config file, and restored on the next launch. The top-bar live pill remains visible even when the status-bar receiver item is hidden.

### Confirmation dialogs

AetherSDR asks before actions that interrupt reception or replace a file:

- **Stop receiver** — stopping from the main Start/Stop button or mini mode asks for confirmation; choose **Stop** to stop or **Cancel** / `Esc` to keep receiving.
- **Overwrite recording** — starting a recording when a file with the same timestamp already exists asks before replacing it.
- **Exit** — closing the window or choosing Exit from the tray asks before shutting down; the receiver stops and audio ends.

All confirmations use the active theme and accent color and expose accessible button names and help text.

### Accessibility

Controls have UI Automation names and descriptive help text so screen readers and assistive tools can identify them. This includes the top bar, tuning and mode controls, cards, sliders, switches, combos, band preset buttons (named with band and frequency range, with the tuning step in help text), the spectrum/waterfall display and signal meter (custom automation peers), and confirmation dialog buttons. Dynamic buttons such as Start/Stop, Record, and Scan expose their current action in their accessible name. Keyboard focus remains on Cancel in confirmation dialogs so an accidental `Enter` does not confirm a destructive action.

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
- **Serial pin** — turn on **Serial pin** to bind the current profile to the selected dongle's serial number. The serial is saved as `PinnedDeviceSerial` (not the changing device index), and AetherSDR selects that dongle on refresh and relaunch even if the enumeration order changes. If the pinned serial is not connected, the profile stays pinned, the summary and device pill show `Pinned serial <serial> not found`, and Start Receiver refuses to open a different dongle; turn the switch off to clear the pin and select any matching device. Selecting another dongle while pinned re-pins to its serial; a device that does not report a serial number cannot be pinned.
- **Open retries / Open timeout** — controls how AetherSDR handles a busy dongle when starting the receiver. **Open retries** (0–10, default 3) is the number of retries after the first open attempt; **Open timeout** (0.5–10 s, default 2.0 s) is the total retry window. Retries are spaced 250 ms apart and stop when either limit is reached. The settings apply on the next Start Receiver; the error toast reports the number of attempts and elapsed time.
- **Sample rate** — 1.024, 1.536, 2.048, 2.400, or 2.560 MS/s, or **Custom...** for any rate from 0.900 to 3.200 MS/s (enter MS/s, e.g. `1.800`, and click **Apply** or press Enter). Changing rate restarts the stream. If the receiver rejects a custom rate, AetherSDR automatically falls back to the nearest preset and reports the fallback in the toast and status bar.
- **Gain** — auto tuner gain by default. Turn off **Auto gain** to choose one of the tuner's discrete gain steps.
- **Gain calibration** — opens the per-band table of signal gain corrections. The Hardware card shows the active band's correction; changes apply immediately to the signal readout, segmented meter, mini mode, and full-screen HUD, and are saved with the other settings.
- **PPM correction** — -100 to +100 ppm, applied after a short debounce.
- **Direct sampling** — **Off**, **I**, **Q**, or **Auto**. Off uses the tuner (24 MHz and above). I and Q enable the RTL2832U direct-sampling branches and allow tuning down to 0.5 MHz. Auto uses the Q branch below 24 MHz and turns direct sampling off at 24 MHz and above. Direct sampling is RTL-SDR-only; the selector is disabled for SoapySDR models.
- **Clock source** — lists the reference clock sources reported by the receiver (for example `internal` and `external`) and switches between them live. The selection is remembered for the next start. RTL-SDR dongles do not expose a clock selector through librtlsdr, so the selector shows **Internal** and is disabled; clock source selection is available on SoapySDR receivers whose module reports clock sources.
- **Offset tuning** — shifts the hardware LO away from the tuned VFO by the selected offset (100–1000 kHz, default 500 kHz) so the DC spike falls outside the passband. The VFO readout stays on the tuned frequency while the spectrum center shows the shifted LO. The effective offset is limited to 40% of the sample rate, and the LO is shifted to the other side if the requested direction would leave the tuning range.
- **DC offset** — removes I/Q DC bias from the complex baseband before demodulation, the spectrum/waterfall, and auto-tune analysis. **Off** applies no correction; **Auto** estimates the mean I/Q bias in ADC codes with block smoothing and tracks it continuously, and the summary shows the applied I/Q offsets; **Manual** enables I and Q offset sliders from -50 to +50 ADC codes (0.1-code steps) and applies those fixed offsets. DC removal is separate from offset tuning (LO shift) and follows **Swap I/Q** correctly. Saved as `DcOffsetMode`, `DcOffsetManualI`, and `DcOffsetManualQ` in `settings.json` and the `[Receiver]` config section.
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
| `F11` | Toggle full screen |
| `Ctrl+Shift+M` | Toggle mini mode |
| `Ctrl+Shift+T` | Toggle always on top |
| `Ctrl+Shift+W` | Minimize to tray |
| `Esc` | Stop scanning, leave full screen or mini mode, close dialogs (fixed) |
| Click / drag spectrum | Tune VFO |
| Double-click spectrum | Recenter hardware |
| Mouse wheel over display | Step VFO, or zoom in Zoom spectrum mode |
| `Ctrl` + mouse wheel over display | Zoom, or step in Zoom spectrum mode |

Defaults are shown above; every action except `Esc` can be remapped under **View → Keyboard shortcuts...**. Plain-letter and arrow shortcuts are ignored while a text box, combo box, or slider has focus so those controls keep their normal keyboard behavior; modified and function-key shortcuts remain active.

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
  Windows/DetachedPanelWindow.cs  Host window for detached spectrum and control panels
  Windows/CwDecoderWindow.cs      Pop-out CW decoder window
tests/AetherSdr.Core.Tests/  Synthetic-signal DSP and receiver-catalog tests
tools/AetherSdr.Smoke/       Live hardware smoke-test console app
tools/make-icon.ps1          Regenerates the application icon
native/win-x64/              x64 librtlsdr runtime DLLs and SoapySDR setup notes
```

### Signal path

1. The selected receiver backend delivers IQ buffers on a dedicated reader thread: `rtlsdr_read_async` for RTL-SDR models, or SoapySDR's stream API for other models.
2. A lock-protected ring buffer decouples USB callbacks from DSP.
3. The DSP thread mixes the VFO to baseband with a 4096-entry NCO table, then applies two polyphase decimation stages.
4. WFM uses a 256 kHz intermediate rate, an FM discriminator, a 19 kHz pilot PLL, a DSB-SC stereo matrix, selectable 50 µs / 75 µs / Off de-emphasis, and audio decimation/resampling to 48 kHz; the selected WFM IF bandwidth preset sets the channel filter width.
5. NFM, AM, SSB, and CW use a ~32 kHz intermediate rate with a channel FIR, mode-specific demodulation, audio band-limiting, and linear resampling to 48 kHz. NFM and AM set the channel cutoff from the selected IF bandwidth; SSB uses a complex channel filter centred on the low/high-cut midpoint with the cuts as passband edges; CW mixes the selected pitch to baseband, filters to the CW bandwidth, and re-inserts the BFO tone.
6. Noise blanker, ANL, manual notch, and auto-notch run after demodulation, followed for WFM and NFM by FM noise reduction (high-cut plus impulse blanker), then the CW decoder (in CW or NFM), squelch, linked stereo AGC, compressor, volume/mute, WASAPI output, and optional WAV recording.
7. A 4096-point Hann-windowed FFT produces the spectrum at up to 25 fps; the UI renders the trace, peak hold, waterfall, and VFO overlay.

## Testing

- `dotnet test` runs 278 tests: synthetic-signal DSP tests covering FFT calibration, polyphase decimation, resampling, AM, NFM, WFM stereo, forced mono, and mono stations, USB, LSB, custom SSB offsets, SSB auto-tune estimation, auto mode classification, broadcast-band boundaries, I/Q swap, ring-buffer wrap/overflow, and AGC; receiver-catalog tests covering manufacturers, models, backend selection, and default model IDs; sample-rate policy tests covering custom-rate validation and nearest-preset fallback; device-open policy tests covering retry/timeout clamping, retry decisions, and retry delay; clock-source policy tests covering requested/current/first-source resolution; AGC mode tests covering Off bypass, Fast/Medium/Slow response ordering, slow-mode normalization, custom target/attack/release/decay behavior, decay toward unity when inactive or silent, and policy bounds/presets; stereo control tests covering policy bounds, default stereo lock, pilot-threshold suppression, and maximum blend limiting; RDS tests covering 57 kHz biphase recovery, differential decoding, CRC/offset block synchronization, PS/RT/PTY/CT groups, version B groups, CT offsets and invalid values, full WFM composite-MPX decoding, and forced-mono RDS decoding; CW tests covering CW policy normalization, Morse decoding at multiple speeds and with numbers and punctuation, off-pitch rejection, threshold sensitivity, reset/clear behavior, band-plan CW support, settings/config round-trip, end-to-end CW demodulation and Morse decoding, and CW pitch/bandwidth filtering; SSB/FM passband tests covering SSB low/high-cut normalization and minimum width, FM IF bandwidth presets, settings/config round-trip for SSB cuts and FM noise reduction, USB/LSB passband audio fidelity and opposite-sideband rejection, independent low/high cuts, and FM noise reduction bypass, high-cut attenuation, and impulse blanking; noise-floor tests covering reference-floor derivation, tracker smoothing and reset, and automatic noise floor settings round-trip; compressor tests covering disabled bypass, above/below-threshold behavior, ratio, attack, and release; de-emphasis tests covering Off/50 µs/75 µs high-frequency attenuation ordering and the 75/50 µs ratio; settings tests covering JSON round-trip (including theme, accent color, mouse-wheel mode, high-DPI awareness, font scale, panel visibility, panel widths, panel layout presets, gain calibration table, band plan, scan skip list, scan mode, scan source, scan ranges, memory banks, priority channel, pinned device serial, DC offset, AGC settings, FM stereo pilot/blend settings, automatic threshold, status-bar visibility, detached panels, detached window layouts, and keyboard shortcuts) and missing/corrupt-file fallback; config-file tests covering INI and JSON round-trips (including theme, accent color, mouse-wheel mode, high-DPI awareness, font scale, panel visibility, panel widths, panel layout presets, gain calibration table, band plan, scan skip list, scan mode, scan source, scan ranges, memory banks, priority channel, pinned device serial, DC offset, AGC settings, FM stereo pilot/blend settings, automatic threshold, status-bar visibility, detached panels, detached window layouts, and keyboard shortcuts), INI sections, comments, boolean aliases, quoted strings, undefined enum rejection, numeric enum and null JSON rejection, invalid/missing/corrupt fallback, and format detection; monitor-layout tests covering multi-monitor round-trip serialization, invalid and empty entry filtering, and invalid monitor ID rejection; detached-panel layout tests covering multi-panel round-trip serialization, invalid/empty entry filtering, and invalid panel or monitor ID rejection; panel-layout preset tests covering round-trip serialization of visibility, widths, and detached state, invalid JSON fallback, duplicate/name normalization, and width clamping; gain-calibration tests covering correction serialization and parsing, invalid/empty fallback, name normalization, duplicate handling, range clamping, decimal rounding, zero omission, and lookup normalization; scan-dwell policy tests covering the default, bounds, and clamping; scan-resume policy tests covering the default, bounds, and clamping; priority policy tests covering default frequency/interval, frequency and interval bounds, clamping, and non-finite fallback; frequency-parser tests covering MHz/kHz/Hz suffixes, whitespace, invalid input, and formatting; scan-range store tests covering JSON round-trip, name normalization, duplicate replacement, step clamping, invalid fallback, and compact formatting; memory-bank store tests covering JSON round-trip, bank and channel normalization, duplicate replacement, invalid channel filtering, and empty fallback; scan-skip-list tests covering frequency and range parsing with `-` and `..`, kHz/Hz suffixes, separators, normalization/merging/sorting, compact serialization, editing format, and containment; band-plan store tests covering the 11 default bands, default-plan omission from serialization, JSON round-trip with mode strings, corrupt/empty fallback to defaults, bound swapping, name normalization, step and bandwidth clamping, default-frequency clamping, duplicate replacement, invalid-entry filtering, change detection, and range/step formatting; frequency CSV importer tests covering header detection, quoted fields, comments, unit suffixes, fallback and explicit bank names, duplicate channel updates, invalid-row skipping, empty/corrupt input, and channel bounds; scan-threshold policy tests covering percentile noise estimation, channel-bandwidth scaling, custom margins, clamping, and invalid input; device-serial-pin policy tests covering serial normalization, case-insensitive matching, overriding the preferred device index, clamping when unpinned, missing-pin detection, empty device lists, and blank serials; DC offset tests covering automatic bias tracking, Off/Manual modes, manual clamping and non-finite input, manual and automatic DC spike suppression in the spectrum analyzer, physical I/Q offset mapping with I/Q swap, and bias power removal in the demodulator; keyboard shortcut tests covering valid defaults, canonicalization, invalid/reserved/Windows-key rejection, duplicate fallback, conflict lookup, editing safety, and settings read/write; update-check tests covering semantic version comparison and trailing-letter beta suffixes such as `1.4.1b`; diagnostics bundle tests covering text and existing-file zip creation; signal-scale tests covering dBFS formatting, 3 dB S-units, S9+60 capping, and meter normalization; and noise-reduction tests covering impulse blanking, ANL peak limiting, manual notch attenuation, auto-notch tone detection/attenuation, and disabled-chain bypass.
- `dotnet run --project tools/AetherSdr.Smoke` opens the attached dongle and exercises WFM at 2.048/2.4/2.56 MS/s, forced WFM mono, I/Q swap, NFM, AM, USB, LSB, custom SSB offsets, SSB auto-tune, auto mode detection, a virtual audio cable output, and WAV recording. It reports signal level, stereo lock, dropped bytes, spectrum frames, CPU usage, and recording RMS.
- The UI was exercised through Windows UI Automation for frequency entry, mode/bandwidth switching, band presets, spectrum zoom, volume, squelch, mute, gain, PPM, RTL AGC, sample-rate changes, audio-device switching, recording, scanning, stop/start, receiver manufacturer/model selection (39 checks, including all catalog options, the missing-SoapySDR error path, and switching RTL-SDR models while live), display appearance plus signal scale, sensitivity, and noise reduction (58 checks covering all eleven sliders, labels, reset, dBFS/S-points switching, +20/-20/-100 dB readout shifts, S-points offset, NB/ANL/notch/auto-notch switches and labels, and staying live), direct sampling (21 checks covering Off/I/Q/Auto, 10 MHz HF tuning, Auto branch switching, Off-mode clamping to 24 MHz, and staying live), offset tuning (17 checks covering the toggle, 500/800 kHz LO shifts, VFO stability, disabling, and staying live), custom sample rate (23 checks covering the Custom option, 1.800/2.000 MS/s rates, invalid and out-of-range input, automatic fallback from an unsupported 0.900 MS/s rate to 1.024 MS/s, and restoring the preset), device-open retry/timeout (15 checks using a second instance to hold the dongle busy, covering default retries, zero retries, two retries, timeout cutoff, labels, and the primary instance staying live), clock source (9 checks covering the Internal fallback, disabled state on RTL-SDR, stop/start persistence, and staying live), AGC (14 checks covering Off/Fast/Medium/Slow selection, default Medium, staying live, and stop/start persistence), compressor/limiter (23 checks covering the switch, defaults, threshold/ratio/attack/release labels, live updates, stop/start persistence, and restoring defaults), de-emphasis (19 checks covering 50 us/75 us/Off selection, toasts, WFM-only enablement, selection preservation, stop/start persistence, and restoring 50 us), settings persistence (34 checks covering save on exit, JSON contents, restore after relaunch for frequency, volume, squelch, AGC, compressor, offset tuning, custom sample rate, signal scale, sensitivity, display hue, and de-emphasis, plus cleanup), update check (7 checks covering the button, the up-to-date result, re-enablement, and staying live), and diagnostics bundle (21 checks covering the button, toast, zip creation, required entries, app/runtime/OS info, device and tuner info, and the running status snapshot), and config file (25 checks covering the Config button, toast, INI creation and sections, INI edit/restore on relaunch, JSON precedence and restore, fallback to INI after JSON removal, and staying live), view modes (60 checks covering the View menu, Always on top, Mini mode sizing/tuning/Start-Stop/Top/Restore, Full screen HUD/caption/restore, tray minimize/restore, and staying live), view persistence (21 checks covering Always on top and Mini mode save/restore, normal window bounds, cleanup, and staying live), themes (24 checks covering the Theme submenu, Dark/Light/High contrast switching, checked states, top-bar color pixels, toast messages, settings/config persistence, relaunch restoration, and staying live), accent color (66 checks covering the Accent color submenu, all eight presets, checked states, toast messages, primary-button accent pixels in Dark/Light/High contrast, theme changes retaining the accent, settings/config persistence, relaunch restoration, cleanup, and staying live), panels (87 checks covering the Panels submenu, all nine cards hiding/restoring, Show all panels, toast messages, menu check states, settings/config persistence, relaunch restoration, and staying live), mouse wheel (35 checks covering the Mouse wheel submenu, all eight modes, fixed and selected-step tuning, wheel zoom, Ctrl+wheel stepping in zoom mode, hint text, settings/config persistence, relaunch restoration, and staying live), confirmation dialogs (37 checks covering stop receiver, record overwrite, and exit confirmations, cancel and confirm paths, dialog text and buttons, deterministic recording paths, and staying live), accessibility plus status bar (204 checks covering UI Automation names and help text across representative controls, band presets, custom display and signal meter peers, dynamic Start/Stop and Record names, confirmation dialog accessibility, all seven status-bar items hiding/restoring, Show all status items, toast messages, menu check states, settings/config persistence, relaunch restoration, and staying live), high-DPI scaling (45 checks covering the View menu submenu, default Per-monitor v2 selection, switching to System DPI, Per-monitor, and Windows scaling (unaware), restart-required toasts and the Restart to apply item, process and window DPI awareness for System and Per-monitor v2 restarts, settings/config persistence, preserving frequency and volume across restarts, and staying live; all four modes were also launched in an isolated build and verified with Windows DPI awareness APIs), keyboard shortcuts editor (83 checks covering the View menu entry, default values, conflict and Escape-cancel handling, per-row reset, remapping StepUp/ToggleRecord/ToggleMute/ToggleFullScreen, live behavior including old shortcuts no longer firing, settings/config persistence, relaunch restoration, Reset all, default behavior restoration, and staying live), font scale (42 checks covering the View menu entry and submenu, default 100% selection, toasts, 130% scaling of the frequency readout, menus, and shortcut editor dialog, 80% shrink, 100% restore, settings/config persistence, DPI awareness remaining Per-monitor v2, 120% restore on relaunch, preserving frequency and volume, and staying live), per-monitor layout (29 checks covering normal bounds save/restore, maximized state with preserved normal bounds, legacy window size keys, disconnected-monitor fallback to the primary monitor layout, preserving another monitor's layout, settings/config persistence, preserving frequency and volume across relaunches, and staying live), detached windows (82 checks covering the View → Detached windows submenu and all entries, detaching Frequency, Spectrum & waterfall, Display controls, and Hardware, tuning and zooming from detached windows, display slider updates/reset while detached, the Dock button, closing a detached window to redock, Dock all panels, the spectrum placeholder, settings/config persistence of detached state and window bounds, relaunch restoration of detached windows and saved bounds, preserving frequency/volume, and staying live; a separate 24-check probe covered detached-window font scaling, theme switching, mini mode hiding/restoring detached windows, full screen hiding/restoring a detached spectrum, and the Dock button), panel layouts (71 checks covering the View → Panel layouts submenu, left/right splitter drags, hiding panels before saving, detaching Frequency before saving, saving a named preset, settings/config persistence of preset and dock widths, saved preset menu entry, Default layout reset, restoring visibility/widths/detached Frequency, closing with the layout active, relaunch restoration of state and preset, deleting a preset through the dialog, cleanup, preserving frequency/volume, and staying live), gain calibration (59 checks covering the Hardware card entry, all eleven band rows, active-band summary, live readout shifts for 11m CB and 2m Ham, decimal and negative values, out-of-band fallback, validation for out-of-range and non-numeric input, Reset all, Cancel preservation, settings/config persistence, relaunch restoration, cleanup, and staying live), scan dwell (36 checks covering the default 140 ms label, slider bounds and help text, live label/hint updates, a 2000 ms dwell holding a channel for 350 ms before stepping one 10 kHz step, a 100 ms dwell advancing multiple steps in 750 ms, settings/config persistence, relaunch restoration, cleanup, and staying live), and scan resume delay (42 checks covering the default 1500 ms label, 0–10,000 ms slider bounds and help text, live label/hint updates, holding on a signal while present, detecting a threshold drop, holding the channel through a 1000 ms resume delay before stepping one 10 kHz step, immediate resume at 0 ms, settings/config persistence, relaunch restoration, cleanup, and staying live), scan skip list (48 checks covering the dialog, validation, canonical settings/config serialization, single-frequency and range skipping during band scans, all-channels-skipped guard, persistence, relaunch restoration, cleanup, and staying live), and advanced scanner (97 checks covering Stop/Pause/Loop scan modes and hints, named scan range add/validation/scan bounds, memory bank add/validation/stepping/wrap, priority channel configuration/toggle/periodic checks, settings/config persistence, relaunch restoration, cleanup, and staying live), and band plan editor (48 checks covering the Band presets card entry and help text, current-band preselection, default field population, validation for empty names, invalid frequencies, reversed ranges, invalid or out-of-range steps, and duplicate names, cancel preservation, updating a band's name/range/mode/step, preset button and scan-info updates, mode/bandwidth and tuning-step application, settings/config persistence, relaunch restoration, reset-to-defaults, and cleanup), frequency database CSV import (35 checks covering the Import CSV button, native file picker, selected-bank and file-stem bank targeting, Bank/Group column bank creation, duplicate channel updates, invalid-row skipping, staged Apply persistence, settings/config persistence, relaunch restoration, cleanup, and staying live), scan audio mute (29 checks covering muting while scanning, ignoring manual unmute during a scan, unmuting on manual stop, Stop on signal, and Pause stop, leaving mute unchanged when Start Scan fails, settings/config persistence, cleanup, and staying live), and automatic scan threshold (28 checks covering the default off state, accessible name and help text, off/on summary and hint updates, enable/disable toasts, the noise-floor-plus-3 dB estimate, detection of the baseline signal despite a -5 dBFS squelch setting, muting during scan and unmuting on stop, settings/config persistence, relaunch restoration, cleanup, and staying live), and device serial pinning (49 checks covering the accessible pin switch and help text, default unpinned state, pinning the connected dongle serial, settings/config persistence, refresh and relaunch selection, unpinning, a simulated missing-serial profile that stays stopped instead of opening another dongle, clearing the pin to restore device selection, and staying live), DC offset correction (54 checks covering the accessible mode selector and help text, default Off state, Auto mode selection and measured I/Q summary, hidden manual sliders outside Manual mode, Manual I/Q slider labels and summary, settings/config persistence for Auto and Manual modes, relaunch restoration of mode and manual values, cleanup to Off, and staying live), AGC/stereo/RDS controls (77 checks covering AGC slider ranges, Off/Fast/Medium/Slow preset values, custom target/attack/release/decay values, stereo pilot threshold and blend ranges/values, RDS panel visibility and placeholder/live labels, mode-switch enablement and hiding, engine status round-trip across receiver stop/restart, JSON persistence across app relaunch, and cleanup), and CW/SSB/FM/noise-floor controls (122 checks covering CW mode selection and pitch, CW Decoder window auto-open/hide behavior and window controls, Clear and Copy behavior, SSB low/high cut sliders, minimum-width clamping and auto-Tune, FM IF bandwidth presets and Custom, FM NR slider, automatic noise floor tracking and sensitivity disablement, settings/config persistence, relaunch restoration, cleanup, and staying live). The RDS UI panel was verified for visibility and label behavior with live status `No RDS`; over-the-air RDS was not present during UI testing, while synthetic RDS tests verify PS/RT/PTY/CT decoding through the full WFM demodulator chain. The CW Decoder window was verified for visibility, controls, Clear/Copy, and persistence; decoded Morse accuracy was verified with synthetic end-to-end Core tests rather than live on-air CW. Non-RTL receiver hardware was not tested because none is attached. High-DPI scaling, font scaling, per-monitor layout, detached windows, panel layouts, gain calibration, band plan editing, scan dwell, scan resume delay, scan skip list, advanced scanner features, CSV import, scan audio mute, automatic scan threshold, device serial pinning, DC offset correction, and the CW/SSB/FM/noise-floor controls were verified on a single 1920×1080 display at 96 DPI (100%); moving a live window between monitors with different scale factors or physically disconnecting a second monitor was not exercised, though layout save/restore and the disconnected-monitor fallback path were tested with saved layouts for multiple monitor IDs.

## Troubleshooting

- **Pinned device serial is not found** — the profile is bound to a serial that is not currently connected. Connect that dongle, or turn off **Serial pin** in the Hardware card to clear `PinnedDeviceSerial` and allow any matching device to be selected.
- **No RTL-SDR detected** — confirm the dongle is in WinUSB mode. In Device Manager, the composite device's `Bulk-In, Interface` should use the `WinUSB` service. Use Zadig to replace a DVB-T driver if needed, then press `F5`.
- **`SoapySDR.dll was not found`** — the selected model uses the SoapySDR backend. Copy `SoapySDR.dll` and the vendor module for that receiver next to `AetherSDR.exe`, then press `F5` or reselect the model. RTL-SDR models do not need SoapySDR.
- **No devices found for a SoapySDR model** — check that the vendor's driver/module is installed and that the receiver is not in use by another program. The device must be exposed by the matching SoapySDR module.
- **Sample rate or gain rejected on a SoapySDR receiver** — supported rates and gain stages vary by hardware. Try a lower sample rate or automatic gain; the status toast reports the backend error.
- **Device is busy / could not open** — another SDR program (SDR#, SDR++, rtl_tcp, etc.) is using the dongle. Close it and press Start Receiver. AetherSDR retries automatically using the **Open retries** and **Open timeout** settings in the Hardware card; increase them if the other program takes a moment to release the dongle, or set retries to 0 for an immediate failure.
- **Audio unavailable** — check the selected output device in the Audio card. AetherSDR uses WASAPI shared mode; if the default endpoint is disconnected, pick another device.
- **Update check failed** — the app could not reach the GitHub releases API. Check the internet connection or try again later; the receiver keeps running.
- **Settings not restored** — settings are saved on a normal window close to `%LOCALAPPDATA%\AetherSDR\settings.json`, and to the active `AetherSDR.ini`/`AetherSDR.json` config file when one exists. If the config file is missing or corrupt, AetherSDR falls back to `settings.json` or defaults. Press **Config** to create the INI file and see its path.
- **RDS not appearing** — the RDS / RBDS panel is only shown for WFM in the 87.5–108 MHz broadcast band and displays `No RDS` until CRC/offset block synchronization succeeds. Weak or noisy signals, non-RDS stations, and stations without a 57 kHz subcarrier will not decode; forced mono still decodes RDS. Check Diagnostics for the reported RDS sync state, station, PTY, clock, and radiotext.
- **Blurry or tiny interface on a high-DPI monitor** — open **View → High-DPI scaling** and choose **Per-monitor v2 (recommended)**, then select **Restart to apply**. System DPI and Windows scaling (unaware) can look stretched or blurry on monitors with different scaling. If you changed the Windows display scale while AetherSDR was running, restarting also refreshes the window size and display scale.
- **Text too small or too large** — open **View → Font scale** and choose a different percentage, or **100% (default)** to reset. Font scale is independent of Windows DPI scaling.
- **Window opens on the wrong monitor or off-screen** — AetherSDR restores the last monitor's saved layout and falls back to the primary monitor's layout if that monitor is disconnected. Move and resize the window on the desired monitor, then close it normally to update the saved layout.
- **Window disappeared after minimizing** — the app minimized to the system tray and is still running. Click or double-click the AetherSDR tray icon, or open **Show Hidden Icons** and right-click it to choose **Show AetherSDR**. Use **View → Minimize to tray** or `Ctrl+Shift+W` to minimize there deliberately.
- **Stuck in mini mode or full screen** — press `Esc` to leave either mode, or `Ctrl+Shift+M` for mini mode and `F11` for full screen. Mini mode also has a **Restore** button; full screen has **Exit full screen**.
- **Window stays above other apps** — turn off **View → Always on top** or press `Ctrl+Shift+T`.
- **Dropped bytes** — lower the sample rate (2.048 MS/s is the safest default) or reduce USB contention. The status bar shows a dropped-byte count if the ring buffer overflows and **Buffer status** is enabled.
- **Mouse wheel zooms instead of stepping** — open **View → Mouse wheel** and choose **Selected step** (or a fixed step) instead of **Zoom spectrum**.
- **A panel or status-bar item disappeared** — open **View → Panels → Show all panels** or **View → Status bar → Show all status items** to restore it.
- **A panel is detached or a detached window was closed** — closing a detached window docks that panel back into the main window. Use **View → Detached windows → Dock all panels**, the **Dock** button in a detached window, or **Dock spectrum** on the main-window placeholder to restore all panels.
- **Signal readings are consistently high or low on one band** — open **Gain calibration...** in the Hardware card and enter a dB correction for that band; the active band's correction is shown below the button.
- **Panels are hidden, resized, or detached unexpectedly** — open **View → Panel layouts** and choose **Default layout** to show all panels, reset dock widths, and dock detached windows, or restore a saved preset. Drag the dividers beside the side panels to resize them.
- **A remapped shortcut does not work** — open **View → Keyboard shortcuts...** and check for conflicts; reserved keys (`Esc`, `Tab`, `Enter`, `Space`, `Backspace`) and Windows-key combinations cannot be assigned. Plain-letter and arrow shortcuts are ignored while typing in a text box or using a combo box or slider; use a modified or function-key shortcut if it must work there. Shortcuts apply while AetherSDR is focused, not globally.
- **Stop or Exit asks for confirmation** — choose **Stop** or **Exit** to proceed, or **Cancel** / `Esc` to keep the receiver running.
- **Sample rate rejected** — some dongles or USB controllers cannot sustain 2.4 or 2.56 MS/s. Use 2.048 MS/s or lower. A rejected custom rate falls back automatically to the nearest preset; the toast and status bar show the rate actually in use.
- **Bias-T disabled** — the attached dongle does not expose Bias-T control through librtlsdr. It is not a software fault.
- **No HF reception below 24 MHz** — set **Direct sampling** to **I**, **Q**, or **Auto**. Auto uses the Q branch below 24 MHz. Many RTL-SDR dongles have no HF input path wired to the antenna connector, so direct sampling may receive only noise or broadcast breakthrough; that is a hardware limitation, not a tuning error.
- **Direct sampling selector disabled** — the selected receiver is not an RTL-SDR model, or the bundled `librtlsdr.dll` does not expose `rtlsdr_set_direct_sampling`.
- **DC spike at the tuned frequency** — enable **Offset tuning** in the Frequency card. The hardware center moves by the selected offset (default 500 kHz) while the VFO stays on the tuned frequency; the spectrum center readout shows the shifted LO. For residual I/Q DC bias, set **DC offset** to **Auto** in the Hardware card, or choose **Manual** and tune the I and Q offsets in ADC codes.
- **Clock source selector disabled** — the selected receiver does not report clock sources through its backend. RTL-SDR dongles have no clock selector in librtlsdr; use a SoapySDR receiver whose module exposes internal/external clock sources.
- **Mirrored spectrum / stations on the wrong side of center** — enable **Swap I/Q** in the Hardware card. The setting applies live to both the display and demodulator.
- **Scanner says all channels are skipped** — open **Edit scan skip list** and remove the frequency or range covering the current band, range, or bank, or clear the list. Priority checks ignore the skip list.
- **A scan range or memory bank is missing from Scan source** — ranges and banks appear in the Scan source list only after selecting **Apply** in their dialogs. Reversed scan-range bounds and duplicate range, bank, or channel names are rejected in the dialog.
- **Scanner holds on a signal instead of stopping** — the default scan mode is **Pause then resume**. Choose **Stop on signal** in **Scan mode** to stop and reset to Start Scan, or **Loop continuously** to keep stepping through signals.
- **Scanner misses weak signals or triggers on noise** — turn off **Auto threshold** to use the squelch setting, or lower the squelch slider. With Auto threshold on, the threshold is the live noise floor plus 3 dB, clamped to -95 to -10 dBFS, and ignores the squelch slider. The summary below the switch shows the current estimate and noise floor.
- **Audio is muted while scanning** — this is expected. Press **Stop Scan** or `Esc`, or let **Stop on signal** stop the scan, to restore audio; Mute is switched off when the scan stops.
- **CSV import reports no valid channels or skips rows** — include a header such as `Name,Frequency` (MHz) or `Name,Frequency (kHz)`, with optional `Bank` or `Group`; frequencies must be 0.5–1766 MHz. Invalid rows are skipped and reported, and imported channels are only saved after selecting **Apply** in the memory bank dialog.
- **Priority channel does not interrupt the scan** — priority scanning is off by default. Turn on the **Priority channel** switch in the Band scanner card and set the frequency and check interval with **Set priority channel**. Stop/Pause/Loop determines what happens when the priority frequency has a signal.
- **Band plan edits are rejected or do not appear** — names must be unique and non-empty, end must be greater than start, frequencies must be 0.5–1766 MHz, and step must be 0.1–5000 kHz. Select **Update band** before **Apply**; **Cancel** discards edits, and **Reset defaults** restores the built-in 11-band plan. Saved band plans load from `BandPlan` in `settings.json` or the `[Receiver]` config section; invalid or corrupt data falls back to defaults.
- **CW Decoder shows no text or wrong characters** — match **CW PITCH** to the received tone, set **DECODER SPEED** to the sending station's WPM, and adjust **DECODE THRESHOLD** (higher values require a stronger tone; lower values are more sensitive but can pick up noise). The decoder listens only for keyed tones at the selected pitch in CW and NFM; weak, noisy, or off-frequency signals, irregular hand-keying, and speeds outside 5–60 WPM will decode poorly. Ensure the **DECODER** switch is on; the header shows `Listening`, `Tone detected`, or `Receiving` when a tone is present. For NFM repeater identification, tune the pitch to the identifier tone and use the NFM bandwidth control.
- **CW Decoder window is not visible** — it auto-opens only in CW and NFM, hides on WFM, AM, USB, and LSB, and also hides in Mini mode, full screen, and when minimized. Closing it hides it until you press **CW Decoder** or change mode. Press **CW Decoder** in the Demodulation card to reopen it.
- **SSB low and high cuts will not cross** — the passband keeps a minimum 200 Hz width; raising low cut pushes high cut up and lowering high cut pushes low cut down. In USB/LSB the single bandwidth slider is intentionally hidden; use the low/high cut sliders. **auto-Tune** requires a running receiver and a signal on the selected sideband.
- **FM IF bandwidth resets to Custom or does not change** — selecting a preset sets both the IF bandwidth and the main bandwidth slider; moving the main bandwidth slider to a width that is not a preset shows **Custom**. In WFM/NFM use the preset list for standard channel widths, or the main slider for custom widths. Auto mode locks manual mode and bandwidth controls.
- **FM NR has no effect** — FM noise reduction is available only for WFM and NFM and starts at `Off` (0%); the panel is hidden in AM, USB, LSB, and CW. It is an audio-domain high-cut and impulse blanker, not an RF noise blanker; use the Noise reduction card's NB/ANL/notch for other modes.
- **Auto noise floor moved my sensitivity sliders** — automatic noise floor sets both spectrum and waterfall sensitivity to the tracked noise floor minus 15 dB (clamped to -100 to -10 dB) and disables the two sensitivity sliders while on. Turn **AUTO NOISE FLOOR** off to restore manual control, or press **↺** to reset the display appearance and turn it off. It affects only the display reference, not the signal readout or scanner threshold.
- **SmartScreen warning** — the published executable is not code-signed. Choose "More info" → "Run anyway" if you trust the build.

## Limitations

- RTL-SDR dongles are receive-only and typically usable from about 24 MHz to 1.766 GHz depending on the tuner (R820T/R828D). HF reception below 24 MHz requires direct sampling or an upconverter. Direct sampling is selectable as Off / I / Q / Auto and tunes down to 0.5 MHz, but it only works on dongles with an HF path wired to the antenna connector; Auto uses the Q branch below 24 MHz. Offset tuning shifts the LO by up to 1000 kHz, limited to 40% of the selected sample rate. Custom sample rates are accepted from 0.900 to 3.200 MS/s; rates the receiver rejects fall back to the nearest preset, and the actual rate reported by the hardware is used for DSP and the spectrum scale. Device-open retries use a 250 ms delay and a total timeout window; a native open call that blocks inside the driver cannot be interrupted before it returns.
- Non-RTL receivers require a separately installed `SoapySDR.dll` and vendor module. The SoapySDR backend is implemented against the SoapySDR C API but has not been hardware-tested in this build; only RTL-SDR hardware was verified. Frequency range, sample rates, gain controls, clock source availability, and Bias-T support depend on the receiver and its SoapySDR module. Clock source selection is implemented against `SoapySDRDevice_listClockSources`, `SoapySDRDevice_getClockSource`, and `SoapySDRDevice_setClockSource`; RTL-SDR shows a disabled Internal selector.
- WFM stereo is decoded, with a mono option and adjustable pilot lock threshold and maximum stereo blend for the 87.5–108 MHz broadcast band. WFM and NFM offer selectable IF bandwidth presets (with custom widths through the main bandwidth slider), and FM noise reduction is an audio-domain high-cut/impulse blanker available only in WFM and NFM; it does not perform RF-domain blanking. RDS/RBDS PS, RT, PTY, and CT are decoded from the 57 kHz subcarrier; RDS text uses the ASCII subset of the RDS character set, and extended national characters, AF/EON, RadioText+, and RBDS-specific PTY naming are not decoded. DAB, ADS-B, APRS, trunking, digital voice, and IQ recording are not implemented.
- NFM, AM, USB, LSB, and CW are mono. SSB uses independent low/high audio passband cuts (50–1000 Hz low, 500–6000 Hz high, minimum 200 Hz width) applied around the VFO with a complex channel filter; there is no per-band SSB passband memory or equalizer. CW mode and the built-in Morse decoder support standard letters, numbers, and punctuation at 5–60 WPM with manual pitch, bandwidth, WPM, and threshold settings; decoding is not adaptive to unknown keying speed, does not handle QSK or very high speeds, and does not include non-standard prosigns beyond the built-in table. The CW Decoder window runs on CW and NFM audio only, is not persisted as an open window across launches, and does not decode other digital modes. Automatic noise floor tracks the 25th-percentile spectrum estimate with smoothing and sets the spectrum/waterfall display reference to noise floor minus 15 dB (clamped to -100 to -10 dB); it does not calibrate absolute power, does not adjust the signal readout or S-meter offset, and is independent of the scanner's Auto threshold. Noise reduction (NB, ANL, manual notch, and auto-notch) runs in the audio domain after demodulation; there is no equalizer or RF-domain noise blanker. Auto-notch tracks the strongest tone between 300 Hz and 4 kHz.
- S-point readings use a fixed reference (S9 = -73 dBFS, 3 dB per S-unit, S9+60 maximum). Per-band corrections are available through the gain calibration table; there is no separate per-receiver calibration offset.
- The band plan editor edits existing entries (11 by default) and does not add or remove bands; **Reset defaults** restores the built-in 11-band plan. The scanner steps through band presets, named start/end/step ranges, and named memory-bank channels, with Pause/Stop/Loop signal handling, a configurable priority check, and a skip list. It does not decode CTCSS/DCS or identify station names. Memory banks and scan ranges are stored in `settings.json` and the config file rather than separate channel files, and the skip list applies to band, range, and bank scans but not priority checks. CSV import is one-way into memory banks (no CSV export), supports comma-separated files with optional quoted fields, and uses the file's headers or a numeric frequency column to locate data. Automatic threshold estimates from the current live spectrum and channel bandwidth; it does not calibrate against an external signal source, and its 3 dB margin may need the manual squelch threshold for very weak or noisy signals. Scanning mutes audio until the scan stops. Device serial pinning stores the serial reported by the dongle; dongles with a blank serial cannot be pinned, and two dongles reporting the same serial cannot be distinguished by pinning alone. Pinning does not add named multi-profile management; it binds the active settings/config profile to one serial. Automatic DC offset correction estimates the mean I/Q bias from the current signal and subtracts it; because it tracks near-zero frequencies, it can attenuate real signal content very close to DC. Manual offsets are expressed in ADC codes (0–255 range centered at 127.5) and are clamped to -50 to +50 codes.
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

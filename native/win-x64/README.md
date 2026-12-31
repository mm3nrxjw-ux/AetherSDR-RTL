# Native receiver libraries

AetherSDR ships with `librtlsdr.dll` and its dependencies for RTL-SDR receivers. Other receiver families use the SoapySDR C API through `SoapySDR.dll`.

## Enabling non-RTL receivers

1. Install a 64-bit Windows build of SoapySDR and the vendor module for the receiver you want to use (for example `hackrf`, `airspy`, `airspyhf`, `sdrplay`, `lime`, `plutosdr`, `fcdproplus`, or `uhd`).
2. Copy `SoapySDR.dll` and the vendor module DLLs (and any runtime dependencies they need) next to `AetherSDR.exe`.
3. Start AetherSDR, choose the manufacturer and model in the Hardware card, then press Refresh.
4. To keep vendor modules in another folder, add those folders in the Hardware card's **SOAPY MODULE PATHS** field and click **Apply**. AetherSDR adds them to `SOAPY_SDR_PLUGIN_PATH` for the current process, preserving any existing value, then reloads modules and refreshes devices.

If `SoapySDR.dll` or the selected vendor module is missing, AetherSDR reports that the model is unavailable and keeps running with the RTL-SDR backend.

The SoapySDR import definitions live in `src/AetherSdr.Core/Native/SoapySdrNative.cs`; the receiver adapter is `src/AetherSdr.Core/Receivers/SoapySdrReceiver.cs`.

## Audio recording encoders

WAV writing uses NAudio (MIT). FLAC encoding uses `CUETools.Codecs.FLAKE` 1.0.5 with `CUETools.Codecs` 1.0.2 (LGPL-3.0), and OGG Vorbis encoding uses `OggVorbisEncoder` 1.2.2 (MIT). All three are managed NuGet dependencies of `AetherSdr.Core`; no extra native DLLs are required. The recording format policy lives in `src/AetherSdr.Core/Engine/RecordingFormatPolicy.cs`, the WAV/FLAC/OGG encoders and factory live in `src/AetherSdr.Core/Engine/RecordingEncoders.cs`, split and metadata policies live in `RecordingSplitPolicy.cs` and `RecordingMetadata.cs`, and the daily schedule policy lives in `RecordSchedulePolicy.cs`.

## R820T/R828D tuner gain registers

The bundled `librtlsdr.dll` does not export `rtlsdr_set_tuner_gain_ext`, so AetherSDR implements per-stage gain distribution for R820T and R828D tuners by writing the R5 (LNA), R7 (Mixer), and R12 (VGA) registers directly through `rtlsdr_set_i2c_repeater` and `rtlsdr_i2c_write_reg`. Register reads are not available on these tuners (reads return the raw R0 value), so the active LNA/Mixer/VGA indices are tracked in `RtlSdrReceiver` and reported through engine status and diagnostics. The gain tables, register bit merging, R828D/Blog V4 input-bit rules, and tuner I2C addresses live in `src/AetherSdr.Core/Receivers/R82xxGainPolicy.cs`; the manual RTL-SDR gain step table policy and store live in `src/AetherSdr.Core/Receivers/RtlGainTablePolicy.cs` and `src/AetherSdr.Core/Settings/RtlGainTableStore.cs`.

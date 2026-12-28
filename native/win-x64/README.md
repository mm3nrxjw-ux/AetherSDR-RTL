# Native receiver libraries

AetherSDR ships with `librtlsdr.dll` and its dependencies for RTL-SDR receivers. Other receiver families use the SoapySDR C API through `SoapySDR.dll`.

## Enabling non-RTL receivers

1. Install a 64-bit Windows build of SoapySDR and the vendor module for the receiver you want to use (for example `hackrf`, `airspy`, `airspyhf`, `sdrplay`, `lime`, `plutosdr`, `fcdproplus`, or `uhd`).
2. Copy `SoapySDR.dll` and the vendor module DLLs (and any runtime dependencies they need) next to `AetherSDR.exe`.
3. Start AetherSDR, choose the manufacturer and model in the Hardware card, then press Refresh.

If `SoapySDR.dll` or the selected vendor module is missing, AetherSDR reports that the model is unavailable and keeps running with the RTL-SDR backend.

The SoapySDR import definitions live in `src/AetherSdr.Core/Native/SoapySdrNative.cs`; the receiver adapter is `src/AetherSdr.Core/Receivers/SoapySdrReceiver.cs`.

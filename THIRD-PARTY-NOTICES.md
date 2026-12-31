# Third-party notices

AetherSDR is built with and distributes the following third-party components.

## librtlsdr

- **Version/source:** Osmocom weekly Windows x64 build `rtl-sdr-64bit-20261018.zip`, downloaded from <https://downloads.osmocom.org/binaries/windows/rtl-sdr/>.
- **Upstream source:** <https://github.com/librtlsdr/librtlsdr> and <https://osmocom.org/projects/rtl-sdr/wiki>.
- **License:** GNU General Public License, version 2.0. Full text: `LICENSES/librtlsdr-GPL-2.0.txt`.
- **Bundled file:** `librtlsdr.dll` (unmodified binary from the package above).

## libusb

- **Version/source:** Bundled with the Osmocom `rtl-sdr-64bit-20261018.zip` package.
- **Upstream source:** <https://github.com/libusb/libusb>.
- **License:** GNU Lesser General Public License, version 2.1. Full text: `LICENSES/libusb-LGPL-2.1.txt`.
- **Bundled file:** `libusb-1.0.dll` (unmodified binary from the package above).

## mingw-w64 runtime

- **Version/source:** Bundled with the Osmocom `rtl-sdr-64bit-20261018.zip` package.
- **Upstream source:** <https://www.mingw-w64.org/>.
- **License:** Permissive mingw-w64 runtime license (see the mingw-w64 project for the current runtime copying terms).
- **Bundled file:** `libwinpthread-1.dll` (unmodified binary from the package above).

## NAudio

- **Version:** 2.2.1 (NuGet package `NAudio`).
- **Upstream source:** <https://github.com/naudio/NAudio>.
- **License:** MIT. Full text: `LICENSES/NAudio-MIT.txt`.
- **Usage:** WASAPI shared-mode audio output, WAV file writing, and audio endpoint enumeration.

## CUETools.Codecs and CUETools.Codecs.FLAKE

- **Version:** CUETools.Codecs 1.0.2 and CUETools.Codecs.FLAKE 1.0.5 (NuGet packages, .NET Standard 2.0 ports).
- **Upstream source:** <https://github.com/EntangledBits/CUETools.Codecs>; original FLAKE code by Gregory S. Chudov and Justin Ruggles.
- **License:** GNU Lesser General Public License, version 3.0. Full text: `LICENSES/CUETools-Codecs-LGPL-3.0.txt`.
- **Usage:** FLAC encoding of demodulated audio.

## OggVorbisEncoder

- **Version:** 1.2.2 (NuGet package `OggVorbisEncoder`).
- **Upstream source:** <https://github.com/SteveLillis/.NET-Ogg-Vorbis-Encoder>.
- **License:** MIT. Full text: `LICENSES/OggVorbisEncoder-MIT.txt`.
- **Usage:** OGG Vorbis encoding of demodulated audio.

## .NET and WPF

- **Version:** .NET 10, Windows Desktop runtime.
- **Upstream source:** <https://github.com/dotnet/runtime> and <https://github.com/dotnet/wpf>.
- **License:** MIT.
- **Usage:** The self-contained Windows x64 publish bundles the .NET runtime and WPF framework.

## SoapySDR (optional, not bundled)

- **Upstream source:** <https://github.com/pothosware/SoapySDR>.
- **License:** Boost Software License 1.0.
- **Usage:** Optional runtime backend for non-RTL receivers. AetherSDR imports the SoapySDR C API from `SoapySDR.dll`; the DLL and vendor modules are not bundled and must be supplied by the user.

## GPL-2.0 note

AetherSDR links against `librtlsdr.dll`, which is licensed under GPL-2.0. If you redistribute the combined application, you must comply with GPL-2.0 for the combined work, including providing the corresponding source and license notices. The AetherSDR source is included alongside this notice in the project workspace.

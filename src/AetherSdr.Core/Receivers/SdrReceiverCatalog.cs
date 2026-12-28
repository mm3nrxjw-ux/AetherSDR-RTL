namespace AetherSdr.Core.Receivers;

public enum SdrBackendKind
{
    RtlSdr,
    SoapySdr,
}

public sealed record SdrReceiverModel(
    string Id,
    string Manufacturer,
    string Model,
    SdrBackendKind Backend,
    string DriverKey,
    string TunerName,
    string Notes)
{
    public override string ToString() => Model;
}

public static class SdrReceiverCatalog
{
    public static readonly IReadOnlyList<SdrReceiverModel> All = new[]
    {
        new SdrReceiverModel("rtl-r820t", "Realtek", "RTL-SDR R820T", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R820T", "RTL2832U + R820T"),
        new SdrReceiverModel("rtl-r820t2", "Realtek", "RTL-SDR R820T2", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R820T2", "RTL2832U + R820T2"),
        new SdrReceiverModel("rtl-r828d", "Realtek", "RTL-SDR R828D", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R828D", "RTL2832U + R828D"),
        new SdrReceiverModel("rtl-e4000", "Realtek", "RTL-SDR E4000", SdrBackendKind.RtlSdr, "rtlsdr", "Elonics E4000", "RTL2832U + E4000"),
        new SdrReceiverModel("nooelec-smart", "Nooelec", "NESDR Smart", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R820T2", "RTL2832U + R820T2"),
        new SdrReceiverModel("nooelec-mini2", "Nooelec", "NESDR Mini 2+", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R820T2", "RTL2832U + R820T2"),
        new SdrReceiverModel("rtlsdrblog-v3", "RTL-SDR Blog", "RTL-SDR Blog V3", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R820T2", "RTL2832U + R820T2"),
        new SdrReceiverModel("rtlsdrblog-v4", "RTL-SDR Blog", "RTL-SDR Blog V4", SdrBackendKind.RtlSdr, "rtlsdr", "Rafael Micro R828D", "RTL2832U + R828D"),
        new SdrReceiverModel("hackrf-one", "Great Scott Gadgets", "HackRF One", SdrBackendKind.SoapySdr, "hackrf", "HackRF One", "Requires SoapySDR + HackRF module"),
        new SdrReceiverModel("airspy-r2", "Airspy", "Airspy R2", SdrBackendKind.SoapySdr, "airspy", "Airspy R2", "Requires SoapySDR + Airspy module"),
        new SdrReceiverModel("airspy-mini", "Airspy", "Airspy Mini", SdrBackendKind.SoapySdr, "airspy", "Airspy Mini", "Requires SoapySDR + Airspy module"),
        new SdrReceiverModel("airspy-hf-plus", "Airspy", "Airspy HF+ Discovery", SdrBackendKind.SoapySdr, "airspyhf", "Airspy HF+ Discovery", "Requires SoapySDR + AirspyHF module"),
        new SdrReceiverModel("sdrplay-rsp1", "SDRplay", "RSP1", SdrBackendKind.SoapySdr, "sdrplay", "SDRplay RSP1", "Requires SoapySDR + SDRplay module"),
        new SdrReceiverModel("sdrplay-rsp1a", "SDRplay", "RSP1A", SdrBackendKind.SoapySdr, "sdrplay", "SDRplay RSP1A", "Requires SoapySDR + SDRplay module"),
        new SdrReceiverModel("sdrplay-rsp2", "SDRplay", "RSP2", SdrBackendKind.SoapySdr, "sdrplay", "SDRplay RSP2", "Requires SoapySDR + SDRplay module"),
        new SdrReceiverModel("sdrplay-rspdx", "SDRplay", "RSPdx", SdrBackendKind.SoapySdr, "sdrplay", "SDRplay RSPdx", "Requires SoapySDR + SDRplay module"),
        new SdrReceiverModel("sdrplay-rspduo", "SDRplay", "RSPduo", SdrBackendKind.SoapySdr, "sdrplay", "SDRplay RSPduo", "Requires SoapySDR + SDRplay module"),
        new SdrReceiverModel("lime-mini", "Lime Microsystems", "LimeSDR Mini", SdrBackendKind.SoapySdr, "lime", "LimeSDR Mini", "Requires SoapySDR + LimeSuite module"),
        new SdrReceiverModel("lime-usb", "Lime Microsystems", "LimeSDR USB", SdrBackendKind.SoapySdr, "lime", "LimeSDR USB", "Requires SoapySDR + LimeSuite module"),
        new SdrReceiverModel("plutosdr", "Analog Devices", "ADALM-PLUTO", SdrBackendKind.SoapySdr, "plutosdr", "ADALM-PLUTO", "Requires SoapySDR + PlutoSDR module"),
        new SdrReceiverModel("fcdproplus", "Funcube", "Funcube Dongle Pro+", SdrBackendKind.SoapySdr, "fcdproplus", "Funcube Dongle Pro+", "Requires SoapySDR + Funcube module"),
        new SdrReceiverModel("usrp-b200", "Ettus Research", "USRP B200", SdrBackendKind.SoapySdr, "uhd", "USRP B200", "Requires SoapySDR + UHD module"),
        new SdrReceiverModel("usrp-b210", "Ettus Research", "USRP B210", SdrBackendKind.SoapySdr, "uhd", "USRP B210", "Requires SoapySDR + UHD module"),
        new SdrReceiverModel("soapy-generic", "Generic", "SoapySDR Device", SdrBackendKind.SoapySdr, "", "SoapySDR", "Any device exposed by SoapySDR"),
    };

    public static IReadOnlyList<string> Manufacturers { get; } = All
        .Select(model => model.Manufacturer)
        .Distinct()
        .ToList();

    public static SdrReceiverModel Default => All[0];

    public static IReadOnlyList<SdrReceiverModel> ForManufacturer(string manufacturer) =>
        All.Where(model => model.Manufacturer == manufacturer).ToList();

    public static SdrReceiverModel Get(string? id) =>
        All.FirstOrDefault(model => model.Id == id) ?? Default;
}

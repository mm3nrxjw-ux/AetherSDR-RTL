using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class ReceiverCatalogTests
{
    [Fact]
    public void DefaultModel_IsRtlSdr()
    {
        Assert.Equal(SdrBackendKind.RtlSdr, SdrReceiverCatalog.Default.Backend);
        Assert.Equal("Realtek", SdrReceiverCatalog.Default.Manufacturer);
    }

    [Fact]
    public void Catalog_ContainsRequestedManufacturersAndModels()
    {
        Assert.Contains("Realtek", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Great Scott Gadgets", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Airspy", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("SDRplay", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Lime Microsystems", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Analog Devices", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Funcube", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Ettus Research", SdrReceiverCatalog.Manufacturers);
        Assert.Contains("Generic", SdrReceiverCatalog.Manufacturers);

        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "HackRF One");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "Airspy R2");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "RSPdx");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "LimeSDR Mini");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "ADALM-PLUTO");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "Funcube Dongle Pro+");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "USRP B210");
        Assert.Contains(SdrReceiverCatalog.All, model => model.Model == "SoapySDR Device");
    }

    [Fact]
    public void Catalog_ModelIdsAreUnique()
    {
        var ids = SdrReceiverCatalog.All.Select(model => model.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Catalog_FiltersModelsByManufacturer()
    {
        var airspy = SdrReceiverCatalog.ForManufacturer("Airspy");
        Assert.NotEmpty(airspy);
        Assert.All(airspy, model => Assert.Equal("Airspy", model.Manufacturer));
        Assert.Contains(airspy, model => model.Model == "Airspy HF+ Discovery");
    }

    [Fact]
    public void Catalog_GetFallsBackToDefault()
    {
        Assert.Equal(SdrReceiverCatalog.Default.Id, SdrReceiverCatalog.Get("not-a-model").Id);
        Assert.Equal("hackrf-one", SdrReceiverCatalog.Get("hackrf-one").Id);
    }
}

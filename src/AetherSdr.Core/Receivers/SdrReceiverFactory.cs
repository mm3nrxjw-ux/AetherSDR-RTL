using AetherSdr.Core.Native;

namespace AetherSdr.Core.Receivers;

public static class SdrReceiverFactory
{
    public static IReadOnlyList<SdrDeviceInfo> GetDevices(SdrReceiverModel model)
    {
        if (model.Backend == SdrBackendKind.RtlSdr)
        {
            return RtlSdrNative.GetDevices()
                .Select(device => new SdrDeviceInfo(
                    device.Index,
                    device.Name,
                    device.Manufacturer,
                    device.Product,
                    device.Serial,
                    "rtlsdr"))
                .ToList();
        }

        return SoapySdrNative.GetDevices(model.DriverKey);
    }

    public static ISdrReceiver Create(SdrReceiverModel model) => model.Backend switch
    {
        SdrBackendKind.RtlSdr => new RtlSdrReceiver(),
        _ => new SoapySdrReceiver(model.DriverKey, model.Model),
    };
}

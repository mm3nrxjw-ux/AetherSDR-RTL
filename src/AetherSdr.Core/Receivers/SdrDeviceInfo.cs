namespace AetherSdr.Core.Receivers;

public sealed record SdrDeviceInfo(
    int Index,
    string Name,
    string Manufacturer,
    string Product,
    string Serial,
    string DriverKey)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Serial)
        ? Name
        : $"{Name} · {Serial}";

    public override string ToString() => DisplayName;
}

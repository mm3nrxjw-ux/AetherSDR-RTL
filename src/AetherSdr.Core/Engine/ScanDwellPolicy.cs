namespace AetherSdr.Core.Engine;

public static class ScanDwellPolicy
{
    public const int MinDwellMs = 50;
    public const int MaxDwellMs = 2000;
    public const int DefaultDwellMs = 140;

    public static int Normalize(int dwellMs) => Math.Clamp(dwellMs, MinDwellMs, MaxDwellMs);
}

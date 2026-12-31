namespace AetherSdr.Core.Receivers;

/// <summary>
/// Tuning policy for librtlsdr USB transfer buffers. librtlsdr allocates the transfer
/// buffers when rtlsdr_read_async starts and requires the buffer length to be a multiple
/// of 512 bytes.
/// </summary>
public static class RtlUsbBufferPolicy
{
    public const int MinBufferCount = 1;
    public const int MaxBufferCount = 64;
    public const int DefaultBufferCount = 15;
    public const int MinBufferSizeKb = 8;
    public const int MaxBufferSizeKb = 1024;
    public const int DefaultBufferSizeKb = 256;
    public const int BufferAlignmentBytes = 512;

    public static int NormalizeBufferCount(int count) =>
        Math.Clamp(count, MinBufferCount, MaxBufferCount);

    public static int NormalizeBufferSizeKb(int sizeKb) =>
        Math.Clamp(sizeKb, MinBufferSizeKb, MaxBufferSizeKb);

    public static uint ToBufferLengthBytes(int sizeKb) =>
        (uint)NormalizeBufferSizeKb(sizeKb) * 1024u;

    public static int ToBufferSizeKb(uint lengthBytes)
    {
        var rounded = (int)Math.Round(lengthBytes / 1024.0, MidpointRounding.AwayFromZero);
        return NormalizeBufferSizeKb(rounded);
    }

    public static long TotalBufferBytes(int count, int sizeKb) =>
        (long)NormalizeBufferCount(count) * NormalizeBufferSizeKb(sizeKb) * 1024L;

    public static string FormatSummary(int count, int sizeKb)
    {
        var normalizedCount = NormalizeBufferCount(count);
        var normalizedSize = NormalizeBufferSizeKb(sizeKb);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{normalizedCount} x {normalizedSize} KB ({TotalBufferBytes(normalizedCount, normalizedSize) / 1024} KB total)");
    }
}

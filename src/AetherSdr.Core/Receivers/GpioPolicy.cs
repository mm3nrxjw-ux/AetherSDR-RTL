using System.Globalization;

namespace AetherSdr.Core.Receivers;

/// <summary>
/// One SoapySDR GPIO bank readback. Direction bits set to 1 are outputs; value bits are the output levels.
/// </summary>
public sealed record SdrGpioBank(string Name, uint DirectionMask, uint OutputMask);

public static class GpioPolicy
{
    public const int MinRefreshIntervalMs = 500;

    public static bool TryParseMask(string? text, out uint mask)
    {
        mask = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim().Replace("_", string.Empty);
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            var digits = trimmed[2..];
            if (digits.Length == 0 || digits.Length > 8) return false;
            return uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out mask);
        }

        if (trimmed.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            var digits = trimmed[2..];
            if (digits.Length == 0 || digits.Length > 32) return false;
            uint value = 0;
            foreach (var ch in digits)
            {
                if (ch is not ('0' or '1')) return false;
                value = (value << 1) | (uint)(ch - '0');
            }

            mask = value;
            return true;
        }

        if (trimmed.StartsWith('+') || trimmed.StartsWith('-')) return false;
        return uint.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out mask);
    }

    public static string FormatMask(uint mask) => $"0x{mask:X}";

    public static string FormatBankLine(SdrGpioBank bank) =>
        $"{bank.Name}: dir {FormatMask(bank.DirectionMask)}, out {FormatMask(bank.OutputMask)}";

    public static string FormatSummary(IReadOnlyList<SdrGpioBank> banks) =>
        banks.Count == 0 ? "none" : string.Join("; ", banks.Select(FormatBankLine));

    public static SdrGpioBank? FindBank(IReadOnlyList<SdrGpioBank> banks, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var normalized = name.Trim();
        foreach (var bank in banks)
        {
            if (string.Equals(bank.Name, normalized, StringComparison.OrdinalIgnoreCase)) return bank;
        }

        return null;
    }
}

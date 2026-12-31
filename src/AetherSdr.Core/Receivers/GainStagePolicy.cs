using System.Globalization;

namespace AetherSdr.Core.Receivers;

public sealed record GainStage(
    string Name,
    string Label,
    int TenthDb,
    int MinTenthDb,
    int MaxTenthDb,
    int StepTenthDb);

/// <summary>
/// Frontend gain stage policy for receivers that expose named SoapySDR gain elements
/// such as LNA, mixer, and baseband/VGA stages.
/// </summary>
public static class GainStagePolicy
{
    public const int DefaultStepTenthDb = 1;

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        return string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static string LabelFor(string? name)
    {
        var normalized = NormalizeName(name);
        if (normalized.Length == 0) return string.Empty;
        return normalized.ToUpperInvariant() switch
        {
            "LNA" => "LNA",
            "MIX" or "MIXER" => "Mixer",
            "BB" or "BASEBAND" or "VGA" => "Baseband",
            "IF" => "IF",
            "AMP" or "AMPLIFIER" => "Amplifier",
            "TIA" => "TIA",
            "PAD" => "PAD",
            _ => normalized,
        };
    }

    public static bool TryCreate(
        string? name,
        double currentDb,
        double minDb,
        double maxDb,
        double stepDb,
        out GainStage stage)
    {
        stage = null!;
        var normalized = NormalizeName(name);
        if (normalized.Length == 0) return false;
        if (!double.IsFinite(currentDb) || !double.IsFinite(minDb) || !double.IsFinite(maxDb) || maxDb < minDb)
        {
            return false;
        }

        var minTenth = ToTenthDb(minDb);
        var maxTenth = ToTenthDb(maxDb);
        if (maxTenth < minTenth) return false;
        var stepTenth = double.IsFinite(stepDb) && stepDb > 0.0
            ? Math.Max(1, ToTenthDb(stepDb))
            : DefaultStepTenthDb;
        if (stepTenth > maxTenth - minTenth && maxTenth > minTenth)
        {
            stepTenth = maxTenth - minTenth;
        }

        var currentTenth = QuantizeTenthDb(ToTenthDb(currentDb), minTenth, maxTenth, stepTenth);
        stage = new GainStage(normalized, LabelFor(normalized), currentTenth, minTenth, maxTenth, stepTenth);
        return true;
    }

    public static int ToTenthDb(double db)
    {
        if (!double.IsFinite(db)) return 0;
        var clamped = Math.Clamp(db, -1000.0, 1000.0);
        return (int)Math.Round(clamped * 10.0, MidpointRounding.AwayFromZero);
    }

    public static int ClampTenthDb(int tenthDb, int minTenthDb, int maxTenthDb)
    {
        if (maxTenthDb < minTenthDb) return minTenthDb;
        return Math.Clamp(tenthDb, minTenthDb, maxTenthDb);
    }

    public static int QuantizeTenthDb(int tenthDb, int minTenthDb, int maxTenthDb, int stepTenthDb)
    {
        var clamped = ClampTenthDb(tenthDb, minTenthDb, maxTenthDb);
        if (stepTenthDb <= 1 || maxTenthDb <= minTenthDb) return clamped;
        var steps = (int)Math.Round((clamped - minTenthDb) / (double)stepTenthDb, MidpointRounding.AwayFromZero);
        return ClampTenthDb(minTenthDb + steps * stepTenthDb, minTenthDb, maxTenthDb);
    }

    public static string FormatDb(int tenthDb) =>
        string.Create(CultureInfo.InvariantCulture, $"{tenthDb / 10.0:0.0} dB");
}

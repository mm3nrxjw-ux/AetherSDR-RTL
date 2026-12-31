using System.Globalization;

namespace AetherSdr.Core.Receivers;

public readonly record struct R82xxGainDistribution(int LnaIndex, int MixerIndex, int VgaIndex);

/// <summary>
/// Gain tables and register helpers for Rafael Micro R820T/R828D tuners.
/// Indices are the raw 4-bit register codes; VGA index 16 selects AGC control.
/// </summary>
public static class R82xxGainPolicy
{
    public const int MinStageIndex = 0;
    public const int MaxStageIndex = 15;
    public const int VgaAgcIndex = 16;

    public const string LnaStage = "LNA";
    public const string MixerStage = "Mixer";
    public const string VgaStage = "VGA";

    public static readonly string[] StageNames = { LnaStage, MixerStage, VgaStage };

    private const int VgaBaseGainTenthDb = -47;

    private static readonly int[] LnaStepsTenthDb =
    {
        0, 9, 13, 40, 38, 13, 31, 22, 26, 31, 26, 14, 19, 5, 35, 13,
    };

    private static readonly int[] MixerStepsTenthDb =
    {
        0, 5, 10, 10, 19, 9, 10, 25, 17, 10, 8, 16, 13, 6, 3, -8,
    };

    private static readonly int[] VgaStepsTenthDb =
    {
        0, 26, 26, 30, 42, 35, 24, 13, 14, 32, 36, 34, 35, 37, 35, 36,
    };

    private static readonly int[] LnaGainTableTenthDb = BuildCumulative(0, LnaStepsTenthDb);
    private static readonly int[] MixerGainTableTenthDb = BuildCumulative(0, MixerStepsTenthDb);
    private static readonly int[] VgaGainTableTenthDb = BuildCumulative(VgaBaseGainTenthDb, VgaStepsTenthDb);

    private static int[] BuildCumulative(int initial, int[] steps)
    {
        var table = new int[steps.Length];
        var total = initial;
        for (var i = 0; i < steps.Length; i++)
        {
            total += steps[i];
            table[i] = total;
        }

        return table;
    }

    public static bool IsSupportedTuner(int tunerType) => tunerType is 5 or 6;

    public static byte I2cAddressForTuner(int tunerType) => tunerType == 6 ? (byte)0x74 : (byte)0x34;

    public static bool IsKnownStage(string? name)
    {
        var normalized = GainStagePolicy.NormalizeName(name);
        return normalized.Equals(LnaStage, StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals(MixerStage, StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals(VgaStage, StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeStageName(string? name)
    {
        var normalized = GainStagePolicy.NormalizeName(name);
        if (normalized.Equals(LnaStage, StringComparison.OrdinalIgnoreCase)) return LnaStage;
        if (normalized.Equals(MixerStage, StringComparison.OrdinalIgnoreCase)) return MixerStage;
        if (normalized.Equals(VgaStage, StringComparison.OrdinalIgnoreCase)) return VgaStage;
        return normalized;
    }

    public static string LabelForStage(string? name) => NormalizeStageName(name);

    public static int MaxIndexForStage(string? name) =>
        NormalizeStageName(name).Equals(VgaStage, StringComparison.OrdinalIgnoreCase) ? VgaAgcIndex : MaxStageIndex;

    public static int NormalizeIndex(string? name, int index)
    {
        var max = MaxIndexForStage(name);
        return Math.Clamp(index, MinStageIndex, max);
    }

    public static int GainTenthDbForIndex(string? name, int index)
    {
        var stage = NormalizeStageName(name);
        var clamped = Math.Clamp(index, MinStageIndex, MaxStageIndex);
        return stage switch
        {
            LnaStage => LnaGainTableTenthDb[clamped],
            MixerStage => MixerGainTableTenthDb[clamped],
            VgaStage => VgaGainTableTenthDb[clamped],
            _ => 0,
        };
    }

    public static int LnaGainTenthDb(int index) => GainTenthDbForIndex(LnaStage, index);

    public static int MixerGainTenthDb(int index) => GainTenthDbForIndex(MixerStage, index);

    public static int VgaGainTenthDb(int index) => GainTenthDbForIndex(VgaStage, index);

    public static int TotalRfGainTenthDb(int lnaIndex, int mixerIndex) =>
        LnaGainTenthDb(lnaIndex) + MixerGainTenthDb(mixerIndex);

    public static (int LnaIndex, int MixerIndex) RfIndicesForGain(int gainTenthDb)
    {
        var lnaIndex = 0;
        var mixerIndex = 0;
        var totalGain = 0;
        for (var i = 0; i < 15; i++)
        {
            if (totalGain >= gainTenthDb) break;
            totalGain += LnaStepsTenthDb[++lnaIndex];
            if (totalGain >= gainTenthDb) break;
            totalGain += MixerStepsTenthDb[++mixerIndex];
        }

        return (lnaIndex, mixerIndex);
    }

    public static int TotalStageGainTenthDb(R82xxGainDistribution distribution)
    {
        var total = TotalRfGainTenthDb(distribution.LnaIndex, distribution.MixerIndex);
        if (distribution.VgaIndex <= MaxStageIndex)
        {
            total += VgaGainTenthDb(distribution.VgaIndex);
        }

        return total;
    }

    public static string FormatStageGain(string? name, int index)
    {
        if (NormalizeStageName(name).Equals(VgaStage, StringComparison.OrdinalIgnoreCase) &&
            NormalizeIndex(name, index) >= VgaAgcIndex)
        {
            return "AGC";
        }

        return GainStagePolicy.FormatDb(GainTenthDbForIndex(name, index));
    }

    public static R82xxGainDistribution Normalize(R82xxGainDistribution distribution) => new(
        Math.Clamp(distribution.LnaIndex, MinStageIndex, MaxStageIndex),
        Math.Clamp(distribution.MixerIndex, MinStageIndex, MaxStageIndex),
        Math.Clamp(distribution.VgaIndex, MinStageIndex, VgaAgcIndex));

    public static R82xxGainDistribution WithStageIndex(R82xxGainDistribution distribution, string? name, int index)
    {
        var normalized = Normalize(distribution);
        return NormalizeStageName(name) switch
        {
            LnaStage => normalized with { LnaIndex = Math.Clamp(index, MinStageIndex, MaxStageIndex) },
            MixerStage => normalized with { MixerIndex = Math.Clamp(index, MinStageIndex, MaxStageIndex) },
            VgaStage => normalized with { VgaIndex = Math.Clamp(index, MinStageIndex, VgaAgcIndex) },
            _ => normalized,
        };
    }

    public static int IndexForStage(R82xxGainDistribution distribution, string? name)
    {
        var normalized = Normalize(distribution);
        return NormalizeStageName(name) switch
        {
            LnaStage => normalized.LnaIndex,
            MixerStage => normalized.MixerIndex,
            VgaStage => normalized.VgaIndex,
            _ => 0,
        };
    }

    public static byte MergeLnaRegister(byte current, int lnaIndex)
    {
        var index = Math.Clamp(lnaIndex, MinStageIndex, MaxStageIndex);
        return (byte)((current & ~0x1F) | 0x10 | index);
    }

    public static byte MergeMixerRegister(byte current, int mixerIndex)
    {
        var index = Math.Clamp(mixerIndex, MinStageIndex, MaxStageIndex);
        return (byte)((current & ~0x1F) | index);
    }

    public static byte MergeVgaRegister(byte current, int vgaIndex)
    {
        var index = Math.Clamp(vgaIndex, MinStageIndex, VgaAgcIndex);
        return index >= VgaAgcIndex
            ? (byte)((current & ~0x1F) | 0x10)
            : (byte)((current & ~0x1F) | index);
    }

    public static int DecodeLnaIndex(byte register) => register & 0x0F;

    public static int DecodeMixerIndex(byte register) => register & 0x0F;

    public static int DecodeVgaIndex(byte register) => (register & 0x10) != 0 ? VgaAgcIndex : register & 0x0F;

    public static string FormatDistribution(R82xxGainDistribution? distribution)
    {
        if (distribution == null) return string.Empty;
        var normalized = Normalize(distribution.Value);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{normalized.LnaIndex},{normalized.MixerIndex},{normalized.VgaIndex}");
    }

    public static bool TryParseDistribution(string? text, out R82xxGainDistribution? distribution)
    {
        distribution = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var lna) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var mixer) ||
            !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var vga))
        {
            return false;
        }

        if (lna < MinStageIndex || lna > MaxStageIndex ||
            mixer < MinStageIndex || mixer > MaxStageIndex ||
            vga < MinStageIndex || vga > VgaAgcIndex)
        {
            return false;
        }

        distribution = new R82xxGainDistribution(lna, mixer, vga);
        return true;
    }

    public static string FormatSummary(R82xxGainDistribution? distribution)
    {
        if (distribution == null) return "auto";
        var normalized = Normalize(distribution.Value);
        var vga = normalized.VgaIndex >= VgaAgcIndex
            ? "AGC"
            : FormatStageGain(VgaStage, normalized.VgaIndex);
        return $"LNA {FormatStageGain(LnaStage, normalized.LnaIndex)} ({normalized.LnaIndex}), Mixer {FormatStageGain(MixerStage, normalized.MixerIndex)} ({normalized.MixerIndex}), VGA {vga}" +
               (normalized.VgaIndex >= VgaAgcIndex ? string.Empty : $" ({normalized.VgaIndex})");
    }
}

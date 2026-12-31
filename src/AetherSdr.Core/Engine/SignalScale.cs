using System.Globalization;

namespace AetherSdr.Core.Engine;

public static class SignalScale
{
    public const double S9Dbfs = -73.0;
    public const double SUnitDb = 3.0;
    public const double MaxOverS9Db = 60.0;
    public const double MinDbmOffsetDb = -150.0;
    public const double MaxDbmOffsetDb = 150.0;
    public const double DefaultDbmOffsetDb = 0.0;
    public const double MinAntennaOffsetDb = -60.0;
    public const double MaxAntennaOffsetDb = 60.0;
    public const double DefaultAntennaOffsetDb = 0.0;
    public const double S1Dbfs = S9Dbfs - 8.0 * SUnitDb;
    public const double S9Plus60Dbfs = S9Dbfs + MaxOverS9Db;

    public static string FormatDbfs(double dbfs)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{dbfs:F1} dBFS");
    }

    public static double NormalizeDbmOffset(double offsetDb) =>
        double.IsFinite(offsetDb)
            ? Math.Round(Math.Clamp(offsetDb, MinDbmOffsetDb, MaxDbmOffsetDb), 1, MidpointRounding.AwayFromZero)
            : DefaultDbmOffsetDb;

    public static string FormatDbm(double dbfs, double offsetDb)
    {
        var offset = NormalizeDbmOffset(offsetDb);
        return string.Create(CultureInfo.InvariantCulture, $"{dbfs + offset:F1} dBm");
    }

    public static double NormalizeAntennaOffset(double offsetDb) =>
        double.IsFinite(offsetDb)
            ? Math.Round(Math.Clamp(offsetDb, MinAntennaOffsetDb, MaxAntennaOffsetDb), 1, MidpointRounding.AwayFromZero)
            : DefaultAntennaOffsetDb;

    public static string FormatSignedOffsetDb(double offsetDb)
    {
        if (Math.Abs(offsetDb) < 0.05) return "+0.0 dB";
        return offsetDb > 0
            ? string.Create(CultureInfo.InvariantCulture, $"+{offsetDb:0.0} dB")
            : string.Create(CultureInfo.InvariantCulture, $"{offsetDb:0.0} dB");
    }

    public static double S1DbfsFor(double s9Dbfs) =>
        (double.IsFinite(s9Dbfs) ? s9Dbfs : S9Dbfs) - 8.0 * SUnitDb;

    public static double S9Plus60DbfsFor(double s9Dbfs) =>
        (double.IsFinite(s9Dbfs) ? s9Dbfs : S9Dbfs) + MaxOverS9Db;

    public static string FormatSPoints(double dbfs) => FormatSPoints(dbfs, S9Dbfs);

    public static string FormatSPoints(double dbfs, double s9Dbfs)
    {
        var s9 = double.IsFinite(s9Dbfs) ? s9Dbfs : S9Dbfs;
        var s1 = S1DbfsFor(s9);
        if (dbfs < s1) return "S0";
        if (dbfs < s9)
        {
            var s = 1.0 + (dbfs - s1) / SUnitDb;
            return $"S{Math.Clamp((int)Math.Round(s), 1, 9)}";
        }

        var over = dbfs - s9;
        if (over >= MaxOverS9Db - SUnitDb / 2.0) return "S9+60";
        if (over < SUnitDb / 2.0) return "S9";
        var rounded = Math.Clamp((int)Math.Round(over / SUnitDb) * (int)SUnitDb, (int)SUnitDb, (int)MaxOverS9Db);
        return $"S9+{rounded}";
    }

    public static double NormalizeDbfs(double dbfs)
    {
        return Math.Clamp((dbfs + 100.0) / 100.0, 0.0, 1.0);
    }

    public static double NormalizeSPoints(double dbfs) => NormalizeSPoints(dbfs, S9Dbfs);

    public static double NormalizeSPoints(double dbfs, double s9Dbfs)
    {
        var s9 = double.IsFinite(s9Dbfs) ? s9Dbfs : S9Dbfs;
        var s1 = S1DbfsFor(s9);
        var top = S9Plus60DbfsFor(s9);
        return Math.Clamp((dbfs - s1) / (top - s1), 0.0, 1.0);
    }
}

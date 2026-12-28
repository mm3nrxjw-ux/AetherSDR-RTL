using System.Globalization;

namespace AetherSdr.Core.Engine;

public static class SignalScale
{
    public const double S9Dbfs = -73.0;
    public const double SUnitDb = 3.0;
    public const double MaxOverS9Db = 60.0;
    public const double S1Dbfs = S9Dbfs - 8.0 * SUnitDb;
    public const double S9Plus60Dbfs = S9Dbfs + MaxOverS9Db;

    public static string FormatDbfs(double dbfs)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{dbfs:F1} dBFS");
    }

    public static string FormatSPoints(double dbfs)
    {
        if (dbfs < S1Dbfs) return "S0";
        if (dbfs < S9Dbfs)
        {
            var s = 1.0 + (dbfs - S1Dbfs) / SUnitDb;
            return $"S{Math.Clamp((int)Math.Round(s), 1, 9)}";
        }

        var over = dbfs - S9Dbfs;
        if (over >= MaxOverS9Db - SUnitDb / 2.0) return "S9+60";
        if (over < SUnitDb / 2.0) return "S9";
        var rounded = Math.Clamp((int)Math.Round(over / SUnitDb) * (int)SUnitDb, (int)SUnitDb, (int)MaxOverS9Db);
        return $"S9+{rounded}";
    }

    public static double NormalizeDbfs(double dbfs)
    {
        return Math.Clamp((dbfs + 100.0) / 100.0, 0.0, 1.0);
    }

    public static double NormalizeSPoints(double dbfs)
    {
        return Math.Clamp((dbfs - S1Dbfs) / (S9Plus60Dbfs - S1Dbfs), 0.0, 1.0);
    }
}

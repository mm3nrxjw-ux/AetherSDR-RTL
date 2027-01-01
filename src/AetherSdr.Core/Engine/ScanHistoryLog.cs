using System.Globalization;

namespace AetherSdr.Core.Engine;

public sealed record ScanHistoryRow(
    DateTimeOffset Timestamp,
    double FrequencyHz,
    string Mode,
    double SignalDbfs,
    string Source,
    string Kind);

public static class ScanHistoryLog
{
    public const string Header = "Timestamp,FrequencyMHz,Mode,SignalDbfs,Source,Kind";

    public static string FormatRow(ScanHistoryRow row)
    {
        var timestamp = row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var frequency = (row.FrequencyHz / 1_000_000.0).ToString("0.000000", CultureInfo.InvariantCulture);
        var dbfs = row.SignalDbfs.ToString("0.0", CultureInfo.InvariantCulture);
        return string.Join(',', timestamp, frequency, row.Mode, dbfs, row.Source, row.Kind);
    }

    public static string CreateDefaultPath(string baseDirectory, DateTimeOffset now) =>
        Path.Combine(baseDirectory, "Logs", $"scan-history-{now:yyyyMMdd-HHmmss}.csv");
}

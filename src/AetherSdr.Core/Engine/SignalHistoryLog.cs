using System.Globalization;

namespace AetherSdr.Core.Engine;

public sealed record SignalHistoryRow(
    DateTimeOffset Timestamp,
    double ElapsedSeconds,
    double FrequencyHz,
    string Mode,
    double BandwidthHz,
    double SignalDbfs,
    string SignalSPoints,
    double SignalDbm);

public static class SignalHistoryLog
{
    public const string Header = "Timestamp,ElapsedSeconds,FrequencyMHz,Mode,BandwidthHz,SignalDbfs,SignalSPoints,SignalDbm";

    public static string FormatRow(SignalHistoryRow row)
    {
        var timestamp = row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var elapsed = row.ElapsedSeconds.ToString("0.0", CultureInfo.InvariantCulture);
        var frequency = (row.FrequencyHz / 1_000_000.0).ToString("0.000000", CultureInfo.InvariantCulture);
        var bandwidth = row.BandwidthHz.ToString("0", CultureInfo.InvariantCulture);
        var dbfs = row.SignalDbfs.ToString("0.0", CultureInfo.InvariantCulture);
        var dbm = row.SignalDbm.ToString("0.0", CultureInfo.InvariantCulture);
        return string.Join(',', timestamp, elapsed, frequency, row.Mode, bandwidth, dbfs, row.SignalSPoints, dbm);
    }

    public static string CreateDefaultPath(string baseDirectory, DateTimeOffset now) =>
        Path.Combine(baseDirectory, "Logs", $"signal-history-{now:yyyyMMdd-HHmmss}.csv");
}

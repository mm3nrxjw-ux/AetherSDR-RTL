using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AetherSdr.Core.Settings;

public sealed record CrashRecoverySnapshot(DateTimeOffset SavedAt, AppSettings Settings);

public static class CrashRecoveryStore
{
    public const int DefaultMaxAgeDays = 7;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AetherSDR",
        "recovery.json");

    public static string Serialize(AppSettings settings, DateTimeOffset? savedAt = null) =>
        JsonSerializer.Serialize(new CrashRecoverySnapshot(savedAt ?? DateTimeOffset.Now, settings), SerializerOptions);

    public static bool TryParse(string json, out CrashRecoverySnapshot snapshot)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<CrashRecoverySnapshot>(json, SerializerOptions);
            if (parsed?.Settings == null)
            {
                snapshot = new CrashRecoverySnapshot(DateTimeOffset.MinValue, new AppSettings());
                return false;
            }

            snapshot = parsed;
            return true;
        }
        catch
        {
            snapshot = new CrashRecoverySnapshot(DateTimeOffset.MinValue, new AppSettings());
            return false;
        }
    }

    public static bool IsStale(CrashRecoverySnapshot snapshot, DateTimeOffset now, TimeSpan maxAge) =>
        snapshot.SavedAt <= DateTimeOffset.MinValue || now - snapshot.SavedAt > maxAge;

    public static void Save(AppSettings settings, string? path = null, DateTimeOffset? savedAt = null)
    {
        var target = path ?? DefaultPath;
        var directory = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var temp = target + ".tmp";
        File.WriteAllText(temp, Serialize(settings, savedAt));
        File.Move(temp, target, overwrite: true);
    }

    public static CrashRecoverySnapshot? TryLoad(
        string? path = null,
        DateTimeOffset? now = null,
        TimeSpan? maxAge = null)
    {
        var target = path ?? DefaultPath;
        try
        {
            if (!File.Exists(target)) return null;
            if (!TryParse(File.ReadAllText(target), out var snapshot)) return null;
            if (IsStale(snapshot, now ?? DateTimeOffset.Now, maxAge ?? TimeSpan.FromDays(DefaultMaxAgeDays))) return null;
            return snapshot;
        }
        catch
        {
            return null;
        }
    }

    public static void Clear(string? path = null)
    {
        var target = path ?? DefaultPath;
        try
        {
            if (File.Exists(target)) File.Delete(target);
            if (File.Exists(target + ".tmp")) File.Delete(target + ".tmp");
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    public static bool Exists(string? path = null) => File.Exists(path ?? DefaultPath);
}

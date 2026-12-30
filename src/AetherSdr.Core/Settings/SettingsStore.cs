using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AetherSdr.Core.Settings;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AetherSDR",
        "settings.json");

    public static AppSettings Load(string? path = null)
    {
        var target = path ?? DefaultPath;
        try
        {
            if (!File.Exists(target)) return new AppSettings();
            return FromJson(File.ReadAllText(target));
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static string ToJson(AppSettings settings) => JsonSerializer.Serialize(settings, SerializerOptions);

    public static bool TryFromJson(string json, out AppSettings settings)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            if (parsed == null)
            {
                settings = new AppSettings();
                return false;
            }

            settings = parsed;
            return true;
        }
        catch
        {
            settings = new AppSettings();
            return false;
        }
    }

    public static AppSettings FromJson(string json) =>
        TryFromJson(json, out var settings) ? settings : new AppSettings();

    public static void Save(AppSettings settings, string? path = null)
    {
        var target = path ?? DefaultPath;
        var directory = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = target + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, SerializerOptions));
        File.Move(temp, target, overwrite: true);
    }
}

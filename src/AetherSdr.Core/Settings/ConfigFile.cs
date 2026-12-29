using System.Text;

namespace AetherSdr.Core.Settings;

public enum ConfigFormat
{
    Ini,
    Json,
}

public sealed record ConfigFileInfo(string Path, ConfigFormat Format);

public static class ConfigFile
{
    private static readonly string[] FileNames = { "AetherSDR.json", "AetherSDR.ini" };

    public static string DefaultPath => Path.Combine(GetWritableDirectory(), "AetherSDR.ini");

    public static ConfigFileInfo? FindExisting()
    {
        foreach (var directory in CandidateDirectories())
        {
            foreach (var fileName in FileNames)
            {
                var path = Path.Combine(directory, fileName);
                if (File.Exists(path))
                {
                    return new ConfigFileInfo(path, FormatForPath(path));
                }
            }
        }

        return null;
    }

    public static ConfigFileInfo EnsureExists(AppSettings settings)
    {
        var existing = FindExisting();
        if (existing != null) return existing;

        var path = DefaultPath;
        Save(settings, path);
        return new ConfigFileInfo(path, FormatForPath(path));
    }

    public static AppSettings Load(ConfigFileInfo info) =>
        TryLoad(info, out var settings) ? settings : new AppSettings();

    public static bool TryLoad(ConfigFileInfo info, out AppSettings settings)
    {
        settings = new AppSettings();
        try
        {
            if (!File.Exists(info.Path)) return false;
            var text = File.ReadAllText(info.Path);
            return info.Format == ConfigFormat.Json
                ? SettingsStore.TryFromJson(text, out settings)
                : IniSettings.TryParse(text, out settings);
        }
        catch
        {
            settings = new AppSettings();
            return false;
        }
    }

    public static AppSettings Load(string path) => Load(new ConfigFileInfo(path, FormatForPath(path)));

    public static void Save(AppSettings settings, ConfigFileInfo info) => Save(settings, info.Path);

    public static void Save(AppSettings settings, string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var text = FormatForPath(path) == ConfigFormat.Json
            ? SettingsStore.ToJson(settings)
            : IniSettings.Write(settings);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temp, path, overwrite: true);
    }

    public static ConfigFormat FormatForPath(string path) =>
        path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? ConfigFormat.Json : ConfigFormat.Ini;

    private static IEnumerable<string> CandidateDirectories()
    {
        yield return AppContext.BaseDirectory;
        yield return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AetherSDR");
    }

    private static string GetWritableDirectory()
    {
        var appDirectory = AppContext.BaseDirectory;
        if (CanWrite(appDirectory)) return appDirectory;

        var localDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AetherSDR");
        Directory.CreateDirectory(localDirectory);
        return localDirectory;
    }

    private static bool CanWrite(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, $".aethersdr-write-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

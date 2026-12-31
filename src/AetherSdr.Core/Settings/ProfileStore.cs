using System.Globalization;

namespace AetherSdr.Core.Settings;

public static class ProfileStore
{
    public const string ProfileExtension = ".json";

    public static string ProfilesDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AetherSDR",
        "profiles");

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new System.Text.StringBuilder();
        foreach (var ch in name.Trim())
        {
            if (invalid.Contains(ch) || ch == '/' || ch == '\\') builder.Append('_');
            else builder.Append(ch);
        }

        var result = builder.ToString().Trim().TrimEnd('.');
        if (result.Length > 60) result = result[..60].Trim().TrimEnd('.');
        return result;
    }

    public static string ResolvePath(string? nameOrPath)
    {
        if (string.IsNullOrWhiteSpace(nameOrPath)) return string.Empty;
        var value = nameOrPath.Trim();
        var looksLikePath = value.EndsWith(ProfileExtension, StringComparison.OrdinalIgnoreCase)
            || value.Contains('\\') || value.Contains('/') || value.Contains(':');
        if (looksLikePath)
        {
            try
            {
                return Path.GetFullPath(value);
            }
            catch
            {
                return string.Empty;
            }
        }

        var name = NormalizeName(value);
        return name.Length == 0 ? string.Empty : Path.Combine(ProfilesDirectory, name + ProfileExtension);
    }

    public static AppSettings Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return new AppSettings();
        return SettingsStore.Load(path);
    }

    public static void Save(AppSettings settings, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Profile path is required.", nameof(path));
        SettingsStore.Save(settings, path);
    }

    public static bool Exists(string path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

    public static string DisplayName(string path) =>
        string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFileNameWithoutExtension(path);
}

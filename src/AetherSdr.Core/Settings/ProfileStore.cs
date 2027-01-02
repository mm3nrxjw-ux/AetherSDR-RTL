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

    public static IReadOnlyList<string> ListProfiles(string? directory = null)
    {
        var folder = string.IsNullOrWhiteSpace(directory) ? ProfilesDirectory : directory;
        if (!Directory.Exists(folder)) return Array.Empty<string>();
        return Directory.EnumerateFiles(folder, "*" + ProfileExtension)
            .Select(path => Path.GetFileNameWithoutExtension(path) ?? string.Empty)
            .Where(name => name.Length > 0)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool Delete(string nameOrPath)
    {
        var path = ResolvePath(nameOrPath);
        if (path.Length == 0 || !File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    private static string ResolveForDirectory(string nameOrPath, string? directory)
    {
        if (!string.IsNullOrWhiteSpace(directory) && !string.IsNullOrWhiteSpace(nameOrPath))
        {
            var value = nameOrPath.Trim();
            var looksLikePath = value.EndsWith(ProfileExtension, StringComparison.OrdinalIgnoreCase)
                || value.Contains('\\') || value.Contains('/') || value.Contains(':');
            if (!looksLikePath)
            {
                var name = NormalizeName(value);
                return name.Length == 0 ? string.Empty : Path.GetFullPath(Path.Combine(directory, name + ProfileExtension));
            }
        }

        return ResolvePath(nameOrPath);
    }

    public static string Rename(string nameOrPath, string newName, string? directory = null)
    {
        var source = ResolveForDirectory(nameOrPath, directory);
        if (source.Length == 0 || !File.Exists(source)) throw new FileNotFoundException("Profile not found.", nameOrPath);
        var normalized = NormalizeName(newName);
        if (normalized.Length == 0) throw new ArgumentException("Enter a new profile name.", nameof(newName));
        var folder = string.IsNullOrWhiteSpace(directory) ? Path.GetDirectoryName(source) ?? ProfilesDirectory : directory;
        Directory.CreateDirectory(folder);
        var target = Path.GetFullPath(Path.Combine(folder, normalized + ProfileExtension));
        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase)) return target;
        if (File.Exists(target)) throw new IOException($"A profile named '{normalized}' already exists.");
        File.Move(source, target);
        return target;
    }

    public static string Duplicate(string nameOrPath, string newName, string? directory = null)
    {
        var source = ResolveForDirectory(nameOrPath, directory);
        if (source.Length == 0 || !File.Exists(source)) throw new FileNotFoundException("Profile not found.", nameOrPath);
        var normalized = NormalizeName(newName);
        if (normalized.Length == 0) throw new ArgumentException("Enter a name for the copy.", nameof(newName));
        var folder = string.IsNullOrWhiteSpace(directory) ? Path.GetDirectoryName(source) ?? ProfilesDirectory : directory;
        Directory.CreateDirectory(folder);
        var target = Path.GetFullPath(Path.Combine(folder, normalized + ProfileExtension));
        if (File.Exists(target)) throw new IOException($"A profile named '{normalized}' already exists.");
        File.Copy(source, target, overwrite: false);
        return target;
    }

    public static bool IsStartupProfileMissing(AppSettings settings) =>
        settings != null && !string.IsNullOrWhiteSpace(settings.StartupProfile) && ResolveStartupProfilePath(settings) == null;

    public static string? AutoSelectProfile(
        double currentFrequencyHz,
        string? deviceSerial,
        bool byBand,
        bool bySerial,
        string? directory = null)
    {
        if (!byBand && !bySerial) return null;
        var folder = string.IsNullOrWhiteSpace(directory) ? ProfilesDirectory : directory;
        var serial = (deviceSerial ?? string.Empty).Trim();
        foreach (var name in ListProfiles(folder))
        {
            var path = Path.Combine(folder, name + ProfileExtension);
            if (path.Length == 0 || !File.Exists(path)) continue;
            var settings = Load(path);
            if (bySerial && serial.Length > 0 &&
                string.Equals(settings.PinnedDeviceSerial?.Trim(), serial, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            if (byBand && double.IsFinite(currentFrequencyHz) && currentFrequencyHz > 0)
            {
                var bands = BandPlanStore.Parse(settings.BandPlan);
                if (bands.Count > 0)
                {
                    var index = Math.Clamp(settings.BandIndex, 0, bands.Count - 1);
                    var band = bands[index];
                    if (currentFrequencyHz >= band.StartHz - 0.5 && currentFrequencyHz <= band.EndHz + 0.5) return path;
                }
            }
        }

        return null;
    }

    public static void Export(string nameOrPath, string destinationPath)
    {
        var source = ResolvePath(nameOrPath);
        if (source.Length == 0 || !File.Exists(source))
        {
            throw new FileNotFoundException("Profile not found.", nameOrPath);
        }

        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("Destination path is required.", nameof(destinationPath));
        var target = destinationPath.Trim();
        if (Directory.Exists(target) || target.EndsWith('\\') || target.EndsWith('/'))
        {
            Directory.CreateDirectory(target);
            target = Path.Combine(target, Path.GetFileName(source));
        }
        else
        {
            var parent = Path.GetDirectoryName(Path.GetFullPath(target));
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        }

        var fullTarget = Path.GetFullPath(target);
        if (!string.Equals(Path.GetFullPath(source), fullTarget, StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(source, fullTarget, overwrite: true);
        }
    }

    public static string Import(string sourcePath, string? targetName = null, string? directory = null)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Profile file not found.", sourcePath);
        }

        var folder = string.IsNullOrWhiteSpace(directory) ? ProfilesDirectory : directory;
        var fileName = !string.IsNullOrWhiteSpace(targetName)
            ? NormalizeName(targetName) + ProfileExtension
            : Path.GetFileName(sourcePath);
        if (string.IsNullOrWhiteSpace(fileName)) fileName = "profile" + ProfileExtension;
        if (!fileName.EndsWith(ProfileExtension, StringComparison.OrdinalIgnoreCase)) fileName += ProfileExtension;
        Directory.CreateDirectory(folder);
        var targetPath = Path.GetFullPath(Path.Combine(folder, fileName));
        var sourceFull = Path.GetFullPath(sourcePath);
        if (!string.Equals(sourceFull, targetPath, StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourceFull, targetPath, overwrite: true);
        }

        return targetPath;
    }

    public static string? ResolveStartupProfilePath(AppSettings settings)
    {
        if (settings == null || string.IsNullOrWhiteSpace(settings.StartupProfile)) return null;
        var path = ResolvePath(settings.StartupProfile);
        return path.Length > 0 && File.Exists(path) ? path : null;
    }
}

using System.Globalization;

namespace AetherSdr.Core.Engine;

public static class SpectrumExportPolicy
{
    public const string FolderName = "Exports";
    public const string FilePrefix = "spectrum_";

    public static string BuildFilePath(string folder, DateTime timestamp)
    {
        var name = string.Create(CultureInfo.InvariantCulture,
            $"{FilePrefix}{timestamp:yyyyMMdd_HHmmss}.png");
        return Path.Combine(folder, name);
    }

    public static string EnsureUniquePath(string folder, DateTime timestamp)
    {
        var path = BuildFilePath(folder, timestamp);
        if (!File.Exists(path)) return path;
        var basePath = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture,
            $"{FilePrefix}{timestamp:yyyyMMdd_HHmmss}"));
        for (var i = 2; i < 1000; i++)
        {
            var candidate = string.Create(CultureInfo.InvariantCulture, $"{basePath}_{i:000}.png");
            if (!File.Exists(candidate)) return candidate;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{basePath}_{Guid.NewGuid():N}.png");
    }
}

namespace AetherSdr.Core.Receivers;

/// <summary>
/// Parsing, normalization, and environment handling for extra SoapySDR module search folders.
/// SoapySDR discovers modules in its default install path plus the SOAPY_SDR_PLUGIN_PATH environment variable.
/// </summary>
public static class SoapyModuleSearchPathPolicy
{
    public const string PluginPathEnvironmentVariable = "SOAPY_SDR_PLUGIN_PATH";
    public const string Example = @"C:\SoapySDR\modules; D:\SDR\modules";

    private static readonly char[] Separators = { ';', '\n', '\r' };

    public static bool TryParseInput(string? text, out List<string> paths, out string? error)
    {
        paths = new List<string>();
        error = null;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var entries = text.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in entries)
        {
            var path = NormalizePath(raw);
            if (path.Length == 0) continue;
            if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                error = $"Invalid folder path '{path}'.";
                return false;
            }

            if (File.Exists(path))
            {
                error = $"'{path}' is a file, not a folder.";
                return false;
            }

            if (seen.Add(path)) paths.Add(path);
        }

        return true;
    }

    public static List<string> Normalize(IEnumerable<string?>? paths)
    {
        var result = new List<string>();
        if (paths == null) return result;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in paths)
        {
            var path = NormalizePath(raw);
            if (path.Length == 0) continue;
            if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
            if (seen.Add(path)) result.Add(path);
        }

        return result;
    }

    public static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        var trimmed = path.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            trimmed = trimmed[1..^1].Trim();
        }

        if (trimmed.Length == 0) return string.Empty;
        try
        {
            trimmed = Environment.ExpandEnvironmentVariables(trimmed);
        }
        catch
        {
            // Keep the original text when environment expansion fails.
        }

        if (string.IsNullOrWhiteSpace(trimmed)) return string.Empty;
        try
        {
            var full = Path.GetFullPath(trimmed);
            if (full.Length > 0) trimmed = full;
        }
        catch
        {
            // Leave the text as entered so validation can report the invalid path.
        }

        try
        {
            trimmed = Path.TrimEndingDirectorySeparator(trimmed);
        }
        catch
        {
            // TrimEndingDirectorySeparator is unavailable on older runtimes.
        }

        return trimmed.Trim();
    }

    public static string Format(IReadOnlyList<string>? paths) =>
        paths == null || paths.Count == 0 ? string.Empty : string.Join("; ", paths);

    public static string FormatSummary(IReadOnlyList<string>? paths) =>
        paths == null || paths.Count == 0 ? "none" : string.Join("; ", paths);

    public static string BuildPluginPathValue(string? existingValue, IEnumerable<string?>? extraPaths)
    {
        var entries = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? raw)
        {
            var path = NormalizePath(raw);
            if (path.Length == 0) return;
            if (seen.Add(path)) entries.Add(path);
        }

        if (!string.IsNullOrWhiteSpace(existingValue))
        {
            foreach (var part in existingValue.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            {
                Add(part);
            }
        }

        if (extraPaths != null)
        {
            foreach (var path in extraPaths)
            {
                Add(path);
            }
        }

        return string.Join(";", entries);
    }

    public static string ApplyEnvironment(string? originalPluginPath, IEnumerable<string?>? extraPaths)
    {
        var value = BuildPluginPathValue(originalPluginPath, extraPaths);
        Environment.SetEnvironmentVariable(PluginPathEnvironmentVariable, value.Length == 0 ? null : value);
        return value;
    }

    public static int CountMissingFolders(IEnumerable<string?>? paths) =>
        Normalize(paths).Count(path => !Directory.Exists(path));
}

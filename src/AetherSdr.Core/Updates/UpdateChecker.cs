using System.Text.Json;

namespace AetherSdr.Core.Updates;

public sealed record UpdateCheckResult(
    bool UpdateAvailable,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseName,
    string ReleaseUrl);

public static class UpdateChecker
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/mm3nrxjw-ux/AetherSDR-RTL/releases/latest";

    public static bool IsNewerVersion(string? currentVersion, string? latestVersion)
    {
        var current = ParseVersion(currentVersion);
        var latest = ParseVersion(latestVersion);
        if (current == null || latest == null) return false;
        var comparison = latest.Value.Version.CompareTo(current.Value.Version);
        if (comparison != 0) return comparison > 0;
        if (latest.Value.IsPrerelease != current.Value.IsPrerelease) return !latest.Value.IsPrerelease;
        if (!latest.Value.IsPrerelease) return false;
        return string.Compare(latest.Value.Suffix, current.Value.Suffix, StringComparison.Ordinal) > 0;
    }

    public static async Task<UpdateCheckResult> CheckAsync(
        string currentVersion,
        string apiUrl = LatestReleaseApiUrl,
        CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AetherSDR-UpdateCheck/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        using var response = await client.GetAsync(apiUrl, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() ?? string.Empty : string.Empty;
        var name = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? tag : tag;
        var url = root.TryGetProperty("html_url", out var urlElement) ? urlElement.GetString() ?? string.Empty : string.Empty;
        var current = NormalizeVersion(currentVersion);
        var latest = NormalizeVersion(tag);
        return new UpdateCheckResult(IsNewerVersion(current, latest), current, latest, name, url);
    }

    private static string NormalizeVersion(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = value.Trim().TrimStart('v', 'V');
        var cut = text.IndexOfAny(new[] { '-', '+' });
        return cut >= 0 ? text[..cut] : text;
    }

    private static ParsedVersion? ParseVersion(string? value)
    {
        var text = NormalizeVersion(value);
        if (text.Length == 0) return null;
        var numericLength = 0;
        while (numericLength < text.Length && (char.IsDigit(text[numericLength]) || text[numericLength] == '.'))
        {
            numericLength++;
        }

        var numeric = text[..numericLength];
        var suffix = text[numericLength..];
        if (!Version.TryParse(numeric, out var version)) return null;
        if (suffix.Length > 0 && !suffix.All(char.IsLetter)) return null;
        return new ParsedVersion(version, suffix.ToLowerInvariant());
    }

    private readonly record struct ParsedVersion(Version Version, string Suffix)
    {
        public bool IsPrerelease => Suffix.Length > 0;
    }
}

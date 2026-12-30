using System.Globalization;
using System.Text;

namespace AetherSdr.Core.Settings;

public sealed record MonitorLayout(string MonitorId, int Left, int Top, int Width, int Height, bool Maximized);

public static class MonitorLayoutStore
{
    public static string Serialize(IReadOnlyDictionary<string, MonitorLayout> layouts)
    {
        if (layouts.Count == 0) return string.Empty;
        var sb = new StringBuilder();
        foreach (var pair in layouts.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            var layout = pair.Value;
            if (!IsValidMonitorId(layout.MonitorId)) continue;
            if (layout.Width <= 0 || layout.Height <= 0) continue;
            if (sb.Length > 0) sb.Append(';');
            sb.Append(layout.MonitorId);
            sb.Append('|');
            sb.Append(layout.Left.ToString(CultureInfo.InvariantCulture));
            sb.Append('|');
            sb.Append(layout.Top.ToString(CultureInfo.InvariantCulture));
            sb.Append('|');
            sb.Append(layout.Width.ToString(CultureInfo.InvariantCulture));
            sb.Append('|');
            sb.Append(layout.Height.ToString(CultureInfo.InvariantCulture));
            sb.Append('|');
            sb.Append(layout.Maximized ? '1' : '0');
        }

        return sb.ToString();
    }

    public static Dictionary<string, MonitorLayout> Parse(string? text)
    {
        var layouts = new Dictionary<string, MonitorLayout>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return layouts;

        foreach (var entry in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = entry.Split('|');
            if (parts.Length != 6) continue;
            var monitorId = parts[0].Trim();
            if (!IsValidMonitorId(monitorId)) continue;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var left)) continue;
            if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var top)) continue;
            if (!int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var width)) continue;
            if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var height)) continue;
            if (width <= 0 || height <= 0) continue;
            var maximized = parts[5].Trim() == "1";
            layouts[monitorId] = new MonitorLayout(monitorId, left, top, width, height, maximized);
        }

        return layouts;
    }

    private static bool IsValidMonitorId(string? monitorId) =>
        !string.IsNullOrWhiteSpace(monitorId) &&
        monitorId.IndexOf('|') < 0 &&
        monitorId.IndexOf(';') < 0;
}

using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace AetherSdr.App;

public static class AppBuildInfo
{
    public static string Version
    {
        get
        {
            var productVersion = ReadFileVersion(info => info.ProductVersion);
            if (!string.IsNullOrWhiteSpace(productVersion)) return productVersion;
            var assembly = typeof(AppBuildInfo).Assembly;
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? assembly.GetName().Version?.ToString()
                ?? "Unknown";
        }
    }

    public static string BuildNumber
    {
        get
        {
            var fileVersion = ReadFileVersion(info => info.FileVersion);
            if (!string.IsNullOrWhiteSpace(fileVersion)) return fileVersion;
            return typeof(AppBuildInfo).Assembly.GetName().Version?.ToString() ?? "Unknown";
        }
    }

    public static string BuildDate
    {
        get
        {
            var metadata = typeof(AppBuildInfo).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => string.Equals(attribute.Key, "BuildDate", StringComparison.OrdinalIgnoreCase));
            return string.IsNullOrWhiteSpace(metadata?.Value) ? "Unknown" : metadata.Value.Trim();
        }
    }

    public static string LocalUser => Environment.UserName;

    public static string OperatingSystem => RuntimeInformation.OSDescription;

    private static string ReadFileVersion(Func<FileVersionInfo, string?> selector)
    {
        var exePath = Environment.ProcessPath;
        if (exePath is null || exePath.Length == 0 || !File.Exists(exePath)) return string.Empty;
        return selector(FileVersionInfo.GetVersionInfo(exePath)) ?? string.Empty;
    }
}

using AetherSdr.Core.Dsp;
using AetherSdr.Core.Logging;
using AetherSdr.Core.Settings;
using AetherSdr.Core.Startup;

namespace AetherSdr.Core.Tests;

public class LoggingAndCommandLineTests
{
    [Fact]
    public void LogPolicy_NormalizesAndFormats()
    {
        Assert.Equal(LogLevel.Info, LogPolicy.DefaultLevel);
        Assert.Equal(2, LogPolicy.DefaultRotationSizeMb);
        Assert.Equal(5, LogPolicy.DefaultMaxFiles);
        Assert.Equal(LogLevel.Info, LogPolicy.NormalizeLevel((LogLevel)99));
        Assert.Equal(LogLevel.Warning, LogPolicy.NormalizeLevel(LogLevel.Warning));
        Assert.Equal(1, LogPolicy.NormalizeRotationSizeMb(0));
        Assert.Equal(50, LogPolicy.NormalizeRotationSizeMb(500));
        Assert.Equal(2, LogPolicy.NormalizeMaxFiles(1));
        Assert.Equal(20, LogPolicy.NormalizeMaxFiles(99));
        Assert.False(LogPolicy.ShouldLog(LogLevel.Info, LogLevel.Debug));
        Assert.True(LogPolicy.ShouldLog(LogLevel.Info, LogLevel.Info));
        Assert.True(LogPolicy.ShouldLog(LogLevel.Warning, LogLevel.Error));
        Assert.Equal("DEBUG", LogPolicy.LevelTag(LogLevel.Debug));
        Assert.Equal("INFO", LogPolicy.LevelTag(LogLevel.Info));
        Assert.Equal("WARN", LogPolicy.LevelTag(LogLevel.Warning));
        Assert.Equal("ERROR", LogPolicy.LevelTag(LogLevel.Error));
        Assert.Equal("Debug", LogPolicy.DisplayLabel(LogLevel.Debug));
        Assert.Equal("Warning", LogPolicy.DisplayLabel(LogLevel.Warning));
        Assert.Equal("2 MB", LogPolicy.FormatRotationSize(2));
        Assert.Equal("5 files", LogPolicy.FormatMaxFiles(5));
        Assert.Equal("Info · rotate 2 MB · keep 5 files", LogPolicy.FormatSummary(LogLevel.Info, 2, 5));

        var stamp = new DateTimeOffset(2026, 12, 31, 21, 15, 30, 123, TimeSpan.FromHours(1));
        var line = LogPolicy.FormatLine(stamp, LogLevel.Warning, "Disk almost full");
        Assert.Equal("[2026-12-31 21:15:30.123 +01:00] [WARN] Disk almost full", line);
        var withException = LogPolicy.FormatLine(stamp, LogLevel.Error, "Boom", new InvalidOperationException("bad"));
        Assert.Contains("[ERROR] Boom", withException);
        Assert.Contains("InvalidOperationException", withException);
        Assert.Contains("bad", withException);
    }

    [Fact]
    public void FileLogWriter_FiltersByMinimumLevel()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aethersdr-log-" + Guid.NewGuid().ToString("N"));
        try
        {
            var stamp = new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero);
            var writer = new FileLogWriter(dir, LogLevel.Info, 1, 5, clock: () => stamp);
            Assert.False(writer.Write(LogLevel.Debug, "debug-hidden"));
            Assert.True(writer.Write(LogLevel.Info, "info-shown"));
            Assert.True(writer.Write(LogLevel.Warning, "warn-shown"));
            Assert.True(writer.Write(LogLevel.Error, "error-shown"));
            var text = File.ReadAllText(writer.LogFilePath);
            Assert.DoesNotContain("debug-hidden", text);
            Assert.Contains("[INFO] info-shown", text);
            Assert.Contains("[WARN] warn-shown", text);
            Assert.Contains("[ERROR] error-shown", text);

            writer.SetMinimumLevel(LogLevel.Debug);
            Assert.True(writer.Write(LogLevel.Debug, "debug-now-shown"));
            Assert.Contains("debug-now-shown", File.ReadAllText(writer.LogFilePath));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FileLogWriter_RotatesBySizeAndRetainsMaxFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aethersdr-rotate-" + Guid.NewGuid().ToString("N"));
        try
        {
            var stamp = new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero);
            var writer = new FileLogWriter(dir, LogLevel.Info, 1, 3, clock: () => stamp);
            var payload = new string('x', 100_000);
            for (var i = 0; i < 35; i++)
            {
                Assert.True(writer.Write(LogLevel.Info, $"line-{i:000}-{payload}"));
            }

            Assert.True(File.Exists(writer.LogFilePath));
            Assert.True(File.Exists(writer.ArchivePath(1)));
            Assert.True(File.Exists(writer.ArchivePath(2)));
            Assert.False(File.Exists(writer.ArchivePath(3)));
            var files = writer.GetExistingFiles();
            Assert.Equal(3, files.Count);
            Assert.All(files, f => Assert.True(new FileInfo(f).Length <= writer.MaxBytes));

            var allText = string.Join("\n", files.Select(File.ReadAllText));
            Assert.DoesNotContain("line-000-", allText);
            Assert.Contains("line-034-", allText);
            Assert.Contains("line-034-", File.ReadAllText(writer.LogFilePath));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FileLogWriter_WritesExceptionDetails()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aethersdr-logex-" + Guid.NewGuid().ToString("N"));
        try
        {
            var writer = new FileLogWriter(dir, LogLevel.Debug, 2, 5);
            Assert.True(writer.Write(LogLevel.Error, "Start failed", new InvalidOperationException("device busy")));
            var text = File.ReadAllText(writer.LogFilePath);
            Assert.Contains("[ERROR] Start failed", text);
            Assert.Contains("InvalidOperationException", text);
            Assert.Contains("device busy", text);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ProfileStore_ResolvesNamesAndPaths()
    {
        Assert.Equal("Field Day", ProfileStore.NormalizeName("  Field Day  "));
        Assert.Equal("bad_name", ProfileStore.NormalizeName("bad/name"));
        Assert.Equal(string.Empty, ProfileStore.NormalizeName("   "));
        var named = ProfileStore.ResolvePath("Field Day");
        Assert.Equal(Path.Combine(ProfileStore.ProfilesDirectory, "Field Day.json"), named);
        var explicitPath = Path.Combine(Path.GetTempPath(), "aethersdr-profile.json");
        Assert.Equal(Path.GetFullPath(explicitPath), ProfileStore.ResolvePath(explicitPath));
        Assert.Equal(string.Empty, ProfileStore.ResolvePath("   "));
    }

    [Fact]
    public void ProfileStore_SavesAndLoadsProfile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aethersdr-profile-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "Field Day.json");
        try
        {
            Assert.False(ProfileStore.Exists(path));
            var missing = ProfileStore.Load(path);
            Assert.Equal(99_500_000, missing.VfoFrequencyHz);
            var settings = new AppSettings
            {
                VfoFrequencyHz = 27_555_000,
                Mode = DemodMode.USB,
                Ppm = 33,
                LogLevel = LogLevel.Debug,
            };
            ProfileStore.Save(settings, path);
            Assert.True(ProfileStore.Exists(path));
            var loaded = ProfileStore.Load(path);
            Assert.Equal(27_555_000, loaded.VfoFrequencyHz);
            Assert.Equal(DemodMode.USB, loaded.Mode);
            Assert.Equal(33, loaded.Ppm);
            Assert.Equal(LogLevel.Debug, loaded.LogLevel);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void CommandLineOptions_ParseStartFrequencyModeProfileAndHeadless()
    {
        var profilePath = Path.Combine(Path.GetTempPath(), "aethersdr-cli-profile.json");
        var options = CommandLineOptions.Parse(new[]
        {
            "--frequency", "27.555",
            "--mode", "usb",
            "--profile", profilePath,
            "--headless",
            "--exit-after", "12",
        });
        Assert.Equal(27_555_000, options.StartFrequencyHz);
        Assert.Equal(DemodMode.USB, options.Mode);
        Assert.Equal(Path.GetFullPath(profilePath), options.ProfilePath);
        Assert.Equal("aethersdr-cli-profile", options.ProfileName);
        Assert.True(options.Headless);
        Assert.Equal(12, options.ExitAfterSeconds);
        Assert.Empty(options.Warnings);
        Assert.False(options.Help);
    }

    [Fact]
    public void CommandLineOptions_SupportsAliasesEqualsAndUnits()
    {
        var options = CommandLineOptions.Parse(new[]
        {
            "-f=7.100MHz",
            "-m", "AM",
            "--profile", "Field Day",
            "--duration=5",
            "--no-ui",
        });
        Assert.Equal(7_100_000, options.StartFrequencyHz);
        Assert.Equal(DemodMode.AM, options.Mode);
        Assert.Equal(Path.Combine(ProfileStore.ProfilesDirectory, "Field Day.json"), options.ProfilePath);
        Assert.Equal("Field Day", options.ProfileName);
        Assert.Equal(5, options.ExitAfterSeconds);
        Assert.True(options.Headless);
        Assert.Empty(options.Warnings);
    }

    [Fact]
    public void CommandLineOptions_ReportsInvalidAndUnknownOptions()
    {
        var options = CommandLineOptions.Parse(new[]
        {
            "--frequency", "not-a-frequency",
            "--mode", "BOGUS",
            "--profile",
            "--exit-after", "0",
            "--unknown",
            "positional",
            "--help",
        });
        Assert.Null(options.StartFrequencyHz);
        Assert.Null(options.Mode);
        Assert.Null(options.ProfilePath);
        Assert.Null(options.ExitAfterSeconds);
        Assert.True(options.Help);
        Assert.True(options.Warnings.Count >= 6);
        Assert.Contains(options.Warnings, w => w.Contains("Invalid frequency"));
        Assert.Contains(options.Warnings, w => w.Contains("Invalid mode"));
        Assert.Contains(options.Warnings, w => w.Contains("Missing value for --profile"));
        Assert.Contains(options.Warnings, w => w.Contains("Invalid exit-after"));
        Assert.Contains(options.Warnings, w => w.Contains("Unknown option: --unknown"));
        Assert.Contains(options.Warnings, w => w.Contains("Unexpected argument: positional"));
        Assert.Contains("--headless", CommandLineOptions.Usage);
        Assert.Contains("--profile", CommandLineOptions.Usage);
    }

    [Fact]
    public void CommandLineOptions_AcceptsFrequencyWithKHzAndHz()
    {
        Assert.True(CommandLineOptions.TryParseFrequencyHz("27555 kHz", out var khz));
        Assert.Equal(27_555_000, khz);
        Assert.True(CommandLineOptions.TryParseFrequencyHz("27555000 Hz", out var hz));
        Assert.Equal(27_555_000, hz);
        Assert.True(CommandLineOptions.TryParseFrequencyHz("27.555", out var mhz));
        Assert.Equal(27_555_000, mhz);
        Assert.False(CommandLineOptions.TryParseFrequencyHz("0.1", out _));
        Assert.False(CommandLineOptions.TryParseFrequencyHz("2000", out _));
        Assert.False(CommandLineOptions.TryParseFrequencyHz("abc", out _));
    }

    [Fact]
    public void LoggingSettings_RoundTripJsonAndIni()
    {
        var settings = new AppSettings
        {
            LogLevel = LogLevel.Warning,
            LogRotationSizeMb = 10,
            LogMaxFiles = 10,
        };
        var json = SettingsStore.ToJson(settings);
        Assert.Contains("\"LogLevel\": \"Warning\"", json);
        Assert.Contains("\"LogRotationSizeMb\": 10", json);
        Assert.Contains("\"LogMaxFiles\": 10", json);
        Assert.True(SettingsStore.TryFromJson(json, out var fromJson));
        Assert.Equal(LogLevel.Warning, fromJson.LogLevel);
        Assert.Equal(10, fromJson.LogRotationSizeMb);
        Assert.Equal(10, fromJson.LogMaxFiles);

        var ini = IniSettings.Write(settings);
        Assert.Contains("[Logging]", ini);
        Assert.Contains("LogLevel=Warning", ini);
        Assert.Contains("LogRotationSizeMb=10", ini);
        Assert.Contains("LogMaxFiles=10", ini);
        var fromIni = IniSettings.Parse(ini);
        Assert.Equal(LogLevel.Warning, fromIni.LogLevel);
        Assert.Equal(10, fromIni.LogRotationSizeMb);
        Assert.Equal(10, fromIni.LogMaxFiles);
    }
}

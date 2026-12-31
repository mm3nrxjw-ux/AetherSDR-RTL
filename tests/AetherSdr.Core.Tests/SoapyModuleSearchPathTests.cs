using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class SoapyModuleSearchPathTests
{
    private static string TempPath(string name) =>
        Path.Combine(Path.GetTempPath(), $"AetherSdrModules-{name}-{Guid.NewGuid():N}");

    [Fact]
    public void TryParseInput_AcceptsSemicolonNewlineQuotesAndDeduplicates()
    {
        var first = TempPath("first");
        var second = TempPath("second");
        var input = $"\"{first}\"; {second}\n{first}{Path.DirectorySeparatorChar}";

        Assert.True(SoapyModuleSearchPathPolicy.TryParseInput(input, out var paths, out var error));
        Assert.Null(error);
        Assert.Equal(new[] { first, second }, paths);

        Assert.True(SoapyModuleSearchPathPolicy.TryParseInput(null, out var empty1, out _));
        Assert.Empty(empty1);
        Assert.True(SoapyModuleSearchPathPolicy.TryParseInput("   ", out var empty2, out _));
        Assert.Empty(empty2);
        Assert.True(SoapyModuleSearchPathPolicy.TryParseInput(" ; ; \n ", out var empty3, out _));
        Assert.Empty(empty3);
    }

    [Fact]
    public void TryParseInput_RejectsFilesAndInvalidPathCharacters()
    {
        var file = Path.GetTempFileName();
        try
        {
            Assert.False(SoapyModuleSearchPathPolicy.TryParseInput(file, out _, out var fileError));
            Assert.Contains("is a file, not a folder", fileError);
        }
        finally
        {
            File.Delete(file);
        }

        Assert.False(SoapyModuleSearchPathPolicy.TryParseInput("bad|path", out _, out var invalidError));
        Assert.Contains("Invalid folder path", invalidError);

        var missing = TempPath("missing");
        Assert.True(SoapyModuleSearchPathPolicy.TryParseInput(missing, out var missingPaths, out var missingError));
        Assert.Null(missingError);
        Assert.Equal(new[] { missing }, missingPaths);
    }

    [Fact]
    public void NormalizePath_ExpandsEnvironmentVariables()
    {
        var temp = Environment.GetEnvironmentVariable("TEMP");
        if (string.IsNullOrWhiteSpace(temp)) return;

        var expected = SoapyModuleSearchPathPolicy.NormalizePath(Path.Combine(temp, "AetherSdrModulesEnv"));
        var actual = SoapyModuleSearchPathPolicy.NormalizePath("%TEMP%\\AetherSdrModulesEnv");
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void BuildPluginPathValue_PreservesExistingAndAppendsExtrasWithoutDuplicates()
    {
        var first = TempPath("existing");
        var second = TempPath("existing2");
        var extra = TempPath("extra");

        var combined = SoapyModuleSearchPathPolicy.BuildPluginPathValue(
            $"{first}; {second}",
            new[] { second.ToUpperInvariant(), extra });
        Assert.Equal($"{first};{second};{extra}", combined);

        Assert.Equal(extra, SoapyModuleSearchPathPolicy.BuildPluginPathValue(null, new[] { extra }));
        Assert.Equal(extra, SoapyModuleSearchPathPolicy.BuildPluginPathValue("   ", new[] { extra }));
        Assert.Equal(first, SoapyModuleSearchPathPolicy.BuildPluginPathValue(first, Array.Empty<string>()));
    }

    [Fact]
    public void ApplyEnvironment_CombinesOriginalAndExtrasAndRemovesWhenEmpty()
    {
        var original = Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable);
        var first = TempPath("env1");
        var second = TempPath("env2");
        var extra = TempPath("env3");
        try
        {
            var value = SoapyModuleSearchPathPolicy.ApplyEnvironment($"{first};{second}", new[] { extra });
            Assert.Equal($"{first};{second};{extra}", value);
            Assert.Equal(value, Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable));

            SoapyModuleSearchPathPolicy.ApplyEnvironment($"{first};{second}", Array.Empty<string>());
            Assert.Equal($"{first};{second}", Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable));

            SoapyModuleSearchPathPolicy.ApplyEnvironment(string.Empty, new[] { extra });
            Assert.Equal(extra, Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable));

            SoapyModuleSearchPathPolicy.ApplyEnvironment(string.Empty, Array.Empty<string>());
            Assert.Null(Environment.GetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SoapyModuleSearchPathPolicy.PluginPathEnvironmentVariable, original);
        }
    }

    [Fact]
    public void NormalizeFormatAndMissingCount_TrimDedupeAndSummarize()
    {
        var first = TempPath("normalize");
        var missing = TempPath("normalizeMissing");
        Directory.CreateDirectory(first);
        try
        {
            var normalized = SoapyModuleSearchPathPolicy.Normalize(new[]
            {
                $"  \"{first}\"  ",
                first.ToUpperInvariant(),
                "",
                null,
                "bad|path",
                missing,
            });

            Assert.Equal(new[] { first, missing }, normalized);
            Assert.Equal($"{first}; {missing}", SoapyModuleSearchPathPolicy.Format(normalized));
            Assert.Equal($"{first}; {missing}", SoapyModuleSearchPathPolicy.FormatSummary(normalized));
            Assert.Equal("none", SoapyModuleSearchPathPolicy.FormatSummary(Array.Empty<string>()));
            Assert.Equal("none", SoapyModuleSearchPathPolicy.FormatSummary(null));
            Assert.Equal(string.Empty, SoapyModuleSearchPathPolicy.Format(null));
            Assert.Equal(1, SoapyModuleSearchPathPolicy.CountMissingFolders(normalized));
        }
        finally
        {
            Directory.Delete(first, recursive: true);
        }
    }

    [Fact]
    public void Store_RoundTripsJsonAndSkipsInvalidEntries()
    {
        var first = TempPath("store1");
        var second = TempPath("store2");
        var text = SoapyModuleSearchPathStore.Serialize(new[] { first, second, first });

        var parsed = SoapyModuleSearchPathStore.Parse(text);
        Assert.Equal(new[] { first, second }, parsed);

        var skipped = SoapyModuleSearchPathStore.Parse("[\"C:\\\\SoapySDR\\\\modules\",\"\",null,\"bad|path\",\"C:\\\\SoapySDR\\\\modules\"]");
        Assert.Single(skipped);
        Assert.Equal("C:\\SoapySDR\\modules", skipped[0]);

        Assert.Empty(SoapyModuleSearchPathStore.Parse(null));
        Assert.Empty(SoapyModuleSearchPathStore.Parse("   "));
        Assert.Empty(SoapyModuleSearchPathStore.Parse("not json"));
        Assert.Empty(SoapyModuleSearchPathStore.Parse("[]"));
        Assert.Empty(SoapyModuleSearchPathStore.Parse("{}"));
        Assert.Empty(SoapyModuleSearchPathStore.Serialize(Array.Empty<string>()));
        Assert.Empty(SoapyModuleSearchPathStore.Serialize(null));
    }
}

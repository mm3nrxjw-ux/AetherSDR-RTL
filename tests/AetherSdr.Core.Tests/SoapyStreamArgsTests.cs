using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class SoapyStreamArgsTests
{
    [Fact]
    public void TryParseInput_AcceptsSemicolonNewlineAndCommaSeparatedPairs()
    {
        Assert.True(SoapyStreamArgsPolicy.TryParseInput("bufferLength=4096; WIRE=CS16", out var args, out var error));
        Assert.Null(error);
        Assert.Equal(2, args.Count);
        Assert.Equal("4096", args["bufferLength"]);
        Assert.Equal("CS16", args["WIRE"]);

        Assert.True(SoapyStreamArgsPolicy.TryParseInput("remote:mtu=4096\nremote:window=8192", out var newlineArgs, out _));
        Assert.Equal(2, newlineArgs.Count);
        Assert.Equal("8192", newlineArgs["remote:window"]);

        Assert.True(SoapyStreamArgsPolicy.TryParseInput("bufflen=32768,buffers=8", out var commaArgs, out _));
        Assert.Equal(2, commaArgs.Count);
        Assert.Equal("32768", commaArgs["bufflen"]);
        Assert.Equal("8", commaArgs["buffers"]);

        Assert.True(SoapyStreamArgsPolicy.TryParseInput("  latency = 0.25 ; WIRE=CS16; note=a=b  ", out var trimmed, out _));
        Assert.Equal("0.25", trimmed["latency"]);
        Assert.Equal("CS16", trimmed["WIRE"]);
        Assert.Equal("a=b", trimmed["note"]);
    }

    [Fact]
    public void TryParseInput_EmptyTextIsValidEmptyTable()
    {
        Assert.True(SoapyStreamArgsPolicy.TryParseInput(null, out var empty1, out _));
        Assert.Empty(empty1);
        Assert.True(SoapyStreamArgsPolicy.TryParseInput("   ", out var empty2, out _));
        Assert.Empty(empty2);
        Assert.True(SoapyStreamArgsPolicy.TryParseInput(" ; ; ", out var empty3, out _));
        Assert.Empty(empty3);
    }

    [Fact]
    public void TryParseInput_RejectsInvalidPairsKeysValuesAndDuplicates()
    {
        Assert.False(SoapyStreamArgsPolicy.TryParseInput("bufferLength", out _, out var error1));
        Assert.Contains("must use key=value", error1);
        Assert.False(SoapyStreamArgsPolicy.TryParseInput("=4096", out _, out var error2));
        Assert.Contains("must use key=value", error2);
        Assert.False(SoapyStreamArgsPolicy.TryParseInput("bad key=1", out _, out var error3));
        Assert.Contains("Invalid stream argument key", error3);
        Assert.False(SoapyStreamArgsPolicy.TryParseInput("bufferLength=", out _, out var error4));
        Assert.Contains("needs a non-empty value", error4);
        Assert.False(SoapyStreamArgsPolicy.TryParseInput("bufferLength=4096; bufferlength=8192", out _, out var error5));
        Assert.Contains("Duplicate stream argument key", error5);
    }

    [Fact]
    public void FormatAndToArray_SortKeysAndSummarize()
    {
        var args = new Dictionary<string, string>
        {
            ["WIRE"] = "CS16",
            ["remote:mtu"] = "4096",
            ["bufferLength"] = "4096",
        };

        Assert.Equal("bufferLength=4096; remote:mtu=4096; WIRE=CS16", SoapyStreamArgsPolicy.Format(args));
        Assert.Equal(new[] { "bufferLength=4096", "remote:mtu=4096", "WIRE=CS16" }, SoapyStreamArgsPolicy.ToArray(args));
        Assert.Equal("none", SoapyStreamArgsPolicy.FormatSummary(Array.Empty<string>()));
        Assert.Equal("none", SoapyStreamArgsPolicy.FormatSummary(null));
        Assert.Equal("bufferLength=4096; WIRE=CS16", SoapyStreamArgsPolicy.FormatSummary(new[] { "bufferLength=4096", "WIRE=CS16" }));
        Assert.Equal(string.Empty, SoapyStreamArgsPolicy.Format(new Dictionary<string, string>()));
    }

    [Fact]
    public void Normalize_TrimsSkipsInvalidAndReplacesDuplicatesCaseInsensitively()
    {
        var args = new Dictionary<string, string>
        {
            [" bufferLength "] = " 4096 ",
            ["WIRE"] = "CS16",
            ["bad key"] = "1",
            ["empty"] = " ",
            ["semi"] = "a;b",
            ["remote:mtu"] = "4096",
        };

        var normalized = SoapyStreamArgsPolicy.Normalize(args);
        Assert.Equal(3, normalized.Count);
        Assert.Equal("4096", normalized["bufferLength"]);
        Assert.Equal("CS16", normalized["WIRE"]);
        Assert.Equal("4096", normalized["remote:mtu"]);
        Assert.False(normalized.ContainsKey("bad key"));
        Assert.False(normalized.ContainsKey("empty"));
        Assert.False(normalized.ContainsKey("semi"));

        var duplicates = SoapyStreamArgsPolicy.Normalize(new Dictionary<string, string>
        {
            ["WIRE"] = "CS8",
            ["wire"] = "CS16",
        });
        Assert.Single(duplicates);
        Assert.Equal("CS16", duplicates["WIRE"]);
    }

    [Fact]
    public void AreEqual_ComparesDictionariesAndArrays()
    {
        var left = new Dictionary<string, string> { ["bufferLength"] = "4096", ["WIRE"] = "CS16" };
        var right = new Dictionary<string, string> { ["wire"] = "CS16", ["BUFFERLENGTH"] = "4096" };
        var different = new Dictionary<string, string> { ["bufferLength"] = "8192", ["WIRE"] = "CS16" };

        Assert.True(SoapyStreamArgsPolicy.AreEqual(left, right));
        Assert.False(SoapyStreamArgsPolicy.AreEqual(left, different));
        Assert.False(SoapyStreamArgsPolicy.AreEqual(left, null));
        Assert.True(SoapyStreamArgsPolicy.AreEqual(Array.Empty<string>(), Array.Empty<string>()));
        Assert.True(SoapyStreamArgsPolicy.AreEqual(new[] { "a=1" }, new[] { "a=1" }));
        Assert.False(SoapyStreamArgsPolicy.AreEqual(new[] { "a=1" }, new[] { "a=2" }));
        Assert.False(SoapyStreamArgsPolicy.AreEqual(new[] { "a=1" }, null));
    }

    [Fact]
    public void Store_RoundTripsJsonAndSkipsInvalidEntries()
    {
        var args = new Dictionary<string, string>
        {
            ["WIRE"] = "CS16",
            ["bufferLength"] = "4096",
            ["remote:mtu"] = "4096",
        };

        var text = SoapyStreamArgsStore.Serialize(args);
        Assert.Contains("\"bufferLength\":\"4096\"", text);
        Assert.Contains("\"WIRE\":\"CS16\"", text);
        Assert.Contains("\"remote:mtu\":\"4096\"", text);

        var parsed = SoapyStreamArgsStore.Parse(text);
        Assert.Equal(3, parsed.Count);
        Assert.Equal("4096", parsed["bufferLength"]);
        Assert.Equal("CS16", parsed["WIRE"]);
        Assert.Equal("4096", parsed["remote:mtu"]);

        var skipped = SoapyStreamArgsStore.Parse("{\"\":\"1\",\"bad key\":\"2\",\"empty\":\"\",\"semi\":\"a;b\",\"ok\":\"1\"}");
        Assert.Single(skipped);
        Assert.Equal("1", skipped["ok"]);

        Assert.Empty(SoapyStreamArgsStore.Parse(null));
        Assert.Empty(SoapyStreamArgsStore.Parse("   "));
        Assert.Empty(SoapyStreamArgsStore.Parse("not json"));
        Assert.Empty(SoapyStreamArgsStore.Parse("[]"));
        Assert.Empty(SoapyStreamArgsStore.Serialize(new Dictionary<string, string>()));
        Assert.Empty(SoapyStreamArgsStore.Serialize(null));
    }
}

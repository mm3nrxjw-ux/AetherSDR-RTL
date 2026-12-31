using AetherSdr.Core.Receivers;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class GainStageStoreTests
{
    [Fact]
    public void SerializeAndParse_RoundTripNormalizedStageNames()
    {
        var input = new Dictionary<string, int>
        {
            ["Mixer"] = 45,
            ["  LNA  "] = 120,
            ["   "] = 999,
        };

        var text = GainStageStore.Serialize(input);
        Assert.Equal("{\"LNA\":120,\"Mixer\":45}", text);

        var parsed = GainStageStore.Parse(text);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(120, parsed["LNA"]);
        Assert.Equal(45, parsed["mixer"]);
        Assert.Equal(text, GainStageStore.Serialize(parsed));
    }

    [Fact]
    public void Serialize_EmptyTable_ReturnsEmptyString()
    {
        Assert.Equal(string.Empty, GainStageStore.Serialize(new Dictionary<string, int>()));
    }

    [Fact]
    public void Parse_InvalidOrEmptyText_ReturnsEmptyTable()
    {
        Assert.Empty(GainStageStore.Parse(null));
        Assert.Empty(GainStageStore.Parse(""));
        Assert.Empty(GainStageStore.Parse("not json"));
        Assert.Empty(GainStageStore.Parse("[1,2,3]"));
    }

    [Fact]
    public void TryGetTenthDb_MatchesNormalizedStageNamesCaseInsensitively()
    {
        var saved = new Dictionary<string, int> { ["lna"] = 120, ["Frontend  LNA"] = 80 };

        Assert.True(GainStageStore.TryGetTenthDb(saved, "  LNA ", out var lna));
        Assert.Equal(120, lna);
        Assert.True(GainStageStore.TryGetTenthDb(saved, "frontend lna", out var frontend));
        Assert.Equal(80, frontend);
        Assert.False(GainStageStore.TryGetTenthDb(saved, "Mixer", out _));
        Assert.False(GainStageStore.TryGetTenthDb(null, "LNA", out _));
    }

    [Fact]
    public void ResolveTenthDb_AppliesSavedValueClampedToStageRange()
    {
        var stage = new GainStage("LNA", "LNA", 0, 0, 400, 80);

        Assert.Equal(160, GainStageStore.ResolveTenthDb(new Dictionary<string, int> { ["LNA"] = 125 }, stage));
        Assert.Equal(400, GainStageStore.ResolveTenthDb(new Dictionary<string, int> { ["LNA"] = 999 }, stage));
        Assert.Equal(0, GainStageStore.ResolveTenthDb(new Dictionary<string, int> { ["LNA"] = -50 }, stage));
        Assert.Equal(0, GainStageStore.ResolveTenthDb(new Dictionary<string, int> { ["Mixer"] = 160 }, stage));
        Assert.Equal(0, GainStageStore.ResolveTenthDb(null, stage));
    }
}

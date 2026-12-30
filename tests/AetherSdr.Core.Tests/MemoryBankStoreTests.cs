using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class MemoryBankStoreTests
{
    [Fact]
    public void SerializeAndParse_RoundTripsBanksAndChannels()
    {
        var banks = new[]
        {
            new MemoryBank
            {
                Name = "Local",
                Channels = new List<MemoryChannel>
                {
                    new() { Name = "CB 19", FrequencyHz = 27_185_000 },
                    new() { Name = "2m call", FrequencyHz = 145_500_000 },
                },
            },
            new MemoryBank
            {
                Name = "Air",
                Channels = new List<MemoryChannel>
                {
                    new() { Name = "Tower", FrequencyHz = 121_500_000 },
                },
            },
        };

        var text = MemoryBankStore.Serialize(banks);
        var parsed = MemoryBankStore.Parse(text);

        Assert.Equal(2, parsed.Count);
        Assert.Equal("Local", parsed[0].Name);
        Assert.Equal(2, parsed[0].Channels.Count);
        Assert.Equal("CB 19", parsed[0].Channels[0].Name);
        Assert.Equal(27_185_000, parsed[0].Channels[0].FrequencyHz);
        Assert.Equal("Air", parsed[1].Name);
        Assert.Equal("Tower", parsed[1].Channels[0].Name);
    }

    [Fact]
    public void Normalize_DeduplicatesBanksAndSkipsInvalidChannels()
    {
        var parsed = MemoryBankStore.Parse(
            "[{\"Name\":\"  Local  \",\"Channels\":[{\"Name\":\"  CB 19 \",\"FrequencyHz\":27185000},{\"Name\":\"\",\"FrequencyHz\":27000000},{\"Name\":\"Bad\",\"FrequencyHz\":0}]}," +
            "{\"Name\":\"local\",\"Channels\":[{\"Name\":\"2m\",\"FrequencyHz\":145500000}]}," +
            "{\"Name\":\"\",\"Channels\":[]}]");

        Assert.Single(parsed);
        Assert.Equal("local", parsed[0].Name);
        Assert.Single(parsed[0].Channels);
        Assert.Equal("2m", parsed[0].Channels[0].Name);
    }

    [Fact]
    public void Parse_InvalidOrEmpty_ReturnsEmptyList()
    {
        Assert.Empty(MemoryBankStore.Parse(null));
        Assert.Empty(MemoryBankStore.Parse("   "));
        Assert.Empty(MemoryBankStore.Parse("not json"));
        Assert.Empty(MemoryBankStore.Parse("{}"));
        Assert.Empty(MemoryBankStore.Serialize(Array.Empty<MemoryBank>()));
    }
}

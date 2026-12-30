using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class FrequencyCsvImporterTests
{
    [Fact]
    public void Parse_NameAndFrequencyHeader_ParsesQuotedValuesAndSkipsInvalidRows()
    {
        var csv = "Name,Frequency\r\n" +
                  "CB 19,27.555\r\n" +
                  "\"Local, repeater\",145.5 MHz\r\n" +
                  "Bad,abc\r\n" +
                  "# comment row\r\n" +
                  "Blank,\r\n";

        var result = FrequencyCsvImporter.Parse(csv);

        Assert.Null(result.Error);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("CB 19", result.Rows[0].Name);
        Assert.Equal(27_555_000, result.Rows[0].FrequencyHz);
        Assert.Equal("Local, repeater", result.Rows[1].Name);
        Assert.Equal(145_500_000, result.Rows[1].FrequencyHz);
        Assert.Equal(2, result.SkippedRows);
    }

    [Fact]
    public void Parse_FrequencyHeaderInKHz_ConvertsBareNumbersAndHonorsExplicitSuffixes()
    {
        var csv = "Frequency (kHz),Name\r\n145500,2m calling\r\n27.555 MHz,CB 19\r\n";

        var result = FrequencyCsvImporter.Parse(csv);

        Assert.Null(result.Error);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(145_500_000, result.Rows[0].FrequencyHz);
        Assert.Equal(27_555_000, result.Rows[1].FrequencyHz);
    }

    [Fact]
    public void Parse_HeaderlessRows_DetectsColumnOrder()
    {
        var nameFirst = FrequencyCsvImporter.Parse("CB 19,27.555\n2m calling,145.5");
        var frequencyFirst = FrequencyCsvImporter.Parse("27.555,CB 19\n145.5,2m calling");

        Assert.Null(nameFirst.Error);
        Assert.Equal("CB 19", nameFirst.Rows[0].Name);
        Assert.Equal(27_555_000, nameFirst.Rows[0].FrequencyHz);
        Assert.Null(frequencyFirst.Error);
        Assert.Equal("CB 19", frequencyFirst.Rows[0].Name);
        Assert.Equal(27_555_000, frequencyFirst.Rows[0].FrequencyHz);
    }

    [Fact]
    public void Parse_BankColumn_GroupsRowsByBank()
    {
        var csv = "Bank,Name,Frequency\nCB,CB 19,27.555\nCB,CB 20,27.565\nHam,2m calling,145.5";

        var result = FrequencyCsvImporter.Parse(csv);

        Assert.Null(result.Error);
        Assert.Equal(3, result.Rows.Count);
        Assert.Equal("CB", result.Rows[0].Bank);
        Assert.Equal("Ham", result.Rows[2].Bank);
        Assert.Equal(145_500_000, result.Rows[2].FrequencyHz);
    }

    [Fact]
    public void Parse_FrequencyOnlyHeader_GeneratesNamesFromFrequency()
    {
        var result = FrequencyCsvImporter.Parse("Frequency\n27.555\n145.5");

        Assert.Null(result.Error);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("27.555 MHz", result.Rows[0].Name);
        Assert.Equal("145.5 MHz", result.Rows[1].Name);
    }

    [Fact]
    public void Parse_MissingFrequencyColumn_ReturnsError()
    {
        var result = FrequencyCsvImporter.Parse("Name,Mode\nCB 19,AM");

        Assert.NotNull(result.Error);
        Assert.Contains("frequency column", result.Error);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public void Parse_EmptyOrNoValidRows_ReturnsError()
    {
        Assert.Equal("CSV file is empty.", FrequencyCsvImporter.Parse(null).Error);
        Assert.Equal("CSV file is empty.", FrequencyCsvImporter.Parse("   ").Error);
        var invalid = FrequencyCsvImporter.Parse("Name,Frequency\nBad,abc");
        Assert.Equal("No valid channels found in the CSV.", invalid.Error);
        Assert.Equal(1, invalid.SkippedRows);
    }

    [Fact]
    public void Import_AddsAndUpdatesChannelsInSelectedBank()
    {
        var existing = new[]
        {
            new MemoryBank
            {
                Name = "Other",
                Channels = { new MemoryChannel { Name = "Keep", FrequencyHz = 433_920_000 } },
            },
            new MemoryBank
            {
                Name = "Test Bank",
                Channels = { new MemoryChannel { Name = "Alpha", FrequencyHz = 27_555_000 } },
            },
        };
        var csv = "Name,Frequency\nAlpha,27.560\nBeta,27.575\n";

        var result = FrequencyCsvImporter.Import(csv, existing, "Test Bank", "fallback");

        Assert.True(result.Success);
        Assert.Equal(2, result.ImportedChannels);
        Assert.Equal(1, result.AddedChannels);
        Assert.Equal(1, result.UpdatedChannels);
        Assert.Equal(0, result.SkippedRows);
        Assert.Equal(new[] { "Test Bank" }, result.BankNames);
        var bank = result.Banks.Single(candidate => candidate.Name == "Test Bank");
        Assert.Equal(2, bank.Channels.Count);
        Assert.Equal(27_560_000, bank.Channels.Single(channel => channel.Name == "Alpha").FrequencyHz);
        Assert.Equal(27_575_000, bank.Channels.Single(channel => channel.Name == "Beta").FrequencyHz);
        Assert.Contains(result.Banks, candidate => candidate.Name == "Other" && candidate.Channels.Count == 1);
    }

    [Fact]
    public void Import_WithoutSelectedBank_UsesFallbackBankName()
    {
        var result = FrequencyCsvImporter.Import("Name,Frequency\nAlpha,27.555\nBeta,27.575\n", Array.Empty<MemoryBank>(), null, "channels");

        Assert.True(result.Success);
        Assert.Single(result.Banks);
        Assert.Equal("channels", result.Banks[0].Name);
        Assert.Equal(2, result.Banks[0].Channels.Count);
    }

    [Fact]
    public void Import_CsvBankColumn_CreatesMultipleBanks()
    {
        var csv = "Bank,Name,Frequency\nCB,CB 19,27.555\nHam,2m calling,145.5\nCB,CB 20,27.565\n";

        var result = FrequencyCsvImporter.Import(csv, Array.Empty<MemoryBank>(), "Selected", "channels");

        Assert.True(result.Success);
        Assert.Equal(2, result.Banks.Count);
        Assert.Equal(new[] { "CB", "Ham" }, result.BankNames);
        Assert.Equal(2, result.Banks.Single(bank => bank.Name == "CB").Channels.Count);
        Assert.Single(result.Banks.Single(bank => bank.Name == "Ham").Channels);
    }

    [Fact]
    public void Import_DuplicateRowsInCsv_LastValueWins()
    {
        var result = FrequencyCsvImporter.Import("Name,Frequency\nCB 19,27.555\nCB 19,27.565\n", Array.Empty<MemoryBank>(), "Bank", "channels");

        Assert.True(result.Success);
        Assert.Equal(2, result.ImportedChannels);
        Assert.Equal(1, result.AddedChannels);
        Assert.Equal(1, result.UpdatedChannels);
        Assert.Equal(27_565_000, result.Banks[0].Channels.Single().FrequencyHz);
    }

    [Fact]
    public void Import_Error_KeepsExistingBanks()
    {
        var existing = new[]
        {
            new MemoryBank
            {
                Name = "Existing",
                Channels = { new MemoryChannel { Name = "Alpha", FrequencyHz = 27_555_000 } },
            },
        };

        var result = FrequencyCsvImporter.Import("Name,Mode\nAlpha,AM", existing, "Existing", "channels");

        Assert.False(result.Success);
        Assert.NotNull(result.Error);
        Assert.Single(result.Banks);
        Assert.Equal("Existing", result.Banks[0].Name);
        Assert.Equal(27_555_000, result.Banks[0].Channels[0].FrequencyHz);
    }
}

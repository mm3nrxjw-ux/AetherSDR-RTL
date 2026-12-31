using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class RecordingSplitPolicyTests
{
    [Fact]
    public void NormalizeAndDefaults_ClampRangesAndModes()
    {
        Assert.Equal(300, RecordingSplitPolicy.DefaultDurationSeconds);
        Assert.Equal(100, RecordingSplitPolicy.DefaultSizeMb);
        Assert.Equal(1, RecordingSplitPolicy.NormalizeDurationSeconds(-5));
        Assert.Equal(86_400, RecordingSplitPolicy.NormalizeDurationSeconds(100_000));
        Assert.Equal(1, RecordingSplitPolicy.NormalizeSizeMb(0));
        Assert.Equal(4096, RecordingSplitPolicy.NormalizeSizeMb(9000));
        Assert.Equal(RecordingSplitMode.None, RecordingSplitPolicy.NormalizeMode((RecordingSplitMode)99));
    }

    [Fact]
    public void TryParseLimit_ValidatesDurationAndSize()
    {
        Assert.True(RecordingSplitPolicy.TryParseLimit("60", RecordingSplitMode.Duration, out var seconds, out var error));
        Assert.Equal(60, seconds);
        Assert.Equal(string.Empty, error);
        Assert.True(RecordingSplitPolicy.TryParseLimit(" 5 ", RecordingSplitMode.Size, out var mb, out _));
        Assert.Equal(5, mb);
        Assert.True(RecordingSplitPolicy.TryParseLimit("anything", RecordingSplitMode.None, out var none, out _));
        Assert.Equal(0, none);

        Assert.False(RecordingSplitPolicy.TryParseLimit("0", RecordingSplitMode.Duration, out _, out var durationError));
        Assert.Contains("between 1 and 86400", durationError);
        Assert.False(RecordingSplitPolicy.TryParseLimit("abc", RecordingSplitMode.Duration, out _, out var parseError));
        Assert.Contains("whole number", parseError);
        Assert.False(RecordingSplitPolicy.TryParseLimit("4097", RecordingSplitMode.Size, out _, out var sizeError));
        Assert.Contains("between 1 and 4096", sizeError);
        Assert.False(RecordingSplitPolicy.TryParseLimit("", RecordingSplitMode.Size, out _, out var emptyError));
        Assert.Contains("whole number", emptyError);
    }

    [Fact]
    public void LimitsSummaryAndUnits_AreStable()
    {
        Assert.Equal(0, RecordingSplitPolicy.LimitValue(RecordingSplitMode.None, 60, 5));
        Assert.Equal(60, RecordingSplitPolicy.LimitValue(RecordingSplitMode.Duration, 60, 5));
        Assert.Equal(5, RecordingSplitPolicy.LimitValue(RecordingSplitMode.Size, 60, 5));
        Assert.Equal("seconds", RecordingSplitPolicy.UnitLabel(RecordingSplitMode.Duration));
        Assert.Equal("MB", RecordingSplitPolicy.UnitLabel(RecordingSplitMode.Size));
        Assert.Equal(string.Empty, RecordingSplitPolicy.UnitLabel(RecordingSplitMode.None));
        Assert.Equal("Split off · one file per recording",
            RecordingSplitPolicy.FormatSummary(RecordingSplitMode.None, 60, 5));
        Assert.Equal("Split by duration · new file every 60 s",
            RecordingSplitPolicy.FormatSummary(RecordingSplitMode.Duration, 60, 5));
        Assert.Equal("Split by size · new file every 5 MB",
            RecordingSplitPolicy.FormatSummary(RecordingSplitMode.Size, 60, 5));
    }

    [Fact]
    public void LimitBytesAndSegmentPaths_AreDeterministic()
    {
        Assert.Equal(192_000, RecordingSplitPolicy.BytesPerSecond());
        Assert.Equal(192_000, RecordingSplitPolicy.LimitBytes(RecordingSplitMode.Duration, 1, 100));
        Assert.Equal(1_048_576, RecordingSplitPolicy.LimitBytes(RecordingSplitMode.Size, 300, 1));
        Assert.Equal(0, RecordingSplitPolicy.LimitBytes(RecordingSplitMode.None, 300, 100));

        var basePath = Path.Combine("C:\\Recordings", "aether_20261231_120000.wav");
        Assert.Equal(basePath, RecordingSplitPolicy.SegmentPath(basePath, 1));
        Assert.Equal(Path.Combine("C:\\Recordings", "aether_20261231_120000_part002.wav"),
            RecordingSplitPolicy.SegmentPath(basePath, 2));
        Assert.Equal(Path.Combine("C:\\Recordings", "aether_20261231_120000_part012.wav"),
            RecordingSplitPolicy.SegmentPath(basePath, 12));
        Assert.Equal(Path.Combine("C:\\Recordings", "aether_20261231_120000_part003.wav"),
            RecordingSplitPolicy.SegmentPath(Path.Combine("C:\\Recordings", "aether_20261231_120000"), 3));
    }

    [Fact]
    public void MetadataStore_WritesReadsAndRoundTripsSidecar()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aethersdr-metadata-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var wavPath = Path.Combine(directory, "aether_20261231_120000.wav");
            var metadata = new RecordingMetadata
            {
                RecordingFile = "aether_20261231_120000.wav",
                SegmentIndex = 2,
                FrequencyHz = 27_520_000,
                FrequencyMHz = 27.52,
                Mode = "USB",
                Format = "FLAC",
                BandwidthHz = 2440,
                StartTime = new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero),
                EndTime = new DateTimeOffset(2026, 12, 31, 12, 1, 0, TimeSpan.Zero),
                DurationSeconds = 60,
                SampleRateHz = 48_000,
                DeviceName = "Generic RTL2832U OEM",
                TunerName = "Rafael Micro R820T",
                EndReason = "DurationLimit",
            };

            Assert.Equal(wavPath + ".json", RecordingMetadataStore.SidecarPathFor(wavPath));
            Assert.True(RecordingMetadataStore.TryWrite(wavPath, metadata, out var error));
            Assert.Null(error);
            Assert.True(File.Exists(RecordingMetadataStore.SidecarPathFor(wavPath)));

            var json = File.ReadAllText(RecordingMetadataStore.SidecarPathFor(wavPath));
            Assert.Contains("\"FrequencyHz\": 27520000", json);
            Assert.Contains("\"FrequencyMHz\": 27.52", json);
            Assert.Contains("\"Mode\": \"USB\"", json);
            Assert.Contains("\"Format\": \"FLAC\"", json);
            Assert.Contains("\"SegmentIndex\": 2", json);
            Assert.Contains("\"EndReason\": \"DurationLimit\"", json);

            var loaded = RecordingMetadataStore.Read(wavPath);
            Assert.NotNull(loaded);
            Assert.Equal("aether_20261231_120000.wav", loaded!.RecordingFile);
            Assert.Equal(2, loaded.SegmentIndex);
            Assert.Equal(27_520_000, loaded.FrequencyHz);
            Assert.Equal(27.52, loaded.FrequencyMHz);
            Assert.Equal("USB", loaded.Mode);
            Assert.Equal("FLAC", loaded.Format);
            Assert.Equal(2440, loaded.BandwidthHz);
            Assert.Equal(metadata.StartTime, loaded.StartTime);
            Assert.Equal(metadata.EndTime, loaded.EndTime);
            Assert.Equal(60, loaded.DurationSeconds);
            Assert.Equal(48_000, loaded.SampleRateHz);
            Assert.Equal(16, loaded.BitsPerSample);
            Assert.Equal(2, loaded.Channels);
            Assert.Equal("Generic RTL2832U OEM", loaded.DeviceName);
            Assert.Equal("Rafael Micro R820T", loaded.TunerName);
            Assert.Equal("DurationLimit", loaded.EndReason);

            Assert.Null(RecordingMetadataStore.Deserialize("not json"));
            Assert.Null(RecordingMetadataStore.Deserialize(null));
            Assert.Null(RecordingMetadataStore.Read(Path.Combine(directory, "missing.wav")));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}

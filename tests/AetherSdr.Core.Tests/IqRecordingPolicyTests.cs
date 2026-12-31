using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class IqRecordingPolicyTests
{
    [Fact]
    public void Policy_NormalizesRatesAndClampsPlaybackSpan()
    {
        Assert.Equal(100_000, IqRecordingPolicy.NormalizeSampleRate(1));
        Assert.Equal(10_000_000, IqRecordingPolicy.NormalizeSampleRate(99_000_000));
        Assert.True(IqRecordingPolicy.IsValidSampleRate(2_048_000));
        Assert.False(IqRecordingPolicy.IsValidSampleRate(99_000));

        const int rate = 2_048_000;
        const double center = 27_520_000;
        var maxOffset = IqRecordingPolicy.MaxVfoOffsetHz(rate);
        Assert.Equal(rate * 0.42, maxOffset, 6);
        Assert.Equal(center, IqRecordingPolicy.ClampVfoFrequency(center, rate, center));
        Assert.Equal(center + maxOffset, IqRecordingPolicy.ClampVfoFrequency(center, rate, center + 10_000_000), 6);
        Assert.Equal(center - maxOffset, IqRecordingPolicy.ClampVfoFrequency(center, rate, center - 10_000_000), 6);
        Assert.Equal(center, IqRecordingPolicy.ClampVfoFrequency(center, rate, double.NaN));
    }

    [Fact]
    public void Policy_FormatsSizesDurationsAndPaths()
    {
        Assert.Equal(4_096_000, IqRecordingPolicy.BytesPerSecond(2_048_000));
        Assert.Equal(2.5, IqRecordingPolicy.DurationSeconds(10_240_000, 2_048_000), 6);
        Assert.Equal(0, IqRecordingPolicy.DurationSeconds(-5, 2_048_000));
        Assert.Equal(5_120_000, IqRecordingPolicy.SampleCount(10_240_000));
        Assert.Equal(0, IqRecordingPolicy.SampleCount(-1));
        Assert.Equal("aether_iq_20261231_120000.iq", IqRecordingPolicy.BuildFileName(new DateTime(2026, 12, 31, 12, 0, 0)));
        Assert.Equal("C:\\Recordings\\aether_iq_20261231_120000.iq", IqRecordingPolicy.NormalizePlaybackPath("C:\\Recordings\\aether_iq_20261231_120000.iq.json"));
        Assert.Equal("C:\\Recordings\\aether_iq_20261231_120000.iq", IqRecordingPolicy.NormalizePlaybackPath("C:\\Recordings\\aether_iq_20261231_120000.iq"));
        Assert.Equal("00:00", IqRecordingPolicy.FormatDuration(0));
        Assert.Equal("01:05", IqRecordingPolicy.FormatDuration(65));
        Assert.Equal("01:01:05", IqRecordingPolicy.FormatDuration(3665));
        Assert.Equal("512 B", IqRecordingPolicy.FormatBytes(512));
        Assert.Equal("2.0 KB", IqRecordingPolicy.FormatBytes(2048));
        Assert.Equal("2.0 MB", IqRecordingPolicy.FormatBytes(2L * 1024 * 1024));
        Assert.Equal("2.048 MS/s", IqRecordingPolicy.FormatSampleRate(2_048_000));
        Assert.Equal("27.520000 MHz", IqRecordingPolicy.FormatFrequencyMHz(27_520_000));
        Assert.Contains("center 27.520000 MHz", IqRecordingPolicy.FormatRecordingSummary("a.iq", 2_048_000, 27_520_000, 27_520_000));
    }

    [Fact]
    public void Policy_BuildUniquePathAvoidsExistingFileAndSidecar()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aethersdr-iq-path-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var now = new DateTime(2026, 12, 31, 12, 0, 0);
            var first = IqRecordingPolicy.BuildUniquePath(directory, now);
            Assert.EndsWith("aether_iq_20261231_120000.iq", first);
            File.WriteAllBytes(first, new byte[] { 128, 128, 128, 128 });
            var second = IqRecordingPolicy.BuildUniquePath(directory, now);
            Assert.EndsWith("aether_iq_20261231_120000_2.iq", second);
            File.WriteAllText(second + ".json", "{}");
            var third = IqRecordingPolicy.BuildUniquePath(directory, now);
            Assert.EndsWith("aether_iq_20261231_120000_3.iq", third);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MetadataStore_RoundTripsRawIqSidecar()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aethersdr-iq-meta-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "aether_iq_20261231_120000.iq");
            var metadata = new IqRecordingMetadata
            {
                RecordingFile = "aether_iq_20261231_120000.iq",
                Format = IqRecordingPolicy.FormatLabel,
                SampleFormat = IqRecordingPolicy.SampleFormat,
                SampleRateHz = 2_048_000,
                CenterFrequencyHz = 27_520_000,
                CenterFrequencyMHz = 27.52,
                VfoFrequencyHz = 27_530_000,
                VfoFrequencyMHz = 27.53,
                Mode = "USB",
                BandwidthHz = 2440,
                StartTime = new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero),
                EndTime = new DateTimeOffset(2026, 12, 31, 12, 0, 5, TimeSpan.Zero),
                DurationSeconds = 5,
                SampleCount = 10_240_000,
                ByteCount = 20_480_000,
                DeviceName = "Generic RTL2832U OEM",
                TunerName = "Rafael Micro R820T",
                EndReason = "Stopped",
            };

            Assert.Equal(path + ".json", IqRecordingMetadataStore.SidecarPathFor(path));
            Assert.True(IqRecordingMetadataStore.TryWrite(path, metadata, out var error));
            Assert.Null(error);
            var json = File.ReadAllText(path + ".json");
            Assert.Contains("\"SampleRateHz\": 2048000", json);
            Assert.Contains("\"CenterFrequencyHz\": 27520000", json);
            Assert.Contains("\"Mode\": \"USB\"", json);
            Assert.Contains("\"SampleFormat\": \"U8\"", json);
            Assert.Contains("\"EndReason\": \"Stopped\"", json);

            var loaded = IqRecordingMetadataStore.Read(path);
            Assert.NotNull(loaded);
            Assert.Equal("aether_iq_20261231_120000.iq", loaded!.RecordingFile);
            Assert.Equal(IqRecordingPolicy.FormatLabel, loaded.Format);
            Assert.Equal("U8", loaded.SampleFormat);
            Assert.Equal(2_048_000, loaded.SampleRateHz);
            Assert.Equal(27_520_000, loaded.CenterFrequencyHz);
            Assert.Equal(27.52, loaded.CenterFrequencyMHz);
            Assert.Equal(27_530_000, loaded.VfoFrequencyHz);
            Assert.Equal(27.53, loaded.VfoFrequencyMHz);
            Assert.Equal("USB", loaded.Mode);
            Assert.Equal(2440, loaded.BandwidthHz);
            Assert.Equal(metadata.StartTime, loaded.StartTime);
            Assert.Equal(metadata.EndTime, loaded.EndTime);
            Assert.Equal(5, loaded.DurationSeconds);
            Assert.Equal(10_240_000, loaded.SampleCount);
            Assert.Equal(20_480_000, loaded.ByteCount);
            Assert.Equal("Generic RTL2832U OEM", loaded.DeviceName);
            Assert.Equal("Rafael Micro R820T", loaded.TunerName);
            Assert.Equal("Stopped", loaded.EndReason);

            Assert.Null(IqRecordingMetadataStore.Deserialize("not json"));
            Assert.Null(IqRecordingMetadataStore.Deserialize(null));
            Assert.Null(IqRecordingMetadataStore.Read(Path.Combine(directory, "missing.iq")));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}

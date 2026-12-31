using System.Text;
using AetherSdr.Core.Engine;
using CUETools.Codecs;
using CUETools.Codecs.FLAKE;

namespace AetherSdr.Core.Tests;

public class RecordingFormatTests
{
    [Fact]
    public void FormatPolicy_NormalizesLabelsAndExtensions()
    {
        Assert.Equal(RecordingFormat.Wav, RecordingFormatPolicy.Normalize((RecordingFormat)99));
        Assert.Equal(".wav", RecordingFormatPolicy.Extension(RecordingFormat.Wav));
        Assert.Equal(".flac", RecordingFormatPolicy.Extension(RecordingFormat.Flac));
        Assert.Equal(".ogg", RecordingFormatPolicy.Extension(RecordingFormat.Ogg));
        Assert.Equal("WAV", RecordingFormatPolicy.Label(RecordingFormat.Wav));
        Assert.Equal("FLAC", RecordingFormatPolicy.Label(RecordingFormat.Flac));
        Assert.Equal("OGG Vorbis", RecordingFormatPolicy.Label(RecordingFormat.Ogg));
        Assert.Equal("WAV · uncompressed 48 kHz 16-bit stereo", RecordingFormatPolicy.FormatSummary(RecordingFormat.Wav));
        Assert.Equal("FLAC · lossless compression, 48 kHz 16-bit stereo", RecordingFormatPolicy.FormatSummary(RecordingFormat.Flac));
        Assert.Equal("OGG Vorbis · lossy compression, 48 kHz stereo", RecordingFormatPolicy.FormatSummary(RecordingFormat.Ogg));
        Assert.Equal("Metadata: .flac.json sidecar · frequency, mode, start and end time",
            RecordingFormatPolicy.SidecarSummary(RecordingFormat.Flac));
    }

    [Fact]
    public void SplitPolicy_UsesEncodedBytesForSizeAndPcmBytesForDuration()
    {
        Assert.False(RecordingSplitPolicy.ShouldSplit(RecordingSplitMode.None, 1, 1, 999_999, 999_999));
        Assert.False(RecordingSplitPolicy.ShouldSplit(RecordingSplitMode.Duration, 1, 100, 191_999, 999_999));
        Assert.True(RecordingSplitPolicy.ShouldSplit(RecordingSplitMode.Duration, 1, 100, 192_000, 1));
        Assert.False(RecordingSplitPolicy.ShouldSplit(RecordingSplitMode.Size, 300, 1, 100_000_000, 1_048_575));
        Assert.True(RecordingSplitPolicy.ShouldSplit(RecordingSplitMode.Size, 300, 1, 100_000_000, 1_048_576));
    }

    [Theory]
    [InlineData(RecordingFormat.Wav, ".wav", "RIFF")]
    [InlineData(RecordingFormat.Flac, ".flac", "fLaC")]
    [InlineData(RecordingFormat.Ogg, ".ogg", "OggS")]
    public void Encoders_WritePlayableHeaderAndFinalize(RecordingFormat format, string extension, string magic)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aethersdr-encoder-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "aether_test" + extension);
            var frames = 48_000;
            var samples = new short[frames * 2];
            for (var i = 0; i < frames; i++)
            {
                samples[i * 2] = (short)Math.Round(0.25 * 32767.0 * Math.Sin(2 * Math.PI * 440 * i / 48_000.0));
                samples[i * 2 + 1] = (short)Math.Round(0.125 * 32767.0 * Math.Sin(2 * Math.PI * 220 * i / 48_000.0));
            }

            long encodedBytes;
            using (var encoder = RecordingEncoderFactory.Create(format, path, 48_000))
            {
                var position = 0;
                while (position < frames)
                {
                    var count = Math.Min(4_096, frames - position);
                    encoder.Write(samples, count * 2);
                    position += count;
                }

                encoder.Complete();
                encodedBytes = encoder.EncodedBytes;
            }

            Assert.True(File.Exists(path));
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 512);
            Assert.Equal(magic, Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal(bytes.Length, encodedBytes);
            if (format == RecordingFormat.Wav)
            {
                Assert.Equal(46 + frames * 4, bytes.Length);
            }
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FlacEncoder_RoundTripsSamplesThroughFlakeReader()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aethersdr-flac-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "roundtrip.flac");
            const int frames = 24_000;
            var samples = new short[frames * 2];
            for (var i = 0; i < frames; i++)
            {
                samples[i * 2] = (short)((i * 37) % 20_000 - 10_000);
                samples[i * 2 + 1] = (short)((i * 53) % 18_000 - 9_000);
            }

            using (var encoder = RecordingEncoderFactory.Create(RecordingFormat.Flac, path, 48_000))
            {
                encoder.Write(samples, samples.Length);
                encoder.Complete();
            }

            var pcm = new AudioPCMConfig(16, 2, 48_000);
            using var stream = File.OpenRead(path);
            using var reader = new FlakeReader(path, stream);
            var buffer = new AudioBuffer(pcm, 4_096);
            var decoded = new List<short>();
            int read;
            while ((read = reader.Read(buffer, -1)) > 0)
            {
                var decodedSamples = buffer.Samples;
                for (var i = 0; i < read; i++)
                {
                    decoded.Add((short)decodedSamples[i, 0]);
                    decoded.Add((short)decodedSamples[i, 1]);
                }
            }

            Assert.Equal(samples.Length, decoded.Count);
            for (var i = 0; i < samples.Length; i += 97)
            {
                Assert.Equal(samples[i], decoded[i]);
            }
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}

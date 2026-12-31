using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class AudioOutputPolicyTests
{
    [Fact]
    public void Defaults_AreSharedModeWithStandardRanges()
    {
        Assert.Equal(100, AudioOutputPolicy.SharedLatencyMs);
        Assert.Equal(250, AudioOutputPolicy.SharedBufferMs);
        Assert.Equal(40, AudioOutputPolicy.ExclusiveLatencyMs);
        Assert.Equal(120, AudioOutputPolicy.ExclusiveBufferMs);
        Assert.Equal(48_000, AudioOutputPolicy.DefaultSampleRateHz);
        Assert.Equal(new[] { 44_100, 48_000, 96_000 }, AudioOutputPolicy.SupportedSampleRates);
    }

    [Theory]
    [InlineData(44_100, true)]
    [InlineData(48_000, true)]
    [InlineData(96_000, true)]
    [InlineData(22_050, false)]
    [InlineData(0, false)]
    public void IsValidSampleRate_ChecksSupportedRates(int sampleRate, bool expected)
    {
        Assert.Equal(expected, AudioOutputPolicy.IsValidSampleRate(sampleRate));
    }

    [Theory]
    [InlineData(44_100, 44_100)]
    [InlineData(96_000, 96_000)]
    [InlineData(32_000, 48_000)]
    public void NormalizeSampleRate_FallsBackToDefault(int sampleRate, int expected)
    {
        Assert.Equal(expected, AudioOutputPolicy.NormalizeSampleRate(sampleRate));
    }

    [Theory]
    [InlineData(-10, 10)]
    [InlineData(0, 10)]
    [InlineData(100, 100)]
    [InlineData(999, 500)]
    public void NormalizeLatencyMs_ClampsToRange(int latencyMs, int expected)
    {
        Assert.Equal(expected, AudioOutputPolicy.NormalizeLatencyMs(latencyMs));
    }

    [Theory]
    [InlineData(-5, 50)]
    [InlineData(0, 50)]
    [InlineData(250, 250)]
    [InlineData(5000, 2000)]
    public void NormalizeJitterBufferMs_ClampsToRange(int jitterMs, int expected)
    {
        Assert.Equal(expected, AudioOutputPolicy.NormalizeJitterBufferMs(jitterMs));
    }

    [Theory]
    [InlineData("10", true, 10)]
    [InlineData("500", true, 500)]
    [InlineData(" 40 ", true, 40)]
    [InlineData("9", false, 0)]
    [InlineData("501", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData("", false, 0)]
    [InlineData(null, false, 0)]
    public void TryParseLatencyMs_ValidatesWholeMilliseconds(string? text, bool expectedValid, int expectedValue)
    {
        var valid = AudioOutputPolicy.TryParseLatencyMs(text, out var value, out var error);
        Assert.Equal(expectedValid, valid);
        Assert.Equal(expectedValue, value);
        Assert.Equal(expectedValid, string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("50", true, 50)]
    [InlineData("2000", true, 2000)]
    [InlineData(" 120 ", true, 120)]
    [InlineData("49", false, 0)]
    [InlineData("2001", false, 0)]
    [InlineData("12.5", false, 0)]
    [InlineData("", false, 0)]
    public void TryParseJitterBufferMs_ValidatesWholeMilliseconds(string? text, bool expectedValid, int expectedValue)
    {
        var valid = AudioOutputPolicy.TryParseJitterBufferMs(text, out var value, out var error);
        Assert.Equal(expectedValid, valid);
        Assert.Equal(expectedValue, value);
        Assert.Equal(expectedValid, string.IsNullOrEmpty(error));
    }

    [Fact]
    public void FormatSummary_DescribesModeRateLatencyAndJitter()
    {
        Assert.Equal("Shared mode · 48 kHz · 100 ms WASAPI latency · 250 ms jitter buffer",
            AudioOutputPolicy.FormatSummary(false, 100, 250, 48_000));
        Assert.Equal("Exclusive mode · 44.1 kHz · 40 ms WASAPI latency · 120 ms jitter buffer",
            AudioOutputPolicy.FormatSummary(true, 40, 120, 44_100));
        Assert.Equal("Exclusive mode · 96 kHz · 20 ms WASAPI latency · 500 ms jitter buffer",
            AudioOutputPolicy.FormatSummary(true, 20, 500, 96_000));
    }

    [Fact]
    public void FormatSampleRateHint_DescribesResampling()
    {
        Assert.Equal("Output 48 kHz · DSP rate (no resampling)", AudioOutputPolicy.FormatSampleRateHint(48_000));
        Assert.Equal("Output 44.1 kHz · resampled from 48 kHz DSP", AudioOutputPolicy.FormatSampleRateHint(44_100));
        Assert.Equal("Output 96 kHz · resampled from 48 kHz DSP", AudioOutputPolicy.FormatSampleRateHint(96_000));
    }

    [Fact]
    public void FormatExclusiveStatus_ReflectsRequestedAndActualState()
    {
        Assert.Equal("Shared mode.", AudioOutputPolicy.FormatExclusiveStatus(false, false, false, false, false, null, null));
        Assert.Equal("Exclusive mode requested · start the receiver to apply.", AudioOutputPolicy.FormatExclusiveStatus(true, false, false, false, false, null, null));
        Assert.Equal("Exclusive mode active · lower latency output.", AudioOutputPolicy.FormatExclusiveStatus(true, true, true, false, true, null, null));
        Assert.Equal("Exclusive mode unavailable · using shared output (format rejected).",
            AudioOutputPolicy.FormatExclusiveStatus(true, true, false, true, true, null, "format rejected"));
        Assert.Equal("Exclusive mode unavailable · using shared output (format rejected).",
            AudioOutputPolicy.FormatExclusiveStatus(true, true, false, true, true, null, " format rejected. "));
        Assert.Equal("Exclusive mode unavailable · using shared output.",
            AudioOutputPolicy.FormatExclusiveStatus(true, true, false, true, true, null, null));
        Assert.Equal("Audio output unavailable: device missing",
            AudioOutputPolicy.FormatExclusiveStatus(true, true, false, false, false, "device missing", null));
        Assert.Equal("Shared mode.", AudioOutputPolicy.FormatExclusiveStatus(false, true, false, false, true, null, null));
    }

    [Fact]
    public void IsError_FlagsUnavailableAndFallbackOnlyWhileRunning()
    {
        Assert.False(AudioOutputPolicy.IsError(false, false, false, false));
        Assert.False(AudioOutputPolicy.IsError(true, false, true, false));
        Assert.False(AudioOutputPolicy.IsError(false, true, false, true));
        Assert.True(AudioOutputPolicy.IsError(true, true, false, false));
        Assert.True(AudioOutputPolicy.IsError(true, true, true, true));
        Assert.False(AudioOutputPolicy.IsError(true, true, false, true));
    }
}

public class AudioChannelRoutingPolicyTests
{
    [Fact]
    public void Apply_StereoIdentityLeavesSamplesUnchanged()
    {
        var pcm = new short[] { 100, 200, -300, 400 };
        AudioChannelRoutingPolicy.Apply(pcm, 2, AudioChannelMode.Stereo, AudioChannelMapping.Stereo);
        Assert.Equal(new short[] { 100, 200, -300, 400 }, pcm);
    }

    [Fact]
    public void Apply_ChannelModesSelectOrMixSource()
    {
        var left = new short[] { 100, 200, -300, 400 };
        AudioChannelRoutingPolicy.Apply(left, 2, AudioChannelMode.Left, AudioChannelMapping.Stereo);
        Assert.Equal(new short[] { 100, 100, -300, -300 }, left);

        var right = new short[] { 100, 200, -300, 400 };
        AudioChannelRoutingPolicy.Apply(right, 2, AudioChannelMode.Right, AudioChannelMapping.Stereo);
        Assert.Equal(new short[] { 200, 200, 400, 400 }, right);

        var mono = new short[] { 100, 300, -400, -200 };
        AudioChannelRoutingPolicy.Apply(mono, 2, AudioChannelMode.MonoMix, AudioChannelMapping.Stereo);
        Assert.Equal(new short[] { 200, 200, -300, -300 }, mono);
    }

    [Fact]
    public void Apply_OutputMappingsRouteChannels()
    {
        var swap = new short[] { 100, 200, 300, 400 };
        AudioChannelRoutingPolicy.Apply(swap, 2, AudioChannelMode.Stereo, AudioChannelMapping.Swap);
        Assert.Equal(new short[] { 200, 100, 400, 300 }, swap);

        var leftOnly = new short[] { 100, 200, 300, 400 };
        AudioChannelRoutingPolicy.Apply(leftOnly, 2, AudioChannelMode.Stereo, AudioChannelMapping.LeftOnly);
        Assert.Equal(new short[] { 100, 0, 300, 0 }, leftOnly);

        var rightOnly = new short[] { 100, 200, 300, 400 };
        AudioChannelRoutingPolicy.Apply(rightOnly, 2, AudioChannelMode.Stereo, AudioChannelMapping.RightOnly);
        Assert.Equal(new short[] { 0, 200, 0, 400 }, rightOnly);
    }

    [Fact]
    public void Apply_CombinesChannelModeAndMapping()
    {
        var pcm = new short[] { 100, 300, 500, 700 };
        AudioChannelRoutingPolicy.Apply(pcm, 2, AudioChannelMode.MonoMix, AudioChannelMapping.Swap);
        Assert.Equal(new short[] { 200, 200, 600, 600 }, pcm);

        var leftSwapped = new short[] { 100, 300, 500, 700 };
        AudioChannelRoutingPolicy.Apply(leftSwapped, 2, AudioChannelMode.Left, AudioChannelMapping.Swap);
        Assert.Equal(new short[] { 100, 100, 500, 500 }, leftSwapped);
    }

    [Fact]
    public void NormalizeAndFormat_HandleUndefinedAndLabels()
    {
        Assert.Equal(AudioChannelMode.Stereo, AudioChannelRoutingPolicy.NormalizeMode((AudioChannelMode)99));
        Assert.Equal(AudioChannelMapping.Stereo, AudioChannelRoutingPolicy.NormalizeMapping((AudioChannelMapping)99));
        Assert.Equal("Channel Stereo · output Stereo (L→L, R→R)",
            AudioChannelRoutingPolicy.FormatSummary(AudioChannelMode.Stereo, AudioChannelMapping.Stereo));
        Assert.Equal("Channel Mono mix · output Swap L/R",
            AudioChannelRoutingPolicy.FormatSummary(AudioChannelMode.MonoMix, AudioChannelMapping.Swap));
        Assert.Equal("Channel Left · output Left channel only",
            AudioChannelRoutingPolicy.FormatSummary(AudioChannelMode.Left, AudioChannelMapping.LeftOnly));
        Assert.Equal("Channel Right · output Right channel only",
            AudioChannelRoutingPolicy.FormatSummary(AudioChannelMode.Right, AudioChannelMapping.RightOnly));
    }
}

public class AudioOutputResamplerTests
{
    private static short[] MakeSine(int frames, double frequencyHz, int sampleRate)
    {
        var pcm = new short[frames * 2];
        for (var i = 0; i < frames; i++)
        {
            var sample = (short)Math.Round(Math.Sin(2 * Math.PI * frequencyHz * i / sampleRate) * 16000);
            pcm[i * 2] = sample;
            pcm[i * 2 + 1] = sample;
        }

        return pcm;
    }

    [Theory]
    [InlineData(44_100, 44_100)]
    [InlineData(96_000, 96_000)]
    public void Process_ResamplesOneSecondToExpectedFrameCount(int outputRate, int expectedFrames)
    {
        var resampler = new AudioOutputResampler(48_000, outputRate);
        const int chunkFrames = 480;
        const int chunks = 100;
        var totalFrames = 0;
        long sumSquares = 0;
        var sampleCount = 0;
        for (var chunk = 0; chunk < chunks; chunk++)
        {
            var input = MakeSine(chunkFrames, 1000, 48_000);
            var produced = resampler.Process(input, chunkFrames, out var bytes, out var byteCount);
            Assert.Equal(produced * 4, byteCount);
            totalFrames += produced;
            for (var i = 0; i < byteCount; i += 2)
            {
                var sample = (short)(bytes[i] | (bytes[i + 1] << 8));
                sumSquares += (long)sample * sample;
                sampleCount++;
            }
        }

        Assert.InRange(totalFrames, (int)(expectedFrames * 0.98), (int)(expectedFrames * 1.02));
        Assert.True(sampleCount > 0);
        var rms = Math.Sqrt(sumSquares / (double)sampleCount);
        Assert.InRange(rms, 5000, 15000);
    }

    [Fact]
    public void Process_EmptyInputReturnsNoBytes()
    {
        var resampler = new AudioOutputResampler(48_000, 96_000);
        var produced = resampler.Process(Array.Empty<short>(), 0, out var bytes, out var byteCount);
        Assert.Equal(0, produced);
        Assert.Equal(0, byteCount);
        Assert.Empty(bytes);
    }
}

using AetherSdr.Core.Receivers;

namespace AetherSdr.Core.Tests;

public class DeviceOpenPolicyTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(10, 10)]
    [InlineData(11, 10)]
    public void NormalizeRetries_ClampsToRange(int input, int expected)
    {
        Assert.Equal(expected, DeviceOpenPolicy.NormalizeRetries(input));
    }

    [Theory]
    [InlineData(0, 500)]
    [InlineData(500, 500)]
    [InlineData(2000, 2000)]
    [InlineData(10000, 10000)]
    [InlineData(20000, 10000)]
    public void NormalizeTimeoutMs_ClampsToRange(int input, int expected)
    {
        Assert.Equal(expected, DeviceOpenPolicy.NormalizeTimeoutMs(input));
    }

    [Theory]
    [InlineData(1, 3, 0, 2000, true)]
    [InlineData(3, 3, 0, 2000, true)]
    [InlineData(4, 3, 0, 2000, false)]
    [InlineData(1, 0, 0, 2000, false)]
    [InlineData(1, 3, 2000, 2000, false)]
    [InlineData(1, 3, 1999, 2000, true)]
    public void ShouldRetry_RespectsRetryCountAndTimeout(int attempts, int retries, long elapsedMs, int timeoutMs, bool expected)
    {
        Assert.Equal(expected, DeviceOpenPolicy.ShouldRetry(attempts, retries, elapsedMs, timeoutMs));
    }

    [Theory]
    [InlineData(0, 2000, 250)]
    [InlineData(1900, 2000, 100)]
    [InlineData(2000, 2000, 0)]
    [InlineData(2500, 2000, 0)]
    public void GetRetryDelayMs_StaysWithinTimeout(long elapsedMs, int timeoutMs, int expected)
    {
        Assert.Equal(expected, DeviceOpenPolicy.GetRetryDelayMs(elapsedMs, timeoutMs));
    }
}

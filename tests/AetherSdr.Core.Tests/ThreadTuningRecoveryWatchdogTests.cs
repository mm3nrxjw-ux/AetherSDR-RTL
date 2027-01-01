using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class ThreadTuningRecoveryWatchdogTests
{
    [Fact]
    public void ThreadTuningPolicy_NormalizesLabelsAndMasks()
    {
        Assert.Equal(DspThreadPriority.Normal, ThreadTuningPolicy.DefaultPriority);
        Assert.Equal(-1, ThreadTuningPolicy.DefaultAffinityCore);
        Assert.Equal(DspThreadPriority.Normal, ThreadTuningPolicy.NormalizePriority((DspThreadPriority)99));
        Assert.Equal(DspThreadPriority.Highest, ThreadTuningPolicy.NormalizePriority(DspThreadPriority.Highest));
        Assert.Equal(-1, ThreadTuningPolicy.NormalizeAffinityCore(-1, 8));
        Assert.Equal(0, ThreadTuningPolicy.NormalizeAffinityCore(0, 8));
        Assert.Equal(7, ThreadTuningPolicy.NormalizeAffinityCore(7, 8));
        Assert.Equal(-1, ThreadTuningPolicy.NormalizeAffinityCore(8, 8));
        Assert.Equal("Lowest", ThreadTuningPolicy.PriorityLabel(DspThreadPriority.Lowest));
        Assert.Equal("Below normal", ThreadTuningPolicy.PriorityLabel(DspThreadPriority.BelowNormal));
        Assert.Equal("Above normal", ThreadTuningPolicy.PriorityLabel(DspThreadPriority.AboveNormal));
        Assert.Equal("Auto (any core)", ThreadTuningPolicy.AffinityLabel(-1, 8));
        Assert.Equal("Core 3", ThreadTuningPolicy.AffinityLabel(3, 8));
        Assert.Equal("Above normal · Core 2", ThreadTuningPolicy.FormatSummary(DspThreadPriority.AboveNormal, 2, 8));
        Assert.Equal(0UL, ThreadTuningPolicy.AffinityMask(-1));
        Assert.Equal(1UL, ThreadTuningPolicy.AffinityMask(0));
        Assert.Equal(8UL, ThreadTuningPolicy.AffinityMask(3));
        Assert.Equal(0UL, ThreadTuningPolicy.AffinityMask(64));
        Assert.Equal(ThreadPriority.Highest, ThreadTuningPolicy.ToThreadPriority(DspThreadPriority.Highest));
    }

    [Fact]
    public void DspThreadTuner_AppliesPriorityWithoutAffinityRestriction()
    {
        var original = Thread.CurrentThread.Priority;
        try
        {
            var result = DspThreadTuner.ApplyToCurrentThread(DspThreadPriority.Normal, -1);
            Assert.True(result.PriorityApplied);
            Assert.True(result.AffinityApplied);
            Assert.Equal(-1, result.AppliedAffinityCore);
            Assert.Equal(DspThreadPriority.Normal, result.AppliedPriority);
            Assert.Equal("Normal · Auto (any core)", result.Message);
        }
        finally
        {
            Thread.CurrentThread.Priority = original;
        }
    }

    [Fact]
    public void StreamWatchdogPolicy_DetectsStallsAndRespectsCooldown()
    {
        Assert.True(StreamWatchdogPolicy.DefaultEnabled);
        Assert.Equal(5, StreamWatchdogPolicy.DefaultStallSeconds);
        Assert.Equal(2, StreamWatchdogPolicy.NormalizeStallSeconds(0));
        Assert.Equal(60, StreamWatchdogPolicy.NormalizeStallSeconds(500));
        Assert.Equal(0.0, StreamWatchdogPolicy.GetAgeSeconds(0, 10_000), 6);
        Assert.Equal(2.5, StreamWatchdogPolicy.GetAgeSeconds(1_000, 3_500), 6);
        Assert.False(StreamWatchdogPolicy.IsStalled(10_000, 10_000, 14_000, 5));
        Assert.True(StreamWatchdogPolicy.IsStalled(10_000, 15_000, 15_100, 5));
        Assert.True(StreamWatchdogPolicy.IsStalled(15_000, 10_000, 15_100, 5));
        Assert.False(StreamWatchdogPolicy.IsStalled(0, 10_000, 20_000, 5));
        Assert.False(StreamWatchdogPolicy.IsStalled(10_000, 10_000, 20_000, 0));
        Assert.True(StreamWatchdogPolicy.IsRestartCooldownActive(10_000, 14_000, 5));
        Assert.False(StreamWatchdogPolicy.IsRestartCooldownActive(10_000, 15_100, 5));
        Assert.False(StreamWatchdogPolicy.IsRestartCooldownActive(0, 15_100, 5));
        Assert.True(StreamWatchdogPolicy.ShouldRestart(true, true, false, 0, 16_000, 10_000, 10_000, 5));
        Assert.False(StreamWatchdogPolicy.ShouldRestart(false, true, false, 0, 16_000, 10_000, 10_000, 5));
        Assert.False(StreamWatchdogPolicy.ShouldRestart(true, false, false, 0, 16_000, 10_000, 10_000, 5));
        Assert.False(StreamWatchdogPolicy.ShouldRestart(true, true, true, 0, 16_000, 10_000, 10_000, 5));
        Assert.False(StreamWatchdogPolicy.ShouldRestart(true, true, false, 14_000, 16_000, 10_000, 10_000, 5));
        Assert.Equal("Watchdog: on · restart after 5 s stall · 0 restarts", StreamWatchdogPolicy.FormatSummary(true, 5, 0));
        Assert.Equal("Watchdog: on · restart after 5 s stall · 1 restart", StreamWatchdogPolicy.FormatSummary(true, 5, 1));
        Assert.Equal("Watchdog: off · 2 restarts", StreamWatchdogPolicy.FormatSummary(false, 5, 2));
    }

    [Fact]
    public void CrashRecoveryStore_RoundTripsAndClearsCheckpoint()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aethersdr-recovery-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "recovery.json");
        try
        {
            var savedAt = new DateTimeOffset(2026, 12, 31, 22, 30, 0, TimeSpan.Zero);
            var settings = new AppSettings
            {
                VfoFrequencyHz = 145_500_000,
                Mode = AetherSdr.Core.Dsp.DemodMode.USB,
                Volume = 0.42,
                DspThreadPriority = DspThreadPriority.AboveNormal,
                DspThreadAffinityCore = 2,
                WatchdogEnabled = false,
                WatchdogStallSeconds = 12,
            };
            CrashRecoveryStore.Save(settings, path, savedAt);
            Assert.True(CrashRecoveryStore.Exists(path));
            var json = File.ReadAllText(path);
            Assert.True(CrashRecoveryStore.TryParse(json, out var parsed));
            Assert.Equal(savedAt, parsed.SavedAt);
            Assert.Equal(145_500_000, parsed.Settings.VfoFrequencyHz);
            Assert.Equal(AetherSdr.Core.Dsp.DemodMode.USB, parsed.Settings.Mode);
            Assert.Equal(0.42, parsed.Settings.Volume, 6);
            Assert.Equal(DspThreadPriority.AboveNormal, parsed.Settings.DspThreadPriority);
            Assert.Equal(2, parsed.Settings.DspThreadAffinityCore);
            Assert.False(parsed.Settings.WatchdogEnabled);
            Assert.Equal(12, parsed.Settings.WatchdogStallSeconds);

            var loaded = CrashRecoveryStore.TryLoad(path, savedAt.AddHours(1));
            Assert.NotNull(loaded);
            Assert.Equal(145_500_000, loaded!.Settings.VfoFrequencyHz);
            Assert.Null(CrashRecoveryStore.TryLoad(path, savedAt.AddDays(8)));
            Assert.False(CrashRecoveryStore.TryParse("not json", out _));
            Assert.False(CrashRecoveryStore.TryParse("{}", out _));
            CrashRecoveryStore.Clear(path);
            Assert.False(CrashRecoveryStore.Exists(path));
            Assert.Null(CrashRecoveryStore.TryLoad(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void IniSettings_RoundTripsThreadTuningAndWatchdog()
    {
        var settings = new AppSettings
        {
            DspThreadPriority = DspThreadPriority.AboveNormal,
            DspThreadAffinityCore = 2,
            WatchdogEnabled = false,
            WatchdogStallSeconds = 12,
        };
        var ini = IniSettings.Write(settings);
        Assert.Contains("DspThreadPriority=AboveNormal", ini);
        Assert.Contains("DspThreadAffinityCore=2", ini);
        Assert.Contains("WatchdogEnabled=false", ini);
        Assert.Contains("WatchdogStallSeconds=12", ini);
        var loaded = IniSettings.Parse(ini);
        Assert.Equal(DspThreadPriority.AboveNormal, loaded.DspThreadPriority);
        Assert.Equal(2, loaded.DspThreadAffinityCore);
        Assert.False(loaded.WatchdogEnabled);
        Assert.Equal(12, loaded.WatchdogStallSeconds);
    }
}

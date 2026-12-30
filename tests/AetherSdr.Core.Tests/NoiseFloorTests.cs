using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class NoiseFloorTests
{
    [Fact]
    public void NoiseFloorDisplayPolicy_DerivesReferenceFloor()
    {
        Assert.Equal(-100.0, NoiseFloorDisplayPolicy.ReferenceFloorDb(-85.0));
        Assert.Equal(-75.0, NoiseFloorDisplayPolicy.ReferenceFloorDb(-60.0));
        Assert.Equal(-70.0, NoiseFloorDisplayPolicy.ReferenceFloorDb(-50.0, 20.0));
        Assert.Equal(-100.0, NoiseFloorDisplayPolicy.ReferenceFloorDb(-130.0));
        Assert.Equal(-10.0, NoiseFloorDisplayPolicy.ReferenceFloorDb(10.0));
        Assert.Equal(-100.0, NoiseFloorDisplayPolicy.ReferenceFloorDb(double.NaN));
    }

    [Fact]
    public void NoiseFloorTracker_TracksSpectrumAndSmoothsReference()
    {
        var tracker = new NoiseFloorTracker(smoothing: 0.5);
        Assert.False(tracker.HasEstimate);

        var spectrum = new float[4096];
        Array.Fill(spectrum, -85f);
        Assert.True(tracker.Update(spectrum));
        Assert.True(tracker.HasEstimate);
        Assert.InRange(tracker.NoiseFloorDb, -86.0, -84.0);
        Assert.Equal(-100.0, tracker.ReferenceFloorDb);

        Array.Fill(spectrum, -60f);
        var changed = tracker.Update(spectrum);
        Assert.True(changed);
        Assert.InRange(tracker.NoiseFloorDb, -73.0, -71.0);
        Assert.Equal(-87.0, tracker.ReferenceFloorDb);

        Assert.True(tracker.Update(spectrum));
        Assert.InRange(tracker.NoiseFloorDb, -67.0, -65.0);
        Assert.Equal(-81.0, tracker.ReferenceFloorDb);

        Array.Fill(spectrum, -130f);
        Assert.True(tracker.Update(spectrum));
        Assert.Equal(-100.0, tracker.ReferenceFloorDb);
    }

    [Fact]
    public void NoiseFloorTracker_IgnoresEmptySpectrumAndResets()
    {
        var tracker = new NoiseFloorTracker();
        Assert.False(tracker.Update(ReadOnlySpan<float>.Empty));
        Assert.False(tracker.HasEstimate);

        var spectrum = new float[256];
        Array.Fill(spectrum, -70f);
        Assert.True(tracker.Update(spectrum));
        Assert.True(tracker.HasEstimate);
        tracker.Reset();
        Assert.False(tracker.HasEstimate);
        Assert.Equal(-100.0, tracker.ReferenceFloorDb);
    }

    [Fact]
    public void Settings_RoundTripAutoNoiseFloorEnabled()
    {
        var settings = new AppSettings { AutoNoiseFloorEnabled = true };
        var ini = IniSettings.Write(settings);
        Assert.Contains("AutoNoiseFloorEnabled=true", ini);
        Assert.True(IniSettings.Parse(ini).AutoNoiseFloorEnabled);
        Assert.True(SettingsStore.FromJson(SettingsStore.ToJson(settings)).AutoNoiseFloorEnabled);
        Assert.False(new AppSettings().AutoNoiseFloorEnabled);
    }
}

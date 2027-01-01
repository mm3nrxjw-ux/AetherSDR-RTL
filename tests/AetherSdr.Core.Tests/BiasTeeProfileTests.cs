using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class BiasTeeProfileTests
{
    [Fact]
    public void BiasTeeProfileStore_RoundTripsNormalizesAndSeparatesProfiles()
    {
        var profiles = new Dictionary<string, bool>
        {
            [" RTL-R820T|serial:ABC "] = true,
            ["rtl-r820t2|serial:ABC"] = false,
            ["  "] = true,
        };
        var text = BiasTeeProfileStore.Serialize(profiles);
        Assert.Equal("{\"rtl-r820t2|serial:abc\":false,\"rtl-r820t|serial:abc\":true}", text);
        var parsed = BiasTeeProfileStore.Parse(text);
        Assert.Equal(2, parsed.Count);
        Assert.True(BiasTeeProfileStore.TryGet(parsed, "rtl-r820t|serial:abc", out var r820t));
        Assert.True(r820t);
        Assert.True(BiasTeeProfileStore.TryGet(parsed, "RTL-R820T|SERIAL:ABC", out var r820tUpper));
        Assert.True(r820tUpper);
        Assert.True(BiasTeeProfileStore.TryGet(parsed, "rtl-r820t2|serial:abc", out var r820t2));
        Assert.False(r820t2);
        Assert.False(BiasTeeProfileStore.TryGet(parsed, "rtl-r820t2|serial:OTHER", out _));
        Assert.False(BiasTeeProfileStore.TryGet(parsed, "", out _));
        Assert.False(BiasTeeProfileStore.TryGet(null, "rtl-r820t", out _));
        Assert.Empty(BiasTeeProfileStore.Parse(null));
        Assert.Empty(BiasTeeProfileStore.Parse("   "));
        Assert.Empty(BiasTeeProfileStore.Parse("not json"));
        Assert.Empty(BiasTeeProfileStore.Parse("[true]"));
        Assert.Equal(string.Empty, BiasTeeProfileStore.Serialize(new Dictionary<string, bool>()));

        BiasTeeProfileStore.Set(parsed, " RTL-R820T|serial:ABC ", false);
        Assert.True(BiasTeeProfileStore.TryGet(parsed, "rtl-r820t|serial:abc", out var updated));
        Assert.False(updated);
        BiasTeeProfileStore.Set(parsed, "   ", true);
        Assert.Equal(2, parsed.Count);
    }

    [Fact]
    public void IniSettings_RoundTripsBiasTeeProfiles()
    {
        var settings = new AppSettings
        {
            BiasTee = true,
            BiasTeeProfiles = "{\"rtl-r820t|serial:abc\":true,\"rtl-r820t2|serial:abc\":false}",
        };
        var ini = IniSettings.Write(settings);
        Assert.Contains("BiasTee=true", ini);
        Assert.Contains("BiasTeeProfiles={\"rtl-r820t|serial:abc\":true,\"rtl-r820t2|serial:abc\":false}", ini);
        var loaded = IniSettings.Parse(ini);
        Assert.True(loaded.BiasTee);
        Assert.Equal(settings.BiasTeeProfiles, loaded.BiasTeeProfiles);
        Assert.Equal(string.Empty, new AppSettings().BiasTeeProfiles);
    }
}

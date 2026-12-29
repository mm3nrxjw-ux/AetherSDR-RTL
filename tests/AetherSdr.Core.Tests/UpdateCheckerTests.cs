using AetherSdr.Core.Updates;

namespace AetherSdr.Core.Tests;

public class UpdateCheckerTests
{
    [Theory]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.0.0", "1.0.1", true)]
    [InlineData("1.0.0", "1.1.0", true)]
    [InlineData("1.0.0", "v2.0.0", true)]
    [InlineData("1.0.0", "0.9.9", false)]
    [InlineData("1.0.0", "1.1.0-beta", true)]
    [InlineData("1.0.0", "not-a-version", false)]
    [InlineData("1.0.0", "", false)]
    public void IsNewerVersion_ComparesSemanticVersions(string current, string latest, bool expected)
    {
        Assert.Equal(expected, UpdateChecker.IsNewerVersion(current, latest));
    }
}

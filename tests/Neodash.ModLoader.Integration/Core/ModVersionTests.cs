using Neodash_Mod_Loader;
using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed class ModVersionTests
{
    [Fact]
    public void NumericPrereleaseIdentifiersKeepTheirOrderBeyondUInt64()
    {
        const string smaller = "1.0-rc.99999999999999999999";
        const string larger = "1.0-rc.100000000000000000000";

        Assert.True(ModVersion.Compare(larger, smaller) > 0);
        Assert.True(ModVersion.Compare(smaller, larger) < 0);
        Assert.True(ModVersion.Compare(larger, "1.0-rc.-preview") < 0);
    }

    [Fact]
    public void LargeBuildNumbersRemainComparableWithZeroPaddedVersions()
    {
        Assert.True(ModVersion.Compare("1.18446744073709551616", "1.18446744073709551615") > 0);
        Assert.Equal(0, ModVersion.Compare(" v01.0002.0+build-1 ", "1.2"));
    }

    [Fact]
    public void MalformedVersionsNeverTriggerAnUpdateOrDowngrade()
    {
        foreach (string version in new[] { "vv2.0", "2. 0", "2 .0", "2.0+", "2.0+build..3", "2.0+build+3", "2.0+bad value" })
        {
            Assert.Null(ModVersion.Compare(version, "1.0"));
            Assert.Null(ModVersion.Compare("1.0", version));
        }
    }
}

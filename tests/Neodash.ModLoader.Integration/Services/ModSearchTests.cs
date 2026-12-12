using Neodash_Mod_Loader.Services;
using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed class ModSearchTests
{
    [Theory]
    [InlineData("  glOW ", "Glow Trails,HUD")]
    [InlineData("scripts/MAIN", "Course Timer")]
    [InlineData("   ", "Glow Trails,Course Timer,HUD")]
    [InlineData(null, "Glow Trails,Course Timer,HUD")]
    [InlineData("unknown", "")]
    public void SearchesNamesAndDetailsInOriginalOrder(string? query, string expected)
    {
        (string Name, string Detail)[] items =
            [("Glow Trails", "Effects"), ("Course Timer", "Scripts/main.lua"), ("HUD", "Glow Studio")];

        var matches = items.Matching(query, item => item.Name, item => item.Detail);

        Assert.Equal(expected, string.Join(",", matches.Select(item => item.Name)));
    }
}

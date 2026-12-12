using System.Text.Json;
using Neodash_Mod_Loader.Models;
using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed class ModLibraryResponseTests
{
    [Fact]
    public void EmptyIdentityCannotReachInstallationSettings()
    {
        var item = Entry();
        item.Id = "  ";

        Assert.Throws<JsonException>(() => new ModLibraryResponse { Mods = [item] }.Validate());
    }

    [Fact]
    public void OnlineEntriesCannotClaimLocalImportIdentities()
    {
        var item = Entry();
        item.Id = "LOCAL:Clock";
        Assert.Throws<JsonException>(() => new ModLibraryResponse { Mods = [item] }.Validate());

        item.Id = null;
        item.Name = "local:Clock";
        Assert.Throws<JsonException>(() => new ModLibraryResponse { Mods = [item] }.Validate());
    }

    [Fact]
    public void LibraryRejectsFolderAliasesThatCannotBeInstalledOrSaved()
    {
        foreach (string name in new[] { "Clock.", "Clock ", " Clock", "aux.data", "LPT1", "mods.txt" })
        {
            var item = Entry();
            item.FolderNames = [name];
            Assert.Throws<JsonException>(() => new ModLibraryResponse { Mods = [item] }.Validate());
        }
    }

    [Fact]
    public void DisplayNameAndFolderNameCanDiffer()
    {
        var item = Entry();
        item.Name = "Clock: 24-hour mode";
        item.FolderNames = ["ClockMod"];
        new ModLibraryResponse { Mods = [item] }.Validate();

        Assert.Equal("Clock: 24-hour mode", item.Name);
        Assert.Equal("ClockMod", Assert.Single(item.FolderNames));
    }

    private static ModLibraryItem Entry() => new()
    {
        Name = "Clock", Version = "1.0", DownloadURL = "https://example.invalid/clock.zip"
    };
}

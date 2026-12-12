using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed partial class IntegrationTests
{
    private static Task CopyPortableApp(string scratch)
    {
        byte[] bytes = "portable payload"u8.ToArray();
        using var first = new MemoryStream(bytes);
        string installed = Migration.Install(first, scratch);
        Assert.Equal(Path.Combine(scratch, "Programs", "Neodash Mod Loader", "Neodash-Mod-Loader-win-x64.exe"), installed);
        Assert.Equal(bytes, File.ReadAllBytes(installed));

        using var repeat = new MemoryStream(bytes);
        using var locked = File.OpenRead(installed);
        Assert.Equal(installed, Migration.Install(repeat, scratch));
        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(installed)!));
        return Task.CompletedTask;
    }

    private static Task PreserveExistingApp(string scratch)
    {
        string settings = Path.Combine(scratch, "Neodash Mod Loader", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        File.WriteAllText(settings, "player preferences");
        using var first = new MemoryStream("newer release"u8.ToArray());
        string installed = Migration.Install(first, scratch);
        using var earlier = new MemoryStream("older release"u8.ToArray());

        Assert.Throws<IOException>(() => Migration.Install(earlier, scratch));
        Assert.Equal("newer release", File.ReadAllText(installed));
        Assert.Equal("player preferences", File.ReadAllText(settings));
        return Task.CompletedTask;
    }

    private static Task RejectMigrationJunction(string scratch)
    {
        string link = Path.Combine(scratch, "Programs");
        string outside = Directory.CreateDirectory(Path.Combine(scratch, "outside")).FullName;
        TestFixtures.CreateJunction(link, outside);
        try
        {
            using var payload = new MemoryStream("portable payload"u8.ToArray());
            Assert.Throws<IOException>(() => Migration.Install(payload, scratch));
            Assert.Empty(Directory.EnumerateFileSystemEntries(outside));
        }
        finally
        {
            Directory.Delete(link);
        }
        return Task.CompletedTask;
    }
}

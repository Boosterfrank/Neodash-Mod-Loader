using System.Text;
using Neodash_Mod_Loader;
using Neodash_Mod_Loader.Services;
using Neodash_Mod_Loader.Services.Core;
using static Neodash.ModLoader.Integration.TestFixtures;

namespace Neodash.ModLoader.Integration;

public sealed partial class IntegrationTests
{
    private static (ProfileService Service, ProfileSwitchPlan Plan) PrepareProfileSwitch(string scratch)
    {
        var paths = NewGame(scratch, "profile-switch");
        File.WriteAllText(Path.Combine(paths.Game, "Runway-Win64-Shipping.exe"), string.Empty);
        SettingsManager.Current.GameDirectory = paths.Game;
        SettingsManager.SaveSettings();

        CreateLiveMod(paths.Game, "Night", false);
        CreateLiveMod(paths.Game, "Day", true);
        File.WriteAllText(Path.Combine(paths.Game, "Mods", "mods.txt"), "; Keep me\r\nNight : 0\r\nDay : 1", Encoding.Unicode);
        var target = ProfileManager.CreateProfile("Evening", paths.Game);
        target.EnabledMods = ["Night", "Missing"];
        ProfileManager.CreateProfile("Morning", paths.Game);
        var service = new ProfileService(new GameService());
        return (service, service.PrepareSwitch(target));
    }

    private static Task ProfileSwitchRollback(string scratch)
    {
        var (service, plan) = PrepareProfileSwitch(scratch);
        string profiles = Path.Combine(AppStorage.DirectoryPath, "profiles.json");
        string mods = Path.Combine(plan.GamePath, "Mods", "mods.txt");
        byte[] beforeProfile = File.ReadAllBytes(profiles);
        byte[] beforeMods = File.ReadAllBytes(mods);
        AppStorage.FailWritePath = profiles;
        ProfileSwitchResult result;
        try { result = service.CommitSwitch(plan); }
        finally { AppStorage.FailWritePath = null; }

        Assert(!result.Success && service.ActiveProfile.Name == "Morning", "failed switch retains the active profile");
        Assert(File.ReadAllBytes(profiles).SequenceEqual(beforeProfile), "a failed switch preserves profiles.json");
        Assert(Directory.Exists(ModManager.GetModPath(plan.GamePath, "Night", false))
            && Directory.Exists(ModManager.GetModPath(plan.GamePath, "Day", true)), "a failed switch puts both mod folders back");
        Assert(File.ReadAllBytes(mods).SequenceEqual(beforeMods), "a failed profile save restores mods.txt including the BOM, comments and original flags");
        return Task.CompletedTask;
    }

    private static Task StaleProfileGame(string scratch)
    {
        var (service, plan) = PrepareProfileSwitch(scratch);
        var other = NewGame(scratch, "other-game");
        File.WriteAllText(Path.Combine(other.Game, "Runway-Win64-Shipping.exe"), string.Empty);
        SettingsManager.Current.GameDirectory = other.Game;

        var result = service.CommitSwitch(plan);

        Assert(!result.Success && service.ActiveProfile.Name == "Morning", "a pending switch cannot target a previously selected game");
        Assert(Directory.Exists(ModManager.GetModPath(plan.GamePath, "Night", false))
            && Directory.Exists(ModManager.GetModPath(plan.GamePath, "Day", true)), "the old game is untouched");
        Assert(ModManager.GetMods(other.Game).Count == 0, "the current game is untouched");
        return Task.CompletedTask;
    }

    private static Task RemovedProfileTarget(string scratch)
    {
        var (service, plan) = PrepareProfileSwitch(scratch);
        service.Delete(plan.Target);
        string mods = Path.Combine(plan.GamePath, "Mods", "mods.txt");
        byte[] before = File.ReadAllBytes(mods);

        var result = service.CommitSwitch(plan);

        Assert(!result.Success && service.ActiveProfile.Name == "Morning", "the target must still be a managed profile");
        Assert(File.ReadAllBytes(mods).SequenceEqual(before), "a removed target leaves UE4SS settings intact");
        return Task.CompletedTask;
    }

    private static Task ProfileGameStarted(string scratch)
    {
        var (service, plan) = PrepareProfileSwitch(scratch);
        string mods = Path.Combine(plan.GamePath, "Mods", "mods.txt");
        byte[] before = File.ReadAllBytes(mods);
        GameRuntime.RunningProbe = path => ModOperations.SameGame(path, plan.GamePath);
        ProfileSwitchResult result;
        try { result = service.CommitSwitch(plan); }
        finally { GameRuntime.RunningProbe = null; }

        Assert(!result.Success && service.ActiveProfile.Name == "Morning", "starting Neodash prevents a pending profile switch");
        Assert(File.ReadAllBytes(mods).SequenceEqual(before) && Directory.Exists(ModManager.GetModPath(plan.GamePath, "Night", false)),
            "a running game sees its original mods and flags");
        return Task.CompletedTask;
    }

    private static Task StaleProfileSelection(string scratch)
    {
        var (service, plan) = PrepareProfileSwitch(scratch);
        string added = CreateLiveMod(plan.GamePath, "LateAddition", true);

        var result = service.CommitSwitch(plan);

        Assert(!result.Success && service.ActiveProfile.Name == "Morning", "a changed enabled set requires a fresh switch");
        Assert(File.Exists(added) && Directory.Exists(ModManager.GetModPath(plan.GamePath, "Night", false)),
            "stale switch leaves the newly enabled mod and existing selection in place");
        return Task.CompletedTask;
    }

    private static Task SuccessfulProfileSwitch(string scratch)
    {
        var (service, plan) = PrepareProfileSwitch(scratch);
        Assert(plan.MissingMods.SequenceEqual(["Missing"]), "the preview reports only absent mods");

        var result = service.CommitSwitch(plan);

        Assert(result.Success && service.ActiveProfile == plan.Target, "a successful switch activates the selected profile");
        Assert(service.ActiveProfile.EnabledMods.SequenceEqual(["Night", "Missing"]), "the profile keeps its missing entry for future reinstalls");
        Assert(Directory.Exists(ModManager.GetModPath(plan.GamePath, "Night", true))
            && Directory.Exists(ModManager.GetModPath(plan.GamePath, "Day", false)), "only the requested installed mod is enabled");
        Assert(File.ReadAllText(Path.Combine(plan.GamePath, "Mods", "mods.txt")).Contains("Night : 1"),
            "UE4SS can load the newly enabled mod");
        return Task.CompletedTask;
    }
}

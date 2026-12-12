using Neodash_Mod_Loader.Models;
using Neodash_Mod_Loader.Services;

namespace Neodash_Mod_Loader.Services.Core;

/// <summary>Coordinates profile selection with the established filesystem and profile persistence safeguards.</summary>
public sealed class ProfileService(IGameService game) : IProfileService
{
    public IReadOnlyList<ModProfile> Profiles => ProfileManager.Profiles;
    public ModProfile ActiveProfile => ProfileManager.ActiveProfile;
    public int MaxNameLength => ProfileManager.MaxNameLength;

    public string? ValidateName(string? name, ModProfile? renaming = null) => ProfileManager.ValidateName(name, renaming);
    public void Create(string name) => ProfileManager.CreateProfile(name, game.RequirePath());
    public void Rename(ModProfile profile, string name) => ProfileManager.RenameProfile(profile, name);
    public void Delete(ModProfile profile) => ProfileManager.DeleteProfile(profile);
    public void Export(string path) => ProfileManager.ExportProfile(path);
    public ModProfile Import(string path) => ProfileManager.ImportProfile(path);
    public ProfileSwitchPlan PrepareSwitch(ModProfile target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ProfileManager.EnsureWritable();
        string path = game.RequirePath();
        ProfileManager.EnsureProfileGamePath(target, path);
        game.EnsureClosed(path);
        var installedMods = ModManager.GetMods(path);
        HashSet<string> installed = new(installedMods.Select(mod => mod.Name), StringComparer.OrdinalIgnoreCase);
        List<string> missing = target.EnabledMods.Where(name => !installed.Contains(name)).ToList();
        List<string> previousEnabled = installedMods.Where(mod => mod.IsEnabled).Select(mod => mod.Name).ToList();
        return new ProfileSwitchPlan(target, path, ActiveProfile.Name, previousEnabled, missing);
    }

    public ProfileSwitchResult CommitSwitch(ProfileSwitchPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        try
        {
            // A missing-mod prompt can leave the plan pending while the workspace changes.
            if (!ModOperations.SameGame(game.RequirePath(), plan.GamePath) ||
                ActiveProfile.Name != plan.PreviousProfile || !Profiles.Contains(plan.Target))
                return new ProfileSwitchResult(false, "Couldn't switch profiles",
                    "The game folder or profile changed. Review My mods and switch profiles again.");

            ProfileManager.EnsureWritable();
            ProfileManager.EnsureProfileGamePath(plan.Target, plan.GamePath);
            game.EnsureClosed(plan.GamePath);
            ModStateTransactions.ApplySelection(plan.GamePath, plan.Target.EnabledMods, plan.PreviousEnabled,
                () => ProfileManager.SetActiveProfile(plan.Target, plan.GamePath));
            return new ProfileSwitchResult(true);
        }
        catch (AggregateException ex)
        {
            return new ProfileSwitchResult(false, "Profile switch needs attention",
                "Some changes could not be rolled back. Check your mod folders before retrying.",
                ex.Flatten().InnerExceptions.Select(error => error.Message).ToList());
        }
        catch (Exception ex)
        {
            return new ProfileSwitchResult(false, "Couldn't switch profiles", ex.Message);
        }
    }
}

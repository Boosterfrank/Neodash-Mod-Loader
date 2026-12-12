using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;
/// <summary>Installed-mod commands, file pickers, and configuration handoff without page ownership.</summary>
public sealed partial class HomeModActions(IModWorkspace workspace, IGameService game, INavigationGuard navigation, IUserDialogs dialogs, IModPrompts prompts, IDesktopFiles files, IConfigurationService configurations, IConfigurationEditor editor)
{
    public bool HasGame => game.GetPath().Length > 0;

    public async Task LaunchAsync()
    {
        if (!await EnsureReadyAsync())
            return;
        if (!await navigation.ResolveUnsavedChangesAsync("Save changes before launching Neodash?"))
            return;
        try
        {
            game.Launch();
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't launch Neodash", ex.Message);
        }
    }

    public async Task OpenGameFolderAsync()
    {
        try
        {
            files.OpenPath(game.RequirePath());
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't open the game folder", ex.Message);
        }
    }

    public async Task<bool> ImportZipAsync()
    {
        try
        {
            if (await files.PickFileAsync(".zip") is not { } path)
                return false;
            return await new DialogOperation(dialogs, "Installing mod")
                .When(ResolveBeforeActionAsync)
                .RunAsync((p, t) => workspace.ImportZipAsync(path, p, t));
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't install mod", ex.Message);
            return false;
        }
    }

    public async Task<bool> ImportFolderAsync()
    {
        try
        {
            if (await files.PickFolderAsync() is not { } path)
                return false;
            return await new DialogOperation(dialogs, "Importing mod folder")
                .When(ResolveBeforeActionAsync)
                .RunAsync((p, t) => workspace.ImportFolderAsync(path, p, t));
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't import mod folder", ex.Message);
            return false;
        }
    }

    public async Task<bool> ImportDroppedAsync(IReadOnlyList<DroppedMod> dropped)
    {
        try
        {
            if (!await EnsureReadyAsync() || dropped.Count == 0)
                return false;
            if (dropped.Any(item => !item.IsFolder && !Path.GetExtension(item.SourcePath).Equals(".zip", StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Drop mod ZIP files or mod folders. Other formats are not supported.");
            return await new DialogOperation(dialogs, "Installing dropped mods")
                .When(ResolveBeforeActionAsync)
                .RunAsync((p, t) => ItemOperations.RunAsync(dropped, p, t,
                    item => Path.GetFileName(Path.TrimEndingDirectorySeparator(item.SourcePath)),
                    (item, progress, token) => item.IsFolder
                        ? workspace.ImportFolderAsync(item.SourcePath, progress, token)
                        : workspace.ImportZipAsync(item.SourcePath, progress, token)));
        }
        catch (Exception ex)
        {
            await ReportDropFailureAsync(ex);
            return false;
        }
    }

    public Task ReportDropFailureAsync(Exception exception) => dialogs.ShowMessageAsync("Couldn't import dropped mods", exception.Message);
    public async Task OpenModFolderAsync(string name)
    {
        try
        {
            files.OpenPath(workspace.GetModFolder(name));
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't open mod folder", ex.Message);
        }
    }

    public async Task<bool> UninstallAsync(string name)
    {
        if (!await ResolveBeforeActionAsync())
            return false;
        IReadOnlyList<string> folders = workspace.GetOwnedFolders(name);
        string detail = folders.Count > 1 ? $" This package owns {folders.Count} folders, and all will be deleted." : "";
        return await new DialogOperation(dialogs, "Uninstalling mod")
            .Confirm("Uninstall mod", $"Delete {string.Join(", ", folders)} from Neodash? This cannot be undone.{detail}", "Uninstall")
            .WithoutCancellation()
            .RunAsync((_, _) => workspace.UninstallAsync(name));
    }

    public Task<bool> RepairAsync(string name) => new DialogOperation(dialogs, "Repairing mod")
        .When(ResolveBeforeActionAsync).RunAsync((p, t) => workspace.RepairAsync(name, p, t));
    public Task<bool> RestoreAsync(string name) => new DialogOperation(dialogs, "Restoring backup")
        .When(ResolveBeforeActionAsync).WithoutCancellation().RunAsync((_, _) => workspace.RestoreAsync(name));
    public bool HasConfiguration(string name)
    {
        try
        {
            return configurations.GetModConfiguration(name).Files.Count > 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task EditConfigurationAsync(string name)
    {
        if (!await EnsureReadyAsync() || !await ResolveBeforeActionAsync())
            return;
        try
        {
            if (!HasConfiguration(name))
            {
                await dialogs.ShowMessageAsync("No configuration found", "This mod has no .ini, .cfg, .toml, or .json files.");
                return;
            }

            await editor.EditModAsync(name);
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't edit configuration", ex.Message);
        }
    }

    private Task<bool> ResolveBeforeActionAsync() => navigation.ResolveUnsavedChangesAsync("Save changes before continuing?");
    private Task<bool> EnsureReadyAsync() => navigation.EnsureNotBusyAsync();
}

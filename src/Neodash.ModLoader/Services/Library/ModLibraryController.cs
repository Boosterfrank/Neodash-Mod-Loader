using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;

public sealed class ModLibraryController(IModCatalog catalog, IModWorkspace workspace, IUserDialogs dialogs, IModPrompts prompts, IDesktopFiles files, IAppDiagnostics diagnostics)
{
    public bool IsBusy => workspace.IsBusy;

    public event EventHandler? Changed { add => workspace.Changed += value; remove => workspace.Changed -= value; }

    public Task<ModLibraryResponse> LoadAsync(CancellationToken token) => catalog.LoadAsync(token);
    public CatalogModState GetState(ModLibraryItem mod) => catalog.GetState(mod);
    public void LogLoadFailure(Exception exception) => diagnostics.Log("Library load failed.", exception);
    public async Task InstallAsync(ModLibraryItem mod)
    {
        if (IsBusy)
            return;
        string? version = catalog.GetState(mod).InstalledVersion;
        var operation = new DialogOperation(dialogs, "Install " + mod.Name);
        if (ModVersion.Compare(mod.Version, version) < 0)
            operation.Confirm("Install older version?", $"The library offers {mod.Version}, but {version} is already installed. Replace it with the older version?", "Install older version");
        await operation.RunAsync((p, t) => catalog.InstallAsync(mod, p, t));
    }

    public async Task UninstallAsync(ModLibraryItem mod)
    {
        if (IsBusy)
            return;
        var folders = catalog.GetUninstallFolders(mod);
        if (folders.Count == 0)
            return;
        await new DialogOperation(dialogs, "Uninstall " + mod.Name)
            .Confirm("Delete mod?", $"Permanently delete {string.Join(", ", folders)} and remove it from profiles for this game installation?", "Uninstall")
            .WithoutCancellation()
            .RunAsync((_, _) => catalog.UninstallAsync(mod));
    }

    public async Task UpdateAllAsync(IReadOnlyList<ModLibraryItem> mods)
    {
        if (IsBusy)
            return;
        var updates = mods.Where(mod => GetState(mod).HasUpdate).ToList();
        if (updates.Count == 0)
            return;
        await new DialogOperation(dialogs, "Update mods").RunAsync((progress, token) =>
            ItemOperations.RunAsync(updates, progress, token, mod => mod.Name,
                (mod, itemProgress, itemToken) => catalog.InstallAsync(mod, itemProgress, itemToken)));
    }

    public async Task OpenFolderAsync(ModLibraryItem mod)
    {
        try
        {
            var folders = catalog.GetFolders(mod);
            if (folders.Count == 0)
                throw new DirectoryNotFoundException("The mod folder no longer exists. Refresh the library to update its status.");
            var selected = folders.Count == 1 ? folders[0] : await prompts.ChooseModFolderAsync(mod.Name, folders);
            if (selected is not null)
                files.OpenPath(selected.Path);
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't open mod folder", ex.Message);
        }
    }
}

using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;

public sealed partial class HomePageController(IModEditSession edits, IModWorkspace workspace, HomeProfileActions profileActions, HomeModActions modActions, IAppDiagnostics diagnostics, IUiDispatcher dispatcher, INavigationGuard navigation) : IDisposable
{
    private string? _loadError;
    private bool _active;
    public IReadOnlyList<EditableMod> Mods => edits.Mods;
    public bool HasUnsavedChanges => edits.HasUnsavedChanges;
    public bool IsBusy => workspace.IsBusy;
    public bool HasGame => modActions.HasGame;
    public string? LoadError => _loadError;
    public IReadOnlyList<ModProfile> Profiles => profileActions.Profiles;
    public ModProfile ActiveProfile => profileActions.ActiveProfile;

    public event EventHandler? Changed;
    public event EventHandler? Reloaded;
    public void Initialize()
    {
        _active = true;
        edits.Changed -= EditsChanged;
        edits.Changed += EditsChanged;
        workspace.Changed -= WorkspaceChanged;
        workspace.Changed += WorkspaceChanged;
        Reload();
    }

    public void Deactivate()
    {
        _active = false;
        edits.Changed -= EditsChanged;
        workspace.Changed -= WorkspaceChanged;
    }

    public void Reload()
    {
        _loadError = null;
        try
        {
            edits.Reload();
        }
        catch (Exception ex)
        {
            diagnostics.Log("Unable to load installed mods.", ex);
            _loadError = "Could not load installed mods: " + ex.Message + " Check the game folder in Settings, then Refresh.";
        }

        Reloaded?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task<bool> SaveAsync() => edits.SaveAsync();
    public void Discard() => edits.Discard();
    public Task LaunchAsync() => modActions.LaunchAsync();
    public Task OpenGameFolderAsync() => modActions.OpenGameFolderAsync();
    public async Task RefreshAsync()
    {
        if (await profileActions.ResolveUnsavedChangesAsync())
            Reload();
    }

    public async Task SelectProfileAsync(string name)
    {
        if (await profileActions.SelectAsync(name))
            Reload();
        else
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task CreateProfileAsync() => ReloadAfterAsync(profileActions.CreateAsync());
    public Task DeleteProfileAsync() => ReloadAfterAsync(profileActions.DeleteAsync());
    public Task ImportProfileAsync() => ReloadAfterAsync(profileActions.ImportAsync());
    public Task ExportProfileAsync() => profileActions.ExportAsync();

    public async Task RenameProfileAsync()
    {
        if (await profileActions.RenameAsync())
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task ImportZipAsync() => ReloadAfterAsync(modActions.ImportZipAsync());
    public Task ImportFolderAsync() => ReloadAfterAsync(modActions.ImportFolderAsync());
    public Task ImportDroppedAsync(IReadOnlyList<DroppedMod> dropped) => ReloadAfterAsync(modActions.ImportDroppedAsync(dropped));
    public Task ReportDropFailureAsync(Exception exception) => modActions.ReportDropFailureAsync(exception);
    public Task OpenModFolderAsync(string name) => modActions.OpenModFolderAsync(name);
    public bool CanOpenInCode => modActions.CanOpenInCode;
    public bool HasLuaScripts(string name) => modActions.HasLuaScripts(name);
    public Task OpenInCodeAsync(string name) => modActions.OpenInCodeAsync(name);
    public Task CreateLuaModAsync() => ReloadAfterAsync(modActions.CreateLuaAsync());
    public Task UninstallAsync(string name) => ReloadAfterAsync(modActions.UninstallAsync(name));
    public Task RepairAsync(string name) => ReloadAfterAsync(modActions.RepairAsync(name));
    public Task RestoreAsync(string name) => ReloadAfterAsync(modActions.RestoreAsync(name));

    private async Task ReloadAfterAsync(Task<bool> operation)
    {
        if (await operation && _active)
            Reload();
    }

    public bool HasModConfiguration(string name) => modActions.HasConfiguration(name);
    public Task EditConfigurationAsync(string name) => modActions.EditConfigurationAsync(name);
    public async Task StageAllAsync(IEnumerable<EditableMod> mods, bool enabled)
    {
        if (!await navigation.EnsureNotBusyAsync())
            return;
        edits.StageEnabled(mods, enabled);
    }

    private void WorkspaceChanged(object? sender, EventArgs e) => dispatcher.Post(() =>
    {
        if (_active)
            Reload();
    });
    private void EditsChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
    public void Dispose() => Deactivate();
}

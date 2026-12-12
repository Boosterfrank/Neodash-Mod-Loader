namespace Neodash_Mod_Loader.Services;

public sealed class RuntimeActions(IRuntimeService runtime, IUserDialogs dialogs, IConfigurationEditor editor)
{
    public string GetStatus(string path) => runtime.GetStatus(path);
    public bool HasConfiguration => runtime.HasConfiguration;
    public bool CanRemove(string path) => runtime.CanRemove(path);

    public Task InstallAsync() => new DialogOperation(dialogs, "Install / repair UE4SS").RunAsync(runtime.InstallAsync);

    public async Task RemoveAsync()
    {
        await new DialogOperation(dialogs, "Remove UE4SS")
            .Confirm("Remove UE4SS?", "Delete the UE4SS runtime DLLs? Your mod folders and configuration files will be kept.", "Remove UE4SS")
            .WithoutCancellation()
            .RunAsync((_, _) => runtime.UninstallAsync());
    }

    public Task EditAsync() => editor.EditRuntimeAsync();
}

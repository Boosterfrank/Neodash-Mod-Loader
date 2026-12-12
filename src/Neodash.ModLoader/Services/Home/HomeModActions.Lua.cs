namespace Neodash_Mod_Loader.Services;

public sealed partial class HomeModActions
{
    public bool CanOpenInCode => files.CanOpenInCode;

    public bool HasLuaScripts(string name)
    {
        try { return workspace.GetLuaScriptFolder(name) is not null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    public async Task OpenInCodeAsync(string name)
    {
        if (!await EnsureReadyAsync()) return;
        try
        {
            string folder = workspace.GetLuaScriptFolder(name) ?? throw new DirectoryNotFoundException("No Lua script was found for this mod. Refresh the mod list to check its files.");
            files.OpenInCode(folder);
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't open VS Code", ex.Message);
        }
    }

    public async Task<bool> CreateLuaAsync()
    {
        try
        {
            if (!await EnsureReadyAsync()) return false;
            if (await prompts.NewLuaModAsync() is not { } mod) return false;
            bool created = await new DialogOperation(dialogs, "Creating Lua mod")
                .When(ResolveBeforeActionAsync)
                .RunAsync((p, t) => workspace.CreateLuaModAsync(mod.Name, p, t));
            if (!created) return false;
            if (mod.OpenFolder) await OpenModFolderAsync(mod.Name);
            return true;
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Couldn't create Lua mod", ex.Message);
            return false;
        }
    }
}

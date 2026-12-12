using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;

public interface IModPrompts
{
    Task<string?> ProfileNameAsync(ModProfile? renaming = null);
    Task<(string Name, bool OpenFolder)?> NewLuaModAsync();
    Task<ModFolderLocation?> ChooseModFolderAsync(string modName, IReadOnlyList<ModFolderLocation> folders);
}

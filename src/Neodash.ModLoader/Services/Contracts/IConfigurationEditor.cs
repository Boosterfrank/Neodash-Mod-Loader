namespace Neodash_Mod_Loader.Services;

public interface IConfigurationEditor
{
    Task EditModAsync(string name);
    Task EditRuntimeAsync();
}

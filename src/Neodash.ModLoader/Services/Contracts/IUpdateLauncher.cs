namespace Neodash_Mod_Loader.Services;

public interface IUpdateLauncher
{
    Task<bool> StartUpdateAsync(string stagingDirectory, string sha256, CancellationToken token);
}

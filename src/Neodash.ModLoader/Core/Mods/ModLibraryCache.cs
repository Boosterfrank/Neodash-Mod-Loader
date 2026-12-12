using System.Text.Json;
using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader;

internal sealed class ModLibraryCache(HttpClient client)
{
    public async Task<ModLibraryResponse> LoadAsync(CancellationToken token = default)
    {
        string path = Path.Combine(AppStorage.DirectoryPath, "mod-library.json");
        string json;
        ModLibraryResponse fresh;
        try
        {
            json = await client.GetStringAsync(Properties.ResourceStrings.GetRequired("ModLibraryUrl"), token);
            fresh = Parse(json);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or JsonException)
        {
            token.ThrowIfCancellationRequested();
            if (!File.Exists(path)) throw;
            var cached = Parse(await File.ReadAllTextAsync(path, token));
            token.ThrowIfCancellationRequested();
            cached.IsCached = true;
            AppStorage.Log("Using the cached mod library because the online listing could not be loaded.", ex);
            return cached;
        }

        token.ThrowIfCancellationRequested();
        try { AppStorage.WriteAtomically(path, json); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppStorage.Log("Could not cache the mod library.", ex);
        }
        return fresh;
    }

    private static ModLibraryResponse Parse(string json)
    {
        var catalog = JsonSerializer.Deserialize(json, AppJsonContext.Default.ModLibraryResponse)
            ?? throw new JsonException("The mod library was empty.");
        catalog.Validate();
        return catalog;
    }
}

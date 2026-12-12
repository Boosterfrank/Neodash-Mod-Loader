using System.Text.Json.Serialization;
using System.Text.Json;

namespace Neodash_Mod_Loader.Models;
public class ModLibraryResponse
{
    [JsonIgnore]
    public bool IsCached { get; internal set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("subtitle")]
    public string? Subtitle { get; set; }

    [JsonPropertyName("mods")]
    public List<ModLibraryItem>? Mods { get; set; }

    public void Validate()
    {
        if (Mods is null)
            throw new JsonException("The mod library does not contain a mods list.");
        var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in Mods)
        {
            ValidateModEntry(mod, identities, folders);
        }
    }

    private static void ValidateModEntry(ModLibraryItem? mod, HashSet<string> identities, HashSet<string> folders)
    {
        if (mod is null || string.IsNullOrWhiteSpace(mod.Name) || string.IsNullOrWhiteSpace(mod.Version) || string.IsNullOrWhiteSpace(mod.DownloadURL))
        {
            throw new JsonException("A mod library entry is missing its name, version, or download URL.");
        }

        string identity = mod.Id ?? mod.Name;
        if (string.IsNullOrWhiteSpace(identity) || identity.StartsWith(InstalledModRecord.LocalIdPrefix, StringComparison.OrdinalIgnoreCase))
            throw new JsonException("A mod library entry has a blank or reserved identity.");
        if (!identities.Add(identity))
            throw new JsonException("The mod library contains duplicate mod identities.");
        mod.DeveloperName ??= string.Empty;
        mod.Subtitle ??= string.Empty;
        if (!Uri.TryCreate(mod.DownloadURL, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
            throw new JsonException("A mod download address must use HTTPS.");
        ValidateFolderNames(mod, folders);
        if (mod.Sha256 is not null && (mod.Sha256.Length != 64 || mod.Sha256.Any(c => !Uri.IsHexDigit(c))))
            throw new JsonException("A mod download has an invalid SHA-256 checksum.");
    }

    private static void ValidateFolderNames(ModLibraryItem mod, HashSet<string> folders)
    {
        if (mod.FolderNames is null)
            return;
        foreach (string folder in mod.FolderNames)
        {
            if (!ModPackageInstaller.IsValidFolderName(folder))
                throw new JsonException("The mod library contains an invalid mod folder name.");
            if (!folders.Add(folder))
                throw new JsonException("The mod library assigns the same folder to more than one entry.");
        }

        if (mod.FolderNames.Count == 0)
            mod.FolderNames = null;
    }
}

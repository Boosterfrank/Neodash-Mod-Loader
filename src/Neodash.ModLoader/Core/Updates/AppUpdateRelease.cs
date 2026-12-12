namespace Neodash_Mod_Loader.Core.Updates;

public sealed record AppUpdateRelease(Version Version, Uri ReleaseUri, Uri AssetUri, long Size, string Sha256)
{
    public string? ReleaseNotes { get; init; }
}

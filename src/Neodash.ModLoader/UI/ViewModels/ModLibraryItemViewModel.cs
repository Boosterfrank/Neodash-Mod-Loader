using Microsoft.UI.Xaml;
using Neodash_Mod_Loader.Models;
using Neodash_Mod_Loader.Services;

namespace Neodash_Mod_Loader.Views;

public sealed partial class ModLibraryItemViewModel(ModLibraryItem mod, CatalogModState state)
{
    public ModLibraryItem Mod => mod;
    public string Name => mod.Name;
    public string DeveloperName => mod.DeveloperName;
    public string Subtitle => mod.Subtitle;
    public string Version => "Available: v" + mod.Version;
    public string InstalledText => state.Status;
    public bool IsInstalled => state.IsInstalled;
    public bool HasUpdate => state.HasUpdate;
    public Visibility RepairVisibility => state.ShowRepair ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ActionsVisibility => state.HasMenuActions ? Visibility.Visible : Visibility.Collapsed;
    public bool CanRepair => state.CanRepair;
    public string ButtonText => state.ButtonText;
    public bool IsButtonEnabled => state.CanInstall;
}

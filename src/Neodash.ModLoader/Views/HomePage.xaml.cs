using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Neodash_Mod_Loader.Services;
using Neodash_Mod_Loader.Ui;
using System.Collections.ObjectModel;

namespace Neodash_Mod_Loader.Views;

public sealed partial class HomePage : Page
{
    private HomePageController? _controller;
    private bool _isUpdatingProfiles;
    private bool _subscriptionsActive;
    public ObservableCollection<ModItem> Mods { get; } = [];
    public ObservableCollection<ModItem> FilteredMods { get; } = [];
    private bool HasUnsavedChanges => _controller?.HasUnsavedChanges == true;

    public HomePage()
    {
        InitializeComponent();
        InstalledModsList.DragOver += ModList_DragOver;
        Loaded += HomePage_Loaded;
        Unloaded += HomePage_Unloaded;
    }

    internal void Activate(HomePageController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        if (_controller is not null && !ReferenceEquals(_controller, controller))
            throw new InvalidOperationException("HomePage has already been activated for this window.");
        _controller = controller;
        if (IsLoaded)
            StartController();
    }

    private async Task<bool> SaveModsAsync() => _controller is not null && await _controller.SaveAsync();
    private void HomePage_Loaded(object sender, RoutedEventArgs e) => StartController();
    private void HomePage_Unloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscriptionsActive)
            return;
        _controller!.Changed -= Controller_Changed;
        _controller.Reloaded -= Controller_Reloaded;
        _controller.Deactivate();
        _subscriptionsActive = false;
        ClearRenderedMods();
    }

    private void StartController()
    {
        if (_controller is null || _subscriptionsActive)
            return;
        _controller.Changed += Controller_Changed;
        _controller.Reloaded += Controller_Reloaded;
        _subscriptionsActive = true;
        _controller.Initialize();
        RenderControllerState();
    }

    private void Controller_Changed(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_subscriptionsActive)
            UpdateControllerState();
    });
    private void Controller_Reloaded(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_subscriptionsActive)
            RenderControllerState();
    });
    private void UpdateControllerState()
    {
        RefreshProfileList();
        CheckDirtyState();
        ApplyFilter();
    }

    private void RenderControllerState()
    {
        if (_controller is null)
            return;
        ClearRenderedMods();
        foreach (EditableMod mod in _controller.Mods)
            Mods.Add(new ModItem(mod));
        RefreshProfileList();
        CheckDirtyState();
        ApplyFilter();
    }

    private void ClearRenderedMods()
    {
        FilteredMods.Clear();
        foreach (ModItem mod in Mods) mod.Dispose();
        Mods.Clear();
    }

    private void CheckDirtyState()
    {
        bool idle = _controller is { IsBusy: false };
        bool hasGame = _controller?.HasGame == true;
        PendingActions.Visibility = HasUnsavedChanges ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.IsEnabled = DiscardButton.IsEnabled = idle && hasGame;
        InstalledModsList.IsEnabled = idle && hasGame && _controller?.LoadError is null;
        InstallModButton.IsEnabled = idle && hasGame;
        LaunchButton.IsEnabled = idle && hasGame;
        FolderButton.IsEnabled = hasGame;
        NewProfileItem.IsEnabled = idle && hasGame;
        RefreshButton.IsEnabled = idle && hasGame;
        ProfileComboBox.IsEnabled = idle && hasGame;
        ProfileActionsButton.IsEnabled = idle;
        DeleteProfileButton.IsEnabled = idle && hasGame && (_controller?.Profiles.Count ?? 0) > 1;
    }
    private void ApplyFilter()
    {
        if (NoModsText is null)
            return;
        var items = Mods.Matching(ModSearchBox?.Text, mod => mod.Name, mod => mod.EntryPointPath);
        items = ModFilterComboBox?.SelectedIndex switch
        {
            1 => items.Where(mod => mod.IsEnabled),
            2 => items.Where(mod => !mod.IsEnabled),
            _ => items
        };
        ObservableCollectionSync.Update(FilteredMods, items);
        bool canEdit = _controller is { IsBusy: false, LoadError: null } && _controller.HasGame;
        BulkTools.IsEnabled = canEdit && FilteredMods.Count > 0;
        EnableAllShownItem.IsEnabled = canEdit && FilteredMods.Any(mod => !mod.IsEnabled);
        DisableAllShownItem.IsEnabled = canEdit && FilteredMods.Any(mod => mod.IsEnabled);
        string? error = _controller?.LoadError;
        bool hasGame = _controller?.HasGame == true;
        (EmptyHeading.Text, NoModsText.Text) = (error, hasGame, Mods.Count) switch
        {
            ({ } message, _, _) => ("Can’t load your mods", message),
            (_, false, _) => ("Choose your game folder", "Go to Settings to locate Neodash and set up UE4SS."),
            (_, _, 0) => ("Add your first UE4SS mod", "Drop a ZIP or mod folder here, use Add mod, or browse the mod library."),
            _ => ("No matching mods", "Clear the search or choose All mods.")
        };
        EmptyState.Visibility = error is not null || FilteredMods.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        int changed = Mods.Count(item => item.IsEnabled != item.Model.OriginalIsEnabled);
        string shown = FilteredMods.Count == Mods.Count ? "" : $"   ·   {FilteredMods.Count} shown";
        ModSummary.Text = !hasGame || error is not null ? "UE4SS mods unavailable"
            : $"UE4SS   ·   {Mods.Count(item => item.IsEnabled)} of {Mods.Count} enabled{shown}";
        FooterWarning.Text = changed switch
        {
            0 => "Close Neodash before changing mods.",
            1 => "1 unsaved change",
            _ => $"{changed} unsaved changes"
        };
    }

    private void RefreshProfileList()
    {
        if (_controller is null)
            return;
        var names = _controller.Profiles.Select(profile => profile.Name).ToList();
        _isUpdatingProfiles = true;
        try
        {
            if (ProfileComboBox.ItemsSource is not List<string> rendered || !rendered.SequenceEqual(names))
                ProfileComboBox.ItemsSource = names;
            if (!Equals(ProfileComboBox.SelectedItem, _controller.ActiveProfile.Name))
                ProfileComboBox.SelectedItem = _controller.ActiveProfile.Name;
        }
        finally { _isUpdatingProfiles = false; }
    }

    private void DiscardButton_Click(object sender, RoutedEventArgs e) => _controller?.Discard();

    private async void SaveButton_Click(object sender, RoutedEventArgs e) => await SaveModsAsync();
    private async void LaunchButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.LaunchAsync();
    }

    private async void FolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.OpenGameFolderAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.RefreshAsync();
    }

    private async void ProfileComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingProfiles && ProfileComboBox.SelectedItem is string name && _controller is not null)
            await _controller.SelectProfileAsync(name);
    }

    private async void NewProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.CreateProfileAsync();
    }

    private async void RenameProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.RenameProfileAsync();
    }

    private async void DeleteProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.DeleteProfileAsync();
    }

    private async void ExportProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.ExportProfileAsync();
    }

    private async void ImportProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.ImportProfileAsync();
    }

    private async void InstallZipButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.ImportZipAsync();
    }

    private async void CreateLuaMod_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null) await _controller.CreateLuaModAsync();
    }

    private async void ImportFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.ImportFolderAsync();
    }

    private async void ModList_Drop(object sender, DragEventArgs e)
    {
        if (_controller is null || !e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            return;
        var deferral = e.GetDeferral();
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            if (!_subscriptionsActive) return;
            await _controller.ImportDroppedAsync(items.Select(item => new DroppedMod(item.Path, item is Windows.Storage.StorageFolder)).ToList());
        }
        catch (Exception ex)
        {
            if (_subscriptionsActive) await _controller.ReportDropFailureAsync(ex);
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static void ModList_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
    }

    private static string? ModNameFrom(object sender) => (sender as MenuFlyoutItem)?.Tag as string;
    private async void OpenModFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ModNameFrom(sender) is { } name && _controller is not null)
            await _controller.OpenModFolderAsync(name);
    }

    private async void OpenInCode_Click(object sender, RoutedEventArgs e)
    {
        if (ModNameFrom(sender) is { } name && _controller is not null) await _controller.OpenInCodeAsync(name);
    }

    private async void UninstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (ModNameFrom(sender) is { } name && _controller is not null)
            await _controller.UninstallAsync(name);
    }

    private async void RepairMod_Click(object sender, RoutedEventArgs e)
    {
        if (ModNameFrom(sender) is { } name && _controller is not null)
            await _controller.RepairAsync(name);
    }

    private async void RestoreMod_Click(object sender, RoutedEventArgs e)
    {
        if (ModNameFrom(sender) is { } name && _controller is not null)
            await _controller.RestoreAsync(name);
    }

    private void ModActionsButton_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Flyout: MenuFlyout menu })
            return;
        menu.Opening -= ModActionsMenu_Opening;
        menu.Opening += ModActionsMenu_Opening;
    }

    private void ModActionsMenu_Opening(object? sender, object _)
    {
        if (sender is not MenuFlyout menu || _controller is null)
            return;
        foreach (object entry in menu.Items)
        {
            if (entry is not MenuFlyoutItem { Tag: string name } item)
                continue;
            UpdateModMenuItem(item, name);
        }
    }

    private void UpdateModMenuItem(MenuFlyoutItem item, string name)
    {
        if (_controller is null) return;
        if (item.Name == "EditConfigurationItem")
        {
            item.IsEnabled = _controller.LoadError is null && _controller.HasModConfiguration(name);
            ToolTipService.SetToolTip(item, item.IsEnabled ? "Edit this mod's configuration files." : "No .ini, .cfg, .toml, or .json configuration files found.");
        }
        else if (item.Name == "OpenInCodeItem")
        {
            item.Visibility = _controller.LoadError is null && _controller.HasLuaScripts(name) ? Visibility.Visible : Visibility.Collapsed;
            item.IsEnabled = _controller.CanOpenInCode;
            ToolTipService.SetToolTip(item, item.IsEnabled ? "Open the Lua script folder in VS Code." : "Install VS Code, then reopen this menu, or use Open mod folder.");
        }
    }

    private async void EditConfiguration_Click(object sender, RoutedEventArgs e)
    {
        if (ModNameFrom(sender) is { } name && _controller is not null)
            await _controller.EditConfigurationAsync(name);
    }

    private async void EnableAllShown_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.StageAllAsync(FilteredMods.Select(mod => mod.Model), true);
    }

    private async void DisableAllShown_Click(object sender, RoutedEventArgs e)
    {
        if (_controller is not null)
            await _controller.StageAllAsync(FilteredMods.Select(mod => mod.Model), false);
    }

    private void ModSearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void ModFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();
}

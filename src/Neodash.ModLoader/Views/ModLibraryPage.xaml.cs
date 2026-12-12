using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Neodash_Mod_Loader.Models;
using System.Collections.ObjectModel;
using Neodash_Mod_Loader.Ui;
using Neodash_Mod_Loader.Services;

namespace Neodash_Mod_Loader.Views;

public sealed partial class ModLibraryPage : Page
{
    public ObservableCollection<ModLibraryItemViewModel> Mods { get; } = [];

    private ModLibraryResponse? _catalog;
    private readonly List<ModLibraryItemViewModel> _items = [];
    private bool _busy;
    private bool _loading;
    private CancellationTokenSource? _refresh;
    private bool _active;
    private ModLibraryController? _controller;
    private ModLibraryController Controller => _controller ?? throw new InvalidOperationException("The mod library has not been activated.");

    public ModLibraryPage()
    {
        InitializeComponent();
        Loaded += (_, _) => StartPage();
        Unloaded += (_, _) =>
        {
            if (!_active)
                return;
            Controller.Changed -= OperationsChanged;
            _active = false;
            _refresh?.Cancel();
        };
    }

    internal void Activate(ModLibraryController controller)
    {
        _controller = controller;
        if (IsLoaded)
            StartPage();
    }

    private void StartPage()
    {
        if (_controller is null || _active)
            return;
        _active = true;
        Controller.Changed += OperationsChanged;
        _ = LoadLibraryAsync();
    }

    private void OperationsChanged(object? sender, EventArgs args) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_active && !_loading)
            RefreshItems();
    });
    private async Task LoadLibraryAsync()
    {
        _refresh?.Cancel();
        using var request = new CancellationTokenSource();
        _refresh = request;
        _loading = true;
        RefreshButton.IsEnabled = false;
        ModsListView.IsEnabled = false;
        UpdateAllButton.IsEnabled = false;
        EmptyLibraryText.Visibility = Visibility.Collapsed;
        LoadingRing.Visibility = Visibility.Visible;
        LoadingRing.IsActive = true;
        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            var catalog = await Controller.LoadAsync(request.Token);
            if (request.IsCancellationRequested) return;
            _catalog = catalog;
            RefreshItems();
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            ErrorText.Text = "Couldn't refresh the library: " + ex.Message + " Use Refresh to try again.";
            ErrorText.Visibility = Visibility.Visible;
            if (_catalog is null)
                LibrarySubtitle.Text = "Library unavailable";
            Controller.LogLoadFailure(ex);
        }
        finally
        {
            if (_refresh == request)
            {
                _refresh = null;
                _loading = false;
                RefreshButton.IsEnabled = true;
                ModsListView.IsEnabled = true;
                LoadingRing.IsActive = false;
                LoadingRing.Visibility = Visibility.Collapsed;
                ApplyFilter();
            }
        }
    }

    private void RefreshItems()
    {
        _items.Clear();
        foreach (var mod in _catalog?.Mods ?? [])
            _items.Add(new(mod, Controller.GetState(mod)));
        if (_catalog is not null)
        {
            string total = _items.Count == 1 ? "1 mod" : $"{_items.Count} mods";
            string listing = _catalog.IsCached ? $"Cached catalog   ·   {total}" : $"{total} in the catalog";
            LibrarySubtitle.Text = $"{listing}   ·   {_items.Count(item => item.IsInstalled)} installed";
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (_catalog is null) return;
        var matches = _items.Matching(SearchBox.Text, item => item.Name, item => item.DeveloperName)
            .Where(item => LibraryFilter.SelectedIndex switch
            {
                1 => item.IsInstalled,
                2 => item.HasUpdate,
                _ => true
            });
        ObservableCollectionSync.Update(Mods, matches);
        EmptyLibraryText.Text = _items.Count == 0 ? "The library is empty. Choose Refresh to check again."
            : LibraryFilter.SelectedIndex == 2 && string.IsNullOrWhiteSpace(SearchBox.Text)
                ? "No mod updates are available." : "No results. Clear the search or choose All mods.";
        EmptyLibraryText.Visibility = !_loading && Mods.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        int updates = _items.Count(item => item.HasUpdate);
        UpdateAllButton.Content = updates > 0 ? $"Update all ({updates})" : "Update all";
        UpdateAllButton.IsEnabled = !_busy && !_loading && !Controller.IsBusy && updates > 0;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void LibraryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();
    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy)
            await LoadLibraryAsync();
    }

    private async Task RunActionAsync(Func<Task> action)
    {
        if (_busy || _loading || Controller.IsBusy)
            return;
        _busy = true;
        LibraryControls.IsEnabled = false;
        try
        {
            await action();
        }
        finally
        {
            _busy = false;
            LibraryControls.IsEnabled = true;
            if (_active) RefreshItems();
        }
    }

    private async void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ModLibraryItemViewModel item })
            await RunActionAsync(() => Controller.InstallAsync(item.Mod));
    }

    private async void OpenModFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _loading || Controller.IsBusy || sender is not FrameworkElement { Tag: ModLibraryItemViewModel item })
            return;
        await Controller.OpenFolderAsync(item.Mod);
    }

    private async void UninstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ModLibraryItemViewModel item })
            await RunActionAsync(() => Controller.UninstallAsync(item.Mod));
    }

    private async void UpdateAllButton_Click(object sender, RoutedEventArgs e) =>
        await RunActionAsync(() => Controller.UpdateAllAsync(_catalog?.Mods ?? []));
}

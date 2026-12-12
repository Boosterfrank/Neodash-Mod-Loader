using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Neodash_Mod_Loader.Services;

namespace Neodash_Mod_Loader.Views;

public sealed partial class SettingsPage : Page
{
    private bool _initializing = true;
    private SettingsPageController? _controller;
    private SettingsPageController Controller => _controller ?? throw new InvalidOperationException("Settings has not been activated.");

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (_controller is not null)
                RefreshStatus();
        };
    }

    internal void Activate(SettingsPageController controller)
    {
        _controller = controller;
        _initializing = true;
        SelectTheme(controller.Theme);
        _initializing = false;
        RefreshStatus();
    }

    private void SelectTheme(string? theme)
    {
        foreach (ComboBoxItem item in ThemeComboBox.Items)
            if ((string)item.Tag == theme)
            {
                ThemeComboBox.SelectedItem = item;
                return;
            }

        ThemeComboBox.SelectedIndex = 1;
    }

    private void RefreshStatus()
    {
        var state = Controller.GetState();
        string path = state.GamePath;
        GamePathText.Text = path.Length > 0 ? path : "Neodash was not found. Choose its installation folder.";
        bool hasGame = state.HasGame;
        OpenGameFolderButton.IsEnabled = hasGame;
        InstallUe4ssButton.IsEnabled = hasGame;
        RemoveUe4ssButton.IsEnabled = state.CanRemoveRuntime;
        ToolTipService.SetToolTip(RemoveUe4ssButton, state.CanRemoveRuntime ? "Remove tracked UE4SS runtime files." : "Install or repair UE4SS to track its runtime files before removing it.");
        EditUe4ssConfigButton.IsEnabled = state.HasRuntimeConfiguration;
        Ue4ssLogButton.IsEnabled = state.HasRuntimeLog;
        OperationLogButton.IsEnabled = state.HasOperationLog;
        CrashLogButton.IsEnabled = state.HasCrashLog;
        Ue4ssStatusText.Text = state.RuntimeStatus;
        SettingsErrorText.Text = state.LoadError ?? string.Empty;
        SettingsRecoveryBar.IsOpen = state.LoadError is not null;
        SettingsControls.IsEnabled = state.LoadError is null;
        AppVersionText.Text = $"Version {state.Version.ToString(3)}   ·   GitHub Releases";
        bool hasCommit = state.CommitHash is not null;
        GitCommitDetails.Visibility = hasCommit ? Visibility.Visible : Visibility.Collapsed;
        GitCommitUnavailableText.Visibility = hasCommit ? Visibility.Collapsed : Visibility.Visible;
        CopyCommitButton.IsEnabled = hasCommit;
        CopyCommitLabel.Text = "Copy";
        GitCommitHash.Text = state.CommitHash is { Length: >= 10 } commit ? commit[..10] : state.CommitHash ?? string.Empty;
        GitCommitLink.NavigateUri = state.CommitHash is { } hash
            ? new Uri(Properties.ResourceStrings.GetRequired("GitCommitBaseUrl") + hash)
            : null;
    }

    private async void CopyCommitButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Controller.CopyCommit()) CopyCommitLabel.Text = "Copied";
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(ex);
        }
    }

    private async void RetrySettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (Controller.IsBusy)
            return;
        try
        {
            Controller.RetryLoading();
            RefreshStatus();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(ex);
        }
    }

    private async void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _controller is null || ThemeComboBox.SelectedItem is not ComboBoxItem item)
            return;
        string? previous = Controller.Theme;
        try
        {
            Controller.SetTheme((string)item.Tag);
        }
        catch (Exception ex)
        {
            _initializing = true;
            try
            {
                SelectTheme(previous);
            }
            finally
            {
                _initializing = false;
            }

            await ShowErrorAsync(ex);
        }
    }

    private async Task ShowErrorAsync(Exception ex)
    {
        await Controller.ShowErrorAsync(ex);
        if (IsLoaded) RefreshStatus();
    }
    private async void ChooseGameButton_Click(object sender, RoutedEventArgs e)
    {
        if (Controller.IsBusy)
            return;
        try
        {
            if (await Controller.ChooseFolderAsync())
                RefreshStatus();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(ex);
        }
    }

    private async void DetectGameButton_Click(object sender, RoutedEventArgs e)
    {
        if (Controller.IsBusy)
            return;
        try
        {
            Controller.DetectGame();
            RefreshStatus();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(ex);
        }
    }

    private async void InstallUe4ssButton_Click(object sender, RoutedEventArgs e)
    {
        await RunActionAsync(Controller.InstallRuntimeAsync);
    }

    private async void UninstallUe4ssButton_Click(object sender, RoutedEventArgs e)
    {
        await RunActionAsync(Controller.RemoveRuntimeAsync);
    }

    private async void OpenPathButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string tag = (string)((Button)sender).Tag;
            await Controller.OpenLocationAsync(tag);
            if (IsLoaded) RefreshStatus();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(ex);
        }
    }

    private async void EditUe4ssConfigButton_Click(object sender, RoutedEventArgs e)
    {
        await RunActionAsync(Controller.EditRuntimeAsync);
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        CheckUpdatesButton.Content = "Checking for updates…";
        try { await Controller.CheckUpdatesAsync(); }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
            CheckUpdatesButton.Content = "Check for updates";
            if (IsLoaded) RefreshStatus();
        }
    }

    private async void ResetAppButton_Click(object sender, RoutedEventArgs e)
    {
        await RunActionAsync(Controller.RestartSetupAsync);
    }

    private async Task RunActionAsync(Func<Task> action)
    {
        if (Controller.IsBusy)
            return;
        try
        {
            await action();
            if (IsLoaded) RefreshStatus();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(ex);
        }
    }
}

using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Neodash_Mod_Loader.Core.Updates;
using Neodash_Mod_Loader.Services;
using Neodash_Mod_Loader.Ui;
using Windows.UI.ViewManagement;

namespace Neodash_Mod_Loader;

public sealed partial class MainWindow : Window
{
    private const int MinWindowWidth = 750;
    private const int MinWindowHeight = 540;
    private const double DpiScaleTolerance = 0.000001;
    private double _minSizeScale;
    private Windows.Graphics.SizeInt32 _minSizeWorkArea;
    private readonly UISettings _systemUiSettings = new();
    private readonly AccessibilitySettings _accessibilitySettings = new();
    private readonly ShellController _shell;
    private readonly IAppDiagnostics _diagnostics;
    private readonly string _version;
    private readonly INavigationGuard _navigationGuard;
    private readonly StartupCoordinator _startup;
    private readonly AppUpdateCoordinator _updates;

    public MainWindow(ISettingsService settings, IWindowContext window, IFrameNavigator navigator, ShellController shell,
        INavigationGuard navigationGuard, StartupCoordinator startup, AppUpdateCoordinator updates,
        IAppDiagnostics diagnostics, IUserNotifications notifications, StartupWindowReveal startupReveal)
    {
        _shell = shell;
        _diagnostics = diagnostics;
        _version = "v" + diagnostics.Version.ToString(3);
        _navigationGuard = navigationGuard;
        _startup = startup;
        _updates = updates;
        startupReveal.Prepare(this);
        InitializeComponent();
        startupReveal.WaitForContent(RootGrid, () => navigator.IsContentReady, OnWindowReady);
        window.Attach(this, RootGrid);
        notifications.Published += ShowNotification;
        Closed += (_, _) => notifications.Published -= ShowNotification;
        window.ApplyTheme(settings.Theme);
        navigator.AttachRoot(RootFrame);
        RootFrame.Navigated += PageChanged;
        Closed += (_, _) => RootFrame.Navigated -= PageChanged;
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        SetTitleBar(AppTitleBar);
        RootGrid.ActualThemeChanged += (_, _) => UpdateTitleBarAppearance();
        _systemUiSettings.ColorValuesChanged += SystemColorsChanged;
        Closed += (_, _) => _systemUiSettings.ColorValuesChanged -= SystemColorsChanged;
        UpdateTitleBarAppearance();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Branding", "AppIcon.ico"));

        AppWindow.Closing += AppWindow_Closing;
        AppWindow.Changed += (_, args) =>
        {
            if (args.DidPositionChange || args.DidSizeChange)
                ApplyMinimumWindowSize();
        };
    }

    private void ShowNotification(object? sender, UserNotification notification)
    {
        OperationNotice.Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Informational;
        OperationNotice.Title = notification.Title;
        OperationNotice.Message = notification.Message;
        OperationNotice.IsOpen = true;
    }

    private void ShowMods(object sender, RoutedEventArgs e) => SelectSection(AppPage.Home);
    private void ShowCatalog(object sender, RoutedEventArgs e) => SelectSection(AppPage.ModLibrary);
    private void ShowSettings(object sender, RoutedEventArgs e) => SelectSection(AppPage.Settings);

    private async void SelectSection(AppPage page)
    {
        // ToggleButton has already toggled. Reflect the active page while a save prompt is open.
        RenderNavigation();
        try
        {
            await _shell.SelectAsync(page);
        }
        catch (Exception ex)
        {
            _diagnostics.Log($"Could not navigate to {page}.", ex);
            RenderNavigation();
            OperationNotice.Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Error;
            OperationNotice.Title = "Couldn't open this tab";
            OperationNotice.Message = ex.Message;
            OperationNotice.IsOpen = true;
        }
    }

    private void PageChanged(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs args) => RenderNavigation();

    private void RenderNavigation()
    {
        var selected = _shell.SelectedSection;
        TitleNavigation.Visibility = selected is null ? Visibility.Collapsed : Visibility.Visible;
        ModsNavigation.IsChecked = selected == AppPage.Home;
        CatalogNavigation.IsChecked = selected == AppPage.ModLibrary;
        SettingsNavigation.IsChecked = selected == AppPage.Settings;
    }

    private void WindowSizeChanged(object sender, SizeChangedEventArgs args)
    {
        AppTitleBar.Subtitle = args.NewSize.Width >= 860 ? _version : "";
        AppTitleBar.Title = args.NewSize.Width >= 640 ? Title : "Neodash";
        UpdateNavigationLayout();
    }

    private void OnTitleNavigationSizeChanged(object sender, SizeChangedEventArgs args) =>
        DispatcherQueue.TryEnqueue(UpdateNavigationLayout);

    // Keep the tabs centered against the whole window, within the title and caption buttons.
    private void UpdateNavigationLayout()
    {
        double hostWidth = TitleNavigationHost.ActualWidth;
        if (RootGrid.XamlRoot is null || hostWidth <= 0) return;

        var labels = hostWidth >= 365 ? Visibility.Visible : Visibility.Collapsed;
        ModsNavigationLabel.Visibility = CatalogNavigationLabel.Visibility = SettingsNavigationLabel.Visibility = labels;
        double width = TitleNavigation.ActualWidth;
        if (width <= 0) return;
        double start = TitleNavigationHost.TransformToVisual(RootGrid).TransformPoint(default).X;
        double room = Math.Max(0, (hostWidth - width) / 2);
        double offset = Math.Clamp((RootGrid.ActualWidth - hostWidth) / 2 - start, -room, room);
        var margin = new Thickness(Math.Max(0, 2 * offset), 0, Math.Max(0, -2 * offset), 0);
        if (TitleNavigation.Margin != margin)
            TitleNavigation.Margin = margin;
    }

    private void SystemColorsChanged(UISettings sender, object args) => DispatcherQueue.TryEnqueue(UpdateTitleBarAppearance);

    private void UpdateTitleBarAppearance()
    {
        var bar = AppWindow.TitleBar;
        if (_accessibilitySettings.HighContrast)
        {
            bar.ButtonBackgroundColor = null;
            bar.ButtonInactiveBackgroundColor = null;
            bar.ButtonHoverBackgroundColor = null;
            bar.ButtonPressedBackgroundColor = null;
            bar.ButtonForegroundColor = null;
            bar.ButtonInactiveForegroundColor = null;
            bar.ButtonHoverForegroundColor = null;
            bar.ButtonPressedForegroundColor = null;
            return;
        }

        bool dark = RootGrid.ActualTheme == ElementTheme.Dark;

        var foreground = dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
        bar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
        bar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
        byte hoverChannel = dark ? (byte)48 : (byte)229;
        byte pressedChannel = dark ? (byte)64 : (byte)204;
        bar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(255, hoverChannel, hoverChannel, hoverChannel);
        bar.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(255, pressedChannel, pressedChannel, pressedChannel);
        bar.ButtonForegroundColor = foreground;
        bar.ButtonHoverForegroundColor = foreground;
        bar.ButtonPressedForegroundColor = foreground;
        bar.ButtonInactiveForegroundColor = _systemUiSettings.UIElementColor(UIElementType.GrayText);
    }

    private async void AppWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        if (_navigationGuard.IsBlocked)
        {
            args.Cancel = true;
            return;
        }

        if (!_navigationGuard.HasUnsavedChanges)
            return;
        args.Cancel = true;
        if (await _navigationGuard.ResolveUnsavedChangesAsync("You have unsaved mod changes. Would you like to save them before exiting?"))
        {
            AppWindow.Closing -= AppWindow_Closing;
            Close();
        }
    }

    private void ApplyMinimumWindowSize()
    {
        if (RootGrid.XamlRoot is not { } root || AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            return;
        }

        double scale = root.RasterizationScale;
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        if (Math.Abs(scale - _minSizeScale) < DpiScaleTolerance && workArea.Width == _minSizeWorkArea.Width && workArea.Height == _minSizeWorkArea.Height)
            return;
        _minSizeScale = scale;
        _minSizeWorkArea = new Windows.Graphics.SizeInt32(workArea.Width, workArea.Height);
        // PreferredMinimum* is in physical pixels and isn't rescaled when the DPI changes, so convert it here.
        // Capped to the work area so the window can't be forced larger than a small or heavily scaled screen.
        int minWidth = Math.Min((int)Math.Ceiling(MinWindowWidth * scale), workArea.Width);
        int minHeight = Math.Min((int)Math.Ceiling(MinWindowHeight * scale), workArea.Height);
        presenter.PreferredMinimumWidth = minWidth;
        presenter.PreferredMinimumHeight = minHeight;
        var size = AppWindow.Size;
        if (presenter.State == OverlappedPresenterState.Restored && (size.Width < minWidth || size.Height < minHeight))
        {
            AppWindow.Resize(new Windows.Graphics.SizeInt32(Math.Max(size.Width, minWidth), Math.Max(size.Height, minHeight)));
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        double scale = RootGrid.XamlRoot.RasterizationScale;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(1240 * scale), (int)(780 * scale)));
        ApplyMinimumWindowSize();
        CenterWindowInWorkArea();
        RootGrid.XamlRoot.Changed += (_, _) => ApplyMinimumWindowSize();
        _shell.NavigateRoot(_startup.GetInitialPage());
    }

    private void CenterWindowInWorkArea()
    {
        var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest);
        var workArea = display.WorkArea;
        int width = Math.Min(AppWindow.Size.Width, workArea.Width);
        int height = Math.Min(AppWindow.Size.Height, workArea.Height);
        // WorkArea coordinates are relative to this display, including its taskbar offset.
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            workArea.X + (workArea.Width - width) / 2,
            workArea.Y + (workArea.Height - height) / 2,
            width, height), display);
    }

    private void OnWindowReady()
    {
        PortableUpdateWorker.ReportReady();
        if (PortableUpdateWorker.Recovered)
        {
            OperationNotice.Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning;
            OperationNotice.Title = "Update rolled back";
            OperationNotice.Message = "The new version could not start. Your previous version is running.";
            OperationNotice.IsOpen = true;
            return;
        }

        _ = _updates.CheckAsync();
    }
}

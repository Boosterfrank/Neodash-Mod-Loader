using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using Neodash_Mod_Loader.Views;

namespace Neodash_Mod_Loader.Services;

public sealed class AppNavigator(IPageActivation activation) : IFrameNavigator, IDisposable
{
    private Frame? _root;
    public bool IsContentReady => _root is { IsLoaded: true,
        Content: FrameworkElement { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 } };

    public void AttachRoot(Frame frame)
    {
        if (ReferenceEquals(_root, frame))
            return;
        if (_root is not null)
            _root.Navigated -= FrameNavigated;
        _root = frame;
        _root.Navigated += FrameNavigated;
        if (_root.Content is Page page)
            activation.Activate(page);
    }

    private void FrameNavigated(object sender, NavigationEventArgs args)
    {
        if (args.Content is Page page)
            activation.Activate(page);
    }

    public void Navigate(AppPage destination)
    {
        var frame = _root ?? throw new InvalidOperationException("The window frame is not attached.");
        Type pageType = destination switch
        {
            AppPage.Home => typeof(HomePage),
            AppPage.ModLibrary => typeof(ModLibraryPage),
            AppPage.Settings => typeof(SettingsPage),
            AppPage.Onboarding => typeof(OnboardingPage),
            _ => throw new ArgumentOutOfRangeException(nameof(destination))
        };
        NavigationTransitionInfo? transition = frame.Content is null ? new SuppressNavigationTransitionInfo() : null;
        if (!frame.Navigate(pageType, null, transition))
            throw new InvalidOperationException($"Could not navigate to {destination}.");
    }

    public void Dispose()
    {
        if (_root is not null)
            _root.Navigated -= FrameNavigated;
        _root = null;
    }
}

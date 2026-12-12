namespace Neodash_Mod_Loader.Services;

/// <summary>Routes startup and setup separately from guarded player navigation.</summary>
public sealed class ShellController(IFrameRoute route, INavigationGuard guard, IGameService game) : IAppNavigator
{
    private bool _selecting;
    public AppPage? SelectedSection { get; private set; }

    public void NavigateRoot(AppPage destination)
    {
        AppPage? section = destination == AppPage.Shell
            ? game.GetPath().Length > 0 ? AppPage.Home : AppPage.Settings
            : null;
        Navigate(section ?? destination, section);
    }

    public async Task SelectAsync(AppPage destination)
    {
        if (destination is not (AppPage.Home or AppPage.ModLibrary or AppPage.Settings))
            throw new ArgumentOutOfRangeException(nameof(destination));

        if (_selecting || SelectedSection is null || SelectedSection == destination || guard.IsBlocked)
            return;

        _selecting = true;
        try
        {
            var origin = SelectedSection;
            if (!await guard.ResolveUnsavedChangesAsync("Save your mod changes before leaving?") ||
                SelectedSection != origin || guard.IsBlocked)
                return;
            Navigate(destination, destination);
        }
        finally
        {
            _selecting = false;
        }
    }

    private void Navigate(AppPage destination, AppPage? section)
    {
        // WinUI raises Navigated synchronously, so expose the new selection during the call.
        var previous = SelectedSection;
        SelectedSection = section;
        try
        {
            route.Navigate(destination);
        }
        catch
        {
            SelectedSection = previous;
            throw;
        }
    }
}

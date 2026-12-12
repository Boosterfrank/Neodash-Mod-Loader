using Microsoft.Extensions.DependencyInjection;
using Neodash_Mod_Loader.Ui;

namespace Neodash_Mod_Loader.Services;

public static class DesktopServiceRegistration
{
    public static ServiceProvider BuildServices()
    {
        return new ServiceCollection()
            .AddModLoaderCore()
            .AddWindowServices()
            .AddPageControllers()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static IServiceCollection AddWindowServices(this IServiceCollection services) => services
        .AddScoped<IWindowContext, WindowContext>()
        .AddScoped<IWindowTheme>(provider => provider.GetRequiredService<IWindowContext>())
        .AddScoped<IUiDispatcher, WindowDispatcher>()
        .AddScoped<IUpdateLauncher, PortableUpdateLauncher>()
        .AddScoped<IUserNotifications, UserNotifications>()
        .AddScoped<IDesktopDialogs, UiOperations>()
        .AddScoped<IUserDialogs>(provider => provider.GetRequiredService<IDesktopDialogs>())
        .AddScoped<IDesktopFiles, UiFiles>()
        .AddScoped<IDesktopClipboard, UiClipboard>()
        .AddScoped<IConfigurationEditor, UiConfigurationEditor>()
        .AddScoped<IModPrompts, UiModPrompts>()
        .AddScoped<IModEditSession, ModEditSession>()
        .AddScoped<INavigationGuard, NavigationGuard>()
        .AddScoped<IPageActivation, PageActivation>()
        .AddScoped<IFrameNavigator, AppNavigator>()
        .AddScoped<IFrameRoute>(provider => provider.GetRequiredService<IFrameNavigator>())
        .AddScoped<IAppNavigator>(provider => provider.GetRequiredService<ShellController>())
        .AddScoped<AppUpdateCoordinator>()
        .AddScoped<StartupWindowReveal>()
        .AddScoped<MainWindow>();

    private static IServiceCollection AddPageControllers(this IServiceCollection services) => services
        .AddScoped<GameFolderPicker>()
        .AddScoped<PreferencesController>()
        .AddScoped<RuntimeActions>()
        .AddScoped<DiagnosticActions>()
        .AddScoped<SettingsPageController>()
        .AddScoped<OnboardingController>()
        .AddScoped<ModLibraryController>()
        .AddScoped<HomeProfileActions>()
        .AddScoped<HomeModActions>()
        .AddScoped<HomePageController>()
        .AddScoped<ShellController>();
}

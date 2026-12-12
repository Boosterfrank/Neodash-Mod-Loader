using Microsoft.Extensions.DependencyInjection;
using Neodash_Mod_Loader.Services.Core;

namespace Neodash_Mod_Loader.Services;

public static class CoreServiceRegistration
{
    public static IServiceCollection AddModLoaderCore(this IServiceCollection services) => services
        .AddSingleton<IAppDiagnostics, AppDiagnostics>()
        .AddSingleton<IGameService, GameService>()
        .AddSingleton<ISettingsService, SettingsService>()
        .AddSingleton<IModWorkspace, ModWorkspace>()
        .AddSingleton<ICodeEditor, VisualStudioCode>()
        .AddSingleton<IProfileService, ProfileService>()
        .AddSingleton<IModCatalog, ModCatalog>()
        .AddSingleton<IRuntimeService, RuntimeService>()
        .AddSingleton<IConfigurationService, ConfigurationService>()
        .AddSingleton<IApplicationUpdates, ApplicationUpdates>()
        .AddSingleton<StartupCoordinator>();
}

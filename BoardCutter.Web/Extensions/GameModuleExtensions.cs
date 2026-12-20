using BoardCutter.Engine;
using BoardCutter.Games.Abstractions;

namespace BoardCutter.Web.Extensions;

public static class GameModuleExtensions
{
    /// <summary>
    /// Discover game modules in the <c>BoardCutter.Games.*</c> assemblies next to the app and
    /// register a <see cref="GameModuleRegistry"/>. A game is installed by being built into the
    /// output folder, which the wildcard ProjectReference in BoardCutter.Web.csproj takes care of.
    /// </summary>
    public static IServiceCollection AddGameModules(this IServiceCollection services)
    {
        var modules = GameModuleDiscovery.Discover(AppContext.BaseDirectory);
        var registry = new GameModuleRegistry(modules);

        services.AddSingleton(registry);
        services.AddHostedService(sp => new LogInstalledGames(registry, sp.GetRequiredService<ILogger<GameModuleRegistry>>()));

        return services;
    }

    private sealed class LogInstalledGames(GameModuleRegistry registry, ILogger<GameModuleRegistry> logger) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (registry.Modules.Count == 0)
            {
                logger.LogWarning("No game modules found in {Directory}", AppContext.BaseDirectory);
            }

            foreach (var info in registry.GameTypes)
            {
                logger.LogInformation("Game module installed: {Tag} ({DisplayName})", info.Tag, info.DisplayName);
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

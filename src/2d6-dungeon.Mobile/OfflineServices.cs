using System.Reflection;
using c5m._2d6Dungeon.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FluentUI.AspNetCore.Components;

namespace c5m._2d6Dungeon.Mobile;

/// <summary>
/// What the shared UI needs from this host, with everything kept on the device. It has no MAUI dependency,
/// so 2d6-dungeon.Mobile.Tests compiles and runs it without the MAUI workloads.
/// </summary>
public static class OfflineServices
{
    /// <summary>The only file the app keeps game data in (docs/adr/0001-offline-data-storage.md).</summary>
    public const string SaveDatabaseFileName = "2d6-saves.db";

    /// <param name="services">The app's services.</param>
    /// <param name="appDataDirectory">The app's private data directory. Ask the platform at every start.</param>
    /// <param name="hostAssembly">The app: its pages are routed and its version is shown in the footer.</param>
    public static IServiceCollection AddOfflineGame(this IServiceCollection services, string appDataDirectory, Assembly hostAssembly)
    {
        services.AddLogging();
        services.AddFluentUIComponents();

        services.AddSingleton(new HostInfo(AppVersion.From(hostAssembly)));
        services.AddSingleton(new RouteAssemblies([hostAssembly]));

        // One instance of each per app, so only one place ever creates or upgrades the database
        services.AddSingleton(SaveDatabase.AtPath(Path.Combine(appDataDirectory, SaveDatabaseFileName)));
        services.AddSingleton<SqliteD6Service>();
        services.AddSingleton<ID6Service>(provider => provider.GetRequiredService<SqliteD6Service>());
        // Settings and both pickers import through this; the same instance, so one database owner
        services.AddSingleton<ISaveImporter>(provider => provider.GetRequiredService<SqliteD6Service>());

        return services;
    }

    /// <summary>
    /// Creates or upgrades the save database. Game content ships inside the app, so there is nothing to seed.
    /// </summary>
    /// <returns>Null, or what to tell the player when the saved games cannot be opened.</returns>
    public static async Task<string?> PrepareSavesAsync(SqliteD6Service d6Service, ILogger logger)
    {
        try
        {
            await d6Service.InitializeAsync();
            return null;
        }
        catch (UnsupportedSaveDatabaseVersionException ex)
        {
            logger.LogError(ex, "The save database is from a newer version of the app");
            return ex.Message;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The save database could not be opened");
            return $"The saved games could not be opened, so playing will not work. {ex.Message}";
        }
    }
}

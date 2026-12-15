using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.Game;
using c5m._2d6Dungeon.UI;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;

namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>The registrations the app starts with, run against a real directory.</summary>
public sealed class OfflineServicesTests : IDisposable
{
    private readonly string appData = Directory.CreateTempSubdirectory("2d6-mobile-").FullName;

    private string Database => Path.Combine(appData, "2d6-saves.db");

    public void Dispose() => Directory.Delete(appData, recursive: true);

    /// <summary>A start of the app: its services, built anew.</summary>
    private ServiceProvider Start() => new ServiceCollection()
        .AddOfflineGame(appData, typeof(OfflineServicesTests).Assembly)
        .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

    private static Task<string?> Prepare(IServiceProvider services) =>
        OfflineServices.PrepareSavesAsync(services.GetRequiredService<SqliteD6Service>(), NullLogger.Instance);

    [Fact]
    public async Task Starting_creates_the_save_database_and_nothing_else()
    {
        await using var app = Start();

        Assert.Null(await Prepare(app));

        Assert.Equal([Database], Directory.GetFileSystemEntries(appData));
        Assert.Equal(["adventurers", "adventures"], Tables());
        await using var scope = app.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<ID6Service>().GetSaveGameCount());
    }

    [Fact]
    public async Task The_ui_gets_one_offline_provider_and_what_the_layouts_and_router_need()
    {
        await using var app = Start();
        await using var scope = app.CreateAsyncScope();
        var services = scope.ServiceProvider;

        var data = services.GetRequiredService<ID6Service>();

        Assert.IsType<SqliteD6Service>(data);
        Assert.Same(data, app.GetRequiredService<SqliteD6Service>());
        Assert.Same(app.GetRequiredService<SaveDatabase>(), services.GetRequiredService<SaveDatabase>());
        Assert.Equal([typeof(OfflineServicesTests).Assembly], services.GetRequiredService<RouteAssemblies>().Additional);
        Assert.Equal(AppVersion.From(typeof(OfflineServicesTests).Assembly), services.GetRequiredService<HostInfo>().Version);
        Assert.NotNull(services.GetRequiredService<LibraryConfiguration>());
    }

    // Settings and both pickers inject ISaveImporter: without the forward they fail to render on the device
    [Fact]
    public async Task The_importer_is_the_offline_provider_and_writes_to_the_save_database()
    {
        await using var app = Start();
        Assert.Null(await Prepare(app));

        await using (var scope = app.CreateAsyncScope())
        {
            var importer = scope.ServiceProvider.GetRequiredService<ISaveImporter>();
            Assert.Same(app.GetRequiredService<SqliteD6Service>(), importer);

            var hero = new Adventurer("Imported Hero");
            var game = new Adventure { Name = "Imported adventure", Adventurer = hero };
            var result = await importer.ImportAsync(new SaveBundle(
                [new SaveBundleAdventurer(1, hero)], [new SaveBundleAdventure(1, "2026-12-02 10:00", game)]));

            Assert.True(result.Succeeded, result.Error);
        }

        await using var restarted = Start();
        var data = restarted.GetRequiredService<ID6Service>();
        Assert.Equal(1, await data.GetSaveGameCount());
        Assert.Equal("Imported adventure", (await data.GetAdventure(1)).Name);
    }

    [Fact]
    public async Task An_importer_is_not_registered_twice()
    {
        await using var app = Start();

        Assert.Single(app.GetServices<ISaveImporter>());
    }

    [Fact]
    public async Task An_adventure_saved_before_a_restart_loads_after_it()
    {
        int adventurerId, adventureId;

        await using (var app = Start())
        {
            var data = app.GetRequiredService<SqliteD6Service>();
            var player = new Adventurer("Offline Hero")
            {
                Weapon = (await data.GetWeapons()).value!.First(),
                WeaponManoeuvres = (await data.GetWeaponManoeuvreList(1, 1))!.value.Take(2).ToList(),
                ArmourPieces = (await data.GetInitialArmourPieces()).value.Take(1).ToList(),
                MagicScrolls = (await data.GetInitialMagicScrolls()).value.Take(1).ToList(),
                MagicPotions = [await data.GetInitialMagicPotion()],
            };
            adventurerId = await data.AdventurerCreate(player);

            var adventure = new Adventure { Name = "Saved offline", Adventurer = player };
            adventure.Dungeon.AddRoom(new MappedRoom { Id = 1, Width = 6, Height = 4, YouAreHere = true });
            adventure.Notes = "A note";
            adventureId = (await data.AdventureSave(adventure)).Id;
        }

        await using var restarted = Start();
        var loaded = await restarted.GetRequiredService<SqliteD6Service>().GetAdventure(adventureId);

        Assert.Equal("Saved offline", loaded.Name);
        Assert.Equal("A note", loaded.Notes);
        Assert.Equal(adventurerId, loaded.Adventurer.Id);
        Assert.NotNull(loaded.Adventurer.Weapon);
        Assert.Equal(6, Assert.Single(loaded.Dungeon.GetRooms()).Width);
    }

    [Fact]
    public async Task Saves_from_a_newer_app_are_reported_and_left_alone()
    {
        Execute("CREATE TABLE later (x); PRAGMA user_version = 99;");
        var before = File.ReadAllBytes(Database);
        await using var app = Start();

        var problem = await Prepare(app);

        Assert.Contains("Update the app", problem);
        Assert.Equal(before, File.ReadAllBytes(Database));
    }

    [Fact]
    public async Task A_database_that_cannot_be_opened_is_reported_and_left_alone()
    {
        File.WriteAllText(Database, new string('x', 4096));
        await using var app = Start();

        var problem = await Prepare(app);

        Assert.StartsWith("The saved games could not be opened", problem);
        Assert.Equal(new string('x', 4096), File.ReadAllText(Database));
    }

    private SqliteConnection Connect()
    {
        var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        return connection;
    }

    private void Execute(string sql)
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private List<string> Tables()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }
}

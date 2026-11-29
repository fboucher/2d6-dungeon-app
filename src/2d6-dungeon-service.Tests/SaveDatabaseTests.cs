using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using Microsoft.Data.Sqlite;

namespace _2d6_dungeon_service.Tests;

/// <summary>Schema version 1, the upgrade runner and the refusal of a newer database (ADR 0001).</summary>
public class SaveDatabaseTests : IDisposable
{
    private readonly SaveStore store = SaveStore.TempFile();

    public void Dispose()
    {
        store.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>The released steps plus a made-up version 2, to exercise the upgrade runner.</summary>
    private static IReadOnlyList<SaveSchemaStep> WithVersion2(string sql = "ALTER TABLE adventures ADD COLUMN extra TEXT") =>
        SaveSchema.Steps.Append(new SaveSchemaStep(2, sql)).ToList();

    private long Version(string? path = null)
    {
        using var connection = new SqliteConnection($"Data Source={path ?? store.Path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return (long)command.ExecuteScalar()!;
    }

    private string[] Files() => Directory.GetFiles(Path.GetDirectoryName(store.Path)!).Select(Path.GetFileName).Order().ToArray()!;

    private string[] Columns(string table)
    {
        using var connection = store.Connect();
        using var command = connection.CreateCommand();
        command.CommandText = $"""SELECT name || ' ' || type || ' ' || "notnull" || ' ' || ifnull(dflt_value, '-') || ' ' || pk FROM pragma_table_info('{table}')""";
        using var reader = command.ExecuteReader();

        var columns = new List<string>();
        while (reader.Read())
        {
            columns.Add(reader.GetString(0));
        }

        return columns.ToArray();
    }

    [Fact]
    public void ANewFile_GetsSchemaVersion1_WithoutABackup()
    {
        var database = SaveDatabase.AtPath(store.Path!);

        database.Initialize();

        Assert.Equal(1, database.SchemaVersion);
        Assert.Equal(1, Version());
        Assert.Equal(new[]
        {
            "id INTEGER 0 - 1", "name TEXT 1 '' 0", "level INTEGER 1 0 0", "xp INTEGER 1 0 0", "serialiazedObj TEXT 1 '' 0"
        }, Columns("adventurers"));
        Assert.Equal(new[]
        {
            "id INTEGER 0 - 1", "name TEXT 1 '' 0", "adventurer_id INTEGER 1 0 0", "level INTEGER 1 0 0",
            "last_saved_datetime TEXT 1 '' 0", "serialiazedObj TEXT 1 '' 0"
        }, Columns("adventures"));
        // The two save tables, the index and nothing else: no game content is stored
        Assert.Equal("adventurers,adventures,ix_adventures_adventurer_id,sqlite_sequence", store.Scalar<string>(
            "SELECT group_concat(name, ',') FROM (SELECT name FROM sqlite_master ORDER BY name)"));
        Assert.Equal("delete", store.Scalar<string>("PRAGMA journal_mode"));
        Assert.Equal(new[] { "2d6-saves.db" }, Files());
    }

    [Fact]
    public void AnEmptyExistingFile_GetsSchemaVersion1_WithoutABackup()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
        File.WriteAllBytes(store.Path!, Array.Empty<byte>());

        SaveDatabase.AtPath(store.Path!).Initialize();

        Assert.Equal(1, Version());
        Assert.Equal(new[] { "2d6-saves.db" }, Files());
    }

    [Fact]
    public async Task ACurrentDatabase_IsOpenedWithoutAnyChange()
    {
        var service = store.CreateService();
        await service.AdventureSave(new Adventure());
        var before = File.ReadAllBytes(store.Path!);

        await store.CreateService().InitializeAsync();

        Assert.Equal(before, File.ReadAllBytes(store.Path!));
        Assert.Equal(new[] { "2d6-saves.db" }, Files());
    }

    [Fact]
    public async Task AnOlderDatabase_IsBackedUpThenUpgraded()
    {
        await store.CreateService().AdventureSave(new Adventure { Name = "Kept" });

        new SaveDatabase(store.ConnectionString, WithVersion2()).Initialize();

        Assert.Equal(2, Version());
        Assert.Contains(Columns("adventures"), column => column.StartsWith("extra "));
        Assert.Equal("Kept", store.Scalar<string>("SELECT name FROM adventures"));

        Assert.Equal(new[] { "2d6-saves.db", "2d6-saves.db.v1.bak" }, Files());
        var backup = store.Path + ".v1.bak";
        Assert.Equal(1, Version(backup));
        using var connection = new SqliteConnection($"Data Source={backup};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM adventures";
        Assert.Equal("Kept", command.ExecuteScalar());
    }

    [Fact]
    public async Task AFailedUpgrade_ChangesNothing_AndCanRunAgain()
    {
        await store.CreateService().AdventureSave(new Adventure { Name = "Kept" });
        // The second statement fails after the first one has run
        var failing = new SaveDatabase(store.ConnectionString,
            WithVersion2("ALTER TABLE adventures ADD COLUMN extra TEXT; INSERT INTO no_such_table DEFAULT VALUES;"));

        Assert.Throws<SqliteException>(failing.Initialize);
        Assert.Throws<SqliteException>(failing.Initialize);

        Assert.Equal(1, Version());
        Assert.DoesNotContain(Columns("adventures"), column => column.StartsWith("extra "));
        Assert.Equal("Kept", store.Scalar<string>("SELECT name FROM adventures"));
        Assert.Equal(new[] { "2d6-saves.db", "2d6-saves.db.v1.bak" }, Files());

        new SaveDatabase(store.ConnectionString, WithVersion2()).Initialize();
        Assert.Equal(2, Version());
    }

    [Fact]
    public void ADatabaseWithTablesButNoVersion_IsBackedUpBeforeTheSchemaIsCreated()
    {
        store.Execute("CREATE TABLE something (value TEXT)");

        SaveDatabase.AtPath(store.Path!).Initialize();

        Assert.Equal(1, Version());
        Assert.Equal(new[] { "2d6-saves.db", "2d6-saves.db.v0.bak" }, Files());
        Assert.Equal(0L, store.Scalar<long>("SELECT COUNT(*) FROM something"));
    }

    [Fact]
    public async Task ANewerDatabase_IsRefused_AndLeftAsItIs()
    {
        // A future layout: no version 1 table at all
        store.Execute("CREATE TABLE future_saves (value TEXT); INSERT INTO future_saves VALUES ('precious'); PRAGMA user_version = 2;");
        var before = File.ReadAllBytes(store.Path!);
        var service = store.CreateService();

        var refusal = await Assert.ThrowsAsync<UnsupportedSaveDatabaseVersionException>(service.InitializeAsync);

        Assert.Equal((2, 1), (refusal.SaveVersion, refusal.SupportedVersion));
        Assert.Contains("Update the app", refusal.Message);
        Assert.IsAssignableFrom<UnsupportedSaveVersionException>(refusal);

        Func<Task>[] operations =
        {
            () => service.GetSaveGameCount(),
            () => service.GetAdventurePreviews(),
            () => service.GetAdventure(1),
            () => service.AdventureSave(new Adventure()),
            () => service.AdventureSave(new Adventure { Id = 1 }),
            () => service.AdventureDelete(1),
            () => service.GetAdventurerPreviews(),
            () => service.GetAdventurer(1),
            () => service.SaveAdventurer(new Adventurer("A") { Id = 1 }),
            () => service.AdventurerCreate(SaveSamples.FullAdventurer()),
            () => service.AdventurerDelete(1)
        };
        foreach (var operation in operations)
        {
            await Assert.ThrowsAsync<UnsupportedSaveDatabaseVersionException>(operation);
        }

        Assert.Equal(before, File.ReadAllBytes(store.Path!));
        Assert.Equal(new[] { "2d6-saves.db" }, Files());

        // Content does not depend on the save database
        Assert.NotEmpty((await service.GetCreatures()).ToList());
    }

    [Fact]
    public void AFileThatIsNotADatabase_IsReportedAndKept()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
        var bytes = Enumerable.Repeat((byte)'x', 4096).ToArray();
        File.WriteAllBytes(store.Path!, bytes);

        Assert.Throws<SqliteException>(SaveDatabase.AtPath(store.Path!).Initialize);

        Assert.Equal(bytes, File.ReadAllBytes(store.Path!));
    }

    [Fact]
    public void AnInMemoryDatabase_IsUpgradedWithoutABackupFile()
    {
        using var memory = SaveStore.InMemory();
        new SaveDatabase(memory.ConnectionString).Initialize();

        new SaveDatabase(memory.ConnectionString, WithVersion2()).Initialize();

        Assert.Equal(2L, memory.Scalar<long>("PRAGMA user_version"));
    }

    [Theory]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=saves;Mode=Memory")]
    [InlineData("Data Source=")]
    public void ADatabaseThatEachConnectionWouldGetAnew_IsRejected(string connectionString)
    {
        Assert.Throws<ArgumentException>(() => new SaveDatabase(connectionString));
    }
}

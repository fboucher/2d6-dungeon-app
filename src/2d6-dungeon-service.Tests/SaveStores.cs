using c5m._2d6Dungeon;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace _2d6_dungeon_service.Tests;

/// <summary>A save database for one test, removed when disposed: in memory or in a temporary file.</summary>
internal sealed class SaveStore : IDisposable
{
    private readonly SqliteConnection? keepAlive;
    private readonly string? directory;

    private SaveStore(string connectionString, SqliteConnection? keepAlive, string? directory, string? path)
    {
        ConnectionString = connectionString;
        Path = path;
        this.keepAlive = keepAlive;
        this.directory = directory;
    }

    public string ConnectionString { get; }

    /// <summary>The database file; null in memory.</summary>
    public string? Path { get; }

    /// <summary>A shared in-memory database that lives as long as the connection held here.</summary>
    public static SaveStore InMemory()
    {
        var connectionString = $"Data Source=saves-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        var keepAlive = new SqliteConnection(connectionString);
        keepAlive.Open();

        return new SaveStore(connectionString, keepAlive, null, null);
    }

    public static SaveStore TempFile()
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"2d6-tests-{Guid.NewGuid():N}");
        var path = System.IO.Path.Combine(directory, "2d6-saves.db");

        return new SaveStore($"Data Source={path};Pooling=False", null, directory, path);
    }

    /// <summary>A new provider on this database, as after an app restart.</summary>
    public SqliteD6Service CreateService() =>
        new(Path is null ? new SaveDatabase(ConnectionString) : SaveDatabase.AtPath(Path), NullLogger<SqliteD6Service>.Instance);

    public SqliteConnection Connect()
    {
        if (Path is not null)
            Directory.CreateDirectory(directory!);

        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    public int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Connect();
        using var command = Command(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    public T Scalar<T>(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Connect();
        using var command = Command(connection, sql, parameters);
        return (T)command.ExecuteScalar()!;
    }

    /// <summary>The columns of one row by name.</summary>
    public Dictionary<string, object> Row(string table, int id)
    {
        using var connection = Connect();
        using var command = Command(connection, $"SELECT * FROM {table} WHERE id = $id", new (string, object)[] { ("$id", id) });
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read(), $"No row {id} in {table}.");

        return Enumerable.Range(0, reader.FieldCount).ToDictionary(reader.GetName, reader.GetValue);
    }

    public int AddAdventurer(AdventurerDTO row) => (int)Scalar<long>(
        "INSERT INTO adventurers (name, level, xp, serialiazedObj) VALUES ($name, $level, $xp, $blob) RETURNING id",
        ("$name", row.name), ("$level", row.level), ("$xp", row.xp), ("$blob", row.serialiazedObj));

    public int AddAdventure(AdventureDTO row) => (int)Scalar<long>(
        """
        INSERT INTO adventures (name, adventurer_id, level, last_saved_datetime, serialiazedObj)
        VALUES ($name, $adventurerId, $level, $savedAt, $blob) RETURNING id
        """,
        ("$name", row.name), ("$adventurerId", row.adventurer_id), ("$level", row.level),
        ("$savedAt", row.last_saved_datetime), ("$blob", row.serialiazedObj));

    public void Dispose()
    {
        keepAlive?.Dispose();

        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}

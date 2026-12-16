using Microsoft.Data.Sqlite;

namespace c5m._2d6Dungeon;

/// <summary>
/// The SQLite database holding the player saves, and nothing else: game content is never written to it. It is
/// created or upgraded on first use, according to PRAGMA user_version (docs/adr/0001-offline-data-storage.md,
/// "Versioning and upgrades"):
/// <list type="bullet">
/// <item>an empty file becomes the current version;</item>
/// <item>an older database is copied to {path}.v{version}.bak, then upgraded in one transaction;</item>
/// <item>a newer database is refused and left as it is.</item>
/// </list>
/// The database is never deleted or recreated. All members are synchronous.
/// </summary>
public sealed class SaveDatabase
{
    private readonly string connectionString;
    private readonly IReadOnlyList<SaveSchemaStep> steps;
    private readonly object gate = new();
    private volatile bool isUpToDate;

    /// <summary>
    /// For a connection string the host builds itself. An in-memory database must be shared
    /// ("Data Source=name;Mode=Memory;Cache=Shared") and exists only while the host holds a connection to it
    /// open: this class opens a new connection for each operation.
    /// </summary>
    /// <exception cref="ArgumentException">Each connection would get its own empty database.</exception>
    public SaveDatabase(string connectionString) : this(connectionString, SaveSchema.Steps)
    {
    }

    internal SaveDatabase(string connectionString, IReadOnlyList<SaveSchemaStep> steps)
    {
        var settings = new SqliteConnectionStringBuilder(connectionString);
        var isPrivate = settings.DataSource.Length == 0
                        || ((settings.DataSource == ":memory:" || settings.Mode == SqliteOpenMode.Memory)
                            && settings.Cache != SqliteCacheMode.Shared);
        if (isPrivate)
            throw new ArgumentException("The saves would be lost with each connection. Give a file, or a shared in-memory database.", nameof(connectionString));

        this.connectionString = settings.ConnectionString;
        this.steps = steps;
    }

    /// <summary>The database file at <paramref name="path"/>; the file and its directory are created when missing.</summary>
    public static SaveDatabase AtPath(string path) => new(ConnectionStringFor(path));

    internal static string ConnectionStringFor(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Without pooling the file is closed between operations, so it is a single complete file when idle.
        // The default rollback journal is kept for the same reason (platform backups copy the file).
        return new SqliteConnectionStringBuilder { DataSource = Path.GetFullPath(path), Pooling = false }.ConnectionString;
    }

    /// <summary>The schema version this build creates and reads.</summary>
    public int SchemaVersion => steps[^1].Version;

    /// <summary>
    /// Creates or upgrades the schema. Runs once; a failure leaves the database as it was and the next call
    /// tries again.
    /// </summary>
    /// <exception cref="UnsupportedSaveDatabaseVersionException">The database comes from a newer version of the app.</exception>
    public void Initialize()
    {
        if (isUpToDate)
            return;

        lock (gate)
        {
            if (isUpToDate)
                return;

            CreateDirectory();

            using var connection = OpenConnection();
            var version = ReadVersion(connection, transaction: null);
            if (version < SchemaVersion)
            {
                Upgrade(connection, version);
            }

            isUpToDate = true;
        }
    }

    /// <summary>A new connection to the initialized database. The caller disposes it.</summary>
    internal SqliteConnection Open()
    {
        Initialize();
        return OpenConnection();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void CreateDirectory()
    {
        var settings = new SqliteConnectionStringBuilder(connectionString);
        if (settings.Mode == SqliteOpenMode.Memory || settings.DataSource == ":memory:"
            || settings.DataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return;

        var directory = Path.GetDirectoryName(Path.GetFullPath(settings.DataSource));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>The stored version; refuses a newer one before anything is written.</summary>
    private int ReadVersion(SqliteConnection connection, SqliteTransaction? transaction)
    {
        var version = checked((int)Scalar(connection, transaction, "PRAGMA user_version;"));

        return version <= SchemaVersion
            ? version
            : throw new UnsupportedSaveDatabaseVersionException(version, SchemaVersion);
    }

    private void Upgrade(SqliteConnection connection, int version)
    {
        // A new, empty file has nothing to protect
        if (Scalar(connection, null, "SELECT COUNT(*) FROM sqlite_master;") > 0)
        {
            BackUp(connection, version);
        }

        // BeginTransaction takes the write lock at once; rolled back when disposed without a commit
        using var transaction = connection.BeginTransaction();

        // Read again now that no one else can write
        var current = ReadVersion(connection, transaction);
        foreach (var step in steps.Where(step => step.Version > current))
        {
            Execute(connection, transaction, step.Sql);
            Execute(connection, transaction, $"PRAGMA user_version = {step.Version:D};");
        }

        transaction.Commit();
    }

    /// <summary>
    /// Copies the database to {path}.v{version}.bak. The copy is written beside it first, so an interrupted
    /// backup never replaces a complete one. An in-memory database has no file and is not copied.
    /// </summary>
    private static void BackUp(SqliteConnection source, int version)
    {
        // The file SQLite opened; empty for an in-memory database
        var path = source.DataSource;
        if (!File.Exists(path))
            return;

        var backupPath = $"{path}.v{version}.bak";
        var partialPath = backupPath + ".tmp";
        File.Delete(partialPath);

        using (var target = new SqliteConnection(ConnectionStringFor(partialPath)))
        {
            target.Open();
            source.BackupDatabase(target);
        }

        File.Move(partialPath, backupPath, overwrite: true);
    }

    private static long Scalar(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}

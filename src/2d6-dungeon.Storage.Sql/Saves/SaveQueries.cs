using Microsoft.Data.Sqlite;

namespace c5m._2d6Dungeon;

/// <summary>The hand-written statements on the two save tables. All synchronous.</summary>
internal static class SaveQueries
{
    #region == Adventures =====

    public static int CountAdventures(SqliteConnection connection) =>
        checked((int)(long)Command(connection, null, "SELECT COUNT(*) FROM adventures;").ExecuteScalarAndDispose()!);

    /// <summary>Every adventure without its save blob, ordered by ID.</summary>
    public static List<AdventureDTO> AdventurePreviews(SqliteConnection connection)
    {
        using var command = Command(connection, null,
            "SELECT id, name, adventurer_id, level, last_saved_datetime FROM adventures ORDER BY id;");
        using var reader = command.ExecuteReader();

        var rows = new List<AdventureDTO>();
        while (reader.Read())
        {
            rows.Add(new AdventureDTO
            {
                id = reader.GetInt32(0),
                name = reader.GetString(1),
                adventurer_id = reader.GetInt32(2),
                level = reader.GetInt32(3),
                last_saved_datetime = reader.GetString(4)
            });
        }

        return rows;
    }

    public static AdventureDTO? FindAdventure(SqliteConnection connection, int id)
    {
        using var command = Command(connection, null,
            "SELECT id, name, adventurer_id, level, last_saved_datetime, serialiazedObj FROM adventures WHERE id = $id;",
            ("$id", id));
        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new AdventureDTO
            {
                id = reader.GetInt32(0),
                name = reader.GetString(1),
                adventurer_id = reader.GetInt32(2),
                level = reader.GetInt32(3),
                last_saved_datetime = reader.GetString(4),
                serialiazedObj = reader.GetString(5)
            }
            : null;
    }

    /// <summary>Adds a row holding only defaults and returns its new ID.</summary>
    public static int InsertEmptyAdventure(SqliteConnection connection, SqliteTransaction transaction) =>
        Insert(connection, transaction, "INSERT INTO adventures DEFAULT VALUES; SELECT last_insert_rowid();");

    /// <summary>Writes every column and the blob in one statement. False when there is no such row.</summary>
    public static bool UpdateAdventure(SqliteConnection connection, SqliteTransaction? transaction, int id, AdventureDTO row) =>
        Command(connection, transaction,
            """
            UPDATE adventures
               SET name = $name, adventurer_id = $adventurerId, level = $level,
                   last_saved_datetime = $savedAt, serialiazedObj = $blob
             WHERE id = $id;
            """,
            ("$id", id), ("$name", row.name), ("$adventurerId", row.adventurer_id), ("$level", row.level),
            ("$savedAt", row.last_saved_datetime), ("$blob", row.serialiazedObj)).ExecuteAndDispose() > 0;

    public static bool DeleteAdventure(SqliteConnection connection, int id) =>
        Command(connection, null, "DELETE FROM adventures WHERE id = $id;", ("$id", id)).ExecuteAndDispose() > 0;

    public static int CountAdventuresOf(SqliteConnection connection, SqliteTransaction transaction, int adventurerId) =>
        checked((int)(long)Command(connection, transaction,
            "SELECT COUNT(*) FROM adventures WHERE adventurer_id = $id;", ("$id", adventurerId)).ExecuteScalarAndDispose()!);

    #endregion



    #region == Adventurers =====

    /// <summary>Every adventurer without its save blob, ordered by ID.</summary>
    public static List<AdventurerDTO> AdventurerPreviews(SqliteConnection connection)
    {
        using var command = Command(connection, null, "SELECT id, name, xp, level FROM adventurers ORDER BY id;");
        using var reader = command.ExecuteReader();

        var rows = new List<AdventurerDTO>();
        while (reader.Read())
        {
            rows.Add(new AdventurerDTO
            {
                id = reader.GetInt32(0),
                name = reader.GetString(1),
                xp = reader.GetInt32(2),
                level = reader.GetInt32(3)
            });
        }

        return rows;
    }

    public static AdventurerDTO? FindAdventurer(SqliteConnection connection, SqliteTransaction? transaction, int id)
    {
        using var command = Command(connection, transaction,
            "SELECT id, name, level, xp, serialiazedObj FROM adventurers WHERE id = $id;", ("$id", id));
        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new AdventurerDTO
            {
                id = reader.GetInt32(0),
                name = reader.GetString(1),
                level = reader.GetInt32(2),
                xp = reader.GetInt32(3),
                serialiazedObj = reader.GetString(4)
            }
            : null;
    }

    /// <summary>Adds a row holding only defaults and returns its new ID.</summary>
    public static int InsertEmptyAdventurer(SqliteConnection connection, SqliteTransaction transaction) =>
        Insert(connection, transaction, "INSERT INTO adventurers DEFAULT VALUES; SELECT last_insert_rowid();");

    /// <summary>Writes every column and the blob in one statement. False when there is no such row.</summary>
    public static bool UpdateAdventurer(SqliteConnection connection, SqliteTransaction? transaction, int id, AdventurerDTO row) =>
        Command(connection, transaction,
            "UPDATE adventurers SET name = $name, level = $level, xp = $xp, serialiazedObj = $blob WHERE id = $id;",
            ("$id", id), ("$name", row.name), ("$level", row.level), ("$xp", row.xp),
            ("$blob", row.serialiazedObj)).ExecuteAndDispose() > 0;

    public static bool DeleteAdventurer(SqliteConnection connection, SqliteTransaction transaction, int id) =>
        Command(connection, transaction, "DELETE FROM adventurers WHERE id = $id;", ("$id", id)).ExecuteAndDispose() > 0;

    #endregion



    #region == Commands =====

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            // A name can be null on a live object although declared otherwise; the columns do not accept NULL
            command.Parameters.AddWithValue(name, value ?? string.Empty);
        }

        return command;
    }

    private static int ExecuteAndDispose(this SqliteCommand command)
    {
        using (command)
        {
            return command.ExecuteNonQuery();
        }
    }

    private static object? ExecuteScalarAndDispose(this SqliteCommand command)
    {
        using (command)
        {
            return command.ExecuteScalar();
        }
    }

    private static int Insert(SqliteConnection connection, SqliteTransaction transaction, string sql) =>
        checked((int)(long)Command(connection, transaction, sql).ExecuteScalarAndDispose()!);

    #endregion
}

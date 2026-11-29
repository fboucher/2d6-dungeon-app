using System.Globalization;
using c5m._2d6Dungeon;
using MySqlConnector;

namespace _2d6_dungeon_parity.Tests;

/// <summary>
/// ADR 0001, "MySQL parity test, mandatory": a MySQL 8.0 server that was empty before loading
/// database/scripts/1-schema.sql and 2-data.sql must hold exactly what <see cref="SqlContentReader"/> reads
/// from the embedded 2-data.sql: the same tables, columns, defaults, row counts and values, IDs included.
/// </summary>
public class MySqlParityTests
{
    private const string ConnectionVariable = "D6_PARITY_MYSQL";
    private const string Database = "db2d6";

    /// <summary>The tables of 1-schema.sql that hold player data, not content.</summary>
    private static readonly string[] SaveTables = { "adventurers", "adventures" };

    private static readonly IReadOnlyDictionary<string, ContentTable> Reader =
        SqlContentReader.Read(GameContent.ReadEmbeddedSql());

    public static TheoryData<string> ContentTables => new(ContentSchema.Tables.Select(table => table.Name));

    private static async Task<MySqlConnection> ConnectAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            $"Set {ConnectionVariable} to the connection string of a MySQL 8.0 server loaded with database/scripts.");

        var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Runs a query and returns each row as its values by column name, NULL as null.</summary>
    private static async Task<List<Dictionary<string, object?>>> QueryAsync(string sql, params (string, object)[] parameters)
    {
        await using var connection = await ConnectAsync();
        await using var command = new MySqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync())
        {
            rows.Add(Enumerable.Range(0, reader.FieldCount).ToDictionary(
                reader.GetName,
                i => reader.IsDBNull(i) ? null : reader.GetValue(i),
                StringComparer.Ordinal));
        }

        return rows;
    }

    [Fact]
    public async Task TheServer_IsMySql80()
    {
        var row = Assert.Single(await QueryAsync("SELECT VERSION() AS version"));

        Assert.StartsWith("8.0.", (string)row["version"]!);
    }

    [Fact]
    public async Task TheSchema_HoldsTheContentTablesTheReaderKnows_AndNoOther()
    {
        var tables = await QueryAsync(
            "SELECT TABLE_NAME AS name FROM information_schema.TABLES WHERE TABLE_SCHEMA = @schema",
            ("@schema", Database));

        Assert.Equal(
            ContentSchema.Tables.Select(t => t.Name).Concat(SaveTables).Order(StringComparer.Ordinal),
            tables.Select(t => (string)t["name"]!).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(ContentTables))]
    public async Task Columns_AndDefaults_MatchTheReader(string table)
    {
        var columns = await QueryAsync(
            """
            SELECT COLUMN_NAME AS name, DATA_TYPE AS type, COLUMN_DEFAULT AS defaultValue,
                   IS_NULLABLE AS nullable, EXTRA AS extra
              FROM information_schema.COLUMNS
             WHERE TABLE_SCHEMA = @schema AND TABLE_NAME = @table
            """,
            ("@schema", Database), ("@table", table));
        var definition = Reader[table].Definition;

        var expected = definition.Columns.Select(column => Describe(
            column.Name,
            column.Type switch { ContentType.Integer => "int", ContentType.Boolean => "tinyint", _ => "varchar" },
            column.Default switch { null => null, bool flag => flag ? "1" : "0", var value => Convert.ToString(value, CultureInfo.InvariantCulture) },
            column.Nullable,
            definition.AutoIncrement && column.Name == ContentSchema.IdColumn));

        var actual = columns.Select(column => Describe(
            (string)column["name"]!,
            (string)column["type"]!,
            (string?)column["defaultValue"],
            (string)column["nullable"]! == "YES",
            ((string)column["extra"]!).Contains("auto_increment")));

        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(ContentTables))]
    public async Task EveryRow_MatchesTheReader(string table)
    {
        var stored = await QueryAsync($"SELECT * FROM {Database}.{table} ORDER BY id");
        var read = Reader[table].Rows;
        var columns = Reader[table].Definition.Columns.Select(c => c.Name).ToList();

        Assert.NotEmpty(read);
        Assert.True(read.Count == stored.Count, $"{table}: the reader has {read.Count} rows, MySQL {stored.Count}.");

        var differences = new List<string>();
        for (var i = 0; i < read.Count; i++)
        {
            Assert.Equal(columns.Count, stored[i].Count);
            foreach (var column in columns)
            {
                var expected = read[i][column];
                var actual = stored[i][column];
                if (!Equals(expected, actual))
                {
                    differences.Add($"{table} row {i + 1} (reader id {read[i].Id}) {column}: reader {Show(expected)}, MySQL {Show(actual)}");
                }
            }
        }

        Assert.True(differences.Count == 0, string.Join('\n', differences));
    }

    private static string Describe(string name, string type, string? defaultValue, bool nullable, bool autoIncrement) =>
        $"{name} {type} default={Show(defaultValue)} nullable={nullable} autoIncrement={autoIncrement}";

    /// <summary>A value with its type, so 1, "1" and true differ in the output as they do in the comparison.</summary>
    private static string Show(object? value) => value is null ? "NULL" : $"{value.GetType().Name} '{value}'";
}

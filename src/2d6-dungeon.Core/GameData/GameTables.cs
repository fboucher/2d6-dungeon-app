using c5m._2d6Dungeon.domain;

namespace c5m._2d6Dungeon;

/// <summary>
/// The roll tables shipped inside this assembly (data/*.csv, embedded as GameData/tables/{code}.csv).
/// Table codes are case-sensitive and match meta_table.code.
/// </summary>
public static class GameTables
{
    private const string ResourcePrefix = "GameData/tables/";
    private const string ResourceSuffix = ".csv";

    /// <summary>Codes of every embedded table.</summary>
    public static IReadOnlyList<string> GetTableCodes() =>
        typeof(GameTables).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                           && name.EndsWith(ResourceSuffix, StringComparison.Ordinal))
            .Select(name => name[ResourcePrefix.Length..^ResourceSuffix.Length])
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Reads an embedded table, or returns null when there is no table with that code (or it is empty).</summary>
    public static async Task<SimpleTable2D6?> ReadAsync(string tableCode)
    {
        await using var stream = typeof(GameTables).Assembly
            .GetManifestResourceStream($"{ResourcePrefix}{tableCode}{ResourceSuffix}");

        return stream is null ? null : await ReadAsync(tableCode, stream);
    }

    /// <summary>
    /// Reads a pipe-delimited table: a header line, then one row per line where the first column is the roll
    /// and the second the description. Returns null for an empty stream.
    /// </summary>
    public static async Task<SimpleTable2D6?> ReadAsync(string tableCode, Stream stream)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);

        var headerLine = await reader.ReadLineAsync();
        if (headerLine is null)
        {
            return null;
        }

        var rows = new List<SimpleTable2D6Row>();
        while (await reader.ReadLineAsync() is { } line)
        {
            var columns = line.Split('|');
            rows.Add(new SimpleTable2D6Row
            {
                Roll = columns[0],
                Description = columns[1].Trim('"')
            });
        }

        return new SimpleTable2D6
        {
            TableCode = tableCode,
            Headers = headerLine.Split('|').Select(h => h.Trim()).ToArray(),
            Rows = rows
        };
    }
}

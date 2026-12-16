namespace c5m._2d6Dungeon;

/// <summary>The rows of one content table, ordered by ID.</summary>
public sealed record ContentTable(ContentTableDefinition Definition, IReadOnlyList<ContentRow> Rows);

/// <summary>
/// One content row with a value for every column of its table: an <see cref="int"/>, a <see cref="bool"/>,
/// a <see cref="string"/> or null, according to the column type.
/// </summary>
public sealed class ContentRow
{
    private readonly IReadOnlyDictionary<string, object?> values;

    internal ContentRow(int id, IReadOnlyDictionary<string, object?> values)
    {
        Id = id;
        this.values = values;
    }

    public int Id { get; }

    /// <exception cref="KeyNotFoundException">The table has no such column.</exception>
    public object? this[string column] => values[column];

    public string? Text(string column) => (string?)values[column];

    public int? Integer(string column) => (int?)values[column];

    public bool? Boolean(string column) => (bool?)values[column];
}

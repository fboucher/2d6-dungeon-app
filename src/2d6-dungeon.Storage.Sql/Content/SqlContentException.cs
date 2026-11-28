namespace c5m._2d6Dungeon;

/// <summary>The content script holds something <see cref="SqlContentReader"/> does not accept.</summary>
public sealed class SqlContentException : FormatException
{
    public SqlContentException(int line, string problem)
        : base($"Content SQL, line {line}: {problem}")
    {
        Line = line;
    }

    /// <summary>Line of the script, starting at 1.</summary>
    public int Line { get; }
}

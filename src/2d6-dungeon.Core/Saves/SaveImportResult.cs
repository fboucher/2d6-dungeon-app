namespace c5m._2d6Dungeon;

/// <summary>What an import did. On failure the provider has removed what it created, except <see cref="LeftBehind"/>.</summary>
public sealed class SaveImportResult
{
    /// <summary>True when every record was created.</summary>
    public bool Succeeded { get; init; }

    /// <summary>Why the import failed, ready to show to the player. Empty on success.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>New adventurer row IDs, in the order of <see cref="SaveBundle.Adventurers"/>. Empty on failure.</summary>
    public IReadOnlyList<int> AdventurerIds { get; init; } = Array.Empty<int>();

    /// <summary>New adventure row IDs, in the order of <see cref="SaveBundle.Adventures"/>. Empty on failure.</summary>
    public IReadOnlyList<int> AdventureIds { get; init; } = Array.Empty<int>();

    /// <summary>
    /// Rows created by a failed import that could not be removed (a provider without transactions, such as the
    /// web one). Describes each row, for example "adventurer 12". Empty when nothing is left.
    /// </summary>
    public IReadOnlyList<string> LeftBehind { get; init; } = Array.Empty<string>();

    public static SaveImportResult Success(IReadOnlyList<int> adventurerIds, IReadOnlyList<int> adventureIds) =>
        new() { Succeeded = true, AdventurerIds = adventurerIds, AdventureIds = adventureIds };

    public static SaveImportResult Failure(string error, IReadOnlyList<string>? leftBehind = null) =>
        new() { Succeeded = false, Error = error, LeftBehind = leftBehind ?? Array.Empty<string>() };
}

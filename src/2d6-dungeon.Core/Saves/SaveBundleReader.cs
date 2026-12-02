namespace c5m._2d6Dungeon;

/// <summary>
/// Reads and validates a 2d6-dungeon-save file (docs/adr/0001-offline-data-storage.md, "Compatibility with web saves").
/// Everything is checked before the caller writes anything. No game rules are checked.
/// </summary>
public static class SaveBundleReader
{
    /// <summary>Largest file accepted, in bytes.</summary>
    public const int MaxFileBytes = 20 * 1024 * 1024;

    /// <exception cref="SaveFileException">The file is not a valid save file; the message ends with "Nothing was imported."</exception>
    public static SaveBundle Read(ReadOnlyMemory<byte> file) => throw new NotImplementedException();

    /// <inheritdoc cref="Read(ReadOnlyMemory{byte})"/>
    /// <remarks>Stops reading once the size limit is passed.</remarks>
    public static Task<SaveBundle> ReadAsync(Stream stream, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}

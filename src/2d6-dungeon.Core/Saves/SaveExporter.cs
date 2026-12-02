namespace c5m._2d6Dungeon;

/// <summary>A save file ready to be written to disk or downloaded.</summary>
public sealed record SaveExportFile(string FileName, byte[] Bytes, int AdventurerCount, int AdventureCount)
{
    public const string ContentType = "application/json";
}

/// <summary>Builds 2d6-dungeon-save files from any <see cref="ID6Service"/>, so web and offline share one path.</summary>
public static class SaveExporter
{
    /// <summary>One adventure together with its adventurer.</summary>
    /// <exception cref="SaveFileException">A save cannot be read.</exception>
    public static Task<SaveExportFile> ExportAdventureAsync(ID6Service service, int adventureId) =>
        throw new NotImplementedException();

    /// <summary>One adventurer, as the app loads it.</summary>
    /// <exception cref="SaveFileException">The save cannot be read.</exception>
    public static Task<SaveExportFile> ExportAdventurerAsync(ID6Service service, int adventurerId) =>
        throw new NotImplementedException();

    /// <summary>Every adventurer and adventure (a backup). Stops, naming it, at the first save that cannot be read.</summary>
    /// <exception cref="SaveFileException">A save cannot be read.</exception>
    public static Task<SaveExportFile> ExportAllAsync(ID6Service service) => throw new NotImplementedException();
}

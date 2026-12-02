namespace c5m._2d6Dungeon;

/// <summary>
/// Writes a validated <see cref="SaveBundle"/> to a provider's storage (docs/adr/0001-offline-data-storage.md,
/// "Import write path"). It never applies game rules and always creates new records: adventurers first, then
/// adventures, with the new IDs in the rows, in the save data and in each adventure's embedded adventurer.
/// It does not go through <see cref="ID6Service.AdventurerCreate"/> or <see cref="ID6Service.AdventureSave"/>.
/// A storage failure is reported in the result, not thrown.
/// </summary>
public interface ISaveImporter
{
    Task<SaveImportResult> ImportAsync(SaveBundle bundle);
}

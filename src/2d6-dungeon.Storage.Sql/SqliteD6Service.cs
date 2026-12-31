using System.Text.Json;
using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.Game;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace c5m._2d6Dungeon;

/// <summary>
/// The offline <see cref="ID6Service"/>: game content from this assembly, saves in a <see cref="SaveDatabase"/>.
/// It follows the provider behaviour table of docs/adr/0001-offline-data-storage.md.
/// SQLite has no asynchronous I/O, so every operation runs on the thread pool. Objects passed in are encoded
/// before the call returns (the UI may keep changing them) and receive their new ID back on the caller's context.
/// </summary>
public class SqliteD6Service : ID6Service, ISaveImporter
{

    #region == Service =====
    private readonly SaveDatabase saves;
    private readonly ILogger<SqliteD6Service> logger;

    public SqliteD6Service(SaveDatabase saves, ILogger<SqliteD6Service> logger)
    {
        this.saves = saves;
        this.logger = logger;
    }

    /// <summary>
    /// Creates or upgrades the save database. Optional, the first save operation does it too; call it at start
    /// to report a database the app cannot open.
    /// </summary>
    /// <exception cref="UnsupportedSaveDatabaseVersionException">The database comes from a newer version of the app.</exception>
    public Task InitializeAsync() => Task.Run(saves.Initialize);
    #endregion

    #region == Adventure =====

    public Task<int> GetSaveGameCount() => WithSaves(SaveQueries.CountAdventures);

    public Task<AdventureDTOList?> GetAdventurePreviews() =>
        WithSaves<AdventureDTOList?>(connection => new AdventureDTOList { value = SaveQueries.AdventurePreviews(connection) });

    public Task<Adventure> GetAdventure(int id) => WithSaves(connection =>
    {
        var row = SaveQueries.FindAdventure(connection, id)
                  ?? throw new InvalidOperationException($"There is no adventure with ID {id}.");

        var loadedGame = new Adventure(row);

        RestoreLostMembers(connection, loadedGame.Adventurer, row.adventurer_id);

        return loadedGame;
    });

    public async Task<Adventure> AdventureSave(Adventure game)
    {
        if (game.Id == 0)
        {
            // The new ID goes into the blob, so a copy is completed in the background and the caller's object after
            var copy = SaveCodec.DecodeAdventure(SaveCodec.Encode(game));
            game.Id = await WithSaves(connection => CreateAdventure(connection, copy));
        }
        else
        {
            var id = game.Id;
            var row = ToRow(game);
            await WithSaves(connection => SaveQueries.UpdateAdventure(connection, null, id, row)
                ? true
                : throw new InvalidOperationException($"There is no adventure with ID {id} to save."));
        }

        return game;
    }

    public Task<bool> AdventureDelete(int id) =>
        id <= 0 ? Task.FromResult(false) : WithSaves(connection => SaveQueries.DeleteAdventure(connection, id));

    private static int CreateAdventure(SqliteConnection connection, Adventure game)
    {
        using var transaction = connection.BeginTransaction();

        game.Id = SaveQueries.InsertEmptyAdventure(connection, transaction);
        SaveQueries.UpdateAdventure(connection, transaction, game.Id, ToRow(game));

        transaction.Commit();
        return game.Id;
    }

    private static AdventureDTO ToRow(Adventure game) => new(game) { last_saved_datetime = SaveTimestamp.Now() };

    #endregion



    #region == Adventurer =====

    public Task<Adventurer> GetAdventurer(int id) => WithSaves(connection =>
    {
        var row = SaveQueries.FindAdventurer(connection, null, id)
                  ?? throw new InvalidOperationException($"There is no adventurer with ID {id}.");

        return Adventurer.FromDto(row);
    });

    public Task<AdventurerDTOList?> GetAdventurerPreviews() =>
        WithSaves<AdventurerDTOList?>(connection => new AdventurerDTOList { value = SaveQueries.AdventurerPreviews(connection) });

    public Task<bool> SaveAdventurer(Adventurer player)
    {
        var id = player.Id;
        var row = new AdventurerDTO(player);

        return WithSaves(connection => SaveQueries.UpdateAdventurer(connection, null, id, row));
    }

    public async Task<int> AdventurerCreate(Adventurer player)
    {
        var errors = player.GetCreationErrors();
        if (errors.Count > 0)
            throw new ArgumentException("Adventurer is not valid: " + string.Join(" ", errors), nameof(player));

        var copy = SaveCodec.DecodeAdventurer(SaveCodec.Encode(player));
        player.Id = await WithSaves(connection =>
        {
            using var transaction = connection.BeginTransaction();

            copy.Id = SaveQueries.InsertEmptyAdventurer(connection, transaction);
            SaveQueries.UpdateAdventurer(connection, transaction, copy.Id, new AdventurerDTO(copy));

            transaction.Commit();
            return copy.Id;
        });

        return player.Id;
    }

    public Task<bool> AdventurerDelete(int id) => WithSaves(connection =>
    {
        // The check and the delete share one write transaction, so no adventure can be linked in between
        using var transaction = connection.BeginTransaction();

        var adventurer = SaveQueries.FindAdventurer(connection, transaction, id);
        if (adventurer is null)
        {
            logger.LogWarning("Adventurer with ID {AdventurerId} not found", id);
            return false;
        }

        var adventuresUsingThisAdventurer = SaveQueries.CountAdventuresOf(connection, transaction, id);
        if (adventuresUsingThisAdventurer > 0)
        {
            logger.LogWarning("Cannot delete adventurer '{Name}' (ID: {AdventurerId}) - it is used in {Count} adventure(s)",
                adventurer.name, id, adventuresUsingThisAdventurer);
            return false;
        }

        SaveQueries.DeleteAdventurer(connection, transaction, id);
        transaction.Commit();

        logger.LogInformation("Adventurer '{Name}' (ID: {AdventurerId}) has been successfully deleted", adventurer.name, id);
        return true;
    });

    private void RestoreLostMembers(SqliteConnection connection, Adventurer? player, int adventurerId)
    {
        if (player is null || adventurerId <= 0 || !AdventurerLoadRules.MayHaveLostMembers(player))
            return;

        var row = SaveQueries.FindAdventurer(connection, null, adventurerId);
        if (row is null || string.IsNullOrEmpty(row.serialiazedObj))
            return;

        try
        {
            AdventurerLoadRules.RestoreLostMembers(player, SaveCodec.DecodeAdventurer(row.serialiazedObj));
        }
        catch (Exception ex) when (ex is FormatException or JsonException or UnsupportedSaveVersionException)
        {
            // The adventure itself loaded; an unreadable adventurer row only means nothing is restored.
            logger.LogWarning(ex, "Adventurer {AdventurerId} could not be read; the adventure is loaded without repair", adventurerId);
        }
    }

    #endregion



    #region == Import =====

    /// <summary>
    /// Creates every record of the bundle as new, in one transaction: all or nothing. It does not use
    /// <see cref="AdventurerCreate"/> or <see cref="AdventureSave"/> (docs/adr/0001-offline-data-storage.md, "Import write path").
    /// Row IDs may skip after a failed import (AUTOINCREMENT).
    /// </summary>
    public async Task<SaveImportResult> ImportAsync(SaveBundle bundle)
    {
        try
        {
            return await WithSaves(connection => Import(connection, bundle));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "A save import failed and was rolled back");
            return SaveImportResult.Failure($"The saves could not be written to the device ({ex.Message}). Nothing was imported.");
        }
    }

    private static SaveImportResult Import(SqliteConnection connection, SaveBundle bundle)
    {
        using var transaction = connection.BeginTransaction();

        var adventurerIds = new List<int>();
        var newIdOf = new Dictionary<int, int>();
        foreach (var entry in bundle.Adventurers)
        {
            // A copy, so the bundle is left as it was read
            var copy = SaveCodec.DecodeAdventurer(SaveCodec.Encode(entry.Character));
            copy.Id = SaveQueries.InsertEmptyAdventurer(connection, transaction);
            SaveQueries.UpdateAdventurer(connection, transaction, copy.Id, new AdventurerDTO(copy));

            adventurerIds.Add(copy.Id);
            newIdOf[entry.Ref] = copy.Id;
        }

        var adventureIds = new List<int>();
        foreach (var entry in bundle.Adventures)
        {
            var copy = SaveCodec.DecodeAdventure(SaveCodec.Encode(entry.Game));
            copy.Adventurer.Id = newIdOf[entry.AdventurerRef];
            copy.Id = SaveQueries.InsertEmptyAdventure(connection, transaction);
            SaveQueries.UpdateAdventure(connection, transaction, copy.Id,
                new AdventureDTO(copy) { last_saved_datetime = entry.LastSavedDateTime });

            adventureIds.Add(copy.Id);
        }

        transaction.Commit();
        return SaveImportResult.Success(adventurerIds, adventureIds);
    }

    #endregion



    #region == Game content =====

    public Task<IQueryable<Creature>> GetCreatures() => FromContent(content => content.GetCreatures().AsQueryable());

    public Task<Room> RollRoom(int roll, string size) => FromContent(content => content.RollRoom(roll, size));

    public Task<WeaponList> GetWeapons() => FromContent(content => new WeaponList { value = content.GetWeapons() });

    public Task<WeaponManoeuvreList?> GetWeaponManoeuvreList(int weaponId, int level) =>
        FromContent<WeaponManoeuvreList?>(content => new WeaponManoeuvreList { value = content.GetWeaponManoeuvres(weaponId, level) });

    public Task<WeaponManoeuvreList?> GetInitialWeaponManoeuvres(int weaponId) =>
        FromContent<WeaponManoeuvreList?>(content => new WeaponManoeuvreList { value = content.GetInitialWeaponManoeuvres(weaponId) });

    public Task<ArmourPieceList> GetArmourPieces() =>
        FromContent(content => new ArmourPieceList { value = content.GetArmourPieces() });

    public Task<ArmourPieceList> GetInitialArmourPieces() =>
        FromContent(content => new ArmourPieceList { value = content.GetInitialArmourPieces() });

    public Task<MagicScrollList> GetMagicScrolls() =>
        FromContent(content => new MagicScrollList { value = content.GetMagicScrolls() });

    public Task<MagicScrollList> GetInitialMagicScrolls() =>
        FromContent(content => new MagicScrollList { value = content.GetInitialMagicScrolls() });

    public Task<MagicPotion> GetInitialMagicPotion() => FromContent(content => content.GetInitialMagicPotion());

    public Task<List<MagicPotion>> GetMagicPotions() => FromContent(content => content.GetMagicPotions());

    public Task<MetaTablesList> GetMetaTables() =>
        FromContent(content => new MetaTablesList { Value = content.GetMetaTables() });

    public Task<SimpleTable2D6?> GetTableData(string tableCode) => Task.Run(async () =>
    {
        try
        {
            var table = await GameTables.ReadAsync(tableCode);

            if (table is null)
            {
                logger.LogError("No table data found for: {TableCode}", tableCode);
            }

            return table;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reading table {TableCode}", tableCode);
            return null;
        }
    });

    #endregion



    #region == Background work =====

    /// <summary>Runs <paramref name="work"/> on the thread pool with its own connection to the save database.</summary>
    private Task<T> WithSaves<T>(Func<SqliteConnection, T> work) => Task.Run(() =>
    {
        using var connection = saves.Open();
        return work(connection);
    });

    /// <summary>Content is read from the assembly on first use, so that happens off the caller's thread too.</summary>
    private static Task<T> FromContent<T>(Func<GameContent, T> query) => Task.Run(() => query(GameContent.Embedded));

    #endregion
}

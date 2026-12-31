using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.Game;
using Microsoft.Extensions.Logging;

namespace c5m._2d6Dungeon;

public class D6Service : ID6Service, ISaveImporter
{

    #region == Sercice =====
    private readonly HttpClient httpClient;
    private readonly ILogger<D6Service> logger;
    private readonly JsonSerializerOptions options;
    public D6Service(HttpClient httpClient, ILogger<D6Service> logger)
    {
        options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        this.httpClient = httpClient;
        this.logger = logger;
    }
    #endregion

    #region == Adventure =====

    public async Task<int> GetSaveGameCount()
    {
        var games = await GetAdventurePreviews();
        return games!.value.Count;
    }

    public async Task<AdventureDTOList?> GetAdventurePreviews()
    {
        var rows = await GetAllPages<AdventureDTO>("api/adventure", "$select=id,name,adventurer_id,level,last_saved_datetime");
        return new AdventureDTOList { value = rows };
    }

    public async Task<Adventure> GetAdventure(int id)
    {
        var result = await httpClient.GetFromJsonAsync<AdventureDTOList>($"api/adventure/id/{id.ToString()}");
        var adventurePrev = result!.value.First<AdventureDTO>();

        Adventure loadedGame = new Adventure(adventurePrev);

        await RestoreLostMembers(loadedGame.Adventurer, adventurePrev.adventurer_id);

        return loadedGame;
    }

    private async Task<int> AdventureCreate(Adventure game)
    {
        AdventureDTO draftSavedGame = new AdventureDTO();
        draftSavedGame.name = game.Name;
        draftSavedGame.adventurer_id = game.Adventurer.Id;
        draftSavedGame.last_saved_datetime = SaveTimestamp.Now();

        var response = await httpClient.PostAsJsonAsync<AdventureDTO>($"api/adventure", draftSavedGame);
        var status = response.EnsureSuccessStatusCode();

        if (!status.IsSuccessStatusCode)
            throw new Exception("Problem Saving the Game");
        
        var returnedList = await response.Content.ReadFromJsonAsync<AdventureDTOList>();
        return returnedList!.value.First<AdventureDTO>().id;
    }

    public async Task<Adventure> AdventureSave(Adventure game)
    {
        if(game.Id == 0){
            game.Id = await AdventureCreate(game);
        }

        var serializedGame = new AdventureDTO(game);
        serializedGame.last_saved_datetime = SaveTimestamp.Now();

        var response = await httpClient.PutAsJsonAsync<AdventureDTO>($"api/adventure/id/{game.Id.ToString()}", serializedGame);
        var status = response.EnsureSuccessStatusCode();

        if (!status.IsSuccessStatusCode)
            Console.WriteLine($"Problem while saving: code {status.StatusCode}");
        
        return game;
    }
    
    public async Task<bool> AdventureDelete(int id)
    {
        if (id <= 0)
            return false;

        return await Delete($"api/adventure/id/{id.ToString()}");
    }

    #endregion

    

    #region == Adventurer =====
    public async Task<Adventurer> GetAdventurer(int id)
    {
        var result = await httpClient.GetFromJsonAsync<AdventurerDTOList>($"api/adventurer/id/{id.ToString()}");
        var adventurerPrev = result!.value.First<AdventurerDTO>();

        return Adventurer.FromDto(adventurerPrev);
    }

    public async Task<AdventurerDTOList?> GetAdventurerPreviews()
    {
        var rows = await GetAllPages<AdventurerDTO>("api/adventurer", "$select=id,name,xp,level");
        return new AdventurerDTOList { value = rows };
    }

    public async Task<bool> SaveAdventurer(Adventurer player)
    {
        var dbPlayer = new AdventurerDTO(player);

        var response = await httpClient.PutAsJsonAsync<AdventurerDTO>($"api/adventurer/id/{player.Id.ToString()}", dbPlayer);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return false;

        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task<int> AdventurerCreate(Adventurer player)
    {
        var errors = player.GetCreationErrors();
        if (errors.Count > 0)
            throw new ArgumentException("Adventurer is not valid: " + string.Join(" ", errors), nameof(player));

        // The blob holds the row ID, which only the insert assigns: insert without a blob, then write it.
        var draft = new AdventurerDTO { name = player.Name, level = player.Level, xp = player.XP };

        var response = await httpClient.PostAsJsonAsync<AdventurerDTO>($"api/adventurer", draft);
        response.EnsureSuccessStatusCode();

        var returnedList = await response.Content.ReadFromJsonAsync<AdventurerDTOList>();
        var newId = returnedList!.value.First<AdventurerDTO>().id;

        var previousId = player.Id;
        player.Id = newId;
        try
        {
            if (!await SaveAdventurer(player))
                throw new InvalidOperationException($"Adventurer {newId} disappeared before it could be saved.");
        }
        catch
        {
            player.Id = previousId;
            await RemoveIncompleteAdventurer(newId);
            throw;
        }

        return newId;
    }

    /// <summary>
    /// Data API Builder has no transaction across requests, so a row whose blob could not be written is deleted.
    /// A failure here is only logged: the caller gets the original error.
    /// </summary>
    private async Task RemoveIncompleteAdventurer(int id)
    {
        try
        {
            await Delete($"api/adventurer/id/{id.ToString()}");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Adventurer {AdventurerId} was created without its save data and could not be removed", id);
        }
    }
    
    public async Task<bool> AdventurerDelete(int id)
    {
        // First, check the adventurer exists and get its name
        var adventurer = await FindAdventurerRow(id);
        if (adventurer == null)
        {
            logger.LogWarning($"Adventurer with ID {id} not found");
            return false;
        }

        // Check if this adventurer is used in any adventures (every page of them)
        var adventures = await GetAdventurePreviews();
        var adventuresUsingThisAdventurer = adventures!.value.Count(a => a.adventurer_id == id);

        if (adventuresUsingThisAdventurer > 0)
        {
            logger.LogWarning($"Cannot delete adventurer '{adventurer.name}' (ID: {id}) - it is used in {adventuresUsingThisAdventurer} adventure(s)");
            return false;
        }

        // If no adventures reference this adventurer, proceed with deletion
        if (!await Delete($"api/adventurer/id/{id.ToString()}"))
        {
            logger.LogWarning($"Adventurer with ID {id} not found");
            return false;
        }

        logger.LogInformation($"Adventurer '{adventurer.name}' (ID: {id}) has been successfully deleted");
        return true;
    }

    /// <summary>The stored row, or null when there is none with that ID.</summary>
    private async Task<AdventurerDTO?> FindAdventurerRow(int id)
    {
        using var response = await httpClient.GetAsync($"api/adventurer/id/{id.ToString()}");
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AdventurerDTOList>();
        return result?.value.FirstOrDefault();
    }

    private async Task RestoreLostMembers(Adventurer? player, int adventurerId)
    {
        if (player is null || adventurerId <= 0 || !AdventurerLoadRules.MayHaveLostMembers(player))
            return;

        var row = await FindAdventurerRow(adventurerId);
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
    /// Creates every record of the bundle as new, adventurers first. It does not use <see cref="AdventurerCreate"/> or
    /// <see cref="AdventureSave"/> (docs/adr/0001-offline-data-storage.md, "Import write path"). Not atomic: Data API Builder
    /// has no transaction across requests, so on failure the rows this import created are deleted, adventures first,
    /// and any that cannot be deleted are reported in <see cref="SaveImportResult.LeftBehind"/>.
    /// </summary>
    public async Task<SaveImportResult> ImportAsync(SaveBundle bundle)
    {
        var createdAdventurers = new List<int>();
        var createdAdventures = new List<int>();
        try
        {
            var newIdOf = new Dictionary<int, int>();
            foreach (var entry in bundle.Adventurers)
            {
                // A copy, so the bundle is left as it was read
                var copy = SaveCodec.DecodeAdventurer(SaveCodec.Encode(entry.Character));
                var draft = new AdventurerDTO { name = copy.Name ?? string.Empty, level = copy.Level, xp = copy.XP };
                using (var response = await httpClient.PostAsJsonAsync("api/adventurer", draft))
                {
                    response.EnsureSuccessStatusCode();
                    var list = await response.Content.ReadFromJsonAsync<AdventurerDTOList>();
                    copy.Id = NewId(list?.value.FirstOrDefault()?.id);
                }

                createdAdventurers.Add(copy.Id);
                newIdOf[entry.Ref] = copy.Id;

                await PutRow($"api/adventurer/id/{copy.Id}", new AdventurerDTO(copy));
            }

            foreach (var entry in bundle.Adventures)
            {
                var copy = SaveCodec.DecodeAdventure(SaveCodec.Encode(entry.Game));
                copy.Adventurer.Id = newIdOf[entry.AdventurerRef];
                var row = new AdventureDTO(copy) { last_saved_datetime = entry.LastSavedDateTime };

                var draft = new AdventureDTO
                {
                    name = row.name,
                    adventurer_id = row.adventurer_id,
                    level = row.level,
                    last_saved_datetime = row.last_saved_datetime
                };
                using (var response = await httpClient.PostAsJsonAsync("api/adventure", draft))
                {
                    response.EnsureSuccessStatusCode();
                    var list = await response.Content.ReadFromJsonAsync<AdventureDTOList>();
                    copy.Id = NewId(list?.value.FirstOrDefault()?.id);
                }

                createdAdventures.Add(copy.Id);

                // The blob holds the row ID, which only the insert assigns
                row.serialiazedObj = SaveCodec.Encode(copy);
                await PutRow($"api/adventure/id/{copy.Id}", row);
            }

            return SaveImportResult.Success(createdAdventurers, createdAdventures);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "A save import failed; removing the rows it created");
            var leftBehind = new List<string>();
            await RemoveCreated("adventure", createdAdventures, leftBehind);
            await RemoveCreated("adventurer", createdAdventurers, leftBehind);

            var error = $"The saves could not be written to the server ({ex.Message}).";
            error += leftBehind.Count == 0
                ? " Nothing was imported."
                : $" Some of what was created could not be removed: {string.Join(", ", leftBehind)}.";
            return SaveImportResult.Failure(error, leftBehind);
        }
    }

    private static int NewId(int? id) =>
        id is > 0 ? id.Value : throw new InvalidOperationException("The server did not return the new ID.");

    private async Task PutRow<T>(string request, T row) where T : class
    {
        using var response = await httpClient.PutAsJsonAsync(request, row);
        response.EnsureSuccessStatusCode();
    }

    private async Task RemoveCreated(string kind, List<int> ids, List<string> leftBehind)
    {
        // Newest first
        for (var i = ids.Count - 1; i >= 0; i--)
        {
            try
            {
                await Delete($"api/{kind}/id/{ids[i]}");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The {Kind} {Id} created by a failed import could not be removed", kind, ids[i]);
                leftBehind.Add($"{kind} {ids[i]}");
            }
        }
    }

    #endregion



    #region == Adventurer Options =====

    //public async Task<List<Weapon>> GetWeapons(){}


    #endregion



    #region == Creature Options =====

    public async Task<IQueryable<Creature>> GetCreatures()
    {

        var result = await httpClient.GetFromJsonAsync<CreatureList>("api/creature", options);
        return result!.value.AsQueryable();
    }


    #endregion
    

    
    #region == Rooms =====

    public async Task<Room> GetRoom(int id)
    {
        var result = await httpClient.GetFromJsonAsync<RoomList>($"api/room/id/{id.ToString()}");
        var room = result!.value.First<Room>();

        return room;
    }

    public async Task<Room> RollRoom(int roll, string size)
    {
        // ex: http://localhost:5000/api/room/?$filter=roll eq 2 and size eq 'small'
        var result = await httpClient.GetFromJsonAsync<RoomList>($"api/room/?$filter=roll eq {roll.ToString()} and size eq '{size}'");
        var room = result!.value.First<Room>();

        return room;
    }

    #endregion


    
    #region == WeaponManoeuvre =====

    public async Task<WeaponList> GetWeapons()
    {
        logger.LogTrace(@"httpClient URL: {0}", httpClient.BaseAddress);
        var result = await httpClient.GetFromJsonAsync<WeaponList>("api/weapon", options);
        // var weapons = result.value.GroupBy(w => new {w.weapon})
        //                 .Select(w => w.First().weapon)
        //                 .ToList();
        // return weapons;
        return result ?? new WeaponList();
    }


    public async Task<WeaponManoeuvreList?> GetWeaponManoeuvreList(int weaponId, int level)
    {
        var q = $"api/weapon_manoeuvre?$filter=level eq {level} and weapon_id eq {weaponId}";
        return await httpClient.GetFromJsonAsync<WeaponManoeuvreList>(q, options);
    }

    public async Task<WeaponManoeuvreList?> GetInitialWeaponManoeuvres(int weaponId)
    {
        var q = $"api/weapon_manoeuvre?$filter=weapon_id eq {weaponId} and is_initial eq true";
        return await httpClient.GetFromJsonAsync<WeaponManoeuvreList>(q, options);
    }

    #endregion



    #region == ArmourPiece =====

    public async Task<ArmourPieceList> GetArmourPieces()
    {
        var result = await httpClient.GetFromJsonAsync<ArmourPieceList>("api/armour_piece", options);
        return result ?? new ArmourPieceList();
    }

    public async Task<ArmourPieceList> GetInitialArmourPieces()
    {
        var q = $"api/armour_piece?$filter=is_initial eq true";
        var result = await httpClient.GetFromJsonAsync<ArmourPieceList>(q, options);
        return result ?? new ArmourPieceList();
    }

    #endregion


    
    #region == MagicScroll =====

    public async Task<MagicScrollList> GetMagicScrolls()
    {
        var result = await httpClient.GetFromJsonAsync<MagicScrollList>("api/magic_scroll", options);
        return result ?? new MagicScrollList();
    }

    public async Task<MagicScrollList> GetInitialMagicScrolls()
    {
        var q = $"api/magic_scroll?$filter=is_initial eq true";
        var result = await httpClient.GetFromJsonAsync<MagicScrollList>(q, options);
        return result ?? new MagicScrollList();
    }

    #endregion

    

    #region == MagicPotion =====


    public async Task<MagicPotion> GetInitialMagicPotion()
    {
        var q = $"api/magic_potion?$filter=potion_type eq 'HEALING'";
        var result = await httpClient.GetFromJsonAsync<MagicPotionlList>(q);
        return result!.value.First<MagicPotion>();
    }

    public async Task<List<MagicPotion>> GetMagicPotions()
    {
        var result = await httpClient.GetFromJsonAsync<MagicPotionlList>("api/magic_potion");
        return result!.value;
    }

    #endregion


    #region == Meta Tables =====


    public async Task<MetaTablesList> GetMetaTables()
    {
        var result = await httpClient.GetFromJsonAsync<MetaTablesList>("api/meta_table", options);
        return result ?? new MetaTablesList();
    }

    public async Task<SimpleTable2D6?> GetTableData(string tableCode)
    {
        try
        {
            var table = await GameTables.ReadAsync(tableCode);

            if (table is null)
            {
                logger.LogError($"No table data found for: {tableCode}");
            }

            return table;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, $"Error reading table {tableCode}");
            return null;
        }
    }

    #endregion



    #region == Data API Builder =====

    /// <summary>One page of a Data API Builder list response.</summary>
    private sealed class Page<T>
    {
        public List<T> value { get; set; } = new List<T>();
        public string? nextLink { get; set; }
    }

    /// <summary>Reads every row of a list: Data API Builder returns at most 100 per response by default.</summary>
    private async Task<List<T>> GetAllPages<T>(string path, string query)
    {
        var rows = new List<T>();
        string? request = $"{path}?{query}";

        while (request is not null)
        {
            var page = await httpClient.GetFromJsonAsync<Page<T>>(request)
                       ?? throw new InvalidOperationException($"Empty response from {path}.");
            rows.AddRange(page.value);
            request = NextPageRequest(path, page.nextLink);
        }

        return rows;
    }

    /// <summary>
    /// Keeps only the query of the next-page link, so every page goes through the configured base address
    /// (service discovery) whatever host name Data API Builder puts in the link.
    /// </summary>
    private static string? NextPageRequest(string path, string? nextLink)
    {
        if (string.IsNullOrEmpty(nextLink))
            return null;

        var queryStart = nextLink.IndexOf('?');
        if (queryStart < 0)
            throw new InvalidOperationException($"Unexpected next page link from {path}: {nextLink}");

        return path + nextLink[queryStart..];
    }

    /// <summary>Deletes a row. False when there is no such row; throws on any other failure.</summary>
    private async Task<bool> Delete(string request)
    {
        using var response = await httpClient.DeleteAsync(request);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return false;

        response.EnsureSuccessStatusCode();
        return true;
    }

    #endregion
}

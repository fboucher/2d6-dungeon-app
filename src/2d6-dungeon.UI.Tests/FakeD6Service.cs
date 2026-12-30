using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.Game;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// Adventures and adventurers made up from their ID. Loading an adventure can be held back; only
/// what the pages under test ask for is answered.
/// </summary>
internal sealed class FakeD6Service : ID6Service
{
    private readonly Dictionary<int, TaskCompletionSource> held = new();

    public List<int> LoadedAdventures { get; } = [];

    public List<(int Id, string Notes)> SavedAdventures { get; } = [];

    /// <summary>What loading an adventure of this ID throws, in place of answering it.</summary>
    public Dictionary<int, Exception> FailingAdventures { get; } = new();

    public static string NotesOf(int adventureId) => $"notes of {adventureId}";

    public static string AdventurerName(int adventurerId) => $"Hero {adventurerId}";

    /// <summary>The column of the rooms of an adventure, which tells its drawings apart.</summary>
    public static int RoomColumn(int adventureId) => adventureId * 10;

    public TaskCompletionSource HoldAdventure(int id) => held[id] = new TaskCompletionSource();

    public async Task<Adventure> GetAdventure(int id)
    {
        LoadedAdventures.Add(id);

        if (held.TryGetValue(id, out var gate))
        {
            await gate.Task;
        }

        if (FailingAdventures.TryGetValue(id, out var failure))
        {
            throw failure;
        }

        var adventure = new Adventure { Id = id, Notes = NotesOf(id) };
        adventure.Adventurer = await GetAdventurer(id);

        // Two rooms, so that drawing the map takes more than one step.
        for (var row = 0; row < 2; row++)
        {
            adventure.Dungeon.AddRoom(new MappedRoom
            {
                Id = row + 1, CoordX = RoomColumn(id), CoordY = row * 8, Width = 4, Height = 4,
                YouAreHere = row == 0, Exits = new Dictionary<Direction, Exit>(),
            });
        }

        return adventure;
    }

    /// <summary>What saving an adventure throws while set, in place of writing it.</summary>
    public Exception? SaveFailure { get; set; }

    public Task<Adventure> AdventureSave(Adventure game)
    {
        if (SaveFailure is not null)
        {
            return Task.FromException<Adventure>(SaveFailure);
        }

        SavedAdventures.Add((game.Id, game.Notes));
        return Task.FromResult(game);
    }

    public Task<Adventurer> GetAdventurer(int id) =>
        Task.FromResult(new Adventurer(AdventurerName(id)) { Id = id });

    /// <summary>What the lists of saves hold; empty unless a test fills them.</summary>
    public List<AdventurerDTO> AdventurerRows { get; } = [];

    public List<AdventureDTO> AdventureRows { get; } = [];

    public int AdventurePreviewLoads { get; private set; }

    public Task<AdventurerDTOList?> GetAdventurerPreviews() =>
        Task.FromResult<AdventurerDTOList?>(new AdventurerDTOList { value = [.. AdventurerRows] });

    public Task<AdventureDTOList?> GetAdventurePreviews()
    {
        AdventurePreviewLoads++;
        return Task.FromResult<AdventureDTOList?>(new AdventureDTOList { value = [.. AdventureRows] });
    }

    public Task<IQueryable<Creature>> GetCreatures() =>
        Task.FromResult(Enumerable.Empty<Creature>().AsQueryable());

    public Task<MetaTablesList> GetMetaTables() => Task.FromResult(new MetaTablesList());

    public Task<int> GetSaveGameCount() => throw new NotSupportedException();
    public Task<bool> AdventureDelete(int id) => throw new NotSupportedException();
    public Task<bool> SaveAdventurer(Adventurer player) => throw new NotSupportedException();
    public Task<int> AdventurerCreate(Adventurer player) => throw new NotSupportedException();
    public Task<bool> AdventurerDelete(int id) => throw new NotSupportedException();
    public Task<Room> RollRoom(int roll, string size) => throw new NotSupportedException();
    public Task<WeaponList> GetWeapons() => throw new NotSupportedException();
    public Task<WeaponManoeuvreList?> GetWeaponManoeuvreList(int weaponId, int level) => throw new NotSupportedException();
    public Task<WeaponManoeuvreList?> GetInitialWeaponManoeuvres(int weaponId) => throw new NotSupportedException();
    public Task<ArmourPieceList> GetArmourPieces() => throw new NotSupportedException();
    public Task<ArmourPieceList> GetInitialArmourPieces() => throw new NotSupportedException();
    public Task<MagicScrollList> GetMagicScrolls() => throw new NotSupportedException();
    public Task<MagicScrollList> GetInitialMagicScrolls() => throw new NotSupportedException();
    public Task<MagicPotion> GetInitialMagicPotion() => throw new NotSupportedException();
    public Task<List<MagicPotion>> GetMagicPotions() => throw new NotSupportedException();
    public Task<SimpleTable2D6?> GetTableData(string tableCode) => throw new NotSupportedException();
}

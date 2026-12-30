namespace c5m._2d6Dungeon;

using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.Game;

public interface ID6Service
{
    // Adventure
    Task<int> GetSaveGameCount();
    Task<AdventureDTOList?> GetAdventurePreviews();
    Task<Adventure> GetAdventure(int id);
    Task<Adventure> AdventureSave(Adventure game);
    Task<bool> AdventureDelete(int id);

    // Adventurer
    Task<AdventurerDTOList?> GetAdventurerPreviews();
    Task<Adventurer> GetAdventurer(int id);
    Task<bool> SaveAdventurer(Adventurer player);
    Task<int> AdventurerCreate(Adventurer player);
    Task<bool> AdventurerDelete(int id);
    
    // Creature
    Task<IQueryable<Creature>> GetCreatures();


    // Room
    Task<Room> RollRoom(int roll, string size);

    // WeaponManoeuvre
    Task<WeaponList> GetWeapons();
    Task<WeaponManoeuvreList?> GetWeaponManoeuvreList(int weaponId, int level);
    Task<WeaponManoeuvreList?> GetInitialWeaponManoeuvres(int weaponId);

     // ArmourPieces
    Task<ArmourPieceList> GetArmourPieces();
    Task<ArmourPieceList> GetInitialArmourPieces();


    // MagicScroll
    Task<MagicScrollList> GetMagicScrolls();
    Task<MagicScrollList> GetInitialMagicScrolls();

    // MagicPotion
    Task<MagicPotion> GetInitialMagicPotion();
    Task<List<MagicPotion>> GetMagicPotions();

    // MetaTables
    Task<MetaTablesList> GetMetaTables();

    Task<SimpleTable2D6?> GetTableData(string tableCode);
}

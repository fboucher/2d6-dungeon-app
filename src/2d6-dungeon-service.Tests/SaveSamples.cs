using System.Text;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

namespace _2d6_dungeon_service.Tests;

/// <summary>Data shared by the save format, loading rule and storage provider tests.</summary>
internal static class SaveSamples
{
    /// <summary>An adventurer with every saved member set to something other than the constructor default.</summary>
    public static Adventurer FullAdventurer() => new Adventurer("Full Hero")
    {
        Id = 12,
        Level = 3,
        HealthPoints = 11,
        MaxHealthPoints = 16,
        XP = 250,
        Shift = 4,
        Discipline = 3,
        Precision = 2,
        Weapon = new Weapon { Id = 2, Name = "Dagger" },
        AppliedRunes = 2,
        WeaponManoeuvres = new() { new WeaponManoeuvre { Id = 4, Level = 1, WeaponId = 2, DiceSet = "3-3", Description = "Stab", Modifier = "+1" } },
        ArmourPieces = new() { new ArmourPiece { Id = 3, Name = "Cap", DiceSet = "1-1", Modifier = "-1" } },
        MagicScrolls = new() { new MagicScroll { Id = 1, ScrollType = "FIRE", Description = "Fireball", Duration = "1", Orbit = "2", DispelDoubles = "3", Cost = "4", Fail = "5", Modifier = "6", IsInitial = true } },
        LegendStatusLevelTracker = 1,
        MagicPotions = new() { new MagicPotion { Id = 1, PotionType = "HEALING", Modifier = "Heal up to 10 Health Points", Duration = "1", Cost = "2" } },
        Bloodied = 2,
        Fever = true,
        Soaked = 3,
        Pneumonia = true,
        Coins = new Coins { GoldCoins = 5, SilverCoins = 6, CupperCoins = 7 },
        Treasures = "gem",
        LiberatedPrisoners = 1,
        SideQuests = "quest",
        LargeAndHeavyItems = new() { "anvil" },
        SmallItems = "ring",
        AdditionalNotes = "note",
        LootLockup = "vault",
        NarrativeMoments = new() { ["first"] = "moment" },
        FavorOfTheGods = new FavorOfTheGods { Grakada = 1, Intuneric = 2, Maduva = 3, Murataynie = 4, Nevazator = 5, Radacina = 6 },
        Rations = 7
    };

    public static string Blob(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    public static string Json(string blob) => Encoding.UTF8.GetString(Convert.FromBase64String(blob));

    /// <summary>A save blob written by the web app before the Core library existed.</summary>
    public static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)).Trim();
}

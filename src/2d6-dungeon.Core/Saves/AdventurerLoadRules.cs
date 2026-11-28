using c5m._2d6Dungeon.Game;

namespace c5m._2d6Dungeon;

/// <summary>
/// What is applied to an adventurer after it is decoded (docs/adr/0001-offline-data-storage.md, "Loading rules").
/// A member absent from a save already keeps the value set by the <see cref="Adventurer()"/> constructor.
/// </summary>
public static class AdventurerLoadRules
{
    /// <summary>
    /// For the adventurer embedded in an adventure, the live character sheet: only replaces missing containers
    /// and drops empty entries. No game value changes; 0 rations is a valid state and is never refilled.
    /// </summary>
    public static Adventurer ApplyEmbedded(Adventurer player)
    {
        // Older saves can hold null armour entries (#246); drop them so the sheet can render
        player.ArmourPieces = WithoutNulls(player.ArmourPieces);
        player.WeaponManoeuvres = WithoutNulls(player.WeaponManoeuvres);
        player.MagicScrolls = WithoutNulls(player.MagicScrolls);
        player.MagicPotions = WithoutNulls(player.MagicPotions);
        player.LargeAndHeavyItems ??= new List<string>();
        player.NarrativeMoments ??= new Dictionary<string, string>();
        player.Coins ??= new Coins();
        player.FavorOfTheGods ??= new FavorOfTheGods();

        return player;
    }

    /// <summary>
    /// For an adventurer loaded from its own row, the character as created: the embedded rules, plus
    /// the maximum Health Points and rations defaults.
    /// </summary>
    public static Adventurer ApplyStandalone(Adventurer player)
    {
        ApplyEmbedded(player);

        // Saves from before MaxHealthPoints existed get the default max, raised if their HP is already higher
        player.MaxHealthPoints = Math.Max(player.MaxHealthPoints, player.HealthPoints);
        if (player.Rations <= 0)
        {
            player.Rations = 3;
        }

        return player;
    }

    /// <summary>True when <see cref="RestoreLostMembers"/> could change the adventurer, so the linked row is worth reading.</summary>
    public static bool MayHaveLostMembers(Adventurer embedded) => embedded.Weapon is null || embedded.AppliedRunes == 0;

    /// <summary>
    /// Adventures started while loading an adventurer dropped Weapon and AppliedRunes hold neither. Restores them
    /// from the adventurer row the adventure is linked to (by ID, never by name). Bloodied and Soaked were lost
    /// the same way but are not restored: 0 is a real value and they change during play.
    /// </summary>
    public static void RestoreLostMembers(Adventurer embedded, Adventurer linked)
    {
        embedded.Weapon ??= linked.Weapon;

        if (embedded.AppliedRunes == 0)
        {
            embedded.AppliedRunes = linked.AppliedRunes;
        }
    }

    private static List<T> WithoutNulls<T>(List<T>? items) where T : class =>
        items?.Where(item => item is not null).ToList() ?? new List<T>();
}

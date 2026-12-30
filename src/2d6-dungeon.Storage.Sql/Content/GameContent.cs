using System.Text;
using c5m._2d6Dungeon.domain;

namespace c5m._2d6Dungeon;

/// <summary>
/// The game content held in memory, queried the way the web app queries MySQL through Data API Builder:
/// rows ordered by ID and text compared without case. Every call returns new objects, because the UI edits
/// what it receives (for example a creature's health points).
/// </summary>
public sealed class GameContent
{
    private const string SqlResource = "GameData/2-data.sql";

    private static readonly Lazy<GameContent> embedded = new(() => new GameContent(SqlContentReader.Read(ReadEmbeddedSql())));

    private readonly IReadOnlyDictionary<string, ContentTable> tables;

    public GameContent(IReadOnlyDictionary<string, ContentTable> tables)
    {
        this.tables = tables;
    }

    /// <summary>The content shipped inside this assembly, read on first use.</summary>
    public static GameContent Embedded => embedded.Value;

    /// <summary>database/scripts/2-data.sql as embedded in this assembly.</summary>
    public static string ReadEmbeddedSql()
    {
        using var stream = typeof(GameContent).Assembly.GetManifestResourceStream(SqlResource)
                           ?? throw new InvalidOperationException($"The assembly does not hold {SqlResource}.");
        using var reader = new StreamReader(stream, new UTF8Encoding(false, throwOnInvalidBytes: true));

        return reader.ReadToEnd();
    }

    public List<MetaTables> GetMetaTables() => Rows("meta_table").Select(row => new MetaTables
    {
        Id = row.Id,
        Code = row.Text("code")!,
        Name = row.Text("name")!,
        Level = Number(row, "level")
    }).ToList();

    public List<ArmourPiece> GetArmourPieces() => Rows("armour_pieces").Select(ToArmourPiece).ToList();

    public List<ArmourPiece> GetInitialArmourPieces() => Rows("armour_pieces").Where(IsInitial).Select(ToArmourPiece).ToList();

    public List<MagicScroll> GetMagicScrolls() => Rows("magic_scrolls").Select(ToMagicScroll).ToList();

    public List<MagicScroll> GetInitialMagicScrolls() => Rows("magic_scrolls").Where(IsInitial).Select(ToMagicScroll).ToList();

    public List<MagicPotion> GetMagicPotions() => Rows("magic_potions").Select(ToMagicPotion).ToList();

    /// <exception cref="InvalidOperationException">There is no healing potion.</exception>
    public MagicPotion GetInitialMagicPotion() =>
        ToMagicPotion(Rows("magic_potions").First(row => SameText(row.Text("potion_type"), "HEALING")));

    /// <exception cref="InvalidOperationException">No room has that roll and size.</exception>
    public Room RollRoom(int roll, string size)
    {
        var match = Rows("rooms").FirstOrDefault(row => row.Integer("roll") == roll && SameText(row.Text("size"), size))
                    ?? throw new InvalidOperationException($"No {size} room for a roll of {roll}.");

        return new Room
        {
            id = match.Id,
            roll = Number(match, "roll"),
            level = Number(match, "level"),
            // Text columns can be NULL (encounter, for small and large rooms); the web app receives null too
            room_type = match.Text("room_type")!,
            description = match.Text("description")!,
            encounter = match.Text("encounter")!,
            exits = match.Text("exits")!,
            is_unique = Flag(match, "is_unique")
        };
    }

    public List<Weapon> GetWeapons() => Rows("weapons").Select(row => new Weapon
    {
        Id = row.Id,
        Name = row.Text("name")!
    }).ToList();

    public List<WeaponManoeuvre> GetWeaponManoeuvres(int weaponId, int level) => Rows("weapon_manoeuvres")
        .Where(row => row.Integer("weapon_id") == weaponId && row.Integer("level") == level)
        .Select(ToWeaponManoeuvre).ToList();

    public List<WeaponManoeuvre> GetInitialWeaponManoeuvres(int weaponId) => Rows("weapon_manoeuvres")
        .Where(row => row.Integer("weapon_id") == weaponId && IsInitial(row))
        .Select(ToWeaponManoeuvre).ToList();

    private static WeaponManoeuvre ToWeaponManoeuvre(ContentRow row) => new()
    {
        Id = row.Id,
        Level = Number(row, "level"),
        WeaponId = Number(row, "weapon_id"),
        DiceSet = row.Text("dice_set"),
        Description = row.Text("description"),
        Modifier = row.Text("modifier"),
        IsInitial = Flag(row, "is_initial")
    };

    public List<Creature> GetCreatures() => Rows("creatures").Select(row => new Creature
    {
        id = row.Id,
        name = row.Text("name")!,
        level = Number(row, "level"),
        creature_type = row.Text("creature_type")!,
        health_points = Number(row, "health_points"),
        experience = row.Integer("experience"),
        shift_points = row.Integer("shift_points"),
        treasure = row.Text("treasure"),
        interrupt1 = row.Text("interrupt1"),
        interrupt2 = row.Text("interrupt2"),
        manoeuvre1 = row.Text("manoeuvre1"),
        manoeuvre2 = row.Text("manoeuvre2"),
        description = row.Text("description"),
        prime_attack_rolls = row.Text("prime_attack_rolls"),
        mishap_attack_rolls = row.Text("mishap_attack_rolls")
    }).ToList();

    private static ArmourPiece ToArmourPiece(ContentRow row) => new()
    {
        Id = row.Id,
        Name = row.Text("name")!,
        DiceSet = row.Text("dice_set")!,
        Modifier = row.Text("modifier")
    };

    private static MagicScroll ToMagicScroll(ContentRow row) => new()
    {
        Id = row.Id,
        ScrollType = row.Text("scroll_type")!,
        Description = row.Text("description")!,
        Duration = row.Text("duration"),
        Orbit = row.Text("orbit"),
        DispelDoubles = row.Text("dispel_doubles"),
        Cost = row.Text("cost"),
        Fail = row.Text("fail"),
        Modifier = row.Text("modifier"),
        IsInitial = Flag(row, "is_initial")
    };

    private static MagicPotion ToMagicPotion(ContentRow row) => new()
    {
        Id = row.Id,
        PotionType = row.Text("potion_type")!,
        Modifier = row.Text("modifier"),
        Duration = row.Text("duration"),
        Cost = row.Text("cost")
    };

    private IReadOnlyList<ContentRow> Rows(string table) => tables[table].Rows;

    private static bool IsInitial(ContentRow row) => row.Boolean("is_initial") == true;

    private static bool SameText(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    /// <summary>A number the domain type cannot leave empty; the web app fails on a NULL here as well.</summary>
    private static int Number(ContentRow row, string column) =>
        row.Integer(column) ?? throw new InvalidOperationException($"Content row {row.Id} has no {column}.");

    private static bool Flag(ContentRow row, string column) =>
        row.Boolean(column) ?? throw new InvalidOperationException($"Content row {row.Id} has no {column}.");
}

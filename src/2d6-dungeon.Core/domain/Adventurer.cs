using System.Text.Json.Serialization;

namespace c5m._2d6Dungeon.Game;

public class Adventurer
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int Level { get; set; }
    public int HealthPoints { get; set; }
    public int MaxHealthPoints { get; set; }
    public int XP { get; set; }
    public int Shift { get; set; }
    public int Discipline { get; set; }
    public int Precision { get; set; }
    public Weapon? Weapon { get; set; }
    public int AppliedRunes { get; set; }
    public List<WeaponManoeuvre>? WeaponManoeuvres { get; set; }
    public List<ArmourPiece>? ArmourPieces { get; set; }
    public List<MagicScroll>? MagicScrolls { get; set; }
    public int LegendStatusLevelTracker { get; set; }
    public List<MagicPotion>? MagicPotions { get; set; }
    public int Bloodied { get; set; }
    public Boolean Fever { get; set; }
    public int Soaked { get; set; }
    public Boolean Pneumonia { get; set; }
    public Coins Coins { get; set; }
    public string? Treasures { get; set; }
    public int LiberatedPrisoners { get; set; }
    public string? SideQuests { get; set; }
    public List<string> LargeAndHeavyItems { get; set; }
    public string? SmallItems { get; set; }
    public string? AdditionalNotes { get; set; }
    public string? LootLockup { get; set; }
    public Dictionary<string, string> NarrativeMoments { get; set; }
    public FavorOfTheGods FavorOfTheGods { get; set; }
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int Rations { get; set; }

    public const int DefaultMaxHealthPoints = 10;

    public Adventurer()
    {
        Name = string.Empty;
        Level = 1;
        XP = 0;
        WeaponManoeuvres = new List<WeaponManoeuvre>();
        ArmourPieces = new List<ArmourPiece>();
        MagicScrolls = new List<MagicScroll>();
        MagicPotions = new List<MagicPotion>();
        LegendStatusLevelTracker = 0;
        Fever = false;
        Pneumonia = false;
        Coins = new Coins();
        Treasures = string.Empty;
        SideQuests = string.Empty;
        LiberatedPrisoners = 0;
        LargeAndHeavyItems = new List<string>();
        SmallItems = string.Empty;
        AdditionalNotes = string.Empty;
        LootLockup = string.Empty;
        NarrativeMoments = new Dictionary<string, string>();
        FavorOfTheGods = new FavorOfTheGods();

        //Values from Core Rules
        Shift = 2;
        Discipline = 1;
        Precision = 0;
        MaxHealthPoints = DefaultMaxHealthPoints;
        HealthPoints = MaxHealthPoints;
        Rations = 3;
    }
    
    public Adventurer(string name)
    {
        Name = name;
        Level = 1;
        XP = 0;
        WeaponManoeuvres = new List<WeaponManoeuvre>();
        ArmourPieces = new List<ArmourPiece>();
        MagicScrolls = new List<MagicScroll>();
        MagicPotions = new List<MagicPotion>();
        LegendStatusLevelTracker = 0;
        Fever = false;
        Pneumonia = false;
        Coins = new Coins();
        Treasures = string.Empty;
        SideQuests = string.Empty;
        LiberatedPrisoners = 0;
        LargeAndHeavyItems = new List<string>();
        SmallItems = string.Empty;
        AdditionalNotes = string.Empty;
        LootLockup = string.Empty;
        NarrativeMoments = new Dictionary<string, string>();
        FavorOfTheGods = new FavorOfTheGods();

        //Values from Core Rules
        Shift = 2;
        Discipline = 1;
        Precision = 0;
        MaxHealthPoints = DefaultMaxHealthPoints;
        HealthPoints = MaxHealthPoints;
        Rations = 3;
    }

    /// <summary>
    /// Loads an adventurer from its own row: every saved member is kept, then
    /// <see cref="AdventurerLoadRules.ApplyStandalone"/> is applied. <see cref="Id"/> is always the row's id, whatever
    /// the blob says (blobs written before #297 hold 0). A row without a save blob is built from its columns.
    /// </summary>
    public static Adventurer FromDto(AdventurerDTO row)
    {
        if (string.IsNullOrEmpty(row.serialiazedObj))
        {
            return new Adventurer { Id = row.id, Name = row.name, XP = row.xp, Level = row.level };
        }

        var player = AdventurerLoadRules.ApplyStandalone(SaveCodec.DecodeAdventurer(row.serialiazedObj));
        player.Id = row.id;
        return player;
    }

    /// <summary>
    /// Heals the adventurer by up to <paramref name="amount"/> Health Points without going over MaxHealthPoints.
    /// HP already above the maximum (e.g. from a "can exceed baseline" effect) is left unchanged.
    /// </summary>
    /// <returns>The number of Health Points actually recovered.</returns>
    public int Heal(int amount)
    {
        if (amount <= 0 || HealthPoints >= MaxHealthPoints)
        {
            return 0;
        }

        int previous = HealthPoints;
        HealthPoints = Math.Min(HealthPoints + amount, MaxHealthPoints);
        return HealthPoints - previous;
    }

    /// <summary>
    /// Applies the cost of waiting for a patrol at a locked door: either eat one ration to rest
    /// (heals up to 2 HP), or, without a ration, suffer 2 x Level HP damage.
    /// </summary>
    /// <param name="useRation">True when the player chose to use a ration.</param>
    /// <returns>What happened, decided once before the ration is taken.</returns>
    public PatrolWaitResult WaitForPatrol(bool useRation)
    {
        if (useRation && Rations >= 1)
        {
            Rations--;
            int healed = Heal(2);
            return new PatrolWaitResult(UsedRation: true, Healed: healed, Damage: 0);
        }

        int damage = 2 * Level;
        HealthPoints -= damage;
        return new PatrolWaitResult(UsedRation: false, Healed: 0, Damage: damage);
    }

    /// <summary>The Adventurer Levels Table row for the current level.</summary>
    [JsonIgnore]
    public AdventurerLevel LevelInfo => AdventurerLevels.Get(Level);

    /// <summary>How many manoeuvres the adventurer may hold at their current level.</summary>
    [JsonIgnore]
    public int ManoeuvreCount => LevelInfo.ManoeuvreCount;

    /// <summary>The highest manoeuvre level the adventurer may choose at their current level.</summary>
    [JsonIgnore]
    public int MaxManoeuvreLevel => LevelInfo.MaxManoeuvreLevel;

    /// <summary>
    /// True when the adventurer has reached the "XP to Level Up" of their current level
    /// and is not yet at the last level. XP is a running total and is never reset.
    /// </summary>
    [JsonIgnore]
    public bool CanLevelUp =>
        Level >= 1 && Level < AdventurerLevels.MaxLevel
        && LevelInfo.XpToLevelUp is int needed && XP >= needed;

    /// <summary>
    /// How many manoeuvres the adventurer must add at the next level-up to fill the
    /// table's manoeuvre count (for example 1 when going from level 5 to 6).
    /// </summary>
    [JsonIgnore]
    public int OpenManoeuvreSlotsAtNextLevel =>
        Level >= AdventurerLevels.MaxLevel
            ? 0
            : Math.Max(0, AdventurerLevels.Get(Level + 1).ManoeuvreCount - (WeaponManoeuvres?.Count ?? 0));

    /// <summary>
    /// Moves the adventurer up one level, following the Core Rules: gain 10 HP and 10 baseline HP,
    /// raise Shift, Discipline and Precision by the table's increase (so manual bonuses are kept),
    /// and optionally learn a manoeuvre, either into a free slot or in place of <paramref name="droppedManoeuvre"/>.
    /// Nothing changes when an argument is refused.
    /// </summary>
    /// <param name="newManoeuvre">A manoeuvre to learn, at most the new level's max manoeuvre level.</param>
    /// <param name="droppedManoeuvre">A known manoeuvre to give up for <paramref name="newManoeuvre"/>.</param>
    /// <exception cref="InvalidOperationException">The adventurer does not have enough XP, or is at the last level.</exception>
    /// <exception cref="ArgumentException">The manoeuvre choice breaks the rules.</exception>
    public LevelUpResult LevelUp(WeaponManoeuvre? newManoeuvre = null, WeaponManoeuvre? droppedManoeuvre = null)
    {
        if (!CanLevelUp)
            throw new InvalidOperationException("The adventurer cannot level up yet.");

        var from = LevelInfo;
        var to = AdventurerLevels.Get(Level + 1);
        WeaponManoeuvres ??= new List<WeaponManoeuvre>();

        WeaponManoeuvre? dropped = null;
        if (droppedManoeuvre is not null)
        {
            if (newManoeuvre is null)
                throw new ArgumentException("Choose the manoeuvre that replaces the one you drop.", nameof(newManoeuvre));
            dropped = WeaponManoeuvres.FirstOrDefault(m => ReferenceEquals(m, droppedManoeuvre))
                      ?? WeaponManoeuvres.FirstOrDefault(m => SameManoeuvre(m, droppedManoeuvre))
                      ?? throw new ArgumentException("The adventurer does not know that manoeuvre.", nameof(droppedManoeuvre));
        }

        if (newManoeuvre is not null)
        {
            if (newManoeuvre.Level > to.MaxManoeuvreLevel)
                throw new ArgumentException($"At level {to.Level} the highest manoeuvre level is {to.MaxManoeuvreLevel}.", nameof(newManoeuvre));
            if (WeaponManoeuvres.Any(m => SameManoeuvre(m, newManoeuvre)))
                throw new ArgumentException("The adventurer already knows that manoeuvre.", nameof(newManoeuvre));
            if (dropped is null && WeaponManoeuvres.Count >= to.ManoeuvreCount)
                throw new ArgumentException("No free manoeuvre slot: choose one to swap out.", nameof(droppedManoeuvre));
        }

        Shift += to.Shift - from.Shift;
        Discipline += to.Discipline - from.Discipline;
        Precision += to.Precision - from.Precision;
        MaxHealthPoints += AdventurerLevels.HpPerLevel;
        HealthPoints += AdventurerLevels.HpPerLevel;

        if (dropped is not null)
            WeaponManoeuvres.Remove(dropped);
        if (newManoeuvre is not null)
            WeaponManoeuvres.Add(newManoeuvre);

        Level = to.Level;
        return new LevelUpResult(from.Level, to.Level, to.Title, newManoeuvre, dropped);
    }

    // Older saves hold manoeuvres without an id, so fall back to the name when either id is missing.
    private static bool SameManoeuvre(WeaponManoeuvre a, WeaponManoeuvre b) =>
        a.Id != 0 && b.Id != 0
            ? a.Id == b.Id
            : string.Equals(a.Description, b.Description, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Checks that a new adventurer has everything the Core Rules require before it is saved:
    /// a name, a weapon, one or two manoeuvres, an armour piece and a magic scroll, with no empty entries.
    /// </summary>
    /// <returns>One message per problem found; empty when the adventurer is valid.</returns>
    public List<string> GetCreationErrors()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Name))
            errors.Add("Name is required.");

        if (Weapon is null)
            errors.Add("A weapon is required.");

        if (WeaponManoeuvres is null || WeaponManoeuvres.Count == 0 || WeaponManoeuvres.Any(m => m is null))
            errors.Add("Select one or two weapon manoeuvres.");
        else if (WeaponManoeuvres.Count > 2)
            errors.Add("A maximum of two weapon manoeuvres is allowed.");

        if (ArmourPieces is null || ArmourPieces.Count == 0 || ArmourPieces.Any(a => a is null))
            errors.Add("An armour piece is required.");

        if (MagicScrolls is null || MagicScrolls.Count == 0 || MagicScrolls.Any(s => s is null))
            errors.Add("A magic scroll is required.");

        return errors;
    }

}

namespace c5m._2d6Dungeon.Game;

/// <summary>
/// One row of the Adventurer Levels Table (Core Rules, page 10).
/// </summary>
/// <param name="Level">The adventurer level, 1 to 10.</param>
/// <param name="Title">The title for that level, such as "Raw" or "Master".</param>
/// <param name="ManoeuvreCount">How many manoeuvres the adventurer has at that level.</param>
/// <param name="MaxManoeuvreLevel">The highest manoeuvre level the adventurer may choose.</param>
/// <param name="XpToLevelUp">Total XP needed to reach the next level; null at the last level.</param>
/// <param name="Shift">Shift total at that level.</param>
/// <param name="Discipline">Discipline total at that level.</param>
/// <param name="Precision">Precision total at that level.</param>
/// <param name="HpBaseline">Baseline (maximum) HP at that level.</param>
public record AdventurerLevel(
    int Level,
    string Title,
    int ManoeuvreCount,
    int MaxManoeuvreLevel,
    int? XpToLevelUp,
    int Shift,
    int Discipline,
    int Precision,
    int HpBaseline);

/// <summary>
/// The Adventurer Levels Table from the Core Rules.
/// </summary>
public static class AdventurerLevels
{
    /// <summary>HP gained, and baseline HP added, at each level-up.</summary>
    public const int HpPerLevel = 10;

    public static IReadOnlyList<AdventurerLevel> All { get; } = new List<AdventurerLevel>
    {
        new(1, "Raw", 2, 1, 100, 2, 1, 0, 10),
        new(2, "Novice", 2, 1, 500, 2, 1, 1, 20),
        new(3, "Apprentice", 2, 1, 1000, 2, 2, 1, 30),
        new(4, "Skilful", 2, 2, 2000, 2, 2, 2, 40),
        new(5, "Experienced", 2, 2, 3000, 3, 3, 2, 50),
        new(6, "Adept", 3, 2, 5000, 3, 3, 3, 60),
        new(7, "Accomplished", 3, 2, 10000, 3, 3, 4, 70),
        new(8, "Expert", 3, 3, 15000, 3, 4, 4, 80),
        new(9, "Professional", 3, 3, 25000, 4, 4, 4, 90),
        new(10, "Master", 3, 3, null, 4, 5, 5, 100),
    };

    public static int MaxLevel => All.Count;

    /// <summary>
    /// Returns the row for <paramref name="level"/>, clamped to the table (a level below 1 reads as 1,
    /// above the last level as the last level), so a hand-edited level never throws.
    /// </summary>
    public static AdventurerLevel Get(int level) => All[Math.Clamp(level, 1, MaxLevel) - 1];
}

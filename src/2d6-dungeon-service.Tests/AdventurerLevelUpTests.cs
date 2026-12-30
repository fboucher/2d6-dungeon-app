using System;
using System.Collections.Generic;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using Xunit;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Level-up rules from the Core Rules (Adventurer Levels Table and "Levelling Up", page 10).
/// </summary>
public class AdventurerLevelUpTests
{
    private static WeaponManoeuvre Manoeuvre(int id, string name, int level = 1) =>
        new() { Id = id, WeaponId = 1, Level = level, Description = name, DiceSet = "1-2", Modifier = "6D" };

    private static Adventurer NewAdventurer(int level = 1, int xp = 0)
    {
        var a = new Adventurer("Hero") { XP = xp };
        a.WeaponManoeuvres = new List<WeaponManoeuvre> { Manoeuvre(1, "THRUST"), Manoeuvre(2, "INCISIVE CUT") };
        a.Level = level;
        var row = AdventurerLevels.Get(level);
        a.Shift = row.Shift; a.Discipline = row.Discipline; a.Precision = row.Precision;
        a.MaxHealthPoints = row.HpBaseline; a.HealthPoints = row.HpBaseline;
        return a;
    }

    [Fact]
    public void Table_MatchesTheRulebook()
    {
        Assert.Equal(10, AdventurerLevels.MaxLevel);
        Assert.Equal(new AdventurerLevel(7, "Accomplished", 3, 2, 10000, 3, 3, 4, 70), AdventurerLevels.Get(7));
        Assert.Null(AdventurerLevels.Get(10).XpToLevelUp);
        Assert.Equal("Raw", AdventurerLevels.Get(0).Title);
        Assert.Equal("Master", AdventurerLevels.Get(42).Title);
    }

    [Theory]
    [InlineData(1, 99, false)]
    [InlineData(1, 100, true)]
    [InlineData(6, 4999, false)]
    [InlineData(6, 5000, true)]
    [InlineData(10, 999999, false)]
    public void CanLevelUp_WhenXpReachesTheThreshold(int level, int xp, bool expected)
    {
        Assert.Equal(expected, NewAdventurer(level, xp).CanLevelUp);
    }

    [Fact]
    public void LevelUp_AddsHpAndTheTableIncrease_AndKeepsXp()
    {
        var a = NewAdventurer(1, 150);
        a.HealthPoints = 4;
        a.Discipline += 1; // a manual bonus is kept

        var result = a.LevelUp();

        Assert.Equal(2, a.Level);
        Assert.Equal(150, a.XP);
        Assert.Equal(14, a.HealthPoints);
        Assert.Equal(20, a.MaxHealthPoints);
        Assert.Equal(2, a.Shift);
        Assert.Equal(2, a.Discipline);
        Assert.Equal(1, a.Precision);
        Assert.Equal(new LevelUpResult(1, 2, "Novice", null, null), result);
        Assert.Equal("Hero reached level 2, Novice.", result.ToJournalText("Hero"));
    }

    [Fact]
    public void LevelUp_RefusedWithoutEnoughXp()
    {
        var a = NewAdventurer(1, 50);
        Assert.Throws<InvalidOperationException>(() => a.LevelUp());
        Assert.Equal(1, a.Level);
    }

    [Fact]
    public void LevelUp_ToSix_FillsTheThirdSlot()
    {
        var a = NewAdventurer(5, 3000);
        Assert.Equal(1, a.OpenManoeuvreSlotsAtNextLevel);

        var learned = Manoeuvre(3, "DISGUISED SWOOP", 2);
        var result = a.LevelUp(learned);

        Assert.Equal(3, a.WeaponManoeuvres!.Count);
        Assert.Contains(learned, a.WeaponManoeuvres);
        Assert.Equal("Hero reached level 6, Adept. Learned DISGUISED SWOOP.", result.ToJournalText("Hero"));
    }

    [Fact]
    public void LevelUp_SwapsOneManoeuvre()
    {
        var a = NewAdventurer(1, 100);
        var dropped = a.WeaponManoeuvres![0];
        var learned = Manoeuvre(3, "DISGUISED SWOOP");

        var result = a.LevelUp(learned, dropped);

        Assert.Equal(2, a.WeaponManoeuvres.Count);
        Assert.DoesNotContain(dropped, a.WeaponManoeuvres);
        Assert.Contains(learned, a.WeaponManoeuvres);
        Assert.Equal("Hero reached level 2, Novice. Swapped THRUST for DISGUISED SWOOP.", result.ToJournalText("Hero"));
    }

    [Fact]
    public void LevelUp_SwapMatchesSavedManoeuvreWithoutId()
    {
        var a = NewAdventurer(1, 100);
        a.WeaponManoeuvres![0] = new WeaponManoeuvre { Description = "THRUST" }; // as parsed from an old save
        a.LevelUp(Manoeuvre(3, "DISGUISED SWOOP"), Manoeuvre(1, "THRUST"));
        Assert.DoesNotContain(a.WeaponManoeuvres, m => m.Description == "THRUST");
    }

    [Fact]
    public void LevelUp_RefusesAManoeuvreAboveTheMaxLevel_AndChangesNothing()
    {
        var a = NewAdventurer(2, 500); // level 3 still allows only level 1 manoeuvres
        Assert.Throws<ArgumentException>(() => a.LevelUp(Manoeuvre(3, "BIG HIT", 2), a.WeaponManoeuvres![0]));
        Assert.Equal(2, a.Level);
        Assert.Equal(20, a.MaxHealthPoints);
        Assert.Equal(2, a.WeaponManoeuvres!.Count);
    }

    [Fact]
    public void LevelUp_RefusesAKnownManoeuvre_OrANewOneWithoutAFreeSlot()
    {
        var a = NewAdventurer(1, 100);
        Assert.Throws<ArgumentException>(() => a.LevelUp(Manoeuvre(2, "INCISIVE CUT"), a.WeaponManoeuvres![0]));
        Assert.Throws<ArgumentException>(() => a.LevelUp(Manoeuvre(3, "DISGUISED SWOOP")));
        Assert.Throws<ArgumentException>(() => a.LevelUp(null, a.WeaponManoeuvres![0]));
        Assert.Equal(1, a.Level);
    }

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(3, 2, 1)]
    [InlineData(4, 2, 2)]
    [InlineData(5, 2, 2)]
    [InlineData(6, 3, 2)]
    [InlineData(7, 3, 2)]
    [InlineData(8, 3, 3)]
    [InlineData(10, 3, 3)]
    public void ManoeuvreCount_And_MaxManoeuvreLevel_FollowTheTable(int level, int expectedCount, int expectedMaxLevel)
    {
        var a = NewAdventurer(level);
        Assert.Equal(expectedCount, a.ManoeuvreCount);
        Assert.Equal(expectedMaxLevel, a.MaxManoeuvreLevel);
    }

    [Fact]
    public void LevelInfo_IsNotWrittenToTheSave()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(NewAdventurer(1, 100));
        Assert.DoesNotContain("LevelInfo", json);
        Assert.DoesNotContain("CanLevelUp", json);
        Assert.DoesNotContain("OpenManoeuvreSlots", json);
        Assert.DoesNotContain("ManoeuvreCount", json);
        Assert.DoesNotContain("MaxManoeuvreLevel", json);
    }
}

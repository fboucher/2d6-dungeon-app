using System.Reflection;
using System.Text.Json;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// The two load paths of ADR 0001: standalone (an adventurer row) and embedded (the adventurer inside an
/// adventure, the live character sheet), plus the repair of members lost by the earlier load defect.
/// </summary>
public class LoadingRulesTests
{
    private static Adventurer LoadStandalone(Adventurer player) => Adventurer.FromDto(new AdventurerDTO(player) { id = player.Id });

    private static Adventurer LoadEmbedded(Adventurer player)
    {
        var adventure = new Adventure { Adventurer = player };
        return new Adventure(new AdventureDTO(adventure)).Adventurer;
    }

    private static Adventurer LoadStandaloneJson(string json) =>
        Adventurer.FromDto(new AdventurerDTO { serialiazedObj = SaveSamples.Blob(json) });

    private static Adventurer LoadEmbeddedJson(string adventurerJson) =>
        new Adventure(new AdventureDTO { serialiazedObj = SaveSamples.Blob($"{{\"Adventurer\":{adventurerJson}}}") }).Adventurer;

    [Fact]
    public void FullSample_SetsEveryMemberToANonDefaultValue()
    {
        // Fails when a member is added to Adventurer without being added to the sample used below
        var sample = SaveSamples.FullAdventurer();
        var defaults = new Adventurer();

        // Read-only members (such as LevelInfo or CanLevelUp) are worked out from the others and are not saved.
        foreach (var property in typeof(Adventurer).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
        {
            Assert.True(
                JsonSerializer.Serialize(property.GetValue(sample)) != JsonSerializer.Serialize(property.GetValue(defaults)),
                $"{property.Name} still has its default value in the sample.");
        }
    }

    [Fact]
    public void EveryMember_SurvivesAStandaloneRoundTrip()
    {
        var sample = SaveSamples.FullAdventurer();

        var loaded = LoadStandalone(LoadStandalone(sample));

        Assert.Equal(JsonSerializer.Serialize(sample), JsonSerializer.Serialize(loaded));
    }

    [Fact]
    public void EveryMember_SurvivesAnEmbeddedRoundTrip()
    {
        var sample = SaveSamples.FullAdventurer();

        var loaded = LoadEmbedded(LoadEmbedded(sample));

        Assert.Equal(JsonSerializer.Serialize(sample), JsonSerializer.Serialize(loaded));
    }

    [Fact]
    public void AdventurerPickedFromItsRow_KeepsWeaponRunesBloodiedAndSoakedInTheAdventure()
    {
        var picked = LoadStandalone(SaveSamples.FullAdventurer());

        var inAdventure = LoadEmbedded(picked);

        Assert.Equal("Dagger", inAdventure.Weapon?.Name);
        Assert.Equal(2, inAdventure.AppliedRunes);
        Assert.Equal(2, inAdventure.Bloodied);
        Assert.Equal(3, inAdventure.Soaked);
    }

    [Fact]
    public void ZeroRations_StayZeroAcrossEmbeddedRoundTrips()
    {
        var player = SaveSamples.FullAdventurer();
        player.Rations = 0;

        var first = LoadEmbedded(player);
        var second = LoadEmbedded(first);

        Assert.Equal(0, first.Rations);
        Assert.Equal(0, second.Rations);
    }

    [Theory]
    [InlineData("{\"Name\":\"A\",\"Rations\":0}")]
    [InlineData("{\"Name\":\"A\"}")]
    public void Standalone_WithZeroOrAbsentRations_LoadsThree(string json)
    {
        Assert.Equal(3, LoadStandaloneJson(json).Rations);
    }

    [Fact]
    public void Embedded_LeavesMaxHealthPointsAndRationsUnchanged()
    {
        var player = LoadEmbeddedJson("{\"HealthPoints\":25,\"MaxHealthPoints\":10,\"Rations\":0}");

        Assert.Equal(25, player.HealthPoints);
        Assert.Equal(10, player.MaxHealthPoints);
        Assert.Equal(0, player.Rations);
    }

    [Fact]
    public void AbsentMembers_KeepConstructorValuesOnBothPaths()
    {
        foreach (var player in new[] { LoadStandaloneJson("{}"), LoadEmbeddedJson("{}") })
        {
            Assert.Equal(3, player.Rations);
            Assert.Equal(10, player.MaxHealthPoints);
            Assert.Equal(2, player.Shift);
        }
    }

    private const string NullContainers =
        "{\"WeaponManoeuvres\":null,\"ArmourPieces\":null,\"MagicScrolls\":null,\"MagicPotions\":null," +
        "\"LargeAndHeavyItems\":null,\"NarrativeMoments\":null,\"Coins\":null,\"FavorOfTheGods\":null}";

    private const string NullEntries =
        "{\"WeaponManoeuvres\":[null,{\"Id\":1}],\"ArmourPieces\":[null,{\"Name\":\"Cap\"}]," +
        "\"MagicScrolls\":[null,{\"scroll_type\":\"A\",\"Description\":\"B\"}],\"MagicPotions\":[null,{\"potion_type\":\"A\"}]}";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullContainers_AreReplaced(bool embedded)
    {
        var player = embedded ? LoadEmbeddedJson(NullContainers) : LoadStandaloneJson(NullContainers);

        Assert.Empty(player.WeaponManoeuvres!);
        Assert.Empty(player.ArmourPieces!);
        Assert.Empty(player.MagicScrolls!);
        Assert.Empty(player.MagicPotions!);
        Assert.Empty(player.LargeAndHeavyItems);
        Assert.Empty(player.NarrativeMoments);
        Assert.NotNull(player.Coins);
        Assert.NotNull(player.FavorOfTheGods);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullEntries_AreRemoved(bool embedded)
    {
        var player = embedded ? LoadEmbeddedJson(NullEntries) : LoadStandaloneJson(NullEntries);

        Assert.NotNull(Assert.Single(player.WeaponManoeuvres!));
        Assert.NotNull(Assert.Single(player.ArmourPieces!));
        Assert.NotNull(Assert.Single(player.MagicScrolls!));
        Assert.NotNull(Assert.Single(player.MagicPotions!));
    }

    [Fact]
    public void RestoreLostMembers_FillsAMissingWeaponAndRunesOnly()
    {
        var embedded = new Adventurer("Live") { Bloodied = 0, Soaked = 0, Rations = 0 };
        var linked = SaveSamples.FullAdventurer();

        Assert.True(AdventurerLoadRules.MayHaveLostMembers(embedded));
        AdventurerLoadRules.RestoreLostMembers(embedded, linked);

        Assert.Equal("Dagger", embedded.Weapon?.Name);
        Assert.Equal(2, embedded.AppliedRunes);
        Assert.Equal(0, embedded.Bloodied);
        Assert.Equal(0, embedded.Soaked);
        Assert.Equal(0, embedded.Rations);
        Assert.Equal("Live", embedded.Name);
    }

    [Fact]
    public void RestoreLostMembers_NeverOverwritesExistingValues()
    {
        var embedded = new Adventurer("Live") { Weapon = new Weapon { Id = 1, Name = "Sword" }, AppliedRunes = 1 };

        Assert.False(AdventurerLoadRules.MayHaveLostMembers(embedded));
        AdventurerLoadRules.RestoreLostMembers(embedded, SaveSamples.FullAdventurer());

        Assert.Equal("Sword", embedded.Weapon.Name);
        Assert.Equal(1, embedded.AppliedRunes);
    }
}

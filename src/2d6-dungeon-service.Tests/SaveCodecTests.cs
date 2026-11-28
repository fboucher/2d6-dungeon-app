using System.Globalization;
using System.Text.Json;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// The save blob contract (ADR 0001): existing web saves keep loading and are written back unchanged,
/// newer format versions are rejected, and stored dates do not depend on the device culture.
/// </summary>
public class SaveCodecTests
{
    [Fact]
    public void Version1AdventurerFixture_DecodesAndEncodesUnchanged()
    {
        var blob = SaveSamples.Fixture("adventurer-v1.txt");

        var player = SaveCodec.DecodeAdventurer(blob);

        Assert.Equal("Dagger", player.Weapon?.Name);
        Assert.Equal(1, player.AppliedRunes);
        Assert.Equal(blob, SaveCodec.Encode(player));
    }

    [Theory]
    [InlineData("adventure-v1.txt")]
    [InlineData("adventure-v1-lost-weapon.txt")]
    public void Version1AdventureFixture_DecodesAndEncodesUnchanged(string fixture)
    {
        var blob = SaveSamples.Fixture(fixture);

        var adventure = SaveCodec.DecodeAdventure(blob);

        var room = Assert.Single(adventure.Dungeon.GetRooms());
        Assert.Equal(2, room.Exits!.Count);
        Assert.True(adventure.Dungeon.HasUsedUnique(12, 1));
        Assert.Equal(blob, SaveCodec.Encode(adventure));
    }

    [Fact]
    public void Version1AdventureFixture_LoadsThroughTheDtoAndDiscardsCombatState()
    {
        var row = new AdventureDTO { serialiazedObj = SaveSamples.Fixture("adventure-v1.txt") };

        var adventure = new Adventure(row);

        Assert.Equal("Fixture adventure", adventure.Name);
        Assert.Equal("Dagger", adventure.Adventurer.Weapon?.Name);
        Assert.Equal(0, adventure.Adventurer.Rations);
        Assert.Single(adventure.Dungeon.GetRooms());
        Assert.Null(adventure.CombatState);
    }

    [Fact]
    public void Encode_DoesNotWriteSchemaVersion()
    {
        var adventurerBlob = new AdventurerDTO(SaveSamples.FullAdventurer()).serialiazedObj;
        var adventureBlob = new AdventureDTO(new Adventure()).serialiazedObj;

        Assert.DoesNotContain("SchemaVersion", SaveSamples.Json(adventurerBlob));
        Assert.DoesNotContain("SchemaVersion", SaveSamples.Json(adventureBlob));
    }

    [Theory]
    [InlineData("{\"Name\":\"A\"}")]
    [InlineData("{\"SchemaVersion\":1,\"Name\":\"A\"}")]
    public void Decode_WithAbsentOrCurrentSchemaVersion_Loads(string json)
    {
        Assert.Equal("A", SaveCodec.DecodeAdventurer(SaveSamples.Blob(json)).Name);
        Assert.Equal("A", SaveCodec.DecodeAdventure(SaveSamples.Blob(json)).Name);
    }

    [Fact]
    public void Load_WithNewerSchemaVersion_IsRejectedOnBothPaths()
    {
        // The Dungeon member no longer matching today's type must not hide the version message
        var blob = SaveSamples.Blob("{\"SchemaVersion\":2,\"Dungeon\":\"changed shape\"}");

        var adventurer = Assert.Throws<UnsupportedSaveVersionException>(
            () => Adventurer.FromDto(new AdventurerDTO { serialiazedObj = blob }));
        var adventure = Assert.Throws<UnsupportedSaveVersionException>(
            () => new Adventure(new AdventureDTO { serialiazedObj = blob }));

        Assert.Equal(2, adventurer.SaveVersion);
        Assert.Equal(1, adventure.SupportedVersion);
        Assert.Contains("Update the app", adventure.Message);
    }

    [Theory]
    [InlineData("{\"SchemaVersion\":\"2\"}")]
    [InlineData("{\"SchemaVersion\":null}")]
    [InlineData("null")]
    [InlineData("not json")]
    public void Decode_WithInvalidContent_ThrowsJsonException(string json)
    {
        Assert.ThrowsAny<JsonException>(() => SaveCodec.DecodeAdventurer(SaveSamples.Blob(json)));
    }

    [Theory]
    [InlineData("th-TH")]
    [InlineData("fi-FI")]
    [InlineData("ar-SA")]
    public void SaveTimestamps_DoNotDependOnTheCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            var adventure = new Adventure();
            var before = DateTime.Now;

            adventure.AppendJournal("entry");

            var after = DateTime.Now;
            Assert.Equal("2026-11-26 14:05", SaveTimestamp.Format(new DateTime(2026, 11, 26, 14, 5, 0)));
            Assert.Contains(adventure.Journal, new[]
            {
                $"[{before.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}] entry",
                $"[{after.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}] entry"
            });
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Core_ReferencesNoHostingOrNetworkAssembly_AndIsNotMarkedTrimmable()
    {
        var core = typeof(Adventure).Assembly;
        var references = core.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain(references, name =>
            name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || name.StartsWith("OpenTelemetry", StringComparison.Ordinal)
            || name.StartsWith("System.Net", StringComparison.Ordinal)
            || name == "ServiceDefaults");
        Assert.DoesNotContain(
            core.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
                .Cast<System.Reflection.AssemblyMetadataAttribute>(),
            attribute => attribute.Key is "IsTrimmable" or "IsAotCompatible");
    }
}

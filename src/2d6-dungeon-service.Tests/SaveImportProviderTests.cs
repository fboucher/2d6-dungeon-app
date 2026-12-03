using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using static _2d6_dungeon_service.Tests.SaveFileKit;

namespace _2d6_dungeon_service.Tests;

public class SaveImportSqliteInMemoryTests : SaveImportProviderTests
{
    internal override ImportTarget NewTarget() => new SqliteTarget(SaveStore.InMemory());
}

public class SaveImportSqliteTempFileTests : SaveImportProviderTests
{
    internal override ImportTarget NewTarget() => new SqliteTarget(SaveStore.TempFile());
}

public class SaveImportHttpTests : SaveImportProviderTests
{
    internal override ImportTarget NewTarget() => new HttpTarget();

    [Fact]
    public async Task TheRequests_AreOnlyCreatesAndWrites_NeverTheSaveOperationsOfTheGame()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("Solo"))), new JsonArray(AdventureEntry(1, Game("Quest"))));

        var result = await Target.Importer.ImportAsync(SaveBundleReader.Read(Bytes(file)));

        Assert.True(result.Succeeded, result.Error);
        // AdventureSave would send the current time; the import writes the date of the file in its own PUT
        Assert.Equal(
            new[] { "POST /api/adventurer", "PUT /api/adventurer/id/1", "POST /api/adventure", "PUT /api/adventure/id/1" },
            Target.Requests.ToArray());
    }

    [Fact]
    public async Task OnlyTheTwoPuts_CarryASaveBlob()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("Solo"))), new JsonArray(AdventureEntry(1, Game("Quest"))));
        var api = ((HttpTarget)Target).Api;

        await Target.Importer.ImportAsync(SaveBundleReader.Read(Bytes(file)));

        // Only the two PUTs carry a blob (FakeDataApi records non-empty blobs of POST and PUT)
        Assert.Equal(2, api.WrittenBlobs.Count);
    }
}

/// <summary>
/// The import write path of both providers against the rules of #286 (design section 1, "Providers always create new
/// records"): the same assertions run on an in-memory database, a database file and the web provider.
/// </summary>
public abstract class SaveImportProviderTests : IDisposable
{
    private ImportTarget? target;

    internal abstract ImportTarget NewTarget();

    internal ImportTarget Target => target ??= NewTarget();

    public void Dispose()
    {
        target?.Dispose();
        GC.SuppressFinalize(this);
    }

    private Task<SaveImportResult> Import(JsonNode file) => Target.Importer.ImportAsync(SaveBundleReader.Read(Bytes(file)));

    private static async Task<SaveImportResult> Ok(Task<SaveImportResult> import)
    {
        var result = await import;
        Assert.True(result.Succeeded, result.Error);
        Assert.Empty(result.LeftBehind);
        Assert.Equal(string.Empty, result.Error);
        return result;
    }

    internal async Task<(int AdventurerId, int AdventureId)> SeedLinked(string hero, string game)
    {
        var adventurerId = await Target.Service.AdventurerCreate(Hero(hero));
        var adventure = Game(game, await Target.Service.GetAdventurer(adventurerId));
        await Target.Service.AdventureSave(adventure);
        return (adventurerId, adventure.Id);
    }

    private static AdventurerDTO Snapshot(AdventurerDTO row) => new() { id = row.id, name = row.name, level = row.level, xp = row.xp, serialiazedObj = row.serialiazedObj };

    #region == New records and IDs =====

    [Fact]
    public async Task EveryRecordIsNew_TheIdsOfTheFileAreIgnored_AndExistingRowsAreUntouched()
    {
        var (adventurerId, adventureId) = await SeedLinked("Existing", "Existing game");
        var adventurerBefore = Snapshot(Target.AdventurerRow(adventurerId));
        var adventureBefore = Target.AdventureRow(adventureId);

        // The file holds the very ids of the stored rows, as an export of this database would
        var file = Envelope(
            new JsonArray(AdventurerEntry(adventurerId, Hero("Existing"))),
            new JsonArray(AdventureEntry(adventurerId, Game("Existing game"))));
        var result = await Ok(Import(file));

        Assert.Equal(2, Target.AdventurerCount);
        Assert.Equal(2, Target.AdventureCount);
        Assert.DoesNotContain(adventurerId, result.AdventurerIds);
        Assert.DoesNotContain(adventureId, result.AdventureIds);
        Assert.Equal(adventurerBefore.serialiazedObj, Target.AdventurerRow(adventurerId).serialiazedObj);
        Assert.Equal(adventureBefore.serialiazedObj, Target.AdventureRow(adventureId).serialiazedObj);
        Assert.Equal(adventureBefore.last_saved_datetime, Target.AdventureRow(adventureId).last_saved_datetime);
    }

    [Fact]
    public async Task TheNewIds_AreSetInTheRow_TheBlob_TheAdventureLinkAndTheEmbeddedAdventurer()
    {
        // Hostile ids everywhere: the file ref, the blob ids and the embedded adventurer id
        var hero = Hero("Ids");
        hero.Id = 31337;
        var game = Game("Ids game", Hero("Ids"));
        game.Id = 4242;
        game.Adventurer.Id = 8888;
        var file = Envelope(new JsonArray(AdventurerEntry(500, hero)), new JsonArray(AdventureEntry(500, game)));

        var result = await Ok(Import(file));

        var adventurerId = Assert.Single(result.AdventurerIds);
        var adventureId = Assert.Single(result.AdventureIds);
        Assert.NotEqual(31337, adventurerId);
        Assert.NotEqual(4242, adventureId);
        Assert.Equal(adventurerId, Target.AdventurerRow(adventurerId).id);
        Assert.Equal(adventurerId, SaveCodec.DecodeAdventurer(Target.AdventurerRow(adventurerId).serialiazedObj).Id);
        var row = Target.AdventureRow(adventureId);
        Assert.Equal(adventurerId, row.adventurer_id);
        var blob = SaveCodec.DecodeAdventure(row.serialiazedObj);
        Assert.Equal(adventureId, blob.Id);
        Assert.Equal(adventurerId, blob.Adventurer.Id);

        var loaded = await Target.Service.GetAdventure(adventureId);
        Assert.Equal(adventureId, loaded.Id);
        Assert.Equal(adventurerId, loaded.Adventurer.Id);
    }

    [Fact]
    public async Task ColumnsComeFromTheDecodedObjects_NotFromTheEnvelopeMembers()
    {
        var hero = Hero("Blob hero");
        hero.Level = 4;
        hero.XP = 777;
        var game = Game("Blob game", hero);
        var adventurerEntry = AdventurerEntry(1, hero, "Envelope hero");
        adventurerEntry["level"] = 99;
        adventurerEntry["xp"] = 99999;
        var adventureEntry = AdventureEntry(1, game, name: "Envelope game");
        adventureEntry["level"] = 99;

        var result = await Ok(Import(Envelope(new JsonArray(adventurerEntry), new JsonArray(adventureEntry))));

        var adventurer = Target.AdventurerRow(result.AdventurerIds[0]);
        Assert.Equal("Blob hero", adventurer.name);
        Assert.Equal(4, adventurer.level);
        Assert.Equal(777, adventurer.xp);
        var adventure = Target.AdventureRow(result.AdventureIds[0]);
        Assert.Equal("Blob game", adventure.name);
        Assert.Equal(game.Dungeon.FloorLevel, adventure.level);
    }

    [Fact]
    public async Task TheSavedDate_IsKeptFromTheFile_AndAnEmptyOneBecomesNow()
    {
        var empty = AdventureEntry(1, Game("Empty date"), date: "");
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero())), new JsonArray(AdventureEntry(1, Game("Old"), "1999-12-31 23:59"), empty));

        var before = SaveTimestamp.Now();
        var result = await Ok(Import(file));
        var after = SaveTimestamp.Now();

        Assert.Equal("1999-12-31 23:59", Target.AdventureRow(result.AdventureIds[0]).last_saved_datetime);
        var now = Target.AdventureRow(result.AdventureIds[1]).last_saved_datetime;
        Assert.InRange(string.CompareOrdinal(now, before), 0, int.MaxValue);
        Assert.InRange(string.CompareOrdinal(now, after), int.MinValue, 0);
    }

    [Fact]
    public async Task TheResultIds_FollowTheFileOrder_AdventurersCreatedForUnlinkedAdventuresLast()
    {
        var file = Envelope(
            new JsonArray(AdventurerEntry(9, Hero("First")), AdventurerEntry(3, Hero("Second"))),
            new JsonArray(
                AdventureEntry(3, Game("A")),
                AdventureEntry(0, Game("B", Hero("Embedded B"))),
                AdventureEntry(9, Game("C"))));

        var result = await Ok(Import(file));

        Assert.Equal(new[] { "First", "Second", "Embedded B" },
            result.AdventurerIds.Select(id => Target.AdventurerRow(id).name));
        Assert.Equal(new[] { "A", "B", "C" }, result.AdventureIds.Select(id => Target.AdventureRow(id).name));
        Assert.Equal(new[] { result.AdventurerIds[1], result.AdventurerIds[2], result.AdventurerIds[0] },
            result.AdventureIds.Select(id => Target.AdventureRow(id).adventurer_id));
        Assert.Equal(result.AdventureIds.OrderBy(i => i), result.AdventureIds);
        Assert.Equal(result.AdventurerIds.OrderBy(i => i), result.AdventurerIds);
    }

    [Fact]
    public async Task TwoAdventuresOfOneAdventurer_ShareTheOneNewAdventurer()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(4, Hero("Shared"))), new JsonArray(AdventureEntry(4, Game("One")), AdventureEntry(4, Game("Two"))));

        var result = await Ok(Import(file));

        Assert.Single(result.AdventurerIds);
        Assert.All(result.AdventureIds, id => Assert.Equal(result.AdventurerIds[0], Target.AdventureRow(id).adventurer_id));
        Assert.Equal(1, Target.AdventurerCount);
    }

    [Fact]
    public async Task AnAdventureWithoutAnAdventurer_GetsANewOneFromItsEmbeddedCopy_NeverMatchedByName()
    {
        var existing = await Target.Service.AdventurerCreate(Hero("Same Name"));
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game("Quest", Hero("Same Name")))));

        var result = await Ok(Import(file));

        var created = Assert.Single(result.AdventurerIds);
        Assert.NotEqual(existing, created);
        Assert.Equal(created, Target.AdventureRow(result.AdventureIds[0]).adventurer_id);
        Assert.Equal(2, Target.AdventurerCount);
        // The embedded adventurer and the created one are separate copies: changing one leaves the other
        var loaded = await Target.Service.GetAdventure(result.AdventureIds[0]);
        Assert.Equal(created, loaded.Adventurer.Id);
    }

    [Fact]
    public async Task TwoUnlinkedAdventures_CreateTwoAdventurers()
    {
        var hero = Hero("Twin");
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game("One", hero)), AdventureEntry(0, Game("Two", hero))));

        var result = await Ok(Import(file));

        Assert.Equal(2, result.AdventurerIds.Count);
        Assert.Equal(2, Target.AdventurerCount);
        Assert.NotEqual(Target.AdventureRow(result.AdventureIds[0]).adventurer_id, Target.AdventureRow(result.AdventureIds[1]).adventurer_id);
    }

    [Fact]
    public async Task ImportingTheSameFileTwice_MakesDuplicates()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("Twice"))), new JsonArray(AdventureEntry(1, Game("Twice game"))));

        var first = await Ok(Import(file));
        var second = await Ok(Import(file));

        Assert.Equal(2, Target.AdventurerCount);
        Assert.Equal(2, Target.AdventureCount);
        Assert.Empty(first.AdventurerIds.Intersect(second.AdventurerIds));
        Assert.Empty(first.AdventureIds.Intersect(second.AdventureIds));
        Assert.Equal(Target.AdventureRow(first.AdventureIds[0]).name, Target.AdventureRow(second.AdventureIds[0]).name);
    }

    [Fact]
    public async Task TheSameBundleCanBeImportedTwice_AndIsNotChangedByTheImport()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(7, Hero("Kept"))), new JsonArray(AdventureEntry(7, Game("Kept game"))));
        var bundle = SaveBundleReader.Read(Bytes(file));
        var before = SaveCodec.Encode(bundle.Adventurers[0].Character) + SaveCodec.Encode(bundle.Adventures[0].Game);

        var first = await Target.Importer.ImportAsync(bundle);
        var second = await Target.Importer.ImportAsync(bundle);

        Assert.True(first.Succeeded && second.Succeeded);
        Assert.Equal(before, SaveCodec.Encode(bundle.Adventurers[0].Character) + SaveCodec.Encode(bundle.Adventures[0].Game));
        Assert.Equal(2, Target.AdventureCount);
    }

    [Fact]
    public async Task ImportedRecords_ListAndLoadLikeAnyOther_AndTheLinkProtectsTheAdventurer()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("Listed"))), new JsonArray(AdventureEntry(1, Game("Listed game"))));
        var result = await Ok(Import(file));

        var previews = (await Target.Service.GetAdventurePreviews())!.value;
        Assert.Contains(previews, p => p.id == result.AdventureIds[0] && p.name == "Listed game");
        Assert.Contains((await Target.Service.GetAdventurerPreviews())!.value, p => p.id == result.AdventurerIds[0] && p.name == "Listed");
        Assert.Equal(1, await Target.Service.GetSaveGameCount());

        // The adventure is linked to its adventurer by id, so the adventurer cannot be deleted until the adventure is
        Assert.False(await Target.Service.AdventurerDelete(result.AdventurerIds[0]));
        Assert.True(await Target.Service.AdventureDelete(result.AdventureIds[0]));
        Assert.True(await Target.Service.AdventurerDelete(result.AdventurerIds[0]));
    }

    [Fact]
    public async Task AnImportedAdventurer_CanBePlayedAndSavedAgain_ThroughTheNormalOperations()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("Playable"))), new JsonArray(AdventureEntry(1, Game("Playable game"))));
        var result = await Ok(Import(file));

        var game = await Target.Service.GetAdventure(result.AdventureIds[0]);
        game.Notes = "after import";
        await Target.Service.AdventureSave(game);

        Assert.Equal("after import", (await Target.Service.GetAdventure(result.AdventureIds[0])).Notes);
        Assert.Equal(1, Target.AdventureCount);
    }

    #endregion

    #region == No game rules, no AdventurerCreate or AdventureSave =====

    [Fact]
    public async Task AnAdventurerTheCreationRulesRefuse_IsImportedAsItIs()
    {
        var odd = Hero("Odd");
        odd.Weapon = null;
        odd.MagicScrolls = new();
        odd.Level = 12;
        Assert.NotEmpty(odd.GetCreationErrors()); // AdventurerCreate would throw for it
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Target.Service.AdventurerCreate(odd));

        var result = await Ok(Import(Envelope(new JsonArray(AdventurerEntry(1, odd)))));

        var loaded = await Target.Service.GetAdventurer(result.AdventurerIds[0]);
        Assert.Null(loaded.Weapon);
        Assert.Empty(loaded.MagicScrolls!);
        Assert.Equal(12, loaded.Level);
    }

    [Fact]
    public async Task TheDateOfTheFile_ProvesNoAdventureSaveWasUsed()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero())), new JsonArray(AdventureEntry(1, Game("Old"), "1990-01-01 00:00")));

        var result = await Ok(Import(file));

        // AdventureSave stamps the current time, whatever the object holds
        Assert.Equal("1990-01-01 00:00", Target.AdventureRow(result.AdventureIds[0]).last_saved_datetime);
    }

    [Fact]
    public async Task ABlobWithANullWeapon_IsImported_ShowsNoWeapon_AndIsRepairedOnlyWhenLinked()
    {
        var lost = Hero("Lost");
        lost.Weapon = null;
        lost.AppliedRunes = 0;
        var owner = Hero("Owner");
        owner.Weapon = new Weapon { Id = 2, Name = "Dagger" };
        owner.AppliedRunes = 2;
        var file = Envelope(
            new JsonArray(AdventurerEntry(1, owner)),
            new JsonArray(AdventureEntry(1, Game("Linked", lost)), AdventureEntry(0, Game("Unlinked", lost))));

        var result = await Ok(Import(file));

        var linked = await Target.Service.GetAdventure(result.AdventureIds[0]);
        Assert.Equal("Dagger", linked.Adventurer.Weapon!.Name);
        Assert.Equal(2, linked.Adventurer.AppliedRunes);
        var unlinked = await Target.Service.GetAdventure(result.AdventureIds[1]);
        Assert.Null(unlinked.Adventurer.Weapon);
        var createdAdventurer = await Target.Service.GetAdventurer(result.AdventurerIds[1]);
        Assert.Null(createdAdventurer.Weapon);
    }

    [Fact]
    public async Task ZeroRations_StayZeroInAnAdventure_AndTheStandaloneAdventurerLoadsWithThree()
    {
        var hungry = Hero("Hungry", rations: 0);
        var file = Envelope(
            new JsonArray(AdventurerEntry(1, hungry)),
            new JsonArray(AdventureEntry(1, Game("Linked", hungry)), AdventureEntry(0, Game("Unlinked", hungry))));

        var result = await Ok(Import(file));

        Assert.Equal(0, (await Target.Service.GetAdventure(result.AdventureIds[0])).Adventurer.Rations);
        Assert.Equal(0, (await Target.Service.GetAdventure(result.AdventureIds[1])).Adventurer.Rations);
        // What is stored for the adventurers is the zero of the file; loading an adventurer of its own row refills it
        Assert.Equal(0, SaveCodec.DecodeAdventurer(Target.AdventurerRow(result.AdventurerIds[0]).serialiazedObj).Rations);
        Assert.Equal(3, (await Target.Service.GetAdventurer(result.AdventurerIds[0])).Rations);
        Assert.Equal(3, (await Target.Service.GetAdventurer(result.AdventurerIds[1])).Rations);
    }

    #endregion

    #region == Web blobs =====

    [Fact]
    public async Task TheWebFixtures_AreImported_WithTheirContent()
    {
        var file = Envelope(
            new JsonArray(RawAdventurerEntry(5, SaveSamples.Fixture("adventurer-v1.txt"))),
            new JsonArray(
                RawAdventureEntry(0, SaveSamples.Fixture("adventure-v1.txt")),
                RawAdventureEntry(5, SaveSamples.Fixture("adventure-v1-lost-weapon.txt")),
                RawAdventureEntry(0, SaveSamples.Fixture("adventure-v1-zero-rations.txt"))));

        var result = await Ok(Import(file));

        Assert.Equal(3, result.AdventurerIds.Count); // the one of the file and one for each unlinked adventure
        var v1 = await Target.Service.GetAdventure(result.AdventureIds[0]);
        Assert.Equal("Fixture adventure", v1.Name);
        Assert.Equal("Dagger", v1.Adventurer.Weapon!.Name);
        Assert.Equal(0, v1.Adventurer.Rations);

        var lost = await Target.Service.GetAdventure(result.AdventureIds[1]);
        Assert.Equal("Dagger", lost.Adventurer.Weapon!.Name); // restored from the linked adventurer
        Assert.Equal(1, lost.Adventurer.AppliedRunes);
        Assert.Equal(result.AdventurerIds[0], lost.Adventurer.Id);

        var zero = await Target.Service.GetAdventure(result.AdventureIds[2]);
        Assert.Equal("Zero rations adventure", zero.Name);
        Assert.Equal("Zero Rations Hero", zero.Adventurer.Name);
        Assert.Equal(0, zero.Adventurer.Rations);
        Assert.Equal(1, zero.Dungeon.FloorLevel);
    }

    [Fact]
    public async Task AWebBlob_ImportedThenExportedThenImported_KeepsItsContent()
    {
        var file = Envelope(
            new JsonArray(RawAdventurerEntry(5, SaveSamples.Fixture("adventurer-v1.txt"))),
            new JsonArray(RawAdventureEntry(5, SaveSamples.Fixture("adventure-v1-zero-rations.txt"))));
        var first = await Ok(Import(file));
        var firstGame = await Target.Service.GetAdventure(first.AdventureIds[0]);

        var exported = await SaveExporter.ExportAdventureAsync(Target.Service, first.AdventureIds[0]);
        var second = await Ok(Target.Importer.ImportAsync(SaveBundleReader.Read(exported.Bytes)));
        var secondGame = await Target.Service.GetAdventure(second.AdventureIds[0]);

        Assert.Equal(0, secondGame.Adventurer.Rations);
        Assert.Equal(Normalize(firstGame), Normalize(secondGame));
        Assert.Equal(Target.AdventureRow(first.AdventureIds[0]).last_saved_datetime, Target.AdventureRow(second.AdventureIds[0]).last_saved_datetime);
    }

    #endregion

    [Fact]
    public async Task ABigFileOfManyRecords_IsImported_InFileOrder()
    {
        var adventurers = new JsonArray();
        var adventures = new JsonArray();
        for (var i = 1; i <= 40; i++)
        {
            adventurers.Add(AdventurerEntry(i, Hero($"Hero {i}")));
            adventures.Add(AdventureEntry(i, Game($"Game {i}")));
        }

        var result = await Ok(Import(Envelope(adventurers, adventures)));

        Assert.Equal(40, Target.AdventurerCount);
        Assert.Equal(40, Target.AdventureCount);
        Assert.Equal(Enumerable.Range(1, 40).Select(i => $"Game {i}"), result.AdventureIds.Select(id => Target.AdventureRow(id).name));
    }
}

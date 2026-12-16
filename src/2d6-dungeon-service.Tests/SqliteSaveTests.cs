using System.Globalization;
using System.Text.Json;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using Microsoft.Data.Sqlite;

namespace _2d6_dungeon_service.Tests;

/// <summary>The offline provider on a shared in-memory database.</summary>
public class SqliteSaveInMemoryTests : SqliteSaveTests
{
    internal override SaveStore NewStore() => SaveStore.InMemory();
}

/// <summary>The offline provider on a database file.</summary>
public class SqliteSaveTempFileTests : SqliteSaveTests
{
    internal override SaveStore NewStore() => SaveStore.TempFile();
}

/// <summary>
/// The save operations of the offline provider against the provider behaviour table, the ID rules and the
/// loading rules of ADR 0001. Every test runs on both kinds of database.
/// </summary>
public abstract class SqliteSaveTests : IDisposable
{
    private SaveStore? store;
    private SqliteD6Service? service;

    internal abstract SaveStore NewStore();

    private SaveStore Store => store ??= NewStore();

    private SqliteD6Service Service => service ??= Store.CreateService();

    public void Dispose()
    {
        store?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static Adventure NewAdventure(Adventurer player) => new() { Adventurer = player };

    private static Adventurer NewCharacter()
    {
        var player = SaveSamples.FullAdventurer();
        player.Id = 0;
        return player;
    }

    private static string Json(Adventurer player) => JsonSerializer.Serialize(player);

    #region == Empty database =====

    [Fact]
    public async Task ANewDatabase_HoldsNoSaves()
    {
        Assert.Equal(0, await Service.GetSaveGameCount());
        Assert.Empty((await Service.GetAdventurePreviews())!.value);
        Assert.Empty((await Service.GetAdventurerPreviews())!.value);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Get_WithAnUnknownId_ThrowsInvalidOperationException(int id)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.GetAdventure(id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.GetAdventurer(id));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task DeleteAndSaveAdventurer_WithAnUnknownId_ReturnFalse(int id)
    {
        Assert.False(await Service.AdventureDelete(id));
        Assert.False(await Service.AdventurerDelete(id));
        Assert.False(await Service.SaveAdventurer(new Adventurer("A") { Id = id }));
        Assert.Equal(0L, Store.Scalar<long>("SELECT COUNT(*) FROM adventurers"));
    }

    #endregion

    #region == Adventurers =====

    [Fact]
    public async Task AdventurerCreate_StoresEveryMemberAndTheColumns_AcrossConnections()
    {
        var player = NewCharacter();

        var id = await Service.AdventurerCreate(player);

        Assert.True(id > 0);
        Assert.Equal(id, player.Id);

        var row = Store.Row("adventurers", id);
        Assert.Equal(player.Name, row["name"]);
        Assert.Equal((long)player.Level, row["level"]);
        Assert.Equal((long)player.XP, row["xp"]);
        Assert.Equal(id, SaveCodec.DecodeAdventurer((string)row["serialiazedObj"]).Id);

        var loaded = await Store.CreateService().GetAdventurer(id);
        Assert.Equal(Json(player), Json(loaded));
    }

    [Fact]
    public async Task AdventurerCreate_IgnoresTheIncomingId()
    {
        var first = await Service.AdventurerCreate(NewCharacter());
        var copy = await Service.GetAdventurer(first);
        copy.Name = "Second";

        var second = await Service.AdventurerCreate(copy);

        Assert.NotEqual(first, second);
        Assert.Equal("Full Hero", (await Service.GetAdventurer(first)).Name);
    }

    [Fact]
    public async Task AdventurerCreate_RejectsAnIncompleteCharacter()
    {
        var player = NewCharacter();
        player.Weapon = null;

        await Assert.ThrowsAsync<ArgumentException>(() => Service.AdventurerCreate(player));

        Assert.Equal(0, player.Id);
        Assert.Empty((await Service.GetAdventurerPreviews())!.value);
    }

    [Fact]
    public async Task AdventurerCreate_WhenTheBlobCannotBeWritten_LeavesNoRow()
    {
        await Service.InitializeAsync();
        Store.Execute("CREATE TRIGGER refuse BEFORE UPDATE ON adventurers BEGIN SELECT RAISE(ABORT, 'refused'); END");
        var player = NewCharacter();

        await Assert.ThrowsAsync<SqliteException>(() => Service.AdventurerCreate(player));

        Assert.Equal(0, player.Id);
        Assert.Equal(0L, Store.Scalar<long>("SELECT COUNT(*) FROM adventurers"));
    }

    [Fact]
    public async Task SaveAdventurer_UpdatesTheRow()
    {
        var player = NewCharacter();
        var id = await Service.AdventurerCreate(player);
        player.Name = "Renamed";
        player.XP = 999;
        player.Level = 4;
        player.Weapon = null; // saving is not creating: no creation rules

        Assert.True(await Service.SaveAdventurer(player));

        var preview = Assert.Single((await Service.GetAdventurerPreviews())!.value);
        Assert.Equal((id, "Renamed", 999, 4), (preview.id, preview.name, preview.xp, preview.level));
        Assert.Null((await Store.CreateService().GetAdventurer(id)).Weapon);
    }

    [Fact]
    public async Task AdventurerPreviews_AreOrderedByIdWithoutTheBlob_AndHaveNoRowLimit()
    {
        await Service.InitializeAsync();
        for (var i = 0; i < 105; i++)
        {
            Store.AddAdventurer(new AdventurerDTO { name = $"adventurer {105 - i}", level = 2, xp = i, serialiazedObj = "unread" });
        }

        var previews = (await Service.GetAdventurerPreviews())!.value;

        Assert.Equal(Enumerable.Range(1, 105), previews.Select(p => p.id));
        Assert.All(previews, p => Assert.Equal(string.Empty, p.serialiazedObj));
        Assert.Equal(("adventurer 105", 2, 0), (previews[0].name, previews[0].level, previews[0].xp));
    }

    [Fact]
    public async Task AdventurerDelete_RemovesAnUnusedAdventurerOnly()
    {
        var kept = await Service.AdventurerCreate(NewCharacter());
        var removed = await Service.AdventurerCreate(NewCharacter());

        Assert.True(await Service.AdventurerDelete(removed));
        Assert.False(await Service.AdventurerDelete(removed));

        Assert.Equal(kept, Assert.Single((await Service.GetAdventurerPreviews())!.value).id);
    }

    [Fact]
    public async Task AdventurerDelete_WhenAnAdventureUsesIt_ReturnsFalseUntilThatAdventureIsDeleted()
    {
        var adventurerId = await Service.AdventurerCreate(NewCharacter());
        var adventure = await Service.AdventureSave(NewAdventure(await Service.GetAdventurer(adventurerId)));

        Assert.False(await Store.CreateService().AdventurerDelete(adventurerId));
        Assert.Single((await Service.GetAdventurerPreviews())!.value);

        Assert.True(await Service.AdventureDelete(adventure.Id));
        Assert.True(await Service.AdventurerDelete(adventurerId));
    }

    [Fact]
    public async Task AdventurerDelete_IsNotBlockedByUnlinkedAdventures_OrByAnUnreadableBlob()
    {
        await Service.InitializeAsync();
        var adventurerId = Store.AddAdventurer(new AdventurerDTO { name = "Broken", serialiazedObj = "not base64!" });
        Store.AddAdventure(new AdventureDTO { adventurer_id = 0 });

        Assert.True(await Service.AdventurerDelete(adventurerId));
    }

    [Fact]
    public async Task ADeletedId_IsNotUsedAgain()
    {
        var first = await Service.AdventurerCreate(NewCharacter());
        await Service.AdventurerDelete(first);
        var adventure = await Service.AdventureSave(NewAdventure(new Adventurer("A")));
        var firstAdventure = adventure.Id;
        await Service.AdventureDelete(firstAdventure);

        Assert.True(await Service.AdventurerCreate(NewCharacter()) > first);
        Assert.True((await Service.AdventureSave(NewAdventure(new Adventurer("B")))).Id > firstAdventure);
    }

    #endregion

    #region == Adventures =====

    [Fact]
    public async Task AdventureSave_CreatesThenUpdatesTheSameRow_AcrossConnections()
    {
        var adventurerId = await Service.AdventurerCreate(NewCharacter());
        var game = NewAdventure(await Service.GetAdventurer(adventurerId));
        game.Name = "First descent";
        game.Notes = "notes";
        game.Journal = "journal";
        game.Dungeon.FloorLevel = 2;
        game.Dungeon.AddRoom(new MappedRoom { Width = 3, Height = 2, Description = "Entrance", YouAreHere = true });
        game.Dungeon.MarkUniqueUsed(7, 2);

        var saved = await Service.AdventureSave(game);

        Assert.Same(game, saved);
        Assert.True(game.Id > 0);
        var row = Store.Row("adventures", game.Id);
        Assert.Equal("First descent", row["name"]);
        Assert.Equal((long)adventurerId, row["adventurer_id"]);
        Assert.Equal(2L, row["level"]);
        var blob = SaveCodec.DecodeAdventure((string)row["serialiazedObj"]);
        Assert.Equal(game.Id, blob.Id);
        Assert.Equal(adventurerId, blob.Adventurer.Id);

        var loaded = await Store.CreateService().GetAdventure(game.Id);

        Assert.Equal(SaveCodec.Encode(game), SaveCodec.Encode(loaded));
        Assert.Equal("Entrance", Assert.Single(loaded.Dungeon.GetRooms()).Description);
        Assert.True(loaded.Dungeon.HasUsedUnique(7, 2));

        loaded.Name = "Second descent";
        loaded.Dungeon.FloorLevel = 3;
        await Service.AdventureSave(loaded);

        var preview = Assert.Single((await Service.GetAdventurePreviews())!.value);
        Assert.Equal((game.Id, "Second descent", adventurerId, 3), (preview.id, preview.name, preview.adventurer_id, preview.level));
        Assert.Equal(1, await Service.GetSaveGameCount());
    }

    [Fact]
    public async Task AdventureSave_WhenNoRowMatches_ThrowsAndCreatesNothing()
    {
        var game = NewAdventure(new Adventurer("A"));
        game.Id = 42;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.AdventureSave(game));

        Assert.Equal(0, await Service.GetSaveGameCount());
    }

    [Fact]
    public async Task AdventureSave_WhenTheBlobCannotBeWritten_LeavesNoRow()
    {
        await Service.InitializeAsync();
        Store.Execute("CREATE TRIGGER refuse BEFORE UPDATE ON adventures BEGIN SELECT RAISE(ABORT, 'refused'); END");
        var game = NewAdventure(new Adventurer("A"));

        await Assert.ThrowsAsync<SqliteException>(() => Service.AdventureSave(game));

        Assert.Equal(0, game.Id);
        Assert.Equal(0, await Service.GetSaveGameCount());
    }

    [Fact]
    public async Task AdventureSave_WritesAnInvariantDate()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");

            await Service.AdventureSave(NewAdventure(new Adventurer("A")));
            var preview = Assert.Single((await Service.GetAdventurePreviews())!.value);

            var stored = DateTime.ParseExact(preview.last_saved_datetime, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            Assert.InRange(stored, DateTime.Now.AddMinutes(-2), DateTime.Now.AddMinutes(1));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task AdventurePreviewsAndCount_IncludeEveryRowOrderedById_WithoutTheBlob()
    {
        await Service.InitializeAsync();
        for (var i = 0; i < 105; i++)
        {
            Store.AddAdventure(new AdventureDTO
            {
                name = $"adventure {105 - i}", adventurer_id = i % 2, level = 1,
                last_saved_datetime = "2026-11-28 10:00", serialiazedObj = "unread"
            });
        }

        var previews = (await Service.GetAdventurePreviews())!.value;

        Assert.Equal(105, await Service.GetSaveGameCount());
        Assert.Equal(Enumerable.Range(1, 105), previews.Select(p => p.id));
        Assert.All(previews, p => Assert.Equal(string.Empty, p.serialiazedObj));
        Assert.Equal(("adventure 105", 0, 1, "2026-11-28 10:00"),
            (previews[0].name, previews[0].adventurer_id, previews[0].level, previews[0].last_saved_datetime));
    }

    [Fact]
    public async Task AdventureDelete_DeletesThatAdventureOnly()
    {
        var adventurerId = await Service.AdventurerCreate(NewCharacter());
        var first = await Service.AdventureSave(NewAdventure(await Service.GetAdventurer(adventurerId)));
        var second = await Service.AdventureSave(NewAdventure(await Service.GetAdventurer(adventurerId)));

        Assert.True(await Service.AdventureDelete(first.Id));
        Assert.False(await Service.AdventureDelete(first.Id));

        Assert.Equal(second.Id, Assert.Single((await Service.GetAdventurePreviews())!.value).id);
        Assert.Single((await Service.GetAdventurerPreviews())!.value);
    }

    #endregion

    #region == Stored IDs and loading rules =====

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public async Task Load_TakesTheIdsFromTheRow_WhateverTheBlobSays(int blobId)
    {
        await Service.InitializeAsync();
        var player = SaveSamples.FullAdventurer();
        player.Id = blobId;
        var adventurerId = Store.AddAdventurer(new AdventurerDTO(player));
        var adventureId = Store.AddAdventure(new AdventureDTO(new Adventure { Id = blobId, Adventurer = player })
        {
            adventurer_id = adventurerId
        });

        var adventurer = await Service.GetAdventurer(adventurerId);
        var adventure = await Service.GetAdventure(adventureId);

        Assert.Equal(adventurerId, adventurer.Id);
        Assert.Equal(adventureId, adventure.Id);
        Assert.Equal(adventurerId, adventure.Adventurer.Id);

        await Service.AdventureSave(adventure);

        var row = Store.Row("adventures", adventureId);
        Assert.Equal((long)adventurerId, row["adventurer_id"]);
        var blob = SaveCodec.DecodeAdventure((string)row["serialiazedObj"]);
        Assert.Equal((adventureId, adventurerId), (blob.Id, blob.Adventurer.Id));
        Assert.False(await Service.AdventurerDelete(adventurerId));
    }

    [Fact]
    public async Task AnUnlinkedAdventure_StaysUnlinked_AndIsNeverRepairedByName()
    {
        await Service.InitializeAsync();
        var adventurerId = Store.AddAdventurer(new AdventurerDTO(SaveSamples.FullAdventurer()));
        var lost = SaveSamples.FullAdventurer();
        lost.Id = 0;
        lost.Weapon = null;
        var adventureId = Store.AddAdventure(new AdventureDTO(NewAdventure(lost)));

        var loaded = await Service.GetAdventure(adventureId);
        await Service.AdventureSave(loaded);

        Assert.Null(loaded.Adventurer.Weapon);
        Assert.Equal(0L, Store.Row("adventures", adventureId)["adventurer_id"]);
        Assert.True(await Service.AdventurerDelete(adventurerId));
    }

    [Fact]
    public async Task ZeroRations_StayZeroThroughTheProvider()
    {
        var player = NewCharacter();
        player.Rations = 0;

        var saved = await Service.AdventureSave(NewAdventure(player));
        var first = await Service.GetAdventure(saved.Id);
        await Service.AdventureSave(first);
        var second = await Store.CreateService().GetAdventure(saved.Id);

        Assert.Equal(0, first.Adventurer.Rations);
        Assert.Equal(0, second.Adventurer.Rations);
    }

    [Fact]
    public async Task AnAdventurerRowWithZeroRations_LoadsWithThree()
    {
        var player = NewCharacter();
        player.Rations = 0;

        var id = await Service.AdventurerCreate(player);

        Assert.Equal(3, (await Service.GetAdventurer(id)).Rations);
    }

    [Fact]
    public async Task EveryMember_SurvivesBothLoadPaths()
    {
        var adventurerId = await Service.AdventurerCreate(NewCharacter());
        var expected = SaveSamples.FullAdventurer();
        expected.Id = adventurerId;

        var picked = await Service.GetAdventurer(adventurerId);
        Assert.Equal(Json(expected), Json(picked));
        Assert.True(await Service.SaveAdventurer(picked));
        Assert.Equal(Json(expected), Json(await Service.GetAdventurer(adventurerId)));

        var saved = await Service.AdventureSave(NewAdventure(picked));
        var loaded = await Service.GetAdventure(saved.Id);
        await Service.AdventureSave(loaded);

        Assert.Equal(Json(expected), Json((await Service.GetAdventure(saved.Id)).Adventurer));
    }

    [Fact]
    public async Task GetAdventure_RestoresLostMembersFromTheLinkedRow()
    {
        await Service.InitializeAsync();
        var adventurerId = Store.AddAdventurer(new AdventurerDTO(SaveSamples.FullAdventurer()));
        var adventureId = Store.AddAdventure(new AdventureDTO
        {
            adventurer_id = adventurerId, serialiazedObj = SaveSamples.Fixture("adventure-v1-lost-weapon.txt")
        });

        var loaded = await Service.GetAdventure(adventureId);

        Assert.Equal("Dagger", loaded.Adventurer.Weapon?.Name);
        Assert.Equal(2, loaded.Adventurer.AppliedRunes);
        Assert.Equal("Fixture Hero", loaded.Adventurer.Name);
        Assert.Equal(0, loaded.Adventurer.Rations);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("eyJTY2hlbWFWZXJzaW9uIjoyfQ==")] // {"SchemaVersion":2}
    public async Task GetAdventure_WhenTheLinkedRowIsMissingOrUnreadable_LoadsWithoutRepair(string? adventurerBlob)
    {
        await Service.InitializeAsync();
        var adventurerId = adventurerBlob is null ? 99 : Store.AddAdventurer(new AdventurerDTO { serialiazedObj = adventurerBlob });
        var lost = SaveSamples.FullAdventurer();
        lost.Weapon = null;
        var adventureId = Store.AddAdventure(new AdventureDTO(NewAdventure(lost)) { adventurer_id = adventurerId });

        var loaded = await Service.GetAdventure(adventureId);

        Assert.Null(loaded.Adventurer.Weapon);
    }

    [Fact]
    public async Task SavesWrittenByTheWebApp_Load()
    {
        await Service.InitializeAsync();
        var adventurerId = Store.AddAdventurer(new AdventurerDTO { serialiazedObj = SaveSamples.Fixture("adventurer-v1.txt") });
        var adventureId = Store.AddAdventure(new AdventureDTO { serialiazedObj = SaveSamples.Fixture("adventure-v1.txt") });

        Assert.Equal(adventurerId, (await Service.GetAdventurer(adventurerId)).Id);
        Assert.NotEmpty((await Service.GetAdventure(adventureId)).Adventurer.Name);
    }

    [Fact]
    public async Task ARowWithoutABlob_IsBuiltFromItsColumns()
    {
        await Service.InitializeAsync();
        var adventurerId = Store.AddAdventurer(new AdventurerDTO { name = "Columns", level = 2, xp = 30 });
        var adventureId = Store.AddAdventure(new AdventureDTO { name = "Empty", adventurer_id = adventurerId });

        var adventurer = await Service.GetAdventurer(adventurerId);
        var adventure = await Service.GetAdventure(adventureId);

        Assert.Equal((adventurerId, "Columns", 2, 30), (adventurer.Id, adventurer.Name, adventurer.Level, adventurer.XP));
        Assert.Equal((adventureId, "Empty", adventurerId), (adventure.Id, adventure.Name, adventure.Adventurer.Id));
    }

    [Fact]
    public async Task ANewerSave_IsRejectedAndLeftAsItIs()
    {
        await Service.InitializeAsync();
        var blob = SaveSamples.Blob("{\"SchemaVersion\":2}");
        var adventurerId = Store.AddAdventurer(new AdventurerDTO { serialiazedObj = blob });
        var adventureId = Store.AddAdventure(new AdventureDTO { serialiazedObj = blob });

        await Assert.ThrowsAsync<UnsupportedSaveVersionException>(() => Service.GetAdventurer(adventurerId));
        await Assert.ThrowsAsync<UnsupportedSaveVersionException>(() => Service.GetAdventure(adventureId));

        Assert.Equal(blob, Store.Row("adventurers", adventurerId)["serialiazedObj"]);
        Assert.Equal(blob, Store.Row("adventures", adventureId)["serialiazedObj"]);
    }

    #endregion

    #region == Background work =====

    [Fact]
    public async Task ASaveThatHasToWait_DoesNotBlockTheCaller_AndStoresTheObjectAsItWas()
    {
        var game = await Service.AdventureSave(NewAdventure(new Adventurer("A")));
        game.Name = "As saved";
        var fresh = NewAdventure(new Adventurer("B"));
        fresh.Name = "New as saved";

        Task<Adventure> update, create;
        using (var other = Store.Connect())
        using (other.BeginTransaction()) // holds the write lock
        {
            update = Service.AdventureSave(game);
            create = Service.AdventureSave(fresh);

            // Both calls came back while the database is locked, so the SQLite work is not on this thread
            Assert.False(update.IsCompleted);
            Assert.False(create.IsCompleted);

            game.Name = "Changed afterwards";
            fresh.Name = "Changed afterwards";
        }

        await Task.WhenAll(update, create);

        Assert.Equal("As saved", (await Service.GetAdventure(game.Id)).Name);
        Assert.Equal("New as saved", (await Service.GetAdventure(fresh.Id)).Name);
    }

    [Fact]
    public async Task ConcurrentOperations_AllSucceed()
    {
        var ids = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Service.AdventurerCreate(NewCharacter())));

        Assert.Equal(20, ids.Distinct().Count());
        Assert.Equal(20, (await Service.GetAdventurerPreviews())!.value.Count);
    }

    #endregion
}

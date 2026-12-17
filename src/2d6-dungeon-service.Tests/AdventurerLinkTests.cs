using System.Net;
using System.Text;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// The link between an adventure and its adventurer (#297, ADR 0001 "Embedded IDs"): the row ID wins over the
/// ID inside a blob, so the delete check sees adventurers that were saved with "Id":0.
/// </summary>
public class AdventurerLinkTests
{
    /// <summary>Stores a row as earlier versions did: the blob was encoded before the row had an ID.</summary>
    private static int AddLegacyAdventurer(FakeDataApi api, string name = "Legacy Hero")
    {
        var player = SaveSamples.FullAdventurer();
        player.Id = 0;
        player.Name = name;
        var row = new AdventurerDTO(player);
        Assert.StartsWith("{\"Id\":0,", Json(row.serialiazedObj));

        return api.Add(row);
    }

    /// <summary>An adventure as earlier versions stored it: not linked, in the column and in the blob.</summary>
    private static int AddUnlinkedAdventure(FakeDataApi api, string adventurerName)
    {
        var player = SaveSamples.FullAdventurer();
        player.Id = 0;
        player.Name = adventurerName;

        return api.Add(new AdventureDTO(new Adventure { Adventurer = player }));
    }

    private static string Json(string blob) => Encoding.UTF8.GetString(Convert.FromBase64String(blob));

    [Fact]
    public async Task AdventureStartedFromAReloadedAdventurer_BlocksItsDeletion()
    {
        var api = new FakeDataApi();
        api.Add(new AdventurerDTO());
        var adventurerId = AddLegacyAdventurer(api);
        var service = api.CreateService();

        var picked = await service.GetAdventurer(adventurerId);
        var saved = await service.AdventureSave(new Adventure { Adventurer = picked });

        Assert.Equal(2, adventurerId);
        Assert.Equal(adventurerId, picked.Id);
        Assert.Equal(adventurerId, api.Adventure(saved.Id).adventurer_id);
        Assert.Equal(adventurerId, SaveCodec.DecodeAdventure(api.Adventure(saved.Id).serialiazedObj).Adventurer.Id);
        Assert.False(await service.AdventurerDelete(adventurerId));
        Assert.Equal(2, api.Count("adventurer"));
    }

    [Fact]
    public async Task AdventurerCreate_NeverStoresIdZero_AndTheNewAdventurerCannotBeDeletedOnceUsed()
    {
        var api = new FakeDataApi();
        api.Add(new AdventurerDTO());
        var service = api.CreateService();
        var player = SaveSamples.FullAdventurer();
        player.Id = 0;

        var adventurerId = await service.AdventurerCreate(player);

        Assert.Equal(adventurerId, player.Id);
        var row = api.Adventurer(adventurerId);
        Assert.Equal(player.Name, row.name);
        Assert.Equal(player.Level, row.level);
        Assert.Equal(player.XP, row.xp);
        Assert.Equal(SaveCodec.Encode(player), row.serialiazedObj);
        var written = Assert.Single(api.WrittenBlobs);
        Assert.Equal(adventurerId, SaveCodec.DecodeAdventurer(written).Id);

        await service.AdventureSave(new Adventure { Adventurer = await service.GetAdventurer(adventurerId) });

        Assert.False(await service.AdventurerDelete(adventurerId));
    }

    [Fact]
    public async Task AdventureSave_ForANewAdventure_NeverStoresABlobWithIdZero()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var adventurerId = AddLegacyAdventurer(api);

        var saved = await service.AdventureSave(new Adventure { Adventurer = await service.GetAdventurer(adventurerId) });

        var written = SaveCodec.DecodeAdventure(Assert.Single(api.WrittenBlobs));
        Assert.Equal(saved.Id, written.Id);
        Assert.Equal(adventurerId, written.Adventurer.Id);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task AdventurerCreate_WhenTheBlobCannotBeWritten_RemovesTheRowAndThrows(HttpStatusCode status)
    {
        var api = new FakeDataApi { Fail = request => request.Method == HttpMethod.Put ? status : null };
        var player = SaveSamples.FullAdventurer();
        player.Id = 0;

        await Assert.ThrowsAnyAsync<Exception>(() => api.CreateService().AdventurerCreate(player));

        Assert.Equal(0, api.Count("adventurer"));
        Assert.Equal(0, player.Id);
    }

    [Fact]
    public async Task AdventurerCreate_WhenTheCleanUpAlsoFails_ReportsTheWriteFailure()
    {
        var api = new FakeDataApi
        {
            Fail = request => request.Method == HttpMethod.Put ? HttpStatusCode.BadGateway
                : request.Method == HttpMethod.Delete ? HttpStatusCode.InternalServerError
                : null
        };

        var failure = await Assert.ThrowsAsync<HttpRequestException>(
            () => api.CreateService().AdventurerCreate(SaveSamples.FullAdventurer()));

        Assert.Equal(HttpStatusCode.BadGateway, failure.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public void FromDto_TakesTheIdFromTheRow(int blobId)
    {
        var player = SaveSamples.FullAdventurer();
        player.Id = blobId;
        var row = new AdventurerDTO(player) { id = 7 };

        Assert.Equal(7, Adventurer.FromDto(row).Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public void Adventure_TakesBothIdsFromTheRow(int blobId)
    {
        var player = SaveSamples.FullAdventurer();
        player.Id = blobId;
        var row = new AdventureDTO(new Adventure { Id = blobId, Adventurer = player }) { id = 5, adventurer_id = 7 };

        var loaded = new Adventure(row);

        Assert.Equal(5, loaded.Id);
        Assert.Equal(7, loaded.Adventurer.Id);
    }

    [Fact]
    public void Adventure_WithoutASaveBlob_KeepsTheLink()
    {
        var loaded = new Adventure(new AdventureDTO { id = 5, adventurer_id = 7 });

        Assert.Equal(5, loaded.Id);
        Assert.Equal(7, new AdventureDTO(loaded).adventurer_id);
    }

    [Fact]
    public async Task ReSavingARepairedAdventure_KeepsTheRepairedLink()
    {
        var api = new FakeDataApi();
        var adventurerId = AddLegacyAdventurer(api);
        var adventureId = AddUnlinkedAdventure(api, "Legacy Hero");
        api.SetAdventurerLink(adventureId, adventurerId);
        var service = api.CreateService();

        await service.AdventureSave(await service.GetAdventure(adventureId));
        await service.AdventureSave(await service.GetAdventure(adventureId));

        Assert.Equal(adventurerId, api.Adventure(adventureId).adventurer_id);
        Assert.Equal(adventurerId, SaveCodec.DecodeAdventure(api.Adventure(adventureId).serialiazedObj).Adventurer.Id);
        Assert.False(await service.AdventurerDelete(adventurerId));
    }

    [Fact]
    public async Task ReSavingACopiedBlob_UpdatesTheRowItWasLoadedFrom()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var original = await service.AdventureSave(new Adventure { Name = "Original" });
        var copyId = api.Add(new AdventureDTO { serialiazedObj = api.Adventure(original.Id).serialiazedObj });

        var copy = await service.GetAdventure(copyId);
        copy.Name = "Copy";
        await service.AdventureSave(copy);

        Assert.Equal("Copy", api.Adventure(copyId).name);
        Assert.Equal("Original", api.Adventure(original.Id).name);
    }

    [Theory]
    [InlineData(0)] // no adventurer has the name
    [InlineData(1)]
    [InlineData(2)] // ambiguous
    public async Task UnlinkedAdventure_StaysUnlinked_AndDoesNotBlockDeletion(int namesakes)
    {
        var api = new FakeDataApi();
        var ids = Enumerable.Range(0, namesakes).Select(_ => AddLegacyAdventurer(api, "Twin")).ToList();
        var adventureId = AddUnlinkedAdventure(api, "Twin");
        var service = api.CreateService();

        await service.AdventureSave(await service.GetAdventure(adventureId));
        var reloaded = await service.GetAdventure(adventureId);

        Assert.Equal(0, reloaded.Adventurer.Id);
        Assert.Equal("Twin", reloaded.Adventurer.Name);
        Assert.Equal(0, api.Adventure(adventureId).adventurer_id);
        foreach (var id in ids)
        {
            Assert.True(await service.AdventurerDelete(id));
        }
    }
}

using System.Text;
using c5m._2d6Dungeon;

namespace _2d6_dungeon_service.Tests;

/// <summary>A few end-to-end checks of the export file, the reader and both importers (#286).</summary>
public class SaveImportCoreSmokeTests
{
    private static async Task<(SaveStore Store, SqliteD6Service Service, int AdventureId, int AdventurerId)> Seeded()
    {
        var store = SaveStore.InMemory();
        var service = store.CreateService();

        var player = SaveSamples.FullAdventurer();
        var adventurerId = await service.AdventurerCreate(player);

        var game = new Adventure { Name = "Smoke adventure" };
        game.Adventurer = await service.GetAdventurer(adventurerId);
        game.Adventurer.Rations = 0;
        await service.AdventureSave(game);
        store.Execute("UPDATE adventures SET last_saved_datetime = '2020-01-02 03:04' WHERE id = $id", ("$id", game.Id));

        return (store, service, game.Id, adventurerId);
    }

    [Fact]
    public async Task ExportAll_ThenImportIntoSqlite_CreatesNewLinkedRecordsAndKeepsDate()
    {
        var (store, service, adventureId, _) = await Seeded();
        using var _s = store;

        var file = await SaveExporter.ExportAllAsync(service);
        Assert.Equal(1, file.AdventurerCount);
        Assert.Equal(1, file.AdventureCount);
        Assert.NotEqual(0xEF, file.Bytes[0]);

        var bundle = SaveBundleReader.Read(file.Bytes);
        var result = await service.ImportAsync(bundle);

        Assert.True(result.Succeeded, result.Error);
        var newAdventure = await service.GetAdventure(result.AdventureIds[0]);
        Assert.NotEqual(adventureId, newAdventure.Id);
        Assert.Equal(result.AdventurerIds[0], newAdventure.Adventurer.Id);
        Assert.Equal(0, newAdventure.Adventurer.Rations);
        Assert.Equal("2020-01-02 03:04", store.Row("adventures", newAdventure.Id)["last_saved_datetime"]);
        Assert.Equal(2, store.Scalar<long>("SELECT COUNT(*) FROM adventurers"));
    }

    [Fact]
    public async Task ImportIntoHttp_CreatesRowsWithNewIds()
    {
        var (store, service, _, _) = await Seeded();
        using var _s = store;

        var file = await SaveExporter.ExportAllAsync(service);
        var api = new FakeDataApi();
        var result = await api.CreateService().ImportAsync(SaveBundleReader.Read(file.Bytes));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(1, api.Count("adventurer"));
        Assert.Equal(1, api.Count("adventure"));
        var row = api.Adventure(result.AdventureIds[0]);
        Assert.Equal(result.AdventurerIds[0], row.adventurer_id);
        Assert.Equal("2020-01-02 03:04", row.last_saved_datetime);
        Assert.Equal(result.AdventureIds[0], SaveCodec.DecodeAdventure(row.serialiazedObj).Id);
    }

    [Fact]
    public async Task ImportIntoHttp_WhenAWriteFails_RemovesWhatItCreated()
    {
        var (store, service, _, _) = await Seeded();
        using var _s = store;

        var file = await SaveExporter.ExportAllAsync(service);
        var api = new FakeDataApi
        {
            Fail = request => request.Method == HttpMethod.Put && request.RequestUri!.AbsolutePath.Contains("adventure/")
                ? System.Net.HttpStatusCode.InternalServerError
                : null
        };
        var result = await api.CreateService().ImportAsync(SaveBundleReader.Read(file.Bytes));

        Assert.False(result.Succeeded);
        Assert.EndsWith("Nothing was imported.", result.Error);
        Assert.Empty(result.LeftBehind);
        Assert.Equal(0, api.Count("adventurer"));
        Assert.Equal(0, api.Count("adventure"));
    }

    [Theory]
    [InlineData("not json", "not valid JSON")]
    [InlineData("{\"format\":\"other\",\"formatVersion\":1}", "not a 2d6 Dungeon save file")]
    [InlineData("{\"format\":\"2d6-dungeon-save\",\"formatVersion\":2,\"adventurers\":[]}", "newer version")]
    [InlineData("{\"format\":\"2d6-dungeon-save\",\"formatVersion\":1}", "no adventurers")]
    [InlineData("{\"format\":\"2d6-dungeon-save\",\"formatVersion\":1,\"adventurers\":[null]}", "not an object")]
    [InlineData("{\"format\":\"2d6-dungeon-save\",\"formatVersion\":1,\"adventurers\":[{\"ref\":1,\"serialiazedObj\":\"!!\"}]}", "Base64")]
    public void Read_RejectsWithAMessageEndingNothingWasImported(string json, string expected)
    {
        var ex = Assert.Throws<SaveFileException>(() => SaveBundleReader.Read(Encoding.UTF8.GetBytes(json)));

        Assert.Contains(expected, ex.Message);
        Assert.EndsWith("Nothing was imported.", ex.Message);
    }
}

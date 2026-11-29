using System.Globalization;
using System.Net;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// The HTTP provider against the provider behaviour table of ADR 0001: unknown IDs, paging, failures,
/// loading rules and the repair of lost members.
/// </summary>
public class D6ServiceStorageTests
{
    private static Adventure NewAdventure(Adventurer player) => new() { Adventurer = player };

    private static AdventureDTO AdventureRow(Adventurer embedded, int adventurerId)
    {
        var row = new AdventureDTO(NewAdventure(embedded));
        row.adventurer_id = adventurerId;
        return row;
    }

    [Fact]
    public async Task ZeroRations_StayZeroThroughTheProvider()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var player = SaveSamples.FullAdventurer();
        player.Rations = 0;

        var saved = await service.AdventureSave(NewAdventure(player));
        var first = await service.GetAdventure(saved.Id);
        await service.AdventureSave(first);
        var second = await service.GetAdventure(saved.Id);

        Assert.Equal(0, first.Adventurer.Rations);
        Assert.Equal(0, second.Adventurer.Rations);
        Assert.Equal(1, api.Count("adventure"));
    }

    [Fact]
    public async Task AdventureStartedFromAPickedAdventurer_KeepsEveryMember()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var adventurerId = api.Add(new AdventurerDTO(SaveSamples.FullAdventurer()));

        var picked = await service.GetAdventurer(adventurerId);
        var saved = await service.AdventureSave(NewAdventure(picked));
        var loaded = await service.GetAdventure(saved.Id);

        var expected = SaveSamples.FullAdventurer();
        expected.Id = adventurerId;
        Assert.Equal(
            SaveCodec.Encode(expected),
            SaveCodec.Encode(loaded.Adventurer));
    }

    [Fact]
    public async Task AdventureSave_WritesAnInvariantDate()
    {
        var api = new FakeDataApi();
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");

            var saved = await api.CreateService().AdventureSave(NewAdventure(new Adventurer("A")));

            var stored = DateTime.ParseExact(api.Adventure(saved.Id).last_saved_datetime, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            Assert.InRange(stored, DateTime.Now.AddMinutes(-2), DateTime.Now.AddMinutes(1));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task AdventureSave_WhenNoRowMatches_Throws()
    {
        var adventure = NewAdventure(new Adventurer("A"));
        adventure.Id = 42;

        await Assert.ThrowsAsync<HttpRequestException>(() => new FakeDataApi().CreateService().AdventureSave(adventure));
    }

    [Fact]
    public async Task GetAdventure_RestoresLostMembersFromTheLinkedRow()
    {
        var api = new FakeDataApi();
        var adventurerId = api.Add(new AdventurerDTO(SaveSamples.FullAdventurer()));
        var id = api.Add(new AdventureDTO { adventurer_id = adventurerId, serialiazedObj = SaveSamples.Fixture("adventure-v1-lost-weapon.txt") });

        var loaded = await api.CreateService().GetAdventure(id);

        Assert.Equal("Dagger", loaded.Adventurer.Weapon?.Name);
        Assert.Equal(2, loaded.Adventurer.AppliedRunes);
        Assert.Equal("Fixture Hero", loaded.Adventurer.Name);
        Assert.Equal(0, loaded.Adventurer.Rations);
    }

    [Fact]
    public async Task GetAdventure_WithoutALink_DoesNotRepairOrMatchByName()
    {
        var api = new FakeDataApi();
        var player = SaveSamples.FullAdventurer();
        api.Add(new AdventurerDTO(player));
        var lost = SaveSamples.FullAdventurer();
        lost.Weapon = null;
        var id = api.Add(AdventureRow(lost, adventurerId: 0));

        var loaded = await api.CreateService().GetAdventure(id);

        Assert.Null(loaded.Adventurer.Weapon);
        Assert.Single(api.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("eyJTY2hlbWFWZXJzaW9uIjoyfQ==")] // {"SchemaVersion":2}
    public async Task GetAdventure_WhenTheLinkedRowIsMissingOrUnreadable_LoadsWithoutRepair(string? adventurerBlob)
    {
        var api = new FakeDataApi();
        var adventurerId = adventurerBlob is null ? 99 : api.Add(new AdventurerDTO { serialiazedObj = adventurerBlob });
        var lost = SaveSamples.FullAdventurer();
        lost.Weapon = null;
        var id = api.Add(AdventureRow(lost, adventurerId));

        var loaded = await api.CreateService().GetAdventure(id);

        Assert.Null(loaded.Adventurer.Weapon);
    }

    [Fact]
    public async Task GetAdventure_WithANewerSave_IsRejectedWithoutWriting()
    {
        var api = new FakeDataApi();
        var id = api.Add(new AdventureDTO { serialiazedObj = SaveSamples.Blob("{\"SchemaVersion\":2}") });

        await Assert.ThrowsAsync<UnsupportedSaveVersionException>(() => api.CreateService().GetAdventure(id));

        Assert.All(api.Requests, request => Assert.StartsWith("GET ", request));
    }

    [Fact]
    public async Task Get_WithAnUnknownId_ThrowsInvalidOperationException()
    {
        var service = new FakeDataApi().CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetAdventure(5));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetAdventurer(5));
    }

    [Fact]
    public async Task AdventureDelete_ReturnsTrueOnlyWhenARowWasDeleted()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var id = api.Add(new AdventureDTO());
        api.Add(new AdventurerDTO());

        Assert.True(await service.AdventureDelete(id));
        Assert.False(await service.AdventureDelete(id));
        Assert.Equal(1, api.Count("adventurer"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task AdventureDelete_WithAnIdOfZeroOrLess_ReturnsFalse(int id)
    {
        var api = new FakeDataApi();

        Assert.False(await api.CreateService().AdventureDelete(id));
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Delete_And_Save_ThrowOnFailuresOtherThanNotFound()
    {
        var api = new FakeDataApi { Fail = _ => HttpStatusCode.InternalServerError };
        var service = api.CreateService();

        await Assert.ThrowsAsync<HttpRequestException>(() => service.AdventureDelete(1));
        await Assert.ThrowsAsync<HttpRequestException>(() => service.AdventurerDelete(1));
        await Assert.ThrowsAsync<HttpRequestException>(() => service.SaveAdventurer(new Adventurer { Id = 1 }));
        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetSaveGameCount());
    }

    [Fact]
    public async Task SaveAdventurer_ReturnsFalseWhenNoRowMatches()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var id = api.Add(new AdventurerDTO());

        Assert.True(await service.SaveAdventurer(new Adventurer("A") { Id = id }));
        Assert.False(await service.SaveAdventurer(new Adventurer("B") { Id = id + 1 }));
    }

    [Fact]
    public async Task CountAndPreviews_ReadEveryPage()
    {
        var api = new FakeDataApi { PageSize = 100 };
        var service = api.CreateService();
        for (var i = 0; i < 205; i++)
        {
            api.Add(new AdventureDTO { name = $"adventure {i}" });
            api.Add(new AdventurerDTO { name = $"adventurer {i}" });
        }

        var adventures = (await service.GetAdventurePreviews())!.value;
        var adventurers = (await service.GetAdventurerPreviews())!.value;

        Assert.Equal(205, await service.GetSaveGameCount());
        Assert.Equal(Enumerable.Range(1, 205), adventures.Select(a => a.id));
        Assert.Equal(Enumerable.Range(1, 205), adventurers.Select(a => a.id));
        Assert.All(api.Requests, request => Assert.Contains("$select=id,name,", request));
    }

    [Fact]
    public async Task CountAndPreviews_WithNoRows_AreEmpty()
    {
        var service = new FakeDataApi().CreateService();

        Assert.Equal(0, await service.GetSaveGameCount());
        Assert.Empty((await service.GetAdventurerPreviews())!.value);
    }

    [Fact]
    public async Task GetSaveGameCount_WhenALaterPageFails_Throws()
    {
        var api = new FakeDataApi
        {
            PageSize = 1,
            Fail = request => request.RequestUri!.Query.Contains("$after") ? HttpStatusCode.BadGateway : null
        };
        api.Add(new AdventureDTO());
        api.Add(new AdventureDTO());

        await Assert.ThrowsAsync<HttpRequestException>(() => api.CreateService().GetSaveGameCount());
    }

    [Fact]
    public async Task AdventurerDelete_WithAnUnknownId_ReturnsFalse()
    {
        Assert.False(await new FakeDataApi().CreateService().AdventurerDelete(5));
    }

    [Fact]
    public async Task AdventurerDelete_WhenUsedByAnAdventureOnALaterPage_ReturnsFalse()
    {
        var api = new FakeDataApi { PageSize = 2 };
        var id = api.Add(new AdventurerDTO { name = "Busy" });
        api.Add(new AdventureDTO());
        api.Add(new AdventureDTO());
        api.Add(new AdventureDTO { adventurer_id = id });

        Assert.False(await api.CreateService().AdventurerDelete(id));
        Assert.Equal(1, api.Count("adventurer"));
    }

    [Fact]
    public async Task AdventurerDelete_WhenUnused_DeletesEvenIfTheSaveBlobIsUnreadable()
    {
        var api = new FakeDataApi();
        var id = api.Add(new AdventurerDTO { name = "Broken", serialiazedObj = "not base64!" });

        Assert.True(await api.CreateService().AdventurerDelete(id));
        Assert.Equal(0, api.Count("adventurer"));
    }

    [Fact]
    public async Task AdventurerDelete_WhenTheRowDisappearsBeforeTheDelete_ReturnsFalse()
    {
        var api = new FakeDataApi { Fail = request => request.Method == HttpMethod.Delete ? HttpStatusCode.NotFound : null };
        var id = api.Add(new AdventurerDTO());

        Assert.False(await api.CreateService().AdventurerDelete(id));
    }
}

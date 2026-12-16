using System.Net;
using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using static _2d6_dungeon_service.Tests.SaveFileKit;

namespace _2d6_dungeon_service.Tests;

public class SqliteImportInMemoryFaultTests : SqliteImportFaultTests
{
    internal override SaveStore NewStore() => SaveStore.InMemory();
}

public class SqliteImportTempFileFaultTests : SqliteImportFaultTests
{
    internal override SaveStore NewStore() => SaveStore.TempFile();
}

/// <summary>
/// "SQLite import is all or nothing", proved by making the database fail on the Nth insert or update of the import
/// with a trigger, not by reading the code.
/// </summary>
public abstract class SqliteImportFaultTests : IDisposable
{
    private SqliteTarget? target;

    internal abstract SaveStore NewStore();

    private SqliteTarget Target => target ??= new SqliteTarget(NewStore());

    public void Dispose()
    {
        target?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static JsonObject ThreeAndThree()
    {
        var adventurers = new JsonArray();
        var adventures = new JsonArray();
        for (var i = 1; i <= 3; i++)
        {
            adventurers.Add(AdventurerEntry(i, Hero($"Hero {i}")));
            adventures.Add(AdventureEntry(i, Game($"Game {i}")));
        }

        return Envelope(adventurers, adventures);
    }

    private async Task SeedExisting()
    {
        var id = await Target.Service.AdventurerCreate(Hero("Existing"));
        await Target.Service.AdventureSave(Game("Existing game", await Target.Service.GetAdventurer(id)));
    }

    private (string Adventurers, string Adventures) Dump() => (
        Target.Store.Scalar<string>("SELECT group_concat(id || ':' || name || ':' || serialiazedObj, '|') FROM adventurers"),
        Target.Store.Scalar<string>("SELECT group_concat(id || ':' || name || ':' || adventurer_id || ':' || last_saved_datetime || ':' || serialiazedObj, '|') FROM adventures"));

    private async Task<SaveImportResult> Import(JsonNode file) => await Target.Importer.ImportAsync(SaveBundleReader.Read(Bytes(file)));

    private async Task AssertRolledBack(string triggerSql)
    {
        await SeedExisting();
        var before = Dump();
        Target.Store.Execute(triggerSql);

        var result = await Import(ThreeAndThree());

        Assert.False(result.Succeeded);
        Assert.StartsWith("The saves could not be written to the device (", result.Error);
        Assert.Contains("injected failure", result.Error);
        Assert.EndsWith(" Nothing was imported.", result.Error);
        Assert.Empty(result.AdventurerIds);
        Assert.Empty(result.AdventureIds);
        Assert.Empty(result.LeftBehind);
        Assert.Equal(1, Target.AdventurerCount);
        Assert.Equal(1, Target.AdventureCount);
        Assert.Equal(before, Dump());

        // The database still works and the same import succeeds once the fault is gone
        Target.Store.Execute("DROP TRIGGER boom");
        var retry = await Import(ThreeAndThree());
        Assert.True(retry.Succeeded, retry.Error);
        Assert.Equal(4, Target.AdventurerCount);
        Assert.Equal(4, Target.AdventureCount);
    }

    [Theory]
    [InlineData(1)] // the first new adventurer
    [InlineData(2)] // a middle adventurer
    [InlineData(3)] // the last adventurer: every adventurer written, no adventure
    public Task AFailureOnTheNthAdventurerInsert_LeavesTheDatabaseAsItWas(int nth) => AssertRolledBack(
        $"CREATE TRIGGER boom BEFORE INSERT ON adventurers WHEN (SELECT COUNT(*) FROM adventurers) >= {nth} BEGIN SELECT RAISE(ABORT, 'injected failure'); END;");

    [Theory]
    [InlineData(1)] // all adventurers written, the first adventure fails
    [InlineData(2)]
    [InlineData(3)] // the last adventure fails: everything else was written
    public Task AFailureOnTheNthAdventureInsert_RollsBackTheAdventurersToo(int nth) => AssertRolledBack(
        $"CREATE TRIGGER boom BEFORE INSERT ON adventures WHEN (SELECT COUNT(*) FROM adventures) >= {nth} BEGIN SELECT RAISE(ABORT, 'injected failure'); END;");

    [Fact]
    public Task AFailureWhenTheLastAdventureRowIsWritten_RollsBackEverythingBefore() => AssertRolledBack(
        "CREATE TRIGGER boom BEFORE UPDATE ON adventures WHEN NEW.name = 'Game 3' BEGIN SELECT RAISE(ABORT, 'injected failure'); END;");

    [Fact]
    public Task AFailureWhenAnAdventurerRowIsWritten_RollsBackEverythingBefore() => AssertRolledBack(
        "CREATE TRIGGER boom BEFORE UPDATE ON adventurers WHEN NEW.name = 'Hero 2' BEGIN SELECT RAISE(ABORT, 'injected failure'); END;");

    [Fact]
    public async Task AnImportThatSucceeds_IsVisibleToANewProvider_AsAfterARestart()
    {
        var result = await Import(ThreeAndThree());

        Assert.True(result.Succeeded, result.Error);
        var restarted = Target.Store.CreateService();
        Assert.Equal(3, (await restarted.GetAdventurePreviews())!.value.Count);
        Assert.Equal(3, (await restarted.GetAdventurerPreviews())!.value.Count);
    }
}

/// <summary>
/// The web provider is not atomic: on a failure it deletes what it created, newest first, adventures before adventurers,
/// and reports the rows it could not delete.
/// </summary>
public class HttpImportFailureTests
{
    private static JsonObject TwoAndTwo()
    {
        var adventurers = new JsonArray(AdventurerEntry(1, Hero("Hero 1")), AdventurerEntry(2, Hero("Hero 2")));
        var adventures = new JsonArray(AdventureEntry(1, Game("Game 1")), AdventureEntry(2, Game("Game 2")));
        return Envelope(adventurers, adventures);
    }

    private static async Task<(FakeDataApi Api, D6Service Service)> Seeded()
    {
        var api = new FakeDataApi();
        var service = api.CreateService();
        var id = await service.AdventurerCreate(Hero("Existing"));
        await service.AdventureSave(Game("Existing game", await service.GetAdventurer(id)));
        api.Requests.Clear();
        return (api, service);
    }

    private static Task<SaveImportResult> Run(D6Service service, JsonNode file) => service.ImportAsync(SaveBundleReader.Read(Bytes(file)));

    private static bool Is(HttpRequestMessage r, HttpMethod method, string pathEnd) =>
        r.Method == method && r.RequestUri!.AbsolutePath.EndsWith(pathEnd);

    [Fact]
    public async Task AFailedAdventureCreate_DeletesEveryRowCreated_NewestFirst_AdventuresBeforeAdventurers()
    {
        var (api, service) = await Seeded();
        var posts = 0;
        api.Fail = r => Is(r, HttpMethod.Post, "/api/adventure") && ++posts == 2 ? HttpStatusCode.InternalServerError : null;

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.StartsWith("The saves could not be written to the server (", result.Error);
        Assert.EndsWith(" Nothing was imported.", result.Error);
        Assert.Empty(result.LeftBehind);
        Assert.Empty(result.AdventurerIds);
        Assert.Empty(result.AdventureIds);
        Assert.Equal(1, api.Count("adventurer"));
        Assert.Equal(1, api.Count("adventure"));
        Assert.Equal(
            new[] { "DELETE /api/adventure/id/2", "DELETE /api/adventurer/id/3", "DELETE /api/adventurer/id/2" },
            api.Requests.Where(r => r.StartsWith("DELETE")).ToArray());
    }

    [Theory]
    [InlineData("POST", "/api/adventurer", 1)]
    [InlineData("POST", "/api/adventurer", 2)]
    [InlineData("PUT", "/api/adventurer/id/", 1)]
    [InlineData("PUT", "/api/adventurer/id/", 2)]
    [InlineData("POST", "/api/adventure", 1)]
    [InlineData("PUT", "/api/adventure/id/", 1)]
    [InlineData("PUT", "/api/adventure/id/", 2)]
    public async Task AFailureAtAnyStep_LeavesNothingBehind_AndTouchesNoOtherRow(string method, string path, int nth)
    {
        var (api, service) = await Seeded();
        var seen = 0;
        api.Fail = r => r.Method.Method == method && r.RequestUri!.AbsolutePath.Contains(path) && ++seen == nth
            ? HttpStatusCode.BadGateway
            : null;
        var existingAdventurer = api.Adventurer(1).serialiazedObj;
        var existingAdventure = api.Adventure(1).serialiazedObj;

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.EndsWith(" Nothing was imported.", result.Error);
        Assert.Empty(result.LeftBehind);
        Assert.Equal(1, api.Count("adventurer"));
        Assert.Equal(1, api.Count("adventure"));
        Assert.Equal(existingAdventurer, api.Adventurer(1).serialiazedObj);
        Assert.Equal(existingAdventure, api.Adventure(1).serialiazedObj);
    }

    [Fact]
    public async Task AFailureOnTheVeryFirstRequest_CreatesNothing_AndDeletesNothing()
    {
        var (api, service) = await Seeded();
        api.Fail = _ => HttpStatusCode.ServiceUnavailable;

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.Empty(result.LeftBehind);
        Assert.EndsWith(" Nothing was imported.", result.Error);
    }

    [Fact]
    public async Task RowsThatCannotBeDeleted_AreListedInLeftBehind_AndTheMessageSaysSoInsteadOfNothingWasImported()
    {
        var (api, service) = await Seeded();
        var posts = 0;
        api.Fail = r =>
        {
            if (Is(r, HttpMethod.Post, "/api/adventure") && ++posts == 2)
                return HttpStatusCode.InternalServerError;

            // The cleanup cannot delete the first created adventure or adventurer 3
            return r.Method == HttpMethod.Delete && (r.RequestUri!.AbsolutePath.EndsWith("/api/adventure/id/2") || r.RequestUri.AbsolutePath.EndsWith("/api/adventurer/id/3"))
                ? HttpStatusCode.InternalServerError
                : null;
        };

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.Equal(new[] { "adventure 2", "adventurer 3" }, result.LeftBehind);
        Assert.Contains("Some of what was created could not be removed: adventure 2, adventurer 3.", result.Error);
        Assert.DoesNotContain("Nothing was imported", result.Error);
        // Rows that could be deleted are gone, the others remain and are named
        Assert.Equal(2, api.Count("adventurer"));
        Assert.Equal(2, api.Count("adventure"));
    }

    [Fact]
    public async Task AServerThatThrows_IsAFailedResult_NotAnException_AndEverythingItCannotDeleteIsReported()
    {
        var (api, service) = await Seeded();
        var calls = 0;
        // The server goes away after the two adventurers and the first adventure were written
        api.Fail = _ => ++calls > 6 ? throw new HttpRequestException("connection refused") : null;

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.Contains("connection refused", result.Error);
        Assert.Equal(new[] { "adventure 2", "adventurer 3", "adventurer 2" }, result.LeftBehind);
    }

    [Fact]
    public async Task ADatabaseThatIsDownFromTheStart_IsAFailedResult_WithNothingCreated()
    {
        var (api, service) = await Seeded();
        api.Fail = _ => throw new HttpRequestException("no route to host");

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.Empty(result.LeftBehind);
        Assert.Equal("The saves could not be written to the server (no route to host). Nothing was imported.", result.Error);
        Assert.Equal(1, api.Count("adventurer"));
    }

    [Fact]
    public async Task ACreateAnsweredWithoutAnId_IsAFailure()
    {
        var (api, service) = await Seeded();
        api.Fail = r => Is(r, HttpMethod.Post, "/api/adventurer") ? HttpStatusCode.Created : null;

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.EndsWith(" Nothing was imported.", result.Error);
        Assert.Equal(1, api.Count("adventurer"));
    }

    [Theory]
    [InlineData("{\"value\":[{\"id\":0}]}")]
    [InlineData("{\"value\":[]}")]
    [InlineData("{}")]
    public async Task ACreateAnsweredWithAnIdThatIsNotAnId_IsAFailure(string body)
    {
        var (api, service) = await Seeded();
        api.Override = r => Is(r, HttpMethod.Post, "/api/adventurer")
            ? new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") }
            : null;

        var result = await Run(service, TwoAndTwo());

        Assert.False(result.Succeeded);
        Assert.Contains("The server did not return the new ID", result.Error);
        Assert.EndsWith(" Nothing was imported.", result.Error);
        Assert.Equal(1, api.Count("adventurer"));
    }

    [Fact]
    public async Task AfterAFailedImport_TheSameBundleImportsCleanly()
    {
        var (api, service) = await Seeded();
        var bundle = SaveBundleReader.Read(Bytes(TwoAndTwo()));
        var posts = 0;
        api.Fail = r => Is(r, HttpMethod.Post, "/api/adventure") && ++posts == 1 ? HttpStatusCode.InternalServerError : null;

        var failed = await service.ImportAsync(bundle);
        var retry = await service.ImportAsync(bundle);

        Assert.False(failed.Succeeded);
        Assert.True(retry.Succeeded, retry.Error);
        Assert.Equal(3, api.Count("adventurer"));
        Assert.Equal(3, api.Count("adventure"));
    }
}

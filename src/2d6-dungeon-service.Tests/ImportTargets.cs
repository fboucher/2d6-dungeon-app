using c5m._2d6Dungeon;

namespace _2d6_dungeon_service.Tests;

/// <summary>One provider under test, seen the same way: its ID6Service, its importer and the raw rows it stored.</summary>
internal abstract class ImportTarget : IDisposable
{
    public abstract ID6Service Service { get; }

    public abstract ISaveImporter Importer { get; }

    public abstract int AdventurerCount { get; }

    public abstract int AdventureCount { get; }

    public abstract AdventurerDTO AdventurerRow(int id);

    public abstract AdventureDTO AdventureRow(int id);

    public abstract int Add(AdventurerDTO row);

    public abstract int Add(AdventureDTO row);

    public abstract void SetDate(int adventureId, string value);

    /// <summary>Every request made to the server, for the web provider; empty for a database.</summary>
    public virtual IReadOnlyList<string> Requests => Array.Empty<string>();

    /// <summary>Makes the list of adventurers fail to load.</summary>
    public abstract void BreakAdventurerList();

    public abstract void Dispose();

    public IReadOnlyList<int> AdventurerIds() => Enumerable.Range(1, 1000).Where(Exists(AdventurerRow)).ToList();

    private static Func<int, bool> Exists<T>(Func<int, T> row) => id =>
    {
        try { row(id); return true; }
        catch { return false; }
    };
}

internal sealed class SqliteTarget : ImportTarget
{
    public SqliteTarget(SaveStore store)
    {
        Store = store;
        Sqlite = store.CreateService();
        Sqlite.InitializeAsync().GetAwaiter().GetResult();
    }

    public SaveStore Store { get; }

    public SqliteD6Service Sqlite { get; }

    public override ID6Service Service => Sqlite;

    public override ISaveImporter Importer => Sqlite;

    public override int AdventurerCount => (int)Store.Scalar<long>("SELECT COUNT(*) FROM adventurers");

    public override int AdventureCount => (int)Store.Scalar<long>("SELECT COUNT(*) FROM adventures");

    public override AdventurerDTO AdventurerRow(int id)
    {
        var row = Store.Row("adventurers", id);
        return new AdventurerDTO
        {
            id = (int)(long)row["id"],
            name = (string)row["name"],
            level = (int)(long)row["level"],
            xp = (int)(long)row["xp"],
            serialiazedObj = (string)row["serialiazedObj"]
        };
    }

    public override AdventureDTO AdventureRow(int id)
    {
        var row = Store.Row("adventures", id);
        return new AdventureDTO
        {
            id = (int)(long)row["id"],
            name = (string)row["name"],
            adventurer_id = (int)(long)row["adventurer_id"],
            level = (int)(long)row["level"],
            last_saved_datetime = (string)row["last_saved_datetime"],
            serialiazedObj = (string)row["serialiazedObj"]
        };
    }

    public override int Add(AdventurerDTO row) => Store.AddAdventurer(row);

    public override int Add(AdventureDTO row) => Store.AddAdventure(row);

    public override void SetDate(int adventureId, string value) =>
        Store.Execute("UPDATE adventures SET last_saved_datetime = $d WHERE id = $id", ("$d", value), ("$id", adventureId));

    public override void BreakAdventurerList() => Store.Execute("ALTER TABLE adventurers RENAME TO adventurers_gone");

    public override void Dispose() => Store.Dispose();
}

internal sealed class HttpTarget : ImportTarget
{
    public HttpTarget()
    {
        Api = new FakeDataApi();
        Http = Api.CreateService();
    }

    public FakeDataApi Api { get; }

    public D6Service Http { get; }

    public override ID6Service Service => Http;

    public override ISaveImporter Importer => Http;

    public override int AdventurerCount => Api.Count("adventurer");

    public override int AdventureCount => Api.Count("adventure");

    public override AdventurerDTO AdventurerRow(int id) => Api.Adventurer(id);

    public override AdventureDTO AdventureRow(int id) => Api.Adventure(id);

    public override int Add(AdventurerDTO row) => Api.Add(row);

    public override int Add(AdventureDTO row) => Api.Add(row);

    public override void SetDate(int adventureId, string value) => Api.SetDate(adventureId, value);

    public override IReadOnlyList<string> Requests => Api.Requests;

    public override void BreakAdventurerList() =>
        Api.Fail = request => request.Method == HttpMethod.Get && request.RequestUri!.AbsolutePath.EndsWith("api/adventurer") ? System.Net.HttpStatusCode.InternalServerError : null;

    public override void Dispose() { }
}

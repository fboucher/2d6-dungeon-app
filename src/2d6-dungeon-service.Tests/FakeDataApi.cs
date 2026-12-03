using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using Microsoft.Extensions.Logging.Abstractions;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// In-memory stand-in for the parts of Data API Builder that D6Service uses for saves: GET returns 200 with an
/// empty list for an unknown ID, PUT and DELETE return 404, and lists are paged with an absolute nextLink.
/// </summary>
internal class FakeDataApi : HttpMessageHandler
{
    private readonly Dictionary<string, SortedDictionary<int, JsonObject>> tables = new()
    {
        ["adventure"] = new(),
        ["adventurer"] = new()
    };

    public int PageSize { get; set; } = 100;

    /// <summary>Requests for which this returns a status are answered with it.</summary>
    public Func<HttpRequestMessage, HttpStatusCode?>? Fail { get; set; }

    /// <summary>Requests for which this returns a response are answered with it, before any row is touched.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage?>? Override { get; set; }

    public List<string> Requests { get; } = new();

    public D6Service CreateService() =>
        new(new HttpClient(this) { BaseAddress = new Uri("http://dab.test/") }, NullLogger<D6Service>.Instance);

    public int Count(string table) => tables[table].Count;

    public int Add(AdventureDTO row) => Insert("adventure", JsonSerializer.SerializeToNode(row)!.AsObject());

    public int Add(AdventurerDTO row) => Insert("adventurer", JsonSerializer.SerializeToNode(row)!.AsObject());

    public AdventureDTO Adventure(int id) => tables["adventure"][id].Deserialize<AdventureDTO>()!;

    public AdventurerDTO Adventurer(int id) => tables["adventurer"][id].Deserialize<AdventurerDTO>()!;

    /// <summary>Changes the column only, as a repair made in the database would.</summary>
    public void SetAdventurerLink(int adventureId, int adventurerId) => tables["adventure"][adventureId]["adventurer_id"] = adventurerId;

    /// <summary>Changes the saved date column only.</summary>
    public void SetDate(int adventureId, string value) => tables["adventure"][adventureId]["last_saved_datetime"] = value;

    /// <summary>Every non-empty save blob sent by a POST or PUT.</summary>
    public List<string> WrittenBlobs { get; } = new();

    private int Insert(string table, JsonObject row)
    {
        var id = tables[table].Count == 0 ? 1 : tables[table].Keys.Max() + 1;
        row["id"] = id;
        tables[table][id] = row;
        return id;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add($"{request.Method} {request.RequestUri!.PathAndQuery}");

        if (Fail?.Invoke(request) is { } status)
            return new HttpResponseMessage(status);

        if (Override?.Invoke(request) is { } custom)
            return custom;

        // "api/{table}" or "api/{table}/id/{id}"
        var segments = request.RequestUri.AbsolutePath.Trim('/').Split('/');
        var rows = tables[segments[1]];
        int? id = segments.Length == 4 ? int.Parse(segments[3]) : null;
        var body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken))!.AsObject();
        if (body?["serialiazedObj"]?.GetValue<string>() is { Length: > 0 } written)
            WrittenBlobs.Add(written);

        if (request.Method == HttpMethod.Get && id is null)
        {
            var query = request.RequestUri.Query.TrimStart('?').Split('&');
            var offset = query.FirstOrDefault(q => q.StartsWith("$after=")) is { } after ? int.Parse(after[7..]) : 0;
            // A host the client cannot reach, as behind a proxy: only the query is usable
            var next = offset + PageSize < rows.Count
                ? $"http://elsewhere.test/api/{segments[1]}?{query[0]}&$after={offset + PageSize}"
                : null;
            return Json(HttpStatusCode.OK, rows.Values.Skip(offset).Take(PageSize), next);
        }

        if (request.Method == HttpMethod.Get)
            return Json(HttpStatusCode.OK, rows.TryGetValue(id!.Value, out var found) ? new[] { found } : Array.Empty<JsonObject>());

        if (request.Method == HttpMethod.Post)
        {
            var newId = Insert(segments[1], body!);
            return Json(HttpStatusCode.Created, new[] { rows[newId] });
        }

        if (!rows.ContainsKey(id!.Value))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        if (request.Method == HttpMethod.Delete)
        {
            rows.Remove(id.Value);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        body!["id"] = id.Value;
        rows[id.Value] = body;
        return Json(HttpStatusCode.OK, new[] { body });
    }

    private static HttpResponseMessage Json(HttpStatusCode status, IEnumerable<JsonObject> value, string? nextLink = null)
    {
        var json = JsonSerializer.Serialize(new { value, nextLink });
        return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

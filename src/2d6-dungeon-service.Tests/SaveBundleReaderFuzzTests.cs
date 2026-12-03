using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using static _2d6_dungeon_service.Tests.SaveFileKit;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// "All failures are messages, none is a stack trace" (#286, design section 3): every member of a web save blob is replaced
/// in turn by values of the wrong type, and the reader must either accept the file or reject it with a SaveFileException,
/// never throw anything else.
/// </summary>
public class SaveBundleReaderFuzzTests
{
    private static readonly Func<JsonNode?>[] Replacements =
    {
        () => null,
        () => JsonValue.Create("text"),
        () => JsonValue.Create(1.5),
        () => JsonValue.Create(-1),
        () => JsonValue.Create(true),
        () => JsonValue.Create(99999999999L),
        () => new JsonArray(),
        () => new JsonArray(JsonValue.Create<string?>(null)),
        () => new JsonObject(),
        () => new JsonObject { ["Id"] = "x" },
    };

    private static IEnumerable<string> Paths(JsonNode? node, string path)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (key, child) in obj)
                {
                    var next = path + "/" + key;
                    yield return next;
                    foreach (var deeper in Paths(child, next))
                        yield return deeper;
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    var next = path + "/" + i;
                    yield return next;
                    foreach (var deeper in Paths(array[i], next))
                        yield return deeper;
                }

                break;
        }
    }

    private static void Replace(JsonNode root, string path, JsonNode? value)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var node = root;
        for (var i = 0; i < parts.Length - 1; i++)
            node = node is JsonArray a ? a[int.Parse(parts[i])]! : node[parts[i]]!;

        if (node is JsonArray last)
            last[int.Parse(parts[^1])] = value;
        else
            node![parts[^1]] = value;
    }

    private static void AssertOnlyMessages(string fixture, bool adventure)
    {
        var blob = SaveSamples.Fixture(fixture);
        var json = SaveSamples.Json(blob);
        var paths = Paths(JsonNode.Parse(json), "").ToList();
        Assert.True(paths.Count > 40, "the fixture should have many members");
        var accepted = 0;
        var rejected = 0;

        foreach (var path in paths)
        {
            foreach (var make in Replacements)
            {
                var edited = JsonNode.Parse(json)!;
                Replace(edited, path, make());
                var entry = adventure
                    ? RawAdventureEntry(0, SaveSamples.Blob(edited.ToJsonString()))
                    : RawAdventurerEntry(1, SaveSamples.Blob(edited.ToJsonString()));
                var file = adventure ? Envelope(adventures: new JsonArray(entry)) : Envelope(new JsonArray(entry));

                try
                {
                    SaveBundleReader.Read(Bytes(file));
                    accepted++;
                }
                catch (SaveFileException ex)
                {
                    rejected++;
                    Assert.EndsWith(" Nothing was imported.", ex.Message);
                }
                catch (Exception ex)
                {
                    Assert.Fail($"{fixture}: replacing {path} threw {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        Assert.True(accepted > 0 && rejected > 0, $"accepted {accepted}, rejected {rejected}");
    }

    [Fact]
    public void AnAdventureBlobWithAnyMemberOfTheWrongType_IsAcceptedOrRejectedWithAMessage() =>
        AssertOnlyMessages("adventure-v1.txt", adventure: true);

    [Fact]
    public void AnAdventurerBlobWithAnyMemberOfTheWrongType_IsAcceptedOrRejectedWithAMessage() =>
        AssertOnlyMessages("adventurer-v1.txt", adventure: false);

    [Fact]
    public void DeeplyNestedJson_IsRejectedWithAMessage()
    {
        var deep = new string('[', 5000) + new string(']', 5000);

        Assert.StartsWith("The file is not valid JSON", Rejected(System.Text.Encoding.UTF8.GetBytes(deep)).Message);
        Assert.StartsWith("The file is not valid JSON", Rejected(System.Text.Encoding.UTF8.GetBytes("{\"format\":" + deep + "}")).Message);
    }

    [Fact]
    public void ABlobWithDeeplyNestedJson_IsRejectedWithAMessage()
    {
        var deep = "{\"Adventurer\":" + new string('[', 3000) + new string(']', 3000) + "}";
        var file = Envelope(new JsonArray(RawAdventurerEntry(1, SaveSamples.Blob(deep))));

        Assert.Equal("Adventurer 1 ('Raw') has save data that cannot be read." + NothingImported, Rejected(file).Message);
    }
}

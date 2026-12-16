using System.Text;
using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;

namespace _2d6_dungeon_service.Tests;

/// <summary>Builds 2d6-dungeon-save files by hand for the reader and importer tests (#286), so a test controls every member.</summary>
internal static class SaveFileKit
{
    public static JsonObject Envelope(JsonArray? adventurers = null, JsonArray? adventures = null)
    {
        var root = new JsonObject { ["format"] = SaveBundleReader.Format, ["formatVersion"] = 1 };
        if (adventurers is not null)
            root["adventurers"] = adventurers;
        if (adventures is not null)
            root["adventures"] = adventures;

        return root;
    }

    public static JsonObject AdventurerEntry(int reference, Adventurer player, string? name = "") => new()
    {
        ["ref"] = reference,
        ["name"] = name is "" ? player.Name : name,
        ["level"] = player.Level,
        ["xp"] = player.XP,
        ["serialiazedObj"] = SaveCodec.Encode(player)
    };

    public static JsonObject AdventureEntry(int adventurerRef, Adventure game, string? date = "2021-03-04 05:06", string? name = "") => new()
    {
        ["adventurerRef"] = adventurerRef,
        ["name"] = name is "" ? game.Name : name,
        ["level"] = game.Dungeon.FloorLevel,
        ["last_saved_datetime"] = date,
        ["serialiazedObj"] = SaveCodec.Encode(game)
    };

    public static JsonObject RawAdventurerEntry(int reference, string blob) => new() { ["ref"] = reference, ["name"] = "Raw", ["serialiazedObj"] = blob };

    public static JsonObject RawAdventureEntry(int adventurerRef, string blob) =>
        new() { ["adventurerRef"] = adventurerRef, ["name"] = "Raw", ["last_saved_datetime"] = "2021-03-04 05:06", ["serialiazedObj"] = blob };

    public static byte[] Bytes(JsonNode node) => Encoding.UTF8.GetBytes(node.ToJsonString());

    public static Adventurer Hero(string name = "Hero", int rations = 3)
    {
        var player = SaveSamples.FullAdventurer();
        player.Id = 0;
        player.Name = name;
        player.Rations = rations;
        return player;
    }

    public static Adventure Game(string name = "Quest", Adventurer? player = null)
    {
        var game = new Adventure { Name = name, Adventurer = player ?? Hero() };
        game.Notes = "notes of " + name;
        return game;
    }

    /// <summary>A valid single-adventurer file.</summary>
    public static JsonObject OneAdventurer(string name = "Solo") =>
        Envelope(new JsonArray(AdventurerEntry(1, Hero(name))));

    public static SaveFileException Rejected(JsonNode file) => Rejected(Bytes(file));

    public static SaveFileException Rejected(byte[] file) => Assert.Throws<SaveFileException>(() => SaveBundleReader.Read(file));

    /// <summary>Asserts the verbatim user-facing message.</summary>
    public static void AssertRejected(JsonNode file, string expectedMessage) => Assert.Equal(expectedMessage, Rejected(file).Message);

    public const string NothingImported = " Nothing was imported.";

    /// <summary>The blob text with the member changed, for blobs that need a hand-made shape.</summary>
    public static string BlobWith(Adventure game, Func<JsonObject, JsonObject> edit)
    {
        var node = JsonNode.Parse(SaveSamples.Json(SaveCodec.Encode(game)))!.AsObject();
        return SaveSamples.Blob(edit(node).ToJsonString());
    }

    public static string BlobWith(Adventurer player, Func<JsonObject, JsonObject> edit)
    {
        var node = JsonNode.Parse(SaveSamples.Json(SaveCodec.Encode(player)))!.AsObject();
        return SaveSamples.Blob(edit(node).ToJsonString());
    }

    /// <summary>A copy of the game with every ID that an import must replace set to a hostile value, and no combat state.</summary>
    public static string Normalize(Adventure game)
    {
        var copy = SaveCodec.DecodeAdventure(SaveCodec.Encode(game));
        copy.Id = 0;
        copy.Adventurer.Id = 0;
        copy.CombatState = null;
        return SaveCodec.Encode(copy);
    }

    public static string Normalize(Adventurer player)
    {
        var copy = SaveCodec.DecodeAdventurer(SaveCodec.Encode(player));
        copy.Id = 0;
        return SaveCodec.Encode(copy);
    }
}

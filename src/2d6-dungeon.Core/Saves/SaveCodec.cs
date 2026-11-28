using System.Text;
using System.Text.Json;
using c5m._2d6Dungeon.Game;

namespace c5m._2d6Dungeon;

/// <summary>
/// Encoding of the serialiazedObj column, shared by every storage provider: Base64 of UTF-8 JSON written by
/// System.Text.Json with default options. Changing an option, a property name, an enum order or a private
/// field name is a breaking format change (docs/adr/0001-offline-data-storage.md, "Save storage contract").
/// Decoding returns the data as stored; see <see cref="AdventurerLoadRules"/> for what is applied on load.
/// </summary>
public static class SaveCodec
{
    /// <summary>
    /// Highest blob version this build reads. A blob without a SchemaVersion member is version 1,
    /// and version 1 does not write the member.
    /// </summary>
    public const int SchemaVersion = 1;

    private const string SchemaVersionMember = "SchemaVersion";

    public static string Encode(Adventurer player) => ToBase64(JsonSerializer.Serialize(player));

    public static string Encode(Adventure adventure) => ToBase64(JsonSerializer.Serialize(adventure));

    /// <exception cref="UnsupportedSaveVersionException">The blob was written by a newer version of the app.</exception>
    /// <exception cref="JsonException">The blob is not a valid save.</exception>
    /// <exception cref="FormatException">The blob is not Base64.</exception>
    public static Adventurer DecodeAdventurer(string blob) => Decode<Adventurer>(blob);

    /// <inheritdoc cref="DecodeAdventurer"/>
    public static Adventure DecodeAdventure(string blob) => Decode<Adventure>(blob);

    private static string ToBase64(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    private static T Decode<T>(string blob) where T : class
    {
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(blob));

        // Checked before deserializing: a newer format may no longer match the current types.
        CheckSchemaVersion(json);

        return JsonSerializer.Deserialize<T>(json) ?? throw new JsonException("The save holds no data.");
    }

    private static void CheckSchemaVersion(string json)
    {
        using var document = JsonDocument.Parse(json);

        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty(SchemaVersionMember, out var member))
        {
            return;
        }

        if (member.ValueKind != JsonValueKind.Number || !member.TryGetInt32(out var version))
        {
            throw new JsonException($"The save has an invalid {SchemaVersionMember}.");
        }

        if (version > SchemaVersion)
        {
            throw new UnsupportedSaveVersionException(version, SchemaVersion);
        }
    }
}

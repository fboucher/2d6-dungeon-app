using System.Text.Json;
using c5m._2d6Dungeon.Game;

namespace c5m._2d6Dungeon;

/// <summary>
/// Reads and validates a 2d6-dungeon-save file (docs/adr/0001-offline-data-storage.md, "Compatibility with web saves").
/// Everything is checked before the caller writes anything, and a problem rejects the whole file. No game rules
/// are checked (a null Weapon, no scrolls or 0 rations are valid); the limits on lengths are storage limits,
/// because the same file must fit the web database columns. Parsing uses JsonDocument and the save data goes
/// through <see cref="SaveCodec"/>.
/// </summary>
public static class SaveBundleReader
{
    /// <summary>Largest file accepted, in bytes.</summary>
    public const int MaxFileBytes = 20 * 1024 * 1024;

    /// <summary>The "format" member of the file.</summary>
    public const string Format = "2d6-dungeon-save";

    /// <summary>The "formatVersion" this build reads and writes.</summary>
    public const int FormatVersion = 1;

    /// <summary>Longest name, as the web database column (varchar(255)).</summary>
    public const int MaxNameLength = 255;

    /// <summary>Longest last_saved_datetime, as the web database column (varchar(50)).</summary>
    public const int MaxDateLength = 50;

    private const string NothingImported = " Nothing was imported.";

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    /// <exception cref="SaveFileException">The file is not a valid save file; the message ends with "Nothing was imported."</exception>
    public static SaveBundle Read(ReadOnlyMemory<byte> file)
    {
        if (file.Length > MaxFileBytes)
        {
            throw TooLarge();
        }

        if (file.Span.StartsWith(Utf8Bom))
        {
            file = file[3..];
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(file);
        }
        catch (JsonException)
        {
            throw Reject("The file is not valid JSON, so it is not a 2d6 Dungeon save file.");
        }

        using (document)
        {
            return Build(document.RootElement);
        }
    }

    /// <inheritdoc cref="Read(ReadOnlyMemory{byte})"/>
    /// <remarks>Stops reading once the size limit is passed.</remarks>
    public static async Task<SaveBundle> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        if (stream.CanSeek && stream.Length > MaxFileBytes)
        {
            throw TooLarge();
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxFileBytes)
            {
                throw TooLarge();
            }

            buffer.Write(chunk, 0, read);
        }

        return Read(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
    }

    #region == Envelope =====

    private sealed record AdventureEntry(Adventure Game, string Date, int Ref);

    private static SaveBundle Build(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Reject("This is not a 2d6 Dungeon save file: the file does not hold a JSON object.");
        }

        if (!root.TryGetProperty("format", out var format)
            || format.ValueKind != JsonValueKind.String
            || format.GetString() != Format)
        {
            throw Reject($"This is not a 2d6 Dungeon save file: its \"format\" is not \"{Format}\".");
        }

        CheckFormatVersion(root);

        var adventurerEntries = Entries(root, "adventurers");
        var adventureEntries = Entries(root, "adventures");
        if (adventurerEntries.Count == 0 && adventureEntries.Count == 0)
        {
            throw Reject("The file holds no adventurers and no adventures.");
        }

        var adventurers = new List<SaveBundleAdventurer>();
        var references = new HashSet<int>();
        for (var i = 0; i < adventurerEntries.Count; i++)
        {
            adventurers.Add(ReadAdventurer(adventurerEntries[i], i + 1, references));
        }

        var adventures = new List<AdventureEntry>();
        for (var i = 0; i < adventureEntries.Count; i++)
        {
            adventures.Add(ReadAdventure(adventureEntries[i], i + 1));
        }

        return Link(adventurers, adventures);
    }

    private static void CheckFormatVersion(JsonElement root)
    {
        if (!root.TryGetProperty("formatVersion", out var member)
            || member.ValueKind != JsonValueKind.Number
            || !member.TryGetInt64(out var version)
            || version < 1)
        {
            throw Reject("The file has no valid \"formatVersion\" (a whole number, 1 or more).");
        }

        if (version > FormatVersion)
        {
            throw Reject($"This file was written by a newer version of the app (file format version {version}; this version reads up to {FormatVersion}). Update the app to import it.");
        }
    }

    private static List<JsonElement> Entries(JsonElement root, string name)
    {
        var entries = new List<JsonElement>();
        if (!root.TryGetProperty(name, out var list))
        {
            return entries;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            throw Reject($"The \"{name}\" member of the file is not a list.");
        }

        var position = 0;
        foreach (var entry in list.EnumerateArray())
        {
            position++;
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw Reject($"Entry {position} of \"{name}\" is not an object.");
            }

            entries.Add(entry);
        }

        return entries;
    }

    #endregion

    #region == Records =====

    private static SaveBundleAdventurer ReadAdventurer(JsonElement entry, int position, HashSet<int> references)
    {
        var label = Label("Adventurer", position, entry);

        if (!entry.TryGetProperty("ref", out var reference)
            || reference.ValueKind != JsonValueKind.Number
            || !reference.TryGetInt32(out var id))
        {
            throw Reject($"{label} has no valid \"ref\" (a whole number).");
        }

        if (!references.Add(id))
        {
            throw Reject($"{label} has the same \"ref\" ({id}) as another adventurer.");
        }

        CheckName(OptionalString(entry, "name", label), label);
        var character = Decode(RequiredBlob(entry, label), label, SaveCodec.DecodeAdventurer);
        character.Name ??= string.Empty;
        CheckName(character.Name, label);

        return new SaveBundleAdventurer(id, AdventurerLoadRules.ApplyEmbedded(character));
    }

    private static AdventureEntry ReadAdventure(JsonElement entry, int position)
    {
        var label = Label("Adventure", position, entry);

        var reference = 0;
        if (entry.TryGetProperty("adventurerRef", out var member) && member.ValueKind != JsonValueKind.Null)
        {
            if (member.ValueKind != JsonValueKind.Number || !member.TryGetInt32(out reference))
            {
                throw Reject($"{label} has an invalid \"adventurerRef\" (a whole number).");
            }
        }

        var date = OptionalString(entry, "last_saved_datetime", label) ?? string.Empty;
        if (date.Length > MaxDateLength)
        {
            throw Reject($"{label} has a \"last_saved_datetime\" longer than {MaxDateLength} characters.");
        }

        CheckName(OptionalString(entry, "name", label), label);
        var game = Decode(RequiredBlob(entry, label), label, SaveCodec.DecodeAdventure);
        game.Name ??= string.Empty;
        CheckName(game.Name, label);

        if (game.Adventurer is null || game.Dungeon is null)
        {
            throw Reject($"{label} has save data without its {(game.Adventurer is null ? "adventurer" : "dungeon")}.");
        }

        game.Adventurer.Name ??= string.Empty;
        CheckName(game.Adventurer.Name, label);
        AdventurerLoadRules.ApplyEmbedded(game.Adventurer);

        return new AdventureEntry(game, string.IsNullOrEmpty(date) ? SaveTimestamp.Now() : date, reference);
    }

    /// <summary>Resolves every adventure to a bundle adventurer, creating one for each adventure without a link in the file.</summary>
    private static SaveBundle Link(List<SaveBundleAdventurer> adventurers, List<AdventureEntry> adventures)
    {
        var byRef = adventurers.ToDictionary(a => a.Ref);
        long nextRef = adventurers.Count == 0 ? 1 : adventurers.Max(a => (long)a.Ref) + 1;
        var linked = new List<SaveBundleAdventure>();

        foreach (var (game, date, reference) in adventures)
        {
            if (reference != 0 && byRef.TryGetValue(reference, out var owner))
            {
                AdventurerLoadRules.RestoreLostMembers(game.Adventurer, owner.Character);
            }
            else
            {
                // Not linked (a web export of data affected by #297) or linked to nothing in the file: a new adventurer
                // from a copy of the embedded one. Never matched by name.
                var copy = SaveCodec.DecodeAdventurer(SaveCodec.Encode(game.Adventurer));
                while (nextRef <= int.MaxValue && byRef.ContainsKey((int)nextRef))
                {
                    nextRef++;
                }

                if (nextRef > int.MaxValue)
                {
                    throw Reject("The file has too many adventurers.");
                }

                owner = new SaveBundleAdventurer((int)nextRef, AdventurerLoadRules.ApplyEmbedded(copy));
                nextRef++;
                byRef.Add(owner.Ref, owner);
                adventurers.Add(owner);
            }

            linked.Add(new SaveBundleAdventure(owner.Ref, date, game));
        }

        return new SaveBundle(adventurers, linked);
    }

    #endregion

    #region == Blobs =====

    private static string RequiredBlob(JsonElement entry, string label)
    {
        if (entry.TryGetProperty("serialiazedObj", out var blob)
            && blob.ValueKind == JsonValueKind.String
            && blob.GetString() is { Length: > 0 } text)
        {
            return text;
        }

        throw Reject($"{label} has no \"serialiazedObj\" (its save data).");
    }

    private static T Decode<T>(string blob, string label, Func<string, T> decode)
    {
        try
        {
            return decode(blob);
        }
        catch (UnsupportedSaveVersionException ex)
        {
            throw Reject($"{label} was saved by a newer version of the app (save data version {ex.SaveVersion}; this version reads up to {ex.SupportedVersion}). Update the app to import it.");
        }
        catch (FormatException)
        {
            throw Reject($"{label} has save data that is not valid Base64.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            throw Reject($"{label} has save data that cannot be read.");
        }
    }

    #endregion

    #region == Helpers =====

    private static string? OptionalString(JsonElement entry, string name, string label)
    {
        if (!entry.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : throw Reject($"{label} has a \"{name}\" that is not text.");
    }

    private static void CheckName(string? name, string label)
    {
        if (name is not null && name.Length > MaxNameLength)
        {
            throw Reject($"{label} has a name longer than {MaxNameLength} characters.");
        }
    }

    private static string Label(string kind, int position, JsonElement entry)
    {
        var name = entry.TryGetProperty("name", out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(name))
        {
            return $"{kind} {position}";
        }

        name = name.Length > 40 ? name[..40] + "..." : name;
        return $"{kind} {position} ('{name}')";
    }

    private static SaveFileException TooLarge() =>
        Reject($"The file is larger than {MaxFileBytes / (1024 * 1024)} MB, so it is not a 2d6 Dungeon save file.");

    private static SaveFileException Reject(string reason) => new(reason + NothingImported);

    #endregion
}

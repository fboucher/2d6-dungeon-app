using System.Globalization;
using System.Text;
using System.Text.Json;

namespace c5m._2d6Dungeon;

/// <summary>A save file ready to be written to disk or downloaded.</summary>
public sealed record SaveExportFile(string FileName, byte[] Bytes, int AdventurerCount, int AdventureCount)
{
    public const string ContentType = "application/json";
}

/// <summary>
/// Builds 2d6-dungeon-save files from any <see cref="ID6Service"/>, so web and offline share one path. The file is
/// written with Utf8JsonWriter (UTF-8, no byte order mark) and the save data only goes through <see cref="SaveCodec"/>.
/// An adventurer exported on its own is what the app loads (see <see cref="AdventurerLoadRules.ApplyStandalone"/>);
/// an adventure keeps what it holds, 0 rations included.
/// </summary>
public static class SaveExporter
{
    /// <summary>One adventure together with its adventurer.</summary>
    /// <exception cref="SaveFileException">A save cannot be read.</exception>
    public static async Task<SaveExportFile> ExportAdventureAsync(ID6Service service, int adventureId)
    {
        var previews = await Previews(service, () => service.GetAdventurePreviews(), "adventures", p => p?.value);
        var preview = previews.FirstOrDefault(a => a.id == adventureId)
                      ?? throw new SaveFileException($"There is no adventure with ID {adventureId}, so nothing was exported.");

        var adventurerRows = new List<AdventurerDTO>();
        if (preview.adventurer_id > 0)
        {
            var known = await Previews(service, () => service.GetAdventurerPreviews(), "adventurers", p => p?.value);
            adventurerRows.AddRange(known.Where(a => a.id == preview.adventurer_id));
        }

        return await Build(service, adventurerRows, [preview], FileName("adventure", preview.name));
    }

    /// <summary>One adventurer, as the app loads it.</summary>
    /// <exception cref="SaveFileException">The save cannot be read.</exception>
    public static async Task<SaveExportFile> ExportAdventurerAsync(ID6Service service, int adventurerId)
    {
        var previews = await Previews(service, () => service.GetAdventurerPreviews(), "adventurers", p => p?.value);
        var preview = previews.FirstOrDefault(a => a.id == adventurerId)
                      ?? throw new SaveFileException($"There is no adventurer with ID {adventurerId}, so nothing was exported.");

        return await Build(service, [preview], [], FileName("adventurer", preview.name));
    }

    /// <summary>Every adventurer and adventure (a backup). Stops, naming it, at the first save that cannot be read.</summary>
    /// <exception cref="SaveFileException">A save cannot be read.</exception>
    public static async Task<SaveExportFile> ExportAllAsync(ID6Service service)
    {
        var adventurers = await Previews(service, () => service.GetAdventurerPreviews(), "adventurers", p => p?.value);
        var adventures = await Previews(service, () => service.GetAdventurePreviews(), "adventures", p => p?.value);

        if (adventurers.Count == 0 && adventures.Count == 0)
        {
            throw new SaveFileException("There are no saves to export.");
        }

        return await Build(service, adventurers, adventures, FileName("backup", null));
    }

    private static async Task<SaveExportFile> Build(
        ID6Service service, List<AdventurerDTO> adventurerRows, List<AdventureDTO> adventureRows, string fileName)
    {
        var known = adventurerRows.Select(a => a.id).ToHashSet();
        using var stream = new MemoryStream();
        await using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("format", SaveBundleReader.Format);
            writer.WriteNumber("formatVersion", SaveBundleReader.FormatVersion);

            writer.WriteStartArray("adventurers");
            foreach (var row in adventurerRows)
            {
                var label = $"Adventurer {row.id} ('{row.name}')";
                var player = await Read(label, () => service.GetAdventurer(row.id));

                writer.WriteStartObject();
                writer.WriteNumber("ref", row.id);
                writer.WriteString("name", player.Name ?? string.Empty);
                writer.WriteNumber("level", player.Level);
                writer.WriteNumber("xp", player.XP);
                writer.WriteString("serialiazedObj", SaveCodec.Encode(player));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WriteStartArray("adventures");
            foreach (var row in adventureRows)
            {
                var label = $"Adventure {row.id} ('{row.name}')";
                var game = await Read(label, () => service.GetAdventure(row.id));
                if (game.Adventurer is null || game.Dungeon is null)
                {
                    throw new SaveFileException($"{label} cannot be read: its save data is incomplete. Nothing was exported.");
                }

                writer.WriteStartObject();
                writer.WriteNumber("adventurerRef", known.Contains(row.adventurer_id) ? row.adventurer_id : 0);
                writer.WriteString("name", game.Name ?? string.Empty);
                writer.WriteNumber("level", game.Dungeon.FloorLevel);
                writer.WriteString("last_saved_datetime", row.last_saved_datetime ?? string.Empty);
                writer.WriteString("serialiazedObj", SaveCodec.Encode(game));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return new SaveExportFile(fileName, stream.ToArray(), adventurerRows.Count, adventureRows.Count);
    }

    private static async Task<List<TRow>> Previews<TList, TRow>(
        ID6Service service, Func<Task<TList>> load, string what, Func<TList, List<TRow>?> rows)
    {
        try
        {
            return rows(await load()) ?? [];
        }
        catch (Exception ex) when (ex is not SaveFileException)
        {
            throw new SaveFileException($"The list of {what} cannot be read ({ex.Message}). Nothing was exported.", ex);
        }
    }

    private static async Task<T> Read<T>(string label, Func<Task<T>> load)
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (ex is not SaveFileException)
        {
            throw new SaveFileException($"{label} cannot be read ({ex.Message}). Nothing was exported.", ex);
        }
    }

    private static string FileName(string kind, string? name)
    {
        var slug = new StringBuilder();
        foreach (var c in name ?? string.Empty)
        {
            if (c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
            {
                slug.Append(char.ToLowerInvariant(c));
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }

            if (slug.Length >= 40)
            {
                break;
            }
        }

        var part = slug.ToString().Trim('-');
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
        return part.Length == 0 ? $"2d6-dungeon-{kind}-{stamp}.json" : $"2d6-dungeon-{kind}-{part}-{stamp}.json";
    }
}

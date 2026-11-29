using c5m._2d6Dungeon;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Saves store content IDs, so content rows are append-only (ADR 0001, "Content IDs are part of the save
/// contract"). Snapshots/content-ids.txt records every ID with its identifying values.
/// </summary>
public class ContentIdSnapshotTests
{
    private static readonly (string Table, string[] Columns)[] IdentifyingColumns =
    {
        ("meta_table", new[] { "code" }),
        ("armour_pieces", new[] { "name" }),
        ("magic_potions", new[] { "potion_type", "modifier" }),
        ("magic_scrolls", new[] { "scroll_type" }),
        ("rooms", new[] { "size", "roll", "room_type" }),
        ("weapons", new[] { "name" }),
        ("weapon_manoeuvres", new[] { "weapon_id", "level", "dice_set" }),
        ("creatures", new[] { "name" })
    };

    /// <summary>One line per row: table|id|identifying values.</summary>
    private static List<string> CurrentLines()
    {
        var tables = SqlContentReader.Read(GameContent.ReadEmbeddedSql());

        return IdentifyingColumns
            .SelectMany(entry => tables[entry.Table].Rows.Select(row => string.Join('|',
                entry.Columns.Select(column => row[column]?.ToString() ?? "NULL")
                    .Prepend(row.Id.ToString())
                    .Prepend(entry.Table))))
            .ToList();
    }

    [Fact]
    public void Snapshot_CoversEveryContentTable()
    {
        Assert.Equal(ContentSchema.Tables.Select(t => t.Name).Order(), IdentifyingColumns.Select(e => e.Table).Order());
    }

    [Fact]
    public void ContentIds_MatchTheSnapshot()
    {
        var snapshot = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Snapshots", "content-ids.txt"))
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();
        var current = CurrentLines();

        var changed = snapshot.Except(current).ToList();
        var added = current.Except(snapshot).ToList();

        Assert.True(changed.Count == 0,
            "Content IDs were removed or now point to other values. Saves store these IDs: append new rows at the " +
            "end of a table; never remove, reorder or renumber. Change an identifying value only as a deliberate, " +
            "reviewed edit of Snapshots/content-ids.txt.\nIn the snapshot but not in the content:\n" +
            string.Join('\n', changed) + "\nIn the content but not in the snapshot:\n" + string.Join('\n', added));
        Assert.True(added.Count == 0,
            "New content rows: add these lines to Snapshots/content-ids.txt.\n" + string.Join('\n', added));
        Assert.Equal(current.Count, snapshot.Count); // no line twice
    }
}

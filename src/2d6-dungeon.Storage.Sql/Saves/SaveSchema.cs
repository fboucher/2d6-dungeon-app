namespace c5m._2d6Dungeon;

/// <summary>A forward-only step that brings the save database to <paramref name="Version"/> (PRAGMA user_version).</summary>
internal sealed record SaveSchemaStep(int Version, string Sql);

/// <summary>
/// The save database schema (docs/adr/0001-offline-data-storage.md, "Schema version 1"). Column names mirror
/// MySQL, including the spelling serialiazedObj. A released step is never edited: a change is a new step with
/// the next version.
/// </summary>
internal static class SaveSchema
{
    public static IReadOnlyList<SaveSchemaStep> Steps { get; } = new[]
    {
        new SaveSchemaStep(1, """
            CREATE TABLE IF NOT EXISTS adventurers (
              id             INTEGER PRIMARY KEY AUTOINCREMENT,
              name           TEXT    NOT NULL DEFAULT '',
              level          INTEGER NOT NULL DEFAULT 0,
              xp             INTEGER NOT NULL DEFAULT 0,
              serialiazedObj TEXT    NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS adventures (
              id                  INTEGER PRIMARY KEY AUTOINCREMENT,
              name                TEXT    NOT NULL DEFAULT '',
              adventurer_id       INTEGER NOT NULL DEFAULT 0,
              level               INTEGER NOT NULL DEFAULT 0,
              last_saved_datetime TEXT    NOT NULL DEFAULT '',
              serialiazedObj      TEXT    NOT NULL DEFAULT ''
            );

            CREATE INDEX IF NOT EXISTS ix_adventures_adventurer_id ON adventures(adventurer_id);
            """)
    };
}

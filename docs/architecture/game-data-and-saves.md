# Game data and saves

The game has two kinds of data, and they travel differently (ADR 0001):

- **Game content** (rooms, creatures, weapons, roll tables) changes only with a release. It has a single source in the repository.
- **Saves** (adventurers and adventures) change as the player plays. They use one format everywhere.

## Where game content comes from

```mermaid
flowchart LR
    subgraph repo["Repository: single source of content"]
        sqlfile["database/scripts/<br/>1-schema.sql<br/>2-data.sql"]
        csv["src/2d6-dungeon.Core/data/<br/>52 *.csv roll tables"]
        dabcfg["database/dab-config.json"]
    end

    subgraph web["Web app"]
        mysql[("MySQL<br/>content tables")]
        dab["Data API Builder"]
        d6["D6Service"]
        mysql --> dab --> d6
    end

    subgraph core["2d6-dungeon.Core (both apps)"]
        gametables["GameTables<br/>embedded GameData/tables/{code}.csv"]
    end

    subgraph mobile["Mobile app"]
        reader["SqlContentReader<br/>strict parser of 2-data.sql"]
        gamecontent["GameContent.Embedded<br/>in-memory catalog"]
        sqlite["SqliteD6Service"]
        reader --> gamecontent --> sqlite
    end

    sqlfile -->|"MySQL init scripts,<br/>first start of an empty volume"| mysql
    sqlfile -->|"embedded resource<br/>GameData/2-data.sql<br/>(Storage.Sql)"| reader
    dabcfg --> dab
    csv -->|"embedded resource"| gametables
    gametables -->|"GetTableData"| d6
    gametables -->|"GetTableData"| sqlite

    parity{{"CI: content parity<br/>MySQL rows = reader rows"}}
    mysql -.- parity -.- reader
```

Rules that follow from this:

- Append content rows at the end of a table; never reorder, delete or renumber. Saves store content IDs, and `Snapshots/content-ids.txt` fails the tests when an existing ID changes.
- An existing MySQL volume does not pick up new content by itself. Run the [content refresh](../content-refresh.md).

## How saves are stored

Both providers write the same two tables with the same blob, so a save file from one app imports into the other.

```mermaid
erDiagram
    adventurers {
        int id PK
        string name "copy of the blob, for lists"
        int level "copy of the blob"
        int xp "copy of the blob"
        string serialiazedObj "Base64 of the Adventurer JSON"
    }
    adventures {
        int id PK
        string name "copy of the blob"
        int adventurer_id "0 means not linked; no foreign key"
        int level "Dungeon.FloorLevel"
        string last_saved_datetime "yyyy-MM-dd HH:mm, invariant culture"
        string serialiazedObj "Base64 of the Adventure JSON"
    }
    adventurers ||--o{ adventures : "adventurer_id"
```

| | Web | Mobile |
|---|---|---|
| Store | MySQL `db2d6`, through DAB | SQLite file `2d6-saves.db` in the app data directory |
| Blob | `SaveCodec` (Core) | `SaveCodec` (Core) |
| Schema owner | `database/scripts/1-schema.sql` | `SaveSchema` (`PRAGMA user_version`) |

## Moving saves between apps

Export and import are the same shared components on both apps (`SaveExportButton`, `SaveImportButton`). Only the file dialog differs.

```mermaid
sequenceDiagram
    autonumber
    actor Player
    participant Export as SaveExportButton (UI)
    participant Exporter as SaveExporter (Core)
    participant Src as ID6Service (source app)
    participant FX as IFileExchange
    participant Import as SaveImportButton (UI)
    participant Reader as SaveBundleReader (Core)
    participant Dst as ISaveImporter (target app)

    Player->>Export: Export adventure, adventurer or backup
    Export->>Exporter: ExportAdventureAsync / ExportAdventurerAsync / ExportAllAsync
    Exporter->>Src: Read adventurers and adventures
    Exporter-->>Export: 2d6-dungeon-*.json (format + formatVersion + saves)
    Export->>FX: SaveAsync(file)
    Note over FX: Web: browser download<br/>Mobile: system save dialog

    Player->>Import: Choose the file in the other app
    Note over Import: Web: file input<br/>Mobile: IFileExchange.PickAsync
    Import->>Reader: ReadAsync(stream)
    Reader-->>Import: SaveBundle, validated (any error rejects the whole file)
    Import->>Dst: ImportAsync(bundle)
    Dst-->>Import: SaveImportResult (new records, new IDs)
```

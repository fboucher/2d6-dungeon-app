# ADR 0001: Offline data storage for the mobile app

- **Status:** Accepted (2026-11-28)
- **Date:** 2026-11-26
- **Author:** Core. Revised by Mobile after Lead's review.
- **Reviewer:** Lead
- **Issues:** #279 (spike), #278 (epic). Consumers: #281, #282, #286. Related: #297, #298.
- **Code references:** commit `e88ae41`, branch `epic/278-offline-mobile-app`.

## Context

The web app reads game content and stores saves through Data API Builder (DAB) and MySQL. It reads roll tables from CSV files on disk. The mobile app (iOS and Android tablets) must work with none of that.

| Data | Today | Size | Changes when |
|---|---|---|---|
| Reference tables (`meta_table`, `armour_pieces`, `magic_scrolls`, `magic_potions`, `rooms`, `weapons`, `weapon_manoeuvres`, `creatures`) | `database/scripts/2-data.sql` | 51 KB, 217 rows | The app is released |
| Roll tables | 52 pipe-delimited files in `src/2d6-dungeon-service/data/` | 33 KB | The app is released |
| Saves (`adventurers`, `adventures`) | MySQL tables with a `serialiazedObj` column | Grows with play | The player plays |

Team decisions that constrain this ADR (`.squad/decisions.md`): the web app stays; Docker and MySQL remain supported; `2-data.sql` and the CSV files are the single source of game data; `2d6-dungeon.Core` and `2d6-dungeon.Storage.Http` are created and `ID6Service` is kept for now; `REPOSITORY_DESIGN.md` is advisory only (for example, its string IDs are not used here).

## Decision summary

1. **Option B.** Game content ships inside the app's assemblies and is held in memory. SQLite stores only player saves, in one read/write file.
2. **Data library: `Microsoft.Data.Sqlite` (plain ADO.NET).** No ORM.
3. **`2-data.sql` and the CSV files are embedded unmodified.** A small strict reader parses the SQL at runtime. No generated or hand-maintained copy exists.
4. **Saves keep today's web format** (same two tables, same Base64 JSON blob), with the row ID authoritative over IDs inside the blob.
5. **Serialization stays reflection-based `System.Text.Json` for now**, under the build constraints listed below. The .NET 10 source generator silently loses the dungeon map.
6. **Save import has its own write path** that skips new-character validation.
7. **An existing MySQL install gets new content only through an explicit refresh procedure** that leaves saves untouched.

## Options

All three can work offline. They differ in what an app update has to do.

- **A, two SQLite databases.** A read-only `gamedata.db` in the app package plus a read/write `saves.db`.
- **B, embedded content plus one save database.** `2-data.sql` and CSVs as embedded resources; SQLite for saves only. (The issue also allows local JSON files for saves. Rejected: we would have to build atomic writes, ID allocation and the delete check ourselves, and #282 asks for SQLite.)
- **C, one SQLite database with EF Core migrations.** Content and saves in one file in the app data directory, migrated and reseeded at startup.

| Criterion | A: dual DB | B: embedded + save DB | C: single DB, EF Core |
|---|---|---|---|
| Content source | A converter must turn MySQL SQL into SQLite at build time. The file uses `db2d6.` prefixes and backslash-escaped quotes, which SQLite does not accept as written. | The source files are the shipped content. Needs a reader for the SQL. | Content must become migrations or seed code. High drift risk: a content edit needs a matching mobile change. |
| App update safety for saves | Good. Saves are in their own file. Needs logic to detect a new `gamedata.db` and replace the extracted copy. | Best. Content is replaced with the binary. Nothing content-related is written to device storage. | Weakest. Every content release writes to the file that holds the saves. A failed or wrong migration can damage progress. |
| iOS AOT and trimming | Depends on the library (below). | Smallest surface: SQL for two tables, no object mapper. | EF Core's NativeAOT and precompiled query support is [documented as highly experimental and not for production](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries). MAUI iOS does not use NativeAOT by default, and behaviour of EF Core under Mono AOT with trimming was not tested here. |
| Startup work | Check version, possibly copy the database. | Parse about 84 KB of text on first use. | Check and apply migrations. EF Core documents [migration locking pitfalls on SQLite](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying), including a lock that can be abandoned if the process dies. |
| Code and build | Converter, packaged asset, extraction, two connections. | One reader, one save store. | DbContext, entity mappings, migrations, seeding. |
| Querying content | SQL | LINQ over in-memory lists (largest table: 58 rows) | LINQ to SQL |

A would be worth revisiting if content grew by orders of magnitude or needed to be downloaded separately from the app. Neither is in the epic.

### Data library

| | `Microsoft.Data.Sqlite` | `sqlite-net-pcl` | Dapper + `Microsoft.Data.Sqlite` | `Microsoft.EntityFrameworkCore.Sqlite` |
|---|---|---|---|---|
| Kind | ADO.NET provider | [Reflection-driven ORM](https://github.com/praeclarum/sqlite-net), third party | Micro-ORM over ADO.NET | Full ORM |
| iOS AOT and trimming | No object mapping at run time. | Maps by reflection; trim safety **unverified**. | Standard Dapper relies on reflection and runtime code emission, which [Dapper.AOT](https://aot.dapperlib.dev/) exists to replace. iOS devices [do not allow `System.Reflection.Emit`](https://learn.microsoft.com/en-us/dotnet/maui/macios/interpreter?view=net-maui-10.0) without the interpreter. Dapper.AOT adds build-time interceptors. | See option C. |
| Dependencies (from the NuGet manifests) | 10.0.15: `SQLitePCLRaw.bundle_e_sqlite3` 2.1.13 | 1.11.285: SQLitePCLRaw 3.0.3, system SQLite on iOS. 1.9.172: `bundle_green` 2.1.2. | Dapper 2.1.100 adds one assembly on .NET 10 | Microsoft.Data.Sqlite plus EF Core, caching, logging, configuration and dependency model packages |
| Maintainability for two tables | About ten hand-written statements | Little code; adds attributes or mapping classes | Little code; extra package | Most code and tooling |
| Version measured | 10.0.15 | 1.11.285 | Dapper 2.1.100 + 10.0.15 | 10.0.15 |
| Managed assemblies added, bytes (files) | 270,688 (4) | 197,632 (3) | 526,688 (5) | 6,230,168 (18) |
| Native SQLite, Android arm64, bytes | 1,771,632 | 1,771,632 | 1,771,632 | 1,771,632 |
| Sum | 1.95 MiB | 1.88 MiB | 2.19 MiB | 7.63 MiB |
| **iOS app size** | **unverified** | **unverified** | **unverified** | **unverified** |

How the footprint was measured: managed sizes are the DLLs that `dotnet publish -r linux-arm64 --self-contained false` adds to an empty `net10.0` console app (untrimmed IL, app assembly excluded). The native size is the Android arm64 `libe_sqlite3.so` inside the NuGet packages (`SQLitePCLRaw.lib.e_sqlite3.android` 2.1.13, and `SourceGear.sqlite3` 3.53.3 for `sqlite-net-pcl`). These figures compare the options; they are **not** app sizes. APK growth after trimming and compression was not measured, and part of EF Core's `Microsoft.Extensions.*` set is already present in a MAUI app.

**Choice: `Microsoft.Data.Sqlite`**, on the .NET 10 line (10.0.15 is current there), matching the solution's target framework. Microsoft's [MAUI database article](https://learn.microsoft.com/en-us/dotnet/maui/data-cloud/database-sqlite?view=net-maui-10.0) uses `sqlite-net-pcl` and names `Microsoft.Data.Sqlite` as an alternative; both are reasonable. We pick the provider because we need no mapping layer and it avoids reflection. Footprint does not decide it among the three lighter options (within about 0.3 MiB of each other as measured); EF Core is several times larger.

`SQLitePCLRaw.lib.e_sqlite3` 2.1.11 and earlier carry a high severity advisory ([GHSA-2m69-gcr7-jv3q](https://github.com/advisories/GHSA-2m69-gcr7-jv3q), CVE-2025-6965). 2.1.13 is outside the affected range. Do not pin lower.

SQLite has no asynchronous I/O, and [async ADO.NET calls run synchronously](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async). The provider should use the synchronous API and move work off the UI thread (for example `Task.Run`) behind the async `ID6Service` methods.

## Game content: packaging and single source of truth

| Source | Owner of the embedded resource | Logical name |
|---|---|---|
| CSV files, moved in #281 to `src/2d6-dungeon.Core/data/` | `2d6-dungeon.Core` (both web and mobile) | `GameData/tables/{code}.csv` |
| `database/scripts/2-data.sql`, **stays where it is** | `2d6-dungeon.Storage.Sql` (mobile and tests only) | `GameData/2-data.sql` |

```xml
<!-- 2d6-dungeon.Core -->
<EmbeddedResource Include="data\*.csv" LogicalName="GameData/tables/%(Filename).csv" />

<!-- 2d6-dungeon.Storage.Sql -->
<EmbeddedResource Include="..\..\database\scripts\2-data.sql" LogicalName="GameData/2-data.sql" />
```

Rules:

1. **The web build must not reference `2d6-dungeon.Storage.Sql`.** The web image is built with `context: src` (`publish-docker-images.yml`, `src/docker-compose.yml`), so `database/` is outside the Docker context. Embedding the SQL file in Core would break the web image.
2. **No copies.** No generated JSON, SQLite file or C# seed data is committed. MySQL keeps loading `2-data.sql` directly; mobile reads the same bytes.
3. **The CSVs have one location.** After the move, remove the `Content Include="data\**"` items from the service and web project files. Add Core and `Storage.Http` to the web `Dockerfile` copy list. `Storage.Http` and `Storage.Sql` both serve `GetTableData` through the Core reader. The test `Table2D6Tests.AllCsvTables_LoadAndSortAscendingAndDescendingWithoutThrowing` lists `data/*.csv` in the test output directory and will break; #281 changes it to enumerate the embedded tables through the Core reader.
4. **`database/mssql/data-mssql.sql` is not a source.** It is a SQL Server script that the web setup (`docker-compose.yml`, AppHost) does not load. Mobile does not read it, and it is no evidence of current content.

### Reading `2-data.sql`

The reader accepts only what the file uses and throws, with a line number, on anything else:

- `--` comments and whitespace (LF or CRLF);
- `INSERT INTO db2d6.<table> (<columns>) VALUES (...)[, (...)];`
- integer, `true`, `false`, `NULL` and single-quoted string literals, with `''` and backslash escapes `\'`, `\\`, `\"`.

A content change that needs more SQL than this must extend the reader in the same pull request; tests fail until it does. A prototype of this grammar (about 50 lines) parsed the current file on .NET 10: `meta_table` 52, `armour_pieces` 27, `magic_scrolls` 18, `magic_potions` 22, `rooms` 58, `weapons` 3, `weapon_manoeuvres` 9, `creatures` 28. The 52 `meta_table` codes match the 52 CSV file names one to one.

Behaviour the reader and in-memory catalog must match:

- **IDs.** `weapons` has explicit IDs. Every other table gets 1..n in file order, which is what `AUTO_INCREMENT` assigns on an empty MySQL database.
- **Missing columns** take the `1-schema.sql` default (for example `rooms.encounter` is `NULL` for small and large rooms).
- **Text comparisons are case-insensitive** (`size`, `potion_type`), as under MySQL's default collation. Default ordering is by ID.
- **Return new object instances on every call.** The UI edits returned objects (`CreatureCard.razor` binds `creature.health_points`). Cached shared instances would corrupt the catalog.
- **CSV parsing keeps current behaviour** (split on `|`, first two columns, quotes trimmed from the second).

### Content IDs are part of the save contract

Saves store content IDs (`_usedUniqueRoomsByLevel` holds `rooms.id`; weapons, manoeuvres, armour, scrolls and potions are stored with their IDs). Therefore **append new rows at the end of each table's data; never reorder, delete or renumber rows.** Editing text in place is safe. Saves embed copies of equipment, so content corrections do not reach items a player already owns.

### Required tests (part of #282's definition of done)

- Every table parses and is non-empty; each (`size`, `roll`) pair in `rooms` is unique; every `meta_table.code` has a CSV and every CSV has a code.
- **ID snapshot test.** A committed snapshot lists, for every content table, each ID with its identifying values (`meta_table.code`; armour and weapon `name`; `scroll_type`; `potion_type` and `modifier`; room `size`, `roll` and `room_type`; manoeuvre `weapon_id`, `level` and `dice_set`; creature `name`). The test fails when an existing ID is removed or points to different values. Appending a row means adding a snapshot line. Changing an identifying value is a deliberate snapshot edit, reviewed as such.
- **MySQL parity test, mandatory.** A CI job loads `1-schema.sql` and `2-data.sql` into an empty MySQL 8.0 service and compares row counts and every row, including IDs and defaulted columns, with the reader's output. #282 is not done until this job runs in CI and passes.

## Content upgrade for existing MySQL installs

Web and mobile builds take content from the same files. An existing MySQL volume does not: the MySQL image [runs its init scripts only when it initializes a fresh instance](https://github.com/docker-library/docs/blob/master/mysql/content.md#initializing-a-fresh-instance) (see also the resolution comment on #289). After an upgrade, the web image ships new CSVs while the database keeps old rows. Re-running `2-data.sql` is not an upgrade: on a loaded database it appends second copies of `meta_table`, `armour_pieces`, `magic_scrolls`, `magic_potions` and `rooms`, then stops at the duplicate `weapons` key (reproduced).

**Procedure: drop the eight content tables, recreate them with `1-schema.sql`, load them with `2-data.sql`.** No save table is named in a destructive statement. Recreated tables restart `AUTO_INCREMENT` at 1, so IDs equal those of a fresh install, and the append-only rule keeps the content IDs stored in saves valid.

A new file, `database/upgrade/refresh-content.sql`:

```sql
DROP TABLE IF EXISTS
  db2d6.weapon_manoeuvres, db2d6.weapons, db2d6.creatures, db2d6.rooms,
  db2d6.magic_potions, db2d6.magic_scrolls, db2d6.armour_pieces, db2d6.meta_table;
```

It must **not** be placed in `database/scripts/`, because MySQL runs everything there on first start. The database image copies it to `/upgrade/`. A new content table must be added to this list.

Steps for Docker Compose, in a POSIX shell from `src/`, after updating the checkout:

```sh
# 1. Stop the web app and DAB
docker compose stop webapp dab
# 2. Back up, and check that the file is not empty
docker compose exec -T mysql sh -c 'exec mysqldump -uroot -p"$MYSQL_ROOT_PASSWORD" --databases db2d6' > db2d6-backup.sql
# 3. Refresh the content
cat ../database/upgrade/refresh-content.sql ../database/scripts/1-schema.sql ../database/scripts/2-data.sql   | docker compose exec -T mysql sh -c 'exec mysql -uroot -p"$MYSQL_ROOT_PASSWORD"'
# 4. Start the new version, then check row counts against the release
docker compose up -d --build
```

- **Published images:** recreate the database container from the new image on the same volume, then run `mysql` inside it with `/upgrade/refresh-content.sql`, `/docker-entrypoint-initdb.d/1-schema.sql` and `2-data.sql` as input, in that order. Aspire and Azure installs feed the same three files, in the same order, to their MySQL server.
- **If step 3 is interrupted,** run it again from the start; it is repeatable. DDL is not transactional, so content is incomplete until a run finishes, which is why the web app and DAB are stopped.
- Manual edits to content tables are discarded.
- This procedure does not migrate the `adventurers` or `adventures` tables. A change to their schema needs its own step.
- Every release that changes `2-data.sql`, a CSV file or a content table must say in its release notes that the procedure is required. Between upgrading the web image and running it, the install is out of sync.

This is a manual step. Nothing detects a stale database today.

Delivered in #298. [The user documentation](../content-refresh.md) is the maintained procedure; its commands differ from the sketch above so that they also work in PowerShell and stop when a file is missing.

## Save storage contract

Applies to the offline provider (#282). Domain serialization lives in Core and is shared with the web.

### Location

`Path.Combine(FileSystem.AppDataDirectory, "2d6-saves.db")`. The MAUI host passes the path to `Storage.Sql`, which has no MAUI dependency. Compute the path at every start; [the iOS sandbox path changes](https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/storage/file-system-helpers?view=net-maui-10.0). This directory is covered by iOS backup and by [Android Auto Backup](https://developer.android.com/identity/data/autobackup) (25 MB per app). Keep the default rollback journal so the database is a single file when idle.

### Schema version 1

```sql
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
PRAGMA user_version = 1;
```

- Column names mirror MySQL, including the spelling `serialiazedObj`.
- `AUTOINCREMENT` prevents a deleted ID from being reused.
- No foreign key, matching the web schema; `adventurer_id = 0` means "not linked". The delete check is code.
- `name`, `level`, `xp`, `adventurer_id` are copies of blob values for list screens. Write them from the same object in the same statement. `adventures.level` is `Dungeon.FloorLevel`.
- `last_saved_datetime` is local time, `yyyy-MM-dd HH:mm`, formatted with **`CultureInfo.InvariantCulture`**. The current code uses the device culture: the same format string gives `2569-11-26 14:05` in `th-TH`, `2026-11-26 14.05` in `fi-FI` and `1448-06-16 14:05` in `ar-SA`.

### Blob encoding

`serialiazedObj` = standard padded Base64 of UTF-8 (no BOM) of `System.Text.Json` output with **default options**:

- property names exactly as in C# (PascalCase), matched case-sensitively on read, except where an attribute renames them (`dice_set`, `weapon_id`, `scroll_type`, `dispel_doubles`, `potion_type`, `is_initial`); `Creature` members are lowercase in C#;
- enums as numbers (`Direction`: North 0, South 1, East 2, West 3; `FighterType`: Adventurer 0, Creature 1), but `Direction` **dictionary keys** as names (`"South"`);
- `null` values written; non-ASCII characters escaped; unknown members ignored on read **and lost on the next write**.

Changing an option, a property name, an enum order or a private field name is a breaking format change.

### Reading rules

The tables below give the types that current code writes. "or null" means the C# member is declared nullable. Readers behave as follows (checked against the current types with default options):

- **Absent member:** keeps the constructor value. Exception: the required members listed below.
- **Explicit `null` for a number, boolean or enum that is not nullable:** throws `JsonException`.
- **Explicit `null` for a string, object, array or dictionary:** accepted, even where the member is declared non-null or `required`. Code must not assume non-null after loading.
- **Unknown member:** ignored, and lost on the next write.

**Members whose absence makes deserialization throw `JsonException`:**

| Type | Required members (JSON names) |
|---|---|
| `Creature` | `id`, `name`, `level`, `creature_type`, `health_points` (`id`, `level` and `health_points` also reject `null`) |
| `Weapon` | `Name` |
| `ArmourPiece` | `Name` |
| `MagicScroll` | `scroll_type`, `Description` |
| `MagicPotion` | `potion_type` |

One bad nested object fails the whole blob. This includes `CombatState.Creature`, although `CombatState` is discarded after deserialization.

### Adventurer (root of `adventurers.serialiazedObj`)

| Members | JSON type |
|---|---|
| `Id`, `Level`, `HealthPoints`, `MaxHealthPoints`, `XP`, `Shift`, `Discipline`, `Precision`, `AppliedRunes`, `LegendStatusLevelTracker`, `Bloodied`, `Soaked`, `LiberatedPrisoners` | integer |
| `Rations` | integer (a numeric string is also accepted on read) |
| `Fever`, `Pneumonia` | boolean |
| `Name` | string |
| `Treasures`, `SideQuests`, `SmallItems`, `AdditionalNotes`, `LootLockup` | string or null |
| `Weapon` | `Weapon` object or null |
| `WeaponManoeuvres`, `ArmourPieces`, `MagicScrolls`, `MagicPotions` | array of the matching object below, or null |
| `Coins` | `Coins` object |
| `FavorOfTheGods` | `FavorOfTheGods` object |
| `LargeAndHeavyItems` | array of string |
| `NarrativeMoments` | object, string to string |

| Object | Members |
|---|---|
| `Weapon` | `Id` integer; `Name` string |
| `WeaponManoeuvre` | `Id`, `Level`, `weapon_id` integer; `dice_set`, `Description`, `Modifier` string or null |
| `ArmourPiece` | `Id` integer; `Name`, `dice_set` string; `Modifier` string or null |
| `MagicScroll` | `Id` integer; `scroll_type`, `Description` string; `Duration`, `Orbit`, `dispel_doubles`, `Cost`, `Fail`, `Modifier` string or null; `is_initial` boolean |
| `MagicPotion` | `Id` integer; `potion_type` string; `Modifier`, `Duration`, `Cost` string or null |
| `Coins` | `GoldCoins`, `SilverCoins`, `CupperCoins` integer |
| `FavorOfTheGods` | `Grakada`, `Intuneric`, `Maduva`, `Murataynie`, `Nevazator`, `Radacina` integer |

`MagicPotion.HealAmount` is not serialized.

### Adventure (root of `adventures.serialiazedObj`)

| Member | JSON type |
|---|---|
| `Id` | integer |
| `Name`, `Notes`, `Journal` | string |
| `Adventurer` | a full embedded Adventurer object, as above |
| `Dungeon` | `Dungeon` object |
| `CombatState` | `CombatState` object or null |

| `Dungeon` member | JSON type |
|---|---|
| `FloorLevel` | integer |
| `_mappedRooms` | array of `MappedRoom` |
| `_usedUniqueRoomsByLevel` | object: floor level (as string) to array of content room IDs (integer) |

| `MappedRoom` members | JSON type |
|---|---|
| `Id`, `ExitsCount`, `CoordX`, `CoordY`, `Width`, `Height` | integer |
| `IsCorridor`, `IsUnique`, `IsLobby`, `YouAreHere` | boolean |
| `RoomType`, `Description`, `Encounter`, `ExitsType` | string or null |
| `LockRoll` | integer or null |
| `Exits` | object keyed by direction name with `Exit` values, or null |

| `Exit` members | JSON type |
|---|---|
| `Direction` | integer (enum) |
| `PositionOnWall`, `LockModifier` | integer |
| `TargetRoomId`, `LockQuality` | integer or null |
| `ExitType` | string or null |
| `Lockable`, `IsLocked`, `IsDamaged`, `IsEntrance` | boolean |

| `CombatState` member | JSON type |
|---|---|
| `Player` | Adventurer object (written as a second full copy) |
| `Creature` | `Creature` object or null |
| `TurnCounter` | integer |
| `CombatActions` | array of string |
| `FirstFighter`, `CurrentFighter` | integer (enum) or null |

| `Creature` members | JSON type |
|---|---|
| `id`, `level`, `health_points` | integer |
| `name`, `creature_type` | string |
| `experience`, `shift_points` | integer or null |
| `treasure`, `interrupt1`, `interrupt2`, `manoeuvre1`, `manoeuvre2`, `description`, `prime_attack_rolls`, `mishap_attack_rolls` | string or null |

`CombatState` is written today but **discarded on load** (the `Adventure(AdventureDTO)` constructor does not copy it; `PlayBoard.razor` creates a new one). Keep that behaviour. `GameTurn` is not serialized. `MappedRoom.HasDimensions` and `DisplayName` are ignored.

**The embedded adventurer is the live character sheet.** No UI code calls `SaveAdventurer`; progress is saved inside each adventure. The `adventurers` row is the character as created. Two adventures started from one adventurer progress independently. Preserve this.

### Embedded IDs

#297 reports that loaded adventurers keep `"Id":0` from the blob, so adventures store `adventurer_id = 0` and the delete check is bypassed. The fix and the repair rule for existing web data belong to #297. This contract requires:

1. **A row ID is authoritative.** When loading from a row, set `Id` to the row's `id`, whatever the blob says (adventurers and adventures). Today `D6Service.GetAdventure` applies the row ID only when the blob `Id` is 0, so a copied blob would save over another row.
2. **Linking.** When loading an adventure whose column `adventurer_id` is greater than 0, set `Adventure.Adventurer.Id` to it, so a re-save cannot overwrite a repaired column with 0.
3. **Never write a new blob with `Id` 0.** On create, in one transaction: insert, read the new ID, set it on the object, serialize, update the blob.
4. Readers must accept `"Id":0` forever.
5. Data created offline never has `adventurer_id = 0`; import resolves unlinked adventures (below).

**Implemented by #297.** The text above describes the defect as it was. Rules 1 and 2 are applied in Core (`Adventurer.FromDto` and `Adventure(AdventureDTO)`). For rule 3, `Storage.Http` has no transaction across requests: `AdventurerCreate` inserts the columns with an empty blob, then writes the blob holding the new ID. If that write fails, it deletes the new row and reports the failure; a crash, a lost connection or a failed delete can leave a row without a blob, which loads from its columns.

#### Existing web adventures with `adventurer_id = 0`

They are **not re-linked**:

- No matching is attempted, by name or by content. The original ID was never stored, and names are not unique, so it makes no difference whether no adventurer, one or several would match.
- They stay unlinked and keep working as before: they open, play and save from their embedded adventurer, and saving keeps `adventurer_id` 0.
- They do **not** block deleting any adventurer, including the one they were started from.
- The lost-member repair does not reach them, so a lost `Weapon` stays null.
- The data holds no other link: the column was always written from the embedded adventurer's `Id`.

An adventure whose column is set to the right ID by hand is linked from then on (rule 2). Existing `adventurers` rows need no rewrite (rules 1 and 4). Import into an offline install handles unlinked adventures separately (below).

### Provider behaviour

These rules apply to the `ID6Service` implementation in both providers. Where today's web code differs, #281 changes `Storage.Http` to match.

| Operation | Rule |
|---|---|
| `AdventureSave` | `Id == 0` creates (transaction as above); otherwise update, and throw if no row matches. Set `last_saved_datetime`. Return the object with its ID. |
| `AdventureDelete(id)` | Delete that adventure row only; adventurer rows are untouched. Return `true` if a row was deleted and `false` if no row has that ID (including `id <= 0`). Throw on any storage or transport failure. **Web today:** DAB answers 404 for an unknown ID and `EnsureSuccessStatusCode` throws; `Storage.Http` maps 404 to `false` and keeps throwing for other failures. |
| `GetSaveGameCount()` | Takes no ID. Return the number of all adventure rows, including those with `adventurer_id = 0`; 0 when there are none. Throw on failure. **Web today:** counts one DAB response, which holds at most [100 items by default](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/rest/overview); `Storage.Http` follows the next-page link. |
| `SaveAdventurer` | Update by `Id`; return `false` if no row matches (`Storage.Http` maps 404). |
| `AdventurerCreate` | Reject if `GetCreationErrors()` is non-empty (as today). For new characters only; import does not use it. |
| `AdventurerDelete(id)` | Return `false` if any adventure has that `adventurer_id` or the row does not exist; otherwise delete and return `true`. Offline, check and delete in one transaction. The web check is not atomic; it must read every page of adventures, and `Storage.Http` returns `false` for an unknown ID (today it throws). |
| Previews | Same fields as the web `$select` lists, `serialiazedObj` empty, ordered by ID, all rows. |
| `GetAdventure`, `GetAdventurer`, `GetRoom` with an unknown ID | Throw `InvalidOperationException`. DAB returns 200 with an empty list and the current code throws that type from `First`. |
| Empty blob | Keep current fallback (build the object from the columns). |

### Loading rules

**Current defect, to fix in #281, before #282.** `Adventurer(AdventurerDTO)` copies members one by one and omits **`Weapon`, `AppliedRunes`, `Bloodied` and `Soaked`** (confirmed with a prototype: all four come back as null or 0). `GetAdventurer` uses this path, so an adventure started from a picked adventurer is saved without them. Fix it in Core so every member survives, for example with a factory that returns the deserialized object and then applies the rules below. No persistence round trip can meet #282's accuracy criterion without this.

There are two load paths, and they do **not** get the same rules:

- **Standalone:** the root of `adventurers.serialiazedObj`, loaded from its row. It is the character as created.
- **Embedded:** `Adventure.Adventurer`, loaded from an adventure. It is the live character sheet. Today it is not normalized at all. (`CombatState.Player` is discarded with `CombatState`.)

On both paths an **absent** member keeps the value set by the `Adventurer()` constructor (for example `Rations` 3, `MaxHealthPoints` 10, `Shift` 2). The table covers what happens next.

| Member | Standalone: today | Standalone: target | Embedded: today | Embedded: target |
|---|---|---|---|---|
| `Id` | From the blob | Row `id` (#297) | From the blob | `adventurer_id` when greater than 0 (#297) |
| `Weapon`, `AppliedRunes` | Dropped | Keep the blob value | Kept | Keep, then the row repair below |
| `Bloodied`, `Soaked` | Dropped | Keep the blob value | Kept | Keep; no repair |
| `ArmourPieces` | Null to empty, null entries removed | Same | Unchanged | Null to empty, null entries removed |
| `WeaponManoeuvres`, `MagicScrolls`, `MagicPotions` | Unchanged | Null to empty, null entries removed | Unchanged | Null to empty, null entries removed |
| `LargeAndHeavyItems`, `NarrativeMoments` | Null to empty | Same | Unchanged | Null to empty |
| `Coins`, `FavorOfTheGods` | Unchanged | Null to new object | Unchanged | Null to new object |
| `MaxHealthPoints` | Larger of stored value and `HealthPoints` | Same | Unchanged | **Unchanged.** HP may exceed the maximum during play |
| `Rations` | `<= 0` becomes 3 | Same (existing behaviour) | Unchanged | **Unchanged. 0 is a valid state** and must never be refilled |
| All other members | As stored | As stored | As stored | As stored |

The null repairs on the embedded path only replace missing containers and drop empty entries, so they change no game value. `Rations` reaches 0 in play (the locked-door dialog spends one, and the character sheet field has `Min="0"`), so applying the standalone rule to embedded adventurers would hand out 3 free rations on every load.

Required tests:

- **`Rations = 0` round trip:** save an adventure whose adventurer has 0 rations, load it and assert 0; save and load again and assert 0. Run it for the Core codec and through each provider.
- A standalone blob with `Rations` 0 still loads as 3, and one without the member loads as 3.
- Every `Adventurer` member, set to a non-default value, survives a round trip on each path.

### Repairing members already lost

Adventures started through the defective load hold `Weapon: null` and possibly `AppliedRunes` 0. The adventurer row is intact, because no UI code rewrites it.

| Lost member | Decision | Reason |
|---|---|---|
| `Weapon` | **Repair** from the linked row when the embedded value is null | Chosen at creation; the sheet shows it read-only, so no later choice can be overwritten |
| `AppliedRunes` | **Repair** from the linked row when the embedded value is 0 | Read-only in the current UI. The creation form does not set it, so this normally changes nothing |
| `Bloodied`, `Soaked` | **Accept as lost** | Edited with sliders during play; 0 is a real value, and later changes are already in the embedded copy |

A Core function does the repair. Both providers apply it in `GetAdventure`, and import applies it before writing. It needs a link: `adventurer_id` greater than 0 (or a resolved `adventurerRef`) whose row exists and decodes. It never matches by name. Data affected by #297 has `adventurer_id = 0` and #297 does not re-link it (see "Embedded IDs"), so **those adventures are not repaired** on the web: `Weapon` stays null and the sheet shows "None".

### Versioning and upgrades

**Database schema** (`PRAGMA user_version`):

- 0 on an empty file: create version 1.
- Lower than the app's version: copy the file to a backup, then apply forward-only steps and set the version, all in one transaction.
- Higher than the app's version: do not open for writing; tell the user to update the app. Never delete or recreate a save database automatically.

**Blob format:**

- An absent root member `SchemaVersion` means 1. Today's web saves are version 1, and version 1 does not write the member.
- Readers check it from the first offline release and reject a higher version with a clear message, leaving the data untouched.
- An additive member with a safe default needs no version bump. Note that older builds drop it on re-save.
- A rename, type change or change of meaning needs version 2: write `SchemaVersion: 2`, upgrade version 1 JSON in Core on load, and release web and mobile together. Web builds older than the check cannot detect this.
- Keep sample version 1 blobs as test fixtures and load them in every build.

**App updates:** content changes with the binary. Saves are touched only by the two upgrade paths above.

## Serialization, trimming and AOT

Current code calls reflection-based `JsonSerializer`. Findings:

| Finding | Evidence |
|---|---|
| `PublishTrimmed` normally [disables reflection serialization](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation#disable-reflection-defaults). The iOS SDK turns it back on by default; the Android SDK does so only when `TrimMode` is `partial`. | Read in the installed SDK targets: `Xamarin.Shared.Sdk.props` (iOS 26.5.10284 pack) and `Microsoft.Android.Sdk.DefaultProperties.targets` (Android 36.1.118 pack). |
| MAUI [trims iOS device builds and Android release builds in `partial` mode](https://learn.microsoft.com/en-us/dotnet/maui/deployment/trimming?view=net-maui-10.0) by default; assemblies that have not opted in are not trimmed. | Official documentation. |
| On .NET 10, source generation [does not support private `[JsonInclude]` members](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/immutability#non-public-members-and-property-accessors) (.NET 11 does). `Dungeon` uses two. | Prototype: the generated serializer wrote only `FloorLevel`, loaded a web-format save with **zero rooms**, and the build reported no warning. |
| Full trimming with reflection serialization breaks saves. | Prototype, trimmed self-contained `win-x64`: `TrimMode=partial` with reflection enabled round-tripped; `TrimMode=full` failed deserializing `ArmourPiece`. |

Constraints for #281, #282 and #284:

1. Keep `TrimMode` at `partial`. No `TrimMode=full`, no NativeAOT.
2. Do not set `IsTrimmable` or `IsAotCompatible` on assemblies containing serialized types.
3. Do not set `JsonSerializerIsReflectionEnabledByDefault` to false.
4. Do not switch to source generation without also changing the two `Dungeon` fields (for example to `internal`, with the context in the same assembly, keeping the JSON names) and proving old saves still load. That route was not prototyped.
5. #284 must verify save round trip and content loading in a **Release build on a physical iPad** and a Release Android build. As of 2026-11-28, Android comes first; the iPad check is deferred and unverified, not dropped ([ADR 0002](0002-shared-ui-library.md), section 5).

## Compatibility with web saves (#286)

Offline blobs use the web format, so saves can move in both directions without conversion. Recommended export file:

```json
{
  "format": "2d6-dungeon-save",
  "formatVersion": 1,
  "adventurers": [ { "ref": 3, "name": "", "level": 1, "xp": 0, "serialiazedObj": "..." } ],
  "adventures":  [ { "adventurerRef": 3, "name": "", "level": 1, "last_saved_datetime": "", "serialiazedObj": "..." } ]
}
```

- `formatVersion` versions the envelope; `SchemaVersion` inside each blob versions the domain data.
- `ref` and `adventurerRef` are valid only within the file.
- Export an adventure together with its adventurer; the embedded copy holds the progress.

### Import write path

Import **must not** go through `AdventurerCreate`: it rejects anything that fails `GetCreationErrors()`, and a real save can hold `Weapon: null` (lost to the load defect), no scrolls (the sheet lets the player delete them) or other states a new character may not have. It must not go through `AdventureSave` either, which replaces `last_saved_datetime`. Core defines a separate contract, implemented by both providers:

```csharp
public interface ISaveImporter
{
    Task<SaveImportResult> ImportAsync(SaveBundle bundle); // bundle is decoded and validated by Core
}
```

`SaveImportResult` reports the new IDs, and on failure any rows left behind.

Core, before any write:

1. Validate the envelope, Base64, JSON (including the required members) and versions. A root `Adventurer` or `Dungeon` that is null is also invalid. Reject the whole file on any failure. **No game-rule validation.**
2. Decode adventurers with the **embedded** null repairs only. Import changes no game value, including `Rations`.
3. If `adventurerRef` is 0 or missing from the file (possible in web exports of data affected by #297), create an adventurer from a copy of the adventure's embedded one and link to it. `Weapon` may be null. Do not match by name.
4. Apply the lost-member repair to each linked adventure.

The provider then always creates new records: adventurers first, to obtain their IDs, then adventures, with the adventurer's new ID in the column and in the embedded `Adventurer.Id`. Each record's own blob `Id` is set to its new row ID. A blob `Id` of 0 needs no special case. Columns come from the decoded object, and `last_saved_datetime` is kept from the file.

| Provider | Write path |
|---|---|
| `Storage.Sql` | One transaction for the whole bundle: for each record insert the row, read the ID, set it, serialize, update the blob. All or nothing. |
| `Storage.Http` | DAB assigns IDs and the provider has no transaction across requests. For each record `POST` the columns with an empty blob, read the ID, then `PUT` the full row. On failure, delete the rows created by this import, adventures first, and report any that could not be deleted. **Not atomic:** a crash or lost connection can leave rows behind. |

The standalone load rules still apply when an imported adventurer row is later opened, so a row holding 0 rations loads with 3. The imported adventure keeps 0.

Both sides need Core versions that understand the file's versions. Test import into both providers with a blob produced by the current web app, one with `Weapon: null`, and one with `Rations` 0.

## Consequences

**Positive**

- One source: web and mobile build their content from the same files.
- App updates cannot overwrite saves, because no content is written to device storage.
- Small dependency set and no object-mapper behaviour to debug on iOS.
- Saves are portable between web and mobile.

**Negative**

- We own a small SQL reader; richer SQL requires extending it.
- Hand-written SQL for two tables.
- Serialization remains dependent on trimming settings until the source generation change is made.
- Content rows are append-only.
- A MySQL install matches the source files only after the refresh procedure has been run. Mobile gets content with each app release.
- Web import is not atomic.
- `Bloodied` and `Soaked` values lost to the load defect are not recovered.

## Follow-ups

**#281 (Core and `Storage.Http`)**

- Move domain, DTO codec, interfaces and CSVs to Core; add the stream-based CSV reader and remove the directory probing.
- Remove the `ServiceDefaults` reference from Core; update web project files and `Dockerfile`.
- Update `Table2D6Tests`, which reads `data/` from the output directory.
- Fix the `Adventurer(AdventurerDTO)` omissions; implement the loading rules, the repair function and their tests.
- Align `Storage.Http` with the provider behaviour table (404 handling, paging).
- Use invariant culture for stored dates and journal timestamps.
- Add the `SchemaVersion` check.
- Respect the trimming constraints.
- Check whether `Bogus` (called by the `Adventure` constructor, so also during deserialization, and reporting trim warnings) should stay in Core.

**#282 (`Storage.Sql`)**

- SQL reader, in-memory catalog, content tests, ID snapshot test and the mandatory MySQL parity job (add both to the issue's acceptance criteria).
- Save store, schema version 1, upgrade runner, behaviour table above, #297 ID rules.
- Tests on in-memory (open connection held for the test) and temporary-file databases, including blobs with `"Id":0`.
- The issue asks to seed reference data. Under this ADR initialization only creates or upgrades the save schema; no content is seeded. Update the issue.
- `GetRoom(int)` is listed in #282 but is not on `ID6Service`; add it or drop it from the scope.

**#284 (MAUI app)**

- The issue names the database `2d6dungeon.db` and asks for "initialization/seeding". This ADR sets `2d6-saves.db` and no content seeding. Update the issue.

**#286 (export and import)**

- Implement the envelope and `ISaveImporter` in both providers.

**#298 (MySQL content refresh)**

- Script, database `Dockerfile` copy, user documentation and release note. It must ship no later than the first release that changes content.

**Not covered by an issue yet** (for Lead to triage): CSV rows with more than two columns (`rune1.csv`) are truncated today; the stray quote and tab in the `got1.csv` header; the web preview lists are limited to DAB's default page of 100 items until `Storage.Http` follows next-page links.

## Answered questions

Answered by Frank on 2026-11-28. For questions 1, 2, 4 and 5 he said: "for 279 default looks good but I don't understand the impact of the \"content rows are append-only\" so I would like explanation in simple words." For question 3, after the explanation, he answered "Do you accept this rule?" with "sure, work with me" (read by the coordinator as "works for me", and reported to Frank).

1. **Project name:** `2d6-dungeon.Storage.Sql`.
2. **Android cloud backup of saves:** stays enabled.
3. **Append-only content rows: accepted.** New content is appended at the end of each table; rows are never inserted in the middle, reordered or deleted; text may be corrected in place.
4. **MySQL refresh: manual**, using the procedure above. Not chosen: automating it (a one-shot Compose service that runs the same three files at each start, which also discards manual content edits without asking) or accepting drift on existing installs. Tracked in [#298](https://github.com/fboucher/2d6-dungeon-app/issues/298).
5. **A standalone adventurer with 0 rations** keeps being refilled to 3 (existing behaviour).

## Verification

**Checked** with a throwaway .NET 10 prototype in `.squad/.scratch/spike279/` (SDK 10.0.404, Windows, copies of current sources): JSON shape, dropped members, source generation result, trimmed publish results, culture output, reading the SQL and 52 CSVs from embedded resources, and creating schema version 1 with `Microsoft.Data.Sqlite` 10.0.15. Linked pages and NuGet manifests were read on 2026-11-26.

Added in the revision (`rev/` subfolder):

- Required members, absent and `null` handling, declared nullability, and `Rations` 0 on the standalone and raw load paths.
- Reader output against a fresh `mysql:8.0` load: 217 rows, 1,613 values including IDs, no mismatch; the only column left to its default was `rooms.encounter` in some inserts (`NULL`).
- Re-running `2-data.sql` on loaded data (duplicates, then the `weapons` key error).
- The refresh statements on `mysql:8.0` with save rows present and altered content: content dump identical to a fresh load; save table dump identical, including `AUTO_INCREMENT`; a rerun after a truncated load gave the same result.
- Data API Builder 1.6.77: `DELETE` of an unknown ID returns 404; `GET` returns 200 with an empty list.
- Package and assembly sizes in the library table.

**Unverified**

- Anything on iOS or Android, device or simulator: embedded resource loading, `Microsoft.Data.Sqlite`, reflection serialization under Mono AOT, startup time.
- **iOS app size for every library option**, and trimmed Android package size.
- That saves survive an app update on each platform. This is expected platform behaviour; test it in #284.
- The refresh procedure through the literal `docker compose` commands, with published images, Aspire or Azure (the same SQL was run with `docker exec` on a throwaway container), and on a real user database.
- Cross import between a running web app and the offline provider. The import write paths are designed, not built.
- `Storage.Http` paging past 100 rows (from documentation, not run).
- EF Core and `sqlite-net-pcl` behaviour on trimmed iOS builds (not built; compared from documentation and manifests). Performance was not measured for any option.
- The source generation route with `internal` fields.

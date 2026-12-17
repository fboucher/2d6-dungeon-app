# Web architecture

The web app is a Blazor Web App with global Interactive Server rendering. All game logic runs on the server; the browser keeps a SignalR circuit open. The server reads and writes everything through Data API Builder (DAB), which exposes the MySQL tables as REST.

## Request path

```mermaid
flowchart LR
    subgraph client["Browser"]
        page["Blazor page<br/>Fluent UI components"]
        js["JS modules from _content/2d6-dungeon.UI<br/>canvasTools, diceThrow, diceAnimation, fileExchange"]
    end

    subgraph webhost["2d6-dungeon-web-client (ASP.NET Core)"]
        app["App.razor<br/>global InteractiveServer render mode"]
        routes["Routes + pages from 2d6-dungeon.UI"]
        static["About, Error<br/><i>static SSR, no circuit</i>"]
        d6["D6Service : ID6Service, ISaveImporter<br/><i>2d6-dungeon.Storage.Http</i>"]
        tables["GameTables<br/><i>CSV roll tables embedded in Core</i>"]
        files["BrowserFileExchange : IFileExchange"]
        defaults["ServiceDefaults<br/>/health, /alive, OpenTelemetry"]
    end

    subgraph dabbox["Data API Builder"]
        rest["REST /api/{entity}<br/>GraphQL /graphql"]
    end

    subgraph db["MySQL 8.0 · db2d6"]
        contentTables[("Content tables<br/>rooms, weapons, weapon_manoeuvres,<br/>armour_pieces, magic_scrolls,<br/>magic_potions, creatures, meta_table")]
        saveTables[("Save tables<br/>adventurers, adventures")]
    end

    page <-->|"SignalR (WebSocket)"| app
    js <-.->|"JS interop"| routes
    app --> routes
    routes --> d6
    routes --> files
    d6 -->|"GetTableData"| tables
    d6 -->|"HttpClient https+http://dab"| rest
    rest --> contentTables
    rest --> saveTables
```

Notes:

- The `HttpClient` base address `https+http://dab` is resolved by .NET service discovery: Aspire injects it, and Docker Compose sets `services__dab__http__0=http://dab:5000`.
- Roll tables (`GetTableData`) never go to the database. They are CSV files embedded in `2d6-dungeon.Core`.
- Saves are stored as a Base64 JSON blob in the `serialiazedObj` column, plus a few copied columns (`name`, `level`, `xp`, `adventurer_id`, `last_saved_datetime`) for the list screens. `D6Service` reads lists in pages of DAB results.
- The app uses DAB's REST endpoint only. GraphQL is enabled in `dab-config.json` but nothing calls it.

## Saving an adventure

```mermaid
sequenceDiagram
    autonumber
    actor Player
    participant UI as PlayBoard (2d6-dungeon.UI)
    participant D6 as D6Service
    participant Codec as SaveCodec (Core)
    participant DAB as Data API Builder
    participant DB as MySQL

    Player->>UI: Enters a new room
    UI->>D6: AdventureSave(adventure)
    opt New adventure (Id = 0)
        D6->>DAB: POST api/adventure (draft row: name, adventurer_id)
        DAB->>DB: INSERT adventures
        DAB-->>D6: new id
    end
    D6->>Codec: new AdventureDTO(adventure) calls Encode
    Codec-->>D6: Base64 JSON for serialiazedObj
    D6->>DAB: PUT api/adventure/id/{id}
    DAB->>DB: UPDATE adventures
    DAB-->>D6: 200 OK
    D6-->>UI: Adventure
    Note over UI: A failed save shows a toast<br/>and keeps the adventure on screen (#314)
```

## Running it

Three ways to start the same three services. They all load `database/scripts/` into MySQL on first start and give DAB `database/dab-config.json`.

```mermaid
flowchart TB
    subgraph aspire["Local dev: dotnet run --project src/AppHost"]
        a_mysql[("sqlsvr2d6<br/>MySQL, persistent container<br/>init files: database/scripts")]
        a_dab["dab<br/>Data API Builder"]
        a_web["webapp<br/>project, external endpoint"]
        a_dash["Aspire dashboard<br/>logs, traces, metrics"]
        a_web -->|"WaitFor, WithReference"| a_dab
        a_dab -->|"WaitFor db2d6"| a_mysql
        a_web -.->|OTLP| a_dash
    end

    subgraph compose["Self-hosting: docker compose (src/docker-compose.yml)"]
        c_web["webapp :8080<br/>built from src/"]
        c_dab["dab :5000"]
        c_mysql[("mysql :3306<br/>volume mysql_data")]
        c_web --> c_dab -->|"waits for healthy"| c_mysql
    end

    subgraph azure["Azure: azd up (src/infra)"]
        z_env["Container Apps environment"]
        z_files[("Azure Files shares<br/>for MySQL and DAB")]
        z_acr["Container Registry"]
        z_env --- z_files
        z_acr --> z_env
    end
```

The published images (`2d6-dungeon-database`, `2d6-dungeon-dab`, `2d6-dungeon-app` on Docker Hub) package the same three services; see [Build and release](build-and-release.md).

Upgrading content on an existing MySQL volume is a manual step: [content refresh](../content-refresh.md).

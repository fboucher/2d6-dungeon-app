# Solution architecture

## Projects and references

All projects target .NET 10. Arrows point from a project to the project it references. Both hosts also reference `Core` directly; those edges are left out because they follow from the others.

```mermaid
flowchart TB
    apphost["AppHost<br/><i>.NET Aspire orchestration</i>"]

    subgraph hosts["Hosts"]
        web["2d6-dungeon-web-client<br/><i>Blazor Web App, Interactive Server</i>"]
        mobile["2d6-dungeon.Mobile<br/><i>.NET MAUI Blazor Hybrid<br/>Android, Windows</i>"]
    end

    defaults["ServiceDefaults<br/><i>OpenTelemetry, health checks,<br/>service discovery, resilience</i>"]
    ui["2d6-dungeon.UI<br/><i>Razor class library: pages, layouts,<br/>dialogs, JS, CSS, docs</i>"]

    subgraph storage["Storage providers of ID6Service"]
        http["2d6-dungeon.Storage.Http<br/><i>D6Service: REST to Data API Builder</i>"]
        sql["2d6-dungeon.Storage.Sql<br/><i>SqliteD6Service: embedded 2-data.sql<br/>+ SQLite save file</i>"]
    end

    core["2d6-dungeon.Core<br/><i>domain, ID6Service, saves,<br/>embedded CSV roll tables</i>"]

    apphost --> web
    web --> defaults
    web --> ui
    web --> http
    mobile --> ui
    mobile --> sql
    ui --> core
    http --> core
    sql --> core
```

### Test projects

```mermaid
flowchart LR
    svcTests["2d6-dungeon-service.Tests<br/><i>domain, both providers,<br/>content ID snapshot</i>"]
    uiTests["2d6-dungeon.UI.Tests"]
    mobileTests["2d6-dungeon.Mobile.Tests<br/><i>OfflineServices without MAUI</i>"]
    parity["2d6-dungeon.Storage.Sql.ParityTests<br/><i>needs a MySQL server</i>"]

    core["Core"]
    ui["UI"]
    http["Storage.Http"]
    sql["Storage.Sql"]

    svcTests --> core
    svcTests --> http
    svcTests --> sql
    uiTests --> ui
    mobileTests --> ui
    mobileTests --> sql
    mobileTests --> core
    parity --> sql
```

Rules that keep this shape (ADR 0001 and 0002):

- `2d6-dungeon.UI` references `Core` only. It never references a storage provider, so the same pages run on both hosts.
- The web app never references `Storage.Sql`. Its Docker image is built from `src/`, and `database/scripts/2-data.sql`, which `Storage.Sql` embeds, is outside that context.
- `Mobile.Tests` compiles the mobile service registration (`OfflineServices`) without the MAUI workloads, which is why it is in `2d6-dungeon-web.slnf`.

## Two apps, one game

```mermaid
flowchart LR
    subgraph online["Web app: online, server side"]
        direction TB
        browser(["Browser"])
        webhost["Web host<br/>Blazor Server"]
        dab["Data API Builder<br/>REST /api"]
        mysql[("MySQL 8.0<br/>db2d6")]
        browser <-->|"SignalR circuit"| webhost
        webhost -->|"HTTP, D6Service"| dab
        dab --> mysql
    end

    subgraph offline["Mobile app: offline, on the device"]
        direction TB
        maui["MAUI app<br/>BlazorWebView"]
        content[["Game content<br/>embedded in the assemblies"]]
        sqlite[("SQLite<br/>2d6-saves.db")]
        maui -->|"SqliteD6Service"| content
        maui -->|"SqliteD6Service"| sqlite
    end

    shared["Same UI and Core code"]
    shared -.-> webhost
    shared -.-> maui

    file[/"Save file (.json)<br/>export / import"/]
    online <-.-> file <-.-> offline
```

The two apps share no server. A player moves adventurers and adventures between them with an exported save file; see [Game data and saves](game-data-and-saves.md).

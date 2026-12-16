# What the web and mobile apps share

Almost everything is shared. Each host supplies a small set of services that the shared UI asks for, and a storage provider behind `ID6Service`.

## Shared code and host-specific code

```mermaid
flowchart TB
    subgraph webHost["Web host only<br/>2d6-dungeon-web-client"]
        w_prog["Program.cs<br/>AddRazorComponents, InteractiveServer"]
        w_app["App.razor<br/>HTML shell, render mode"]
        w_pages["Pages/About.razor (static SSR)<br/>Pages/Error.razor"]
        w_store["Storage.Http<br/>D6Service → DAB → MySQL"]
        w_defaults["ServiceDefaults"]
    end

    subgraph sharedUI["Shared: 2d6-dungeon.UI"]
        s_routes["Routes.razor<br/>MainLayout, NavMenu, PublicLayout"]
        s_pages["Pages<br/>Home, Adventurer, TheAdventure, Play,<br/>Combat, Settings, Documentation"]
        s_comp["Components and dialogs<br/>PlayBoard, NewRoomDialog, SelectDoorDialog,<br/>ResolveLockedDoorDialog, CombatTurnConsole, ..."]
        s_assets["wwwroot: app.css, JS (canvas, dice),<br/>dice sound, monster image,<br/>documentation markdown (embedded)"]
        s_about["AboutContent"]
        s_files["BrowserFileExchange<br/><i>used by the web host only</i>"]
        s_contracts["Host contracts<br/>HostInfo, RouteAssemblies, IFileExchange"]
    end

    subgraph sharedCore["Shared: 2d6-dungeon.Core"]
        c_domain["Domain<br/>Adventurer, Adventure, Dungeon, MappedRoom,<br/>GameTurn, CombatState, DiceResult, ..."]
        c_service["ID6Service, ISaveImporter"]
        c_saves["Saves<br/>SaveCodec, SaveExporter, SaveBundleReader"]
        c_tables["GameTables<br/>52 embedded CSV roll tables"]
    end

    subgraph mobileHost["Mobile host only<br/>2d6-dungeon.Mobile"]
        m_prog["MauiProgram + OfflineServices"]
        m_page["MainPage.xaml BlazorWebView<br/>wwwroot/index.html, startup.js"]
        m_pages["Pages/About.razor"]
        m_files["DeviceFileExchange<br/>Android, Windows"]
        m_store["Storage.Sql<br/>SqliteD6Service → embedded content + SQLite"]
    end

    webHost --> sharedUI
    mobileHost --> sharedUI
    sharedUI --> sharedCore
    w_store --> c_service
    m_store --> c_service
```

## The contract between a host and the shared UI

The shared pages inject only interfaces and records defined in `Core` and `UI`. Each host registers its own implementation.

```mermaid
classDiagram
    direction LR

    class ID6Service {
        <<interface, Core>>
        adventurers and adventures: list, get, save, delete
        content: rooms, creatures, weapons, armour, scrolls, potions
        GetTableData(code)
    }
    class ISaveImporter {
        <<interface, Core>>
        ImportAsync(SaveBundle)
    }
    class IFileExchange {
        <<interface, UI>>
        CanPickFromCode
        SaveAsync(fileName, contentType, bytes)
        PickAsync()
    }
    class HostInfo {
        <<record, UI>>
        Version
    }
    class RouteAssemblies {
        <<record, UI>>
        Additional
    }

    class D6Service {
        <<Storage.Http, web>>
        HttpClient to DAB
    }
    class SqliteD6Service {
        <<Storage.Sql, mobile>>
        GameContent.Embedded
        SaveDatabase 2d6-saves.db
    }
    class BrowserFileExchange {
        <<UI, web>>
        download / file input
    }
    class DeviceFileExchange {
        <<Mobile>>
        system save and open dialogs
    }

    ID6Service <|.. D6Service
    ISaveImporter <|.. D6Service
    ID6Service <|.. SqliteD6Service
    ISaveImporter <|.. SqliteD6Service
    IFileExchange <|.. BrowserFileExchange
    IFileExchange <|.. DeviceFileExchange
```

| Service | Web host registers | Mobile host registers |
|---|---|---|
| `ID6Service`, `ISaveImporter` | `D6Service`, scoped (one per circuit) | `SqliteD6Service`, singleton (one database owner) |
| `IFileExchange` | `BrowserFileExchange` (`AddBrowserFileExchange`) | `DeviceFileExchange` |
| `HostInfo` | Web assembly version | Mobile assembly version |
| `RouteAssemblies` | Web assembly (for `/about`) | Mobile assembly (for `/about`) |
| Fluent UI | `AddFluentUIComponents` | `AddFluentUIComponents` |

Why `/about` is the one page each host owns: the web version must stay static (`[ExcludeFromInteractiveRouting]`), and that attribute makes a page unreachable in `BlazorWebView`. Both versions render the shared `AboutContent`. See ADR 0002.

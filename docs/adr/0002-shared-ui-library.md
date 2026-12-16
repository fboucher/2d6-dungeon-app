# ADR 0002: Shared Razor class library for the web and MAUI hosts

- **Status:** Accepted (2026-11-28)
- **Date:** 2026-11-26 (revised the same day after Lead's reviews; updated 2026-11-28 for iOS verification status and Frank's answers)
- **Spike:** [#280](https://github.com/fboucher/2d6-dungeon-app/issues/280), Epic [#278](https://github.com/fboucher/2d6-dungeon-app/issues/278)
- **Affects:** #281, #283, #284, #285
- **Related:** [ADR 0001](0001-offline-data-storage.md) (offline data storage, written in parallel)

Claims tagged **[unverified]** were not confirmed by official documentation, source inspection or a prototype run. "Observed" means seen in one of the [prototype](#prototype) hosts, and only in the host named. Facts about the repository were read from the code on `epic/278-offline-mobile-app` at `e88ae41`.

## Context

`src/2d6-dungeon-web-client` is a Blazor Web App using interactive server rendering. Render modes are set inside individual components, 16 components inject the concrete HTTP client `D6Service`, and some code and asset paths assume an ASP.NET Core host. A .NET MAUI Blazor Hybrid app must run the same UI offline.

Team decisions already taken: the web app stays; `2d6-dungeon.Core` and `2d6-dungeon.Storage.Http` are new projects; `ID6Service` is kept for now; the tablet reuses the web `MainLayout`; the tablet app is landscape only. On 2026-11-28 Frank said "drop it." about keeping "portrait usable", which supersedes the 2026-11-26 decision "landscape first, portrait usable". This is not a decision to change the web app's behaviour.

## Decision summary

1. Remove every render mode from shared components. Only the web host's `App.razor` assigns one (global Interactive Server), except for pages marked `[ExcludeFromInteractiveRouting]`. **No shared page may carry that attribute**: in `BlazorWebView` the page becomes unreachable.
2. Every component injects `ID6Service`. `2d6-dungeon.UI` references `Core`, never `Storage.Http`.
3. Routable pages, layouts, dialogs, `Routes.razor` and UI assets move to `2d6-dungeon.UI`. **There are no per-host `@page` wrappers**, with one forced exception: `/about` is a short page in each host over a shared `AboutContent` component. Otherwise hosts keep only their bootstrapping files (and the web host keeps `Error.razor`).
4. Static assets are served from `_content/2d6-dungeon.UI/...` using relative URLs. Documentation markdown is embedded in the UI assembly; no file-system access and no loader interface.
5. Both hosts use the same `MainLayout` and `NavMenu`.

## Project boundaries

```
2d6-dungeon.Core          (Microsoft.NET.Sdk)    domain, ID6Service
2d6-dungeon.Storage.Http  (Microsoft.NET.Sdk)    D6Service        -> Core
2d6-dungeon.UI            (Microsoft.NET.Sdk.Razor, net10.0)      -> Core
2d6-dungeon-web-client    (Microsoft.NET.Sdk.Web)  -> UI, Storage.Http, ServiceDefaults
2d6-dungeon.Mobile        (MAUI)                   -> UI, Storage.Sql (ADR 0001, #282)
```

`2d6-dungeon.UI` package references: `Microsoft.AspNetCore.Components.Web` (new entry in `Directory.Packages.props`), the two Fluent UI packages and `Markdig`. **No `FrameworkReference` to `Microsoft.AspNetCore.App`** and no reference to `ServiceDefaults`. Root namespace `c5m._2d6Dungeon.UI` (a namespace cannot start with the digit of the project name).

## 1. Render mode abstraction

### Choice

Global interactivity set by the web host. This is the documented pattern for [sharing an RCL between a Blazor Web App and MAUI with global Server interactivity](https://learn.microsoft.com/en-us/aspnet/core/blazor/hybrid/tutorials/maui-blazor-web-app?view=aspnetcore-10.0): shared components set no render mode.

`App.razor` (web host), following [static SSR pages in an interactive app](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes?view=aspnetcore-10.0#static-ssr-pages-in-an-interactive-app):

```razor
<HeadOutlet @rendermode="PageRenderMode" />
...
<Routes @rendermode="PageRenderMode" />

@code {
    [CascadingParameter] private HttpContext HttpContext { get; set; } = default!;

    private IComponentRenderMode? PageRenderMode =>
        HttpContext.AcceptsInteractiveRouting() ? InteractiveServer : null;
}
```

Required changes:

- Delete the `@rendermode InteractiveServer` directive in 29 files and the three `@rendermode` attributes on the Fluent providers in `MainLayout.razor` (inventory below).
- Add `@attribute [ExcludeFromInteractiveRouting]` to the web host's `About.razor` and `Error.razor`. `About` uses `PublicLayout`, whose comment says it must never open a circuit; global interactivity without the attribute would break that. `Error` reads the `HttpContext` cascading value, which only exists in static rendering.
- **The attribute is not inert in `BlazorWebView`.** Observed in MAUI on Windows: a shared `About` page carrying it rendered "Not found", both on direct load and from the nav link. Therefore:

```razor
@* UI: Components/Shared/AboutContent.razor holds today's markup, including PageTitle *@

@* web host: Components/Pages/About.razor *@
@page "/about"
@attribute [ExcludeFromInteractiveRouting]
@layout PublicLayout
<AboutContent />

@* MAUI host: Pages/About.razor is the same without the @attribute line *@
```

  With this split, observed: `/about` renders in the web prototype and in MAUI on Windows and Android, and its web prerender carries no interactive server marker. Rejected: keeping one shared page and choosing the render mode by request path in `App.razor`, which would not cover in-app navigation from an interactive page (reasoned, not prototyped).
- Register the RCL's pages with the server: `.AddAdditionalAssemblies(typeof(c5m._2d6Dungeon.UI.Components.Routes).Assembly)`.

### Routes and assembly discovery

`Routes.razor` currently uses `typeof(Program).Assembly`, which does not exist for the shared component. It moves to the RCL with `AppAssembly="typeof(Routes).Assembly"`. `Error.razor` stays in the web assembly, so the router also needs the host assembly.

**Do not pass that as a parameter of `<Routes>`.** Parameters crossing from the static `App` into an interactive component must be JSON serializable; the prototype returned HTTP 500 (`NotSupportedException: Serialization and deserialization of 'System.Reflection.TypeInfo' instances is not supported`). Use a service instead:

```csharp
// UI
public sealed record RouteAssemblies(IReadOnlyList<Assembly> Additional);
// web:  AddSingleton(new RouteAssemblies([typeof(Program).Assembly]));
// MAUI: AddSingleton(new RouteAssemblies([typeof(MauiProgram).Assembly]));
```

```razor
@inject RouteAssemblies RouteAssemblies
<Router AppAssembly="typeof(Routes).Assembly" AdditionalAssemblies="RouteAssemblies.Additional">
```

### Behaviour changes in the web app

- Router and layout become interactive; today they are static, with the page, `NavMenu` and providers as separate interactive roots.
- Navigating to `/about` from an interactive page causes a full page load (documented effect of the attribute).
- Prerendering stays on (the default), so `OnInitializedAsync` still runs twice, as today.

### Rejected

- Static `InteractiveRenderSettings` class that is `null` in MAUI (the tutorial's tool for per-page render modes): keeps render mode lines in every component for no benefit here.
- Duplicated pages or wrappers per host: see section 3.

## 2. `D6Service` to `ID6Service`

`ID6Service` already declares every method the UI calls (20 distinct methods, plus `RollRoom` through `GameTurn`), so no interface change is needed. `D6Service.GetRoom` is public but not on the interface and not used by the UI. The existing registration (`AddHttpClient<D6Service>` plus `AddScoped<ID6Service>` forwarding to it) keeps working; MAUI registers its own implementation.

### Inventory of all 41 `.razor` files

"RM" = has a render mode to delete. "Inject" = `@inject D6Service` to change to `@inject ID6Service`.

| File (under `Components/`) | RM | Inject | `ID6Service` members used | Destination |
|---|---|---|---|---|
| `Dialogues/EditAdventureNameDialog` | yes | | | UI |
| `Dialogues/EditLargeAndHeavyItemDialog` | yes | | | UI |
| `Dialogues/NewRoomDialog` | yes | **yes** | assigns `gameTurn.d6Service` | UI |
| `Dialogues/ResolveLockedDoorDialog` | yes | **yes** | `GetTableData`, `GetCreatures`, `AdventureSave` | UI |
| `Dialogues/SelectArmourPiecesDialog` | yes | **yes** | `GetArmourPieces` | UI |
| `Dialogues/SelectDoorDialog` | yes | | | UI |
| `Dialogues/SelectFirstFighterDialog` | yes | | | UI |
| `Dialogues/SelectPotionDialog` | yes | **yes** | `GetMagicPotions` | UI |
| `Dialogues/SelectScrollDialog` | yes | **yes** | `GetMagicScrolls` | UI |
| `Layout/MainLayout` | 3 provider attributes | | | UI |
| `Layout/NavMenu` | yes | | | UI |
| `Layout/PublicLayout` | | | | UI |
| `Pages/About` | exclude attribute, web page only | | | markup to UI as `Shared/AboutContent`; one `@page` file **per host** |
| `Pages/Adventurer` | yes | **yes** | none: delete the injection | UI |
| `Pages/Combat` (child component, no `@page`) | yes | **no injection** | | UI |
| `Pages/Documentation` | yes | | | UI |
| `Pages/Error` | add exclude attribute | | | **web host** |
| `Pages/Home` | yes | **yes** | `GetSaveGameCount` | UI |
| `Pages/Play` | yes | **yes** | `GetAdventure`, `AdventureSave`, assigns `gameTurn.d6Service` | UI |
| `Pages/Settings` | yes | | | UI |
| `Pages/TheAdventure` | yes | | | UI |
| `Shared/AdventureInit` | yes | **yes** | `AdventureSave` | UI |
| `Shared/AdventurePicker` | yes | **yes** | `GetAdventurePreviews`, `GetAdventure`, `AdventureSave`, `AdventureDelete` | UI |
| `Shared/AdventurerCard` | yes | **yes** | none: delete the injection | UI |
| `Shared/AdventurerCreate` | yes | **yes** | `GetWeapons`, `GetWeaponManoeuvreList`, `GetInitialArmourPieces`, `GetInitialMagicScrolls`, `GetInitialMagicPotion`, `AdventurerCreate` | UI |
| `Shared/AdventurerPicker` | yes | **yes** | `GetAdventurerPreviews`, `GetAdventurer`, `AdventurerDelete` | UI |
| `Shared/ArmourPieces` | yes | | | UI |
| `Shared/CombatJournal` | yes | | | UI |
| `Shared/CombatTurnConsole` (no usage found) | yes | | | UI |
| `Shared/CreatureCard` | yes | **yes** | none: delete the injection | UI |
| `Shared/CreaturePicker` | yes | **yes** | `GetCreatures` | UI |
| `Shared/Dice` | | | | UI |
| `Shared/MagicPotions` | | | | UI |
| `Shared/MagicScrolls` | | | | UI |
| `Shared/Manoeuvre` | | | | UI |
| `Shared/QuickReferenceCombatCard` | | | | UI |
| `Shared/ShiftButtons` | yes | | | UI |
| `Shared/TableViewer` | yes | **yes** | `GetMetaTables`, `GetTableData` | UI |
| `App` | add `PageRenderMode` | | | **web host** |
| `Routes` | | | | UI |
| `_Imports` | | | | one per project |

Injections to change or delete: **16** (13 become `ID6Service`, 3 are unused).

## 3. What moves, what stays

**Decision: routable pages live in the RCL; hosts do not own thin wrappers.** Both hosts need the same routes, layout and page behaviour, and #278 asks for no duplication. A wrapper would add two files per route with nothing different in them. If one host later needs different behaviour, prefer a small injected option; add a host-only page through `RouteAssemblies`. `/about` is the one case where the hosts must differ (section 1).

| Moves to `2d6-dungeon.UI` | Notes |
|---|---|
| `Components/Dialogues/*` incl. `EditAdventureNameDialogData.cs`, `EditLargeAndHeavyItemDialogData.cs` | #283 says `Dialogues/*`; the `.cs` files go too. Other dialog data classes already live in the domain. |
| `Components/Shared/*`, `Components/Layout/*` | |
| `Components/Pages/*` **except `Error.razor` and `About.razor`** | Changes #283's "move `Components/Pages/*`". `About`'s markup moves as `Components/Shared/AboutContent.razor`. |
| `Components/Routes.razor` | **Missing from #283's list**; #284 needs it. |
| `Components/_Imports.razor` (a copy) | The web host keeps a reduced one. Drop `System.Net.Http*` usings from the UI copy. Add `@using Microsoft.Extensions.Logging` for `Settings.razor`. |
| `Domain/MapTools.cs` | Namespace changes; update the `using` in `Play` and `AdventureInit`. |
| `AppVersion.cs` | **Missing from #283's list**; both layouts use it. See below. |
| `wwwroot/app.css`, `scripts/`, `dice/`, `images/`, `documentation/` | Moved, not copied or linked. |

| Stays in the web host | Stays in or is new in MAUI |
|---|---|
| `Program.cs`, `Components/App.razor`, `Components/Pages/Error.razor`, `Components/Pages/About.razor`, `wwwroot/favicon.ico`, `appsettings*.json`, `Properties/`, `Dockerfile` | `MauiProgram.cs`, `MainPage.xaml`, `Pages/About.razor`, `wwwroot/index.html`, icons and splash |

**Version display.** `AppVersion` reads `typeof(AppVersion).Assembly`; after the move that is the UI assembly, not the versioned web project. The UI exposes `AppVersion.From(Assembly)` (same formatting) and a record `HostInfo(string Version)`; each host registers `HostInfo` from its own assembly and the layouts inject it. Do not call the record `AppInfo`: in a MAUI project that is ambiguous with `Microsoft.Maui.ApplicationModel.AppInfo` (observed, build error CS0104). MAUI needs its own `Version` / `InformationalVersion`. **[unverified]**: `AppVersion.From` and `HostInfo` were never built; the prototype still uses `AppInfo`.

**Shell.** The tablet uses `MainLayout` and `NavMenu` unchanged (team decision). The only CSS breakpoint affecting the shell is `max-width: 600px`, so tablets get the desktop shell in both orientations. The tablet app is **landscape only**: portrait is not a requirement. Landscape widths still matter: the Play map tab scrolls horizontally at 1024x768 (section 5). Observed with sample data, portrait included (before it was dropped): the shell, Home and Documentation render in portrait; at 768 wide the sixth Play tab ("Game Journal") moves into a "+1" overflow menu; on the real Play page it was selected from that menu in Browser and Windows (labels in section 5), **[unverified]** on Android.

## 4. Static assets

Per [Blazor Hybrid static files](https://learn.microsoft.com/en-us/aspnet/core/blazor/hybrid/static-files?view=aspnetcore-10.0) and [class libraries](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/class-libraries?view=aspnetcore-10.0), RCL `wwwroot` files are available at `_content/{PACKAGE ID}/{path}` in both hosts; the package ID defaults to the assembly name, `2d6-dungeon.UI`. In MAUI the host page must be `wwwroot/index.html`.

Rule: **write `_content/2d6-dungeon.UI/...` with no leading slash** (resolved against `<base href="/">`).

| Asset | Today | After (both hosts) |
|---|---|---|
| `app.css` | `app.css` | `_content/2d6-dungeon.UI/app.css` |
| `canvasTools.js`, `diceAnimation.js` | `/scripts/...` (root-relative, in `App.razor`) | `_content/2d6-dungeon.UI/scripts/...` in `App.razor` and `index.html` |
| Dice images in `Dice.razor` (2) | `dice/...` | `_content/2d6-dungeon.UI/dice/...` |
| Dice images in `diceAnimation.js` (3) | ``dice/${color}-dice...`` | same prefix, held in one constant. JS strings resolve against the document, not the script. |
| `images/...` in `MainLayout`, `PublicLayout`, `Home`, `About`, `CreatureCard`, `App.razor` touch icon | `images/...` | `_content/2d6-dungeon.UI/images/...` |
| Documentation PNGs | rewritten to `/documentation/{file}` | rewritten to `_content/2d6-dungeon.UI/documentation/{file}` |
| `Home.md` image `/images/logo-with-name-transparent.png` | root-relative, skipped by `RewriteImages` | `RewriteImages` must also map a leading `/` to `_content/2d6-dungeon.UI/` |
| Documentation links `/documentation/{page}` | Blazor routes | unchanged (routes, not files) |
| Fluent `loading-theme.js` | `_content/Microsoft.FluentUI...` | unchanged; repeat in `index.html` with `<loading-theme storage-name="theme">` |
| Scoped CSS bundle | `2d6-dungeon-web-client.styles.css` | each host links **its own** `{HostAssembly}.styles.css`; it imports the Fluent component CSS |

### Documentation markdown

`Documentation.razor` uses `IWebHostEnvironment.WebRootPath`, `Directory` and `File`. Replace with embedded resources; the files stay in `wwwroot/documentation` so relative images still preview on GitHub:

```xml
<EmbeddedResource Include="wwwroot/documentation/*.md"
                  LogicalName="documentation/%(Filename)%(Extension)" />
```

Enumerate with `Assembly.GetManifestResourceNames()` and read with `GetManifestResourceStream`. The reader is the same source code for both hosts. Observed: all 13 articles produced identical article HTML (hash comparison) in the web prototype and in MAUI on Windows and on Android. **[unverified]** on iOS and in Release (trimmed or AOT) builds. #283 allows "a small interface or embedded resource reader"; the interface is rejected because it would need two implementations (MAUI reads packaged files through `FileSystem.OpenAppPackageFileAsync`, which is asynchronous and MAUI-only).

## 5. Fluent UI Blazor on tablet viewports

Fluent UI Blazor 4.14.2. BlazorWebView uses WKWebView on iOS and the Chromium-based system WebView on Android ([BlazorWebView](https://learn.microsoft.com/en-us/dotnet/maui/user-interface/controls/blazorwebview?view=net-maui-10.0)). **Nothing was run on iOS or WKWebView.**

### Where it was run

| Label | Host and engine | Viewports (CSS px) |
|---|---|---|
| **Browser** | Web prototype (Interactive Server) in headless desktop Edge 158. Tablet size and touch emulated through the DevTools protocol. A browser, not a WebView. | 1280x800, 800x1280, 1024x768, 768x1024 |
| **Windows** | MAUI `BlazorWebView` on Windows 11, WebView2 158. Same emulation. Not a tablet and not a mobile engine. | same four |
| **Android** | MAUI `BlazorWebView` on an Android 15 (API 35) x86_64 emulator, system WebView 124. The installed AVD is a phone profile, resized with `wm size` and `wm density` to tablet sizes. Not a physical device or a tablet system image. | 1280x744, 800x1224, 1024x712, 768x968 (system bars take the rest) |
| **Android 11** | The same app on the installed 13.5" tablet AVD (API 30), stock system WebView **83**. | did not start |

All builds were Debug with in-memory sample data. Taps and typing were injected through the DevTools protocol (the keyboard test used `adb` taps). No finger touched a screen.

### Results

"Pass" means the interaction worked in Browser, Windows and Android at every viewport listed for that label.

| Component or behaviour | What was exercised | Result |
|---|---|---|
| `IDialogService` | Open, answer and close: door picker (500px), rename with text input (400px), confirmation, an 800px dialog, and from the real Play page the door picker followed by the new-room wizard (dice roll, Next, close) | Pass. At 768 wide the 800px dialogs **shrink to the viewport** (768px, no horizontal overflow, footer buttons on screen). `Width = "min(800px, 95vw)"` is accepted (about 730px at 768). |
| Dialogs not opened | `ResolveLockedDoorDialog`, `SelectArmourPiecesDialog`, `SelectFirstFighterDialog`, `SelectPotionDialog`, `SelectScrollDialog`, `EditLargeAndHeavyItemDialog` | **[unverified]**, including the 560px height of the potion dialog |
| `IToastService` | Success toast from a test page and "Adventure saved!" from Play | Pass: fully on screen, top right. The test-page toast dismissed itself. Manual dismiss not tried. |
| `FluentTabs` | Six tabs, test page and real Play page | Pass for tab selection. At 768 wide one tab goes into the "+1" overflow menu. Selecting it from there worked on the test page (all three) and on the real Play page in Browser and Windows; on the real Play page on Android it is **[unverified]**. |
| `FluentAccordion` | Expand and collapse | Pass |
| `FluentWizard`, `FluentDataGrid` (sort), `FluentCombobox`, `FluentSelect`, `FluentTextField`, `FluentTextArea`, `FluentCheckbox` | One basic interaction each on a test page | Pass |
| `FluentTreeView`, `FluentNavMenu` | Documentation tree navigation, nav links, collapse and expand | Pass |
| Theme persistence | Theme set to Dark in Settings, then a full reload; on Android also an app restart with the stored value set by script (no saved output for the restart check) | Pass. Survival across an app **update** is **[unverified]**. The "Dungeon" body class is only re-applied when Settings is opened (existing behaviour, from code). |
| JS interop and assets | Canvas initialisation, dice images, documentation images, `_content/2d6-dungeon.UI/...` | Loaded and ran. Canvas panning and resizing were not exercised. |
| Play map tab layout | 800px canvas beside the menu | **Does not fit** at 1024x768, 800x1280 or 768x1024: the page body scrolls horizontally (about 1045px of content). Fits at 1280. |
| Other tab contents | Adventurer, Combat, Tables, Notes, Journal | No horizontal overflow where opened. Journal at 768 wide was opened in Browser and Windows only (**[unverified]** on Android). The sample data is nearly empty, so this says little about real content (**[unverified]**). |
| `Title` tooltips on icon-only buttons (pan, door editing) | Not tried | Touch has no hover; **[unverified]** whether anything is shown. Treat these buttons as unlabeled on tablet. |

Other observations:

- **Old Android WebView does not work at all.** On WebView 83 the app stayed on "Loading...": `blazor.webview.js` threw `Uncaught SyntaxError: Unexpected token '{'`, then `Blazor is not defined`. The script contains a JavaScript class static block (`static{`), which that engine does not parse. Microsoft's [supported platforms](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms?view=net-maui-10.0) page lists Android API 24 and also requires an updated WebView; [Blazor Hybrid is tested on the latest WebView versions](https://learn.microsoft.com/en-us/aspnet/core/blazor/supported-platforms?view=aspnetcore-10.0). The API level alone is therefore not enough. The lowest working version was not determined (**[unverified]** between 83 and 124). Frank dropped this item for the beta on 2026-11-29 (#284): version 83 shows the update message, 124 works, and versions between are untested. The console errors were not saved to a file; the only saved artifact found is a blank-screen screenshot (`shots/droid30-start.png`).
- **Full reloads can stick (MAUI).** On Windows and Android, a full document load while leaving the Play page or the test page often left the web view on "Loading..."; loading again recovered. The console reported "Exceptions were encountered while disposing components ... JS object instance ... does not exist". Not seen in the browser prototype. The cause was not investigated. In-app navigation does not do a full load; the error bar's "Reload" link and `forceLoad` navigation would.
- Setup: `AddFluentUIComponents()` plus the providers already in `MainLayout` was enough. No `initializersLoader.webview.js` was added (the 4.14.2 package README calls it a .NET 8 workaround) and no default `HttpClient` was registered in MAUI; the components exercised worked without either.
- Other fixed sizes in code: `MagicPotions` 600x560, `ArmourPieces` 450.

### iOS WKWebView: unverified, moved to #284 and deferred

#280 asks for iOS `WKWebView` behaviour (analysis point 3). It cannot be run from this Windows PC: it needs a Mac with the Xcode version the iOS workload requires ([iOS setup guide](../ios-setup-guide.md)). On 2026-11-28 Frank said: "I don't own a Mac or an iOS device. I only have an Android device." The recorded consequence (the coordinator's reading, reported to Frank) is that the verification cannot be run now, so **it moves from #280 to #284**. **iOS stays [unverified]**: this is not a pass and does not drop iOS from the epic. How a Mac or an iOS device will be obtained is undecided.

Also on 2026-11-28, about the USD 99/year Apple Developer Program, Frank said: "no. Today I don't have the budget or sponsor to afford 99/year. Maybe with a sponsor we could consider it." The coordinator's reading of the suggestion put to him (finish Android first): **Android is delivered first; iOS distribution and the iOS verification on #284 are deferred and unverified, not dropped.** Revisit if a sponsor appears. Item for #284 (deferred):

> - [ ] On an iPad simulator (and a physical iPad when available), in landscape, verify in WKWebView: `IDialogService` modals (including the 800px dialogs), `IToastService`, `FluentTabs` with its overflow menu, `FluentAccordion`, wizard, select/combobox, tree view, nav menu, theme persistence, static assets and documentation, `/about`, safe areas, the on-screen keyboard over Notes and Journal, and a Release build. (Carried over from #280, analysis point 3.)

### MAUI host requirements

- `RootComponent Selector="#app"` of type `Routes` from the RCL (tutorial pattern), plus a `HeadOutlet` root component at `head::after` so `PageTitle` applies (observed on Windows and Android).
- `index.html`: viewport meta tag, `<base href="/">`, `blazor.webview.js` with `autostart="false"` (with `"true"`, Windows threw "Blazor has already started").
- Register `HostInfo`, `RouteAssemblies`, `ID6Service`, logging and Fluent services. Scoped services live as long as the web view, not per page request as a circuit-based design might assume.
- .NET 10 `ContentPage` [defaults to edge-to-edge](https://learn.microsoft.com/en-us/dotnet/maui/user-interface/safe-area?view=net-maui-10.0) (`None`). **Set `SafeAreaEdges="All"`, not `"Container"`.** The cited page says `Container` lets content extend under the keyboard. Observed on Android 15 in landscape: with `Container` (and `None`) the web view kept its height when the keyboard opened and a text area at the bottom was completely hidden; with `All` the web view shrank (744 to 456 px) and the field stayed visible, with no CSS change. `All` also kept the header clear of the status bar. Tested with a text area on the test page, not the real Notes and Journal fields. **[unverified]** on iOS.
- Links with `target="_blank"` and external hosts [open in the device browser](https://learn.microsoft.com/en-us/aspnet/core/blazor/hybrid/routing?view=aspnetcore-10.0); they will not work offline. Not tried.
- Minimum versions for .NET 10 MAUI Blazor are [Android API 24 and **iOS 16.4**](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms?view=net-maui-10.0), with an up-to-date WebView (see above).

## 6. Dockerfile and CI

| File | Change |
|---|---|
| `src/2d6-dungeon-web-client/Dockerfile` | It copies named `.csproj` files before restore. Add `2d6-dungeon.Core`, `2d6-dungeon.Storage.Http` and `2d6-dungeon.UI`; remove `2d6-dungeon-service` when that project is gone. A missing line does **not** fail restore: `dotnet restore` prints "Skipping project ... because it was not found" and exits 0 (observed on SDK 10.0.404), and the `dotnet build` after `COPY . .` restores implicitly. Add the lines anyway so the restore layer covers every project and stays cacheable. Not tried in a Docker build. |
| Web `.csproj` | Reference UI and Storage.Http; remove the `Content` include of `..\2d6-dungeon-service\data\**` once the tables are embedded in Core (ADR 0001); never reference `Storage.Sql`; `Markdig` moves to UI. |
| `src/.dockerignore` | Optional: exclude `2d6-dungeon.Mobile`. |
| `src/2d6-dungeon-client.sln` | Add the new projects. |
| `.github/workflows/build-dotnet.yml` | Runs on `ubuntu-latest` and builds the whole solution. Adding a MAUI project with iOS targets would break it (**[unverified]**, not tried; Linux is not a listed MAUI development host). Add a solution filter `src/2d6-dungeon-web.slnf` without Mobile and point restore, build and test at it. Mobile gets its own macOS/Windows job (#286). |
| `.github/workflows/publish-docker-images.yml` | No change (context `src`, same Dockerfile). It runs only on tags, releases or manually, so build the image locally or add a PR check when the Dockerfile changes. |
| `AppHost`, compose files, database Dockerfiles | No change from the UI extraction. |

## Prototype

Two throwaway copies, both git-ignored, SDK 10.0.404.

1. `.squad/.scratch/ui-280/` (first draft): extraction, build and server prerender, built offline from the local NuGet cache.

| Checked | Result |
|---|---|
| RCL with only `Microsoft.AspNetCore.Components.Web`, render modes removed, `ID6Service` injected, domain compiled without `ServiceDefaults` | The only compile errors were `IWebHostEnvironment` (Documentation), `HttpContext` (Error) and `ILogger<>` (Settings, missing using). After the fixes above: UI and web host build without errors (two nullable warnings in `AdventurerCreate.razor`). |
| Server prerender over HTTP with a stub `ID6Service` | `/`, `/documentation`, `/documentation/combat-turns`, `/settings`, `/theadventure/new` returned 200 with interactive server markers; `/about` and `/Error` returned 200 with none. |
| Assets | `_content/2d6-dungeon.UI/` CSS, script, dice and documentation image returned 200; embedded markdown rendered with rewritten image URLs; the host styles bundle imported the Fluent CSS. |
| Assembly passed as a `Routes` parameter | HTTP 500, serialization error. |

2. `.squad/.scratch/mobile-280/` (revision): a copy of the first, with `images/` and `dice/` URLs rewritten, a Fluent test page, sample data, `loading-theme` and the viewport tag in `App.razor`, the `/about` split, and two MAUI hosts (`MobileWin`, `MobileDroid`) referencing `Microsoft.Maui.Controls` and `Microsoft.AspNetCore.Components.WebView.Maui` 10.0.20. Results are in section 5. `drive.mjs` is the test driver and `shots/` holds screenshots. The real Play page overflow selection was run separately against the saved web and Windows builds with a copy of the driver (test `real-play-overflow`); the copy, `results-edge-only.json`, `results-maui-only.json` and screenshots are in `.squad/.scratch/tester-280/`. The Android host **built and ran with the installed `android` workload only**; `maui-android` is not in `dotnet workload list` and nothing was installed (NuGet restored the MAUI packages). Whether the real #284 project needs `maui-android` is **[unverified]**.

**Not checked:**

- iOS and WKWebView (moved to #284, section 5).
- Release, trimmed or AOT builds; published output; a Docker build.
- Physical devices, real finger touch, a real Android tablet system image, API levels 24 to 29, WebView versions other than 83 and 124.
- Real game data, saving and loading, combat, and the dialogs listed in section 5.
- Theme persistence across an app update, tooltips, external links.
- Selecting "Game Journal" from the overflow menu on the real Play page on Android (the app was no longer installed on the emulator for the later run).
- `HostInfo` and `AppVersion.From`: never built; the prototype still uses `AppInfo`.
- No saved output for the WebView 83 console errors or the Android theme restart check.
- **The `.UI` rename:** both prototypes kept namespace `c5m._2d6Dungeon.web` (assembly name `2d6-dungeon.UI`), so the move to `c5m._2d6Dungeon.UI` and the resulting `using` changes were not exercised.

## Consequences

- One UI code base; hosts differ only in bootstrapping, service registration, the `/about` page file and `Error.razor`.
- The web app's interactivity model changes (global), so #283 needs a manual pass over navigation, dialogs, toasts, canvas and `/about`.
- A shared component that sets a render mode or `[ExcludeFromInteractiveRouting]`, or uses a server-only API, would break MAUI. Nothing enforces the first two automatically. The attribute fails only at run time, so a MAUI build alone would not catch it.

## Follow-ups

### #281 Core and Storage.Http

- Change the 13 injections and delete the 3 unused ones. `Combat.razor` has none, although #280 and #281 name it.
- Move `ID6Service` to Core and `D6Service` to Storage.Http; keeping namespace `c5m._2d6Dungeon` avoids churn.
- Tests that construct `D6Service` (`AdventurerCreationTests`, `Table2D6Tests`) need a Storage.Http reference; `Table2D6Tests` also reads `data/` from the output folder.
- `GetTableData` file access is in `D6Service`. ADR 0001 moves the CSVs into Core as embedded resources with the reader in Core, so MAUI does not depend on the HTTP project for it.
- Update the Dockerfile `COPY` lines in the same change that adds the projects.

### #283 Shared UI

- Apply sections 1 to 4 and 6. Amend the move list: add `Routes.razor` and `AppVersion.cs`, exclude `Error.razor`, and split `About.razor` (section 1).
- Acceptance check in a browser, including `/about` opening no circuit, direct load and in-app navigation to `/documentation/{page}`, every dialog, in-app navigation to `/about`, and the production (published or Docker) static assets.

### #284 MAUI app

- Follow "MAUI host requirements". `index.html` links the UI CSS, `{MobileAssembly}.styles.css`, `_framework/blazor.webview.js`, `loading-theme.js` and both UI scripts.
- Resolve every **[unverified]** item in section 5 on Android (iOS is deferred), in Release builds too (**[unverified]** trimming/AOT effects on Fluent UI and JSON serialization).
- Android comes first. iOS (deferred, unverified, not dropped): the item in section 5, moved from #280. It needs a Mac, and Frank owns neither a Mac nor an iOS device.
- Orientation: the tablet app is landscape only. How the app enforces this is not decided here.
- Android: an up-to-date System WebView is required (accepted, open question 5). Decide what happens on an outdated one (document the requirement, or detect it and show a message instead of an endless "Loading..."). The installed API 30 tablet AVD cannot run the app with its stock WebView 83; test on a newer image or update its WebView. Frank has an Android 12 tablet for real-device checks; nothing has been run on it, and its WebView version is not recorded here.
- Investigate the stuck full reload (section 5).
- `About.razor` says "This hosted version is a beta demo" and uses a layout without `NavMenu`; decide the mobile wording.
- Text in Notes and Journal is persisted only on a save action; consider saving when the app is suspended.

### #285 Touch and responsive layout

- **The earlier proposal to add portrait usability (for example 768x1024) to the acceptance criteria is withdrawn** (the tablet app is landscape only, Frank, 2026-11-28). The issue's 1024x768 and 1280x800 stand; the Play map tab does not fit at 1024x768 (section 5).
- `viewportPanned` is dispatched by `canvasTools.js` but **nothing listens**: arrow keys move the offset without redrawing. Redraw in JS or call back into .NET; touch pan needs the same path.
- `resizeCanvas()` writes the measured pixel size into `canvas.style.width/height`, so after the first call CSS can no longer resize the canvas. Remove that.
- The window `resize` handler repaints only the background, so rooms disappear on resize or rotation until .NET redraws.
- A resize while the map tab is hidden may size the canvas to zero **[unverified]**.
- `dotCanvas` is fixed at 800px (`Play`) beside a 250px menu, wider than a 1024px landscape iPad (observed: horizontal scroll at 1024, 800 and 768 wide); `AdventureInit` reuses the id at 300px.
- `Combat.razor` places 550, 350 and 400px cards in one row; `AdventurerCard` has a 550px column.
- Dialogs already shrink to a 768px viewport. `min(800px, 95vw)` is accepted by `DialogParameters.Width` if a side margin is wanted. Check the content of the dialogs not yet opened.
- The document-level arrow key handler skips only `INPUT` and `TEXTAREA`; it may swallow arrows in Fluent fields **[unverified]**.
- Noticed in passing: `Play.RollDice` discards its result, so the "Roll Dice" button shows nothing. Decide separately.

## Open questions

Frank answered questions 1, 2, 3 and 5 on 2026-11-28: "For 280 yes default are accepted". Question 4 is still open and deferred with the iOS work.

1. Is it acceptable that the web layout and router become interactive (section 1)? The alternative keeps per-page modes through a host-provided static setting. **Answer: accepted, they become interactive.**
2. Should the unused `CombatTurnConsole.razor` and the placeholder `/adventurer/{State}` text move as they are (assumed yes: #283 is a move, not a cleanup)? **Answer: yes, move them as they are.**
3. Minimum iOS version: accept 16.4? **Answer: yes.**
4. How will a Mac (and, for physical checks, an iOS device) be obtained for the iOS WKWebView verification now on #284 (section 5)? This replaces the earlier question of whether it may move from #280. **Open, deferred:** how to get a Mac or an iOS device is undecided, and there is no budget for the Apple Developer Program (section 5).
5. Android: is it acceptable to require an up-to-date System WebView, even though API 24 devices are nominally supported? **Answer: yes.**

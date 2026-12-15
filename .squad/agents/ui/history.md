# UI — History

## Core Context

- **Role:** Blazor UI Engineer
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

### 2026-11-28: #283 shared UI library (src/2d6-dungeon.UI)

- Pages, layouts, dialogs, Routes and assets live in `2d6-dungeon.UI`; the web host keeps App.razor (the only render mode), About, Error and favicon. Asset URLs are `_content/2d6-dungeon.UI/...` with no leading slash. Tests in `2d6-dungeon.UI.Tests` enforce this. New projects go in both the `.sln` and `2d6-dungeon-web.slnf`.
- Browser testing with playwright-core and headless Edge: `fluent-dialog` hosts have zero size (do not filter on `:visible`); FluentTextField and FluentNumberField commit on change, so press Tab after fill; compare against a published build of the base commit pointed at the same DAB to separate regressions from existing behaviour.
- Existing behaviour seen in both base and head: navigating away within milliseconds of closing a dialog logs an `ObjectDisposedException` from Fluent's `ReturnFocusAsync`; DAB can need `docker start dab` after `compose up` (#303).

### 2026-11-29: #285 landscape tablet play screen

- The map is repainted by canvasTools.js from the shapes kept on the canvas element; .NET only calls onResize and then DrawRoom/DrawDoor. Never write a size into the `#dotCanvas` style. `#dotCanvas` is also the 300px preview in AdventureInit; only `canvas.map-canvas` drags and takes arrow keys. Viewport offsets are still global across adventures.
- Android emulator: the API 30 tablet AVD has Chrome 83, which cannot parse .NET 10 blazor.web.js (base too). `Android_Emulator_35` (Chrome 124) works with `-read-only`, `wm size 1200x1920; wm density 240; user_rotation 1`, `adb reverse` and CDP on `chrome_devtools_remote`; `adb shell input swipe` gives real touch. Wait for the map to finish drawing before a screenshot.
- Stopping a background shell task does not always stop the `dotnet` server it started: check the port and stop that PID before republishing.
- DAB `PUT` replaces the whole row; use `PATCH` to change a saved blob in a browser probe.
- Chrome switches a canvas to software after `getImageData`, so compare pictures only after a few readbacks.

### 2026-11-29: #284 mobile About revision

- Pages of the MAUI host can be render-tested without workloads: `2d6-dungeon.Mobile.Tests` (Razor SDK) links the app's `_Imports.razor` and the page as `RazorComponent`, and the framework's `HtmlRenderer` renders it. The linked page gets namespace `c5m._2d6Dungeon.Mobile.Tests.Pages`.
- In the Bash tool, a heredoc script lost doubled backslashes; use the Edit tool for files with Windows-style paths.

### 2026-12-03: #286 Android workflow test revision

- The `build-apk` pull-request gate is guarded by a text assertion in `AndroidReleaseTests`. For mutation runs, copy the whole tree (`git ls-files -co --exclude-standard`): a copy of `src` alone does not build (`database/scripts` is embedded) and fails the icon test.
### 2026-12-03: #300 Play page Save without an adventure

- In PlayBoard.razor, controls that need `currentAdventure` belong inside the loaded (`else`) branch; `PlaySaveTests` relies on no fluent-button being on the screen otherwise.
- A browser probe can run as one node script that starts the DAB stand-in and published web apps as its own children (`services__dab__http__0` points the app at the stand-in), so only its own processes are stopped. playwright-core is reused through `createRequire` from `.squad/.scratch/ui-286`.
### 2026-12-02: #286 save export/import UI

- Contract in `UI/Files` (IFileExchange, PickedFile, FileSaveResult) committed first; web uses BrowserFileExchange + a real `<InputFile>` inside a styled `<label>` (re-keyed per import so the same file can be picked again). Components that need `IFileExchange` and `ISaveImporter` (Settings, both pickers) fail to render in a host that does not register them: Mobile must.
- Fluent data grid rows are `[role=row]`, not `fluent-data-grid-row`. A child `<span @onclick:stopPropagation>` keeps a row-button click from opening the row (FluentButton `stopPropagation="true"` as used on the old buttons is just an unmatched attribute).
- UI.Tests have no bUnit: the custom TestRenderer finds components with `Components<T>()` and buttons by `title`; added fakes `FakeFileExchange`/`FakeSaveImporter` and previews on `FakeD6Service`.
- Browser check without Docker: a 30-line Node fake of DAB (in-memory adventurer/adventure CRUD, `value` envelope) on port 5199 and `services__dab__http__0=http://localhost:5199` for the web client; `npm i playwright-core` in the scratch folder. Stop only the PIDs listening (git-bash `$!` is not the Windows PID).
- In git-bash `sed -i` on a CRLF file stripped every CR; check `git diff --stat` after sed.

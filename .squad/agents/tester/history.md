# Tester — History

## Core Context

- **Role:** Test Engineer
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

### 2026-11-28: #283 revision (route parameters and Dungeon theme)

- Under the global interactive router a page survives a URL change that only alters route parameters. A component that reads a parameter once must be keyed by it (`Play` keys `PlayBoard`; `TheAdventure` keys its children), so state, child components and loads in flight go with the old instance.
- A replaced component can still finish an await. Page-wide targets (the `dotCanvas` ID, dialogs) need a guard: `DetachableJSRuntime` for canvas calls, a disposed flag before opening a dialog.
- DOM changes made by script (the `dungeon-theme` body class) survive interactive navigation. Undo them in `DisposeAsync`; skip it when prerendering and tolerate `JSDisconnectedException`.
- `ComponentHost<T>` in the UI tests re-renders one component with new parameters and holds back loads or script calls, without bUnit.
- Browser comparison with base: `history.go(n)`, `Blazor.navigateTo`, and `docker pause` on the data API for a slow load. Two hosts sharing one database differ in list lengths and new IDs; canvas hashes can differ once under load on either host, so repeat before calling it a defect.

### 2026-11-29: #285 review (landscape tablet play screen): REJECT

- `#dotCanvas` is shared by the play map and the AdventureInit preview, and the viewport offsets are global: any automatic move of the offsets must be checked on the preview after in-app navigation.
- When a fixed size becomes flexible, test widths well below the target (390 to 900) against base; `min-width: 0` next to a fixed-width menu collapses the map.
- Measure shadow DOM controls too: FluentNumberField steppers stay 28x12 when the field is 44px high.
- Browser setup: `docker compose -p <name> up -d mysql dab`, publish head and a `git archive` of base, run both on separate ports. Seed an adventurer by DAB POST and PATCH. The trash button on the load page deletes without confirmation.
- `Runtime.queryObjects` shows detached canvases retained after navigation in base too; not a regression signal by itself.

### 2026-11-29: #285 re-review of ae93770: REJECT (locked door dialog scrollbars)

- Headless browsers hide scrollbars. For dialog and layout checks launch with `ignoreDefaultArgs: ['--hide-scrollbars']` and compare scroll containers (shadow roots included) with base. I missed a 2px overflow with two visible scrollbars in the first review.
- `overflow-y: auto` also makes the x axis scroll; a FluentGrid's negative margins then show a horizontal bar.
- Re-read the issue comments at the start of every re-review: an owner "Updated Agent Brief" posted after my REJECT took my item 3 out of scope, and the retrospective and revision did not follow it.
- Compose setup: `MYSQL_DATABASE` must be `db2d6`.

### 2026-11-29: #285 re-review of 164bc37: REJECT (shrink behaviour against the 16:02Z brief; dialog scrollbars cleared)

- Re-read the issue comments with timestamps at the start and again just before the verdict: a second Updated Agent Brief arrived before the commit and a triage update arrived during the review. A status comment saying a question is open may not have seen the owner comment before it.
- A control run proves a CSS fix: force the old value in the same page (10px padding) and compare with the new one and with base.
- `hasTouch: true` without `isMobile` gives a coarse pointer and keeps classic scrollbars.
- Scripts in `.squad/.scratch/tester-285/r3/` (own compose override on ports 3395/5395, state reset between dialog runs).

### 2026-11-29: #285 review of d5a8313: APPROVE (shrink behaviour removed)

- To prove "repaint only", compare offsets, zoom, shape args and painted wall rects before and after each shrink, and run the same script with the old `canvasTools.js` served through `page.route` as a control.
- Two dice tests failing in one run are one collision on static `DiceResult.RollDie` (#302); the wrong values in the log show which lambda was active. Windows rarely reproduces it (0 of 30).
- A `git archive` build of the service tests needs `database/` besides `src/`.
- The local database stack is `src/docker-compose.yml`; export `MYSQL_ROOT_PASSWORD` and `MYSQL_DATABASE=db2d6`, override container names and ports. The web project is `src/2d6-dungeon-web-client`. Scripts in `.squad/.scratch/tester-285/r4/`.

### 2026-11-29: #284 review of 682ca37 (MAUI app): REJECT (tablet profile, WebView version item, About uninstall text)

- Emulator: `-avd Android_Emulator_35 -read-only -port 5590 -no-window`, `wm size 1200x1920; wm density 240`, airplane mode, Release APK from a `git archive` copy. CDP driver and scripts in `.squad/.scratch/tester-284/` (`cdp.mjs`, `st/`).
- Android backup check: `bmgr enable true`, `bmgr transport com.android.localtransport/.LocalTransport`, app not force-stopped, `bmgr backupnow <pkg>`, uninstall, install. Check any "uninstall removes data" claim against this.
- Proving a script workaround is needed: `Page.addScriptToEvaluateOnNewDocument` that blocks its `addEventListener`, then reload. Without `fluentEchoes.js` the UI thread used a full core. With it, scripted same-tick stepper bursts drop the last change.
- `location.reload()` reproduces the stuck BlazorWebView reload; the error bar "Reload" link only navigates in-app.
- Keyboard insets below API 35 can be checked on the API 30 tablet AVD with a lowered minSdk build by injecting a textarea into the old-WebView message page.
- Surviving mutations in `2d6-dungeon.Mobile.Tests`: keyboard inset listener, `AppDataDirectory` path, database init call, `allowBackup`, About text.

### 2026-11-29: #284 re-review at af3c673: APPROVE

- `avdmanager create avd` rewrites `config.ini` of other AVDs. Copy every AVD config before creating one, and warn the user when AVD changes are restricted.
- Tablet AVD `2d6_Tablet_API35`: CSS to screen pixels is x*2, y*2+48. Scripts in `.squad/.scratch/tester-284/r2/`.
- Typing through CDP `Input.insertText` hid dropped characters. Test text fields with `adb input tap` on the on-screen keyboard keys, several runs, and log the interval between input events.
- Compare latency-sensitive input on web through a TCP delay proxy; localhost hides the loss.
- API 35 tablets have `ignoreOrientationRequest` true: a landscape lock shows as a letterbox in portrait. `wm set-ignore-orientation-request false` is the control (restore it).
- `explore.mjs` stops after 250 steps; loop it until the locked door dialog appears.

### 2026-12-03: #298 review of 56c625f (content refresh): REJECT (Aspire restore commands; restore of a pre-refresh backup on new images)

- Run documented commands verbatim: extract the ```sh blocks from the doc and run each line with `pwsh`. Follow recovery and restore sections for every install type, not only the happy path.
- Isolation: the root `docker-compose.yml` has `name: 2d6-dungeon`; set `COMPOSE_PROJECT_NAME`. A local `registry:2` lets `docker compose pull` work with unpublished images. For `src/`, add an override via `COMPOSE_FILE` (container names, `ports: !override`).
- MySQL healthcheck passes during first initialization; wait for "port: 3306  MySQL" in the log before changing mounted scripts or inserting rows.
- Published v0.5.2 images give real old saves (armour `dice_set` numeric). `/adventurer/load` is a stub page; list adventurers on `/theadventure/new`.
- Scripts in `.squad/.scratch/tester-298/` (`blocks.mjs`, `run.ps1`, `snap.sh`, `mut.py`).

### 2026-12-03: #298 re-review of a489345: APPROVE

- A real AppHost runs headless from a scratch clone: throwaway `UserSecretsId` in the csproj, `dotnet AppHost.dll` with `ASPNETCORE_URLS`, `ASPIRE_ALLOW_UNSECURED_TRANSPORT=true`, `DOTNET_ENVIRONMENT=Development`. Checking out v0.5.2 and then HEAD in the same clone replaces the MySQL container (9.6 to 9.7), a real replaced-container test.
- Afterwards remove the `sqlsvr2d6-*` container with `-v`, the `aspire-persistent-network-*` network and the secrets folder.
- The web app listens on a random port: find it with netstat by the `2d6-dungeon-web-client` process ID.
- Scripts in `.squad/.scratch/tester-298/r2/`.

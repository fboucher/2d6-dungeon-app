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

### 2026-12-03: #286 Android build workflow review of 5016e9e: REJECT (test does not guard the release gates)

- Workflow `run` blocks can be reproduced in `mcr.microsoft.com/dotnet/sdk:10.0` with a small Python evaluator of their `env` expressions (`.squad/.scratch/tester-286b/wf.py`, `setup.sh`, `scen.sh`). Android deps: openjdk-17, `USER=root`, `-t:InstallAndroidDependencies`.
- Reusing one source tree across signing scenarios is misleading: incremental Release builds keep the earlier signature. Delete `bin`/`obj` before each signing case.
- Substring tests on workflow and csproj text need mutation runs (`mutate.py`): 9 of 11 survived.

### 2026-12-03: #286 Android re-review of bc24805: REJECT (build-apk job condition unguarded)

- For workflow gates, mutate every job `if:`, not only the ones named before: I left `build-apk`'s `!= 'pull_request'` out of my first 11 mutations.
- Tests that read the csproj and workflow at run time allow `dotnet test --no-build` mutation runs (48 in about 5 minutes). Script: `.squad/.scratch/tester-286b/mut2.py <tree copy> mutate.py`.
- CI reproduction: copy a `git -c core.autocrlf=false archive` of `src database medias .github docs` into the SDK container, run as `--user 1001:1001` with the `build-dotnet.yml` commands.

### 2026-12-03: #286 Android re-review of 0f68d68: APPROVE (build-apk condition guarded)

- Taking the safeguard inventory from the workflow and csproj first, then mutating each entry, settles what is blocking against the clearing condition in one pass: 70 mutations, survivors all advisory.
- Before calling a disabled step harmless, follow what the later steps need: the upload only finds files the signature check step creates.
- `mut2.py` runs about 10 s per mutation; run it in the background and wait for its notification.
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
### 2026-12-03: #302 review of ea1041b..d1dacf1 (injected dice): APPROVE

- Flake and fix control: one Linux SDK container each for head and base (git archive tar mounted read-only, build once, loop `dotnet test --no-build`). Base failed 5 of 60, head 0 of 60. Script `.squad/.scratch/tester-302/loop.sh`.
- Mutate a scratch `git archive` copy, not the tree: `.squad/.scratch/tester-302/mutate.py`.
- Surviving mutations: constant or 0..5 default in Roll1Dice/Roll2Dice, a die cached statically inside Roll2Dice.
- A new public member on a domain type: check it against SaveCodec serialization (`Adventure.GameTurn` is private, so GameTurn is not serialized).
- Two loop containers plus a Windows build can time out a vstest host connection ("Failed to negotiate protocol"); rerun that project once load drops.
### 2026-12-03: #300 review of 89e0f70: REJECT (unknown-ID test fakes the wrong exception)

- Real DAB answers an unknown-ID GET with 200 and an empty list, so `GetAdventure` throws `InvalidOperationException` (ADR 0001 provider table). Check every fake or DAB stand-in against that table; narrow the production catch to the faked type as a mutation.
- Compose probe: override file with `ports: !override` and own `container_name`s; DAB exits on a fresh volume (#303), `docker start` it. `docker compose down -v --rmi local` removes the project's built image.
- With DAB stopped, a failing request takes 20 to 45 s to surface; wait for the error bar, not a fixed few seconds.
- Mobile builds without installs for `net10.0-windows10.0.19041.0` and `net10.0-android` from a `git archive` of `src database medias docs`.
- playwright-core is reusable via `createRequire` from `.squad/.scratch/ui-286`. Scripts in `.squad/.scratch/tester-300/`.

### 2026-12-03: #300 re-review of 9c17fd9: APPROVE

- A narrow test-only revision: diff against the rejected commit, repeat the clearing mutation, restore from a scratch copy and compare `git hash-object` with HEAD, then run `src/2d6-dungeon-web.slnf`.
- `squad` is on PATH here; there is no `.squad/squad.mjs`.
### 2026-12-02: #286 tests and review of ba0cd54..7b72f02: REJECT (browser oversize message)

- Tests in `2d6-dungeon-service.Tests` (SaveFileKit, ImportTargets: one test body runs on in-memory SQLite, temp-file SQLite and FakeDataApi). Mutation driver `.squad/.scratch/tester-286/mutate.py` runs on a copy (`copy/`), 58 mutations, all killed but R29.
- The Bash tool rewrites `\n` in heredocs; write scripts with the Write/Edit tools. Python replace calls with backslashes in a heredoc corrupt the file.
- Device: `adb -s emulator-5586`, `tapname` helper dumps uiautomator and taps by text (scrolls the SAF list); CDP via `cdp.mjs` copied from tester-284. Debug APK needs `-p:EmbedAssembliesIntoApk=true`; builds take 7 minutes with other work running and cause "System UI isn't responding" on the emulator.
- Browser without Docker: the ui-286 `fakedab.mjs` (port copied to 5299) + `dotnet run --no-build --no-launch-profile` of the web client with `services__dab__http__0`, Edge via playwright-core from ui-286/node_modules. Stop only the PIDs listening.
- Blazor InputFile `OpenReadStream(max)` throws its own message above max: check what the player sees for oversize files in the browser, not only in unit tests.

### 2026-12-02: #286 re-review of ad60f8a: APPROVE

- Oversize browser file fix verified in headless Edge: count websocket `framesent` bytes per import to prove nothing large is uploaded (about 300 bytes for 21/30 MB, 21 MB for exactly 20 MB). Scripts `.squad/.scratch/tester-286/web/w3.mjs` to `w5.mjs`.
- A fake of `IBrowserFile` must enforce `maxAllowedSize`; mutating the component on a copy (old max+1, `>=`, zero length, always open) killed the new tests every time.
- `setInputFiles([])` or a chooser `setFiles([])` fires a change with no file; `args.File` throws "No file was supplied" (pre-existing). Real cancel on the fresh keyed input fires no change.
- Docker daemon still down: web stack items stay UNMET; fakedab stands in for ids and size limits.

### 2026-12-03: #286 real MySQL + DAB checks at d14e504: all pass, APPROVE stands

- Real stack with the branch web image: `.squad/.scratch/tester-286/stack/dc.sh` (project tester286, ports 3386/5386/8386); scripts in `real/` (`lib.mjs`), provider console tool `xtool/` (SQLite import/export, importer past the reader).
- On a fresh volume the compose healthcheck passes during MySQL's temporary init server, so DAB exits; `docker compose start dab` once MySQL listens on TCP.
- The web host's standard resilience handler retries POST/PUT/DELETE; with DAB down each failed request costs about 23 to 30 s. Time long clean-up paths.
- DAB writes MySQL through XA: killing DAB mid-write can leave a prepared transaction locking the row (`xa recover convert xid`, `xa rollback`). Clear it before bulk deletes.
- Force server failures with throwaway triggers (`signal sqlstate '45000'`, `sleep`). Use `--default-character-set=utf8mb4` in the mysql client for non-BMP names.

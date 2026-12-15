# Core — History

## Core Context

- **Role:** .NET Core & Data Engineer
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

- 2026-11-28 (#281): service project split into src/2d6-dungeon.Core and src/2d6-dungeon.Storage.Http (tests keep the name 2d6-dungeon-service.Tests). Many sources are stored with CRLF in Git: check `git ls-files --eol` before committing moved files. Compose smoke: DAB can exit on a fresh MySQL volume because the healthcheck passes during init; `docker start` it.
- 2026-11-28 (#297): row IDs are applied in Core load paths (Adventurer.FromDto, Adventure(AdventureDTO)); Storage.Http AdventurerCreate is POST then PUT with delete on failure. Unlinked adventures (adventurer_id 0) stay unlinked. Compose override with `ports: !override` and own container_name values isolates a smoke stack; headless Edge via playwright-core drives the Fluent UI.
- 2026-11-28 (#282): Storage.Sql added; the web build must not reference it. The MySQL parity project is outside the solution (needs D6_PARITY_MYSQL) and runs in content-parity.yml. In Git Bash here, heredocs can collapse double backslashes; write files containing them with the Write/Edit tools. The GameTurnTests static dice flake still occurs (2 of 20 local runs).
- 2026-11-28 (#283 revision): FluentTreeItem 4.14.2 renders `selected` from InitiallySelected, not Selected, and OnSelectedChange also fires for the item losing selection. A tree that persists across navigations keeps stale browser selection (duplicate history entries, dead clicks). Fix: `@key` the tree view by URL, bind InitiallySelected, ignore `!item.Selected`. With per-page interactivity (before the shared UI) the component was rebuilt per navigation; when moving to an interactive router, compare history.length, Back/Forward and component UI state step by step against base.
- 2026-11-29 (#285 revision, locked door dialog): a FluentGrid reaches 4px per `Spacing` step outside its parent (negative margin, `width: calc(100% + 24px)` at 3). Inside a scroll container the padding must be at least that, or both axes overflow by the difference. Measure with headless Edge and `ignoreDefaultArgs: ['--hide-scrollbars']`, all dialog phases. A success toast covers the dialog's title close button for a while at short heights. Scripts in `.squad/.scratch/core-285/`.

- 2026-12-03 (#298, content refresh): published v0.5.2 images are a real "old content" install. Aspire uses mysql:9.7 (GTIDs on), keeps its persistent container when database/scripts changes, and the container keeps old script copies; stop the AppHost with Stop-Process on its own PID and isolate with a clone plus a throwaway UserSecretsId (it writes secrets.json there). mysql keeps running a script after the docker exec client dies. DAB restart-loops when a content table is missing. In Git Bash here `read -t N <> <(:)` does not wait; use `timeout N tail -f /dev/null`. Fluent text areas of hidden tabs come first in the DOM: select `fluent-text-area:visible`.
- 2026-12-03 (#302): the static DiceResult.RollDie is gone; inject dice (Roll1Dice/Roll2Dice argument, GameTurn.RollDie). The flake does not show in a few Windows runs; reproduce races in an SDK container (git archive tarball mounted read-only, build once, loop `dotnet test --no-build`; script in `.squad/.scratch/core-302/loop.sh`). In CRLF files `git diff --check` reports every added line as trailing whitespace.
- 2026-12-03 (#300 revision): a test fake must throw what the real providers throw (unknown ID: InvalidOperationException in both, ADR 0001 "Provider behaviour"), or narrowing the page's catch goes unnoticed.
- 2026-12-02 (#286 Core): Saves/ now has SaveBundleReader (JsonDocument, all checks before any write), SaveExporter (Utf8JsonWriter via ID6Service only) and ISaveImporter in SqliteD6Service (one transaction) and Storage.Http D6Service (POST empty blob, PUT full row, cleanup + LeftBehind). Providers import decoded copies and set ids in row, blob and embedded adventurer. In the Bash tool, heredocs containing many quotes can fail with "unexpected EOF"; use the Write tool and a script file in .squad/.scratch. D6Service.cs is CRLF in Git, patch with newline=''.

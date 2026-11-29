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

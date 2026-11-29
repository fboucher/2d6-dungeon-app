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

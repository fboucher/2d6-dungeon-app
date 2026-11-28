# Lead — History

## Core Context

- **Role:** Lead / Architect
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

### 2026-11-28: #283 review (2c872ae..97040d2): REJECT

- Documentation navigation lost its scroll reset: `.body-content` is the scroll container, and the interactive router does not reset it. When a change alters rendering or routing, compare base and head in a browser, including scroll position and focus, not only that pages load.
- GameTurnTests unique-room failure is the #302 static dice flake (seen on base and head in Linux loops); compare failure rates over many runs, not 2 against 6.

### 2026-11-28: #283 re-review (97040d2..70c7696): REJECT

- Scroll fix accepted; found that documentation tree clicks push duplicate history entries (present since 97040d2, missed in the first review). When routing or rendering changes, compare multi-step Back/Forward chains and history.length against base, not a single back.
- Without Docker, a small Node mock of the DAB REST endpoints is enough to compare navigation behaviour between two published web hosts.

### 2026-11-28: #283 third review (70c7696..3d72345): REJECT

- Tree history fix accepted. A full sweep found stale page state on history jumps between URLs of one page (Play, TheAdventure) and the persisting Dungeon theme class (which Lead had wrongly listed as advisory in round one). On the first review of a routing change, sweep every page with history.go jumps, not only single Back steps, and judge each difference against the acceptance criterion at once.

### 2026-11-28: #283 fourth review (3d72345..f4f66e3): APPROVE

- Canvas hash comparisons are noisy in headless Edge (1 to 2 pixels, delta 1, on base too). Compare pixels over repeated runs before treating a hash difference as a defect.
- For a body moved to a new component, diff the old file against the new one directly; the review then covers only the intended changes.

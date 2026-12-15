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

### 2026-11-29: #285 narrow revision: removed the room-preserving shrink (Frank: "remove")

- A resize only repaints: `redrawMap` never changes `canvas.map` offsets or zoom, except to answer a pending `keepRoomInView` request (first view of a play board under 800px, which waits while the map is hidden). `here` and `seen` are gone.
- To prove tests fail on the old code, `git archive` the old head into the scratchpad, copy the new test files in and run `dotnet test` there; the working tree stays untouched.
- Browser measurement: compose project with an override (own container names and ports, `MYSQL_DATABASE=db2d6`), published head and base on separate ports, scripts in `.squad/.scratch/lead-285/`. At 1920x1080 to 800x500 the entrance room leaves the map without moving the view; that is the decided behaviour.
- Never put a bare `cat > file` without input in a shell command: it waits on stdin and the whole command hangs.

### 2026-12-03: #298 revision after Tester's REJECT (docs/content-refresh.md only)

- Restore is now one block per install type, each followed by "refresh again"; verified from v0.5.2 on published images (local registry on a throwaway port so `docker compose pull` works), the checkout compose and a real AppHost run from a clone with a throwaway UserSecretsId.
- Upgrading the AppHost from v0.5.2 (mysql:9.6) to HEAD (mysql:9.7) replaces the persistent container and removes its volume: a natural replaced-container test.
- DAB must be (re)started after a refresh from v0.5.2: refreshing while it runs leaves adventurer creation broken until restart.
- Running the AppHost headless: build, then `dotnet AppHost.dll` with ASPNETCORE_URLS, ASPIRE_ALLOW_UNSECURED_TRANSPORT=true and DOTNET_ENVIRONMENT=Development; stop only that PID. Remove its sqlsvr2d6-* container and aspire-persistent-network afterwards.
- Precision on the DAB line above: observed once (refresh run while DAB and web app were running, then creation failed); the clean run with both stopped worked. That a restart alone fixes it was not tested.

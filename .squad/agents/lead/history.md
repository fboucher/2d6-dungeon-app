# Lead — History

## Core Context

- **Role:** Lead / Architect
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

### 2026-11-28: #283 review (2c872ae..97040d2): REJECT

- Documentation navigation lost its scroll reset: `.body-content` is the scroll container, and the interactive router does not reset it. When a change alters rendering or routing, compare base and head in a browser, including scroll position and focus, not only that pages load.
- GameTurnTests unique-room failure is the #302 static dice flake (seen on base and head in Linux loops); compare failure rates over many runs, not 2 against 6.

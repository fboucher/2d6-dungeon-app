# Squad Decisions

## Active Decisions

### 2026-11-26: Epic #278: mobile is added alongside the web app; defaults accepted for pre-Phase 1 questions
**By:** Frank
**What:** Epic #278: mobile is added alongside the web app; defaults accepted for pre-Phase 1 questions
**References:** #278, #279, #280, #281, #284, #285
**Why:** Stated by Frank on 2026-11-26 ("use the defaults", "We are adding mobile version web stays"). Applies to Epic #278.

1. We are ADDING a mobile version. The web app stays. Docker/MySQL remain supported, with database/scripts/2-data.sql and the data CSV files as the single source of game data (no drift between web and mobile).
2. Create new projects 2d6-dungeon.Core and 2d6-dungeon.Storage.Http (rather than stripping the current service project in place). Keep ID6Service for now; split into focused repositories later.
3. REPOSITORY_DESIGN.md is advisory only. Architecture decisions are recorded in tracked files under docs/adr/.
4. Tablet UI reuses the web MainLayout; landscape first, portrait usable.

Not yet decided: Mac and Apple Developer account, distribution channel, app name/bundle ID/minimum OS versions (needed for #284 and #286).

## Governance

- All meaningful changes require team consensus
- Document architectural decisions here
- Keep history focused on work, decisions focused on direction

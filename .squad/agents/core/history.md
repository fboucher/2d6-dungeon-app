# Core — History

## Core Context

- **Role:** .NET Core & Data Engineer
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

- 2026-11-28 (#281): service project split into src/2d6-dungeon.Core and src/2d6-dungeon.Storage.Http (tests keep the name 2d6-dungeon-service.Tests). Many sources are stored with CRLF in Git: check `git ls-files --eol` before committing moved files. Compose smoke: DAB can exit on a fresh MySQL volume because the healthcheck passes during init; `docker start` it.
- 2026-11-28 (#297): row IDs are applied in Core load paths (Adventurer.FromDto, Adventure(AdventureDTO)); Storage.Http AdventurerCreate is POST then PUT with delete on failure. Unlinked adventures (adventurer_id 0) stay unlinked. Compose override with `ports: !override` and own container_name values isolates a smoke stack; headless Edge via playwright-core drives the Fluent UI.

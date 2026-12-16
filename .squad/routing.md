# Work Routing

How to decide who handles what.

## Routing Table

| Work Type | Route To | Examples |
|-----------|----------|----------|
| Architecture, scope, triage, code review | Lead | Project boundaries, spike recommendations, interface design, PR review, issue triage |
| Core domain, repositories, storage | Core | `2d6-dungeon.Core` extraction (#281), SQLite provider and schema (#279, #282), data seeding, CSV and SQL reference data, DAB/HTTP adapter, save export/import format |
| Shared UI and web client | UI | `2d6-dungeon.UI` Razor Class Library (#280, #283), Fluent UI pages and dialogs, `canvasTools.js`, dice animation, touch gestures and responsive Play layout (#285) |
| Mobile app and delivery | Mobile | .NET MAUI Blazor Hybrid app (#284), iOS and Android platform code, asset packaging, file picker and share sheet, signing, distribution, mobile CI/CD (#286) |
| Testing and quality | Tester | Unit tests in `2d6-dungeon-service.Tests`, in-memory SQLite tests, regression checks for the web app, acceptance criteria, test review |

## Epic #278 Ownership

Each issue has one accountable owner. Others contribute or review.

| Issue | Phase | Owner | Contributors | Blocked by |
|-------|-------|-------|--------------|------------|
| #279 Spike: data seeding, SQLite schema, content upgrades | 1 | Core | Mobile | — |
| #280 Spike: RCL extraction vs. tablet-specific UI | 1 | UI | Mobile | — |
| #281 Extract network-free Core package | 1 | Core | Lead, Tester | — |
| #282 Offline SQLite data provider | 2 | Core | Tester | #279, #281 |
| #283 Extract `2d6-dungeon.UI` | 2 | UI | Tester | #280, #281 |
| #284 Scaffold MAUI Blazor Hybrid app | 3 | Mobile | Core, UI | #282, #283 |
| #285 Tablet touch gestures and responsive layout | 3 | UI | Mobile, Tester | #283 |
| #286 Save export/import and mobile CI/CD | 3 | Mobile | Core, UI, Tester | #284 |

## Issue Routing

| Label | Action | Who |
|-------|--------|-----|
| `squad` | Triage: analyze issue, assign `squad:{member}` label | Lead |
| `squad:{name}` | Pick up issue and complete the work | Named member |

### How Issue Assignment Works

1. When a GitHub issue gets the `squad` label, **Lead** triages it — analyzing content, assigning the right `squad:{member}` label, and commenting with triage notes.
2. When a `squad:{member}` label is applied, that member picks up the issue in their next session.
3. Members can reassign by removing their label and adding another member's label.
4. The `squad` label is the "inbox" — untriaged issues waiting for Lead review.

## Rules

1. **Eager by default** — spawn all agents who could usefully start work, including anticipatory downstream work.
2. **Scribe always runs** after substantial work, always as `mode: "background"`. Never blocks.
3. **Quick facts → coordinator answers directly.** Don't spawn an agent for "what port does the server run on?"
4. **When two agents could handle it**, pick the one whose domain is the primary concern.
5. **"Team, ..." → fan-out.** Spawn all relevant agents in parallel as `mode: "background"`.
6. **Anticipate downstream work.** If a feature is being built, spawn the tester to write test cases from requirements simultaneously.
7. **Issue-labeled work** — when a `squad:{member}` label is applied to an issue, route to that member. Lead handles all `squad` (base label) triage.
8. **Review gate** — every code or test change is reviewed by someone who did not write it (Lead or Tester) before it is called done.

## Work Type → Agent

| Work Type | Primary | Secondary |
|-----------|---------|----------|
| Lead / Architect | Lead | — |
| .NET Core & Data Engineer | Core | — |
| Blazor UI Engineer | UI | — |
| MAUI Mobile Engineer | Mobile | — |
| Test Engineer | Tester | — |

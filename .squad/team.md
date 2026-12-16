# Squad Team

> 2d6-dungeon-app

## Coordinator

| Name | Role | Notes |
|------|------|-------|
| Squad | Coordinator | Routes work, enforces handoffs and reviewer gates. |

## Members

| Name | Role | Charter | Status |
|------|------|---------|--------|
| Lead | Lead / Architect | `.squad/agents/lead/charter.md` | ✅ Active |
| Core | .NET Core & Data Engineer | `.squad/agents/core/charter.md` | ✅ Active |
| UI | Blazor UI Engineer | `.squad/agents/ui/charter.md` | ✅ Active |
| Mobile | MAUI Mobile Engineer | `.squad/agents/mobile/charter.md` | ✅ Active |
| Tester | Test Engineer | `.squad/agents/tester/charter.md` | ✅ Active |


## Built-in Support Agents

| Name | Role | Charter | Status |
|------|------|---------|--------|
| Scribe | Decision Merger | `.squad/agents/scribe/charter.md` | 📋 Silent |
| Ralph | Work Monitor | `.squad/agents/ralph/charter.md` | 🔄 Monitor |
| Rai | RAI Reviewer | `.squad/agents/rai/charter.md` | 🛡️ RAI |
| Fact Checker | Devil's Advocate & Verification Agent | `.squad/agents/fact-checker/charter.md` | 🔍 Verifier |

## Coding Agent

<!-- copilot-auto-assign: false -->

| Name | Role | Charter | Status |
|------|------|---------|--------|
| @copilot | Coding Agent | — | 🤖 Coding Agent |

### Capabilities

**🟢 Good fit — auto-route when enabled:**
- Bug fixes with clear reproduction steps
- Test coverage (adding missing tests, fixing flaky tests)
- Lint/format fixes and code style cleanup
- Dependency updates and version bumps
- Small isolated features with clear specs
- Boilerplate/scaffolding generation
- Documentation fixes and README updates

**🟡 Needs review — route to @copilot but flag for squad member PR review:**
- Medium features with clear specs and acceptance criteria
- Refactoring with existing test coverage
- API endpoint additions following established patterns
- Migration scripts with well-defined schemas

**🔴 Not suitable — route to squad member instead:**
- Architecture decisions and system design
- Multi-system integration requiring coordination
- Ambiguous requirements needing clarification
- Security-critical changes (auth, encryption, access control)
- Performance-critical paths requiring benchmarking
- Changes requiring cross-team discussion

## Project Context

- **Project:** 2d6-dungeon-app
- **Created:** 2026-11-26
- **User:** Frank
- **Current epic:** #278, Offline Mobile & Tablet App (iOS & Android)
- **Epic branch:** `epic/278-offline-mobile-app`, based on `v-next`
- **Stack:** .NET 10, Blazor Server, Fluent UI Blazor, .NET Aspire, Data API Builder, MySQL, xUnit
- **Target:** .NET MAUI Blazor Hybrid and SQLite for fully offline tablet play, keeping the existing web app working
- **Naming:** members are named after what they do

# Mobile — History

## Core Context

- **Role:** MAUI Mobile Engineer
- **Joined:** 2026-11-26

## Learnings

<!-- Append new learnings below -->

- 2026-11-26: Wrote docs/ios-setup-guide.md (uncommitted). Facts as of that date, pending independent verification: .NET SDK 10.0.404 / iOS workload 27.2.10000 needs Xcode 27.2, macOS 26.6+, Apple silicon. App Store uploads need Xcode 27 / iOS 27 SDK, min target iOS 15, from April 2027. Xcode 27 builds require UIScene (MAUI 10.0.110+, SceneDelegate + Info.plist manifest) for #284. GitHub: use the xcode-27 image and select 27.2 (macos-26 tops out at Xcode 26.6). Hot Restart unsupported in VS 2026. DR Games distribution permission for app content is unconfirmed.

- 2026-11-26 (correction after fact-check, supersedes parts of the note above): iOS guide updated. VS automatic provisioning needs a Team API key with Admin role. A cloud Mac likely cannot meet #284's "network disabled" Simulator criterion (Simulator networking assumption unverified). Repo root has no global.json, so root builds take the newest SDK; #286 must pin it. CI APK artifacts on this public repo are downloadable by signed-in users, so DR Games permission comes first. xcode-27 runner image was announced as public preview (actions/runner-images #14404); GA not confirmed; Xcode path /Applications/Xcode_27.2.app confirmed. Signing file types other than *.pfx are not yet in .gitignore.

- 2026-11-28 (#283 revision after UI's rejection): the interactive router keeps the scroll position of `.body-content` (the layouts' scroll container). `Documentation.razor` now resets it through a collocated module (`Documentation.razor.js`, imported from `./_content/2d6-dungeon.UI/...`, no host change) when the URI changes, except for URLs with a fragment. Key on the URI, not the slug: `/documentation/home` to `/documentation` is the same article. On base, back/forward also opened at the top. UI component life cycle (including OnAfterRender) is testable with a small `Renderer` subclass, without bUnit (`DocumentationScrollTests`). Verified in headless Edge against a local Production publish; Docker Desktop was not running, MAUI not tried. Other pages still do not reset scroll in general; only documentation was in scope.

- 2026-11-29 (#285 revision after UI's rejection): map viewport state (offsets, zoom, current-room extent, last seen size) lives on `canvas.map`, never in script globals, because the play map and the AdventureInit preview are both `#dotCanvas`. A shrink keeps a fully visible current room and its doors (`keepRoomThroughShrink`). A flex item that must stay usable needs a basis and `min-width` plus a wrapping row; a full-width `touch-action: none` canvas also needs a height cap on narrow touch screens. Fluent number field steppers are sized with `::part(controls|step-up|step-down)`. Browser setup: `src/docker-compose.yml` mysql and dab (`docker start dab` after `up`), seed an adventurer by DAB POST and PATCH, publish `git archive` copies of base and previous head and run them on separate ports. In Git Bash, `sed -i` strips CR from CRLF files here (`app.css`, `canvasTools.js` are CRLF in the index).

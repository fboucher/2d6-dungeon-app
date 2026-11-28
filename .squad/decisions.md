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

### 2026-11-26: ADR 0001 (offline data storage, #279) review: REJECT. Direction is sound; seven gaps must be fixed.
**Status:** Superseded by the later ADR 0001 re-review (APPROVE, 14:07:58) below.
**By:** lead
**What:** ADR 0001 (offline data storage, #279) review: REJECT. Direction is sound; seven gaps must be fixed.
**References:** #279, #278, #281, #282, #286, #297, docs/adr/0001-offline-data-storage.md, core
**Why:** Verdict: REJECT docs/adr/0001-offline-data-storage.md (author Core, reviewer Lead, 2026-11-26).

Accepted direction: Option B, Microsoft.Data.Sqlite, unmodified embedded 2-data.sql + CSVs, Storage.Sql owning the SQL resource, TrimMode=partial, authoritative row ID.

Required changes:
1. Do not apply the standalone load normalization to embedded adventurers. `Rations <= 0 ? 3` would refill rations on every adventure load; 0 is a valid state (ResolveLockedDoorDialog.razor:377, AdventurerCard.razor:313). Define per-member rules and test a Rations=0 round trip.
2. Complete the JSON contract: Creature structure; types and nullability for MappedRoom, Exit, CombatState, Coins, FavorOfTheGods; members whose absence makes deserialization throw.
3. Define AdventureDelete and GetSaveGameCount, including unknown ID behaviour.
4. Import contract must not depend on AdventurerCreate creation validation (saves can hold Weapon=null because of the load defect). State the write path for both providers and what happens to already-lost members.
5. No-drift: existing MySQL volumes keep old content while the web image ships new CSVs. Decide the content upgrade procedure (preserving saves and content IDs), or record Frank's explicit acceptance with a tracking issue. Remove the "content cannot drift" overclaim.
6. Make the MySQL parity check (rows and IDs) mandatory in #282, not "recommended"/open.
7. Give footprint figures for the data library comparison (issue #279 asks for footprint); label iOS size unverified if not measured.

Per reviewer protocol the revision should be made by an agent other than Core; coordinator to assign (Mobile suggested) or Frank to override.

### 2026-11-26: Review of ADR 0002 (shared UI library, #280): REJECT
**Status:** Superseded by the later ADR 0002 re-review (REJECT, 15:06:07) below.
**By:** lead
**What:** Review of ADR 0002 (shared UI library, #280): REJECT
**References:** #280, #278, #283, #284, #285, docs/adr/0002-shared-ui-library.md
**Why:** Verdict: REJECT docs/adr/0002-shared-ui-library.md (author: UI). The core strategy (global render mode, ID6Service injection, routable pages in the RCL, _content asset paths, embedded documentation, shared MainLayout) checked out and is not disputed.

Required changes:
1. #280 analysis point 3 is not done. IDialogService, IToastService, FluentTabs and FluentAccordion are all [unverified] and nothing interactive was run. Verify on tablet viewports in landscape and portrait with what is available: a browser against the prototype, plus Android (this PC has an Android SDK and a tablet AVD, API 30) and/or Windows MAUI. maui-android is not in `dotnet workload list`, so a MAUI Android build may need an install. iOS WKWebView may move to #284 only if Frank accepts that, with an explicit item for #284.
2. Section 6 "A missing line breaks restore" is false on the local SDK: `dotnet restore` with a missing ProjectReference prints "Skipping project ... because it was not found" and exits 0; a later build with implicit restore succeeds. The Dockerfile runs `dotnet build` after `COPY . .`. Correct the sentence (keep the instruction to add the COPY lines). Not tested in a Docker build.
3. Label as [unverified]: "Set SafeAreaEdges=Container ... no CSS change needed" (never run; the cited page says Container lets content extend under the keyboard, relevant to Notes/Journal) and "identical code in both hosts" for embedded documentation (never run in MAUI).
4. Team decision "landscape first, portrait usable": #285 acceptance criteria name only 1024x768 and 1280x800. Add portrait usability (for example 768x1024) to the #285 follow-ups and state it in the Shell paragraph.

Verified: iOS 16.4 and Android API 24 for .NET 10 MAUI Blazor (Microsoft Learn supported platforms); docs/ios-setup-guide.md (15.0) is wrong and needs a fix. 41 razor files, 29 render mode directives plus 3 attributes, 16 injections (3 unused), 20 ID6Service methods used.

Revision: per strict lockout, someone other than UI should revise.

### 2026-11-26: ADR 0001 (offline data storage, #279) re-review: APPROVE Mobile's revision
**Status:** Current verdict for ADR 0001; supersedes the earlier REJECT.
**By:** lead
**What:** ADR 0001 (offline data storage, #279) re-review: APPROVE Mobile's revision
**References:** #279, #281, #282, #284, #286, #297, docs/adr/0001-offline-data-storage.md, mobile
**Why:** Verdict: APPROVE docs/adr/0001-offline-data-storage.md (revised by Mobile; reviewer Lead, 2026-11-26). Supersedes the earlier REJECT. All seven required changes are met; no gap found against #279 or the recorded team decisions. No required changes. The adr-0001 lockout can clear.

Verified in re-review: DAB 1.6.77 returns 404 for PUT/DELETE on unknown IDs and accepts a POST with an empty blob; the content refresh statements run on mysql:8.0 without a selected database, preserve a save row and restore the foreign key; library footprint sums match the measured files; content-row IDs for rooms are unchanged across release tags.

Open questions for Frank do not block the verdict (each has a stated default): Storage.Sql name, Android backup, manual MySQL refresh, standalone 0 rations refilled to 3. Append-only content rows is part of the save contract: Frank should confirm it before the ADR is marked Accepted.

Follow-ups (not done on GitHub): update #281 (load fix, repair function, Storage.Http 404 and paging alignment), #282 (parity job and ID snapshot test in acceptance criteria, no content seeding, GetRoom), #284 (database name, no seeding), #286 (ISaveImporter); tell #297 that lost-member repair depends on re-linking; file an issue for the MySQL content refresh; commit docs/adr/.

### 2026-11-26: Re-review of ADR 0002 (shared UI library, #280), Mobile revision: REJECT
**Status:** Superseded by the later ADR 0002 re-review (APPROVE, 2026-11-28 12:58:31) below.
**By:** lead
**What:** Re-review of ADR 0002 (shared UI library, #280), Mobile revision: REJECT
**References:** #280, #284, #285, docs/adr/0002-shared-ui-library.md, docs/ios-setup-guide.md
**Why:** Verdict: REJECT Mobile's revision of docs/adr/0002-shared-ui-library.md. The four earlier required changes are addressed except for the item below. The docs/ios-setup-guide.md change (iOS 16.4) is approved.

A. Only Frank can close: #280 analysis point 3 requires iOS WKWebView verification. It was not run, and Frank has not accepted moving it to #284. This alone prevents approval. Frank either accepts the move (add the proposed item to #284) or has it run on a Mac. If he declines, docs/ios-setup-guide.md line 38 and its "#279 to #283 need no Mac" statement also need correction.

B. A reviser must fix: the Shell paragraph says the real Play "Game Journal" tab at 768 wide can be selected from the overflow menu, and the FluentTabs row says the same for the test page and real Play page. Evidence shows overflow selection only on the /probe test page; real-play-tabs reports journal "in overflow menu" and never opens it (results-droid768, results-edgeR-only, results-mauiR-only). The "Other tab contents ... no horizontal overflow" row also covers Journal, which was not opened at 768. Run it or reword.

Accepted: AboutContent plus one /about page per host; HostInfo rename; SafeAreaEdges="All"; old WebView finding (documented, #284 follow-up); stuck reload (disclosed, #284 follow-up); Play map horizontal scroll (disclosed, #285 criterion for portrait usability); corrected Dockerfile claim; Android and Windows verification.

Lockout: UI and Mobile are both authors of rejected versions; another agent should make the revision.

### 2026-11-28: Every team decision is reported back to GitHub as a comment on the related issue(s); GitHub tracks decision status.
**By:** Frank
**What:** Every team decision is reported back to GitHub as a comment on the related issue(s); GitHub tracks decision status.
**References:** #278
**Why:** Stated by Frank on 2026-11-28: "every decision should be put back into GitHub. So add comments to make our GitHub issue evolute because GitHub is used to track the status of our decisions". From now on, whenever a decision or review verdict is recorded, add a comment on the related GitHub issue(s) in fboucher/2d6-dungeon-app.

### 2026-11-28: No Mac or iOS device available (Android device only): iOS WKWebView verification moves from #280 to #284 (coordinator's reading) and stays unverified.
**By:** Frank (statement about devices); coordinator (reading that the verification moves to #284)
**What:** No Mac or iOS device available (Android device only). Coordinator's reading, not Frank's wording: iOS WKWebView verification moves from #280 to #284 and stays unverified.
**References:** #280, #284, #278, docs/adr/0002-shared-ui-library.md
**Why:** Stated by Frank on 2026-11-28: "I don't own a Mac or an iOS device. I only have an Android device." Coordinator's reading, reported to Frank: the iOS WKWebView verification (#280, analysis point 3) cannot be run now, so it moves to #284 with the item proposed in ADR 0002 section 5. iOS behaviour remains unverified; this is not a pass and does not drop iOS from the epic. The Android device is available for real-device verification. How a Mac/iOS device will be obtained for #284 is still undecided.

### 2026-11-28: The web version must remain functional and working while the mobile app is built and once it works (Epic #278).
**By:** Frank
**What:** The web version must remain functional and working while the mobile app is built and once it works (Epic #278).
**References:** #278, #281, #283, #284
**Why:** Stated by Frank on 2026-11-28: "I want while mobile app will be working. I still want the web version to be functional and working". Reaffirms the 2026-11-26 decision that mobile is added alongside the web app, and makes a working web app a requirement for all Epic #278 work (#281, #282, #283, #284, #285, #286). Reviewers judge changes against it.

### 2026-11-28: ADR 0002 (shared UI library, #280) re-review of Tester's revision: APPROVE, including the iOS setup guide edits
**Status:** Current verdict for ADR 0002; supersedes the earlier REJECT.
**By:** lead
**What:** ADR 0002 (shared UI library, #280) re-review of Tester's revision: APPROVE, including the iOS setup guide edits
**References:** #280, #278, #283, #284, #285, docs/adr/0002-shared-ui-library.md, docs/ios-setup-guide.md, tester
**Why:** Verdict: APPROVE docs/adr/0002-shared-ui-library.md (revised by Tester; reviewer Lead, 2026-11-28) and Tester's edits to docs/ios-setup-guide.md. Supersedes the 15:06 REJECT of 2026-11-26. No required changes. The ADR 0002 lockout can clear.

A (iOS WKWebView): closed. The ADR quotes Frank verbatim ("I don't own a Mac or an iOS device. I only have an Android device."), labels the move to #284 as the coordinator's reading reported to Frank, keeps iOS [unverified] (not a pass, iOS stays in the epic) and carries an explicit item for #284. Frank has not objected; he did not literally say "move it", and any GitHub comment should keep that wording. The #284 item is to be posted as a comment.

B (Game Journal overflow at 768 wide): closed. Claims now match the evidence: selected from the "+1" menu on the real Play page in Browser and Windows (.squad/.scratch/tester-280 results and screenshots), on the test page in all three, [unverified] on the Android real Play page.

Web requirement (Frank, 2026-11-28): met by the design. The web host stays, was run in the browser prototype (parts, with sample data), behaviour changes are disclosed with an open question, CI keeps building and testing web projects without Mobile, and #283 gets a browser and production-asset acceptance check. Real data, save/load, combat, Release/published output and a Docker build were not checked and are disclosed; #283's own criterion (web works identically under Aspire/Docker) still applies.

Advisories (not required by #280 or a recorded decision):
1. #285 changes shared canvas and layout code; add a desktop web regression check to that work.
2. ios-setup-guide.md "If you have no local Mac when #284 is otherwise done": if the Simulator criterion moves to a follow-up issue, move the WKWebView item with it.
3. ios-setup-guide.md signing section still says "your iPad" although Frank owns none.

Open for Frank (ADR open questions, none blocks the verdict): interactive web layout and router; move unused CombatTurnConsole and /adventurer placeholder as they are; minimum iOS 16.4; how to get a Mac/iOS device for #284; require an up-to-date Android System WebView. He may still object to the iOS move.

### 2026-11-28: The team may commit and push, on epic or feature branches only.
**By:** Frank
**What:** The team may commit and push, on epic or feature branches only.
**References:** #278
**Why:** Stated by Frank on 2026-11-28: "You should be able to commit and push, but stay in the epic or feature branches."

### 2026-11-28: ADR 0001 (#279) open questions: defaults accepted for Q1, Q2, Q4, Q5; Q3 (append-only content rows) pending an explanation.
**Status:** Q1, Q2, Q4, Q5 accepted. Q3 (append-only content rows) is NOT yet confirmed.
**By:** Frank
**What:** ADR 0001 (#279) open questions: defaults accepted for Q1, Q2, Q4, Q5; Q3 (append-only content rows) pending an explanation.
**References:** #279, docs/adr/0001-offline-data-storage.md
**Why:** Frank, 2026-11-28: "for 279 default looks good but I don't understand the impact of the \"content rows are append-only\" so I would like explanation in simple words." Accepted: project name 2d6-dungeon.Storage.Sql; Android cloud backup of saves stays enabled; manual MySQL content refresh; standalone adventurer with 0 rations keeps being refilled to 3. NOT yet confirmed: append-only content rows (explanation given, awaiting Frank).

### 2026-11-28: ADR 0002 (#280) defaults accepted; assume a friend will try the iOS app, shared as an installable package without a public App Store release.
**Status:** Defaults accepted. The friend tester is a planning assumption, not confirmed.
**By:** Frank
**What:** ADR 0002 (#280) defaults accepted; assume a friend will try the iOS app, shared as an installable package without a public App Store release.
**References:** #280, #284, #286, docs/adr/0002-shared-ui-library.md
**Why:** Frank, 2026-11-28: "For 280 yes default are accepted, and let's assumed I will found a friend willng to try the app (assuming I can share a installeble package with them without going to the apple store)." Accepted: web layout and router become interactive; CombatTurnConsole.razor and placeholder text move as they are; minimum iOS 16.4; up-to-date Android System WebView required. Planning assumption, not confirmed: a friend with an Apple device will test iOS. The friend is not yet found; the condition is that a package can be shared without the public App Store. Feasibility and cost of that route must be confirmed with Frank (#284, #286).

### 2026-11-28: Test hardware: Frank's Android device runs Android 12; Visual Studio and emulators on his PC can be used. Expected play orientation is landscape on a tablet.
**By:** Frank
**What:** Test hardware: Frank's Android device runs Android 12; Visual Studio and emulators on his PC can be used. Expected play orientation is landscape on a tablet.
**References:** #284, #285
**Why:** Frank, 2026-11-28: "I assume people will play horizontaly on a tablet. Mine is running Android 12. I also have Visual Studio install on this computer and could run some stuff in emulator." The existing decision "landscape first, portrait usable" is unchanged unless Frank says portrait can be dropped. Whether Frank's device is a tablet or phone was not stated explicitly.

## Governance

- All meaningful changes require team consensus
- Document architectural decisions here
- Keep history focused on work, decisions focused on direction

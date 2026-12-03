# Squad Decisions

## Active Decisions

### 2026-11-26: Epic #278: mobile is added alongside the web app; defaults accepted for pre-Phase 1 questions
**Status:** Item 4 "landscape first, portrait usable" is superseded for the tablet app by the 2026-11-28 portrait drop (tablet app is landscape only). The rest of this entry is unaffected by that change.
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
**Status:** Q1, Q2, Q4, Q5 accepted. The pending status of Q3 (append-only content rows) is superseded by its acceptance in the later 2026-11-28 entry "Content rows are append-only (ADR 0001 Q3 accepted)" below.
**By:** Frank
**What:** ADR 0001 (#279) open questions: defaults accepted for Q1, Q2, Q4, Q5; Q3 (append-only content rows) pending an explanation.
**References:** #279, docs/adr/0001-offline-data-storage.md
**Why:** Frank, 2026-11-28: "for 279 default looks good but I don't understand the impact of the \"content rows are append-only\" so I would like explanation in simple words." Accepted: project name 2d6-dungeon.Storage.Sql; Android cloud backup of saves stays enabled; manual MySQL content refresh; standalone adventurer with 0 rations keeps being refilled to 3. NOT yet confirmed: append-only content rows (explanation given, awaiting Frank).

### 2026-11-28: ADR 0002 (#280) defaults accepted; assume a friend will try the iOS app, shared as an installable package without a public App Store release.
**Status:** Defaults accepted. The friend-tester planning assumption is superseded by the later 2026-11-28 no-budget decision below (no USD 99/year Apple Developer Program).
**By:** Frank
**What:** ADR 0002 (#280) defaults accepted; assume a friend will try the iOS app, shared as an installable package without a public App Store release.
**References:** #280, #284, #286, docs/adr/0002-shared-ui-library.md
**Why:** Frank, 2026-11-28: "For 280 yes default are accepted, and let's assumed I will found a friend willng to try the app (assuming I can share a installeble package with them without going to the apple store)." Accepted: web layout and router become interactive; CombatTurnConsole.razor and placeholder text move as they are; minimum iOS 16.4; up-to-date Android System WebView required. Planning assumption, not confirmed: a friend with an Apple device will test iOS. The friend is not yet found; the condition is that a package can be shared without the public App Store. Feasibility and cost of that route must be confirmed with Frank (#284, #286).

### 2026-11-28: Test hardware: Frank's Android device runs Android 12; Visual Studio and emulators on his PC can be used. Expected play orientation is landscape on a tablet.
**Status:** The statements that "landscape first, portrait usable" is unchanged and that the device type was not stated are superseded by the later 2026-11-28 portrait drop below (tablet app is landscape only; the Android 12 device is a tablet).
**By:** Frank
**What:** Test hardware: Frank's Android device runs Android 12; Visual Studio and emulators on his PC can be used. Expected play orientation is landscape on a tablet.
**References:** #284, #285
**Why:** Frank, 2026-11-28: "I assume people will play horizontaly on a tablet. Mine is running Android 12. I also have Visual Studio install on this computer and could run some stuff in emulator." The existing decision "landscape first, portrait usable" is unchanged unless Frank says portrait can be dropped. Whether Frank's device is a tablet or phone was not stated explicitly.

### 2026-11-28: Content rows are append-only (ADR 0001 Q3 accepted); all ADR 0001 open questions are now answered.
**By:** Frank
**What:** Content rows are append-only (ADR 0001 Q3 accepted); all ADR 0001 open questions are now answered.
**References:** #279, docs/adr/0001-offline-data-storage.md
**Why:** Frank, 2026-11-28, answering "Do you accept this rule?": "sure, work with me" (read by the coordinator as "works for me", and reported to Frank). New game content is appended at the end of each table; rows are never inserted in the middle, reordered or deleted; text may be corrected in place. With the earlier accepted defaults, ADR 0001 can be marked Accepted.

### 2026-11-28: Create a GitHub issue for the MySQL content refresh.
**By:** Frank
**What:** Create a GitHub issue for the MySQL content refresh.
**References:** #279, #278
**Why:** Frank, 2026-11-28: "yes", to creating the issue for the manual MySQL content refresh script and instructions (ADR 0001).

### 2026-11-28: No budget for the USD 99/year Apple Developer Program: Android comes first, iPad distribution waits for budget or a sponsor.
**Status:** Supersedes the friend-tester planning assumption. "Android comes first" and the iOS deferral are the coordinator's reading (see Why), not Frank's wording.
**By:** Frank
**What:** No budget for the USD 99/year Apple Developer Program: Android comes first, iPad distribution waits for budget or a sponsor.
**References:** #278, #284, #286
**Why:** Frank, 2026-11-28: "no. Today I don't have the budget or sponsor to afford 99/year. Maybe with a sponsor we could consider it." Consequence (coordinator's reading of the suggestion put to Frank, "If not, I suggest finishing Android first"): deliver Android first; iOS distribution and the iOS verification on #284 are deferred and unverified, not dropped. Supersedes the planning assumption that a friend would try the iOS app, since its condition (sharing a package) needs the paid program. Revisit if a sponsor appears.

### 2026-11-28: Tablet app is landscape only: portrait support is dropped. Frank's Android 12 test device is a tablet.
**Status:** Supersedes "landscape first, portrait usable" for the tablet app.
**By:** Frank
**What:** Tablet app is landscape only: portrait support is dropped. Frank's Android 12 test device is a tablet.
**References:** #284, #285, docs/adr/0002-shared-ui-library.md
**Why:** Frank, 2026-11-28: his Android device is a "tablet"; on keeping "portrait usable": "drop it." Supersedes the 2026-11-26 decision "landscape first, portrait usable". The 768x1024 portrait acceptance addition for #285 is withdrawn. This concerns the tablet app; it is not a decision to change the web app's behaviour.

### 2026-11-28: Review of Mobile's 2026-11-28 edits to ADR 0001, ADR 0002 and the iOS setup guide: REJECT (two fixes in docs/ios-setup-guide.md)
**Status:** Superseded by the later Lead re-review of Tester's revision (APPROVE, 2026-11-28 13:38:03) below.
**By:** lead
**What:** Review of Mobile's 2026-11-28 edits to ADR 0001, ADR 0002 and the iOS setup guide: REJECT (two fixes in docs/ios-setup-guide.md)
**References:** #279, #280, #278, #284, #285, #298, docs/adr/0001-offline-data-storage.md, docs/adr/0002-shared-ui-library.md, docs/ios-setup-guide.md, mobile
**Why:** Verdict: REJECT the uncommitted change set by Mobile (docs/adr/0001-offline-data-storage.md, docs/adr/0002-shared-ui-library.md, docs/ios-setup-guide.md; reviewer Lead, 2026-11-28). Both required changes are in docs/ios-setup-guide.md.

Required changes:
1. Android-first is stated as settled fact with no attribution. Section 1 (second bullet, line 12) and the section 2 table (row 6, line 62) say "Android comes first" / "Android first", and nowhere does the guide say this is the coordinator's reading. Label it at line 12 as the coordinator's reading of the suggestion put to Frank (finish Android first), keeping Frank's budget statement separate (or quote it and link ADR 0002 section 5). Keep "deferred and unverified, not dropped".
2. Section 6 step 1 (line 206) still says "Now, only if you can borrow an iPad (you own none): try touch behaviour for #285 by opening the web app in iPad Safari". This contradicts the deferral (line 12: use the iOS steps when that work resumes; line 22: finding out whether an iPad can be borrowed is deferred). Mark it deferred with iOS and remove "Now".

Accepted, not disputed:
- Verbatim quotes in both ADRs match the recorded decisions.
- Marking ADR 0001 and ADR 0002 Accepted (2026-11-28) is justified. ADR 0001: all five questions answered, including append-only rows, which was the earlier condition. ADR 0002: Lead had approved it, Frank accepted the defaults, and the one open question (4, Mac or iOS device) is disclosed as open and deferred.
- iOS is kept deferred, unverified, not dropped. Portrait drop is applied to the tablet app only, with an explicit note that it is not a web behaviour change. #285 viewports 1024x768 and 1280x800 match the issue. #298 exists, is open and matches the ADR 0001 follow-up. Nothing weakens the requirement that the web app keeps working.

Advisories (optional, fix in the same pass): ADR 0002 #284 bullet "Resolve every [unverified] item in section 5 on Android and iOS" could say iOS is deferred; the ADR 0002 Shell paragraph states the Play map horizontal scroll twice; the guide heading "Before closing #284" holds deferred Mac items while line 49 offers moving them to a follow-up, a choice Frank has not made.

Outside this change set (GitHub, for the coordinator): comments on #284 and #285 still carry portrait ("landscape and portrait", add portrait to #285 acceptance) and the friend-tester assumption; per Frank's rule, add comments recording that portrait is dropped and that iOS is deferred for lack of budget.

Lockout: Mobile authored the rejected revision; another agent should make the fixes (reviewer protocol), unless Frank overrides.

### 2026-11-28: Re-review of Tester's revision (iOS setup guide, ADR 0002 optional edits, ADR 0001 unchanged): APPROVE
**Status:** Current verdict for this change set; supersedes the 13:36 REJECT.
**By:** lead
**What:** Re-review of Tester's revision (iOS setup guide, ADR 0002 optional edits, ADR 0001 unchanged): APPROVE
**References:** #279, #280, #278, #284, #285, docs/ios-setup-guide.md, docs/adr/0002-shared-ui-library.md, docs/adr/0001-offline-data-storage.md, tester
**Why:** Verdict: APPROVE the uncommitted change set as revised by Tester (docs/ios-setup-guide.md, docs/adr/0002-shared-ui-library.md, docs/adr/0001-offline-data-storage.md; reviewer Lead, 2026-11-28). Supersedes the 13:36 REJECT. No required changes. The ios-setup-guide lockout can clear.

1. Android-first attribution: met. Guide section 1 keeps Frank's budget statement as a verbatim quote and labels "Android comes first / deferred" as the coordinator's reading of the suggestion put to Frank, "not Frank's wording", keeping "deferred and unverified, not dropped" and the sponsor revisit. Section 2 row 6 carries the same label and links section 1.
2. Section 6 step 1: met. Marked "(Deferred with iOS)", "Now" removed; the conditional and the untested caveats remain.

Optional edits accepted: ADR 0002 #284 bullet says iOS is deferred; the Play map horizontal scroll is stated once in the Shell paragraph with the Game Journal evidence labels unchanged; the guide says closing #284 without the Mac items is undecided and Frank's choice, and moves the WKWebView check together with the Simulator criterion if a follow-up is chosen; "your iPad" heading is now "an iPad" (no in-repo links to the old anchor).

ADR 0001: as last reviewed. File modification time (08:34:57 local) precedes the previous Lead verdict (08:36:28), and the diff holds the accepted content (Accepted status, answered questions, #298, deferred iPad check).

The web-must-keep-working requirement is not weakened.

Still outside this change set (advisory from the previous review, not checked in this one): GitHub comments on #284 and #285 should record that portrait is dropped and iOS is deferred for lack of budget.

## Governance

- All meaningful changes require team consensus
- Document architectural decisions here
- Keep history focused on work, decisions focused on direction

## Active Decisions (continued)

### 2026-11-28: Flag #279 and #280 as blocked (not closed) while seeking sponsorship; start #281; GitHub is the only source of truth.
**By:** Frank
**What:** Flag #279 and #280 as blocked (not closed) while seeking sponsorship; start #281; GitHub is the only source of truth.
**References:** #279, #280, #281, #278
**Why:** Frank, 2026-11-28, answering "Close the two research issues?" and "Start building #281?": "1. flag them as blocked. Let's try to get sponsorship ;) 2. yes, don't forget to keep github updated as it is the only source of truth". Coordinator's reading, reported to Frank: #279 and #280 stay open and are flagged blocked, pending sponsorship for the outstanding iOS verification; their accepted ADRs still stand, so they do not hold up #281, #282 or #283. Work on #281 starts. Standing rule: keep GitHub up to date with status and decisions; it is the only source of truth.

### 2026-11-28: #281: keep Bogus in Core for now; load rules via Adventurer.FromDto; #297 ID rules left untouched.
**Status:** Recorded as pending independent review; the branch holding these commits was later approved at 7617e87 (see the "#281 re-review of 7617e87: APPROVE" entry below).
**By:** core
**What:** #281: keep Bogus in Core for now; load rules via Adventurer.FromDto; #297 ID rules left untouched.
**References:** #281, #297, #282, #284, docs/adr/0001-offline-data-storage.md
**Why:** Implementation choices made on feature/281-core-package (commits 05cf0ab, 769ac2a); pending independent review.

1. Bogus (ADR 0001 follow-up): assessed, kept in Core. One use: Adventure() calls CreationTools.GetAdventurerName(). The name is overwritten when a saved adventure is loaded and in AdventureInit. Bogus.dll is 2.3 MB and produces IL2104 under TrimMode=full (not the supported configuration, which is partial). Removing it changes the default name of new Adventure() objects and is not needed for #281. Suggested follow-up before or during #284 size work: drop the call from the constructor or replace Bogus with a small name list.
2. The public Adventurer(AdventurerDTO) constructor is replaced by the factory Adventurer.FromDto, so members cannot be dropped by a hand-written copy.
3. Save codec, version check, load rules, lost-member repair and date format live in Core (SaveCodec, UnsupportedSaveVersionException, AdventurerLoadRules, SaveTimestamp) for Storage.Sql to reuse.
4. Storage.Http repair: reads the linked adventurer row only when Weapon is null or AppliedRunes is 0; a missing or unreadable row means no repair; a transport failure fails the load.
5. Not changed, belongs to #297: row ID authoritative on load, setting Adventurer.Id from adventurer_id, never writing blobs with Id 0, re-linking existing data. Until #297, web-created adventures keep adventurer_id 0, so the repair does not reach them.
6. Test project keeps its name, 2d6-dungeon-service.Tests.

### 2026-11-28: #281 review of 05cf0ab and 769ac2a: REJECT (one required change: the web app shows no message when it rejects a newer-version save)
**Status:** Superseded by the later Lead re-review of 7617e87 (APPROVE, 2026-11-28 14:37:56) below.
**By:** lead
**What:** #281 review of 05cf0ab and 769ac2a: REJECT (one required change: the web app shows no message when it rejects a newer-version save)
**References:** #281, #278, #297, docs/adr/0001-offline-data-storage.md, core, ui
**Why:** Verdict: REJECT feature/281-core-package at 769ac2a (author Core, reviewer Lead, 2026-11-28).

Required change (ADR 0001, "Versioning and upgrades": readers "reject a higher version with a clear message, leaving the data untouched"):
1. The web app rejects a SchemaVersion 2 save and leaves it untouched, but the user never sees the message; it only reaches the server console/log. Show UnsupportedSaveVersionException's message to the user, with no unhandled circuit exception, in:
   - Components/Pages/Play.razor (load, catch at about line 386): stays on "Loading adventure..." (reproduced in a browser);
   - Components/Shared/AdventurePicker.razor AdventureEdit (rename, line 119): unhandled exception, circuit dies with "An unhandled error has occurred" (reproduced);
   - Components/Shared/AdventurerPicker.razor SelectPlayer (line 76): console only (code reading).
   Verify in a browser.

Advisories (not required by #281, the ADRs or decisions):
- Play.razor Save button with no loaded adventure throws NullReferenceException in AdventureSave and kills the circuit (pre-existing; data untouched; reproduced). Worth fixing in the same pass.
- AdventurePicker does not refresh when AdventureDelete returns false; the stale row stays (before: circuit error).
- Pre-existing test flake: DiceResultTests and GameTurnTests mutate the static DiceResult.RollDie in parallel. Linux: 3 of 40 runs failed on 769ac2a, 1 of 40 on the base branch. Unchanged test files; can turn CI red. Needs its own issue.
- The second adventurer request in GetAdventure matches the ADR repair rule; no change asked.

Checked and met: everything else in #281's acceptance criteria and statements and in the ADR 0001/0002 #281 follow-ups; #297 is not made worse.

Verified: build 0 errors; 251/251 tests on Windows; web image built; compose stack (project lead281review, removed afterwards) with MySQL 8.0 and DAB latest: unknown-ID 404/empty-list behaviour, paging past 100 rows, provider operations through the built Storage.Http, headless Edge pass (home, play, adventurer and tables tabs, repair, list, rename, delete, new adventure page); 52 tables embedded in the published Core DLL.
Not verified: Aspire AppHost run, Azure, arm64, GitHub Actions, combat and locked-door dialog, adventurer creation through the UI, upgrade of a real MySQL volume.

Revision: reviewer protocol locks Core out of the next revision; Lead suggests UI (the fix is in Razor components) unless Frank overrides. A GitHub comment on #281 with this verdict is still to be posted (coordinator).

### 2026-11-28: #281 re-review of 7617e87: APPROVE (newer-save message now shown; Save button crash on the rejected Play page stays a non-blocking follow-up)
**Status:** Current verdict for #281; supersedes the earlier REJECT of 05cf0ab and 769ac2a.
**By:** lead
**What:** #281 re-review of 7617e87: APPROVE (newer-save message now shown; Save button crash on the rejected Play page stays a non-blocking follow-up)
**References:** #281, #278, docs/adr/0001-offline-data-storage.md, ui, core
**Why:** Verdict: APPROVE feature/281-core-package at 7617e87 (revision author UI, reviewer Lead, 2026-11-28). Supersedes the REJECT of 05cf0ab/769ac2a. The issue-281 lockout can clear. No required changes.

Scope: 769ac2a..7617e87 changes only Play.razor, Shared/AdventurePicker.razor and Shared/AdventurerPicker.razor (25 insertions, 2 deletions). Uncommitted changes in the working tree are .squad files only.

Required change, verified in headless Edge: the UnsupportedSaveVersionException message is shown, with no unhandled circuit exception, on Play (direct load and list row click; in-app navigation still works), on rename (error dialog; closes; a later rename on the same page works) and on adventurer selection (click and auto-select; a later valid selection clears it). The version 2 rows were byte-identical (MD5) afterwards.

Save button on the rejected Play page: ACCEPTABLE for #281, follow-up needed. Clicking it throws NullReferenceException at D6Service.AdventureSave line 73 and terminates that circuit (error bar with Reload; reproduced).
- ADR 0001 (reject a higher version with a clear message, data untouched): met. The exception happens before any HTTP request; no PUT or POST for the rejected save; database unchanged.
- Web keeps working: not a regression. On main the button is also rendered with no adventure loaded and AdventureSave dereferences the null argument the same way (code reading); on this branch an unknown adventure ID does the same on a permanent loading screen (reproduced). The failure is limited to one circuit, a reload recovers, and the app keeps serving.
- Same standard: the first review listed this as a non-required advisory. The required change covered the rejection paths, which no longer end the circuit.
Follow-up (not done on GitHub): hide or disable Save in Play.razor while currentAdventure is null; file an issue or fix before or after merge.

Other advisories still open: AdventurePicker does not refresh when AdventureDelete returns false; DiceResultTests/GameTurnTests static RollDie flake (needs its own issue).

Checks: solution build 0 errors; 251/251 tests on Windows; web image built from the branch; compose project lead281rereview (MySQL 8.0, DAB latest), removed with its volume, network and image. Also passed: open and save a current adventure, rename it, create a new adventure end to end.
Not verified: Aspire AppHost, Azure, arm64, GitHub Actions, combat and locked-door dialog, adventurer creation through the UI.

### 2026-11-28: Open the #281 pull request into the epic branch (Frank merges), fix #297 next, and file the five follow-up issues.
**By:** Frank
**What:** Open the #281 pull request into the epic branch (Frank merges), fix #297 next, and file the five follow-up issues.
**References:** #281, #297, #278
**Why:** Frank, 2026-11-28: "yes do all 3.", answering: open a pull request from feature/281-core-package into the epic branch (Frank merges, then #281 closes); fix #297 next; create issues for the five follow-ups. The same message asked whether this #297 legacy rule is acceptable: do not match by name, leave adventures with a lost adventurer link unlinked, and let them keep working as they do now (so they do not block deleting an adventurer). Frank did not address the rule separately; the coordinator reads the "yes" as covering it, and told Frank so.

### 2026-11-28: #297: row ID is authoritative on load; unlinked web adventures (adventurer_id 0) are never matched and do not block deletion. Pending independent review.
**Status:** Recorded as pending independent review; the branch holding this work was later approved at 8d97782 (see the "#297 review of 415935c and 8d97782: APPROVE" entry below).
**By:** core
**What:** #297: row ID is authoritative on load; unlinked web adventures (adventurer_id 0) are never matched and do not block deletion. Pending independent review.
**References:** #297, #282, #278, docs/adr/0001-offline-data-storage.md
**Why:** Status: implemented on feature/297-adventurer-id, pending independent review.

1. Adventurer.FromDto and Adventure(AdventureDTO) take Id from the row, whatever the blob says; a column adventurer_id > 0 sets the embedded Adventurer.Id. Both live in Core, so Storage.Sql (#282) gets them by using these load paths.
2. Storage.Http AdventurerCreate: POST columns with an empty blob, then PUT the blob holding the new ID. If the PUT fails, delete the row, restore player.Id and throw. Not atomic (DAB has no transaction): a crash or failed delete can leave a row without a blob.
3. Legacy rule (coordinator proposal, read by the coordinator as accepted by Frank's "yes do all 3"): adventures with adventurer_id 0 are not re-linked by name or content, keep working, and do not block adventurer deletion. No deterministic link exists in the data: the column was always written from the embedded Adventurer.Id. Documented in ADR 0001 "Embedded IDs".
4. #282 must still do its own create transaction and delete check.

### 2026-11-28: #297 review of 415935c and 8d97782: APPROVE (all acceptance criteria met; non-atomic web adventurer create accepted; advisories only)
**Status:** Current verdict for #297.
**By:** lead
**What:** #297 review of 415935c and 8d97782: APPROVE (all acceptance criteria met; non-atomic web adventurer create accepted; advisories only)
**References:** #297, #282, #281, #278, docs/adr/0001-offline-data-storage.md, core
**Why:** Verdict: APPROVE feature/297-adventurer-id at 8d97782 (diff against feature/281-core-package; author Core, reviewer Lead, 2026-11-28). No required changes.

Met: every acceptance criterion of #297 and its comments; ADR 0001 "Embedded IDs" rules 1-4 (rule 3 within what Data API Builder allows), the Id rows of "Loading rules", AdventurerDelete in "Provider behaviour"; legacy rule (no matching; unlinked adventures keep working and do not block deletion); web app keeps working. The ADR amendment is faithful to the code and the recorded rule.

Non-atomic web create (POST empty blob, PUT blob, delete on failure): ACCEPTED. DAB has no transaction across requests; the order never writes a blob with Id 0; it matches the pattern ADR 0001 gives for Storage.Http import. Checked on real DAB with MySQL triggers: PUT failure removes the row; PUT and DELETE failure leaves a columns-only row that can be picked, played and is protected from deletion once used.

Advisories (nothing in #297, ADR 0001 or decisions asks for them):
1. AdventurerCreate.razor catches only ArgumentException: a failed write ends the circuit with the generic Blazor error banner after the HTTP retries (a failed POST did the same before; there is now a second request that can fail).
2. AdventureCreate (unchanged) is also POST then PUT, with no clean-up: a leftover row has an empty blob and, now, a real adventurer_id, so it blocks that adventurer's delete until the adventure is deleted. The ADR note mentions only AdventurerCreate (code reading).
3. The standard resilience handler also retries POST, so a lost response could create a second row (pre-existing, code reading).
4. Start on the new-adventure page can throw if no adventurer is selected after a failed selection (AdventureInit.razor, unchanged; seen with a stale picker row).
5. GameTurnTests static dice flake appeared once in a mutation run (pre-existing).

#282 must implement its own create transaction and delete check.

Verified: solution build 0 errors; 267/267 tests on Windows; five mutations of the fix each fail tests; compose project lead297review (MySQL 8.0, DAB latest, web images from base and head), headless Edge: legacy data written by the base web app (bug reproduced), then on head: legacy and new adventurers store correct IDs and cannot be deleted once used; unlinked adventures open, save, stay 0 and do not block deletion; a hand-set link survives saves and rename; unused adventurer deletes; failure paths above. Containers, volume, network and both built images removed.
Not verified: Aspire AppHost, Azure, arm64, GitHub Actions, combat and locked-door dialog, a real user database, Linux test run.
GitHub: a #297 comment with this verdict is still to be posted (coordinator).

### 2026-11-28: Proceed through Epic #278 autonomously, one issue at a time, keeping progress in GitHub.
**By:** Frank
**What:** Proceed through Epic #278 autonomously, one issue at a time, keeping progress in GitHub.
**References:** #278
**Why:** Frank, 2026-11-28: "I merged the PR." and "I want to to proceed the full epic slowly on your own. I will be away from the keyboard. MOve forward an issue at the time. Keep mark of progress, updates, in Github." Also asked whether he needs to start an Android emulator or whether the team will use what it needs on this computer.
Working rules the coordinator applies (from earlier decisions, reported to Frank): one issue at a time on feature branches with independent review and a pull request per issue; the coordinator does not merge pull requests (Frank merges), so later branches are stacked on earlier ones; decisions that are Frank's (cost, distribution, signing, DR Games permission, releases) are not taken on his behalf and are recorded on GitHub as waiting; iOS stays deferred.

### 2026-11-28: #282: GetRoom dropped from the offline provider; parity test runs in its own workflow outside the solution; further Storage.Sql choices. Pending independent review.
**Status:** Recorded as pending independent review; the work was later approved at 915604b (see the "Review of #282 (PR #306, 915604b, author Core): APPROVE" entry below).
**By:** core
**What:** #282: GetRoom dropped from the offline provider; parity test runs in its own workflow outside the solution; further Storage.Sql choices. Pending independent review.
**References:** #282, #278, #284, #286, docs/adr/0001-offline-data-storage.md
**Why:** Status: implemented on feature/282-sqlite-provider (commits d4529e7, 309e454, db9eba2), pending independent review. Not pushed.

1. GetRoom(int) is dropped from #282: not on ID6Service and no code calls it. The extra public method on Storage.Http is unchanged. The ADR "Provider behaviour" row still names it.
2. MySQL parity test is its own project (src/2d6-dungeon.Storage.Sql.ParityTests), not in the solution, because it needs a server; it fails (never skips) without D6_PARITY_MYSQL.
3. New workflow .github/workflows/content-parity.yml: every pull request (any base), pushes to main and epic/**, manual dispatch. build-dotnet.yml is unchanged and still runs for main only, so unit tests do not run in CI on epic or stacked PRs.
4. A database with tables but user_version 0 is backed up, then version 1 is applied. Backups are {path}.v{old}.bak, one per old version, overwritten on a retry.
5. A newer database throws UnsupportedSaveDatabaseVersionException, derived from Core's UnsupportedSaveVersionException (Core gained a protected constructor).
6. Save connections use Pooling=False and the default rollback journal.

Open for Frank/Lead: make the parity job a required check; whether build-dotnet.yml should also run for epic PRs.

### 2026-11-28: Review of #282 (PR #306, 915604b, author Core): APPROVE. No required changes.
**Status:** Current verdict for #282.
**By:** lead
**What:** Review of #282 (PR #306, 915604b, author Core): APPROVE. No required changes.
**References:** #282, #306, #278, #297, docs/adr/0001-offline-data-storage.md, core
**Why:** Verdict: APPROVE. Lead review of Core's d4529e7..915604b (diff e6b01d0...HEAD), 2026-11-28, against issue #282 with its comments, ADR 0001 (Accepted, overrides the issue) and recorded decisions. No required changes.

ADR definition of done: the Content parity job passed on GitHub for head 915604b (run 46166129802, 18/18, 51 s). This was the outstanding item; the #282 status comment saying it is still needed predates the result.

Deviations accepted:
1. GetRoom not added to ID6Service: the ADR #282 follow-up and the scope comment allow dropping it; the behaviour table applies to ID6Service implementations; no web code calls it. The ADR table still names GetRoom (editorial).
2. user_version 0 with tables is backed up then upgraded: this is the "lower than the app's version" rule.
3. Backup {path}.v{old}.bak overwritten on retry: a failed upgrade leaves the database unchanged; the ADR sets no retention rule.
4. Plain :memory: rejected: each operation opens its own connection; the ADR asks for in-memory databases with a connection held for the test, met with shared named in-memory databases.
5. Parity project outside the solution with its own workflow: it runs in CI on every pull request and fails, not skips, without a server.

Reading recorded: ADR "Embedded IDs" rule 5 (offline data never has adventurer_id 0) holds by construction (AdventurerCreate and GetAdventurer assign row IDs; the UI starts adventures from a picked adventurer). The provider does not refuse an adventure whose adventurer has Id 0 (it stores 0); the ADR defines no such refusal.

Verified: solution build 0 errors; 422/422 tests on Windows and in a Linux SDK container; parity 18/18 on local mysql:8.0, fails on two altered values and fails without the server variable; web Docker image builds, serves / with 200 and holds no Storage.Sql assembly; embedded SQL equals database/scripts/2-data.sql byte for byte; SQLitePCLRaw 2.1.13, no vulnerable packages reported; probes for odd paths, newer WAL database, concurrent first use, delete/save concurrency.

Advisories (nothing asks for them):
A. SaveDatabase accepts "Data Source=:memory:;Cache=Shared" and "Data Source=file::memory:", which are private per connection and fail with "no such table"; the guard should reject them.
B. Two SaveDatabase instances on one file could race on backup (shared .tmp name; a late backup could copy the upgraded file over the older version backup). Register one instance per app (#284), or check the version under a lock before backing up. Only matters once a version 2 exists (code reading, not reproduced).
C. The build-dotnet workflow does not run unit tests for epic pull requests; parity is not a required check. Both are Frank's choices.
D. The #282 body is unedited (still asks for seeding and lists GetRoom); the scope comment covers it.

Not verified: Aspire, Azure, arm64, full web stack run, iOS, Android, trimmed or AOT builds.

### 2026-11-28: #283: implementation choices for 2d6-dungeon.UI (solution filter, UI tests, DocumentationContent).
**Status:** Final state of #283 is APPROVED at f4f66e3 (see the "#283 fourth review of f4f66e3: APPROVE" entry below). "Pending independent review" is superseded. In item 5, leaving the Dungeon body class applied after in-app navigation is superseded: the third review required base behaviour, and the fix was approved at f4f66e3.
**By:** ui
**What:** #283: implementation choices for 2d6-dungeon.UI (solution filter, UI tests, DocumentationContent). Pending independent review.
**References:** #283, #278, #284, #286, #302, docs/adr/0002-shared-ui-library.md, core, lead
**Why:** Status: implemented on feature/283-ui-library (commits fb30676, 5bc9ace, 07223d7), pending independent review. Not pushed.

1. ADR 0002 sections 1-4 and 6 applied. Documentation loading moved from the page into UI Domain/DocumentationContent (same code path for every host, no interface) so it can be tested.
2. New test project src/2d6-dungeon.UI.Tests enforces what ADR 0002 says nothing enforced: no render mode or ExcludeFromInteractiveRouting in the library, no server/storage references, asset references exist, embedded documentation, AppVersion.From.
3. build-dotnet.yml now restores, builds and tests src/2d6-dungeon-web.slnf (every current project). New web-side projects must be added to both the .sln and the .slnf.
4. Deferred: .dockerignore exclusion of 2d6-dungeon.Mobile (#284); a macOS/Windows job for Mobile (#286). CI triggers unchanged (main only).
5. Web differences observed after the render mode change, left as they are: the "Dungeon" body class now stays after in-app navigation until Settings is reopened or the page is reloaded (before, the first navigation dropped it); FocusOnNavigate now focuses the article h1 on in-app navigation to Documentation (no visible outline in headless Edge); /about is a full page load; the /Error page is fully static.

### 2026-11-28: #283 review of 2c872ae..97040d2: REJECT (one required change: documentation articles no longer open at the top after in-app navigation)
**Status:** Superseded. Final state of #283 is APPROVED at f4f66e3 (see the "#283 fourth review of f4f66e3: APPROVE" entry below).
**By:** lead
**What:** #283 review of 2c872ae..97040d2: REJECT (one required change: documentation articles no longer open at the top after in-app navigation)
**References:** #283, #307, #278, #284, #302, docs/adr/0002-shared-ui-library.md, ui
**Why:** Verdict: REJECT feature/283-ui-library at 97040d2 (draft PR #307; author UI, reviewer Lead, 2026-11-28).

Required change (web must remain functional and working; #283 "continues to work identically"; ADR 0002 #283 check of in-app navigation to /documentation/{page}):
1. In-app navigation between documentation articles keeps the old scroll position. The scroll container is .body-content, which the now interactive router does not reset. Reproduced on the Production images, base against head, headless Edge: on /documentation/home scrolled to the bottom, the "Creating Your Adventurer" link in the Documentation Index opens the next article at scrollTop 1745 (1600x1000) / 1729 (1280x800) with its heading about 1600 px above the screen; the base opens it at 0. A tree item click at 1280x800 keeps scrollTop 187. Required: an article reached by link or tree item starts at the top, as on the base, without breaking the library's host-agnostic rules; verify in a browser at both sizes.

Advisories (not asked by #283 or a decision):
- /Error: the menu expander is inert only on a direct visit; on a real 500 the base error page was static too (identical). Links and the narrow-screen menu work.
- Dungeon theme now persists across in-app navigation until Settings is reopened or a reload (follows the accepted interactive layout). On Home it shows white menu buttons and a low-contrast logo; worth a follow-up.
- FocusOnNavigate now focuses the article h1, so Tab starts in the article, not the tree; no visible ring in the screenshot.
- Old root asset URLs return 404 (ADR "moved, not copied").
- app.css keeps a root-relative @import of Fluent reboot.css (unchanged, not a UI asset); #284 should check it.
- #302 flake fails Linux runs on base and head (about 7 percent of runs here); DiceResultTests.Roll2Dice_DoubleSix_ShouldClassifyCorrectly also failed once.

Linux test failure: pre-existing #302, not caused by this change. Failed runs: head git archive 2/30 and 3/15 (second path), Windows working-tree copy 1/30 and 1/15 (timestamps preserved), base 1/30 and 2/15. The two source copies differ in line endings only; the change touches no service test, Core or Storage file. The author's 2/2 against 6/6 split was not reproduced or explained.

Verified: solution build 0 errors; 440/440 on Windows; slnf restore/build/test 440/440 in a Linux SDK container, no skipped projects; slnf matches sln (9 projects); web image builds without "Skipping project"; UI tests fail on 5 deliberate violations; moved files identical or changed only as shown in the diff; 13 articles produce the same article HTML as the base; static assets 200 in the published image and a local Development run; /about opens no circuit; game flows, locked door, potion and error dialogs in headless Edge.
Not verified: Aspire AppHost run, Azure, arm64, GitHub Actions, other browsers, MAUI/Android/iOS, src/docker-compose.yml as written, combat turns, the remaining dialogs, the author's ObjectDisposedException note.

Revision: reviewer protocol locks UI out of the next revision; Lead suggests Mobile unless Frank overrides. A GitHub comment with this verdict is still to be posted (coordinator).

### 2026-11-28: #283 revision: the Documentation page resets the layout's scroll position through a collocated JS module.
**Status:** Revision for the first rejection; the later re-review accepted the scroll fix. Final state of #283 is APPROVED at f4f66e3. "Pending independent review" is superseded.
**By:** mobile
**What:** #283 revision: the Documentation page resets the layout's scroll position through a collocated JS module. Pending independent review.
**References:** #283, #307, #284, docs/adr/0002-shared-ui-library.md
**Why:** Status: committed locally on feature/283-ui-library, pending independent review. Not pushed.

The interactive router does not reset the .body-content scroll position. Documentation.razor imports ./_content/2d6-dungeon.UI/Components/Pages/Documentation.razor.js after a render that follows a URI change, and sets .body-content to the top; URLs with a fragment are left alone. No host file changes, no render mode or server dependency in the library, so the same code is expected to work in BlazorWebView (not tried; check on #284). Scope is the documentation page only.

### 2026-11-28: #283 re-review of 70c7696: REJECT (scroll fix accepted; documentation tree navigation adds duplicate history entries, so Back is broken)
**Status:** Superseded. Final state of #283 is APPROVED at f4f66e3 (see the "#283 fourth review of f4f66e3: APPROVE" entry below).
**By:** lead
**What:** #283 re-review of 70c7696: REJECT (scroll fix accepted; documentation tree navigation adds duplicate history entries, so Back is broken)
**References:** #283, #307, #278, docs/adr/0002-shared-ui-library.md, mobile, ui
**Why:** Verdict: REJECT feature/283-ui-library at 70c7696 (diff 97040d2..70c7696, revision author Mobile, reviewer Lead, 2026-11-28).

Earlier required change (articles open at the top after in-app navigation): MET at 1600x1000 and 1280x800. 072886a is accepted as it stands.

Required change:
1. Documentation tree navigation adds duplicate history entries, so the browser Back button is broken (regression against base 2c872ae; #283 "continues to work identically"; Frank's 2026-11-28 web-must-keep-working decision).
 Reproduce: open /documentation/home, click tree items Running Combat Turns (combat-turns), New Room Wizard (new-room-wizard), Picking a Door (picking-a-door), then press Back repeatedly.
 Base: one pushState per click; Back goes new-room-wizard, combat-turns, home.
 Head: from the second click on, history.pushState is called for the previous article and then the new one; Back goes new-room-wizard, new-room-wizard, combat-turns, combat-turns, and four presses do not reach home.
 Deterministic in headless Edge at both viewports, on local Production publishes and on Docker images with MySQL and DAB. Present at 97040d2 too: it comes from the original #283 work, not from Mobile's revision. Lead missed it in the first review.
 Likely cause (not proven by a fix): OnTreeItemSelected in src/2d6-dungeon.UI/Components/Pages/Documentation.razor navigates on every OnSelectedChange, including the one for the item losing selection, now that the component and tree persist across navigations. Suggested: act only on the item being selected. Needs a regression test and a browser check of Back and Forward.

Advisories (neither #283, ADR 0002 nor a decision asks):
A. If the Documentation.razor.js request fails, the uncaught JSException ends the circuit with the error banner (reproduced by blocking the request). Catching JSException would keep a scroll nicety from ending the session.
B. In-app navigation to a fragment URL on another article does not reach the anchor on head (scrollTop 391 of 3365 at 1600x1000; base 0). Only reachable with an injected link: the articles have no fragment links. Direct load of a fragment URL and same-article fragments match base.
C. DocumentationScrollTests.cs line 117 still emits BL0006.

Accepted: back/forward opens at the top on both base and head (Mobile's report confirmed); module import and disposal showed no new errors on circuit disconnect, quick navigation away, page close, delayed module load, or prerender; UI library stays host-agnostic; script is in published output and in the Docker image.

Verified: solution build 0 errors; 446/446 tests on Windows; Release publish of base, 97040d2 and head; Docker web images of base and head built and run with MySQL 8.0 and DAB latest, 23 navigation scenarios per viewport identical between base and head (history chains differ as above). Lead containers, volume, network, both built images and server processes removed.
Not verified: Aspire AppHost, MAUI/Android, Linux test run, GitHub Actions, Azure, arm64; scroll reset under high latency; disconnect and blocked-script probes at 1280x800 on head (run at 1600x1000); dialogs, dice and canvas (not touched by this diff).

Revision: Mobile and UI are both authors of rejected versions; another agent should revise (Lead suggests Tester or Core) unless Frank overrides. Coordinator: update the lockout and post the verdict on #283 / PR #307.

### 2026-11-28: #283 third review of 3d72345: REJECT (tree history fix accepted; stale page state on history jumps, and the Dungeon theme now stays applied outside Settings)
**Status:** Superseded. Final state of #283 is APPROVED at f4f66e3 (see the "#283 fourth review of f4f66e3: APPROVE" entry below).
**By:** lead
**What:** #283 third review of 3d72345: REJECT (tree history fix accepted; stale page state on history jumps, and the Dungeon theme now stays applied outside Settings)
**References:** #283, #307, #278, #284, docs/adr/0002-shared-ui-library.md, core, tester
**Why:** Verdict: REJECT feature/283-ui-library at 3d72345 (diff 70c7696..3d72345, revision author Core, reviewer Lead, 2026-11-28). Whole change 2c872ae..3d72345 swept for state, lifecycle, disposal, JS, history, focus, scroll, dialog and form regressions; base and head compared in headless Edge against Docker web images with MySQL 8.0 and DAB latest, at 1600x1000 and 1280x800.

Previous required change (one history entry per documentation tree click): MET. Core's deliberate differences accepted: no push for the shown article, highlight of the shown article, toggle-off on a second click; collapsed sections re-expand as on base; tree keyboard focus after Enter matches base.

Required changes:
1. Pages kept across navigations do not re-initialise when only route parameters change. Reproduced: open an adventure (/play/1), go Home, load another (/play/2), then jump back to the first entry (browser Back long-press list; history.go(-3)). URL is /play/1 but adventure 2 stays on screen (its notes and tab); base reloads adventure 1. Cause: Play.razor loads only in OnInitializedAsync. Same class in TheAdventure.razor / AdventureInit.razor: create an adventurer (/theadventure/new/{id}), history.go(-2) to /theadventure/new: head keeps the new adventurer selected, base shows a fresh picker; the reverse direction does not apply AutoSelectAdventurerId (reproduced with a programmatic navigation to /theadventure/new/1). Pages must show the state for the current URL, as on base, with regression tests and a browser check.
2. The Dungeon theme body class now stays after in-app navigation away from Settings. With Light mode plus Dungeon, base Home is light and readable; head Home, and other pages, are dark brown with a nearly unreadable logo and header title; opening Settings again resets the choice to None. Not "identical" web behaviour (#283, Frank's web-must-keep-working decision) and not an accepted ADR 0002 behaviour change. Restore base behaviour on leaving Settings (verify in a browser), unless Frank explicitly accepts the new behaviour. Lead wrongly listed this as an advisory in the first review.

Advisories (neither #283, ADR 0002 nor a decision asks): Documentation.razor.js load failure ends the circuit (previous review, not rerun); in-app cross-article #fragment navigation (previous review, injected links only); BL0006 warnings in DocumentationPage.cs; app.css keeps a root-relative @import of Fluent reboot.css (#284 to check); PR #307 text still says 18 UI tests (28 now).

Judged not gaps: FocusOnNavigate now focuses the article h1 on documentation load and menu navigation (declared in Routes on base; Shift+Tab reaches the tree); re-clicking Settings while on Settings keeps the theme class (base removes it while the dropdown still says Dungeon); /about full page load (ADR 0002).

Verified: build 0 errors; 450/450 tests on Windows; web images of base and head build; assets 200; all 13 articles load with no broken images; no server exceptions.
Not verified: Aspire AppHost, Azure, arm64, GitHub Actions, Linux tests, MAUI/Android/iOS, other browsers, touch, locked-door dialog, combat turns.

Revision: UI, Mobile and Core are authors of rejected versions; another agent should revise (Lead suggests Tester) unless Frank overrides. Coordinator: update the lockout and post the verdict on #283 / PR #307.

### 2026-11-28: #283 fourth review of f4f66e3: APPROVE (stale route-parameter state and persisting Dungeon theme both fixed; no regression found)
**Status:** APPROVED. Current and final verdict for #283; supersedes the three earlier REJECTs (97040d2, 70c7696, 3d72345).
**By:** lead
**What:** #283 fourth review of f4f66e3: APPROVE (stale route-parameter state and persisting Dungeon theme both fixed; no regression found)
**References:** #283, #307, #278, #284, docs/adr/0002-shared-ui-library.md, tester
**Why:** Verdict: APPROVE feature/283-ui-library at f4f66e3 (diff 3d72345..f4f66e3, revision author Tester, reviewer Lead, 2026-11-28). Supersedes the earlier #283 REJECTs. No required changes. The issue-283 lockout can clear. PR #307 stays draft until the coordinator and Frank act; nothing was pushed or posted by Lead.

Required change 1 (state of the current URL on Play, TheAdventure, AdventureInit): MET. PlayBoard.razor equals the old Play body apart from the intended changes (no @page, using for Combat, IDisposable, detachable scripts, disposed checks in PickADoor); TheAdventure keys its children. Base and head matched in browser history scenarios.
Required change 2 (Dungeon theme after leaving Settings): MET. Base and head match on leave, Back, Forward, reload and rapid switching.

Accepted: a replaced board saving its own adventure (Back with the locked door dialog open saves on base and head alike, same stored data). Map viewport offset persisting across navigations is the same on base.

Canvas hash difference seen by Tester: not a defect of the change. Repeating the scenario, differences were 1 to 2 pixels with channel delta 1, on base and head. One base run of 15 at 1600x1000 read back a blank white canvas; head had none in 45 runs.

ADR 0001 and test comment edits are file name updates only.

Advisories: none new. Earlier advisories stay as recorded.

Verified: build 0 errors; 465/465 tests on Windows; five mutations of the fix each fail UI tests; Docker web images of 2c872ae and f4f66e3 with MySQL 8.0 and DAB latest, headless Edge at 1600x1000 and 1280x800; no browser or server errors. Containers, volume, network and both built images removed.
Not verified: Aspire AppHost, Azure, arm64, build workflow on GitHub (only Content parity reports on the PR), Linux tests, MAUI/Android/iOS, other browsers, touch, combat turns and combat dialogs in a browser, documentation pages not rerun this round (unchanged code).

### 2026-11-29: #285: the browser owns map repainting; touch sizing is scoped to coarse pointers; Jint added as a test-only dependency
**Status:** Covered by the Tester REJECT of 7b8e12b (see the "#285 review of fc52533..7b8e12b: REJECT" entry below). Revision assigned to Mobile. "Pending independent review" is superseded.
**By:** UI
**What:** #285: the browser owns map repainting; touch sizing is scoped to coarse pointers; Jint added as a test-only dependency
**References:** #285, #284, docs/adr/0002-shared-ui-library.md
**Why:** On feature/285-tablet-layout (06d5dc6, 8b0b913), pending independent review.
1. canvasTools.js keeps the shapes drawn on a map canvas since the last onResize and repaints them after resize, tab show, pan or zoom. .NET viewport calls do not redraw. The canvas size comes from CSS only.
2. Pinch-to-zoom is included (cubeSize 15-60px, per canvas, reset by Reset or a new canvas). Finger or pen drags the map; a mouse does not.
3. 44px targets and touch-action manipulation apply only under (pointer: coarse), to the play screen and dialogs.
4. Jint 4.18.1 is a new test-only package in 2d6-dungeon.UI.Tests, used to run canvasTools.js against a stand-in browser.
5. CSS using dvh needs a vh fallback first: a web view without dvh would otherwise let the canvas size itself from its own drawing buffer.

### 2026-11-29: #285 review of fc52533..7b8e12b: REJECT (four required changes: blank new-adventure preview, map collapses in narrow web windows, resize clips the current room, 28x12 dialog steppers)
**Status:** Current verdict for #285 at 7b8e12b. Revision assigned to Mobile; UI is locked out.
**By:** tester
**What:** #285 review of fc52533..7b8e12b: REJECT (four required changes: blank new-adventure preview, map collapses in narrow web windows, resize clips the current room, 28x12 dialog steppers)
**References:** #285, 7b8e12b, 06d5dc6, 8b0b913, feature/285-tablet-layout, ui
**Why:** Verdict: REJECT #285 at 7b8e12b (author UI, reviewer Tester, independent). Compared in headless Edge with base fc52533.

Required changes:
1. New-adventure preview is blank after the play screen. keepRoomInView moves the global viewport offsets with no user action and the 300px preview draws with them. Repro 1024x768 touch and 1366x768 desktop: open /play/1, navigate in-app to theadventure/new, pick an adventurer, roll: offsets [6,10] / [3,10], no room drawn; base shows it. Fails: the web app must remain functional. Clear: the whole entrance room shows in the preview after in-app navigation from a play screen at both sizes, also after pan, drag or zoom, with a regression test.
2. Map collapses in narrow web windows. Map width head vs base 800: 700px window 330, 500px 180, 390px 70 (desktop) and 20 (touch). Fails: the web app must remain functional and working. Clear: map keeps a usable width (at least about 320px) from 390 to 900 wide (menu wraps below or content scrolls), with no horizontal overflow at 1024x768 and 1280x800.
3. Resize clips the current room. /play/2 at 1280x800, Adventurer tab, resize to 1024x768, return: canvas 604x666, room plus doors ends at y=690, entrance door cut off (same 1920x1080 to 1366x768, tab visible). Fails: criterion 3, resize leaves the full map visible. Clear: after a shrink, tab visible or hidden, a current room fully visible before stays fully visible with its doors. Note: the brief's 'restore the full drawing' is met; this finding rests on the criterion wording.
4. Locked door dialog number steppers (Lock Modifier, Custom Kit Modifier) are 28x15 and 28x12, stacked, and work by touch (tap changed 0 to -1). Fails: criterion 4, dialog controls about 44x44. Clear: under pointer coarse no tappable stepper in the dialog is below about 44x44 (enlarge or hide), and negative values can still be entered.

Verified: web slnf tests UI 92/92 and service 422/422; three own mutations turned UI tests red; no horizontal overflow at 1024x768 and 1280x800; drag pans without page scroll; pinch 15-60; buttons and arrows redraw; hidden-tab resize repaints all shapes; listed buttons and measured dialog buttons at least 44px without overlap; Jint 4.18.1 (BSD-2-Clause, Acornima BSD-3-Clause, test project only) acceptable.

Reviewer lockout: the revision is by an agent other than UI.

### 2026-11-29: #285 retrospective: Mobile's revision must fix the four rejected behaviours at their shared causes and show base-versus-head browser evidence
**Status:** Guidance for Mobile's revision following the Tester REJECT of 7b8e12b. The team practice at the end is recorded as proposed.
**By:** lead
**What:** #285 retrospective: Mobile's revision must fix the four rejected behaviours at their shared causes and show base-versus-head browser evidence
**References:** #285, fc52533..7b8e12b, feature/285-tablet-layout, ui, tester, mobile
**Why:** Retrospective on Tester's REJECT of #285 (author UI, locked out; revision: Mobile; reviewer: Tester). Facilitator: Lead, from the team records and a read of the diff. Lead did not rerun the browser checks.

Facts: UI 92/92 and service 422/422 tests passed. Rejected for (1) blank new-adventure preview after play, (2) map collapse in narrow web windows (70px desktop and 20px touch at 390), (3) current room cut off after a shrink, (4) locked door dialog steppers 28x15 and 28x12 on touch.

Root causes:
1. keepRoomInView moves the page-global viewport offsets with no user action, and the preview shares #dotCanvas and those offsets. UI recorded that the offsets are global, but the preview was not checked after in-app navigation.
2. .map-view may shrink to 0 (min-width: 0) while the menu cannot shrink and the row does not wrap. Widths below the tablet targets were not compared with base.
3. showRequestedRoom is one-shot: the request is deleted on the first visible paint (even at full size) and is made only on the first drawing, so later shrinks are not checked.
4. Touch CSS sizes host elements; Fluent number field steppers are in shadow DOM. Not every dialog was measured, and the CSS test checks rules, not rendered size.
Common: verification followed the target viewports and the new behaviour, not the other consumers and sizes of changed shared code.

Changes for the revision:
- A canvas must not inherit another canvas's viewport: reset or hold viewport state per canvas. The preview shows the whole entrance room after play, also after pan, drag or zoom, with a regression test.
- Give the map a usable minimum width (about 320px) from 390 to 900 with the menu wrapping or content scrolling; no horizontal overflow at 1024x768 and 1280x800. If the menu wraps on touch, the page must remain scrollable although the map takes touches.
- After a shrink, tab visible or hidden, a current room fully visible before stays so with its doors. Follow the current room as it changes, ignore zero-size paints, and do not pull back a view the user panned away.
- Steppers on coarse pointers about 44x44 or hidden; negative values still enterable by touch.
- Verification: test each behaviour fix in MapScriptTests (fails on 7b8e12b); measure layout and control sizes in a real browser, shadow DOM included, at 390, 500, 700, 800, 900, 1024x768 and 1280x800 against base fc52533; state what was not verified.

Team practice (proposed): when changing a shared element, global script state or a fixed size, list its consumers and check each, including widths below the target, against base.

Item 3 stays required. Tester noted it rests on the wording "leaves the full map visible"; only Frank can narrow it.

### 2026-11-29: #285 revision: map viewport is per canvas; a shrink keeps a visible current room (moving, then zooming out); menu wraps below a 320px map; locked door steppers 44px on touch
**Status:** Covered by the Tester REJECT of ae93770 (see the "#285 re-review of 7b8e12b..ae93770: REJECT" entry below). Revision assigned to Core; Mobile is locked out. "Pending Tester review" is superseded. Item 2 (shrink keeps the current room) is out of scope per the Updated Agent Brief on #285; whether to keep it is awaiting Frank.
**By:** mobile
**What:** #285 revision: map viewport is per canvas; a shrink keeps a visible current room (moving, then zooming out); menu wraps below a 320px map; locked door steppers 44px on touch
**References:** #285, 063a043, 735704d, feature/285-tablet-layout, tester, lead
**Why:** Local commits on feature/285-tablet-layout, pending Tester review.
1. Offsets and zoom are state of the canvas. Behaviour change against base and 7b8e12b: a new play board starts at the origin (then brings the current room in view if the map is under 800px), instead of keeping the pan of the board before.
2. After a shrink, a current room that was entirely on the map with its doors stays so: minimal pan in whole squares, zooming out (not below 15px) if it no longer fits. A view moved off the room is left alone.
3. The menu wraps below the map when less than 320px would be left. Under 740px with any coarse pointer the map is 60dvh high so the page can still be scrolled.
4. Locked door dialog steppers are 44x44, side by side, minus first, on coarse pointers. The advisory card steppers were not changed.

### 2026-11-29: #285 re-review of 7b8e12b..ae93770: REJECT (one required change: the locked door dialog shows both scrollbars on desktop and target viewports); earlier conditions 1, 2 and 4 cleared, condition 3 dropped by the issue's Updated Agent Brief
**Status:** Current verdict for #285, at ae93770; supersedes the REJECT of 7b8e12b. UI and Mobile are locked out; revision assigned to Core. Whether to keep Mobile's out-of-scope shrink behaviour is awaiting Frank.
**By:** tester
**What:** #285 re-review of 7b8e12b..ae93770: REJECT (one required change: the locked door dialog shows both scrollbars on desktop and target viewports); earlier conditions 1, 2 and 4 cleared, condition 3 dropped by the issue's Updated Agent Brief
**References:** #285, ae93770, 063a043, 735704d, 7b8e12b, fc52533, feature/285-tablet-layout, mobile, ui, lead
**Why:** Verdict: REJECT #285 at ae93770 (revision by Mobile; reviewer Tester, independent). Whole change fc52533..ae93770 judged.

Required change (1):
1. Locked door dialog scrollbars. Requirement: dialogs fit the target landscape viewports and desktop web behaviour remains functional (Updated Agent Brief); web app must remain functional and working (Frank, 2026-11-28). Repro: headless Edge with classic scrollbars, /play/{id} with a locked door, Pick a Door, choose it, Open, at 1024x768, 1280x800, 1920x1080: .locked-door-dialog shows a vertical and a horizontal scrollbar (15px each) for 2px of overflow on each axis (754/752, 486/484) although the content fits; base fc52533 shows none. Cause: overflow-y:auto on .locked-door-dialog also makes x scroll, and the FluentGrid sticks out 2px. Introduced by UI in the first version; Tester missed it in the first review (headless hides scrollbars). Clearing: at those sizes with classic scrollbars, no scrollbar on either axis when the dialog is opened, no horizontal scrollbar in any phase; content taller than the max height still scrolls vertically with the footer reachable; touch steppers stay about 44x44.

Earlier conditions: (1) preview after play: cleared (1024x768 touch, 1366x768 desktop, 390x800; after pan, drag, zoom, Back; regression test fails when the viewport is shared). (2) width 390-900: cleared (315px at 390 desktop with classic scrollbars, judged usable; 320px or more elsewhere; no horizontal overflow 390-900, 1024x768, 1280x800; page still scrolls by touch). (3) shrink keeps the room: the Updated Agent Brief (owner account, 2026-11-29T14:44Z, 4 minutes after the REJECT) puts it out of scope and says redraw only, so it is not required; the retrospective's "item 3 stays required" did not take that comment into account. Mobile's implementation passed the browser cases tried, with one race: a resize between the .NET room call and door call leaves a door cut off (reproduced by direct script calls). Not required unless Frank reinstates item 3; then it is a required change. Frank/coordinator to say whether to keep this out-of-scope behaviour. (4) steppers 44x44 on coarse pointers, negatives by tap and typing: cleared.

Verified: web slnf UI 110/110, service 422/422; mutations (no shrink handling, shared viewport, old app.css) turn 7, 6 and 3 UI tests red; headless Edge, published base and head against throwaway MySQL and DAB.

Advisories (not required): play tabs are 40px high on touch; pan is no longer kept across navigation, so a full-size map reopens at the origin; the locked door dialog does not fit 390px wide (same as base).

Reviewer lockout: Mobile and UI are locked out of this artifact; the revision needs another agent (suggest Core, or a new UI specialist).

### 2026-11-29: #285 status note: the 7b8e12b REJECT and the retrospective are superseded on item 3 (keep the current room in frame after a shrink)
**Status:** Current. Applies to the entries "#285 review of fc52533..7b8e12b: REJECT" and "#285 retrospective" above, whose own Status lines predate this note.
**By:** scribe (recording the coordinator's instruction)
**What:** The 7b8e12b REJECT is superseded as the current verdict by the Tester REJECT of ae93770. Its item 3, and the retrospective's "Item 3 stays required" and related revision guidance, are superseded by the Updated Agent Brief on #285, which puts that behaviour out of scope. The brief (https://github.com/fboucher/2d6-dungeon-app/issues/285#issuecomment-7257535674) was posted from Frank's account and is marked AI-generated. Whether to keep Mobile's implementation of item 3 is awaiting Frank.
**References:** #285, 7b8e12b, ae93770

### 2026-11-29: #285 re-review of ae93770..164bc37: REJECT (dialog scrollbars cleared; the room-preserving shrink behaviour the latest Updated Agent Brief says to remove is still in the head, maintainer decision pending)
**Status:** Current verdict for #285, at 164bc37; supersedes the REJECT of ae93770 (including that entry's "Current verdict" Status line). Dialog scrollbars cleared. The shrink behaviour per the 16:02Z Updated Agent Brief is outstanding; awaiting Frank's decision. UI, Mobile and Core are locked out.
**By:** tester
**What:** #285 re-review of ae93770..164bc37: REJECT (dialog scrollbars cleared; the room-preserving shrink behaviour the latest Updated Agent Brief says to remove is still in the head, maintainer decision pending)
**References:** #285, 164bc37, ae93770, fc52533, feature/285-tablet-layout, core, mobile, ui
**Why:** Verdict: REJECT #285 at 164bc37 (revision by Core; reviewer Tester, independent). Whole change fc52533..164bc37 judged.

Cleared: the locked door dialog scrollbar item from ae93770. Headless Edge, classic 15px scrollbars: no scrollbar on either axis when opened at 1024x768, 1280x800, 1920x1080 (content 752x488, desktop and coarse pointer, also at 1.25/1.5 pixel ratio on the combinations tried); no horizontal overflow of the dialog content in any phase tried; tall content scrolls vertically, Close/Cancel stay reachable, final button works; steppers 44x44, negatives by tap. Forcing 10px padding brings the 2px/2px bars back. No regression from the padding at 390 to 2560 wide compared with 10px and base. UI 111/111, service 422/422; the new test fails with padding 10px or Spacing 4.

Required change (1): the shrink behaviour. The Updated Agent Brief of 2026-11-29T16:02:15Z (comment 7258565625, owner account, marked AI-generated, posted before 164bc37) says in Out of scope: "remove the room-preserving shrink behavior." canvasTools.js still has it (keepRoomThroughShrink, here/seen tracking) and tests assert it; browser: shrinking 1920x1080 to 800x500 moves the offsets from [0,0] to [5,10]. A later triage comment (7258727596, 16:14:21Z, same account, AI-generated, posted during this review) sets needs-triage and asks the maintainer: pan/zoom to keep the room, or redraw only; and if kept, fix the race. It is not an answer. Clearing: either remove the behaviour (resize and tab show repaint all shapes without changing offsets or zoom because of a shrink; showRequestedRoom, the first view of a new board under 800px, is not named by the brief), or Frank decides to keep it, in which case fix the resize-between-room-and-door race or Frank explicitly accepts it. If Frank explicitly accepts the behaviour as it stands, no code change is left from this review and the verdict can be revisited at 164bc37.

Working web app decision: no breakage seen from the shrink behaviour in the cases tried (the race was reproduced earlier only by direct script calls). The gap is against the latest brief, not against that decision.

Other acceptance criteria: met by earlier evidence; the code behind them is unchanged since ae93770 (164bc37 changes only the dialog padding, a comment, a test and Core history).

Lockout: UI, Mobile and now Core are locked out of this artifact under strict lockout; a further revision needs another agent or the maintainer's direction.

### 2026-11-29: #285 retrospective (rejections of ae93770 and 164bc37): re-read timestamped issue comments before assigning, committing, posting and judging; check dialogs with visible scrollbars
**Status:** Retrospective record. Action items and practices are proposed. The keep-or-remove decision on the shrink behaviour is awaiting Frank; code work is paused and UI, Mobile and Core are locked out. The current verdict is the Tester REJECT of 164bc37 (entry above).
**By:** lead
**What:** #285 retrospective (rejections of ae93770 and 164bc37): re-read timestamped issue comments before assigning, committing, posting and judging; check dialogs with visible scrollbars
**References:** #285, ae93770, 164bc37, 7b8e12b, tester, core, mobile, ui, lead
**Why:** Ceremony: Retrospective on Tester's second and third REJECT of #285. Facilitator: Lead, from decisions.md, the inbox, agent histories, lockouts.json, commit times and the issue comments. No participants were consulted live; no browser checks or tests were rerun. Times are UTC, 2026-11-29. The keep-or-remove decision on the shrink behaviour is Frank's and is pending; nothing here decides it. Action items and practices are proposed. No source, GitHub, commit or push changes.

#### Facts
- 14:40 first REJECT (7b8e12b) posted; item 3 required keeping the current room in frame after a shrink.
- 14:44 first Updated Agent Brief (comment 7257535674, Frank's account, marked AI-generated) put that behaviour out of scope.
- The coordinator sent Mobile to build it without re-reading the issue. Mobile committed at 15:23 (063a043, 735704d, ae93770). The Lead retrospective also said "Item 3 stays required" and did not take the brief into account. The 15:27 status comment listed the behaviour as pending review.
- 15:58 second REJECT (ae93770): locked door dialog shows both scrollbars (2px per axis). Tester found the 14:44 brief; the comment says the coordinator missed it, calls the item not a requirement and asks Frank keep or remove. Core assigned the scrollbars.
- 16:02 second Updated Agent Brief (7258565625): "remove the room-preserving shrink behavior". It also added a dialog overflow criterion.
- 16:09 Core committed 164bc37 (scrollbars only). 16:10 the coordinator's status comment called the question open; the coordinator had not read the 16:02 brief and the revision did not address it.
- 16:14 triage update from Frank's account (AI-generated) cites the "latest status" as saying the decision is open, and asks the maintainer: pan/zoom or redraw only, and if kept, fix the room/door race.
- 16:25 third REJECT (164bc37): scrollbars cleared (UI 111/111, service 422/422); the one required change is the shrink behaviour against the 16:02 brief. UI, Mobile and Core are locked out; code work is paused.
- Scrollbar defect: introduced by UI in the first version, missed in the first review because headless mode hid scrollbars; base shows none.
- Not established: when Mobile and Core were spawned relative to the 14:44 and 16:02 briefs.

#### Root causes
1. Issue scope was treated as fixed after it was read once. Assignment, retrospective and status comments worked from the verdict and earlier comments; no step required a fresh read at those points. This happened twice.
2. A verdict item that itself said it rested on an interpretation ("only Frank can narrow it") was assigned as required work without checking for an answer.
3. The 16:10 comment restated an earlier state. The 16:14 triage then cited it, so the record now holds a brief saying remove and a later question asking which. Whether the question supersedes the brief is for Frank.
4. Core was assigned only the scrollbars; the whole change was judged against the latest brief, so Core was locked out while its assigned fix passed. Three authors are now locked out.
5. Scrollbars: the browser check ran in a mode that cannot show the defect (headless hides scrollbars), so passing layout checks did not cover it.

#### What went well
- Tester's second review found the 14:44 brief and corrected the record; the third caught the 16:02 brief.
- The scrollbar fix was proven with a control run (old padding brings the bars back) and has a test.

#### Changes (proposed)
- Read all issue comments with timestamps (gh issue view 285 --json comments) at four points: before assigning work, before an author commits, before posting a status or verdict, and before a retrospective records guidance.
- Every assignment and status comment names the newest owner brief or triage comment it was checked against (URL and time). A newer one found mid-task is sent to the working agent, or the status says it is not yet addressed.
- Check each reviewer item against the newest brief before assigning it. Where they differ, or owner comments conflict, quote both, ask Frank and do not assign that item.
- Layout and dialog checks use visible classic scrollbars (ignoreDefaultArgs: ['--hide-scrollbars']), include shadow-root scroll containers and every dialog phase, and compare with base. Reports state the browser mode.

#### Action items
1. Frank (pending, blocks #285): keep or remove the shrink behaviour; if kept, fix the room/door race or accept it explicitly.
2. Frank/coordinator: if code must change, name who revises, since UI, Mobile and Core are locked out. If accepted as is, Tester can revisit the verdict at 164bc37.
3. Coordinator: apply the re-read, brief citation and conflict rules from now, starting with a fresh read before acting on Frank's answer.
4. Authors (next revision): re-read the issue before starting and before committing; report conflicts instead of building them.
5. Tester and authors: visible-scrollbar checks for all further layout or dialog work.

### 2026-11-29: #285: remove the room-preserving shrink behaviour; a resize only repaints the map.
**Status:** Current decision (Frank). Resolves the "awaiting Frank" and "pending" keep-or-remove notes on earlier #285 entries, including retrospective action item 1 (and the choice of reviser in item 2). Revision assigned to Lead; review by Tester.
**By:** Frank
**What:** #285: remove the room-preserving shrink behaviour; a resize only repaints the map.
**References:** #285
**Why:** Frank, 2026-11-29, answering the coordinator's remove / keep and fix / keep as is question: "remove". A shrink repaints all shapes without moving or zooming the view. This agrees with the 16:02Z Updated Agent Brief and answers the 16:14Z triage question. Revision assigned to Lead (UI, Mobile and Core locked out); Tester reviews.

### 2026-11-29: #285 review of 5991541..d5a8313: APPROVE (whole change fc52533..d5a8313); a resize only repaints the map
**Status:** Current and final verdict for #285, at d5a8313; supersedes the earlier REJECTs of 7b8e12b, ae93770 and 164bc37 (including their "Current verdict" Status lines). Lockout cleared.
**By:** tester
**What:** #285 review of 5991541..d5a8313: APPROVE (whole change fc52533..d5a8313); a resize only repaints the map
**References:** #285, d5a8313, 164bc37, fc52533, #302, feature/285-tablet-layout, lead
**Why:** Verdict: APPROVE #285 at d5a8313 (revision by Lead; reviewer Tester, independent). Whole change fc52533..d5a8313. Supersedes the REJECT of 164bc37. Issue comments re-read at the start and just before this verdict: newest is the 18:08:12Z status; the 16:02:15Z Updated Agent Brief and the 17:47:46Z decision ("remove") govern and agree. No required change.

Cleared: the room-preserving shrink behaviour is gone (keepRoomThroughShrink, here/seen; no remaining references). Headless Edge, published head, 48 shrink steps (1280x800, 1024x768, 800x500, 390x600; map tab visible and hidden; plain and panned on desktop and touch; zoomed and dragged away on touch): offsets and zoom unchanged, identical shapes and painted wall rectangles, canvas resolution follows the size. Control with the 164bc37 script: 22 mismatching steps. In a scratch copy, the old script fails 9 of 110 UI tests; not repainting shapes fails 23.

showRequestedRoom (first view of a play board under 800px): accepted. It is initial positioning, not a response to a shrink: the request is deleted at the first visible paint. Browser: room and doors whole on first view at sizes from 390x800 to 1366x768, view unchanged by later shrink, grow back. A request pending on a hidden map is applied when first shown (unit test only).

Acceptance (16:02Z brief): rechecked in browser: widths 390 to 900 (map 330px or more, no horizontal overflow, also 1024x768 and 1280x800); entrance preview whole after play, pan, drag, shrunk play, Back and after a further shrink (regression test present); drag, pinch (15 and 60 limits), buttons and arrow keys, page scroll stays at 0 during touch. Relied on earlier evidence because the code is unchanged since 164bc37 (d5a8313 touches only canvasTools.js removal, map tests, Lead history): arrow keys in form fields (also unit tests), touch targets and locked door steppers, locked door dialog without scrollbars, cards and dialogs fitting, desktop web behaviour.

Tests at d5a8313 (Windows): UI 110/110, service 422/422.

First-run failure Lead saw: pre-existing and unrelated, same cause as #302. Core and service tests are unchanged fc52533..d5a8313. GameTurnTests sets the static DiceResult.RollDie (5 first, then 2) while DiceResultTests runs in parallel; Lead's log shows OneDiceOne got 5 where it expected 4, and the GameTurn test got 22 where it expected 52, in the same run: one collision, two failures. Not reproduced in 30 service-test runs on fc52533. #302's brief already covers DiceResultTests and GameTurnTests; the OneDiceOne name is another instance.

Advisories (not required): play tabs 40px high on touch; pan not kept across navigation; locked door dialog does not fit 390px wide (as base); after a shrink the current room can be off the map (decided behaviour).

Not verified: physical tablet, Android emulator for this revision, iOS/Safari, Firefox, MAUI, Aspire AppHost, Linux, GitHub Actions, widths below 390.

### 2026-11-29: #284: app "2D6 Dungeon", ID com.fboucher.dungeon2d6, minimum Android 12, landscape lock, iOS moved to a follow-up issue; DR Games permission is held.
**Status:** Current decision (Frank). iOS criteria moved to #309. Resolves the earlier open questions on app name, bundle ID, minimum Android version, the #284 iOS criterion and DR Games permission. Distribution channel and signing remain undecided.
**By:** Frank
**What:** #284: app "2D6 Dungeon", ID com.fboucher.dungeon2d6, minimum Android 12, landscape lock, iOS moved to a follow-up issue; DR Games permission is held.
**References:** #284, #278, #285, #309
**Why:** Frank, 2026-11-29: "use your suggestions. I do the mobile app on a request of "DR Games" I have their permission." The accepted suggestions: (1) app name "2D6 Dungeon", bundle/application ID com.fboucher.dungeon2d6; (2) minimum Android version 12 (API 31); (3) #284's iOS Simulator criterion and the iOS checks move to a follow-up issue so #284 can close on Android; iOS stays deferred and unverified, not dropped. The app is locked to landscape. DR Games requested the mobile app and Frank has their permission, so the permission item in the iOS setup guide is satisfied by Frank's statement.

### 2026-11-29: #284: implementation choices for 2d6-dungeon.Mobile (host workarounds, outdated WebView message, mobile About, no save on suspend, Android and Windows targets only). Pending independent review.
**Status:** Mobile's implementation choices, pending independent review. These are not Frank's decisions.
**By:** mobile
**What:** #284: implementation choices for 2d6-dungeon.Mobile (host workarounds, outdated WebView message, mobile About, no save on suspend, Android and Windows targets only). Pending independent review.
**References:** #284, #278, #309, docs/adr/0002-shared-ui-library.md, docs/adr/0001-offline-data-storage.md, ui, tester, lead
**Why:** Status: implemented on feature/284-maui-app, pending independent review. Not pushed. Items marked "Frank" are choices he can change.

1. Targets: net10.0-android (API 31+) and, on Windows, net10.0-windows10.0.19041.0 for local debugging. No iOS or MacCatalyst targets or Platforms folders: they belong to #309 (never built here).
2. Packages: Microsoft.Maui.Controls and WebView.Maui pinned at 10.0.110 in Directory.Packages.props.
3. 2d6-dungeon.Mobile is in the .sln, not in 2d6-dungeon-web.slnf. New 2d6-dungeon.Mobile.Tests (net10.0, no MAUI workload) is in both; it compiles OfflineServices.cs and reads the other host files.
4. Outdated Android WebView (Frank): startup.js shows "Please update Android System WebView" with the version when window.Blazor is missing after blazor.webview.js loads. Detection of the actual failure, no version threshold. Shown on the API 30 AVD (WebView 83) with a scratch build that lowered minSdk.
5. Stuck full reload: cause found. On attaching the reloaded page, BlazorWebView disposes the old page; Fluent components (observed: FluentDataGrid) call JS objects of the old document, the JSException fails the attach and the page stays on "Loading...". Workaround in startup.js: only on a reload, reload again after 5 s if still loading, at most twice.
6. Found: in BlazorWebView, FluentNumberField and FluentSlider echo programmatic value changes and can flip between two values for ever (one core busy) after an HP edit or a slider drag. Not reproduced on the web host in desktop Edge. Fix in the Mobile host only (wwwroot/fluentEchoes.js); shared UI and web unchanged.
7. Found: SafeAreaEdges="All" no longer shrinks the web view above the keyboard with MAUI 10.0.60, 10.0.100, 10.0.110, 10.0.130 (works with 10.0.20; Android 15 emulator). SafeAreaEdges="All" is kept and MainActivity pads the content by the keyboard inset. Recheck on every MAUI update. This qualifies ADR 0002 "MAUI host requirements".
8. Found: a Release build trimmed HeadOutlet's constructor (error bar "CtorNotLocated"). Kept with DynamicDependency on MainPage.
9. About (Frank): the app's /about uses the default layout with NavMenu (ADR snippet shows PublicLayout) and replaces the "Beta demo" card, through a new AboutContent.Edition parameter, with: heading "Offline beta"; "This app is a beta. It plays without a network connection; only the links to websites need one." / "Your adventurers and adventures are stored on this device. Uninstalling the app or clearing its data removes them. What you type in Notes and Journal is kept when the adventure is saved."
10. Save on suspend (Frank): considered, not implemented. Android keeps the page in memory when the app is only backgrounded; text is lost only if the process is killed before a save action. Saving on suspend needs shared UI changes (flush the uncommitted text field, avoid saving a half-edited room or open wizard) and changes save semantics. Suggested follow-up if wanted.
11. Icon (Frank): the dice mark of the logo (medias/logos/icon.svg) on the logo background; the full wordmark is unreadable as an icon. Splash: medias/logos/logo-with-name.png.
12. Orientation: SensorLandscape, plus the Android 16 opt-out property PROPERTY_COMPAT_ALLOW_RESTRICTED_RESIZABILITY, which is not honoured for apps targeting API 37.
13. Android cloud backup stays enabled (ADR 0001); INTERNET permission kept from the MAUI template.
14. Windows target: CsWinRTAotOptimizerEnabled=false, because the generator fails on an assembly name starting with a digit.

### 2026-11-29: #284 review of fdeea6b, 5dcc4a8, 682ca37: REJECT (tablet-profile criterion unmet, one ADR 0002 section 5 item unresolved, About text about uninstall is wrong). Offline loop and web app verified.
**Status:** Current verdict for #284, at 682ca37. Reviews the implementation choices in the #284 entry above. Mobile is locked out.
**By:** tester
**What:** #284 review of fdeea6b, 5dcc4a8, 682ca37: REJECT (tablet-profile criterion unmet, one ADR 0002 section 5 item unresolved, About text about uninstall is wrong). Offline loop and web app verified.
**References:** #284, #278, #309, docs/adr/0001-offline-data-storage.md, docs/adr/0002-shared-ui-library.md, mobile, ui, lead
**Why:** Verdict: REJECT #284 at 682ca37 (diff origin/epic/278-offline-mobile-app..682ca37, author Mobile, independent reviewer Tester). Newest issue comment checked: 2026-11-29T22:02:37Z; #309 has no comments.

Blocking:
1. Acceptance criterion "builds and launches on Android Emulator (Tablet profile)" is not met as written. Mobile and Tester ran a phone AVD (Android_Emulator_35) resized to 1280x800. The only tablet AVD is API 30, below the decided minimum (API 31), with WebView 83. Android 12 was not run. Clears with: a run on a tablet-profile AVD at API 31 or later (API 35 and 36 images are installed; creating an AVD needs Frank's permission) or on Frank's Android 12 tablet, or Frank accepting the resized AVD. The same run should check the landscape lock on API 36.
2. ADR 0002 "#284": resolve every [unverified] item in section 5 on Android. The lowest working WebView version (between 83 and 124) is still undetermined; the update message appears only when blazor.webview.js fails to load. Clears with: test intermediate versions, or Frank/Lead amend or waive the item.
3. Mobile About says "Uninstalling the app or clearing its data removes them." With Android backup enabled (ADR 0001), Tester ran bmgr backup (local transport), uninstalled and reinstalled the Release APK, and the save database came back. Clears with: corrected wording approved by Frank (user-facing text is his).

Verified: web slnf 562/562 on Windows and in a Linux SDK container without workloads; web compose stack with MySQL and DAB serves pages and data; Release offline loop in airplane mode including locked door, combat victory, save, force-stop, reload; host workarounds (keyboard inset on API 35 and 30, echo filter, stuck reload retry, old WebView message, newer-database refusal).

Lockout: Mobile authored the rejected revision; a different agent makes any change (UI suggested for the About text) unless Frank overrides. Findings 1 and 2 may need only Frank's decision or a verification run.

### 2026-11-29: #284 retrospective (rejection of 682ca37): check that each criterion can be verified with permitted tooling, and ask Frank about gaps, before work starts; test user-facing claims before offering them for approval
**Status:** Retrospective record. Action items and practices are proposals, not decisions by Frank. The verdict is the Tester REJECT of 682ca37 (entry above).
**By:** lead
**What:** #284 retrospective (rejection of 682ca37): check that each criterion can be verified with permitted tooling, and ask Frank about gaps, before work starts; test user-facing claims before offering them for approval
**References:** #284, #285, #309, 682ca37, docs/adr/0001-offline-data-storage.md, docs/adr/0002-shared-ui-library.md, mobile, tester, ui, lead
**Why:** Ceremony: Retrospective on Tester's REJECT of #284 at 682ca37 (author Mobile). Facilitator: Lead, from decisions.md, the Tester inbox verdict, lockouts.json, Mobile and Tester histories, ADR 0002, the issue comments and the installed AVD configs. No participant was consulted live; no tests or emulator runs were repeated. This record amends and waives nothing; the verdict and all requirements stand. Action items and practices are proposed.

#### Facts
- Frank decided minimum Android 12 (API 31) on 2026-11-29; the issue comment then said Mobile was starting. Acceptance on #284 is Android; iOS is on #309.
- Installed AVDs: Android_Emulator_35 (phone profile, API 35) and a 13.5in tablet (API 30). Installed system images: android-30, 35, 36.
- Per the coordinator (ceremony brief; the original brief to Mobile was not seen by Lead): Mobile was told not to install images or create or modify AVDs, and the tablet AVD gap was not raised with Frank before work started. The issue comments contain no such question.
- ADR 0002 (before #284) already recorded that the Android run used a phone AVD resized, that no real tablet system image was verified, that the API 30 tablet AVD cannot run the app with WebView 83, and that WebView 83 to 124 is unverified.
- Mobile and Tester ran the phone AVD resized to 1280x800. Android 12 was not run.
- Mobile's status report listed API 31 and WebView 83 to 124 as not verified. It said "Android 15 emulator, 1280x800" and did not say this was a resized phone profile or that the tablet-profile criterion was unmet.
- Mobile handled the old WebView by detecting the load failure, with no version threshold; no intermediate version was tested.
- The About text says uninstall removes saves. Mobile's choices also keep cloud backup enabled (ADR 0001). The status comment put the wording to Frank and noted the text does not mention backup; it did not say the claim was untested or possibly false. Tester showed a local-transport backup restores the database after reinstall. Cloud restore is untested.
- Verified by Tester with no failure found in them: web slnf 562/562 (Windows and Linux without workloads), web compose stack, Release offline loop in airplane mode, host workarounds.

#### Root causes
1. Acceptance criteria and ADR items were not matched to a permitted way of verifying them before assignment. The tooling restriction made finding 1 unmeetable by the author (no installed AVD was both tablet and API 31+). The coordinator owns this: the restriction was reasonable as a permission limit, but its consequence should have gone to Frank before work started. Lead found no record that Lead or anyone else raised it either, although ADR 0002 showed the gap.
2. The restriction explains less of finding 2. Only WebView 83 and 124 are recorded as run; the lowest-version item needs intermediate versions, and no one stated a way to get them or asked for an amendment. Whether the restriction was the only obstacle is not established.
3. Mobile reported gaps as "not verified" but did not escalate that they block acceptance, so the work went to review as complete. A review could only reject it.
4. Finding 3 is independent of tooling: user-facing text stated a data behaviour that was reasoned, not tested, and it conflicted with the author's own backup choice. The tests do not cover the About text (Tester: surviving mutation). Responsibility: Mobile.

#### Check against the #285 retrospective
- Repeat in kind: verification ran in an environment that does not cover the stated condition (#285: headless hid scrollbars; #284: resized phone for a tablet profile). This time the limit was partly reported.
- Repeat in kind: a requirement conflict or gap was not put to Frank before work depended on it.
- Not followed: status comments naming the newest owner brief or triage comment checked (URL and time). The #284 status and review comments cite none. Tester's inbox verdict does (22:02:37Z).
- Followed: Tester recorded the newest comment checked; findings were measured, not assumed.
- Not established: whether Mobile or the coordinator re-read the issue before starting and committing.

#### What should change (proposed)
- Before assigning, the coordinator lists each acceptance criterion and referenced ADR item with the environment that will verify it, within the permissions given. Any item without one is put to Frank first (permission, device, or his decision), and the assignment says what is open.
- A tooling restriction in a brief states which criteria it affects. The author reports a blocked criterion as soon as found, not only at the end.
- Handoff and status comments separate "acceptance criterion unmet" from other unverified items, and name the emulator profile, API level, resize overrides and WebView version.
- Any user-facing statement about data or behaviour is tested, or marked untested, before Frank is asked to approve it.

#### Action items (proposed, none started by this ceremony)
1. Frank: for finding 1, allow creating an API 31+ tablet AVD, run on his Android 12 tablet, or accept the resized AVD. The same run should check the landscape lock on API 36.
2. Frank (or Lead, as a separate decision, not here): for finding 2, permit testing intermediate WebView versions (and say how to obtain them), or amend or waive the ADR 0002 section 5 item.
3. Reviser other than Mobile (UI suggested, unless Frank overrides): correct the About text; Frank approves the wording; add a test that covers it.
4. Tester: re-review once the three items are cleared.
5. Coordinator: apply the criterion-to-environment check and the #285 comment citation rule from now, including to #286 and #309 assignments.

### 2026-11-29: #284: Frank's answers after the rejection: Android 15 tablet AVD allowed, WebView 84-123 requirement dropped for the beta, About wording approved
**By:** coordinator
**What:** #284: Frank's answers after the rejection: Android 15 tablet AVD allowed, WebView 84-123 requirement dropped for the beta, About wording approved
**References:** #284, #309, docs/adr/0002-shared-ui-library.md, docs/adr/0001-offline-data-storage.md
**Why:** Frank answered "1. a  2. a  3. ok" (2026-11-29) to the coordinator's three questions.

1. Tablet criterion: Frank allows creating an Android 15 (API 35) tablet emulator from the system images already installed. This does not cover Android 12, which stays unverified. No other AVD creation, image download or change to existing AVDs is authorized.
2. WebView: the ADR 0002 requirement to resolve the lowest working Android WebView version between 83 and 124 is dropped for the beta, and the gap is recorded. Version 83 shows the update message; 124 works; versions between are untested.
3. About wording approved. The second paragraph of the mobile About page is: "Your adventurers and adventures are stored on this device. Uninstalling the app or clearing its data removes them from the device. If Android backup is on, they may be restored when you reinstall the app. What you type in Notes and Journal is kept when the adventure is saved." The heading and first paragraph are unchanged.

Revision: UI (Mobile is locked out). Tester re-reviews.
Not answered, so unchanged: iOS target framework (read as part of #309); Android Back follow-up issue.

### 2026-11-30: #284 revision after rejection: approved mobile About wording applied, covered by a rendered test, ADR 0002 records the dropped WebView item. Pending Tester re-review.
**Status:** UI's revision, pending Tester re-review. Not an approval; the REJECT of 682ca37 stands until Tester re-reviews.
**By:** ui
**What:** #284 revision after rejection: approved mobile About wording applied, covered by a rendered test, ADR 0002 records the dropped WebView item. Pending Tester re-review.
**References:** #284, docs/adr/0002-shared-ui-library.md, tester, mobile
**Why:** Status: revision by UI (Mobile locked out) on feature/284-maui-app, pending Tester re-review including the API 35 tablet emulator run. Not pushed.

- Mobile /about second paragraph is the wording Frank approved on 2026-11-29. Heading and first paragraph unchanged. Web About unchanged.
- 2d6-dungeon.Mobile.Tests now uses Microsoft.NET.Sdk.Razor and compiles the app's _Imports.razor and Pages/About.razor, so AboutPageTests renders the page (HtmlRenderer) without MAUI workloads. Any change to the edition card's heading or paragraphs needs the test updated.
- ADR 0002 section 5 records that Frank dropped the lowest-WebView-version item for the beta: 83 shows the update message, 124 works, between untested.
- web slnf: 563/563 passed, build 0 errors (Windows). The Android app was not built or run; the restore-after-reinstall wording was not re-tested here (basis: Tester's local backup transport run; cloud restore untested).

### 2026-11-30: #284 re-review at af3c673: APPROVE. The three REJECT items from 682ca37 are cleared. Existing AVD config.ini files were rewritten by avdmanager during the authorized AVD creation.
**Status:** Current verdict for #284, at af3c673. Supersedes the Tester REJECT of 682ca37. Advisories and follow-ups below are not decisions by Frank.
**By:** tester
**What:** #284 re-review at af3c673: APPROVE. The three REJECT items from 682ca37 are cleared. Existing AVD config.ini files were rewritten by avdmanager during the authorized AVD creation.
**References:** #284, #285, #309, #246, docs/adr/0002-shared-ui-library.md, docs/adr/0001-offline-data-storage.md, ui, mobile, lead
**Why:** Verdict: APPROVE #284 at af3c673 (diff origin/epic/278-offline-mobile-app 6c1f294..af3c673; authors Mobile and UI; independent reviewer Tester). Newest issue comment checked: 2026-11-29T23:56:52Z (checked at start and before verdict).

Cleared:
1. Tablet profile: new AVD 2d6_Tablet_API35 (pixel_tablet, API 35, 2560x1600 at 320dpi, WebView 124), airplane mode, no wm size. Release and Debug from af3c673 build, launch and pass the offline loop (adventurer, adventure, dice, rooms, locked door, creature defeated, save, force-stop, reload with identical tab contents and canvas). Keyboard inset works on Notes and Journal. Saves and theme persisted through an in-place APK replacement (Release to Debug, same version code).
2. ADR 0002 WebView 83-124 item: record matches Frank's decision.
3. About: second paragraph in the running app equals the approved text; heading and first paragraph unchanged. New test killed 12 of 13 mutations.
Web: 2d6-dungeon-web.slnf 563/563 on Windows and in a Linux SDK container with no workloads (Debug and Release); published head web served /, /about, /documentation, /adventurer/new with MySQL and DAB.

Advisories (not asked by the issue or decisions):
- Adventurer Name field (shared UI, FluentTextField Immediate=true, since #246) loses characters when typed fast. App: on-screen keyboard taps at about 100 ms median lost a letter in 2 of 5 runs; none in 10 runs at 128 ms or slower. Web: none on localhost; heavy loss through a 150 ms round-trip proxy. Follow-up issue recommended before the beta.
- API 35 tablet ignores orientation requests: held in portrait, the display rotates and the app is letterboxed as an 800x600 landscape window. With the device policy off (control, restored) it stays 1280x744. Dialogs in the letterbox not checked.
- About test misses text added in an element other than h/p. Long press on pan buttons shows no tooltip. Round-one advisories unchanged.

Side effect to tell Frank: avdmanager create avd rewrote config.ini of both existing AVDs (Android_Emulator_35 and the API 30 tablet) at 2026-11-29 19:02:18; hashes changed. No earlier copy was saved, so the content difference is unknown. Nothing was restored or edited by hand.

Unverified: Android 12/API 31, Android 16 orientation, physical devices, real finger typing, cloud backup restore, WebView 84-123 (dropped), iOS (#309), Windows target, web Docker image this round, GitHub Actions.

### 2026-12-03: #286: Android build workflow copies notebookmark, plus PR compile check; file two Play page issues; do #298
**By:** coordinator
**What:** #286: Android build workflow copies notebookmark, plus PR compile check; file two Play page issues; do #298
**Why:** 2026-12-03, Frank: "1. sure copy the ideas from notebookmark" (to: copy fboucher/notebookmark's build-android-apk.yml plus a compile check on pull requests, releases signed with a permanent key from three repository secrets he would add). "2. yes for" filing the issues "A failed save write ends the session" and "A failed load stays on Loading adventure...". "3. yes" start #298.
Plan: PRs compile only; v* tags and manual runs build the APK; tags attach it to the GitHub Release; install guide. Tagging and releasing remain Frank's call. The other two offered issues (empty-save adventure row; Export all with no size check) were not approved for filing.
Order: Android workflow, then #298.

### 2026-12-03: #286 acceptance 3 (Android): build-android-apk.yml, permanent-key signing that never falls back on a tag, version code from Version, install and signing guides. Pending review.
**Status:** Reviewed. Tester REJECTed 5016e9e and bc24805; both are superseded by the Tester APPROVE of 0f68d68 below. "Pending independent review" is superseded.
**By:** mobile
**What:** #286 acceptance 3 (Android): build-android-apk.yml, permanent-key signing that never falls back on a tag, version code from Version, install and signing guides. Pending review.
**References:** #286, #309, #311, lead, tester
**Why:** Status: implemented on feature/286-android-build (commit bacaedd), pending independent review. Not pushed; nothing tagged, released, and no secrets set. Newest issue comment checked: 2026-12-03T18:39:37Z (Frank's decision on the Android build). iOS is on #309. Items below are Mobile's choices, not Frank's.

1. PRs (any branch): Debug compile of net10.0-android, no secrets, nothing uploaded.
2. Pushed v* tag: fails before building if any of the three secrets is missing. Manual run: with no secrets, an APK named TEST-ONLY-debug-signed, kept 7 days; with only some, fails. Only a pushed tag with a release-signed APK reaches the release job, the only job with contents: write. A manual run on a tag never attaches.
3. Version code = major*10000 + minor*100 + patch from <Version> (0.6.5 is 605). A tag must equal v<Version>.
4. Password passed to the build as env:ANDROID_KEYSTORE_PASSWORD.
5. The SDK is kept to 10.0 by rewriting src/global.json in the CI checkout only.
6. The release is created with gh if missing, as notebookmark's action does.

Verified in a Linux .NET 10 container (SDK 10.0.404, workload 10.0.110): run blocks of compile-check and build-apk, signed 0.6.5 and 0.7.0 with a throwaway key (deleted), release step with a stub gh. Web solution filter builds; 564 tests pass on Windows. Unverified: GitHub Actions itself, installing or upgrading the APK on a device.

Interactions: a v* tag also runs publish-docker-images.yml (unchanged), which moves Docker latest even from an epic-branch commit. workflow_dispatch appears only once the file is on main. The install guide names Export all, which is in PR #311, not in this branch.

### 2026-12-03: #286 acceptance 3 (Android) review of 5016e9e: REJECT, one blocking item (the new test does not guard the release gates); workflow behaviour passed
**Status:** Superseded by the later Tester re-review of 0f68d68 (APPROVE) below.
**By:** tester
**What:** #286 acceptance 3 (Android) review of 5016e9e: REJECT, one blocking item (the new test does not guard the release gates); workflow behaviour passed
**References:** #286, #309, #311, mobile, core
**Why:** Reviewed feature/286-android-build at 5016e9e (bacaedd + 5016e9e). Newest #286 comment checked: 2026-12-03T18:39:37Z (Frank's decision on the Android build). iOS is on #309.

BLOCKING: Releases_can_be_installed_over_each_other stayed green for 9 of 11 source mutations: tag without secrets falls back to the debug key; signature check removed; tag/version check removed; keystore path never reaches publish; pull_request trigger removed; v* tag trigger changed; AndroidKeyStore removed; version code drops patch; version code minor multiplier 100 -> 1. Only a changed release-job condition and a constant version code turned it red. Clears with: tests that turn red for the version-code formula and for the workflow/csproj signing and trigger gates above. Test-only change; no product defect found. Judged blocking under the review brief (tests fail on realistic regressions) and the test-discipline skill; neither the issue nor Frank's decisions ask for tests by name. Author Mobile is locked out; suggested fixer: Core.

Passed (Linux container, SDK 10.0.404, workload 10.0.110): run blocks of compile-check and build-apk; release-signed 0.6.5 (605) and 0.7.0 (700), arm64 and x64; tag with none or two secrets, manual with one secret, tag mismatch, wrong password, wrong alias and bad keystore all fail; manual with no secrets gives a debug-signed TEST-ONLY APK; password absent from logs; local Debug and Release without secrets build. Web slnf 564/564 on Windows. actionlint: one info only.

Condition for Frank: merge #311 before the first Android tag; the install guide describes its Export all and Import.

Advisories (not required): the release job publishes immediately, marked Latest automatically, title = tag; docs do not say so. Local incremental Release builds do not re-sign after the signing key changes (stale debug-signed APK, exit 0). A Version suffix such as 0.7.0-beta now breaks Mobile project evaluation. README does not link the install guide. The web CI runs these tests only on PRs to main.

Unverified: GitHub Actions itself (uses steps, runner SDK/JDK, secrets masking, fork PRs, release job with real gh), installing and upgrading on a device.

### 2026-12-03: #286 Android retrospective (rejection of 5016e9e): give author and reviewer the same bar for tests of safeguards; authors say which gates are guarded by tests and which were only checked by hand
**Status:** Retrospective record; changes and actions are proposals. The REJECT it examines is superseded by the Tester APPROVE of 0f68d68 below.
**By:** lead
**What:** #286 Android retrospective (rejection of 5016e9e): give author and reviewer the same bar for tests of safeguards; authors say which gates are guarded by tests and which were only checked by hand
**References:** #286, #285, #284, bacaedd, 5016e9e, mobile, tester, core
**Why:** Status: retrospective record. Changes and actions are proposals. Amends and waives nothing: Tester's REJECT, the Mobile lockout, the Core assignment and the clearing condition stand.
Basis: Tester and Mobile inbox decisions, the coordinator's #286 decision (18:39:38Z), histories, lockouts.json, bacaedd, 5016e9e, 75c55a2, Tester's mutate.py, earlier retrospectives, and the coordinator's ceremony brief. The original briefs to Mobile and Tester were not seen; no participant was consulted; no tests were rerun. Newest issue comment per Mobile and Tester: 18:39:37Z (not re-read by Lead).

Facts (UTC, 2026-12-03)
- 18:39 Frank chose the approach (copy notebookmark, PR compile check, permanent key). 18:58 bacaedd; 18:59 Mobile's decision, pending review.
- 19:22 Tester REJECT of 5016e9e. One blocking item: Releases_can_be_installed_over_each_other stayed green for 9 of 11 source mutations. Test-only; no product defect found; workflow behaviour passed in a Linux container; web slnf 564/564.
- The test checks that ApplicationVersion mentions _VersionMajor, the two password properties, the release-job condition, a single contents: write, and no secrets in compile-check. It does not check the version formula, tag-without-secrets failure, signature check, tag/version check, keystore path, AndroidKeyStore or triggers. Its name and comment promise more than that.
- It was a judgment call (Tester's own record): neither the issue nor Frank asked for tests by name. Basis: the coordinator's review brief (do tests fail on realistic regressions) and the test-discipline skill. Per the coordinator, its brief to Mobile did not ask for tests of the safeguards.
- Mobile's decision reports container runs and 564 passing tests, and does not say what the new test covers. Whether Mobile mutation-tested it or consulted test-discipline is not established; no record of either was found.

Root causes
1. The review bar was not in the author's assignment (coordinator). The rejection and lockout turned on it.
2. test-discipline already says to mutation-test critical gates, so the bar was not new to the team, but the new test was a partial text check and was handed off without saying so (Mobile). Substring assertions on workflow and csproj text let most removals pass.
3. The safeguards were verified by running the workflow's steps, not by tests that stay in the repository. Those runs show behaviour at 5016e9e only.

Against earlier retrospectives
- Repeat in kind, #285: assignment scope narrower than what the review judged (there, Core was assigned only the scrollbars and the whole change was judged), ending in a lockout.
- Related, #284: tests did not cover a user-facing statement (surviving mutation), and handoffs did not say what was unmet or uncovered. Here the gap is release safeguards, and no acceptance criterion was found unmet.
- Followed: Mobile and Tester cite the newest comment checked (#285 rule, #284 action 5). Mobile listed GitHub Actions and device install as unverified. Tester stated the basis for blocking, including that it was not an issue requirement.
- Not established: whether the #284 criterion-to-environment list was made before #286 was assigned (the other half of action 5); none is in the records. Headless-browser and tablet-profile problems did not recur here (no such check involved).

Should change (proposed)
- Coordinator: the author brief and review brief state the same bar. For release, signing, permission and trigger gates, say up front whether tests that fail when a gate is removed are required. If a review brief adds a bar the author was not given, say so in it; Frank can be asked when it rests on judgment alone.
- Authors: for such gates, mutate the real file and report which mutations turn red and which gates were only checked by hand.
- Authors: a test's name and comment claim only what it asserts.
- Reviewers: keep stating the basis of a blocking item and whether the issue or Frank asked for it.

Actions (proposed)
1. Core: revise to the existing clearing condition, with mutation runs. Nothing added by this ceremony.
2. Tester: re-review.
3. Coordinator: apply the same-bar rule from the next assignment, including #298 and #309.
Unchanged and still Frank's: merge #311 before the first Android tag (Tester's condition); tagging and releasing.

### 2026-12-03: #286 acceptance 3 (Android) revision: release-gate tests rewritten; all 11 of Tester's mutations now turn red. Test-only, submitted for Tester's re-review.
**Status:** Core's revision, rejected at bc24805; that REJECT is superseded by the Tester APPROVE of 0f68d68 below. "Submitted for re-review" is superseded.
**By:** core
**What:** #286 acceptance 3 (Android) revision: release-gate tests rewritten; all 11 of Tester's mutations now turn red. Test-only, submitted for Tester's re-review.
**References:** #286, tester, mobile
**Why:** Newest #286 comment checked: 2026-12-03T18:39:37Z (Frank's decision on the Android build; re-read with gh before the work). Successor revision after Tester's REJECT of 5016e9e; Mobile is locked out. No change to the workflow, csproj or docs. No product defect found.

Change: new src/2d6-dungeon.Mobile.Tests/AndroidReleaseTests.cs; Releases_can_be_installed_over_each_other removed from HostContractTests.cs (its assertions moved or were replaced). Core's choices, not Frank's:
- Version code and signing properties are evaluated by `dotnet msbuild` on the csproj's PropertyGroups alone (no SDK, no MAUI workload).
- The signing-choice, version, keystore-decode and signature-check scripts are run by bash with stand-in tools. Linux uses bash; Windows uses Git for Windows bash only (never the WSL one) and reports those 19 tests as skipped when it is missing.
- Triggers, job conditions and the ${{ }} expressions (including the keystore path given to publish) are compared as text.
- No new package.

Verified: web solution filter builds with 0 errors and 594 tests pass, 0 skipped, on Windows and in a Linux SDK 10.0.404 container. All 11 mutations of Tester's mutate.py are red on both, run on copies of the tree; mutated files restored byte for byte.

Not checked: GitHub Actions itself; Windows without Git Bash (skip path not exercised). On such a machine the debug-key fallback, signature check and tag/version check mutations would not be caught.

### 2026-12-03: #286 acceptance 3 (Android) re-review of bc24805: REJECT, one blocking item (the build-apk job condition that keeps pull requests off the release key is not guarded)
**Status:** Superseded by the later Tester re-review of 0f68d68 (APPROVE) below.
**By:** tester
**What:** #286 acceptance 3 (Android) re-review of bc24805: REJECT, one blocking item (the build-apk job condition that keeps pull requests off the release key is not guarded)
**References:** #286, core, mobile, ui, lead
**Why:** Reviewed feature/286-android-build at bc24805 (revision 57114d3 by Core). Newest #286 comment checked: 2026-12-03T18:39:37Z (Frank's decision on the Android build). Only tests (AndroidReleaseTests.cs new, one test removed from HostContractTests.cs) and .squad records changed since 5016e9e.

BLOCKING (a trigger gate in the existing clearing condition): the build-apk job condition `if: github.event_name != 'pull_request'` has no test. Removing it, widening it to `!= 'schedule'`, or narrowing it to `== 'workflow_dispatch'` (tags build nothing) leaves all 60 Mobile tests green. Without it, a same-repository pull request would sign an APK of unmerged code with the permanent key and upload it, against Frank's "Pull requests: compile check only". The workflow itself is correct today. Clears with: tests that turn red for those three mutations of the build-apk condition. Nothing else is required. This gate was not among my original 11 mutations; I missed it in the first review.

Passed: all 11 original mutations red (Windows, copy of the tree); 28 further variants of the version-code, signing and trigger gates red. Web slnf 594/594, 0 skipped, on Windows and in a Linux SDK 10.0.404 container run as a non-root user with CI variables set, using the build-dotnet.yml commands; Mobile tests repeated 6 times there; also green on a CRLF checkout on Windows. No CI hang or failure risk found. Skipped script tests without Git Bash do not matter for the clearing condition: CI is Linux and runs them; on such a Windows machine 19 tests show as skipped and mutations 1, 3 and 4 would not be caught locally (skip path not exercised).

Not blocking, no action required: survivors `if: false` on the version step or the signature check step, ignored keytool failure (by reading, later steps still fail the run); upload path changed to publish/; `permissions: write-all` at top level or on build-apk is not caught by the "contents: write" count.

Core is now locked out with Mobile for this revision; suggested fixer: UI (Lead also eligible). Not verified: GitHub Actions itself.

### 2026-12-03: #286 Android retrospective (second rejection, bc24805): derive the gate list from the workflow file itself, not from the mutations a review happened to try
**Status:** Retrospective record; the change is a proposal. The REJECT it examines is superseded by the Tester APPROVE of 0f68d68 below.
**By:** lead
**What:** #286 Android retrospective (second rejection, bc24805): derive the gate list from the workflow file itself, not from the mutations a review happened to try
**References:** #286, tester, core, mobile, ui
**Why:** Status: short retrospective record; the change is a proposal. Amends and waives nothing: Tester's REJECT, the Mobile and Core lockouts, the clearing condition and UI's assignment stand.

Facts: Tester rejected Core's revision at bc24805. All 11 original mutations and 28 further variants were red, but removing, widening or narrowing build-apk's `if: github.event_name != 'pull_request'` left all 60 Mobile tests green. The workflow itself is correct. Tester records missing this gate in the first review.

Cause: the gates to guard were never listed from the file. Tester's first mutation set left this one out, Core's revision was verified against that set ("all 11 red"; its record says job conditions are compared as text without naming which), and Lead's first retrospective did not catch the omission either.

Proposed change (one): for tests of safeguards, author and reviewer start from an inventory read off the real file (every trigger, job and step `if:`, permission and signing choice), and mark each entry as turning a test red, or as unguarded and why. Mutation runs follow that inventory, not an earlier review's list. The inventory does not by itself make any entry blocking.

Basis: Tester's two inbox decisions, Core's inbox decision, lockouts.json, histories, Lead's first retrospective, and a grep of build-android-apk.yml job conditions in the working tree. No tests rerun, no participant consulted, issue comments not re-read.

References: #286, bc24805, 57114d3.

### 2026-12-03: #286 acceptance 3 (Android) revision: the build-apk job condition is now guarded by a test; submitted for Tester re-review
**Status:** UI's revision, approved by the Tester re-review of 0f68d68 below. "Submitted for re-review" is superseded.
**By:** ui
**What:** #286 acceptance 3 (Android) revision: the build-apk job condition is now guarded by a test; submitted for Tester re-review
**References:** #286, tester, mobile, core
**Why:** Newest #286 comment checked: 2026-12-03T18:39:37Z (Frank's decision on the Android build).

Change: one test in src/2d6-dungeon.Mobile.Tests/AndroidReleaseTests.cs, A_pull_request_never_reaches_the_job_that_signs, asserts the build-apk job carries exactly `if: github.event_name != 'pull_request'`. No workflow, csproj or docs change.

Guarded by tests, shown by mutation runs of the real workflow file in a copy of the tree (Windows, Git Bash present): (a) condition removed, (b) widened to != 'schedule', (c) narrowed to == 'workflow_dispatch'. Each gave 60 passed, 1 failed (the new test). Baseline and restored copy: 61/61. Workflow in this tree unchanged.

Web solution filter: build 0 errors, tests 595/595 (422 service, 112 UI, 61 Mobile), 0 skipped.

Not checked: GitHub Actions itself, Linux run of this revision. The other mutations from earlier reviews were not rerun.

### 2026-12-03: #286 acceptance 3 (Android) re-review of 0f68d68 (UI's revision f6df76a): APPROVE; build-apk condition is guarded; safeguard inventory recorded
**Status:** Current verdict for #286 acceptance 3 (Android), at 0f68d68; supersedes the Tester REJECTs of 5016e9e and bc24805. Advisories and carried-over items below are not decisions by Frank.
**By:** tester
**What:** #286 acceptance 3 (Android) re-review of 0f68d68 (UI's revision f6df76a): APPROVE; build-apk condition is guarded; safeguard inventory recorded
**References:** #286, ui, core, mobile, lead
**Why:** Reviewed feature/286-android-build at 0f68d68 (test change f6df76a by UI). Newest #286 comment checked: 2026-12-03T18:39:37Z (Frank's decision on the Android build), re-read just before the verdict.

VERDICT: APPROVE. The clearing condition is met.
- On a copy (Windows, Git Bash present): build-apk condition removed, widened to != 'schedule', narrowed to == 'workflow_dispatch' each turn A_pull_request_never_reaches_the_job_that_signs red. Seven further variants of it are also red (|| true, always(), == 'push', && != 'workflow_dispatch', commented out, moved off the job, and pull_request_target added, which the trigger test catches). Copy restored: 61/61.
- Since bc24805 only AndroidReleaseTests.cs (+6 lines) and .squad records changed. Workflow and csproj unchanged since the first review (5016e9e).
- Web slnf 595/595 (422 service, 112 UI, 61 Mobile), 0 skipped, build 0 errors: Windows, and a Linux SDK 10.0.404 container as non-root with CI variables and the build-dotnet.yml commands. Mobile tests 10 more runs there, all green; green on a CRLF copy on Windows.
- Mutations: the 48 earlier ones, 42 red; 22 new ones, 11 red.

INVENTORY (build-android-apk.yml and Mobile csproj; Lead's proposal)
Guarded (a test turns red): triggers; compile-check if, compile command, no secrets; build-apk if; signing output; choice of signing key (missing secrets, test mode); tag/version match and version format; decode step condition and keystore path; publish env and -c Release; signature and version code check and its env; continue-on-error anywhere; release needs and if; a second "contents: write"; version code formula and display version; signing property group condition and its five properties. HostContractTests also pins ApplicationId, minimum Android version and TrimMode.
Unguarded, all advisory (outside the clearing condition; neither the issue nor Frank's decision asks for them):
1. build-apk if extended on a folded second line (|| always()) stays green; the other job if: assertions compare text the same way (by reading). Not one of the three required mutations and an unlikely edit.
2. if: false on the version, publish or signature check step, and ignored keytool failure: by reading, a later step fails the run before upload.
3. Upload path changed to publish/ (the check step still has to pass first); if-no-files-found: ignore.
4. Permissions: write-all at top level or on build-apk; top-level permissions block removed.
5. Secret hygiene: persist-credentials: true; password in job-wide env; keystore removal step or its if: always() removed; umask 077 removed.
6. Test APK retention 7 days to 90; release create without --verify-tag.
7. By reading, not mutated: if: on the Choose step; signing settings added outside the csproj property groups (Directory.Build.props, targets) are not evaluated by the tests; action versions are major tags, not commit SHAs.

Carried over from the first review, unchanged: merge #311 before the first Android tag (the install guide describes Export all and Import); the release job publishes immediately and the docs do not say so.
Not verified: GitHub Actions itself, installing or upgrading the APK on a device.

# iOS / iPadOS Setup Guide

What you (Frank) need to do to build, run and ship the offline app ([Epic #278](https://github.com/fboucher/2d6-dungeon-app/issues/278)) on iPhone/iPad. Written for a Windows 11 developer who is new to iOS.

**Facts checked on 2026-11-26.** Apple and Microsoft change these often, so re-check versions before you spend money. Anything marked **(unverified)** was not confirmed in official documentation or tested; see [Unverified items](#unverified-items).

---

## 1. Summary

- As of 2026-11-28 you own neither a Mac nor an iOS device; you have an Android tablet (Android 12).
- As of 2026-11-28 there is **no budget or sponsor for the USD 99/year Apple Developer Program**. Frank, 2026-11-28: "no. Today I don't have the budget or sponsor to afford 99/year. Maybe with a sponsor we could consider it." Coordinator's reading of the suggestion put to Frank ("If not, I suggest finishing Android first"), not Frank's wording: Android comes first; iOS distribution and the iOS verification on [#284](https://github.com/fboucher/2d6-dungeon-app/issues/284) are **deferred and unverified, not dropped**. Revisit if a sponsor appears. Use the iOS steps below when that work resumes.
- Nothing iOS-related blocks current work. #279 to #283 need no Mac, no Apple account and no iPad.
- When iOS work resumes, the first hard need is a **Mac running Xcode** to meet the iOS Simulator acceptance criterion of [#284](https://github.com/fboucher/2d6-dungeon-app/issues/284). Because that criterion says "network disabled", plan on a **local Mac** (borrowed or bought) or amend the criterion; a rented cloud Mac likely cannot meet it ([section 6](#6-testing-simulator-and-device)).
- The **paid Apple Developer Program (USD 99/year)** is not required by any issue in the epic. You need it before TestFlight or the App Store.
- The item with the most uncertain lead time is probably not technical: **written permission from DR Games** to ship the game content in an app.

### Do now (free)

- [ ] Email DR Games (toby@drgames.co.uk) about distribution permission ([section 9](#9-app-store-considerations-for-this-app)).
- [ ] (Deferred with iOS) Find a Mac you can use for #284, for example a borrowed one. Check Apple menu > About This Mac: it needs an Apple silicon chip (M1 or later) and macOS 26.6 or later (or an update to it).
- [ ] (Deferred with iOS) Find out whether you can borrow an iPad (iPadOS 17 or later to debug on it with Xcode 27).

### Before closing #284

The Mac items are deferred with iOS. Whether #284 can close without them (by moving them to a follow-up issue) is undecided: Frank has not chosen.

- [ ] (Deferred with iOS) Get a local or borrowed Mac ([section 4](#4-get-access-to-a-mac)), or amend the "network disabled" Simulator criterion. Amending it does not remove the need for some Mac: the iOS web view (WKWebView) check moved from #280 runs on an iPad simulator.
- [ ] Choose the bundle ID and device families ([section 2](#2-decisions)).

### Before the first TestFlight build (deferred: needs budget or a sponsor)

- [ ] Have DR Games' written permission.
- [ ] Enrol in the Apple Developer Program ([section 5](#5-apple-account)).
- [ ] Add signing file types to `.gitignore`, then set up signing ([section 7](#7-signing)) and, if CI will sign, GitHub secrets ([section 8](#8-ci-secrets-for-github-actions)).

### What is blocked, and when each step is needed

| Issue | Needs anything Apple from you? | Notes |
|---|---|---|
| #279 data spike | No | AOT/trimming conclusions for iOS can only be confirmed on a real device build later. |
| #280 UI spike | No | The check of behaviour inside the iOS web view (WKWebView) moved to #284; it is unverified. |
| #281, #282, #283 | No | Plain .NET and Blazor work. |
| #284 scaffold app | **Mac with Xcode** for the iOS part, deferred (local or borrowed for the "network disabled" criterion, unless amended) | Also carries the WKWebView check from #280, which needs a Mac either way. Android and Windows parts proceed without it. Choose the bundle ID here. |
| #285 touch UX | No hard need | An iPad is strongly recommended to judge drag and pinch on iOS; you own none. Your Android tablet covers Android only. |
| #286 export/import and CI | No | A public repo gets free macOS runners, and an unsigned simulator build needs no Apple account. **Get DR Games permission before CI uploads an APK**: on this public repo, a workflow artifact [can be downloaded by anyone with read access](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/download-workflow-artifacts), meaning any signed-in GitHub user. The same applies to release attachments. Without permission, compile without uploading, which means changing #286's "producing an `.apk` artifact" criterion. |
| TestFlight / App Store (no issue yet) | Paid account, signing, permission | Deferred: no budget or sponsor for the paid account. Consider opening an issue for it. |

**Proceeds meanwhile:** Android emulator work and Windows MAUI debugging (`net10.0-windows10.0.19041.0`, listed as optional in #284). The Windows build uses a different web view, so it will not catch iOS-only layout or touch bugs.

**If you have no local Mac when #284 is otherwise done (undecided, your choice):** one option is to merge the Android/Windows work and move the iOS Simulator criterion and the WKWebView check to a follow-up issue; another is to amend the criterion (for example, run the Simulator on a cloud Mac with the network on, and verify offline use elsewhere).

---

## 2. Decisions

| # | Decision | Recommended default | Cost | Needed by |
|---|---|---|---|---|
| 1 | Mac | You own none. Borrow one for #284 when iOS work resumes. Use GitHub Actions to compile. A cloud Mac can build and run the Simulator but likely cannot meet #284's "network disabled" check unless you amend it. Buy a Mac mini only if you commit to shipping and maintaining iOS. | Own: 0. CI: 0 (public repo). Rental: varies. Mac mini M6: from [USD 899](https://www.apple.com/newsroom/2026/09/the-new-mac-mini-and-mac-studio-are-available-today/). | #284 |
| 2 | Bundle ID (permanent once uploaded) | `com.<a-domain-or-name-you-control>.dungeon2d6`. Avoid a segment starting with a digit, so the same ID works on Android. | 0 | #284 |
| 3 | Devices | iPad only (the epic puts phone layouts out of scope). Minimum iOS 16.4, the floor for .NET 10 MAUI Blazor apps ([section 3](#3-versions-required-net-10)). | 0 | #284 |
| 4 | Apple membership | Deferred: no budget or sponsor (2026-11-28). If funded: individual, enrolled once the app works in the simulator. Your personal legal name is [shown as the seller](https://developer.apple.com/programs/enroll/). | USD 99/year, local pricing varies | Before TestFlight |
| 5 | Physical iPad | Deferred with iOS. Then borrow one to check touch (#285), and get one before any public iOS release. | Not priced here | When iOS work resumes |
| 6 | Distribution | Android first; iOS distribution deferred (coordinator's reading of the suggestion put to Frank to finish Android first; see [section 1](#1-summary)). If funded: TestFlight first, App Store later if you want a public listing. | Included in membership | Before iOS release |
| 7 | App name, icon, content | Do not publish under "2D6 Dungeon" until DR Games agrees in writing. | Unknown (their terms) | Before any distribution |

---

## 3. Versions required (.NET 10)

| Item | Required version | Source |
|---|---|---|
| .NET SDK | 10.0.404 | [dotnet/macios 27.2 release](https://github.com/dotnet/macios/releases/tag/dotnet-10.0.1xx-xcode27.2.10000) (2026-11-10) |
| iOS workload | 27.2.10000 (workload set 10.0.404) | same |
| Xcode | 27.2 exactly | same |
| macOS | 26.6 or later | same, and [Xcode system requirements](https://developer.apple.com/xcode/system-requirements/) |
| Mac hardware | Apple silicon only; Xcode 27 does not run on Intel | [Xcode 27 release notes](https://developer.apple.com/documentation/xcode-release-notes/xcode-27-release-notes) |
| Visual Studio (Windows) | VS 2026, latest update (18.11 or later) | [user report](https://github.com/dotnet/docs-maui/issues/3593) **(unverified)** |
| Minimum iOS / iPadOS the app can target | 16.4 | [Supported platforms for .NET MAUI](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms?view=net-maui-10.0), .NET MAUI Blazor requirements |

Your Windows PC already reports SDK 10.0.404, the `ios` workload 27.2.10000 and Visual Studio 18.11.12402.416 (checked with `dotnet --version` and `dotnet workload list`). Nothing to install there today.

Rules to remember:

1. Each iOS workload requires one specific Xcode version ([Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/ios/troubleshooting/xcode-requirement)). Updating Visual Studio or workloads on Windows can force an Xcode update on the Mac.
2. Turn off automatic Xcode updates on the Mac (same source).
3. Apple's upload rules ([upcoming requirements](https://developer.apple.com/news/upcoming-requirements/), [submitting](https://developer.apple.com/app-store/submitting/)):
   - Now: Xcode 26 / iOS 26 SDK or later, targeting iOS 13 or later.
   - **From April 2027:** iOS 27 SDK (Xcode 27) or later, targeting iOS 15 or later. Start on Xcode 27.

   The iOS versions in these two rules are Apple's store-wide floors, not this app's minimum. A .NET 10 MAUI Blazor app needs [iOS 16.4 or later](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms?view=net-maui-10.0), which already satisfies both. In #284, set the iOS `SupportedOSPlatformVersion` to 16.4 or higher.
4. **For whoever does #284:** apps built with Xcode 27 must use the UIKit scene lifecycle or they crash at launch on iOS 27. Use .NET MAUI 10.0.110 or later and confirm `Platforms/iOS` has `SceneDelegate.cs` and `UIApplicationSceneManifest` in `Info.plist` ([migration guide](https://learn.microsoft.com/en-us/dotnet/maui/ios/uikit-scene-lifecycle?view=net-maui-10.0)).

---

## 4. Get access to a Mac

Apple's build tools run only on macOS. Windows alone cannot produce a runnable iOS app with Visual Studio 2026.

### What works from Windows

| Goal | Without any Mac | With a Mac paired to Visual Studio |
|---|---|---|
| Write C# and Razor | Yes | Yes |
| Build a runnable iOS app | No (use CI) | Yes |
| iOS Simulator | No | Yes, can be [shown on Windows](https://learn.microsoft.com/en-us/dotnet/maui/ios/remote-simulator?view=net-maui-10.0) |
| Debug on an iPad | No in VS 2026 | Yes, iPad connected to the Mac |
| Publish an `.ipa` | No (use CI) | Yes |

[Hot Restart](https://learn.microsoft.com/en-us/dotnet/maui/ios/hot-restart?view=net-maui-10.0) (deploy to a USB-connected iPad with no Mac) is **not supported in Visual Studio 2026**. It remains in Visual Studio 2022 17.14, needs the paid program, and only does debug builds. Not recommended here; whether VS 2022 can build a .NET 10 app this way is **(unverified)**.

### Option A: Your own (or a new, or borrowed) Mac

1. Update macOS to 26.6 or later.
2. Install Xcode 27.2 from the Mac App Store or [Apple Developer Downloads](https://developer.apple.com/download/all/) (free Apple Account). The App Store offers the latest version, so confirm it is 27.2.
3. Open Xcode once, accept the licence, and install the iOS platform/simulator runtime when asked.
4. Disable automatic Xcode updates.
5. Choose how to work: Pair to Mac (Option B, recommended since you live in Windows), or directly on the Mac (step 6).
6. Direct on the Mac: install the .NET SDK 10.0.404. There is no `global.json` at the repo root (only `src/global.json`, found only when you run from `src` or below), so commands run from the root use the newest installed SDK. Confirm `dotnet --version` shows 10.0.404 where you run these:
   ```bash
   dotnet --version
   sudo dotnet workload install maui --version 10.0.404
   dotnet build src/2d6-dungeon.Mobile -f net10.0-ios -t:Run
   ```
   The project path is the one planned in #284. The commands are **(unverified)** for this project.

### Option B: Pair to Mac from Windows

Source: [Pair to Mac](https://learn.microsoft.com/en-us/dotnet/maui/ios/pair-to-mac?view=net-maui-10.0). The article still describes Visual Studio 2022, so menu names may differ in 2026.

1. Do Option A steps 1 to 4.
2. On the Mac: System Settings > General > Sharing > turn on **Remote Login**, allow your user, and allow full disk access for remote users.
3. Put the Mac and PC on the same network.
4. In Visual Studio: Tools > iOS > Pair to Mac. Select the Mac (or **Add Mac** by IP address) and sign in with the Mac account username.
5. Let Visual Studio install what it needs on the Mac. It cannot install Xcode.
6. Pick an iOS simulator in the debug target list and run.
7. The article also asks for Mono and, on Apple silicon, Rosetta. This may be outdated **(unverified)**; install only if pairing asks or fails.

Known risk: with Xcode 27.2, there is an [open report](https://github.com/dotnet/docs-maui/issues/3614) (2026-11-20) of the simulator not launching from Visual Studio 18.x. Nothing shows that a Visual Studio update fixes it, and your PC is already on 18.11.12402.416. If it happens, run the Simulator on the Mac; the reporter imported the built app into Xcode's Device Hub by hand.

### Option C: GitHub Actions macOS runners

Good for compile checks and signed builds. You cannot interactively debug on them.

- Standard runners, including macOS, are [free for public repositories](https://docs.github.com/en/actions/reference/runners/github-hosted-runners); this repo is public. The Free plan allows [5 concurrent macOS jobs](https://docs.github.com/en/actions/reference/limits).
- Nothing for you to set up until #286.

Notes for #286:

1. `macos-latest` / `macos-26` currently offers [Xcode up to 26.6](https://github.com/actions/runner-images/blob/main/images/macos/macos-26-arm64-Readme.md), which does **not** match the 27.2 workload.
2. Use `runs-on: xcode-27`. That [image](https://github.com/actions/runner-images/blob/main/images/macos/xcode-27-arm64-Readme.md) includes Xcode 27.2 but defaults to 27.1, so select it: `sudo xcode-select -s /Applications/Xcode_27.2.app`. The image was [announced as a public preview](https://github.com/actions/runner-images/issues/14404); general availability is not confirmed.
3. Install SDK 10.0.404 and pin the workload with `--version 10.0.404`.
4. Pin the SDK. `global.json` is searched from the working directory upward, and the repo root has none, so a build run from the root takes the newest SDK. Either add a root `global.json`, or set `working-directory: src` **and** change `src/global.json` from `rollForward: latestMajor` to `latestFeature`. Check `dotnet --version` in the job.
5. Unsigned compile check: `dotnet build <mobile project> -f net10.0-ios -p:RuntimeIdentifier=iossimulator-arm64` **(unverified)**.
6. The current `.github/workflows/build-dotnet.yml` builds the whole solution on Ubuntu. Adding the iOS-targeting project to that solution will likely break it **(unverified)**; handle this in #284.
7. Do not upload the APK as an artifact until DR Games has agreed (see the #286 row in [section 1](#1-summary)).

### Option D: Cloud Mac

It can build and run the Simulator. It likely **cannot** meet #284's "network disabled" criterion, because disconnecting its network ends your session. Use a local or borrowed Mac for that, or amend the criterion.


1. Pick a provider, for example [AWS EC2 Mac](https://aws.amazon.com/ec2/dedicated-hosts/pricing/) (24-hour minimum billing), [MacStadium](https://macstadium.com/), [Scaleway](https://www.scaleway.com/) or [MacinCloud](https://www.macincloud.com/). Check current prices on their sites; third-party comparisons suggest very roughly USD 25 to 170 per month for monthly plans and about USD 1.23/hour on AWS **(unverified)**.
2. Require: Apple silicon, macOS 26.6+, Xcode 27.2, administrator access, screen sharing and SSH.
3. Follow Option A, or Pair to Mac using its IP address over a VPN. Pairing across the internet is **(unverified)**. Do not leave SSH open to the world.
4. You cannot plug an iPad into it. Getting builds onto the iPad through TestFlight needs the paid program, signing and DR Games permission.

---

## 5. Apple account

| | Free Apple Account | Apple Developer Program |
|---|---|---|
| Price | 0 | [USD 99/year](https://developer.apple.com/programs/enroll/) |
| Xcode and Simulator | Yes | Yes |
| Your own device | Yes, through Xcode "Personal Team"; profiles expire after **7 days**; up to 3 devices and 3 apps per device | Yes; up to [100 devices per product family per year](https://developer.apple.com/help/account/devices/devices-overview/) |
| TestFlight, App Store, Ad Hoc | No | Yes |
| App Store Connect API key | No | Yes |

Source for tiers and free limits: [compare memberships](https://developer.apple.com/support/compare-memberships/).

Microsoft's docs say Visual Studio device deployment [requires the paid program](https://learn.microsoft.com/en-us/dotnet/maui/ios/device-provisioning/?view=net-maui-10.0). Using a free Personal Team with a MAUI app is **(unverified)**; do not plan on it. The Simulator needs no paid account.

### Enrol (individual)

Source: [enrollment](https://developer.apple.com/programs/enroll/), [enrollment support](https://developer.apple.com/support/enrollment/).

1. Create or reuse an Apple Account and turn on two-factor authentication.
2. Enrol on the web or in the Apple Developer app (iPhone, iPad or Mac).
3. Use your exact legal name and your own payment card. A mismatch delays approval and may trigger a photo ID request.
4. Accept the licence agreement and pay.
5. If there is no confirmation 24 hours after purchase, contact Apple Developer Support. Apple publishes no guaranteed processing time, so start **two to four weeks before** you want TestFlight (my buffer, not Apple's).

Enrolling as an organization additionally needs a legal entity, a D-U-N-S number, a work email on its domain and a public website, and takes longer.

---

## 6. Testing: Simulator and device

| | iOS Simulator | Physical iPad |
|---|---|---|
| Needs | Mac | Mac or TestFlight, plus signing |
| Good for | Layout at iPad sizes, game loop, safe areas | Touch feel, performance, real offline use, Release/AOT behaviour |
| Cost | 0 | The device |

Steps:

1. **(Deferred with iOS) Only if you can borrow an iPad (you own none):** try touch behaviour for #285 by opening the web app in iPad Safari. The Aspire launch profiles bind to `localhost`, so run it with docker compose (web app on port 8080, `http://<PC-IP>:8080`) or change the binding to your LAN. Both are **untested** from an iPad; Windows Firewall may need to allow the port. It is a preview, not a test of the native app.
2. **#284:** run on an iPad simulator. The Simulator has no airplane mode of its own and uses the Mac's network **(unverified)**, so the "network disabled" check means disconnecting the Mac. That needs a local or borrowed Mac. An iPad in airplane mode is a good extra test but does not satisfy a Simulator criterion unless you amend it.
3. **First device run:** connect the iPad to the Mac and start pairing (the [Developer Mode](https://developer.apple.com/documentation/xcode/enabling-developer-mode-on-a-device) switch appears only after that). Then Settings > Privacy & Security > Developer Mode > on > **Restart**. After the restart, swipe up, tap **Enable** and enter your passcode.
4. **Before release:** test a Release build on a real iPad. Apple [expects on-device testing](https://developer.apple.com/app-store/review/guidelines/) (guideline 2.1).

---

## 7. Signing

You need this for devices and distribution, not for the Simulator.

| Piece | What it is |
|---|---|
| Certificate | Identifies you. **Apple Development** for testing, **Apple Distribution** for TestFlight, App Store and Ad Hoc. Its private key lives only where it was created; back it up. |
| App ID | Your bundle ID registered with Apple. Use an explicit one. |
| Provisioning profile | Ties certificate, App ID and (for development and Ad Hoc) specific devices together. Types: Development, Ad Hoc, App Store. |
| App Store Connect API key | A `.p8` file plus Key ID and Issuer ID, used by tools and CI instead of your password. |

### First: protect the repository

Before creating any key or certificate, add these to `.gitignore` and commit that change (today only `*.pfx` is covered):

```gitignore
*.p12
*.p8
*.mobileprovision
*.key
*.cer
*.pem
*.csr
*.keystore
```

Still keep the files in a folder outside the repository.

### Development on an iPad (automatic)

Source: [automatic provisioning](https://learn.microsoft.com/en-us/dotnet/maui/ios/device-provisioning/automatic-provisioning?view=net-maui-10.0).

1. Accept all pending agreements in your developer account and App Store Connect.
2. Create an API key (below), then add your Apple account to Visual Studio with it (Tools > Options > Xamarin > Apple Accounts).
3. Project Properties > iOS > Bundle Signing > **Automatic Provisioning** > select your team.
4. Connect the iPad to the Mac and run.

### API key

Sources: [App Store Connect API](https://developer.apple.com/help/app-store-connect/get-started/app-store-connect-api/), [creating API keys](https://developer.apple.com/documentation/appstoreconnectapi/creating-api-keys-for-app-store-connect-api), [Apple account management in Visual Studio](https://learn.microsoft.com/en-us/dotnet/maui/ios/apple-account-management?view=net-maui-10.0).

1. App Store Connect > Users and Access > Integrations > **Request Access** (Account Holder only; first time).
2. **Team Keys** > Generate API Key, role **Admin**. Visual Studio supports only team keys, and needs Admin to register bundle IDs and create provisioning profiles. A separate lower-role key for CI uploads only may work **(unverified)**.
3. Download the `.p8` immediately (it can be downloaded only once) and record Key ID and Issuer ID.
4. Store it in a password manager, outside the repository. Revoke it if exposed.

### Distribution (manual, needed for CI)

Source: [publish for App Store](https://learn.microsoft.com/en-us/dotnet/maui/ios/deployment/publish-app-store?view=net-maui-10.0).

1. Create an **Apple Distribution** certificate (Visual Studio account dialog, Xcode, or the no-Mac route below).
2. Register the App ID under Certificates, Identifiers & Profiles > Identifiers.
3. Create an **App Store** provisioning profile for that App ID and certificate, and note its name.
4. Export the certificate with its private key as a password-protected `.p12`.

No-Mac route using the OpenSSL bundled with Git for Windows **(unverified, standard procedure)**. Run in a private folder outside the repo:

```powershell
$openssl = "C:\Program Files\Git\usr\bin\openssl.exe"
& $openssl genrsa -out ios_dist.key 2048
& $openssl req -new -key ios_dist.key -out ios_dist.csr -subj "/CN=Your Name"
# Upload ios_dist.csr to Apple (new Apple Distribution certificate), download distribution.cer here
& $openssl x509 -inform DER -in distribution.cer -out ios_dist.pem
& $openssl pkcs12 -export -inkey ios_dist.key -in ios_dist.pem -out ios_dist.p12
```

If the macOS import later rejects the password, re-run the last command with `-legacy`.

### Which distribution method

Deferred: every method in this table needs the paid program, so for now you cannot share an installable iOS package through any of them.

| Method | Who can install | Limits | Review | Use it for |
|---|---|---|---|---|
| [TestFlight](https://developer.apple.com/help/app-store-connect/test-a-beta-version/testflight-overview/) internal | Up to 100 users of your App Store Connect team | Builds last 90 days | Not normally reviewed **(unverified)** | You and close collaborators. **Start here.** |
| TestFlight external | Up to 10,000, by email or public link | Builds last 90 days | First build goes to App Review | Community beta |
| App Store | Anyone | Full store listing | Every submission | Public release |
| [Ad Hoc](https://developer.apple.com/help/account/provisioning-profiles/create-an-ad-hoc-provisioning-profile/) | Registered devices only | 100 per device family per year; needs each device ID | None | A few specific devices without TestFlight |

Do not expect the equivalent of an APK on GitHub Releases: an `.ipa` posted there will not simply install on other people's iPads. Plan on the methods above (EU alternative distribution was not checked).

### First TestFlight upload

1. Create the app record in App Store Connect (name, bundle ID, SKU).
2. Publish a Release build. Raise `ApplicationVersion` for every upload. From Windows, pair to the Mac and follow [publish from the command line](https://learn.microsoft.com/en-us/dotnet/maui/ios/deployment/publish-cli?view=net-maui-10.0).
   - That article's examples use `net8.0-ios`; use `net10.0-ios`.
   - With Visual Studio 2026, `_DotNetRootRemoteDirectory` is `/Users/<mac-user>/Library/Caches/maui/PairToMac/SDKs/dotnet/`.
3. Upload the `.ipa` from Visual Studio, or with [Transporter](https://apps.apple.com/us/app/transporter/id1450874784?mt=12) on a Mac. Create an [app-specific password](https://support.apple.com/HT204397) first; both ask for it ([Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/maui/ios/deployment/publish-app-store?view=net-maui-10.0)).
4. Answer the export compliance question, then add yourself to an [internal testing group](https://developer.apple.com/help/app-store-connect/test-a-beta-version/add-internal-testers/).
5. Install the TestFlight app on the iPad and accept the invitation.

---

## 8. CI secrets for GitHub Actions

Only needed once CI signs builds. #286's compile check needs none.

**Never commit** certificates, `.p12`, `.p8`, `.mobileprovision` files, keys or passwords, and never paste them into issues, `.squad/` files or AI chats. This repository is public; do the [`.gitignore` step](#first-protect-the-repository) first.

| Secret name (suggested) | Content |
|---|---|
| `BUILD_CERTIFICATE_BASE64` | Base64 of the `.p12` |
| `P12_PASSWORD` | Its password |
| `BUILD_PROVISION_PROFILE_BASE64` | Base64 of the App Store profile |
| `KEYCHAIN_PASSWORD` | New random string for the runner's temporary keychain |
| `APPSTORE_API_KEY_ID` | Key ID |
| `APPSTORE_API_ISSUER_ID` | Issuer ID |
| `APPSTORE_API_PRIVATE_KEY` | Contents of the `.p8` |

The first four follow [GitHub's Xcode signing guide](https://docs.github.com/en/actions/how-tos/deploy/deploy-to-third-party-platforms/sign-xcode-applications).

1. In GitHub: Settings > Environments > create `ios-release`, add yourself as required reviewer, and limit it to release tags or `main`.
2. Set secrets from PowerShell, so values never enter a file in the repo:
   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\private\ios_dist.p12")) |
     gh secret set BUILD_CERTIFICATE_BASE64 --env ios-release

   Get-Content -Raw "C:\private\AuthKey.p8" |
     gh secret set APPSTORE_API_PRIVATE_KEY --env ios-release

   gh secret set P12_PASSWORD --env ios-release   # prompts for the value
   ```
3. Keep signing out of pull request jobs. GitHub does [not pass secrets to workflows from forks](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets).
4. In the workflow, decode files into `$RUNNER_TEMP`, never print them, and never upload them as artifacts.
5. Note expiry dates (certificate, profile, membership) and renew ahead of time.
6. If anything leaks: revoke it at Apple first, then clean up.

---

## 9. App Store considerations for this app

### Content and licence (confirm first)

The README says the app is made "with creator's approval". I have not seen that approval, so I cannot say what it covers.

What the [2D6 third-party licence](https://drgames.co.uk/2d6-3rd-party-licence/) says:

- Free or commercial material based on, or declaring compatibility with, 2D6 Dungeon may be published without express permission if you follow its terms.
- Art and text from their books may not be reused or translated without explicit permission. Names of creatures, locations and entities of the game world may be used.
- Mechanics and rules "may be referenced freely but not duplicated".
- Only the DR Games logo and the regular 2D6 Dungeon logo need explicit permission. The 2D6 Dungeon Compatibility Logo is allowed and optional.
- Do not suggest the product is official, endorsed or sponsored.
- This statement must be in the product's legal text or credits **and** on the website or storefront:
  > [Product name] is an independent production by [Author or Publisher] and is not affiliated with DR Games or Toby Lancaster. It is published under the 2D6 Dungeon Third Party License.
- This line must be legibly included in the product **and** on the storefront:
  > 2D6 Dungeon is copyright of DR Games and Toby Lancaster.
- Questions go to toby@drgames.co.uk.

The page also has further terms (legal, content standards, no NFTs); read it in full. It speaks of content and publications and does not mention apps or software, so do not assume it covers this app.

The app carries game content (roll tables, reference data, documentation) and an offline build ships all of it inside the package. Whether that goes beyond the public licence depends on your approval. Apple requires that you [own or have licensed](https://developer.apple.com/app-store/review/guidelines/) such content (guideline 5.2.1), and not use another party's product name or brand without approval (4.1(c)).

Steps:

1. Find your existing approval in writing.
2. Ask DR Games (toby@drgames.co.uk) to confirm in writing:
   - [ ] Distribution in an app: TestFlight, App Store, Google Play, GitHub APK (releases and workflow artifacts).
   - [ ] Bundling the tables, rules text, data and any artwork offline.
   - [ ] Use of the name "2D6 Dungeon" and of logos, in the app name, icon and listing.
   - [ ] Free or paid, donations, territories.
   - [ ] Required credit wording, and what happens if permission is withdrawn.
3. Keep the reply; App Review may ask for it.
4. List where each image and text in the app came from, including third-party assets.

### Store requirements

| Item | Action |
|---|---|
| Privacy policy | A public URL, also linked inside the app (guideline 5.1.1(i)), even if you collect nothing. |
| Privacy labels | Declare data collection in App Store Connect. |
| Privacy manifest | MAUI iOS apps need `PrivacyInfo.xcprivacy` with required-reason entries ([guide](https://learn.microsoft.com/en-us/dotnet/maui/ios/privacy-manifest?view=net-maui-10.0)). |
| Export compliance | Answer the [encryption questions](https://developer.apple.com/help/app-store-connect/manage-app-information/overview-of-export-compliance/). |
| Age rating | Complete the questionnaire (fantasy combat). |
| EU trader status | Declare it ([DSA](https://developer.apple.com/help/app-store-connect/manage-compliance-information/manage-european-union-digital-services-act-trader-requirements/)). If you are a trader, your address, phone and email are shown publicly in the EU. |
| Screenshots | iPad apps need at least one [13-inch screenshot](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications/). |
| Support URL, description | Prepare before submission. |
| Quality | No placeholders or crashes (2.1). It must feel like an app, not a repackaged website (4.2): offline play, touch support and save export help. |

---

## Unverified items

Check these before relying on them.

1. What your DR Games approval covers, and whether the public licence applies to an app (the page does not mention apps or software).
2. Visual Studio 18.11 or later being required for the remote simulator with Xcode 27 (user report), and whether the simulator works reliably from Windows with Xcode 27.2.
3. Pair to Mac menu names in VS 2026, whether Mono and Rosetta are still needed, and pairing with a cloud Mac.
4. All `dotnet` build commands for this project (it does not exist yet); the effect on the Ubuntu workflow.
5. Free Personal Team deployment of a MAUI app; Hot Restart with .NET 10.
6. Cloud Mac prices.
7. The OpenSSL certificate route, whether a role below Admin works for a CI upload-only key, and whether internal TestFlight builds skip review.
8. Simulator networking behaviour (the basis for the cloud Mac limitation).
9. Reaching the web app from iPad Safari.
10. General availability of the `xcode-27` runner image. Images change often, so re-check versions when #286 starts.

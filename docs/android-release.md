# Android release builds

The **Build Android APK** workflow (`.github/workflows/build-android-apk.yml`) builds the app. Players follow [android-install.md](android-install.md).

| Trigger | What happens |
|---|---|
| Pull request | Compile check only. No secrets, no APK kept. |
| Pushed `v*` tag, or a published GitHub Release | Release APK signed with your key, kept on the run and attached to the GitHub Release (created if there is none). Fails if a signing secret is missing. |
| Manual run | Release APK kept on the run, never attached. Without any signing secret it is a `TEST-ONLY-debug-signed` APK, kept 7 days. With only some of the secrets, the run fails. |

The manual **Run workflow** button appears only once the workflow file is on the default branch (`main`).

## Create the signing key (once)

Android installs an update only over an app signed with the same key. **If you lose the keystore or its password, every player has to uninstall before the next version, which erases their saves.** Keep a copy of both in a password manager or another safe place outside this repository. Do not share them.

These commands are for PowerShell. `keytool` comes with any JDK; if it is not found, use its full path, for example `& "C:\Program Files\Microsoft\jdk-<version>\bin\keytool.exe"`.

```powershell
keytool -genkeypair -v -keystore "$HOME\2d6-dungeon-release.keystore" -storetype PKCS12 -alias dungeon2d6 -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=2D6 Dungeon"
```

`keytool` asks for a password twice. Do not add it to the command: that would leave it in your command history. The same password protects the keystore and the key.

## Add the three secrets

Sign in with `gh auth login` as a user who can manage the repository's secrets, then run:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\2d6-dungeon-release.keystore")) | gh secret set ANDROID_KEYSTORE_BASE64 --repo fboucher/2d6-dungeon-app

gh secret set ANDROID_KEYSTORE_ALIAS --repo fboucher/2d6-dungeon-app --body dungeon2d6

gh secret set ANDROID_KEYSTORE_PASSWORD --repo fboucher/2d6-dungeon-app
```

The last command asks for the password without showing it. Neither the keystore text nor the password is written to a file or to your command history.

In bash, the first command is `base64 -w0 ~/2d6-dungeon-release.keystore | gh secret set ANDROID_KEYSTORE_BASE64 --repo fboucher/2d6-dungeon-app`.

Check the names with `gh secret list --repo fboucher/2d6-dungeon-app`.

## Publish a version

1. Set `<Version>` in `src/2d6-dungeon.Mobile/2d6-dungeon.Mobile.csproj` (and in the web client project, which carries the same number). It must be higher than the last released version.
2. Merge, then tag that commit `v<Version>`, for example `v0.7.1`. The workflow fails if the tag and `<Version>` differ.

The version name is `<Version>`. The Android version code is `major * 10000 + minor * 100 + patch` (0.6.5 is 605), so keep minor and patch below 100.

**A `v*` tag also publishes the Docker images.** `publish-docker-images.yml` runs on every pushed tag and moves `latest`, whatever branch the tagged commit is on. If you publish a release in the GitHub web page with a new tag, that workflow runs twice (tag push and release published), as it did before. The APK workflow also runs on `release: published`, because creating a release with a new tag does not always fire the tag push. If both fire, the second run replaces the same APK on the release.

## Check the signature of an APK

`apksigner` is in the Android SDK's `build-tools` folder:

```powershell
apksigner verify --print-certs 2d6-dungeon-v0.7.1.apk
keytool -list -v -keystore "$HOME\2d6-dungeon-release.keystore" -alias dungeon2d6
```

The SHA-256 digest of the first must equal the SHA256 fingerprint of the second (the second shows it in capitals with colons).

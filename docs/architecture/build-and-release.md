# Build and release

The GitHub Actions workflows that build, test and ship the app, by the event that starts them. The team-automation workflows (`squad-*`, `sync-squad-labels`) are left out.

## What runs when

A table reads better than a diagram here.

| Workflow | Pull request | Push to `main` | Tag push | Release published | Manual | Does |
|---|---|---|---|---|---|---|
| `build-dotnet.yml` | into `main` only | yes | | | | Restore, build and test `src/2d6-dungeon-web.slnf` |
| `content-parity.yml` | any base | yes (and `epic/**`) | | | yes | Loads the SQL into MySQL 8.0 and compares it row by row with the embedded reader |
| `build-android-apk.yml` | any base: compile check | | `v*`: Release APK, attached to the GitHub Release | | yes: Release APK on the run | Android build with the MAUI workload |
| `publish-docker-images.yml` | | | any tag | yes | yes, for a given tag | Builds and pushes the three Docker Hub images |
| `cleanup-dev-files.yml` | | yes | | | | Removes `.squad`, `.squad-templates`, `.copilot` from `main` |

`build-dotnet.yml` only triggers for `main`, so pull requests into `v-next` get the parity and Android checks but not the .NET test run.

## What a release produces

```mermaid
flowchart TB
    tag(["git push of tag vX.Y.Z"])

    subgraph docker["publish-docker-images.yml"]
        dbImg["2d6-dungeon-database<br/>mysql:8.0 + database/scripts<br/>+ database/upgrade<br/>amd64, arm64"]
        dabImg["2d6-dungeon-dab<br/>Data API Builder + dab-config.json<br/>amd64"]
        webImg["2d6-dungeon-app<br/>web client, built from src/<br/>amd64, arm64"]
    end

    subgraph android["build-android-apk.yml"]
        build["dotnet publish -f net10.0-android<br/>-c Release, APK format"]
        sign{"Signing secrets?"}
        signed["Release-signed APK<br/>run artifact, 90 days"]
        debug["Debug-signed APK<br/>TEST-ONLY, 7 days"]
        attach["Attach APK to the<br/>GitHub Release (created if missing)"]
        build --> sign
        sign -->|"all set"| signed --> attach
        sign -->|"none set"| debug
    end

    hub[("Docker Hub<br/>:vX.Y.Z and :latest")]
    gh[("GitHub Release vX.Y.Z")]

    tag --> docker
    tag --> android
    dbImg --> hub
    dabImg --> hub
    webImg --> hub
    attach --> gh
```

Signing and versioning of the APK: [android-release.md](../android-release.md). Installing it: [android-install.md](../android-install.md).

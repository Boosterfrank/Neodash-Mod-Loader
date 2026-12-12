# Building Neodash Mod Loader

Use Windows x64 with Git, PowerShell 7.2 or newer and the **.NET SDK 11.0.101** pinned in [global.json](../global.json). The app uses WinUI 3 and C# 15. Run these commands from the repository root.

```powershell
git clone https://github.com/Boosterfrank/Neodash-Mod-Loader.git
cd Neodash-Mod-Loader
./eng/Verify.ps1
```

[Verification](../eng/Verify.ps1) restores locked dependencies, rebuilds with warnings as errors, runs the regression suite, checks coverage and verifies a single self-contained Windows x64 executable. It writes the app to `artifacts/publish/Neodash Mod Loader.exe` and records version, source commit, size and SHA-256 in `artifacts/logs/publish-manifest.json`.

## Working locally

| Task | Command |
| --- | --- |
| Build Debug | `./scripts/build.ps1 --debug` |
| Start the development app | `dotnet run --project src/Neodash.ModLoader/Neodash.ModLoader.csproj -p:Platform=x64` |
| Build and publish Release | `./scripts/build.ps1` |
| Run regression tests | `dotnet test --project tests/Neodash.ModLoader.Integration/Neodash.ModLoader.Integration.csproj -c Release` |
| Run the Debug CI checks | `./eng/Verify.ps1 -Configuration Debug -SkipPublish` |

Develop against a disposable game folder and keep Neodash closed when modifying mods. The normal desktop app uses your Windows account’s real loader preferences. [Tests](../tests/README.md) use isolated game and storage fixtures.

Read the [architecture](architecture.md), [design](../DESIGN.md) and [CI](ci.md) guides before making changes. Preserve [settings](settings-format.md) and [profile](profiles-format.md) compatibility. Add regression tests and run verification before submitting a pull request.

## Portable releases

Set the app project and package manifest versions to `MAJOR.MINOR.PATCH.0`. After verification, run `./eng/PrepareRelease.ps1 -Tag v2.0.0` with the matching tag. It checks the binary against the manifest and prepares `artifacts/release/Neodash-Mod-Loader-win-x64.exe`. The app needs the exact asset name and GitHub’s SHA-256 digest. It updates in place, even if a player renames their local copy.

Run [Portable release](../.github/workflows/release.yml) manually for a build without publication. Pushing a matching stable version tag in the upstream repository builds and verifies the app, creates a draft, checks GitHub’s uploaded asset size and digest, then publishes it as latest. Inspect any failed draft before retrying. Only the portable EXE belongs on the release.

### One-time handoff from 1.4.1

The old client downloads an executable to a temporary path under a random filename. The separate [migration tool](../eng/migration/Bridge) carries the exact verified v2.0.0 EXE, copies it to `%LOCALAPPDATA%\Programs\Neodash Mod Loader\` and opens it. It leaves the old installation, shortcuts, profiles and game files alone. The new app has no reference to this project or the old update endpoints.

The xUnit v3 suite exercises the migration against isolated files. After preparing v2.0.0, build the handoff locally to check the embedded payload under a random filename.

```powershell
./eng/migration/Build-Bridge.ps1
```

For deployment, use the **migration-for-1.4.1** artifact from the same v2.0.0 workflow run that published the portable app.

1. Confirm that GitHub serves the verified v2.0.0 stable EXE. Test it on a clean Windows account.
2. Replace the file behind the existing Dropbox download for `ModLoaderSetup.exe` while keeping the original shared URL. Download through that exact client URL and compare its SHA-256 with the bridge artifact. Check that the download is an EXE and completes within the old client’s timeout.
3. Only after verifying the file, publish the artifact’s plain `2.0.0.0` to `https://neodashweb.pages.dev/ver.txt`. Test the old prompt on an isolated 1.4.1 installation and verify that settings and profiles open.
4. Leave those two files fixed for late migrations. Future updates go through GitHub Releases alone. If the original link can no longer be updated, direct players to the [portable download](user-guide.md#moving-from-141).

## Credits

Project by [Boosterfrank](https://github.com/Boosterfrank). Mod support builds on [RE-UE4SS](https://github.com/UE4SS-RE/RE-UE4SS) and the work of the Neodash modding community. The title bar, portable updater and release checks adapt [Molly](https://github.com/ShadowNineX/Molly) under its [MIT license](../src/Neodash.ModLoader/Core/Updates/Molly-LICENSE.txt). This repository has no separate project license. Third-party dependencies and mods retain their own terms.

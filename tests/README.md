# Regression tests and CI

Run the same application checks as GitHub Actions from a Windows PowerShell 7.2+ terminal with the .NET SDK pinned in `global.json`:

```powershell
./eng/Verify.ps1
```

This restores locked dependencies and rebuilds the x64 solution with warnings treated as errors, runs the regression suite, publishes the self-contained app, and fails if the publish folder contains anything except `Neodash Mod Loader.exe`. Logs and the executable are written under `artifacts/`. Use `./eng/Verify.ps1 -Configuration Debug -SkipPublish` for CI's Debug build and test path.

To run only the tests:

```powershell
dotnet test --project tests/Neodash.ModLoader.Integration/Neodash.ModLoader.Integration.csproj -c Release
```

The xUnit v3 tests run through the native Microsoft Testing Platform runner and each scenario is individually discoverable. They link the actual installer, mod operations, settings, profiles, catalog, version, path, and mod-management source files. Test substitutes keep storage and process checks deterministic. Filesystem scenarios execute their core fixture in a filtered fresh test host, so static settings/profile state cannot leak between random test order or individual filtered runs. Filesystem fixtures stay under `tests/.scratch/`, which the runner validates before deleting; it never installs into your real game or uses your real settings.

`IntegrationTests.cs` lists the discoverable facts. `Scenarios/IntegrationTests.*.cs` contains implementations by feature, `Host/IntegrationTestHost.cs` handles process isolation, and `Host/TestFixtures.cs` contains shared filesystem and assertion helpers. Focused tests are grouped under `Core/`, `Services/`, and `Presentation/`.

## .NET 11 test project

The SDK-style project targets `net11.0-windows` with C# 15, nullable annotations, `OutputType=Exe`, `IsTestProject=true`, and `IsPackable=false`. It uses xUnit v3's `xunit.v3.mtp-v2` package and the native Microsoft Testing Platform runner selected by `global.json`. This follows the [.NET 11 MTP guidance](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test#mtp-mode-of-dotnet-test) and [xUnit v3 project guidance](https://xunit.net/docs/getting-started/v3/getting-started). VSTest adapters and the .NET 8/9 bridge property are not needed for this repository's .NET 11 runner.

Linked production sources are declared by feature in the project file. The existing `AppStorage`, `GameRuntime`, and `ResourceStrings` boundaries are substituted by the isolated host, so tests cannot accidentally write to real application data, inspect a live game, or fetch the production resource URLs. Resource lookup is outside linked-source coverage. These links intentionally test the production implementations without loading WinUI. This is an existing harness boundary, not a claim that .NET prescribes linked-source tests or one mandatory folder layout.

Folder placement does not change test namespaces, test names, discovery, or child-process filters. The complete suite must discover the same cases before and after organization; `eng/Verify.ps1` runs them with coverage and validates the published app.

`ApplicationServicesTests.cs` uses the production `ModEditSession`, `NavigationGuard`, `StartupCoordinator`, and core DI registrations with injected fakes. These tests verify successful and failed saves, retained drafts, discard without I/O, reload and subscription cleanup, Save / Discard / Cancel decisions, corrupt-settings startup, existing-runtime setup detection, and independent window scopes sharing one backend. They do not need filesystem fixtures or process isolation.

`eng/Verify.ps1` restores the pinned Coverlet console tool from `.config/dotnet-tools.json`, instruments the test executable before starting `dotnet test`, and collects core-source coverage across its isolated child hosts. The Cobertura report, detailed JSON, and summary are saved under `artifacts/coverage/latest/`. Tests, substitutes, and generated code are excluded. UI, game-process enumeration, and other production services not linked into the test executable are outside this measured scope; this is not whole-app coverage. An empty report fails validation.

Verification uses xUnit's built-in TRX reporter through native MTP and saves `integration.trx` under `artifacts/test-results/<Configuration>/`. Skipped tests fail the run, and the TRX report must contain a nonempty, completely passing result. No VSTest adapter or additional reporting package is required.

The tests cover install/update/uninstall/restore, configuration and disabled-state preservation, archive and path validation, transaction rollback, profiles, legacy settings JSON, catalog validation, and version ordering. They also pin down cross-package ownership rejection before files change, catalog ownership isolation, stale-backup ownership rejection, partial-uninstall backup invalidation, cancellation before live-file replacement, a game starting between snapshot creation and install/restore/uninstall mutation, installation-specific process matching, invalid nested settings and semantic profile-data preservation, profile reconciliation of missing and disabled mods including package-folder renames, profile-bound mod-state rollback, mods.txt encoding/newline behavior for snapshot restore plus normal enable/uninstall changes, offline UE4SS archive install/rollback/uninstall preservation, and byte-preserving configuration edits (UTF-8 with and without BOM, UTF-16, UTF-32, legacy ANSI, external-edit detection, and rollback).

The runner uses a temporary NTFS junction to prove that linked game folders are rejected. On a restricted shell, run the command with the permission needed to create junctions; the scenario intentionally fails rather than being skipped. The tests do not launch WinUI, download real packages, or test a running game. PAK behavior is unchanged.

UE4SS status regressions cover DLL metadata precedence, startup banners with arbitrary version numbers and prerelease/build labels, UTF-16 logs, missing/stale/locked/malformed logs, bounded reads and truncated headers, and both flat and nested runtime layouts.

UI availability regressions exercise the real catalog and runtime adapters: absent, enabled, disabled, missing tracked, and partially installed packages; missing game folders; removal only for existing tracked runtime files; and log creation/deletion with nested UE4SS log preference. Availability queries must not create recovery directories. XAML bindings and page control states are checked through compilation and source review; these tests do not automate live WinUI interaction.

Native-mod regressions cover DLL and Lua entry-point display, mixed mods, disabled paths, deterministic fallback and unsafe paths. Update cleanup regressions verify removal of obsolete tracked runtime DLLs, preservation of user DLL mods/settings/untracked files, exact rollback on failure or cancellation after cleanup, and distinct backup paths for DLLs sharing a filename. The same xUnit v3 project covers GitHub metadata, redirects, file length, digest checks, cancellation, pending edits and release coordination. The framework package is `xunit.v3.mtp-v2` with the native Microsoft Testing Platform runner.

The migration scenarios in `Scenarios/IntegrationTests.PortableMigration.cs` link the standalone bridge’s copy routine. Separate facts exercise idempotence, preservation of existing files and junction rejection in isolated child processes. After publishing v2.0.0, `eng/migration/Build-Bridge.ps1` also verifies the actual embedded EXE under the random filename used by the old updater. See [development](../docs/development.md) for the manual handoff.

The reusable `.github/workflows/ci.yml` runs Debug and Release checks on Windows Server 2025, including required high/critical audits of direct and transitive packages during restore. `main-ci.yml` handles main pushes and manual runs; `pull-request-ci.yml` handles pull requests and merge queues. Workflow/security linting and the optional GitHub dependency-review job join both build configurations in the stable `CI / Gate` check. GitHub review requires an admin-enabled Dependency graph and `DEPENDENCY_REVIEW_ENABLED=true`; otherwise the job explicitly reports that it is disabled. Failed, cancelled, or skipped required jobs fail the gate. CI uploads test reports, validation logs, coverage, the Release single EXE and the publish manifest. A separate workflow publishes stable GitHub releases. See [CI and build maintenance](../docs/ci.md).

## Regression scenarios

- `ApplicationServicesTests` checks that a failed tab switch can be retried, recovery stays locked and delayed refreshes preserve drafts. `AppUpdateCoordinatorTests` covers explicit save consent and retries after cleanup errors.
- `ModVersionTests` covers large numeric identifiers and malformed versions. `ModLibraryResponseTests` checks Windows folder rules and reserved local package identities.
- `IntegrationTests.Catalog.cs` covers ambiguous folder matches and the historical CustomServer alias. `IntegrationTests.CatalogCache.cs` uses an in-memory HTTP handler and isolated storage to exercise invalid responses, cancellation and offline fallback.
- `IntegrationTests.Operations.cs` restores two versions in both directions, reopens settings and checks that repair uses the matching download and checksum. It also covers older backups without a repair source.
- `IntegrationTests.ProfileSwitch.cs` checks profile changes against real temporary mod folders and a UTF-16 `mods.txt`. It covers a failed profile write, missing mods, a changed game path or selection, a removed target and the game starting during confirmation.

## WinUI smoke checks

Use a disposable copy of a Neodash installation with UE4SS and isolated loader settings. The xUnit v3 service tests cover routing decisions. The following steps exercise the native WinUI controls.

1. Check that My mods, Mod library and Settings appear centered in the title bar. At the smallest window size, check that they stay clear of the caption buttons. Repeat in both themes.
2. Select a filter and click the active tab again. Verify that the filter remains selected. Toggle a mod, switch tabs and choose Cancel. The selected tab, checkbox and draft count should stay intact. Repeat with Discard.
3. Open and cancel New profile, Rename profile, Create Lua mod and Edit configuration. Verify that each form has one parent, accepts focus and can close. The profile, Add mod and bulk menus should open below their buttons.
4. Open Check for updates and close the result. Confirm that the window accepts further input. Do not apply a real update as part of this check.
5. Check that setup and settings recovery cannot be bypassed using title navigation.
6. With a previously loaded library, disconnect from the catalog and refresh. Verify **Cached catalog** appears and the listing remains usable. Reconnect and refresh to check that the cached label clears.

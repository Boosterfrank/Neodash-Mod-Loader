# CI and build maintenance

Windows CI builds and tests the app and verifies its self-contained executable. A separate [release workflow](../.github/workflows/release.yml) publishes stable versions from matching tags.

The workflow structure follows [CheatEngine.SDK](https://github.com/CheatEngineNet/CheatEngine.SDK/tree/main/.github/workflows) and [CheatEngine.Client](https://github.com/CheatEngineNet/CheatEngine.Client/tree/main/.github/workflows), with checks specific to this loader.

## Workflows and required checks

| Workflow or job | Purpose |
| --- | --- |
| `main-ci.yml` | Verify every push to `main`; also supports a manual run. Main runs are not cancelled by newer pushes. |
| `pull-request-ci.yml` | Verify pull requests and merge queue candidates; cancel superseded runs for the same request or queue ref. |
| `ci.yml` → Build and test | Independently restore, rebuild, and test Debug and Release on `windows-2025`. Release also verifies a portable publish. |
| `release.yml` | Verify manually without publishing, or publish from a matching stable version tag in the upstream repository. |
| Workflow and script checks | Parse all `eng/` and `scripts/` PowerShell files, run actionlint, and run offline zizmor security checks. |
| Optional GitHub dependency review | When configured, review dependency changes on pull requests. Required high/critical package auditing runs in both Windows restores regardless of this optional integration. |
| `CI / Gate` | Require all three upstream jobs, including both matrix configurations, to succeed. Failed, cancelled, and skipped required jobs cannot pass. |

Use **CI / Gate** as the required branch-protection check if protection is configured. Workflow edits do not change repository protection settings. Fork pull requests use a read-only token, no inherited secrets, and no persisted checkout credentials. Actions are pinned to full commit hashes. CI does not use dependency or build caches.

GitHub's dependency review requires the repository's Dependency graph feature. A repository admin can enable it under **Settings → Advanced Security → Dependency graph**, then set the Actions repository variable **DEPENDENCY_REVIEW_ENABLED=true**. Without that variable, the optional job reports that the integration is disabled; it does not pretend to run a review. Once enabled, review errors and high/critical findings fail CI. The repository currently has this feature disabled, and push access alone cannot enable it. See [GitHub's setup instructions](https://docs.github.com/en/code-security/how-tos/secure-your-supply-chain/secure-your-dependencies/enable-dependency-graph).

The zizmor configuration disables only `self-repository`: the pinned actionlint release does not support the newer `$/` reference syntax suggested by that audit. All other offline zizmor audits run normally.

## Reproducible builds

`global.json` selects the exact .NET SDK and native Microsoft Testing Platform runner. `Directory.Build.props` shares C# 15, nullable reference checking, implicit usings, and dependency lockfile policy across the app and tests. Both projects are non-packable.

Committed `packages.lock.json` files describe consumed dependencies. `eng/Verify.ps1` restores with `--locked-mode`, so changing a dependency without updating its lockfile fails before compilation. NuGet audits both direct and transitive packages during restore. High/critical vulnerabilities and audit-source errors fail validation independently of GitHub's optional dependency-review service. The policy is shared in `Directory.Build.props`; see [Microsoft's audit documentation](https://learn.microsoft.com/nuget/concepts/auditing-packages). CI builds treat warnings as errors. xUnit's built-in TRX reporter records every test, skipped tests fail, and verification rejects empty or incomplete runs.

Coverlet measures linked production sources in the isolated test harness. Reports exclude tests, substitutes, generated sources, WinUI, and production sources outside that harness. A valid nonempty report is required; no coverage percentage threshold is currently enforced. This is not whole-app coverage.

Release validation checks matching app, assembly, file and manifest versions, exactly one self-contained x64 executable, embedded Git commit, and a SHA-256 manifest. It explicitly disables the project's automatic post-build publish while compiling, then publishes once after tests succeed.

## GitHub Releases

The release workflow verifies the version, commit and hash with `eng/PrepareRelease.ps1`. Its publication job alone has write permission. It checks the tag against the built commit, compares the uploaded asset with the build SHA-256 and size, then publishes the draft and checks the latest release. The v2.0.0 workflow additionally builds a separate migration artifact for the previous loader. See the [handoff procedure](development.md#one-time-handoff-from-141).

## Local verification

Run these commands sequentially from a Windows PowerShell 7.2+ terminal:

```powershell
./eng/VerifyScripts.ps1
./eng/Verify.ps1 -Configuration Debug -SkipPublish
./eng/Verify.ps1
./eng/PrepareRelease.ps1 -Tag v2.0.0
```

Use the tag matching the version under test. CI uploads configuration-specific TRX results, coverage and diagnostics for seven days, including on failure. Successful Release runs retain the single EXE for fourteen days. See `artifacts/logs/publish-manifest.json` for the verified output metadata.

## Updating tools and dependencies

Dependabot checks the dependencies the app consumes, the pinned SDK, and Actions monthly. Minor/patch dependency updates are grouped; major .NET upgrades remain a deliberate migration. This dependency maintenance does not publish the app to NuGet.

When changing a package or SDK pin, update the SDK error message if needed and regenerate the affected lockfiles using the selected SDK:

```powershell
dotnet restore Neodash.ModLoader.slnx -p:Platform=x64 --force-evaluate '-bl:artifacts/logs/update-locks-{}.binlog'
./eng/Verify.ps1
```

Review the lockfile diff and test the release workflow manually before merging distribution changes. SDK updates can change implicit runtime packages as well as direct dependencies. For actionlint updates, change the version and SHA-256 together after checking the upstream release. Keep the workflow action SHAs and their version comments aligned.

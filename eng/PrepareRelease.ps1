#Requires -Version 7.2
param([Parameter(Mandatory)][string] $Tag)

$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$manifest = Get-Content -Raw -LiteralPath (Join-Path $root 'artifacts/logs/publish-manifest.json') | ConvertFrom-Json
$version = [version] $manifest.version
if ($version.Revision -ne 0 -or $Tag -cne "v$($version.ToString(3))") {
    throw "The tag must match the published version ($version) in vMAJOR.MINOR.PATCH form."
}
$commit = git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $commit -cne $manifest.commit) { throw 'The publish manifest is for another commit.' }
$source = Join-Path $root 'artifacts/publish/Neodash Mod Loader.exe'
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($source)
if ($info.ProductName -cne 'Neodash Mod Loader' -or $info.FileVersion -ne $manifest.version -or
    $info.ProductVersion -cne "$($manifest.version)+$commit") { throw 'The release metadata does not match the manifest.' }
$hash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne $manifest.sha256) { throw 'The verified portable executable changed after publication.' }
$release = Join-Path $root 'artifacts/release'
New-Item -ItemType Directory -Force -Path $release | Out-Null
$destination = Join-Path $release 'Neodash-Mod-Loader-win-x64.exe'
Copy-Item -LiteralPath $source -Destination $destination -Force
if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $hash) { throw 'The release copy has changed.' }
if ($env:GITHUB_OUTPUT) {
    "sha256=$hash", "commit=$commit" | Add-Content -LiteralPath $env:GITHUB_OUTPUT
}
Write-Host "Verified $Tag for $commit ($hash)."

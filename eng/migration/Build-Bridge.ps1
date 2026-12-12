[CmdletBinding()]
param([string]$PortablePath = (Join-Path $PSScriptRoot '../../artifacts/publish/Neodash Mod Loader.exe'))
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$portable = (Resolve-Path -LiteralPath $PortablePath).Path
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($portable)
$version = $null
if ($info.ProductName -ne 'Neodash Mod Loader' -or
    -not [Version]::TryParse($info.FileVersion, [ref]$version) -or $version -ne [Version]'2.0.0.0') {
    throw 'The payload must be a Neodash Mod Loader portable release version 2.0.0.0.'
}
$out = Join-Path $root 'artifacts/migration'
$build = Join-Path $out 'bridge-build'
New-Item -ItemType Directory -Force -Path $out, $build | Out-Null
$project = Join-Path $PSScriptRoot 'Bridge/Bridge.csproj'
& dotnet publish $project -c Release -o $build "-p:PortablePath=$portable" -p:RestoreLockedMode=true
if ($LASTEXITCODE -ne 0) { throw 'Bridge publish failed.' }
$bridge = Join-Path $build 'ModLoaderSetup.exe'
# 1.4.1 launches the downloaded bridge with a random name. Verify under that condition.
$download = Join-Path $build ([Guid]::NewGuid().ToString('N') + '.exe')
Copy-Item -LiteralPath $bridge -Destination $download
$process = Start-Process -FilePath $download -ArgumentList @('--verify-payload', ('"' + $portable + '"')) -Wait -PassThru -WindowStyle Hidden
try {
    if ($process.ExitCode -ne 0) { throw 'The embedded portable payload did not match the published executable.' }
} finally {
    $process.Dispose()
}
# Windows can briefly retain the image after the verification process exits.
$destination = Join-Path $out 'ModLoaderSetup.exe'
for ($attempt = 1; ; $attempt++) {
    try {
        [IO.File]::Move($download, $destination, $true)
        break
    } catch [IO.IOException] {
        if ($attempt -ge 10 -or ($_.Exception.HResult -band 0xffff) -notin 32, 33) { throw }
        Start-Sleep -Milliseconds 200
    }
}
[IO.File]::WriteAllText((Join-Path $out 'ver.txt'), $version.ToString(), [Text.UTF8Encoding]::new($false))
Write-Host "Bridge prepared for Neodash Mod Loader $version at $out"

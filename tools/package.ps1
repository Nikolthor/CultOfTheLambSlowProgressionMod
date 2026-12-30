<#
.SYNOPSIS
  Builds a Release of the mod and packs it as a Thunderstore zip in dist/, plus a manual-install zip (Nexus Mods).
.DESCRIPTION
  Checks: the Release DLL must not depend on the private test harness; the manifest version must match the csproj
  <Version>; thunderstore/icon.png must be there.
.EXAMPLE
  pwsh tools/package.ps1
#>
param([string]$Name = 'SlowProgression')
$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot

$modDir = Join-Path $RepoRoot "mods\$Name"
$proj = Join-Path $modDir "$Name.csproj"
if (-not (Test-Path $proj)) { throw "Mod not found: $proj" }

dotnet build $proj -c Release -nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }

$dll = Join-Path $modDir "bin\Release\$Name.dll"
$raw = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($dll))
if ($raw.Contains('cotl.dev.devsafety')) {
    throw 'The Release DLL references the test harness: its BepInDependency must stay under #if DEBUG.'
}

$manifestPath = Join-Path $modDir 'thunderstore\manifest.json'
$manifest = Get-Content -Raw $manifestPath | ConvertFrom-Json
[xml]$csproj = Get-Content -Raw $proj
$version = @($csproj.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
if ($manifest.version_number -ne $version) {
    throw "Versions differ: manifest.json=$($manifest.version_number), csproj=$version"
}
if (-not (Test-Path (Join-Path $modDir 'thunderstore\icon.png'))) { throw 'thunderstore/icon.png (256x256) is missing: Thunderstore will reject the upload.' }

$stage = Join-Path $RepoRoot "dist\stage\$Name"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force $stage | Out-Null
foreach ($f in 'manifest.json', 'README.md', 'CHANGELOG.md', 'icon.png') {
    $p = Join-Path $modDir "thunderstore\$f"
    if (Test-Path $p) { Copy-Item $p $stage }
}
Copy-Item $dll $stage

$zip = Join-Path $RepoRoot "dist\$Name-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Write-Host "Package: $zip"

# Manual install (Nexus Mods): unpacked into the game folder, it puts the plugin into BepInEx/plugins/<Name>/.
$manualStage = Join-Path $RepoRoot "dist\stage\$Name-manual"
if (Test-Path $manualStage) { Remove-Item -Recurse -Force $manualStage }
$pluginDir = Join-Path $manualStage "BepInEx\plugins\$Name"
New-Item -ItemType Directory -Force $pluginDir | Out-Null
Copy-Item $dll $pluginDir
$manualZip = Join-Path $RepoRoot "dist\$Name-$version-manual.zip"
if (Test-Path $manualZip) { Remove-Item $manualZip }
Compress-Archive -Path (Join-Path $manualStage 'BepInEx') -DestinationPath $manualZip
Write-Host "Manual install archive (Nexus Mods): $manualZip"

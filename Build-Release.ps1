# Dare World Radio — Original software by Darko Tadić – Dare
# Copyright (C) 2026 Darko Tadić – Dare
# SPDX-License-Identifier: GPL-3.0-only
# Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

<#
.SYNOPSIS
    Builds and packages Dare World Radio (Installer EXE, Portable ZIP, Small Update ZIP, and SHA256SUMS.txt).
    Supports both Small Updates (lightweight Update.zip + silent Setup.exe + Portable.zip)
    and Major Releases (Setup.exe + Portable.zip + SHA256SUMS.txt).
#>
param(
    [string]$Version = "",
    [switch]$Restore,
    [switch]$SkipAndroidParity
)

$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$versionFile = Join-Path $root "version.json"
if (-not (Test-Path $versionFile)) {
    throw "Missing central version.json at $versionFile"
}
$versionMeta = Get-Content -Path $versionFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = [string]$versionMeta.version
}
if ($Version -ne [string]$versionMeta.version) {
    throw "Requested version '$Version' does not match central version.json '$($versionMeta.version)'."
}

$csproj = Join-Path $root "Source\DareWorldRadio\DareWorldRadio.csproj"
$csprojText = Get-Content -Path $csproj -Raw -Encoding UTF8
if ($csprojText -notmatch "<Version>$([regex]::Escape($Version))</Version>") {
    throw "DareWorldRadio.csproj <Version> does not match version.json ($Version)!"
}
$issPathCheck = Join-Path $root "Installer\DareWorldRadio.iss"
$issText = Get-Content -Path $issPathCheck -Raw -Encoding UTF8
if ($issText -notmatch "#define MyAppVersion `"$([regex]::Escape($Version))`"") {
    throw "DareWorldRadio.iss MyAppVersion does not match version.json ($Version)!"
}
$isWindowsOnlyRelease = $SkipAndroidParity -or ($versionMeta.PSObject.Properties['releasePlatform'] -and [string]$versionMeta.releasePlatform -eq 'windows')
$parentDir = Split-Path -Parent $root
$androidVersionFile = @(
    (Join-Path $parentDir "dare-world-radio-android\version.json"),
    (Join-Path $parentDir "Dare World Radio Android\version.json")
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($androidVersionFile) {
    $androidMeta = Get-Content -Path $androidVersionFile -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($isWindowsOnlyRelease) {
        Write-Host "Windows-only release ($Version): Android remains untouched at $($androidMeta.version) (androidVersionCode=$($androidMeta.androidVersionCode))."
    } else {
        if ([string]$androidMeta.version -ne $Version) {
            throw "VERSION MISMATCH: Windows version.json ($Version) != Android version.json ($($androidMeta.version))! Release aborted."
        }
        Write-Host "Verified unified version parity: Windows == Android == $Version (androidVersionCode=$($androidMeta.androidVersionCode))"
    }
}
$linuxVersionFile = Join-Path $parentDir "dare-world-radio-linux\version.json"
if ((Test-Path $linuxVersionFile) -and (-not $isWindowsOnlyRelease)) {
    $linuxMeta = Get-Content -Path $linuxVersionFile -Raw -Encoding UTF8 | ConvertFrom-Json
    if ([string]$linuxMeta.version -ne $Version) {
        throw "VERSION MISMATCH: Windows version.json ($Version) != Linux version.json ($($linuxMeta.version))! Release aborted."
    }
    Write-Host "Verified unified version parity: Windows == Linux == $Version"
}
$historyFile = Join-Path $root "Catalog\version-history.json"
if (-not (Test-Path $historyFile)) {
    throw "Missing central Catalog\version-history.json!"
}
$historyDoc = Get-Content -Path $historyFile -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not ($historyDoc.releases | Where-Object { $_.version -eq $Version })) {
    throw "Catalog\version-history.json is missing release entry for version $Version! Use Catalog\Add-VersionHistoryEntry.ps1 first."
}
$androidHistoryFile = @(
    (Join-Path $parentDir "dare-world-radio-android\app\src\main\assets\catalog\version-history.json"),
    (Join-Path $parentDir "Dare World Radio Android\app\src\main\assets\catalog\version-history.json")
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($androidHistoryFile -and (-not $isWindowsOnlyRelease)) {
    $hWin = (Get-FileHash -Path $historyFile -Algorithm SHA256).Hash
    $hAnd = (Get-FileHash -Path $androidHistoryFile -Algorithm SHA256).Hash
    if ($hWin -ne $hAnd) {
        throw "VERSION HISTORY MISMATCH: Windows Catalog\version-history.json != Android assets/catalog/version-history.json!"
    }
    Write-Host "Verified central version-history.json parity with Android ($($historyDoc.releases.Count) releases, latest=$($historyDoc.latestVersion))"
} elseif ($isWindowsOnlyRelease) {
    Write-Host "Verified Windows Catalog\version-history.json ($($historyDoc.releases.Count) releases, latest=$($historyDoc.latestVersion); Android untouched)."
}
$linuxHistoryFile = Join-Path $parentDir "dare-world-radio-linux\Database\version-history.json"
if ((Test-Path $linuxHistoryFile) -and (-not $isWindowsOnlyRelease)) {
    $hWin = (Get-FileHash -Path $historyFile -Algorithm SHA256).Hash
    $hLin = (Get-FileHash -Path $linuxHistoryFile -Algorithm SHA256).Hash
    if ($hWin -ne $hLin) {
        throw "VERSION HISTORY MISMATCH: Windows Catalog\version-history.json != Linux Database\version-history.json!"
    }
    Write-Host "Verified central version-history.json parity with Linux ($($historyDoc.releases.Count) releases, latest=$($historyDoc.latestVersion))"
}
$stagingDir = Join-Path $root "Installer\Staging"
$portableDir = Join-Path $root "Dare World Radio Portable"
$installerScript = Join-Path $root "Installer\DareWorldRadio.iss"
$setupExe = Join-Path $root "Installer\Dare World Radio $Version Setup.exe"
$portableZip = Join-Path $root "Dare World Radio $Version Portable.zip"
$smallUpdateZip = Join-Path $root "Dare World Radio $Version Update.zip"
$shaFile = Join-Path $root "SHA256SUMS.txt"

Write-Host "=== Building Dare World Radio $Version (Release, win-x64 self-contained) ==="

# 1. Clean staging directory
if (Test-Path $stagingDir) {
    Remove-Item -Path $stagingDir -Recurse -Force
}
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

$publishArgs = @(
    "publish", $csproj,
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-o", $stagingDir,
    "-p:DebugType=None",
    "-p:DebugSymbols=false",
    "-m:1",
    "/nodeReuse:false"
)
if (-not $Restore) {
    $publishArgs += "--no-restore"
}

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

if (-not (Test-Path (Join-Path $stagingDir "DareWorldRadio.exe"))) {
    throw "Expected DareWorldRadio.exe missing in staging directory."
}

# 2. Prepare Portable edition (preserving any existing user Data folder if present)
Write-Host "=== Preparing Portable Edition ==="
$protectedPortable = @('Data', 'Database', 'Logs', 'Recordings', 'Updates', 'settings.json', 'portable.flag')
if (Test-Path $portableDir) {
    Get-ChildItem -Path $portableDir -Force | Where-Object { $protectedPortable -notcontains $_.Name } | ForEach-Object {
        Remove-Item -Path $_.FullName -Recurse -Force
    }
} else {
    New-Item -ItemType Directory -Path $portableDir -Force | Out-Null
}

Get-ChildItem -Path $stagingDir -Force | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination (Join-Path $portableDir $_.Name) -Recurse -Force
}

# Rename primary executable to Dare World Radio Portable.exe
$portableExe = Join-Path $portableDir "Dare World Radio Portable.exe"
if (Test-Path $portableExe) { Remove-Item $portableExe -Force }
Move-Item -Path (Join-Path $portableDir "DareWorldRadio.exe") -Destination $portableExe -Force
Set-Content -Path (Join-Path $portableDir "portable.flag") -Value "portable" -Encoding ASCII -Force

# Copy Licenses & Documentation into Portable directory
$portableLicenses = Join-Path $portableDir "Licenses"
$portableDocs = Join-Path $portableDir "Documentation"
New-Item -ItemType Directory -Path $portableLicenses -Force | Out-Null
New-Item -ItemType Directory -Path $portableDocs -Force | Out-Null
Copy-Item -Path (Join-Path $root "Installer\Licenses\*") -Destination $portableLicenses -Force
Copy-Item -Path (Join-Path $root "Documentation\Korisnicko_uputstvo.md") -Destination $portableDocs -Force
Copy-Item -Path (Join-Path $root "Documentation\Biblioteke_i_licence.md") -Destination $portableDocs -Force
Copy-Item -Path (Join-Path $root "CHANGELOG.md") -Destination $portableDocs -Force

# 3. Create Portable ZIP (excluding any local user Data/Logs/Recordings)
Write-Host "=== Packaging Portable ZIP ==="
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
$portableTemp = Join-Path $env:TEMP ("DWR_Portable_Pack_" + [Guid]::NewGuid().ToString("N"))
$portableInner = Join-Path $portableTemp "Dare World Radio Portable"
New-Item -ItemType Directory -Path $portableInner -Force | Out-Null
try {
    $excludeFromZip = @('Data', 'Database', 'Logs', 'Recordings', 'Updates', '_update_backup', '_update_staging', 'settings.json')
    Get-ChildItem -Path $portableDir -Force | Where-Object { $excludeFromZip -notcontains $_.Name } | ForEach-Object {
        Copy-Item -Path $_.FullName -Destination (Join-Path $portableInner $_.Name) -Recurse -Force
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($portableTemp, $portableZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
}
finally {
    if (Test-Path $portableTemp) { Remove-Item $portableTemp -Recurse -Force -ErrorAction SilentlyContinue }
}

# 4. Create Lightweight Small-Update Overlay ZIP (app binaries + localizations + docs; skips heavy unchanged runtimes)
Write-Host "=== Packaging Small-Update Overlay ZIP ==="
if (Test-Path $smallUpdateZip) { Remove-Item $smallUpdateZip -Force }
$patchTemp = Join-Path $env:TEMP ("DWR_SmallUpdate_Pack_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $patchTemp -Force | Out-Null
try {
    foreach ($fileName in @('DareWorldRadio.exe', 'DareWorldRadio.dll', 'DareWorldRadio.deps.json', 'DareWorldRadio.runtimeconfig.json')) {
        $src = Join-Path $stagingDir $fileName
        if (Test-Path $src) { Copy-Item -Path $src -Destination (Join-Path $patchTemp $fileName) -Force }
    }
    $stagedAssetsDir = Join-Path $stagingDir "Assets"
    if (Test-Path $stagedAssetsDir) {
        $patchAssets = Join-Path $patchTemp "Assets"
        New-Item -ItemType Directory -Path $patchAssets -Force | Out-Null
        Copy-Item -Path (Join-Path $stagedAssetsDir "*") -Destination $patchAssets -Recurse -Force
    }
    $patchLoc = Join-Path $patchTemp "Resources\Localization"
    New-Item -ItemType Directory -Path $patchLoc -Force | Out-Null
    Copy-Item -Path (Join-Path $stagingDir "Resources\Localization\*.json") -Destination $patchLoc -Force

    $stagedBundledDb = Join-Path $stagingDir "Resources\Database\dare_world_radio.db"
    if (Test-Path $stagedBundledDb) {
        $patchDb = Join-Path $patchTemp "Resources\Database"
        New-Item -ItemType Directory -Path $patchDb -Force | Out-Null
        Copy-Item -Path $stagedBundledDb -Destination (Join-Path $patchDb "dare_world_radio.db") -Force
    }

    $stagedCatalogDir = Join-Path $stagingDir "Resources\Catalog"
    if (Test-Path $stagedCatalogDir) {
        $patchCat = Join-Path $patchTemp "Resources\Catalog"
        New-Item -ItemType Directory -Path $patchCat -Force | Out-Null
        Copy-Item -Path (Join-Path $stagedCatalogDir "*") -Destination $patchCat -Recurse -Force
    }

    $patchDocs = Join-Path $patchTemp "Documentation"
    $patchLic = Join-Path $patchTemp "Licenses"
    New-Item -ItemType Directory -Path $patchDocs -Force | Out-Null
    New-Item -ItemType Directory -Path $patchLic -Force | Out-Null
    Copy-Item -Path (Join-Path $root "Documentation\Korisnicko_uputstvo.md") -Destination $patchDocs -Force
    Copy-Item -Path (Join-Path $root "Documentation\Biblioteke_i_licence.md") -Destination $patchDocs -Force
    Copy-Item -Path (Join-Path $root "CHANGELOG.md") -Destination $patchDocs -Force
    Copy-Item -Path (Join-Path $root "Installer\Licenses\*") -Destination $patchLic -Force

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($patchTemp, $smallUpdateZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
}
finally {
    if (Test-Path $patchTemp) { Remove-Item $patchTemp -Recurse -Force -ErrorAction SilentlyContinue }
}

# 5. Compile Inno Setup Installer (classic first-install wizard + silent auto-update support)
Write-Host "=== Compiling Inno Setup Installer ==="
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "Inno Setup 6 compiler (ISCC.exe) not found."
}

& $iscc $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE"
}
if (-not (Test-Path $setupExe)) {
    throw "Expected installer output not found: $setupExe"
}

# 6. Generate SHA256SUMS.txt and update-manifest.json for strict rate-limit-free updater verification
Write-Host "=== Generating SHA256SUMS.txt and update-manifest.json ==="
$artifacts = @($setupExe, $portableZip, $smallUpdateZip)
$hashes = @{}
$sizes = @{}
$shaLines = foreach ($artifact in $artifacts) {
    $hash = (Get-FileHash -Path $artifact -Algorithm SHA256).Hash.ToUpperInvariant()
    $name = [System.IO.Path]::GetFileName($artifact)
    $hashes[$name] = $hash
    $sizes[$name] = (Get-Item $artifact).Length
    "$hash  $name"
}
[System.IO.File]::WriteAllLines($shaFile, $shaLines, (New-Object System.Text.UTF8Encoding($false)))

$setupName = [System.IO.Path]::GetFileName($setupExe)
$portableName = [System.IO.Path]::GetFileName($portableZip)
$updateName = [System.IO.Path]::GetFileName($smallUpdateZip)
$manifestFile = Join-Path $root "update-manifest.json"
$manifestObj = [ordered]@{
    schema_version      = 1
    platform            = "windows"
    version             = $Version
    tag_name            = "v$Version"
    published_at_utc    = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
    prerelease          = $false
    setup_file          = $setupName.Replace(' ', '.')
    setup_sha256        = $hashes[$setupName]
    setup_size_bytes    = $sizes[$setupName]
    portable_file       = $portableName.Replace(' ', '.')
    portable_sha256     = $hashes[$portableName]
    portable_size_bytes = $sizes[$portableName]
    update_file         = $updateName.Replace(' ', '.')
    update_sha256       = $hashes[$updateName]
    update_size_bytes   = $sizes[$updateName]
}
$manifestJson = $manifestObj | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText($manifestFile, $manifestJson, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "=== Release $Version Packaging Complete ==="
foreach ($artifact in $artifacts) {
    $fi = Get-Item $artifact
    $mb = [Math]::Round($fi.Length / 1MB, 2)
    Write-Host ("  - {0} ({1} MB)" -f $fi.Name, $mb)
}
Write-Host ("  - {0}" -f [System.IO.Path]::GetFileName($manifestFile))
Get-Content $shaFile | ForEach-Object { Write-Host "  SHA256: $_" }

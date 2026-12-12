# Dare World Radio — Original software by Darko Tadić – Dare
# Copyright (C) 2026 Darko Tadić – Dare
# SPDX-License-Identifier: GPL-3.0-only
# Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

<#
.SYNOPSIS
    Records a verified, factual release change entry into the central Windows + Android
    version history registry (Catalog/version-history.json) and synchronizes it to Android.
.EXAMPLE
    .\Catalog\Add-VersionHistoryEntry.ps1 `
        -Version "3.4.0" `
        -ReleaseDate "2026-12-15" `
        -Category "added" `
        -Platform "both" `
        -TextSr "Dodata podrška za..." `
        -TextEn "Added support for..." `
        -TitleSr "Naslov izdanja 3.4.0" `
        -TitleEn "Release 3.4.0 Title" `
        -SummarySr "Kratak opis novosti..." `
        -SummaryEn "Short summary of what's new..."
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [string]$ReleaseDate = (Get-Date -Format 'yyyy-MM-dd'),

    [Parameter(Mandatory = $true)]
    [ValidateSet('added', 'improved', 'fixed', 'changed', 'removed', 'optimizations')]
    [string]$Category,

    [Parameter(Mandatory = $true)]
    [ValidateSet('both', 'windows', 'android')]
    [string]$Platform,

    [Parameter(Mandatory = $true)]
    [string]$TextSr,

    [Parameter(Mandatory = $true)]
    [string]$TextEn,

    [string]$TitleSr = "",
    [string]$TitleEn = "",
    [string]$SummarySr = "",
    [string]$SummaryEn = ""
)

$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$winRoot = Split-Path -Parent $PSScriptRoot
$centralPath = Join-Path $PSScriptRoot "version-history.json"
$androidPath = Join-Path (Split-Path -Parent $winRoot) "Dare World Radio Android\app\src\main\assets\catalog\version-history.json"

if (-not (Test-Path $centralPath)) {
    throw "Central version-history.json not found at $centralPath"
}

$doc = [System.IO.File]::ReadAllText($centralPath, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$releases = New-Object System.Collections.ArrayList
foreach ($r in $doc.releases) { [void]$releases.Add($r) }

$target = $null
foreach ($r in $releases) {
    if ($r.version -eq $Version) {
        $target = $r
        break
    }
}

$platformsToEnsure = if ($Platform -eq 'both') { @('windows', 'android') } else { @($Platform) }

if ($null -eq $target) {
    $newRelease = [PSCustomObject]@{
        version     = $Version
        releaseDate = $ReleaseDate
        platforms   = $platformsToEnsure
        title       = [PSCustomObject]@{
            sr = if ([string]::IsNullOrWhiteSpace($TitleSr)) { "Dare World Radio $Version" } else { $TitleSr.Trim() }
            en = if ([string]::IsNullOrWhiteSpace($TitleEn)) { "Dare World Radio $Version" } else { $TitleEn.Trim() }
        }
        summary     = [PSCustomObject]@{
            sr = if ([string]::IsNullOrWhiteSpace($SummarySr)) { $TextSr.Trim() } else { $SummarySr.Trim() }
            en = if ([string]::IsNullOrWhiteSpace($SummaryEn)) { $TextEn.Trim() } else { $SummaryEn.Trim() }
        }
        entries     = @()
    }
    $releases.Insert(0, $newRelease)
    $target = $newRelease
} else {
    $existingPlats = New-Object System.Collections.Generic.List[string]
    foreach ($p in $target.platforms) { $existingPlats.Add($p) }
    foreach ($p in $platformsToEnsure) {
        if (-not $existingPlats.Contains($p)) { $existingPlats.Add($p) }
    }
    $target.platforms = $existingPlats.ToArray()
    if (-not [string]::IsNullOrWhiteSpace($TitleSr)) { $target.title.sr = $TitleSr.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($TitleEn)) { $target.title.en = $TitleEn.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($SummarySr)) { $target.summary.sr = $SummarySr.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($SummaryEn)) { $target.summary.en = $SummaryEn.Trim() }
}

$entriesList = New-Object System.Collections.ArrayList
foreach ($e in $target.entries) { [void]$entriesList.Add($e) }
[void]$entriesList.Add([PSCustomObject]@{
    category = $Category
    platform = $Platform
    sr       = $TextSr.Trim()
    en       = $TextEn.Trim()
})
$target.entries = $entriesList.ToArray()

# Keep chronological order (newest semantic version first)
$sorted = $releases | Sort-Object {
    $parts = $_.version.Split('.')
    ([int]$parts[0] * 1000000) + ([int]$parts[1] * 1000) + ([int]$parts[2])
} -Descending

$outputObj = [PSCustomObject]@{
    schemaVersion = 1
    updatedAtUtc  = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    latestVersion = $sorted[0].version
    releases      = $sorted
}

$jsonOut = $outputObj | ConvertTo-Json -Depth 10
[System.IO.File]::WriteAllText($centralPath, $jsonOut, $utf8NoBom)
Write-Host "Updated central registry: $centralPath (v$Version, category=$Category, platform=$Platform)"

if (Test-Path (Split-Path -Parent $androidPath)) {
    [System.IO.File]::WriteAllText($androidPath, $jsonOut, $utf8NoBom)
    Write-Host "Synchronized to Android: $androidPath"
}

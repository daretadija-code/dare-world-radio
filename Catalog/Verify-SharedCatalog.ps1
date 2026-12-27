# Dare World Radio — Original software by Darko Tadić – Dare
# Copyright (C) 2026 Darko Tadić – Dare
# SPDX-License-Identifier: GPL-3.0-only
# Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

<#
.SYNOPSIS
    Verifies that Dare World Radio's shared central catalog (Catalog/curated_stations.json,
    Catalog/catalog-manifest.json, Catalog/catalog.db.gz) and Android's bundled catalog
    (app/src/main/assets/catalog/catalog.db.bin + catalog-manifest.json) are 100% synchronized
    and pass SHA-256 integrity verification.
#>
param(
    [string]$WindowsRepoRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$AndroidRepoRoot = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) "Dare World Radio Android")
)

$ErrorActionPreference = 'Stop'

$curatedPath = Join-Path $WindowsRepoRoot "Catalog\curated_stations.json"
$winManifestPath = Join-Path $WindowsRepoRoot "Catalog\catalog-manifest.json"
$winGzPath = Join-Path $WindowsRepoRoot "Catalog\catalog.db.gz"
$winJsonGzPath = Join-Path $WindowsRepoRoot "Catalog\stations_catalog.json.gz"
$androidManifestPath = Join-Path $AndroidRepoRoot "app\src\main\assets\catalog\catalog-manifest.json"
$androidBinPath = Join-Path $AndroidRepoRoot "app\src\main\assets\catalog\catalog.db.bin"

Write-Host "=== Verifying Shared Central Catalog (Windows + Android) ==="

$curated = Get-Content -Path $curatedPath -Raw -Encoding UTF8 | ConvertFrom-Json
Write-Host ("Curated JSON v{0} ({1}): {2} upserts, {3} removals" -f $curated.catalog_version, $curated.updated_at_utc, $curated.upsert_stations.Count, $curated.remove_uuids.Count)

$winManifestRaw = Get-Content -Path $winManifestPath -Raw -Encoding UTF8
$androidManifestRaw = Get-Content -Path $androidManifestPath -Raw -Encoding UTF8
if ($winManifestRaw -ne $androidManifestRaw) {
    throw "Manifest mismatch between Windows Catalog/catalog-manifest.json and Android assets/catalog/catalog-manifest.json!"
}

$manifest = $winManifestRaw | ConvertFrom-Json
$actualWinGzSha = (Get-FileHash -Path $winGzPath -Algorithm SHA256).Hash.ToLowerInvariant()
$actualAndroidBinSha = (Get-FileHash -Path $androidBinPath -Algorithm SHA256).Hash.ToLowerInvariant()
$actualJsonGzSha = (Get-FileHash -Path $winJsonGzPath -Algorithm SHA256).Hash.ToLowerInvariant()

if ($actualWinGzSha -ne $manifest.gzip_sha256) {
    throw "Windows Catalog/catalog.db.gz SHA-256 mismatch!"
}
if ($actualAndroidBinSha -ne $manifest.gzip_sha256) {
    throw "Android catalog.db.bin SHA-256 mismatch!"
}
if ($actualJsonGzSha -ne $manifest.json_gz_sha256) {
    throw "Unified Catalog/stations_catalog.json.gz SHA-256 mismatch!"
}

Write-Host ("Manifest v{0}: {1} stations, {2} countries, {3} cities" -f $manifest.catalog_version, $manifest.station_count, $manifest.country_count, $manifest.city_count)
Write-Host ("SHA-256 (json.gz): {0} — UNIFIED JSON CATALOG VERIFIED" -f $manifest.json_gz_sha256)
Write-Host ("SHA-256 (db.gz):   {0} — VERIFIED IDENTICAL ON WINDOWS & ANDROID" -f $manifest.gzip_sha256)

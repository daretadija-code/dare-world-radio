# Dare World Radio — Original software by Darko Tadić – Dare
# Copyright (C) 2026 Darko Tadić – Dare
# SPDX-License-Identifier: GPL-3.0-only
# Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

<#
.SYNOPSIS
    Automated quality & health verification for Dare World Radio's shared catalog.
    Checks stream reachability, HTTP status, connect latency, ICY metadata support,
    and duplicate stream URLs WITHOUT automatically deleting stations.
#>
param(
    [string]$CuratedJsonPath = (Join-Path $PSScriptRoot "curated_stations.json"),
    [int]$TimeoutSeconds = 8,
    [string]$ReportPath = ""
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $CuratedJsonPath)) {
    throw "Curated catalog file not found: $CuratedJsonPath"
}

$curated = Get-Content -Path $CuratedJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json
$seenUrls = @{}
$results = @()

Write-Host "=== Dare World Radio Catalog Quality Check (v$($curated.catalog_version)) ==="

foreach ($st in $curated.upsert_stations) {
    $url = if (-not [string]::IsNullOrWhiteSpace($st.url_resolved)) { $st.url_resolved } else { $st.url }
    $normUrl = ($url.Trim().ToLowerInvariant() -replace '^https?://', '').TrimEnd('/')
    $isDup = $seenUrls.ContainsKey($normUrl)
    if (-not $isDup) { $seenUrls[$normUrl] = $st.station_uuid }

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $httpStatus = 0
    $hasIcyMeta = $false
    $contentType = ""
    $status = "working"
    $errMsg = ""

    try {
        $req = [System.Net.HttpWebRequest]::Create($url)
        $req.Method = "GET"
        $req.Timeout = $TimeoutSeconds * 1000
        $req.ReadWriteTimeout = $TimeoutSeconds * 1000
        $req.AllowAutoRedirect = $true
        $req.UserAgent = "DareWorldRadio-CatalogChecker/2.8.0"
        $req.Headers.Add("Icy-MetaData", "1")

        $resp = [System.Net.HttpWebResponse]$req.GetResponse()
        try {
            $httpStatus = [int]$resp.StatusCode
            $contentType = [string]$resp.ContentType
            $icyMetaInt = $resp.Headers["icy-metaint"]
            $icyName = $resp.Headers["icy-name"]
            $hasIcyMeta = (-not [string]::IsNullOrWhiteSpace($icyMetaInt)) -or (-not [string]::IsNullOrWhiteSpace($icyName))
            if ($httpStatus -lt 200 -or $httpStatus -ge 400) {
                $status = "unreachable"
            }
        }
        finally {
            $resp.Close()
        }
    }
    catch [System.Net.WebException] {
        $status = "unreachable"
        if ($_.Exception.Response) {
            $httpStatus = [int]([System.Net.HttpWebResponse]$_.Exception.Response).StatusCode
        }
        $errMsg = $_.Exception.Message
    }
    catch {
        $status = "error"
        $errMsg = $_.Exception.Message
    }
    finally {
        $sw.Stop()
    }

    $entry = [PSCustomObject]@{
        StationUuid = $st.station_uuid
        Name        = $st.name
        Country     = $st.country_code
        Url         = $url
        Status      = $status
        HttpStatus  = $httpStatus
        ConnectMs   = $sw.ElapsedMilliseconds
        HasMetadata = $hasIcyMeta
        ContentType = $contentType
        IsDuplicate = $isDup
        Error       = $errMsg
    }
    $results += $entry
    Write-Host ("[{0}] {1} ({2}) | HTTP {3} | {4}ms | ICY={5} | Dup={6}" -f $status.ToUpperInvariant(), $st.name, $st.country_code, $httpStatus, $sw.ElapsedMilliseconds, $hasIcyMeta, $isDup)
}

$okCount = ($results | Where-Object { $_.Status -eq 'working' }).Count
$failCount = $results.Count - $okCount
$dupCount = ($results | Where-Object { $_.IsDuplicate }).Count
Write-Host ("=== Summary: {0} working, {1} needing review (never auto-deleted), {2} duplicate URLs ===" -f $okCount, $failCount, $dupCount)

if (-not [string]::IsNullOrWhiteSpace($ReportPath)) {
    $results | ConvertTo-Json -Depth 4 | Set-Content -Path $ReportPath -Encoding UTF8
    Write-Host "Report written to: $ReportPath"
}

# Dare World Radio 3.7.3

**Dare World Radio** is a free, accessible Windows desktop internet radio player built with C#, .NET 8 (WPF, MVVM), LibVLCSharp, SQLite (with FTS5 full-text search), and a unified shared central catalog synchronized identically with **Dare World Radio for Android**.

- **Version:** 3.7.3 (Windows priority playback fix release; Android remains at `3.7.2` / `versionCode 30702`)
- **Original Author & Copyright Holder:** Darko Tadić – Dare ([https://t.me/Dare988](https://t.me/Dare988))
- **Admin Contact:** `dare.tadija@gmail.com`
- **Supported OS:** Windows 10 and Windows 11 (64-bit / x64)
- **Windows Releases:** [GitHub Releases (Windows)](https://github.com/daretadija-code/dare-world-radio/releases/latest)
- **Android Repository & Releases:** [dare-world-radio-android](https://github.com/daretadija-code/dare-world-radio-android/releases/latest)
- **Official Community:** [Telegram Group](https://t.me/+ytDHHPW48pRjMThk) | [WhatsApp Group](https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi)
- **Changelog:** [CHANGELOG.md](CHANGELOG.md)
- **3.7.0 Catalog Audit & Plan:** [Documentation/Catalog_Audit_and_Plan_3.7.0.md](Documentation/Catalog_Audit_and_Plan_3.7.0.md)
- **License:** [GNU General Public License v3.0 only (`GPL-3.0-only`)](LICENSE) — see also [COPYRIGHT](COPYRIGHT) and [NOTICE](NOTICE)

---

## What's New in 3.7.3 (Windows Priority Playback Fix)

- **Root-Cause Elimination of Windows Playback Stuttering & Dropouts:**
  - Eliminated spurious LibVLC/WASAPI audio output restarts (`restart requested (7)`) triggered by redundant `UnsetEqualizer()`, `SetChannel(Stereo)`, and WASAPI COM session enumeration calls during playback start and equalizer adjustments (previously causing 139–944 ms silence dropouts on startup).
  - Tuned Speex resampler to optimal quality `5` (transparent audio with ~4x lower CPU load and faster live clock-drift response than quality `10`) and applied smart per-format caching (`2500 ms` MP3/OGG, `3000 ms` AAC/AAC+, `4000 ms` HLS with rate-adaptive switching) without blindly inflating buffer latency.
  - Fixed live radio **Pause/Resume** so pausing cleanly disconnects live HTTP streams and resuming reconnects freshly to the live edge without stale-socket stuttering (local recordings keep native pause).
  - Upgraded `LocalStreamProxyService` with proper HTTP/1.1 `Transfer-Encoding: chunked` decoding, non-blocking async ICY metadata dispatch, 128 KiB socket buffers, 30 s stall timeout, immediate session cancellation on station switch, and SHOUTcast HTML status-page recovery.
  - Isolated simultaneous radio recording (`--avcodec-threads=1`, `3500 ms` caching, aligned `User-Agent`), throttled buffering UI/SMTC updates, and added structured playback diagnostic logging (`PlaybackDiagnosticsSnapshot`, mid-stream rebuffer tracking, and rate-limited LibVLC audio warnings) while preserving full **NVDA, JAWS, and Windows Narrator** accessibility.

## Highlights from 3.7.2

- **Simplified Zero-GitHub Station Submission (`Dodaj radio-stanicu`):**
  - Clean 6-field blind-friendly form (*Station name, Country, City, Genres, Stream URL, Stream quality (optional)*) with full **NVDA, JAWS, and Windows Narrator** accessibility, automatic live stream verification, codec/bitrate detection, local duplicate checking, live audio preview before sending, and one-button `Pošalji predlog` with notifications to `dare.tadija@gmail.com` — **zero GitHub account required**.
- **Admin Shared-Catalog Archive Delete & 1-Click Restore:**
  - Authenticated owner/admin (`daretadija-code`) can open any station's context menu via **Apps key**, **Shift+F10**, or **Right-click** and choose **Obriši radio-stanicu iz zajedničkog kataloga**; server-side GitHub authorization prevents regular users from global deletion, soft-archives the station with audit logging, syncs Windows & Android, and supports 1-click restore in the upgraded 4-tab Admin Center (*New Proposals, Problem Reports, Archived Stations, Audit History*).
- **Fixed `StartMinimized` on Windows:**
  - *Pokreni program u minimizovanom stanju* now genuinely launches minimized on the taskbar without stealing focus or popping up (including with `--minimized` Windows startup), keeps radio playing while minimized, and restores cleanly.
- **Kula (Serbia) Catalog Cleanup (`63,163` stations, identical SHA-256 on Windows & Android):**
  - Removed obsolete *Radio Kulska Komuna* and *Radio Kula Medija (Q Radio)* and verified **Klik FM Kula** (`Serbia, Kula, pop, hits, MP3 128 kbps, https://radio.dukahosting.com:7046/`).

## Highlights from 3.7.1

- **Official Community Section (`Naša zajednica`):**
  - Added a dedicated, screen-reader-accessible **Naša zajednica** (*Our Community*) window directly in the main navigation menu and in *About* (*O programu*), localized in all 18 languages.
  - Includes direct buttons for **✈️ Zvanična Telegram grupa – Dare World Radio** ([https://t.me/+ytDHHPW48pRjMThk](https://t.me/+ytDHHPW48pRjMThk)) and **💬 Zvanična WhatsApp grupa – Dare World Radio** ([https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi](https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi)), opening in the installed desktop app or default web browser with full **NVDA, JAWS, and Windows Narrator** support.
- **GNU GPL-3.0-only Licensing & Copyright Protection:**
  - Added official `LICENSE` (GNU GPL-3.0), `COPYRIGHT`, `NOTICE`, `.github/CODEOWNERS`, source copyright headers (`Darko Tadić – Dare`), aligned 18 localized license notices, and GitHub Rulesets protecting `main` and release tags.

## Highlights from 3.7.0

- **Audited Unified Central Catalog (`63,165` verified stations, `234` countries, `3,746` cities — byte-identical SHA-256 on Windows & Android):**
  - Removed **159 confirmed duplicates** (63 global normalized URL duplicates + 96 live-verified EX-YU/MK duplicates, including 2 confirmed duplicates of **OK Radio** in Serbia and 1 of **OK Radio Boem**, while strictly preserving distinct sister stations like *OK Radio Prelo* and *OK Radio Plus*).
  - Fixed **43 stations** (canonical names, cities, clean stream URLs) and live-audited all **34 Macedonian station files** without adding dead or unreachable streams.
- **Station Problem Reporting (`Prijavi problem sa stanicom`):**
  - Accessible modal dialog available from station context menus and the playback bar supporting all 8 problem types (*Duplicate, Broken, Offline, Wrong name, Wrong city, Wrong country, Wrong stream URL, Other*) and proposed corrections for Name, City, Country, and Stream URL, with honest confirmation or offline/server error messages.
- **Central Problem Reporting & Authenticated Administrator Panel:**
  - All Windows and Android reports flow into one shared database (`station-problem-report`) with unique IDs (`DWR-REP-#`), UTC timestamps, automated stream probing, notifications to `dare.tadija@gmail.com`, and a permanent audit log ([Catalog/problem-reports-audit.json](Catalog/problem-reports-audit.json)).
  - Regular users can never modify or delete public catalog entries. Administrator actions (*Edit proposal, Approve, Reject, Mark resolved*) require live GitHub owner authentication (`daretadija-code`) with Windows DPAPI encrypted local sessions and zero embedded secrets.
  - Optional serverless Cloudflare Worker relay included in [Server/cloudflare-report-relay](Server/cloudflare-report-relay/README.md).
- **Upgraded What's New History & One-Click Copy:**
  - Complete chronological version history (all 23 releases from `2.0.0` to `3.7.0`, keeping `3.6.0` as its own separate release) organized into *Šta je novo / Šta je popravljeno / Šta je izmenjeno / Šta je uklonjeno*.
  - Added **„Kopiraj šta je novo“**, **„Kopiraj istoriju svih verzija“**, and per-section copy buttons with accessible confirmation (*„Sadržaj je uspešno kopiran.“*) for **NVDA**, **JAWS**, and **Windows Narrator**.

## Core Features (Preserved from 2.0.0 – 3.6.0)

- Clean WASAPI stereo audio (`--no-audio-time-stretch`, Speex 5/10 resampling), real-time 10-band equalizer with 18 presets + custom profiles, Windows Schannel HTTP/ICY compatibility bridge, HLS support, and live Artist/Song ICY metadata with Windows SMTC integration.
- Website stream discovery (`Pronađi strim sa stranice`), Share Radio Station with `dareworldradio://` deep links, bulk checkbox multi-selection, unlimited Favorites queue with 5 sort modes & 30-day deleted archive, independent radio recording (MP3/AAC/OGG/FLAC + song splitting), offline FTS5 search, voice commands, 17 languages (18 locales including Arabic RTL & CJK), and reliable rate-limit-free auto-updates (`update-manifest.json` + HTTP `Range` resume + SHA-256 verification).

## Building from Source

```powershell
dotnet build Source/DareWorldRadio.sln -c Release
dotnet test Source/DareWorldRadio.Tests/DareWorldRadio.Tests.csproj -c Release --filter "FullyQualifiedName!~LiveIntegrationTests"
.\Build-Release.ps1
```

---

## Copyright, License & Official Project Protection

- **Original Author & Copyright Owner:** **Darko Tadić – Dare** (`Copyright © 2026 Darko Tadić – Dare`).
- **License:** Open-source under **GNU General Public License v3.0 only (`GPL-3.0-only`)**. See [LICENSE](LICENSE), [COPYRIGHT](COPYRIGHT), and [NOTICE](NOTICE).
- **Mandatory Attribution & Copyleft:** Anyone using, modifying, or distributing derived versions must keep them under `GPL-3.0-only` with full source code, clearly mark all modifications, and **must never remove existing copyright notices** (`Darko Tadić – Dare`).
- **Official Repository & Releases:** Only the original author and repository owner (`@daretadija-code`) approves changes to the official `main` branch and publishes official releases of **Dare World Radio**. Unofficial forks or modified builds may not represent themselves as official releases.

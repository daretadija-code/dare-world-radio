# Dare World Radio 3.8.7

**Dare World Radio** is a free, accessible Windows desktop internet radio player built with C#, .NET 8 (WPF, MVVM), LibVLCSharp, SQLite (with FTS5 full-text search), and a unified shared central catalog synchronized identically with **Dare World Radio for Android**.

- **Version:** 3.8.7 (Final December 2026 Update — unified release for Windows and Android `versionCode 30807`)
- **Original Author & Copyright Holder:** Darko Tadić – Dare ([https://t.me/Dare988](https://t.me/Dare988))
- **Admin Contact:** `dare.tadija@gmail.com`
- **Supported OS:** Windows 10 and Windows 11 (64-bit / x64)
- **Windows Releases:** [GitHub Releases (Windows)](https://github.com/daretadija-code/dare-world-radio/releases/latest)
- **Android Repository & Releases:** [dare-world-radio-android](https://github.com/daretadija-code/dare-world-radio-android/releases/latest)
- **Official Community:** [Telegram Group](https://t.me/+ytDHHPW48pRjMThk) | [WhatsApp Group](https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi)
- **Changelog:** [CHANGELOG.md](CHANGELOG.md)
- **Stream Audit Reports:** [StreamAudit-3.8.1-EXYU.txt](Documentation/StreamAudit-3.8.1-EXYU.txt) | [StreamAudit-3.8.1-EXYU.csv](Documentation/StreamAudit-3.8.1-EXYU.csv)
- **License:** [GNU General Public License v3.0 only (`GPL-3.0-only`)](LICENSE) — see also [COPYRIGHT](COPYRIGHT) and [NOTICE](NOTICE)

---

## What's New in 3.8.6 (Major Monthly Update — Windows & Android)

- **Stable Volume on Station Switch (Windows) & Safe Soft Fade-In (Android):** Fixed Windows volume resetting to 100% when switching stations (search, voice commands, Bluetooth headsets) by re-applying user volume/mute after WASAPI session init; fixed overly loud Android starts via a safe 75% default target volume + 400ms soft fade-in.
- **Verified Radio Recording & Single-File Pause/Resume:** Added `Connecting` status, real audio-byte verification (>= 512 bytes) before announcing recording start, automatic proxy/backup failover (fixing Radio Čaršija Sarajevo), and SPACE-key pause/resume merging seamlessly into ONE playable audio file.
- **Scheduled Recording (Full Catalog) & Radio Networks:** Added Windows Scheduled Recording for any catalog station (works while minimized), dedicated **Radio Networks** section (Radio Aktual, Radio S, Naxi, RTS, HRT, RTV Slovenija, BHRT, and more), DELETE key to remove favorites without deleting from the catalog, and cross-device **Favorites Cloud Sync** (`Server/cloudflare-sync-relay`).
- **Expanded Shared EX-YU Catalog (`63,139` stations, `232` countries, `3,893` cities):** Added 43 newly live-verified EX-YU stations (including Radio Kosovska Mitrovica, Radio Kontakt Plus, and smaller regional towns), repaired **BH Radio 1**, verified **Radio Klik FM Kula**, and deduplicated **Radio Čaršija Sarajevo**.
- **English Default/Fallback Language:** English (`en`) is unambiguously the default/fallback language when OS language is unsupported, preserving all 18 Windows and 15 Android localizations.

## What's New in 3.8.4 (Unified Windows & Android Visual & UX Upgrade)

- **Dark, Light & System Themes (Preserving High Contrast AAA):** Windows now supports automatic **System Theme** (`AppTheme.System`) alongside Dark, Light, Blue, Green, and AAA High Contrast modes — fully unified with Android's Dark/Light/System/High Contrast themes.
- **Fast Branded Startup Splash Screen:** Non-focus-stealing startup splash displaying the Dare World Radio logo (`ShowSplashOnStartup` toggle in Settings), completely silent to **NVDA, JAWS, and Windows Narrator**.
- **Dedicated Now Playing Screen & Subtle Audio Equalizer:** Dedicated **Now Playing** view on both Windows and Android displaying the station logo (with neutral Dare World Radio fallback graphics), live track info, prominent playback controls, and a subtle animated audio equalizer that respects system reduced-motion settings and can be toggled off.
- **Windows Compact Mode & Upgraded Android Controls:** One-click **Compact Mode** (mini player) on Windows, enlarged Play/Stop button and modernized About section with Dare World Radio logo on Android, and seamless in-place upgrade (`versionCode 30804`) preserving all favorites and user settings.

## What's New in 3.8.3 (Unified Windows & Android Visual Identity Upgrade)

- **Brand-New Professional App Icons (Windows + Android):** Original unified Dare World Radio icon featuring a broadcast transmitter tower, world meridians, and concentric radio waves across multi-resolution Windows ICO/PNG (`16–256 px`, `512/1024 px`) and Android Adaptive Icon (`foreground`, `background`, `monochrome` + `mdpi–xxxhdpi` mipmaps).
- **Unified Modern Visual Identity & Polished Main Screen:** Cohesive Midnight Broadcast (Dark) and Daylight Broadcast (Light) palettes shared across Windows and Android, refined brand header badge (`3.8.3`), modern rounded cards, and polished persistent player bar — while strictly preserving layout, all features, High Contrast AAA mode, and full NVDA, JAWS, Narrator, and TalkBack accessibility.
- **Seamless In-Place Upgrade & Icon Cache Refresh:** Windows Setup refreshes existing Desktop shortcuts and triggers Windows Explorer icon cache refresh (`SHChangeNotify`) without touching user settings or favorites; Android increments `versionCode` to `30803` with identical `applicationId` and signing for upgrade-in-place.

## What's New in 3.8.2 (Unified Windows & Android Release)

- **All 7 Official Radio Aktual Channels Verified Live (`radioaktual.svet24.si`):** Added **Radio Aktual Galama - Fešta**, **Radio Aktual Nostalgija**, **Radio Aktual Obala**, and **Radio Aktual Studio D**, upgraded **Radio Aktual Kum** to official HTTPS (`https://live.radio.si/AktualK`), and verified **Radio Aktual** and **Radio Aktual Dalmacija**.
- **Official MRT Macedonian Radio Verification (`play.mrt.com.mk/live/47–50`):** Re-verified all 4 distinct MRT radio channels (**Makedonsko Radio 1**, **2**, **3**, and **Sat**) with zero mix-ups or duplicates.
- **Expanded Unified Central Catalog `3.8.2` (`63,097` stations, `232` countries, `3,889` cities, `0` exact URL duplicates):** Added **21** newly audio-frame verified EX-YU stations synced byte-for-byte between Windows and Android.
- **Permanent Favorites Preservation & Stable-ID URL Self-Healing:** Automatic startup and post-update reconciliation by `station_uuid` refreshes changed stream URLs and preserves favorites even if a station leaves the central catalog, with an accessible screen-reader badge.

## What's New in 3.8.1 (Unified Windows & Android Reconstruction & Audio Upgrade)

- **Deep Binary Audio-Frame Audit & Unified 3.8.1 Catalog (`63,076` stations, `232` countries, `3,887` cities — byte-identical SHA-256 on Windows & Android):**
  - Inspected actual binary audio frames (MP3, ADTS AAC/HE-AAC, OGG Vorbis, Opus, FLAC, WAV/PCM, MPEG-TS HLS) across all `1,693` EX-YU stations (never trusting HTTP 200 alone).
  - Repaired `7` broken EX-YU streams (**Radio IN Brčko**, **RTV Slovenija Radio Koper**, **Radio Virovitica**, **Novi Radio Bihać**, **Radio Goražde**, **Radio S3 Crna Gora**, **Radio Puls Grocka**), added `5` newly live-verified stations (including **Radio Danilovgrad**), merged/removed `7` confirmed duplicates, and enriched `473` station metadata records.
  - Enabled cross-protocol `HTTPS → HTTP` redirect following (restoring RadioJar streams) and tolerant SSL stream-relay fallback for community Icecast/SHOUTcast servers with self-signed certificates.
- **Controlled Multi-Stream Failover (`Primary → Backup 1 → Backup 2`):**
  - Added `24` live-verified backup streams across flagship stations (**BN Radio Bijeljina**, **Kalman Radio**, **Makedonsko Radio 1/2/3/Sat**, **Radio Beograd 1/2/3/202 & RTS thematic channels**, **HRT HR 1/2/3**, **Radio Klik FM Kula**, **Radio Kameleon Tuzla**) with loop-free automatic failover on both Windows and Android.
- **Real-Time Audio Quality Telemetry & Clip-Safe Volume Normalization:**
  - Displays genuine decoded audio format (`Codec • Bitrate • Sample Rate • Stereo/Mono • Stream Type • Active Decoder • Backup Slot`) from live LibVLC / Media3 tracks without fabricating values, accessible to **NVDA, JAWS, Windows Narrator, and TalkBack**.
  - Added toggleable, clip-safe **Volume Normalization** (`LibVLC normvol` with headroom `0.85` on Windows; noise-gated RMS auto-leveler + `tanh` soft-clip limiter inside Android's 32-bit float PCM DSP).
- **7-Category Stream Audit System (TXT/CSV Export) & Atomic OTA Catalog Rollback:**
  - Added `StreamCatalogAuditService` in Windows Settings → Database with TXT/CSV export plus `.github/workflows/catalog-stream-audit.yml` periodic review workflow (never auto-publishing unreviewed public changes).
  - Hardened independent OTA catalog updates on both platforms with `.bak` backup, SQLite `PRAGMA quick_check` integrity checks, and automatic rollback on failure.

## What's New in 3.8.0 (Unified Windows & Android Upgrade)

- **Root-Cause Playback Stability Fixes (Radio Beograd 1, HRT 2, Radio Klik FM Kula & HLS/AAC+ Streams):**
  - Added a local **HLS MPEG-TS → continuous ADTS AAC/MP3 bridge** in `LocalStreamProxyService` eliminating MPEG-TS continuity resets across 10 s HLS segments (verified live on **Radio Beograd 1** with `0` lost audio buffers and `0` dropouts).
  - Added automatic stream URL sanitization (`\u0026`, `&amp;`, `burst-time=15`) for StreamTheWorld/HRT 2 streams, forced `:codec=avcodec,any` for AAC/AAC+ streams, and eliminated post-play WASAPI EQ double-apply restarts.
- **Unified PLS & TXT Station Import with Accessible Pre-Import Preview:**
  - Multi-file import supporting PLS, TXT (name+URL, pipe/dash/colon metadata, multi-URL lines, PLS inside `.txt`, UTF-16/UTF-8/Windows-1250 encoding), M3U/M3U8, JSON, and CSV with duplicate detection, clear error messages, and an accessible station selection preview window (`NVDA`, `JAWS`, `Windows Narrator`).
- **Full EX-YU Catalog Audit & Unified 3.8.0 Catalog (`63,081` stations, `232` countries, `3,891` cities — byte-identical SHA-256 on Windows & Android):**
  - Live-probed all `1,782` EX-YU stations (`1,616` active streams), repaired `25` streams (including **Radio Klik FM Kula** on `https://radio.dukahosting.com:7046/stream` and clean **HRT HR 1 / HR 2** StreamTheWorld redirectors), removed `64` duplicates and `97` provably dead entries, added `79` newly verified regional stations, and enriched `266` city records across Serbia, Bosnia & Herzegovina, Montenegro, North Macedonia, Slovenia, and Croatia.
- **Fixed Diacritic-Insensitive City, Country & Station Search:**
  - Reliably finds cities (`Kula`, `Cacak = Čačak`, `Nis = Niš`, `Banja Luka`, `Novi Sad`, `Podgorica`) and localized country names (`Srbija`, `Hrvatska`, `BiH`) with exact-match ranking and city dropdown capacity raised to `2,000`.
- **New 14th Settings Tab — *Statistika preuzimanja i ažuriranja* (Download & Update Statistics):**
  - Connected to both GitHub repositories (`dare-world-radio` and `dare-world-radio-android`), displaying overall combined downloads, Windows breakdown (Setup EXE, Portable ZIP, Update ZIP), Android APK downloads, update release statistics, cross-platform version comparison, complete release history from v1.0 to 3.8.0+, manual refresh button, 6-hour caching with offline fallback, transparent download-vs-user accuracy note, and full screen-reader accessibility.

## Highlights from 3.7.3 (Windows Priority Playback Fix)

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

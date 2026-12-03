# Dare World Radio 2.6.1

**Dare World Radio** is a free, accessible Windows desktop internet radio player built with C#, .NET 8 (WPF, MVVM), LibVLCSharp, SQLite (with FTS5 full-text search), and multi-source verified station catalogs. It ships with a pre-built international SQLite catalog of **65,377** verified & deduplicated radio stations across **234 countries** and **3,877 cities**, synchronized mouse **Play / Stop (`Pusti` / `Zaustavi`)** button and `Enter` playback toggle, instant Cyrillic/Latin/diacritic-insensitive FTS5 search, independent radio recording, accessible GitHub auto-updates with SHA-256 verification and rollback, downloadable accessible TXT/PDF manuals, local cursor memory, 17 languages (including Arabic RTL and CJK), and complete mouse, keyboard, and screen reader support for **NVDA**, **JAWS**, and **Windows Narrator**.

- **Version:** 2.6.1
- **Author:** Darko Tadić
- **Supported OS:** Windows 10 and Windows 11 (64-bit / x64)
- **Download:** [GitHub Releases](https://github.com/daretadija-code/dare-world-radio/releases)
- **Changelog:** [CHANGELOG.md](CHANGELOG.md)
- **License:** Free for personal and non-commercial use (no registration, no ads)

---

## What's New in 2.6.1

- **Targeted Auto-Update Startup Popup Fix:**
  - Non-blocking background update check begins immediately on startup without delaying app launch or interrupting playback.
  - When a new version is available, an accessible modal **Yes / No (`Da` / `Ne`)** popup appears immediately over the main window with the exact prompt message (*„Dostupna je nova verzija Dare World Radio. Da li želite da preuzmete i instalirate najnovije ažuriranje?“*), eliminating the need to press `Tab` or open Settings to confirm updates.
  - Keyboard focus is automatically guaranteed on **Yes (`Da`)** so pressing `Enter` immediately begins download and installation; `Tab` / `Shift+Tab` cycle cleanly between buttons, and `Escape` closes the dialog cleanly.
  - Native UIA Dialog semantics (`IsDialog=true`) ensure **NVDA**, **JAWS**, and **Windows Narrator** accurately announce the dialog title, message, version details, and focused button.
  - Completely silent when up-to-date or offline, and fully backward-compatible for users updating from `2.1.0`–`2.6.0`.

---

## What's New in 2.6.0

- **Major Multi-Source Radio Station Database Expansion (65,377 Verified Stations):**
  - Expanded bundled SQLite catalog ([Database/dare_world_radio.db](Database/dare_world_radio.db)) from **60,432** to **65,377** unique stations (**+4,945** new verified stations, **0** duplicate stream URLs, `PRAGMA integrity_check: ok`) across **234 countries** and **3,877 cities**.
  - Combined verified public streams from **Radio Browser** (`radio-browser.info`), **Radio Skala** (`radioskala.com`), **Radio Balkan** (`radiobalkan.net`), and **Balkan Radio** (`stream.balkanradio.cc`) with live HTTP/ICY/HLS stream verification and per-station source tracking (`source` & `added_at_utc`).
  - Expanded Ex-YU & Balkan coverage (+457 stations total; +298 Ex-YU): **Serbia (503)**, **Croatia (329)**, **Bosnia & Herzegovina (179)**, **Slovenia (127)**, **Montenegro (70)**, **North Macedonia (54)**, **Greece (2,045)**, **Romania (900)**, **Turkey (740)**, **Hungary (360)**, **Bulgaria (335)**, and **Albania (112)**.
  - Added **Recently Added Radio Stations (`Najnovije dodate radio-stanice`)** category and duplicate-safe refresh protection preserving all multi-source stations, favorites, custom stations, and settings.
- **Fixed Unified Play / Stop (`Pusti` / `Zaustavi`) Button & `Enter` Synchronization:**
  - Mouse Play/Stop buttons and the `Enter` key now invoke the exact same unified playback controller (`ToggleOrPlaySelectedCommand`).
  - Button dynamically switches between **Pusti** (`Play`) and **Zaustavi** (`Stop`) with full **NVDA**, **JAWS**, and **Windows Narrator** state announcements (`AutomationProperties.Name`, `ItemStatus`, and UIA LiveRegion), instant cancellation of slow URL resolution (zero UI freeze), and protection against double-triggering.
- **Upgraded Instant FTS5 Search (Name, Country, City, Genre, Language):**
  - Added SQLite **FTS5** full-text search indexing (`stations_fts`) with normalized columns, delivering millisecond search across 65,000+ stations while typing.
  - Added **Language** search scope (including Serbian/localized language aliases), quick clear-search button (`✕`), full case/diacritic/Cyrillic-Latin folding (*Beograd / Београд*, *Srbija / Србија*, *Sarajevo / Сарајево*, *Naxi*, *Ex Yu / Ex-YU*), partial-word matching, and relevance ranking.
- **Upgraded Accessible GitHub Auto-Updater:**
  - Automatic startup check via GitHub Releases (completely silent when already up-to-date, never interrupts active radio playback).
  - Accessible Yes/No update prompt (**Da** / **Ne**), **0–100%** progress bar with **NVDA**, **JAWS**, and **Windows Narrator** announcements, strict **SHA-256** verification, **"Update Ready" + OK (`U redu`)** confirmation before closing, external file replacement with automatic rollback on failure, and automatic relaunch of the new version.

---

## What's New in 2.5.0

- **Greatly Expanded & Deduplicated International SQLite Radio Database (Bundled Offline):**
  - Ships with an updated, verified SQLite database (`Database/dare_world_radio.db`) containing **60,432** unique radio stations across **234 countries** and all continents — bundled directly in both the Installer (`Setup.exe`), Portable (`Portable.zip`), and Small Update (`Update.zip`) packages so fresh installations and upgrades have the full worldwide catalog immediately.
  - Removed 4,653 true duplicate entries while preserving all distinct programs of the same broadcaster and all existing stream links (zero stations deleted for inactive links).
  - Complete Serbia coverage including all **8 Radio Beograd / RTS programs** (*Radio Beograd 1, 2, 3, 202, RTS Pletenica, Rokenroler, Džuboks, Vrteška*), **Sputnik Srbija**, **Radio Kula Medija (Q Radio)** alongside existing **Radio Kulska Komuna**, and newly added regional/local stations (*Radio Antena Bor, Radio Antena Novi Sad, Radio Biser Plus Požarevac, Radio Bravo Požarevac, Radio Diskos Aleksandrovac, Radio Duki BG, Romski Radio Novi Svet, Romski Radio Nena*, etc.).
  - Expanded **Montenegro** coverage (**62 stations across 11 cities**, including *Radio Crne Gore 1 (RCG 1)*, *Radio Bar*, *Radio Herceg Novi*, *Radio Jadran*, *Radio D*, *Radio Titograd*, *Radio Podgorica*, *Radio Elita Ulcinj*, *Radio Dux*, *Radio Tivat*, etc.) plus expanded catalogs across Ex-YU, Europe, Americas, Asia, Africa, and Oceania.
  - Automatic first-run seeding and safe upgrade migration that preserves 100% of user favorites, custom stations, and listening history.
- **Enter Key Playback Control (Start / Stop / Switch Station):**
  - Pressing `Enter` on a selected station starts playback.
  - Pressing `Enter` again on the currently active station cleanly stops playback.
  - Selecting a different station and pressing `Enter` stops the previous station and starts the newly selected one.
  - Safe no-op when no station is selected, protected against double-execution and key-repeat triggers, and scoped strictly to radio station lists so `Enter` never interferes with search boxes, buttons, dropdowns, menus, or dialogs.
- **NVDA & JAWS Screen Reader Enhancements:**
  - Immediate, localized UIA LiveRegion playback announcements when connecting/starting, switching stations, and stopping playback via `Enter` or existing shortcuts, without stealing focus or disrupting existing navigation.

---

## What's New in 2.4.0

- **Fully Automatic Close, Safe Replacement, Restart & Verification (Small & Major Updates):** Both small updates and major versions close the running instance cleanly, replace files via an external updater process with crash-detection rollback, relaunch the new version automatically with zero setup wizard, and display a localized accessible confirmation dialog (auto-focused on OK) **only after** verifying the new version is running.
- **Automatic Cleanup of Old Auto-Downloaded Installer Files:** After the updated version confirms startup, old auto-downloaded setup/update packages and temporary backup folders inside `Updates` are automatically removed while strictly preserving user settings, favorites, database, recordings, and user-saved downloads.
- **Automatic Startup Focus on Navigation Tabs:** Immediately focuses the first navigation tab (**Home / Početna**, or the last remembered tab) on startup so arrow keys work right away without pressing `Tab`.
- **Downloadable Complete User Manual (TXT & PDF) in Settings → Help:** Dedicated download button inside **Settings → Help** (Tab 9) exporting an accessible UTF-8 TXT or searchable Unicode PDF manual (with embedded TrueType fonts, `ToUnicode` CMap, bookmarks, CJK and Arabic RTL support) in all 17 languages.
- **Faster Continent, Country & Station Loading:** Added composite SQLite indexes, in-memory facet caching with write invalidation, bulk UI collection updates, parallel filter loading, Brotli API compression, and non-blocking loading indicators.
- **Local Cursor & Navigation Position Memory:** Remembers last tab, continent, country, city, and station cursor strictly locally on disk (never in OneDrive/cloud folders) using language-independent canonical IDs with graceful nearest-item fallback.
- **Improved Installer License Decline Confirmation:** Selecting "I do not accept" during setup no longer exits immediately; it shows an accessible confirmation dialog offering **Return to License Terms** and **Cancel Installation**.
- **17 Languages (18 Locales), Windows OS Auto-Detection, Arabic RTL & CJK Support:** Full UI, licenses, help manuals, and installer support for **Serbian (Latin & Cyrillic)**, **English**, **German**, **French**, **Spanish**, **Italian**, **Russian**, **Croatian**, **Bosnian**, **Slovenian**, **Macedonian**, **Chinese (Simplified)**, **Arabic (RTL)**, **Japanese**, **Portuguese**, **Polish**, and **Turkish**, with automatic Windows OS language detection (English fallback for unsupported OS locales) and manual native-script switching.
- **Unified Mouse, Keyboard & Screen Reader Experience:** Enhanced hover feedback, clickable targets, context menus (including Recordings), visible focus cues, and RTL-aware arrow navigation in a single unified app.

---

## What's New in 2.3.0

- **Cleaner Main Header:** Removed only the two update buttons from the main screen header while keeping all radio station features intact and update controls accessible in **Settings → Updates** (`Ctrl+U`).
- **Fixed 10-Tab Settings Navigation (NVDA / JAWS):** Replaced multi-row wrapping with a deterministic single-row scrollable tab strip and strict index-based Left/Right navigation (`1..10`) with zero skipped tabs and UIA `PositionInSet`/`SizeOfSet`.
- **Tab 9 — Help (`Pomoć`):** Built-in accessible user guide organized by topic (plus complete guide view) across all 8 languages, matching all real implemented features.
- **Tab 10 — Keyboard Shortcuts (`Tastaturne prečice`):** Full interactive shortcut customization with live keyboard capture announcements, duplicate detection & warnings, single/all factory reset, and instant auto-save persisted across restarts.
- **Fully Automatic Wizard-Free Updates (Small & Major):** Both small updates and major new versions download with 0–100% progress, verify SHA-256 & integrity, back up user data, install silently without reopening the setup wizard (preserving install path, language, favorites, custom stations, shortcuts, and settings), close the running instance automatically, and relaunch the updated version with automatic rollback on failure and single-instance enforcement. The classic installer wizard remains exclusively for first-time installation.

---

## What's New in 2.2.0

- **Reliable Audio Playback Engine & Controls:**
  - Fixed the **Play (`Reprodukuj`)** button across all views (Home quick lists, Browse, My Stations, History, Recordings) with smart resume from pause and clear notifications when no station is selected.
  - Added `.pls`, `.m3u`, `.asx`, and `.xspf` playlist resolution, LibVLC `SubItems` handling, fallback from `UrlResolved` to `Url`, 15-second connection timeout watchdog, session isolation against stale events, offline detection, and dynamic **Pause / Resume** state handling.
- **Fixed Continents, Countries & Screen Reader Accessibility (NVDA / JAWS):**
  - Eliminated CLR type-name announcements (`DareWorldRadio.Models.FacetCount`, etc.) by adding clean `ToString()` overrides and explicit `AutomationProperties.Name` across all list and dropdown item containers.
  - Eliminated infinite/trapped `Tab` cycles by enforcing `KeyboardNavigation.TabNavigation="Once"` and `DirectionalNavigation="Contained"` on every `ListBox`.
  - Fixed continent → country → station list synchronization, removed cross-section filter pollution, simplified keyboard navigation (`Enter`/`Right` forward, `Backspace`/`Left` back, first-letter jump), and prevented modal dialogs from popping up during arrow-key sidebar exploration.
- **Copy Direct Stream URL (`Kopiraj URL adresu`):**
  - Available via toolbar button, accessible `ContextMenu` (Right-Click / `Shift+F10` / Menu key), and keyboard shortcut (`Ctrl+Shift+C`). Copies the real audio stream URL with NVDA/JAWS confirmation and clear error handling when unavailable.
- **Enhanced Station Discovery:**
  - Added **Listen to Random Station (`Slušaj nasumičnu stanicu`)** button in the main header (`Ctrl+L`).
  - Added search scope selector (**All**, **Station name**, **Country**, **Genre**) with screen-reader result count announcements.
  - Added **Back (`Nazad`, `Alt+Left` / `Escape`)** button restoring previous section and facet selection.
- **Voice Commands (`Glasovne komande`):**
  - Built-in local speech recognition (`NAudio` + `Whisper.net`) supporting **Serbian (`sr-RS`, priority)** and **English (`en-US`)**.
  - Dedicated **Voice Commands** button (`Ctrl+Shift+V`) on the main window with explicit Start/Stop listening, live microphone status badge, language selector, and full support for playback, volume, mute, next/previous station, playing specific stations (e.g., *"Pusti Radio Beograd"*), opening favorites/settings, and closing the application.
  - Strict privacy: the microphone never listens unless explicitly enabled, and the app works completely without a microphone with accessible notifications.
- **Expanded Worldwide Station Catalog & Categories:**
  - Organized across **Continents**, **Countries**, **Cities**, **Music Genres**, **Languages**, and 6 program **Categories** (**National**, **Local**, **News**, **Music**, **Sports**, **Entertainment**).
  - Rich coverage across Serbia, Bosnia & Herzegovina, Croatia, Montenegro, North Macedonia, Slovenia, Germany, Austria, Switzerland, France, Italy, UK, USA, Canada, Australia, and worldwide via the live Radio Browser API.
  - Added City search scope, **Check Stream Availability**, **Load New Stations**, **Remove Duplicates & Broken**, and **Active stations only** filtering.
- **Fixed Settings Save & Auto-Close (`Sačuvaj promene`):**
  - Atomic settings persistence: clicking **Save Changes** immediately writes all modified options to disk, closes the Settings dialog automatically, and returns focus to the main window. If saving fails, the dialog stays open and displays an accessible error announcement.
- **Auto-Update & Separate Manual Download (GitHub Releases):**
  - **Check and Install Update (`Proveri i instaliraj ažuriranje`, `Ctrl+U`):** checks official GitHub Releases, displays release notes, shows download progress, verifies SHA-256 and EXE/ZIP integrity, and safely restarts for installation.
  - **Download New Version (`Preuzmi novu verziju`):** separate button opening the official GitHub Releases page for manual download of `Dare World Radio 2.2.0 Setup.exe` and `Dare World Radio 2.2.0 Portable.zip`.

---

## What's New in 2.1.0

- **Radio Program Recording (`Recordings` / `Snimci`):**
  - Independent recording engine (LibVLC) with **Start Recording** and **Stop Recording** controls, live status badge, duration timer, and file size indicator.
  - **MP3** recording with selectable bitrate (**128 kbps**, **192 kbps**, **320 kbps**).
  - **AVI** support **only** when the source stream genuinely contains video; audio-only internet radio streams clearly notify the user instead of creating fake video files.
  - Automatic naming (`StationName_YYYY-MM-DD_HH-mm-ss.mp3`), optional custom name, custom recordings folder picker, built-in playback of saved recordings, rename, delete, open folder, duplicate-recording protection for the same station, stream-drop preservation, and safe finalization on app close.
- **Automatic GitHub Releases Updater:**
  - Checks `https://github.com/daretadija-code/dare-world-radio` automatically on startup (configurable) and manually from **Settings → Updates** or **About**.
  - Shows release notes, version comparison, and **Update Now** / **Later** actions.
  - Strictly validates official GitHub repository download URLs and verifies **SHA-256** checksums before installation.
  - Supports both **Installer (EXE)** and **Portable (ZIP)** editions while preserving all user settings, favorites, database, and recordings, including automatic **rollback** on failure for Portable updates.
- **Support Development (Voluntary Donations):**
  - Accessible **Support Development** menu item and button inside **About** with voluntary PayPal donation link (`dare.tadija@gmail.com`), one-click copy email button, and recommended minimum amounts (`5 EUR`, `5 USD`, `10 KM (BAM)`, `600 RSD`). The application remains 100% free with zero locked features.

---

## Key Features

- **Worldwide Station Catalog (Radio Browser API):** Automatically downloads and caches active internet radio stations in a local SQLite database (`WAL` mode). Supports offline viewing of saved stations and manual refresh (`Ctrl+R`) without overwriting favorites or custom stations.
- **Built-in LibVLC Audio Engine:** Plays **MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS, and HLS** streams directly via embedded LibVLC (no separate VLC installation required). Includes ICY track metadata (`NowPlaying` / title / artist), automatic reconnection, and optional automatic failover to an alternative stream for the same station.
- **Browse & Search:** Always-available search bar with filters and pagination across **Home**, **All Stations**, **Countries**, **Continents**, **Cities**, **Music Genres**, **Languages**, and **Popular Stations** (*Most Popular*, *Most Played*, *Recently Added*).
- **Favorites, Custom Stations, Recordings & Listening History:**
  - Organize **Favorite Stations** into custom categories with manual reordering.
  - Add, edit, remove, and test custom radio streams in **My Radio Stations**.
  - Record live radio shows into MP3 (128/192/320 kbps) and manage/play them in **Recordings**.
  - Browse or clear chronological **Listening History**, or disable history logging in Privacy settings.
- **Themes & Multilingual Interface:**
  - 5 built-in themes: **Light**, **Dark**, **Blue**, **Green**, and **High Contrast**, plus real-time font scaling.
  - System Tray minimization support and optional launch at Windows startup.
  - 17 UI languages (18 locale variants including both Serbian scripts): **Serbian (Latin & Cyrillic)**, **English**, **German**, **French**, **Spanish**, **Italian**, **Russian**, **Croatian**, **Bosnian**, **Slovenian**, **Macedonian**, **Chinese (Simplified)**, **Arabic (RTL)**, **Japanese**, **Portuguese**, **Polish**, and **Turkish**.

---

## Accessibility (NVDA, JAWS & Windows Narrator)

Dare World Radio 2.5.0 is designed for seamless mouse, keyboard, and screen reader operation with **NVDA**, **JAWS**, and **Windows Narrator** via Windows UI Automation (`AutomationProperties`, `HeadingLevel`, and polite/assertive `LiveRegion` announcements that never steal keyboard focus).

| Shortcut | Action |
|---|---|
| `Enter` (in station lists) | Start selected station / stop if already active / switch to newly selected station |
| `Ctrl + F` | Focus search bar |
| `Ctrl + P` | Play or pause |
| `Ctrl + S` | Stop playback |
| `Ctrl + Right` / `Ctrl + Left` | Next / previous radio station |
| `Ctrl + Shift + C` | Copy direct stream URL of selected/current station |
| `Ctrl + L` | Listen to a random station |
| `Ctrl + Shift + V` | Open or close Voice Commands panel |
| `Ctrl + U` | Check for updates on GitHub Releases |
| `Ctrl + Shift + R` | Start or stop recording |
| `Ctrl + E` | Open recordings |
| `Ctrl + Up` / `Ctrl + Down` | Volume up (+5%) / Volume down (-5%) |
| `Ctrl + M` | Mute / unmute |
| `Ctrl + D` | Add or remove station from favorites |
| `Ctrl + R` | Refresh radio station database |
| `Ctrl + H` | Open listening history |
| `Ctrl + O` | Open favorite stations |
| `Shift + F10` / `Menu` | Open station context menu (Play, Copy Stream URL, Favorite, etc.) |
| `F6` | Move focus between main panels (Navigation → Search → Facets → Station List → Player) |
| `Alt + Left` / `Escape` | Close notification or return to previous selection |

All keyboard shortcuts can be customized in **Settings → Keyboard Shortcuts** (Tab 10), and the complete accessible user guide is built into **Settings → Help** (Tab 9).

---

## Download & Installation

Official builds are published on [GitHub Releases](https://github.com/daretadija-code/dare-world-radio/releases). Both packages are self-contained for **Windows 10 / Windows 11 (64-bit / x64)** and do not require installing .NET or VLC separately.

### 1. Installer Version (`Dare World Radio 2.5.0 Setup.exe`)
1. Download **`Dare World Radio 2.5.0 Setup.exe`** from the [latest release](https://github.com/daretadija-code/dare-world-radio/releases/latest).
2. Run the installer (it automatically detects your Windows OS language with manual switching available on the Welcome page), choose the installation folder, and optionally create Desktop and Start Menu shortcuts.
3. Launch **Dare World Radio** from the Start Menu or Desktop shortcut.
4. User data (local SQLite database, settings, recordings, navigation cursor state, and logs) is stored strictly locally in `%LOCALAPPDATA%\Dare World Radio`.
5. You can uninstall the program at any time via **Windows Settings → Apps**.

### 2. Portable Version (`Dare World Radio 2.5.0 Portable.zip`)
1. Download **`Dare World Radio 2.5.0 Portable.zip`** from the [latest release](https://github.com/daretadija-code/dare-world-radio/releases/latest).
2. Extract the entire `Dare World Radio Portable` folder to any directory or USB flash drive (keep all files and subfolders together, including `portable.flag`, `libvlc`, and `Resources`).
3. Run **`Dare World Radio Portable.exe`**.
4. All application data (station database, favorites, history, recordings, settings, and logs) is stored locally inside the portable folder's `Data` directory (cursor state automatically stays on local disk if the portable folder is inside OneDrive or another cloud-synced folder).

---

## Documentation

Full project documentation is included in the [`Documentation/`](Documentation/) folder:
- [Changelog (`CHANGELOG.md`)](CHANGELOG.md)
- [User Manual (`Documentation/Korisnicko_uputstvo.md`)](Documentation/Korisnicko_uputstvo.md)
- [Technical Documentation (`Documentation/Tehnicka_dokumentacija_i_nadogradnje.md`)](Documentation/Tehnicka_dokumentacija_i_nadogradnje.md)
- [Libraries & Licenses (`Documentation/Biblioteke_i_licence.md`)](Documentation/Biblioteke_i_licence.md)

---

## Support Development

Dare World Radio is completely free to use. Voluntary donations are optional and never unlock or restrict features.  
If you would like to support further development by **Darko Tadić**, recommended minimum amounts are **5 EUR / 5 USD / 10 KM (BAM) / 600 RSD** via PayPal: **`dare.tadija@gmail.com`**.

---

## Third-Party Libraries & Licenses

Dare World Radio 2.5.0 is free for personal and non-commercial use. The full end-user license agreement is available in all 17 languages inside the installer (`Installer/Licenses/`) and within the application.

Third-party open-source components used:
- **.NET 8 & WPF** (Microsoft) — MIT License
- **CommunityToolkit.Mvvm 8.4.0** (Microsoft / .NET Foundation) — MIT License
- **LibVLCSharp 3.9.1** & **VideoLAN.LibVLC.Windows 3.0.21** (VideoLAN) — GNU LGPL v2.1 (dynamically linked)
- **Microsoft.Data.Sqlite 8.0.11** (Microsoft) — MIT License
- **SQLite (`SQLitePCLRaw`)** — Public Domain / Apache 2.0
- **Radio Browser API** (`https://www.radio-browser.info/`) — Public Domain / CC0
- **xUnit 2.9.2** (test project) — Apache 2.0
- **Inno Setup 6** (installer packaging) — Inno Setup License

See [`Documentation/Biblioteke_i_licence.md`](Documentation/Biblioteke_i_licence.md) for complete license details.

---

## Author & Contact

- **Author:** Darko Tadić
- **Email / PayPal:** dare.tadija@gmail.com
- **Telegram:** https://t.me/Dare988
- **GitHub:** https://github.com/daretadija-code/dare-world-radio
- **Copyright:** © 2026 Darko Tadić

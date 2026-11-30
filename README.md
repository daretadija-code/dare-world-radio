# Dare World Radio 2.1.0

**Dare World Radio** is a free, accessible Windows desktop internet radio player built with C#, .NET 8 (WPF, MVVM), LibVLCSharp, SQLite, and the Radio Browser API. It enables fast browsing, reliable streaming, independent radio recording, automatic GitHub updates, and full keyboard navigation with screen reader support for **NVDA**, **JAWS**, and **Windows Narrator**.

- **Version:** 2.1.0
- **Author:** Darko Tadić
- **Supported OS:** Windows 10 and Windows 11 (64-bit / x64)
- **Download:** [GitHub Releases](https://github.com/daretadija-code/dare-world-radio/releases)
- **Changelog:** [CHANGELOG.md](CHANGELOG.md)
- **License:** Free for personal and non-commercial use (no registration, no ads)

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
  - 8 UI languages: **Serbian (Latin)**, **Serbian (Cyrillic)**, **Croatian**, **Bosnian**, **English**, **German**, **French**, and **Russian**.

---

## Accessibility (NVDA, JAWS & Windows Narrator)

Dare World Radio 2.1.0 is designed for complete mouse-free operation and full compatibility with **NVDA**, **JAWS**, and **Windows Narrator** via Windows UI Automation (`AutomationProperties`, `HeadingLevel`, and polite/assertive `LiveRegion` announcements that never steal keyboard focus).

| Shortcut | Action |
|---|---|
| `Ctrl + F` | Focus search bar |
| `Ctrl + P` | Play or pause |
| `Ctrl + S` | Stop playback |
| `Ctrl + Shift + R` | Start or stop recording |
| `Ctrl + E` | Open recordings |
| `Ctrl + Up` / `Ctrl + Down` | Volume up (+5%) / Volume down (-5%) |
| `Ctrl + M` | Mute / unmute |
| `Ctrl + D` | Add or remove station from favorites |
| `Ctrl + R` | Refresh radio station database |
| `Ctrl + H` | Open listening history |
| `Ctrl + O` | Open favorite stations |
| `Enter` | Play selected station or recording |
| `F6` | Move focus between main panels (Navigation → Search → Station/Recording List → Audio) |
| `Escape` | Close dialog/notification or return to previous view |

All keyboard shortcuts can be customized in **Settings → Accessibility**.

---

## Download & Installation

Official builds are published on [GitHub Releases](https://github.com/daretadija-code/dare-world-radio/releases). Both packages are self-contained for **Windows 10 / Windows 11 (64-bit / x64)** and do not require installing .NET or VLC separately.

### 1. Installer Version (`Dare World Radio Setup.exe`)
1. Download **`Dare World Radio Setup.exe`** from the [latest release](https://github.com/daretadija-code/dare-world-radio/releases/latest).
2. Run the installer, choose the installation folder, and optionally create Desktop and Start Menu shortcuts.
3. Launch **Dare World Radio** from the Start Menu or Desktop shortcut.
4. User data (local SQLite database, settings, recordings, and logs) is stored in `%LOCALAPPDATA%\Dare World Radio`.
5. You can uninstall the program at any time via **Windows Settings → Apps**.

### 2. Portable Version (`Dare World Radio Portable.zip`)
1. Download **`Dare World Radio Portable.zip`** from the [latest release](https://github.com/daretadija-code/dare-world-radio/releases/latest).
2. Extract the entire `Dare World Radio Portable` folder to any directory or USB flash drive (keep all files and subfolders together, including `portable.flag`, `libvlc`, and `Resources`).
3. Run **`Dare World Radio Portable.exe`**.
4. All application data (station database, favorites, history, recordings, settings, and logs) is stored locally inside the portable folder's `Data` directory.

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

Dare World Radio 2.1.0 is free for personal and non-commercial use. The full end-user license agreement is available inside the installer (`Installer/Licenses/`) and within the application.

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

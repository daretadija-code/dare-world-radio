## [4.7.1] - 2026-12-31 (Windows, Android & Linux — Favorites Navigation, Auto-Skip & Linux Packaging)
- **Fixed Next / Previous Navigation in Favorites (including single-favorite queues)**: Added `PlaybackQueueNavigator` to handle 0, 1, and multi-station Favorites queues cleanly across Windows, Android, and Linux. When only one station is saved in Favorites (for example, AVAZ Radio), pressing **Next** or **Previous** now seamlessly transitions to a different working station from the main catalog (with clear NVDA / TalkBack / Orca announcements) instead of staying stuck on the same station. Multi-favorite queues deduplicate by UUID and wrap cleanly without ever repeating the current station.
- **Fixed Automatic Skipping of Broken Radio Streams (`AutoSkipBrokenStation`)**: Fully wired `AutoSkipBrokenStation` on Windows and Linux and resolved all Android auto-skip gaps (`hasMultipleInQueue()` single-station block, missing connect/buffering watchdog when `AutoReconnect` is off, `STATE_ENDED` drops, invalid URLs / start exceptions, and slow multi-retry delays on initially dead servers). Added `AutoSkipCoordinator` / `StationAutoSkipCoordinator` with offline protection, consecutive skip loop guard (max 10), failed-station deduplication, and automatic catalog fallback when all stations in the active queue fail.
- **Improved Broken Stream Detection**: Added unexpected LibVLC `Stopped` recovery and per-session drop-handling guards on Windows and Linux, plus `StreamConnectTimeoutSeconds` wiring and permanent Media3 HTTP/parsing error fast-fail on Android.
- **Fixed Closed ComboBox Screen Reader Announcements for JAWS (and NVDA / Narrator)**: Replaced all 62 Windows `ComboBox` controls (Continent, Country, City, Genre, Language, Category, Sort, Search Scope, Settings, and Dialogs) with `AccessibleComboBox` (`AccessibleComboBoxAutomationPeer : ComboBoxAutomationPeer, IValueProvider`). Closed non-editable ComboBoxes now expose UIA `ValuePattern` (`IsReadOnly = true`, `Value = current selection`), raise UIA `ValueProperty` change notifications when arrowing Up/Down without opening the dropdown, set exact resolved `AutomationProperties.Name` on every `ComboBoxItem` (including `DisplayMemberPath` and explicit `ComboBoxItem` content), rename the template popup to `PART_Popup`, and mark the decorative `▾` arrow glyph as `AutomationProperties.AccessibilityView="Raw"`.
- **Precise Linux Packages & Three-Platform Repository Sync**: Added native `.rpm` packaging (`Installer/build-rpm.sh`) alongside upgraded `.deb`, `.AppImage`, and Portable `.tar.gz` scripts, Arch `PKGBUILD`, Flatpak manifest, Linux `AGENTS.md`, `RPM` download stats tracking across all 3 platforms, and synchronized `version-history.json` (56 releases) and all 27 localizations.

## [4.7.0] - 2026-12-29 (Final Planned 2026 Release - Windows, Android & Linux)
- **What's New - Per-Section Copy Buttons**: Every published version in the What's New tab (both Main Window and Settings Tab 13) is now organized into clear sections (*What's New*, *What's Fixed*, *What's Changed*, *What's Removed*), each with its own dedicated **Copy** (*Kopiraj*) button that copies the complete section text to the clipboard.
- **Full NVDA / JAWS / Narrator Accessibility**: Version-qualified UIA names on every section Copy button, spoken confirmation announcing the copied section and version, retry-safe Windows clipboard writes, Linux platform filter parity in the Main Window What's New view, and collapsed-Expander UIA guarding preserving 4.6.9 NVDA startup performance.
- **Three-Platform Parity**: Synchronized ersion-history.json (all 55 releases including 4.6.8, 4.6.9, and 4.7.0), unified section layout, and 27-language localization across Windows, Android, and Linux.
## [4.6.9] - 2026-12-29 (Windows)

### Fixed (Windows — NVDA Screen Reader Startup Stability)
- **Fixed NVDA screen reader freezing when launching Dare World Radio on Windows**:
  - **Eliminated `SplashWindow` ↔ `MainWindow` UIA startup deadlock (`App.xaml.cs`, `SplashWindow.xaml.cs`)**: Automatically skips the visual splash overlay whenever a Windows screen reader (`SPI_GETSCREENREADER`) is active, hides `SplashWindow` completely from the WPF UIA tree (`SilentSplashAutomationPeer`), and closes it immediately without fade animations overlapping `MainWindow` activation.
  - **Eliminated WPF + WinForms `NotifyIcon` & WinRT SMTC startup interop deadlock (`App.xaml.cs`, `MainWindow.xaml.cs`)**: Deferred WinForms `TrayIconService.Initialize` and WinRT `WindowsMediaControlsService.Attach` (SMTC + global media hotkeys) to `DispatcherPriority.ContextIdle` after `MainWindow` completes its first frame and UIA stabilization, and moved per-user `dareworldradio://` Registry registration off the UI thread.
  - **Stopped premature LibVLC/WASAPI initialization at app launch (`MainViewModel.cs`, `RadioPlayerService.cs`)**: Removed eager `RadioPlayerService.InitializeAsync()` during app startup so launching Dare World Radio never opens a WASAPI `mmdevice` audio session or writes `ISimpleAudioVolume` while NVDA announces the newly opened window (avoiding WASAPI Audio Ducking races). LibVLC initializes seamlessly on-demand on first playback while preserving pre-configured audio device, mono, and volume settings.
  - **Eliminated startup UI thread & UIA tree overload (`MainViewModel.cs`, `MainWindow.xaml.cs`, `App.xaml.cs`)**: Deferred parsing `Catalog/version-history.json` and instantiating 530+ non-virtualized What's New `Expander` controls until opening *What's New*, deferred loading 2,000+ off-screen FilterBar `ComboBox` items until entering filtered views, switched Home station lists to batched `BulkObservableCollection`, eliminated redundant `UpdateLayout()` startup focus passes, and enabled `Switch.System.Windows.Automation.Peers.ItemAutomationPeerKeepsItsItemAlive` for .NET 8 WPF UIA stability.
- **Platform Scope**: Windows-only update (`releasePlatform: "windows"`). Android and Linux versions remain completely untouched at `4.6.7`. Includes all `4.6.8` playback-start NVDA fixes and preserves all existing Windows features, settings, shortcuts, calibrated volume, equalizer, recording, and accessibility.

## [4.6.8] - 2026-12-29 (Windows)

### Fixed (Windows — NVDA Screen Reader Stability)
- **Fixed NVDA screen reader freezing when starting a radio station on Windows**:
  - **Eliminated LibVLC native callback re-entrancy (`RadioPlayerService`)**: All LibVLC native event handlers (`OnMediaOpening`, `OnMediaBuffering`, `OnMediaPlaying`, `OnMediaPaused`, `OnMediaStopped`, `OnMediaEndReached`, `OnMediaEncounteredError`, `OnMediaMetaChanged`) now return immediately from LibVLC's `libvlc_event_manager` thread and execute LibVLC native calls (`Volume`, `Mute`, `Meta`, `Tracks`, `Statistics`, `SubItems`) on a strictly FIFO-serialized worker queue. Redundant WASAPI `ISimpleAudioVolume` writes are skipped when volume/mute already match target values, eliminating contention with NVDA WASAPI audio ducking.
  - **Eliminated WPF UIA `LiveRegionChanged` event bursts (`AccessibilityService`)**: Rapid polite startup announcements (`Connecting` → `Buffering` → `Playing`) are now thread-safely coalesced (120 ms window, 150 ms minimum UIA raise interval) and dispatched at `DispatcherPriority.Background` with re-entrancy and loaded-state guards, while assertive error announcements remain immediate and initial track-metadata reads are gently spaced after playback start.
  - **Eliminated focused `ListBoxItem` UIA `NameProperty` churn (`MainViewModel`)**: Transient buffering percentage updates no longer mutate `RadioStation.AccessibleLabel` on the currently focused station item; last-played settings persistence is offloaded off the WPF UI thread without unnecessary Windows Registry writes (`SettingsService`).
  - **Coalesced & deduplicated Windows Shell SMTC and System Tray IPC (`WindowsMediaControlsService`, `TrayIconService`, `MainWindow`)**: Identical SMTC/Tray snapshots are skipped and rapid startup bursts are coalesced at `Background` priority so cross-process COM RPC / `Shell_NotifyIconW` calls never stall the WPF STA thread during NVDA UIA queries.
  - **Zero-layout decorative equalizer indicator (`AudioEqualizerIndicator`)**: Replaced 7 Hz `Height` layout mutations with GPU-only `ScaleTransform.ScaleY`, excluded the decorative control and its child bars from the WPF UIA tree (`OnCreateAutomationPeer`), and paused its background animation timer automatically when a Windows screen reader (`SPI_GETSCREENREADER`) is active.
- **Platform Scope**: Windows-only update (`releasePlatform: "windows"`). Android and Linux versions remain completely untouched at `4.6.7`. All existing Windows features, settings, shortcuts, calibrated volume, equalizer, recording, and accessibility remain preserved.

## [4.6.7] - 2026-12-29

### Added & Improved
- **Restored & Unified Copy Stream URL (Windows, Linux & Android)**:
  - Unified `Kopiraj URL adresu` / `Copy Stream URL` option across all 27 languages on Windows, Linux, and Android.
  - Accessible in every station context menu (`Apps` / `Shift+F10` / right-click) across Home, All Stations, Favorites, My Stations, and Listening History with `Ctrl+Shift+C` gesture shown and explicit station binding.
  - Added `Copy Stream URL` item to the Classic Top Menu Bar (`Stations`) and to the `Now Playing` window (plus `Ctrl+Shift+C` shortcut inside Now Playing).
  - Enhanced direct stream URL resolution with automatic fallback (`ActiveResolvedStreamUrl` -> `UrlResolved` -> `Url` -> `BackupUrl1` -> `BackupUrl2`) and clear NVDA / JAWS / Narrator confirmation announcements.
- **Version History**: Unified `version-history.json` updated to `4.6.7` across Windows, Android, and Linux.

## [4.6.6] — 2026-12-29 (Potpuna sinhronizacija tri platforme / Full Three-Platform Sync)

### Potpuno usklađivanje Windows, Android i Linux verzija (Statistika, Šta je novo i Ažuriranja)
- **Kartica 14 — Statistika preuzimanja i ažuriranja (Izabrano 14 od 30):** Proširena postojeća kartica (bez dupliranja) objedinjenom GitHub statistikom preuzimanja za sve tri platforme — **Windows** (Setup EXE, Portable ZIP, Update ZIP), **Android** (APK) i **Linux** (`.deb`, `.AppImage`, Portable `.tar.gz`), sa brojem preuzimanja i datumom za svaku platformu, poređenjem po verzijama, kompletnom istorijom svih objavljenih izdanja, kopiranjem sažetka i CSV izvozom.
- **Kartica 13 — Šta je novo:** Jedinstveni `version-history.json` sinhronizovan na Windowsu, Androidu i Linuxu sa kompletnom istorijom svih izdanja (v1.0.0 – v4.6.6), prikazom novina za Windows, Android, Linux i zajedničke izmene, dodatim filterom **Linux** pored postojećih filtera i kopiranjem pojedinačnih ili svih verzija.
- **Kartica 8 — Ažuriranja:** Pored automatske provere ažuriranja, proširena sekcija direktnih linkova za ručno preuzimanje paketa za sve tri platforme (**Windows Setup EXE / Portable ZIP**, **Android APK**, **Linux `.deb` / `.AppImage` / Portable `.tar.gz`**) uz jasne instalacione postupke za svaku platformu.
- **Pristupačnost i stabilnost:** Očuvana potpuna pristupačnost za **NVDA**, **JAWS**, **Windows Narrator**, **TalkBack** i **Orca / AT-SPI2**, bez uklanjanja postojećih opcija ili funkcionalnosti.

## [4.6.5] — 2026-12-28 (Završna ispravka zvuka za 2026. / Final 2026 Audio Fix)

### Ispravljena jačina zvuka na Windowsu (LibVLCSharp / WASAPI) i Androidu (Media3 ExoPlayer)
- **Windows — rešen stvarni uzrok tihog zvuka u LibVLC-u (`RadioPlayerService.MapUiVolumeToLibVlcVolume`):** Utvrđeno je da LibVLC 3.0.21 (`--aout=mmdevice`) primenjuje strmu kubnu krivu `(v / 100)^3` pri prosleđivanju jačine zvuka Windows WASAPI sesiji (`ISimpleAudioVolume`), zbog čega je klizač na 50% davao svega 12,5% amplitude (`-18,1 dB`), a na 70% tek 34,3% (`-9,3 dB`). Uvedeno je precizno perceptivno mapiranje koje kompenzuje kubno prigušenje bez ikakvog digitalnog izobličenja: `0% → 0.000`, `30% → 0.176 (-15,1 dB, tiho)`, `50% → 0.373 (-8,6 dB)`, `70% → 0.593 (-4,5 dB, normalno i dovoljno glasno)`, `100% → 1.000 (0,0 dB, čista puna snaga bez krčanja)`.
- **Windows — ispravljena doslednost jačine zvuka pri pokretanju i promeni stanice:** Sve tačke primene zvuka (`InitializeAsync`, `StartMediaInternalAsync`, `PlayLocalFileAsync`, `ApplyVolumeAndMuteToPlayer`, `SetVolume`, `ApplyVolumeBoost`, `StopAsync`) sada koriste isto kalibrisano mapiranje, pa `ApplyVolumeAndMuteToPlayer` više ne briše skaliranje ni `VolumeBoost` nakon otvaranja WASAPI izlaza. Maksimalni `VolumeBoost` ograničen je na bezbedan opseg bez krčanja.
- **Android — ispravljena jačina zvuka i prelazi u `RadioPlaybackService` (Media3 ExoPlayer):** Ispravljena greška u `onMediaItemTransition` zbog koje je pri promeni stanice jačina ostajala zaglavljena na `15%` ciljne jačine; `startSoftFadeIn` sada prati trenutni klizač u realnom vremenu i odmah se prekida pri ručnom podešavanju; podrazumevana jačina plejera postavljena na `70%` sa glatkim skaliranjem `0–100%` (čistih `1.0f` na `100%` bez krčanja), a ALC cilj u `RadioAudioDspProcessor` usklađen na `-14 dBFS` (`0.20f`) sa zaštitom od izobličenja.
- **Podrazumevana jačina zvuka 70% na obe platforme:** Postavljena je kao podrazumevana za nove instalacije (postojeća podešavanja korisnika ostaju netaknuta), uz poštovanje opcije `RestoreLastVolumeOnStartup`. Sve ostale funkcije, dizajn, podešavanja i katalog od 85.002 radio-stanice ostaju potpuno nepromenjeni.

## [4.6.4] — 2026-12-28 (Završno izdanje za 2026. / Final 2026 Edition)

### Dvosmerna sinhronizacija Windows ↔ Android, popravljena prijava i registracija, i 150 novih opcija kroz svih 30 kartica
- **Potpuna dvosmerna sinhronizacija omiljenih radio-stanica (Windows ↔ Android):** Windows i Android sada koriste potpuno isti zajednički servis za naloge i sinhronizaciju (ugrađeni **Dare World Radio Cloud preko GitHub privatnog Gist-a** bez potrebe za dodatnim serverom + opcija prilagođenog **Cloudflare Sync Relay** servera). Stanice i kategorije dodate na Windowsu automatski postaju dostupne na Androidu i obrnuto, uključujući sinhronizaciju uklonjenih stanica putem 30-dnevne istorije brisanja i automatsku sinhronizaciju pri izmenama i pokretanju.
- **Popravljeno prijavljivanje i kreiranje naloga (`FavoritesSyncWindow` + Android `FavoritesCloudSyncDialog`):** Potpuno lokalizovan prozor *Sinhronizacija* (uklonjeni engleski natpisi: *Sign in* → **Prijavi se**, *Create Account* → **Kreiraj nalog**, *Sync Favorites Now* → **Sinhronizuj omiljene sada**, *Sign Out* → **Odjavi se**). Dugme **Prijavi se** otvara stvarnu stranicu za prijavljivanje u podrazumevanom pregledaču i završava autentifikaciju sa DPAPI šifrovanjem tokena, a dugme **Kreiraj nalog** otvara stranicu za registraciju naloga.
- **Proširenje svih 30 kartica podešavanja (+150 novih funkcionalnih opcija):** Svih 30 postojećih kartica podešavanja na Windowsu i Androidu analizirano je i prošireno sa po **5 novih, tematski usklađenih, funkcionalnih i pristupačnih opcija** (ukupno **150 novih opcija**), bez menjanja namene kartica i bez uklanjanja postojećih funkcija.
- **Potpuna lokalizacija (27 jezika) i pristupačnost (NVDA/JAWS/Narrator + TalkBack):** Sve nove i postojeće kontrole prevedene su na svih 27 podržanih jezika (sa posebnom pažnjom na srpsku latinicu i srpsku ćirilicu) i usklađene sa čitačima ekrana, tastaturnom navigacijom i živim najavama statusa.
- **Očuvane sve postojeće funkcije i katalog:** Reprodukcija radio-stanica, snimanje, ekvilajzer, zakazivanja i zajednički katalog od **85.002 proverene radio-stanice** ostaju netaknuti i stabilni za završetak 2026. godine.

## [4.6.3] — 2026-12-27 (Novogodišnje izdanje / New Year's 2026 Edition)

### Izbor e-mail klijenta pri predlaganju nove radio-stanice + Radio Trista (Windows + Android)
- **Izbor e-mail klijenta na Windowsu (`SubmitStationWindow`):** Rešen problem otvaranja e-pošte prilikom predlaganja nove radio-stanice. Korisnik sada direktno u dijalogu *Predloži novu radio-stanicu* može izabrati između **podrazumevane Windows aplikacije za e-poštu**, **Microsoft Outlooka** (podržava i klasični `OUTLOOK.EXE` i novi Outlook za Windows `olk.exe`) i **Mozilla Thunderbirda** (`thunderbird.exe` sa punom UTF-8 podrškom za srpska slova i ćirilicu). Izbor se automatski pamti u podešavanjima, potpuno je pristupačan za NVDA, JAWS i Narrator, a ukoliko izabrani klijent nije instaliran nudi bezbedan prelazak na podrazumevanu Windows aplikaciju bez gubitka unetih podataka.
- **Pouzdan izbor e-mail klijenta na Androidu (`SubmitStationDialog`):** Dodat pristupačan (TalkBack) izbor e-mail klijenta pri predlaganju nove radio-stanice (*Podrazumevana / sistemski izbor aplikacije za e-poštu*, *Microsoft Outlook*, *Mozilla Thunderbird*), dodate `<queries>` deklaracije u `AndroidManifest.xml` za Android 11+, korišćenje `ACTION_SENDTO` (`mailto:`) sa sistemskim biračem (`Intent.createChooser`) i automatsko kopiranje predloga u privremenu memoriju ako nijedna aplikacija za e-poštu nije instalirana.
- **Nova radio-stanica u zajedničkom katalogu (85.002 stanice):** Dodata uživo proverena stanica **Radio Trista** (Nemačka, Hamburg, jezik: nemački, 320 kbps MP3, `https://radiotrista.sp.radio.fm/stream` sa rezervnim linkovima, na predlog korisnika Zlatka Salihovića) — identično sinhronizovana na Windowsu i Androidu.
- **Novogodišnje izdanje 2026:** Poslednje stabilno ažuriranje Dare World Radio za 2026. godinu za Windows i Android — sa svim postojećim funkcionalnostima, 27 jezika, 30 kartica podešavanja i jedinstvenim zajedničkim katalogom od 85.002 proverene radio-stanice u potpunosti očuvanim.

## [4.6.2] — 2026-12-27

### Jedinstveni zajednički JSON katalog (Windows + Android)
- **Jedinstveni centralni JSON katalog (Catalog/stations_catalog.json.gz):** Windows i Android verzija sada koriste potpuno isti, SHA-256 verifikovani centralni katalog u JSON formatu sa **85.001 radio-stanicom**, **244 države** i **3.968 gradova** (i deterministički izgrađene identične SQLite baze za brzo pokretanje).
- **Rešena sinhronizacija bez Radio Browser API-ja:** Ručno osvežavanje i automatsko ažuriranje kataloga na Windowsu i Androidu sada sinhronizuju isti centralni JSON katalog i kuratorske izmene (sa strimovanim parsiranjem i malom potrošnjom RAM-a na Androidu 11+), čuvajući sve omiljene stanice, prilagođene stanice i istoriju slušanja.
- **Ujedinjavanje i proširenje kataloga:** Primenjene sve kuratorske dopune, usklađene 23 kuratorske stanice, uklonjeno 67 zastarelih/dupliranih unosa, ažuriran **Sputnjik radio** (Srbija, Beograd, 
ews, talk, 128 kbps MP3 sa rezervnim strimom) i dodate tačno **373 nove uživo proverene radio-stanice** prikupljenih bez Radio Browser API-ja (adiosrbije.com, adiostanice.org, adiostanica.com, lemon-radio.com, uzivoradio.net, adiofm.rs).
## [4.6.0] - 2026-12-25
### Final Major Feature Release for 2026 & January 2027 (Windows & Android)
- **30 Functional, Accessible Settings Tabs on Both Platforms**: Expanded Settings from 23 to 30 complete tabs across Windows and Android, adding **24. Network & Connection Quality**, **25. Audio Output & Volume Control**, **26. Background Operation & Power**, **27. Storage, Cache & Space**, **28. Cross-Device Data Transfer**, **29. Privacy & Permissions**, and **30. Diagnostics & Reporting** — all localized across 27 languages and accessible via NVDA, JAWS, Narrator, and TalkBack.
- **Safe Default Player Volume Changed to 50%**: Changed default startup volume from 75% to 50% on both Windows and Android for new installations while preserving existing users' saved volume preferences and never altering Android system volume.
- **Multi-Source Catalog Expansion (`84,672` Verified Stations, `244` Countries, `4,063` Cities)**: Restored & curated-pinned **Radio Klik FM Kula** (`Serbia – Kula`), discovered and added live-verified **Soko Radio Ljubovija** (`Serbia – Ljubovija`, `https://srv.mediastriming.com/8002/stream`), and added +163 live-verified stations from independent sources (**SomaFM**, **Xiph Icecast Directory**, **Radio Browser**, and curated broadcasters) synced identically across Windows and Android.
- **Station Context Menu & Accessibility Verification**: Verified full keyboard-accessible Station Context Menu on Windows (`Apps` key, `Shift+F10`, right-click, Up/Down/Enter/Escape) and TalkBack-accessible station actions on Android (long-press and 3-dots menu) across all station views.

## [4.3.5] - 2026-12-23
### Fixed, Added & Unified (Windows & Android)
- **Critical Android Crash Fix (Artist & Song Title Display)**: Identified and eliminated the exact crash occurring ~1.5 seconds into playback on Android whenever "Show artist and song title" was enabled. `RadioPlaybackService.startLiveIcyPollerForCurrentMedia()` was calling `exoPlayer?.currentMediaItem` from `Dispatchers.IO`, triggering Media3's `IllegalStateException: Player is accessed on the wrong thread`. Replaced cross-thread player access with `@Volatile activeStationUuid` updated on the main thread, added `CoroutineExceptionHandler` and defensive `runCatching` guards, and preserved full live artist/song recognition.
- **23-Tab Settings & Playback Enhancements (Windows & Android)**: Added Playback Buffer Profiles (Fast 5s / Balanced 15s / Stable 30s), configurable Max Reconnect Attempts (1–10), Auto-Skip Broken Station, Soft Fade-in toggle, Stream Error notifications, Song Change TalkBack announcements, and Listening History Limits (50/100/250/500) on Android; added Stream Connection Timeout (5–30 s), Sleep Timer Fade-Out, and Confirm Before Removing Favorite on Windows.
- **27 Complete Languages on Both Platforms**: Added Bulgarian (`bg`), Romanian (`ro`), Greek (`el`), and Albanian (`sq`) to both Windows and Android, plus Arabic (`ar`), Japanese (`ja`), and Simplified Chinese (`zh-CN`) to Android, achieving 100% 27-language parity across all 23 settings tabs, menus, dialogs, and accessibility announcements.
- **Shared Central Catalog Expansion (84,518 stations, 243 countries, 4,062 cities)**: Added Radio Banska Kosa (Beli Manastir, Croatia), updated Radio Republike Srpske (RTRS, Banja Luka) to its verified live HTTPS HLS stream (`https://radio.rtrs.tv/radio/live/playlist.m3u8`), and expanded verified Serbian regional and Diaspora radio stations across Germany, Austria, Sweden, USA (Chicago), Canada, and Australia — synced byte-for-byte across Windows and Android.

## [4.2.5] - 2026-12-22
### Added, Fixed & Unified (Windows & Android)
- **Completely Rebuilt Tab 20 of 23 (`Community, About App & Author`)**: Fixed the empty/non-focusable Tab 20 in Windows Settings with focusable read-only cards (`IsReadOnlyCaretVisible="True"`), full NVDA/JAWS/Narrator accessibility, project overview, GPL-3.0 license & donations shortcuts, direct Telegram/WhatsApp/Email/GitHub actions, and copy version/diagnostics.
- **Rich, Inspiring Author Biography (Darko Tadić)**: Added a full, human, professional biography of Darko Tadić across all 23 Windows languages and 20 Android languages (in `Settings -> Community, About App & Author`, `AboutWindow`, and Android `About Author`).
- **Complete Localization (0 Hardcoded Strings, 0 Missing Keys)**: Removed all remaining hardcoded Serbian strings across Windows Settings Tabs 2, 3, and 17–23 and Android Settings Categories 17–22 + TalkBack announcements; added instant **Apply Language Now** and **Detect System Language** buttons on Windows; fixed OS language auto-detection for Swedish, Dutch, Czech, Hungarian, and Ukrainian.
- **Practical Enhancements Across All 23 Settings Tabs (Windows & Android)**: Added working live Sleep Timer start/cancel controls, full Settings JSON Backup & Restore, Listening History CSV Export, Max Reconnect Attempts slider, Confirm Before Exit prompt, Stereo Balance slider & Audio Reset, Personalization Reset & Remember Last Settings Tab, Quick EQ A/B Bypass, Collection Delete, live search filters (Help, Shortcuts, What's New, Android Languages), and Screen Reader / TalkBack / Notification test buttons.

## [4.0.4] - 2026-12-21
### Added, Restored & Unified (Windows + Android)
- **Restored Classic v4.0.1 Top Menu as Default + Live Dual-Menu Switcher (Windows)**: Restored `ClassicMenuBar` from v4.0.1 as the default menu on fresh install and first upgrade to 4.0.4, alongside the original left sidebar + 9 Home Screen cards (`MenuLayoutMode.LegacySidebar`). Users can switch cleanly at any time in `Settings -> Menu Layout` (`TabMenuLayout`), persisted across restarts without touching favorites, history, recordings, or playlists. Upgraded Classic Menu with all 4.0.3/TapinRadio tools (`Pregled 9 izvora i uvoza...`, Equalizer, 16 Themes, Open Station Log, Export Track History CSV, fixed `Ctrl+Shift+A` on Auto Volume).
- **Restored & Structured Live Now Playing (Radio Station / Artist / Song) on BOTH Windows & Android**: Windows Player Bar and `NowPlayingWindow` now display clearly labeled **Radio-stanica**, **Izvođač** (`NowPlayingArtist`), and **Pesma** (`NowPlayingSongTitle`) fields with screen-reader labels. Fixed a real Android bug in `RadioPlaybackService.kt` and `RadioPlayerController.kt` where Media3's follow-up `onMediaMetadataChanged` wiped valid ICY/ID3 artist+song metadata.
- **Complete 68,555-Station Catalog Synced to Android**: Copied the verified 68,555-station catalog (239 countries, 3,947 cities, 0 duplicates, byte-identical SHA-256) from Windows into `Dare World Radio Android` (`catalog.db.bin` + `catalog-manifest.json` + `version-history.json`).
- **TapinRadio-Inspired Additions (Windows)**: Live track history collection (up to 500 recent tracks) with CSV export, Open Station Log shortcut, current track duration counter, and estimated session data used (MB) in the player bar.
- **Preserved 100% of Existing Features**: 10/10 System Tray, 9 Home Cards, 16 Radio Themes, Dedicated Equalizer Tab, Pre-Record Ring Buffer, FLAC/Opus/Original recording, Windows Task Scheduler, 9 source connectors, and 33 keyboard shortcuts.

## [4.0.3] - 2026-12-21
### Added, Fixed & Verified (Windows Database Expansion & 10/10 System Tray)
- **Major Worldwide & Balkan Database Expansion (+5,409 New Verified Stations)**: Expanded database strictly append-only from **63,146** to **68,555** stations across **239** countries (+7 new territories) and **3,947** cities (+52 new cities), while enriching **+2,169** alternative backup stream URLs (`backup_url_1`/`backup_url_2`) on existing stations. Safety audit against pre-merge backup confirmed **0 deleted stations**, **0 modified primary URLs**, **0 duplicate resolved URLs** (`PRAGMA integrity_check = ok`).
- **All 9 Requested Sources Researched & Implemented as Separate Connectors**: Added `RadiokoConnector`, `StreamitterConnector` (canonical `https://streamitter.com/`; notes TLS mismatch on `roulette.streamitter.com` without weakening TLS), `OpenRadioConnector`, `OnlineRadioBoxConnector`, `MyTunerRadioConnector` (API-key ready; no cipher bypass), `WebRadioGuideConnector`, `RadaRadioConnector`, `BalkanRadio24Connector`, and `RadioBalkanUzivoConnector` in `Services/Sources/` with resumable sidecar tracking (`source_import_tracker.db`), UI overview (`SourcesOverviewWindow`), and full documentation (`Documentation/MULTI_SOURCE_INTEGRATION_4.0.3.md`).
- **Binary Audio-Frame Stream Verification**: Verified 10,976 deduplicated candidate streams byte-by-byte (MP3, ADTS AAC, OGG/Opus, FLAC, WAV/RIFF, HLS `#EXTM3U`): **7,606 working**, 14 unstable (retained for review), 3,356 failed (retained in staging for retry).
- **System Tray Hardened to 10/10**: Added Windows `TaskbarCreated` Explorer-restart recovery, preserved `Maximized` window state on restore, safe taskbar fallback when tray icon is unavailable, modal-dialog guard, dynamic tray menu checked state (Play/Pause, Record, Mute), bold default Open item, single left-click restore (when mute-on-left-click is off), screen-reader announcements, and clean `ContextMenuStrip`/`Icon` disposal on exit.

## [4.0.2] - 2026-12-21
### Added, Fixed & Completed (Windows Final Release)
- **Original Sidebar Only + 9 Accessible Home Cards**: Completely removed the alternative top menu bar (`ClassicMenuBar`) and restored the original Dare World Radio left sidebar as the sole main navigation, paired with 9 accessible Home Screen navigation cards (`Alt+F`, `Alt+R`, `Alt+S`, `Alt+O`, `Alt+N`, `Alt+P`, `Alt+A`, `Alt+D`, `Alt+M`).
- **Reliable System Tray + Dedicated Buttons**: Fixed System Tray minimization/restoration (`DispatcherPriority.ApplicationIdle`, `ShowInTaskbar`, `StateChanged`), added dedicated **Minimize to System Tray** and visually emphasized **Exit** buttons, expanded Tray context menu (Open, Play/Pause, Stop, Record, Mute, Exit), live Station + Song tooltip, and wired `MuteOnLeftTrayClick`.
- **16 Original Radio Themes Gallery**: Added a visual gallery of 16 original radio themes in `Settings -> Appearance` with `"Selected: X of 16"` counter and default reset.
- **Equalizer Moved to Settings**: Removed Equalizer from the main header bar and created a dedicated `Settings -> Equalizer` section connected to live LibVLC audio output.
- **Complete Recording & Scheduling**: Implemented genuine `PreRecordRingBuffer` in `LocalStreamProxyService`, wired `OverwriteSameRecordingFile`, wired `FadeOnPlayStopEnabled`, added Recurrence / Mute / End Action / FLAC-Opus-Original / Windows Task Scheduler integration in `ScheduledRecordingWindow`, and fixed `F4` / context menu recording edge cases.
- **Shortcuts & Station Context Menus**: Resolved `F6` conflict (`ToggleAutoVolume` moved to `Ctrl+Shift+A`), updated Help shortcuts summary to all 33 shortcuts, and unified the full station context menu across all station lists (`Apps` / `Shift+F10` / right-click).

## [4.0.1] - 2026-12-21
### Added & Improved (Windows & Android)
- **Original & Alternative Menu Modes**: Restored the original Dare World Radio start menu (left sidebar) as default; alternative TapinRadio-inspired top menu bar remains selectable in Settings -> Menu Layout with all duplicate Alt shortcuts resolved (including Alt+O in Serbian) and verified across all 23 languages.
- **Rich Context-Sensitive Station Menu**: Full Application/Menu key (Apps), Shift+F10, right-click, and Android TalkBack context menu with Quick Add to Favorites / Remove from Favorites (context-sensitive), Record Station (F3), Record Single Song (F4), Schedule Recording (Ctrl+Shift+Q), Play Externally, Open Station Website, Copy Station Name, Copy Stream URL, and Station Properties.
- **Audio & Recording Formats**: Added FLAC (.flac), Opus (.opus), and Original Stream direct copy recording formats via LibVLC without conflicting libraries, plus codec-aware caching for FLAC, Opus, WMA, AAC/HE-AAC, HLS, and MP3.
- **Dedicated Import & Export Section**: Added Import & Export tab in Settings (Windows & Android) supporting single/multi-file import and export across TXT, M3U/M3U8, PLS, TapinRadio-compatible XML, JSON, and CSV.
- **Expanded File Menu & Shortcuts**: Added Open Stream URL, Open Data Folder, Open Recordings Folder, Ctrl+F2 (Play Random Station), and F5 (Toggle Favorite).
# Changelog — Dare World Radio

Sve značajne promene u programu **Dare World Radio** (autor: **Darko Tadić**) dokumentovane su u ovom fajlu.

---

## [4.0.0] - 2026-12-21

### Dodato / Added
- **Novi klasični meni na vrhu** (`Fajl`, `Reprodukcija`, `Stanice`, `Omiljene`, `Snimanje`, `Prikaz`, `Alati`, `Podešavanja`, `Pomoć`) uz 100% očuvan originalni bočni meni i novu karticu **Podešavanja → Izgled i organizacija menija** (sa opcijom „Vrati stari meni“).
- **Ekvilajzer** organizovan u **Podešavanja → Reprodukcija → Ekvilajzer**.
- **Napredno snimanje:** snimanje pojedinačne pesme (`F4`), automatsko snimanje po ključnim rečima (**Wishlist**), lista izuzetaka (**Exclude**), poseban folder po radio-stanici, automatsko generisanje M3U plejliste, bafer za snimanje unapred (0–180s), ponavljajuća zakazivanja (`Daily`/`Weekly`/`Monthly`) i bezbedne završne akcije (`Stop`, `Exit`, `Sleep`, `Shutdown` uz obaveznu potvrdu korisnika).
- **Napredni zvuk i upravljanje prozorom:** izbor izlaznog audio uređaja, Mono izlaz, Volume Booster (+15%/+30%/+50%), pamćenje jačine zvuka po stanici, opcije minimizovanja (Taskbar / System Tray) i dugmeta X (`Exit` / `Tray` / `Pitaj svaki put`).
- **Kompletne prečice na tastaturi (Windows + Android fizička tastatura):** `F2`–`F12`, `Shift+F5`, `Shift+F11`, `Ctrl+Shift+P/Q/M/B/O`, `Ctrl+Alt+V`, `Ctrl+B` i direktne najave trenutne pesme/strima za NVDA, JAWS i TalkBack.

---

## [3.8.8] - 2026-12-21

### Dodato / Added
- Nova verzija aplikacije 3.8.8 za Windows i Android.
- Dopunjen zajednički katalog makedonskim radio-stanicama: **Modea Radio 97.7 FM** (Sveti Nikole), **Holidej Radio 102.1 FM** (Prilep), **Plus Forte Radio 103.2 FM** (Tetovo), **Angels FM 106.4 FM** (Štip) i **Hit FM Radio Strumica** (88.1 FM).
- Proširena kategorija **Dijaspora** sa 12 novih proverenih stanica (Nemačka, Austrija, Švajcarska, SAD, Švedska, Luksemburg, Australija, Belgija, Francuska).

### Uklonjeno / Removed
- Uklonjen ugašeni **Radio Rosa 98.1 FM** (Skoplje, `dwr-v27-59f8ec1f89dd95df`) iz centralnog kataloga i `curated_stations.json`.

### Provereno / Verified
- Kompletna provera ispravnosti 1.830 postojećih EX-YU i dijasporskih streamova u svih 7 kategorija (ukupno **63.146** stanica u **232** države i **3.895** gradova).

---

## [3.8.7] - 2026-12-20

### Završno ažuriranje za decembar 2026. (Windows & Android)
- **Dve nove proverene radio-stanice:** Dodate **Radio 012** (Požarevac, Srbija) i **Radio Zavidovići** (Zavidovići, Bosna i Hercegovina) u zajednički katalog (ukupno 63,139 stanica).
- **Novi jezici i engleski kao početni jezik:** Dodati švedski (Svenska), holandski (Nederlands), češki (Čeština), mađarski (Magyar) i ukrajinski (Українська) na obe platforme; engleski je početni podrazumevani jezik u Windows instalaciji i pri prvom pokretanju Android aplikacije.
- **Prihvatanje licence dugmetom I Agree:** Uklonjeno obavezno označavanje checkbox polja za licencu i uvedeno direktno dugme **I Agree** na obe platforme.
- **Višejezični odeljak „Šta je novo“:** Odeljak „Šta je novo“ automatski prati izabrani jezik aplikacije (sva 23 podržana jezika).
- **Završetak decembarskog ciklusa:** Verzija 3.8.7 je poslednje ažuriranje za decembar 2026. godine; sledeće redovno mesečno ažuriranje očekuje se oko **20. januara 2027. godine**.

## [3.8.6] - 2026-12-20

### Veliko mesečno ažuriranje (Windows & Android)
- **Windows – Stabilna jačina zvuka:** Otklonjen problem vraćanja jačine zvuka na 100% pri promeni stanice (pretraga, glasovne komande, Bluetooth slušalice) ponovnom primenom nivoa zvuka nakon otvaranja WASAPI audio-sesije.
- **Android – Bezbedna početna jačina zvuka:** Rešen problem preglasnog pokretanja pojedinih stanica (uključujući nasumične stanice i Resavski radio) uvođenjem bezbednog podrazumevanog nivoa (75%) i mekog fade-in pojačavanja bez menjanja sistemske jačine.
- **Popravka snimanja (Windows & Android):** Uveden status „Povezivanje sa radio-stanicom“, obavezna provera primljenih audio-podataka (>= 512 B) pre objave početka snimanja, integracija lokalnog proxy-ja i backup streamova (rešava Radio Čaršiju Sarajevo) i uklanjanje praznih datoteka.
- **Pauziranje i nastavljanje u jednu datoteku:** Taster `SPACE` na Windowsu pauzira/nastavlja aktivno snimanje i spaja segmente u jednu ispravnu audio-datoteku (MP3/WAV/OGG).
- **Zakazano snimanje (Windows & Android):** Dodato zakazano snimanje za bilo koju stanicu iz kompletnog kataloga na Windowsu (radi i kada je aplikacija minimizovana).
- **Android – Moji snimci (Opcije) i formati:** Dodat pristupačan meni Opcije (Reprodukuj, Preimenuj, Sačuvaj preko SAF, Podeli preko Sharesheet-a, Postavi kao melodiju zvona, Obriši) i 64/128/192/320 kbps (podrazumevano 128 kbps) + MP3/AAC/OGG/WAV.
- **Omiljene stanice i sinhronizacija:** Taster `DELETE` na Windowsu uklanja stanicu iz omiljenih (bez brisanja iz kataloga), popravljena vidljivost ponovo sačuvanih stanica i dodata bezbedna Cloud sinhronizacija omiljenih (Windows <-> Android) sa PBKDF2-SHA256 heširanjem lozinki.
- **Radio mreže:** Dodat odeljak „Radio mreže“ (Radio Aktual, Radio S, Naxi, RTS, HRT, RTV Slovenija, BHRT i dr.) sa stvarnim kanalima iz kataloga.
- **Prošireni EX-YU katalog (63.139 stanica):** Dodate 43 nove proverene EX-YU stanice (uključujući Radio Kosovska Mitrovica, Radio Kontakt Plus i manje gradove Srbije i regiona), popravljen BH Radio 1, potvrđen Radio Klik FM Kula i objedinjena Radio Čaršija Sarajevo.
- **Android automatski updater i jezik:** Poboljšana kompatibilnost ažuriranja na starijim Android telefonima (API 26+) i potpuna Android 13–17 / Samsung sinhronizacija jezika sa engleskim kao podrazumevanim/rezervnim jezikom.

## [3.8.4] — 2026-12-14

### Kompletno vizuelno i funkcionalno unapređenje: sistemska tema, početni ekran, Now Playing ekran, diskretni audio-ekvilajzer i kompaktni prikaz (Windows + Android 3.8.4)
- **Jedinstveni vizuelni identitet i podrška za tamnu, svetlu i sistemsku temu (Windows + Android):**
  - Dodata podrška za **Sistemsku temu** na Windowsu (`AppTheme.System` automatski prati Windows svetlu/tamnu temu) uz postojeću **Tamnu**, **Svetlu**, **Plavu**, **Zelenu** i strogo očuvanu **Visoki kontrast (AAA)** temu.
  - Izrađeni usklađeni grafički resursi (glavni logo PNG/SVG/ICO i prilagođene pozadine za Windows i Android).
- **Brzi početni ekran sa logotipom (Windows + Android):**
  - Dodat brz, moderan i neinvazivan početni ekran (`SplashWindow`) sa Dare World Radio logotipom koji ne uzima fokus, ne usporava pokretanje, ima opciju isključivanja u Podešavanjima i potpuno je tih za čitače ekrana (**NVDA, JAWS, Narator**).
- **Poseban Now Playing ekran i diskretni animirani audio-ekvilajzer (Windows + Android):**
  - Dodat poseban **Trenutno svira (Now Playing)** ekran na Windowsu (`NowPlayingWindow`) i unapređen Now Playing ekran na Androidu sa logotipom stanice (uz neutralnu Dare World Radio zamensku grafiku), statusom reprodukcije, kontrolama i diskretnim animiranim audio-ekvilajzerom.
  - Audio-ekvilajzer se može isključiti u Podešavanjima, automatski poštuje sistemsko smanjenje kretanja i nikada ne opterećuje čitače ekrana.
- **Kompaktni prikaz (Windows) i uvećano Play/Pause dugme (Android):**
  - Na Windowsu dodat **Kompaktni prikaz** (mini plejer sa jednim klikom u traci plejera ili opcijom pri pokretanju) uz očuvanje svih postojećih funkcija, snimanja i prečica na tastaturi.
  - Na Androidu uvećano dugme za reprodukciju/zaustavljanje u donjoj traci i Now Playing ekranu i modernizovana sekcija **O aplikaciji** sa Dare World Radio logotipom.
- **Bezbedno ažuriranje bez gubitka podataka:**
  - Sva podešavanja, omiljene stanice, istorija slušanja i snimci ostaju potpuno sačuvani prilikom ažuriranja na verziju `3.8.4` (`versionCode 30804` na Androidu).

---

## [3.8.3] — 2026-12-14

### Kompletno vizuelno unapređenje, nove profesionalne ikonice i usklađen moderan dizajn (Windows + Android 3.8.3)
- **Potpuno nov vizuelni identitet i originalne ikonice (Windows + Android):**
  - Izrađena nova, originalna i profesionalna ikonica **Dare World Radio** sa prepoznatljivim simbolom radio-predajnika, globusa i radio-talasa u svim formatima: višerezolucijski Windows `.ico` (`16–256 px`), `.png` (`256/512/1024 px`) i Android Adaptive Icon (`foreground`, `background`, `monochrome` + sve `mipmap` gustine `mdpi–xxxhdpi`).
  - Nova ikonica primenjena na Windows instalaciji (`Setup.exe`), prenosivoj verziji (`Dare World Radio Portable.exe`), Desktop/Start Menu prečicama, glavnom prozoru, sistemskoj traci i svim dijalozima, kao i na Android početnom ekranu i ekranu pokretanja.
- **Usklađen moderan interfejs obe aplikacije uz 100% očuvanje pristupačnosti:**
  - Usklađene **Midnight Broadcast** (tamna) i **Daylight Broadcast** (svetla) teme između Windows i Android aplikacije, dok je režim visokog kontrasta (`HighContrast`) ostao strogo očuvan u AAA kontrastu za slabovide korisnike.
  - Unapređen glavni ekran, bočni brend panel sa bedžom verzije `3.8.3`, kartice sa statistikama i traka plejera bez menjanja rasporeda funkcija i bez uklanjanja tekstualnih oznaka za **NVDA, JAWS, Narator i TalkBack**.
- **Bezbedno ažuriranje za postojeće korisnike bez deinstalacije:**
  - Windows instalacija automatski osvežava postojeće prečice i Windows keš ikonica (`SHChangeNotify`) pri ažuriranju postojeće instalacije, uz potpuno očuvanje podešavanja, omiljenih stanica, istorije i snimaka.
  - Android verzija povećava `versionCode` na `30803` uz očuvan `applicationId` (`com.dareworldradio.android`) i stalno potpisivanje za direktno ažuriranje preko prethodnih verzija.

---

## [3.8.2] — 2026-12-14

### Radio Aktual (7 zvaničnih kanala), MRT potvrda, proširen EX-YU katalog, trajni favoriti i Android Snimci (Windows + Android 3.8.2)
- **Svih 7 zvaničnih Radio Aktual kanala (Slovenija) potvrđeno uživo (`radioaktual.svet24.si/live/aktual.html`):**
  - Dodata 4 nedostajuća kanala sa zasebnim verifikovanim audio-strimovima: **Radio Aktual Galama - Fešta**, **Radio Aktual Nostalgija**, **Radio Aktual Obala** i **Radio Aktual Studio D**.
  - Nadograđen **Radio Aktual Kum** na zvanični HTTPS strim (`https://live.radio.si/AktualK`, grad Trbovlje) i osveženi **Radio Aktual (Osrednja Slovenija)** i **Radio Aktual Dalmacija**.
- **Ponovna zvanična potvrda MRT makedonskih radio-stanica (`play.mrt.com.mk/live/47–50`):**
  - Potvrđena sva 4 odvojena kanala javnog servisa bez mešanja i bez duplikata: **Makedonsko Radio 1 - Radio Skopje**, **Makedonsko Radio 2 (MRT 2)**, **Makedonsko Radio 3 (MRT 3)** i **Makedonsko Radio Sat (MRT 4)**.
- **Prošireni jedinstveni centralni katalog `3.8.2` (`63.097` stanica, `232` države, `3.889` gradova — `0` tačnih URL duplikata, bajt-identičan SHA-256 na Windowsu i Androidu):**
  - Dodate **21** nove uživo proverene EX-YU stanice (uključujući **Radio Rujnica Zavidovići**, **Radio Begov Han**, **Radio Marija** BiH/HR, **Prvi Karlovački**, **bravo! Lounge/Gym/Icons**, **Radio S Južni/Mix/Trap & Rap** i 4 nova Radio Aktual kanala), 1 dodatni rezervni strim i 15 preskočenih/spojenih duplikata.
- **Trajno očuvanje omiljenih stanica i samo-obnavljanje URL adresa preko stabilnog ID-ja (Windows + Android):**
  - Uvedena automatska sinhronizacija favorita sa centralnim katalogom po `station_uuid` pri pokretanju i nakon ažuriranja kataloga (`ReconcileFavoritesWithCatalogAsync` na Windowsu, `reconcileFavoritesWithCatalog` na Androidu).
  - Promenjeni URL-ovi i rezervni strimovi se automatski osvežavaju bez brisanja favorita; ako stanica više nije u centralnom katalogu, favorit ostaje trajno sačuvan uz pristupačnu oznaku/obaveštenje za NVDA, JAWS, Narator i TalkBack.
- **Android — direktna sekcija Snimci i otpornije snimanje u pozadini:**
  - Dodato dugme **Snimci** u gornjoj traci aplikacije (`topbar_recordings_button`, sa TalkBack najavom aktivnog snimanja) za otvaranje sekcije jednim dodirom sa bilo kog ekrana.
  - Unapređen `RadioRecorderService`: periodično upisivanje na disk svakih `5 s`, kontrolisano automatsko ponovno povezivanje pri privremenom prekidu interneta (do 3 pokušaja sa sinhronizacijom audio-frejmova) i tačna provera upisanih bajtova tekućeg segmenta da se nikada ne čuvaju prazne/oštećene datoteke dok ispravni delovi ostaju sačuvani.

---

## [3.8.1] — 2026-12-14

### Kompletna rekonstrukcija strimova, rezervni strimovi, kvalitet zvuka i sistem za proveru (Windows + Android 3.8.1)
- **Dubinska provera stvarnog audio-sadržaja i revizija EX-YU kataloga (`63.076` stanica, `232` države, `3.887` gradova — identičan SHA-256 na Windowsu i Androidu):**
  - Provereno svih `1.693` EX-YU stanica inspekcijom stvarnih binarnih audio-frejmova (MP3, ADTS AAC/HE-AAC, OGG Vorbis, Opus, FLAC, WAV, MPEG-TS HLS) umesto oslanjanja samo na HTTP 200 odgovor.
  - Popravljeno `7` neispravnih EX-YU strimova: **Radio IN Brčko**, **RTV Slovenija Radio Koper**, **Radio Virovitica**, **Novi Radio Bihać**, **Radio Goražde**, **Radio S3 Crna Gora** i **Radio Puls Grocka**.
  - Dodato `5` novih uživo proverenih regionalnih stanica (uključujući **Radio Danilovgrad** na zvaničnom strimu `http://sirius.shoutca.st:8604/stream`), uklonjeno/spojeno `7` potvrđenih duplikata (Kalman Radio Surfmusic i 4 duplirana RTS tematska kanala spojeni kao rezervni strimovi) i obogaćeno `473` zapisa.
- **Više alternativnih strimova (`Primarni → Rezervni 1 → Rezervni 2`) na obe platforme:**
  - Dodato `24` proverena rezervna strima za ključne stanice (**BN Radio Bijeljina**, **Kalman Radio**, **Makedonsko Radio 1/2/3/Sat**, **Radio Beograd 1/2/3/202/Pletenica/Rokenroler/Džuboks/Vrteška**, **HRT HR 1/2/3**, **Radio Klik FM Kula**, **Radio Kameleon Tuzla**, **Radio Glas Drine**) sa kontrolisanim automatskim prebacivanjem bez beskonačnih petlji i duple reprodukcije.
- **Cross-protocol `HTTPS → HTTP` preusmeravanja i tolerantni SSL audio-bridge:**
  - Oporavljeni RadioJar strimovi (`Radio Mali Lošinj - Radio Jadranka`, `Starica Radio`) i strimovi sa samopotpisanim/isteklim SSL sertifikatima preko lokalnog audio-bridge sloja (API i ažuriranja zadržavaju strogu TLS validaciju).
- **Prikaz stvarnih audio-parametara uživo (Windows + Android):**
  - Prikaz stvarno očitanog kodeka, bitrate-a, frekvencije uzorkovanja (`kHz`), rasporeda kanala (`Stereo`/`Mono`), tipa strima, aktivnog dekodera i oznake rezervnog strima, potpuno pristupačno za **NVDA, JAWS, Narator i TalkBack**.
- **Normalizacija jačine zvuka bez izobličenja (Windows + Android):**
  - Windows: blaga LibVLC `normvol` normalizacija (`:norm-max-level=0.85`) u *Podešavanja → Reprodukcija*.
  - Android: RMS automatsko ujednačavanje nivoa sa *noise-gate* zaštitom i `tanh` soft-clip limiterom u 32-bitnom float PCM DSP procesoru (`RadioAudioDspProcessor`).
- **Napredni sistem provere strimova i bezbedan rollback ažuriranja kataloga:**
  - Dodat `StreamCatalogAuditService` sa 7 standardnih kategorija i izvozom u **TXT** i **CSV** (u *Podešavanjima → Baza radio-stanica*), kao i nedeljni GitHub Actions workflow `.github/workflows/catalog-stream-audit.yml` (samo pregled — javne izmene zahtevaju administratorsko odobrenje).
  - Nezavisno ažuriranje kataloga na obe platforme sada čuva `.bak` rezervnu kopiju, proverava SQLite `PRAGMA quick_check` integritet i automatski vraća prethodni katalog u slučaju greške.

---

## [3.8.0] — 2026-12-13

### Veliko zajedničko unapređenje Windows i Android aplikacije (Windows + Android 3.8.0)
- **Reprodukcija i stabilnost strimova:**
  - **Windows:** dodat lokalni **HLS MPEG-TS → kontinuirani ADTS AAC/MP3 bridge** u `LocalStreamProxyService` koji otklanja seckanje na **Radio Beograd 1** i drugim RTS/HLS strimovima (uz automatski fallback na nativni LibVLC HLS za šifrovane/fMP4 playliste); dodata automatska sanitizacija URL-ova (`\u0026`, `burst-time=15`) za **HRT 2** / StreamTheWorld strimove; forsiran `:codec=avcodec,any` za AAC/AAC+ i uklonjen dvostruki post-play restart WASAPI ekvilajzera.
  - **Android:** unapređen Media3/ExoPlayer sa prilagođenim `DefaultHttpDataSource` (cross-protocol redirect, `15 s`/`20 s` timeout, ICY zaglavlja), `DefaultLoadErrorHandlingPolicy(4)`, ručnim praćenjem HTTP↔HTTPS preusmeravanja u `PlaylistStreamResolver`, detekcijom zaglavljenog baferovanja (`22 s`), oporavkom na iznenadni `STATE_ENDED` za žive strimove i automatskim ponovnim povezivanjem pri povratku mreže (`ConnectivityManager.NetworkCallback`).
- **Uvoz radio-stanica iz PLS i TXT datoteka (Windows + Android):**
  - Podrška za različite strukture PLS i TXT datoteka (uključujući UTF-16, UTF-8 i Windows-1250 kodiranja, PLS sadržaj u `.txt` fajlovima, višestruke datoteke na Windowsu), automatsko prepoznavanje naziva/URL-ova/metapodataka, provera duplikata, jasne poruke o greškama i pristupačan prozor za pregled i izbor stanica pre uvoza (NVDA, JAWS, Narator i TalkBack).
- **Revizija jedinstvenog centralnog kataloga 3.8.0 (`63.081` stanica, `232` države, `3.891` grad — identičan SHA-256 na obe platforme):**
  - Uživo provereno svih `1.782` EX-YU stanica (`1.616` ispravnih strimova), popravljeno `25` strimova (uključujući **Radio Klik FM Kula** na zvanični aktivni strim `https://radio.dukahosting.com:7046/stream` jer `stream.radioklikfm.rs:8000` ne postoji u DNS-u, kao i čiste **HRT HR 1 / HR 2** StreamTheWorld redirektore), uklonjeno `64` duplikata i `97` provereno neispravnih adresa, dodato `79` novih uživo proverenih regionalnih stanica i obogaćeno `266` naziva gradova za Srbiju, BiH, Crnu Goru, Severnu Makedoniju, Sloveniju i Hrvatsku.
- **Popravljena pretraga gradova, država i stanica (Windows + Android):**
  - Pretraga bez obzira na velika/mala slova i dijakritičke znake (`Kula`, `Cacak = Čačak`, `Nis = Niš`, `Banja Luka`, `Novi Sad`, `Podgorica`), podrška za lokalizovane nazive država (`Srbija`, `Hrvatska`, `BiH`), tačnije rangiranje rezultata i podignuto ograničenje liste gradova na `2.000`.
- **Zajednički sistem predlaganja stanica:**
  - Usklađen prozor za predlaganje stanica iz Windows Podešavanja sa glavnim prozorom (puna provera duplikata, strima i preslušavanje), uklonjene zastarele oznake verzije na Androidu, bezbedna arhitektura bez izlaganja tokena uz obaveštenja za `dare.tadija@gmail.com`.
- **Nova 14. kartica u podešavanjima — „Statistika preuzimanja i ažuriranja“ (Windows + Android):**
  - Povezana sa oba GitHub repozitorijuma (`daretadija-code/dare-world-radio` i `daretadija-code/dare-world-radio-android`), prikazuje ukupna preuzimanja obe platforme, razvrstana Windows preuzimanja (`Setup EXE`, `Portable ZIP`, `Update ZIP`), Android `APK` preuzimanja, statistiku ažuriranja i poređenje verzija, kompletnu istoriju svih izdanja od prvog do `3.8.0+`, dugme **„Osveži statistiku“**, 6-časovno keširanje sa offline prikazom i jasnu napomenu o tačnosti GitHub brojača, potpuno pristupačno za NVDA, JAWS, Narator i TalkBack.

---

## [3.7.3] — 2026-12-12

### Prioritetna ispravka seckanja i stabilnosti reprodukcije na Windowsu (Windows izdanje)
- **Šta je izazivalo problem sa seckanjem (stvarni uzroci pronađeni dijagnostikom LibVLC-a):**
  1. **Suvišni restarti WASAPI audio izlaza (`restart requested (7)`):** `RadioPlayerService` je pri svakom pokretanju stanice i pri ponovnim `Playing` događajima 3 puta pozivao `AudioEqualizerEngine.ApplyLive`, koji je bezuslovno pozivao `UnsetEqualizer()` i `SetChannel(AudioOutputChannel.Stereo)` + WASAPI COM enumeraciju čak i kada je ekvilajzer isključen. U LibVLC 3.0.21 to prisiljava puno resetovanje audio izlaza i filtera (`AOUT_RESTART_OUTPUT | AOUT_RESTART_STEREOMODE`), izazivajući merene prekide tišine od **139–944 ms** i pražnjenje bafera na svakoj stanici.
  2. **Prekomerno CPU opterećenje i latencija resamplera (`--speex-resampler-quality=10`):** Windows WASAPI radi na 48 kHz dok većina radio-strimova koristi 44,1 kHz ili 22,05/24 kHz (AAC+ SBR), pa je 256-tap sinc FIR filter na nivou 10 stvarao nepotrebno opterećenje i kašnjenje pri dinamičkom prilagođavanju takta uživo.
  3. **Zamrzavanje živih HTTP strimova pri pauziranju (`SetPause(true)`):** pauziranje živog strima držalo je otvoren TCP socket dok ga server ne prekine, što je pri nastavku izazivalo seckanje i ispadanje.
  4. **Lokalni HTTP/ICY bridge (`LocalStreamProxyService`) i UI zagušenje tokom baferovanja:** nedostajalo je dekodiranje `Transfer-Encoding: chunked` strimova, ICY metapodaci su se prosleđivali sinhrono usred petlje prenosa zvuka, stare bridge sesije nisu se odmah prekidale pri promeni stanice, a 50–120 brzih `Buffering` događaja po sekundi opterećivalo je WPF UI nit i Windows SMTC.
- **Šta je popravljeno i unapređeno:**
  - **Bez suvišnih restartovanja WASAPI/LibVLC izlaza:** `AudioEqualizerEngine` prati primenjeno stanje (`EQ`, kanal, balans) i ne poziva `UnsetEqualizer()`, `SetChannel()` niti WASAPI COM enumeraciju kada se podešavanja nisu promenila; `OnMediaPlaying` preskače post-play primenu kada je EQ isključen i balans u centru.
  - **Optimizovani LibVLC parametri za MP3, AAC, AAC+, OGG/Opus i HLS:** `--speex-resampler-quality=5`, pametno prilagođeno baferovanje po formatu bez nasumičnog povećavanja (`2500 ms` MP3/OGG, `3000 ms` AAC/AAC+, `4000 ms` HLS uz `:adaptive-logic=rate`), zadržan čist WASAPI stereo (`--aout=mmdevice`, `--no-audio-time-stretch`).
  - **Čist Pause/Resume za žive radio-strimove:** pauza uredno zatvara živu konekciju i bridge sesiju, a nastavak se odmah čisto povezuje uživo (lokalni snimci i dalje koriste nativnu pauzu).
  - **Unapređen `LocalStreamProxyService`:** potpuno dekodiranje `Transfer-Encoding: chunked`, asinhroni ICY metapodaci (`ThreadPool`), TCP baferi `128 KiB`, timeout za zastale strimove (`30 s`), trenutno otkazivanje starih sesija pri promeni stanice i oporavak od SHOUTcast HTML stranica.
  - **Izolacija snimanja od reprodukcije (`RecordingService`):** zasebna LibVLC instanca sada koristi usklađen `User-Agent`, `:http-forward-cookies`, `:network-caching=3500` i `--avcodec-threads=1` kako transkodiranje nikada ne bi ometalo reprodukciju.
  - **Ograničavanje UI/SMTC ažuriranja:** `MainViewModel` osvežava liste stanica, najave za NVDA/JAWS/Narator i Windows SMTC samo pri stvarnim promenama stanja (ne na svakom procentu baferovanja).
  - **Strukturisano dijagnostičko logovanje:** beleženje načina transporta (`Direct`/`LocalBridge`/`HLS`), vremena pokretanja i baferovanja, mid-stream rebuffer događaja, statistika audio bafera (`PlayedAudioBuffers`, `LostAudioBuffers`, `DemuxDiscontinuity`, `InputBitrateKbps`) i ograničenih LibVLC upozorenja u dnevnik programa.
- **Napomena:** Android aplikacija nije menjana ovim izdanjem (ostaje na verziji `3.7.2`).

---

## [3.7.2] — 2026-12-12

### Pojednostavljeno dodavanje stanica bez GitHub-a, administratorsko brisanje/vraćanje, ispravka „Pokreni minimizovano“ i katalog Kule (Windows + Android)
- **Šta je novo:**
  - **Administratorsko uklanjanje radio-stanica iz zajedničkog kataloga sa bezbednim arhiviranjem i vraćanjem (Windows + Android):**
    - Autentifikovani administrator/vlasnik projekta (`daretadija-code`) može stati na bilo koju radio-stanicu i otvoriti kontekstni meni pomoću **Aplikacionog tastera (Apps)**, **Shift + F10** ili **desnog klika miša** (na Androidu iz menija stanice i TalkBack prilagođenih radnji) i izabrati **„Obriši radio-stanicu iz zajedničkog kataloga“**.
    - Posle jednostavne potvrde sa nazivom stanice, stanica se arhivira u zajedničkom `Catalog/curated_stations.json` (sa evidencijom ko je i kada izvršio brisanje), sinhronizuje za sve korisnike Windows i Android verzije i može se jednim klikom vratiti iz kartice **Arhivirane stanice** u administratorskom panelu.
    - Prava se strogo proveravaju na serverskoj strani (GitHub API odbija neovlašćene korisnike), dok obični korisnici opciju uopšte ne vide i ne mogu globalno brisati stanice.
  - **Radikalno pojednostavljeno dodavanje radio-stanica za slepe i slabovide korisnike (Windows + Android — BEZ GitHub naloga):**
    - Novi pristupačan formular **„Dodaj radio-stanicu“** sa 6 jasnih polja (*Naziv radio-stanice, Država, Grad, Žanrovi, Link radio-strima, Kvalitet strima (opciono)*), logičnim Tab redosledom i punim oznakama za **NVDA, JAWS, Windows Narator i TalkBack**.
    - Automatska provera linka, dostupnosti strima, automatsko prepoznavanje formata i kvaliteta (npr. `MP3 128 kbps`), provera duplikata u katalogu i **preslušavanje strima uživo pre slanja** (*Preslušaj strim / Zaustavi preslušavanje*).
    - Jedno dugme **„Pošalji predlog“** šalje predlog direktno na administratorsko odobravanje bez poznavanja GitHub-a, uz obaveštenje na `dare.tadija@gmail.com`.
  - **Proširen administratorski panel sa 4 kartice (Windows + Android):** *Predlozi novih stanica* (preslušavanje, izmena, odobravanje u zajednički katalog, odbijanje ili brisanje duplikata), *Prijave problema*, *Arhivirane stanice* (vraćanje jednim klikom) i *Istorija obrade i izmena*.
- **Šta je popravljeno:**
  - **Ispravka opcije „Pokreni program u minimizovanom stanju“ na Windowsu (`StartMinimized`):** program se sada zaista pokreće minimizovan na taskbaru (`ShowActivated = false`, `ShowInTaskbar = true`, `WindowState = Minimized`) bez iskakanja prozora ili krađe fokusa (čak i kada je prethodno bio maksimizovan ili pokrenut sa Windowsom preko `--minimized`), radio nastavlja reprodukciju dok je minimizovan, a vraćanje jednim klikom sa taskbara uredno vraća prozor i fokus.
  - **Ispravka kataloga za Kulu (Srbija — Windows + Android):** uklonjene zastarele stanice *Radio Kulska Komuna* i *Radio Kula Medija (Q Radio)*; u zajedničkom katalogu (`63.163` stanice, identičan SHA-256 na obe platforme) ostaje isključivo **Klik FM Kula** (`Srbija, Kula, pop, hits, MP3 128 kbps, https://radio.dukahosting.com:7046/`), proverena uživo.
- **Šta je testirano:**
  - Kompletna provera svih postojećih podešavanja (čuvanje, učitavanje i primena), pokretanja u minimizovanom stanju, reprodukcije, dodavanja i brisanja/vraćanja stanica, administratorskih prava na serverskoj strani, sinhronizacije zajedničkog kataloga i pristupačnosti za čitače ekrana na Windowsu i Androidu.

---

## [3.7.1] — 2026-12-12

### Naša zajednica (Telegram i WhatsApp grupe) i GPL-3.0 zaštita autorskih prava (Windows + Android)
- **Šta je novo:**
  - **Nova sekcija „Naša zajednica“ (Windows + Android):** dodata jasna, pristupačna sekcija sa dobrodošlicom za sve korisnike i ljubitelje programa i dve opcije za pridruživanje:
    - ✈️ **Zvanična Telegram grupa – Dare World Radio** (`https://t.me/+ytDHHPW48pRjMThk`)
    - 💬 **Zvanična WhatsApp grupa – Dare World Radio** (`https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi`)
  - **Pametno otvaranje na obe platforme:** na Androidu prvo otvara instaliranu Telegram ili WhatsApp aplikaciju, a ako aplikacija nije instalirana automatski otvara link u podrazumevanom pregledaču; na Windowsu koristi podrazumevani sistemski pregledač ili registrovanu aplikaciju.
- **Šta je unapređeno:**
  - **Potpuna pristupačnost za čitače ekrana:**
    - **Windows (NVDA, JAWS, Windows Narator):** posvećen prozor `CommunityWindow` dostupan iz glavnog menija (stavka *Naša zajednica*) i iz prozora *O programu*, sa fokusabilnim okvirom za čitanje poruke, jasnim `AutomationProperties.Name` i `HelpText` oznakama, podrškom za svih 5 tema i svih 18 jezika (uključujući RTL) i UIA live-region najavama.
    - **Android (TalkBack):** nova kategorija *Naša zajednica* u *Podešavanjima* (sa prečicom iz *O autoru*), `<queries>` podrška za Android 11–15, TalkBack naslovi, opisi dugmadi i govorna potvrda otvaranja.
- **Šta je izmenjeno:**
  - Zvanična open-source licenca **GNU GPL-3.0-only** (`LICENSE`, `COPYRIGHT`, `NOTICE`, `.github/CODEOWNERS`), autorska zaglavlja **Darko Tadić – Dare** u izvornom kodu, usklađenih 18 jezičkih fajlova licence i GitHub zaštita grane `main` i release tagova (`v*`).
  - Sve postojeće funkcionalnosti radija i zajednički centralni katalog (`63.165` stanica) ostaju u potpunosti očuvani bez promena.

---

## [3.7.0] — 2026-12-11

### Revizija zajedničkog kataloga, centralni sistem prijava problema i administracija, i kopiranje istorije verzija (Windows + Android)
- **Šta je novo:**
  - **Prijavljivanje problema sa radio-stanicama (Windows + Android):** nova pristupačna forma (*Prijavi problem sa stanicom*) sa svih 8 vrsta problema (*Duplirana radio-stanica, Neispravna radio-stanica, Stanica koja ne emituje program, Pogrešan naziv, Pogrešan grad, Pogrešna država, Pogrešan URL strima, Ostali problemi*) i predlogom ispravki za naziv, grad, državu i URL strima, uz jasnu potvrdu slanja ili poruku o grešci ako nema interneta.
  - **Centralni sistem prijava i zaštićeni administratorski sistem:** zajednička baza prijava (`station-problem-report` na GitHub Issues) sa jedinstvenim ID-jem (`DWR-REP-#`), datumom/vremenom, automatskim obaveštenjima administratoru (`dare.tadija@gmail.com`) i trajnom istorijom obrade (`Catalog/problem-reports-audit.json`). Obični korisnici nikada ne mogu menjati javni katalog; samo autentifikovani administrator (`daretadija-code`) može izmeniti, odobriti, odbiti ili označiti prijavu kao rešenu.
  - **Opcioni bezserverski relay (`Server/cloudflare-report-relay`):** spreman Cloudflare Worker bez ugrađenih tajni u aplikacijama.
  - **Kopiranje izmena verzija u kartici „Šta je novo“:** dodata pristupačna dugmad **„Kopiraj šta je novo“**, **„Kopiraj istoriju svih verzija“** i kopiranje pojedinačnih odeljaka (*Šta je novo, Šta je popravljeno, Šta je izmenjeno*) uz potvrdu **„Sadržaj je uspešno kopiran.“** za **NVDA, JAWS, Narrator i TalkBack**.
- **Šta je popravljeno:**
  - **Detaljna revizija i proširenje zajedničkog centralnog kataloga (63.247 → 63.165 stanica, identičan SHA-256 na Windowsu i Androidu):**
    - Uklonjeno **159 potvrđenih duplikata** (63 globalna tačna normalizovana URL duplikata + 96 živo verifikovanih EX-YU / MK duplikata sa identičnim ICY strimom ili neispravnim duplikatom pored aktivne stanice).
    - **OK Radio (Srbija):** uživo forenzički provereni svi zapisi — uklonjena 2 potvrđena duplikata glavnog programa OK Radija Beograd (`stream.okradio.net:8054` i agregatorski zapis `stream1.okradio.net` koji emituju identičnu pesmu u realnom vremenu) i 1 duplikat *OK Radio Boem*, zadržan kanonski **OK Radio** (`Beograd`, `c97e2821-9f9e-4ee3-b043-25823e459832`) uz puno očuvanje zasebnih stanica *OK Radio Prelo* i *OK Radio Plus*.
    - Ispravljene **44 stanice** (standardizacija naziva, dopuna gradova, čišćenje URL-ova, uključujući ispravku **Klik FM Kula** iz pogrešne države na **Kula / Srbija** sa zvaničnim uživo potvrđenim strimom `https://radio.dukahosting.com:7046/;`).
    - **Obrada kompletne arhive `EX_YU_radio_stanice.7z` (1.368 fajlova u 9 foldera: BiH, Crna Gora, Dijaspora, Hrvatska, Inostrane, KiM, Makedonija, Slovenija, Srbija):** uživo provereni svi kandidati — dodato **77 novih uživo potvrđenih radio-stanica** (45 Srbija, 9 BiH, 8 Hrvatska, 6 Dijaspora, 6 KiM, 1 Crna Gora, 1 Slovenija, 1 Grčka), dok su 511 duplikata i 780 neispravnih/nedostupnih/prenamenjenih strimova odbijeni.
    - Kompletna evidencija revizije i razvojni plan dokumentovani u [Documentation/Catalog_Audit_and_Plan_3.7.0.md](Documentation/Catalog_Audit_and_Plan_3.7.0.md).
- **Šta je izmenjeno:**
  - Unapređena organizacija istorije verzija po 4 jasne kategorije (*Šta je novo, Šta je popravljeno, Šta je izmenjeno, Šta je uklonjeno*) sa formatiranjem pogodnim za Telegram, e-poštu i čitače ekrana.
  - Ažurirani `README.md` fajlovi na obe platforme i sačuvane sve funkcionalnosti iz `3.6.0` i svi korisnički podaci.

---

## [3.6.0] — 2026-12-11

### Bolji kvalitet zvuka, popravljen ekvilajzer, pouzdano Android ažuriranje, kontekstni meni omiljenih i pronalaženje strima sa sajta
- **Kvalitet zvuka i prisutniji vokali (Windows + Android):**
  - Windows: isključen LibVLC `--audio-time-stretch` (WSOLA `scaletempo` koji je zamućivao vokale na live strimovima), podignut kvalitet resamplinga (`speex_resampler` 10/10), eksplicitan čist stereo WASAPI (`--aout=mmdevice`, `--stereo-mode=1`, `--audio-replay-gain-mode=none`), tačno log-frekvencijsko mapiranje 10-pojasnog EQ-a na LibVLC ISO opsege.
  - Android: bit-veran 32-bit float PCM pipeline bez sukoba sa OEM `DynamicsProcessing` efektima.
- **Kompatibilnost radio-strimova na Windowsu (uključujući BH Radio 1 i Radio Romano Ilo Obrenovac):**
  - Postavljen standardan HTTP `User-Agent` i prosleđivanje kolačića za servere koji odbijaju `VLC/*` greškom `HTTP 403`.
  - Optimizovan HLS bafer (4s) za stabilnu reprodukciju segmentnih `.m3u8` strimova.
  - Implementiran opšti lokalni Windows Schannel HTTP/ICY bridge (`LocalStreamProxyService`) koji automatski prevodi SHOUTcast v1 `ICY 200 OK` preko HTTPS-a i GnuTLS nekompatibilne strimove u čist HTTP/1.0 strim za LibVLC uz izvlačenje ICY metapodataka uživo.
- **Kritična ispravka sistema ažuriranja i lažne poruke „Nema internet konekcije“ (Windows + Android):**
  - Razdvojeno stvarno offline stanje od grešaka GitHub servera (API ograničenje 403/429, privremena nedostupnost servera, timeout, TLS/HTTPS greška, neispravan manifest) uz nezavisnu proveru stvarne dostupnosti interneta.
  - Uveden direktni `update-manifest.json` bez GitHub API ograničenja (CGNAT/403) na **obe** platforme, pojedinačni timeout-i po zahtevu, eksplicitno praćenje preusmeravanja, automatski ponovni pokušaji sa HTTP `Range` nastavkom prekinutog preuzimanja i direktan link za ručno preuzimanje pri grešci.
  - Na Androidu: ispravno poređenje `versionCode` (30600) i semantičke verzije, rešen cold-start klik na notifikaciju, automatski retry na povratak u aplikaciju i stroga zabrana lažnog `UP_TO_DATE` kad provera ne uspe.
- **Stvarno čujan 10-pojasni ekvilajzer (Windows + Android):**
  - Pomeranje bilo kog klizača automatski uključuje EQ i odmah čujno menja zvuk u realnom vremenu.
  - Android: kompletan 32-bit float PCM biquad DSP motor direktno u `RadioAudioDspProcessor` (radi na svim uređajima uključujući Samsung Galaxy A55, zvučnik, slušalice i Bluetooth).
  - Windows: bezbedno primenjivanje EQ filtera van LibVLC event niti i očuvanje `equalizer` filtera uz modalne UIA live-regione za NVDA/Narrator.
- **Dodavanje više omiljenih stanica i nastavak posle poziva (Android):**
  - Ispravljeno čuvanje svih označenih stanica odjednom; traka za masovne akcije pomerena na dno iznad mini-plejera.
  - Ispravljen Audio Focus (`isInternalFocusPause`, `AUDIOFOCUS_LOSS_TRANSIENT_EXCLUSIVE`, delayed focus, live reconnect) za pouzdan automatski nastavak nakon telefonskog poziva.
- **Unapređenja (Prioritet 2 i 3 — Windows + Android):**
  - Automatsko pokretanje poslednje slušane stanice pri pokretanju aplikacije (uz fallback snapshot).
  - Pojednostavljen kontekstni meni omiljenih stanica (*Premesti na početak, Pomeri gore, Pomeri dole, Premesti na kraj, Ukloni iz omiljenih*).
  - Swipe navigacija na Android mini-plejeru i Now Playing prikazu (udesno = sledeća, ulevo = prethodna), automatski isključena kad je uključen TalkBack.
  - Prikaz izvođača i naziva pesme iz ICY/ID3 metapodataka uz Windows SMTC i Android MediaSession.
  - Pronalaženje radio-strima preko URL-a zvanične internet-stranice (analiza javnog HTML-a i ugrađenih plejera sa izborom između više strimova).

---

## [3.5.0] — 2026-12-08

### Ispravka automatskog ažuriranja, deljenje radio-stanica, TalkBack/NVDA ispravke i slovenačka dvojina
- **Automatsko ažuriranje i direktni linkovi za preuzimanje (Windows + Android):**
  - Ispravljen sistem provere novih verzija (na Androidu sada proverava `dare-world-radio-android` kao primarni izvor uz uniju sa glavnim repozitorijumom i rate-limit-free fallback; na Windowsu proverava `/releases/latest`, `/releases?per_page=15` i redirect fallback bez keširanja).
  - Aplikacija više nikada ne prikazuje poruku da je ažurirana ukoliko provera nije uspešno završena, već jasno prikazuje grešku.
  - Dodati direktni linkovi za ručno preuzimanje najnovijih verzija za **Android** i **Windows** direktno u sekciji Ažuriranja i u dijalogu za ažuriranje.
- **Deljenje radio-stanica (Windows + Android):**
  - Dodata opcija **„Podeli radio-stanicu“** sa nazivom stanice, državom/gradom, direktnim strimom, posebnim **`dareworldradio://station?...`** linkom koji otvara stanicu direktno u aplikaciji (ukoliko je instalirana) i direktnim linkovima za preuzimanje aplikacije (Android i Windows).
  - Na Androidu otvara standardni sistemski meni za deljenje (Telegram, Viber, WhatsApp, SMS...), a na Windowsu pristupačan dijalog za deljenje (kopiranje poruke, Telegram, WhatsApp, e-pošta, kopiranje linka).
- **Android — Uklonjeno duplirano čitanje TalkBacka:** uklonjen duplirani `contentDescription` sa `mergeDescendants` u podešavanjima i na karticama foldera kako bi TalkBack svaku stavku čitao tačno jednom.
- **Android — Slovenačka dvojina (`dvojina`):** dodata pravilna slovenačka gramatika za sve brojeve stanica, država, gradova, omiljenih i verzija (*1 postaja, 2 postaji, 3 postaje, 4 postaje, 5 postaj...*).
- **Windows — Uklonjeno izgovaranje „Status obaveštenja“:** uklonjen statični `AutomationProperties.Name` sa UIA LiveRegion kontrola i utišane pasivne najave pri kretanju kroz listu država kako bi NVDA i JAWS čitali isključivo naziv države/stavke, dok prava statusna obaveštenja i dalje rade.

---

## [3.4.0] — 2026-12-08

### Kompletno unapređena funkcija „Šta je novo i izmenjeno“ (Windows + Android) i pouzdana Windows deinstalacija i izlaz
- **Kartica #19 na početnom meniju — „Šta je novo i izmenjeno“ (Windows + Android):**
  - Na Windows-u dodata kao **kartica broj 19** (odmah posle *Licenca*, bez pomeranja postojećih stavki 1–18), a na Androidu istaknuta direktno na početnom ekranu sa najnovijom verzijom, datumom, sažetkom i dugmetom **„Pogledaj sve izmene“**.
- **Posebna kartica „Šta je novo i izmenjeno“ u Podešavanjima:**
  - Dodata kao **kartica #13** u Windows Podešavanjima (`TabWhatsNew`) i posebna sekcija u Android Podešavanjima sa kompletnom hronološkom istorijom svih 20 stvarnih verzija aplikacije.
- **Nezavisno proširivanje i skupljanje svake verzije:**
  - Najnovija verzija (`3.4.0`) je podrazumevano proširena, dok su sve starije verzije (`3.3.0` do `2.0.0`) podrazumevano skupljene (`Skupljeno`), i svaka može nezavisno da se proširi ili skupi jednim klikom ili tastaturom (`Enter` / `Space`).
  - Unutar svake otvorene verzije izmene su jasno odvojene na **Zajedničke izmene (Windows i Android)**, **Windows izmene (Samo Windows)** i **Android izmene (Samo Android)**, grupisane po vrsti izmene.
- **Potpuna pristupačnost:**
  - Windows koristi nativne WPF `Expander` kontrole (NVDA, JAWS i Narrator automatski najavljuju broj verzije i stanje *Prošireno / Skupljeno*), a Android koristi TalkBack `stateDescription`, `contentDescription` i 48 dp dodirne površine.
- **Popravka Windows deinstalacije, ponovne instalacije i čistog gašenja procesa:**
  - Otklonjene greške *„mapa već postoji“* i *„još neke aplikacije su otvorene“* uz čisto gašenje procesa, `[UninstallDelete]` bez brisanja korisničkih podataka (`%LOCALAPPDATA%\Dare World Radio`), popravljen LibVLC deadlock pri zatvaranju, vidljivo dugme **„Izlaz“** i pouzdan `Alt+F4`.

---

## [3.3.0] — 2026-12-07

### Nova sekcija „Šta je novo / Istorija verzija“, centralna evidencija za Windows i Android i obaveštenje na početnom ekranu
- **Kompletna hronološka sekcija „Šta je novo / Istorija verzija“ (Windows + Android):**
  - Prikazuje sve stvarne verzije aplikacije od prvog javnog izdanja (`2.0.0` Windows / `2.6.1` Android) sve do najnovije verzije (`3.3.0`), sa brojem verzije, datumom objavljivanja i grupisanim izmenama po kategorijama (*Nove funkcije, Unapređene funkcije, Ispravljene greške, Promene u radu aplikacije, Uklonjeno, Ostala poboljšanja i optimizacije*).
  - Najnovija verzija je uvek jasno vizuelno i govorno istaknuta na vrhu, uz posebno dugme **„Pogledaj sve izmene“** koje otvara celu hronološku listu starijih verzija.
- **Kratko obaveštenje na početnom ekranu (Windows + Android):**
  - Prikazuje sažetak poslednjeg ažuriranja direktno na Početnoj strani sa brzim dugmadima **„Šta je novo“** i **„Pogledaj sve izmene“**, bez potrebe za traženjem informacija po Telegram grupi ili GitHubu.
- **Odvojeni pregledi po platformama:**
  - Filteri za **Sve platforme**, **Windows**, **Android** i **Zajedničke funkcije**, uz jasne oznake pored svake stavke (*Windows i Android*, *Samo Windows*, *Samo Android*).
- **Zajednička centralna evidencija i alat za buduće verzije:**
  - Jedinstveni fajl `Catalog/version-history.json` sinhronizovan između Windows-a i Androida, alat `Catalog/Add-VersionHistoryEntry.ps1` za tačno evidentiranje stvarnih budućih izmena i automatska provera usklađenosti u `Build-Release.ps1`.
- **Potpuna pristupačnost:** optimizovana navigacija tastaturom i čitanje za **NVDA, JAWS i Narrator** na Windows-u i **Android TalkBack** na Androidu, bez narušavanja postojećih funkcija radija.
- **Popravka Windows instalacije, deinstalacije i pravilnog gašenja procesa:**
  - Otklonjene poruke *„mapa već postoji“* (`DirExistsWarning=no`) i *„još neke aplikacije su otvorene“* pri ponovnoj instalaciji ili deinstalaciji (automatsko čisto gašenje pozadinskog `DareWorldRadio.exe` u `PrepareToInstall` i `InitializeUninstall` + `CloseApplications=force`).
  - Dodat `[UninstallDelete]` i `[InstallDelete]` za potpuno uklanjanje zaostalih programskih datoteka i `libvlc` keša iz instalacione fascikle uz **100% očuvanje korisničkih podataka** (omiljene, podešavanja, baza, istorija i snimci u `%LOCALAPPDATA%\Dare World Radio`).
  - Popravljen LibVLC deadlock pri zatvaranju (`RadioPlayerService` / `RecordingService` sa ograničenim vremenom gašenja + sigurnosni watchdog u `App.OnExit` kako nijedan proces nikada ne ostane u pozadini).
  - Dodato vidljivo pristupačno dugme **„Izlaz“** u levoj traci i eksplicitna podrška za **`Alt+F4`** koja uvek potpuno zatvara aplikaciju i sve njene procese.

---

## [3.2.0] — 2026-12-07

### Grupno označavanje radio stanica i neograničeno Bluetooth Next/Previous prebacivanje kroz sve omiljene stanice (Windows + Android)
- **Grupno označavanje radio stanica sa checkbox poljima (Windows + Android):**
  - Pored svake radio-stanice u listama sada postoji polje za označavanje (checkbox) — korisnik može označiti jednu, više ili neograničen broj stanica.
  - Dostupne akcije: **„Označi sve“**, **„Poništi označavanje“**, **„Dodaj u omiljene“** i **„Ukloni iz omiljenih“** (sa potvrdom i 30-dnevnom arhivom obrisanih stanica).
  - Na Windowsu: brzo označavanje tastaturom (`Space` za označavanje fokusirane stanice, `Ctrl+A` za označavanje svih prikazanih stanica), bez kvarenja jednostavne navigacije strelicama i Tabom; na Androidu: jasno i veliko 48 dp polje za označavanje dodirom.
  - Potpuna pristupačnost za **NVDA, JAWS, Narrator** i **Android TalkBack** sa preciznim nazivima, stanjima (*Označeno / Nije označeno*) i zvučnim potvrdama.
- **Rešen problem Bluetooth Next / Previous prebacivanja kroz omiljene stanice bez ograničenja (Android + Windows):**
  - Uklonjena ograničenja reda za reprodukciju (nema limita na 25, 50, 100 ili 500 stanica) i ispravljeno prepisivanje aktivne liste omiljenih pri osvežavanju ili otvaranju kataloga.
  - Sve omiljene radio-stanice iz svih država, kategorija i foldera sada se tretiraju kao **jedna jedinstvena neograničena lista za reprodukciju** — više nije potrebno ručno otvarati foldere poput EX-YU.
  - Radi pouzdano preko Bluetooth zvučnika, Bluetooth slušalica, auto multimedije, zaključanog ekrana, obaveštenja i hardverskih medijskih tastera (`WM_APPCOMMAND` + globalni medijski tasteri na Windows-u).
- **Očuvani svi korisnički podaci i postojeće funkcije:** postojeće omiljene stanice, svih 5 režima sortiranja, kategorije, ekvilajzer i podešavanja ostaju potpuno netaknuti.

---

## [3.1.0] — 2026-12-07

### Napredni stvarni 10-opsežni ekvilajzer, Bluetooth kontrola sa zaključanog ekrana (Android), napredno sortiranje omiljenih i pametnija pretraga (Windows + Android)
- **Stvarni 10-opsežni ekvilajzer i zvučni efekti (Windows + Android):**
  - 10 frekvencijskih opsega (`31 Hz, 62 Hz, 125 Hz, 250 Hz, 500 Hz, 1 kHz, 2 kHz, 4 kHz, 8 kHz, 16 kHz`, `-12 dB` do `+12 dB`), Pretpojačanje (Preamp), Bas/Srednji/Visoki tonovi, **18 gotovih profila zvuka** (*Normal, Pop, Rock, Jazz, Classical, Dance, Electronic, Hip-Hop, Bass Boost, Deep Bass, Vocal, Treble Boost, Acoustic, Podcast, Speech, Radio, Soft, Loudness*) i vraćanje na fabrička podešavanja.
  - **Više ličnih imenovanih profila** (*Moj radio*, *Jak bas*, *Čist govor*...) sa čuvanjem, učitavanjem, brisanjem i pamćenjem aktivnog profila.
  - Napredni efekti: **Bass Boost**, **Virtual Surround**, **Loudness**, **Balans (Levo/Desno)** i **Mono / Stereo** režim — prava DSP obrada zvuka direktno u aplikaciji (`LibVLC` 10-band EQ + `stereo_widen` + `remap` + per-process WASAPI balans na Windows-u; `DynamicsProcessing` 10-band PreEq + `RadioAudioDspProcessor` na Android-u).
  - Potpuna pristupačnost za **NVDA, JAWS, Narrator** (prečica `Ctrl+E` + dugme **Ekvilajzer** u gornjoj traci) i **Android TalkBack** (`-1 dB` / `+1 dB` dugmići pored svakog opsega).
- **Napredno sortiranje i lakše upravljanje omiljenim stanicama (Windows + Android):**
  - 5 režima sortiranja (*Poslednja dodata prvo, Prva dodata prvo, Azbučno A–Š, Obrnuto azbučno Š–A, Ručni redosled*) sa automatskim pamćenjem izbora.
  - Direktno dugme za uklanjanje stanice i opcija **„Obriši sve omiljene stanice“** sa obaveznom potvrdom i 30-dnevnom arhivom za oporavak.
- **Pametnija pretraga bez dijakritika (Windows + Android):**
  - Brza pretraga po nazivu, državi, gradu i žanru sa prepoznavanjem `č, ć, š, ž, đ` uključujući `d` ↔ `dj` ↔ `đ` i ćirilicu/latinicu (npr. `dorde` pronalazi *Radio Đorđe Balašević*), uz jasno obaveštenje kada nema rezultata.
- **Ispravljena Android Bluetooth kontrola sa zaključanog ekrana:**
  - Registrovan `MediaButtonReceiver`, dodat `RadioSessionForwardingPlayer` sa `REPEAT_MODE_ALL` i proširen red na 500 stanica — prelazak na sledeću/prethodnu stanicu i Play/Pause sada rade pouzdano sa Bluetooth zvučnika i slušalica bez otključavanja telefona.
- **Stabilniji audio motor (Windows + Android):** unapređeno baferovanje strima, manje prekida i strogo zaustavljanje prethodnog strima pre pokretanja novog.
- **Zajednički katalog (63.247 stanica):** dodate proverene srpske stanice (*Radio 014 Valjevo, Radio 4 Bajina Bašta, Radio Đorđe Balašević, Radio 12 Kruševac, Radio Bum 018 Niš, Focus Radio Beograd, Focus Folk Radio Beograd, Radio AS Šabac*).

---

## [3.0.0] — 2026-12-07

### Ujedinjeno izdanje Windows + Android 3.0.0: Zajednički centralni katalog, sistem predlaganja stanica bez servera, Istorija obrisanih omiljenih i reorganizovana Android podešavanja
- **Zajednički centralni katalog v3.0.0 (identičan SHA-256 na Windows i Android):**
  - 63.244 jedinstvene radio-stanice, 232 države, 3.875 gradova, **0 dupliranih URL-ova**, `PRAGMA integrity_check = ok`.
  - Ispravljen prikaz **Crna Gora** u EX-YU grupi (umesto *Montenegro*), bez ponavljanja EX-YU država u svetskoj listi.
  - Dodate i uživo proverene slovenačke stanice (**Radio Kranj**, **Radio 1 Slovenija**, **Val 202**, **Radio Prvi**, **Radio Ars**, **Radio Aktual**, **Radio Veseljak**, **Radio Celje**, **Radio Ptuj**, **Radio Triglav**) i **Sportsko Radio 90.3 FM (Skopsko Radio)**.
- **Sistem za predlaganje i administraciju radio-stanica bez servera (GitHub Issues + GitHub Actions):**
  - Dugme **„Dodaj radio-stanicu“** na početnom ekranu u obe aplikacije sa validacijom polja, pregledom pre slanja, unapred popunjenom GitHub formom i potvrdom korisniku.
  - Sekcije **„Slanje radio-stanica“** i **„Predlozi radio-stanica“** u podešavanjima na obe platforme sa brojačem *„Novi predlozi: N“*, pretragom, filtriranjem po državi i statusu, sortiranjem po datumu, proverom strima i duplikata, direktnom reprodukcijom strima i otvaranjem GitHub predloga radi bezbedne autentifikacije vlasnika (bez ugrađenih tokena ili lozinki).
  - GitHub Actions workflow `.github/workflows/station-submission-review.yml` automatski proverava nove predloge, a po dodavanju oznake `approved` (isključivo od strane vlasnika repozitorijuma) automatski objavljuje stanicu u `Catalog/curated_stations.json` za sve Windows i Android korisnike.
- **Omiljene stanice i Istorija obrisanih (30 dana) na obe platforme:**
  - Novododate omiljene stanice odmah se prikazuju na vrhu liste.
  - Obrisane omiljene stanice čuvaju se 30 dana uz mogućnost vraćanja na vrh liste ili trajnog brisanja, nakon čega se automatski čiste.
- **Uvoz lokalnih stanica (`M3U`, `M3U8`, `JSON`, `CSV`) sa proverom duplikata:** na Windows (Moje stanice) i Android (fajl birač + `ACTION_VIEW`/`ACTION_SEND` Share Intent).
- **Windows unapređenja:** dugme za snimanje u gornjem meniju, ispravljeni svi bugovi snimanja (prvi ICY naslov u prve 4 sekunde, `ResumeRecordingAsync` kod razdvajanja po pesmama, status greške rotacije, UIA oznake statusa/trajanja/veličine za NVDA/JAWS), ispravljeno mapiranje kategorija pri uvozu omiljenih, potvrda brisanja korisničke stanice i produžena provera pokretanja nakon ažuriranja (`4.5 s`).
- **Android-only reorganizovana Podešavanja:** 11 jasnih kategorija sa dugmetom **„Nazad“** u gornjem levom uglu i sistemskim gestom Nazad, sortiranje kataloga (*Popularno / A–Ž*), prekidač za prikaz ICY metapodataka pesme i odvojene opcije za automatsko ažuriranje aplikacije i automatsko ažuriranje kataloga.
- **Dokumentacija:** dodato [Korisnicko_uputstvo_3.0.md](Documentation/Korisnicko_uputstvo_3.0.md) i [Administratorsko_uputstvo_3.0.md](Documentation/Administratorsko_uputstvo_3.0.md).

---

## [2.8.0] — 2026-12-06

### Veliko unapređenje stabilnosti, pristupačnosti, snimanja i Android funkcionalnosti (Windows + Android)
- **Popravka greške pri pokretanju posle ažuriranja (*„Dare World Radio not start properly“*):** instalirana Windows verzija se uvek ažurira preko kompletnog tihog instalera (`Setup.exe`) kako se nikada ne bi pojavila neusklađenost `.deps.json` / `.NET` biblioteka; dodati su `WAL checkpoint` bekap baze, bezbedan povratak na prethodnu verziju (bez blokiranja dijalogom pri `--updated-from` grešci), čitljiva lokalizovana poruka sa putanjom do log fajla i automatski oporavak oštećenog `settings.json` ili read-only portable foldera; popravljen je `WM_QUERYENDSESSION` za čisto zatvaranje iz sistemske trake tokom nadogradnje.
- **Popravka omiljenih stanica (Windows + Android):** trenutni prikaz dodate stanice u omiljenim, automatsko osvežavanje liste, normalizovana deduplikacija po URL-u i UUID-u, potvrda uklanjanja, očuvanje fokusa i potpune NVDA/JAWS/TalkBack potvrde.
- **Napredno snimanje radio-programa (Windows + Android):** dva režima snimanja — **jedan fajl** i **automatsko razdvajanje po pesmama** (na osnovu ICY / LibVLC metapodataka, npr. `Zdravko_Colic_Ti_mozes_sve.mp3`), bez praznih fajlova, sa izborom foldera, kvaliteta, prikazom trajanja i veličine fajla, i stabilnim radom u pozadini.
- **Univerzalni uvoz i izvoz omiljenih stanica (Windows <-> Android):** izvoz i uvoz u JSON (Windows ↔ Android kompatibilno), CSV (sa mapiranjem kolona za migraciju iz ExYu Radio / RadioBox lista) i M3U/PLS, uz validaciju URL-ova, deduplikaciju i potvrdu korisnika.
- **Slovenački jezik (`Slovenščina`):** kompletan i dosledan prevod celog interfejsa, menija, podešavanja, poruka grešaka, snimača, tajmera, alarma i ažuriranja na obe platforme (Windows: svih 18 jezika usklađeno na 524 ključa; Android: SR latinica, SR ćirilica, slovenački i engleski — 347 ključeva).
- **Android 2.8.0 unapređenja:** potpuno reorganizovan katalog sa fasciklama i potfasciklama + izbor prikaza (*Sve / Samo domaće / Samo svetske*), popravljena TalkBack navigacija i brz povratak na početak liste, automatsko pauziranje tokom telefonskog poziva (Audio Focus) sa opcijom automatskog nastavka, snimač u pozadini, tajmer za zakazano snimanje, radio-alarm (jednokratni/dnevni, jačina, postepeno pojačavanje, odlaganje 10 min, rezervni ton), 5-pojasni ekvilajzer (8 profila) i ALC (Automatic Level Control).
- **Popravljen BN Radio Bijeljina i centralni katalog v2.8.0 (63.244 stanice, 232 države, 3.875 gradova):** uživo verifikovan zvanični strim **BN Radio Bijeljina** (`https://stream.radiobn.net/;.mp3`, MP3 192 kbps stereo, ICY metapodaci), uklonjeni duplikati i neispravni zapisi, sinhronizovano identično na Windows i Android (`Catalog/Check-CatalogQuality.ps1` alat za redovnu proveru baze).

---

## [2.6.2] — 2026-12-05

### Zajednička centralna baza (Windows + Android), čišćenje duplikata i ispravka pretrage
- **Zajednička centralna baza radio-stanica za Windows i Android (`Catalog/`):** sve nove stanice, ispravke strim adresa i uklanjanja duplikata sada se održavaju na jednom mestu (`Catalog/curated_stations.json`, `Catalog/catalog-manifest.json`, `Catalog/catalog.db.gz`), a obe aplikacije automatski preuzimaju ažuriranja u pozadini bez gubitka omiljenih stanica, sopstvenih stanica ili istorije slušanja, uz potpuni rad bez internet konekcije koristeći lokalno sačuvanu bazu.
- **Potpuno uklanjanje duplikata i standardizacija kataloga:** provereno je svih **65.377** stanica, uklonjeno je **2.855** duplikata i **17** trajno neispravnih zapisa bez brisanja različitih programa istog naziva, očišćeno je **455** Zeno token URL-ova i ispravljen je DNS problem za **21** BH Telecom strim. Konačna jedinstvena baza na obe platforme sadrži **62.525** stanica iz **232** države i **3.707** gradova.
- **Ispravka prijavljenih neispravnih stanica i dodavanje novih stanica:** ispravljeni su zvanični strimovi za **Antena Zagreb** (sa podkanalima Rock/Hit/Love/Dance), **BH Radio 1**, **Federalni Radio**, **Radio Kameleon Tuzla** i **RTV 7 Tuzla (Radio 7)**; dodati su **Makedonsko Radio Sat (MRT 4)** (sa dinamičkim razrešavanjem potpisanih HLS strimova za `play.mrt.com.mk/live/*`), **MRT 2** i **MRT 3**, kao i svih **16** radio-stanica iz korisničkih lista za Srbiju i Bosnu i Hercegovinu (uključujući **Radio Music Maestro Valjevo**).
- **Ispravka polja za pretragu i NVDA pristupačnosti:** omogućeno je normalno brisanje pojedinačnih slova i reči (`Backspace`, `Delete`, `Ctrl+Backspace`, `Ctrl+Delete`), slobodno pomeranje kursora (`Left`, `Right`, `Home`, `End`, `Ctrl+Left/Right`) bez otimanja prečica i bez automatskog selektovanja celog teksta; dodato je pristupačno dugme za brisanje kompletnog unosa koje vraća fokus tastature u polje za pretragu i `Escape` brisanje sa NVDA najavom.

---

## [2.6.1] — 2026-12-03

### Ciljana ispravka sistema za automatsko ažuriranje
- **Trenutni iskačući dijalog pri pokretanju:** čim korisnik pokrene **Dare World Radio** i uđe u glavni prozor aplikacije, provera nove verzije se pokreće automatski u pozadini bez blokiranja pokretanja i bez veštačkog odlaganja. Ako je dostupna nova verzija, odmah se prikazuje modalni dijalog (*„Dostupna je nova verzija Dare World Radio. Da li želite da preuzmete i instalirate najnovije ažuriranje?“*) sa opcijama **Da** i **Ne**, bez potrebe da korisnik traži obaveštenje tasterom `Tab` ili ulazi u podešavanja.
- **Automatski fokus tastature na „Da“:** pri otvaranju dijaloga fokus tastature je odmah i pouzdano postavljen na dugme **Da**, tako da pritisak na `Enter` odmah pokreće preuzimanje i instalaciju, `Tab` / `Shift+Tab` ciklično menjaju fokus između **Da** i **Ne**, a `Escape` zatvara dijalog i vraća fokus na glavni prozor.
- **Potpuna UIA pristupačnost za NVDA, JAWS i Windows Narator:** dijalog koristi nativna UI Automation Dialog svojstva (`IsDialog=true`), jasne nazive naslova, poruke i dugmadi bez skrivenih suvišnih elemenata, kako bi čitači ekrana odmah i pravilno pročitali naslov, poruku i fokusirano dugme **Da**.
- **Tiho ponašanje kada nema ažuriranja ili interneta:** kada nova verzija nije dostupna ili internet veza nije aktivna, ne prikazuje se nikakav dijalog niti greška koja ometa korišćenje radija.
- **Puna kompatibilnost sa prethodnim verzijama:** izdanje `v2.6.1` je u potpunosti kompatibilno sa sistemom ažuriranja u verzijama `2.1.0`–`2.6.0` (Setup.exe, Portable.zip, Update.zip i `SHA256SUMS.txt`).

---

## [2.6.0] — 2026-12-03

### Unapređenja, ispravke i nove funkcionalnosti

#### 1. Značajno proširenje i verifikacija baze radio-stanica iz više izvora (65.377 stanica)
- Postojeća SQLite baza ([Database/dare_world_radio.db](Database/dare_world_radio.db)) proširena je sa **60.432** na **65.377** jedinstvenih radio-stanica iz **234** države i **3.877** gradova (**+4.945** novih proverenih stanica, **0** dupliranih URL adresa, `PRAGMA integrity_check: ok`).
- Pored zvaničnog **Radio Browser API** kataloga (`radio-browser.info`), istraženi su dodatni regionalni izvori uz strogo poštovanje `robots.txt` i uslova korišćenja, pri čemu su uspešno iskorišćeni **Radio Skala** (`radioskala.com`, +94 proverene stanice), **Radio Balkan** (`radiobalkan.net`, +84 proverene stanice) i **Balkan Radio** (`stream.balkanradio.cc`, +65 proverenih stanica), uz direktno live testiranje strimova pre ubacivanja u bazu.
- **Značajno proširenje Ex-YU i balkanskih država (+457 novih proverenih stanica, od čega +298 iz Ex-YU):**
  - **Srbija (RS):** 354 → **503** (+149)
  - **Hrvatska (HR):** 263 → **329** (+66)
  - **Bosna i Hercegovina (BA):** 162 → **179** (+17)
  - **Severna Makedonija (MK):** 43 → **54** (+11)
  - **Crna Gora (ME):** 62 → **70** (+8)
  - **Slovenija (SI):** 120 → **127** (+7)
  - **Grčka (GR):** 1.946 → **2.045** (+99)
  - **Rumunija (RO):** 863 → **900** (+37)
  - **Turska (TR):** 711 → **740** (+29)
  - **Mađarska (HU):** 344 → **360** (+16)
  - **Bugarska (BG):** 320 → **335** (+15)
  - **Albanija (AL):** 109 → **112** (+3)
- Dodata evidencija izvora (`source`) i vremena dodavanja (`added_at_utc`) za svaku stanicu, nova kategorija **„Najnovije dodate radio-stanice“**, kao i zaštita od ponovnog ubacivanja duplikata i očuvanje stanica iz svih izvora pri osvežavanju baze.

#### 2. Popravka dugmeta „Pusti / Zaustavi“ i potpuno usklađivanje miša i tastera `Enter`
- Dugme za reprodukciju u plejer traci, traci radnji liste stanica, Mojim radio-stanicama i Istoriji sada poziva **potpuno istu jedinstvenu funkciju** (`ToggleOrPlaySelectedCommand`) kao i taster `Enter`.
- Klikom mišem na dugme **Pusti** pokreće se izabrana radio-stanica, a dugme odmah menja naziv i stanje u **Zaustavi**; ponovnim klikom na **Zaustavi** reprodukcija se prekida i dugme se vraća u **Pusti**.
- Izbor druge stanice tokom reprodukcije i pritisak na `Enter` ili klik na dugme čisto zaustavlja prethodnu i pokreće novu stanicu bez dvostrukog pokretanja i bez zamrzavanja aplikacije (dodato trenutno otkazivanje prethodnog razrešavanja URL-a u `RadioPlayerService`).
- Potpuna pristupačnost za **NVDA**, **JAWS** i **Windows Narator**: dinamičko ažuriranje `AutomationProperties.Name`, `AutomationProperties.ItemStatus` i UIA `LiveRegion` objava stanja.

#### 3. Veliko unapređenje pretrage i SQLite FTS5 indeksiranja
- Uvedena je SQLite **FTS5** tabela za pretragu punog teksta (`stations_fts`) sa automatskim trigger-ima i normalizovanim kolonama (`name_norm`, `city_norm`, `tags_norm`, `language_norm`), čime pretraga baze od preko 65.000 stanica radi trenutno (u nekoliko milisekundi) već tokom kucanja.
- Dodat je novi opseg pretrage **Jezik** (`SearchField.Language`) uz podršku za lokalizovane nazive jezika (*srpski*, *hrvatski*, *engleski*, *nemački* itd.), kao i brzo dugme za brisanje teksta pretrage (`✕`).
- Potpuno podržana pretraga bez obzira na velika/mala slova, dijakritičke znake (`č, ć, š, ž, đ`), latinicu i ćirilicu (*Beograd / Београд*, *Srbija / Србија*, *Sarajevo / Сарајево*, *Naxi*, *Ex Yu / Ex-YU*), delove naziva i rangiranje po relevantnosti.

#### 4. Unapređeni sistem automatskog ažuriranja preko GitHub Releases
- Pri pokretanju programa automatski se proverava najnovije GitHub izdanje bez ikakvog obaveštenja kada je aplikacija već ažurirana i bez prekidanja slušanja radija.
- Kada je dostupna nova verzija, prikazuje se pristupačan dijalog **„Dostupna je nova verzija Dare World Radio. Da li želite da ažurirate aplikaciju sada?“** sa dugmadima **Da** i **Ne**.
- Izborom **Da** pokreće se preuzimanje sa prikazom napretka **0–100%** i pristupačnim čitanjem za **NVDA**, **JAWS** i **Windows Narator** uz obaveznu **SHA-256** i proveru integriteta paketa.
- Kada preuzimanje i verifikacija dostignu **100%**, prikazuje se poruka da je ažuriranje spremno i fokus se postavlja na dugme **U redu**; klikom na **U redu** glavna aplikacija se zatvara, poseban updater zamenjuje fajlove (čuvajući bazu, omiljene i podešavanja, uz automatski povratak na prethodnu verziju u slučaju greške) i automatski pokreće novu verziju radija.

---

## [2.5.0] — 2026-12-02

### Unapređenja i nove funkcionalnosti

#### 1. Značajno proširena i deduplikovana međunarodna SQLite baza radio-stanica (ugrađena u paket)
- U projekat i instalacione pakete (`Setup.exe`, `Portable.zip` i `Update.zip`) ugrađena je ažurirana SQLite baza ([Database/dare_world_radio.db](Database/dare_world_radio.db)) sa **60.432** jedinstvene radio-stanice iz svih **234** države podržane u Radio Browser katalogu.
- Uklonjeno je **4.653** stvarnih duplikata (po kanonizovanom stream URL-u i dupliranim zapisima istih stanica), uz potpuno očuvanje svih različitih programa iste radio-kuće i svih postojećih stream adresa (nijedna stanica nije brisana zbog neaktivnog linka).
- **Srbija (354 aktivne stanice):** kompletni programi Radio Beograda (*Radio Beograd 1, 2, 3, 202, RTS Pletenica, Rokenroler, Džuboks, Vrteška*), *Sputnik Srbija*, zaseban unos *Radio Kula Medija (Q Radio)* uz očuvanu postojeću *Radio Kulsku Komunu*, kao i nove regionalne i lokalne stanice (*Radio Antena Bor, Radio Antena Novi Sad, Radio Biser Plus Požarevac, Radio Bravo Požarevac, Radio Diskos Aleksandrovac, Radio Duki BG, Romski Radio Novi Svet, Romski Radio Nena* i dr.).
- **Crna Gora (62 stanice u 11 gradova):** dodati *Radio Crne Gore 1 (RCG 1)*, *Radio Bar*, *Radio Herceg Novi*, *Radio Jadran*, *Radio D*, *Radio Titograd*, *Radio Podgorica*, *Radio Elita Ulcinj*, *Radio Dux*, *Radio Tivat* i brojne druge nacionalne i lokalne stanice.
- **Automatska primena baze pri prvoj instalaciji i nadogradnji:** nova instalacija odmah dobija kompletnu bazu od 60.432 stanice, dok postojeća instalacija pri nadogradnji na 2.5.0 automatski osvežava katalog uz potpuno očuvanje omiljenih stanica, Mojih radio-stanica i istorije slušanja.

#### 2. Taster `Enter` — pokretanje, zaustavljanje i promena radio-stanice
- Pritisak na `Enter` kada je izabrana radio-stanica pokreće reprodukciju.
- Ponovni pritisak na `Enter` kada je izabrana stanica već aktivna čisto zaustavlja reprodukciju.
- Izbor druge radio-stanice i pritisak na `Enter` zaustavlja prethodnu i pokreće novu stanicu.
- Zaštita od greške kada nijedna stanica nije izabrana, zaštita od dvostrukog izvršavanja i ponavljanja tastera (`IsRepeat`), bez ometanja tastera `Enter` u poljima za pretragu, dugmadima, padajućim listama, menijima i dijalozima.

#### 3. NVDA i JAWS pristupačnost
- Jasno, trenutno govorno najavljivanje pokretanja/povezivanja, promene radio-stanice i zaustavljanja reprodukcije preko UIA `LiveRegion` mehanizma bez krađe fokusa i bez narušavanja postojećih prečica.

---

## [2.4.0] — 2026-12-01

### Unapređenja i nove funkcionalnosti

#### 1. Potpuno automatsko zatvaranje, zamena fajlova, ponovno pokretanje i provera nakon ažuriranja
- Unapređen spoljašnji proces ažuriranja i za **mala** i za **velika** ažuriranja bez ikakvog instalacionog čarobnjaka: program proverava SHA-256 integritet, čeka bezbedno zatvaranje stare instance (izbegavajući zaključane fajlove), zamenjuje programske datoteke, automatski pokreće novu verziju i proverava da li se nova verzija zaista uspešno pokrenula.
- Ukoliko nova verzija ne uspe da se pokrene ili dođe do greške, automatski se aktivira bezbedni **rollback** na prethodnu funkcionalnu verziju, uz potpuno očuvanje podešavanja, omiljenih, Mojih stanica, prečica, baze i snimaka.

#### 2. Završno obaveštenje nakon uspešnog ažuriranja i čišćenje starih instalacionih datoteka
- Dodat pristupačan modalni dijalog (`UpdateResultWindow`) koji se prikazuje **tek nakon potvrde da je nova verzija uspešno pokrenuta**, sa tačno prevedenim tekstom i dugmetom za potvrdu na svih 17 jezika, automatskim fokusom na dugme za potvrdu, podrškom za `Enter`, `Space`, `Escape` i klik mišem, kao i potpunom pristupačnošću za NVDA i JAWS. U slučaju greške ili povratka na staru verziju prikazuje se prevedena poruka o grešci.
- Tek nakon potvrđenog pokretanja nove verzije automatski se brišu stari automatski preuzeti instalacioni paketi i privremene/bekap datoteke iz foldera `Updates`, bez diranja korisničkih podataka ili fajlova koje je korisnik samostalno preuzeo.

#### 3. Automatski fokus na navigacione kartice pri pokretanju
- Odmah pri pokretanju programa fokus se automatski postavlja na aktivnu navigacionu karticu (**Početna** ili poslednju zapamćenu karticu), tako da kretanje strelicama radi momentalno bez dodatnog pritiskanja `Tab` tastera, uz očuvanje punog korišćenja mišem i potpunu kompatibilnost sa NVDA i JAWS.

#### 4. Preuzimanje kompletnog korisničkog uputstva (TXT i PDF) u Podešavanja → Pomoć
- U devetoj kartici **Podešavanja → Pomoć** dodato je posebno dugme za preuzimanje kompletnog korisničkog uputstva u pristupačnom **TXT** (UTF-8 sa BOM) i **PDF** (Unicode sa ugrađenim TrueType fontom, `ToUnicode` CMap-om, `/Lang` metapodacima, obeleživačima poglavlja, CJK i arapskim RTL oblikovanjem) formatu na svih 17 jezika.

#### 5. Ubrzavanje učitavanja kontinenata, država i radio-stanica
- Dodati kompozitni SQLite indeksi, veći memorijski keš (`cache_size`, `mmap_size`), memorijsko keširanje brojača/država/gradova sa automatskom invalidacijom pri izmenama, grupno ažuriranje UI kolekcija (`BulkObservableCollection`), paralelno učitavanje filtera i Brotli kompresija + paralelno ispitivanje Radio Browser API ogledala uz neblokirajući indikator učitavanja.

#### 6. Lokalno pamćenje pozicije kursora i poslednje navigacije
- Program lokalno čuva poslednju otvorenu karticu, kontinent, državu, grad i poziciju kursora u listi radio-stanica (`navigation_state.json`, strogo lokalno na disku — nikada na OneDrive ili drugim cloud servisima), koristeći kanonske identifikatore nezavisne od jezika programa, uz bezbedan povratak na najbližu dostupnu stavku ukoliko neka stanica ili država više ne postoji.

#### 7. Izmena odbijanja uslova korišćenja u instaleru
- Izbor opcije „Ne prihvatam“ tokom instalacije više ne zatvara instaler odmah, već prikazuje pristupačan dijalog potvrde sa opcijama **„Vrati se na uslove korišćenja“** i **„Odustani od instalacije“**.

#### 8. Potpuna međunarodna podrška — 17 jezika (18 jezičkih varijanti), arapski RTL, CJK fontovi i automatsko prepoznavanje jezika Windows-a
- Dodato 10 novih jezika uz očuvanje svih postojećih (uključujući srpsku latinicu i ćirilicu): **Srpski (latinica i ćirilica)**, **Engleski**, **Nemački**, **Francuski**, **Španski**, **Italijanski**, **Ruski**, **Hrvatski**, **Bosanski**, **Slovenački**, **Makedonski**, **Kineski (pojednostavljeni)**, **Arapski (sa punim RTL rasporedom)**, **Japanski**, **Portugalski**, **Poljski** i **Turski**.
- Instaler i program pri prvom pokretanju automatski prepoznaju jezik Windows sistema (uključujući regionalne varijante) bez početnog blokirajućeg prozora za izbor jezika, uz automatski prelazak na engleski za nepodržane jezike i mogućnost ručne promene jezika na uvodnoj strani instalera i u Podešavanjima.

#### 9. Unapređena podrška za miš, tastaturu i čitače ekrana u jednoj jedinstvenoj aplikaciji
- Dodati vidljivi hover efekti, `Hand` kursor na stavkama listi/kartica/polja, pristupačan kontekstni meni i za listu snimaka, jasni pokazivači fokusa i prilagođena RTL navigacija strelicama.

---

## [2.3.0] — 2026-12-01

### Unapređenja i ispravke

#### 1. Čistiji početni ekran
- Sa gornje trake glavnog prozora uklonjena su isključivo dva dugmeta za ažuriranje (**Proveri i instaliraj ažuriranje** i **Preuzmi novu verziju**).
- Kompletan interfejs za radio-stanice (pretraga, filteri, kontinenti, države, omiljene, nasumična stanica, glasovne komande, plejer i snimanje) ostao je nepromenjen, dok su funkcije ažuriranja i dalje u potpunosti dostupne u **Podešavanja → Ažuriranja** (i prečicom `Ctrl+U`).

#### 2. Ispravka navigacije i fokusa kroz 10 kartica u Podešavanjima
- Otklonjen uzrok preskakanja kartica pri kretanju strelicama Levo i Desno (višeredno prelamanje i preuređivanje `TabPanel`-a u WPF-u zamenjeno je jednorednom kliznom trakom kartica sa determinističkom navigacijom po indeksu 1–10).
- Svih 10 kartica sada imaju stalan i nepromenljiv redosled (`Opšta podešavanja`, `Reprodukcija`, `Baza radio-stanica`, `Izgled`, `Pristupačnost`, `Privatnost`, `Snimanje`, `Ažuriranja`, `Pomoć`, `Tastaturne prečice`), fokus uvek ostaje na izabranoj kartici, a NVDA i JAWS najavljuju naziv i redni broj (`X od 10`).

#### 3. Deveta kartica — Pomoć
- Dodata deveta kartica **Pomoć** sa detaljnim, preglednim i potpuno pristupačnim uputstvom za korišćenje svih stvarno implementiranih funkcija programa na svih 8 jezika (tematska lista + fokusabilno polje za čitanje liniju po liniju u NVDA i JAWS).

#### 4. Deseta kartica — Tastaturne prečice
- Dodata deseta kartica **Tastaturne prečice** sa pregledom svih 18 prečica, izmenom kombinacije tastera tastaturom (sa trenutnom vizuelnom i govornom potvrdom), proverom zauzetosti i upozorenjem u slučaju dupliranja, vraćanjem pojedinačne ili svih prečica na fabrička podešavanja i automatskim čuvanjem koje se pamti posle ponovnog pokretanja programa.

#### 5. Potpuno automatski sistem ažuriranja bez instalacionog čarobnjaka
- Unapređen sistem ažuriranja za **mala** i **velika** ažuriranja: prikaz tipa ažuriranja i spiska novina, napredak 0–100%, SHA-256 i PE/ZIP provera integriteta, bezbednosna kopija korisničkih podataka (`settings.json` i SQLite baza), automatska tiha instalacija bez ponovnog pokretanja čarobnjaka (čuva postojeću putanju, jezik, omiljene, prilagođene prečice i sva podešavanja), automatsko zatvaranje stare instance i automatsko pokretanje ažurirane verzije.
- Dodata zaštita od istovremenog pokretanja dve instance programa (`SingleInstance` mutex + aktivacija postojećeg prozora) i zabrana pokretanja programa dok instalacija ažuriranja nije u potpunosti završena.
- Dodat oporavak prethodne verzije (**rollback**) i jasno pristupačno obaveštenje ukoliko instalacija ne uspe, kao i mogućnost ponovnog pokušaja preuzimanja.
- Klasični instalacioni čarobnjak sačuvan je isključivo za prvu instalaciju programa.

---

## [2.2.0] — 2026-11-30

### Popravke i unapređenja

#### 1. Pouzdana reprodukcija radio-stanica (`RadioPlayerService` & `MainViewModel`)
- Popravljeno dugme **Reprodukuj** tako da pouzdano pokreće reprodukciju sa Početne strane (brze liste), iz lista stanica, Mojih radio-stanica, Istorije i Snimaka, kao i da nastavlja pauziranu stanicu ili jasno obaveštava korisnika kada nijedna stanica nije izabrana.
- Dodato razrešavanje `.pls`, `.m3u`, `.asx` i `.xspf` plejlisti i automatska obrada LibVLC podstavki (`SubItems`) pre pokretanja reprodukcije.
- Dodat fallback na originalni `Url` kada je `UrlResolved` zastareo ili nedostupan, kao i nadzor isteka vremena povezivanja (15 s) kako strim nikada ne bi ostao beskonačno u stanju „Povezivanje...“.
- Dodata izolacija sesija reprodukcije (sprečava da zastareli događaji prethodne stanice utiču na novu stanicu), provera dostupnosti mreže sa jasnim obaveštenjem bez interneta, i pouzdano pauziranje/nastavljanje live strimova (uz dinamičku promenu dugmeta **Pauziraj** ↔ **Nastavi**).

#### 2. Popravka liste kontinenata i država i puna pristupačnost za NVDA / JAWS
- Otklonjen uzrok zbog kojeg je NVDA izgovarao „Države, lista, DareWorldRadio.Models.FacetCount...“ — svi modeli (`FacetCount`, `FavoriteCategory`, `LanguageOption`, `NavigationItem`, `RadioStation`, `RecordingItem`, `ListeningHistoryEntry`) sada imaju čist `ToString()` i eksplicitan `AutomationProperties.Name` na svim stavkama listi i padajućih menija.
- Otklonjen beskonačni Tab ciklus u NVDA i JAWS: sve liste (`ListBox`) globalno i eksplicitno koriste `KeyboardNavigation.TabNavigation="Once"` i `DirectionalNavigation="Contained"`.
- Popravljeno ažuriranje liste država i radio-stanica pri promeni kontinenta i države (uklonjeno curenje starih filtera iz druge sekcije i dodato otkazivanje zastarelih asinhronih upita).
- Pojednostavljen tok za korisnike čitača ekrana: Kontinenti → Države → Radio-stanice (uz `Enter`/`Strelica desno` za prelazak na sledeću listu, `Backspace`/`Strelica levo` za povratak, i brzu pretragu prvim slovom).
- Kretanje strelicama kroz glavni meni u levoj traci više ne otvara nenamerno modalne prozore (Podešavanja, Podrži razvoj, O programu, Licenca otvaraju se na `Enter`, `Space` ili klik).

#### 3. Kopiranje direktne URL adrese audio-strima
- Dodata opcija **Kopiraj URL adresu** dostupna preko dugmeta u traci sa alatkama, kontekstnog menija (`Desni klik`, `Shift+F10` ili `Menu` taster) i tastaturne prečice `Ctrl+Shift+C`.
- Kopira isključivo stvarnu adresu audio-strima (nikada samo naziv ili internet stranicu), obaveštava korisnika tekstualno i putem NVDA/JAWS najave, i prikazuje jasnu poruku ako direktna adresa nije dostupna.

#### 4. Unapređenje pronalaženja stanica
- Dodata funkcija **Slušaj nasumičnu stanicu** (dugme u glavnom zaglavlju i prečica `Ctrl+L`) koja bira aktivnu radio-stanicu i najavljuje izabranu stanicu čitaču ekrana.
- Proširena pretraga izborom opsega (**Sve**, **Naziv stanice**, **Država**, **Žanr**) sa najavom broja rezultata za čitače ekrana.
- Dodato dugme **Nazad** (`Alt+Levo` / `Escape`) za jednostavan povratak na prethodnu sekciju i prethodni izbor.

#### 5. Sistem glasovnih komandi (srpski i engleski jezik)
- Dodato dugme **Glasovne komande** direktno na glavni prozor (`Ctrl+Shift+V`) sa preglednim panelom koji prikazuje status mikrofona, izbor jezika prepoznavanja govora (**Srpski `sr-RS`** prioritetno i **English `en-US`**), dugme za eksplicitno pokretanje/zaustavljanje slušanja i poslednju prepoznatu komandu.
- Podržane sve glavne glasovne komande: *Pokreni radio*, *Zaustavi radio*, *Pauziraj reprodukciju*, *Pojačaj zvuk*, *Smanji zvuk*, *Isključi zvuk*, *Uključi zvuk*, *Sledeća radio stanica*, *Prethodna radio stanica*, *Pusti Radio Beograd*, *Pusti [naziv stanice]*, *Otvori omiljene stanice*, *Otvori podešavanja*, *Zatvori program*.
- Lokalno prepoznavanje govora putem `NAudio` + `Whisper.net` (bez slanja glasa na eksterne servise); mikrofon nikada ne sluša bez izričitog uključivanja, a program u potpunosti radi i bez mikrofona uz pristupačna obaveštenja.

#### 6. Proširenje baze stanica, kategorije i održavanje strimova
- Dodata nova sekcija **Kategorije stanica** i filter kategorija: **Nacionalne radio stanice**, **Lokalne radio stanice**, **Informativne stanice**, **Muzičke stanice**, **Sportske stanice** i **Zabavne stanice**.
- Prošireno pokriće svetskih radio-stanica i gradova za Srbiju, BiH, Hrvatsku, Crnu Goru, Severnu Makedoniju, Sloveniju, Nemačku, Austriju, Švajcarsku, Francusku, Italiju, Veliku Britaniju, SAD, Kanadu, Australiju i ceo svet preko Radio Browser API-ja.
- Dodata pretraga po gradu (`Grad`), dugme **Proveri dostupnost strima**, **Učitaj nove stanice**, **Ukloni duplikate i neispravne** i filter **Samo aktivne stanice**.

#### 7. Ispravka podešavanja („Sačuvaj promene“)
- Ispravljeno čuvanje podešavanja atomskim upisom na disk: klik na **Sačuvaj promene** odmah čuva sve opcije (uključujući jezik, temu, font, jačinu zvuka, glasovne komande, filtere i prečice) i automatski zatvara prozor podešavanja vraćajući korisnika na glavni prozor bez dodatnog zatvaranja.
- Ukoliko čuvanje ne uspe, prozor podešavanja ostaje otvoren i prikazuje jasno pristupačno obaveštenje o grešci (vizuelno i putem NVDA/JAWS najave).

#### 8. Automatsko ažuriranje i odvojeno ručno preuzimanje (GitHub Releases)
- Dodato dugme **Proveri i instaliraj ažuriranje** (provera najnovije verzije na zvaničnom GitHub Releases repozitorijumu, prikaz novina, napredak preuzimanja, SHA-256 i PE/ZIP verifikacija integriteta, bezbedno zatvaranje i ponovno pokretanje).
- Dodato posebno odvojeno dugme **Preuzmi novu verziju** na glavnom prozoru, u Podešavanjima i u O programu, koje otvara zvaničnu GitHub stranicu za ručno preuzimanje instalacione EXE (`Dare World Radio 2.2.0 Setup.exe`) i Portable ZIP (`Dare World Radio 2.2.0 Portable.zip`) verzije.

---

## [2.1.0] — 2026-11-30

### Nove funkcionalnosti

#### 1. Snimanje internet radio-stanica (`Snimci`)
- Dodata kompletna funkcija snimanja internet radio-programa nezavisno od reprodukcije (koristi zasebnu LibVLC instancu bez dupliranja zvuka).
- Dodata dugmad **Započni snimanje** i **Zaustavi snimanje** u donjoj traci plejera i u novoj sekciji **Snimci** (uz prilagodljive prečice `Ctrl+Shift+R` i `Ctrl+E`).
- Prikaz statusa snimanja uživo, trajanja (`HH:mm:ss`) i trenutne veličine snimka.
- Podrška za **MP3** snimanje sa izborom bitrate-a: **128 kbps**, **192 kbps** i **320 kbps**.
- Podrška za **AVI** snimanje **isključivo** kada izvorni strim zaista sadrži video zapis; za audio-only radio-strimove program sprečava pravljenje lažnog video fajla i jasno objašnjava korisniku da AVI nije dostupan.
- Automatsko imenovanje fajlova po nazivu stanice i datumu/vremenu (`Stanica_YYYY-MM-DD_HH-mm-ss.mp3`), kao i opcija unosa sopstvenog naziva pre snimanja.
- Izbor foldera za čuvanje snimaka (u sekciji **Snimci** i u **Podešavanja → Snimanje**).
- Pregled liste prethodno snimljenih emisija sa mogućnošću **reprodukcije u ugrađenom plejeru**, **promene naziva**, **brisanja** (uz potvrdu) i **otvaranja foldera sa snimcima**.
- Zaštita od pokretanja više istovremenih snimanja iste stanice.
- Bezbedno čuvanje snimka u slučaju iznenadnog prekida emitovanja radio-stanice i prilikom zatvaranja programa.

#### 2. Automatsko ažuriranje preko GitHub Releases
- Implementiran kompletan sistem automatskog ažuriranja isključivo sa zvaničnog repozitorijuma `https://github.com/daretadija-code/dare-world-radio`.
- Automatska provera novih verzija prilikom pokretanja programa (podesivo u **Podešavanja → Ažuriranja**) i ručna provera u **Podešavanja → Ažuriranja** i **O programu**.
- Poređenje trenutne i najnovije verzije, prikaz broja nove verzije i opisa promena, sa dugmadima **Ažuriraj sada** i **Kasnije**.
- Obavezna provera **SHA-256** kontrolnog zbira pre pokretanja instalacije ili zamene fajlova (sa podrškom za `SHA256SUMS.txt`, GitHub API digest i checksum tabelu iz opisa izdanja).
- **Instalaciona verzija (EXE):** automatsko preuzimanje, SHA-256 verifikacija, čuvanje podešavanja/baze/omiljenih/snimaka i pokretanje instalera uz Windows dozvole.
- **Portable verzija (ZIP):** automatsko preuzimanje, SHA-256 verifikacija, zamena programskih fajlova bez instalacije, očuvanje kompletnih korisničkih podataka (`Data/`, `Database/`, `Recordings/`, `settings.json`, `portable.flag`) i automatski povratak (**rollback**) na prethodnu verziju ukoliko ažuriranje ne uspe.

#### 3. Podrška daljem razvoju (Donacije)
- Dodata stavka **Podrži razvoj** u glavnom meniju i dugme u prozoru **O programu**.
- Prikazan jasan tekst da je program potpuno besplatan, da su donacije dobrovoljne i da nijedna funkcija nije zaključana.
- Prikazani minimalni preporučeni iznosi u svim valutama: **5 EUR**, **5 USD**, **10 KM (BAM)** i **600 RSD**.
- Dodato dugme **Doniraj putem PayPal-a** (`dare.tadija@gmail.com`) i dugme **Kopiraj PayPal email adresu** sa zvučnom/tekstualnom potvrdom za čitače ekrana.

#### 4. Pristupačnost (NVDA, JAWS, Windows Narrator) i lokalizacija
- Svi novi prozori i kontrole (Snimci, Ažuriranja, Podrži razvoj, nove kartice Podešavanja) imaju potpune `AutomationProperties.Name`, `HeadingLevel`, čitanje tastaturom (`Tab`, `Enter`, `Escape`, `F6`) i `LiveRegion` najave.
- Svi novi tekstovi prevedeni na svih 8 jezika (`sr-Latn`, `sr-Cyrl`, `hr`, `bs`, `en`, `de`, `fr`, `ru`).
- Dodati automatizovani testovi za snimanje, stream drop, AVI zaštitu, SHA-256 ažuriranje, Portable rollback i UIA pristupačnost.

---

## [2.0.0] — 2026-11-29

- Prvo zvanično stabilno izdanje Dare World Radio 2.0.0 za Windows 10/11 (x64).
- Globalni katalog internet radio-stanica preko Radio Browser API-ja i lokalne SQLite baze (`WAL` režim).
- Ugrađeni LibVLC motor sa ICY metapodacima, automatskim ponovnim povezivanjem i prelaskom na alternativni strim.
- Omiljene stanice po kategorijama, Moje radio-stanice, Istorija slušanja, 5 tema, 8 jezika i puna podrška za NVDA i JAWS.

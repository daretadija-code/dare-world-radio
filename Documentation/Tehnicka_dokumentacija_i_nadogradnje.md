# Dare World Radio 2.2.0 — Tehnička dokumentacija i vodič za buduće nadogradnje

**Autor:** Darko Tadić (dare.tadija@gmail.com | https://t.me/Dare988)  
**Verzija:** 2.2.0 (Datum izdanja: 30.11.2026.)  
**GitHub:** https://github.com/daretadija-code/dare-world-radio  
**Tehnologije:** C#, .NET 8 LTS (`net8.0-windows`, `win-x64`), WPF, MVVM (`CommunityToolkit.Mvvm`), LibVLCSharp + VideoLAN.LibVLC.Windows, Microsoft.Data.Sqlite, NAudio, Whisper.net, Radio Browser API, GitHub Releases API, Inno Setup 6.

---

## 1. Organizacija projekta

```text
Dare World Radio/
├── Source/
│   ├── DareWorldRadio.sln
│   ├── DareWorldRadio/              # Glavna WPF MVVM aplikacija (.NET 10)
│   │   ├── Converters/              # WPF ValueConverters
│   │   ├── Models/                  # Domen modeli i AppSettings
│   │   ├── Services/                # SQLite, API, LibVLC plejer, A11y, Teme, Lokalizacija, Tray
│   │   ├── Themes/                  # 5 tema (Light, Dark, Blue, Green, HighContrast) + SharedStyles
│   │   ├── ViewModels/              # MainViewModel, SettingsViewModel
│   │   └── Views/                   # MainWindow, SettingsWindow, AboutWindow, InputDialogWindow
│   └── DareWorldRadio.Tests/        # xUnit jedinice i live integracioni testovi
├── Assets/                          # app.ico (multi-res) i app.png
├── Resources/
│   └── Localization/                # JSON prevodi za 8 jezika (sr-Latn, sr-Cyrl, hr, bs, en, de, fr, ru)
├── Database/                        # Lokalna SQLite baza (u razvojnom režimu)
├── Logs/                            # Dnevni log fajlovi (dare_world_radio_YYYY-MM-DD.log)
├── Installer/                       # Inno Setup skripta (DareWorldRadio.iss) i Dare World Radio Setup.exe
├── Portable/                        # Self-contained prenosiva verzija (Dare World Radio Portable.exe)
└── Documentation/                   # Korisničko uputstvo, tehnička dokumentacija i licence
```

---

## 2. Arhitektura i ključni servisi

| Servis | Odgovornost |
|---|---|
| `AppPaths` | Automatski prepoznaje da li aplikacija radi u **Portable** režimu (`portable.flag` ili naziv EXE-a sadrži `Portable`), razvojnom režimu ili instaliranom režimu (`%LOCALAPPDATA%\Dare World Radio`). |
| `DatabaseService` | SQLite sloj (`WAL` režim, indeksirane kolone, paginacija, transakcioni bulk upsert za 40.000+ stanica, omiljene sa kategorijama i redosledom, moje stanice, istorija, pretraga alternativnih strimova). |
| `RadioBrowserApiService` | Automatsko otkrivanje aktivnih servera preko `https://all.api.radio-browser.info/json/servers`, paginirano preuzimanje cele baze (`limit=5000`), failover na rezervne servere, registracija klika (`/json/url/{uuid}`), glasanje, prijava neispravnih stanica i testiranje strimova (uključujući M3U/PLS parsiranje). |
| `RadioPlayerService` | Asinhroni LibVLCSharp motor sa `SemaphoreSlim` sinhronizacijom (nikad ne blokira UI nit), ICY metapodacima (`NowPlaying`/`Title`/`Artist`), reprodukcijom lokalnih snimaka, tajmerom trajanja, automatskim ponovnim povezivanjem i automatskim prelaskom na alternativni strim iste stanice. |
| `RecordingService` | Nezavisna LibVLC instanca (`--aout=dummy`, `--vout=dummy`) za MP3 snimanje (128 / 192 / 320 kbps), provera prisustva video zapisa pre AVI snimanja, zaštita od duplog snimanja iste stanice, očuvanje fajla pri prekidu strima i bezbedno zatvaranje pri izlasku iz programa. |
| `UpdateService` | Automatska i ručna provera novih izdanja isključivo preko zvaničnog GitHub repozitorijuma (`daretadija-code/dare-world-radio`), obavezna SHA-256 verifikacija, podrška za Installer (EXE) i Portable (ZIP) režim sa očuvanjem korisničkih podataka i automatskim rollback-om. |
| `AccessibilityService` | UI Automation `LiveRegionChanged` emiter (`Polite` i `Assertive`) za NVDA i JAWS, bez krađe tastaturnog fokusa. |
| `LocalizationService` | Dinamička lokalizacija preko JSON fajlova u `Resources/Localization/`. Podržava promenu jezika u letu putem `INotifyPropertyChanged` indeksa. |
| `ThemeService` | Dinamička zamena XAML `ResourceDictionary` tema i skaliranje veličine fonta u realnom vremenu. |
| `SettingsService` | JSON perzistencija svih podešavanja i upravljanje Windows Startup unosom u `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. |
| `TrayIconService` | Sistemska traka (System Tray) sa kontekstnim menijem kada je izabrano minimizovanje pri zatvaranju. |

---

## 3. Šema SQLite baze podataka (`dare_world_radio.db`)

- **`stations`**: `station_uuid` (PK), `name`, `name_lower`, `url`, `url_resolved`, `homepage`, `favicon`, `tags`, `country`, `country_code`, `continent`, `state`, `city`, `language`, `codec`, `bitrate`, `votes`, `click_count`, `click_trend`, `last_check_ok`, `last_change_time`, `is_hls`, `is_custom`, `sync_token`.
- **`favorite_categories`**: `id` (PK), `name` (UNIQUE), `sort_order`.
- **`favorites`**: `station_uuid` (PK), `category_id`, `sort_order`, `added_at_utc`, plus `snapshot_*` polja koja čuvaju omiljenu stanicu čak i ako je Radio Browser privremeno ukloni.
- **`listening_history`**: `id` (PK AUTOINCREMENT), `station_uuid`, `station_name`, `country`, `city`, `stream_url`, `tags`, `codec`, `bitrate`, `played_at_utc`.
- **`app_metadata`**: `key` (PK), `value` (`last_sync_utc`).

---

## 4. Kako dodati novi jezik

1. Kopirajte `Resources/Localization/en.json` u `Resources/Localization/<kod>.json` (npr. `es.json` za španski).
2. Prevedite sve vrednosti čuvajući ključeve identičnim.
3. Dodajte novi `LanguageOption("es", "Español")` u `LocalizationService.SupportedLanguages`.
4. Pokrenite `dotnet test` — test `AllEightLanguages_ContainAllRequiredKeys` automatski proverava da ne nedostaje nijedan ključ!

---

## 5. Kako dodati novu temu

1. Kreirajte novi `Themes/<Naziv>Theme.xaml` fajl sa istih 19 `SolidColorBrush` ključeva kao u `DarkTheme.xaml`.
2. Dodajte novu vrednost u enum `AppTheme` (`Models/DomainModels.cs`).
3. Povežite mapiranje u `ThemeService.ApplyTheme(...)` i dodajte lokalizovani naziv u JSON fajlove.

---

## 6. Kompajliranje, testiranje i pakovanje

```powershell
# 1. Build rešenja (.NET 10)
dotnet build "Source\DareWorldRadio.sln" -c Release

# 2. Pokretanje offline jedinica testova
dotnet test "Source\DareWorldRadio.sln" -c Release

# 3. Pokretanje live integracionih testova (Radio Browser API + LibVLCSharp strim)
$env:DWR_LIVE_TEST="1"
dotnet test "Source\DareWorldRadio.sln" -c Release

# 4. Self-contained win-x64 publish za Installer i Portable
dotnet publish "Source\DareWorldRadio\DareWorldRadio.csproj" -c Release -r win-x64 --self-contained true -o "Installer\Staging"

# 5. Kreiranje Setup EXE pomoću Inno Setup 6
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" "Installer\DareWorldRadio.iss"
```

---

## 7. Predlozi za buduće verzije (1.1+)

- **Tajmer za spavanje (Sleep Timer)** i alarm za buđenje uz omiljenu radio-stanicu.
- **Snimanje radio-strima** u MP3/AAC lokalnu datoteku pomoću LibVLC `sout` opcija.
- **Audio ekvilajzer (10-band)** koristeći ugrađeni `LibVLCSharp.Shared.Equalizer`.
- **Izvoz i uvoz omiljenih stanica** u M3U / OPML / JSON formatu.
- **Globalne multimedijalne tipke** (Media Play/Pause/Stop na tastaturi).

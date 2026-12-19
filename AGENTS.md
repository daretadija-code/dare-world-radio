# AGENTS.md — Dare World Radio (Windows)

## Namena projekta
- **Dare World Radio (Windows)** je desktop internet radio plejer za Windows 10/11 (x64).
- Projekat obuhvata: reprodukciju radio stanica, centralni katalog stanica, omiljene, istoriju, snimanje, ažuriranje, pristupačnost, lokalizaciju i prateće alate (instaler/portable/update).

## Vlasnik i granice odgovornosti
- **Autor i vlasnik:** Darko Tadić (GitHub: `daretadija-code`).
- Svi repozitorijumi/projekti ostaju u vlasništvu naloga `daretadija-code`; ne prebacivati na druge naloge.
- Ne menjati licencu, copyright i NOTICE zaglavlja bez izričitog odobrenja.
- Ne objavljivati tajne (lozinke, API ključeve, tokene, privatne sertifikate/keystore podatke).

## Tehnologije (postojeći projekat — ne menjati bez odobrenja)
- **Jezik:** C# (`net8.0-windows`, WPF).
- **UI/obrazac:** WPF + XAML + MVVM (`CommunityToolkit.Mvvm`).
- **Audio:** `LibVLCSharp` + `VideoLAN.LibVLC.Windows`, `NAudio`.
- **Podaci:** `Microsoft.Data.Sqlite` (SQLite/FTS5), JSON resursi/manifesti.
- **Glas/prepoznavanje (postojeće):** `Whisper.net` / `Whisper.net.Runtime` (ako je deo postojeće funkcionalnosti).
- **Testovi:** xUnit (`DareWorldRadio.Tests`).
- **Instaler/pakovanje:** Inno Setup (`Installer/DareWorldRadio.iss`) + PowerShell skripte.
- **CI:** GitHub Actions (`.github/workflows/build.yml`).

> Napomena: Za *nove* Windows projekte standard je C#/.NET 10/WPF (po glavnim uputstvima). Ovaj postojeći projekat zadržava postojeći stack dok vlasnik ne odobri migraciju.

## Struktura repozitorijuma (ključni delovi)
- `Source/DareWorldRadio.sln` — glavno rešenje.
- `Source/DareWorldRadio/` — aplikacija
  - `Views/` (XAML prozori), `ViewModels/`, `Services/`, `Models/`, `Converters/`, `Controls/`, `Themes/`, `Assets/` linkovi.
- `Source/DareWorldRadio.Tests/` — testovi (uklj. UI/accessibility; live integracioni testovi su odvojeni).
- `Assets/` — ikonice/grafika.
- `Catalog/` — katalog, manifesti, provere, version-history.
- `Database/` — lokalna baza/resursi baze.
- `Resources/Localization/` — JSON lokalizacije.
- `Installer/` — Inno Setup skripta, jezici, licence.
- `Server/cloudflare-report-relay/` — opcioni relay (JS/Cloudflare Worker).
- `Documentation/` — uputstva i tehnička dokumentacija.
- `Build-Release.ps1` — build/paketovanje (portable/setup/update/SHA256).
- `version.json`, `update-manifest.json`, `SHA256SUMS.txt` — verzionisanje i release metapodaci.

## Arhitektonska pravila
- Poštovati postojeću MVVM arhitekturu: **Views (XAML)** + **ViewModels** + **Services** + **Models**.
- Poslovnu logiku držati u `Services`/`ViewModels`; code-behind koristiti samo za UI glue koji ne pripada logici domena.
- Ne mešati ovaj projekat sa Android repozitorijumom (`dare-world-radio-android`).
- Ne uvoditi nepotrebne biblioteke, velike refaktore ili promene arhitekture bez opravdanog razloga i odobrenja.

## Pristupačnost (obavezno)
- Očuvati punu pristupačnost za **NVDA**, **JAWS** i **Windows Narrator**.
- Ne žrtvovati pristupačnost radi vizuelnog izgleda.
- Sve nove UI kontrole moraju imati jasan naziv/ulogu/stanje, ispravan fokus i tastaturnu navigaciju.
- Zadržati postojeće prečice, čitljive labele i High Contrast (AAA) podršku.
- Pre objave proveriti bar: fokus, tab redosled, čitanje imena kontrola, dijaloge, Now Playing/plejer kontrole.

## Pravila za izmene
- Pre izmene analizirati zahtev i postojeći kod; ne pretpostavljati tehnologije.
- Sačuvati postojeće funkcionalnosti koje rade.
- Praviti male, ciljane izmene; bez uklanjanja opcija bez odobrenja.
- Za bugfix/feature dodati ili ažurirati testove kada je moguće.
- Ne dirati `LICENSE`, `COPYRIGHT`, `NOTICE` bez odobrenja.

## Verzije i release
- Centralni izvor verzije: `version.json` (mora biti usklađen sa `.csproj`, `Installer/DareWorldRadio.iss`, `LicenseContentProvider.AppVersion` i release metapodacima).
- Pre release-a proveriti `Catalog/version-history.json` i katalog manifest/SHA-256.
- Build/paketovanje: `Build-Release.ps1` (self-contained win-x64), Inno Setup, Portable/Update ZIP + `SHA256SUMS.txt` + `update-manifest.json`.
- CI mora proći (`build.yml`: restore/build/test, bez `LiveIntegrationTests`).

## Testiranje (pre objave)
- Pokrenuti dostupne automatske testove: `dotnet test Source/DareWorldRadio.Tests/DareWorldRadio.Tests.csproj -c Release --filter "FullyQualifiedName!~LiveIntegrationTests"`.
- Ne prijavljivati neuspešan test kao uspešan.
- Ako nešto nije moguće testirati u okruženju (npr. pravi Windows audio uređaj/NVDA/instaler), jasno navesti šta nije testirano i zašto.

## GitHub/objavljivanje
- Repo: `https://github.com/daretadija-code/dare-world-radio` (branch `main`).
- Dokumentacione izmene (AGENTS/README/uputstva) mogu se objaviti nakon provere da ne utiču na kod.
- **Stabilno izdanje aplikacije (GitHub Release)** se objavljuje tek nakon izričite potvrde vlasnika, uz izveštaj: šta urađeno, izmenjeni fajlovi, testovi, verzija, rizici, plan objave.

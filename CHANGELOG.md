# Changelog — Dare World Radio

Sve značajne promene u programu **Dare World Radio** (autor: **Darko Tadić**) dokumentovane su u ovom fajlu.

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

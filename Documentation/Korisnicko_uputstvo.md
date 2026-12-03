# Dare World Radio 2.6.1 — Korisničko uputstvo

**Naziv programa:** Dare World Radio  
**Verzija:** 2.6.1 (Datum izdanja: 03.12.2026.)  
**Autor:** Darko Tadić  
**Kontakt / PayPal:** [dare.tadija@gmail.com](mailto:dare.tadija@gmail.com) | Telegram: https://t.me/Dare988 | GitHub: https://github.com/daretadija-code/dare-world-radio  
**Platforma:** Windows 10 i Windows 11 (64-bit)  
**Licenca:** Potpuno besplatan program za ličnu i nekomercijalnu upotrebu, bez registracije i bez reklama. Kompletnu licencu možete pročitati tokom instalacije ili u programu (sekcija **Licenca** ili **O programu → Prikaži licencu**).

---

## 1. Instalacija i pokretanje

Dare World Radio dostupan je u dve verzije:

1. **Instalaciona verzija (`Installer\Dare World Radio Setup.exe`)**:
   - Pokrenite `Dare World Radio Setup.exe`.
   - Izaberite željenu lokaciju za instalaciju.
   - Po želji označite kreiranje prečice na radnoj površini (Desktop) i u Start meniju.
   - Program možete deinstalirati u bilo kom trenutku preko **Windows Podešavanja → Aplikacije**.
   - Korisnički podaci (lokalna SQLite baza, podešavanja i logovi) čuvaju se u `%LOCALAPPDATA%\Dare World Radio`.

2. **Portable verzija (`Portable\Dare World Radio Portable.exe`)**:
   - Nije potrebna instalacija — jednostavno kopirajte ceo folder `Portable` (npr. na USB fleš memoriju ili bilo koju fasciklu) i pokrenite `Dare World Radio Portable.exe`.
   - Svi podaci (lokalna baza radio-stanica, omiljene, istorija, podešavanja i logovi) čuvaju se u prenosivoj fascikli `Portable\Data`.

---

## 2. Prvo pokretanje i baza radio-stanica

- Prilikom prvog pokretanja, Dare World Radio automatski kontaktira besplatni servis **Radio Browser API** (`https://www.radio-browser.info/`) i preuzima kompletnu svetsku bazu aktivnih internet radio-stanica u lokalnu SQLite bazu.
- Stanice se automatski organizuju po **kontinentima**, **državama**, **gradovima**, **muzičkim žanrovima**, **jezicima** i **kategorijama** (**Nacionalne radio stanice**, **Lokalne radio stanice**, **Informativne stanice**, **Muzičke stanice**, **Sportske stanice**, **Zabavne stanice**).
- Možete koristiti **Osveži bazu radio-stanica** (`Ctrl + R`), **Učitaj nove stanice**, **Proveri dostupnost strima**, **Ukloni duplikate i neispravne** i filter **Samo aktivne stanice** bez potrebe za objavljivanjem nove verzije programa.
- Ako internet trenutno nije dostupan, program automatski prikazuje ranije sačuvane stanice i obaveštava vas da osvežavanje trenutno nije moguće.

---

## 2a. Glasovne komande (srpski i engleski)

- Kliknite dugme **Glasovne komande** na glavnom prozoru (ili pritisnite `Ctrl + Shift + V`) da otvorite panel glasovnog upravljanja.
- Mikrofon je **podrazumevano isključen** i nikada ne sluša bez vašeg izričitog pokretanja dugmetom **Pokreni prepoznavanje govora**.
- Izaberite jezik prepoznavanja govora: **Srpski (`sr-RS`, prioritetno)** ili **English (`en-US`)**.
- Podržane komande: *Pokreni radio*, *Zaustavi radio*, *Pauziraj reprodukciju*, *Pojačaj zvuk*, *Smanji zvuk*, *Isključi zvuk*, *Uključi zvuk*, *Sledeća radio stanica*, *Prethodna radio stanica*, *Pusti Radio Beograd*, *Pusti [naziv stanice]*, *Otvori omiljene stanice*, *Otvori podešavanja*, *Zatvori program*.
- Program u potpunosti radi i bez mikrofona; ukoliko mikrofon ili prepoznavanje govora nisu dostupni, prikazuje se jasno i pristupačno obaveštenje.

---

## 2b. Automatsko ažuriranje (bez čarobnjaka) i ručno preuzimanje

- **Proveri i instaliraj ažuriranje** (dostupno u **Podešavanja → Ažuriranja**, prečicom `Ctrl + U` ili u **O programu**): proverava zvanični GitHub Releases repozitorijum, prikazuje tip ažuriranja (malo ili veliko) i listu izmena, preuzima paket uz napredak 0–100%, proverava SHA-256 i integritet, čuva kopiju korisničkih podataka, automatski zatvara program, instalira novu verziju bez otvaranja instalacionog čarobnjaka, pokreće novu verziju, potvrđuje uspešan završetak pristupačnim dijalogom i uklanja stare automatski preuzete instalacione fajlove.
- **Preuzmi novu verziju** (u **Podešavanja → Ažuriranja** i **O programu**): otvara zvaničnu GitHub stranicu za ručno preuzimanje instalacione EXE (`Dare World Radio 2.6.1 Setup.exe`) ili Portable ZIP (`Dare World Radio 2.6.1 Portable.zip`) verzije. Klasični čarobnjak se koristi isključivo za prvu instalaciju programa (uz automatsko prepoznavanje jezika Windows-a i potvrdu pri odbijanju licence).
- **Preuzimanje kompletnog uputstva (TXT i PDF):** u **Podešavanja → Pomoć** dostupno je posebno dugme za preuzimanje kompletnog pristupačnog uputstva u TXT i PDF formatu na svih 17 jezika.

---

## 3. Glavne sekcije programa

1. **Početna** — Pregled broja stanica, država, omiljenih i poslednjeg osvežavanja, uz brze liste za popularne, nedavno slušane i omiljene stanice.
2. **Sve radio-stanice** — Kompletna lista svih stanica sa paginacijom, brzom pretragom i kombinovanjem filtera.
3. **Države** — Pregled svih dostupnih država sa brojem stanica.
4. **Kontinenti** — Globalna pretraga po kontinentima (Evropa, Azija, Afrika, Severna Amerika, Južna Amerika, Australija i Okeanija) → države → stanice, uz sortiranje po popularnosti, nazivu i broju slušalaca.
5. **Gradovi** — Pregled stanica po gradovima i regijama.
6. **Muzički žanrovi** — Pregled i filtriranje po žanrovima (Rock, Pop, Jazz, Folk, Classical, News, Dance itd.).
7. **Jezici** — Filtriranje stanica po jeziku emitovanja.
8. **Popularne stanice** — Brzi izbor između: *Najpopularnije*, *Najčešće slušane* i *Nedavno dodate*.
9. **Omiljene stanice** — Organizovanje omiljenih stanica u sopstvene kategorije, promena redosleda (Pomeri gore / Pomeri dole) i brzo pokretanje.
10. **Nedavno slušane** — Sažeta lista poslednjih stanica koje ste slušali.
11. **Moje radio-stanice** — Ručno dodavanje, izmena, brisanje i testiranje sopstvenih internet radio-strimova nezavisno od Radio Browser baze.
12. **Snimci** — Snimanje radio-programa u MP3 (128 / 192 / 320 kbps) ili AVI (samo kada strim zaista sadrži video), izbor foldera za snimke, automatsko imenovanje, promena naziva, reprodukcija, brisanje i otvaranje foldera sa snimcima.
13. **Istorija slušanja** — Hronološka lista svih pokrenutih stanica sa datumom i vremenom, mogućnošću ponovnog pokretanja, brisanja pojedinačnih zapisa ili cele istorije, kao i isključivanja beleženja istorije.
14. **Podešavanja** — Kompletna konfiguracija u 10 kartica sa pravilnom navigacijom strelicama Levo i Desno bez preskakanja: Opšta podešavanja, Reprodukcija, Baza radio-stanica, Izgled, Pristupačnost (uključujući glasovne komande), Privatnost, Snimanje, Ažuriranja, Pomoć i Tastaturne prečice.
15. **Podrži razvoj** — Informacije o dobrovoljnoj podršci daljem razvoju programa putem PayPal-a (`dare.tadija@gmail.com`).
16. **O programu** — Informacije o programu, autoru, proveri ažuriranja, podršci razvoju, korišćenim bibliotekama i licencama.

---

## 4. Pretraga i filteri

- Polje za pretragu na vrhu prozora uvek je dostupno iz svake sekcije — nema potrebe da se vraćate na Početnu stranicu.
- Možete pretraživati po nazivu stanice, državi, gradu, kontinentu, jeziku, žanru i formatu, kao i kombinovati padajuće filtere.
- Pritisnite `Enter` u polju za pretragu da pokrenete pretragu — fokus se automatski prebacuje na listu rezultata kako biste odmah koristili strelice **Gore** i **Dole** i pritisnuli `Enter` za reprodukciju.

---

## 5. Prečice na tastaturi i pristupačnost (NVDA i JAWS)

Dare World Radio je projektovan za potpunu upotrebu bez miša i u potpunosti podržava čitače ekrana **NVDA** i **JAWS** putem Windows UI Automation (`AutomationProperties` i `LiveRegion` najava).

| Prečica | Radnja |
|---|---|
| `Ctrl + F` | Fokus na polje za pretragu |
| `Ctrl + P` | Reprodukcija ili pauziranje |
| `Ctrl + S` | Zaustavljanje reprodukcije |
| `Ctrl + Shift + C` | Kopiranje direktne URL adrese audio-strima |
| `Ctrl + L` | Slušaj nasumičnu stanicu |
| `Ctrl + U` | Provera ažuriranja na GitHub-u |
| `Ctrl + Shift + R` | Započinjanje / zaustavljanje snimanja |
| `Ctrl + E` | Otvaranje sekcije Snimci |
| `Ctrl + Gore` | Pojačavanje zvuka (+5%) |
| `Ctrl + Dole` | Smanjivanje zvuka (-5%) |
| `Ctrl + M` | Isključivanje / uključivanje zvuka (Mute) |
| `Ctrl + D` | Dodavanje ili uklanjanje stanice iz omiljenih |
| `Ctrl + R` | Osvežavanje baze radio-stanica |
| `Ctrl + H` | Otvaranje istorije slušanja |
| `Ctrl + O` | Otvaranje omiljenih stanica |
| `Enter` | Pokretanje izabrane stanice u listi ili prelazak na sledeću listu |
| `Shift + F10` / `Menu` | Kontekstni meni stanice (Reprodukuj, Kopiraj URL adresu, Omiljene...) |
| `F6` | Brzo prebacivanje fokusa između panela (Navigacija → Pretraga → Liste → Plejer) |
| `Levo / Desno` (na klizaču zvuka) | Smanjivanje / pojačavanje zvuka |
| `Alt + Levo` / `Escape` | Zatvaranje dijaloga / obaveštenja ili povratak na prethodni izbor |

Sve prečice možete pregledati, prilagoditi (uz proveru duplikata i automatsko čuvanje) i vratiti na fabričke vrednosti u **Podešavanja → Tastaturne prečice** (10. kartica), a detaljno uputstvo uvek je dostupno u **Podešavanja → Pomoć** (9. kartica).

---

## 6. Reprodukcija i rešavanje problema

- Program koristi **LibVLC** motor koji direktno podržava MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS i HLS strimove bez potrebe za instaliranjem VLC plejera.
- Ako dođe do prekida veze, program automatski pokušava ponovno povezivanje. Ako je uključena opcija **Automatski pređi na drugi dostupan strim iste stanice**, program pronalazi rezervni strim iz baze.
- Detaljni tehnički zapisi o greškama upisuju se u fasciklu `Logs` radi lakše dijagnostike, dok korisnički interfejs uvek prikazuje jasne i razumljive poruke.

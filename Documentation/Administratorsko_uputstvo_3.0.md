# Administratorsko uputstvo — Dare World Radio 3.0.0

**Vlasnik i administrator kataloga:** Darko Tadić (`daretadija-code`)  
**Centralni repozitorijum kataloga:** https://github.com/daretadija-code/dare-world-radio

---

## 1. Arhitektura bez servera (GitHub Issues + GitHub Actions)

Dare World Radio 3.0.0 koristi **potpuno besplatnu, bezbednu arhitekturu bez sopstvenog servera**:

- **Nema nikakvih ugrađenih GitHub tokena, SMTP šifara niti administratorskih lozinki** u Windows ili Android aplikaciji.
- Korisnički predlozi stižu kao strukturirani **GitHub Issues** u repozitorijumu `daretadija-code/dare-world-radio` koristeći zvanični šablon `.github/ISSUE_TEMPLATE/station-submission.yml`.
- Automatski workflow `.github/workflows/station-submission-review.yml`:
  1. Pri otvaranju/izmeni predloga validira obavezna polja i URL, proverava duplikate u `Catalog/curated_stations.json`, testira dostupnost strima (`curl`) i ostavlja jasan komentar sa izveštajem. **Nikada ne objavljuje stanicu automatski.**
  2. Tek kada vlasnik repozitorijuma (`daretadija-code`) doda oznaku **`approved`**, workflow proverava da je akciju izvršio **isključivo vlasnik repozitorijuma (`github.actor == github.repository_owner`)**, dodaje ili ažurira stanicu u `Catalog/curated_stations.json`, ažurira `updated_at_utc`, pravi commit na `main` granu i skida `pending`/`reviewing` oznake.

---

## 2. Oznake (Labels) i statusi predloga

| Oznaka na GitHub-u | Prikaz u aplikaciji | Značenje |
|---|---|---|
| `station-submission` | *(svi predlozi)* | Označava da je issue predlog radio-stanice |
| `pending` | **Novi predlozi** | Novi predlog koji čeka pregled administratora |
| `reviewing` | **Na proveri** | Administrator trenutno proverava predlog |
| `approved` | **Odobreni** | Odobreno i automatski dodato u `Catalog/curated_stations.json` |
| `rejected` | **Odbijeni** | Odbijen predlog (neispravan strim, duplikat ili netačni podaci) |

---

## 3. Pregled predloga iz aplikacije (Windows i Android)

- **Windows:** *Podešavanja → Predlozi radio-stanica* (kartica 12).
- **Android:** *Podešavanja → Predlozi radio-stanica* (ili kroz *Slanje radio-stanica*).

U oba interfejsa dostupno je:
- Brojač **„Novi predlozi: N“** i automatsko osvežavanje pri otvaranju (+ ručno dugme **Osveži**).
- Pretraga po nazivu stanice, filtriranje po državi i statusu, sortiranje po datumu.
- Detaljan prikaz predloga sa **proverom strima i duplikata**, dugmetom **„Otvori stream“** (direktna reprodukcija u aplikaciji radi preslušavanja) i **„Otvori zvanični sajt“**.
- Dugmad **„Označi kao na proveri“**, **„Odobri“** i **„Odbij“** bezbedno otvaraju konkretan GitHub Issue u pregledaču gde GitHub autentifikuje vas kao vlasnika repozitorijuma.

---

## 4. Korak-po-korak: Kako odobriti ili odbiti radio-stanicu

### Odobravanje predloga
1. Otvorite predlog u aplikaciji (*Predlozi radio-stanica*) i kliknite **„Proveri stream i duplikate“** i **„Otvori stream“** da biste uživo čuli stanicu.
2. Pročitajte i automatski komentar GitHub Actions bota na samom issue-u.
3. Kliknite **„Odobri“** (otvara se GitHub Issue u vašem pregledaču gde ste ulogovani kao `daretadija-code`).
4. Na GitHub stranici u desnoj koloni **Labels** dodajte oznaku **`approved`**.
5. GitHub Actions će za ~15 sekundi automatski upisati stanicu u `Catalog/curated_stations.json`, ažurirati `updated_at_utc` i ostaviti komentar potvrde na issue-u.
6. Zatvorite issue (opciono, po želji).

### Stavljanje na proveru
- Dodajte oznaku **`reviewing`** na GitHub issue (i po potrebi skinite `pending`).

### Odbijanje predloga
- Dodajte oznaku **`rejected`**, skinite `pending`/`reviewing`, ostavite kratko obrazloženje u komentaru (npr. strim ne radi ili je duplikat) i zatvorite issue.

---

## 5. Kako radi zajednička sinhronizacija (Windows + Android)

- I Windows (`CentralCatalogSyncService.cs`) i Android (`RemoteCatalogUpdater.kt`) čitaju isti zvanični fajl:
  `https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/curated_stations.json`
- Čim se promeni `updated_at_utc` nakon odobravanja nove stanice, obe aplikacije (ako je uključena opcija *Automatsko ažuriranje kataloga*, ili na ručni klik *Sinhronizuj katalog*) preuzimaju delta izmene i odmah ubacuju novu stanicu u lokalnu bazu korisnika.
- Omiljene stanice, sopstvene stanice i podešavanja korisnika ostaju potpuno netaknuti jer se čuvaju odvojeno (`user_data.db` na Androidu / zasebne tabele na Windowsu).
- Kada internet nije dostupan, obe aplikacije normalno rade koristeći poslednji lokalno sačuvani katalog.

---

## 6. Bezbednost i rezervne kopije

- Svaka promena u `Catalog/curated_stations.json` automatski se čuva u Git istoriji repozitorijuma, pa se svaka greška može vratiti jednim `git revert` potezom.
- Pre velikih izmena baze uvek napravite Git commit ili kopiju `Database/dare_world_radio.db`.

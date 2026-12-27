# Zajednički centralni katalog stanica (Windows + Android)

Ovaj folder predstavlja **jedinstveni izvor istine (Single Source of Truth)** za bazu radio-stanica aplikacije **Dare World Radio** na obe platforme (Windows i Android).

## Fajlovi

1. **`stations_catalog.json.gz`** — Jedinstveni centralni katalog svih radio-stanica u JSON formatu (kompresovan GZip-om, sa dvostrukom SHA-256 verifikacijom — i kompresovanog i sirovog JSON-a) koji koriste obe aplikacije (Windows i Android) za preuzimanje i potpunu sinhronizaciju bez korišćenja Radio Browser API-ja.
   - Glavni URL (GitHub Release):
     `https://github.com/daretadija-code/dare-world-radio/releases/latest/download/stations_catalog.json.gz`
   - Rezervni URL (GitHub raw):
     `https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/stations_catalog.json.gz`
2. **`curated_stations.json`** — Centralni JSON fajl za brze inkrementalne dopune, ispravku URL adresa strimova i uklanjanje duplikata/neispravnih UUID-ova između punih izdanja.
   - URL za automatsku proveru obe aplikacije:
     `https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/curated_stations.json`
3. **`catalog-manifest.json`** — Centralni manifest sa verzijom kataloga, brojem stanica, država i gradova i SHA-256 kontrolnim zbirovima za jedinstveni JSON katalog (`stations_catalog.json.gz`) i punu kompresovanu SQLite bazu (`catalog.db.gz`).
   - URL za proveru centralnog kataloga:
     `https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/catalog-manifest.json`
4. **`catalog.db.gz`** — Deterministički generisana kompresovana SQLite baza iz `stations_catalog.json.gz` (identična `app/src/main/assets/catalog/catalog.db.bin` u Android projektu) za trenutno pokretanje bez čekanja.

## Kako dodati, ispraviti ili ukloniti stanicu samo jednom

1. Otvorite **`Catalog/curated_stations.json`**.
2. Ažurirajte polja:
   - **`catalog_version`** (npr. `"2.6.3"`) i **`updated_at_utc`** (trenutni UTC timestamp).
   - Za dodavanje nove stanice ili ispravku URL-a postojeće stanice: dodajte/izmenite objekat u nizu **`upsert_stations`** (za postojeću stanicu koristite njen postojeći `station_uuid` kako bi omiljene stanice korisnika ostale sačuvane).
   - Za uklanjanje duplikata ili trajno ugašene stanice: dodajte njen `station_uuid` u niz **`remove_uuids`**.
3. Otvorite Pull Request ka grani `main` repozitorijuma `daretadija-code/dare-world-radio` (koji odobrava i spaja isključivo vlasnik repozitorijuma **Darko Tadić – Dare** / `@daretadija-code`).
4. **Obe aplikacije (Windows i Android)** prilikom pokretanja ili osvežavanja automatski proveravaju `curated_stations.json`, upoređuju verziju/datum i odmah primenjuju izmene u lokalnoj bazi bez gubitka omiljenih i prilagođenih stanica korisnika.

---

## Autorska prava i licenca zajedničkog kataloga

- **Autor i vlasnik kataloga i skripti:** Darko Tadić – Dare (`Copyright © 2026 Darko Tadić – Dare`).
- **Licenca:** Skripte za održavanje i originalna kuratorska struktura zajedničkog kataloga objavljeni su pod [GNU GPL-3.0-only](../LICENSE) — pogledajte i [COPYRIGHT](../COPYRIGHT) i [NOTICE](../NOTICE).
- **Sadržaj trećih strana:** Nazivi radio-stanica, logotipi, strimovi i emitovani programi pripadaju njihovim emiterima; osnovni javni podaci uključuju CC0 / Public Domain izvore iz Radio Browser zajednice.

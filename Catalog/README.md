# Zajednički centralni katalog stanica (Windows + Android)

Ovaj folder predstavlja **jedinstveni izvor istine (Single Source of Truth)** za bazu radio-stanica aplikacije **Dare World Radio** na obe platforme (Windows i Android).

## Fajlovi

1. **`curated_stations.json`** — Centralni JSON fajl za ručno dodavanje novih stanica, ispravku URL adresa strimova i uklanjanje duplikata/neispravnih UUID-ova.
   - URL za automatsku proveru obe aplikacije:
     `https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/curated_stations.json`
2. **`catalog-manifest.json`** — Centralni manifest sa verzijom kataloga, brojem stanica, država i gradova i SHA-256 kontrolnim zbirovima za punu kompresovanu SQLite bazu (`catalog.db.gz`).
   - URL za proveru punog kataloga:
     `https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/catalog-manifest.json`
3. **`catalog.db.gz`** — Kompresovana centralna SQLite baza (identična `app/src/main/assets/catalog/catalog.db.bin` u Android projektu) spremna za objavu uz GitHub Release.

## Kako dodati, ispraviti ili ukloniti stanicu samo jednom

1. Otvorite **`Catalog/curated_stations.json`**.
2. Ažurirajte polja:
   - **`catalog_version`** (npr. `"2.6.3"`) i **`updated_at_utc`** (trenutni UTC timestamp).
   - Za dodavanje nove stanice ili ispravku URL-a postojeće stanice: dodajte/izmenite objekat u nizu **`upsert_stations`** (za postojeću stanicu koristite njen postojeći `station_uuid` kako bi omiljene stanice korisnika ostale sačuvane).
   - Za uklanjanje duplikata ili trajno ugašene stanice: dodajte njen `station_uuid` u niz **`remove_uuids`**.
3. Objavite izmenu (`git commit` + `git push` na granu `main` repozitorijuma `daretadija-code/dare-world-radio`).
4. **Obe aplikacije (Windows i Android)** prilikom pokretanja ili osvežavanja automatski proveravaju `curated_stations.json`, upoređuju verziju/datum i odmah primenjuju izmene u lokalnoj bazi bez gubitka omiljenih i prilagođenih stanica korisnika.

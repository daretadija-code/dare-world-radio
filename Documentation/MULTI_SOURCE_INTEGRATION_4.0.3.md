# Dare World Radio 4.0.3 — Multi-Source Radio Catalog Integration (9 Sources)

All nine requested sources have been individually researched, implemented as separate C# connectors under `Source/DareWorldRadio/Services/Sources/`, and tracked inside the sidecar database `source_import_tracker.db` (plus the UI dialog **Podešavanja → Baza stanica → Pregled 9 izvora i uvoza...**).

Existing stations in `Database/dare_world_radio.db` are **never deleted or overwritten**. Only verified working new stations are appended, and alternative stream URLs for matching stations are stored in empty `backup_url_1` / `backup_url_2` slots.

| # | Izvor | URL | Konektor | Način pristupa | API ključ / Dozvola | robots.txt / Tehnička napomena |
|---|---|---|---|---|---|---|
| 1 | **Radioko** | `https://radioko.com/` | `RadiokoConnector` | Direktno (javni sitemap + HTML) | Ne | `robots.txt`: `Allow: /`, `Content-Signal: search=yes, ai-input=yes, ai-train=yes`. 58 državnih sitemap fajlova (28.423+ stanica). |
| 2 | **Streamitter** | `https://roulette.streamitter.com/` | `StreamitterConnector` | Direktno (kanonski `https://streamitter.com/`) | Ne | `roulette.streamitter.com` ima TLS grešku (hostname mismatch na sertifikatu). TLS verifikacija NIJE isključena; konektor koristi kanonski `https://streamitter.com/sitemap-stations.xml` (16.777+ stanica) i izbegava zabranjene putanje (`/search?`, `/*?`, `/ajax/`, `/radio/`). |
| 3 | **OpenRadio** | `https://openradio.world/radio/` | `OpenRadioConnector` | Samo metapodaci / potrebna dozvola | Da | `robots.txt` izričito zabranjuje `/listen` i `/api/`. Poštuje se zabrana; direktni strimovi zahtevaju zvanični API/dozvolu. |
| 4 | **Online Radio Box** | `https://onlineradiobox.com/` | `OnlineRadioBoxConnector` | Direktno (javne stranice država) | Ne | Poštuje se `robots.txt` (ne koriste se `/ping*`, `/*/*/player/*`, `/json/*`, `/search*`, `/*?*ajax=1*`). Pokriva 231 državu na svim kontinentima. |
| 5 | **myTuner Radio** | `https://mytuner-radio.com/` | `MyTunerRadioConnector` | Potreban partnerski API ključ | Da | Strim adrese su šifrovane (`formatPlaylist` cipher) i koriste zatvoreni `metadata-api.mytuner.mobi`. **Nije rađeno nikakvo dekriptovanje niti zaobilaženje zaštite.** Konektor je spreman za zvanični partnerski API ključ (`https://mytuner-radio.com/partners/`). |
| 6 | **WebRadioGuide** | `https://www.webradioguide.com/en` | `WebRadioGuideConnector` | Samo metapodaci / potrebna dozvola | Da | `robots.txt` izričito zabranjuje `/stream/` i `/api/`. Poštuje se zabrana; sitemap sadrži 197 država i 26 fajlova stanica (~65.000 stranica). Direktni strimovi zahtevaju dozvolu/API. |
| 7 | **RadaRadio** | `https://radaradio.com/` | `RadaRadioConnector` | Samo metapodaci / potrebna dozvola | Da | `robots.txt` izričito zabranjuje `/api/` i `/go/`. Sadrži 30 sitemap delova (50.000+ stanica) sa JSON-LD metapodacima i zvaničnim sajtovima (`sameAs`). Za direktne strimove kontaktirati `info@radaradio.com`. |
| 8 | **Balkan Radio 24** | `https://balkanradio24.com/` | `BalkanRadio24Connector` | Direktno (javni katalog) | Ne | Javni read-only katalog sa aktivnim balkanskim stanicama (496 stanica: Srbija, Hrvatska, BiH, Slovenija, Crna Gora, Severna Makedonija, Albanija, Kosovo, Bugarska, Rumunija). |
| 9 | **Radio Balkan Uživo** | `https://www.radiobalkanuzivo.com/` | `RadioBalkanUzivoConnector` | Samo metapodaci / potrebna dozvola | Da | `robots.txt` zabranjuje `/*.php*$` i `/pretrazi-radio?q=*$`, što pokriva i `/api/stanica.php?id=...`. Zabrana se strogo poštuje; sitemap sadrži 424 regionalne/gradske stranice. |

## Bezbednost baze i verifikacija strimova

- **Rezervna kopija:** Pre svake migracije pravi se kompletna kopija `dare_world_radio.db`, `Catalog/catalog.db.gz` i `Catalog/catalog-manifest.json`.
- **Odvojena privremena baza:** Svi novi kandidati se prikupljaju i proveravaju u posebnoj SQLite bazi pre spajanja.
- **Tehnička provera zvuka:** Svaki novi strim prolazi proveru stvarnih binarnih audio frejmova (MP3, ADTS AAC, OGG/Opus, FLAC, WAV/RIFF, HLS `#EXTM3U`), sa evidentiranjem kodeka, bitrate-a, sample rate-a, kanala, ICY metapodataka i latencije.
- **Deduplikacija:** Proveravaju se normalizovani URL strima, naziv, država i grad. Ako postojeća stanica ima drugi kvalitet/URL strima, alternativna adresa se čuva u `backup_url_1` ili `backup_url_2`.
- **Privremeno nedostupni strimovi:** Ne brišu se automatski — ostaju evidentirani za ponovnu proveru.

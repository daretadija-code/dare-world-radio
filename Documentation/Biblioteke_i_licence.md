# Korišćene biblioteke i licence — Dare World Radio

**Originalni autor programa:** Darko Tadić – Dare (dare.tadija@gmail.com | https://t.me/Dare988)  
**Autorska prava:** Copyright © 2026 Darko Tadić – Dare  
**Licenca projekta:** GNU General Public License v3.0 only (`GPL-3.0-only`) — pogledajte [LICENSE](../LICENSE), [COPYRIGHT](../COPYRIGHT) i [NOTICE](../NOTICE)

Dare World Radio koristi isključivo otvorene, javno distribuirane biblioteke i servise kompatibilne sa GNU GPL-3.0 licencom:

| Biblioteka / Servis | Verzija | Autor / Organizacija | Licenca | Namena u programu |
|---|---|---|---|---|
| **.NET 8 LTS & WPF** | 8.0 | Microsoft | MIT License | Izvršno okruženje i grafički interfejs za Windows 10/11 (64-bit) |
| **CommunityToolkit.Mvvm** | 8.4.0 | Microsoft / .NET Foundation | MIT License | MVVM arhitektura (`ObservableObject`, `RelayCommand`, generatori) |
| **LibVLCSharp** | 3.9.1 | VideoLAN | GNU LGPL v2.1 | .NET omotač za LibVLC reprodukciju audio strimova |
| **VideoLAN.LibVLC.Windows** | 3.0.21 | VideoLAN | GNU LGPL v2.1 | Ugrađeni nativni LibVLC motor (MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS, HLS) |
| **Microsoft.Data.Sqlite** | 8.0.11 | Microsoft | MIT License | ADO.NET drajver za lokalnu SQLite bazu |
| **SQLite (`SQLitePCLRaw`)** | 3.x | D. Richard Hipp / SQLite Consortium | Public Domain / Apache 2.0 | Lokalna relacijska baza podataka (`dare_world_radio.db`) |
| **NAudio** | 2.2.1 | Mark Heath | MIT License | Zvučni ulaz sa mikrofona za opcioni sistem glasovnih komandi |
| **Whisper.net / whisper.cpp** | 1.9.1 | Sandro Maglione / Georgi Gerganov | MIT License | Lokalno offline prepoznavanje govora (srpski i engleski jezik) |
| **Radio Browser API** | v1 | Radio Browser Community (`https://www.radio-browser.info/`) | Public Domain / CC0 | Otvoreni globalni katalog internet radio-stanica |
| **xUnit** | 2.9.2 | .NET Foundation | Apache 2.0 | Automatizovano testiranje (koristi se samo u razvojnom i test projektu) |
| **Inno Setup** | 6.x | Jordan Russell | Inno Setup License | Kreiranje Windows instalacionog paketa (`Dare World Radio 2.2.0 Setup.exe`) |

---

## Napomena o Radio Browser API servisu

Dare World Radio poštuje pravila korišćenja servisa **Radio Browser** (`https://www.radio-browser.info/`):
- Šalje prepoznatljiv `User-Agent: DareWorldRadio/2.2.0`.
- Koristi dinamičko otkrivanje API servera i paginirano preuzimanje bez preopterećivanja servera.
- Kešira bazu lokalno u SQLite kako bi izbegao suvišne mrežne zahteve.
- Registruje pokretanje stanica putem `/json/url/{uuid}` i omogućava glasanje i prijavljivanje neispravnih stanica.
- Ne garantuje stalnu dostupnost pojedinačnih strimova jer emitovanje zavisi isključivo od samih radio-stanica i internet veze korisnika.

## Napomena o GNU LGPL v2.1 (LibVLC / LibVLCSharp)

LibVLC i LibVLCSharp su dinamički povezani u skladu sa uslovima licence GNU Lesser General Public License v2.1 (LGPL-2.1). Korisnici mogu slobodno zameniti nativne `libvlc` biblioteke kompatibilnim verzijama.

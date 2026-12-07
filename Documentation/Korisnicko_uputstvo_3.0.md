# Korisničko uputstvo — Dare World Radio 3.0.0 (Windows i Android)

**Autor:** Darko Tadić  
**Kontakt:** https://t.me/Dare988  
**Windows repozitorijum:** https://github.com/daretadija-code/dare-world-radio  
**Android repozitorijum:** https://github.com/daretadija-code/dare-world-radio-android

---

## 1. Osnovni principi verzije 3.0.0

Dare World Radio 3.0.0 je ujedinjeno izdanje za **Windows** i **Android** koje koristi **jedan zajednički centralni katalog radio-stanica** (63.244 stanice, 232 države, 3.875 gradova, bez duplikata). Aplikacija je dizajnirana da ostane jednostavna, brza, stabilna i potpuno pristupačna slepim i slabovidim korisnicima (NVDA, JAWS, Windows Narator i Android TalkBack).

---

## 2. Predlaganje nove radio-stanice („Dodaj radio-stanicu“)

Svaki korisnik Windows ili Android verzije može predložiti novu radio-stanicu za zajednički centralni katalog:

1. Na početnom ekranu izaberite dugme **„Dodaj radio-stanicu“** (ili otvorite *Podešavanja → Slanje radio-stanica → Predloži novu radio-stanicu*).
2. Popunite polja:
   - **Naziv stanice** *(obavezno)*
   - **Država** *(obavezno)*
   - **Grad** *(opciono)*
   - **URL strima** *(obavezno — mora počinjati sa `http://` ili `https://`)*
   - **Žanr / kategorija** *(opciono)*
   - **Zvanični sajt** *(opciono)*
   - **Napomena / opis** *(opciono)*
3. Izaberite **„Pregledaj“** da biste proverili unete podatke.
4. Potvrdite dugmetom **„Pošalji predlog“**.
5. Aplikacija otvara unapred popunjenu zvaničnu GitHub formu u vašem pregledaču (potvrdite *Submit new issue* na GitHub stranici) i prikazuje obaveštenje:
   > *„Vaš predlog radio-stanice je uspešno poslat. Stanica će biti proverena od strane administratora pre nego što bude dostupna svim korisnicima.“*
6. Kada administrator proveri i odobri predlog, stanica automatski postaje dostupna svim korisnicima i Windows i Android aplikacije pri sledećoj sinhronizaciji kataloga.

---

## 3. Omiljene stanice i Istorija obrisanih (30 dana)

- **Nove omiljene odmah na vrhu:** svaka novo-dodata omiljena stanica automatski se prikazuje na samom vrhu liste omiljenih.
- **Potvrda brisanja:** pre uklanjanja stanice iz omiljenih aplikacija uvek traži potvrdu.
- **Istorija obrisanih omiljenih stanica:** svaka uklonjena omiljena stanica automatski se čuva u sekciji **„Istorija obrisanih“** punih **30 dana**, nakon čega se automatski briše.
  - Iz istorije obrisanih možete jednim klikom **vratiti stanicu u omiljene** (vraća se na vrh liste) ili je **trajno obrisati**.
- **Bezbednost korisničkih podataka:** ažuriranje centralnog kataloga ili nove verzije aplikacije nikada ne briše niti menja vaše omiljene stanice, kategorije, sopstvene stanice ili istoriju slušanja.

---

## 4. Uvoz lokalnih stanica (M3U, M3U8, JSON, CSV)

- **Windows:** u kartici **Moje stanice** izaberite **„Uvezi stanice (M3U/JSON/CSV)“**.
- **Android:** u kartici **Omiljene** (ili *Podešavanja → Katalog i sinhronizacija*) izaberite **„Uvezi stanice iz fajla“**, ili direktno podelite (Share / Open With) `.m3u`, `.m3u8`, `.json`, `.csv`, `.pls` ili `.txt` fajl iz druge aplikacije u Dare World Radio.
- Uvezene stanice se dodaju isključivo kao **vaše lokalne korisničke stanice** (nikada se ne objavljuju automatski u javni katalog), uz automatsku proveru duplikata.

---

## 5. Katalog, EX-YU organizacija i sortiranje

- EX-YU grupa sadrži: **Srbija**, **Crna Gora** *(ispravljen naziv umesto „Montenegro“)*, **Bosna i Hercegovina**, **Slovenija**, **Severna Makedonija** i **Hrvatska** — bez ponavljanja u svetskoj listi.
- Dodate su i uživo proverene slovenačke stanice (**Radio Kranj**, **Radio 1 Slovenija**, **Val 202**, **Radio Prvi**, **Radio Ars**, **Radio Aktual**, **Radio Veseljak**, **Radio Celje**, **Radio Ptuj**, **Radio Triglav**) i **Sportsko Radio 90.3 FM (Skopsko Radio)**.
- U Android verziji možete jednim dodirom prebacivati sortiranje stanica između **Popularno** i **A–Ž**, kao i prebacivati pregled **Stanice / Gradovi** unutar izabrane države.

---

## 6. Snimanje, metapodaci pesme (ICY) i ažuriranja

- **Windows snimanje:** dugme **Snimanje** je dostupno direktno u gornjem meniju glavnog prozora. Podržano je snimanje u jedan fajl ili automatsko razdvajanje po pesmama (ICY metapodaci), sa jasnim UIA oznakama statusa, trajanja i veličine fajla za NVDA/JAWS.
- **Metapodaci pesme (ICY):** u podešavanjima reprodukcije (Windows i Android) možete uključiti ili isključiti prikaz izvođača i naziva pesme. Ako je opcija isključena ili stanica ne šalje metapodatke, prikazuje se samo naziv stanice.
- **Odvojena automatska ažuriranja:** u podešavanjima su sada odvojene dve nezavisne opcije:
  1. **Automatsko ažuriranje aplikacije**
  2. **Automatsko ažuriranje kataloga** (uz prikaz vremena poslednje sinhronizacije i ručno osvežavanje)

---

## 7. Reorganizovana podešavanja (Android 3.0.0)

Android verzija ima čist pregled podešavanja podeljen u **11 kategorija**, a svaki pod-ekran ima jasno dugme **„Nazad“** u gornjem levom uglu kao i podršku za sistemski gest Nazad:
1. Opšta podešavanja
2. Jezik
3. Reprodukcija
4. Alarm
5. Tajmer
6. Obaveštenja
7. Pristupačnost
8. Katalog i sinhronizacija
9. Slanje radio-stanica *(+ Predlozi radio-stanica)*
10. O aplikaciji
11. O autoru

// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Text;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class HelpTopicItem
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;

    public override string ToString() => Title;
}

/// <summary>
/// Provides a structured, screen-reader-friendly user guide covering all real, implemented features
/// of Dare World Radio across all 17 supported UI languages (18 locale variants).
/// </summary>
public static partial class HelpContentProvider
{
    public static List<HelpTopicItem> GetTopics(
        LocalizationService loc,
        IReadOnlyDictionary<string, string>? activeShortcuts = null)
    {
        var shortcuts = activeShortcuts ?? AppSettings.CreateDefaultShortcuts();
        var lang = LocalizationService.NormalizeLanguageCode(loc.CurrentLanguageCode).ToLowerInvariant();
        var shortcutBlock = BuildActiveShortcutsSummary(loc, shortcuts);

        var sections = lang switch
        {
            "sr-latn" => BuildSerbianLatinSections(shortcutBlock),
            "sr-cyrl" => BuildSerbianCyrillicSections(shortcutBlock),
            "hr" => BuildCroatianSections(shortcutBlock),
            "bs" => BuildBosnianSections(shortcutBlock),
            "en" => BuildEnglishSections(shortcutBlock),
            "de" => BuildGermanSections(shortcutBlock),
            "fr" => BuildFrenchSections(shortcutBlock),
            "ru" => BuildRussianSections(shortcutBlock),
            "es" => BuildSpanishSections(shortcutBlock),
            "it" => BuildItalianSections(shortcutBlock),
            "pt" => BuildPortugueseSections(shortcutBlock),
            "sl" => BuildSlovenianSections(shortcutBlock),
            "mk" => BuildMacedonianSections(shortcutBlock),
            "pl" => BuildPolishSections(shortcutBlock),
            "tr" => BuildTurkishSections(shortcutBlock),
            "zh-cn" => BuildChineseSimplifiedSections(shortcutBlock),
            "ar" => BuildArabicSections(shortcutBlock),
            "ja" => BuildJapaneseSections(shortcutBlock),
            _ => BuildEnglishSections(shortcutBlock)
        };

        var completeBuilder = new StringBuilder();
        var completeTitle = loc["Help_Topic_Complete"];
        completeBuilder.AppendLine(completeTitle.ToUpperInvariant());
        completeBuilder.AppendLine(new string('=', Math.Min(60, completeTitle.Length + 4)));
        completeBuilder.AppendLine();

        foreach (var sec in sections)
        {
            completeBuilder.AppendLine(sec.Title);
            completeBuilder.AppendLine(new string('-', Math.Min(50, sec.Title.Length)));
            completeBuilder.AppendLine(sec.Content.Trim());
            completeBuilder.AppendLine();
            completeBuilder.AppendLine();
        }

        var result = new List<HelpTopicItem>(sections.Count + 1)
        {
            new()
            {
                Id = "complete",
                Title = completeTitle,
                Content = completeBuilder.ToString().TrimEnd()
            }
        };
        result.AddRange(sections);
        return result;
    }

    private static string BuildActiveShortcutsSummary(LocalizationService loc, IReadOnlyDictionary<string, string> shortcuts)
    {
        var defaults = AppSettings.CreateDefaultShortcuts();
        (string Key, string LabelKey)[] actions =
        [
            (ShortcutActionNames.FocusSearch, "Shortcut_FocusSearch"),
            (ShortcutActionNames.PlayPause, "Shortcut_PlayPause"),
            (ShortcutActionNames.Stop, "Shortcut_Stop"),
            (ShortcutActionNames.VolumeUp, "Shortcut_VolumeUp"),
            (ShortcutActionNames.VolumeDown, "Shortcut_VolumeDown"),
            (ShortcutActionNames.ToggleMute, "Shortcut_ToggleMute"),
            (ShortcutActionNames.NextStation, "Shortcut_NextStation"),
            (ShortcutActionNames.PreviousStation, "Shortcut_PreviousStation"),
            (ShortcutActionNames.ToggleFavorite, "Shortcut_ToggleFavorite"),
            (ShortcutActionNames.RefreshDatabase, "Shortcut_RefreshDatabase"),
            (ShortcutActionNames.OpenHistory, "Shortcut_OpenHistory"),
            (ShortcutActionNames.OpenFavorites, "Shortcut_OpenFavorites"),
            (ShortcutActionNames.ToggleRecording, "Shortcut_ToggleRecording"),
            (ShortcutActionNames.OpenRecordings, "Shortcut_OpenRecordings"),
            (ShortcutActionNames.CopyStreamUrl, "Shortcut_CopyStreamUrl"),
            (ShortcutActionNames.PlayRandomStation, "Shortcut_PlayRandomStation"),
            (ShortcutActionNames.ToggleVoiceCommands, "Shortcut_ToggleVoiceCommands"),
            (ShortcutActionNames.CheckUpdates, "Shortcut_CheckUpdates"),
            (ShortcutActionNames.QuickPlayStop, "Shortcut_QuickPlayStop"),
            (ShortcutActionNames.QuickRecord, "Shortcut_QuickRecord"),
            (ShortcutActionNames.RecordSingleSong, "Shortcut_RecordSingleSong"),
            (ShortcutActionNames.QuickAddFavorite, "Shortcut_QuickAddFavorite"),
            (ShortcutActionNames.ToggleAutoVolume, "Shortcut_ToggleAutoVolume"),
            (ShortcutActionNames.AnnounceNowPlaying, "Shortcut_AnnounceNowPlaying"),
            (ShortcutActionNames.AnnounceStreamInfo, "Shortcut_AnnounceStreamInfo"),
            (ShortcutActionNames.ToggleCompactWindow, "Shortcut_ToggleCompactWindow"),
            (ShortcutActionNames.OpenPreferences, "Shortcut_OpenPreferences"),
            (ShortcutActionNames.OpenScheduledRecordings, "Shortcut_OpenScheduledRecordings"),
            (ShortcutActionNames.MinimizeToTray, "Shortcut_MinimizeToTray"),
            (ShortcutActionNames.PasteAndPlayUrl, "Shortcut_PasteAndPlayUrl"),
            (ShortcutActionNames.OpenLocalFiles, "Shortcut_OpenLocalFiles"),
            (ShortcutActionNames.ToggleMonoOutput, "Shortcut_ToggleMonoOutput"),
            (ShortcutActionNames.CycleVolumeBoost, "Shortcut_CycleVolumeBoost")
        ];

        var sb = new StringBuilder();
        foreach (var (key, labelKey) in actions)
        {
            var gesture = shortcuts.TryGetValue(key, out var g) && !string.IsNullOrWhiteSpace(g)
                ? g
                : defaults[key];
            sb.AppendLine($"• {gesture} — {loc[labelKey]}");
        }
        return sb.ToString().TrimEnd();
    }

    private static List<HelpTopicItem> BuildSerbianLatinSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Osnovno upoznavanje sa programom",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} je besplatan Windows program autora Darka Tadića namenjen slušanju internet radio stanica iz Srbije, bivše Jugoslavije i celog sveta.

Program je u potpunosti prilagođen radu bez miša i korisnicima čitača ekrana NVDA, JAWS i Windows Narrator.

Glavni delovi prozora:
• Leva navigaciona traka: sadrži 18 sekcija (Početna, Sve radio-stanice, Države, Kontinenti, Gradovi, Muzički žanrovi, Jezici, Kategorije stanica, Popularne stanice, Omiljene stanice, Nedavno slušane, Moje radio-stanice, Snimci, Istorija slušanja, Podešavanja, Podrži razvoj, O programu i Licenca).
• Gornja traka: dugme Nazad (kada ste prešli iz druge sekcije), dugme Glasovne komande, dugme Slušaj nasumičnu stanicu, dugme Osveži bazu radio-stanica i uvek dostupno polje za pretragu.
• Središnji deo: prikazuje liste kontinenata, država, gradova, žanrova, kategorija, radio stanica, snimaka ili istorije slušanja.
• Donja traka plejera: prikazuje naziv aktivne stanice, lokaciju, pesmu i izvođača (kada emiter šalje podatke), status povezivanja, vreme reprodukcije, kontrole reprodukcije, snimanja, omiljenih i jačine zvuka.

Za brzo prebacivanje fokusa između glavnih celina prozora (Navigacija → Pretraga → Liste → Plejer) pritisnite taster F6.
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Pokretanje i zaustavljanje reprodukcije",
            Content = """
Reprodukcija radio stanica radi pomoću ugrađenog LibVLC audio motora i podržava MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS i HLS strimove bez potrebe za instaliranjem dodatnih programa.

Kako da pokrenete stanicu:
1. Izaberite željenu stanicu strelicama Gore i Dole na Početnoj strani (u brzim listama Popularne, Nedavno slušane ili Omiljene) ili u bilo kojoj listi stanica.
2. Pritisnite Enter, kliknite dva puta na stanicu ili aktivirajte dugme Reprodukuj u donjoj traci plejera.

Kontrole tokom slušanja:
• Reprodukuj / Pauziraj / Nastavi: dugmad u donjoj traci ili tastaturna prečica za reprodukciju/pauzu (podrazumevano Ctrl+P).
• Zaustavi: dugme Zaustavi ili prečica za zaustavljanje (podrazumevano Ctrl+S).
• Sledeća / Prethodna radio stanica: dugmad u donjoj traci ili prečice (podrazumevano Ctrl+Desno i Ctrl+Levo).
• Nasumična stanica: dugme Slušaj nasumičnu stanicu na vrhu prozora ili prečica Ctrl+L.
• Kopiraj URL adresu strima: dugme u traci sa alatkama, kontekstni meni stanice (Shift+F10 ili taster Menu) ili prečica Ctrl+Shift+C.
• Proveri dostupnost strima: dugme u traci sa alatkama koje proverava da li je izabrani strim trenutno aktivan.

Ako dođe do prekida veze, program automatski pokušava ponovno povezivanje i po potrebi prelazi na alternativni strim iste stanice (ukoliko je uključeno u podešavanjima Reprodukcije).
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Pretraživanje i filtriranje radio stanica",
            Content = """
Polje za pretragu nalazi se na vrhu prozora i dostupno je iz svake sekcije programa.

Kako da pretražujete:
1. Pritisnite prečicu za fokus na pretragu (podrazumevano Ctrl+F) ili tasterom Tab dođite do polja za pretragu.
2. Po želji izaberite opseg pretrage u padajućoj listi levo od polja za unos: Sve (naziv, država, žanr), Naziv stanice, Država, Grad ili Žanr.
3. Upišite pojam (npr. „Beograd“, „Jazz“, „Srbija“, „Banjaluka“) — pretraga podržava latinicu, ćirilicu i unos bez dijakritičkih znakova (npr. „Cacak“ pronalazi „Čačak“).
4. Pritisnite Enter ili aktivirajte dugme Pretraži. Fokus se automatski prebacuje na listu rezultata, a čitač ekrana najavljuje broj pronađenih stanica.

Dodatni filteri (u sekcijama Sve radio-stanice i Popularne stanice):
• Kontinent, Država, Grad, Žanr, Jezik i Kategorija stanica.
• Polje za potvrdu „Samo aktivne stanice“ prikazuje samo ispravne strimove.
• Sortiranje po popularnosti, nazivu (A-Ž), broju slušalaca ili nedavno dodatim stanicama.
• Izbor broja stanica po strani (100, 250, 500 ili 1000) i dugmad Prethodna / Sledeća strana.
• Dugme Očisti filtere poništava sve aktivne filtere i tekst pretrage.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Izbor radio stanica po sekcijama",
            Content = """
Radio stanice se preuzimaju iz otvorene baze Radio Browser API i čuvaju u lokalnoj SQLite bazi kako bi rad bio brz i dostupan i bez interneta (pregled sačuvanih stanica).

Dostupne sekcije u levoj navigaciji:
• Početna: prikazuje statistiku baze i tri brze liste (Popularne stanice, Nedavno slušane i Omiljene stanice).
• Sve radio-stanice: kompletna lista sa filterima i paginacijom.
• Države: lista država sa brojem stanica — izaberite državu i pritisnite Enter ili Strelicu desno za prelazak na listu stanica.
• Kontinenti: najpre birate kontinent (Evropa, Azija, Afrika, Severna Amerika, Južna Amerika, Australija i Okeanija), zatim državu na tom kontinentu, a potom stanice. Koristite Enter/Strelicu desno za napred i Backspace/Strelicu levo za povratak.
• Gradovi, Muzički žanrovi i Jezici: brzo filtriranje prema gradu, žanru ili jeziku emitovanja.
• Kategorije stanica: Nacionalne, Lokalne, Informativne, Muzičke, Sportske i Zabavne radio stanice.
• Popularne stanice: izbor između Najpopularnijih, Najčešće slušanih i Nedavno dodatih stanica.
• Nedavno slušane i Istorija slušanja: pregled stanica koje ste ranije slušali, sa mogućnošću ponovnog pokretanja ili brisanja zapisa.

Održavanje baze: dugmad Osveži bazu radio-stanica (Ctrl+R), Učitaj nove stanice i Ukloni duplikate i neispravne omogućavaju redovno ažuriranje kataloga bez čekanja nove verzije programa.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Omiljene stanice i Moje radio-stanice",
            Content = """
Omiljene stanice:
• Dodavanje ili uklanjanje stanice: izaberite stanicu (ili dok je slušate) i pritisnite prečicu Ctrl+D, dugme Dodaj u omiljene ili opciju iz kontekstnog menija (Shift+F10).
• Kategorije omiljenih: u sekciji Omiljene stanice možete praviti sopstvene kategorije (Nova kategorija), preimenovati ih (Preimenuj kategoriju), brisati (Obriši kategoriju) i premeštati stanice u izabranu kategoriju (Premesti u kategoriju).
• Redosled omiljenih: pomoću dugmadi Pomeri gore i Pomeri dole možete prilagoditi raspored omiljenih stanica po želji.

Moje radio-stanice:
• Omogućava ručno dodavanje sopstvenih internet radio stanica nezavisno od Radio Browser baze.
• Unesite naziv stanice, URL adresu strima i opcionalno državu, grad, žanr i jezik.
• Pre čuvanja možete proveriti ispravnost dugmetom Testiraj strim.
• Stanice iz ove sekcije možete naknadno menjati ili brisati i one se nikada ne brišu tokom osvežavanja baze niti tokom ažuriranja programa.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Podešavanje zvuka",
            Content = """
Jačinu zvuka možete menjati na više načina:
• Tastaturnim prečicama iz bilo kog dela programa: podrazumevano Ctrl+Gore pojačava zvuk za 5%, Ctrl+Dole smanjuje zvuk za 5%, a Ctrl+M isključuje ili uključuje zvuk (Mute).
• Klizačem za jačinu zvuka u donjoj traci plejera: kada je fokus na klizaču, koristite strelice Levo/Dole za smanjivanje i Desno/Gore za pojačavanje.
• Dugmetom Isključi zvuk / Uključi zvuk u donjoj traci plejera.
• Glasovnim komandama: „Pojačaj zvuk“, „Smanji zvuk“, „Isključi zvuk“, „Uključi zvuk“.

Podrazumevanu jačinu zvuka možete podesiti u Podešavanja → Reprodukcija. Program takođe automatski pamti poslednju podešenu jačinu zvuka prilikom zatvaranja.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Snimanje radio programa (Snimci)",
            Content = """
Dare World Radio omogućava snimanje internet radio stanica nezavisno od reprodukcije, bez dupliranja zvuka.

• Pokretanje i zaustavljanje snimanja: dugme Započni snimanje / Zaustavi snimanje u donjoj traci plejera, u sekciji Snimci ili prečica Ctrl+Shift+R.
• Otvaranje sekcije Snimci: u levoj navigaciji ili prečicom Ctrl+E.
• Formati i kvalitet: MP3 (128, 192 ili 320 kbps) i AVI (isključivo kada izvorni strim zaista sadrži video zapis).
• Imenovanje: fajlovi se automatski imenuju prema nazivu stanice i datumu, a po želji možete uneti i sopstveni naziv snimka pre početka snimanja.
• Upravljanje snimcima: u sekciji Snimci možete izabrati folder za čuvanje, reprodukovati sačuvane snimke u ugrađenom plejeru, preimenovati ih, obrisati ili otvoriti folder sa snimcima.
• Zaštita: nije moguće pokrenuti dva istovremena snimanja iste stanice, a u slučaju prekida strima ili zatvaranja programa dosadašnji snimak se bezbedno čuva.
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Glasovne komande",
            Content = """
Program sadrži ugrađeno lokalno prepoznavanje govora za srpski (prioritetno) i engleski jezik.

• Otvaranje panela: dugme Glasovne komande na vrhu glavnog prozora ili prečica Ctrl+Shift+V.
• Privatnost: mikrofon je podrazumevano isključen i nikada ne sluša dok izričito ne aktivirate dugme Pokreni prepoznavanje govora. Program u potpunosti radi i bez mikrofona.
• Jezik govora možete izabrati u samom panelu ili u Podešavanja → Pristupačnost.
• Tekstualni unos: u panelu možete i otkucati komandu i izvršiti je dugmetom Izvrši komandu.

Podržane komande (srpski i engleski):
• Pokreni radio / Play radio
• Zaustavi radio / Stop radio
• Pauziraj reprodukciju / Pause playback
• Pojačaj zvuk / Smanji zvuk / Isključi zvuk / Uključi zvuk
• Sledeća radio stanica / Prethodna radio stanica
• Pusti Radio Beograd / Pusti [naziv stanice]
• Otvori omiljene stanice / Otvori podešavanja / Zatvori program
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Korišćenje podešavanja",
            Content = """
Prozor Podešavanja otvarate iz leve navigacije (stavka Podešavanja + Enter). Sadrži 10 jasno organizovanih kartica kroz koje se krećete strelicama Levo i Desno bez preskakanja:

1. Opšta podešavanja: pokretanje sa Windowsom, pokretanje u minimizovanom stanju, pamćenje veličine i položaja prozora, pamćenje poslednje pozicije u navigaciji (kartica, kontinent, država, grad i kursor u listi stanica — sačuvano lokalno na računaru, bez OneDrive-a) i izbor jednog od 17 jezika programa (Srpski latinica/ćirilica, Engleski, Nemački, Francuski, Španski, Italijanski, Ruski, Hrvatski, Bosanski, Slovenački, Makedonski, Kineski, Arapski RTL, Japanski, Portugalski, Poljski i Turski). Promena jezika primenjuje se odmah, bez ponovne instalacije.
2. Reprodukcija: podrazumevana jačina zvuka, automatsko povezivanje poslednje stanice, automatsko ponovno povezivanje, prelazak na alternativni strim, prikaz informacija o pesmi i ponašanje pri zatvaranju (izlaz ili minimizovanje u sistemsku traku).
3. Baza radio-stanica: automatsko osvežavanje i interval, filter samo aktivnih stanica, ručno osvežavanje, učitavanje novih stanica, uklanjanje duplikata i brisanje keširane baze.
4. Izgled: izbor teme (Svetla, Tamna, Plava, Zelena, Visok kontrast), veličina fonta (11–22 pt) i režim visokog kontrasta.
5. Pristupačnost: najave promena reprodukcije, pesama i pristupačna obaveštenja za NVDA i JAWS, kao i podešavanje jezika glasovnih komandi.
6. Privatnost: uključivanje/isključivanje čuvanja istorije slušanja, brisanje istorije i brisanje lokalnih podataka.
7. Snimanje: folder za snimke, format (MP3/AVI) i MP3 bitrate (128/192/320 kbps).
8. Ažuriranja: automatska provera pri pokretanju, pregled trenutne verzije i režima instalacije, provera i automatska instalacija ažuriranja i ručno preuzimanje.
9. Pomoć: ovo uputstvo podeljeno po temama, sa dugmetom „Preuzmi kompletno uputstvo“ za čuvanje kompletnog uputstva u pristupačnom PDF i TXT formatu.
10. Tastaturne prečice: pregled, promena, provera duplikata i vraćanje prečica na podrazumevane vrednosti uz automatsko čuvanje.

Korišćenje programa pomoću miša:
• Kliknite levim tasterom miša na bilo koju navigacionu karticu sa leve strane (Početna, Države, Kontinenti, Gradovi, Omiljene, Podešavanja itd.).
• Jednim klikom birate kontinent, državu, grad ili radio stanicu, a dvoklikom ili dugmetom Reprodukuj pokrećete reprodukciju.
• Desnim klikom na stanicu ili snimak otvarate kontekstni meni (Reprodukuj, Kopiraj URL, Omiljene, Glasaj, Proveri dostupnost).
• Sva dugmad, padajuće liste, klizači i kartice podešavanja imaju jasnu vizuelnu reakciju na prelazak mišem i pokazivač fokusa.

Automatski fokus pri pokretanju:
• Čim se Dare World Radio pokrene, fokus se automatski postavlja na prvu karticu (Početna), tako da odmah možete koristiti strelice Gore/Dole bez dodatnog pritiskanja tastera Tab.

Klikom na Sačuvaj promene sva izmenjena podešavanja se bezbedno upisuju na disk i prozor se automatski zatvara. Dugme Vrati podrazumevana podešavanja vraća fabričke vrednosti.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Korišćenje tastaturnih prečica",
            Content = $"""
Trenutno aktivne tastaturne prečice u vašem programu:

{shortcutBlock}

Dodatne sistemske prečice za navigaciju:
• F6 — brzo prebacivanje fokusa između glavnih celina (Navigacija → Pretraga → Liste → Plejer)
• Enter — pokretanje izabrane stanice ili prelazak na sledeću listu
• Backspace / Alt+Levo — povratak na prethodnu listu ili sekciju
• Escape — zatvaranje obaveštenja, dijaloga ili povratak nazad
• Shift+F10 ili taster Menu — otvaranje kontekstnog menija izabrane stanice
• Strelica Levo / Desno (na karticama u Podešavanjima) — prelazak na prethodnu ili sledeću karticu redosledom 1–10

Prilagođavanje prečica:
Otvorite desetu karticu „Tastaturne prečice“ u Podešavanjima. Izaberite funkciju, pritisnite novu kombinaciju tastera (npr. Ctrl+Shift+M ili F8) — program proverava da li je kombinacija zauzeta, upozorava u slučaju dupliranja i automatski čuva svaku ispravnu promenu.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Provera i automatsko ažuriranje programa",
            Content = """
Ažuriranja programa dostupna su iz sekcije Podešavanja → kartica Ažuriranja (kao i prečicom Ctrl+U ili iz prozora O programu).

Kako funkcioniše automatsko ažuriranje (i za mala i za velika ažuriranja):
1. Aktivirajte dugme „Proveri i instaliraj ažuriranje“.
2. Program proverava zvanični GitHub repozitorijum i obaveštava vas ako postoji novo malo ili veliko ažuriranje, uz pregled verzije i spiska novina.
3. Potvrdite instalaciju dugmetom „Ažuriraj sada“.
4. Program automatski preuzima paket sa prikazom napretka od 0 do 100%, proverava SHA-256 kontrolni zbir i integritet datoteka i pravi bezbednosnu kopiju vaših podataka.
5. Instalacija se izvršava potpuno automatski bez otvaranja instalacionog čarobnjaka (bez ponovnog izbora jezika, licence i instalacione putanje).
6. Trenutna instanca programa se automatski zatvara, instalacija završava zamenu datoteka i ažurirana verzija Dare World Radio se automatski pokreće.

Bezbednost i očuvanje podataka:
• Vaše omiljene stanice, ručno dodate stanice, jezik, tema, jačina zvuka, prilagođene tastaturne prečice, istorija i snimci ostaju u potpunosti sačuvani.
• Ako preuzimanje bude prekinuto, možete ga odmah ponovo pokrenuti.
• Ako instalacija ne uspe, sistem automatski vraća prethodnu ispravnu verziju programa i prikazuje jasno pristupačno obaveštenje.
• Klasični instalacioni čarobnjak koristi se isključivo prilikom prve instalacije programa na računaru.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Pristupačnost (NVDA / JAWS) i kontakt autora",
            Content = $"""
Dare World Radio je projektovan za potpunu upotrebu pomoću tastature i čitača ekrana NVDA, JAWS i Windows Narrator:
• Sve kontrole, liste, kartice i dugmad imaju jasne opise (AutomationProperties.Name).
• Sve liste koriste TabNavigation="Once", tako da jednim pritiskom na Tab napuštate listu bez zaglavljivanja, dok se unutar liste krećete strelicama Gore i Dole.
• Promene reprodukcije, pesme, broja rezultata, jačine zvuka, prečica i grešaka najavljuju se automatski bez otimanja fokusa.
• U prozoru Podešavanja, kartice 1–10 se uvek kreću tačnim redosledom pomoću strelica Levo i Desno, a čitač ekrana najavljuje naziv i redni broj kartice.
• U kartici Pomoć izaberite temu iz liste levo, zatim pritisnite Tab za čitanje teksta uputstva strelicama Gore/Dole ili komandom za kontinuirano čitanje (NVDA+Dole / Insert+Dole).

Kontakt autora (prijava grešaka, predlozi i podrška):
• Autor: Darko Tadić
• E-mail: {LicenseContentProvider.AuthorEmail}
• Telegram: {LicenseContentProvider.AuthorTelegramUrl}
• GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildSerbianCyrillicSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Основно упознавање са програмом",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} је бесплатан Windows програм аутора Дарка Тадића намењен слушању интернет радио-станица из Србије, бивше Југославије и целог света.

Програм је у потпуности прилагођен раду без миша и корисницима читача екрана NVDA, JAWS и Windows Narrator.

Главни делови прозора:
• Лева навигациона трака: садржи 18 секција (Почетна, Све радио-станице, Државе, Континенти, Градови, Музички жанрови, Језици, Категорије станица, Популарне станице, Омиљене станице, Недавно слушане, Моје радио-станице, Снимци, Историја слушања, Подешавања, Подржи развој, О програму и Лиценца).
• Горња трака: дугме Назад, Гласовне команде, Слушај насумичну станицу, Освежи базу радио-станица и поље за претрагу.
• Средишњи део: листе континената, држава, градова, жанрова, категорија, радио-станица, снимака и историје.
• Доња трака плејера: назив активне станице, информације о песми, статус, време репродукције, контроле плејера, снимања, омиљених и јачине звука.

Притисните F6 за брзо пребацивање фокуса између главних целина прозора (Навигација → Претрага → Листе → Плејер).
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Покретање и заустављање репродукције",
            Content = """
Програм користи уграђени LibVLC аудио мотор (MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS, HLS).

• Покретање: изаберите станицу стрелицама Горе/Доле и притисните Enter, кликните два пута или активирајте дугме Репродукуј.
• Пауза / Наставак: дугме у доњој траци или пречица (подразумевано Ctrl+P).
• Заустављање: дугме Заустави или пречица (подразумевано Ctrl+S).
• Следећа / Претходна станица: дугмад у доњој траци или Ctrl+Десно / Ctrl+Лево.
• Насумична станица: дугме Слушај насумичну станицу или Ctrl+L.
• Копирање URL адресе стрима: дугме у траци, контекстни мени (Shift+F10) или Ctrl+Shift+C.
• Провера доступности стрима: дугме у траци са алаткама.

При прекиду везе програм аутоматски покушава поновно повезивање и прелазак на алтернативни стрим исте станице (подесиво у Подешавања → Репродукција).
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Претраживање и филтрирање радио-станица",
            Content = """
Поље за претрагу је увек доступно на врху прозора (пречица Ctrl+F).

• Изаберите опсег претраге: Све, Назив станице, Држава, Град или Жанр.
• Подржани су латиница, ћирилица и претрага без дијакритичких знакова.
• Притиском на Enter фокус се пребацује на листу резултата уз најаву броја пронађених станица.
• У секцијама Све радио-станице и Популарне станице доступни су филтери (Континент, Држава, Град, Жанр, Језик, Категорија, Само активне станице), сортирање и број станица по страни.
• Дугме Очисти филтере поништава све филтере.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Избор радио-станица по секцијама",
            Content = """
Станице се преузимају из Radio Browser API базе и чувају локално у SQLite бази.

• Почетна: статистика и брзе листе (Популарне, Недавно слушане, Омиљене).
• Континенти → Државе → Радио-станице: користите Enter или Стрелицу десно за прелазак на следећу листу, а Backspace или Стрелицу лево за повратак.
• Државе, Градови, Музички жанрови, Језици, Категорије станица (Националне, Локалне, Информативне, Музичке, Спортске, Забавне) и Популарне станице.
• Освежавање каталога: Освежи базу (Ctrl+R), Учитај нове станице и Уклони дупликате и неисправне.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Омиљене станице и Моје радио-станице",
            Content = """
• Омиљене станице: додајте или уклоните станицу пречицом Ctrl+D или дугметом Додај у омиљене. Организујте их у категорије (Нова категорија, Преименуј, Обриши, Премести у категорију) и мењајте редослед дугмадима Помери горе / Помери доле.
• Моје радио-станице: ручно додајте, тестирајте (Тестирај стрим), измените или обришите сопствене интернет радио-станице. Ове станице остају сачуване при сваком освежавању базе и ажурирању програма.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Подешавање звука",
            Content = """
• Пречице: Ctrl+Горе (+5%), Ctrl+Доле (-5%), Ctrl+M (искључивање / укључивање звука).
• Клизач јачине звука у доњој траци плејера (стрелице Лево/Десно).
• Гласовне команде: „Појачај звук“, „Смањи звук“, „Искључи звук“, „Укључи звук“.
• Подразумевану јачину звука подесите у Подешавања → Репродукција; програм аутоматски памти последњу јачину звука.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Снимање радио-програма (Снимци)",
            Content = """
• Покретање и заустављање снимања: дугме у плејеру, секција Снимци или пречица Ctrl+Shift+R.
• Формати: MP3 (128 / 192 / 320 kbps) и AVI (само ако стрим заиста садржи видео).
• Отварање секције Снимци: Ctrl+E. Можете бирати фолдер, репродуковати снимке, преименовати их, обрисати или отворити фолдер.
• Снимци се безбедно чувају при прекиду стрима и при затварању програма.
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Гласовне команде",
            Content = """
• Отварање панела: дугме Гласовне команде на главном прозору или Ctrl+Shift+V.
• Микрофон је подразумевано искључен и слуша искључиво када покренете препознавање говора. Програм ради у потпуности и без микрофона.
• Подржани језици: српски (sr-RS) и енглески (en-US).
• Команде: Покрени радио, Заустави радио, Паузирај репродукцију, Појачај звук, Смањи звук, Искључи звук, Укључи звук, Следећа радио станица, Претходна радио станица, Пусти Радио Београд, Пусти [назив станице], Отвори омиљене станице, Отвори подешавања, Затвори програм.
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Коришћење подешавања",
            Content = """
Прозор Подешавања садржи 10 картица тачним редоследом (кретање стрелицама Лево и Десно без прескакања):
1. Општа подешавања — покретање са Windows-ом, прозор и 8 језика.
2. Репродукција — подразумевана јачина звука, аутоматско повезивање, алтернативни стрим и понашање при затварању.
3. База радио-станица — аутоматско освежавање, само активне станице, чишћење базе.
4. Изглед — 5 тема, величина фонта и висок контраст.
5. Приступачност — најаве за NVDA/JAWS и језик гласовних команди.
6. Приватност — чување и брисање историје и локалних података.
7. Снимање — фолдер, формат и bitrate.
8. Ажурирања — провера, потпуно аутоматско инсталирање ажурирања и ручно преузимање.
9. Помоћ — ово упутство.
10. Тастатурне пречице — преглед, измена, провера дупликата и враћање пречица уз аутоматско чување.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Коришћење тастатурних пречица",
            Content = $"""
Тренутно активне тастатурне пречице:

{shortcutBlock}

Навигација: F6 (промена панела), Enter (покретање/избор), Backspace / Alt+Лево (назад), Escape (затварање), Shift+F10 (контекстни мени).
Све пречице можете променити на десетој картици „Тастатурне пречице“ у Подешавањима — свака измена се проверава на дупликате и аутоматски чува.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Провера и аутоматско ажурирање програма",
            Content = """
У картици Подешавања → Ажурирања (или пречицом Ctrl+U) можете покренути проверу нових верзија.

• Програм приказује број нове верзије, тип (мало или велико ажурирање) и списак новина.
• Након потврде преузима пакет уз напредак од 0 до 100%, проверава SHA-256 и интегритет и чува копију ваших података.
• Инсталација се обавља потпуно аутоматски без инсталационог чаробњака (без поновног избора језика, лиценце и путање).
• Програм се аутоматски затвара, завршава инсталацију и аутоматски покреће нову верзију.
• У случају грешке враћа се претходна верзија, а сви кориснички подаци остају сачувани. Класични чаробњак се користи само за прву инсталацију.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Приступачност (NVDA / JAWS) и контакт аутора",
            Content = $"""
Програм је у потпуности прилагођен за NVDA, JAWS и Windows Narrator:
• Све контроле имају јасне UIA описе, без заглављивања Таб тастера у листама.
• Картице 1–10 у Подешавањима имају сталан редослед и најављују редни број.
• У картици Помоћ изаберите тему лево, па притисните Tab за читање текста стрелицама Горе/Доле.

Аутор: Дарко Тадић
Е-пошта: {LicenseContentProvider.AuthorEmail}
Телеграм: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildCroatianSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Osnovno upoznavanje s programom",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} besplatan je Windows program autora Darka Tadića za slušanje internetskih radijskih postaja iz cijelog svijeta, u potpunosti prilagođen radu tipkovnicom i čitačima zaslona NVDA i JAWS.

Glavni dijelovi: lijeva navigacija (18 sekcija), gornja traka (Nazad, Glasovne naredbe, Nasumična postaja, Osvježi bazu, Pretraga), središnje liste i donja traka reproduktora. Tipka F6 brzo prebacuje fokus između cjelina.
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Pokretanje i zaustavljanje reprodukcije",
            Content = """
Izaberite postaju strelicama Gore/Dolje i pritisnite Enter ili kliknite Reproduciraj. Podržani su MP3, AAC, OGG, OPUS, FLAC, WAV, M3U, PLS i HLS streamovi putem ugrađenog LibVLC motora. Koristite Pauziraj/Nastavi (Ctrl+P), Zaustavi (Ctrl+S), Sljedeća/Prethodna postaja (Ctrl+Desno/Lijevo), Nasumična postaja (Ctrl+L), Kopiraj URL (Ctrl+Shift+C) i Provjeri dostupnost streama.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Pretraživanje i filtriranje postaja",
            Content = """
Pritisnite Ctrl+F za fokus na pretragu na vrhu prozora. Možete odabrati opseg (Sve, Naziv, Država, Grad, Žanr) i kombinirati filtre (Kontinent, Država, Grad, Žanr, Jezik, Kategorija, Samo aktivne postaje) te sortiranje. Pritiskom na Enter fokus prelazi na rezultate.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Izbor radijskih postaja",
            Content = """
Pregledavajte postaje preko sekcija Početna, Sve radijske postaje, Države, Kontinenti (Kontinent → Država → Postaje uz Enter/Desno naprijed i Backspace/Lijevo natrag), Gradovi, Glazbeni žanrovi, Jezici, Kategorije postaja, Popularne postaje, Nedavno slušane i Povijest slušanja.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Omiljene postaje i Moje postaje",
            Content = """
Dodajte ili uklonite omiljene postaje tipkom Ctrl+D. U sekciji Omiljene postaje možete stvarati, preimenovati i brisati kategorije te mijenjati redoslijed postaja (Pomakni gore/dolje). U sekciji Moje radijske postaje ručno dodajte, testirajte i uređujte vlastite streamove.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Podešavanje zvuka",
            Content = """
Koristite Ctrl+Gore (+5%), Ctrl+Dolje (-5%), Ctrl+M (Isključi/Uključi zvuk), klizač glasnoće u donjoj traci ili glasovne naredbe. Zadanu glasnoću podesite u Postavke → Reprodukcija.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Snimanje radijskog programa (Snimke)",
            Content = """
Pokrenite ili zaustavite snimanje tipkom Ctrl+Shift+R. Podržani su MP3 (128/192/320 kbps) i AVI (samo kada stream sadrži video). U sekciji Snimke (Ctrl+E) odaberite mapu, reproducirajte, preimenujte ili brišite snimke.
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Glasovne naredbe",
            Content = """
Otvorite panel Glasovne naredbe (Ctrl+Shift+V). Mikrofon je zadano isključen i aktivira se isključivo na vaš zahtjev. Podržani su srpski i engleski jezik, a naredbe možete unijeti i tekstom.
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Korištenje postavki",
            Content = """
Postavke sadrže 10 kartica točnim redoslijedom (strelica Lijevo/Desno bez preskakanja): 1. Opće postavke, 2. Reprodukcija, 3. Baza postaja, 4. Izgled, 5. Pristupačnost (uključujući glasovne naredbe), 6. Privatnost, 7. Snimanje, 8. Ažuriranja, 9. Pomoć i 10. Tipkovni prečaci.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Tipkovni prečaci",
            Content = $"""
Trenutno aktivni tipkovni prečaci:

{shortcutBlock}

Sve prečace možete prilagoditi na 10. kartici „Tipkovni prečaci“ uz provjeru duplikata i automatsko spremanje.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Provjera i automatsko ažuriranje",
            Content = """
U Postavke → Ažuriranja (ili Ctrl+U) provjerite nova mala i velika ažuriranja. Nakon potvrde program automatski preuzima paket (0–100%), provjerava SHA-256, bez čarobnjaka instalira novu verziju, automatski se zatvara i ponovo pokreće čuvajući sve vaše podatke. U slučaju greške vraća se prethodna verzija.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Pristupačnost (NVDA / JAWS) i kontakt",
            Content = $"""
Sve kontrole su označene za NVDA i JAWS. U kartici Pomoć odaberite temu lijevo, zatim pritisnite Tab za čitanje teksta strelicama Gore/Dolje.
Autor: Darko Tadić | E-mail: {LicenseContentProvider.AuthorEmail} | Telegram: {LicenseContentProvider.AuthorTelegramUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildBosnianSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Osnovno upoznavanje sa programom",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} je besplatan Windows program autora Darka Tadića za slušanje internet radio stanica iz cijelog svijeta, u potpunosti prilagođen tastaturi i čitačima ekrana NVDA i JAWS. Tipka F6 brzo prebacuje fokus između navigacije, pretrage, lista i plejera.
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Pokretanje i zaustavljanje reprodukcije",
            Content = """
Izaberite stanicu strelicama Gore/Dole i pritisnite Enter. Koristite Reprodukuj/Pauziraj (Ctrl+P), Zaustavi (Ctrl+S), Sljedeća/Prethodna stanica (Ctrl+Desno/Lijevo), Nasumična stanica (Ctrl+L), Kopiraj URL (Ctrl+Shift+C) i Provjeri dostupnost strima.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Pretraživanje i filtriranje stanica",
            Content = """
Pritisnite Ctrl+F za brzu pretragu po svim poljima, nazivu, državi, gradu ili žanru. Kombinujte padajuće filtere, opciju Samo aktivne stanice i sortiranje.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Izbor radio stanica",
            Content = """
Istražujte stanice po sekcijama Početna, Sve stanice, Države, Kontinenti, Gradovi, Žanrovi, Jezici, Kategorije stanica, Popularne stanice, Nedavno slušane i Istorija slušanja.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Omiljene stanice i Moje stanice",
            Content = """
Koristite Ctrl+D za dodavanje/uklanjanje omiljenih, kreirajte kategorije i mijenjajte redoslijed stanica. U sekciji Moje radio-stanice dodajte i testirajte vlastite streamove.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Podešavanje zvuka",
            Content = """
Ctrl+Gore (+5%), Ctrl+Dole (-5%), Ctrl+M (isključi/uključi zvuk), klizač jačine zvuka u plejeru ili glasovne komande.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Snimanje programa (Snimci)",
            Content = """
Pokrenite/zaustavite snimanje prečicom Ctrl+Shift+R (MP3 128/192/320 kbps ili AVI ako stream sadrži video). U sekciji Snimci (Ctrl+E) upravljajte sačuvanim snimcima.
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Glasovne komande",
            Content = """
Otvorite panel Glasovne komande (Ctrl+Shift+V). Mikrofon je podrazumijevano isključen i aktivira se samo kada vi pokrenete slušanje.
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Korištenje podešavanja",
            Content = """
Podešavanja sadrže 10 kartica (strelica Lijevo/Desno bez preskakanja): 1. Opšta podešavanja, 2. Reprodukcija, 3. Baza stanica, 4. Izgled, 5. Pristupačnost (i glasovne komande), 6. Privatnost, 7. Snimanje, 8. Ažuriranja, 9. Pomoć i 10. Tastaturne prečice.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Tastaturne prečice",
            Content = $"""
Trenutno aktivne prečice:

{shortcutBlock}

Sve prečice možete mijenjati na 10. kartici „Tastaturne prečice“ uz provjeru duplikata i automatsko čuvanje.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Provjera i automatsko ažuriranje",
            Content = """
U Podešavanja → Ažuriranja (ili Ctrl+U) provjerite mala i velika ažuriranja. Program automatski preuzima paket (0–100%), provjerava SHA-256 i instalira novu verziju bez instalacionog čarobnjaka, automatski se zatvara i ponovo pokreće uz očuvanje svih podataka i oporavak u slučaju greške.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Pristupačnost (NVDA / JAWS) i kontakt",
            Content = $"""
Potpuna podrška za NVDA i JAWS. Izaberite temu lijevo, zatim pritisnite Tab za čitanje teksta.
Autor: Darko Tadić | E-mail: {LicenseContentProvider.AuthorEmail} | Telegram: {LicenseContentProvider.AuthorTelegramUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildEnglishSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Getting Started",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} is a free Windows desktop internet radio player by Darko Tadić for listening to stations from Serbia, the former Yugoslavia, and worldwide.

It is engineered for full keyboard-only operation and complete compatibility with NVDA, JAWS, and Windows Narrator.

Main Window Layout:
• Left Navigation Sidebar (18 sections): Home, All Radio Stations, Countries, Continents, Cities, Music Genres, Languages, Station Categories, Popular Stations, Favorites, Recently Played, My Radio Stations, Recordings, Listening History, Settings, Support Development, About, and License.
• Top Header Bar: Back button, Voice Commands button, Listen to Random Station button, Refresh Radio Database button, and the always-available Search bar.
• Main Content Area: Facet lists, station lists, recordings, custom stations, or listening history.
• Bottom Player Bar: Active station details, live track metadata, connection status, elapsed timer, playback/recording/favorite controls, and volume controls.

Press F6 to cycle focus quickly between major panes (Navigation → Search → Lists → Player).
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Starting and Stopping Playback",
            Content = """
Playback uses the embedded LibVLC audio engine supporting MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS, and HLS streams directly.

• Start Playback: Select any station with Up/Down arrows on Home or in any station list and press Enter, double-click, or press the Play button.
• Play / Pause / Resume: Use the player bar buttons or the Play/Pause shortcut (default Ctrl+P).
• Stop: Press Stop or the Stop shortcut (default Ctrl+S).
• Next / Previous Station: Player bar buttons or Ctrl+Right / Ctrl+Left.
• Random Station: Click Listen to Random Station or press Ctrl+L.
• Copy Direct Stream URL: Toolbar button, station context menu (Shift+F10 / Menu key), or Ctrl+Shift+C.
• Check Stream Availability: Toolbar button to test whether a station stream responds.

Automatic reconnection and alternate stream failover can be configured in Settings → Playback.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Searching and Filtering Stations",
            Content = """
The search bar at the top is accessible from every section.

• Press Ctrl+F to focus the search box.
• Choose the search scope: All (name, country, genre), Station Name, Country, City, or Genre.
• Search supports Latin, Cyrillic, and diacritic-insensitive matching.
• Press Enter to run the search; focus moves automatically to the results list and screen readers announce the match count.
• In All Radio Stations and Popular views, combine filters for Continent, Country, City, Genre, Language, Category, Active stations only, Sort order, and Page size. Use Clear filters to reset.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Browsing and Selecting Stations",
            Content = """
Stations are fetched from the Radio Browser API and cached locally in SQLite for fast browsing and offline listing.

• Home: Statistics cards plus quick lists for Popular, Recently Played, and Favorites.
• Continents: Choose Continent → Country → Stations (Enter/Right to advance, Backspace/Left to go back).
• Countries, Cities, Music Genres, Languages, Station Categories (National, Local, News, Music, Sports, Entertainment), and Popular Stations.
• Database maintenance: Refresh Radio Database (Ctrl+R), Load New Stations, and Remove Duplicates & Broken.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Favorites and My Radio Stations",
            Content = """
• Favorites: Press Ctrl+D or click Add/Remove Favorite. Organize favorites into custom categories (New, Rename, Delete, Move to Category) and reorder stations with Move Up / Move Down.
• My Radio Stations: Manually add, test (Test Stream), edit, and delete custom station URLs independently of the Radio Browser database. Custom stations and favorites are always preserved across database refreshes and program updates.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Volume and Audio Controls",
            Content = """
• Keyboard shortcuts: Ctrl+Up (+5%), Ctrl+Down (-5%), Ctrl+M (Mute / Unmute).
• Volume slider in the bottom player bar (Left/Down decreases, Right/Up increases).
• Voice commands: "Volume up", "Volume down", "Mute", "Unmute".
• Set your default volume in Settings → Playback; the last volume is automatically remembered on exit.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Recording Radio Programs",
            Content = """
• Start/Stop Recording: Player bar button, Recordings section, or Ctrl+Shift+R.
• Open Recordings: Left navigation or Ctrl+E.
• Formats: MP3 (128, 192, or 320 kbps) and AVI (only when the source stream genuinely contains video).
• Choose your recordings folder, set an optional custom filename, play back saved recordings inside the built-in player, rename, delete, or open the folder. Recordings are safely finalized if a stream drops or the app closes.
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Voice Commands",
            Content = """
• Open the Voice Commands panel via the top header button or Ctrl+Shift+V.
• Privacy first: the microphone is OFF by default and only listens when you explicitly start speech recognition. The app works completely without a microphone.
• Supported languages: Serbian (sr-RS) and English (en-US). You can also type commands manually in the panel.
• Supported commands: Play radio, Stop radio, Pause playback, Volume up/down, Mute/Unmute, Next/Previous radio station, Play [station name], Open favorites, Open settings, Close program.
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Using Settings (All 10 Tabs)",
            Content = """
Settings contains 10 tabs navigated strictly in order using Left and Right arrow keys without skipping:
1. General — Windows startup, minimized start, window bounds, remember last navigation position (tab, continent, country, city, and station cursor saved locally — never on OneDrive), and 17 UI languages (Serbian Latin/Cyrillic, English, German, French, Spanish, Italian, Russian, Croatian, Bosnian, Slovenian, Macedonian, Simplified Chinese, Arabic RTL, Japanese, Portuguese, Polish, and Turkish). Language changes apply immediately.
2. Playback — Default volume, auto-connect, auto-reconnect, stream fallback, track metadata, close behavior.
3. Radio Database — Auto-refresh interval, active stations only, manual refresh, load new stations, cleanup, clear cache.
4. Appearance — 5 themes (Light, Dark, Blue, Green, High Contrast), font size, high-contrast toggle.
5. Accessibility — NVDA/JAWS playback, song, and notification announcements, plus voice recognition language.
6. Privacy — Enable/disable listening history, clear history, clear local data.
7. Recording — Recordings folder, format (MP3/AVI), and MP3 bitrate.
8. Updates — Startup update check, current version & install mode, automatic update installer, manual download.
9. Help — This complete accessible user guide, plus the Download Complete Manual button (accessible PDF and TXT formats).
10. Keyboard Shortcuts — View, customize, detect conflicts, reset single or all shortcuts with instant auto-save.

Using the Program with a Mouse:
• Click any left navigation tab directly with the mouse.
• Single-click selects continents, countries, cities, and stations; double-click or the Play button starts playback immediately.
• Right-click any station or recording to open the context menu.
• Automatic startup focus places keyboard focus directly on the Home tab upon launch so arrow keys work immediately without pressing Tab, without interfering with mouse usage.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Keyboard Shortcuts",
            Content = $"""
Currently active shortcuts:

{shortcutBlock}

Navigation keys: F6 (cycle panes), Enter (play/select), Backspace / Alt+Left (back), Escape (close/dismiss), Shift+F10 / Menu (context menu).
Customize any shortcut on Tab 10 (Keyboard Shortcuts) — conflicts are detected automatically and valid changes save immediately.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Checking and Installing Updates Automatically",
            Content = """
Check for updates in Settings → Updates (or press Ctrl+U, or open About).

• Supports both small updates and major new versions completely automatically — with NO installation wizard (no language picker, license clicks, Next steps, or directory prompt).
• Review the new version and changelog, confirm installation, monitor 0–100% progress, SHA-256 and file integrity verification, and automatic data backup.
• The running app closes automatically, completes installation preserving your install path, language, favorites, custom stations, shortcuts, and settings, and automatically launches the updated version.
• Once the new version is verified running, old auto-downloaded installer files are cleaned up automatically and a localized completion confirmation dialog appears with focus on the OK button.
• Interrupted downloads can be retried, failed installations roll back safely to the previous working version with an error dialog, and the classic wizard remains only for first-time installation (with automatic Windows OS language detection).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Screen Reader Accessibility (NVDA / JAWS) & Contact",
            Content = $"""
• Every control exposes clear AutomationProperties.Name labels, lists use TabNavigation="Once", and live regions announce playback, search counts, shortcut changes, and errors without stealing focus.
• In this Help tab, select a topic on the left using Up/Down arrows, then press Tab to read the full text line-by-line with Up/Down arrows or Say All (NVDA+Down / Insert+Down).

Author: Darko Tadić
E-mail: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildGermanSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Einführung in das Programm",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} ist ein kostenloser Windows-Internetradio-Player von Darko Tadić mit vollständiger Tastaturbedienung und Unterstützung für NVDA und JAWS. Mit F6 wechseln Sie schnell zwischen Navigation, Suche, Listen und Player.
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Wiedergabe starten und stoppen",
            Content = """
Wählen Sie einen Sender mit Pfeil Hoch/Runter und drücken Sie Enter. Steuerung: Wiedergabe/Pause (Ctrl+P), Stopp (Ctrl+S), Nächster/Vorheriger Sender (Ctrl+Rechts/Links), Zufälliger Sender (Ctrl+L), Stream-URL kopieren (Ctrl+Shift+C) und Stream prüfen.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Sender suchen und filtern",
            Content = """
Drücken Sie Ctrl+F für die Suche nach Allen Feldern, Name, Land, Stadt oder Genre. Kombinieren Sie Kontinent-, Land-, Stadt-, Genre-, Sprach-, Kategorie- und Aktiv-Filter sowie Sortierung.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Sender auswählen",
            Content = """
Durchsuchen Sie Startseite, Alle Sender, Länder, Kontinente (Enter/Rechts vorwärts, Backspace/Links zurück), Städte, Genres, Sprachen, Senderkategorien, Beliebte Sender, Zuletzt gehört und Verlauf.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Favoriten und Eigene Sender",
            Content = """
Mit Ctrl+D fügen Sie Sender zu Favoriten hinzu oder entfernen sie. Verwalten Sie Kategorien und Reihenfolge oder fügen Sie unter Eigene Radiosender manuelle Streams hinzu und testen Sie diese.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Lautstärke und Ton",
            Content = """
Ctrl+Hoch (+5%), Ctrl+Runter (-5%), Ctrl+M (Stummschalten), Lautstärkeregler im Player oder Sprachbefehle.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Radioaufnahmen",
            Content = """
Starten/Stoppen mit Ctrl+Shift+R (MP3 128/192/320 kbps oder AVI nur bei Video-Streams). Verwalten und Abspielen unter Aufnahmen (Ctrl+E).
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Sprachbefehle",
            Content = """
Öffnen Sie Sprachbefehle über die Kopfzeile oder Ctrl+Shift+V. Das Mikrofon ist standardmäßig aus und hört nur nach explizitem Start (Serbisch und Englisch).
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Einstellungen verwenden (10 Registerkarten)",
            Content = """
Navigieren Sie mit Pfeil Links/Rechts lückenlos durch alle 10 Registerkarten: 1. Allgemein, 2. Wiedergabe, 3. Datenbank, 4. Erscheinungsbild, 5. Barrierefreiheit (inkl. Sprachbefehle), 6. Datenschutz, 7. Aufnahme, 8. Updates, 9. Hilfe, 10. Tastenkürzel.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Tastenkürzel",
            Content = $"""
Aktuelle Tastenkürzel:

{shortcutBlock}

Auf Registerkarte 10 „Tastenkürzel“ können Sie jede Kombination anpassen — Konflikte werden gemeldet und gültige Änderungen sofort gespeichert.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Automatische Updates",
            Content = """
Unter Einstellungen → Updates (oder Ctrl+U) werden kleine und große Updates mit Fortschritt 0–100%, SHA-256-Prüfung und Datensicherung vollautomatisch ohne Installationsassistent installiert. Das Programm schließt sich selbstständig und startet aktualisiert neu; bei Fehlern wird die vorherige Version wiederhergestellt.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Barrierefreiheit (NVDA / JAWS) & Kontakt",
            Content = $"""
Alle Steuerelemente sind vollständig für NVDA und JAWS zugänglich. Wählen Sie links ein Thema und drücken Sie Tab zum Lesen mit Pfeil Hoch/Runter.
Autor: Darko Tadić | E-Mail: {LicenseContentProvider.AuthorEmail} | Telegram: {LicenseContentProvider.AuthorTelegramUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildFrenchSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Découverte du programme",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} est un lecteur de radio Internet Windows gratuit créé par Darko Tadić, entièrement utilisable au clavier avec NVDA et JAWS. Appuyez sur F6 pour basculer entre la navigation, la recherche, les listes et le lecteur.
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Lancer et arrêter la lecture",
            Content = """
Sélectionnez une station avec Haut/Bas puis appuyez sur Entrée. Contrôles : Lecture/Pause (Ctrl+P), Arrêter (Ctrl+S), Station suivante/précédente (Ctrl+Droite/Gauche), Station aléatoire (Ctrl+L), Copier l'URL (Ctrl+Shift+C) et Vérifier le flux.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Rechercher et filtrer les stations",
            Content = """
Appuyez sur Ctrl+F pour rechercher par Tout, Nom, Pays, Ville ou Genre, et combinez les filtres (Continent, Pays, Ville, Genre, Langue, Catégorie, Stations actives uniquement) ainsi que le tri.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Parcourir les stations",
            Content = """
Accédez à Accueil, Toutes les stations, Pays, Continents (Entrée/Droite pour avancer, Retour arrière/Gauche pour revenir), Villes, Genres, Langues, Catégories, Populaires, Écoutées récemment et Historique.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Favoris et Mes stations",
            Content = """
Ajoutez ou retirez des favoris avec Ctrl+D, organisez-les en catégories et modifiez leur ordre. Ajoutez et testez vos propres flux dans Mes stations radio.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Réglage du volume",
            Content = """
Ctrl+Haut (+5 %), Ctrl+Bas (-5 %), Ctrl+M (Muet), curseur de volume dans le lecteur ou commandes vocales.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Enregistrement radio",
            Content = """
Démarrez/arrêtez l'enregistrement avec Ctrl+Shift+R (MP3 128/192/320 kbps ou AVI si le flux contient de la vidéo). Gérez vos fichiers dans Enregistrements (Ctrl+E).
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Commandes vocales",
            Content = """
Ouvrez le panneau Commandes vocales (Ctrl+Shift+V). Le microphone est désactivé par défaut et n'écoute que lorsque vous l'activez explicitement (serbe et anglais).
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Utiliser les paramètres (10 onglets)",
            Content = """
Naviguez avec Gauche/Droite dans l'ordre exact sur les 10 onglets : 1. Général, 2. Lecture, 3. Base de données, 4. Apparence, 5. Accessibilité (avec commandes vocales), 6. Confidentialité, 7. Enregistrement, 8. Mises à jour, 9. Aide, 10. Raccourcis clavier.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Raccourcis clavier",
            Content = $"""
Raccourcis actuellement actifs :

{shortcutBlock}

Personnalisez chaque raccourci dans l'onglet 10 « Raccourcis clavier » avec détection des doublons et sauvegarde automatique.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Mises à jour automatiques",
            Content = """
Dans Paramètres → Mises à jour (ou Ctrl+U), les petites et grandes mises à jour se téléchargent (0–100 %), vérifient SHA-256 et s'installent automatiquement sans assistant d'installation, ferment puis relancent le programme en préservant toutes vos données (avec restauration en cas d'échec).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Accessibilité (NVDA / JAWS) et contact",
            Content = $"""
Entièrement accessible avec NVDA et JAWS. Choisissez un sujet à gauche puis appuyez sur Tab pour lire le texte avec Haut/Bas.
Auteur : Darko Tadić | E-mail : {LicenseContentProvider.AuthorEmail} | Telegram : {LicenseContentProvider.AuthorTelegramUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildRussianSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Знакомство с программой",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} — бесплатная программа для Windows от Дарко Тадича для прослушивания интернет-радиостанций всего мира с полной поддержкой клавиатуры и программ экранного доступа NVDA и JAWS. Клавиша F6 быстро переключает фокус между панелями.
"""
        },
        new()
        {
            Id = "playback",
            Title = "2. Запуск и остановка воспроизведения",
            Content = """
Выберите станцию стрелками Вверх/Вниз и нажмите Enter. Управление: Воспроизведение/Пауза (Ctrl+P), Стоп (Ctrl+S), Следующая/Предыдущая станция (Ctrl+Вправо/Влево), Случайная станция (Ctrl+L), Копировать URL (Ctrl+Shift+C) и Проверка потока.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Поиск и фильтрация радиостанций",
            Content = """
Нажмите Ctrl+F для поиска по всем полям, названию, стране, городу или жанру. Используйте фильтры по континенту, стране, городу, жанру, языку, категории, «Только активные станции» и сортировку.
"""
        },
        new()
        {
            Id = "browse",
            Title = "4. Выбор радиостанций",
            Content = """
Доступны разделы: Главная, Все станции, Страны, Континенты (Enter/Вправо вперёд, Backspace/Влево назад), Города, Жанры, Языки, Категории станций, Популярные, Недавние и История прослушивания.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "5. Избранное и Мои радиостанции",
            Content = """
Добавляйте и удаляйте избранные станции клавишами Ctrl+D, создавайте категории и меняйте порядок. В разделе Мои радиостанции можно добавлять, проверять и редактировать собственные потоки.
"""
        },
        new()
        {
            Id = "audio",
            Title = "6. Настройка звука",
            Content = """
Ctrl+Вверх (+5%), Ctrl+Вниз (-5%), Ctrl+M (выключить/включить звук), ползунок громкости в плеере или голосовые команды.
"""
        },
        new()
        {
            Id = "recording",
            Title = "7. Запись радиопрограмм",
            Content = """
Запуск/остановка записи: Ctrl+Shift+R (MP3 128/192/320 кбит/с или AVI только при наличии видеопотока). Управление записями в разделе Записи (Ctrl+E).
"""
        },
        new()
        {
            Id = "voice",
            Title = "8. Голосовые команды",
            Content = """
Панель голосовых команд открывается кнопкой в заголовке или Ctrl+Shift+V. Микрофон по умолчанию выключен и слушает только по вашему явному запуску (сербский и английский языки).
"""
        },
        new()
        {
            Id = "settings",
            Title = "9. Использование настроек (10 вкладок)",
            Content = """
Переключайте все 10 вкладок стрелками Влево/Вправо без пропусков: 1. Общие, 2. Воспроизведение, 3. База станций, 4. Внешний вид, 5. Доступность (включая голосовые команды), 6. Конфиденциальность, 7. Запись, 8. Обновления, 9. Справка, 10. Горячие клавиши.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Горячие клавиши",
            Content = $"""
Текущие горячие клавиши:

{shortcutBlock}

На 10-й вкладке «Горячие клавиши» можно изменить любую комбинацию с проверкой дубликатов и автоматическим сохранением.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Проверка и автоматическое обновление",
            Content = """
В Настройки → Обновления (или Ctrl+U) малые и крупные обновления загружаются (0–100%), проверяются по SHA-256 и устанавливаются полностью автоматически без мастера установки, закрывая и снова запуская программу с сохранением всех данных (и откатом при ошибке).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Доступность (NVDA / JAWS) и контакты",
            Content = $"""
Полная поддержка NVDA и JAWS. Выберите тему слева и нажмите Tab для чтения текста стрелками Вверх/Вниз.
Автор: Darko Tadić | E-mail: {LicenseContentProvider.AuthorEmail} | Telegram: {LicenseContentProvider.AuthorTelegramUrl}
"""
        }
    ];
}

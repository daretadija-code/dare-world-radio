using System.Diagnostics;

namespace DareWorldRadio.Services;

/// <summary>
/// Provides the official Dare World Radio software license text in all supported languages
/// and helper methods for opening author contact links safely.
/// </summary>
public static class LicenseContentProvider
{
    public const string AppVersion = "2.2.0";
    public const string ReleaseDateIso = "2026-11-30";
    public const string AuthorEmail = "dare.tadija@gmail.com";
    public const string AuthorTelegramUrl = "https://t.me/Dare988";

    public static bool TryOpenExternalUri(string uri, LogService? log = null)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            log?.Warn($"Could not open external URI: {uri}", ex);
            return false;
        }
    }

    public static string GetLicenseText(string? languageCode)
    {
        var code = (languageCode ?? "sr-Latn").Trim().ToLowerInvariant();
        return code switch
        {
            "sr-cyrl" => LicenseSrCyrl,
            "hr" => LicenseHr,
            "bs" => LicenseBs,
            "en" => LicenseEn,
            "de" => LicenseDe,
            "fr" => LicenseFr,
            "ru" => LicenseRu,
            _ => LicenseSrLatn
        };
    }

    private const string LicenseSrLatn = """
LICENCA ZA KORIŠĆENJE PROGRAMA — DARE WORLD RADIO

Naziv programa: Dare World Radio
Verzija: 2.2.0
Datum izdanja: 30.11.2026.
Autor i vlasnik programa: Darko Tadić
Autorska prava: © 2026 Darko Tadić. Sva prava zadržana.

Molimo vas da pažljivo pročitate sledeće uslove korišćenja pre instalacije i upotrebe programa Dare World Radio:

1. AUTORSKA PRAVA I VLASNIŠTVO
Dare World Radio je autorsko delo Darka Tadića. Sva prava intelektualne svojine nad izvornim kodom, dizajnom, nazivom programa i pratećom dokumentacijom pripadaju autoru.

2. BESPLATNA LIČNA I NEKOMERCIJALNA UPOTREBA
Program Dare World Radio se može besplatno preuzimati, instalirati i koristiti u lične i nekomercijalne svrhe, bez registracije i bez naknade.

3. ZABRANA NEOVLAŠĆENOG KOPIRANJA I PREPAKIVANJA
Nije dozvoljeno neovlašćeno kopiranje, menjanje, dekompajliranje, prepakivanje niti distribucija programa ili njegovih delova pod tuđim imenom ili kao sopstvenog proizvoda.

4. ZABRANA UKLANJANJA OZNAKA AUTORSKIH PRAVA
Nije dozvoljeno uklanjanje, prikrivanje ili menjanje obaveštenja o autorskim pravima, naziva autora (Darko Tadić), naziva programa (Dare World Radio) ni drugih oznaka vlasništva.

5. ZABRANA KOMERCIJALNE PRODAJE
Nije dozvoljeno prodavati program, iznajmljivati ga ili ga distribuirati u komercijalne svrhe, u celini ili delimično, bez prethodne pisane saglasnosti autora.

6. ODGOVORNOST KORISNIKA
Korisnik je isključivo odgovoran za način korišćenja programa i za poštovanje važećih propisa i autorskih prava prilikom slušanja i korišćenja internet radio-strimova.

7. SADRŽAJ TREĆIH STRANA (RADIO-STANICE I STRIMOVI)
Sve radio-stanice, njihovi nazivi, logotipi, audio-strimovi i emitovani programi predstavljaju sadržaj i vlasništvo njihovih odgovarajućih emitera i vlasnika. Autor programa Dare World Radio nije vlasnik radio-stanica niti odgovara za sadržaj koji one emituju.

8. DOSTUPNOST RADIO-STANICA I OGRANIČENJE ODGOVORNOSTI
Autor ne garantuje neprekidnu dostupnost niti kvalitet signala svih radio-stanica, jer njihov rad zavisi od trećih strana (emitera, servera i internet veze korisnika). Program se isporučuje „takav kakav jeste“, bez izričitih ili prećutnih garancija.

9. RAZVOJ I NOVE VERZIJE
Autor zadržava pravo da u bilo kom trenutku razvija, unapređuje, menja funkcionalnosti i objavljuje nove verzije programa Dare World Radio.

10. PRIHVATANJE USLOVA LICENCE
Instaliranjem, pokretanjem ili korišćenjem programa Dare World Radio korisnik potvrđuje da je u potpunosti pročitao, razumeo i prihvatio sve uslove ove licence. Ukoliko se ne slažete sa uslovima licence, nemojte instalirati niti koristiti program.

KONTAKT INFORMACIJE AUTORA:
Autor: Darko Tadić
E-mail: dare.tadija@gmail.com
Telegram: https://t.me/Dare988

Ukoliko imate primedbu, pronađete grešku, imate predlog za unapređenje ili želite da prijavite problem u radu programa, možete kontaktirati autora putem elektronske pošte ili Telegrama.
Vaše sugestije, predlozi i prijave grešaka su dobrodošli i pomoći će u daljem razvoju i unapređenju programa Dare World Radio.
""";

    private const string LicenseSrCyrl = """
ЛИЦЕНЦА ЗА КОРИШЋЕЊЕ ПРОГРАМА — DARE WORLD RADIO

Назив програма: Dare World Radio
Верзија: 2.2.0
Датум издања: 30.11.2026.
Аутор и власник програма: Дарко Тадић
Ауторска права: © 2026 Дарко Тадић. Сва права задржана.

Молимо вас да пажљиво прочитате следеће услове коришћења пре инсталације и употребе програма Dare World Radio:

1. АУТОРСКА ПРАВА И ВЛАСНИШТВО
Dare World Radio је ауторско дело Дарка Тадића. Сва права интелектуалне својине над изворним кодом, дизајном, називом програма и пратећом документацијом припадају аутору.

2. БЕСПЛАТНА ЛИЧНА И НЕКОМЕРЦИЈАЛНА УПОТРЕБА
Програм Dare World Radio се може бесплатно преузимати, инсталирати и користити у личне и некомерцијалне сврхе, без регистрације и без накнаде.

3. ЗАБРАНА НЕОВЛАШЋЕНОГ КОПИРАЊА И ПРЕПАКИВАЊА
Није дозвољено неовлашћено копирање, мењање, декомпајлирање, препакивање нити дистрибуција програма или његових делова под туђим именом или као сопственог производа.

4. ЗАБРАНА УКЛАЊАЊА ОЗНАКА АУТОРСКИХ ПРАВА
Није дозвољено уклањање, прикривање или мењање обавештења о ауторским правима, назива аутора (Дарко Тадић), назива програма (Dare World Radio) ни других ознака власништва.

5. ЗАБРАНА КОМЕРЦИЈАЛНЕ ПРОДАЈЕ
Није дозвољено продавати програм, изнајмљивати га или га дистрибуирати у комерцијалне сврхе, у целини или делимично, без претходне писане сагласности аутора.

6. ОДГОВОРНОСТ КОРИСНИКА
Корисник је искључиво одговоран за начин коришћења програма и за поштовање важећих прописа и ауторских права приликом слушања и коришћења интернет радио-стримова.

7. САДРЖАЈ ТРЕЋИХ СТРАНА (РАДИО-СТАНИЦЕ И СТРИМОВИ)
Све радио-станице, њихови називи, логотипи, аудио-стримови и емитовани програми представљају садржај и власништво њихових одговарајућих емитера и власника. Аутор програма Dare World Radio није власник радио-станица нити одговара за садржај који оне емитују.

8. ДОСТУПНОСТ РАДИО-СТАНИЦА И ОГРАНИЧЕЊЕ ОДГОВОРНОСТИ
Аутор не гарантује непрекидну доступност нити квалитет сигнала свих радио-станица, јер њихов рад зависи од трећих страна (емитера, сервера и интернет везе корисника). Програм се испоручује „такав какав јесте“, без изричитих или прећутних гаранција.

9. РАЗВОЈ И НОВЕ ВЕРЗИЈЕ
Аутор задржава право да у било ком тренутку развија, унапређује, мења функционалности и објављује нове верзије програма Dare World Radio.

10. ПРИХВАТАЊЕ УСЛОВА ЛИЦЕНЦЕ
Инсталирањем, покретањем или коришћењем програма Dare World Radio корисник потврђује да је у потпуности прочитао, разумео и прихватио све услове ове лиценце. Уколико се не слажете са условима лиценце, немојте инсталирати нити користити програм.

КОНТАКТ ИНФОРМАЦИЈЕ АУТОРА:
Аутор: Дарко Тадић
Е-пошта: dare.tadija@gmail.com
Телеграм: https://t.me/Dare988

Уколико имате примедбу, пронађете грешку, имате предлог за унапређење или желите да пријавите проблем у раду програма, можете контактирати аутора путем електронске поште или Телеграма.
Ваше сугестије, предлози и пријаве грешака су добродошли и помоћи ће у даљем развоју и унапређењу програма Dare World Radio.
""";

    private const string LicenseHr = """
LICENCA ZA KORIŠTENJE PROGRAMA — DARE WORLD RADIO

Naziv programa: Dare World Radio
Verzija: 2.2.0
Datum izdanja: 30.11.2026.
Autor i vlasnik programa: Darko Tadić
Autorska prava: © 2026 Darko Tadić. Sva prava pridržana.

1. Dare World Radio je autorsko djelo Darka Tadića.
2. Program se može besplatno koristiti u osobne i nekomercijalne svrhe.
3. Nije dopušteno neovlašteno kopiranje, mijenjanje, prepakiranje niti distribucija programa pod tuđim imenom.
4. Nije dopušteno uklanjanje autorskih prava, naziva autora i drugih oznaka vlasništva.
5. Nije dopušteno prodavati program ili njegove dijelove bez prethodne pisane suglasnosti autora.
6. Korisnik je odgovoran za način korištenja programa i poštivanje autorskih prava prilikom slušanja i korištenja radijskih streamova.
7. Radijske postaje i njihovi streamovi predstavljaju sadržaj njihovih vlasnika. Autor programa nije vlasnik radijskih postaja.
8. Autor ne jamči stalnu dostupnost svih radijskih postaja jer njihov rad ovisi o trećim stranama.
9. Autor zadržava pravo razvijati, unaprjeđivati i objavljivati nove verzije programa.
10. Korištenjem programa korisnik potvrđuje da je pročitao i prihvatio uvjete licence.

KONTAKT AUTORA:
Autor: Darko Tadić
E-mail: dare.tadija@gmail.com
Telegram: https://t.me/Dare988

Ako imate primjedbu, pronađete grešku, imate prijedlog za unaprjeđenje ili želite prijaviti problem u radu programa, možete kontaktirati autora putem elektroničke pošte ili Telegrama.
""";

    private const string LicenseBs = """
LICENCA ZA KORIŠTENJE PROGRAMA — DARE WORLD RADIO

Naziv programa: Dare World Radio
Verzija: 2.2.0
Datum izdanja: 30.11.2026.
Autor i vlasnik programa: Darko Tadić
Autorska prava: © 2026 Darko Tadić. Sva prava zadržana.

1. Dare World Radio je autorsko djelo Darka Tadića.
2. Program se može besplatno koristiti u lične i nekomercijalne svrhe.
3. Nije dozvoljeno neovlašteno kopiranje, mijenjanje, prepakivanje i distribucija programa pod tuđim imenom.
4. Nije dozvoljeno uklanjanje autorskih prava, naziva autora i drugih oznaka vlasništva.
5. Nije dozvoljeno prodavati program ili njegove dijelove bez prethodne pisane saglasnosti autora.
6. Korisnik je odgovoran za način korištenja programa i poštovanje autorskih prava prilikom slušanja i korištenja radio-streamova.
7. Radio-stanice i njihovi streamovi predstavljaju sadržaj njihovih vlasnika. Autor programa nije vlasnik radio-stanica.
8. Autor ne garantuje stalnu dostupnost svih radio-stanica jer njihov rad zavisi od trećih strana.
9. Autor zadržava pravo da razvija, unapređuje i objavljuje nove verzije programa.
10. Korištenjem programa korisnik potvrđuje da je pročitao i prihvatio uslove licence.

KONTAKT AUTORA:
Autor: Darko Tadić
E-mail: dare.tadija@gmail.com
Telegram: https://t.me/Dare988

Ukoliko imate primjedbu, pronađete grešku, imate prijedlog za unapređenje ili želite da prijavite problem u radu programa, možete kontaktirati autora putem elektronske pošte ili Telegrama.
""";

    private const string LicenseEn = """
END-USER SOFTWARE LICENSE AGREEMENT — DARE WORLD RADIO

Application Name: Dare World Radio
Version: 2.2.0
Release Date: 2026-11-30
Author & Copyright Owner: Darko Tadić
Copyright: © 2026 Darko Tadić. All rights reserved.

Please read the following license terms carefully before installing or using Dare World Radio:

1. COPYRIGHT AND OWNERSHIP
Dare World Radio is the copyrighted original work of Darko Tadić. All intellectual property rights in the software, design, branding, and documentation remain the exclusive property of the author.

2. FREE PERSONAL AND NON-COMMERCIAL USE
Dare World Radio may be downloaded, installed, and used free of charge for personal and non-commercial purposes.

3. PROHIBITION OF UNAUTHORIZED COPYING AND REPACKAGING
Unauthorized copying, modification, reverse engineering, repackaging, or redistribution of this software or any of its components under another name is strictly prohibited.

4. PRESERVATION OF COPYRIGHT NOTICES
You may not remove, obscure, or alter any copyright notices, author attribution (Darko Tadić), application title (Dare World Radio), or other ownership markings.

5. NO COMMERCIAL SALE WITHOUT WRITTEN PERMISSION
Selling, renting, or commercially distributing the software or any part of it without the prior written consent of the author is prohibited.

6. USER RESPONSIBILITY
The user is solely responsible for how the software is used and for complying with applicable laws and copyright regulations when listening to or using internet radio streams.

7. THIRD-PARTY CONTENT (RADIO STATIONS AND STREAMS)
All radio stations, stream URLs, trademarks, and broadcast content belong to their respective broadcasters and owners. The author of Dare World Radio does not own any radio station and is not responsible for third-party broadcast content.

8. AVAILABILITY AND DISCLAIMER OF WARRANTY
The author does not guarantee uninterrupted availability of all radio stations, as stream availability depends on third-party broadcasters and network conditions. The software is provided "as is", without warranty of any kind.

9. FUTURE DEVELOPMENT AND UPDATES
The author reserves the right to develop, improve, modify, and publish new versions of Dare World Radio at any time.

10. ACCEPTANCE OF TERMS
By installing, launching, or using Dare World Radio, you confirm that you have read, understood, and accepted all terms of this license. If you do not agree, do not install or use the software.

AUTHOR CONTACT INFORMATION:
Author: Darko Tadić
E-mail: dare.tadija@gmail.com
Telegram: https://t.me/Dare988

If you have feedback, find a bug, have a feature suggestion, or wish to report an issue with the program, you can contact the author via e-mail or Telegram.
Your suggestions, ideas, and bug reports are welcome and help improve Dare World Radio.
""";

    private const string LicenseDe = """
LIZENZVEREINBARUNG — DARE WORLD RADIO

Programmname: Dare World Radio
Version: 2.2.0
Veröffentlichungsdatum: 30.11.2026
Autor und Rechteinhaber: Darko Tadić
Urheberrecht: © 2026 Darko Tadić. Alle Rechte vorbehalten.

1. Dare World Radio ist das urheberrechtlich geschützte Werk von Darko Tadić.
2. Das Programm darf kostenlos für private und nichtkommerzielle Zwecke genutzt werden.
3. Unbefugtes Kopieren, Ändern, Neuverpacken oder Verteilen unter fremdem Namen ist untersagt.
4. Urheberrechtshinweise, Autorenname und Eigentumsvermerke dürfen nicht entfernt werden.
5. Der Verkauf des Programms oder von Teilen davon ohne vorherige schriftliche Zustimmung des Autors ist untersagt.
6. Der Nutzer ist für die Art der Nutzung und die Einhaltung der Urheberrechte beim Hören von Streams verantwortlich.
7. Radiosender und deren Streams sind Inhalte ihrer jeweiligen Eigentümer; der Autor ist nicht Eigentümer der Sender.
8. Der Autor übernimmt keine Garantie für die ständige Verfügbarkeit aller Sender, da diese von Dritten abhängt.
9. Der Autor behält sich das Recht vor, das Programm weiterzuentwickeln und neue Versionen zu veröffentlichen.
10. Durch Installation oder Nutzung des Programms bestätigt der Nutzer das Lesen und Akzeptieren dieser Lizenzbedingungen.

KONTAKT DES AUTORS:
Autor: Darko Tadić
E-Mail: dare.tadija@gmail.com
Telegram: https://t.me/Dare988

Wenn Sie Anmerkungen haben, einen Fehler finden oder Verbesserungsvorschläge senden möchten, kontaktieren Sie den Autor gerne per E-Mail oder Telegram.
""";

    private const string LicenseFr = """
CONTRAT DE LICENCE LOGICIEL — DARE WORLD RADIO

Nom du programme : Dare World Radio
Version : 2.2.0
Date de publication : 30/11/2026
Auteur et propriétaire : Darko Tadić
Droits d'auteur : © 2026 Darko Tadić. Tous droits réservés.

1. Dare World Radio est une œuvre originale protégée par le droit d'auteur de Darko Tadić.
2. Le programme peut être utilisé gratuitement à des fins personnelles et non commerciales.
3. La copie, la modification, le reconditionnement ou la distribution non autorisée sous un autre nom est interdite.
4. Il est interdit de supprimer les mentions de droits d'auteur, le nom de l'auteur ou toute marque de propriété.
5. La vente du programme ou de ses composants sans accord écrit préalable de l'auteur est interdite.
6. L'utilisateur est responsable de son utilisation du programme et du respect des droits d'auteur lors de l'écoute des flux.
7. Les stations de radio et leurs flux appartiennent à leurs propriétaires respectifs. L'auteur du programme n'en est pas propriétaire.
8. L'auteur ne garantit pas la disponibilité permanente de toutes les stations, celle-ci dépendant de tiers.
9. L'auteur se réserve le droit de développer, améliorer et publier de nouvelles versions du programme.
10. En utilisant le programme, l'utilisateur confirme avoir lu et accepté les termes de la présente licence.

CONTACT DE L'AUTEUR :
Auteur : Darko Tadić
E-mail : dare.tadija@gmail.com
Telegram : https://t.me/Dare988

Si vous avez une remarque, trouvez un bogue ou souhaitez proposer une amélioration, vous pouvez contacter l'auteur par e-mail ou Telegram.
""";

    private const string LicenseRu = """
ЛИЦЕНЗИОННОЕ СОГЛАШЕНИЕ — DARE WORLD RADIO

Название программы: Dare World Radio
Версия: 2.2.0
Дата выпуска: 30.11.2026
Автор и правообладатель: Дарко Тадич (Darko Tadić)
Авторские права: © 2026 Darko Tadić. Все права защищены.

1. Dare World Radio является авторским произведением Дарко Тадича (Darko Tadić).
2. Программу можно бесплатно использовать в личных и некоммерческих целях.
3. Запрещается несанкционированное копирование, изменение, переупаковка и распространение программы под чужим именем.
4. Запрещается удалять уведомления об авторских правах, имя автора и иные знаки принадлежности.
5. Запрещается продавать программу или ее части без предварительного письменного согласия автора.
6. Пользователь несет ответственность за способ использования программы и соблюдение авторских прав при прослушивании радиопотоков.
7. Радиостанции и их потоки являются собственностью их правообладателей. Автор программы не владеет радиостанциями.
8. Автор не гарантирует постоянную доступность всех радиостанций, поскольку их работа зависит от третьих сторон.
9. Автор оставляет за собой право развивать, улучшать и выпускать новые версии программы.
10. Используя программу, пользователь подтверждает, что прочитал и принял условия данной лицензии.

КОНТАКТЫ АВТОРА:
Автор: Darko Tadić
E-mail: dare.tadija@gmail.com
Telegram: https://t.me/Dare988

Если у вас есть замечание, вы нашли ошибку или хотите предложить улучшение, вы можете связаться с автором по электронной почте или через Telegram.
""";
}

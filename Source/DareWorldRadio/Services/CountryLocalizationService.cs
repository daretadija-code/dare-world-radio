// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Globalization;
using System.Text;

namespace DareWorldRadio.Services;

/// <summary>
/// Provides localized country names (including Serbian Latin and Serbian Cyrillic),
/// Cyrillic/diacritic-insensitive search normalization, and smart city extraction
/// for Serbia, all former Yugoslav republics, and worldwide stations.
/// </summary>
public static class CountryLocalizationService
{
    public static readonly string[] ExYuCountryCodes = ["RS", "HR", "BA", "ME", "SI", "MK"];

    public static readonly string[] PriorityWorldCountryCodes =
    [
        "RS", "BA", "HR", "ME", "MK", "SI",
        "DE", "AT", "CH", "FR", "IT", "GB", "US", "CA", "AU"
    ];

    private static readonly Dictionary<string, string> SerbianLatinCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        // Former Yugoslavia (priority)
        ["RS"] = "Srbija",
        ["HR"] = "Hrvatska",
        ["BA"] = "Bosna i Hercegovina",
        ["ME"] = "Crna Gora",
        ["SI"] = "Slovenija",
        ["MK"] = "Severna Makedonija",

        // Europe
        ["AD"] = "Andora",
        ["AL"] = "Albanija",
        ["AT"] = "Austrija",
        ["AX"] = "Olandska Ostrva",
        ["BE"] = "Belgija",
        ["BG"] = "Bugarska",
        ["BY"] = "Belorusija",
        ["CH"] = "Švajcarska",
        ["CY"] = "Kipar",
        ["CZ"] = "Češka",
        ["DE"] = "Nemačka",
        ["DK"] = "Danska",
        ["EE"] = "Estonija",
        ["ES"] = "Španija",
        ["FI"] = "Finska",
        ["FO"] = "Farska Ostrva",
        ["FR"] = "Francuska",
        ["GB"] = "Ujedinjeno Kraljevstvo",
        ["UK"] = "Ujedinjeno Kraljevstvo",
        ["GG"] = "Gernzi",
        ["GI"] = "Gibraltar",
        ["GR"] = "Grčka",
        ["HU"] = "Mađarska",
        ["IE"] = "Irska",
        ["IM"] = "Ostrvo Men",
        ["IS"] = "Island",
        ["IT"] = "Italija",
        ["JE"] = "Džerzi",
        ["LI"] = "Lihtenštajn",
        ["LT"] = "Litvanija",
        ["LU"] = "Luksemburg",
        ["LV"] = "Letonija",
        ["MC"] = "Monako",
        ["MD"] = "Moldavija",
        ["MT"] = "Malta",
        ["NL"] = "Holandija",
        ["NO"] = "Norveška",
        ["PL"] = "Poljska",
        ["PT"] = "Portugalija",
        ["RO"] = "Rumunija",
        ["RU"] = "Rusija",
        ["SE"] = "Švedska",
        ["SM"] = "San Marino",
        ["SK"] = "Slovačka",
        ["UA"] = "Ukrajina",
        ["VA"] = "Vatikan",
        ["XK"] = "Kosovo i Metohija",

        // North America & Caribbean
        ["AG"] = "Antigva i Barbuda",
        ["AW"] = "Aruba",
        ["BB"] = "Barbados",
        ["BM"] = "Bermudi",
        ["BS"] = "Bahami",
        ["BZ"] = "Belize",
        ["CA"] = "Kanada",
        ["CR"] = "Kostarika",
        ["CU"] = "Kuba",
        ["CW"] = "Kurasao",
        ["DM"] = "Dominika",
        ["DO"] = "Dominikanska Republika",
        ["GD"] = "Grenada",
        ["GL"] = "Grenland",
        ["GP"] = "Gvadelup",
        ["GT"] = "Gvatemala",
        ["HN"] = "Honduras",
        ["HT"] = "Haiti",
        ["JM"] = "Jamajka",
        ["KN"] = "Sveti Kits i Nevis",
        ["KY"] = "Kajmanska Ostrva",
        ["LC"] = "Sveta Lucija",
        ["MQ"] = "Martinik",
        ["MX"] = "Meksiko",
        ["NI"] = "Nikaragva",
        ["PA"] = "Panama",
        ["PR"] = "Portoriko",
        ["SV"] = "Salvador",
        ["TT"] = "Trinidad i Tobago",
        ["US"] = "Sjedinjene Američke Države",
        ["VC"] = "Sveti Vinsent i Grenadini",

        // South America
        ["AR"] = "Argentina",
        ["BO"] = "Bolivija",
        ["BR"] = "Brazil",
        ["CL"] = "Čile",
        ["CO"] = "Kolumbija",
        ["EC"] = "Ekvador",
        ["GF"] = "Francuska Gvajana",
        ["GY"] = "Gvajana",
        ["PE"] = "Peru",
        ["PY"] = "Paragvaj",
        ["SR"] = "Surinam",
        ["UY"] = "Urugvaj",
        ["VE"] = "Venecuela",

        // Asia
        ["AE"] = "Ujedinjeni Arapski Emirati",
        ["AF"] = "Avganistan",
        ["AM"] = "Jermenija",
        ["AZ"] = "Azerbejdžan",
        ["BD"] = "Bangladeš",
        ["BH"] = "Bahrein",
        ["BN"] = "Brunej",
        ["BT"] = "Butan",
        ["CN"] = "Kina",
        ["GE"] = "Gruzija",
        ["HK"] = "Hongkong",
        ["ID"] = "Indonezija",
        ["IL"] = "Izrael",
        ["IN"] = "Indija",
        ["IQ"] = "Irak",
        ["IR"] = "Iran",
        ["JO"] = "Jordan",
        ["JP"] = "Japan",
        ["KG"] = "Kirgistan",
        ["KH"] = "Kambodža",
        ["KP"] = "Severna Koreja",
        ["KR"] = "Južna Koreja",
        ["KW"] = "Kuvajt",
        ["KZ"] = "Kazahstan",
        ["LA"] = "Laos",
        ["LB"] = "Liban",
        ["LK"] = "Šri Lanka",
        ["MM"] = "Mjanmar",
        ["MN"] = "Mongolija",
        ["MO"] = "Makao",
        ["MV"] = "Maldivi",
        ["MY"] = "Malezija",
        ["NP"] = "Nepal",
        ["OM"] = "Oman",
        ["PH"] = "Filipini",
        ["PK"] = "Pakistan",
        ["PS"] = "Palestina",
        ["QA"] = "Katar",
        ["SA"] = "Saudijska Arabija",
        ["SG"] = "Singapur",
        ["SY"] = "Sirija",
        ["TH"] = "Tajland",
        ["TJ"] = "Tadžikistan",
        ["TL"] = "Istočni Timor",
        ["TM"] = "Turkmenistan",
        ["TR"] = "Turska",
        ["TW"] = "Tajvan",
        ["UZ"] = "Uzbekistan",
        ["VN"] = "Vijetnam",
        ["YE"] = "Jemen",

        // Africa
        ["AO"] = "Angola",
        ["BF"] = "Burkina Faso",
        ["BI"] = "Burundi",
        ["BJ"] = "Benin",
        ["BW"] = "Bocvana",
        ["CD"] = "Demokratska Republika Kongo",
        ["CF"] = "Centralnoafrička Republika",
        ["CG"] = "Kongo",
        ["CI"] = "Obala Slonovače",
        ["CM"] = "Kamerun",
        ["CV"] = "Zelenortska Ostrva",
        ["DJ"] = "Džibuti",
        ["DZ"] = "Alžir",
        ["EG"] = "Egipat",
        ["ER"] = "Eritreja",
        ["ET"] = "Etiopija",
        ["GA"] = "Gabon",
        ["GH"] = "Gana",
        ["GM"] = "Gambija",
        ["GN"] = "Gvineja",
        ["GQ"] = "Ekvatorijalna Gvineja",
        ["GW"] = "Gvineja Bisao",
        ["KE"] = "Kenija",
        ["KM"] = "Komori",
        ["LR"] = "Liberija",
        ["LS"] = "Lesoto",
        ["LY"] = "Libija",
        ["MA"] = "Maroko",
        ["MG"] = "Madagaskar",
        ["ML"] = "Mali",
        ["MR"] = "Mauritanija",
        ["MU"] = "Mauricijus",
        ["MW"] = "Malavi",
        ["MZ"] = "Mozambik",
        ["NA"] = "Namibija",
        ["NE"] = "Niger",
        ["NG"] = "Nigerija",
        ["RE"] = "Reinion",
        ["RW"] = "Ruanda",
        ["SC"] = "Sejšeli",
        ["SD"] = "Sudan",
        ["SL"] = "Sijera Leone",
        ["SN"] = "Senegal",
        ["SO"] = "Somalija",
        ["SS"] = "Južni Sudan",
        ["ST"] = "Sao Tome i Prinsipe",
        ["SZ"] = "Esvatini",
        ["TD"] = "Čad",
        ["TG"] = "Togo",
        ["TN"] = "Tunis",
        ["TZ"] = "Tanzanija",
        ["UG"] = "Uganda",
        ["ZA"] = "Južnoafrička Republika",
        ["ZM"] = "Zambija",
        ["ZW"] = "Zimbabve",

        // Australia & Oceania
        ["AU"] = "Australija",
        ["FJ"] = "Fidži",
        ["FM"] = "Mikronezija",
        ["GU"] = "Guam",
        ["KI"] = "Kiribati",
        ["MH"] = "Maršalska Ostrva",
        ["NC"] = "Nova Kaledonija",
        ["NZ"] = "Novi Zeland",
        ["PF"] = "Francuska Polinezija",
        ["PG"] = "Papua Nova Gvineja",
        ["PW"] = "Palau",
        ["SB"] = "Solomonska Ostrva",
        ["TO"] = "Tonga",
        ["TV"] = "Tuvalu",
        ["VU"] = "Vanuatu",
        ["WS"] = "Samoa"
    };

    private static readonly Dictionary<string, string> CroatianCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Srbija", ["HR"] = "Hrvatska", ["BA"] = "Bosna i Hercegovina",
        ["ME"] = "Crna Gora", ["SI"] = "Slovenija", ["MK"] = "Sjeverna Makedonija",
        ["DE"] = "Njemačka", ["US"] = "Sjedinjene Američke Države", ["GB"] = "Ujedinjeno Kraljevstvo",
        ["FR"] = "Francuska", ["IT"] = "Italija", ["ES"] = "Španjolska", ["PT"] = "Portugal",
        ["AT"] = "Austrija", ["CH"] = "Švicarska", ["NL"] = "Nizozemska", ["BE"] = "Belgija",
        ["SE"] = "Švedska", ["NO"] = "Norveška", ["DK"] = "Danska", ["FI"] = "Finska",
        ["RU"] = "Rusija", ["UA"] = "Ukrajina", ["PL"] = "Poljska", ["CZ"] = "Češka",
        ["SK"] = "Slovačka", ["HU"] = "Mađarska", ["RO"] = "Rumunjska", ["BG"] = "Bugarska",
        ["GR"] = "Grčka", ["TR"] = "Turska", ["AU"] = "Australija", ["NZ"] = "Novi Zeland",
        ["CA"] = "Kanada", ["BR"] = "Brazil", ["AR"] = "Argentina", ["JP"] = "Japan", ["CN"] = "Kina"
    };

    private static readonly Dictionary<string, string> EnglishCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Serbia", ["HR"] = "Croatia", ["BA"] = "Bosnia and Herzegovina",
        ["ME"] = "Montenegro", ["SI"] = "Slovenia", ["MK"] = "North Macedonia",
        ["US"] = "United States", ["GB"] = "United Kingdom", ["UK"] = "United Kingdom",
        ["DE"] = "Germany", ["FR"] = "France", ["IT"] = "Italy", ["ES"] = "Spain",
        ["RU"] = "Russia", ["AT"] = "Austria", ["CH"] = "Switzerland", ["NL"] = "Netherlands",
        ["BE"] = "Belgium", ["SE"] = "Sweden", ["NO"] = "Norway", ["DK"] = "Denmark",
        ["FI"] = "Finland", ["PL"] = "Poland", ["CZ"] = "Czechia", ["SK"] = "Slovakia",
        ["HU"] = "Hungary", ["RO"] = "Romania", ["BG"] = "Bulgaria", ["GR"] = "Greece",
        ["TR"] = "Turkey", ["UA"] = "Ukraine", ["AU"] = "Australia", ["NZ"] = "New Zealand",
        ["CA"] = "Canada", ["MX"] = "Mexico", ["BR"] = "Brazil", ["AR"] = "Argentina",
        ["JP"] = "Japan", ["CN"] = "China", ["KR"] = "South Korea", ["IN"] = "India"
    };

    private static readonly Dictionary<string, string> GermanCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Serbien", ["HR"] = "Kroatien", ["BA"] = "Bosnien und Herzegowina",
        ["ME"] = "Montenegro", ["SI"] = "Slowenien", ["MK"] = "Nordmazedonien",
        ["DE"] = "Deutschland", ["AT"] = "Österreich", ["CH"] = "Schweiz",
        ["US"] = "Vereinigte Staaten", ["GB"] = "Vereinigtes Königreich", ["FR"] = "Frankreich",
        ["IT"] = "Italien", ["ES"] = "Spanien", ["RU"] = "Russland", ["NL"] = "Niederlande",
        ["PL"] = "Polen", ["CZ"] = "Tschechien", ["HU"] = "Ungarn", ["GR"] = "Griechenland",
        ["TR"] = "Türkei", ["RO"] = "Rumänien", ["BG"] = "Bulgarien", ["SE"] = "Schweden",
        ["NO"] = "Norwegen", ["DK"] = "Dänemark", ["AU"] = "Australien", ["CA"] = "Kanada",
        ["BR"] = "Brasilien", ["JP"] = "Japan", ["CN"] = "China"
    };

    private static readonly Dictionary<string, string> FrenchCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Serbie", ["HR"] = "Croatie", ["BA"] = "Bosnie-Herzégovine",
        ["ME"] = "Monténégro", ["SI"] = "Slovénie", ["MK"] = "Macédoine du Nord",
        ["FR"] = "France", ["DE"] = "Allemagne", ["US"] = "États-Unis",
        ["GB"] = "Royaume-Uni", ["IT"] = "Italie", ["ES"] = "Espagne", ["RU"] = "Russie",
        ["AT"] = "Autriche", ["CH"] = "Suisse", ["BE"] = "Belgique", ["NL"] = "Pays-Bas",
        ["PL"] = "Pologne", ["GR"] = "Grèce", ["TR"] = "Turquie", ["RO"] = "Roumanie",
        ["BG"] = "Bulgarie", ["SE"] = "Suède", ["NO"] = "Norvège", ["DK"] = "Danemark",
        ["AU"] = "Australie", ["CA"] = "Canada", ["BR"] = "Brésil", ["JP"] = "Japon", ["CN"] = "Chine"
    };

    private static readonly Dictionary<string, string> RussianCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Сербия", ["HR"] = "Хорватия", ["BA"] = "Босния и Герцеговина",
        ["ME"] = "Черногория", ["SI"] = "Словения", ["MK"] = "Северная Македония",
        ["RU"] = "Россия", ["US"] = "США", ["GB"] = "Великобритания", ["DE"] = "Германия",
        ["FR"] = "Франция", ["IT"] = "Италия", ["ES"] = "Испания", ["AT"] = "Австрия",
        ["CH"] = "Швейцария", ["NL"] = "Нидерланды", ["BE"] = "Бельгия", ["PL"] = "Польша",
        ["CZ"] = "Чехия", ["SK"] = "Словакия", ["HU"] = "Венгрия", ["RO"] = "Румыния",
        ["BG"] = "Болгария", ["GR"] = "Греция", ["TR"] = "Турция", ["UA"] = "Украина",
        ["BY"] = "Беларусь", ["SE"] = "Швеция", ["NO"] = "Норвегия", ["DK"] = "Дания",
        ["FI"] = "Финляндия", ["AU"] = "Австралия", ["CA"] = "Канада", ["BR"] = "Бразилия",
        ["AR"] = "Аргентина", ["JP"] = "Япония", ["CN"] = "Китай", ["IN"] = "Индия"
    };

    private static readonly Dictionary<string, string> SpanishCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Serbia", ["HR"] = "Croacia", ["BA"] = "Bosnia y Herzegovina",
        ["ME"] = "Montenegro", ["SI"] = "Eslovenia", ["MK"] = "Macedonia del Norte",
        ["ES"] = "España", ["US"] = "Estados Unidos", ["GB"] = "Reino Unido", ["DE"] = "Alemania",
        ["FR"] = "Francia", ["IT"] = "Italia", ["RU"] = "Rusia", ["AT"] = "Austria",
        ["CH"] = "Suiza", ["NL"] = "Países Bajos", ["BE"] = "Bélgica", ["PL"] = "Polonia",
        ["CZ"] = "Chequia", ["SK"] = "Eslovaquia", ["HU"] = "Hungría", ["RO"] = "Rumania",
        ["BG"] = "Bulgaria", ["GR"] = "Grecia", ["TR"] = "Turquía", ["UA"] = "Ucrania",
        ["SE"] = "Suecia", ["NO"] = "Noruega", ["DK"] = "Dinamarca", ["FI"] = "Finlandia",
        ["PT"] = "Portugal", ["IE"] = "Irlanda", ["AU"] = "Australia", ["NZ"] = "Nueva Zelanda",
        ["CA"] = "Canadá", ["MX"] = "México", ["BR"] = "Brasil", ["AR"] = "Argentina",
        ["JP"] = "Japón", ["CN"] = "China", ["KR"] = "Corea del Sur", ["IN"] = "India",
        ["EG"] = "Egipto", ["SA"] = "Arabia Saudita", ["AE"] = "Emiratos Árabes Unidos", ["ZA"] = "Sudáfrica"
    };

    private static readonly Dictionary<string, string> ItalianCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Serbia", ["HR"] = "Croazia", ["BA"] = "Bosnia ed Erzegovina",
        ["ME"] = "Montenegro", ["SI"] = "Slovenia", ["MK"] = "Macedonia del Nord",
        ["IT"] = "Italia", ["US"] = "Stati Uniti", ["GB"] = "Regno Unito", ["DE"] = "Germania",
        ["FR"] = "Francia", ["ES"] = "Spagna", ["RU"] = "Russia", ["AT"] = "Austria",
        ["CH"] = "Svizzera", ["NL"] = "Paesi Bassi", ["BE"] = "Belgio", ["PL"] = "Polonia",
        ["CZ"] = "Cechia", ["SK"] = "Slovacchia", ["HU"] = "Ungheria", ["RO"] = "Romania",
        ["BG"] = "Bulgaria", ["GR"] = "Grecia", ["TR"] = "Turchia", ["UA"] = "Ucraina",
        ["SE"] = "Svezia", ["NO"] = "Norvegia", ["DK"] = "Danimarca", ["FI"] = "Finlandia",
        ["PT"] = "Portogallo", ["IE"] = "Irlanda", ["AU"] = "Australia", ["NZ"] = "Nuova Zelanda",
        ["CA"] = "Canada", ["MX"] = "Messico", ["BR"] = "Brasile", ["AR"] = "Argentina",
        ["JP"] = "Giappone", ["CN"] = "Cina", ["KR"] = "Corea del Sud", ["IN"] = "India",
        ["EG"] = "Egitto", ["SA"] = "Arabia Saudita", ["AE"] = "Emirati Arabi Uniti", ["ZA"] = "Sudafrica"
    };

    private static readonly Dictionary<string, string> SlovenianCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Srbija", ["HR"] = "Hrvaška", ["BA"] = "Bosna in Hercegovina",
        ["ME"] = "Črna gora", ["SI"] = "Slovenija", ["MK"] = "Severna Makedonija",
        ["US"] = "Združene države Amerike", ["GB"] = "Združeno kraljestvo", ["DE"] = "Nemčija",
        ["FR"] = "Francija", ["IT"] = "Italija", ["ES"] = "Španija", ["RU"] = "Rusija",
        ["AT"] = "Avstrija", ["CH"] = "Švica", ["NL"] = "Nizozemska", ["BE"] = "Belgija",
        ["PL"] = "Poljska", ["CZ"] = "Češka", ["SK"] = "Slovaška", ["HU"] = "Madžarska",
        ["RO"] = "Romunija", ["BG"] = "Bolgarija", ["GR"] = "Grčija", ["TR"] = "Turčija",
        ["UA"] = "Ukrajina", ["SE"] = "Švedska", ["NO"] = "Norveška", ["DK"] = "Danska",
        ["FI"] = "Finska", ["PT"] = "Portugalska", ["IE"] = "Irska", ["AU"] = "Avstralija",
        ["NZ"] = "Nova Zelandija", ["CA"] = "Kanada", ["MX"] = "Mehika", ["BR"] = "Brazilija",
        ["AR"] = "Argentina", ["JP"] = "Japonska", ["CN"] = "Kitajska", ["KR"] = "Južna Koreja", ["IN"] = "Indija"
    };

    private static readonly Dictionary<string, string> MacedonianCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Србија", ["HR"] = "Хрватска", ["BA"] = "Босна и Херцеговина",
        ["ME"] = "Црна Гора", ["SI"] = "Словенија", ["MK"] = "Северна Македонија",
        ["US"] = "Соединети Американски Држави", ["GB"] = "Обединето Кралство", ["DE"] = "Германија",
        ["FR"] = "Франција", ["IT"] = "Италија", ["ES"] = "Шпанија", ["RU"] = "Русија",
        ["AT"] = "Австрија", ["CH"] = "Швајцарија", ["NL"] = "Холандија", ["BE"] = "Белгија",
        ["PL"] = "Полска", ["CZ"] = "Чешка", ["SK"] = "Словачка", ["HU"] = "Унгарија",
        ["RO"] = "Романија", ["BG"] = "Бугарија", ["GR"] = "Грција", ["TR"] = "Турција",
        ["UA"] = "Украина", ["SE"] = "Шведска", ["NO"] = "Норвешка", ["DK"] = "Данска",
        ["FI"] = "Финска", ["PT"] = "Португалија", ["IE"] = "Ирска", ["AU"] = "Австралија",
        ["NZ"] = "Нов Зеланд", ["CA"] = "Канада", ["MX"] = "Мексико", ["BR"] = "Бразил",
        ["AR"] = "Аргентина", ["JP"] = "Јапонија", ["CN"] = "Кина", ["KR"] = "Јужна Кореја", ["IN"] = "Индија"
    };

    private static readonly Dictionary<string, string> ChineseSimplifiedCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "塞尔维亚", ["HR"] = "克罗地亚", ["BA"] = "波斯尼亚和黑塞哥维那",
        ["ME"] = "黑山", ["SI"] = "斯洛文尼亚", ["MK"] = "北马其顿",
        ["CN"] = "中国", ["US"] = "美国", ["GB"] = "英国", ["DE"] = "德国",
        ["FR"] = "法国", ["IT"] = "意大利", ["ES"] = "西班牙", ["RU"] = "俄罗斯",
        ["AT"] = "奥地利", ["CH"] = "瑞士", ["NL"] = "荷兰", ["BE"] = "比利时",
        ["PL"] = "波兰", ["CZ"] = "捷克", ["SK"] = "斯洛伐克", ["HU"] = "匈牙利",
        ["RO"] = "罗马尼亚", ["BG"] = "保加利亚", ["GR"] = "希腊", ["TR"] = "土耳其",
        ["UA"] = "乌克兰", ["SE"] = "瑞典", ["NO"] = "挪威", ["DK"] = "丹麦",
        ["FI"] = "芬兰", ["PT"] = "葡萄牙", ["IE"] = "爱尔兰", ["AU"] = "澳大利亚",
        ["NZ"] = "新西兰", ["CA"] = "加拿大", ["MX"] = "墨西哥", ["BR"] = "巴西",
        ["AR"] = "阿根廷", ["JP"] = "日本", ["KR"] = "韩国", ["IN"] = "印度",
        ["EG"] = "埃及", ["SA"] = "沙特阿拉伯", ["AE"] = "阿联酋", ["ZA"] = "南非",
        ["HK"] = "中国香港", ["TW"] = "中国台湾", ["SG"] = "新加坡"
    };

    private static readonly Dictionary<string, string> ArabicCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "صربيا", ["HR"] = "كرواتيا", ["BA"] = "البوسنة والهرسك",
        ["ME"] = "الجبل الأسود", ["SI"] = "سلوفينيا", ["MK"] = "مقدونيا الشمالية",
        ["SA"] = "المملكة العربية السعودية", ["EG"] = "مصر", ["AE"] = "الإمارات العربية المتحدة",
        ["MA"] = "المغرب", ["DZ"] = "الجزائر", ["TN"] = "تونس", ["IQ"] = "العراق",
        ["JO"] = "الأردن", ["LB"] = "لبنان", ["KW"] = "الكويت", ["QA"] = "قطر",
        ["OM"] = "عُمان", ["BH"] = "البحرين", ["SY"] = "سوريا", ["YE"] = "اليمن", ["PS"] = "فلسطين",
        ["US"] = "الولايات المتحدة", ["GB"] = "المملكة المتحدة", ["DE"] = "ألمانيا",
        ["FR"] = "فرنسا", ["IT"] = "إيطاليا", ["ES"] = "إسبانيا", ["RU"] = "روسيا",
        ["AT"] = "النمسا", ["CH"] = "سويسرا", ["NL"] = "هولندا", ["BE"] = "بلجيكا",
        ["PL"] = "بولندا", ["CZ"] = "التشيك", ["SK"] = "سلوفاكيا", ["HU"] = "المجر",
        ["RO"] = "رومانيا", ["BG"] = "بلغاريا", ["GR"] = "اليونان", ["TR"] = "تركيا",
        ["UA"] = "أوكرانيا", ["SE"] = "السويد", ["NO"] = "النرويج", ["DK"] = "الدنمارك",
        ["FI"] = "فنلندا", ["PT"] = "البرتغال", ["IE"] = "أيرلندا", ["AU"] = "أستراليا",
        ["NZ"] = "نيوزيلندا", ["CA"] = "كندا", ["MX"] = "المكسيك", ["BR"] = "البرازيل",
        ["AR"] = "الأرجنتين", ["JP"] = "اليابان", ["CN"] = "الصين", ["KR"] = "كوريا الجنوبية", ["IN"] = "الهند"
    };

    private static readonly Dictionary<string, string> JapaneseCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "セルビア", ["HR"] = "クロアチア", ["BA"] = "ボスニア・ヘルツェゴビナ",
        ["ME"] = "モンテネグロ", ["SI"] = "スロベニア", ["MK"] = "北マケドニア",
        ["JP"] = "日本", ["US"] = "アメリカ合衆国", ["GB"] = "イギリス", ["DE"] = "ドイツ",
        ["FR"] = "フランス", ["IT"] = "イタリア", ["ES"] = "スペイン", ["RU"] = "ロシア",
        ["AT"] = "オーストリア", ["CH"] = "スイス", ["NL"] = "オランダ", ["BE"] = "ベルギー",
        ["PL"] = "ポーランド", ["CZ"] = "チェコ", ["SK"] = "スロバキア", ["HU"] = "ハンガリー",
        ["RO"] = "ルーマニア", ["BG"] = "ブルガリア", ["GR"] = "ギリシャ", ["TR"] = "トルコ",
        ["UA"] = "ウクライナ", ["SE"] = "スウェーデン", ["NO"] = "ノルウェー", ["DK"] = "デンマーク",
        ["FI"] = "フィンランド", ["PT"] = "ポルトガル", ["IE"] = "アイルランド", ["AU"] = "オーストラリア",
        ["NZ"] = "ニュージーランド", ["CA"] = "カナダ", ["MX"] = "メキシコ", ["BR"] = "ブラジル",
        ["AR"] = "アルゼンチン", ["CN"] = "中国", ["KR"] = "韓国", ["IN"] = "インド",
        ["EG"] = "エジプト", ["SA"] = "サウジアラビア", ["AE"] = "アラブ首長国連邦"
    };

    private static readonly Dictionary<string, string> PortugueseCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Sérvia", ["HR"] = "Croácia", ["BA"] = "Bósnia e Herzegovina",
        ["ME"] = "Montenegro", ["SI"] = "Eslovênia", ["MK"] = "Macedônia do Norte",
        ["PT"] = "Portugal", ["BR"] = "Brasil", ["US"] = "Estados Unidos", ["GB"] = "Reino Unido",
        ["DE"] = "Alemanha", ["FR"] = "França", ["IT"] = "Itália", ["ES"] = "Espanha",
        ["RU"] = "Rússia", ["AT"] = "Áustria", ["CH"] = "Suíça", ["NL"] = "Países Baixos",
        ["BE"] = "Bélgica", ["PL"] = "Polônia", ["CZ"] = "Tchéquia", ["SK"] = "Eslováquia",
        ["HU"] = "Hungria", ["RO"] = "Romênia", ["BG"] = "Bulgária", ["GR"] = "Grécia",
        ["TR"] = "Turquia", ["UA"] = "Ucrânia", ["SE"] = "Suécia", ["NO"] = "Noruega",
        ["DK"] = "Dinamarca", ["FI"] = "Finlândia", ["IE"] = "Irlanda", ["AU"] = "Austrália",
        ["NZ"] = "Nova Zelândia", ["CA"] = "Canadá", ["MX"] = "México", ["AR"] = "Argentina",
        ["JP"] = "Japão", ["CN"] = "China", ["KR"] = "Coreia do Sul", ["IN"] = "Índia"
    };

    private static readonly Dictionary<string, string> PolishCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Serbia", ["HR"] = "Chorwacja", ["BA"] = "Bośnia i Hercegowina",
        ["ME"] = "Czarnogóra", ["SI"] = "Słowenia", ["MK"] = "Macedonia Północna",
        ["PL"] = "Polska", ["US"] = "Stany Zjednoczone", ["GB"] = "Wielka Brytania", ["DE"] = "Niemcy",
        ["FR"] = "Francja", ["IT"] = "Włochy", ["ES"] = "Hiszpania", ["RU"] = "Rosja",
        ["AT"] = "Austria", ["CH"] = "Szwajcaria", ["NL"] = "Holandia", ["BE"] = "Belgia",
        ["CZ"] = "Czechy", ["SK"] = "Słowacja", ["HU"] = "Węgry", ["RO"] = "Rumunia",
        ["BG"] = "Bułgaria", ["GR"] = "Grecja", ["TR"] = "Turcja", ["UA"] = "Ukraina",
        ["BY"] = "Białoruś", ["SE"] = "Szwecja", ["NO"] = "Norwegia", ["DK"] = "Dania",
        ["FI"] = "Finlandia", ["PT"] = "Portugalia", ["IE"] = "Irlandia", ["AU"] = "Australia",
        ["NZ"] = "Nowa Zelandia", ["CA"] = "Kanada", ["MX"] = "Meksyk", ["BR"] = "Brazylia",
        ["AR"] = "Argentyna", ["JP"] = "Japonia", ["CN"] = "Chiny", ["KR"] = "Korea Południowa", ["IN"] = "Indie"
    };

    private static readonly Dictionary<string, string> TurkishCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RS"] = "Sırbistan", ["HR"] = "Hırvatistan", ["BA"] = "Bosna-Hersek",
        ["ME"] = "Karadağ", ["SI"] = "Slovenya", ["MK"] = "Kuzey Makedonya",
        ["TR"] = "Türkiye", ["US"] = "Amerika Birleşik Devletleri", ["GB"] = "Birleşik Krallık", ["DE"] = "Almanya",
        ["FR"] = "Fransa", ["IT"] = "İtalya", ["ES"] = "İspanya", ["RU"] = "Rusya",
        ["AT"] = "Avusturya", ["CH"] = "İsviçre", ["NL"] = "Hollanda", ["BE"] = "Belçika",
        ["PL"] = "Polonya", ["CZ"] = "Çekya", ["SK"] = "Slovakya", ["HU"] = "Macaristan",
        ["RO"] = "Romanya", ["BG"] = "Bulgaristan", ["GR"] = "Yunanistan", ["UA"] = "Ukrayna",
        ["SE"] = "İsveç", ["NO"] = "Norveç", ["DK"] = "Danimarka", ["FI"] = "Finlandiya",
        ["PT"] = "Portekiz", ["IE"] = "İrlanda", ["AU"] = "Avustralya", ["NZ"] = "Yeni Zelanda",
        ["CA"] = "Kanada", ["MX"] = "Meksika", ["BR"] = "Brezilya", ["AR"] = "Arjantin",
        ["JP"] = "Japonya", ["CN"] = "Çin", ["KR"] = "Güney Kore", ["IN"] = "Hindistan",
        ["AZ"] = "Azerbaycan", ["EG"] = "Mısır", ["SA"] = "Suudi Arabistan"
    };

    private static readonly Dictionary<string, string> RawCountryNameToCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["serbia"] = "RS", ["republic of serbia"] = "RS", ["srbija"] = "RS",
        ["croatia"] = "HR", ["hrvatska"] = "HR",
        ["bosnia and herzegovina"] = "BA", ["bosnia & herzegovina"] = "BA", ["bosna i hercegovina"] = "BA",
        ["montenegro"] = "ME", ["crna gora"] = "ME",
        ["slovenia"] = "SI", ["slovenija"] = "SI",
        ["north macedonia"] = "MK", ["macedonia"] = "MK", ["republic of north macedonia"] = "MK",
        ["the former yugoslav republic of macedonia"] = "MK", ["severna makedonija"] = "MK",
        ["the united states of america"] = "US", ["united states of america"] = "US", ["united states"] = "US",
        ["the united kingdom"] = "GB", ["united kingdom"] = "GB", ["great britain"] = "GB",
        ["the russian federation"] = "RU", ["russian federation"] = "RU", ["russia"] = "RU",
        ["the netherlands"] = "NL", ["netherlands"] = "NL",
        ["germany"] = "DE", ["france"] = "FR", ["italy"] = "IT", ["spain"] = "ES",
        ["austria"] = "AT", ["switzerland"] = "CH", ["greece"] = "GR", ["hungary"] = "HU",
        ["romania"] = "RO", ["bulgaria"] = "BG", ["albania"] = "AL", ["turkey"] = "TR",
        ["poland"] = "PL", ["czechia"] = "CZ", ["czech republic"] = "CZ", ["slovakia"] = "SK",
        ["sweden"] = "SE", ["norway"] = "NO", ["denmark"] = "DK", ["finland"] = "FI",
        ["ireland"] = "IE", ["portugal"] = "PT", ["ukraine"] = "UA", ["belarus"] = "BY",
        ["canada"] = "CA", ["mexico"] = "MX", ["brazil"] = "BR", ["argentina"] = "AR",
        ["australia"] = "AU", ["new zealand"] = "NZ", ["japan"] = "JP", ["china"] = "CN"
    };

    // Known cities in Serbia and former Yugoslavia (CanonicalDisplayName, MatchAliases)
    private static readonly (string CountryCode, string CanonicalName, string[] Aliases)[] ExYuCities =
    [
        // Serbia
        ("RS", "Beograd", ["beograd", "belgrade", "bgd", "zemun", "novi beograd", "obrenovac", "mladenovac", "lazarevac"]),
        ("RS", "Novi Sad", ["novi sad", "novisad", "petrovaradin"]),
        ("RS", "Niš", ["nis", "niš"]),
        ("RS", "Kragujevac", ["kragujevac"]),
        ("RS", "Užice", ["uzice", "užice", "zlatibor", "sevojno"]),
        ("RS", "Bajina Bašta", ["bajina basta", "bajina bašta", "bajinabasta"]),
        ("RS", "Čačak", ["cacak", "čačak"]),
        ("RS", "Valjevo", ["valjevo"]),
        ("RS", "Šabac", ["sabac", "šabac"]),
        ("RS", "Kraljevo", ["kraljevo", "vrnjacka banja", "vrnjačka banja"]),
        ("RS", "Novi Pazar", ["novi pazar", "novipazar"]),
        ("RS", "Zrenjanin", ["zrenjanin"]),
        ("RS", "Subotica", ["subotica"]),
        ("RS", "Pančevo", ["pancevo", "pančevo"]),
        ("RS", "Sombor", ["sombor"]),
        ("RS", "Leskovac", ["leskovac"]),
        ("RS", "Vranje", ["vranje"]),
        ("RS", "Smederevo", ["smederevo"]),
        ("RS", "Kruševac", ["krusevac", "kruševac"]),
        ("RS", "Jagodina", ["jagodina"]),
        ("RS", "Požarevac", ["pozarevac", "požarevac"]),
        ("RS", "Pirot", ["pirot"]),
        ("RS", "Zaječar", ["zajecar", "zaječar"]),
        ("RS", "Bor", ["radio bor", "bor, serbia", "bor, srbija"]),
        ("RS", "Prokuplje", ["prokuplje"]),
        ("RS", "Loznica", ["loznica"]),
        ("RS", "Sremska Mitrovica", ["sremska mitrovica"]),
        ("RS", "Vršac", ["vrsac", "vršac"]),
        ("RS", "Kikinda", ["kikinda"]),
        ("RS", "Ruma", ["ruma"]),
        ("RS", "Paraćin", ["paracin", "paraćin"]),
        ("RS", "Ćuprija", ["cuprija", "ćuprija"]),
        ("RS", "Aranđelovac", ["arandjelovac", "aranđelovac"]),
        ("RS", "Gornji Milanovac", ["gornji milanovac"]),
        ("RS", "Požega", ["pozega", "požega"]),
        ("RS", "Ivanjica", ["ivanjica"]),
        ("RS", "Arilje", ["arilje"]),
        ("RS", "Prijepolje", ["prijepolje"]),
        ("RS", "Priboj", ["priboj"]),
        ("RS", "Sjenica", ["sjenica"]),
        ("RS", "Tutin", ["tutin"]),
        ("RS", "Raška", ["raska", "raška"]),
        ("RS", "Negotin", ["negotin"]),
        ("RS", "Knjaževac", ["knjazevac", "knjaževac"]),
        ("RS", "Sokobanja", ["sokobanja", "soko banja"]),
        ("RS", "Aleksinac", ["aleksinac"]),
        ("RS", "Inđija", ["indjija", "inđija"]),
        ("RS", "Stara Pazova", ["stara pazova", "nova pazova"]),
        ("RS", "Bačka Palanka", ["backa palanka", "bačka palanka"]),
        ("RS", "Bačka Topola", ["backa topola", "bačka topola"]),
        ("RS", "Vrbas", ["vrbas"]),
        ("RS", "Bečej", ["becej", "bečej"]),
        ("RS", "Senta", ["senta"]),
        ("RS", "Apatin", ["apatin"]),
        ("RS", "Kula", ["radio kula", "klik fm kula", "kula, serbia", "kula, srbija", "opstina kula", "opština kula"]),
        ("RS", "Smederevska Palanka", ["smederevska palanka"]),
        ("RS", "Velika Plana", ["velika plana"]),
        ("RS", "Trstenik", ["trstenik"]),
        ("RS", "Kosovska Mitrovica", ["kosovska mitrovica", "mitrovica"]),
        ("RS", "Priština", ["pristina", "priština"]),

        // Croatia
        ("HR", "Zagreb", ["zagreb"]),
        ("HR", "Split", ["split"]),
        ("HR", "Rijeka", ["rijeka"]),
        ("HR", "Osijek", ["osijek"]),
        ("HR", "Zadar", ["zadar"]),
        ("HR", "Pula", ["pula"]),
        ("HR", "Dubrovnik", ["dubrovnik"]),
        ("HR", "Slavonski Brod", ["slavonski brod"]),
        ("HR", "Karlovac", ["karlovac"]),
        ("HR", "Varaždin", ["varazdin", "varaždin"]),
        ("HR", "Šibenik", ["sibenik", "šibenik"]),
        ("HR", "Sisak", ["sisak"]),
        ("HR", "Vukovar", ["vukovar"]),
        ("HR", "Vinkovci", ["vinkovci"]),
        ("HR", "Bjelovar", ["bjelovar"]),
        ("HR", "Koprivnica", ["koprivnica"]),
        ("HR", "Čakovec", ["cakovec", "čakovec"]),
        ("HR", "Knin", ["knin"]),
        ("HR", "Križevci", ["krizevci", "križevci", "prigorski"]),
        ("HR", "Đakovo", ["djakovo", "đakovo"]),
        ("HR", "Virovitica", ["virovitica"]),
        ("HR", "Požega", ["pozega", "požega"]),
        ("HR", "Makarska", ["makarska"]),
        ("HR", "Gospić", ["gospic", "gospić"]),

        // Bosnia and Herzegovina
        ("BA", "Sarajevo", ["sarajevo"]),
        ("BA", "Banja Luka", ["banja luka", "banjaluka"]),
        ("BA", "Tuzla", ["tuzla"]),
        ("BA", "Zenica", ["zenica"]),
        ("BA", "Mostar", ["mostar"]),
        ("BA", "Bijeljina", ["bijeljina"]),
        ("BA", "Brčko", ["brcko", "brčko"]),
        ("BA", "Prijedor", ["prijedor"]),
        ("BA", "Doboj", ["doboj"]),
        ("BA", "Bihać", ["bihac", "bihać"]),
        ("BA", "Trebinje", ["trebinje"]),
        ("BA", "Travnik", ["travnik"]),
        ("BA", "Goražde", ["gorazde", "goražde"]),
        ("BA", "Gradiška", ["gradiska", "gradiška"]),
        ("BA", "Zvornik", ["zvornik"]),
        ("BA", "Foča", ["foca", "foča"]),
        ("BA", "Tešanj", ["tesanj", "tešanj", "jelah"]),
        ("BA", "Velika Kladuša", ["velika kladusa", "velika kladuša"]),
        ("BA", "Zavidovići", ["zavidovici", "zavidovići"]),
        ("BA", "Bugojno", ["bugojno"]),
        ("BA", "Cazin", ["cazin"]),
        ("BA", "Gračanica", ["gracanica", "gračanica"]),
        ("BA", "Gradačac", ["gradacac", "gradačac"]),
        ("BA", "Visoko", ["visoko"]),
        ("BA", "Konjic", ["konjic"]),
        ("BA", "Livno", ["livno"]),
        ("BA", "Široki Brijeg", ["siroki brijeg", "široki brijeg"]),
        ("BA", "Kiseljak", ["kiseljak"]),
        ("BA", "Vitez", ["vitez"]),
        ("BA", "Jajce", ["jajce"]),
        ("BA", "Srebrenik", ["srebrenik"]),
        ("BA", "Lukavac", ["lukavac"]),
        ("BA", "Živinice", ["zivinice", "živinice"]),
        ("BA", "Prnjavor", ["prnjavor"]),
        ("BA", "Derventa", ["derventa"]),
        ("BA", "Modriča", ["modrica", "modriča"]),
        ("BA", "Teslić", ["teslic", "teslić"]),
        ("BA", "Pale", ["pale, bosnia", "radio pale"]),
        ("BA", "Orašje", ["orasje", "orašje"]),
        ("BA", "Sanski Most", ["sanski most"]),
        ("BA", "Kakanj", ["kakanj"]),
        ("BA", "Gornji Vakuf", ["gornji vakuf", "uskoplje"]),

        // Montenegro
        ("ME", "Podgorica", ["podgorica"]),
        ("ME", "Nikšić", ["niksic", "nikšić"]),
        ("ME", "Bar", ["radio bar", "bar, montenegro"]),
        ("ME", "Budva", ["budva"]),
        ("ME", "Herceg Novi", ["herceg novi"]),
        ("ME", "Kotor", ["kotor"]),
        ("ME", "Tivat", ["tivat"]),
        ("ME", "Cetinje", ["cetinje"]),
        ("ME", "Bijelo Polje", ["bijelo polje"]),
        ("ME", "Pljevlja", ["pljevlja"]),
        ("ME", "Berane", ["berane"]),
        ("ME", "Ulcinj", ["ulcinj"]),
        ("ME", "Rožaje", ["rozaje", "rožaje"]),
        ("ME", "Danilovgrad", ["danilovgrad"]),

        // Slovenia
        ("SI", "Ljubljana", ["ljubljana"]),
        ("SI", "Maribor", ["maribor"]),
        ("SI", "Celje", ["celje"]),
        ("SI", "Kranj", ["kranj"]),
        ("SI", "Koper", ["koper"]),
        ("SI", "Velenje", ["velenje"]),
        ("SI", "Novo Mesto", ["novo mesto"]),
        ("SI", "Nova Gorica", ["nova gorica"]),
        ("SI", "Murska Sobota", ["murska sobota"]),
        ("SI", "Ptuj", ["ptuj"]),

        // North Macedonia
        ("MK", "Skoplje", ["skopje", "skoplje", "скопје"]),
        ("MK", "Bitolj", ["bitola", "bitolj", "битола"]),
        ("MK", "Kumanovo", ["kumanovo", "куманово"]),
        ("MK", "Prilep", ["prilep", "прилеп"]),
        ("MK", "Tetovo", ["tetovo", "тетово"]),
        ("MK", "Ohrid", ["ohrid", "охрид"]),
        ("MK", "Veles", ["veles", "велес"]),
        ("MK", "Štip", ["stip", "štip", "штип"]),
        ("MK", "Strumica", ["strumica", "струмица"]),
        ("MK", "Gostivar", ["gostivar", "гостивар"]),
        ("MK", "Kavadarci", ["kavadarci", "кавадарци"])
    ];

    // Major cities for priority global countries (DE, AT, CH, FR, IT, GB, US, CA, AU)
    private static readonly (string CountryCode, string CanonicalName, string[] Aliases)[] MajorWorldCities =
    [
        // Germany
        ("DE", "Berlin", ["berlin"]),
        ("DE", "München", ["munich", "munchen", "münchen"]),
        ("DE", "Hamburg", ["hamburg"]),
        ("DE", "Frankfurt", ["frankfurt"]),
        ("DE", "Köln", ["cologne", "koln", "köln"]),
        ("DE", "Stuttgart", ["stuttgart"]),
        ("DE", "Düsseldorf", ["dusseldorf", "düsseldorf"]),
        ("DE", "Leipzig", ["leipzig"]),
        ("DE", "Dresden", ["dresden"]),
        ("DE", "Nürnberg", ["nuremberg", "nurnberg", "nürnberg"]),
        // Austria
        ("AT", "Wien", ["vienna", "wien", "bec", "beč"]),
        ("AT", "Graz", ["graz"]),
        ("AT", "Linz", ["linz"]),
        ("AT", "Salzburg", ["salzburg"]),
        ("AT", "Innsbruck", ["innsbruck"]),
        // Switzerland
        ("CH", "Zürich", ["zurich", "zürich"]),
        ("CH", "Genève", ["geneva", "geneve", "genève"]),
        ("CH", "Basel", ["basel"]),
        ("CH", "Bern", ["bern", "berne"]),
        ("CH", "Lausanne", ["lausanne"]),
        // France
        ("FR", "Paris", ["paris", "pariz"]),
        ("FR", "Lyon", ["lyon"]),
        ("FR", "Marseille", ["marseille"]),
        ("FR", "Toulouse", ["toulouse"]),
        ("FR", "Nice", ["nice"]),
        ("FR", "Bordeaux", ["bordeaux"]),
        ("FR", "Strasbourg", ["strasbourg"]),
        // Italy
        ("IT", "Roma", ["rome", "roma", "rim"]),
        ("IT", "Milano", ["milan", "milano"]),
        ("IT", "Napoli", ["naples", "napoli"]),
        ("IT", "Torino", ["turin", "torino"]),
        ("IT", "Firenze", ["florence", "firenze"]),
        ("IT", "Bologna", ["bologna"]),
        ("IT", "Venezia", ["venice", "venezia"]),
        // United Kingdom
        ("GB", "London", ["london"]),
        ("GB", "Manchester", ["manchester"]),
        ("GB", "Birmingham", ["birmingham"]),
        ("GB", "Liverpool", ["liverpool"]),
        ("GB", "Glasgow", ["glasgow"]),
        ("GB", "Edinburgh", ["edinburgh"]),
        ("GB", "Belfast", ["belfast"]),
        ("GB", "Cardiff", ["cardiff"]),
        // United States
        ("US", "New York", ["new york", "nyc", "manhattan", "brooklyn"]),
        ("US", "Los Angeles", ["los angeles"]),
        ("US", "Chicago", ["chicago"]),
        ("US", "Miami", ["miami"]),
        ("US", "Houston", ["houston"]),
        ("US", "Dallas", ["dallas"]),
        ("US", "San Francisco", ["san francisco"]),
        ("US", "Boston", ["boston"]),
        ("US", "Seattle", ["seattle"]),
        ("US", "Washington", ["washington dc", "washington"]),
        ("US", "Atlanta", ["atlanta"]),
        ("US", "Las Vegas", ["las vegas"]),
        // Canada
        ("CA", "Toronto", ["toronto"]),
        ("CA", "Montréal", ["montreal", "montréal"]),
        ("CA", "Vancouver", ["vancouver"]),
        ("CA", "Ottawa", ["ottawa"]),
        ("CA", "Calgary", ["calgary"]),
        ("CA", "Edmonton", ["edmonton"]),
        // Australia
        ("AU", "Sydney", ["sydney"]),
        ("AU", "Melbourne", ["melbourne"]),
        ("AU", "Brisbane", ["brisbane"]),
        ("AU", "Perth", ["perth"]),
        ("AU", "Adelaide", ["adelaide"]),
        ("AU", "Canberra", ["canberra"])
    ];

    public static string NormalizeCountryCode(string? countryCode, string? rawCountry = null)
    {
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var code = countryCode.Trim().ToUpperInvariant();
            if (code == "UK") return "GB";
            if (code.Length == 2) return code;
        }

        if (!string.IsNullOrWhiteSpace(rawCountry))
        {
            var cleaned = rawCountry.Trim();
            if (RawCountryNameToCode.TryGetValue(cleaned, out var mapped))
                return mapped;
        }

        return string.Empty;
    }

    public static string GetLocalizedCountryName(string? countryCode, string? rawCountry, string? languageCode = null)
    {
        var lang = string.IsNullOrWhiteSpace(languageCode)
            ? (LocalizationService.Instance?.CurrentLanguageCode ?? "sr-Latn")
            : languageCode;

        var code = NormalizeCountryCode(countryCode, rawCountry);

        if (!string.IsNullOrEmpty(code))
        {
            if (lang.Equals("sr-Cyrl", StringComparison.OrdinalIgnoreCase))
            {
                if (SerbianLatinCountries.TryGetValue(code, out var srLatn))
                    return TransliterateLatinToSerbianCyrillic(srLatn);
                var fallback = ResolveRegionEnglishName(code) ?? rawCountry ?? code;
                return TransliterateLatinToSerbianCyrillic(fallback);
            }

            if (lang.Equals("sr-Latn", StringComparison.OrdinalIgnoreCase))
            {
                if (SerbianLatinCountries.TryGetValue(code, out var srLatn))
                    return srLatn;
            }
            else if (lang.Equals("hr", StringComparison.OrdinalIgnoreCase))
            {
                if (CroatianCountries.TryGetValue(code, out var hr)) return hr;
                if (SerbianLatinCountries.TryGetValue(code, out var srFallback)) return srFallback;
            }
            else if (lang.Equals("bs", StringComparison.OrdinalIgnoreCase))
            {
                if (code == "MK") return "Sjeverna Makedonija";
                if (code == "DE") return "Njemačka";
                if (SerbianLatinCountries.TryGetValue(code, out var srFallback)) return srFallback;
            }
            else if (lang.Equals("de", StringComparison.OrdinalIgnoreCase))
            {
                if (GermanCountries.TryGetValue(code, out var de)) return de;
            }
            else if (lang.Equals("fr", StringComparison.OrdinalIgnoreCase))
            {
                if (FrenchCountries.TryGetValue(code, out var fr)) return fr;
            }
            else if (lang.Equals("ru", StringComparison.OrdinalIgnoreCase))
            {
                if (RussianCountries.TryGetValue(code, out var ru)) return ru;
            }
            else if (lang.Equals("es", StringComparison.OrdinalIgnoreCase))
            {
                if (SpanishCountries.TryGetValue(code, out var es)) return es;
            }
            else if (lang.Equals("it", StringComparison.OrdinalIgnoreCase))
            {
                if (ItalianCountries.TryGetValue(code, out var it)) return it;
            }
            else if (lang.Equals("sl", StringComparison.OrdinalIgnoreCase))
            {
                if (SlovenianCountries.TryGetValue(code, out var sl)) return sl;
            }
            else if (lang.Equals("mk", StringComparison.OrdinalIgnoreCase))
            {
                if (MacedonianCountries.TryGetValue(code, out var mk)) return mk;
            }
            else if (lang.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) || lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                if (ChineseSimplifiedCountries.TryGetValue(code, out var zh)) return zh;
            }
            else if (lang.Equals("ar", StringComparison.OrdinalIgnoreCase))
            {
                if (ArabicCountries.TryGetValue(code, out var ar)) return ar;
            }
            else if (lang.Equals("ja", StringComparison.OrdinalIgnoreCase))
            {
                if (JapaneseCountries.TryGetValue(code, out var ja)) return ja;
            }
            else if (lang.Equals("pt", StringComparison.OrdinalIgnoreCase))
            {
                if (PortugueseCountries.TryGetValue(code, out var pt)) return pt;
            }
            else if (lang.Equals("pl", StringComparison.OrdinalIgnoreCase))
            {
                if (PolishCountries.TryGetValue(code, out var pl)) return pl;
            }
            else if (lang.Equals("tr", StringComparison.OrdinalIgnoreCase))
            {
                if (TurkishCountries.TryGetValue(code, out var tr)) return tr;
            }
            else if (lang.Equals("en", StringComparison.OrdinalIgnoreCase))
            {
                if (EnglishCountries.TryGetValue(code, out var en)) return en;
                var regionEn = ResolveRegionEnglishName(code);
                if (!string.IsNullOrWhiteSpace(regionEn)) return regionEn;
            }

            var regionFallback = ResolveRegionEnglishName(code);
            if (!string.IsNullOrWhiteSpace(regionFallback))
                return regionFallback;
        }

        if (!string.IsNullOrWhiteSpace(rawCountry))
        {
            var trimmed = rawCountry.Trim();
            if (lang.Equals("sr-Cyrl", StringComparison.OrdinalIgnoreCase))
                return TransliterateLatinToSerbianCyrillic(trimmed);
            return trimmed;
        }

        return string.Empty;
    }

    public static string GetLocalizedCityName(string? city, string? languageCode = null)
    {
        if (string.IsNullOrWhiteSpace(city)) return string.Empty;
        var lang = string.IsNullOrWhiteSpace(languageCode)
            ? (LocalizationService.Instance?.CurrentLanguageCode ?? "sr-Latn")
            : languageCode;

        var trimmed = city.Trim();
        if (lang.Equals("sr-Cyrl", StringComparison.OrdinalIgnoreCase))
        {
            // Only transliterate known Ex-Yu/Serbian cities or already-Latin regional city names
            foreach (var entry in ExYuCities)
            {
                if (entry.CanonicalName.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                    return TransliterateLatinToSerbianCyrillic(entry.CanonicalName);
            }
        }
        return trimmed;
    }

    /// <summary>
    /// Returns ISO country codes whose localized name (in any supported language or search script)
    /// matches the given search token.
    /// </summary>
    public static List<string> FindMatchingCountryCodes(string searchToken)
    {
        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var norm = NormalizeSearchText(searchToken);
        if (norm.Length < 2) return [];

        void CheckDict(Dictionary<string, string> dict)
        {
            foreach (var (code, name) in dict)
            {
                if (NormalizeSearchText(name).Contains(norm, StringComparison.Ordinal))
                    matches.Add(code);
            }
        }

        CheckDict(SerbianLatinCountries);
        CheckDict(CroatianCountries);
        CheckDict(EnglishCountries);
        CheckDict(GermanCountries);
        CheckDict(FrenchCountries);
        CheckDict(RussianCountries);
        CheckDict(SpanishCountries);
        CheckDict(ItalianCountries);
        CheckDict(SlovenianCountries);
        CheckDict(MacedonianCountries);
        CheckDict(ChineseSimplifiedCountries);
        CheckDict(ArabicCountries);
        CheckDict(JapaneseCountries);
        CheckDict(PortugueseCountries);
        CheckDict(PolishCountries);
        CheckDict(TurkishCountries);

        foreach (var (raw, code) in RawCountryNameToCode)
        {
            if (NormalizeSearchText(raw).Contains(norm, StringComparison.Ordinal))
                matches.Add(code);
        }

        return matches.ToList();
    }

    /// <summary>
    /// Returns ISO country codes whose localized or raw country name matches the full query
    /// (exact match or well-known abbreviation like "BiH"). Used to decide when a general search
    /// should bypass FTS5 and match by country_code without falsely hijacking station names like "Nim Radio".
    /// </summary>
    public static List<string> FindExactMatchingCountryCodes(string searchText)
    {
        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var norm = NormalizeSearchText(searchText);
        if (norm.Length < 3) return [];

        void CheckExact(Dictionary<string, string> dict)
        {
            foreach (var (code, name) in dict)
            {
                var normName = NormalizeSearchText(name);
                if (normName == norm)
                    matches.Add(code);
            }
        }

        CheckExact(SerbianLatinCountries);
        CheckExact(CroatianCountries);
        CheckExact(EnglishCountries);
        CheckExact(GermanCountries);
        CheckExact(FrenchCountries);
        CheckExact(RussianCountries);
        CheckExact(SpanishCountries);
        CheckExact(ItalianCountries);
        CheckExact(SlovenianCountries);
        CheckExact(MacedonianCountries);
        CheckExact(ChineseSimplifiedCountries);
        CheckExact(ArabicCountries);
        CheckExact(JapaneseCountries);
        CheckExact(PortugueseCountries);
        CheckExact(PolishCountries);
        CheckExact(TurkishCountries);

        if (norm is "bih" or "bosna" or "bosnia") matches.Add("BA");
        if (norm is "makedonija" or "macedonia") matches.Add("MK");
        if (norm is "srbija" or "serbia") matches.Add("RS");
        if (norm is "hrvatska" or "croatia") matches.Add("HR");
        if (norm is "slovenija" or "slovenia") matches.Add("SI");
        if (norm is "crna gora" or "montenegro") matches.Add("ME");

        foreach (var (raw, code) in RawCountryNameToCode)
        {
            if (NormalizeSearchText(raw) == norm)
                matches.Add(code);
        }

        return matches.ToList();
    }

    /// <summary>
    /// Extracts a clean city name from Radio Browser state, station name, or tags.
    /// Especially enriches Serbia and all former Yugoslav countries where state is often blank.
    /// </summary>
    public static string ExtractCity(string? state, string? stationName, string? tags, string? countryCode, string? country)
    {
        var code = NormalizeCountryCode(countryCode, country);
        var cleanState = (state ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

        // 1. Check if state matches a known Ex-Yu city alias (normalizes Belgrade -> Beograd, Nis -> Niš, etc.)
        if (!string.IsNullOrWhiteSpace(cleanState))
        {
            var firstStatePart = cleanState.Split(',')[0].Trim();
            if (!firstStatePart.Equals(country, StringComparison.OrdinalIgnoreCase))
            {
                var normState = NormalizeSearchText(firstStatePart);
                if (!string.IsNullOrEmpty(code) && ExYuCountryCodes.Contains(code, StringComparer.OrdinalIgnoreCase))
                {
                    foreach (var entry in ExYuCities)
                    {
                        if (!entry.CountryCode.Equals(code, StringComparison.OrdinalIgnoreCase)) continue;
                        foreach (var alias in entry.Aliases)
                        {
                            var normAlias = NormalizeSearchText(alias);
                            if (normState == normAlias || ContainsWholeWord(normState, normAlias))
                                return entry.CanonicalName;
                        }
                    }
                }

                // Ignore overly generic non-city values
                if (firstStatePart.Length >= 2 &&
                    !firstStatePart.Equals("serbia", StringComparison.OrdinalIgnoreCase) &&
                    !firstStatePart.Equals("srbija", StringComparison.OrdinalIgnoreCase) &&
                    !firstStatePart.Equals("croatia", StringComparison.OrdinalIgnoreCase) &&
                    !firstStatePart.Equals("bosnia", StringComparison.OrdinalIgnoreCase) &&
                    !firstStatePart.Equals("montenegro", StringComparison.OrdinalIgnoreCase) &&
                    !firstStatePart.Equals("slovenia", StringComparison.OrdinalIgnoreCase) &&
                    !firstStatePart.Equals("macedonia", StringComparison.OrdinalIgnoreCase))
                {
                    return firstStatePart.Length <= 60 ? firstStatePart : firstStatePart[..60].Trim();
                }
            }
        }

        // 2. If state was empty/generic, infer city for Ex-Yu and major world countries from station name or tags
        if (!string.IsNullOrEmpty(code))
        {
            var normName = NormalizeSearchText(stationName ?? string.Empty);
            var normTags = NormalizeSearchText(tags ?? string.Empty);

            if (ExYuCountryCodes.Contains(code, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var entry in ExYuCities)
                {
                    if (!entry.CountryCode.Equals(code, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var alias in entry.Aliases)
                    {
                        var normAlias = NormalizeSearchText(alias);
                        if (normAlias.Length < 3) continue;
                        if (ContainsWholeWord(normName, normAlias) || ContainsWholeWord(normTags, normAlias))
                            return entry.CanonicalName;
                    }
                }
            }
            else
            {
                foreach (var entry in MajorWorldCities)
                {
                    if (!entry.CountryCode.Equals(code, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var alias in entry.Aliases)
                    {
                        var normAlias = NormalizeSearchText(alias);
                        if (normAlias.Length < 4) continue;
                        if (ContainsWholeWord(normName, normAlias) || ContainsWholeWord(normTags, normAlias))
                            return entry.CanonicalName;
                    }
                }
            }
        }

        return string.Empty;
    }

    public static string BuildSearchBlob(
        string name,
        string countryCode,
        string country,
        string city,
        string state,
        string continent,
        string tags,
        string language,
        string codec)
    {
        var sb = new StringBuilder(256);
        sb.Append(name).Append(' ');
        sb.Append(country).Append(' ');
        var upperCc = (countryCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(upperCc))
        {
            sb.Append(upperCc).Append(' ');
            if (SerbianLatinCountries.TryGetValue(upperCc, out var sr)) sb.Append(sr).Append(' ');
            if (EnglishCountries.TryGetValue(upperCc, out var en)) sb.Append(en).Append(' ');
            if (CroatianCountries.TryGetValue(upperCc, out var hr)) sb.Append(hr).Append(' ');
            if (ExYuCountryCodes.Contains(upperCc, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append("ex-yu exyu ex yu balkan jugoslavija ");
            }
            else if (upperCc is "AL" or "BG" or "RO" or "GR")
            {
                sb.Append("balkan ");
            }
        }
        sb.Append(city).Append(' ');
        sb.Append(state).Append(' ');
        sb.Append(continent).Append(' ');
        sb.Append(tags).Append(' ');
        sb.Append(language).Append(' ');
        sb.Append(codec);

        var norm = NormalizeSearchText(sb.ToString());
        var foldedName = NormalizeSearchFieldText(name);
        var foldedCity = NormalizeSearchFieldText(city);
        var foldedTags = NormalizeSearchFieldText(tags);
        var extra = new StringBuilder(norm.Length + 64);
        extra.Append(norm);
        if (!string.IsNullOrEmpty(foldedName))
            extra.Append(' ').Append(foldedName).Append(' ').Append(foldedName.Replace(" ", string.Empty));
        if (!string.IsNullOrEmpty(foldedCity))
            extra.Append(' ').Append(foldedCity).Append(' ').Append(foldedCity.Replace(" ", string.Empty));
        if (!string.IsNullOrEmpty(foldedTags))
            extra.Append(' ').Append(foldedTags).Append(' ').Append(foldedTags.Replace(" ", string.Empty));
        return extra.ToString().Trim();
    }

    /// <summary>
    /// Normalizes a field or query for diacritic/Cyrillic/punctuation-insensitive matching
    /// (e.g. "Ex-YU" -> "ex yu", "Београд" -> "beograd", "Čačak" -> "cacak").
    /// </summary>
    public static string NormalizeSearchFieldText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var norm = NormalizeSearchText(input);
        var sb = new StringBuilder(norm.Length);
        var lastWasSpace = true;
        foreach (var ch in norm)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                sb.Append(' ');
                lastWasSpace = true;
            }
        }
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Converts Serbian/Russian Cyrillic to Latin, lowercases, and folds diacritics (č/ć->c, š->s, ž->z, đ->dj)
    /// for seamless cross-script searching.
    /// </summary>
    public static string NormalizeSearchText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var latin = TransliterateCyrillicToLatin(input);
        var normalized = latin.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;

            var lower = char.ToLowerInvariant(ch);
            switch (lower)
            {
                case 'đ':
                    sb.Append("dj");
                    break;
                default:
                    sb.Append(lower);
                    break;
            }
        }

        return sb.ToString();
    }

    public static string TransliterateCyrillicToLatin(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var sb = new StringBuilder(text.Length + 8);
        foreach (var ch in text)
        {
            sb.Append(ch switch
            {
                'А' or 'а' => "a",
                'Б' or 'б' => "b",
                'В' or 'в' => "v",
                'Г' or 'г' => "g",
                'Д' or 'д' => "d",
                'Ђ' or 'ђ' => "dj",
                'Е' or 'е' => "e",
                'Ж' or 'ж' => "z",
                'З' or 'з' => "z",
                'И' or 'и' => "i",
                'Ј' or 'ј' or 'Й' or 'й' => "j",
                'К' or 'к' => "k",
                'Л' or 'л' => "l",
                'Љ' or 'љ' => "lj",
                'М' or 'м' => "m",
                'Н' or 'н' => "n",
                'Њ' or 'њ' => "nj",
                'О' or 'о' => "o",
                'П' or 'п' => "p",
                'Р' or 'р' => "r",
                'С' or 'с' => "s",
                'Т' or 'т' => "t",
                'Ћ' or 'ћ' => "c",
                'У' or 'у' => "u",
                'Ф' or 'ф' => "f",
                'Х' or 'х' => "h",
                'Ц' or 'ц' => "c",
                'Ч' or 'ч' => "c",
                'Џ' or 'џ' => "dz",
                'Ш' or 'ш' => "s",
                'Щ' or 'щ' => "sc",
                'Ы' or 'ы' => "y",
                'Э' or 'э' => "e",
                'Ю' or 'ю' => "ju",
                'Я' or 'я' => "ja",
                'Ё' or 'ё' => "e",
                'Ѓ' or 'ѓ' => "gj",
                'Ќ' or 'ќ' => "kj",
                'Ѕ' or 'ѕ' => "dz",
                _ => ch.ToString()
            });
        }
        return sb.ToString();
    }

    public static string TransliterateLatinToSerbianCyrillic(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var sb = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            if (i + 1 < text.Length)
            {
                var pair = text.Substring(i, 2);
                var mappedPair = pair switch
                {
                    "LJ" => "Љ",
                    "Lj" => "Љ",
                    "lj" => "љ",
                    "NJ" => "Њ",
                    "Nj" => "Њ",
                    "nj" => "њ",
                    "DŽ" => "Џ",
                    "Dž" => "Џ",
                    "dž" => "џ",
                    _ => null
                };
                if (mappedPair is not null)
                {
                    sb.Append(mappedPair);
                    i += 2;
                    continue;
                }
            }

            sb.Append(text[i] switch
            {
                'A' => 'А', 'a' => 'а',
                'B' => 'Б', 'b' => 'б',
                'C' => 'Ц', 'c' => 'ц',
                'Č' => 'Ч', 'č' => 'ч',
                'Ć' => 'Ћ', 'ć' => 'ћ',
                'D' => 'Д', 'd' => 'д',
                'Đ' => 'Ђ', 'đ' => 'ђ',
                'E' => 'Е', 'e' => 'е',
                'F' => 'Ф', 'f' => 'ф',
                'G' => 'Г', 'g' => 'г',
                'H' => 'Х', 'h' => 'х',
                'I' => 'И', 'i' => 'и',
                'J' => 'Ј', 'j' => 'ј',
                'K' => 'К', 'k' => 'к',
                'L' => 'Л', 'l' => 'л',
                'M' => 'М', 'm' => 'м',
                'N' => 'Н', 'n' => 'н',
                'O' => 'О', 'o' => 'о',
                'P' => 'П', 'p' => 'п',
                'R' => 'Р', 'r' => 'р',
                'S' => 'С', 's' => 'с',
                'Š' => 'Ш', 'š' => 'ш',
                'T' => 'Т', 't' => 'т',
                'U' => 'У', 'u' => 'у',
                'V' => 'В', 'v' => 'в',
                'Z' => 'З', 'z' => 'з',
                'Ž' => 'Ж', 'ž' => 'ж',
                var other => other
            });
            i++;
        }
        return sb.ToString();
    }

    private static bool ContainsWholeWord(string haystack, string needle)
    {
        if (string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(needle)) return false;
        var idx = haystack.IndexOf(needle, StringComparison.Ordinal);
        while (idx >= 0)
        {
            var leftOk = idx == 0 || !char.IsLetterOrDigit(haystack[idx - 1]);
            var rightIdx = idx + needle.Length;
            var rightOk = rightIdx >= haystack.Length || !char.IsLetterOrDigit(haystack[rightIdx]);
            if (leftOk && rightOk) return true;
            idx = haystack.IndexOf(needle, idx + 1, StringComparison.Ordinal);
        }
        return false;
    }

    private static string? ResolveRegionEnglishName(string countryCode)
    {
        try
        {
            var region = new RegionInfo(countryCode);
            return region.EnglishName;
        }
        catch
        {
            return null;
        }
    }
}
